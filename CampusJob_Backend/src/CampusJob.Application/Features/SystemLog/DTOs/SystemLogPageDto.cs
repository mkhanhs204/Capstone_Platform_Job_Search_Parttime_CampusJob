using System;
using System.Collections.Generic;

namespace CampusJob.Application.Features.SystemLog.DTOs
{
    public class SystemLogPageDto
    {
        public IReadOnlyList<SystemLogListItemDto> Items { get; init; }
           = Array.Empty<SystemLogListItemDto>();

        public bool HasMore { get; init; }
        public long? NextAfterId { get; init; }
        public int TotalCount { get; init; }
        public int PageNumber { get; init; } = 1;
        public int PageSize { get; init; } = 20;
        public int TotalPages => PageSize > 0 ? (int)Math.Ceiling(TotalCount / (double)PageSize) : 0;
        public bool HasPreviousPage => PageNumber > 1;
        public bool HasNextPage => PageNumber < TotalPages;
    }
}
