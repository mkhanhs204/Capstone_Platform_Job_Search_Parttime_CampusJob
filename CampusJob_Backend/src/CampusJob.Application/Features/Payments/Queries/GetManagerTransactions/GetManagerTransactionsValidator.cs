using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Payments.Queries.GetManagerTransactions;

public class GetManagerTransactionsValidator
{
    public void Validate(GetManagerTransactionsQuery query)
    {
        var errors = new Dictionary<string, string[]>();

        if (query.PageNumber < 1)
        {
            errors[nameof(query.PageNumber)] = new[] { "Page number must be greater than or equal to 1." };
        }

        if (query.PageSize < 1 || query.PageSize > 100)
        {
            errors[nameof(query.PageSize)] = new[] { "Page size must be between 1 and 100." };
        }

        if (query.FromDateUtc.HasValue && query.ToDateUtc.HasValue && query.FromDateUtc.Value > query.ToDateUtc.Value)
        {
            errors[nameof(query.FromDateUtc)] = new[] { "FromDate must be less than or equal to ToDate." };
        }

        if (query.Search?.Trim().Length > 255)
        {
            errors[nameof(query.Search)] = new[] { "Search keyword must not exceed 255 characters." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
