using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs
{
    public class ExpireOverdueJobsHandler
    {
        private readonly IJobRepository _jobRepository;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IApplicationRepository? _applicationRepository;

        public ExpireOverdueJobsHandler(
            IJobRepository jobRepository,
            IUnitOfWork unitOfWork,
            IApplicationRepository? applicationRepository = null)
        {
            _jobRepository = jobRepository;
            _unitOfWork = unitOfWork;
            _applicationRepository = applicationRepository;
        }

        public async Task<Result<int>>HandleAsync (CancellationToken cancellationToken = default)
        {
            var nowUtc = DateTime.UtcNow;
            var overdueJobs = await _jobRepository.GetOverdueOpenJobsAsync(nowUtc, cancellationToken);

            if (overdueJobs.Count == 0)
                return Result<int>.Success(0);

            foreach (var job in overdueJobs)
            {
                if (job.Status == JobStatus.Open)
                {
                    job.Status = JobStatus.Expired;

                    if (_applicationRepository is not null && !string.IsNullOrWhiteSpace(job.RecruiterId))
                    {
                        await _applicationRepository.AddNotificationWithOutboxAsync(
                            new Notification
                            {
                                UserId = job.RecruiterId,
                                NotificationType = "JOB_EXPIRED",
                                Title = "Tin tuyển dụng đã hết hạn nhận hồ sơ",
                                Content = $"Tin tuyển dụng '{job.Title}' đã tự động chuyển sang trạng thái hết hạn do quá hạn nhận hồ sơ.",
                                IsRead = false,
                                CreatedAtUtc = nowUtc
                            },
                            new NotificationOutbox
                            {
                                EventKey = $"JOB_EXPIRED:{job.Id}:{nowUtc:yyyyMMddHHmmss}",
                                EventType = "JOB_EXPIRED",
                                RecipientUserId = job.RecruiterId,
                                Payload = JsonSerializer.Serialize(new { jobId = job.Id, title = job.Title, expiredAtUtc = job.ExpiredAtUtc }),
                                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                                CreatedAtUtc = nowUtc
                            },
                            cancellationToken);
                    }
                }
            }
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Result<int>.Success(overdueJobs.Count);
        }
    }
}
