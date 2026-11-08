using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Data.Common;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Common.Logging;

public sealed record AuditMetadata(string? ActorId = null, string? ActorName = null, string? IpAddress = null,
    string? TraceId = null, string? Method = null, string? Path = null, string Source = "Application", string? Reason = null);

public static class AuditLog
{
    private static readonly AsyncLocal<AuditMetadata?> Ambient = new();
    private static readonly JsonSerializerOptions JsonOptions = new() { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
    private static readonly Regex Credentials = new(@"(?i)(bearer\s+)[a-z0-9._~+/=-]+|((?:password|pwd|secret|api[_-]?key|access[_-]?token|refresh[_-]?token|otp(?:code)?|signature)\s*[=:]\s*)[^\s,;]+", RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));
    public static AuditMetadata? Current => Ambient.Value;
    public static IDisposable Begin(AuditMetadata metadata)
    {
        var previous = Ambient.Value;
        Ambient.Value = metadata;
        return new Scope(() => Ambient.Value = previous);
    }

    public static SystemLog Create(string eventType, string message, object? details = null,
        SystemLogCategory category = SystemLogCategory.System, SystemLogLevel level = SystemLogLevel.Information,
        Exception? exception = null, AuditMetadata? metadata = null)
    {
        var context = metadata ?? Current ?? new();
        var json = new JsonObject { ["data"] = details is null ? null : JsonSerializer.SerializeToNode(details, JsonOptions), ["ipAddress"] = context.IpAddress, ["reason"] = context.Reason };
        if (exception is not null)
        {
            json["exceptionType"] = exception.GetType().FullName;
            // Messages, Data and ToString() can contain SQL parameters or credentials.
            json["stackTrace"] = exception.StackTrace;
            json["innerExceptionType"] = exception.InnerException?.GetType().FullName;
            for (var current = exception; current is not null; current = current.InnerException)
                if (current is DbException database)
                {
                    json["databaseErrorCode"] = database.ErrorCode;
                    if (database.GetType().GetProperty("Number")?.GetValue(database) is int number) json["providerErrorNumber"] = number;
                    break;
                }
        }
        return Sanitize(new SystemLog
        {
            EventType = eventType, Message = message, Category = category, Level = level,
            ActorUserId = context.ActorId, ActorDisplayName = context.ActorName, Source = context.Source,
            TraceId = context.TraceId, RequestMethod = context.Method, RequestPath = context.Path,
            DetailsJson = json.ToJsonString(), CreatedAtUtc = DateTime.UtcNow
        });
    }

    public static SystemLog Sanitize(SystemLog log)
    {
        log.EventType = Limit(log.EventType, 100) ?? "SYSTEM_EVENT";
        log.Message = Limit(log.Message, 1000) ?? string.Empty;
        log.ActorUserId = Limit(log.ActorUserId, 50); log.ActorDisplayName = Limit(log.ActorDisplayName, 255);
        log.Source = Limit(log.Source, 150); log.TraceId = Limit(log.TraceId, 100);
        log.RequestMethod = Limit(log.RequestMethod, 10);
        log.RequestPath = Limit(log.RequestPath?.Split('?', '#')[0], 2048);
        if (log.StatusCode is < 100 or > 599) log.StatusCode = null;
        if (log.DurationMilliseconds < 0) log.DurationMilliseconds = null;
        if (!string.IsNullOrWhiteSpace(log.DetailsJson))
        {
            try
            {
                var node = JsonNode.Parse(log.DetailsJson);
                Clean(node, 0);
                var json = node?.ToJsonString();
                log.DetailsJson = json?.Length > 32000 ? new JsonObject { ["truncated"] = true }.ToJsonString() : json;
            }
            catch (JsonException) { log.DetailsJson = "{\"unstructuredDetailsOmitted\":true}"; }
        }
        return log;
    }

    private static void Clean(JsonNode? node, int depth)
    {
        if (node is JsonObject obj)
            foreach (var key in obj.Select(pair => pair.Key).ToArray())
            {
                var normalized = key.Replace("_", "").Replace("-", "").ToLowerInvariant();
                if (new[] { "password", "token", "secret", "apikey", "authorization", "cookie", "otp", "signature", "payload", "connectionstring", "htmlbody" }.Any(normalized.Contains)) obj[key] = "[REDACTED]";
                else if (depth > 8) obj[key] = "[TRUNCATED]";
                else if (obj[key] is JsonValue scalar && scalar.TryGetValue<string>(out var text)) obj[key] = Limit(text, key == "stackTrace" ? 12000 : 2000);
                else Clean(obj[key], depth + 1);
            }
        else if (node is JsonArray array)
        {
            while (array.Count > 50) array.RemoveAt(array.Count - 1);
            for (var index = 0; index < array.Count; index++)
                if (array[index] is JsonValue value && value.TryGetValue<string>(out var text)) array[index] = Limit(text, 2000);
                else if (depth <= 8) Clean(array[index], depth + 1);
                else array[index] = "[TRUNCATED]";
        }
    }

    private static string? Limit(string? text, int limit)
    {
        if (text is null) return null;
        try { text = Credentials.Replace(text, match => match.Groups[1].Success ? match.Groups[1].Value + "[REDACTED]" : match.Groups[2].Value + "[REDACTED]"); }
        catch (RegexMatchTimeoutException) { return "[REDACTED]"; }
        return text.Length > limit ? text[..limit] : text;
    }
    private sealed class Scope(Action restore) : IDisposable { public void Dispose() => restore(); }
}
