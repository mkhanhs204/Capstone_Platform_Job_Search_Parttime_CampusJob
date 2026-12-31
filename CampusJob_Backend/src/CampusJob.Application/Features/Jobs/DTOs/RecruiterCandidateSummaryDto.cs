using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.DTOs
{
    public record RecruiterCandidateSummaryDto
    {
        public long ApplicationId { get; init; }
        public long JobId { get; init; }
        public long? JobTimeSlotId { get; init; }
        public long? JobRecurringShiftId { get; init; }
        public string? RecurringShiftName { get; init; }
        public string? RecurringDaysOfWeek { get; init; }
        public JobType JobType { get; init; } = JobType.SpecificShift;
        public DateOnly WorkDate { get; init; }
        public TimeSpan StartTime { get; init; }
        public TimeSpan EndTime { get; init; }
        public DateTime? Deadline { get; init; }
        public DateTime? WorkStartsAtUtc { get; init; }
        public DateTime? WorkEndsAtUtc { get; init; }
        public DateTime? FirstShiftEndsAtUtc { get; init; }

        // Thong ke suc chua ca lam
        public int ShiftVacancies { get; init; }
        public int ShiftConfirmedCount { get; init; }
        public int ShiftActiveOfferedCount { get; init; }
        
        // Thong tin ung vien
        public string JobSeekerId { get; init; } = string.Empty;
        public string FullName { get; init; } = string.Empty;
        public string? Email { get; init; }
        public string? PhoneNumber { get; init; }
        public string? AvatarUrl { get; init; }
        public IReadOnlyList<string> Skills { get; init; } = Array.Empty<string>();
        
        // Lich su lam viec va uy tin
        public double? AverageRating { get; init; }
        public int TotalReviewsCount { get; init; }
        public int CompletedShiftsCount { get; init; }
        public int NoShowCount { get; init; }

        // Trang thai don ung tuyen va thoi han Offer
        public ApplicationStatus Status { get; init; }
        public string? StatusReason { get; init; }
        public bool HasCvSnapshot { get; init; }
        public DateTime AppliedAtUtc { get; init; }
        public DateTime? OfferedAtUtc { get; init; }
        public DateTime? OfferExpiresAtUtc { get; init; }
        public DateTime? ConfirmedAtUtc { get; init; }
        public DateTime? CompletedAtUtc { get; init; }

        // Ai Screening
        public string AiScreeningStatus { get; init; } = "NOT_REQUIRED";
        public decimal? AiMatchPercentage { get; init; }
        public string? AiScreeningRecommendation { get; init; }
        public int MatchedCriteriaCount { get; init; }
        public int TotalCriteriaCount { get; init; }
        public IReadOnlyList<CandidateCriterionBadgeDto> CriteriaResults { get; init; } = Array.Empty<CandidateCriterionBadgeDto>();

        public bool HasReview { get; init; }
        public bool IsRemote { get; init; }
        public bool IsReviewEligible { get; init; }
        public DateTime? ReviewDeadlineUtc { get; init; }
        public bool CanSubmitReview { get; init; }
    }

    public record CandidateCriterionBadgeDto
    {
        public long CriterionId { get; init; }
        public string CriterionName { get; init; } = string.Empty;
        public bool IsRequired { get; init; }
        public string MatchStatus { get; init; } = "UNPROCESSED";
        /// <summary>AI, SYSTEM or RECRUITER, the same as on the candidate detail.</summary>
        public string EvaluatedBy { get; init; } = "AI";
    }
}
