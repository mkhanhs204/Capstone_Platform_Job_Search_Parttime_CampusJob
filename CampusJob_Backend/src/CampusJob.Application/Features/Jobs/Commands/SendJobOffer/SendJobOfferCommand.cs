using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Jobs.Commands.SendJobOffer
{
    public record SendJobOfferCommand(long JobId = 0, long ApplicationId = 0);
}
