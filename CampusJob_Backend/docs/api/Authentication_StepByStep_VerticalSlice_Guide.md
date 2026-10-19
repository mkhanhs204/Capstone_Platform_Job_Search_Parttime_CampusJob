# Hướng Dẫn Code Tuần Tự Từng API Authentication (Theo Luồng Logic Vertical Slice)

> 🎯 **Mục tiêu của tài liệu này:**
> Thay vì bắt bạn phải viết một lúc hàng chục file ở từng tầng rồi cuối cùng mới chạy thử được (rất dễ bị ngợp và không hiểu tại sao hàm này lại sinh ra), tài liệu này hướng dẫn bạn **code cuốn chiếu từng API một (Vertical Slice)**.
> 
> **Nguyên tắc học & làm:**
> Mỗi **Chặng** tương ứng với **1 tính năng/API**. Trong mỗi chặng, chúng ta sẽ:
> 1. **Hiểu kịch bản nghiệp vụ & luồng dữ liệu** của riêng API đó.
> 2. **Chỉ viết đúng những hàm cần thiết** cho API đó (từ Interface $\rightarrow$ Infrastructure $\rightarrow$ Handler $\rightarrow$ Controller).
> 3. **Bật Swagger chạy thử ngay lập tức** để thấy kết quả trước mắt rồi mới sang API tiếp theo!

---

## 🗺️ Lộ Trình 6 Chặng Thực Hành

```mermaid
flowchart TD
    S0["Chặng 0: Chuẩn bị DB Role & Log Email Local (5 phút)"] --> S1
    S1["Chặng 1: API Đăng ký (POST /api/auth/register)\nHiểu cách băm Password, lưu User + Profile & sinh OTP"] --> S2
    S2["Chặng 2: API Xác thực & Gửi lại OTP (POST /verify-email & /resend-otp)\nHiểu cách kiểm tra OTP nguyên tử & kích hoạt ACTIVE"] --> S3
    S3["Chặng 3: API Đăng nhập (POST /api/auth/login)\nHiểu cách chống Brute-force, sinh JWT + Refresh Token & lưu Session"] --> S4
    S4["Chặng 4: Bảo vệ Request & API Đăng xuất (POST /logout & /logout-all)\nHiểu cách Middleware chặn Token đã thu hồi qua sid và auth_version"] --> S5
    S5["Chặng 5: API Làm mới Token (POST /api/auth/refresh-token)\nHiểu cơ chế Xoay vòng (Rotate) & phát hiện đánh cắp Token"] --> S6
    S6["Chặng 6: API Quên / Đặt lại / Đổi mật khẩu\nGhép nối các mảnh ghép đã học để hoàn tất 100% luồng Auth"]
```

---

## 🛠️ CHẶNG 0: Chuẩn Bị Môi Trường Trước Khi Code (5 Phút)

Trước khi bắt tay vào API đầu tiên, bạn làm 2 việc nhỏ này để lát nữa test mỗi API đều nhìn thấy kết quả ngay:

### 0.1. Đảm bảo bảng `roles` trong MySQL đã có dữ liệu
Mở công cụ quản lý MySQL của bạn (MySQL Workbench / DBeaver / DataGrip) và chạy câu lệnh này vào database `campusjob`:
```sql
INSERT IGNORE INTO roles (id, name) VALUES
(1, 'ADMIN'),
(2, 'MANAGER'),
(3, 'JOBSEEKER'),
(4, 'RECRUITER');
```
*(Tại sao? Vì khi đăng ký tài khoản ở Chặng 1, bảng `users` có khóa ngoại `role_id` trỏ tới bảng `roles` theo SRS 3.2.2).*

### 0.2. Cho phép xem nội dung Email (chứa mã OTP) ngay trên màn hình Console
Mở file có sẵn `src/CampusJob.Infrastructure/Integrations/Resend/ResendEmailSender.cs` và sửa lại để nó in nội dung email ra cửa sổ Terminal mỗi khi hệ thống gửi OTP:

```csharp
// File: src/CampusJob.Infrastructure/Integrations/Resend/ResendEmailSender.cs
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

---

## 🚀 CHẶNG 1: Làm API Đăng Ký (`POST /api/auth/register`)

### 🧠 1. Hiểu luồng logic của API Đăng ký (UC-01 & SRS III.1.1)
Khi một người dùng (Guest) điền form Đăng ký và bấm nút **Submit**, chuyện gì phải diễn ra trong Backend?

```mermaid
sequenceDiagram
    participant Client
    participant Controller as AuthController
    participant Handler as RegisterHandler
    participant Repo as UserRepository (MySQL)
    participantHasher as PasswordHasher
    participant Session as RedisAuthSessionService
    participant Email as ResendEmailSender

    Client->>Controller: POST /api/auth/register (FullName, Email, Password, AccountType...)
    Controller->>Handler: Gọi HandleAsync(command)
    Handler->>Handler: 1. Validate định dạng Email, Password mạnh, ConfirmPassword...
    Handler->>Repo: 2. Kiểm tra Email hoặc Username đã tồn tại chưa?
    Handler->>Repo: 3. Tìm RoleId của "JOBSEEKER" hoặc "RECRUITER"
    Handler->>participantHasher: 4. Băm mật khẩu bằng PBKDF2-SHA512 (không bao giờ lưu mật khẩu thô)
    Handler->>Repo: 5. Tạo User (PENDING_VERIFICATION) + Hồ sơ JobSeeker/Recruiter
    Handler->>Repo: 6. SaveChangesAsync() xuống MySQL
    Handler->>Session: 7. Sinh OTP 6 số, băm HMAC lưu vào Redis (hạn 5 phút)
    Handler->>Email: 8. Gửi OTP về Email cho người dùng
    Handler-->>Controller: Trả về RegisterResultDto
    Controller-->>Client: 201 Created
```

Bạn hãy nhìn sơ đồ trên: Để `RegisterHandler` chạy được từ bước 1 đến bước 8, nó cần 4 công cụ trợ giúp:
1. **Mã lỗi (`ErrorCode`)**: Để báo lỗi khi trùng Email, trùng Username, hoặc gửi OTP quá nhanh.
2. **Công cụ băm mật khẩu (`IPasswordHasher`)**: Để thực hiện bước 4.
3. **Công cụ truy vấn DB (`IUserRepository`)**: Để thực hiện bước 2, 3, 5.
4. **Công cụ tạo & lưu OTP (`IAuthSessionService`)**: Để thực hiện bước 7.

Bây giờ chúng ta viết **đúng những mảnh ghép cho riêng API Đăng ký** này!

---

### 💻 2. Các bước code cho Chặng 1

#### Bước 1.1: Thêm các mã lỗi của riêng luồng Đăng ký vào `ErrorCode.cs`
Mở `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs`, thêm 4 mã lỗi sau ngay dưới dòng `TokenExpired` (dòng 29):

```csharp
    // Thêm vào cho Chặng 1 (API Register):
    public static readonly ErrorCode EmailAlreadyExists =
        new(1007, "An account with this email address already exists.", ErrorType.Conflict);

    public static readonly ErrorCode UsernameAlreadyExists =
        new(1008, "This username is already taken.", ErrorType.Conflict);

    public static readonly ErrorCode OtpRateLimitExceeded =
        new(1010, "Please wait at least 60 seconds before requesting a new OTP or try again later.", ErrorType.Validation);

    public static readonly ErrorCode InvalidRegistrationRole =
        new(1011, "Public registration only allows JOBSEEKER or RECRUITER roles.", ErrorType.Validation);
