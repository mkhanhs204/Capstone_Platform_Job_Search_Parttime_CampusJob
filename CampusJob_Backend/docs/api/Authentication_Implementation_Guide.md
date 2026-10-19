# Hướng Dẫn Tự Triển Khai Luồng Authentication (Clean Architecture + SRS + SDD)

Tài liệu này được biên soạn bám sát **100%** theo:
1. **SRS (`SRS.md`)**:
   - **UC-01 (Register Account)** & **Mục III.1.1**: Đăng ký tài khoản (`JOBSEEKER` hoặc `RECRUITER`), tạo hồ sơ ban đầu, gửi mã OTP 6 số qua Email, xác thực OTP để kích hoạt tài khoản (`PENDING_VERIFICATION` $\rightarrow$ `ACTIVE`).
   - **UC-08 (Login System)** & **Mục III.1.2**: Đăng nhập bằng Email/Password, kiểm tra trạng thái tài khoản (`ACTIVE`, `PENDING_VERIFICATION`, `BLOCKED`, `SUSPENDED`, `DEACTIVATED`), trả về mã lỗi chuẩn (`MSG-C01` $\rightarrow$ `MSG-C11`).
   - **UC-09 (Forgot Password)** & **Mục III.1.3**: Yêu cầu khôi phục mật khẩu bằng OTP (không tiết lộ email có tồn tại hay không) và đặt lại mật khẩu mới.
   - **UC-12 (Change Password)** & **Mục III.1.4**: Đổi mật khẩu khi đã đăng nhập (kiểm tra mật khẩu hiện tại, mật khẩu mới phải khác mật khẩu cũ).
   - **UC-14 (Logout System)** & **Mục III.1.5**: Đăng xuất phiên hiện tại hoặc đăng xuất khỏi toàn bộ thiết bị.
2. **SDD (`SDD.md` – Mục I.3 & III.1, III.2)**:
   - **Không tạo bảng MySQL mới cho Refresh Token hay OTP**: MySQL giữ dữ liệu định danh (`users`, `roles`, `jobseeker`, `recruiter`, `recruiter_quotas`), còn **Redis** quản lý phiên (`auth:session:{sid}`), danh sách tối đa 5 thiết bị (`auth:user:{uid}:sessions`), phiên bản xác thực (`auth:user:{uid}:version` – dùng để thu hồi toàn bộ phiên trong $O(1)$ khi đổi mật khẩu/khóa tài khoản) và mã OTP băm HMAC (`auth:otp:{purpose}:{emailHash}`).
   - **Mật khẩu**: Băm bằng thuật toán **PBKDF2-HMAC-SHA512** (210,000 vòng lặp + muối ngẫu nhiên cho từng mật khẩu, so sánh thời gian hằng số `FixedTimeEquals`).
   - **Access Token & Refresh Token**: Access Token ngắn hạn (15 phút) chứa claims `sub` (UserId), `sid` (SessionId), `jti`, `role`, `av` (`auth_version`). Refresh Token dạng opaque `sid.secret` (thời hạn tuyệt đối 7 ngày, **xoay vòng/rotate** mỗi lần refresh và chỉ lưu bản băm HMAC-SHA256 trong Redis).
3. **Cấu trúc Clean Architecture hiện tại của `CampusJob_Backend`**:
   - Không dùng thư viện bên thứ ba rườm rà ở tầng `Application` (giữ nguyên pattern `Command` + `Handler` + `Validator` + `Result<T>` + `AppException`/`ErrorCode` giống hệt module `Community` và `Applications` hiện có).
   - Đảm bảo pass 100% bài test kiến trúc trong `CampusJob.Architecture.Tests` (`Application` không tham chiếu `Infrastructure` hay `API`).

---

## 🗺️ Tổng Quan Luồng Đi Của Dữ Liệu Qua 4 Tầng

```mermaid
flowchart LR
    Client["Client (ReactJS / Flutter)"] --> API["1. CampusJob.API\n(AuthController & JwtBearer)"]
    API --> App["2. CampusJob.Application\n(Features/Identity Handlers)"]
    App --> Domain["3. CampusJob.Domain\n(Entities: User, Role, JobSeeker, Recruiter)"]
    App -.->|Gọi qua Interface| Infra["4. CampusJob.Infrastructure\n(UserRepository, PasswordHasher,\nTokenService, RedisAuthSessionService)"]
    Infra --> MySQL[("MySQL 8")]
    Infra --> Redis[("Redis Cache")]
```

### Thứ tự bạn nên tự code theo từng bước (Từ trong ra ngoài):
- **Bước 1**: Kiểm tra tầng **Domain** & Bổ sung mã lỗi chuẩn vào `ErrorCode.cs` (Tầng **Application**).
- **Bước 2**: Định nghĩa các **Interfaces (Abstractions)** ở tầng **Application** (`IUserRepository`, `IPasswordHasher`, `ITokenService`, `IAuthSessionService`).
- **Bước 3**: Viết các **DTOs, Commands, Validators và Handlers** cho từng API trong `CampusJob.Application/Features/Identity/`.
- **Bước 4**: Triển khai kỹ thuật ở tầng **Infrastructure** (EF Core Repository, PBKDF2 PasswordHasher, JWT/Refresh TokenService, Redis Session & OTP Service).
- **Bước 5**: Hoàn thiện `AuthController` và nâng cấp `AuthenticationExtensions` ở tầng **API** + Đăng ký Dependency Injection (DI).
- **Bước 6**: Build, chạy thử và kiểm thử từng luồng trên Swagger.

---

## BƯỚC 1: Mở Rộng Mã Lỗi Xác Thực Trong `CampusJob.Application`

### 1.1. Tại sao cần làm bước này?
Trong проект hiện tại, `ExceptionHandlingMiddleware.cs` bắt `AppException` và tự động ánh xạ `ErrorType` sang HTTP Status Code chuẩn:
- `ErrorType.Validation` $\rightarrow$ `400 Bad Request`
- `ErrorType.Unauthenticated` $\rightarrow$ `401 Unauthorized`
- `ErrorType.Forbidden` $\rightarrow$ `403 Forbidden`
- `ErrorType.NotFound` $\rightarrow$ `404 Not Found`
- `ErrorType.Conflict` $\rightarrow$ `409 Conflict`

File `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs` đã có sẵn các mã `1001` đến `1004`. Chúng ta bổ sung thêm các mã lỗi cho luồng Auth dựa trên bảng **System Messages (`MSG-C01` $\rightarrow$ `MSG-C11`)** của SRS.

### 1.2. Code cần cập nhật
Mở file `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs` và bổ sung các mã lỗi vùng `10xx` như sau:

```csharp
// File: src/CampusJob.Application/Common/Exceptions/ErrorCode.cs
using CampusJob.Application.Features.Community;

namespace CampusJob.Application.Common.Exceptions;

public sealed class ErrorCode
{
    public int Code { get; }
    public string Message { get; }
    public ErrorType Type { get; }

    private ErrorCode(int code, string message, ErrorType type)
    {
        Code = code;
        Message = message;
        Type = type;
    }

    // ==================== AUTHENTICATION & IDENTITY (1000 - 1099) ====================
    public static readonly ErrorCode AuthenticationRequired =
        new(1001, "Authentication is required to access this resource.", ErrorType.Unauthenticated);

    public static readonly ErrorCode InvalidCredentials =
        new(1002, "Incorrect email or password. Please check again.", ErrorType.Unauthenticated); // SRS MSG-C07

    public static readonly ErrorCode InvalidToken =
        new(1003, "The authentication token is invalid.", ErrorType.Unauthenticated);

    public static readonly ErrorCode TokenExpired =
        new(1004, "Your session has expired. Please sign in again to continue.", ErrorType.Unauthenticated); // SRS MSG-C11

    public static readonly ErrorCode AccountNotVerified =
        new(1005, "Your account is not activated. Please check your email to verify your account.", ErrorType.Forbidden); // SRS MSG-C09

    public static readonly ErrorCode AccountBlockedOrInactive =
        new(1006, "Your account has been blocked or deactivated due to policy violations. Please contact support.", ErrorType.Forbidden); // SRS MSG-C08

    public static readonly ErrorCode EmailAlreadyExists =
        new(1007, "An account with this email address already exists.", ErrorType.Conflict); // SRS BR: Unique email

    public static readonly ErrorCode UsernameAlreadyExists =
        new(1008, "This username is already taken.", ErrorType.Conflict); // SRS BR: Unique username

    public static readonly ErrorCode InvalidOrExpiredOtp =
        new(1009, "The verification code (OTP) is invalid or has expired.", ErrorType.Validation); // SRS UC-01 A2

    public static readonly ErrorCode OtpRateLimitExceeded =
        new(1010, "Please wait at least 60 seconds before requesting a new OTP or try again later.", ErrorType.Validation); // SDD III.1.5

    public static readonly ErrorCode InvalidRegistrationRole =
        new(1011, "Public registration only allows JOBSEEKER or RECRUITER roles.", ErrorType.Validation); // SRS III.1.1

    public static readonly ErrorCode CurrentPasswordIncorrect =
        new(1012, "The current password is incorrect.", ErrorType.Validation); // SRS III.1.4

    public static readonly ErrorCode NewPasswordMustDiffer =
        new(1013, "The new password must be different from your current password.", ErrorType.Validation); // SRS III.1.4

    public static readonly ErrorCode LoginRateLimitExceeded =
        new(1014, "Too many failed login attempts. Please try again in 15 minutes.", ErrorType.Forbidden); // SDD III.1.5

    // ==================== COMMUNITY (6000 - 6099) ====================
    public static readonly ErrorCode CommunityPostNotFound =
        new(6004, "The post was not found.", ErrorType.NotFound);

    public static readonly ErrorCode CommunityInvalidLimit =
        new(6009, "Limit must be between 1 and 50.", ErrorType.Validation);

    public static readonly ErrorCode CommunityTitleTooLong =
        new(6010, "The title must not exceed 50 characters.", ErrorType.Validation);

    public static readonly ErrorCode CommunityContentRequired =
        new(6011, "Post content is required and must not be blank.", ErrorType.Validation);

    public static readonly ErrorCode CommunityContentTooLong =
        new(6012, $"Post content must not exceed {PostValidationRules.MaxContentLength} characters.",
            ErrorType.Validation);

    public static readonly ErrorCode CommunityPostTypeRequired =
        new(6013, "Post type is required.", ErrorType.Validation);

    public static readonly ErrorCode CommunityPostTypeInvalid =
        new(6014, "Post type must be Experience, Tip, or Warning.", ErrorType.Validation);
}
```

