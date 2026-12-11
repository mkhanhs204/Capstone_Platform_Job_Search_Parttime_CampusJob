using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;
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

        var errors = new Dictionary<string, string[]>();

        var companyName = command.CompanyName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(companyName))
            errors[nameof(command.CompanyName)] = new[] { "Vui lòng nhập tên cửa hàng / doanh nghiệp." };
        else if (companyName.Length > 255)
            errors[nameof(command.CompanyName)] = new[] { "Tên cửa hàng / doanh nghiệp không được vượt quá 255 ký tự." };

        var companyAddress = command.CompanyAddress?.Trim();
        if (string.IsNullOrWhiteSpace(companyAddress))
            errors[nameof(command.CompanyAddress)] = new[] { "Vui lòng nhập địa chỉ cửa hàng / doanh nghiệp." };
        else if (companyAddress.Length > 255)
            errors[nameof(command.CompanyAddress)] = new[] { "Địa chỉ không được vượt quá 255 ký tự." };
        else if ((command.Latitude.HasValue || command.Longitude.HasValue) &&
            (command.Latitude is not { } lat || command.Longitude is not { } lng || !Recruiter.IsValidCompanyLocation(lat, lng)))
            errors[nameof(command.CompanyAddress)] = ["Vui lòng chọn vị trí hợp lệ trên bản đồ."];

        var description = string.IsNullOrWhiteSpace(command.Description) ? null : command.Description.Trim();
        if (description is null)
            errors[nameof(command.Description)] = new[] { "Vui lòng nhập phần giới thiệu & nhu cầu công việc." };
        else if (description.Length > 5000)
            errors[nameof(command.Description)] = new[] { "Phần giới thiệu không được vượt quá 5000 ký tự." };

        var websiteUrl = string.IsNullOrWhiteSpace(command.WebsiteUrl) ? null : command.WebsiteUrl.Trim();
        if (websiteUrl is not null)
        {
            if (websiteUrl.Length > 500)
                errors[nameof(command.WebsiteUrl)] = new[] { "Liên kết website không được vượt quá 500 ký tự." };
            else if (!IsValidHttpUrl(websiteUrl))
                errors[nameof(command.WebsiteUrl)] = new[] { "Liên kết website phải bắt đầu bằng http:// hoặc https:// và đúng định dạng URL." };
        }

        var contactPhone = string.IsNullOrWhiteSpace(command.ContactPhone) ? null : RecruiterVerificationRules.NormalizePhone(command.ContactPhone);
        if (contactPhone is not null && !RecruiterVerificationRules.IsValidVietnamesePhone(contactPhone))
            errors[nameof(command.ContactPhone)] = ["Số điện thoại liên lạc phải có định dạng Việt Nam."];

        var contactEmail = string.IsNullOrWhiteSpace(command.ContactEmail) ? null : command.ContactEmail.Trim();
        if (contactEmail is not null && (contactEmail.Length > 150 || contactEmail.Any(char.IsControl) || !RecruiterVerificationRules.IsValidEmail(contactEmail)))
            errors[nameof(command.ContactEmail)] = ["Email liên lạc không hợp lệ hoặc vượt quá 150 ký tự."];

        if ((command.ContactPhone is not null || command.ContactEmail is not null) && contactPhone is null && contactEmail is null)
            errors[nameof(command.ContactPhone)] = ["Vui lòng nhập ít nhất số điện thoại hoặc email liên lạc."];

        var logoUrl = string.IsNullOrWhiteSpace(command.LogoUrl) ? null : command.LogoUrl.Trim();
        if (logoUrl is not null)
        {
            if (logoUrl.Length > 500)
                errors[nameof(command.LogoUrl)] = new[] { "Đường dẫn logo không được vượt quá 500 ký tự." };
            else if (!IsValidHttpUrl(logoUrl))
                errors[nameof(command.LogoUrl)] = new[] { "Đường dẫn logo phải bắt đầu bằng http:// hoặc https:// và đúng định dạng URL." };
        }

        RecruiterEmployerType? parsedEmployerType = null;
        if (!string.IsNullOrWhiteSpace(command.EmployerType))
        {
            if (!RecruiterVerificationRules.TryParseEmployerType(command.EmployerType, out var parsed))
                errors[nameof(command.EmployerType)] = new[] { "Loại hình nhà tuyển dụng không hợp lệ (chỉ hỗ trợ INDIVIDUAL, HOUSEHOLD_STORE hoặc ENTERPRISE)." };
            else
                parsedEmployerType = parsed;
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);

        var selectedLocation = command.Latitude is { } latitude && command.Longitude is { } longitude
            ? new Point(longitude, latitude) { SRID = 4326 }
            : null;
        var recruiter = await _recruiterRepository.GetByIdAsync(userId, cancellationToken);
        if (recruiter is null)
        {
            recruiter = new Recruiter
            {
                Id = userId,
                CompanyName = companyName,
                CompanyAddress = companyAddress,
                Description = description,
                WebsiteUrl = websiteUrl,
                ContactPhone = contactPhone,
                ContactEmail = contactEmail,
                LogoUrl = logoUrl,
                EmployerType = parsedEmployerType,
                Location = selectedLocation ?? Recruiter.CreateDefaultLocation(),
                IsVerified = false
            };
            await _recruiterRepository.AddAsync(recruiter, cancellationToken);
        }
        else
        {
            if (selectedLocation is not null)
                recruiter.Location = selectedLocation;
            else if (!string.Equals(recruiter.CompanyAddress?.Trim(), companyAddress, StringComparison.Ordinal))
                recruiter.Location = Recruiter.CreateDefaultLocation();

            recruiter.CompanyName = companyName;
            recruiter.CompanyAddress = companyAddress;
            recruiter.Description = description;
            recruiter.WebsiteUrl = websiteUrl;
            // Older clients omit these fields. An empty string explicitly clears a method.
            if (command.ContactPhone is not null)
                recruiter.ContactPhone = contactPhone;
            if (command.ContactEmail is not null)
                recruiter.ContactEmail = contactEmail;
            if (logoUrl is not null)
                recruiter.LogoUrl = logoUrl;
            if (parsedEmployerType.HasValue && recruiter.VerificationStatus != RecruiterVerificationStatus.PendingReview)
                recruiter.EmployerType = parsedEmployerType.Value;

            await _recruiterRepository.UpdateAsync(recruiter, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<RecruiterProfileDto>.Success(
            CampusJob.Application.Features.Recruiters.Verification.RecruiterVerificationMapping.ToProfileDto(recruiter));
    }

    private static bool IsValidHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