```

#### Bước 1.2: Tạo công cụ băm mật khẩu (`IPasswordHasher` $\rightarrow$ `PasswordHasher`)
1. Tạo thư mục `src/CampusJob.Application/Abstractions/Security/` và tạo file `IPasswordHasher.cs`:
```csharp
// File: src/CampusJob.Application/Abstractions/Security/IPasswordHasher.cs
namespace CampusJob.Application.Abstractions.Security;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string passwordHash);
}
```
*(Tại sao có cả `HashPassword` và `VerifyPassword`? Lúc đăng ký ta dùng `HashPassword`, còn lát nữa sang Chặng 3 đăng nhập ta dùng `VerifyPassword` để kiểm tra).*

2. Cài đặt thư viện `BCrypt.Net-Next` vào tầng `Infrastructure`:
```bash
dotnet add src/CampusJob.Infrastructure/CampusJob.Infrastructure.csproj package BCrypt.Net-Next
```

3. Tạo file thực thi ở tầng Infrastructure: `src/CampusJob.Infrastructure/Security/PasswordHasher.cs`
```csharp
// File: src/CampusJob.Infrastructure/Security/PasswordHasher.cs
using CampusJob.Application.Abstractions.Security;

namespace CampusJob.Infrastructure.Security;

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

#### Bước 1.3: Tạo `IUserRepository` và `UserRepository` (Chỉ gồm các hàm phục vụ Đăng ký)
1. Tạo file `src/CampusJob.Application/Abstractions/Persistence/IUserRepository.cs`:
```csharp
// File: src/CampusJob.Application/Abstractions/Persistence/IUserRepository.cs
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IUserRepository
{
    // --- Các hàm cần cho Chặng 1 (Register) ---
    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default);
    Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default);
    Task AddUserAsync(User user, CancellationToken cancellationToken = default);
    Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default);
    Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default);
}
```

2. Tạo file thực thi `src/CampusJob.Infrastructure/Persistence/Repositories/UserRepository.cs`:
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

    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        await _dbContext.Users.AnyAsync(u => u.Email == email, cancellationToken);

    public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
        await _dbContext.Users.AnyAsync(u => u.Username == username, cancellationToken);

    public async Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) =>
        await _dbContext.Roles.FirstOrDefaultAsync(r => r.Name == roleName, cancellationToken);

    public async Task AddUserAsync(User user, CancellationToken cancellationToken = default) =>
        await _dbContext.Users.AddAsync(user, cancellationToken);

    public async Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default) =>
        await _dbContext.JobSeekers.AddAsync(jobSeeker, cancellationToken);

    public async Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default)
    {
        await _dbContext.Recruiters.AddAsync(recruiter, cancellationToken);
        await _dbContext.RecruiterQuotas.AddAsync(quota, cancellationToken);
    }
}
```

#### Bước 1.4: Tạo `IAuthSessionService` và `RedisAuthSessionService` (Ở Chặng 1 chỉ viết đúng hàm Sinh OTP!)
1. Tạo file `src/CampusJob.Application/Abstractions/Security/IAuthSessionService.cs`:
```csharp
// File: src/CampusJob.Application/Abstractions/Security/IAuthSessionService.cs
namespace CampusJob.Application.Abstractions.Security;

public enum OtpPurpose
{
    EmailVerification,
    PasswordReset
}

public interface IAuthSessionService
{
    // --- Chặng 1: Chỉ cần hàm sinh và lưu OTP vào Redis ---
    Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default);
}
```

2. Tạo file `src/CampusJob.Infrastructure/Security/RedisAuthSessionService.cs`:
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
    private readonly ICacheService _cache;
    private readonly string _pepper;

    // Cấu trúc lưu OTP trong Redis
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

    private string OtpKey(OtpPurpose purpose, string email) =>
        $"auth:otp:{purpose.ToString().ToLowerInvariant()}:{ComputeHmac(email)}";

    public async Task<string> GenerateAndStoreOtpAsync(string email, OtpPurpose purpose, CancellationToken cancellationToken = default)
    {
        var key = OtpKey(purpose, email);
        var existing = await _cache.GetAsync<OtpCacheEntry>(key, cancellationToken);
        var nowUtc = DateTime.UtcNow;

        // SDD III.1.5: Nếu OTP cũ vừa tạo chưa đầy 60 giây thì chặn spam gửi lại
        if (existing != null && (nowUtc - existing.CreatedAtUtc).TotalSeconds < 60)
            throw new AppException(ErrorCode.OtpRateLimitExceeded);

        // Sinh số ngẫu nhiên 6 chữ số (từ 100000 đến 999999)
        var otpCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");

        // Không lưu mã OTP thô vào Redis, chỉ lưu bản băm HMAC-SHA256 với hạn 5 phút
        var entry = new OtpCacheEntry(
            OtpHash: ComputeHmac($"{email}:{purpose}:{otpCode}"),
            FailedAttempts: 0,
            CreatedAtUtc: nowUtc,
            ExpiresAtUtc: nowUtc.AddMinutes(5)
        );

        await _cache.SetAsync(key, entry, TimeSpan.FromMinutes(5), cancellationToken);
        return otpCode;
    }

    private string ComputeHmac(string value)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_pepper);
        var inputBytes = Encoding.UTF8.GetBytes(value.Trim().ToLowerInvariant());
        return Convert.ToHexString(HMACSHA256.HashData(keyBytes, inputBytes)).ToLowerInvariant();
    }
}
```

#### Bước 1.5: Viết Use Case `Register` (`AuthValidationRules`, `RegisterResultDto`, `RegisterCommand`, `RegisterHandler`)
1. Tạo file `src/CampusJob.Application/Features/Identity/AuthValidationRules.cs` (gom toàn bộ hằng số và hàm validate của phân hệ Identity vào một chỗ duy nhất như `PostValidationRules.cs`):
```csharp
// File: src/CampusJob.Application/Features/Identity/AuthValidationRules.cs
using System.Text.RegularExpressions;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Identity.Commands.Register;

namespace CampusJob.Application.Features.Identity;

public static class AuthValidationRules
{
    public const int MinPasswordLength = 8;
    public const int MaxEmailLength = 100;
    public const int MaxUsernameLength = 50;
    public const int MaxFullNameLength = 100;
    public const int MaxPhoneLength = 20;

    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex PhoneRegex = new(@"^\+?[0-9]{9,15}$", RegexOptions.Compiled);

    public static bool IsValidEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email) && email.Length <= MaxEmailLength && EmailRegex.IsMatch(email);

    public static bool IsValidPhone(string? phone) =>
        !string.IsNullOrWhiteSpace(phone) && phone.Length <= MaxPhoneLength && PhoneRegex.IsMatch(phone);

    public static bool IsStrongPassword(string? password) =>
        !string.IsNullOrWhiteSpace(password)
        && password.Length >= MinPasswordLength
        && password.Any(char.IsDigit)
        && password.Any(ch => !char.IsLetterOrDigit(ch));

    public static void ValidateRegister(RegisterCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(command.FullName))
            errors[nameof(command.FullName)] = new[] { "This field is required." };
        else if (command.FullName.Length > MaxFullNameLength)
            errors[nameof(command.FullName)] = new[] { $"The input exceeds the maximum length of {MaxFullNameLength} characters." };

        if (string.IsNullOrWhiteSpace(command.Username))
            errors[nameof(command.Username)] = new[] { "This field is required." };
        else if (command.Username.Length > MaxUsernameLength)
            errors[nameof(command.Username)] = new[] { $"The input exceeds the maximum length of {MaxUsernameLength} characters." };

        if (!IsValidEmail(command.Email))
            errors[nameof(command.Email)] = new[] { "Invalid email format. Please enter a valid email address." };

        if (!string.IsNullOrWhiteSpace(command.PhoneNumber) && !IsValidPhone(command.PhoneNumber))
            errors[nameof(command.PhoneNumber)] = new[] { "Invalid phone number format. Please enter 9-15 digits." };

        if (!IsStrongPassword(command.Password))
            errors[nameof(command.Password)] = new[] { "Password must be at least 8 characters long and include a number and a special character." };

        if (command.Password != command.ConfirmPassword)
            errors[nameof(command.ConfirmPassword)] = new[] { "Passwords do not match." };

        if (!command.AgreeTerms)
            errors[nameof(command.AgreeTerms)] = new[] { "You must agree to the terms and conditions." };

        var role = command.AccountType?.Trim().ToUpperInvariant();
        if (role != "JOBSEEKER" && role != "RECRUITER")
            errors[nameof(command.AccountType)] = new[] { "Public registration only permits JOBSEEKER or RECRUITER." };

        if (role == "RECRUITER" && string.IsNullOrWhiteSpace(command.CompanyName))
            errors[nameof(command.CompanyName)] = new[] { "Company name is required for Recruiter registration." };

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
```

