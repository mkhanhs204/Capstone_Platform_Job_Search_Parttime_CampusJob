using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Community.DTOs
{
    public class CommunityPostsResponseDto
    {
        public IReadOnlyList<PostListItemDto> Items { get; set; }
            = Array.Empty<PostListItemDto>();

        public bool HasMore { get; set; }

        public long? NextAfterId { get; set; }
    }
}
