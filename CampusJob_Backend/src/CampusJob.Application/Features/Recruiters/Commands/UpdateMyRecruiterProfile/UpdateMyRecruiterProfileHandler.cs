using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Domain.Entities;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Recruiters.Commands.UpdateMyRecruiterProfile;

public class UpdateMyRecruiterProfileHandler
{
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateMyRecruiterProfileHandler(
        IRecruiterRepository recruiterRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _recruiterRepository = recruiterRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<RecruiterProfileDto>> HandleAsync(
        UpdateMyRecruiterProfileCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (string.IsNullOrWhiteSpace(command.CompanyName))
            return Result<RecruiterProfileDto>.Failure("Vui lòng nhập tên cửa hàng / doanh nghiệp.");

        var recruiter = await _recruiterRepository.GetByIdAsync(userId, cancellationToken);
        if (recruiter is null)
        {
            recruiter = new Recruiter
            {
                Id = userId,
                CompanyName = command.CompanyName.Trim(),
                CompanyAddress = command.CompanyAddress?.Trim(),
                Description = command.Description?.Trim(),
                WebsiteUrl = command.WebsiteUrl?.Trim(),
                LogoUrl = command.LogoUrl?.Trim(),
                Location = new Point(105.8342, 21.0278) { SRID = 4326 },
                IsVerified = false
            };
            await _recruiterRepository.AddAsync(recruiter, cancellationToken);
        }
        else
        {
            recruiter.CompanyName = command.CompanyName.Trim();
            recruiter.CompanyAddress = string.IsNullOrWhiteSpace(command.CompanyAddress) ? null : command.CompanyAddress.Trim();
            recruiter.Description = string.IsNullOrWhiteSpace(command.Description) ? null : command.Description?.Trim();
            recruiter.WebsiteUrl = string.IsNullOrWhiteSpace(command.WebsiteUrl) ? null : command.WebsiteUrl?.Trim();
            if (!string.IsNullOrWhiteSpace(command.LogoUrl))
                recruiter.LogoUrl = command.LogoUrl.Trim();

            await _recruiterRepository.UpdateAsync(recruiter, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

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
