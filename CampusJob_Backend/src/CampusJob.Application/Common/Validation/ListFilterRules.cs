using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;

namespace CampusJob.Application.Common.Validation;

internal static class ListFilterRules
{
    public static void Validate(ListFilters filters, ErrorCode error)
    {
        if (filters.Search?.Trim().Length > 200 ||
            (filters.FromDateUtc.HasValue && filters.ToDateUtc.HasValue &&
             filters.FromDateUtc.Value > filters.ToDateUtc.Value))
            throw new AppException(error);
    }

    public static bool InvalidId(string? id) =>
        id is not null && (string.IsNullOrWhiteSpace(id) || id.Trim().Length > 50);
}
