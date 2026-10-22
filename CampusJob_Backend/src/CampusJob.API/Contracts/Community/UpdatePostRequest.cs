using CampusJob.Domain.Enums;

namespace CampusJob.API.Contracts.Community;

public sealed class UpdatePostRequest
{
    public string? Content { get; init; }
    public PostType? Type { get; init; }
}
