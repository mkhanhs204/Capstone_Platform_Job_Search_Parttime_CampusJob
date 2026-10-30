using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.RejectCandidate
{
    public record RejectCandidateCommand(
    string? Reason = null,
    [property: JsonIgnore] long JobId = 0,
    [property: JsonIgnore] long ApplicationId = 0
);
}
