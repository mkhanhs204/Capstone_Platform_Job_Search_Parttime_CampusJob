namespace CampusJob.Application.Features.Community.DTOs;

public sealed record CreatePostResultDto(long Id, string ModerationStatus, string Message);
