# Hướng Dẫn Code Tuần Tự Từng API: Hồ Sơ Tài Khoản Cá Nhân Chung (Common Account Profile - WBS 02 / SRS Mục 2)

> 🎯 **Mục tiêu của tài liệu này:**
> Hướng dẫn triển khai chi tiết **từng tính năng và API (Vertical Slice)** phục vụ trọn vẹn nhóm chức năng **Account Profiles and Notifications (Mục 2 trong SRS.md)**:
> - `UC-10: Manage Profile` (Xem thông tin hồ sơ tài khoản cá nhân của chính mình)
> - `UC-11: Update Profile` (Cập nhật thông tin cá nhân: Họ tên, Ngày sinh, Giới tính, Số điện thoại)
> - `Avatar Upload Management` (Tải ảnh đại diện cá nhân lên Cloudinary và lưu vào CSDL)
>
> 💡 **Khác biệt quan trọng:**
> - **Hồ sơ tài khoản cá nhân chung (`Account Profile`):** Áp dụng cho **mọi người dùng đăng nhập** (bất kể là Sinh viên `JOBSEEKER`, Nhà tuyển dụng `RECRUITER`, Quản lý `MANAGER` hay `ADMIN`). Mọi người đều có một tài khoản người dùng cơ sở lưu tại bảng `users`.
> - **Khác với Quản trị người dùng (`/api/users`):** `/api/users` là màn hình CRUD của Admin quản lý tài khoản người khác. Còn `/api/account/profile` là nơi mỗi người tự quản lý thông tin của chính mình.
>
> **Nguyên tắc học & làm:**
> Mỗi **Chặng** tương ứng với một tính năng hoàn chỉnh:
> 1. **Hiểu kịch bản nghiệp vụ & luồng dữ liệu** chuẩn hóa theo tài liệu `SRS.md` và `SDD.md`.
> 2. **Viết code chuẩn Clean Architecture** (`Domain/Entities` -> `Application/DTOs, Handlers` -> `Infrastructure/Persistence` -> `API/Controllers`).
> 3. **Bật Swagger kiểm thử ngay lập tức** trước khi bước sang chặng tiếp theo.

---

## 🗺️ Lộ Trình 5 Chặng Thực Hành

```mermaid
flowchart TD
    S0["Chặng 0: Kiểm tra CSDL & Bảng users (MySQL 8.0+) (5 phút)"] --> S1
    S1["Chặng 1: API Xem Hồ Sơ Tài Khoản Cá Nhân (UC-10)\nGET /api/account/profile (Lấy thông tin từ Token ICurrentUser)"] --> S2
    S2["Chặng 2: API Cập Nhật Thông Tin Cá Nhân (UC-11)\nPUT /api/account/profile (Họ tên, Ngày sinh, Giới tính, SĐT)"] --> S3
    S3["Chặng 3: API Tải Lên & Cập Nhật Ảnh Đại Diện (Cloudinary Integration)\nPOST /api/account/avatar (Upload file ảnh multipart)"] --> S4
    S4["Chặng 4: Tích Hợp Controller & Đăng Ký Dependency Injection\nHoàn thiện AccountController & AddScoped Handlers"] --> S5
    S5["Chặng 5: Viết Bộ Unit Tests Tự Động (xUnit)\nKiểm thử 100% các kịch bản thành công và validation rules"]
```

---

## 🛠️ CHẶNG 0: Kiểm Tra CSDL & Bảng `users` (5 Phút)

Bảng `users` trong CSDL `campusjob` là bảng gốc chứa thông tin tài khoản chung của tất cả người dùng trong hệ thống:

```sql
USE campusjob;

-- Cấu trúc bảng users (Trích xuất từ schema.sql)
DESCRIBE users;
```

Bảng `users` có các cột liên quan đến Profile cá nhân:
- `id` (VARCHAR(50)): Mã định danh duy nhất của tài khoản.
- `username` (VARCHAR(50)): Tên đăng nhập (Bất biến / Không cho phép sửa).
- `email` (VARCHAR(100)): Email tài khoản (Bất biến ở form Profile; đổi email cần quy trình OTP riêng).
- `full_name` (VARCHAR(100)): Họ và tên người dùng (Có thể chỉnh sửa).
- `date_of_birth` (DATE): Ngày sinh (Có thể chỉnh sửa).
- `phone_number` (VARCHAR(20)): Số điện thoại liên hệ (Có thể chỉnh sửa).
- `gender` (ENUM('MALE','FEMALE','OTHER')): Giới tính (Có thể chỉnh sửa).
- `avatar_url` (VARCHAR(500)): Link ảnh đại diện lưu trữ trên Cloudinary.
- `role_id` (BIGINT): Vai trò của tài khoản (Read-only).
- `account_status` (ENUM): Trạng thái tài khoản (Read-only đối với người dùng thông thường).

