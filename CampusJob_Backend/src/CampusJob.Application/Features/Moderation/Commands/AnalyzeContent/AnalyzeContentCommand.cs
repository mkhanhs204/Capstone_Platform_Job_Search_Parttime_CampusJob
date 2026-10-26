namespace CampusJob.Application.Features.Moderation.Commands.AnalyzeContent;

public sealed class AnalyzeContentCommand
{
    public string? ContentType { get; set; }
    public string? Text { get; set; }
}
