using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.Cloudinary;

public sealed class CloudinaryRecruiterVerificationDocumentStorage(
    IOptions<CloudinaryCvStorageOptions> options,
    IClock clock,
    HttpClient httpClient,
    ILogger<CloudinaryRecruiterVerificationDocumentStorage> logger) : IRecruiterVerificationDocumentStorage
{
    public async Task<string> UploadAsync(
        Stream content,
        string format,
        string recruiterId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var config = Config();
        if (format is not ("jpg" or "png" or "webp" or "pdf") || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.RecruiterVerificationDocumentFormatInvalid);

        var isPdf = format == "pdf";
        var prefix = Prefix(recruiterId);
        var fileId = Guid.NewGuid().ToString("N");
        var publicId = isPdf ? $"{prefix}{fileId}.pdf" : $"{prefix}{fileId}";
        var resourceSegment = isPdf ? "raw" : "image";
        var reference = isPdf
            ? $"https://res.cloudinary.com/{config.CloudName}/raw/authenticated/{publicId}"
            : $"https://res.cloudinary.com/{config.CloudName}/image/authenticated/{publicId}.{format}";

        try
        {
            var client = Client(config);
            if (isPdf)
            {
                var length = content.CanSeek ? content.Length : -1;
                var result = await client.UploadAsync(new RawUploadParams
                {
                    File = new FileDescription("verification.pdf", content),
                    PublicId = publicId,
                    Type = "authenticated",
                    Overwrite = false,
                    UseFilename = false,
                    UniqueFilename = false
                }, "raw", cancellationToken);

                if (result.Error is not null || result.PublicId != publicId ||
                    result.Type != "authenticated" || result.ResourceType != "raw" ||
                    (length > 0 && result.Bytes != length))
                    throw new AppException(ErrorCode.MediaUploadFailed);
            }
            else
            {
                var result = await client.UploadAsync(new ImageUploadParams
                {
                    File = new FileDescription($"verification.{format}", content),
                    PublicId = publicId,
                    Format = format,
                    Type = "authenticated",
                    Overwrite = false,
                    UseFilename = false,
                    UniqueFilename = false
                }, cancellationToken);

                if (result.Error is not null || result.PublicId != publicId ||
                    result.Type != "authenticated" || result.ResourceType != "image" ||
                    result.Format != format || result.Bytes <= 0)
                    throw new AppException(ErrorCode.MediaUploadFailed);
            }

            return reference;
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await DeleteUncommittedAsync(reference, recruiterId, recovery.Token); }
            catch { logger.LogWarning("Failed verification document upload ({ResourceSegment}) requires cleanup.", resourceSegment); }
            cancellationToken.ThrowIfCancellationRequested();
            throw new AppException(ErrorCode.MediaUploadFailed);
        }
    }

    public async Task DeleteUncommittedAsync(
        string reference,
        string recruiterId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var config = Config();
        var (publicId, _, isPdf) = Parse(reference, recruiterId, config.CloudName);
        var client = Client(config);
        try
        {
            var resourceType = isPdf ? "raw" : "image";
            var url = client.Api.ApiUrlV.ResourceType(resourceType).Action("destroy").BuildUrl();
            var parameters = new DeletionParams(publicId)
            {
                Type = "authenticated",
                ResourceType = isPdf ? ResourceType.Raw : ResourceType.Image,
                Invalidate = true
            };
            var result = await client.Api.CallAndParseAsync<DeletionResult>(
                CloudinaryDotNet.HttpMethod.POST,
                url,
                parameters.ToParamsDictionary(),
                cancellationToken: cancellationToken);
            if (result.Error is not null || result.Result is not ("ok" or "not found"))
                throw new AppException(ErrorCode.MediaCleanupFailed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { throw new AppException(ErrorCode.MediaCleanupFailed); }
    }

    public Task<ProtectedDocumentAccess> CreateReadAccessAsync(
        string reference,
        string recruiterId,
        bool download,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var config = Config();
        var (publicId, format, isPdf) = Parse(reference, recruiterId, config.CloudName);
        var expires = new DateTimeOffset(clock.UtcNow).AddMinutes(10).ToUnixTimeSeconds();
        var url = Client(config).DownloadPrivate(
            publicId,
            format: isPdf ? string.Empty : format,
            attachment: download,
            type: "authenticated",
            expiresAt: expires,
            resourceType: isPdf ? "raw" : "image");

        return Task.FromResult(new ProtectedDocumentAccess(
            url,
            DateTimeOffset.FromUnixTimeSeconds(expires).UtcDateTime));
    }

    private CloudinaryCvStorageOptions Config()
    {
        var config = options.Value;
        if (!Regex.IsMatch(config.CloudName ?? "", @"\A[a-z0-9][a-z0-9_-]{0,99}\z") ||
            string.IsNullOrWhiteSpace(config.ApiKey) || string.IsNullOrWhiteSpace(config.ApiSecret))
            throw new AppException(ErrorCode.MediaStorageNotConfigured);
        return config;
    }

    private CloudinaryDotNet.Cloudinary Client(CloudinaryCvStorageOptions config)
    {
        var client = new CloudinaryDotNet.Cloudinary(new Account(config.CloudName, config.ApiKey, config.ApiSecret));
        client.Api.Secure = true;
        client.Api.Client = httpClient;
        return client;
    }

    private static string Prefix(string recruiterId) =>
        "campusjob/recruiter-verification/" +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(recruiterId))).ToLowerInvariant() + "/";

    private static (string PublicId, string Format, bool IsPdf) Parse(string reference, string recruiterId, string cloud)
    {
        if (string.IsNullOrWhiteSpace(recruiterId) || string.IsNullOrWhiteSpace(reference) || reference.Length > 500)
            throw new AppException(ErrorCode.RecruiterVerificationDocumentNotFound);

        var prefix = Prefix(recruiterId);
        var rawUrlPrefix = $"https://res.cloudinary.com/{cloud}/raw/authenticated/{prefix}";
        var imgUrlPrefix = $"https://res.cloudinary.com/{cloud}/image/authenticated/{prefix}";

        if (reference.StartsWith(rawUrlPrefix, StringComparison.Ordinal))
        {
            var file = reference[rawUrlPrefix.Length..];
            if (!Regex.IsMatch(file, @"\A[a-f0-9]{32}\.pdf\z"))
                throw new AppException(ErrorCode.RecruiterVerificationDocumentNotFound);
            return (prefix + file, "pdf", true);
        }

        if (reference.StartsWith(imgUrlPrefix, StringComparison.Ordinal))
        {
            var file = reference[imgUrlPrefix.Length..];
            if (!Regex.IsMatch(file, @"\A[a-f0-9]{32}\.(jpg|png|webp)\z"))
                throw new AppException(ErrorCode.RecruiterVerificationDocumentNotFound);
            var dot = file.LastIndexOf('.');
            return (prefix + file[..dot], file[(dot + 1)..], false);
        }

        throw new AppException(ErrorCode.RecruiterVerificationDocumentNotFound);
    }
}
