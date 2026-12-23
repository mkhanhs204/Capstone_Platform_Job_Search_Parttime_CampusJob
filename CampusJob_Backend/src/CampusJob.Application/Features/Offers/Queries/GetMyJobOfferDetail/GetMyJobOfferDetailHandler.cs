using CampusJob.Application.Features.Applications;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Offers.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Offers.Queries.GetMyJobOfferDetail;

public sealed record GetMyJobOfferDetailQuery(long ApplicationId);
public class GetMyJobOfferDetailHandler(IApplicationRepository applications, ICurrentUser currentUser,
    IUserRepository users, IClock clock)
{
    public async Task<Result<OfferDetailDto>> HandleAsync(GetMyJobOfferDetailQuery query, CancellationToken cancellationToken = default)
    {
        var owner = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(owner)) throw new AppException(ErrorCode.AuthenticationRequired);
        var user = await users.GetByIdWithRoleAsync(owner, cancellationToken);
        if (user is null || user.AccountStatus != AccountStatus.Active) throw new AppException(ErrorCode.AccountBlockedOrInactive);
        var selected = await applications.GetMyApplicationDetailAsync(query.ApplicationId, owner, cancellationToken);
        if (selected is null || !OfferImpactCalculator.HasOfferEvidence(selected)) throw new AppException(ErrorCode.ApplicationNotFound);
        var now = clock.UtcNow;
        var window = OfferDeadlinePolicy.Evaluate(selected, now);
        var shift = selected.JobTimeSlot;
        var candidates = window.CanRespond
            ? await applications.GetSeekerApplicationsAsync(owner, cancellationToken)
            : [];
        var impact = OfferImpactCalculator.Calculate(selected, candidates, now);
        var actions = OfferActions.Evaluate(selected, window, impact.BlockingConfirmedApplications.Count > 0, now);
        return Result<OfferDetailDto>.Success(new OfferDetailDto(selected.Id, selected.JobId, selected.JobTimeSlotId, selected.Job?.Title ?? string.Empty,
            selected.Job?.Recruiter?.CompanyName ?? string.Empty, selected.Job?.Address ?? string.Empty,
            shift?.WorkDate ?? selected.JobRecurringShift?.StartDate ?? default, shift?.StartTime ?? selected.JobRecurringShift?.StartTime ?? default, shift?.EndTime ?? selected.JobRecurringShift?.EndTime ?? default, selected.Status, window.EffectiveDeadlineUtc, now,
            window.HasValidOfferTerms, window.IsExpired, actions.CanConfirm,
            window.CanRespond, impact, actions.ConfirmBlockedReason, actions.RecruitmentExpiresAtUtc).WithWorkDetails(selected));
    }
}
