using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Realtime;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Report.Commands.UpdateReportStatus;

public sealed class UpdateReportStatusHandler(
    IReportRepository reports,
    IUnitOfWork unitOfWork,
    UpdateReportStatusValidator validator,
    IRealtimeNotifier? notifier = null)
{
    public async Task<Result> HandleAsync(long reportId, UpdateReportStatusCommand command,
        string currentUserId, bool canManage, CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        if (!canManage)
            throw new AppException(ErrorCode.ReportForbidden);
        var status = validator.Validate(command);
        var report = await reports.GetByIdAsync(reportId, cancellationToken)
            ?? throw new AppException(ErrorCode.ReportNotFound);
        report.Status = status;

        var managerNote = command.Reason?.Trim();
        var actionNote = command.Action?.Trim();

        var notifiedUserIds = await reports.NotifyReportResolvedAsync(
            report, status, currentUserId, managerNote, actionNote, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (notifier != null && notifiedUserIds.Count > 0)
        {
            var targetName = report.TargetType switch
            {
                ReportTargetType.Post => "bài viết",
                ReportTargetType.Comment => "bình luận",
                ReportTargetType.Job => "tin tuyển dụng",
                ReportTargetType.User => "người dùng",
                ReportTargetType.Review => "đánh giá",
                _ => "nội dung"
            };

            var isRejected = status == ReportStatus.Rejected;
            var title = isRejected ? "Kết quả xử lý báo cáo vi phạm" : "Báo cáo vi phạm đã được xử lý";
            var message = isRejected
                ? (!string.IsNullOrWhiteSpace(managerNote)
                    ? $"Báo cáo vi phạm về {targetName} đã được xem xét và từ chối. Căn cứ: \"{managerNote}\"."
                    : $"Báo cáo vi phạm về {targetName} đã được xem xét và từ chối vì không vi phạm tiêu chuẩn cộng đồng.")
                : (!string.IsNullOrWhiteSpace(managerNote)
                    ? $"Báo cáo vi phạm về {targetName} đã được tiếp nhận và xử lý. Căn cứ: \"{managerNote}\"."
                    : $"Báo cáo vi phạm về {targetName} đã được xử lý hoàn tất.");

            foreach (var uid in notifiedUserIds)
            {
                try
                {
                    await notifier.SendNotificationToUserAsync(
                        uid,
                        title,
                        message,
                        new { reportId = report.Id, status = status.ToString() },
                        cancellationToken);
                }
                catch
                {
                    // Ignore transient realtime delivery failure
                }
            }
        }

        return Result.Success();
    }
}
