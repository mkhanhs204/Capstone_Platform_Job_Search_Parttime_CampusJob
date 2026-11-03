using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Applications;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.SendJobOffer;

public class SendJobOfferHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public SendJobOfferHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IApplicationRepository applicationRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CandidateDecisionResultDto>> HandleAsync(
        SendJobOfferCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId)) 
            throw new AppException(ErrorCode.AuthenticationRequired);

        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        var application = await _applicationRepository.GetApplicationWithShiftAsync(
            command.JobId, command.ApplicationId, cancellationToken);
        if (application is null)
            throw new AppException(ErrorCode.ApplicationNotFound);

        // Chi cho phep gui Offer khi trang thai don la PENDING
        if (application.Status != ApplicationStatus.Pending)
            throw new AppException(ErrorCode.ApplicationInvalidStateTransition);

        var shift = application.JobTimeSlot ?? throw new AppException(ErrorCode.JobShiftNotFound);
        var nowUtc = DateTime.UtcNow;
        var shiftStartUtc = VietnamTimeHelper.GetShiftStartUtc(shift);

        if (nowUtc >= shiftStartUtc)
            throw new AppException(ErrorCode.ShiftAlreadyStartedCannotOffer);

        var (confirmedCount, activeOfferedCount, availableVacancies) = shift.GetCapacityStats(nowUtc);
        if (availableVacancies <= 0)
            throw new AppException(ErrorCode.ShiftVacanciesFull);

        // Tinh han pha hoi Offer = Min(nowUtc + 12h, shiftStartUtc)
        var twelveHoursLaterUtc = nowUtc.AddHours(12);
        var offerExpiresAtUtc = twelveHoursLaterUtc < shiftStartUtc ? twelveHoursLaterUtc : shiftStartUtc;

        var previousStatus = application.Status;
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            ApplicationTransitions.Apply(application, ApplicationStatus.Offered, nowUtc);
            application.OfferedAtUtc = nowUtc;
            application.OfferExpiresAtUtc = offerExpiresAtUtc;
            application.StatusReason = "RECRUITER_SENT_OFFER";
            application.UpdatedAtUtc = nowUtc;

            await _applicationRepository.UpdateAsync(application, cancellationToken);

            // Ghi lich su trang thai
            var history = new ApplicationStatusHistory
            {
                ApplicationId = application.Id,
                ActorUserId = recruiterId,
                OldStatus = "PENDING",
                NewStatus = "OFFERED",
                ReasonCode = "RECRUITER_SENT_OFFER",
                Details = $"Job offer issued. Expires at {offerExpiresAtUtc:O} UTC.",
                CreatedAtUtc = nowUtc
            };
            await _applicationRepository.AddStatusHistoryAsync(history, cancellationToken);

            // Ghi Notification va NotificationOutbox
            var notification = new Notification
            {
                UserId = application.JobSeekerId,
                NotificationType = "JOB_OFFER_RECEIVED",
                Title = "Bạn nhận được lời mời nhận việc mới!",
                Content = $"Nhà tuyển dụng đã gửi lời mời nhận việc cho công việc '{job.Title}' (Ca ngày {shift.WorkDate:yyyy-MM-dd} {shift.StartTime:hh\\:mm}-{shift.EndTime:hh\\:mm}). Vui lòng xác nhận trước khi hết hạn.",
                IsRead = false,
                CreatedAtUtc = nowUtc
            };

            var outbox = new NotificationOutbox
            {
                EventKey = $"APP_STATUS:{application.Id}:OFFERED",
                EventType = "APPLICATION_OFFERED",
                RecipientUserId = application.JobSeekerId,
                ApplicationId = application.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    applicationId = application.Id,
                    jobId = job.Id,
                    jobTimeSlotId = shift.Id,
                    newStatus = "OFFERED",
                    offerExpiresAtUtc
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                CreatedAtUtc = nowUtc
            };

            await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            var (_, newActiveOffered, remainingVacancies) = shift.GetCapacityStats(nowUtc);

            return Result<CandidateDecisionResultDto>.Success(new CandidateDecisionResultDto
            {
                ApplicationId = application.Id,
                JobId = job.Id,
                JobTimeSlotId = shift.Id,
                JobSeekerId = application.JobSeekerId,
                PreviousStatus = previousStatus,
                CurrentStatus = application.Status,
                StatusReason = application.StatusReason,
                OfferedAtUtc = application.OfferedAtUtc,
                OfferExpiresAtUtc = application.OfferExpiresAtUtc,
                UpdatedAtUtc = application.UpdatedAtUtc,
                ShiftVacancies = shift.Vacancies,
                ShiftConfirmedCount = confirmedCount,
                ShiftActiveOfferedCount = newActiveOffered,
                ShiftAvailableVacancies = remainingVacancies,
                Message = "Job offer sent successfully. One shift vacancy is temporarily reserved until the offer expires or is answered."
            });
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
