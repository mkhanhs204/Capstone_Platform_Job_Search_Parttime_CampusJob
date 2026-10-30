using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.ConfirmJobCompletion
{
    public record ConfirmJobCompletionCommand(long JobId = 0, long ApplicationId = 0);
}
