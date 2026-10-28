using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateDetail
{
    public record GetRecruiterCandidateDetailQuery(long JobId = 0, long ApplicationId = 0);
}
