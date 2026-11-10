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

        if (notifier is not null)
        {
            foreach (var notice in reports.GetNotificationsForRealtime().Where(n => n.Id > 0))
            {
                try
                {
                    await notifier.SendNotificationToUserAsync(notice.UserId,
                        new CampusJob.Application.Features.Notifications.DTOs.RealtimeNotificationEvent(
                            $"notification:{notice.Id}", notice.Id, notice.NotificationType, notice.Title, notice.Content,
                            DateTime.SpecifyKind(notice.CreatedAtUtc, DateTimeKind.Utc), new { reportId = report.Id, status = status.ToString() }), cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch { /* The persisted inbox remains authoritative when realtime is unavailable. */ }
            }
        }
        return Result.Success();
    }
}