---

## 👤 CHẶNG 1: API Xem Hồ Sơ Tài Khoản Cá Nhân (`GET /api/account/profile`) - UC-10

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS Mục 2.1)
- **Mục đích:** Khi người dùng vào trang **"Cài đặt tài khoản" -> "Hồ sơ cá nhân" (Personal Profile)**, ứng dụng gọi API này để tải thông tin của chính người dùng đó.
- **Bảo mật:** Không truyền `userId` qua URL hay query param để tránh lộ dữ liệu người khác. Backend tự động trích xuất `userId` từ JWT Access Token thông qua `ICurrentUser.UserId`.

```mermaid
sequenceDiagram
    participant User as Người dùng (Bất kỳ Role nào)
    participant Controller as AccountController
    participant Handler as GetMyProfileHandler
    participant DB as MySQL (users & roles)

    User->>Controller: GET /api/account/profile (Bearer JWT Token)
    Controller->>Handler: HandleAsync(query)
    Handler->>Handler: Lấy userId từ ICurrentUser
    Handler->>DB: Truy vấn User kèm Role theo userId
    DB-->>Handler: Trả về Entity User
    Handler-->>Controller: Success(UserProfileDto)
    Controller-->>User: 200 OK (JSON Profile)
```

---

### 💻 2. Các bước triển khai

#### Bước 1.1: Tạo DTOs cho Hồ sơ tài khoản cá nhân
Tạo file: `src/CampusJob.Application/Features/Account/DTOs/UserProfileDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Account/DTOs/UserProfileDto.cs
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Account.DTOs;

public sealed record UserProfileDto(
    string Id,
    string Username,
    string Email,
    string? FullName,
    string? PhoneNumber,
    DateOnly? DateOfBirth,
    Gender? Gender,
    string? AvatarUrl,
    string Role,
    string AccountStatus,
    bool IsEmailVerified,
    DateTime CreatedAtUtc
);
```

#### Bước 1.2: Viết Query & Handler xem hồ sơ cá nhân
Tạo file: `src/CampusJob.Application/Features/Account/Queries/GetMyProfile/GetMyProfileHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Account/Queries/GetMyProfile/GetMyProfileHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Account.DTOs;

namespace CampusJob.Application.Features.Account.Queries.GetMyProfile;

public sealed record GetMyProfileQuery;

public class GetMyProfileHandler
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUser _currentUser;

    public GetMyProfileHandler(
        IUserRepository userRepository,
        ICurrentUser currentUser)
    {
        _userRepository = userRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<UserProfileDto>> HandleAsync(
        GetMyProfileQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var user = await _userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
        if (user is null)
            throw new AppException(ErrorCode.AuthenticationRequired);

        var dto = new UserProfileDto(
            Id: user.Id,
            Username: user.Username,
            Email: user.Email,
            FullName: user.FullName,
            PhoneNumber: user.PhoneNumber,
            DateOfBirth: user.DateOfBirth,
            Gender: user.Gender,
            AvatarUrl: user.AvatarUrl,
            Role: user.Role?.Name ?? "UNKNOWN",
            AccountStatus: user.AccountStatus.ToString(),
            IsEmailVerified: user.EmailVerifiedAtUtc.HasValue,
            CreatedAtUtc: user.CreatedAtUtc
        );

        return Result<UserProfileDto>.Success(dto);
    }
}
```

---

## ✏️ CHẶNG 2: API Cập Nhật Thông Tin Cá Nhân (`PUT /api/account/profile`) - UC-11

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS Mục 2.2)
- **Các trường được phép sửa:**
  - `FullName`: Họ và tên (Bắt buộc, không được để trống, tối đa 100 ký tự).
  - `PhoneNumber`: Số điện thoại liên hệ (Định dạng chuẩn 10 số di động Việt Nam).
  - `DateOfBirth`: Ngày sinh (Không được ở tương lai, tuổi hợp lệ từ 15 đến 100 tuổi).
  - `Gender`: Giới tính (`MALE`, `FEMALE`, `OTHER`).
- **Các trường bảo vệ (Cấm sửa):**
  - `Email` và `Username`: Là định danh tài khoản, không cho phép sửa qua form này.
  - `Role`: Phân quyền hệ thống, người dùng không thể tự nâng quyền.

