using CampusJob.Application.Features.Applications;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Offers.Queries.GetMyJobOffers;

public class GetMyJobOffersHandler(
    IApplicationRepository applicationRepository,
    ICurrentUser currentUser,
    IUserRepository userRepository,
    IClock clock)
{
    public async Task<Result<PaginatedResult<OfferInboxItemDto>>> HandleAsync(GetMyJobOffersQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);
        if (query.PageNumber < 1 || query.PageSize is < 1 or > 50 ||
            (long)(query.PageNumber - 1) * query.PageSize > int.MaxValue)
            throw new AppException(ErrorCode.OfferInboxPaginationInvalid);
        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            throw new AppException(ErrorCode.OfferInboxStatusInvalid);

        var user = await userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
        if (user is null || user.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);

        var (entries, count) = await applicationRepository.GetMyOffersPagedAsync(
            userId, query.Status, query.PageNumber, query.PageSize, cancellationToken);
        var nowUtc = clock.UtcNow;
        var items = entries.Select(entry =>
        {
            var application = entry.Application;
            var shift = application.JobTimeSlot;
            var job = application.Job ?? shift?.Job;
            var recruiter = job?.Recruiter;
            var window = OfferDeadlinePolicy.Evaluate(application, nowUtc);
            var actions = OfferActions.Evaluate(application, window, entry.HasConfirmedShiftConflict, nowUtc);
            return new OfferInboxItemDto(application.Id, application.JobId, application.JobTimeSlotId,
                job?.Title ?? string.Empty, job?.RecruiterId ?? string.Empty, recruiter?.CompanyName ?? string.Empty,
                shift?.WorkDate ?? application.JobRecurringShift?.StartDate ?? DateOnly.MinValue, shift?.StartTime ?? application.JobRecurringShift?.StartTime ?? TimeSpan.Zero, shift?.EndTime ?? application.JobRecurringShift?.EndTime ?? TimeSpan.Zero,
                job?.Salary, application.Status, AsUtc(application.OfferedAtUtc), AsUtc(application.OfferExpiresAtUtc),
                window.EffectiveDeadlineUtc, AsUtc(application.RespondedAtUtc), AsUtc(application.ConfirmedAtUtc),
                window.HasValidOfferTerms, window.IsExpired, entry.HasConfirmedShiftConflict,
                actions.CanConfirm, window.CanRespond,
                recruiter?.LogoUrl ?? recruiter?.User?.AvatarUrl,
                job?.Address ?? recruiter?.CompanyAddress, actions.ConfirmBlockedReason,
                actions.RecruitmentExpiresAtUtc, nowUtc).WithWorkDetails(application);
        }).ToArray();
        return Result<PaginatedResult<OfferInboxItemDto>>.Success(new(items, count, query.PageNumber, query.PageSize));
    }

    private static DateTime? AsUtc(DateTime? value) => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null;
}
