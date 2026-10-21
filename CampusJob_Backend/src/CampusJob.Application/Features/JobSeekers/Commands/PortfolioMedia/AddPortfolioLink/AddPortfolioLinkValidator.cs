using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;

public class AddPortfolioLinkValidator
{
    public void Validate(AddPortfolioLinkCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        var normalizedUrl = command.Url?.Trim();

        if (string.IsNullOrWhiteSpace(normalizedUrl))
        {
            errors[nameof(command.Url)] = ["URL is required."];
        }
        else if (normalizedUrl.Length > JobSeekerPortfolioMedia.MediaUrlMaxLength)
        {
            errors[nameof(command.Url)] =
                [$"URL cannot exceed {JobSeekerPortfolioMedia.MediaUrlMaxLength} characters."];
        }
        else if (!Uri.TryCreate(normalizedUrl, UriKind.Absolute, out var uri) ||
                 (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                 string.IsNullOrWhiteSpace(uri.Host))
        {
            errors[nameof(command.Url)] = ["URL must be an absolute HTTP or HTTPS URL."];
        }

        if (command.Caption?.Trim().Length > JobSeekerPortfolioMedia.CaptionMaxLength)
        {
            errors[nameof(command.Caption)] =
                [$"Caption cannot exceed {JobSeekerPortfolioMedia.CaptionMaxLength} characters."];
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
