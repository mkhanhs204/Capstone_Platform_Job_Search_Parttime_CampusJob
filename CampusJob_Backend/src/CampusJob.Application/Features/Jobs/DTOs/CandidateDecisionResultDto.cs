using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.DTOs
{
    public record CandidateDecisionResultDto
    {
        public long ApplicationId { get; init; }
        public long JobId { get; init; }
        public long? JobTimeSlotId { get; init; }
        public long? JobRecurringShiftId { get; init; }
        public string? RecurringShiftName { get; init; }
        public string JobSeekerId { get; init; } = string.Empty;
        public ApplicationStatus PreviousStatus { get; init; }
        public ApplicationStatus CurrentStatus { get; init; }
        public string? StatusReason { get; init; }
        public DateTime? OfferedAtUtc { get; init; }
        public DateTime? OfferExpiresAtUtc { get; init; }
        public DateTime? CompletedAtUtc { get; init; }
        public DateTime UpdatedAtUtc { get; init; }
        public int ShiftVacancies { get; init; }
        public int ShiftConfirmedCount { get; init; }
        public int ShiftActiveOfferedCount { get; init; }
        public int ShiftAvailableVacancies { get; init; }
        public string Message { get; init; } = string.Empty;
    }
}