```mermaid
sequenceDiagram
    participant User as Người dùng
    participant Controller as AccountController
    participant Handler as UpdateMyProfileHandler
    participant DB as MySQL (users)

    User->>Controller: PUT /api/account/profile (Body JSON)
    Controller->>Handler: HandleAsync(command)
    Handler->>Handler: 1. Validate định dạng SĐT, Tuổi tác, Họ tên
    Handler->>DB: 2. Lấy User theo ICurrentUser.UserId
    Handler->>Handler: 3. Cập nhật các trường thông tin
    Handler->>DB: 4. Commit qua IUnitOfWork.SaveChangesAsync()
    Handler-->>Controller: Success("Profile updated successfully.")
    Controller-->>User: 200 OK
```

---

### 💻 2. Các bước triển khai

#### Bước 2.1: Tạo Command & Validator
Tạo file: `src/CampusJob.Application/Features/Account/Commands/UpdateProfile/UpdateMyProfileCommand.cs`:

```csharp
// File: src/CampusJob.Application/Features/Account/Commands/UpdateProfile/UpdateMyProfileCommand.cs
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Account.Commands.UpdateProfile;

public sealed record UpdateMyProfileCommand(
    string FullName,
    string? PhoneNumber,
    DateOnly? DateOfBirth,
    Gender? Gender
);
```

#### Bước 2.2: Viết Handler cập nhật thông tin cá nhân
Tạo file: `src/CampusJob.Application/Features/Account/Commands/UpdateProfile/UpdateMyProfileHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Account/Commands/UpdateProfile/UpdateMyProfileHandler.cs
using System.Text.RegularExpressions;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Account.DTOs;

namespace CampusJob.Application.Features.Account.Commands.UpdateProfile;

public class UpdateMyProfileHandler
{
    private static readonly Regex VietnamPhoneRegex = new(@"^(0[3|5|7|8|9])[0-9]{8}$", RegexOptions.Compiled);

    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateMyProfileHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<UserProfileDto>> HandleAsync(
        UpdateMyProfileCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Validation Logic
        if (string.IsNullOrWhiteSpace(command.FullName))
            throw new ValidationException(nameof(command.FullName), "Full name is required.");

        if (command.FullName.Trim().Length > 100)
            throw new ValidationException(nameof(command.FullName), "Full name must not exceed 100 characters.");

        if (!string.IsNullOrWhiteSpace(command.PhoneNumber))
        {
            var cleanedPhone = command.PhoneNumber.Trim().Replace(" ", "").Replace("-", "");
            if (!VietnamPhoneRegex.IsMatch(cleanedPhone))
                throw new ValidationException(nameof(command.PhoneNumber), "Phone number is invalid. It must be a 10-digit Vietnamese mobile number (e.g. 0901234567).");
        }

        if (command.DateOfBirth.HasValue)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            if (command.DateOfBirth.Value > today)
                throw new ValidationException(nameof(command.DateOfBirth), "Date of birth cannot be in the future.");

            var age = today.Year - command.DateOfBirth.Value.Year;
            if (command.DateOfBirth.Value > today.AddYears(-age)) age--;

            if (age < 15 || age > 100)
                throw new ValidationException(nameof(command.DateOfBirth), "Age must be between 15 and 100 years old.");
        }

        // 2. Lấy dữ liệu và Cập nhật
        var user = await _userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
        if (user is null)
            throw new AppException(ErrorCode.AuthenticationRequired);

        user.FullName = command.FullName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber) ? null : command.PhoneNumber.Trim();
        user.DateOfBirth = command.DateOfBirth;
        user.Gender = command.Gender;
        user.UpdatedAtUtc = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = new UserProfileDto(
            Id: user.Id,
            Username: user.Username,
            Email: user.Email,
            FullName: user.FullName,
            PhoneNumber: user.PhoneNumber,
            DateOfBirth: user.DateOfBirth,
            Gender: user.Gender,
            AvatarUrl: user.AvatarUrl,
            Role: user.Role?.Name ?? "UNKNOWN",
            AccountStatus: user.AccountStatus.ToString(),
            IsEmailVerified: user.EmailVerifiedAtUtc.HasValue,
            CreatedAtUtc: user.CreatedAtUtc
        );

        return Result<UserProfileDto>.Success(dto);
    }
}
```

---

## 🖼️ CHẶNG 3: API Tải Lên & Cập Nhật Ảnh Đại Diện (`POST /api/account/avatar`)

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS Mục 2.2)
- Người dùng chọn 1 file ảnh từ thiết bị (máy tính hoặc camera điện thoại).
- **Quy tắc kiểm tra file (Validation):**
  - Chỉ chấp nhận ảnh: `.jpg`, `.jpeg`, `.png`, `.webp` (MIME Type: `image/jpeg`, `image/png`, `image/webp`).
  - Dung lượng file tối đa: **2 MB** (tránh nghẽn băng thông và tràn bộ nhớ).
