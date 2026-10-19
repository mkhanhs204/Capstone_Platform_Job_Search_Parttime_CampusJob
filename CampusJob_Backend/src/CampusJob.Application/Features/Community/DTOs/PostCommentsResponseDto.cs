using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Community.DTOs
{
    public class PostCommentsResponseDto
    {
        public IReadOnlyList<PostCommentDto> Items { get; set; } = Array.Empty<PostCommentDto>();
        public bool HasMore { get; set; }
        public long? NextAfterId { get; set; }
    }
}