---

## BƯỚC 2: Định Nghĩa Các Interfaces (Abstractions) Ở `CampusJob.Application`

### 2.1. Tại sao cần làm bước này?
Theo quy tắc **Dependency Inversion Principle** trong Clean Architecture:
- Tầng `Application` chứa logic nghiệp vụ (Use Cases) nhưng **không được phép biết** mật khẩu được băm thế nào, JWT ký ra sao, Redis lưu key gì, hay EF Core truy vấn MySQL thế nào.
- Do đó, `Application` định nghĩa các **Interfaces (Hợp đồng)** trong thư mục `Abstractions/`, và tầng `Infrastructure` sẽ viết class thực thi (Implementations) cho các interface này.

### 2.2. Tạo `IUserRepository.cs` (Truy vấn User, Role, Profile)
Tạo file mới: `src/CampusJob.Application/Abstractions/Persistence/IUserRepository.cs`

```csharp
// File: src/CampusJob.Application/Abstractions/Persistence/IUserRepository.cs
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IUserRepository
{
    Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default);
    Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default);
    Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default);
    Task AddUserAsync(User user, CancellationToken cancellationToken = default);
    Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default);
    Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default);
}
```

> **Giải thích thiết kế**:
> - Theo **SRS 3.2.5 (`jobseeker`)**, **3.2.6 (`recruiter`)**, và **SDD I.3.29 (`recruiter_quotas`)**: Khi một User đăng ký với vai trò `JOBSEEKER` hoặc `RECRUITER`, hồ sơ tương ứng (`jobseeker` hoặc `recruiter` + `recruiter_quotas`) phải được khởi tạo gắn với `users.id` để tránh lỗi `NullReference` khi họ vào trang cá nhân hoặc mua gói đăng tin sau này.

### 2.3. Tạo `IPasswordHasher.cs` (Băm và kiểm tra mật khẩu)
Tạo thư mục `Security` trong `src/CampusJob.Application/Abstractions/Security/` và tạo file `IPasswordHasher.cs`:

```csharp
// File: src/CampusJob.Application/Abstractions/Security/IPasswordHasher.cs
namespace CampusJob.Application.Abstractions.Security;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string passwordHash);
}
```

### 2.4. Tạo `ITokenService.cs` (Sinh JWT Access Token & Opaque Refresh Token)
Tạo file: `src/CampusJob.Application/Abstractions/Security/ITokenService.cs`

```csharp
// File: src/CampusJob.Application/Abstractions/Security/ITokenService.cs
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Security;

public record GeneratedRefreshToken(
    string SessionId,
    string RawToken,      // Định dạng "{sid}.{secret}" trả về cho Client
    string TokenHash,     // Bản băm HMAC-SHA256 lưu trong Redis
    DateTime ExpiresAtUtc // Thời hạn tuyệt đối 7 ngày theo SDD III.1.1
);

public interface ITokenService
{
    string GenerateAccessToken(User user, string roleName, string sessionId, long authVersion);
    GeneratedRefreshToken GenerateRefreshToken(string? existingSessionId = null, DateTime? existingAbsoluteExpiryUtc = null);
    bool TryParseRefreshToken(string rawRefreshToken, out string sessionId, out string tokenHash);
    int AccessTokenExpirySeconds { get; }
}
```

> **Giải thích theo SDD III.1.1**:
> - Access Token phải chứa `sub` (UserId), `sid` (SessionId), `role` (Tên Role), và `av` (`auth_version`).
> - Refresh Token có định dạng `sid.secret`. Khi xoay vòng (rotate) lúc gọi API `refresh-token`, `SessionId` và `ExpiresAtUtc` (7 ngày kể từ lúc login) **được giữ nguyên** (SDD: *"Absolute validity: 7 days from login; refresh does not extend that deadline. Rotate on EVERY refresh"*), chỉ sinh `secret` mới và `TokenHash` mới!

### 2.5. Tạo `IAuthSessionService.cs` (Quản lý Phiên Redis, `auth_version`, OTP & Rate Limit)
Tạo file: `src/CampusJob.Application/Abstractions/Security/IAuthSessionService.cs`

```csharp
// File: src/CampusJob.Application/Abstractions/Security/IAuthSessionService.cs
namespace CampusJob.Application.Abstractions.Security;

public record AuthSessionData(
    string SessionId,
    string UserId,
    string RefreshTokenHash,
    string ClientType,
    long AuthVersion,
    DateTime IssuedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime LastRotatedAtUtc
);

public enum OtpPurpose
{
    EmailVerification,
    PasswordReset
}

public interface IAuthSessionService
{
    // --- Quản lý Auth Version (Dùng để thu hồi mọi phiên trong O(1)) ---
    Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default);
    Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default);

    // --- Quản lý Session (Tối đa 5 thiết bị đồng thời / user theo SDD III.1.1) ---
    Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default);
    Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default);
    Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken cancellationToken = default);
    Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken cancellationToken = default);
    Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default);
    Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default);

    // --- Quản lý OTP (TTL 5 phút, tối đa 5 lần thử sai, chờ 60s mới được gửi lại theo SDD III.1.2 & III.1.5) ---
    Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default);
    Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default);

    // --- Chống Brute-Force Login (Tối đa 5 lần sai / 15 phút / tài khoản theo SDD III.1.5) ---
    Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default);
    Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default);
    Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default);
}
```

---

## BƯỚC 3: Xây Dựng Các Use Cases Trong `CampusJob.Application/Features/Identity`

Trong `CleanArchitecture.md`, module xác thực được đặt tên là `Identity`. Bạn hãy tạo cấu trúc thư mục sau trong `src/CampusJob.Application/Features/Identity/`:

```text
src/CampusJob.Application/Features/Identity/
├── AuthValidationRules.cs
├── DTOs/
│   └── AuthDtos.cs
└── Commands/
    ├── Register/
    │   ├── RegisterCommand.cs
    │   └── RegisterHandler.cs
    ├── VerifyEmailOtp/
    │   ├── VerifyEmailOtpCommand.cs
    │   └── VerifyEmailOtpHandler.cs
    ├── ResendOtp/
    │   ├── ResendOtpCommand.cs
    │   └── ResendOtpHandler.cs
    ├── Login/
    │   ├── LoginCommand.cs
    │   └── LoginHandler.cs
    ├── RefreshToken/
    │   ├── RefreshTokenCommand.cs
    │   └── RefreshTokenHandler.cs
    ├── Logout/
    │   ├── LogoutCommand.cs
    │   └── LogoutHandler.cs
    ├── ForgotPassword/
    │   ├── ForgotPasswordCommand.cs
    │   └── ForgotPasswordHandler.cs
    ├── ResetPassword/
    │   ├── ResetPasswordCommand.cs
    │   └── ResetPasswordHandler.cs
    └── ChangePassword/
        ├── ChangePasswordCommand.cs
        └── ChangePasswordHandler.cs
```

### 3.1. Tạo `AuthValidationRules.cs` & `DTOs/AuthDtos.cs`
Tạo file `src/CampusJob.Application/Features/Identity/AuthValidationRules.cs` (gom toàn bộ hằng số và các hàm kiểm tra dữ liệu đầu vào của phân hệ Identity vào một class tĩnh duy nhất, đồng bộ với `PostValidationRules.cs` của dự án):

```csharp
// File: src/CampusJob.Application/Features/Identity/AuthValidationRules.cs
using System.Text.RegularExpressions;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Identity.Commands.ChangePassword;
using CampusJob.Application.Features.Identity.Commands.ForgotPassword;
using CampusJob.Application.Features.Identity.Commands.Login;
using CampusJob.Application.Features.Identity.Commands.Register;
using CampusJob.Application.Features.Identity.Commands.ResetPassword;

namespace CampusJob.Application.Features.Identity;

public static class AuthValidationRules
{
    public const int MinPasswordLength = 8; // SRS MSG-C05: ít nhất 8 ký tự, có chữ số và ký tự đặc biệt
    public const int MaxEmailLength = 100;
    public const int MaxUsernameLength = 50;
    public const int MaxFullNameLength = 100;
    public const int MaxPhoneLength = 20;

    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex PhoneRegex = new(
        @"^\+?[0-9]{9,15}$",
        RegexOptions.Compiled);

    public static bool IsValidEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email) && email.Length <= MaxEmailLength && EmailRegex.IsMatch(email);

    public static bool IsValidPhone(string? phone) =>
        !string.IsNullOrWhiteSpace(phone) && phone.Length <= MaxPhoneLength && PhoneRegex.IsMatch(phone);

    public static bool IsStrongPassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinPasswordLength)
            return false;

        bool hasDigit = password.Any(char.IsDigit);
        bool hasSpecial = password.Any(ch => !char.IsLetterOrDigit(ch));
        return hasDigit && hasSpecial;
    }

    public static void ValidateRegister(RegisterCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(command.FullName))
            errors[nameof(command.FullName)] = new[] { "This field is required." }; // MSG-C01
        else if (command.FullName.Length > MaxFullNameLength)
            errors[nameof(command.FullName)] = new[] { $"The input exceeds the maximum length of {MaxFullNameLength} characters." }; // MSG-C02

        if (string.IsNullOrWhiteSpace(command.Username))
            errors[nameof(command.Username)] = new[] { "This field is required." };
        else if (command.Username.Length > MaxUsernameLength)
            errors[nameof(command.Username)] = new[] { $"The input exceeds the maximum length of {MaxUsernameLength} characters." };

        if (!IsValidEmail(command.Email))
            errors[nameof(command.Email)] = new[] { "Invalid email format. Please enter a valid email address." }; // MSG-C03

        if (!string.IsNullOrWhiteSpace(command.PhoneNumber) && !IsValidPhone(command.PhoneNumber))
            errors[nameof(command.PhoneNumber)] = new[] { "Invalid phone number format. Please enter 9-15 digits." }; // MSG-C04

        if (!IsStrongPassword(command.Password))
            errors[nameof(command.Password)] = new[] { "Password must be at least 8 characters long and include a number and a special character." }; // MSG-C05

        if (command.Password != command.ConfirmPassword)
            errors[nameof(command.ConfirmPassword)] = new[] { "Passwords do not match." }; // MSG-C06

        if (!command.AgreeTerms)
            errors[nameof(command.AgreeTerms)] = new[] { "You must agree to the terms and conditions." };

        var normalizedRole = command.AccountType?.Trim().ToUpperInvariant();
        if (normalizedRole != "JOBSEEKER" && normalizedRole != "RECRUITER")
            errors[nameof(command.AccountType)] = new[] { "Public registration only permits JOBSEEKER or RECRUITER." };

        if (normalizedRole == "RECRUITER" && string.IsNullOrWhiteSpace(command.CompanyName))
            errors[nameof(command.CompanyName)] = new[] { "Company name is required for Recruiter registration." };

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    public static void ValidateLogin(LoginCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(command.Email))
            errors[nameof(command.Email)] = new[] { "This field is required." };

        if (string.IsNullOrWhiteSpace(command.Password))
            errors[nameof(command.Password)] = new[] { "This field is required." };

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    public static void ValidateForgotPassword(ForgotPasswordCommand command)
    {
        if (!IsValidEmail(command.Email))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                [nameof(command.Email)] = new[] { "Invalid email format. Please enter a valid email address." }
            });
        }
    }

    public static void ValidateResetPassword(ResetPasswordCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (!IsValidEmail(command.Email))
            errors[nameof(command.Email)] = new[] { "Invalid email format. Please enter a valid email address." };

        if (string.IsNullOrWhiteSpace(command.OtpCode))
            errors[nameof(command.OtpCode)] = new[] { "This field is required." };

        if (!IsStrongPassword(command.NewPassword))
            errors[nameof(command.NewPassword)] = new[] { "Password must be at least 8 characters long and include a number and a special character." };

        if (command.NewPassword != command.ConfirmNewPassword)
            errors[nameof(command.ConfirmNewPassword)] = new[] { "Passwords do not match." };

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    public static void ValidateChangePassword(ChangePasswordCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(command.CurrentPassword))
            errors[nameof(command.CurrentPassword)] = new[] { "This field is required." };

        if (!IsStrongPassword(command.NewPassword))
            errors[nameof(command.NewPassword)] = new[] { "Password must be at least 8 characters long and include a number and a special character." };

        if (command.NewPassword != command.ConfirmNewPassword)
            errors[nameof(command.ConfirmNewPassword)] = new[] { "Passwords do not match." };

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
```