2. Tạo file `src/CampusJob.Application/Features/Identity/DTOs/AuthDtos.cs`:
```csharp
// File: src/CampusJob.Application/Features/Identity/DTOs/AuthDtos.cs
namespace CampusJob.Application.Features.Identity.DTOs;

public record RegisterResultDto(
    string UserId,
    string Email,
    string AccountStatus,
    string Message
);
```

3. Tạo 2 file trong `src/CampusJob.Application/Features/Identity/Commands/Register/`:
- `RegisterCommand.cs`:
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
    public string? CompanyName { get; set; }
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
    public bool AgreeTerms { get; set; }
}
```
- `RegisterHandler.cs`:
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
        AuthValidationRules.ValidateRegister(command);

        var normalizedEmail = command.Email.Trim().ToLowerInvariant();
        var normalizedUsername = command.Username.Trim();
        var normalizedRole = command.AccountType.Trim().ToUpperInvariant();

        if (await _userRepository.ExistsByEmailAsync(normalizedEmail, cancellationToken))
            throw new AppException(ErrorCode.EmailAlreadyExists);

        if (await _userRepository.ExistsByUsernameAsync(normalizedUsername, cancellationToken))
            throw new AppException(ErrorCode.UsernameAlreadyExists);

        var role = await _userRepository.GetRoleByNameAsync(normalizedRole, cancellationToken)
            ?? throw new AppException(ErrorCode.InvalidRegistrationRole);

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

        // Khởi tạo hồ sơ tương ứng với tọa độ mặc định (vì cột location là NOT NULL trong MySQL)
        var defaultLocation = new Point(105.8342, 21.0278) { SRID = 4326 };

        if (normalizedRole == "JOBSEEKER")
        {
            await _userRepository.AddJobSeekerProfileAsync(new JobSeeker
            {
                Id = userId,
                Location = defaultLocation,
                ProfileVisibility = ProfileVisibility.Hidden
            }, cancellationToken);
        }
        else
        {
            await _userRepository.AddRecruiterProfileAsync(
                new Recruiter
                {
                    Id = userId,
                    CompanyName = command.CompanyName!.Trim(),
                    Location = defaultLocation,
                    IsVerified = false
                },
                new RecruiterQuota
                {
                    RecruiterId = userId,
                    NormalPostsRemaining = 0,
                    UrgentPostsRemaining = 0
                },
                cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
            normalizedEmail,
            OtpPurpose.EmailVerification,
            cancellationToken);

        await _emailSender.SendEmailAsync(
            normalizedEmail,
            "[CampusJob] Mã xác thực tài khoản (OTP)",
            $"Xin chào {user.FullName}, mã OTP kích hoạt tài khoản của bạn là: {otpCode} (hiệu lực 5 phút).",
            cancellationToken);

        return Result<RegisterResultDto>.Success(new RegisterResultDto(
            user.Id,
            user.Email,
            "PENDING_VERIFICATION",
            "Registration successful. Please check your email for the 6-digit OTP."));
    }
}
```

#### Bước 1.6: Gắn vào DI và `AuthController` rồi chạy thử ngay!
1. Mở `src/CampusJob.Application/DependencyInjection.cs`, đăng ký `RegisterHandler`:
```csharp
services.AddScoped<RegisterHandler>();
```
2. Mở `src/CampusJob.Infrastructure/DependencyInjection.cs`, đăng ký 3 service hạ tầng vừa viết:
```csharp
services.AddScoped<IUserRepository, UserRepository>();
services.AddSingleton<IPasswordHasher, PasswordHasher>();
services.AddSingleton<IAuthSessionService, RedisAuthSessionService>();
```
3. Mở `src/CampusJob.API/Controllers/AuthController.cs`, inject `RegisterHandler` và sửa hàm `Register`:
```csharp
// File: src/CampusJob.API/Controllers/AuthController.cs
using CampusJob.Application.Features.Identity.Commands.Register;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly RegisterHandler _registerHandler;

    public AuthController(RegisterHandler registerHandler)
    {
        _registerHandler = registerHandler;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterCommand command, CancellationToken cancellationToken)
    {
        var result = await _registerHandler.HandleAsync(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }
}
```

> ✅ **TEST NGAY CHẶNG 1:**
> Chạy `dotnet run --project src/CampusJob.API/CampusJob.API.csproj`, mở Swagger gọi `POST /api/Auth/register`.
> - Nhập thử mật khẩu yếu $\rightarrow$ Thấy báo lỗi `400 Validation Failed`.
> - Nhập đúng chuẩn $\rightarrow$ Nhận về `201 Created`, nhìn vào màn hình Terminal thấy dòng `📧 [DEV EMAIL] ... mã OTP kích hoạt tài khoản của bạn là: 123456`, mở MySQL thấy dòng mới trong bảng `users` (`PENDING_VERIFICATION`) và `jobseeker`!

---

## ✉️ CHẶNG 2: Làm API Xác Thực Email & Gửi Lại OTP (`POST /verify-email` & `POST /resend-otp`)

### 🧠 1. Hiểu luồng logic (UC-01 Bước 5-6 & SDD III.1.2)
Sau khi user nhận được 6 số OTP ở Chặng 1, họ nhập 6 số đó vào màn hình **Confirm Email**:
1. Hệ thống lấy bản băm OTP trong Redis ra so sánh với mã user nhập vào.
2. Nếu **sai**: Tăng biến đếm `FailedAttempts` lên 1. Nếu sai đủ **5 lần** $\rightarrow$ Xóa luôn OTP trong Redis để chống dò mã (Brute-force OTP).
3. Nếu **đúng**:
   - **Xóa ngay OTP trong Redis** (để mã đó không thể dùng lại lần 2).
   - Tìm `User` theo Email trong MySQL, đổi `AccountStatus` từ `PendingVerification` $\rightarrow$ `Active`, ghi nhận thời gian `EmailVerifiedAtUtc = DateTime.UtcNow`.
   - Khởi tạo `auth_version = 1` trên Redis cho user này.

---

### 💻 2. Các bước code nối tiếp cho Chặng 2

#### Bước 2.1: Thêm mã lỗi `InvalidOrExpiredOtp` vào `ErrorCode.cs`
Mở `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs`, thêm:
```csharp
    public static readonly ErrorCode InvalidOrExpiredOtp =
        new(1009, "The verification code (OTP) is invalid or has expired.", ErrorType.Validation);
```

