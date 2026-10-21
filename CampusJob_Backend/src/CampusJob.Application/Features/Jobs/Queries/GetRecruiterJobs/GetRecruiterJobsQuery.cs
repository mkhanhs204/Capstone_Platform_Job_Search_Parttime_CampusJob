using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs
{
    public class GetRecruiterJobsQuery
    {
        public string? Keyword { get; set; }
        public JobStatus? Status { get; set; }
        public bool? IsHidden { get; set; }
        public JobAiModerationStatus? AiModerationStatus { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;
    }
}