Tạo file `src/CampusJob.Application/Features/Identity/DTOs/AuthDtos.cs`:

```csharp
// File: src/CampusJob.Application/Features/Identity/DTOs/AuthDtos.cs
namespace CampusJob.Application.Features.Identity.DTOs;

public record UserAuthDto(
    string Id,
    string Username,
    string Email,
    string? FullName,
    string Role,
    string AccountStatus,
    string? AvatarUrl
);

public record AuthTokensResultDto(
    string AccessToken,
    string RefreshToken, // Controller sẽ quyết định gắn vào HttpOnly Cookie (Web) hoặc trả qua JSON (Mobile)
    int ExpiresInSeconds,
    DateTime RefreshTokenExpiresAtUtc,
    UserAuthDto User
);

public record RegisterResultDto(
    string UserId,
    string Email,
    string AccountStatus,
    string Message
);
```

---

### 3.2. Luồng 1: Đăng Ký Tài Khoản (`Register`) – UC-01 & SRS III.1.1

1. **Tạo `RegisterCommand.cs`**:
```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/Register/RegisterCommand.cs
namespace CampusJob.Application.Features.Identity.Commands.Register;

public class RegisterCommand
{
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string AccountType { get; set; } = "JOBSEEKER"; // "JOBSEEKER" hoặc "RECRUITER"
    public string? CompanyName { get; set; }               // Bắt buộc nếu AccountType == "RECRUITER"
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
    public bool AgreeTerms { get; set; }
}
```

2. **Tạo `RegisterHandler.cs`**:
```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/Register/RegisterHandler.cs
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Identity.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Identity.Commands.Register;

public class RegisterHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthSessionService _authSessionService;
    private readonly IEmailSender _emailSender;

    public RegisterHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IAuthSessionService authSessionService,
        IEmailSender emailSender)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _authSessionService = authSessionService;
        _emailSender = emailSender;
    }

    public async Task<Result<RegisterResultDto>> HandleAsync(RegisterCommand command, CancellationToken cancellationToken = default)
    {
        // 1. Validate dữ liệu đầu vào bằng AuthValidationRules
        AuthValidationRules.ValidateRegister(command);

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();
        var normalizedUsername = command.Username.Trim();
        var normalizedRole = command.AccountType.Trim().ToUpperInvariant();

        // 2. Kiểm tra trùng Email và Username (SRS 3.2.2)
        if (await _userRepository.ExistsByEmailAsync(normalizedEmail, cancellationToken))
            throw new AppException(ErrorCode.EmailAlreadyExists);

        if (await _userRepository.ExistsByUsernameAsync(normalizedUsername, cancellationToken))
            throw new AppException(ErrorCode.UsernameAlreadyExists);

        // 3. Lấy Role từ bảng roles
        var role = await _userRepository.GetRoleByNameAsync(normalizedRole, cancellationToken);
        if (role == null)
            throw new AppException(ErrorCode.InvalidRegistrationRole);

        // 4. Tạo thực thể User ở trạng thái PENDING_VERIFICATION
        var nowUtc = DateTime.UtcNow;
        var userId = Guid.NewGuid().ToString();

        var user = new User
        {
            Id = userId,
            Username = normalizedUsername,
            Email = normalizedEmail,
            PasswordHash = _passwordHasher.HashPassword(command.Password),
            FullName = command.FullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber) ? null : command.PhoneNumber.Trim(),
            AccountStatus = AccountStatus.PendingVerification,
            RoleId = role.Id,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

        await _userRepository.AddUserAsync(user, cancellationToken);

        // 5. Tạo hồ sơ phụ thuộc theo Role (Lưu ý: cột location là POINT SRID 4326 NOT NULL trong MySQL)
        var defaultPoint = new Point(105.8342, 21.0278) { SRID = 4326 }; // Tọa độ mặc định (Hà Nội) cho tới khi user cập nhật

        if (normalizedRole == "JOBSEEKER")
        {
            var jobSeeker = new JobSeeker
            {
                Id = userId,
                Location = defaultPoint,
                ProfileVisibility = ProfileVisibility.Hidden
            };
            await _userRepository.AddJobSeekerProfileAsync(jobSeeker, cancellationToken);
        }
        else if (normalizedRole == "RECRUITER")
        {
            var recruiter = new Recruiter
            {
                Id = userId,
                CompanyName = command.CompanyName!.Trim(),
                Location = defaultPoint,
                IsVerified = false
            };
            var quota = new RecruiterQuota
            {
                RecruiterId = userId,
                NormalPostsRemaining = 0,
                UrgentPostsRemaining = 0
            };
            await _userRepository.AddRecruiterProfileAsync(recruiter, quota, cancellationToken);
        }

        // 6. Lưu vào MySQL
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // 7. Sinh mã OTP 6 số, lưu bản băm HMAC vào Redis (TTL 5 phút) và gửi qua Email
        var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
            normalizedEmail,
            OtpPurpose.EmailVerification,
            cancellationToken);

        await _emailSender.SendEmailAsync(
            normalizedEmail,
            "[CampusJob] Mã xác thực tài khoản (OTP)",
            $"<p>Xin chào <b>{user.FullName}</b>,</p><p>Mã OTP kích hoạt tài khoản của bạn là: <b>{otpCode}</b> (có hiệu lực trong 5 phút).</p>",
            cancellationToken);

        return Result<RegisterResultDto>.Success(new RegisterResultDto(
            user.Id,
            user.Email,
            "PENDING_VERIFICATION",
            "Registration successful. Please check your email for the 6-digit OTP to activate your account."));
    }
}
```

---

### 3.3. Luồng 2: Xác Thực Email OTP (`VerifyEmailOtp`) & Gửi Lại OTP (`ResendOtp`)

1. **Tạo `VerifyEmailOtpCommand.cs` và `VerifyEmailOtpHandler.cs`**:
```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/VerifyEmailOtp/VerifyEmailOtpCommand.cs
namespace CampusJob.Application.Features.Identity.Commands.VerifyEmailOtp;

public class VerifyEmailOtpCommand
{
    public string Email { get; set; } = string.Empty;
    public string OtpCode { get; set; } = string.Empty;
}
```

```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/VerifyEmailOtp/VerifyEmailOtpHandler.cs
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Identity.Commands.VerifyEmailOtp;

public class VerifyEmailOtpHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuthSessionService _authSessionService;

    public VerifyEmailOtpHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IAuthSessionService authSessionService)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _authSessionService = authSessionService;
    }

    public async Task<Result<string>> HandleAsync(VerifyEmailOtpCommand command, CancellationToken cancellationToken = default)
    {
        if (!AuthValidationRules.IsValidEmail(command.Email) || string.IsNullOrWhiteSpace(command.OtpCode))
            throw new AppException(ErrorCode.InvalidOrExpiredOtp);

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();

        // 1. Kiểm tra và tiêu hủy OTP nguyên tử (atomic) trên Redis
        var isOtpValid = await _authSessionService.VerifyAndConsumeOtpAsync(
            normalizedEmail,
            OtpPurpose.EmailVerification,
            command.OtpCode.Trim(),
            cancellationToken);

        if (!isOtpValid)
            throw new AppException(ErrorCode.InvalidOrExpiredOtp);

        // 2. Cập nhật trạng thái User sang ACTIVE trong MySQL (SDD III.1.2)
        var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);
        if (user == null)
            throw new AppException(ErrorCode.InvalidOrExpiredOtp);

        if (user.AccountStatus == AccountStatus.PendingVerification)
        {
            user.AccountStatus = AccountStatus.Active;
            user.EmailVerifiedAtUtc = DateTime.UtcNow;
            user.UpdatedAtUtc = DateTime.UtcNow;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // 3. Khởi tạo auth_version = 1 trên Redis cho tài khoản mới
        await _authSessionService.GetOrCreateUserAuthVersionAsync(user.Id, cancellationToken);

        return Result<string>.Success("Email verified successfully. Your account is now active.");
    }
}
```

