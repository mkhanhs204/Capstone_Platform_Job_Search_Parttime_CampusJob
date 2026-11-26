using System.Net;
using System.Net.Sockets;
using CampusJob.Application.Abstractions.ExternalServices;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.Integrations.Gemini;

public sealed class HttpModerationImageFetcher(
    HttpClient httpClient,
    ILogger<HttpModerationImageFetcher> logger) : IModerationImageFetcher
{
    private const int MaxImageBytes = 5 * 1024 * 1024;

    public async Task<AiModerationImage?> FetchAsync(string imageUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)
            || !Uri.TryCreate(imageUrl.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrWhiteSpace(uri.Host))
        {
            return null;
        }

        if (!await IsPublicHostAsync(uri.Host, cancellationToken))
        {
            logger.LogWarning("Blocked non-public moderation image host: {Host}", uri.Host);
            return null;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Failed to fetch moderation image {Url}: HTTP {StatusCode}", imageUrl, (int)response.StatusCode);
                return null;
            }

            if (response.Content.Headers.ContentLength is > MaxImageBytes)
            {
                logger.LogWarning("Moderation image exceeds max size ({Length} bytes): {Url}", response.Content.Headers.ContentLength, imageUrl);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var buffer = new MemoryStream();
            var chunk = new byte[16 * 1024];
            int total = 0;
            int read;
            while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
            {
                total += read;
                if (total > MaxImageBytes)
                {
                    logger.LogWarning("Moderation image stream exceeded max size: {Url}", imageUrl);
                    return null;
                }
                buffer.Write(chunk, 0, read);
            }

            var bytes = buffer.ToArray();
            var mimeType = DetectMimeType(bytes, response.Content.Headers.ContentType?.MediaType);
            if (mimeType is null)
            {
                logger.LogWarning("Moderation image has unsupported format: {Url}", imageUrl);
                return null;
            }

            return new AiModerationImage(bytes, mimeType);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
                throw;
            logger.LogWarning(ex, "Unable to fetch moderation image from {Url}", imageUrl);
            return null;
        }
    }

    private static string? DetectMimeType(ReadOnlySpan<byte> bytes, string? headerContentType)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return "image/jpeg";
        if (bytes.Length >= 8 && bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return "image/png";
        if (bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8))
            return "image/webp";
        if (bytes.Length >= 6 && (bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8)))
            return "image/gif";

        var normalized = (headerContentType ?? string.Empty).Trim().ToLowerInvariant();
        return normalized is "image/jpeg" or "image/png" or "image/webp" or "image/gif" ? normalized : null;
    }

    private static async Task<bool> IsPublicHostAsync(string host, CancellationToken cancellationToken)
    {
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            return false;

        if (IPAddress.TryParse(host, out var directIp))
            return IsPublicIp(directIp);

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
            return addresses.Length > 0 && addresses.All(IsPublicIp);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsPublicIp(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        if (IPAddress.IsLoopback(ip))
            return false;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            if (b[0] == 10) return false;
            if (b[0] == 127) return false;
            if (b[0] == 169 && b[1] == 254) return false;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return false;
            if (b[0] == 192 && b[1] == 168) return false;
            if (b[0] == 0) return false;
            return true;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast)
                return false;
            var b = ip.GetAddressBytes();
            if ((b[0] & 0xFE) == 0xFC) return false; // Unique local fc00::/7
        }

        return true;
    }
}
