using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Features.Moderation.DTOs;

namespace CampusJob.Application.Tests;

internal sealed class JobAiClientStub : IAIClient
{
    public int Calls { get; private set; }
    public string? LastText { get; private set; }
    public IReadOnlyList<AiModerationImage>? LastImages { get; private set; }
    public Action? OnModerate { get; set; }
    public Exception? Failure { get; set; }
    public AiModerationResult Response { get; set; } =
        new(AiAnalysisStatus.Success, Array.Empty<AiFinding>(), "No violations detected.");

    public Task<AiModerationResult> ModerateContentAsync(
        string contentType, string text, CancellationToken cancellationToken = default)
        => ModerateContentAsync(contentType, text, images: null, cancellationToken);

    public Task<AiModerationResult> ModerateContentAsync(
        string contentType,
        string text,
        IReadOnlyList<AiModerationImage>? images,
        CancellationToken cancellationToken = default)
    {
        Assert.Equal("JOB", contentType);
        Calls++;
        LastText = text;
        LastImages = images;
        OnModerate?.Invoke();
        return Failure is null
            ? Task.FromResult(Response)
            : Task.FromException<AiModerationResult>(Failure);
    }

    public Task<AiScreeningResult> ScreenApplicationAsync(
        string cvText, string jobDescription, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
