using CampusJob.Application.Abstractions.ExternalServices;

namespace CampusJob.Infrastructure.Integrations.Gemini;

public class GeminiAIClient : IAIClient
{
    public Task<AiScreeningResult> ScreenApplicationAsync(string cvText, string jobDescription, CancellationToken cancellationToken = default)
    {
        // Placeholder for Google Gemini API integration
        return Task.FromResult(new AiScreeningResult(
            Score: 85.0,
            Feedback: "Profile matches basic requirements and has relevant schedule alignment.",
            Recommended: true
        ));
    }

    public Task<bool> ModerateContentAsync(string text, CancellationToken cancellationToken = default)
    {
        // Placeholder for Gemini text content moderation
        return Task.FromResult(true);
    }
}
