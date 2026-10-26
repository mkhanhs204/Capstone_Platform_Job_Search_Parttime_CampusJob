using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;

public class DeletePortfolioMediaValidator
{
    public void Validate(DeletePortfolioMediaCommand command)
    {
        if (command.MediaId > 0)
            return;

        throw new AppException(ErrorCode.PortfolioMediaIdInvalid);
    }
}
