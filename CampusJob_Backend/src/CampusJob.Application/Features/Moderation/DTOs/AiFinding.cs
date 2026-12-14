using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Moderation.DTOs
{
    public sealed record AiFinding(string Category, decimal Confidence, string Evidence)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public bool IsTechnicalFallback { get; init; }
    }
}
