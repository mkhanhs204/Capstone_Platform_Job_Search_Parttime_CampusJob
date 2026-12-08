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

        if (input.Type == ReportTargetType.Review)
        {
            if (long.TryParse(input.TargetId, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var reviewId) &&
                !await reports.IsReviewSubjectAsync(reviewId, currentUserId, cancellationToken))
            {
                throw new AppException(ErrorCode.ReviewReportForbidden);
            }

            if (await reports.HasUserReportedTargetAsync(input.Type, input.TargetId, currentUserId, cancellationToken))
                throw new AppException(ErrorCode.ReviewReportAlreadyExists);
        }

        var report = new ReportEntity
        {
            ReporterId = currentUserId,
            TargetType = input.Type,
            TargetId = input.TargetId,
            Reason = input.Reason,
            EvidenceImagesJson = ReportEvidenceSerializer.Serialize(input.EvidenceImageUrls)
        };
        await reports.CreateReportAsync(report, cancellationToken);
        var managerIds = await reports.NotifyManagersNewReportAsync(report, cancellationToken);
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
                            DateTime.SpecifyKind(notice.CreatedAtUtc, DateTimeKind.Utc), new { reportId = report.Id, type = report.TargetType.ToString() }), cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch { /* The persisted inbox remains authoritative when realtime is unavailable. */ }
            }
        }
        return Result<long>.Success(report.Id);
    }
}
