using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;

public sealed record UploadPortfolioMediaCommand(
    Stream FileStream,
    string FileName,
    string ContentType,
    long Length,
    PortfolioMediaType MediaType,
    string? Caption);
