using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.DTOs;

public sealed record ProfileVisibilityDto(ProfileVisibility ProfileVisibility, DateTime? PublishedAtUtc);