- Hệ thống gửi file stream lên dịch vụ lưu trữ đám mây **Cloudinary** vào thư mục `users/{userId}/avatar`.
- Sau khi upload thành công, Cloudinary trả về đường dẫn HTTPS an toàn (`SecureUrl`), hệ thống lưu URL này vào cột `avatar_url` của bảng `users`.

---

### 💻 2. Các bước triển khai

#### Bước 3.1: Tạo Command Upload Avatar
Tạo file: `src/CampusJob.Application/Features/Account/Commands/UploadAvatar/UploadAvatarCommand.cs`:

```csharp
// File: src/CampusJob.Application/Features/Account/Commands/UploadAvatar/UploadAvatarCommand.cs
namespace CampusJob.Application.Features.Account.Commands.UploadAvatar;

public sealed record UploadAvatarCommand(
    Stream FileStream,
    string FileName,
    string ContentType,
    long FileLength
);
```

#### Bước 3.2: Viết Handler Upload Avatar
Tạo file: `src/CampusJob.Application/Features/Account/Commands/UploadAvatar/UploadAvatarHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Account/Commands/UploadAvatar/UploadAvatarHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Account.Commands.UploadAvatar;

public class UploadAvatarHandler
{
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    private readonly IUserRepository _userRepository;
    private readonly IFileStorage _fileStorage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UploadAvatarHandler(
        IUserRepository userRepository,
        IFileStorage fileStorage,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _userRepository = userRepository;
        _fileStorage = fileStorage;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> HandleAsync(
        UploadAvatarCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Validate MIME type
        if (!AllowedMimeTypes.Contains(command.ContentType))
            throw new ValidationException("File", "Only JPEG, PNG, and WEBP image formats are supported for avatar.");

        // 2. Validate Dung lượng (Tối đa 2MB = 2 * 1024 * 1024 bytes)
        if (command.FileLength > 2 * 1024 * 1024)
            throw new ValidationException("File", "Avatar image size must not exceed 2 MB.");

        // 3. Storage file name
        var fileExtension = Path.GetExtension(command.FileName);
        var storageFileName = $"users/{userId}/avatar/{Guid.NewGuid():N}{fileExtension}";

        // 4. Upload lên Cloudinary
        var avatarUrl = await _fileStorage.UploadFileAsync(
            command.FileStream,
            storageFileName,
            command.ContentType,
            cancellationToken);

        // 5. Lưu URL vào CSDL
        var user = await _userRepository.GetByIdWithRoleAsync(userId, cancellationToken);
        if (user is null)
            throw new AppException(ErrorCode.AuthenticationRequired);

        user.AvatarUrl = avatarUrl;
        user.UpdatedAtUtc = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success(avatarUrl);
    }
}
```

---

## 🚀 CHẶNG 4: Tích Hợp Controller & Đăng Ký Dependency Injection

### 1. Tạo Contract DTO cho Request: `UploadAvatarRequest.cs`
Tạo file: `src/CampusJob.API/Contracts/Account/UploadAvatarRequest.cs`:

```csharp
// File: src/CampusJob.API/Contracts/Account/UploadAvatarRequest.cs
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace CampusJob.API.Contracts.Account;

public sealed class UploadAvatarRequest
{
    [Required]
    public required IFormFile File { get; init; }
}
```

### 2. Tạo file Controller chuẩn RESTful: `AccountController.cs`
Tạo file: `src/CampusJob.API/Controllers/AccountController.cs`:

