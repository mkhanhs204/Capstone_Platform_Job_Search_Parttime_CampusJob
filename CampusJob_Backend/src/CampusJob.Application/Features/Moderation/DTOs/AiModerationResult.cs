using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Moderation.DTOs
{
    public sealed record AiModerationResult(AiAnalysisStatus Status, IReadOnlyList<AiFinding> Findings, string Summary);
}
