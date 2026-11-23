using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using CampusJob.Application.Features.Jobs.DTOs;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobCriteria;

public record JobCriterionInputDto : IJobCriterionInput
{
    public long? Id { get; init; }
    public string CriterionName { get; init; } = string.Empty;
    public string CriterionValue { get; init; } = string.Empty;
    public bool IsRequired { get; init; }
}

public record UpdateJobCriteriaCommand
{
    [property: JsonIgnore]
    public long JobId { get; init; }

    public IReadOnlyList<JobCriterionInputDto> Criteria { get; init; } = Array.Empty<JobCriterionInputDto>();
}