#### Bước 2.2: Thêm hàm tìm User theo Email vào `IUserRepository` & `UserRepository`
1. Trong `IUserRepository.cs`, thêm dòng:
```csharp
    Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default);
```
2. Trong `UserRepository.cs`, thêm hàm thực thi:
```csharp
    public async Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) =>
        await _dbContext.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
```

#### Bước 2.3: Thêm hàm kiểm tra OTP và khởi tạo `auth_version` vào `IAuthSessionService` & `RedisAuthSessionService`
1. Mở `IAuthSessionService.cs`, thêm 2 hàm:
```csharp
    Task<bool> VerifyAndConsumeOtpAsync(string email, OtpPurpose purpose, string otpCode, CancellationToken cancellationToken = default);
    Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default);
```
2. Mở `RedisAuthSessionService.cs`, thêm thực thi cho 2 hàm đó:
```csharp
    private const int MaxOtpAttempts = 5; // SDD III.1.5: Tối đa 5 lần nhập sai OTP
    private static string UserVersionKey(string uid) => $"auth:user:{uid}:version";

    public async Task<long> GetOrCreateUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
    {
        var key = UserVersionKey(userId);
        var version = await _cache.GetAsync<long?>(key, cancellationToken);
        if (version.HasValue && version.Value > 0)
            return version.Value;

        await _cache.SetAsync(key, 1L, expiration: null, cancellationToken);
        return 1L;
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
                await _cache.RemoveAsync(key, cancellationToken); // Sai 5 lần -> hủy OTP luôn
            }
            else
            {
                await _cache.SetAsync(key, entry with { FailedAttempts = nextAttempts }, entry.ExpiresAtUtc - nowUtc, cancellationToken);
            }
            return false;
        }

        // Đúng -> Xóa OTP ngay để không dùng lại được nữa
        await _cache.RemoveAsync(key, cancellationToken);
        return true;
    }
```

#### Bước 2.4: Viết `VerifyEmailOtpHandler` và `ResendOtpHandler`
1. Tạo `src/CampusJob.Application/Features/Identity/Commands/VerifyEmailOtp/VerifyEmailOtpCommand.cs` và `VerifyEmailOtpHandler.cs`:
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

        var isOtpValid = await _authSessionService.VerifyAndConsumeOtpAsync(
            normalizedEmail,
            OtpPurpose.EmailVerification,
            command.OtpCode.Trim(),
            cancellationToken);

        if (!isOtpValid)
            throw new AppException(ErrorCode.InvalidOrExpiredOtp);

        var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken)
            ?? throw new AppException(ErrorCode.InvalidOrExpiredOtp);

        if (user.AccountStatus == AccountStatus.PendingVerification)
        {
            user.AccountStatus = AccountStatus.Active;
            user.EmailVerifiedAtUtc = DateTime.UtcNow;
            user.UpdatedAtUtc = DateTime.UtcNow;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await _authSessionService.GetOrCreateUserAuthVersionAsync(user.Id, cancellationToken);

        return Result<string>.Success("Email verified successfully. Your account is now active.");
    }
}
```

2. Tạo `src/CampusJob.Application/Features/Identity/Commands/ResendOtp/ResendOtpCommand.cs` và `ResendOtpHandler.cs`:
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

        if (user != null && user.AccountStatus == AccountStatus.PendingVerification)
        {
            var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
                normalizedEmail,
                OtpPurpose.EmailVerification,
                cancellationToken);

            await _emailSender.SendEmailAsync(
                normalizedEmail,
                "[CampusJob] Mã xác thực tài khoản mới (OTP)",
                $"Mã OTP mới của bạn là: {otpCode} (hiệu lực 5 phút).",
                cancellationToken);
        }

        return Result<string>.Success("If your account is pending verification, a new OTP has been sent.");
    }
}
```

#### Bước 2.5: Đăng ký DI và thêm 2 endpoint vào `AuthController`
1. Trong `src/CampusJob.Application/DependencyInjection.cs`, thêm:
```csharp
services.AddScoped<VerifyEmailOtpHandler>();
services.AddScoped<ResendOtpHandler>();
```
2. Trong `AuthController.cs`, inject thêm `VerifyEmailOtpHandler`, `ResendOtpHandler` và thêm 2 action:
```csharp
    [HttpPost("verify-email")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailOtpCommand command, CancellationToken cancellationToken)
    {
        var result = await _verifyEmailOtpHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }

    [HttpPost("resend-otp")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendOtp([FromBody] ResendOtpCommand command, CancellationToken cancellationToken)
    {
        var result = await _resendOtpHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }
```

> ✅ **TEST NGAY CHẶNG 2:**
> - Gọi `POST /api/Auth/verify-email` với mã OTP lấy ở Chặng 1 $\rightarrow$ Nhận về `200 OK`!
> - Kiểm tra bảng `users` trong MySQL $\rightarrow$ Thấy `account_status` đã chuyển sang `ACTIVE` và cột `email_verified_at` đã có ngày giờ!

---

## 🔑 CHẶNG 3: Làm API Đăng Nhập (`POST /api/auth/login`)

### 🧠 1. Hiểu luồng logic của API Đăng nhập (UC-08 & SDD III.1.1, III.1.2)
Khi người dùng nhập `Email` + `Password` bấm **Login**, hệ thống xử lý theo đúng thứ tự 7 bước sau:

```mermaid
flowchart TD
    A["1. Kiểm tra Rate Limit đăng nhập trên Redis\n(Đã sai quá 5 lần trong 15 phút chưa?)"] -->|Quá 5 lần| E1["Chặn 403 (Mã lỗi 1014)"]
    A -->|Hợp lệ| B["2. Tìm User kèm Role theo Email\nvà kiểm tra PasswordHasher.VerifyPassword"]
    B -->|Không tìm thấy hoặc Sai mật khẩu| E2["Tăng bộ đếm sai trên Redis\nTrả về 401 (Mã lỗi 1002 - MSG-C07)"]
    B -->|Đúng mật khẩu| C["3. Kiểm tra AccountStatus"]
    C -->|PENDING_VERIFICATION| E3["Trả về 403 (Mã lỗi 1005 - MSG-C09)"]
    C -->|BLOCKED / SUSPENDED / DEACTIVATED| E4["Trả về 403 (Mã lỗi 1006 - MSG-C08)"]
    C -->|ACTIVE| D["4. Xóa bộ đếm đăng nhập sai trên Redis\nLấy auth_version hiện tại của User"]
    D --> F["5. Sinh Refresh Token (sid.secret - hạn 7 ngày)\nSinh Access Token JWT (hạn 15 phút, chứa sub, sid, role, av)"]
    F --> G["6. Lưu Session vào Redis theo sid\n(Nếu user đã đăng nhập > 5 thiết bị -> xóa thiết bị cũ nhất)"]
    G --> H["7. Gắn Refresh Token vào HttpOnly Cookie (cho Web)\nhoặc trả qua JSON (cho Mobile) + Trả về Access Token"]
```

---

### 💻 2. Các bước code nối tiếp cho Chặng 3

