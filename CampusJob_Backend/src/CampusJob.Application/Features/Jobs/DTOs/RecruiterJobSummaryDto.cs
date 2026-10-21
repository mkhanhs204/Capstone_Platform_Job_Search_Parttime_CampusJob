using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.DTOs
{
    public class RecruiterJobSummaryDto
    {
        public long Id { get; set; }
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public string Title { get;set; } = string.Empty;
        public bool Urgent { get; set; }
        public string Address { get; set; } = string.Empty;
        public decimal? Salary { get; set; }
        public JobStatus Status { get; set; }
        public bool IsHidden { get; set; }
        public JobAiModerationStatus AiModerationStatus { get; set; }
        public JobManagerModerationStatus ManagerModerationStatus { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime? ExpiredAtUtc { get; set; }
        public int TotalShifts { get; set; }
        public int TotalVacancies { get; set; }
        public int TotalApplications {  get; set; }
    }
}