2. **Tạo `ResendOtpCommand.cs` và `ResendOtpHandler.cs`**:
```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/ResendOtp/ResendOtpCommand.cs
namespace CampusJob.Application.Features.Identity.Commands.ResendOtp;

public class ResendOtpCommand
{
    public string Email { get; set; } = string.Empty;
}
```

```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/ResendOtp/ResendOtpHandler.cs
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Identity.Commands.ResendOtp;

public class ResendOtpHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IAuthSessionService _authSessionService;
    private readonly IEmailSender _emailSender;

    public ResendOtpHandler(
        IUserRepository userRepository,
        IAuthSessionService authSessionService,
        IEmailSender emailSender)
    {
        _userRepository = userRepository;
        _authSessionService = authSessionService;
        _emailSender = emailSender;
    }

    public async Task<Result<string>> HandleAsync(ResendOtpCommand command, CancellationToken cancellationToken = default)
    {
        if (!AuthValidationRules.IsValidEmail(command.Email))
            return Result<string>.Success("If your account is pending verification, a new OTP has been sent.");

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();
        var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);

        // Chỉ gửi lại nếu tài khoản đang ở trạng thái PENDING_VERIFICATION
        if (user != null && user.AccountStatus == AccountStatus.PendingVerification)
        {
            var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
                normalizedEmail,
                OtpPurpose.EmailVerification,
                cancellationToken);

            await _emailSender.SendEmailAsync(
                normalizedEmail,
                "[CampusJob] Mã xác thực tài khoản mới (OTP)",
                $"<p>Mã OTP mới của bạn là: <b>{otpCode}</b> (có hiệu lực trong 5 phút).</p>",
                cancellationToken);
        }

        return Result<string>.Success("If your account is pending verification, a new OTP has been sent.");
    }
}
```

---

### 3.4. Luồng 3: Đăng Nhập (`Login`) – UC-08, SRS III.1.2 & SDD III.1.2

1. **Tạo `LoginCommand.cs`**:
```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/Login/LoginCommand.cs
namespace CampusJob.Application.Features.Identity.Commands.Login;

public class LoginCommand
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ClientType { get; set; } = "WEB"; // "WEB" (ReactJS) hoặc "MOBILE" (Flutter)
}
```

2. **Tạo `LoginHandler.cs`**:
```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/Login/LoginHandler.cs
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Identity.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Identity.Commands.Login;

public class LoginHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IAuthSessionService _authSessionService;

    public LoginHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IAuthSessionService authSessionService)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _authSessionService = authSessionService;
    }

    public async Task<Result<AuthTokensResultDto>> HandleAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        AuthValidationRules.ValidateLogin(command);

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();

        // 1. Kiểm tra Rate Limit đăng nhập (Tối đa 5 lần sai / 15 phút theo SDD III.1.5)
        if (!await _authSessionService.IsLoginAllowedAsync(normalizedEmail, cancellationToken))
            throw new AppException(ErrorCode.LoginRateLimitExceeded);

        // 2. Tìm User kèm Role từ MySQL
        var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);
        if (user == null || !_passwordHasher.VerifyPassword(command.Password, user.PasswordHash))
        {
            await _authSessionService.RecordFailedLoginAsync(normalizedEmail, cancellationToken);
            throw new AppException(ErrorCode.InvalidCredentials); // SRS MSG-C07: Không tiết lộ sai email hay sai password
        }

        // 3. Kiểm tra trạng thái tài khoản (SRS UC-08 A2, MSG-C08, MSG-C09)
        if (user.AccountStatus == AccountStatus.PendingVerification)
            throw new AppException(ErrorCode.AccountNotVerified);

        if (user.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);

        // 4. Xóa bộ đếm đăng nhập sai sau khi xác thực mật khẩu thành công
        await _authSessionService.ClearFailedLoginAsync(normalizedEmail, cancellationToken);

        // 5. Lấy auth_version hiện tại của User từ Redis (SDD III.1.1)
        var authVersion = await _authSessionService.GetOrCreateUserAuthVersionAsync(user.Id, cancellationToken);

        // 6. Sinh Refresh Token (sid.secret) và JWT Access Token (15 phút)
        var refreshToken = _tokenService.GenerateRefreshToken();
        var roleName = user.Role.Name.ToUpperInvariant();
        var accessToken = _tokenService.GenerateAccessToken(user, roleName, refreshToken.SessionId, authVersion);

        // 7. Lưu phiên vào Redis (Tự động giới hạn tối đa 5 thiết bị / user theo SDD III.1.1)
        var nowUtc = DateTime.UtcNow;
        var sessionData = new AuthSessionData(
            SessionId: refreshToken.SessionId,
            UserId: user.Id,
            RefreshTokenHash: refreshToken.TokenHash,
            ClientType: string.IsNullOrWhiteSpace(command.ClientType) ? "WEB" : command.ClientType.ToUpperInvariant(),
            AuthVersion: authVersion,
            IssuedAtUtc: nowUtc,
            ExpiresAtUtc: refreshToken.ExpiresAtUtc,
            LastRotatedAtUtc: nowUtc
        );

        await _authSessionService.CreateSessionAsync(sessionData, cancellationToken);

        var userDto = new UserAuthDto(
            user.Id,
            user.Username,
            user.Email,
            user.FullName,
            roleName,
            user.AccountStatus.ToString().ToUpperInvariant(),
            user.AvatarUrl
        );

        return Result<AuthTokensResultDto>.Success(new AuthTokensResultDto(
            AccessToken: accessToken,
            RefreshToken: refreshToken.RawToken,
            ExpiresInSeconds: _tokenService.AccessTokenExpirySeconds,
            RefreshTokenExpiresAtUtc: refreshToken.ExpiresAtUtc,
            User: userDto
        ));
    }
}
```

---

### 3.5. Luồng 4: Làm Mới Token (`RefreshToken`) – SDD III.1.1 & III.1.2

> **Điểm cốt lõi từ SDD III.1.2**:
> - Giải mã chuỗi `sid.secret`, lấy `session` từ Redis theo `sid`.
> - Nếu `RefreshTokenHash` gửi lên **không khớp** với bản băm đang lưu trong Redis $\rightarrow$ phát hiện **Refresh Token Reuse** (Token cũ bị đánh cắp hoặc dùng lại) $\rightarrow$ **Lập tức xóa phiên `sid`** và trả về `401 Unauthorized`!
> - Tải lại `User` và `Role` từ MySQL để đảm bảo tài khoản vẫn đang `ACTIVE` và cập nhật đúng Role hiện hành.
> - **Xoay vòng (Rotate)** Refresh Token: tạo `secret` mới nhưng **giữ nguyên `ExpiresAtUtc` ban đầu (7 ngày từ lúc login)**.

Tạo `RefreshTokenCommand.cs` và `RefreshTokenHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/RefreshToken/RefreshTokenCommand.cs
namespace CampusJob.Application.Features.Identity.Commands.RefreshToken;

public class RefreshTokenCommand
{
    public string RefreshToken { get; set; } = string.Empty;
}
```

```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/RefreshToken/RefreshTokenHandler.cs
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Identity.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Identity.Commands.RefreshToken;

public class RefreshTokenHandler
{
    private readonly IUserRepository _userRepository;
    private readonly ITokenService _tokenService;
    private readonly IAuthSessionService _authSessionService;

    public RefreshTokenHandler(
        IUserRepository userRepository,
        ITokenService tokenService,
        IAuthSessionService authSessionService)
    {
        _userRepository = userRepository;
        _tokenService = tokenService;
        _authSessionService = authSessionService;
    }

    public async Task<Result<AuthTokensResultDto>> HandleAsync(RefreshTokenCommand command, CancellationToken cancellationToken = default)
    {
        // 1. Tách sid và băm HMAC từ chuỗi "sid.secret"
        if (!_tokenService.TryParseRefreshToken(command.RefreshToken, out var sessionId, out var incomingHash))
            throw new AppException(ErrorCode.InvalidToken);

        // 2. Đọc phiên từ Redis
        var session = await _authSessionService.GetSessionAsync(sessionId, cancellationToken);
        var nowUtc = DateTime.UtcNow;

        if (session == null || session.ExpiresAtUtc <= nowUtc)
            throw new AppException(ErrorCode.TokenExpired);

        // 3. Kiểm tra auth_version của User trên Redis
        var currentAuthVersion = await _authSessionService.GetOrCreateUserAuthVersionAsync(session.UserId, cancellationToken);
        if (session.AuthVersion != currentAuthVersion)
        {
            await _authSessionService.RevokeSessionAsync(sessionId, session.UserId, cancellationToken);
            throw new AppException(ErrorCode.TokenExpired);
        }

        // 4. Tải lại User & Role từ MySQL để kiểm tra trạng thái tài khoản (SDD III.1.2)
        var user = await _userRepository.GetByIdWithRoleAsync(session.UserId, cancellationToken);
        if (user == null || user.AccountStatus != AccountStatus.Active)
        {
            await _authSessionService.RevokeSessionAsync(sessionId, session.UserId, cancellationToken);
            throw new AppException(ErrorCode.AccountBlockedOrInactive);
        }

        // 5. Sinh Refresh Token mới (giữ nguyên SessionId và ExpiresAtUtc 7 ngày ban đầu)
        var rotatedRefresh = _tokenService.GenerateRefreshToken(sessionId, session.ExpiresAtUtc);

        // 6. Xoay vòng nguyên tử (CAS) trên Redis: Nếu incomingHash != session.RefreshTokenHash -> Thu hồi phiên ngay!
        var rotatedSuccess = await _authSessionService.RotateRefreshTokenAsync(
            sessionId,
            expectedOldHash: incomingHash,
            newHash: rotatedRefresh.TokenHash,
            nowUtc: nowUtc,
            cancellationToken: cancellationToken);

        if (!rotatedSuccess)
        {
            // Phát hiện Refresh Token Reuse -> Thu hồi phiên để bảo vệ người dùng (SDD III.1.2)
            await _authSessionService.RevokeSessionAsync(sessionId, session.UserId, cancellationToken);
            throw new AppException(ErrorCode.InvalidToken);
        }

        // 7. Cấp Access Token mới (15 phút)
        var roleName = user.Role.Name.ToUpperInvariant();
        var newAccessToken = _tokenService.GenerateAccessToken(user, roleName, sessionId, currentAuthVersion);

        var userDto = new UserAuthDto(
            user.Id,
            user.Username,
            user.Email,
            user.FullName,
            roleName,
            user.AccountStatus.ToString().ToUpperInvariant(),
            user.AvatarUrl
        );

        return Result<AuthTokensResultDto>.Success(new AuthTokensResultDto(
            AccessToken: newAccessToken,
            RefreshToken: rotatedRefresh.RawToken,
            ExpiresInSeconds: _tokenService.AccessTokenExpirySeconds,
            RefreshTokenExpiresAtUtc: rotatedRefresh.ExpiresAtUtc,
            User: userDto
        ));
    }
}
```