```csharp
// File: src/CampusJob.API/Controllers/AccountController.cs
using CampusJob.API.Contracts.Account;
using CampusJob.Application.Features.Account.Commands.UpdateProfile;
using CampusJob.Application.Features.Account.Commands.UploadAvatar;
using CampusJob.Application.Features.Account.DTOs;
using CampusJob.Application.Features.Account.Queries.GetMyProfile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize] // Áp dụng cho bất kỳ User nào đã đăng nhập
public class AccountController : ControllerBase
{
    private readonly GetMyProfileHandler _getMyProfileHandler;
    private readonly UpdateMyProfileHandler _updateMyProfileHandler;
    private readonly UploadAvatarHandler _uploadAvatarHandler;

    public AccountController(
        GetMyProfileHandler getMyProfileHandler,
        UpdateMyProfileHandler updateMyProfileHandler,
        UploadAvatarHandler uploadAvatarHandler)
    {
        _getMyProfileHandler = getMyProfileHandler;
        _updateMyProfileHandler = updateMyProfileHandler;
        _uploadAvatarHandler = uploadAvatarHandler;
    }

    /// <summary>Xem thông tin hồ sơ tài khoản cá nhân của chính mình (UC-10).</summary>
    [HttpGet("profile")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileDto>> GetMyProfile(CancellationToken cancellationToken)
    {
        var result = await _getMyProfileHandler.HandleAsync(new GetMyProfileQuery(), cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Cập nhật thông tin cá nhân: Họ tên, Ngày sinh, Giới tính, Số điện thoại (UC-11).</summary>
    [HttpPut("profile")]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserProfileDto>> UpdateMyProfile(
        [FromBody] UpdateMyProfileCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _updateMyProfileHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>Tải lên và cập nhật ảnh đại diện (Avatar) lên Cloudinary (UC-11).</summary>
    [HttpPost("avatar")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UploadAvatar(
        [FromForm] UploadAvatarRequest request,
        CancellationToken cancellationToken)
    {
        if (request?.File is null || request.File.Length == 0)
            return BadRequest(new { Message = "Please select a valid image file to upload." });

        await using var stream = request.File.OpenReadStream();
        var command = new UploadAvatarCommand(stream, request.File.FileName, request.File.ContentType, request.File.Length);

        var result = await _uploadAvatarHandler.HandleAsync(command, cancellationToken);
        return Ok(new
        {
            AvatarUrl = result.Value,
            Message = "Avatar updated successfully."
        });
    }
}
```

### 3. Đăng ký các Handler vào `CampusJob.Application/DependencyInjection.cs`
Mở `src/CampusJob.Application/DependencyInjection.cs`, thêm 3 service mới:

```csharp
        // Common Account Profile (UC-10, UC-11)
        services.AddScoped<GetMyProfileHandler>();
        services.AddScoped<UpdateMyProfileHandler>();
        services.AddScoped<UploadAvatarHandler>();
```

---

## 🧪 CHẶNG 5: Viết Bộ Unit Tests Tự Động (xUnit)

Tạo file kiểm thử tự động: `tests/CampusJob.Application.Tests/AccountProfileTests.cs`:

```csharp
// File: tests/CampusJob.Application.Tests/AccountProfileTests.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Account.Commands.UpdateProfile;
using CampusJob.Application.Features.Account.Commands.UploadAvatar;
using CampusJob.Application.Features.Account.Queries.GetMyProfile;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class AccountProfileTests
{
    [Fact]
    public async Task GetMyProfile_ShouldReturnProfile_WhenUserIsAuthenticated()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        fakeRepo.Users.Add(new User
        {
            Id = "user-100",
            Username = "student01",
            Email = "student01@campusjob.vn",
            FullName = "Nguyen Van A",
            Role = new Role { Name = "JOBSEEKER" }
        });

        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new GetMyProfileHandler(fakeRepo, fakeUser);

        // Act
        var result = await handler.HandleAsync(new GetMyProfileQuery());

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("student01", result.Value.Username);
        Assert.Equal("Nguyen Van A", result.Value.FullName);
        Assert.Equal("JOBSEEKER", result.Value.Role);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdateMyProfile_ShouldThrowValidationException_WhenFullNameIsEmpty(string emptyName)
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UpdateMyProfileHandler(fakeRepo, fakeUow, fakeUser);

        var command = new UpdateMyProfileCommand(emptyName, "0901234567", null, Gender.Male);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateMyProfileCommand.FullName)));
    }

    [Theory]
    [InlineData("123456")]          // Quá ngắn
    [InlineData("0123456789")]        // Đầu số 01 không còn tồn tại
    [InlineData("abcdefghij")]        // Chứa chữ
    public async Task UpdateMyProfile_ShouldThrowValidationException_WhenPhoneNumberIsInvalid(string invalidPhone)
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UpdateMyProfileHandler(fakeRepo, fakeUow, fakeUser);

        var command = new UpdateMyProfileCommand("Nguyen Van A", invalidPhone, null, Gender.Male);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateMyProfileCommand.PhoneNumber)));
    }

    [Fact]
    public async Task UpdateMyProfile_ShouldUpdateSuccessfully_WhenCommandIsValid()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        fakeRepo.Users.Add(new User { Id = "user-100", Username = "user100", FullName = "Old Name" });
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UpdateMyProfileHandler(fakeRepo, fakeUow, fakeUser);

        var command = new UpdateMyProfileCommand("New Full Name", "0901234567", new DateOnly(2002, 5, 20), Gender.Female);

        // Act
        var result = await handler.HandleAsync(command);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("New Full Name", result.Value.FullName);
        Assert.Equal("0901234567", result.Value.PhoneNumber);
        Assert.Equal(Gender.Female, result.Value.Gender);
        Assert.Equal(1, fakeUow.SaveCount);
    }

    [Fact]
    public async Task UploadAvatar_ShouldThrowValidationException_WhenFileIsNotSupportedImage()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeStorage = new FakeFileStorage();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UploadAvatarHandler(fakeRepo, fakeStorage, fakeUow, fakeUser);

        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var command = new UploadAvatarCommand(stream, "document.pdf", "application/pdf", 1024);

        // Act & Assert
        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
    }

    [Fact]
    public async Task UploadAvatar_ShouldThrowValidationException_WhenFileSizeExceeds2MB()
    {
        // Arrange
        var fakeRepo = new FakeUserRepository();
        var fakeStorage = new FakeFileStorage();
        var fakeUow = new FakeUnitOfWork();
        var fakeUser = new FakeCurrentUser("user-100");
        var handler = new UploadAvatarHandler(fakeRepo, fakeStorage, fakeUow, fakeUser);

        using var stream = new MemoryStream();
        var command = new UploadAvatarCommand(stream, "avatar.png", "image/png", 3 * 1024 * 1024); // 3MB

        // Act & Assert
        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
    }

    // =========================================================================
    // TEST DOUBLES (FAKES)
    // =========================================================================

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public string? UserId { get; }
        public string? Email => null;
        public string? Role => null;
        public bool IsAuthenticated => !string.IsNullOrEmpty(UserId);

        public FakeCurrentUser(string? userId) => UserId = userId;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        public List<User> Users { get; } = new();

        public Task<User?> GetByIdWithRoleAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(u => u.Id == userId));

        public Task<User?> GetByEmailWithRoleAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(u => u.Email == email));

        public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.Any(u => u.Email == email));

        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.Any(u => u.Username == username));

        public Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default) =>
            Task.FromResult<Role?>(null);

        public Task AddUserAsync(User user, CancellationToken cancellationToken = default)
        {
            Users.Add(user);
            return Task.CompletedTask;
        }

        public Task AddJobSeekerProfileAsync(JobSeeker jobSeeker, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AddRecruiterProfileAsync(Recruiter recruiter, RecruiterQuota quota, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeFileStorage : IFileStorage
    {
        public Task<string> UploadFileAsync(Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default) =>
            Task.FromResult($"https://res.cloudinary.com/demo/image/upload/{fileName}");

        public Task DeleteFileAsync(string fileUrl, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
```

