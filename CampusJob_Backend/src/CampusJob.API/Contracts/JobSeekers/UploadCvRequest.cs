namespace CampusJob.API.Contracts.JobSeekers;

// HTTP multipart exception: Application only receives a stream, never IFormFile.
public sealed record UploadCvRequest
{
    [Microsoft.AspNetCore.Mvc.FromForm(Name = "file")]
    public IFormFile? File { get; init; }
}
