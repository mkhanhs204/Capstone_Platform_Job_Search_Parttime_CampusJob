namespace CampusJob.Application.Features.JobSeekers.Commands.UploadCv;

public sealed record UploadCvCommand(Stream? FileStream, string? FileName, string? ContentType, long Length);
