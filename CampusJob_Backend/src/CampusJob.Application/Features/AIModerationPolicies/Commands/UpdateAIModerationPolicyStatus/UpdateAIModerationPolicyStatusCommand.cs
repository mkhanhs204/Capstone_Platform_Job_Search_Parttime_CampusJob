using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicyStatus
{
    public class UpdateAIModerationPolicyStatusCommand
    {
        [JsonIgnore]
        public long Id { get; set; }

        public bool? IsActive { get; set; }
    }
}
