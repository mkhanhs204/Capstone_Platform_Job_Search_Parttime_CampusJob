using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using ReportEntity = CampusJob.Domain.Entities.Report;

namespace CampusJob.Application.Features.Report.Commands.CreateReport;

public sealed class CreateReportHandler(
    IReportRepository reports, IUnitOfWork unitOfWork, CreateReportCommandValidator validator)
{
    public async Task<Result<long>> HandleAsync(CreateReportCommand command, string currentUserId,
        CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        var input = validator.Validate(command);
        if (!await reports.TargetExistsAsync(input.Type, input.TargetId, cancellationToken))
            throw new AppException(ErrorCode.ReportTargetNotFound);

        var report = new ReportEntity
        {
            ReporterId = currentUserId,
            TargetType = input.Type,
            TargetId = input.TargetId,
            Reason = input.Reason
        };
        await reports.CreateReportAsync(report, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<long>.Success(report.Id);
    }
}