---

### 3.6. Luồng 5: Đăng Xuất (`Logout` & `LogoutAll`) – UC-14 & SDD III.1.2

Tạo `LogoutCommand.cs` và `LogoutHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/Logout/LogoutCommand.cs
namespace CampusJob.Application.Features.Identity.Commands.Logout;

public class LogoutCommand
{
    public string UserId { get; set; } = string.Empty;
    public string? SessionId { get; set; }
    public bool LogoutAllDevices { get; set; } = false;
}
```

```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/Logout/LogoutHandler.cs
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Identity.Commands.Logout;

public class LogoutHandler
{
    private readonly IAuthSessionService _authSessionService;

    public LogoutHandler(IAuthSessionService authSessionService)
    {
        _authSessionService = authSessionService;
    }

    public async Task<Result<string>> HandleAsync(LogoutCommand command, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.UserId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (command.LogoutAllDevices)
        {
            // SDD III.1.2: Tăng auth_version lên 1 đơn vị để vô hiệu hóa mọi JWT & Session ngay lập tức
            await _authSessionService.RevokeAllUserSessionsAsync(command.UserId, cancellationToken);
            return Result<string>.Success("Logged out from all devices successfully.");
        }

        if (!string.IsNullOrWhiteSpace(command.SessionId))
        {
            // SDD III.1.2: Xóa auth:session:{sid} và SREM khỏi danh sách thiết bị của user
            await _authSessionService.RevokeSessionAsync(command.SessionId, command.UserId, cancellationToken);
        }

        return Result<string>.Success("Logged out successfully.");
    }
}
```

---

### 3.7. Luồng 6: Quên Mật Khẩu (`ForgotPassword`) & Đặt Lại Mật Khẩu (`ResetPassword`) – UC-09

1. **Tạo `ForgotPasswordCommand.cs` và `ForgotPasswordHandler.cs`**:
```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/ForgotPassword/ForgotPasswordCommand.cs
namespace CampusJob.Application.Features.Identity.Commands.ForgotPassword;

public class ForgotPasswordCommand
{
    public string Email { get; set; } = string.Empty;
}
```

```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/ForgotPassword/ForgotPasswordHandler.cs
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Identity.Commands.ForgotPassword;

public class ForgotPasswordHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IAuthSessionService _authSessionService;
    private readonly IEmailSender _emailSender;

    public ForgotPasswordHandler(
        IUserRepository userRepository,
        IAuthSessionService authSessionService,
        IEmailSender emailSender)
    {
        _userRepository = userRepository;
        _authSessionService = authSessionService;
        _emailSender = emailSender;
    }

    public async Task<Result<string>> HandleAsync(ForgotPasswordCommand command, CancellationToken cancellationToken = default)
    {
        AuthValidationRules.ValidateForgotPassword(command);

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();
        var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);

        // SRS UC-09 A1 & SDD III.1.2: Không tiết lộ email có tồn tại trong hệ thống hay không!
        if (user != null && user.AccountStatus == AccountStatus.Active)
        {
            var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
                normalizedEmail,
                OtpPurpose.PasswordReset,
                cancellationToken);

            await _emailSender.SendEmailAsync(
                normalizedEmail,
                "[CampusJob] Mã khôi phục mật khẩu (OTP)",
                $"<p>Xin chào <b>{user.FullName}</b>,</p><p>Mã OTP để đặt lại mật khẩu của bạn là: <b>{otpCode}</b> (hiệu lực 5 phút).</p>",
                cancellationToken);
        }

        return Result<string>.Success("If an active account is associated with this email, a recovery code has been sent.");
    }
}
```

2. **Tạo `ResetPasswordCommand.cs` và `ResetPasswordHandler.cs`**:
```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/ResetPassword/ResetPasswordCommand.cs
namespace CampusJob.Application.Features.Identity.Commands.ResetPassword;

public class ResetPasswordCommand
{
    public string Email { get; set; } = string.Empty;
    public string OtpCode { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
```

```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/ResetPassword/ResetPasswordHandler.cs
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Identity.Commands.ResetPassword;

public class ResetPasswordHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthSessionService _authSessionService;

    public ResetPasswordHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IAuthSessionService authSessionService)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _authSessionService = authSessionService;
    }

    public async Task<Result<string>> HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken = default)
    {
        AuthValidationRules.ValidateResetPassword(command);

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();

        // 1. Kiểm tra và tiêu hủy OTP khôi phục mật khẩu
        var isOtpValid = await _authSessionService.VerifyAndConsumeOtpAsync(
            normalizedEmail,
            OtpPurpose.PasswordReset,
            command.OtpCode.Trim(),
            cancellationToken);

        if (!isOtpValid)
            throw new AppException(ErrorCode.InvalidOrExpiredOtp);

        var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);
        if (user == null)
            throw new AppException(ErrorCode.InvalidOrExpiredOtp);

        // 2. Thu hồi toàn bộ phiên đăng nhập cũ trên Redis TRƯỚC khi cập nhật DB (SDD III.1.1 & III.1.2)
        await _authSessionService.RevokeAllUserSessionsAsync(user.Id, cancellationToken);

        // 3. Cập nhật mật khẩu mới vào MySQL
        user.PasswordHash = _passwordHasher.HashPassword(command.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success("Your password has been reset successfully. Please sign in with your new password.");
    }
}
```

---

### 3.8. Luồng 7: Đổi Mật Khẩu Khi Đã Đăng Nhập (`ChangePassword`) – UC-12 & SRS III.1.4

Tạo `ChangePasswordCommand.cs` và `ChangePasswordHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/ChangePassword/ChangePasswordCommand.cs
namespace CampusJob.Application.Features.Identity.Commands.ChangePassword;

public class ChangePasswordCommand
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
```

```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/ChangePassword/ChangePasswordHandler.cs
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Identity.Commands.ChangePassword;

public class ChangePasswordHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthSessionService _authSessionService;

    public ChangePasswordHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IAuthSessionService authSessionService)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _authSessionService = authSessionService;
    }

    public async Task<Result<string>> HandleAsync(
        ChangePasswordCommand command,
        string currentUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(currentUserId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        AuthValidationRules.ValidateChangePassword(command);

        if (command.CurrentPassword == command.NewPassword)
            throw new AppException(ErrorCode.NewPasswordMustDiffer);

        var user = await _userRepository.GetByIdWithRoleAsync(currentUserId, cancellationToken);
        if (user == null)
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Xác minh mật khẩu hiện tại (SRS III.1.4)
        if (!_passwordHasher.VerifyPassword(command.CurrentPassword, user.PasswordHash))
            throw new AppException(ErrorCode.CurrentPasswordIncorrect);

        // 2. Tăng auth_version trên Redis để thu hồi toàn bộ các phiên cũ (SDD III.1.1)
        await _authSessionService.RevokeAllUserSessionsAsync(user.Id, cancellationToken);

        // 3. Lưu mật khẩu mới
        user.PasswordHash = _passwordHasher.HashPassword(command.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success("Password changed successfully. Please sign in again.");
    }
}
```

---

## BƯỚC 4: Triển Khai Hạ Tầng Kỹ Thuật Ở `CampusJob.Infrastructure`

Bây giờ chúng ta viết các class thực thi cho 4 interface đã tạo ở Bước 2.

### 4.1. Tạo `UserRepository.cs`
Tạo file: `src/CampusJob.Infrastructure/Persistence/Repositories/UserRepository.cs`

```csharp
// File: src/CampusJob.Infrastructure/Persistence/Repositories/UserRepository.cs
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class UserRepository : IUserRepository
{
    private readonly CampusJobDbContext _dbContext;

    public UserRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
    }

    public async Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
    }

    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Users
            .AnyAsync(u => u.Email == email, cancellationToken);
    }

    public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Users
            .AnyAsync(u => u.Username == username, cancellationToken);
    }

    public async Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Roles
            .FirstOrDefaultAsync(r => r.Name == roleName, cancellationToken);
    }

    public async Task AddUserAsync(User user, CancellationToken cancellationToken = default)
    {
        await _dbContext.Users.AddAsync(user, cancellationToken);
    }

    public async Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default)
    {
        await _dbContext.JobSeekers.AddAsync(jobSeeker, cancellationToken);
    }

    public async Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default)
    {
        await _dbContext.Recruiters.AddAsync(recruiter, cancellationToken);
        await _dbContext.RecruiterQuotas.AddAsync(quota, cancellationToken);
    }
}
```

---

### 4.2. Tạo `PasswordHasher.cs` (Dùng `BCrypt.Net-Next`)
1. Cài đặt gói NuGet `BCrypt.Net-Next` vào project `CampusJob.Infrastructure`:
```bash
dotnet add src/CampusJob.Infrastructure/CampusJob.Infrastructure.csproj package BCrypt.Net-Next
```
2. Tạo file: `src/CampusJob.Infrastructure/Security/PasswordHasher.cs`

```csharp
// File: src/CampusJob.Infrastructure/Security/PasswordHasher.cs
using CampusJob.Application.Abstractions.Security;

namespace CampusJob.Infrastructure.Security;

/// <summary>
/// Thực thi băm mật khẩu bằng BCrypt (tự động sinh và nhúng per-password salt vào chuỗi hash 60 ký tự).
/// </summary>
public class PasswordHasher : IPasswordHasher
{
    public string HashPassword(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password);
    }

    public bool VerifyPassword(string password, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(passwordHash))
            return false;

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, passwordHash);
        }
        catch
        {
            return false;
        }
    }
}
```

---

### 4.3. Nâng Cấp `TokenService.cs` (JWT + Opaque Refresh Token `sid.secret`)
Mở file `src/CampusJob.Infrastructure/Security/TokenService.cs` và thay thế placeholder bằng code thực tế:

