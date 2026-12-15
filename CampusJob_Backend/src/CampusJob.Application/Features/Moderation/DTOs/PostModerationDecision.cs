using System.Text.Json;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Events;

namespace CampusJob.Application.Features.Moderation.DTOs;

public sealed record PostModerationDecision(
    PostModerationStatus Status,
    decimal? Confidence,
    string? ResultJson,
    IReadOnlyList<long> RuleIds,
    AiModerationFailureInfo? Failure = null,
    AiModerationWarning? Warning = null)
{
    public static PostModerationDecision PendingDueToAiUnavailable(
        AiModerationFailureInfo failure,
        int inspectedImageCount = 0,
        bool hasUnreadableImage = false)
    {
        var summary = AiModerationFailureDiagnostics.BuildManagerPostFallbackSummary(failure);
        var json = JsonSerializer.Serialize(new
        {
            analyzedAtUtc = DateTime.UtcNow,
            Status = AiAnalysisStatus.Failed,
            Summary = summary,
            Findings = Array.Empty<AiFinding>(),
            errorCode = failure.ErrorCode,
            inspectedImageCount,
            hasUnreadableImage,
            matchedRules = Array.Empty<object>()
        });

        return new PostModerationDecision(
            PostModerationStatus.PendingReview,
            null,
            json,
            Array.Empty<long>(),
            failure);
    }
    public static string StatusCode(PostModerationStatus status) => status switch
    {
        PostModerationStatus.Passed => "PASSED",
        PostModerationStatus.Flagged => "FLAGGED",
        PostModerationStatus.PendingReview => "PENDING_REVIEW",
        PostModerationStatus.Hidden => "HIDDEN",
        _ => "NOT_ANALYZED"
    };

    public static string Message(PostModerationStatus status) => status switch
    {
        PostModerationStatus.Flagged => "Đã đăng bài viết kèm cảnh báo do có dấu hiệu vi phạm quy tắc cộng đồng.",
        PostModerationStatus.PendingReview => "Bài viết đã được gửi để kiểm duyệt và chưa hiển thị công khai.",
        PostModerationStatus.Hidden => "Bài viết đã được lưu nhưng bị ẩn theo quy tắc kiểm duyệt.",
        _ => "Đã đăng bài viết."
    };

    public void ApplyTo(Post post)
    {
        // Editing must never bypass an existing human or automatic visibility restriction.
        var restricted = post.IsHidden;
        var previous = post.ModerationStatus;
        post.ModerationStatus = restricted && Status is not (PostModerationStatus.Hidden or PostModerationStatus.PendingReview)
            ? previous == PostModerationStatus.PendingReview ? previous : PostModerationStatus.Hidden
            : Status;
        post.IsHidden = restricted || Status is PostModerationStatus.Hidden or PostModerationStatus.PendingReview;
        post.AiConfidenceScore = Confidence;
        post.AiModerationResultJson = ResultJson;
        if (Warning is not null)
            post.AddDomainEvent(Warning);
    }
}
