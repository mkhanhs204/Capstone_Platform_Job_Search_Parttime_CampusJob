using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Moderation.DTOs;
    public record ModerationDto
    {
        public JobType JobType { get; init; }
        public bool IsRemote { get; init; }
        public DateTime? Deadline { get; init; }
        public int Vacancies { get; init; }
        public SalaryType SalaryType { get; init; }
        public string? CoverImageUrl { get; init; }
        public IReadOnlyList<ModerationRecurringShiftDto> RecurringShifts { get; init; } = [];
        public long Id { get; init; }
        public string RecruiterId { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string? Requirements { get; init; }
        public string Address { get; init; } = string.Empty;
        public decimal? Salary { get; init; }
        public JobStatus Status { get; init; }
        public bool IsHidden { get; init; }
        public JobAiModerationStatus AiModerationStatus { get; init; }
        public string? AiModerationResultJson { get; init; }
        public JobManagerModerationStatus ManagerModerationStatus { get; init; }
        public Guid Version { get; init; }
        public DateTime CreatedAtUtc { get; init; }
        public DateTime? ExpiredAtUtc { get; init; }
    }

public sealed record ModerationRecurringShiftDto(long Id, string ShiftName, string DaysOfWeek, DateOnly StartDate, DateOnly EndDate, TimeSpan StartTime, TimeSpan EndTime, int Vacancies);
