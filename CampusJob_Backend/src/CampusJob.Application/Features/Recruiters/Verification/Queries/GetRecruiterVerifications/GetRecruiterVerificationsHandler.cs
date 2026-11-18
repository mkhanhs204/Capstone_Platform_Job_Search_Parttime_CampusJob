using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Recruiters.Verification.Queries.GetRecruiterVerifications;

public sealed record GetRecruiterVerificationsQuery(
    string? Status = null,
    string? EmployerType = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20
);

public sealed class GetRecruiterVerificationsHandler(
    IRecruiterVerificationRepository verificationRepository)
{
    public async Task<Result<RecruiterVerificationQueueResponseDto>> HandleAsync(
        GetRecruiterVerificationsQuery query,
        bool isManagerOrAdmin,
        CancellationToken cancellationToken = default)
    {
        if (!isManagerOrAdmin)
            throw new AppException(ErrorCode.ManagerAccessRequired);

        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = Math.Clamp(query.PageSize, 1, 50);

        RecruiterVerificationStatus? parsedStatus = ParseStatus(query.Status);
        RecruiterEmployerType? parsedType = ParseEmployerType(query.EmployerType);

        var paged = await verificationRepository.GetModerationQueueAsync(
            parsedStatus,
            parsedType,
            query.Search?.Trim(),
            page,
            pageSize,
            cancellationToken);

        // Fetch unfiltered counts efficiently using separate status queries or repository count
        var pendingCount = await verificationRepository.GetModerationQueueAsync(RecruiterVerificationStatus.PendingReview, null, null, 1, 1, cancellationToken);
        var verifiedCount = await verificationRepository.GetModerationQueueAsync(RecruiterVerificationStatus.Verified, null, null, 1, 1, cancellationToken);
        var changesCount = await verificationRepository.GetModerationQueueAsync(RecruiterVerificationStatus.ChangesRequested, null, null, 1, 1, cancellationToken);
        var rejectedCount = await verificationRepository.GetModerationQueueAsync(RecruiterVerificationStatus.Rejected, null, null, 1, 1, cancellationToken);
        var revokedCount = await verificationRepository.GetModerationQueueAsync(RecruiterVerificationStatus.Revoked, null, null, 1, 1, cancellationToken);

        return Result<RecruiterVerificationQueueResponseDto>.Success(new RecruiterVerificationQueueResponseDto(
            Items: paged.Items.Select(RecruiterVerificationMapping.ToDto).ToArray(),
            TotalCount: paged.TotalCount,
            Page: paged.PageNumber,
            PageSize: paged.PageSize,
            PendingCount: pendingCount.TotalCount,
            VerifiedCount: verifiedCount.TotalCount,
            ChangesRequestedCount: changesCount.TotalCount,
            RejectedCount: rejectedCount.TotalCount,
            RevokedCount: revokedCount.TotalCount));
    }

    private static RecruiterVerificationStatus? ParseStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            return null;

        return value.Trim().ToUpperInvariant() switch
        {
            "UNVERIFIED" => RecruiterVerificationStatus.Unverified,
            "PENDING_REVIEW" or "PENDING" => RecruiterVerificationStatus.PendingReview,
            "VERIFIED" or "APPROVED" => RecruiterVerificationStatus.Verified,
            "CHANGES_REQUESTED" or "CHANGES" => RecruiterVerificationStatus.ChangesRequested,
            "REJECTED" => RecruiterVerificationStatus.Rejected,
            "REVOKED" => RecruiterVerificationStatus.Revoked,
            _ => null
        };
    }

    private static RecruiterEmployerType? ParseEmployerType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            return null;

        return value.Trim().ToUpperInvariant() switch
        {
            "INDIVIDUAL" => RecruiterEmployerType.Individual,
            "HOUSEHOLD_STORE" or "STORE" => RecruiterEmployerType.HouseholdStore,
            "ENTERPRISE" => RecruiterEmployerType.Enterprise,
            _ => null
        };
    }
}