#### Bước 3.1: Thêm mã lỗi đăng nhập vào `ErrorCode.cs`
Mở `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs`, thêm 3 mã lỗi sau:
```csharp
    public static readonly ErrorCode AccountNotVerified =
        new(1005, "Your account is not activated. Please check your email to verify your account.", ErrorType.Forbidden); // MSG-C09

    public static readonly ErrorCode AccountBlockedOrInactive =
        new(1006, "Your account has been blocked or deactivated due to policy violations. Please contact support.", ErrorType.Forbidden); // MSG-C08

    public static readonly ErrorCode LoginRateLimitExceeded =
        new(1014, "Too many failed login attempts. Please try again in 15 minutes.", ErrorType.Forbidden);
```

#### Bước 3.2: Tạo `ITokenService` và nâng cấp `TokenService.cs`
1. Tạo file `src/CampusJob.Application/Abstractions/Security/ITokenService.cs`:
```csharp
// File: src/CampusJob.Application/Abstractions/Security/ITokenService.cs
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Security;

public record GeneratedRefreshToken(
    string SessionId,
    string RawToken,      // Định dạng "{sid}.{secret}" trả về cho Client
    string TokenHash,     // Bản băm HMAC-SHA256 lưu trong Redis
    DateTime ExpiresAtUtc // Thời hạn tuyệt đối 7 ngày kể từ lúc login
);

public interface ITokenService
{
    string GenerateAccessToken(User user, string roleName, string sessionId, long authVersion);
    GeneratedRefreshToken GenerateRefreshToken(string? existingSessionId = null, DateTime? existingAbsoluteExpiryUtc = null);
    int AccessTokenExpirySeconds { get; }
}
```

2. Mở file `src/CampusJob.Infrastructure/Security/TokenService.cs` (đang là placeholder) và cập nhật:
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
        _expiryMinutes = 15; // SDD III.1.1: Access Token sống 15 phút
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
            ["sid"] = sessionId,             // ID phiên đăng nhập trên Redis
            ["av"] = authVersion.ToString(), // Phiên bản xác thực của User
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

        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    public GeneratedRefreshToken GenerateRefreshToken(string? existingSessionId = null, DateTime? existingAbsoluteExpiryUtc = null)
    {
        var sessionId = existingSessionId ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var secret = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));

        var rawToken = $"{sessionId}.{secret}";
        var tokenHash = ComputeHmacSha256(rawToken);
        var expiresAtUtc = existingAbsoluteExpiryUtc ?? DateTime.UtcNow.AddDays(7);

        return new GeneratedRefreshToken(sessionId, rawToken, tokenHash, expiresAtUtc);
    }

    protected string ComputeHmacSha256(string input)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_pepper);
        var inputBytes = Encoding.UTF8.GetBytes(input);
        return Convert.ToHexString(HMACSHA256.HashData(keyBytes, inputBytes)).ToLowerInvariant();
    }
}
```

#### Bước 3.3: Bổ sung hàm lưu Session và chống Brute-Force vào `IAuthSessionService` & `RedisAuthSessionService`
1. Mở `IAuthSessionService.cs`, thêm `AuthSessionData` và 4 hàm phục vụ Login:
```csharp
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

// Bên trong interface IAuthSessionService, thêm:
    Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default);
    Task<bool> IsLoginAllowedAsync(string email, CancellationToken cancellationToken = default);
    Task RecordFailedLoginAsync(string email, CancellationToken cancellationToken = default);
    Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default);
```

2. Mở `RedisAuthSessionService.cs`, thêm thực thi cho 4 hàm trên:
```csharp
    private const int MaxConcurrentSessionsPerUser = 5; // SDD III.1.1: Tối đa 5 thiết bị / user
    private const int MaxLoginFailures = 5;             // SDD III.1.5: Tối đa 5 lần sai / 15 phút

    private static string SessionKey(string sid) => $"auth:session:{sid}";
    private static string UserSessionsKey(string uid) => $"auth:user:{uid}:sessions";
    private string LoginFailureKey(string email) => $"rl:login:{ComputeHmac(email)}";

    public async Task CreateSessionAsync(AuthSessionData session, CancellationToken cancellationToken = default)
    {
        var ttl = session.ExpiresAtUtc - DateTime.UtcNow;
        if (ttl <= TimeSpan.Zero)
            ttl = TimeSpan.FromDays(7);

        // 1. Lưu session theo sid
        await _cache.SetAsync(SessionKey(session.SessionId), session, ttl, cancellationToken);

        // 2. Thêm sid vào danh sách thiết bị của user (nếu vượt quá 5 thiết bị thì xóa thiết bị cũ nhất)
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

    public async Task ClearFailedLoginAsync(string email, CancellationToken cancellationToken = default) =>
        await _cache.RemoveAsync(LoginFailureKey(email), cancellationToken);
```

#### Bước 3.4: Viết DTO kết quả đăng nhập và `LoginCommand`, `LoginValidator`, `LoginHandler`
1. Mở `src/CampusJob.Application/Features/Identity/DTOs/AuthDtos.cs`, thêm 2 record:
```csharp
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
    string RefreshToken,
    int ExpiresInSeconds,
    DateTime RefreshTokenExpiresAtUtc,
    UserAuthDto User
);
```

2. Mở `src/CampusJob.Application/Features/Identity/AuthValidationRules.cs`, bổ sung `using CampusJob.Application.Features.Identity.Commands.Login;` và thêm hàm `ValidateLogin`:
```csharp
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
```

3. Tạo 2 file trong `src/CampusJob.Application/Features/Identity/Commands/Login/`:
- `LoginCommand.cs`:
```csharp
// File: src/CampusJob.Application/Features/Identity/Commands/Login/LoginCommand.cs
namespace CampusJob.Application.Features.Identity.Commands.Login;

public class LoginCommand
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ClientType { get; set; } = "WEB"; // "WEB" hoặc "MOBILE"
}
```
- `LoginHandler.cs`:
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

        if (!await _authSessionService.IsLoginAllowedAsync(normalizedEmail, cancellationToken))
            throw new AppException(ErrorCode.LoginRateLimitExceeded);

        var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken);
        if (user == null || !_passwordHasher.VerifyPassword(command.Password, user.PasswordHash))
        {
            await _authSessionService.RecordFailedLoginAsync(normalizedEmail, cancellationToken);
            throw new AppException(ErrorCode.InvalidCredentials);
        }

        if (user.AccountStatus == AccountStatus.PendingVerification)
            throw new AppException(ErrorCode.AccountNotVerified);

        if (user.AccountStatus != AccountStatus.Active)
            throw new AppException(ErrorCode.AccountBlockedOrInactive);

        await _authSessionService.ClearFailedLoginAsync(normalizedEmail, cancellationToken);

        var authVersion = await _authSessionService.GetOrCreateUserAuthVersionAsync(user.Id, cancellationToken);
        var refreshToken = _tokenService.GenerateRefreshToken();
        var roleName = user.Role.Name.ToUpperInvariant();
        var accessToken = _tokenService.GenerateAccessToken(user, roleName, refreshToken.SessionId, authVersion);

        var nowUtc = DateTime.UtcNow;
        await _authSessionService.CreateSessionAsync(new AuthSessionData(
            SessionId: refreshToken.SessionId,
            UserId: user.Id,
            RefreshTokenHash: refreshToken.TokenHash,
            ClientType: string.IsNullOrWhiteSpace(command.ClientType) ? "WEB" : command.ClientType.ToUpperInvariant(),
            AuthVersion: authVersion,
            IssuedAtUtc: nowUtc,
            ExpiresAtUtc: refreshToken.ExpiresAtUtc,
            LastRotatedAtUtc: nowUtc
        ), cancellationToken);

        return Result<AuthTokensResultDto>.Success(new AuthTokensResultDto(
            AccessToken: accessToken,
            RefreshToken: refreshToken.RawToken,
            ExpiresInSeconds: _tokenService.AccessTokenExpirySeconds,
            RefreshTokenExpiresAtUtc: refreshToken.ExpiresAtUtc,
            User: new UserAuthDto(
                user.Id,
                user.Username,
                user.Email,
                user.FullName,
                roleName,
                user.AccountStatus.ToString().ToUpperInvariant(),
                user.AvatarUrl)
        ));
    }
}
```

