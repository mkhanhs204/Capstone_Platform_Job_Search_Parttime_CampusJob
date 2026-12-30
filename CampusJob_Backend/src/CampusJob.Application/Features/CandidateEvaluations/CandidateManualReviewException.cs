namespace CampusJob.Application.Features.CandidateEvaluations;

/// <summary>The profile cannot be sent to the AI. A recruiter reviews it; retrying would not help.</summary>
public sealed class CandidateManualReviewException(string reason) : Exception(reason)
{
    public const string CvUnreadable = "CV_UNREADABLE";
    public const string CvUnavailable = "CV_UNAVAILABLE";
    public const string PersonalDataDetected = "PERSONAL_DATA_DETECTED";

    public string Reason { get; } = reason;
}
