using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.Cloudinary;

public sealed class CloudinaryProtectedDocumentStorage : IProtectedDocumentStorage
{
    private readonly IOptions<CloudinaryCvStorageOptions> _options;
    private readonly IClock _clock;
    private readonly HttpClient? _httpClient;
    private readonly ILogger<CloudinaryProtectedDocumentStorage> _logger;

    public CloudinaryProtectedDocumentStorage(IOptions<CloudinaryCvStorageOptions> options, IClock clock,
        HttpClient? httpClient = null, ILogger<CloudinaryProtectedDocumentStorage>? logger = null)
    {
        _options = options;
        _clock = clock;
        _httpClient = httpClient;
        _logger = logger ?? NullLogger<CloudinaryProtectedDocumentStorage>.Instance;
    }

    public async Task<string> UploadPdfAsync(Stream content, string ownerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = ValidatedOptions();
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        var ownerKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ownerId))).ToLowerInvariant();
        var publicId = $"campusjob/cvs/{ownerKey}/{Guid.NewGuid():N}.pdf";
        var reference = $"https://res.cloudinary.com/{options.CloudName}/raw/authenticated/{publicId}";
        var client = Client(options);
        // The SDK disposes FileDescription's stream when its multipart request is disposed.
        var length = content.Length;
        try
        {
            var result = await client.UploadAsync(new RawUploadParams
            {
                File = new FileDescription("cv.pdf", content), PublicId = publicId,
                Type = "authenticated",
                Overwrite = false, UseFilename = false, UniqueFilename = false
            }, "raw", cancellationToken);
            if (result.Error is not null || result.PublicId != publicId ||
                result.Type != "authenticated" || result.ResourceType != "raw" || result.Bytes != length)
                throw new AppException(ErrorCode.ProtectedDocumentUploadFailed);
            // Build our canonical private reference; never persist a provider-supplied public URL.
            return reference;
        }
        catch
        {
            // The request may have reached Cloudinary even if its response was lost.
            // This new immutable ID has never been returned to a handler or committed to DB.
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await DeleteUncommittedAsync(reference, ownerId, recovery.Token); }
            catch { _logger.LogWarning("Could not remove a failed CV upload; retention cleanup is required."); }
            if (cancellationToken.IsCancellationRequested) cancellationToken.ThrowIfCancellationRequested();
            // Provider errors may contain credentials or signed URLs: do not forward them to middleware logging.
            throw new AppException(ErrorCode.ProtectedDocumentUploadFailed);
        }
    }

    public async Task DeleteUncommittedAsync(string resourceReference, string ownerId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = ValidatedOptions();
        var publicId = GetOwnedPublicId(resourceReference, ownerId, options.CloudName);
        var client = Client(options);
        try
        {
            // DestroyAsync in this installed SDK has no cancellation parameter. Its common
            // API layer supports cancellation and uses the same signed destroy endpoint.
            var url = client.Api.ApiUrlV.ResourceType("raw").Action("destroy").BuildUrl();
            var parameters = new DeletionParams(publicId) { Type = "authenticated", ResourceType = ResourceType.Raw, Invalidate = true };
            var result = await client.Api.CallAndParseAsync<DeletionResult>(CloudinaryDotNet.HttpMethod.POST, url,
                parameters.ToParamsDictionary(),
                cancellationToken: cancellationToken);
            if (result.Error is not null || result.Result is not ("ok" or "not found"))
                throw new AppException(ErrorCode.ProtectedDocumentCleanupFailed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { throw new AppException(ErrorCode.ProtectedDocumentCleanupFailed); }
    }

    public Task<ProtectedDocumentAccess> CreateReadAccessAsync(
        string resourceReference, string ownerId, bool download, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var options = ValidatedOptions();
        var cloudName = options.CloudName;

        // Explicitly bound the configurable lifetime: never create indefinite access.
        if (options.CvAccessLifetimeSeconds is < 1 or > 900)
            throw new AppException(ErrorCode.ProtectedDocumentAccessConfigurationInvalid);

        var publicId = GetOwnedPublicId(resourceReference, ownerId, cloudName);
        var expiresAt = new DateTimeOffset(_clock.UtcNow).AddSeconds(options.CvAccessLifetimeSeconds).ToUnixTimeSeconds();
        var client = Client(options);

        // DownloadPrivate signs locally; it does not fetch the file or make it public.
        // Raw public IDs include their .pdf extension; do not append a format again.
        var url = client.DownloadPrivate(publicId, attachment: download, type: "authenticated",
            expiresAt: expiresAt, resourceType: "raw");

        return Task.FromResult(new ProtectedDocumentAccess(url, DateTimeOffset.FromUnixTimeSeconds(expiresAt).UtcDateTime));
    }

    private CloudinaryCvStorageOptions ValidatedOptions()
    {
        var options = _options.Value;
        if (!Regex.IsMatch(options.CloudName ?? string.Empty, @"\A[a-z0-9][a-z0-9_-]{0,99}\z") ||
            string.IsNullOrWhiteSpace(options.ApiKey) || string.IsNullOrWhiteSpace(options.ApiSecret))
            throw new AppException(ErrorCode.ProtectedDocumentStorageNotConfigured);
        return options;
    }

    private CloudinaryDotNet.Cloudinary Client(CloudinaryCvStorageOptions options)
    {
        var client = new CloudinaryDotNet.Cloudinary(new Account(options.CloudName, options.ApiKey, options.ApiSecret));
        client.Api.Secure = true;
        if (_httpClient is not null) client.Api.Client = _httpClient;
        return client;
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
