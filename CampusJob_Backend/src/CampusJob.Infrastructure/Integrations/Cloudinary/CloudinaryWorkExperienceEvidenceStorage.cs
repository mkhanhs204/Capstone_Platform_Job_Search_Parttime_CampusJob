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

public sealed class CloudinaryWorkExperienceEvidenceStorage(IOptions<CloudinaryCvStorageOptions> options, IClock clock,
    HttpClient httpClient, ILogger<CloudinaryWorkExperienceEvidenceStorage> logger) : IWorkExperienceEvidenceStorage
{
    public async Task<string> UploadAsync(Stream content, string format, string owner, long experienceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var config = Config();
        if (format is not ("jpg" or "png" or "webp") || experienceId <= 0 || string.IsNullOrWhiteSpace(owner))
            throw new AppException(ErrorCode.WorkExperienceEvidenceFormatInvalid);
        var publicId = Prefix(owner, experienceId) + Guid.NewGuid().ToString("N");
        var reference = $"https://res.cloudinary.com/{config.CloudName}/image/authenticated/{publicId}.{format}";
        try
        {
            // Cloudinary decodes the image; never accept a public upload URL as the persisted reference.
            var result = await Client(config).UploadAsync(new ImageUploadParams
            {
                File = new FileDescription("evidence." + format, content), PublicId = publicId, Format = format,
                Type = "authenticated", Overwrite = false, UseFilename = false, UniqueFilename = false
            }, cancellationToken);
            if (result.Error is not null || result.PublicId != publicId || result.Type != "authenticated" ||
                result.ResourceType != "image" || result.Format != format || result.Bytes <= 0)
                throw new AppException(ErrorCode.MediaUploadFailed);
            return reference;
        }
        catch
        {
            using var recovery = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try { await DeleteAsync(reference, owner, experienceId, recovery.Token); }
            catch { logger.LogWarning("Failed evidence upload requires storage reconciliation."); }
            cancellationToken.ThrowIfCancellationRequested();
            throw new AppException(ErrorCode.MediaUploadFailed);
        }
    }

    public async Task DeleteAsync(string reference, string owner, long experienceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var config = Config(); var (publicId, _) = Parse(reference, owner, experienceId, config.CloudName);
        var client = Client(config);
        try
        {
            var url = client.Api.ApiUrlV.ResourceType("image").Action("destroy").BuildUrl();
            var parameters = new DeletionParams(publicId) { Type = "authenticated", ResourceType = ResourceType.Image, Invalidate = true };
            var result = await client.Api.CallAndParseAsync<DeletionResult>(CloudinaryDotNet.HttpMethod.POST, url,
                parameters.ToParamsDictionary(), cancellationToken: cancellationToken);
            if (result.Error is not null || result.Result is not ("ok" or "not found")) throw new AppException(ErrorCode.MediaCleanupFailed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { throw new AppException(ErrorCode.MediaCleanupFailed); }
    }

    public Task<ProtectedDocumentAccess> CreateReadAccessAsync(string reference, string owner, long experienceId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var config = Config(); var (publicId, format) = Parse(reference, owner, experienceId, config.CloudName);
        var expires = new DateTimeOffset(clock.UtcNow).AddMinutes(5).ToUnixTimeSeconds();
        var url = Client(config).DownloadPrivate(publicId, format: format, attachment: false,
            type: "authenticated", expiresAt: expires, resourceType: "image");
        return Task.FromResult(new ProtectedDocumentAccess(url, DateTimeOffset.FromUnixTimeSeconds(expires).UtcDateTime));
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
        client.Api.Secure = true; client.Api.Client = httpClient; return client;
    }
    private static string Prefix(string owner, long id) => "campusjob/work-experience-evidence/" +
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(owner))).ToLowerInvariant() + "/" + id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/";
    private static (string Id, string Format) Parse(string reference, string owner, long id, string cloud)
    {
        if (string.IsNullOrWhiteSpace(owner) || id <= 0) throw new AppException(ErrorCode.WorkExperienceEvidenceReferenceInvalid);
        var prefix = Prefix(owner, id);
        var urlPrefix = $"https://res.cloudinary.com/{cloud}/image/authenticated/{prefix}";
        if (reference is null || reference.Length > 500 || !reference.StartsWith(urlPrefix, StringComparison.Ordinal))
            throw new AppException(ErrorCode.WorkExperienceEvidenceReferenceInvalid);
        var file = reference[urlPrefix.Length..];
        if (!Regex.IsMatch(file, @"\A[a-f0-9]{32}\.(jpg|png|webp)\z")) throw new AppException(ErrorCode.WorkExperienceEvidenceReferenceInvalid);
        var dot = file.LastIndexOf('.'); return (prefix + file[..dot], file[(dot + 1)..]);
    }
}
