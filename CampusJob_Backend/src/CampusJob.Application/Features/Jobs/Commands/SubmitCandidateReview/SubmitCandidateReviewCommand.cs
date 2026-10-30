using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.SubmitCandidateReview
{
    public record SubmitCandidateReviewCommand
    (
        int Rating = 0,
        string? Comment = null,
        [property: JsonIgnore] long JobId = 0,
        [property: JsonIgnore] long ApplicationId = 0
    );
}
