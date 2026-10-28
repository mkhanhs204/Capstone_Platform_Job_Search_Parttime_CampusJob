using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Domain.Entities;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Recruiters.Queries.GetMyRecruiterProfile;

public class GetMyRecruiterProfileHandler
{
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public GetMyRecruiterProfileHandler(
        IRecruiterRepository recruiterRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _recruiterRepository = recruiterRepository;
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<RecruiterProfileDto>> HandleAsync(
        GetMyRecruiterProfileQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var recruiter = await _recruiterRepository.GetByIdWithUserAsync(userId, cancellationToken);
        if (recruiter is null)
        {
            var user = await _userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
            if (user is null)
                throw new AppException(ErrorCode.AuthenticationRequired);

            recruiter = new Recruiter
            {
                Id = userId,
                CompanyName = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName,
                Location = new Point(105.8342, 21.0278) { SRID = 4326 },
                IsVerified = false
            };
            await _recruiterRepository.AddAsync(recruiter, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result<RecruiterProfileDto>.Success(new RecruiterProfileDto(
            Id: recruiter.Id,
            CompanyName: recruiter.CompanyName,
            CompanyAddress: recruiter.CompanyAddress,
            Description: recruiter.Description,
            LogoUrl: recruiter.LogoUrl,
            WebsiteUrl: recruiter.WebsiteUrl,
            IsVerified: recruiter.IsVerified,
            CitizenIdMasked: recruiter.CitizenIdMasked,
            VerifiedFullName: recruiter.VerifiedFullName,
            CccdExpiryDate: recruiter.CccdExpiryDate,
            FaceMatchScore: recruiter.FaceMatchScore,
            VerifiedAtUtc: recruiter.VerifiedAtUtc,
            PrivacyConsentAtUtc: recruiter.PrivacyConsentAtUtc
        ));
    }
}
