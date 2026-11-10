using System.Text.RegularExpressions;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using Microsoft.Extensions.Configuration;

namespace CampusJob.Infrastructure.Integrations.Cloudinary;

public class CloudinaryFileStorage : IFileStorage
{
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".webm", ".mov", ".avi", ".mkv", ".m4v"
    };

    private readonly CloudinaryDotNet.Cloudinary? _cloudinary;
    private readonly string? _cloudName;

    public CloudinaryFileStorage()
    {
    }

    public CloudinaryFileStorage(IConfiguration? configuration, HttpClient? httpClient = null)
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
                _cloudName = cloudName;
                _cloudinary.Api.Secure = true;
                if (httpClient is not null)
                {
                    _cloudinary.Api.Client = httpClient;
                }
            }
        }
    }

    public async Task<string> UploadFileAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedFileName = (fileName ?? string.Empty).Replace('\\', '/').Trim('/');
        var normalizedContentType = contentType?.Trim() ?? string.Empty;
        var isVideo = IsVideoUpload(normalizedFileName, normalizedContentType);

        if (_cloudinary is null)
            throw new AppException(ErrorCode.MediaStorageNotConfigured);

        var leafName = Path.GetFileName(normalizedFileName);
        var publicId = Path.GetFileNameWithoutExtension(leafName);
        var folder = Path.GetDirectoryName(normalizedFileName)?.Replace('\\', '/').Trim('/');
        var normalizedFolder = string.IsNullOrWhiteSpace(folder) ? null : folder;

        try
        {
            UploadResult uploadResult;
            if (isVideo)
            {
                var videoParams = new VideoUploadParams
                {
                    File = new FileDescription(leafName, fileStream),
                    PublicId = publicId,
                    Folder = normalizedFolder,
                    Overwrite = true
                };
                uploadResult = await _cloudinary.UploadAsync(videoParams, cancellationToken);
            }
            else
            {
                var imageParams = new ImageUploadParams
                {
                    File = new FileDescription(leafName, fileStream),
                    PublicId = publicId,
                    Folder = normalizedFolder,
                    Overwrite = true
                };
                uploadResult = await _cloudinary.UploadAsync(imageParams, cancellationToken);
            }

            var url = uploadResult.SecureUrl?.ToString();
            if (uploadResult.Error is not null || !Uri.TryCreate(url, UriKind.Absolute, out var uploaded)
                || uploaded.Scheme != Uri.UriSchemeHttps || uploaded.Host != "res.cloudinary.com"
                || !uploaded.AbsolutePath.StartsWith($"/{_cloudName}/", StringComparison.Ordinal))
                throw new AppException(ErrorCode.MediaUploadFailed);
            return url!;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { throw new AppException(ErrorCode.MediaUploadFailed); }
    }

    public async Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(fileUrl))
            return;

        if (_cloudinary is null)
            throw new AppException(ErrorCode.MediaStorageNotConfigured);

        if (!Uri.TryCreate(fileUrl.Trim(), UriKind.Absolute, out var uri))
            return;
        // Never interpret a third-party URL as an asset in our configured cloud.
        if (uri.Scheme != Uri.UriSchemeHttps || uri.Host != "res.cloudinary.com" || !uri.IsDefaultPort
            || !string.IsNullOrEmpty(uri.UserInfo) || !uri.AbsolutePath.StartsWith($"/{_cloudName}/", StringComparison.Ordinal))
            return;

        if (!TryExtractAssetInfo(uri, out var publicId, out var resourceType))
            return;

        var resourceTypeName = resourceType == ResourceType.Video
            ? "video"
            : resourceType == ResourceType.Raw
                ? "raw"
                : "image";

        var url = _cloudinary.Api.ApiUrlV.ResourceType(resourceTypeName).Action("destroy").BuildUrl();
        var delParams = new DeletionParams(publicId)
        {
            ResourceType = resourceType,
            Invalidate = true
        };

        try
        {
            var result = await _cloudinary.Api.CallAndParseAsync<DeletionResult>(
                CloudinaryDotNet.HttpMethod.POST,
                url,
                delParams.ToParamsDictionary(),
                cancellationToken: cancellationToken);
            if (result.Error is not null || result.Result is not ("ok" or "not found"))
                throw new AppException(ErrorCode.MediaCleanupFailed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { throw new AppException(ErrorCode.MediaCleanupFailed); }
    }

    private static bool IsVideoUpload(string fileName, string contentType)
    {
        if (contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            return true;

        var ext = Path.GetExtension(fileName);
        return !string.IsNullOrWhiteSpace(ext) && VideoExtensions.Contains(ext);
    }

    private static bool TryExtractAssetInfo(Uri uri, out string publicId, out ResourceType resourceType)
    {
        publicId = string.Empty;
        resourceType = ResourceType.Image;

        var segments = uri.AbsolutePath
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.Length == 0)
            return false;

        var uploadIndex = -1;
        for (var i = 0; i < segments.Length; i++)
        {
            if (string.Equals(segments[i], "upload", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(segments[i], "authenticated", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(segments[i], "private", StringComparison.OrdinalIgnoreCase))
            {
                uploadIndex = i;
                break;
            }
        }

        if (uploadIndex > 0)
        {
            var typeSegment = segments[uploadIndex - 1];
            if (string.Equals(typeSegment, "video", StringComparison.OrdinalIgnoreCase))
                resourceType = ResourceType.Video;
            else if (string.Equals(typeSegment, "raw", StringComparison.OrdinalIgnoreCase))
                resourceType = ResourceType.Raw;
        }
        else if (IsVideoUpload(uri.AbsolutePath, string.Empty))
        {
            resourceType = ResourceType.Video;
        }

        string[] assetSegments;
        if (uploadIndex >= 0 && uploadIndex + 1 < segments.Length)
        {
            var afterUpload = segments[(uploadIndex + 1)..];
            var startIndex = 0;

            if (startIndex < afterUpload.Length &&
                afterUpload[startIndex].StartsWith("s--", StringComparison.OrdinalIgnoreCase) &&
                afterUpload[startIndex].EndsWith("--", StringComparison.Ordinal))
            {
                startIndex++;
            }

            for (var i = startIndex; i < afterUpload.Length - 1; i++)
            {
                if (Regex.IsMatch(afterUpload[i], @"\Av\d+\z"))
                {
                    startIndex = i + 1;
                    break;
                }
            }

            assetSegments = afterUpload[startIndex..];
        }
        else
        {
            assetSegments = [segments[^1]];
        }

        if (assetSegments.Length == 0)
            return false;

        var lastSegment = assetSegments[^1];
        var lastWithoutExt = resourceType == ResourceType.Raw
            ? lastSegment
            : Path.GetFileNameWithoutExtension(lastSegment);

        if (string.IsNullOrWhiteSpace(lastWithoutExt))
            return false;

        if (assetSegments.Length == 1)
        {
            publicId = lastWithoutExt;
        }
        else
        {
            publicId = string.Join("/", assetSegments[..^1]) + "/" + lastWithoutExt;
        }

        return !string.IsNullOrWhiteSpace(publicId);
    }
}
