using CampusJob.Domain.Enums;

namespace CampusJob.API.Contracts.Community;

public sealed class CreatePostRequest
{
    public string? Content { get; init; }
    public PostType? Type { get; init; }
}
