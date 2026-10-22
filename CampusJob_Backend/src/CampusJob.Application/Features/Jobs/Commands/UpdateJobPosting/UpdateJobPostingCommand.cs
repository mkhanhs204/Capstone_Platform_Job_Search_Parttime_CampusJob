using CampusJob.Application.Features.Jobs.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting
{
    public class UpdateJobPostingCommand
    {
        [JsonIgnore]
        public long JobId { get; set; }
        public int CategoryId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? Requirements { get; set; }
        public bool Urgent { get; set; }
        public string Address { get; set; } = string.Empty;
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public decimal? Salary { get; set; }
        public DateTime? ExpiredAtUtc { get; set; }
        public bool PublishNow { get; set; }
        public List<UpdateJobShiftInput> Shifts { get; set; } = new();
        public List<UpdateJobSkillInput> RequiredSkills { get; set; } = new();
        public List <UpdateJobCriterionInput> CandidateCriteria { get; set; } = new();
    }
}