---

## 🎯 Bảng Tổng Hợp Kiểm Thử Swagger Các API Account Profile

| STT | Phương thức | Đường dẫn API (Endpoint) | Quyền hạn (Policy) | Mô tả nghiệp vụ | Kết quả mong đợi |
| :---: | :---: | :--- | :---: | :--- | :---: |
| 1 | `GET` | `/api/account/profile` | `[Authorize]` (Mọi User) | Xem hồ sơ tài khoản cá nhân hiện tại | `200 OK` (UserProfileDto) |
| 2 | `PUT` | `/api/account/profile` | `[Authorize]` (Mọi User) | Đổi họ tên, ngày sinh, giới tính, SĐT | `200 OK` (UserProfileDto) |
| 3 | `POST` | `/api/account/avatar` | `[Authorize]` (Mọi User) | Tải ảnh đại diện lên Cloudinary | `200 OK` (AvatarUrl) |

---

## ☁️ HƯỚNG DẪN CHI TIẾT LẤY API KEY CLOUDINARY & CẤU HÌNH DỰ ÁN

Tài liệu này hướng dẫn từ A đến Z cách đăng ký tài khoản Cloudinary miễn phí, lấy 3 thông số định danh (`CloudName`, `ApiKey`, `ApiSecret`), cấu hình vào dự án `CampusJob_Backend`, và kiểm thử upload ảnh đại diện trên Swagger UI.

### 🌟 1. Tổng quan về Cloudinary trong CampusJob
Cloudinary là nền tảng quản lý và lưu trữ đa phương tiện (Media Management) trên đám mây. Dự án `CampusJob` sử dụng Cloudinary cho:
- **Ảnh đại diện người dùng (`users.avatar_url`)**: Lưu avatar cho mọi đối tượng sinh viên, nhà tuyển dụng, quản trị viên.
- **Media Portfolio của ứng viên (`JobSeekerPortfolioMedia`)**: Ảnh chứng chỉ, bằng cấp, ảnh dự án mẫu.

Package .NET chính thức đã được tích hợp sẵn: `CloudinaryDotNet` (v1.29.3).

---

### 📝 2. Các Bước Đăng Ký & Lấy API Credentials (Từng Bước)

