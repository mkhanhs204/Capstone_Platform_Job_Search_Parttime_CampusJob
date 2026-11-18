using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Rules;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Recruiters.Verification.Queries.GetMyRecruiterVerification;

public sealed record GetMyRecruiterVerificationQuery;

public sealed class GetMyRecruiterVerificationHandler(
    IRecruiterRepository recruiterRepository,
    IRecruiterVerificationRepository verificationRepository,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
{
    public async Task<Result<RecruiterVerificationSummaryDto>> HandleAsync(
        GetMyRecruiterVerificationQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (!currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var recruiter = await recruiterRepository.GetByIdWithUserAsync(userId, cancellationToken);
        if (recruiter is null)
        {
            var user = await userRepository.GetByIdWithRoleAsync(userId, cancellationToken)
                ?? throw new AppException(ErrorCode.AuthenticationRequired);

            recruiter = new Recruiter
            {
                Id = userId,
                CompanyName = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName,
                Location = new Point(105.8342, 21.0278) { SRID = 4326 },
                IsVerified = false,
                User = user
            };
            await recruiterRepository.AddAsync(recruiter, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var historyEntities = await verificationRepository.GetHistoryByRecruiterIdAsync(userId, cancellationToken);
        var history = historyEntities.Select(RecruiterVerificationMapping.ToDto).ToArray();

        return Result<RecruiterVerificationSummaryDto>.Success(new RecruiterVerificationSummaryDto(
            IsVerified: recruiter.IsVerified,
            EmployerType: RecruiterVerificationRules.ToEmployerTypeCode(recruiter.EmployerType),
            VerificationStatus: RecruiterVerificationRules.ToStatusCode(recruiter.VerificationStatus),
            VerifiedEmployerType: RecruiterVerificationRules.ToEmployerTypeCode(recruiter.VerifiedEmployerType),
            VerifiedBadgeLabel: RecruiterVerificationRules.GetBadgeLabel(recruiter.IsVerified, recruiter.VerifiedEmployerType),
            VerifiedTaxCode: recruiter.VerifiedTaxCode,
            VerifiedAtUtc: recruiter.VerifiedAtUtc,
            CitizenIdMasked: recruiter.CitizenIdMasked,
            VerifiedFullName: recruiter.VerifiedFullName,
            LatestRequest: history.FirstOrDefault(),
            History: history));
    }
}
