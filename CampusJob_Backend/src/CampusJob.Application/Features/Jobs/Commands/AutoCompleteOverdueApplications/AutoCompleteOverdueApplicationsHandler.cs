using System.Text.Json;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;

public class AutoCompleteOverdueApplicationsHandler
{
    public static readonly TimeSpan AutoCompleteAfterShiftEnd = TimeSpan.FromHours(72);

    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AutoCompleteOverdueApplicationsHandler(
        IApplicationRepository applicationRepository,
        IUnitOfWork unitOfWork)
    {
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<int>> HandleAsync(
        int batchSize = 50,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var shiftEndedBeforeUtc = nowUtc.Subtract(AutoCompleteAfterShiftEnd);

        // Lay cac don CONFIRMED co ca lam viec da ket thuc tu 72 gio truoc tro len
        var overdueApplications = await _applicationRepository
            .GetConfirmedApplicationsOverdueForCompletionAsync(shiftEndedBeforeUtc, batchSize, cancellationToken);

        if (overdueApplications.Count == 0)
            return Result<int>.Success(0);

        var completedCount = 0;

        foreach (var app in overdueApplications)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (app.Status != ApplicationStatus.Confirmed || app.JobTimeSlot is null)
                continue;

            var shift = app.JobTimeSlot;
            var shiftEndUtc = VietnamTimeHelper.GetShiftEndUtc(shift);

            // Kiem tra du 72 gio ke tu khi ca lam ket thuc
            if (nowUtc < shiftEndUtc.Add(AutoCompleteAfterShiftEnd))
                continue;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                app.ChangeStatus(ApplicationStatus.Completed);
                app.CompletedAtUtc = nowUtc;
                app.StatusReason = "AUTO_COMPLETED_AFTER_72H";
                app.UpdatedAtUtc = nowUtc;

                await _applicationRepository.UpdateAsync(app, cancellationToken);

                var history = new ApplicationStatusHistory
                {
                    ApplicationId = app.Id,
                    ActorUserId = null,
                    OldStatus = "CONFIRMED",
                    NewStatus = "COMPLETED",
                    ReasonCode = "AUTO_COMPLETED_AFTER_72H",
                    Details = "System automatically marked the work shift as completed after 72 hours elapsed since shift end without recruiter action.",
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddStatusHistoryAsync(history, cancellationToken);

                var jobTitle = !string.IsNullOrWhiteSpace(app.Job?.Title)
                    ? app.Job!.Title
                    : $"Job #{app.JobId}";

                var notification = new Notification
                {
                    UserId = app.JobSeekerId,
                    NotificationType = "SHIFT_COMPLETED",
                    Title = "Tự động xác nhận hoàn thành ca làm việc",
                    Content = $"Ca làm việc cho công việc '{jobTitle}' (Ngày {shift.WorkDate:yyyy-MM-dd}) đã tự động được xác nhận hoàn thành sau 72 giờ.",
                    IsRead = false,
                    CreatedAtUtc = nowUtc
                };

                var outbox = new NotificationOutbox
                {
                    EventKey = $"APP_STATUS:{app.Id}:COMPLETED",
                    EventType = "APPLICATION_COMPLETED",
                    RecipientUserId = app.JobSeekerId,
                    ApplicationId = app.Id,
                    Payload = JsonSerializer.Serialize(new
                    {
                        applicationId = app.Id,
                        jobId = app.JobId,
                        jobTimeSlotId = shift.Id,
                        newStatus = "COMPLETED",
                        completedAtUtc = nowUtc,
                        autoCompleted = true
                    }),
                    DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                    CreatedAtUtc = nowUtc
                };

                await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);
                completedCount++;
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                throw;
            }
        }

        return Result<int>.Success(completedCount);
    }
}
