using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs
{
    public  class CreateJobShiftInput
    {
        public DateOnly WorkDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public int Vacancies { get; set; }
    }

    public class CreateJobSkillInput
    {
        public long SkillId { get; set; }
        public ProficiencyLevel? MinimumLevel { get; set; }
    }

    public class CreateJobCriterionInput
    {
        public string CriterionName { get; set; } =  string.Empty;
        public string CriterionValue { get; set; } =  string.Empty;
        public bool IsRequired { get; set; } = false;
    }

    public class UpdateJobShiftInput
    {
        public long? Id { get; set; }
        public DateOnly WorkDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public int Vacancies { get; set; }
    }

    public class UpdateJobSkillInput
    {
        public long SkillId { get; set; }
        public ProficiencyLevel? MinimumLevel { get; set; }
    }

    public class UpdateJobCriterionInput
    {
        public long? Id { get; set; }
        public string CriterionName { get; set; } = string.Empty;
        public string CriterionValue { get; set; } = string.Empty;
        public bool IsRequired { get; set; } = false;
    }
}
