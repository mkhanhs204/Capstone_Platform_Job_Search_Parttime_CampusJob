using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Users.Commands.UpdateUserAccountStatus
{
    public class UpdateUserAccountStatusCommand
    {
        public string UserId { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;

        public string Reason { get; set; } = string.Empty;
    }
}