#### Bước 3.5: Đăng ký DI và thêm `[HttpPost("login")]` vào `AuthController`
1. Trong `src/CampusJob.Application/DependencyInjection.cs`, thêm:
```csharp
services.AddScoped<LoginHandler>();
```
2. Trong `src/CampusJob.Infrastructure/DependencyInjection.cs`, thay dòng `services.AddSingleton<TokenService>();` bằng:
```csharp
services.AddSingleton<ITokenService, TokenService>();
```
3. Trong `AuthController.cs`, inject `LoginHandler` và thêm hàm `Login` + helper gắn Cookie:
```csharp
    private const string RefreshTokenCookieName = "__Host-cjs_rt";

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
            RefreshToken = isMobile ? data.RefreshToken : null,
            data.ExpiresInSeconds,
            data.User
        });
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
```

> ✅ **TEST NGAY CHẶNG 3:**
> - Gọi `POST /api/Auth/login` với `clientType: "MOBILE"`.
> - Nhập sai mật khẩu 5 lần liên tiếp $\rightarrow$ Lần thứ 6 thấy hệ thống chặn ngay với mã lỗi `1014 (Too many failed login attempts)`.
> - Nhập đúng tài khoản đã kích hoạt ở Chặng 2 $\rightarrow$ Nhận về `AccessToken` (JWT) và `RefreshToken` (dạng `sid.secret`)!

---

## 🛡️ CHẶNG 4: Kiểm Tra Phiên Trên Mỗi Request & Làm API Đăng Xuất (`POST /logout` & `POST /logout-all`)

### 🧠 1. Tại sao phải ghép "Kiểm tra phiên trên mỗi Request" chung với API Đăng xuất?
Nếu bạn chỉ viết API `POST /api/auth/logout` xóa session trong Redis, nhưng khi user cầm `AccessToken` cũ gọi lên API khác mà ASP.NET Core **chỉ kiểm tra chữ ký JWT** (không thèm hỏi Redis xem `sid` còn sống không hay `auth_version` đã tăng chưa), thì sau khi bấm Logout xong `AccessToken` cũ vẫn dùng được suốt 15 phút!

Do đó, ở Chặng 4 này chúng ta sẽ:
1. Viết hàm `ValidateRequestSessionAsync`, `RevokeSessionAsync` (Logout 1 máy) và `RevokeAllUserSessionsAsync` (Logout mọi máy).
2. Gắn `OnTokenValidated` vào `AuthenticationExtensions.cs` để **mọi request có `[Authorize]` đều phải kiểm tra `sid` và `av` trong Redis**.
3. Viết `LogoutHandler` và 2 endpoint `/api/auth/logout` & `/api/auth/logout-all`.

---

### 💻 2. Các bước code nối tiếp cho Chặng 4

#### Bước 4.1: Bổ sung các hàm kiểm tra & xóa Session vào `IAuthSessionService` & `RedisAuthSessionService`
1. Mở `IAuthSessionService.cs`, thêm:
```csharp
    Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default);
    Task<bool> ValidateRequestSessionAsync(string sessionId, string userId, long tokenAuthVersion, CancellationToken cancellationToken = default);
    Task RevokeSessionAsync(string sessionId, string userId, CancellationToken cancellationToken = default);
    Task RevokeAllUserSessionsAsync(string userId, CancellationToken cancellationToken = default);
    Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default);
```
2. Mở `RedisAuthSessionService.cs`, thêm thực thi cho các hàm trên:
```csharp
    public async Task<AuthSessionData?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default) =>
        await _cache.GetAsync<AuthSessionData>(SessionKey(sessionId), cancellationToken);

    public async Task<long> IncrementUserAuthVersionAsync(string userId, CancellationToken cancellationToken = default)
    {
        var current = await GetOrCreateUserAuthVersionAsync(userId, cancellationToken);
        var next = current + 1;
        await _cache.SetAsync(UserVersionKey(userId), next, expiration: null, cancellationToken);
        return next;
    }

    public async Task<bool> ValidateRequestSessionAsync(
        string sessionId,
        string userId,
        long tokenAuthVersion,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra sid còn tồn tại và chưa hết hạn trong Redis không
        var session = await GetSessionAsync(sessionId, cancellationToken);
        if (session == null || session.ExpiresAtUtc <= DateTime.UtcNow)
            return false;

        if (!string.Equals(session.UserId, userId, StringComparison.Ordinal))
            return false;

        // 2. Kiểm tra auth_version trong JWT có khớp với auth_version hiện tại của User không
        var currentUserVersion = await GetOrCreateUserAuthVersionAsync(userId, cancellationToken);
        return session.AuthVersion == tokenAuthVersion && session.AuthVersion == currentUserVersion;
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
        // Tăng auth_version lên 1 -> Vô hiệu hóa mọi JWT của user này ngay lập tức!
        await IncrementUserAuthVersionAsync(userId, cancellationToken);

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
```

#### Bước 4.2: Nâng cấp `AuthenticationExtensions.cs` để kiểm tra Redis trên mỗi Request
Mở `src/CampusJob.API/Extensions/AuthenticationExtensions.cs` và cập nhật:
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
                ClockSkew = TimeSpan.FromSeconds(30)
            };

            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var principal = context.Principal;
                    var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal?.FindFirstValue("sub");
                    var sessionId = principal?.FindFirstValue("sid");
                    var avClaim = principal?.FindFirstValue("av");

                    if (!string.IsNullOrWhiteSpace(sessionId) && !string.IsNullOrWhiteSpace(userId))
                    {
                        if (!long.TryParse(avClaim, out var tokenAuthVersion))
                        {
                            context.Fail("Invalid auth_version claim.");
                            return;
                        }

                        var sessionService = context.HttpContext.RequestServices.GetRequiredService<IAuthSessionService>();
                        var isValid = await sessionService.ValidateRequestSessionAsync(
                            sessionId,
                            userId,
                            tokenAuthVersion,
                            context.HttpContext.RequestAborted);

                        if (!isValid)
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

#### Bước 4.3: Viết `LogoutCommand` và `LogoutHandler`
Tạo 2 file trong `src/CampusJob.Application/Features/Identity/Commands/Logout/`:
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
            await _authSessionService.RevokeAllUserSessionsAsync(command.UserId, cancellationToken);
            return Result<string>.Success("Logged out from all devices successfully.");
        }

        if (!string.IsNullOrWhiteSpace(command.SessionId))
        {
            await _authSessionService.RevokeSessionAsync(command.SessionId, command.UserId, cancellationToken);
        }

        return Result<string>.Success("Logged out successfully.");
    }
}
```

#### Bước 4.4: Đăng ký DI và thêm `/logout`, `/logout-all` vào `AuthController`
1. Trong `src/CampusJob.Application/DependencyInjection.cs`, thêm:
```csharp
services.AddScoped<LogoutHandler>();
```
2. Trong `AuthController.cs` (thêm `using System.Security.Claims;`), inject `LogoutHandler` và thêm 2 endpoint:
```csharp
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
```

> ✅ **TEST NGAY CHẶNG 4:**
> 1. Đăng nhập lấy `AccessToken`.
> 2. Dán `Bearer {AccessToken}` vào Swagger, gọi `POST /api/Auth/logout` $\rightarrow$ Thành công (`200 OK`).
> 3. Giữ nguyên `AccessToken` đó (vẫn còn hạn 14 phút), gọi lại `POST /api/Auth/logout` một lần nữa $\rightarrow$ Bị chặn ngay lập tức với **`401 Unauthorized`** vì `sid` trong Redis đã bị xóa!

---

## 🔄 CHẶNG 5: Làm API Làm Mới Token (`POST /api/auth/refresh-token`)

### 🧠 1. Hiểu luồng logic Xoay Vòng Refresh Token (SDD III.1.1 & III.1.2)
Khi `AccessToken` (15 phút) hết hạn, Client gửi `RefreshToken` (`sid.secret`) lên `POST /api/auth/refresh-token`:
1. Tách chuỗi `sid.secret` lấy `sid` và băm toàn bộ chuỗi ra `incomingHash`.
2. Đọc `session` từ Redis theo `sid`. Kiểm tra đã quá 7 ngày chưa và `auth_version` còn khớp không.
3. Tìm `User` theo `session.UserId` trong MySQL để chắc chắn tài khoản không bị Admin khóa (`BLOCKED`) trong lúc đang dùng.
4. **Kiểm tra chống dùng lại (Token Reuse Detection)**:
   - So sánh `incomingHash` với `session.RefreshTokenHash` đang lưu trong Redis.
   - Nếu **KHÔNG KHỚP** (nghĩa là token này là token cũ đã từng được đổi rồi, có dấu hiệu bị kẻ gian đánh cắp): **Xóa ngay phiên `sid`** và báo lỗi `401`!
   - Nếu **KHỚP**: Cập nhật `RefreshTokenHash` mới vào Redis (nhưng **giữ nguyên `ExpiresAtUtc` 7 ngày ban đầu**) và trả về cặp `AccessToken` mới + `RefreshToken` mới.

---

### 💻 2. Các bước code nối tiếp cho Chặng 5

#### Bước 5.1: Thêm hàm `GetByIdWithRoleAsync` vào `IUserRepository` & `UserRepository`
1. Trong `IUserRepository.cs`, thêm:
```csharp
    Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default);
