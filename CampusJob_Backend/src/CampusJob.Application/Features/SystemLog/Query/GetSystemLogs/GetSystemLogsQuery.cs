using CampusJob.Application.Features.SystemLog.DTOs;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.SystemLog.Query.GetSystemLogs
{
    public sealed class GetSystemLogsQuery : SystemLogFilters
    {
    public long? AfterId { get; set; }
        public int Limit { get; set; } = 20;
    }
}
