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

        if (query.PageNumber.HasValue && query.PageNumber.Value < 1)
            errors[nameof(query.PageNumber)] = ["PageNumber must be greater than or equal to 1."];

        if (query.PageSize.HasValue && query.PageSize.Value is < 1 or > 100)
            errors[nameof(query.PageSize)] = ["PageSize must be between 1 and 100."];

        if (query.FromUtc.HasValue && query.ToUtc.HasValue &&
            query.FromUtc.Value >= query.ToUtc.Value)
        {
            errors[nameof(query.ToUtc)] =
                ["ToUtc must be later than FromUtc."];
        }

        if (query.Search?.Trim().Length > 255)
            errors[nameof(query.Search)] = ["Search must not exceed 255 characters."];

        if (query.EventType?.Trim().Length > 100)
            errors[nameof(query.EventType)] = ["EventType must not exceed 100 characters."];

        if (query.Category.HasValue && !Enum.IsDefined(query.Category.Value))
            errors[nameof(query.Category)] = ["Category is invalid."];

        if (query.Level.HasValue && !Enum.IsDefined(query.Level.Value))
            errors[nameof(query.Level)] = ["Level is invalid."];

        if (!string.IsNullOrWhiteSpace(query.SortDir))
        {
            var sort = query.SortDir.Trim().ToLowerInvariant();
            if (sort is not ("asc" or "desc"))
                errors[nameof(query.SortDir)] = ["SortDir must be 'asc' or 'desc'."];
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
