using CampusJob.Application.Features.Moderation.DTOs;

namespace CampusJob.Application.Abstractions.ExternalServices;

public record AiScreeningResult(double Score, string Feedback, bool Recommended);

public sealed record AiModerationImage(byte[] Content, string MimeType);

public interface IAIClient
{
    Task<AiScreeningResult> ScreenApplicationAsync(string cvText, string jobDescription, CancellationToken cancellationToken = default);
    Task<AiModerationResult> ModerateContentAsync(string contentType, string text, CancellationToken cancellationToken = default);
    Task<AiModerationResult> ModerateContentAsync(
        string contentType,
        string text,
        IReadOnlyList<AiModerationImage>? images,
        CancellationToken cancellationToken = default)
        => ModerateContentAsync(contentType, text, cancellationToken);
}
