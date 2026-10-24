using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using CampusJob.Application.Abstractions.ExternalServices;
using Microsoft.Extensions.Configuration;

namespace CampusJob.Infrastructure.Integrations.Cloudinary;

public class CloudinaryFileStorage : IFileStorage
{
    private readonly CloudinaryDotNet.Cloudinary? _cloudinary;

    public CloudinaryFileStorage()
    {
    }

    public CloudinaryFileStorage(IConfiguration? configuration)
    {
        if (configuration is not null)
        {
            var cloudName = configuration["Cloudinary:CloudName"];
            var apiKey = configuration["Cloudinary:ApiKey"];
            var apiSecret = configuration["Cloudinary:ApiSecret"];

            if (!string.IsNullOrWhiteSpace(cloudName) &&
                !string.IsNullOrWhiteSpace(apiKey) &&
                !string.IsNullOrWhiteSpace(apiSecret) &&
                cloudName != "your-cloud-name")
            {
                var account = new Account(cloudName, apiKey, apiSecret);
                _cloudinary = new CloudinaryDotNet.Cloudinary(account);
                _cloudinary.Api.Secure = true;
            }
        }
    }

    public async Task<string> UploadFileAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (_cloudinary is null)
        {
            // Fallback for development/testing when Cloudinary keys are not yet configured
            return $"https://res.cloudinary.com/campusjob/image/upload/{fileName}";
        }

        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(fileName, fileStream),
            PublicId = Path.GetFileNameWithoutExtension(fileName),
            Folder = Path.GetDirectoryName(fileName)?.Replace('\\', '/'),
            Overwrite = true
        };

        var uploadResult = await _cloudinary.UploadAsync(uploadParams, cancellationToken);
        if (uploadResult.Error is not null)
        {
            throw new InvalidOperationException($"Cloudinary upload failed: {uploadResult.Error.Message}");
        }

        return uploadResult.SecureUrl?.ToString() ?? uploadResult.Url?.ToString() ?? string.Empty;
    }

    public async Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default)
    {
        if (_cloudinary is null || string.IsNullOrWhiteSpace(fileUrl))
            return;

        var uri = new Uri(fileUrl);
        var publicIdWithExt = Path.GetFileName(uri.AbsolutePath);
        var publicId = Path.GetFileNameWithoutExtension(publicIdWithExt);

        var delParams = new DeletionParams(publicId);
        await _cloudinary.DestroyAsync(delParams);
    }
}
