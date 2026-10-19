using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Community.Commands.CreatePost
{
    public record CreatePostCommand()
    {
        public string? Content { get; set; } = string.Empty;
        public PostType? Type { get; set; }
    }
    
}