```csharp
// File: src/CampusJob.Infrastructure/Security/TokenService.cs
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CampusJob.Infrastructure.Security;

public class TokenService : ITokenService
{
    private readonly string _secretKey;
    private readonly string _pepper;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _expiryMinutes;

    public int AccessTokenExpirySeconds => _expiryMinutes * 60;

    public TokenService(IConfiguration configuration)
    {
        _secretKey = configuration["Jwt:SecretKey"] ?? "your-jwt-secret-key-at-least-32-chars";
        _pepper = configuration["Jwt:RefreshTokenPepper"] ?? _secretKey;
        _issuer = configuration["Jwt:Issuer"] ?? "CampusJob.API";
        _audience = configuration["Jwt:Audience"] ?? "CampusJob.Client";
        // SDD III.1.1 quy định Access Token là 15 phút
        _expiryMinutes = int.TryParse(configuration["Jwt:ExpiryMinutes"], out var mins) && mins <= 15 ? mins : 15;
    }

    public string GenerateAccessToken(User user, string roleName, string sessionId, long authVersion)
    {
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_secretKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var nowUtc = DateTime.UtcNow;
        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = user.Id,
            [ClaimTypes.NameIdentifier] = user.Id,
            [JwtRegisteredClaimNames.Email] = user.Email,
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N"),
            ["sid"] = sessionId,
            ["av"] = authVersion.ToString(),
            ["role"] = roleName,
            [ClaimTypes.Role] = roleName
        };

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _issuer,
            Audience = _audience,
            Claims = claims,
            NotBefore = nowUtc,
            IssuedAt = nowUtc,
            Expires = nowUtc.AddMinutes(_expiryMinutes),
            SigningCredentials = credentials
        };

        var handler = new JsonWebTokenHandler();
        return handler.CreateToken(descriptor);
    }

    public GeneratedRefreshToken GenerateRefreshToken(string? existingSessionId = null, DateTime? existingAbsoluteExpiryUtc = null)
    {
        // SDD III.1.1: 128-bit sid + 256-bit CSPRNG secret, định dạng "sid.secret"
        var sessionId = existingSessionId ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var secretBytes = RandomNumberGenerator.GetBytes(32);
        var secret = Base64UrlEncoder.Encode(secretBytes);

        var rawToken = $"{sessionId}.{secret}";
        var tokenHash = ComputeHmacSha256(rawToken);
        var expiresAtUtc = existingAbsoluteExpiryUtc ?? DateTime.UtcNow.AddDays(7);

        return new GeneratedRefreshToken(sessionId, rawToken, tokenHash, expiresAtUtc);
    }

    public bool TryParseRefreshToken(string rawRefreshToken, out string sessionId, out string tokenHash)
    {
        sessionId = string.Empty;
        tokenHash = string.Empty;

        if (string.IsNullOrWhiteSpace(rawRefreshToken))
            return false;

        var parts = rawRefreshToken.Trim().Split('.', 2);
        if (parts.Length != 2 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]))
            return false;

        sessionId = parts[0];
        tokenHash = ComputeHmacSha256(rawRefreshToken.Trim());
        return true;
    }

    private string ComputeHmacSha256(string input)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_pepper);
        var inputBytes = Encoding.UTF8.GetBytes(input);
        var hashBytes = HMACSHA256.HashData(keyBytes, inputBytes);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}
```

---

### 4.4. Tạo `RedisAuthSessionService.cs` (Quản Lý Session, Thiết Bị, `auth_version` và OTP)
Tạo file: `src/CampusJob.Infrastructure/Security/RedisAuthSessionService.cs`

> **Lưu ý thiết kế thông minh**:
> - Service này sử dụng `ICacheService` (vốn đã được viết trong `RedisCacheService.cs` có sẵn cả kết nối Redis lẫn bộ nhớ dự phòng khi bạn chạy local chưa bật Docker Redis) kết hợp HMAC-SHA256 để bảo mật OTP & Refresh Token đúng chuẩn SDD III.1.1 & III.1.5.

```csharp
// File: src/CampusJob.Infrastructure/Security/RedisAuthSessionService.cs
using System.Security.Cryptography;
using System.Text;
using CampusJob.Application.Abstractions.Caching;
using CampusJob.Application.Abstractions.Security;
using CampusJob.Application.Common.Exceptions;
using Microsoft.Extensions.Configuration;

namespace CampusJob.Infrastructure.Security;

public class RedisAuthSessionService : IAuthSessionService
{
    private const int MaxConcurrentSessionsPerUser = 5; // SDD III.1.1: Tối đa 5 thiết bị / user
    private const int MaxOtpAttempts = 5;               // SDD III.1.5: Tối đa 5 lần nhập sai OTP
    private const int MaxLoginFailures = 5;             // SDD III.1.5: Tối đa 5 lần đăng nhập sai / 15 phút

    private readonly ICacheService _cache;
    private readonly string _pepper;

    private record OtpCacheEntry(
        string OtpHash,
        int FailedAttempts,
        DateTime CreatedAtUtc,
        DateTime ExpiresAtUtc
    );

    public RedisAuthSessionService(ICacheService cache, IConfiguration configuration)
    {
        _cache = cache;
        _pepper = configuration["Jwt:SecretKey"] ?? "your-jwt-secret-key-at-least-32-chars";
    }

    private static string SessionKey(string sid) => $"auth:session:{sid}";
    private static string UserSessionsKey(string uid) => $"auth:user:{uid}:sessions";
    private static string UserVersionKey(string uid) => $"auth:user:{uid}:version";
    private string OtpKey(OtpPurpose purpose, string email) => $"auth:otp:{purpose.ToString().ToLowerInvariant()}:{ComputeHmac(email)}";
    private string LoginFailureKey(string email) => $"rl:login:{ComputeHmac(email)}";

    public async Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
    {
        var key = UserVersionKey(userId);
        var version = await _cache.GetAsync<long?>(key, cancellationToken);
        if (version.HasValue && version.Value > 0)
            return version.Value;

        await _cache.SetAsync(key, 1L, expiration: null, cancellationToken);
        return 1L;
    }

    public async Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
    {
        var current = await GetOrCreateUserAuthVersionAsync(userId, cancellationToken);
        var next = current + 1;
        await _cache.SetAsync(UserVersionKey(userId), next, expiration: null, cancellationToken);
        return next;
    }

    public async Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default)
    {
        var ttl = session.ExpiresAtUtc - DateTime.UtcNow;
        if (ttl <= TimeSpan.Zero)
            ttl = TimeSpan.FromDays(7);

        // 1. Lưu session
        await _cache.SetAsync(SessionKey(session.SessionId), session, ttl, cancellationToken);

        // 2. Quản lý danh sách tối đa 5 thiết bị của User (SDD III.1.1)
        var userSessionsKey = UserSessionsKey(session.UserId);
        var sessionIds = await _cache.GetAsync<List<string>>(userSessionsKey, cancellationToken) ?? new List<string>();

        sessionIds.Remove(session.SessionId);
        sessionIds.Add(session.SessionId);

        while (sessionIds.Count > MaxConcurrentSessionsPerUser)
        {
            var oldestSid = sessionIds[0];
            sessionIds.RemoveAt(0);
            await _cache.RemoveAsync(SessionKey(oldestSid), cancellationToken);
        }

        await _cache.SetAsync(userSessionsKey, sessionIds, TimeSpan.FromDays(7), cancellationToken);
    }

    public async Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        return await _cache.GetAsync<AuthSessionData>(SessionKey(sessionId), cancellationToken);
    }

    public async Task<bool> ValidateRequestSessionAsync(
        string sessionId,
        string userId,
        long tokenAuthVersion,
        CancellationToken cancellationToken = default)
    {
        var session = await GetSessionAsync(sessionId, cancellationToken);
        if (session == null || session.ExpiresAtUtc <= DateTime.UtcNow)
            return false;

        if (!string.Equals(session.UserId, userId, StringComparison.Ordinal))
            return false;

        var currentUserVersion = await GetOrCreateUserAuthVersionAsync(userId, cancellationToken);
        return session.AuthVersion == tokenAuthVersion && session.AuthVersion == currentUserVersion;
    }

    public async Task<bool> RotateRefreshTokenAsync(
        string sessionId,
        string expectedOldHash,
        string newHash,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        var session = await GetSessionAsync(sessionId, cancellationToken);
        if (session == null || session.ExpiresAtUtc <= nowUtc)
            return false;

        // So sánh thời gian hằng số để chống Timing Attack
        var oldBytes = Encoding.UTF8.GetBytes(session.RefreshTokenHash);
        var incomingBytes = Encoding.UTF8.GetBytes(expectedOldHash);

        if (!CryptographicOperations.FixedTimeEquals(oldBytes, incomingBytes))
            return false;

        var updatedSession = session with
        {
            RefreshTokenHash = newHash,
            LastRotatedAtUtc = nowUtc
        };

        var remainingTtl = session.ExpiresAtUtc - nowUtc;
        await _cache.SetAsync(SessionKey(sessionId), updatedSession, remainingTtl, cancellationToken);
        return true;
    }

    public async Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default)
    {
        await _cache.RemoveAsync(SessionKey(sessionId), cancellationToken);

        var userSessionsKey = UserSessionsKey(userId);
        var sessionIds = await _cache.GetAsync<List<string>>(userSessionsKey, cancellationToken);
        if (sessionIds != null && sessionIds.Remove(sessionId))
        {
            await _cache.SetAsync(userSessionsKey, sessionIds, TimeSpan.FromDays(7), cancellationToken);
        }
    }

    public async Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        // Tăng auth_version -> vô hiệu hóa mọi JWT ngay lập tức
        await IncrementUserAuthVersionAsync(userId, cancellationToken);

        // Dọn dẹp danh sách session cũ
        var userSessionsKey = UserSessionsKey(userId);
        var sessionIds = await _cache.GetAsync<List<string>>(userSessionsKey, cancellationToken);
        if (sessionIds != null)
        {
            foreach (var sid in sessionIds)
            {
                await _cache.RemoveAsync(SessionKey(sid), cancellationToken);
            }
            await _cache.RemoveAsync(userSessionsKey, cancellationToken);
        }
    }

    public async Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default)
    {
        var key = OtpKey(purpose, email);
        var existing = await _cache.GetAsync<OtpCacheEntry>(key, cancellationToken);
        var nowUtc = DateTime.UtcNow;

        // SDD III.1.2 & III.1.5: Không cho phép gửi lại OTP sớm hơn 60 giây
        if (existing != null && (nowUtc - existing.CreatedAtUtc).TotalSeconds < 60)
            throw new AppException(ErrorCode.OtpRateLimitExceeded);

        // Sinh OTP 6 chữ số an toàn bằng CSPRNG
        var otpCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
        var entry = new OtpCacheEntry(
            OtpHash: ComputeHmac($"{email}:{purpose}:{otpCode}"),
            FailedAttempts: 0,
            CreatedAtUtc: nowUtc,
            ExpiresAtUtc: nowUtc.AddMinutes(5)
        );

        await _cache.SetAsync(key, entry, TimeSpan.FromMinutes(5), cancellationToken);
        return otpCode;
    }

    public async Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default)
    {
        var key = OtpKey(purpose, email);
        var entry = await _cache.GetAsync<OtpCacheEntry>(key, cancellationToken);
        var nowUtc = DateTime.UtcNow;

        if (entry == null || entry.ExpiresAtUtc <= nowUtc)
            return false;

        var expectedHash = ComputeHmac($"{email}:{purpose}:{otpCode}");
        var isMatch = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(entry.OtpHash),
            Encoding.UTF8.GetBytes(expectedHash));

        if (!isMatch)
        {
            var nextAttempts = entry.FailedAttempts + 1;
            if (nextAttempts >= MaxOtpAttempts)
            {
                // Quá 5 lần thử sai -> Hủy OTP ngay lập tức (SDD III.1.5)
                await _cache.RemoveAsync(key, cancellationToken);
            }
            else
            {
                var remainingTtl = entry.ExpiresAtUtc - nowUtc;
                await _cache.SetAsync(key, entry with { FailedAttempts = nextAttempts }, remainingTtl, cancellationToken);
            }
            return false;
        }

        // Xác thực thành công -> Tiêu hủy OTP để không thể dùng lại lần 2
        await _cache.RemoveAsync(key, cancellationToken);
        return true;
    }

    public async Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default)
    {
        var count = await _cache.GetAsync<int?>(LoginFailureKey(email), cancellationToken) ?? 0;
        return count < MaxLoginFailures;
    }

    public async Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default)
    {
        var key = LoginFailureKey(email);
        var count = (await _cache.GetAsync<int?>(key, cancellationToken) ?? 0) + 1;
        await _cache.SetAsync(key, count, TimeSpan.FromMinutes(15), cancellationToken);
    }

    public async Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default)
    {
        await _cache.RemoveAsync(LoginFailureKey(email), cancellationToken);
    }

    private string ComputeHmac(string value)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_pepper);
        var inputBytes = Encoding.UTF8.GetBytes(value.Trim().ToLowerInvariant());
        return Convert.ToHexString(HMACSHA256.HashData(keyBytes, inputBytes)).ToLowerInvariant();
    }
}
```

