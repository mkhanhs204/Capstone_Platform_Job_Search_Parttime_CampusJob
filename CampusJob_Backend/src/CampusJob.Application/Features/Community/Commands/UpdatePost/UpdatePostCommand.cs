using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Community.Commands.UpdatePost
{
    public class UpdatePostCommand
    {
        public string? Content { get; set; } = string.Empty;
        public PostType? Type { get; set; }
    }
}