#### Bước 2.1: Đăng ký tài khoản Cloudinary (Miễn phí 100%)
1. Truy cập trang đăng ký chính thức của Cloudinary:  
   👉 [https://cloudinary.com/users/register_free](https://cloudinary.com/users/register_free)
2. Điền thông tin đăng ký:
   - **Full Name**: Họ và tên của bạn.
   - **Email**: Email cá nhân hoặc email trường học/công ty.
   - **Password**: Mật khẩu bảo mật (tối thiểu 8 ký tự).
   - *Hoặc nhấn chọn **"Sign up with Google"** / **"Sign up with GitHub"** để đăng ký nhanh bằng 1 click.*
3. Kiểm tra hòm thư email để kích hoạt tài khoản (nếu được yêu cầu xác thực email).

#### Bước 2.2: Đăng nhập vào Cloudinary Console
1. Truy cập đường link đăng nhập:  
   👉 [https://console.cloudinary.com](https://console.cloudinary.com)
2. Sau khi đăng nhập, hệ thống sẽ đưa bạn đến giao diện quản trị chính (**Dashboard** hoặc **Programmable Media Home**).

#### Bước 2.3: Lấy 3 thông số API Credentials
Ngay trên trang chính của Console (hoặc nhấn vào icon **Settings ⚙️** ở góc dưới cùng bên trái -> chọn tab **API Keys**):

Tìm đến khu vực có tên **Product Environment Credentials**:

| Tên thông số trên Cloudinary | Khóa cấu hình trong C# / JSON | Ý nghĩa & Ví dụ mẫu |
| :--- | :--- | :--- |
| **Cloud name** | `"CloudName"` | Tên định danh môi trường đám mây của bạn (Ví dụ: `dxyzt123a`) |
| **API Key** | `"ApiKey"` | Khóa công khai của ứng dụng (Ví dụ: `987654321098765`) |
| **API Secret** | `"ApiSecret"` | Khóa bảo mật bí mật (Nhấn icon **👁️ Show** hoặc **📋 Copy** để lấy chuỗi bí mật, ví dụ: `kX_abc98127391823-xyz`) |
| **API Environment variable** | *(Tùy chọn)* | Chuỗi kết nối tổng hợp dạng `cloudinary://<API_KEY>:<API_SECRET>@<CLOUD_NAME>` |

> [!WARNING]
> **Bảo mật tuyệt đối `API Secret`:**  
> `API Secret` đóng vai trò như mật khẩu quản trị media của bạn. Tuyệt đối **KHÔNG commit** `API Secret` thật lên GitHub/GitLab public repository. Hãy sử dụng User Secrets hoặc file môi trường để bảo vệ khóa này.

---

### ⚙️ 3. Cấu Hình Credentials Vào Mã Nguồn `CampusJob_Backend`

Dự án hỗ trợ 3 cách cấu hình tùy theo môi trường làm việc của bạn:

#### Cách 1: Cấu hình trực tiếp vào `appsettings.json` (Dành cho Local Dev nhanh)
Mở file [appsettings.json](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.API/appsettings.json) trong thư mục `src/CampusJob.API/`:

```json
  "Cloudinary": {
    "CloudName": "dxyzt123a",
    "ApiKey": "987654321098765",
    "ApiSecret": "kX_abc98127391823-xyz"
  }
```

> [!TIP]
> Bạn cũng có thể paste cấu hình trên vào file [appsettings.Development.json](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.API/appsettings.Development.json) để khi chạy môi trường `Development`, ứng dụng sẽ tự động nạp cấu hình này mà không ảnh hưởng file gốc.

#### Cách 2: Sử dụng .NET Secret Manager (Khuyên dùng - An toàn nhất)
.NET cung cấp công cụ `dotnet user-secrets` lưu trữ khóa ngoài thư mục mã nguồn git, ngăn ngừa tuyệt đối nguy cơ rò rỉ key lên Git repo:

Mở Terminal tại thư mục `CampusJob_Backend/src/CampusJob.API`:

```bash
cd CampusJob_Backend/src/CampusJob.API

# Thiết lập từng giá trị
dotnet user-secrets set "Cloudinary:CloudName" "dxyzt123a"
dotnet user-secrets set "Cloudinary:ApiKey" "987654321098765"
dotnet user-secrets set "Cloudinary:ApiSecret" "kX_abc98127391823-xyz"

# Kiểm tra danh sách secrets đã lưu
dotnet user-secrets list
```

#### Cách 3: Sử dụng Biến môi trường (Environment Variables - Cho Docker/Deploy Server)
Khi triển khai lên Docker hoặc VPS (Linux/Windows), thiết lập các biến môi trường:
```bash
Cloudinary__CloudName=dxyzt123a
Cloudinary__ApiKey=987654321098765
Cloudinary__ApiSecret=kX_abc98127391823-xyz
```
*(Lưu ý: ASP.NET Core tự động map dấu hai gạch dưới `__` tương ứng với dấu hai chấm `:` trong cấu trúc JSON)*.

---

### 🧪 4. Hướng Dẫn Kiểm Thử Tải Ảnh Lên Swagger UI (Từng Bước)

Sau khi đã điền thông tin Cloudinary, bạn có thể kiểm thử toàn bộ luồng tải ảnh đại diện:

```mermaid
sequenceDiagram
    participant Dev as Lập trình viên / Tester
    participant Swagger as Swagger UI
    participant API as AccountController
    participant Handler as UploadAvatarHandler
    participant Cloudinary as Cloudinary Cloud Storage
    participant DB as MySQL Database

    Dev->>Swagger: 1. Đăng nhập lấy Token Bearer
    Dev->>Swagger: 2. Nhấn nút Authorize & Dán token
    Dev->>Swagger: 3. Vào POST /api/account/avatar -> Chọn ảnh -> Execute
    Swagger->>API: Gửi multipart/form-data kèm JWT
    API->>Handler: Xử lý UploadAvatarCommand (Stream, ContentType, Length)
    Handler->>Handler: Kiểm tra định dạng (JPEG/PNG/WEBP) & Dung lượng (<= 2MB)
    Handler->>Cloudinary: Đẩy ảnh lên thư mục users/{userId}/avatar
    Cloudinary-->>Handler: Trả về link ảnh HTTPS an toàn (SecureUrl)
    Handler->>DB: Lưu SecureUrl vào cột users.avatar_url
    Handler-->>Swagger: Trả về 200 OK + { avatarUrl, message }
    Dev->>Cloudinary: 4. Kiểm tra ảnh hiển thị trên Dashboard Media Library
```

#### Chi tiết các bước trên giao diện Swagger:

1. **Khởi động Backend:**
   ```powershell
   cd CampusJob_Backend/src/CampusJob.API
   dotnet run
   ```
   Truy cập trình duyệt: `http://localhost:5000/swagger` (hoặc cổng HTTPS hiển thị trong console).

2. **Lấy Token xác thực:**
   - Tìm API `POST /api/auth/login`.
   - Bấm **Try it out**, điền tài khoản mẫu (hoặc tài khoản vừa tạo qua `POST /api/auth/register`).
   - Bấm **Execute**.
   - Copy giá trị trường `accessToken` trong JSON phản hồi.

3. **Gắn Token vào Swagger:**
   - Nhấn vào nút xanh **Authorize** (hình chiếc ổ khóa 🔓 ở góc trên bên phải màn hình Swagger).
   - Trong ô `Value`, gõ: `Bearer <paste_chuỗi_access_token_vào_đây>`.
   - Bấm **Authorize**, sau đó bấm **Close**. Biểu tượng ổ khóa sẽ chuyển sang trạng thái đã khóa 🔒.

4. **Thực hiện Tải Lên Ảnh Đại Diện:**
   - Cuộn xuống tag `Account`, chọn `POST /api/account/avatar`.
   - Nhấn nút **Try it out**.
   - Tại ô nhập `file`, bấm **Choose File** (hoặc **Browse...**):
     - Chọn 1 file ảnh hợp lệ: `.png`, `.jpg`, `.jpeg`, hoặc `.webp`.
     - Lưu ý: Dung lượng ảnh phải nhỏ hơn hoặc bằng 2 MB (nếu file > 2MB, hệ thống sẽ trả lỗi `400 Bad Request` chuẩn theo quy tắc nghiệp vụ).
   - Nhấn nút **Execute**.

5. **Kiểm tra Kết quả phản hồi:**
   - Hệ thống trả về mã trạng thái `200 OK`:
     ```json
     {
       "avatarUrl": "https://res.cloudinary.com/dxyzt123a/image/upload/users/usr-01/avatar/a1b2c3d4e5f6g7h8.jpg",
       "message": "Avatar updated successfully."
     }
     ```
   - Click trực tiếp vào link URL trong trường `avatarUrl` trên trình duyệt: Bạn sẽ thấy ảnh vừa tải hiển thị rõ nét qua đường truyền HTTPS CDN của Cloudinary.
   - Gọi lại API `GET /api/account/profile`: Bạn sẽ thấy trường `avatarUrl` đã được cập nhật chính xác với URL mới.
   - Đăng nhập vào [Cloudinary Media Library](https://console.cloudinary.com): Bạn sẽ thấy bức ảnh nằm gọn gàng trong thư mục `users/{userId}/avatar/`.