---

## BƯỚC 5: Hoàn Thiện Tầng Presentation (`CampusJob.API`) & Dependency Injection

### 5.1. Đăng ký DI trong `CampusJob.Application/DependencyInjection.cs`
Mở `src/CampusJob.Application/DependencyInjection.cs` và đăng ký các Handlers của `Identity`:

```csharp
// File: src/CampusJob.Application/DependencyInjection.cs
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using CampusJob.Application.Features.Applications.Commands.WithdrawApplication;
using CampusJob.Application.Features.Applications.Queries.GetApplicationDetail;
using CampusJob.Application.Features.Applications.Queries.GetMyApplications;
using CampusJob.Application.Features.Community.Commands.CreatePost;
using CampusJob.Application.Features.Community.Queries.GetCommunityPosts;
using CampusJob.Application.Features.Identity.Commands.ChangePassword;
using CampusJob.Application.Features.Identity.Commands.ForgotPassword;
using CampusJob.Application.Features.Identity.Commands.Login;
using CampusJob.Application.Features.Identity.Commands.Logout;
using CampusJob.Application.Features.Identity.Commands.RefreshToken;
using CampusJob.Application.Features.Identity.Commands.Register;
using CampusJob.Application.Features.Identity.Commands.ResendOtp;
using CampusJob.Application.Features.Identity.Commands.ResetPassword;
using CampusJob.Application.Features.Identity.Commands.VerifyEmailOtp;
using CampusJob.Application.Features.Matching.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace CampusJob.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Identity & Authentication
        services.AddScoped<RegisterHandler>();
        services.AddScoped<VerifyEmailOtpHandler>();
        services.AddScoped<ResendOtpHandler>();
        services.AddScoped<LoginHandler>();
        services.AddScoped<RefreshTokenHandler>();
        services.AddScoped<LogoutHandler>();
        services.AddScoped<ForgotPasswordHandler>();
        services.AddScoped<ResetPasswordHandler>();
        services.AddScoped<ChangePasswordHandler>();

        // Applications
        services.AddScoped<ApplyForShiftValidator>();
        services.AddScoped<ApplyForShiftHandler>();
        services.AddScoped<WithdrawApplicationHandler>();
        services.AddScoped<GetMyApplicationsHandler>();
        services.AddScoped<GetApplicationDetailHandler>();

        // Matching & Community
        services.AddScoped<Features.Matching.Services.IMatchingCoordinator, Features.Matching.Services.MatchingCoordinator>();
        services.AddScoped<GetMatchingJobsHandler>();
        services.AddScoped<GetCommunityPostsHandler>();
        services.AddScoped<CreatePostHandler>();

        return services;
    }
}
```

### 5.2. Đăng ký DI trong `CampusJob.Infrastructure/DependencyInjection.cs`
Mở `src/CampusJob.Infrastructure/DependencyInjection.cs`, thêm `using CampusJob.Application.Abstractions.Security;` ở đầu file và đăng ký:
```csharp
// Trong phương thức AddInfrastructure(...) của src/CampusJob.Infrastructure/DependencyInjection.cs:

// Persistence
services.AddScoped<IUserRepository, UserRepository>();

// Security
services.AddSingleton<IPasswordHasher, PasswordHasher>();
services.AddSingleton<ITokenService, TokenService>();
services.AddSingleton<IAuthSessionService, RedisAuthSessionService>();
```

### 5.3. Nâng cấp `AuthenticationExtensions.cs` để kiểm tra phiên Redis trên mỗi Request
Theo **SDD III.1.1 (Per-request validation)**:
> *"Verify JWT, Redis sid/uid and auth_version equality (`JWT av == session.auth_version == auth:user:{uid}:version`). Only then evaluate signed role claims."*

Mở file `src/CampusJob.API/Extensions/AuthenticationExtensions.cs` và cập nhật như sau:

```csharp
// File: src/CampusJob.API/Extensions/AuthenticationExtensions.cs
using System.Security.Claims;
using System.Text;
using CampusJob.Application.Abstractions.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace CampusJob.API.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwtSecret = configuration["Jwt:SecretKey"] ?? "your-jwt-secret-key-at-least-32-chars";
        var issuer = configuration["Jwt:Issuer"] ?? "CampusJob.API";
        var audience = configuration["Jwt:Audience"] ?? "CampusJob.Client";
        var key = Encoding.UTF8.GetBytes(jwtSecret);

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.RequireHttpsMetadata = false;
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30) // SDD III.1.1: <= 30-second clock skew
            };

            // Kiểm tra phiên Redis (sid) và auth_version (av) ngay sau khi chữ ký JWT hợp lệ
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var principal = context.Principal;
                    var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal?.FindFirstValue("sub");
                    var sessionId = principal?.FindFirstValue("sid");
                    var avClaim = principal?.FindFirstValue("av");

                    // Nếu token có chứa sid & av thì bắt buộc kiểm tra đối chiếu với Redis
                    if (!string.IsNullOrWhiteSpace(sessionId) && !string.IsNullOrWhiteSpace(userId))
                    {
                        if (!long.TryParse(avClaim, out var tokenAuthVersion))
                        {
                            context.Fail("Invalid auth_version claim.");
                            return;
                        }

                        var sessionService = context.HttpContext.RequestServices.GetRequiredService<IAuthSessionService>();
                        var isValidSession = await sessionService.ValidateRequestSessionAsync(
                            sessionId,
                            userId,
                            tokenAuthVersion,
                            context.HttpContext.RequestAborted);

                        if (!isValidSession)
                        {
                            context.Fail("Session has been revoked or expired.");
                        }
                    }
                }
            };
        });

        return services;
    }
}
```

---

### 5.4. Viết `AuthController.cs` Đầy Đủ Các API
Theo **SDD III.1.3**:
- **ReactJS SPA (`ClientType = "WEB"`)**: Nhận Refresh Token qua `HttpOnly, Secure, SameSite=Strict` cookie (`__Host-cjs_rt` trên HTTPS hoặc `cjs_rt` khi dev local).
- **Flutter Mobile (`ClientType = "MOBILE"`)**: Nhận và gửi Refresh Token trong JSON body.
- Do đó, `AuthController` hỗ trợ đọc Refresh Token từ **cả Cookie lẫn Request Body** để cả Web và Mobile đều hoạt động trơn tru!

Mở file `src/CampusJob.API/Controllers/AuthController.cs` và cập nhật:

