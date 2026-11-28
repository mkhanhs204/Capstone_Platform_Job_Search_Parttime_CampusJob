using System.Net;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.ExternalServices;

namespace CampusJob.Application.Features.Community;

public sealed record PostImageExtractionResult(
    IReadOnlyList<string> RemoteImageUrls,
    IReadOnlyList<AiModerationImage> InlineImages,
    bool HasUnreadableImageReference)
{
    public int TotalImageCount => RemoteImageUrls.Count + InlineImages.Count;
}

public static partial class CommunityPostImageExtractor
{
    public const int MaxImagesPerPost = 5;
    private const int MaxInlineImageBytes = 5 * 1024 * 1024;

    [GeneratedRegex(@"<img\b[^>]*?\bsrc\s*=\s*(?:""(?<url>[^""]+)""|'(?<url>[^']+)'|(?<url>[^\s>]+))", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HtmlImgSrcRegex();

    [GeneratedRegex(@"!\[[^\]]*\]\((?<url>[^)\s]+)(?:\s+""[^""]*"")?\)", RegexOptions.IgnoreCase)]
    private static partial Regex MarkdownImgRegex();

    [GeneratedRegex(@"https?://[^\s""'<>]+?(?:\.(?:jpg|jpeg|png|webp|gif)(?:\?[^\s""'<>]*)?|/image/upload/[^\s""'<>]+)", RegexOptions.IgnoreCase)]
    private static partial Regex PlainImageUrlRegex();

    [GeneratedRegex(@"^data:(?<mime>image/(?:jpeg|jpg|png|webp|gif));base64,(?<data>[A-Za-z0-9+/=\s]+)$", RegexOptions.IgnoreCase)]
    private static partial Regex DataUriImageRegex();

    public static PostImageExtractionResult Extract(string? content, int maxImages = MaxImagesPerPost)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return new PostImageExtractionResult(Array.Empty<string>(), Array.Empty<AiModerationImage>(), false);
        }

        var remoteUrls = new List<string>();
        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var inlineImages = new List<AiModerationImage>();
        var hasUnreadable = false;

        void TryAddCandidate(string rawCandidate, bool fromExplicitImageTag)
        {
            var decoded = WebUtility.HtmlDecode(rawCandidate).Trim();
            if (string.IsNullOrWhiteSpace(decoded))
                return;

            if (decoded.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                if (inlineImages.Count + remoteUrls.Count >= maxImages)
                    return;

                var parsed = TryParseDataUriImage(decoded);
                if (parsed is not null)
                {
                    inlineImages.Add(parsed);
                }
                else
                {
                    hasUnreadable = true;
                }
                return;
            }

            if (Uri.TryCreate(decoded, UriKind.Absolute, out var uri))
            {
                if (uri.Scheme == Uri.UriSchemeHttps)
                {
                    if (seenUrls.Add(decoded) && inlineImages.Count + remoteUrls.Count < maxImages)
                    {
                        remoteUrls.Add(decoded);
                    }
                }
                else if (fromExplicitImageTag)
                {
                    // Ảnh chèn qua http:// hoặc scheme không an toàn không thể tải kiểm duyệt an toàn -> fail-closed
                    hasUnreadable = true;
                }
            }
            else if (fromExplicitImageTag)
            {
                hasUnreadable = true;
            }
        }

        foreach (Match match in HtmlImgSrcRegex().Matches(content))
        {
            TryAddCandidate(match.Groups["url"].Value, fromExplicitImageTag: true);
        }

        foreach (Match match in MarkdownImgRegex().Matches(content))
        {
            TryAddCandidate(match.Groups["url"].Value, fromExplicitImageTag: true);
        }

        foreach (Match match in PlainImageUrlRegex().Matches(content))
        {
            TryAddCandidate(match.Value, fromExplicitImageTag: false);
        }

        return new PostImageExtractionResult(remoteUrls, inlineImages, hasUnreadable);
    }

    public static IReadOnlyList<string> ExtractImageUrls(string? content, int maxImages = 10)
    {
        if (string.IsNullOrWhiteSpace(content))
            return Array.Empty<string>();

        var urls = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void TryAdd(string raw)
        {
            var decoded = WebUtility.HtmlDecode(raw).Trim();
            if (string.IsNullOrWhiteSpace(decoded))
                return;

            if (Uri.TryCreate(decoded, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                && seen.Add(decoded)
                && urls.Count < maxImages)
            {
                urls.Add(decoded);
            }
        }

        foreach (Match match in HtmlImgSrcRegex().Matches(content))
            TryAdd(match.Groups["url"].Value);

        foreach (Match match in MarkdownImgRegex().Matches(content))
            TryAdd(match.Groups["url"].Value);

        return urls;
    }

    private static AiModerationImage? TryParseDataUriImage(string dataUri)
    {
        var match = DataUriImageRegex().Match(dataUri);
        if (!match.Success)
            return null;

        var rawMime = match.Groups["mime"].Value.ToLowerInvariant();
        var base64 = match.Groups["data"].Value.Trim();
        if (base64.Length > (MaxInlineImageBytes * 4 / 3) + 64)
            return null;

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(base64);
        }
        catch (FormatException)
        {
            return null;
        }

        if (bytes.Length == 0 || bytes.Length > MaxInlineImageBytes)
            return null;

        var detectedMime = DetectImageMimeType(bytes);
        if (detectedMime is null)
            return null;

        var normalizedDeclared = rawMime == "image/jpg" ? "image/jpeg" : rawMime;
        if (!string.Equals(detectedMime, normalizedDeclared, StringComparison.OrdinalIgnoreCase))
            return null;

        return new AiModerationImage(bytes, detectedMime);
    }

    public static string? DetectImageMimeType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return "image/jpeg";
        if (bytes.Length >= 8 && bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return "image/png";
        if (bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8))
            return "image/webp";
        if (bytes.Length >= 6 && (bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8)))
            return "image/gif";
        return null;
    }
}
