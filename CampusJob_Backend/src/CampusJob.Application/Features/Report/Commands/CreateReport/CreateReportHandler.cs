using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Domain.Enums;
using ReportEntity = CampusJob.Domain.Entities.Report;

namespace CampusJob.Application.Features.Report.Commands.CreateReport;

public sealed class CreateReportHandler(
    IReportRepository reports,
    IUnitOfWork unitOfWork,
    CreateReportCommandValidator validator,
    IRealtimeNotifier? notifier = null)
{
    public async Task<Result<long>> HandleAsync(CreateReportCommand command, string currentUserId,
        CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        var input = validator.Validate(command);
        if (!await reports.TargetExistsAsync(input.Type, input.TargetId, cancellationToken))
            throw new AppException(ErrorCode.ReportTargetNotFound);

        if (await reports.IsTargetOwnedByUserAsync(input.Type, input.TargetId, currentUserId, cancellationToken))
            throw new AppException(ErrorCode.CannotReportOwnContent);

        var report = new ReportEntity
        {
            ReporterId = currentUserId,
            TargetType = input.Type,
            TargetId = input.TargetId,
            Reason = input.Reason
        };
        await reports.CreateReportAsync(report, cancellationToken);
        var managerIds = await reports.NotifyManagersNewReportAsync(report, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (notifier != null && managerIds.Count > 0)
        {
            var targetName = input.Type switch
            {
                ReportTargetType.Post => "bài viết",
                ReportTargetType.Comment => "bình luận",
                ReportTargetType.Job => "tin tuyển dụng",
                ReportTargetType.User => "người dùng",
                ReportTargetType.Review => "đánh giá",
                _ => "nội dung"
            };
            var title = "Báo cáo vi phạm mới";
            var message = $"Có báo cáo vi phạm mới về {targetName}: \"{input.Reason}\".";
            foreach (var mgrId in managerIds)
            {
                try
                {
                    await notifier.SendNotificationToUserAsync(
                        mgrId,
                        title,
                        message,
                        new { reportId = report.Id, type = input.Type.ToString() },
                        cancellationToken);
                }
                catch
                {
                    // Ignore transient realtime delivery failure
                }
            }
        }

        return Result<long>.Success(report.Id);
    }
}
