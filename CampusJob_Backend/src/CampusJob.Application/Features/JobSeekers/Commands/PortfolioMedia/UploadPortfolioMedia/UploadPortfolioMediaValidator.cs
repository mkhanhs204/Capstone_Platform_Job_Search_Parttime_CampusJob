using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;

public class UploadPortfolioMediaValidator
{
    public void Validate(UploadPortfolioMediaCommand command)
    {
        if (command.FileStream == null || !command.FileStream.CanRead || command.Length <= 0)
            throw new AppException(ErrorCode.PortfolioFileRequired);

        if (string.IsNullOrWhiteSpace(command.FileName))
            throw new AppException(ErrorCode.PortfolioFileNameRequired);

        if (command.MediaType is not PortfolioMediaType.Image and not PortfolioMediaType.Video)
            throw new AppException(ErrorCode.PortfolioMediaTypeInvalid);

        if (string.IsNullOrWhiteSpace(command.ContentType) ||
            !ContentTypeMatchesMediaType(command.ContentType, command.MediaType))
            throw new AppException(ErrorCode.PortfolioContentTypeInvalid);

        if (command.Caption?.Trim().Length > JobSeekerPortfolioMedia.CaptionMaxLength)
            throw new AppException(ErrorCode.PortfolioCaptionTooLong);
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