```
2. Trong `UserRepository.cs`, thêm:
```csharp
    public async Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default) =>
        await _dbContext.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
```

#### Bước 5.2: Thêm hàm tách và băm Refresh Token vào `ITokenService` & `TokenService`
1. Trong `ITokenService.cs`, thêm:
```csharp
    bool TryParseRefreshToken(string rawRefreshToken, out string sessionId, out string tokenHash);
```
2. Trong `TokenService.cs`, thêm:
```csharp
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
```

#### Bước 5.3: Thêm hàm xoay vòng `RotateRefreshTokenAsync` vào `IAuthSessionService` & `RedisAuthSessionService`
1. Trong `IAuthSessionService.cs`, thêm:
```csharp
    Task<bool> RotateRefreshTokenAsync(string sessionId, string expectedOldHash, string newHash, DateTime nowUtc, CancellationToken cancellationToken = default);
```
2. Trong `RedisAuthSessionService.cs`, thêm:
```csharp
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

        var oldBytes = Encoding.UTF8.GetBytes(session.RefreshTokenHash);
        var incomingBytes = Encoding.UTF8.GetBytes(expectedOldHash);

        if (!CryptographicOperations.FixedTimeEquals(oldBytes, incomingBytes))
            return false;

        var updatedSession = session with
        {
            RefreshTokenHash = newHash,
            LastRotatedAtUtc = nowUtc
        };

        await _cache.SetAsync(SessionKey(sessionId), updatedSession, session.ExpiresAtUtc - nowUtc, cancellationToken);
        return true;
    }
```

#### Bước 5.4: Viết `RefreshTokenCommand` và `RefreshTokenHandler`
Tạo 2 file trong `src/CampusJob.Application/Features/Identity/Commands/RefreshToken/`:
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
        if (!_tokenService.TryParseRefreshToken(command.RefreshToken, out var sessionId, out var incomingHash))
            throw new AppException(ErrorCode.InvalidToken);

        var session = await _authSessionService.GetSessionAsync(sessionId, cancellationToken);
        var nowUtc = DateTime.UtcNow;

        if (session == null || session.ExpiresAtUtc <= nowUtc)
            throw new AppException(ErrorCode.TokenExpired);

        var currentAuthVersion = await _authSessionService.GetOrCreateUserAuthVersionAsync(session.UserId, cancellationToken);
        if (session.AuthVersion != currentAuthVersion)
        {
            await _authSessionService.RevokeSessionAsync(sessionId, session.UserId, cancellationToken);
            throw new AppException(ErrorCode.TokenExpired);
        }

        var user = await _userRepository.GetByIdWithRoleAsync(session.UserId, cancellationToken);
        if (user == null || user.AccountStatus != AccountStatus.Active)
        {
            await _authSessionService.RevokeSessionAsync(sessionId, session.UserId, cancellationToken);
            throw new AppException(ErrorCode.AccountBlockedOrInactive);
        }

        // Sinh Refresh Token mới nhưng giữ nguyên SessionId và ExpiresAtUtc 7 ngày ban đầu
        var rotatedRefresh = _tokenService.GenerateRefreshToken(sessionId, session.ExpiresAtUtc);

        var rotatedSuccess = await _authSessionService.RotateRefreshTokenAsync(
            sessionId,
            expectedOldHash: incomingHash,
            newHash: rotatedRefresh.TokenHash,
            nowUtc: nowUtc,
            cancellationToken: cancellationToken);

        if (!rotatedSuccess)
        {
            // Phát hiện Refresh Token cũ bị mang ra dùng lại -> Xóa phiên ngay lập tức!
            await _authSessionService.RevokeSessionAsync(sessionId, session.UserId, cancellationToken);
            throw new AppException(ErrorCode.InvalidToken);
        }

        var roleName = user.Role.Name.ToUpperInvariant();
        var newAccessToken = _tokenService.GenerateAccessToken(user, roleName, sessionId, currentAuthVersion);

        return Result<AuthTokensResultDto>.Success(new AuthTokensResultDto(
            AccessToken: newAccessToken,
            RefreshToken: rotatedRefresh.RawToken,
            ExpiresInSeconds: _tokenService.AccessTokenExpirySeconds,
            RefreshTokenExpiresAtUtc: rotatedRefresh.ExpiresAtUtc,
            User: new UserAuthDto(
                user.Id,
                user.Username,
                user.Email,
                user.FullName,
                roleName,
                user.AccountStatus.ToString().ToUpperInvariant(),
                user.AvatarUrl)
        ));
    }
}
```

#### Bước 5.5: Đăng ký DI và cập nhật `[HttpPost("refresh-token")]` trong `AuthController`
1. Trong `src/CampusJob.Application/DependencyInjection.cs`, thêm:
```csharp
services.AddScoped<RefreshTokenHandler>();
```
2. Trong `AuthController.cs`, inject `RefreshTokenHandler` và thêm action:
```csharp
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
```

> ✅ **TEST NGAY CHẶNG 5:**
> 1. Đăng nhập lấy `RefreshToken_1`.
> 2. Gửi `RefreshToken_1` vào `POST /api/Auth/refresh-token` $\rightarrow$ Nhận về `RefreshToken_2` mới.
> 3. Cố tình gửi lại `RefreshToken_1` cũ vào `POST /api/Auth/refresh-token` $\rightarrow$ Bị từ chối với `401 Unauthorized` và cả `RefreshToken_2` cũng bị khóa luôn để bảo vệ tài khoản!

