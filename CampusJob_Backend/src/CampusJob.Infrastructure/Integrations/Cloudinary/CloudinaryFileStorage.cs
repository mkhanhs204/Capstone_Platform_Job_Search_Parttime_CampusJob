using CampusJob.Application.Abstractions.ExternalServices;

namespace CampusJob.Infrastructure.Integrations.Cloudinary;

public class CloudinaryFileStorage : IFileStorage
{
    public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        // Placeholder for Cloudinary file upload
        return Task.FromResult($"https://res.cloudinary.com/campusjob/image/upload/{fileName}");
    }

    public Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default)
    {
        // Placeholder for Cloudinary file deletion
        return Task.CompletedTask;
    }
}
