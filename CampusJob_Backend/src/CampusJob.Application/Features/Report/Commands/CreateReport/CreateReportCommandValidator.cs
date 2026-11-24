using System.Globalization;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Report.Commands.CreateReport;

public sealed class CreateReportCommandValidator
{
    public (ReportTargetType Type, string TargetId, string Reason, IReadOnlyList<string> EvidenceImageUrls) Validate(CreateReportCommand command)
    {
        if (!command.TargetType.HasValue || !Enum.IsDefined(command.TargetType.Value))
            throw new AppException(ErrorCode.ReportTargetTypeInvalid);
        if (string.IsNullOrWhiteSpace(command.TargetId))
            throw new AppException(ErrorCode.ReportTargetIdInvalid);

        var targetId = command.TargetId.Trim();
        if (targetId.Length > 50)
            throw new AppException(ErrorCode.ReportTargetIdInvalid);
        if (command.TargetType.Value != ReportTargetType.User)
        {
            if (!long.TryParse(targetId, NumberStyles.None, CultureInfo.InvariantCulture, out var numericId) || numericId <= 0)
                throw new AppException(ErrorCode.ReportTargetIdInvalid);
            targetId = numericId.ToString(CultureInfo.InvariantCulture);
        }

        if (string.IsNullOrWhiteSpace(command.Reason))
            throw new AppException(ErrorCode.ReportReasonRequired);
        var reason = command.Reason.Trim();
        if (reason.Length > 1000)
            throw new AppException(ErrorCode.ReportReasonTooLong);

        if (command.EvidenceImageUrls is null || command.EvidenceImageUrls.Count == 0)
            throw new AppException(ErrorCode.ReportEvidenceRequired);
        if (command.EvidenceImageUrls.Count > ReportEvidenceSerializer.MaxEvidenceImages)
            throw new AppException(ErrorCode.ReportEvidenceInvalid);

        var normalizedUrls = new List<string>(command.EvidenceImageUrls.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawUrl in command.EvidenceImageUrls)
        {
            if (string.IsNullOrWhiteSpace(rawUrl))
                throw new AppException(ErrorCode.ReportEvidenceInvalid);

            var trimmed = rawUrl.Trim();
            if (trimmed.Length > ReportEvidenceSerializer.MaxImageUrlLength ||
                !Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                throw new AppException(ErrorCode.ReportEvidenceInvalid);
            }

            if (seen.Add(trimmed))
                normalizedUrls.Add(trimmed);
        }

        if (normalizedUrls.Count == 0)
            throw new AppException(ErrorCode.ReportEvidenceRequired);

        return (command.TargetType.Value, targetId, reason, normalizedUrls);
    }
}