---

## 🔐 CHẶNG 6: Làm Bộ 3 API Mật Khẩu (`forgot-password`, `reset-password`, `change-password`)

### 🧠 1. Tại sao để 3 API này ở Chặng cuối lại cực kỳ nhàn?
Vì ở Chặng 1, 2, 3, 4 bạn **đã viết xong toàn bộ công cụ hạ tầng** rồi!
- `ForgotPassword` dùng lại `GenerateAndStoreOtpAsync(..., OtpPurpose.PasswordReset)` của Chặng 1.
- `ResetPassword` dùng lại `VerifyAndConsumeOtpAsync(..., OtpPurpose.PasswordReset)` của Chặng 2 + `HashPassword` của Chặng 1 + `RevokeAllUserSessionsAsync` của Chặng 4.
- `ChangePassword` dùng lại `VerifyPassword` + `HashPassword` của Chặng 1 + `RevokeAllUserSessionsAsync` của Chặng 4.

👉 **Bạn không phải sửa thêm bất kỳ dòng nào ở `Infrastructure` nữa**, chỉ cần viết 3 Handler ở `Application` và mở 3 endpoint ở `AuthController`!

---

### 💻 2. Các bước code cho Chặng 6

#### Bước 6.1: Thêm 2 mã lỗi đổi mật khẩu vào `ErrorCode.cs`
```csharp
    public static readonly ErrorCode CurrentPasswordIncorrect =
        new(1012, "The current password is incorrect.", ErrorType.Validation);

    public static readonly ErrorCode NewPasswordMustDiffer =
        new(1013, "The new password must be different from your current password.", ErrorType.Validation);
```

#### Bước 6.2: Bổ sung các hàm validate mật khẩu vào `AuthValidationRules.cs`
Mở `src/CampusJob.Application/Features/Identity/AuthValidationRules.cs`, bổ sung `using` cho `ForgotPassword`, `ResetPassword`, `ChangePassword` và thêm 3 hàm:
```csharp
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
```

#### Bước 6.3: Viết `ForgotPasswordCommand` & `ForgotPasswordHandler` (UC-09 Bước 1-3)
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

        // Không tiết lộ email có tồn tại hay không (SRS UC-09 A1)
        if (user != null && user.AccountStatus == AccountStatus.Active)
        {
            var otpCode = await _authSessionService.GenerateAndStoreOtpAsync(
                normalizedEmail,
                OtpPurpose.PasswordReset,
                cancellationToken);

            await _emailSender.SendEmailAsync(
                normalizedEmail,
                "[CampusJob] Mã khôi phục mật khẩu (OTP)",
                $"Xin chào {user.FullName}, mã OTP để đặt lại mật khẩu của bạn là: {otpCode} (hiệu lực 5 phút).",
                cancellationToken);
        }

        return Result<string>.Success("If an active account is associated with this email, a recovery code has been sent.");
    }
}
```

#### Bước 6.4: Viết `ResetPasswordCommand` & `ResetPasswordHandler` (UC-09 Bước 4-5)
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

        var isOtpValid = await _authSessionService.VerifyAndConsumeOtpAsync(
            normalizedEmail,
            OtpPurpose.PasswordReset,
            command.OtpCode.Trim(),
            cancellationToken);

        if (!isOtpValid)
            throw new AppException(ErrorCode.InvalidOrExpiredOtp);

        var user = await _userRepository.GetByEmailWithRoleAsync(normalizedEmail, cancellationToken)
            ?? throw new AppException(ErrorCode.InvalidOrExpiredOtp);

        // Tăng auth_version để thu hồi mọi thiết bị đang đăng nhập bằng mật khẩu cũ
        await _authSessionService.RevokeAllUserSessionsAsync(user.Id, cancellationToken);

        user.PasswordHash = _passwordHasher.HashPassword(command.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success("Your password has been reset successfully. Please sign in with your new password.");
    }
}
```

#### Bước 6.5: Viết `ChangePasswordCommand` & `ChangePasswordHandler` (UC-12)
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

        var user = await _userRepository.GetByIdWithRoleAsync(currentUserId, cancellationToken)
            ?? throw new AppException(ErrorCode.AuthenticationRequired);

        if (!_passwordHasher.VerifyPassword(command.CurrentPassword, user.PasswordHash))
            throw new AppException(ErrorCode.CurrentPasswordIncorrect);

        await _authSessionService.RevokeAllUserSessionsAsync(user.Id, cancellationToken);

        user.PasswordHash = _passwordHasher.HashPassword(command.NewPassword);
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success("Password changed successfully. Please sign in again.");
    }
}
```

#### Bước 6.6: Đăng ký DI và thêm 3 endpoint cuối cùng vào `AuthController`
1. Trong `src/CampusJob.Application/DependencyInjection.cs`, thêm:
```csharp
services.AddScoped<ForgotPasswordHandler>();
services.AddScoped<ResetPasswordHandler>();
services.AddScoped<ChangePasswordHandler>();
```
2. Trong `AuthController.cs`, inject 3 Handler trên và thêm 3 endpoint:
```csharp
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        var result = await _forgotPasswordHandler.HandleAsync(command, cancellationToken);
        return Ok(new { Message = result.Value });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var result = await _resetPasswordHandler.HandleAsync(command, cancellationToken);
        Response.Cookies.Delete(RefreshTokenCookieName);
        return Ok(new { Message = result.Value });
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub") ?? string.Empty;
        var result = await _changePasswordHandler.HandleAsync(command, userId, cancellationToken);
        Response.Cookies.Delete(RefreshTokenCookieName);
        return Ok(new { Message = result.Value });
    }
```

---

## 🎉 Bảng Tổng Kết Sự Tiến Hóa Qua 6 Chặng

| Chặng | API hoàn thành | Bạn đã học & thêm vào hệ thống những gì? |
| :--- | :--- | :--- |
| **Chặng 1** | `POST /api/auth/register` | Cách validate dữ liệu, băm mật khẩu `PBKDF2`, lưu `User` + `JobSeeker`/`Recruiter`, sinh OTP băm HMAC trong Redis. |
| **Chặng 2** | `POST /api/auth/verify-email`<br>`POST /api/auth/resend-otp` | Cách tiêu hủy OTP nguyên tử (chống dùng lại, giới hạn sai 5 lần), kích hoạt `AccountStatus.Active` và khởi tạo `auth_version = 1`. |
| **Chặng 3** | `POST /api/auth/login` | Cách chặn Brute-force Login (5 lần/15 phút), sinh JWT 15 phút + Refresh Token `sid.secret` 7 ngày, giới hạn tối đa 5 thiết bị/user. |
| **Chặng 4** | `POST /api/auth/logout`<br>`POST /api/auth/logout-all` | Cách chặn tức thì JWT đã bị thu hồi ngay tại `AuthenticationExtensions.OnTokenValidated` qua `sid` và `auth_version`. |
| **Chặng 5** | `POST /api/auth/refresh-token` | Cơ chế Xoay vòng (Rotate) Refresh Token và tự động khóa phiên khi phát hiện Token cũ bị đánh cắp/dùng lại. |
| **Chặng 6** | `POST /api/auth/forgot-password`<br>`POST /api/auth/reset-password`<br>`POST /api/auth/change-password` | Tái sử dụng toàn bộ kiến trúc OTP + PasswordHasher + `auth_version` để hoàn thiện vòng đời bảo mật tài khoản. |
