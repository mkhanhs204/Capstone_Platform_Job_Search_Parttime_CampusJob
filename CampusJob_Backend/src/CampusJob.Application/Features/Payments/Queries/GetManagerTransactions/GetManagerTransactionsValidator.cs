using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Payments.Queries.GetManagerTransactions;

public class GetManagerTransactionsValidator
{
    public void Validate(GetManagerTransactionsQuery query)
    {
        var errors = new Dictionary<string, string[]>();

        if (query.PageNumber < 1)
        {
            errors[nameof(query.PageNumber)] = new[] { "Số trang phải lớn hơn hoặc bằng 1." };
        }

        if (query.PageSize < 1 || query.PageSize > 100)
        {
            errors[nameof(query.PageSize)] = new[] { "Kích thước trang phải nằm trong khoảng từ 1 đến 100." };
        }

        if (query.FromDateUtc.HasValue && query.ToDateUtc.HasValue && query.FromDateUtc.Value > query.ToDateUtc.Value)
        {
            errors[nameof(query.FromDateUtc)] = new[] { "Ngày bắt đầu không được lớn hơn ngày kết thúc." };
        }

        if (query.Search?.Trim().Length > 255)
        {
            errors[nameof(query.Search)] = new[] { "Từ khóa tìm kiếm không được vượt quá 255 ký tự." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
