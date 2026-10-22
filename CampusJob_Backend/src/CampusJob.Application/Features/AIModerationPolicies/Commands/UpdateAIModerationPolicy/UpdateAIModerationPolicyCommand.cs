using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.AIModerationPolicies.Commands.UpdateAIModerationPolicy
{
    public class UpdateAIModerationPolicyCommand
    {
        [JsonIgnore]
        public long Id { get; set; }

        public string RuleName { get; set; } = string.Empty;

        public string RuleScope { get; set; } = string.Empty;

        public decimal? ConfidenceThreshold { get; set; }

        public string ModerationAction { get; set; } = string.Empty;

        public bool? IsActive { get; set; }
    }
}
