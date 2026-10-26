using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CampusJob.Application.Features.Community.DTOs;

namespace CampusJob.Application.Features.Community.Queries.GetCommunityPosts
{
    public class GetCommunityPostsQuery : CommunityPostFilters
    {
        public long? AfterId { get; set; }
        public int Limit { get; set; } = 10;
    }
}
