using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Validation;

namespace CampusJob.Application.Features.Report.Queries.GetReports;

public sealed class GetReportsValidator
{
    public void Validate(GetReportsQuery query)
    {
        if (query.Limit < 1 || query.Limit > 50 || query.AfterId is <= 0)
            throw new AppException(ErrorCode.ReportPaginationInvalid);
        if (query.Status.HasValue && !Enum.IsDefined(query.Status.Value))
            throw new AppException(ErrorCode.ReportStatusInvalid);
        if (query.TargetType.HasValue && !Enum.IsDefined(query.TargetType.Value))
            throw new AppException(ErrorCode.ReportTargetTypeInvalid);

        ListFilterRules.Validate(query, ErrorCode.ReportFilterInvalid);
        if (ListFilterRules.InvalidId(query.ReporterId) || ListFilterRules.InvalidId(query.TargetId))
            throw new AppException(ErrorCode.ReportFilterInvalid);
    }
}
