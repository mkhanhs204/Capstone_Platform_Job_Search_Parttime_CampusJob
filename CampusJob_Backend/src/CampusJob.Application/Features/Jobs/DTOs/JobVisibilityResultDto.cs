using CampusJob.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.DTOs
{
    public record JobVisibilityResultDto(
    long JobId = 0,
    JobStatus Status = JobStatus.Draft,
    bool IsHidden = false,
    string Message = ""
    );
}
