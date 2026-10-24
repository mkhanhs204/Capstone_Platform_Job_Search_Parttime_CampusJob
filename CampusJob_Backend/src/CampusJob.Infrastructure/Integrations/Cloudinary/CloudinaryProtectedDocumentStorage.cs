using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CloudinaryDotNet;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.Cloudinary;

public sealed class CloudinaryProtectedDocumentStorage : IProtectedDocumentStorage
{
    private readonly IOptions<CloudinaryCvStorageOptions> _options;
    private readonly IClock _clock;

    public CloudinaryProtectedDocumentStorage(IOptions<CloudinaryCvStorageOptions> options, IClock clock)
    {
        _options = options;
        _clock = clock;
    }

    public Task<ProtectedDocumentAccess> CreateReadAccessAsync(
        string resourceReference, string ownerId, bool download, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = _options.Value;
        var cloudName = options.CloudName ?? string.Empty;
        if (!Regex.IsMatch(cloudName, @"\A[a-z0-9][a-z0-9_-]{0,99}\z") ||
            string.IsNullOrWhiteSpace(options.ApiKey) || string.IsNullOrWhiteSpace(options.ApiSecret))
            throw new AppException(ErrorCode.ProtectedDocumentStorageNotConfigured);

        // Explicitly bound the configurable lifetime: never create indefinite access.
        if (options.CvAccessLifetimeSeconds is < 1 or > 900)
            throw new AppException(ErrorCode.ProtectedDocumentAccessConfigurationInvalid);

        var publicId = GetOwnedPublicId(resourceReference, ownerId, cloudName);
        var expiresAt = new DateTimeOffset(_clock.UtcNow).AddSeconds(options.CvAccessLifetimeSeconds).ToUnixTimeSeconds();
        var client = new CloudinaryDotNet.Cloudinary(new Account(cloudName, options.ApiKey, options.ApiSecret));
        client.Api.Secure = true;

        // DownloadPrivate signs locally; it does not fetch the file or make it public.
        // Raw public IDs include their .pdf extension; do not append a format again.
        var url = client.DownloadPrivate(publicId, attachment: download, type: "authenticated",
            expiresAt: expiresAt, resourceType: "raw");

        return Task.FromResult(new ProtectedDocumentAccess(url, DateTimeOffset.FromUnixTimeSeconds(expiresAt).UtcDateTime));
    }

    private static string GetOwnedPublicId(string resourceReference, string ownerId, string cloudName)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
            throw new AppException(ErrorCode.CvStorageReferenceInvalid);

        // Stable storage contract for future uploads: each PDF gets a unique immutable ID.
        // Only our cloud, raw/authenticated namespace and the authenticated owner's folder are accepted.
        var ownerKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ownerId))).ToLowerInvariant();
        var publicIdPrefix = $"campusjob/cvs/{ownerKey}/";
        var urlPrefix = $"https://res.cloudinary.com/{cloudName}/raw/authenticated/{publicIdPrefix}";
        if (resourceReference is null || resourceReference.Length > 500 ||
            !resourceReference.StartsWith(urlPrefix, StringComparison.Ordinal))
            throw new AppException(ErrorCode.CvStorageReferenceInvalid);

        var fileName = resourceReference[urlPrefix.Length..];
        if (!Regex.IsMatch(fileName, @"\A[a-f0-9]{32}\.pdf\z"))
            throw new AppException(ErrorCode.CvStorageReferenceInvalid);

        return publicIdPrefix + fileName;
    }
}
