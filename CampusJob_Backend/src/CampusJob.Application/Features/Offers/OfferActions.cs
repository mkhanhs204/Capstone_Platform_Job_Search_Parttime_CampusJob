using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
using ApplicationEntity = CampusJob.Domain.Entities.Application;

namespace CampusJob.Application.Features.Offers;

internal sealed record OfferActions(bool CanConfirm, string? ConfirmBlockedReason, DateTime? RecruitmentExpiresAtUtc)
{
    public static OfferActions Evaluate(ApplicationEntity application, OfferResponseWindow window,
        bool hasConfirmedConflict, DateTime nowUtc)
    {
        var job = application.Job ?? application.JobTimeSlot?.Job;
        DateTime? cutoff = job?.ExpiredAtUtc is { } end ? DateTime.SpecifyKind(end, DateTimeKind.Utc) : null;
        if (application.Status is not (ApplicationStatus.Offered or ApplicationStatus.OfferExpired))
            return new(false, null, cutoff);
        if (window.IsExpired) return new(false, "OFFER_EXPIRED", cutoff);
        if (!window.CanRespond) return new(false, "INVALID_OFFER_TERMS", cutoff);

        var reason = job is null ? "JOB_UNAVAILABLE" : JobPublicationRules.ConfirmationBlock(job, nowUtc);
        if (hasConfirmedConflict) reason ??= "CONFIRMED_SHIFT_CONFLICT";
        return new(reason is null, reason, cutoff);
    }
}
