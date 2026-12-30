using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.CandidateEvaluations;

public static class AiScreeningConsent
{
    /// <summary>Version of the consent text shown on the apply form. Change it when that text changes.</summary>
    public const string CurrentVersion = "2026-12";
}

public static class AiScreeningStatusNames
{
    public const string NotRequired = "NOT_REQUIRED";
    public const string NotConsented = "NOT_CONSENTED";

    /// <summary>Status shown to recruiters. Results produced earlier stay visible without consent.</summary>
    public static string For(Domain.Entities.Application application, bool jobHasCriteria)
    {
        if (!jobHasCriteria)
            return NotRequired;

        var status = application.AiScreeningTask?.Status;
        if (application.AiConsentAtUtc is null &&
            status is null or AiScreeningTaskStatus.Pending or AiScreeningTaskStatus.Processing)
            return NotConsented;

        return status switch
        {
            null => "PENDING",
            AiScreeningTaskStatus.ManualReview => "MANUAL_REVIEW",
            _ => status.Value.ToString().ToUpperInvariant()
        };
    }
}
