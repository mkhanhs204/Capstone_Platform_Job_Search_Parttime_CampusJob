using System.Globalization;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Security;
using CampusJob.Application.Features.Report.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Report.Queries.GetReportDetail;

public sealed class GetReportDetailHandler(
    IReportRepository reports,
    IProtectedDocumentStorage? documentStorage = null)
{
    public async Task<Result<ReportDto>> HandleAsync(long reportId, string currentUserId,
        bool canManage, CancellationToken cancellationToken = default)
    {
        AuthenticationRules.RequireUser(currentUserId);
        var report = await reports.GetByIdAsync(reportId, cancellationToken)
            ?? throw new AppException(ErrorCode.ReportNotFound);
        if (!canManage && report.ReporterId != currentUserId)
            throw new AppException(ErrorCode.ReportForbidden);
        var dto = new ReportDto
        {
            Id = report.Id,
            ReporterId = report.ReporterId,
            ReporterName = report.Reporter?.FullName ?? report.Reporter?.Username,
            ReporterEmail = report.Reporter?.Email,
            TargetType = report.TargetType,
            TargetId = report.TargetId,
            Reason = report.Reason,
            EvidenceImageUrls = ReportEvidenceSerializer.Deserialize(report.EvidenceImagesJson),
            Status = report.Status,
            CreatedAtUtc = report.CreatedAtUtc
        };
        await reports.EnrichTargetTitlesAsync(new[] { dto }, cancellationToken);

        if (canManage && report.TargetType == ReportTargetType.Application &&
            long.TryParse(report.TargetId, NumberStyles.None, CultureInfo.InvariantCulture, out var applicationId) &&
            applicationId > 0)
        {
            var detail = await reports.GetApplicationDetailAsync(applicationId, cancellationToken);
            if (detail is not null)
            {
                if (!string.IsNullOrWhiteSpace(detail.CvStorageReference))
                {
                    if (Uri.TryCreate(detail.CvStorageReference, UriKind.Absolute, out var directUri) &&
                        (directUri.Scheme == Uri.UriSchemeHttp || directUri.Scheme == Uri.UriSchemeHttps))
                    {
                        detail.CvAccessUrl = detail.CvStorageReference;
                    }
                    else if (documentStorage is not null)
                    {
                        try
                        {
                            var access = await documentStorage.CreateReadAccessAsync(
                                detail.CvStorageReference, detail.CandidateId, download: false, cancellationToken);
                            detail.CvAccessUrl = access.Url;
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch
                        {
                            // Keep report detail readable even if external CV signing is temporarily unavailable.
                        }
                    }
                }
                dto.ApplicationDetail = detail;
            }
        }
        else if (canManage && report.TargetType == ReportTargetType.Review &&
                 long.TryParse(report.TargetId, NumberStyles.None, CultureInfo.InvariantCulture, out var reviewId) &&
                 reviewId > 0)
        {
            dto.ReviewDetail = await reports.GetReviewDetailAsync(reviewId, cancellationToken);
        }

        return Result<ReportDto>.Success(dto);
    }
}
