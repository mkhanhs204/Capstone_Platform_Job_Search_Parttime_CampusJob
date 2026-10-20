using CampusJob.Application.Common.Models;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Community.DTOs;

public class CommunityPostFilters : ListFilters
{
    public PostType? Type { get; set; }
    public string? AuthorId { get; set; }
    public bool? IsHidden { get; set; }
}
