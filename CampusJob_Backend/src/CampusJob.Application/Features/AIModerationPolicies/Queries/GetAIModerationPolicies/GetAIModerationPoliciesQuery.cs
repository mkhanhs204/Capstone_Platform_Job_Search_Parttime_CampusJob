using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.AIModerationPolicies.Queries.GetAIModerationPolicies
{
    public class GetAIModerationPoliciesQuery
    {
        public string? Search { get; set; }

        public string? Scope { get; set; }

        public bool? IsActive { get; set; }

        public int PageNumber { get; set; } = 1;

        public int PageSize { get; set; } = 20;
    }
}