```csharp
// File: src/CampusJob.API/Controllers/AuthController.cs
using System.Security.Claims;
using CampusJob.Application.Features.Identity.Commands.ChangePassword;
using CampusJob.Application.Features.Identity.Commands.ForgotPassword;
using CampusJob.Application.Features.Identity.Commands.Login;
using CampusJob.Application.Features.Identity.Commands.Logout;
using CampusJob.Application.Features.Identity.Commands.RefreshToken;
using CampusJob.Application.Features.Identity.Commands.Register;
using CampusJob.Application.Features.Identity.Commands.ResendOtp;
using CampusJob.Application.Features.Identity.Commands.ResetPassword;
using CampusJob.Application.Features.Identity.Commands.VerifyEmailOtp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private const string RefreshTokenCookieName = "__Host-cjs_rt";

    private readonly RegisterHandler _registerHandler;
    private readonly VerifyEmailOtpHandler _verifyEmailOtpHandler;
    private readonly ResendOtpHandler _resendOtpHandler;
    private readonly LoginHandler _loginHandler;
    private readonly RefreshTokenHandler _refreshTokenHandler;
    private readonly LogoutHandler _logoutHandler;
    private readonly ForgotPasswordHandler _forgotPasswordHandler;
    private readonly ResetPasswordHandler _resetPasswordHandler;
    private readonly ChangePasswordHandler _changePasswordHandler;

    public AuthController(
        RegisterHandler registerHandler,
        VerifyEmailOtpHandler verifyEmailOtpHandler,
        ResendOtpHandler resendOtpHandler,
        LoginHandler loginHandler,
        RefreshTokenHandler refreshTokenHandler,
        LogoutHandler logoutHandler,
        ForgotPasswordHandler forgotPasswordHandler,
        ResetPasswordHandler resetPasswordHandler,
        ChangePasswordHandler changePasswordHandler)
    {
        _registerHandler = registerHandler;
        _verifyEmailOtpHandler = verifyEmailOtpHandler;
        _resendOtpHandler = resendOtpHandler;
        _loginHandler = loginHandler;
        _refreshTokenHandler = refreshTokenHandler;
        _logoutHandler = logoutHandler;
        _forgotPasswordHandler = forgotPasswordHandler;
        _resetPasswordHandler = resetPasswordHandler;
        _changePasswordHandler = changePasswordHandler;
    }

    /// <summary>UC-01: Đăng ký tài khoản mới (JOBSEEKER hoặc RECRUITER) và gửi OTP qua email.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterCommand command, CancellationToken cancellationToken)
    {
        var result = await _registerHandler.HandleAsync(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>UC-01: Xác thực mã OTP 6 số để kích hoạt tài khoản sang ACTIVE.</summary>
    [HttpPost("verify-email")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailOtpCommand command, CancellationToken cancellationToken)
    {
        var result = await _verifyEmailOtpHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }

    /// <summary>UC-01: Gửi lại mã OTP kích hoạt tài khoản (cách nhau tối thiểu 60 giây).</summary>
    [HttpPost("resend-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendOtp([FromBody] ResendOtpCommand command, CancellationToken cancellationToken)
    {
        var result = await _resendOtpHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }

    /// <summary>UC-08: Đăng nhập hệ thống, tạo phiên Redis và trả về Access Token + Refresh Token.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginCommand command, CancellationToken cancellationToken)
    {
        var result = await _loginHandler.HandleAsync(command, cancellationToken);
        var data = result.Value;

        SetRefreshTokenCookie(data.RefreshToken, data.RefreshTokenExpiresAtUtc);

        var isMobile = string.Equals(command.ClientType, "MOBILE", StringComparison.OrdinalIgnoreCase);
        return Ok(new
        {
            data.AccessToken,
            RefreshToken = isMobile ? data.RefreshToken : null, // SPA dùng HttpOnly Cookie, Mobile nhận qua JSON
            data.ExpiresInSeconds,
            data.User
        });
    }

    /// <summary>SDD III.1.2: Làm mới Access Token và xoay vòng (rotate) Refresh Token.</summary>
    [HttpPost("refresh-token")]
    [AllowAnonymous]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenCommand? command, CancellationToken cancellationToken)
    {
        var rawRefreshToken = command?.RefreshToken;
        var fromCookie = false;

        if (string.IsNullOrWhiteSpace(rawRefreshToken) && Request.Cookies.TryGetValue(RefreshTokenCookieName, out var cookieToken))
        {
            rawRefreshToken = cookieToken;
            fromCookie = true;
        }

        var result = await _refreshTokenHandler.HandleAsync(
            new RefreshTokenCommand { RefreshToken = rawRefreshToken ?? string.Empty },
            cancellationToken);

        var data = result.Value;
        SetRefreshTokenCookie(data.RefreshToken, data.RefreshTokenExpiresAtUtc);

        return Ok(new
        {
            data.AccessToken,
            RefreshToken = fromCookie ? null : data.RefreshToken,
            data.ExpiresInSeconds,
            data.User
        });
    }

    /// <summary>UC-14: Đăng xuất khỏi thiết bị hiện tại.</summary>
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? string.Empty;
        var sessionId = User.FindFirstValue("sid");

        var result = await _logoutHandler.HandleAsync(new LogoutCommand
        {
            UserId = userId,
            SessionId = sessionId,
            LogoutAllDevices = false
        }, cancellationToken);

        Response.Cookies.Delete(RefreshTokenCookieName);
        return Ok(new { Message = result.Value });
    }

    /// <summary>UC-14 & SDD III.1.2: Đăng xuất khỏi toàn bộ thiết bị (tăng auth_version).</summary>
    [HttpPost("logout-all")]
    [Authorize]
    public async Task<IActionResult> LogoutAll(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? string.Empty;

        var result = await _logoutHandler.HandleAsync(new LogoutCommand
        {
            UserId = userId,
            LogoutAllDevices = true
        }, cancellationToken);

        Response.Cookies.Delete(RefreshTokenCookieName);
        return Ok(new { Message = result.Value });
    }

    /// <summary>UC-09: Yêu cầu gửi mã OTP khôi phục mật khẩu qua email.</summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        var result = await _forgotPasswordHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }

    /// <summary>UC-09: Xác thực OTP khôi phục và đặt mật khẩu mới.</summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var result = await _resetPasswordHandler.HandleAsync(command, cancellationToken);
        Response.Cookies.Delete(RefreshTokenCookieName);
        return Ok(new { Message = result.Value });
    }

    /// <summary>UC-12: Đổi mật khẩu cho người dùng đang đăng nhập.</summary>
    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? string.Empty;
        var result = await _changePasswordHandler.HandleAsync(command, userId, cancellationToken);
        Response.Cookies.Delete(RefreshTokenCookieName);
        return Ok(new { Message = result.Value });
    }

    private void SetRefreshTokenCookie(string refreshToken, DateTime expiresAtUtc)
    {
        Response.Cookies.Append(RefreshTokenCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            Expires = expiresAtUtc
        });
    }
}
```

---

## BƯỚC 6: Cách Tự Kiểm Thử Và Hiểu Rõ Điều Gì Đang Diễn Ra

### 6.1. Đảm bảo bảng `roles` trong MySQL đã có 4 vai trò chuẩn
Trước khi test đăng ký, hãy chắc chắn bảng `roles` trong MySQL của bạn đã có 4 dòng chuẩn theo **SRS 3.2.1** & **SDD III.1.4**:
```sql
INSERT IGNORE INTO roles (id, name) VALUES
(1, 'ADMIN'),
(2, 'MANAGER'),
(3, 'JOBSEEKER'),
(4, 'RECRUITER');
```

### 6.2. Để nhìn thấy mã OTP khi chạy Local Development
Trong `src/CampusJob.Infrastructure/Integrations/Resend/ResendEmailSender.cs`, hiện tại đang là placeholder. Khi code ở môi trường Local chưa gắn API Key thật của Resend, bạn có thể inject `ILogger<ResendEmailSender>` vào `ResendEmailSender.cs` để in nội dung email (chứa mã OTP 6 số) ra màn hình Console của terminal:
```csharp
using CampusJob.Application.Abstractions.ExternalServices;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.Integrations.Resend;

public class ResendEmailSender : IEmailSender
{
    private readonly ILogger<ResendEmailSender> _logger;

    public ResendEmailSender(ILogger<ResendEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendEmailAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("📧 [DEV EMAIL] To: {To} | Subject: {Subject} | Body: {Body}", to, subject, htmlBody);
        return Task.CompletedTask;
    }
}
```

### 6.3. Chạy Build & Architecture Test
Mở terminal tại thư mục `CampusJob_Backend` và chạy:
```bash
dotnet build CampusJob.sln
dotnet test CampusJob.sln
```
- Bạn sẽ thấy `CleanArchitectureTests` trong `CampusJob.Architecture.Tests` **PASS** hoàn toàn vì mọi phụ thuộc đều đi đúng chiều từ ngoài vào trong (`API` $\rightarrow$ `Infrastructure` $\rightarrow$ `Application` $\rightarrow$ `Domain`).

### 6.4. Kịch bản test từng bước trên Swagger (`https://localhost:7xxx/swagger`)
1. **Test `POST /api/auth/register`**:
   - Gửi JSON đăng ký `JOBSEEKER`.
   - Kiểm tra DB bảng `users` thấy `account_status = 'PENDING_VERIFICATION'` và bảng `jobseeker` đã có bản ghi tương ứng.
   - Xem cửa sổ Console để lấy mã OTP 6 chữ số.
2. **Test đăng nhập khi chưa kích hoạt (`POST /api/auth/login`)**:
   - Thử đăng nhập ngay trước khi verify OTP $\rightarrow$ API trả về `403 Forbidden` với mã lỗi `1005` (`Your account is not activated. Please check your email to verify your account.` - đúng **MSG-C09**).
3. **Test `POST /api/auth/verify-email`**:
   - Nhập `email` và `otpCode` 6 số lấy từ Console $\rightarrow$ Tài khoản chuyển sang `ACTIVE` và `email_verified_at` được cập nhật.
4. **Test `POST /api/auth/login` (Thành công)**:
   - Gửi `email`, `password`, `clientType: "MOBILE"` $\rightarrow$ Nhận về `accessToken` và `refreshToken` (dạng `sid.secret`).
5. **Test `POST /api/auth/refresh-token` (Xoay vòng Token & Chống dùng lại Token cũ)**:
   - Dùng `refreshToken` vừa nhận gọi `/api/auth/refresh-token` $\rightarrow$ Nhận cặp `accessToken` mới và `refreshToken` mới.
   - Thử lấy lại `refreshToken` **cũ** gọi lần nữa $\rightarrow$ Hệ thống phát hiện **Token Reuse**, lập tức thu hồi phiên `sid` và trả về `401 Unauthorized`!
6. **Test `POST /api/auth/change-password` hoặc `POST /api/auth/logout-all`**:
   - Đổi mật khẩu hoặc bấm `logout-all` $\rightarrow$ `auth_version` trên Redis tăng từ `1` lên `2`.
   - Mọi `accessToken` cũ (dù chưa hết 15 phút) khi gọi vào API có `[Authorize]` sẽ bị `OnTokenValidated` trong `AuthenticationExtensions.cs` chặn lại ngay lập tức với `401 Unauthorized`!
