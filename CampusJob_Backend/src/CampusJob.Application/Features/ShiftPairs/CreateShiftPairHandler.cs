using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Journeys.SecondShift;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CampusJob.Application.Features.ShiftPairs;

/// <summary>Ghi nhớ hai đơn thuộc một cặp ca. Không đổi trạng thái đơn nào.</summary>
public class CreateShiftPairHandler(
    IApplicationRepository applications,
    IShiftPairRepository pairs,
    ICurrentUser currentUser,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IClock clock,
    ILogger<CreateShiftPairHandler> logger)
{
    public async Task<Result<ShiftPairDto>> HandleAsync(CreateShiftPairRequest request, CancellationToken cancellationToken = default)
    {
        var owner = await ShiftPairAccess.RequireSeekerAsync(currentUser, users, cancellationToken);
        if (request.PrimaryApplicationId <= 0 || request.SecondaryApplicationId <= 0 ||
            request.PrimaryApplicationId == request.SecondaryApplicationId)
            throw new ValidationException("SecondaryApplicationId", "Hai đơn ghép cặp phải là hai đơn khác nhau.");
        if (!SecondShiftRules.IsAllowedRest(request.RestMinutes))
            throw new ValidationException("RestMinutes", "Thời gian nghỉ phải là 0, 15, 30 hoặc 60 phút.");

        await unitOfWork.BeginReadCommittedTransactionAsync(cancellationToken);
        try
        {
            var snapshot = await applications.GetSeekerOfferMutationSnapshotAsync(
                owner, request.SecondaryApplicationId, cancellationToken);
            var second = snapshot.Applications.SingleOrDefault(x => x.Id == request.SecondaryApplicationId && x.JobSeekerId == owner)
                ?? throw new AppException(ErrorCode.ApplicationNotFound);
            var first = snapshot.Applications.SingleOrDefault(x => x.Id == request.PrimaryApplicationId && x.JobSeekerId == owner);
            if (first is null)
            {
                // Ảnh chụp chỉ gồm đơn còn mở. Đơn của chính mình đã đóng thì báo không ghép được.
                var own = await applications.GetSeekerApplicationsAsync(owner, cancellationToken);
                throw new AppException(own.Any(x => x.Id == request.PrimaryApplicationId)
                    ? ErrorCode.ShiftPairInvalid
                    : ErrorCode.ApplicationNotFound);
            }

            var now = clock.UtcNow;
            var today = DateOnly.FromDateTime(VietnamTimeHelper.ToVietnamTime(now));
            if (!ShiftPairRules.IsOpen(first.Status) || !ShiftPairRules.IsOpen(second.Status) ||
                !ShiftPairRules.CanPair(first, second, snapshot.Applications, today))
                throw new AppException(ErrorCode.ShiftPairInvalid);

            var pair = await pairs.GetBySecondaryAsync(second.Id, cancellationToken);
            if (pair is null)
            {
                pair = new ShiftPair
                {
                    JobSeekerId = owner,
                    PrimaryApplicationId = first.Id,
                    SecondaryApplicationId = second.Id,
                    CreatedAtUtc = now
                };
                await pairs.AddAsync(pair, cancellationToken);
            }
            else if (pair.PrimaryApplicationId != first.Id)
            {
                throw new AppException(ErrorCode.ShiftPairSecondaryTaken);
            }

            pair.RestMinutes = request.RestMinutes;
            pair.PrimaryLeaveAtUtc = ShiftPairRules.LeaveToUtc(first, request.PrimaryLeaveAtLocal);
            pair.SecondaryLeaveAtUtc = ShiftPairRules.LeaveToUtc(second, request.SecondaryLeaveAtLocal);
            pair.UpdatedAtUtc = now;
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return Result<ShiftPairDto>.Success(new(pair.Id, pair.PrimaryApplicationId, pair.SecondaryApplicationId, pair.RestMinutes));
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await unitOfWork.RollbackTransactionAsync(recovery.Token); }
            catch (Exception error) { logger.LogError(error, "Shift pair creation rollback failed."); }
            throw;
        }
    }
}
