using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Reviews;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.SubmitCandidateReview
{
    public class SubmitCandidateReviewHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IJobRepository _jobRepository;
        private readonly IApplicationRepository _applicationRepository;
        private readonly IReviewRepository _reviewRepository;
        private readonly IUnitOfWork _unitOfWork;
        public SubmitCandidateReviewHandler(
            ICurrentUser currentUser,
            IJobRepository jobRepository,
            IApplicationRepository applicationRepository,
            IReviewRepository reviewRepository,
            IUnitOfWork unitOfWork)
        {
            _currentUser = currentUser;
            _jobRepository = jobRepository;
            _applicationRepository = applicationRepository;
            _reviewRepository = reviewRepository;
            _unitOfWork = unitOfWork;
        }
        public async Task<Result<CandidateApplicationReviewDto>> HandleAsync(
            SubmitCandidateReviewCommand command,
            CancellationToken cancellationToken = default)
        {
            var recruiterId = _currentUser.UserId;
            if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
                throw new AppException(ErrorCode.AuthenticationRequired);

            JobPostingValidationRules.EnsurePositiveJobAndApplicationId(command.JobId, command.ApplicationId);

            // Rangting 1 den 5, Cmt < 1000 ki tu
            if (command.Rating is < 1 or > 5)
                throw new AppException(ErrorCode.ReviewRatingInvalid);
            var normalizedComment = string.IsNullOrWhiteSpace(command.Comment)
                ? null
                : command.Comment.Trim();
            if (normalizedComment is { Length: > 1000 })
                throw new AppException(ErrorCode.ReviewCommentTooLong);

            var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
            if (job is null)
                throw new AppException(ErrorCode.JobNotFound);
            if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
                throw new AppException(ErrorCode.JobForbidden);

            if (!CandidateReviewPolicy.IsReviewEligible(job.JobType, job.IsRemote))
                throw new AppException(ErrorCode.ReviewNotSupportedForOfflineShift);

            var application = await _applicationRepository.GetApplicationWithShiftAsync(
                command.JobId, command.ApplicationId, cancellationToken);
            if (application is null)
                throw new AppException(ErrorCode.ApplicationNotFound);
            // Bat buoc trang thai COMPLETED moi duoc Rating va Comment
            if (application.Status != ApplicationStatus.Completed)
                throw new AppException(ErrorCode.ReviewRequiresCompletedApplication);

            var nowUtc = DateTime.UtcNow;
            if (!CandidateReviewPolicy.IsWithinSubmissionWindow(application.CompletedAtUtc, nowUtc))
                throw new AppException(ErrorCode.ReviewSubmissionWindowExpired);

            // Moi Application chi duoc 1 lan danh gia
            if (application.Review is not null ||
            await _reviewRepository.ExistsByApplicationIdAsync(application.Id, cancellationToken))
            {
                throw new AppException(ErrorCode.ReviewAlreadySubmitted);
            }
            await _unitOfWork.BeginTransactionAsync(cancellationToken);

            try
            {
                var review = new Review
                {
                    ApplicationId = application.Id,
                    RecruiterId = recruiterId,
                    JobSeekerId = application.JobSeekerId,
                    Rating = (sbyte)command.Rating,
                    Comment = normalizedComment,
                    IsHidden = false,
                    CreatedAtUtc = nowUtc
                };
                await _reviewRepository.AddAsync(review, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                var notification = new Notification
                {
                    UserId = application.JobSeekerId,
                    NotificationType = "CANDIDATE_REVIEW_RECEIVED",
                    Title = "Bạn nhận được đánh giá mới từ Nhà tuyển dụng!",
                    Content = $"Nhà tuyển dụng đã đánh giá {command.Rating}/5 sao cho công việc '{job.Title}'.",
                    IsRead = false,
                    CreatedAtUtc = nowUtc
                };
                var outbox = new NotificationOutbox
                {
                    EventKey = $"REVIEW_CREATED:{application.Id}",
                    EventType = "CANDIDATE_REVIEW_RECEIVED",
                    RecipientUserId = application.JobSeekerId,
                    ApplicationId = application.Id,
                    Payload = JsonSerializer.Serialize(new
                    {
                        reviewId = review.Id,
                        applicationId = application.Id,
                        jobId = job.Id,
                        rating = command.Rating
                    }),
                    DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);
                return Result<CandidateApplicationReviewDto>.Success(
                    new CandidateApplicationReviewDto(review.Id, review.Rating, review.Comment, review.CreatedAtUtc, review.IsHidden));
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(cancellationToken);
                throw;
            }
        }
    }
}
