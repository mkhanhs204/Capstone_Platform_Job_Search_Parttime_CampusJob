using CampusJob.Application.Abstractions.ExternalServices;
using Microsoft.Extensions.Options;

namespace CampusJob.Infrastructure.Integrations.Cloudinary;

public sealed class CloudinaryCandidateDocumentReader(
    HttpClient httpClient,
    IProtectedDocumentStorage protectedStorage,
    IOptions<CloudinaryCvStorageOptions> options)
    : ICandidateDocumentReader
{
    private readonly string _cloudName = options.Value.CloudName;

    private const int MaxCvBytes = 5 * 1024 * 1024;
    private const int MaxImageBytes = 3 * 1024 * 1024;

    public async Task<CandidateDocument> ReadCvAsync(
        string resourceReference,
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceReference);
        ArgumentException.ThrowIfNullOrWhiteSpace(jobSeekerId);

        var access = await protectedStorage.CreateReadAccessAsync(
            resourceReference,
            jobSeekerId,
            download: false,
            cancellationToken: cancellationToken);

        var uri = ValidateStorageUrl(access.Url, isPrivateCv: true);

        return await DownloadAsync(
            uri,
            sourceId: "cv",
            maxBytes: MaxCvBytes,
            expectPdf: true,
            cancellationToken: cancellationToken);
    }

    public async Task<CandidateDocument> ReadPortfolioImageAsync(
        long mediaId,
        string mediaUrl,
        CancellationToken cancellationToken = default)
    {
        if (mediaId <= 0)
            throw new ArgumentOutOfRangeException(nameof(mediaId));

        var uri = ValidateStorageUrl(mediaUrl, isPrivateCv: false);

        return await DownloadAsync(
            uri,
            sourceId: $"portfolio:{mediaId}:image",
            maxBytes: MaxImageBytes,
            expectPdf: false,
            cancellationToken: cancellationToken);
    }

    private Uri ValidateStorageUrl(string url, bool isPrivateCv)
    {
        if (string.IsNullOrWhiteSpace(_cloudName))
            throw new InvalidOperationException(
                "Cloudinary chưa được cấu hình.");

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !uri.IsDefaultPort ||
            !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new InvalidDataException(
                "URL tài liệu không hợp lệ.");
        }

        var expectedHost = isPrivateCv
            ? "api.cloudinary.com"
            : "res.cloudinary.com";

        var validHost = string.Equals(
            uri.Host,
            expectedHost,
            StringComparison.OrdinalIgnoreCase);

        var validPath = isPrivateCv
            ? string.Equals(
                uri.AbsolutePath,
                $"/v1_1/{_cloudName}/raw/download",
                StringComparison.Ordinal)
            : uri.AbsolutePath.StartsWith(
                $"/{_cloudName}/image/upload/",
                StringComparison.Ordinal);

        if (!validHost || !validPath)
        {
            throw new InvalidDataException(
                "Tài liệu không thuộc storage được phép.");
        }

        return uri;
    }

    private async Task<CandidateDocument> DownloadAsync(
        Uri uri,
        string sourceId,
        int maxBytes,
        bool expectPdf,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource
            .CreateLinkedTokenSource(cancellationToken);

        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        var token = timeout.Token;

        using var request = new HttpRequestMessage(
            HttpMethod.Get, uri);

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            token);

        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength is long length &&
            length > maxBytes)
        {
            throw new InvalidDataException(
                "Tài liệu vượt quá dung lượng cho phép.");
        }

        await using var stream =
            await response.Content.ReadAsStreamAsync(token);

        using var output = new MemoryStream();

        var buffer = new byte[81920];

        while (true)
        {
            var bytesRead = await stream.ReadAsync(
                buffer.AsMemory(), token);

            if (bytesRead == 0)
                break;

            if (output.Length + bytesRead > maxBytes)
            {
                throw new InvalidDataException(
                    "Tài liệu vượt quá dung lượng cho phép.");
            }

            await output.WriteAsync(
                buffer.AsMemory(0, bytesRead), token);
        }

        var content = output.ToArray();
        var mimeType = DetectMimeType(content);

        var validMimeType = expectPdf
            ? mimeType == "application/pdf"
            : mimeType is "image/jpeg" or "image/png";

        if (!validMimeType)
        {
            throw new InvalidDataException(
                "Định dạng tài liệu chưa được hỗ trợ.");
        }

        return new CandidateDocument(
            sourceId,
            mimeType,
            content);
    }

    private static string DetectMimeType(byte[] content)
    {
        var bytes = content.AsSpan();

        if (bytes.StartsWith(
            new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D }))
        {
            return "application/pdf";
        }

        if (bytes.StartsWith(
            new byte[] { 0xFF, 0xD8, 0xFF }))
        {
            return "image/jpeg";
        }

        if (bytes.StartsWith(
            new byte[]
            {
                0x89, 0x50, 0x4E, 0x47,
                0x0D, 0x0A, 0x1A, 0x0A
            }))
        {
            return "image/png";
        }

        return "application/octet-stream";
    }
}