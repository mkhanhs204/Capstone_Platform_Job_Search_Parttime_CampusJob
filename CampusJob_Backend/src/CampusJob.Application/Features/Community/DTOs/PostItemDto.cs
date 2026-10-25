using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Community.DTOs
{
    public sealed class PostItemDto
    {
        public long Id { get; set; }
        public string Content { get; set; } = string.Empty;
        public PostType Type { get; set; }
        public bool IsHidden { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public string AuthorId { get; set; } = string.Empty;
        public string AuthorName { get; set; } = string.Empty;
        public int LikeCount { get; set; }
        public int CommentCount {  get; set; }
    }
}
