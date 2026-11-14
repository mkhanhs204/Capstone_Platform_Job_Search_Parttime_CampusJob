using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Offers;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;

public sealed record ProjectOfferDeadlineTerms(DateTime? OfferedAtUtc, DateTime? ExpiresAtUtc);

/// <summary>Editing a posting cannot shorten a response window already promised to a candidate.</summary>
public static class ProjectOfferDeadlineEditPolicy
{
    public static void Validate(DateTime? storedRecruitmentDeadline, DateTime? storedDeliveryDeadline,
        DateTime? requestedRecruitmentDeadline, DateTime? requestedDeliveryDeadline,
        IReadOnlyList<ProjectOfferDeadlineTerms> offeredTerms, DateTime nowUtc)
    {
        // Unrelated edits do not repair, revalidate, or silently grant time to legacy invalid offers.
        if (storedRecruitmentDeadline == requestedRecruitmentDeadline && storedDeliveryDeadline == requestedDeliveryDeadline)
            return;

        foreach (var terms in offeredTerms)
        {
            if (terms.ExpiresAtUtc is { } elapsed && elapsed <= nowUtc) continue;
            if (terms.OfferedAtUtc is not { } offeredAt || terms.ExpiresAtUtc is not { } expiresAt ||
                offeredAt > nowUtc || expiresAt <= offeredAt || offeredAt > DateTime.MaxValue.Subtract(OfferDeadlinePolicy.ResponsePeriod) ||
                expiresAt > offeredAt.Add(OfferDeadlinePolicy.ResponsePeriod) || storedDeliveryDeadline is not { } delivery ||
                expiresAt > delivery || storedRecruitmentDeadline is { } recruitment && expiresAt > recruitment)
                throw new AppException(ErrorCode.OfferTermsInvalid);

            if (requestedDeliveryDeadline is not { } requestedDelivery || requestedDelivery < expiresAt)
                throw new AppException(ErrorCode.ProjectDeliveryDeadlineConflictsWithOffer);
            if (requestedRecruitmentDeadline is { } requestedRecruitment && requestedRecruitment < expiresAt)
                throw new AppException(ErrorCode.ProjectRecruitmentDeadlineConflictsWithOffer);
        }
    }
}
