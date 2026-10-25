using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobVisibility
{
    public record UpdateJobVisibilityCommand
    (
        bool IsHidden = false,

       [property: JsonIgnore]
            long JobId = 0
    );
}

