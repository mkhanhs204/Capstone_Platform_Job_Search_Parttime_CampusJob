# Báo Cáo Đánh Giá Tính Đồng Nhất Codebase & Quy Chuẩn Refactoring Hệ Thống
## (Codebase Consistency Audit & Refactoring Guidelines)

> **Dự án:** CampusJob Backend (ASP.NET Core 8 Clean Architecture)  
> **Ngày lập:** 2026-10-22  
> **Trạng thái:** Báo cáo kiểm toán kiến trúc & Hướng dẫn chuẩn hóa bắt buộc  

---

## 📑 Mục Lục
1. [Tổng Quan & Bối Cảnh Đánh Giá](#1-tổng-quan--bối-cảnh-đánh-giá)
2. [Chi Tiết 9 Điểm Bất Đồng Nhất Được Phát Hiện](#2-chi-tiết-9-điểm-bất-đồng-nhất-được-phát-hiện)
   - [2.1. Tầng Request Model (API Contracts vs Direct Command)](#21-tầng-request-model-api-contracts-vs-direct-command)
   - [2.2. Cú pháp định nghĩa DTO & Command/Query (record vs class)](#22-cú-pháp-định-nghĩa-dto--commandquery-record-vs-class)
   - [2.3. Cơ chế Quản lý Lỗi & Mức độ phủ của ErrorCode](#23-cơ-chế-quản-lý-lỗi--mức-độ-phủ-của-errorcode)
   - [2.4. Chiến lược Validate Dữ Liệu (4 kiểu khác nhau)](#24-chiến-lược-validate-dữ-liệu-4-kiểu-khác-nhau)
   - [2.5. Cơ chế lấy Identity người dùng (ICurrentUser vs Claims vs Body/Query)](#25-cơ-chế-lấy-identity-người-dùng-icurrentuser-vs-claims-vs-bodyquery)
   - [2.6. Phân quyền & Authorization Attribute trên Controller](#26-phân-quyền--authorization-attribute-trên-controller)
   - [2.7. Cơ chế Lưu CSDL (IUnitOfWork vs Repository tự gọi SaveChanges)](#27-cơ-chế-lưu-csdl-iunitofwork-vs-repository-tự-gọi-savechanges)
   - [2.8. Ngôn ngữ Thông báo Lỗi & Chiến lược Phân trang](#28-ngôn-ngữ-thông-báo-lỗi--chiến-lược-phân-trang)
   - [2.9. Hiện trạng Triển khai giữa các Module (Đã Code vs Đang rỗng)](#29-hiện-trạng-triển-khai-giữa-các-module-đã-code-vs-đang-rỗng)
3. [Bộ Quy Chuẩn Đồng Nhất Toàn Dự Án (Unified Coding Standards)](#3-bộ-quy-chuẩn-đồng-nhất-toàn-dự-án-unified-coding-standards)
4. [Ví Dụ Đối Chiếu Trước và Sau Khi Chuẩn Hóa (Before vs After)](#4-ví-dụ-đối-chiếu-trước-và-sau-khi-chuẩn-hóa-before-vs-after)
5. [Kế Hoạch & Lộ Trình Refactoring (Action Plan)](#5-kế-hoạch--lộ-trình-refactoring-action-plan)

---

## 1. Tổng Quan & Bối Cảnh Đánh Giá

Hệ thống **CampusJob Backend** được xây dựng trên nền tảng **ASP.NET Core 8**, áp dụng mô hình **Clean Architecture + Modular Monolith + Feature-Based (CQRS/Vertical Slice)**. Hiện tại, toàn bộ giải pháp có **428 bài Unit/Integration/Architecture tests đều Passed** và cơ sở dữ liệu đã chuẩn hóa 41 bảng MySQL.

Tuy nhiên, do mã nguồn được phát triển song song bởi nhiều thành viên qua các giai đoạn khác nhau mà chưa có một tài liệu quy chuẩn kỹ thuật (Coding Conventions) thống nhất từ đầu, codebase đang xuất hiện **sự phân mảnh phong cách code nghiêm trọng** giữa các module. 

Tài liệu này ghi lại chi tiết các phát hiện, phân tích rủi ro kỹ thuật, và ban hành bộ quy tắc chuẩn hóa nhằm đưa toàn bộ dự án về một thể thống nhất, sạch sẽ, an toàn và dễ bảo trì.

---

## 2. Chi Tiết 9 Điểm Bất Đồng Nhất Được Phát Hiện

### 2.1. Tầng Request Model (API Contracts vs Direct Command)
- **Hiện trạng:**
  - **Phong cách 1 (Tách riêng API Contracts):** Duy nhất module `JobSeekers` có thư mục `src/CampusJob.API/Contracts/JobSeekers/` chứa `UpdateSelfIntroductionRequest`, `UploadPortfolioMediaRequest`, `AddPortfolioLinkRequest`, `ReorderPortfolioMediaRequest`. Controller đón `[FromBody] UpdateSelfIntroductionRequest request` rồi map thủ công 1-1 sang `new UpdateSelfIntroductionCommand(request.SelfIntroduction)`.
  - **Phong cách 2 (Khai báo Request ngay trong file Controller):** `PackagesController.cs` (dòng 11) khai báo `public record PurchasePackageRequest(...)` và `RecruitersController.cs` (dòng 11) khai báo `public record DeductQuotaRequest(...)` trực tiếp trên đầu file controller.
  - **Phong cách 3 (Controller nhận trực tiếp Command từ Application):** Tất cả các module còn lại (`Authentication`, `Community`, `Preferences`, `Schedules`, `Report`, `Users`, `Applications`) nhận thẳng `[FromBody] RegisterCommand command`, `[FromBody] CreateReportCommand command`,... mà không qua Request DTO tầng API.
- **Rủi ro / Hệ quả:** Sinh ra mã chuyển tiếp thừa thãi (Pass-Through Boilerplate). Khi thay đổi một thuộc tính, lập trình viên phải sửa ở 5 nơi thay vì 3 nơi. Tài liệu Swagger Schema bị phân mảnh giữa hậu tố `...Request` và `...Command`.

---

### 2.2. Cú pháp định nghĩa DTO & Command/Query (`record` vs `class`)
- **Hiện trạng:**
  - **Nhóm dùng `public record` (C# 9+ Immutable Positional Record):** 
    - `Applications` (`ApplicationDto`, `ApplicationDetailDto`, `ApplyForShiftCommand`)
    - `Packages` (`PackageDto`, `PackagePurchaseDetailDto`, `PurchasePackageCommand`)
    - `Payments` (`PaymentStatusDto`, `RecruiterQuotaDto`, `ProcessWebhookCommand`)
    - `Preferences` (`JobSeekerPreferencesDto`, `UpdateJobSeekerPreferencesCommand`)
    - `Schedules` (`JobSeekerScheduleDto`, `UpdateWeeklyScheduleCommand`)
    - `Matching` (`MatchingJobDto`, `GetMatchingJobsQuery`)
  - **Nhóm dùng `public class` (Mutable Properties với `{ get; set; }`):**
    - `Users`: Toàn bộ Commands, Queries và DTOs (`CreateUserAccountCommand`, `UpdateUserAccountCommand`, `GetUserAccountsQuery`, `UserAccountDto`, `UserAccountDetailDto`) đều dùng `class` với `{ get; set; }`.
    - `Authentication`: Tất cả Commands (`LoginCommand`, `RegisterCommand`, `ChangePasswordCommand`,...) là `class` mutable, nhưng DTOs trong `AuthDtos.cs` lại là `record`.
    - `Report`: DTOs (`ReportDto`, `ReportsResponseDto`) dùng `public sealed class ... { get; set; }`, nhưng Commands lại dùng `record`.
    - `Community`: `CreatePostCommand` dùng `record`, nhưng `UpdatePostCommand`, `GetCommunityPostsQuery`, `CommunityPostsResponseDto` lại dùng `class`.
- **Rủi ro / Hệ quả:**
  - Lớp `class` với `{ get; set; }` phá vỡ tính toàn vẹn (Immutability), cho phép dữ liệu bị sửa đổi (mutate) tùy tiện khi đang đi qua Middleware, Validator hoặc Handler, gây ra tác dụng phụ (Side Effects) ngầm.
  - Không hỗ trợ so sánh bằng giá trị (Value Equality), khiến việc viết Unit Test cho DTOs và Commands tốn nhiều dòng code assert thủ công từng trường.

---

### 2.3. Cơ chế Quản lý Lỗi & Mức độ phủ của `ErrorCode`
- **Hiện trạng:** Hệ thống có file [`ErrorCode.cs`](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.Application/Common/Exceptions/ErrorCode.cs) và [`ExceptionHandlingMiddleware.cs`](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.API/Middleware/ExceptionHandlingMiddleware.cs), nhưng mức độ triển khai rất cọc cạch:
  - **Đã dùng `ErrorCode` chuẩn:** `Authentication` (1001–1015), `Preferences` & `Schedules` (2001–2005), `Community` (6004–6023), `Report` & `Moderation` (7001–7011). Ném `AppException(ErrorCode.XYZ)`.
  - **Hoàn toàn CHƯA có `ErrorCode`:**
    - `JobSeekers`: Ném `NotFoundException("JobSeeker", userId)` và `UnauthorizedAccessException(...)` với chuỗi text thô.
    - `Users`: Tự ném `ValidationException` hoặc `ForbiddenException`, không có mã lỗi số.
    - `Applications`: Vừa ném `NotFoundException("JobTimeSlot", key)` vừa trả về `Result.Failure("Application not found.")`.
    - `Payments` & `Packages`: Hoàn toàn trả về `Result.Failure("chuỗi text thô")`.
    - `Jobs`, `Shifts`, `Offers`, `Notifications`, `AIScreening`: Chưa có bất kỳ ErrorCode nào.
- **Rủi ro / Hệ quả:** Phân mảnh định dạng JSON phản hồi về cho Frontend thành 4 cấu trúc khác nhau:
  1. Từ `AppException`: `{ "code": 1001, "message": "...", "type": "Unauthenticated", "status": 401 }`
  2. Từ `ValidationException`: `{ "title": "Validation Failed", "status": 400, "errors": { "field": ["..."] } }`
  3. Từ `NotFoundException`: `{ "title": "Not Found", "status": 404, "detail": "Entity '...' was not found" }`
  4. Từ các controller tự check `if (result.IsFailure)`: Trả về `{ "Message": "..." }` làm Frontend không thể bắt lỗi đồng bộ.

---

### 2.4. Chiến lược Validate Dữ Liệu (4 kiểu khác nhau)
1. **Kiểu 1: Class Validator riêng biệt ném `ValidationException(Dictionary<string, string[]>)`**
   - [`ApplyForShiftValidator.cs`](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.Application/Features/Applications/Commands/ApplyForShift/ApplyForShiftValidator.cs)
   - `JobSeekers`: `UpdateSelfIntroductionValidator.cs`, `AddPortfolioLinkValidator.cs`,...
   - `Users`: `CreateUserAccountValidator.cs`, `UpdateUserAccountValidator.cs` (và đặc biệt có cả `GetUserAccountsValidator.cs`, `GetUserAccountDetailValidator.cs` để validate tham số query GET).
2. **Kiểu 2: Static Rules Class ném `AppException(ErrorCode)`**
   - `Community`: Thư mục `Validation/`, class `PostInputRules.cs` ném `AppException(ErrorCode.CommunityContentRequired)`.
   - `Authentication`: `AuthValidationRules.cs` ném mã lỗi 1000s.
3. **Kiểu 3: Static Rules Class ném `ValidationException`**
   - `Preferences`: `JobSeekerPreferenceRules.cs` kiểm tra trọng số, khoảng cách rồi ném `throw new ValidationException(errors)`.
   - `Schedules`: `JobSeekerScheduleRules.cs` tương tự.
4. **Kiểu 4: Validate Inline trong Handler (Không có Validator)**
   - `Payments` & `Packages`: `CancelPaymentHandler.cs`, `DeductPostingQuotaHandler.cs` tự `if (command.PackageId <= 0) return Result.Failure(...)` ngay trong handler.
   - `Applications`: `WithdrawApplicationHandler.cs` tự validate inline.

---

### 2.5. Cơ chế lấy Identity người dùng (`ICurrentUser` vs Claims vs Body/Query)
- **Cách 1: Inject `ICurrentUser` vào Handler (Chuẩn Clean Architecture)**
  - Các module `JobSeekers`, `Preferences`, `Schedules`, `Users`: Handler nhận `ICurrentUser _currentUser` qua constructor và tự lấy `_currentUser.UserId`. Controller không cần can thiệp.
- **Cách 2: Controller tự đọc Claims từ `HttpContext.User` rồi truyền vào tham số Handler**
  - Trong [`CommunityPostsController.cs`](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.API/Controllers/CommunityPostsController.cs#L45-L47): Viết getter `CurrentUserId => User.FindFirstValue(...) ?? throw ...` rồi truyền vào method `_createPostHandler.HandleAsync(create, CurrentUserId, ...)`.
  - Trong [`ReportsController.cs`](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.API/Controllers/ReportsController.cs#L32-L49): Controller đọc cả `CurrentUserId` lẫn `CanManage => User.IsInRole(...)`, sau đó truyền cả hai biến vào tham số của Handler.
- **Cách 3: Nhận `JobSeekerId` / `UserId` từ Client gửi lên (Lỗ hổng bảo mật IDOR nghiêm trọng)**
  - Trong [`ApplicationsController.cs`](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.API/Controllers/ApplicationsController.cs#L32-L43):
    - Khi `Apply`: Lấy `JobSeekerId` từ JSON Body của client!
    - Khi `Withdraw`: Nhận `[FromQuery] string jobSeekerId` từ URL query! Bất kỳ ai cũng có thể giả mạo id người khác để nộp hoặc rút đơn.
  - Trong [`NotificationsController.cs`](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.API/Controllers/NotificationsController.cs#L12): Nhận `[FromQuery] string userId`.

---

### 2.6. Phân quyền & Authorization Attribute trên Controller
- **Dùng Policy chuẩn:** `JobSeekerPreferencesController` và `JobSeekerSchedulesController` dùng `[Authorize(Policy = "JobSeekerOnly")]`.
- **Dùng chuỗi cứng (Hardcoded Role):** `ReportsController.cs` dùng `[Authorize(Roles = "MANAGER")]`, trong khi ở method khác lại dùng `[Authorize(Policy = "ManagerOrAdmin")]`.
- **Không có `[Authorize]` (Quên bảo vệ endpoint):**
  - `ApplicationsController.cs`: Cả class và các action đều là Public, không có attribute xác thực nào.
  - `PaymentsController.cs`, `PackagesController.cs`, `RecruitersController.cs`: Không có `[Authorize]`.

---

### 2.7. Cơ chế Lưu CSDL (`IUnitOfWork` vs Repository tự gọi SaveChanges)
- **Quy chuẩn 1 (Handler điều phối transaction qua `IUnitOfWork`):**
  - Trong `Authentication` (`RegisterHandler.cs`), `Users` (`CreateUserAccountHandler.cs`), `JobSeekers` (`UpdateSelfIntroductionHandler.cs`): Repository chỉ thực hiện thao tác trên DbSet (`Add`, `Update`). Việc commit xuống DB do Handler gọi `await _unitOfWork.SaveChangesAsync(cancellationToken);`.
- **Quy chuẩn 2 (Repository tự ý gọi `SaveChanges` bên trong):**
  - Trong [`JobSeekerRepository.cs`](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/JobSeekerRepository.cs#L199): Các hàm `UpsertPreferencesAsync` và `UpdateWeeklyScheduleAsync` lại tự gọi `await _dbContext.SaveChangesAsync()`. Điều này khiến Handler không thể gộp nhiều thao tác vào 1 Database Transaction duy nhất.

---

### 2.8. Ngôn ngữ Thông báo Lỗi & Chiến lược Phân trang
- **Ngôn ngữ thông báo (Language Inconsistency):**
  - Module `Users`: Toàn bộ message validate được viết bằng **Tiếng Việt có dấu** (`"Tên đăng nhập không được để trống."`, `"Email không đúng định dạng."`).
  - Tất cả các module khác (`Authentication`, `Preferences`, `Schedules`, `JobSeekers`, `Community`, `Report`): 100% bằng **Tiếng Anh**.
- **Cấu trúc phân trang (Pagination Inconsistency):**
  - `Users`: Dùng class chuẩn [`PaginatedResult<T>`](file:///f:/ProjectCampusJob/CampusJob_Backend/src/CampusJob.Application/Common/Models/PaginatedResult.cs) (`Items`, `PageNumber`, `PageSize`, `TotalCount`, `TotalPages`).
  - `Community` & `Report`: Dùng phân trang dạng Cursor (`Items`, `HasMore`, `NextAfterId`, `Limit`).
  - `Applications`, `Packages`, `Payments`: Không hề có phân trang, trả về danh sách phẳng.

---

### 2.9. Hiện trạng Triển khai giữa các Module (Đã Code vs Đang rỗng)
- **11 Modules đã có code triển khai:** `Applications`, `Authentication`, `Community`, `JobSeekers`, `Matching`, `Packages`, `Payments`, `Preferences`, `Report`, `Schedules`, `Users`.
- **8 Modules còn đang là thư mục rỗng (0 file):** `Jobs`, `Shifts`, `Offers`, `Moderation`, `Notifications`, `AIScreening`, `Recruiters`, `Identity`.
- **5 Controller đang chỉ là Mock / Placeholder:** `JobsController.cs`, `ShiftsController.cs`, `OffersController.cs`, `ModerationController.cs`, `NotificationsController.cs` (đều đang trả về dữ liệu mẫu rỗng `new { Items = Array.Empty<object>() }`).

---

## 3. Bộ Quy Chuẩn Đồng Nhất Toàn Dự Án (Unified Coding Standards)

Nhằm chấm dứt tình trạng phân mảnh, toàn bộ thành viên dự án bắt buộc tuân theo **7 Quy chuẩn kỹ thuật thống nhất** sau đây:

### 🎯 Quy Chuẩn 1: Controller Nhận Trực Tiếp Command (Bỏ Tầng API Contracts)
- **Quy tắc:** Controller nhận trực tiếp `[FromBody] SomeCommand command` từ tầng Application.
- **Xóa bỏ:** Thư mục `src/CampusJob.API/Contracts/` và các class Request trùng lặp.
- **Ngoại lệ:** Chỉ tạo Request DTO khi nhận dữ liệu HTTP multipart đặc thù (chứa `IFormFile`).

### 🎯 Quy Chuẩn 2: Dùng `public record` Bất Biến Cho 100% DTOs & Commands/Queries
- **Quy tắc:** Mọi DTO, Command, Query bắt buộc khai báo bằng cú pháp `public record ...(...)`.
- **Cấm:** Không dùng `public class` có `{ get; set; }` để định nghĩa Command và DTO.
- **Lợi ích:** Đảm bảo tính bất biến (Immutability), hỗ trợ so sánh giá trị (Value Equality) khi viết Unit Test, tự sinh `ToString()` đẹp phục vụ Structured Logging, tiết kiệm 70% dòng code boilerplate.

### 🎯 Quy Chuẩn 3: 100% Lỗi Nghiệp Vụ Phải Có Mã Trong `ErrorCode.cs`
- **Quy tắc:** Bổ sung dải mã lỗi chuẩn cho tất cả các module còn thiếu:
  - `1000 – 1999`: Authentication & Security
  - `2000 – 2999`: JobSeeker Profile, Preferences & Schedules
  - `3000 – 3999`: Applications & Shifts Commitment
  - `4000 – 4999`: Jobs Discovery & Management
  - `5000 – 5999`: Payments, Packages & Posting Quota
  - `6000 – 6999`: Community Posts & Comments
  - `7000 – 7999`: Reports & Content Moderation
  - `8000 – 8999`: Locations, Geocoding & External Services
- **Xử lý lỗi:** Ném `AppException(ErrorCode.XYZ)` để Middleware tự động chuyển thành JSON lỗi chuẩn RFC 7807. Controller không dùng `if (result.IsFailure) return BadRequest(...)`.

### 🎯 Quy Chuẩn 4: Tiêu Chuẩn Hóa Lấy Identity Người Dùng Qua `ICurrentUser`
- **Quy tắc:** Tuyệt đối **KHÔNG** nhận `userId`, `jobSeekerId` từ body hoặc query string của client.
- **Triển khai:** Handler inject `ICurrentUser _currentUser` qua constructor. Controller chỉ làm nhiệm vụ tiếp nhận HTTP request và chuyển xuống Handler.

### 🎯 Quy Chuẩn 5: Quản Lý Giao Dịch CSDL Qua `IUnitOfWork`
- **Quy tắc:** Repository tuyệt đối **KHÔNG** tự ý gọi `_dbContext.SaveChangesAsync()`.
- **Triển khai:** Repository chỉ chuẩn bị dữ liệu (`Add`, `Update`, `Remove`). Việc commit giao dịch xuống DB là trách nhiệm của Handler thông qua `await _unitOfWork.SaveChangesAsync(cancellationToken);`.

### 🎯 Quy Chuẩn 6: Đồng Nhất Ngôn Ngữ Thông Báo Lỗi Sang Tiếng Anh
- **Quy tắc:** 100% thông báo lỗi hệ thống, mã lỗi `ErrorCode` và chuỗi validate phải dùng **Tiếng Anh chuẩn**. (Việc hiển thị tiếng Việt sẽ do tầng Frontend i18n đảm nhiệm dựa trên mã lỗi `ErrorCode.Code`).

### 🎯 Quy Chuẩn 7: Đồng Nhất Phân Trang Dùng `PaginatedResult<T>`
- **Quy tắc:** Mọi API danh sách có phân trang dạng số trang (Page-based) bắt buộc sử dụng lớp dùng chung `CampusJob.Application.Common.Models.PaginatedResult<T>`.

---

## 4. Ví Dụ Đối Chiếu Trước và Sau Khi Chuẩn Hóa (Before vs After)

### 4.1. Định nghĩa Command & DTO

```csharp
// ❌ CÁCH CŨ: Dùng class mutable (Dài dòng, dễ bị sửa đổi dữ liệu ngầm)
// File: src/CampusJob.Application/Features/Users/Commands/CreateUserAccount/CreateUserAccountCommand.cs
public class CreateUserAccountCommand
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
}

// ✅ CÁCH MỚI: Dùng record bất biến (Ngắn gọn 1 dòng, an toàn tuyệt đối)
public record CreateUserAccountCommand(
    string Username,
    string Email,
    string Password,
    string FullName,
    string RoleName,
    string? PhoneNumber = null
);
```

---

### 4.2. Xử lý tại Controller

```csharp
// ❌ CÁCH CŨ: Controller phải qua tầng Request DTO trung gian và map thủ công
// File: src/CampusJob.API/Controllers/JobSeekersController.cs
[HttpPut("me/profile/self-introduction")]
public async Task<ActionResult<SelfIntroductionDto>> UpdateMySelfIntroduction(
    [FromBody] UpdateSelfIntroductionRequest request, // Phải qua Request DTO tầng API
    CancellationToken cancellationToken)
{
    var command = new UpdateSelfIntroductionCommand(request.SelfIntroduction); // Map thừa
    var result = await _updateSelfIntroductionHandler.HandleAsync(command, cancellationToken);
    return Ok(result.Value);
}

// ✅ CÁCH MỚI: Controller nhận trực tiếp Command, cực kỳ trong sáng và tinh gọn
[HttpPut("me/profile/self-introduction")]
public async Task<ActionResult<SelfIntroductionDto>> UpdateMySelfIntroduction(
    [FromBody] UpdateSelfIntroductionCommand command, // Nhận trực tiếp Command
    CancellationToken cancellationToken)
{
    var result = await _updateSelfIntroductionHandler.HandleAsync(command, cancellationToken);
    return Ok(result.Value);
}
```

---

### 4.3. Lấy Identity người dùng tại Handler

```csharp
// ❌ CÁCH CŨ: Nhận JobSeekerId từ Client gửi lên (Lỗ hổng bảo mật IDOR)
// File: src/CampusJob.Application/Features/Applications/Commands/ApplyForShift/ApplyForShiftCommand.cs
public record ApplyForShiftCommand(
    string JobSeekerId, // Nguy hiểm: Client có thể truyền ID của người khác!
    long JobTimeSlotId,
    string? CoverNote
);

// ✅ CÁCH MỚI: Command chỉ chứa dữ liệu nghiệp vụ, User Identity lấy từ Token
public record ApplyForShiftCommand(
    long JobTimeSlotId,
    string? CoverNote
);

// Trong ApplyForShiftHandler.cs:
public async Task<Result<long>> HandleAsync(ApplyForShiftCommand command, CancellationToken ct)
{
    var jobSeekerId = _currentUser.UserId;
    if (string.IsNullOrEmpty(jobSeekerId))
        throw new AppException(ErrorCode.AuthenticationRequired);
    // ...
}
```

---

## 5. Kế Hoạch & Lộ Trình Refactoring (Action Plan)

Để không làm gián đoạn tiến độ chung của dự án, công tác refactoring được chia thành **4 giai đoạn cuốn chiếu**:

```mermaid
flowchart TD
    P1["Giai đoạn 1: Vá lỗ hổng bảo mật Identity (Khẩn cấp)\n- Xóa JobSeekerId trong ApplyForShift & WithdrawApplication\n- Chuyển sang lấy UserId từ ICurrentUser"] --> P2
    P2["Giai đoạn 2: Chuẩn hóa ErrorCode & Ngôn ngữ\n- Bổ sung dải mã lỗi 3000s, 4000s, 5000s vào ErrorCode.cs\n- Chuyển toàn bộ message tiếng Việt trong module Users sang tiếng Anh"] --> P3
    P3["Giai đoạn 3: Chuẩn hóa Record cho DTOs & Commands\n- Refactor class trong Users, Auth, Report, Community sang record\n- Đơn giản hóa các bài Unit Test nhờ Value Equality"] --> P4
    P4["Giai đoạn 4: Dọn dẹp Kiến trúc API & UnitOfWork\n- Xóa thư mục API/Contracts/JobSeekers và code mapping thừa\n- Đưa SaveChangesAsync từ Repository về Handler"]
```

| Giai đoạn | Nội dung công việc cụ thể | Mức độ ưu tiên | Rủi ro hồi quy |
| :--- | :--- | :--- | :--- |
| **Giai đoạn 1** | Vá lỗi bảo mật: Xóa `jobSeekerId` khỏi parameter của `ApplicationsController`, lấy qua `ICurrentUser`. Bổ sung `[Authorize]` cho các controller đang thiếu. | **Cao nhất (Khẩn cấp)** | Rất thấp (chỉ sửa controller và command input). |
| **Giai đoạn 2** | Thêm các mã lỗi còn thiếu vào `ErrorCode.cs` cho `Applications`, `Payments`, `Packages`, `JobSeekers`. Dịch thông báo lỗi tiếng Việt ở module `Users` sang tiếng Anh. | **Cao** | Không (các bài test cũ vẫn kiểm tra exception message). |
| **Giai đoạn 3** | Chuyển đổi toàn bộ `class` Command/DTO trong `Users`, `Authentication`, `Report`, `Community` sang cú pháp `public record`. | **Trung bình** | Thấp (chỉ thay đổi cú pháp khai báo, properties giữ nguyên). |
| **Giai đoạn 4** | Xóa bỏ thư mục `API/Contracts/JobSeekers`, controller đón thẳng Command. Chuyển lệnh `SaveChangesAsync` từ `JobSeekerRepository` về Handler qua `IUnitOfWork`. | **Trung bình** | Thấp. |

---
*Tài liệu này được lưu trữ tại `docs/architecture/Codebase_Consistency_Audit_And_Refactoring_Guidelines.md` làm kim chỉ nam phát triển cho toàn bộ các module tiếp theo của CampusJob.*
