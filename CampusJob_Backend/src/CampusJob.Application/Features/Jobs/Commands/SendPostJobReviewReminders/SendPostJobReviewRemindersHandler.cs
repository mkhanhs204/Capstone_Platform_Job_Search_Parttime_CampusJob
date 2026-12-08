using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Reviews;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.SendPostJobReviewReminders
{
    public class SendPostJobReviewRemindersHandler
    {
        private readonly IApplicationRepository _applicationRepository;
        private readonly IUnitOfWork _unitOfWork;
        public SendPostJobReviewRemindersHandler(
            IApplicationRepository applicationRepository,
            IUnitOfWork unitOfWork)
        {
            _applicationRepository = applicationRepository;
            _unitOfWork = unitOfWork;
        }

        public async Task<Result<int>> HandleAsync(CancellationToken cancellationToken = default)
        {
            var nowUtc = DateTime.UtcNow;
            var pendingApplications = await _applicationRepository
                .GetCompletedApplicationsPendingReviewReminderAsync(nowUtc, 50, cancellationToken);
            if (pendingApplications.Count == 0)
                return Result<int>.Success(0);
            var sentCount = 0;
            foreach (var app in pendingApplications)
            {
                var job = app.Job;
                if (job is null || string.IsNullOrWhiteSpace(job.RecruiterId))
                    continue;
                if (!CandidateReviewPolicy.IsReviewEligible(job.JobType, job.IsRemote) ||
                    !CandidateReviewPolicy.IsWithinSubmissionWindow(app.CompletedAtUtc, nowUtc))
                    continue;

                var recruiterId = job.RecruiterId;
                var candidateName = app.JobSeeker?.User?.FullName
                    ?? app.JobSeeker?.User?.Username
                    ?? app.JobSeekerId;
                var jobTitle = job.Title ?? $"Job #{app.JobId}";
                var notification = new Notification
                {
                    UserId = recruiterId,
                    NotificationType = "POST_JOB_REVIEW_REMINDER",
                    Title = "Nhắc nhở đánh giá ứng viên sau khi hoàn thành",
                    Content = $"Ứng viên '{candidateName}' đã hoàn thành công việc '{jobTitle}'. Bạn có 14 ngày để chấm sao và gửi nhận xét đánh giá ứng viên.",
                    IsRead = false,
                    CreatedAtUtc = nowUtc
                };
                var outbox = new NotificationOutbox
                {
                    EventKey = $"REVIEW_REMINDER:{app.Id}",
                    EventType = "POST_JOB_REVIEW_REMINDER",
                    RecipientUserId = recruiterId,
                    ApplicationId = app.Id,
                    Payload = JsonSerializer.Serialize(new
                    {
                        applicationId = app.Id,
                        jobId = app.JobId,
                        jobTimeSlotId = app.JobTimeSlotId,
                        jobRecurringShiftId = app.JobRecurringShiftId,
                        jobSeekerId = app.JobSeekerId
                    }),
                    DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
                sentCount++;
            }
            if (sentCount > 0)
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            return Result<int>.Success(sentCount);
        }
    }
}
