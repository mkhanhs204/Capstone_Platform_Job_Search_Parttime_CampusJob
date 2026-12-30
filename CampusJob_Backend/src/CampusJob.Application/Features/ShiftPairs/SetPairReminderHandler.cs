using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.ShiftPairs;

/// <summary>Bật hoặc tắt nhắc cho ca 2 khi ca 1 chưa có kết quả.</summary>
public class SetPairReminderHandler(
    IApplicationRepository applications,
    IShiftPairRepository pairs,
    ICurrentUser currentUser,
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<PairReminderDto>> HandleAsync(long applicationId, PairReminderRequest request,
        CancellationToken cancellationToken = default)
    {
        var owner = await ShiftPairAccess.RequireSeekerAsync(currentUser, users, cancellationToken);
        var pair = await pairs.GetBySecondaryAsync(applicationId, cancellationToken);
        if (pair is null || pair.JobSeekerId != owner) throw new AppException(ErrorCode.ShiftPairNotFound);

        pair.SecondaryReminderEnabled = request.Enabled;
        if (request.LeaveAtLocal is not null)
        {
            var own = await applications.GetSeekerApplicationsAsync(owner, cancellationToken);
            var second = own.FirstOrDefault(x => x.Id == applicationId);
            if (second is not null && ShiftPairRules.LeaveToUtc(second, request.LeaveAtLocal) is { } leave)
                pair.SecondaryLeaveAtUtc = leave;
        }

        pair.UpdatedAtUtc = clock.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<PairReminderDto>.Success(new(pair.Id, pair.SecondaryReminderEnabled,
            pair.SecondaryLeaveAtUtc is { } saved ? DateTime.SpecifyKind(saved, DateTimeKind.Utc) : null));
    }
}
