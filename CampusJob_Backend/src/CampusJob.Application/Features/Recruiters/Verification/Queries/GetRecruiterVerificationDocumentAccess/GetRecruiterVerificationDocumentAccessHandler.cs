using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Recruiters.Verification.Queries.GetRecruiterVerificationDocumentAccess;

public sealed record GetRecruiterVerificationDocumentAccessQuery(
    long DocumentId,
    bool Download = false
);

public sealed class GetRecruiterVerificationDocumentAccessHandler(
    IRecruiterVerificationRepository verificationRepository,
    IRecruiterVerificationDocumentStorage documentStorage,
    ICurrentUser currentUser)
{
    public async Task<Result<ProtectedDocumentAccess>> HandleAsync(
        GetRecruiterVerificationDocumentAccessQuery query,
        bool isManagerOrAdmin,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var doc = await verificationRepository.GetDocumentWithRequestAsync(query.DocumentId, cancellationToken)
            ?? throw new AppException(ErrorCode.RecruiterVerificationDocumentNotFound);

        var ownerId = doc.VerificationRequest.RecruiterId;
        if (!isManagerOrAdmin && !string.Equals(ownerId, userId, StringComparison.Ordinal))
            throw new AppException(ErrorCode.RecruiterVerificationDocumentForbidden);

        var access = await documentStorage.CreateReadAccessAsync(
            doc.StorageReference,
            ownerId,
            query.Download,
            cancellationToken);

        return Result<ProtectedDocumentAccess>.Success(access);
    }
}
