using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Report.DTOs
{
    public sealed class ReportDto
    {
        public long Id { get; set; }
        public string ReporterId { get; set; } = string.Empty;
        public ReportTargetType TargetType { get; set; }
        public string TargetId { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public ReportStatus Status { get; set; } = ReportStatus.Pending;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
