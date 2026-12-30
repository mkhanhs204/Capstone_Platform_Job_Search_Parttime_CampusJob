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

        var uri = ValidateStorageUrl(access.Url);

        return await DownloadAsync(uri, cancellationToken);
    }

    private Uri ValidateStorageUrl(string url)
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

        if (!string.Equals(uri.Host, "api.cloudinary.com", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.AbsolutePath, $"/v1_1/{_cloudName}/raw/download", StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                "Tài liệu không thuộc storage được phép.");
        }

        return uri;
    }

    private async Task<CandidateDocument> DownloadAsync(
        Uri uri,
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
            length > MaxCvBytes)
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

            if (output.Length + bytesRead > MaxCvBytes)
            {
                throw new InvalidDataException(
                    "Tài liệu vượt quá dung lượng cho phép.");
            }

            await output.WriteAsync(
                buffer.AsMemory(0, bytesRead), token);
        }

        var content = output.ToArray();
        if (!content.AsSpan().StartsWith("%PDF-"u8))
        {
            throw new InvalidDataException(
                "Định dạng tài liệu chưa được hỗ trợ.");
        }

        return new CandidateDocument("cv", "application/pdf", content);
    }
}
