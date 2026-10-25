using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.SystemLog.DTOs
{
    public class SystemLogPageDto
    {
        public IReadOnlyList<SystemLogListItemDto> Items { get; init; }
           = Array.Empty<SystemLogListItemDto>();

        public bool HasMore { get; init; }
        public long? NextAfterId { get; init; }
    }
}
