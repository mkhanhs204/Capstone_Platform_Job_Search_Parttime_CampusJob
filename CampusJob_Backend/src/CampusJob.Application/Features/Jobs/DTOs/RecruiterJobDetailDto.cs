using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.DTOs
{
    public class JobTimeSlotDetailDto
    {
        public long Id { get; set; }
        public DateOnly WorkDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public int Vacancies { get; set; }
        public int TotalApplications { get; set; }
        public int ConfirmedCount { get; set; }
        public int ActiveOfferedCount { get; set; }
        public bool HasApplications { get; set; }
    }

    public class JobRequiredSkillDetailDto
    {
        public long SkillId { get; set; }
        public string SkillName { get; set; } = string.Empty;
        public ProficiencyLevel? MinimumLevel { get; set; }
    }

    public class JobCandidateCriterionDetailDto
    {
        public long Id { get; set; }
        public string CriterionName { get; set; } = string.Empty;
        public string CriterionValue { get; set; } = string.Empty;
        public bool IsRequired { get; set; }
    }

    public class RecruiterJobDetailDto
    {
        public long Id { get; set; }
        public string RecruiterId { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public string Title { get; set ; } = string.Empty;
        public string Description { get; set; } = string.Empty ;
        public string? Requirements { get; set; }
        public bool Urgent { get; set; }
        public string Address { get; set; } = string.Empty;
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public decimal? Salary { get; set; }
        public JobStatus Status { get; set; }
        public bool IsHidden { get; set; }
        public JobAiModerationStatus AiModerationStatus { get; set; }
        public decimal? AiConfidenceScore { get; set; }
        public JobManagerModerationStatus ManagerModerationStatus { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime? ExpiredAtUtc { get; set; }
        public IReadOnlyList<JobTimeSlotDetailDto> Shifts { get; set; } = Array.Empty<JobTimeSlotDetailDto>();
        public IReadOnlyList<JobRequiredSkillDetailDto> RequiredSkills { get; set; } = Array.Empty<JobRequiredSkillDetailDto>();
        public IReadOnlyList<JobCandidateCriterionDetailDto> CandidateCriteria { get; set; } = Array.Empty<JobCandidateCriterionDetailDto>();

    }
}