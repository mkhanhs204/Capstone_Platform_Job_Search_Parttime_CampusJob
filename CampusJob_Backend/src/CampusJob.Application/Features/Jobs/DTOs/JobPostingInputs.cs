using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs;

public interface IJobCriterionInput
{
    string CriterionName { get; }
    string CriterionValue { get; }
}

public interface IJobShiftInput
{
    long? Id { get; }
    DateOnly WorkDate { get; }
    TimeSpan StartTime { get; }
    TimeSpan EndTime { get; }
    int Vacancies { get; }
}

public interface IJobSkillInput
{
    long SkillId { get; }
    ProficiencyLevel? MinimumLevel { get; }
}

public record CreateJobShiftInput(
    DateOnly WorkDate = default,
    TimeSpan StartTime = default,
    TimeSpan EndTime = default,
    int Vacancies = 0
) : IJobShiftInput
{
    public long? Id => null;
}

public record CreateJobSkillInput(
    long SkillId = 0,
    ProficiencyLevel? MinimumLevel = null
) : IJobSkillInput;

public record CreateJobCriterionInput(
    string CriterionName = "",
    string CriterionValue = "",
    bool IsRequired = false
) : IJobCriterionInput;

public record UpdateJobShiftInput : IJobShiftInput
{
    public long? Id { get; init; }
    public DateOnly WorkDate { get; init; }
    public TimeSpan StartTime { get; init; }
    public TimeSpan EndTime { get; init; }
    public int Vacancies { get; init; }
}

public record UpdateJobSkillInput(
    long SkillId = 0,
    ProficiencyLevel? MinimumLevel = null
) : IJobSkillInput;

public record UpdateJobCriterionInput(
    long? Id = null,
    string CriterionName = "",
    string CriterionValue = "",
    bool IsRequired = false
) : IJobCriterionInput;
