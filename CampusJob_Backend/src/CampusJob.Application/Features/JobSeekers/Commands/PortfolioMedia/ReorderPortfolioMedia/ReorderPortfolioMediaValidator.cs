using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;

public class ReorderPortfolioMediaValidator
{
    public void Validate(ReorderPortfolioMediaCommand command)
    {
        if (command.OrderedMediaIds == null)
            throw new AppException(ErrorCode.PortfolioReorderIdsRequired);

        if (command.OrderedMediaIds.Any(id => id <= 0))
            throw new AppException(ErrorCode.PortfolioMediaIdInvalid);

        if (command.OrderedMediaIds.Count != command.OrderedMediaIds.Distinct().Count())
            throw new AppException(ErrorCode.PortfolioReorderDuplicateIds);
    }
}
