using System.Globalization;
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Recruiters.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Recruiters.Commands.VerifyRecruiterEkyc;

public class VerifyRecruiterEkycHandler
{
    private static readonly HashSet<string> ValidProvinceCodes = new(StringComparer.Ordinal)
    {
        "001","002","004","006","008","010","011","012","014","015",
        "017","019","020","022","024","025","026","027","030","031",
        "033","034","035","036","037","038","040","042","044","045",
        "046","048","049","051","052","054","056","058","060","062",
        "064","066","067","068","070","072","074","075","077","079",
        "080","082","083","084","086","087","089","091","092","093",
        "094","095","096"
    };

    private readonly IRecruiterRepository _recruiterRepository;
    private readonly IUserRepository _userRepository;
    private readonly IEkycService _ekycService;
    private readonly ICccdSecurityService _cccdSecurityService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public VerifyRecruiterEkycHandler(
        IRecruiterRepository recruiterRepository,
        IUserRepository userRepository,
        IEkycService ekycService,
        ICccdSecurityService cccdSecurityService,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _recruiterRepository = recruiterRepository;
        _userRepository = userRepository;
        _ekycService = ekycService;
        _cccdSecurityService = cccdSecurityService;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<RecruiterEkycVerificationResultDto>> HandleAsync(
        VerifyRecruiterEkycCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Kiểm tra sự đồng ý rõ ràng (Explicit Consent theo Điều 11 Nghị định 13/2023/NĐ-CP)
        if (!command.AgreePrivacyPolicy)
        {
            return Result<RecruiterEkycVerificationResultDto>.Failure(
                "Bạn cần đồng ý điều khoản xử lý dữ liệu cá nhân theo Nghị định 13/2023/NĐ-CP trước khi xác thực CCCD.");
        }

        var consentAtUtc = DateTime.UtcNow;

        // 2. Phân tích dữ liệu mã QR trên CCCD (Phương án A: Chỉ dùng Quét QR / thông tin CCCD, không lưu ảnh & không dùng Face Matching)
        TryParseCccdQrPayload(command.QrRawPayload, out var qrData);

        var rawCccd = qrData?.IdNumber ?? command.DeclaredIdNumber?.Trim();
        if (string.IsNullOrWhiteSpace(rawCccd))
        {
            return Result<RecruiterEkycVerificationResultDto>.Failure(
                "Vui lòng quét mã QR trên thẻ CCCD hoặc nhập đầy đủ số CCCD 12 chữ số.");
        }

        var fullName = qrData?.FullName ?? command.DeclaredFullName?.Trim();
        var dobStr = qrData?.DateOfBirth ?? command.DeclaredDateOfBirth?.Trim();
        var genderStr = qrData?.Gender ?? command.DeclaredGender?.Trim();
        var expiryStr = command.DeclaredExpiryDate?.Trim();

        // 3. Kiểm tra cấu trúc 12 số CCCD chuẩn Bộ Công An
        if (!ValidateVietnameseCccd(rawCccd, dobStr, out var cccdValidationError, out var parsedDob, out var inferredGender))
        {
            return Result<RecruiterEkycVerificationResultDto>.Failure(cccdValidationError);
        }

        // 4. Kiểm tra hạn sử dụng thẻ CCCD (nếu có)
        DateOnly? expiryDate = null;
        if (!string.IsNullOrWhiteSpace(expiryStr) && TryParseDate(expiryStr, out var exp))
        {
            expiryDate = exp;
            if (exp < DateOnly.FromDateTime(DateTime.UtcNow))
            {
                return Result<RecruiterEkycVerificationResultDto>.Failure("Thẻ CCCD của bạn đã hết hạn sử dụng. Vui lòng sử dụng thẻ CCCD còn hiệu lực.");
            }
        }

        // 7. Bảo mật 3 lớp cho số CCCD (HMAC-SHA256 Hash + Mask + AES-256-GCM Encryption)
        var citizenIdHash = _cccdSecurityService.ComputeHash(rawCccd);

        // Chống lách lệnh cấm (Anti Ban-Evading): kiểm tra xem CCCD này đã được dùng bởi tài khoản NTD khác chưa
        var isDuplicateCccd = await _recruiterRepository.IsCitizenIdHashUsedByAnotherRecruiterAsync(
            citizenIdHash,
            userId,
            cancellationToken);

        if (isDuplicateCccd)
        {
            return Result<RecruiterEkycVerificationResultDto>.Failure(
                "Số CCCD này đã được sử dụng để xác minh cho một tài khoản Nhà tuyển dụng khác trên hệ thống.");
        }

        var citizenIdMasked = _cccdSecurityService.Mask(rawCccd);
        var citizenIdEncrypted = _cccdSecurityService.Encrypt(rawCccd);

        // 8. Cập nhật bảng Recruiter và đồng bộ thông tin User
        var user = await _userRepository.GetByIdWithRoleAsync(userId, cancellationToken)
            ?? throw new AppException(ErrorCode.AuthenticationRequired);

        var recruiter = await _recruiterRepository.GetByIdAsync(userId, cancellationToken);
        var verifiedFullName = !string.IsNullOrWhiteSpace(fullName)
            ? fullName.ToUpperInvariant()
            : (user.FullName ?? user.Username).ToUpperInvariant();

        var nowUtc = DateTime.UtcNow;

        if (recruiter is null)
        {
            recruiter = new Recruiter
            {
                Id = userId,
                CompanyName = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName,
                Location = new Point(105.8342, 21.0278) { SRID = 4326 },
                IsVerified = false,
                CitizenIdHash = citizenIdHash,
                CitizenIdMasked = citizenIdMasked,
                CitizenIdEncrypted = citizenIdEncrypted,
                VerifiedFullName = verifiedFullName,
                CccdExpiryDate = expiryDate,
                PrivacyConsentAtUtc = consentAtUtc
            };
            await _recruiterRepository.AddAsync(recruiter, cancellationToken);
        }
        else
        {
            recruiter.CitizenIdHash = citizenIdHash;
            recruiter.CitizenIdMasked = citizenIdMasked;
            recruiter.CitizenIdEncrypted = citizenIdEncrypted;
            recruiter.VerifiedFullName = verifiedFullName;
            recruiter.CccdExpiryDate = expiryDate;
            if (recruiter.IsVerified)
            {
                recruiter.VerifiedAtUtc ??= nowUtc;
            }
            recruiter.PrivacyConsentAtUtc = consentAtUtc;
            await _recruiterRepository.UpdateAsync(recruiter, cancellationToken);
        }

        // Đồng bộ tên thật, ngày sinh, giới tính sang bảng users nếu có
        if (!string.IsNullOrWhiteSpace(fullName))
            user.FullName = verifiedFullName;
        if (parsedDob.HasValue)
            user.DateOfBirth = parsedDob.Value;
        if (inferredGender.HasValue)
            user.Gender = inferredGender.Value;
        user.UpdatedAtUtc = nowUtc;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<RecruiterEkycVerificationResultDto>.Success(new RecruiterEkycVerificationResultDto(
            IsVerified: recruiter.IsVerified,
            Message: recruiter.IsVerified
                ? "Cập nhật thông tin CCCD thành công."
                : "Đã lưu thông tin CCCD chính chủ. Vui lòng hoàn tất biểu mẫu xác thực để Manager kiểm tra và cấp dấu đã xác minh.",
            CitizenIdMasked: citizenIdMasked,
            VerifiedFullName: verifiedFullName,
            CccdExpiryDate: expiryDate,
            VerifiedAtUtc: recruiter.VerifiedAtUtc,
            PrivacyConsentAtUtc: consentAtUtc
        ));
    }

    private sealed record CccdQrData(
        string IdNumber,
        string? FullName,
        string? DateOfBirth,
        string? Gender);

    private static bool TryParseCccdQrPayload(string? rawPayload, out CccdQrData? qrData)
    {
        qrData = null;
        if (string.IsNullOrWhiteSpace(rawPayload))
            return false;

        // Định dạng QR CCCD Việt Nam: SốCCCD|SốCMND|HọTên|ddMMyyyy|GiớiTính|NơiThườngTrú|NgàyCấp
        var parts = rawPayload.Trim().Split('|');
        if (parts.Length < 5)
            return false;

        var idNumber = parts[0].Trim();
        if (!Regex.IsMatch(idNumber, @"^\d{12}$"))
            return false;

        var fullName = parts[2].Trim();
        var rawDob = parts[3].Trim();
        string? formattedDob = null;
        if (Regex.IsMatch(rawDob, @"^\d{8}$"))
        {
            formattedDob = $"{rawDob[..2]}/{rawDob[2..4]}/{rawDob[4..8]}";
        }
        else if (!string.IsNullOrWhiteSpace(rawDob))
        {
            formattedDob = rawDob;
        }

        var gender = parts[4].Trim();

        qrData = new CccdQrData(
            IdNumber: idNumber,
            FullName: string.IsNullOrWhiteSpace(fullName) ? null : fullName,
            DateOfBirth: formattedDob,
            Gender: string.IsNullOrWhiteSpace(gender) ? null : gender);
        return true;
    }

    private static bool ValidateVietnameseCccd(
        string cccd,
        string? dobStr,
        out string error,
        out DateOnly? parsedDob,
        out Gender? inferredGender)
    {
        error = string.Empty;
        parsedDob = null;
        inferredGender = null;

        if (!Regex.IsMatch(cccd, @"^\d{12}$"))
        {
            error = "Số CCCD không hợp lệ (phải bao gồm đúng 12 chữ số).";
            return false;
        }

        var provinceCode = cccd[..3];
        if (!ValidProvinceCodes.Contains(provinceCode))
        {
            error = $"Mã tỉnh/thành phố ({provinceCode}) trên số CCCD không hợp lệ theo quy định của Bộ Công An.";
            return false;
        }

        var centuryGenderDigit = cccd[3] - '0';
        var yearDigits = int.Parse(cccd.Substring(4, 2), CultureInfo.InvariantCulture);

        int birthYear = centuryGenderDigit switch
        {
            0 or 1 => 1900 + yearDigits,
            2 or 3 => 2000 + yearDigits,
            _ => 1900 + (centuryGenderDigit / 2) * 100 + yearDigits
        };

        inferredGender = (centuryGenderDigit % 2 == 0) ? Gender.Male : Gender.Female;

        var currentYear = DateTime.UtcNow.Year;
        if (currentYear - birthYear < 18 || birthYear < 1920)
        {
            error = $"Năm sinh trên CCCD ({birthYear}) chưa đủ 18 tuổi hoặc không hợp lệ để đăng ký Nhà tuyển dụng.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(dobStr) && TryParseDate(dobStr, out var dob))
        {
            parsedDob = dob;
            if (dob.Year != birthYear)
            {
                error = $"Năm sinh ({dob.Year}) không khớp với cấu trúc mã định danh trên thẻ CCCD ({birthYear}).";
                return false;
            }
        }

        return true;
    }

    private static bool TryParseDate(string input, out DateOnly result)
    {
        var formats = new[] { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MM-yyyy" };
        return DateOnly.TryParseExact(
            input.Trim(),
            formats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out result);
    }
}
