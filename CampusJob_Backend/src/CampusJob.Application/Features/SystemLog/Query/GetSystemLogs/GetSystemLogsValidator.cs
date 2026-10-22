using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.SystemLog.Query.GetSystemLogs;

public sealed class GetSystemLogsValidator
{
    public void Validate(GetSystemLogsQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new Dictionary<string, string[]>();

        if (query.Limit is < 1 or > 100)
            errors[nameof(query.Limit)] = ["Limit must be between 1 and 100."];

        if (query.AfterId is <= 0)
            errors[nameof(query.AfterId)] = ["AfterId must be greater than zero."];

        if (query.FromUtc.HasValue && query.ToUtcExclusive.HasValue &&
            query.FromUtc.Value >= query.ToUtcExclusive.Value)
        {
            errors[nameof(query.ToUtcExclusive)] =
                ["ToUtcExclusive must be later than FromUtc."];
        }

        if (query.Search?.Trim().Length > 255)
            errors[nameof(query.Search)] = ["Search must not exceed 255 characters."];

        if (query.EventType?.Trim().Length > 100)
            errors[nameof(query.EventType)] = ["EventType must not exceed 100 characters."];

        if (query.ActorUserId?.Trim().Length > 50)
            errors[nameof(query.ActorUserId)] = ["ActorUserId must not exceed 50 characters."];

        if (query.TraceId?.Trim().Length > 100)
            errors[nameof(query.TraceId)] = ["TraceId must not exceed 100 characters."];

        if (query.Category.HasValue && !Enum.IsDefined(query.Category.Value))
            errors[nameof(query.Category)] = ["Category is invalid."];

        if (query.Level.HasValue && !Enum.IsDefined(query.Level.Value))
            errors[nameof(query.Level)] = ["Level is invalid."];

        if (query.StatusCode.HasValue && query.StatusCode.Value is < 100 or > 599)
            errors[nameof(query.StatusCode)] = ["StatusCode must be between 100 and 599."];

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
