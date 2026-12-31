using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.DTOs
{
    public record CandidateSkillItemDto(
         long SkillId,
         string SkillName,
         ProficiencyLevel? ProficiencyLevel
        );
    public record CandidatePortfolioItemDto(
        long Id,
        PortfolioMediaType MediaType,
        string MediaUrl,
        string? Caption,
        int DisplayOrder
        );
    public record CandidateCriterionEvaluationDto(
        long CriterionId,
        string CriterionName,
        string CriterionValue,
        bool IsRequired,
        CriteriaMatchStatus? MatchStatus,
        string? AiReason,
        DateTime? EvaluatedAtUtc,
        decimal? MatchPercentage = null,
        decimal? WeightPercentage = null,
        string EvaluatedBy = "AI"
        );
    public record ApplicationStatusHistoryItemDto(
        long Id,
        string? OldStatus,
        string NewStatus,
        string? ReasonCode,
        string? Details,
        string? ActorUserId,
        DateTime CreatedAtUtc
        );
    public record CandidateApplicationReviewDto(
        long ReviewId,
        int Rating,
        string? Comment,
        DateTime CreatedAtUtc,
        bool IsHidden = false
        );
    public record RecruiterCandidateDetailDto
    {
        // Thong tin ung tuyen & ca lam
        public long ApplicationId { get; init; }
        public long JobId { get; init; }
        public string JobTitle { get; init; } = string.Empty;
        public JobStatus JobStatus { get; init; } = JobStatus.Open;
        public bool CanSendOffer { get; init; } = true;
        public long? JobTimeSlotId { get; init; }
        public long? JobRecurringShiftId { get; init; }
        public string? RecurringShiftName { get; init; }
        public string? RecurringDaysOfWeek { get; init; }
        public DateOnly? RecurringStartDate { get; init; }
        public DateOnly? RecurringEndDate { get; init; }
        public DateTime? WorkStartsAtUtc { get; init; }
        public DateTime? WorkEndsAtUtc { get; init; }
        public DateTime? FirstShiftEndsAtUtc { get; init; }
        public JobType JobType { get; init; } = JobType.SpecificShift;
        public DateTime? Deadline { get; init; }
        public bool IsRemote { get; init; }
        public DateOnly WorkDate { get; init; }
        public TimeSpan StartTime { get; init; }
        public TimeSpan EndTime { get; init; }
        public int ShiftVacancies { get; init; }
        public int ShiftConfirmedCount { get; init; }
        public int ShiftActiveOfferedCount { get; init; }
        public ApplicationStatus Status { get; init; }
        public string? StatusReason { get; init; }
        public string? CoverLetter { get; init; }
        public string? CvSnapshotUrl { get; init; }
        public DateTime AppliedAtUtc { get; init; }
        public DateTime? OfferedAtUtc { get; init; }
        public DateTime? OfferExpiresAtUtc { get; init; }
        public DateTime? RespondedAtUtc { get; init; }
        public DateTime? ConfirmedAtUtc { get; init; }
        public DateTime? CompletedAtUtc { get; init; }
        // Thong tin ung vien
        public string JobSeekerId { get; init; } = string.Empty;
        public string FullName { get; init; } = string.Empty;
        public string? Email { get; init; }
        public string? PhoneNumber { get; init; }
        public Gender? Gender { get; init; }
        public DateOnly? DateOfBirth { get; init; }
        public string? AvatarUrl { get; init; }
        public string? Address { get; init; }
        public string? SelfIntroduction { get; init; }
        // Uy tin va thong ke
        public double? AverageRating { get; init; }
        public int TotalReviewsCount { get; init; }
        public int CompletedShiftsCount { get; init; }
        public int NoShowCount { get; init; }
        // Ki nang , Portfolio, Review
        public IReadOnlyList<CandidateSkillItemDto> Skills { get; init; } = Array.Empty<CandidateSkillItemDto>();
        public IReadOnlyList<CandidatePortfolioItemDto> PortfolioMedia { get; init; } = Array.Empty<CandidatePortfolioItemDto>();
        public IReadOnlyList<CampusJob.Application.Features.JobSeekers.DTOs.ProfileWorkExperienceDto> WorkExperiences { get; init; }
            = Array.Empty<CampusJob.Application.Features.JobSeekers.DTOs.ProfileWorkExperienceDto>();
        public string AiScreeningStatus { get; init; } = "NOT_REQUIRED";
        public decimal? AiMatchPercentage { get; init; }
        public string? AiScreeningRecommendation { get; init; }

        /// <summary>Why the status is MANUAL_REVIEW: CV_UNREADABLE, CV_UNAVAILABLE or PERSONAL_DATA_DETECTED.</summary>
        public string? AiManualReviewReason { get; init; }
        /// <summary>False when the applicant did not allow AI screening, so it cannot be run again.</summary>
        public bool HasAiConsent { get; init; }
        public IReadOnlyList<CandidateCriterionEvaluationDto> CriteriaEvaluations { get; init; } = Array.Empty<CandidateCriterionEvaluationDto>();
        public IReadOnlyList<ApplicationStatusHistoryItemDto> StatusHistory { get; init; } = Array.Empty<ApplicationStatusHistoryItemDto>();
        public CandidateApplicationReviewDto? Review { get; init; }
        public bool IsReviewEligible { get; init; }
        public DateTime? ReviewDeadlineUtc { get; init; }
        public bool CanSubmitReview { get; init; }
    }
}
