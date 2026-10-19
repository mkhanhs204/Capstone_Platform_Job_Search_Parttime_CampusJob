using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;

public class UploadPortfolioMediaValidator
{
    public void Validate(UploadPortfolioMediaCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.FileStream == null || !command.FileStream.CanRead || command.Length <= 0)
            errors[nameof(command.FileStream)] = ["A non-empty readable file is required."];

        if (string.IsNullOrWhiteSpace(command.FileName))
            errors[nameof(command.FileName)] = ["File name is required."];

        if (string.IsNullOrWhiteSpace(command.ContentType))
        {
            errors[nameof(command.ContentType)] = ["Content type is required."];
        }
        else if (!ContentTypeMatchesMediaType(command.ContentType, command.MediaType))
        {
            errors[nameof(command.ContentType)] =
                ["Content type must match the selected image or video media type."];
        }

        if (command.MediaType is not PortfolioMediaType.Image and not PortfolioMediaType.Video)
            errors[nameof(command.MediaType)] = ["Uploaded media must be an image or video."];

        if (command.Caption?.Trim().Length > JobSeekerPortfolioMedia.CaptionMaxLength)
        {
            errors[nameof(command.Caption)] =
                [$"Caption cannot exceed {JobSeekerPortfolioMedia.CaptionMaxLength} characters."];
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    private static bool ContentTypeMatchesMediaType(string contentType, PortfolioMediaType mediaType)
    {
        var normalizedContentType = contentType.Trim();
        return mediaType switch
        {
            PortfolioMediaType.Image => normalizedContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase),
            PortfolioMediaType.Video => normalizedContentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }
}
