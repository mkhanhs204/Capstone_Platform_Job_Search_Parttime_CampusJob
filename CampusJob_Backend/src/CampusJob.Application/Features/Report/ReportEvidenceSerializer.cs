using System.Text.Json;

namespace CampusJob.Application.Features.Report;

public static class ReportEvidenceSerializer
{
    public const int MaxEvidenceImages = 1;
    public const int MaxImageUrlLength = 2048;

    public static string? Serialize(IReadOnlyList<string>? urls) =>
        urls is null || urls.Count == 0 ? null : JsonSerializer.Serialize(urls);

    public static IReadOnlyList<string> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Array.Empty<string>();

        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(json);
            if (parsed is null || parsed.Count == 0)
                return Array.Empty<string>();

            return parsed
                .Where(url => !string.IsNullOrWhiteSpace(url))
                .Select(url => url.Trim())
                .ToArray();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }
}
