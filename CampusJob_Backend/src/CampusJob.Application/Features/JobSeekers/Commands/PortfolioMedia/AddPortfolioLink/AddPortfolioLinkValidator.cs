using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;

public class AddPortfolioLinkValidator
{
    public void Validate(AddPortfolioLinkCommand command)
    {
        var normalizedUrl = command.Url?.Trim();

        if (string.IsNullOrWhiteSpace(normalizedUrl))
            throw new AppException(ErrorCode.PortfolioUrlRequired);

        if (normalizedUrl.Length > JobSeekerPortfolioMedia.MediaUrlMaxLength)
            throw new AppException(ErrorCode.PortfolioUrlTooLong);

        if (!Uri.TryCreate(normalizedUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host))
            throw new AppException(ErrorCode.PortfolioUrlInvalid);

        if (command.Caption?.Trim().Length > JobSeekerPortfolioMedia.CaptionMaxLength)
            throw new AppException(ErrorCode.PortfolioCaptionTooLong);
    }
}
