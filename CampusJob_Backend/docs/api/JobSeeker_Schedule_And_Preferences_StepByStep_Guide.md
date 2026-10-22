# Hướng Dẫn Code Tuần Tự Từng API: Luồng Availability Schedule & Tiêu Chí Tìm Việc (Theo Luồng Logic Vertical Slice)

> 🎯 **Mục tiêu của tài liệu này:**
> Thay vì bắt bạn phải viết một lúc hàng chục file ở từng tầng rồi cuối cùng mới chạy thử được (rất dễ bị ngợp và không hiểu tại sao hàm này lại sinh ra), tài liệu này hướng dẫn bạn **code cuốn chiếu từng API một (Vertical Slice)** giống hệt như tài liệu Authentication.
>
> **Nguyên tắc học & làm:**
> Mỗi **Chặng** tương ứng với **1 tính năng/API**. Trong mỗi chặng, chúng ta sẽ:
> 1. **Hiểu kịch bản nghiệp vụ & luồng dữ liệu** của riêng API đó.
> 2. **Chỉ viết đúng những hàm cần thiết** cho API đó (từ `Interface` -> `Infrastructure` -> `Handler` -> `Controller`).
> 3. **Bật Swagger chạy thử ngay lập tức** để thấy kết quả trước mắt rồi mới sang API tiếp theo!

---

## 🗺️ Lộ Trình 6 Chặng Thực Hành

```mermaid
flowchart TD
    S0["Chặng 0: Chuẩn bị DB (12 Nhóm ngành Categories & 17 Khung giờ TimeSlots) (5 phút)"] --> S1
    S1["Chặng 1: API Xem & Lưu Tiêu chí Tìm việc (GET & PUT /api/job-seekers/me/preferences)\nHiểu cách kiểm tra Trọng số (W > 0), Khoảng cách (> 0) & Upsert Ngành nghề ưu tiên"] --> S2
    S2["Chặng 2: API Xem Trọn Bộ Lịch Rảnh/Bận (GET /api/job-seekers/me/schedule)\nHiểu cách tải Lưới 60 phút + Lịch bận 7 ngày trong tuần + Ngày bận đột xuất"] --> S3
    S3["Chặng 3: API Cập nhật Lưới Lịch Bận Hàng Tuần (PUT /api/job-seekers/me/schedule/weekly)\nHiểu cách đồng bộ các ô bận 60 phút từ Thứ Hai đến Chủ Nhật"] --> S4
    S4["Chặng 4: API Thêm & Xóa Lịch Bận Đột Xuất (POST & DELETE .../specific-busy-dates)\nHiểu cách xử lý giờ bận lẻ từng phút, chặn ngày quá khứ & chặn ca qua đêm"] --> S5
    S5["Chặng 5: Viết Bộ Unit Test Tự Động (xUnit)\nKiểm chứng toàn bộ quy tắc nghiệp vụ SRS & SDD mà không cần bật DB"]
```

---

## 🛠️ CHẶNG 0: Chuẩn Bị Dữ Liệu Mẫu Trước Khi Code (5 Phút)

Trước khi bắt tay vào API đầu tiên, bạn chạy câu lệnh SQL dưới đây để nạp sẵn **12 nhóm ngành việc làm bán thời gian** vào bảng `categories` và **các khung giờ 60 phút** vào bảng `time_slots`.

### 0.1. Nạp 12 nhóm ngành (`categories`) và khung giờ chuẩn (`time_slots`) vào MySQL
Mở công cụ quản lý MySQL của bạn (MySQL Workbench / DBeaver / DataGrip) và chạy đoạn SQL này vào database `campusjob`:

```sql
USE campusjob;

-- 1. Nạp danh mục 12 nhóm ngành công việc bán thời gian phổ biến (Bảng categories)
INSERT INTO categories (id, name, description) VALUES
(1,  'Bán lẻ và dịch vụ',        'Nhân viên cửa hàng tiện lợi, siêu thị, shop thời trang, thu ngân, tư vấn bán hàng'),
(2,  'Ăn uống – khách sạn',      'Phục vụ bàn, pha chế, phụ bếp, lễ tân, buồng phòng, tổ chức tiệc'),
(3,  'Giao hàng và vận chuyển',  'Shipper, giao đồ ăn, giao hàng theo ca, tài xế công nghệ'),
(4,  'Giáo dục',                 'Gia sư, trợ giảng, giáo viên ngoại ngữ, dạy kỹ năng hoặc dạy trực tuyến'),
(5,  'Chăm sóc khách hàng',      'Trực tổng đài, tư vấn online, trả lời tin nhắn, hỗ trợ khách hàng từ xa'),
(6,  'Marketing và truyền thông','Viết nội dung, quản trị fanpage, SEO, chạy quảng cáo, tiếp thị liên kết, quay dựng video'),
(7,  'Thiết kế và công nghệ',    'Thiết kế đồ họa, chỉnh sửa ảnh/video, lập trình freelancer, kiểm thử website, nhập dữ liệu'),
(8,  'Ngôn ngữ',                 'Biên dịch, phiên dịch, phụ đề phim, viết và hiệu đính nội dung'),
(9,  'Sự kiện và giải trí',      'PG/PB, nhân viên sự kiện, hoạt náo viên, chụp ảnh, quay phim, MC'),
(10, 'Du lịch',                  'Hướng dẫn viên cộng tác, điều hành tour, lễ tân, hỗ trợ khách du lịch'),
(11, 'Tư vấn và kinh doanh',     'Môi giới bất động sản, tư vấn bảo hiểm, bán hàng online, môi giới dịch vụ'),
(12, 'Việc làm tại nhà',         'Nhập liệu, khảo sát trực tuyến, bán hàng livestream, chăm sóc thú cưng, làm đồ thủ công')
ON DUPLICATE KEY UPDATE
    name = VALUES(name),
    description = VALUES(description);

-- 2. Nạp các khung giờ chuẩn 60 phút trong ngày (Bảng time_slots phục vụ lưới lịch tuần)
INSERT IGNORE INTO time_slots (start_time, end_time) VALUES
('06:00:00', '07:00:00'),
('07:00:00', '08:00:00'),
('08:00:00', '09:00:00'),
('09:00:00', '10:00:00'),
('10:00:00', '11:00:00'),
('11:00:00', '12:00:00'),
('12:00:00', '13:00:00'),
('13:00:00', '14:00:00'),
('14:00:00', '15:00:00'),
('15:00:00', '16:00:00'),
('16:00:00', '17:00:00'),
('17:00:00', '18:00:00'),
('18:00:00', '19:00:00'),
('19:00:00', '20:00:00'),
('20:00:00', '21:00:00'),
('21:00:00', '22:00:00'),
('22:00:00', '23:00:00');
```
*(Tại sao dùng `ON DUPLICATE KEY UPDATE` cho `categories`? Để nếu trước đó DB của bạn đã lỡ có vài dòng category cũ thì MySQL sẽ tự động cập nhật lại đúng 12 nhóm ngành chuẩn mới này mà không báo lỗi trùng khóa chính!)*

---

## 🚀 CHẶNG 1: Làm API Xem & Cấu Hình Tiêu Chí Tìm Việc (`GET` & `PUT /api/job-seekers/me/preferences`)

### 🧠 1. Hiểu luồng logic của API Cấu hình tiêu chí (UC-31, SRS III.6.1 & SDD IV.1.4)

Khi một sinh viên (Job Seeker) mở phần **Cấu hình tiêu chí tìm việc (Job Search Preferences)** và bấm **Lưu (Save)**, hệ thống làm việc với 3 bảng trong MySQL:
- Bảng `categories`: Chứa 12 nhóm ngành chuẩn.
- Bảng `jobseeker_preferences`: Lưu **1 dòng duy nhất** cho mỗi sinh viên gồm:
  - `expected_salary_min`: Lương tối thiểu kỳ vọng (VND/giờ, có thể để trống `null`).
  - `max_distance_km`: Khoảng cách di chuyển tối đa (km, mặc định `10.00` km).
  - `weight_distance`, `weight_salary`, `weight_category`: 3 trọng số ưu tiên (mặc định mỗi trọng số là `1.00`).
- Bảng `jobseeker_preferred_categories`: Bảng trung gian lưu các `category_id` mà sinh viên yêu thích.

```mermaid
sequenceDiagram
    participant Client
    participant Controller as JobSeekerPreferencesController
    participant Handler as UpdateJobSeekerPreferencesHandler
    participant Rules as JobSeekerPreferenceRules
    participant Repo as JobSeekerRepository (MySQL)

    Client->>Controller: PUT /api/job-seekers/me/preferences (MaxDistanceKm, ExpectedSalaryMin, Weights, CategoryIds)
    Controller->>Handler: Gọi HandleAsync(command)
    Handler->>Handler: 1. Lấy userId từ ICurrentUser (Token đang đăng nhập)
    Handler->>Rules: 2. Validate: MaxDistanceKm > 0, từng Weight >= 0, tổng 3 Weight > 0, không trùng CategoryId
    Handler->>Repo: 3. Kiểm tra hồ sơ JobSeeker có tồn tại không?
    Handler->>Repo: 4. Kiểm tra các CategoryId gửi lên có nằm trong 12 nhóm ngành của bảng categories không?
    Handler->>Repo: 5. Upsert dòng jobseeker_preferences & cập nhật lại bảng jobseeker_preferred_categories
    Handler->>Repo: 6. SaveChangesAsync() xuống MySQL
    Handler-->>Controller: Trả về JobSeekerPreferencesDto mới nhất
    Controller-->>Client: 200 OK
```

*(Lưu ý quan trọng từ SDD IV.1.4: Khi tính điểm gợi ý việc làm `MatchScore = 100 * (wd*D + ws*S + wc*C) / (wd + ws + wc)`, mẫu số là tổng 3 trọng số `W = wd + ws + wc`. Do đó nếu sinh viên nhập cả 3 trọng số bằng `0`, phép chia cho `0` sẽ xảy ra! Vì vậy ở Bước 2, ta bắt buộc phải chặn `wd + ws + wc <= 0`).*

---

### 💻 2. Các bước code cho Chặng 1

#### Bước 1.1: Thêm các mã lỗi của Chặng 1 vào `ErrorCode.cs`
Mở `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs`, thêm 2 mã lỗi sau vào cuối class `ErrorCode`:

```csharp
    // --- Thêm vào cho Chặng 1 (JobSeeker Preferences) ---
    public static readonly ErrorCode JobSeekerNotFound =
        new(2001, "Job Seeker profile was not found.", ErrorType.NotFound);

    public static readonly ErrorCode PreferenceInvalidCategoryIds =
        new(2002, "One or more selected categories do not exist.", ErrorType.Validation);
```

#### Bước 1.2: Tạo DTO trả về dữ liệu Tiêu chí (`JobSeekerPreferencesDto.cs`)
Tạo file `src/CampusJob.Application/Features/Preferences/DTOs/JobSeekerPreferencesDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Preferences/DTOs/JobSeekerPreferencesDto.cs
namespace CampusJob.Application.Features.Preferences.DTOs;

public record CategoryOptionDto(
    int CategoryId,
    string Name,
    string? Description
);

public record PreferredCategoryItemDto(
    int CategoryId,
    string CategoryName
);

public record JobSeekerPreferencesDto(
    string JobSeekerId,
    decimal? ExpectedSalaryMin,
    decimal MaxDistanceKm,
    decimal WeightDistance,
    decimal WeightSalary,
    decimal WeightCategory,
    IReadOnlyList<PreferredCategoryItemDto> PreferredCategories,
    IReadOnlyList<CategoryOptionDto> AvailableCategories
);
```
*(Tại sao ta trả về cả `PreferredCategories` lẫn `AvailableCategories`? Vì khi Frontend mở màn hình Cấu hình tiêu chí, nó cần hiển thị toàn bộ 12 nhóm ngành từ `AvailableCategories` để vẽ 12 ô Checkbox, đồng thời đánh dấu tích sẵn những ngành nằm trong `PreferredCategories`!)*

#### Bước 1.3: Tạo (hoặc bổ sung) `IJobSeekerRepository` và `JobSeekerRepository` cho Chặng 1
1. Mở (hoặc tạo mới nếu chưa merge nhánh `develop`) file `src/CampusJob.Application/Abstractions/Persistence/IJobSeekerRepository.cs`:

```csharp
// File: src/CampusJob.Application/Abstractions/Persistence/IJobSeekerRepository.cs
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobSeekerRepository
{
    // --- Các hàm cần cho Chặng 1 (Preferences - UC-31) ---
    Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default);

    Task<JobSeekerPreference?> GetPreferencesAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Category>> GetAllCategoriesAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(
        IReadOnlyCollection<int> categoryIds,
        CancellationToken cancellationToken = default);

    Task UpsertPreferencesAsync(
        JobSeekerPreference preference,
        IReadOnlyCollection<int> preferredCategoryIds,
        CancellationToken cancellationToken = default);
}
```
*(Lưu ý: Nếu trên máy bạn đã có sẵn 2 hàm `GetProfileWorkspaceAsync` và `GetForUpdateAsync` trong `IJobSeekerRepository.cs`, bạn cứ giữ nguyên 2 hàm đó và dán thêm các hàm trên vào bên dưới).*

2. Mở (hoặc tạo mới) file `src/CampusJob.Infrastructure/Persistence/Repositories/JobSeekerRepository.cs`:

```csharp
// File: src/CampusJob.Infrastructure/Persistence/Repositories/JobSeekerRepository.cs
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobSeekerRepository : IJobSeekerRepository
{
    private readonly CampusJobDbContext _dbContext;

    public JobSeekerRepository(CampusJobDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekers
            .AsNoTracking()
            .AnyAsync(js => js.Id == jobSeekerId, cancellationToken);
    }

    public async Task<JobSeekerPreference?> GetPreferencesAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.JobSeekerId == jobSeekerId, cancellationToken);
    }

    public async Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerPreferredCategories
            .AsNoTracking()
            .Include(pc => pc.Category)
            .Where(pc => pc.JobSeekerId == jobSeekerId)
            .OrderBy(pc => pc.CategoryId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> GetAllCategoriesAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(
        IReadOnlyCollection<int> categoryIds,
        CancellationToken cancellationToken = default)
    {
        if (categoryIds.Count == 0)
            return Array.Empty<Category>();

        return await _dbContext.Categories
            .AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id))
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task UpsertPreferencesAsync(
        JobSeekerPreference preference,
        IReadOnlyCollection<int> preferredCategoryIds,
        CancellationToken cancellationToken = default)
    {
        var existingPref = await _dbContext.JobSeekerPreferences
            .FirstOrDefaultAsync(p => p.JobSeekerId == preference.JobSeekerId, cancellationToken);

        if (existingPref == null)
        {
            await _dbContext.JobSeekerPreferences.AddAsync(preference, cancellationToken);
        }
        else
        {
            existingPref.ExpectedSalaryMin = preference.ExpectedSalaryMin;
            existingPref.MaxDistanceKm = preference.MaxDistanceKm;
            existingPref.WeightDistance = preference.WeightDistance;
            existingPref.WeightSalary = preference.WeightSalary;
            existingPref.WeightCategory = preference.WeightCategory;
        }

        // Xóa danh sách ngành nghề ưu tiên cũ và thay bằng danh sách mới
        var existingCategories = await _dbContext.JobSeekerPreferredCategories
            .Where(pc => pc.JobSeekerId == preference.JobSeekerId)
            .ToListAsync(cancellationToken);

        if (existingCategories.Count > 0)
        {
            _dbContext.JobSeekerPreferredCategories.RemoveRange(existingCategories);
        }

        foreach (var categoryId in preferredCategoryIds.Distinct())
        {
            await _dbContext.JobSeekerPreferredCategories.AddAsync(new JobSeekerPreferredCategory
            {
                JobSeekerId = preference.JobSeekerId,
                CategoryId = categoryId
            }, cancellationToken);
        }
    }
}
```

#### Bước 1.4: Tạo Command, Query và Bộ quy tắc Validate cho Chặng 1
1. Tạo file `src/CampusJob.Application/Features/Preferences/Queries/GetMyPreferences/GetMyPreferencesQuery.cs`:
```csharp
// File: src/CampusJob.Application/Features/Preferences/Queries/GetMyPreferences/GetMyPreferencesQuery.cs
namespace CampusJob.Application.Features.Preferences.Queries.GetMyPreferences;

public record GetMyPreferencesQuery;
```

2. Tạo file `src/CampusJob.Application/Features/Preferences/Commands/UpdatePreferences/UpdateJobSeekerPreferencesCommand.cs`:
```csharp
// File: src/CampusJob.Application/Features/Preferences/Commands/UpdatePreferences/UpdateJobSeekerPreferencesCommand.cs
namespace CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;

public record UpdateJobSeekerPreferencesCommand
{
    public decimal? ExpectedSalaryMin { get; init; }
    public decimal MaxDistanceKm { get; init; } = 10.00m;
    public decimal WeightDistance { get; init; } = 1.00m;
    public decimal WeightSalary { get; init; } = 1.00m;
    public decimal WeightCategory { get; init; } = 1.00m;
    public IReadOnlyList<int> PreferredCategoryIds { get; init; } = Array.Empty<int>();
}
```

3. Tạo file `src/CampusJob.Application/Features/Preferences/JobSeekerPreferenceRules.cs` (chứa các quy tắc validate của Tiêu chí tìm việc):
```csharp
// File: src/CampusJob.Application/Features/Preferences/JobSeekerPreferenceRules.cs
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;

namespace CampusJob.Application.Features.Preferences;

public static class JobSeekerPreferenceRules
{
    public const decimal MaxAllowedDistanceKm = 500.00m;
    public const decimal MaxAllowedWeight = 99.99m;
    public const decimal MaxAllowedSalaryPerHour = 100_000_000.00m;
    public const int MaxNoteLength = 255;

    public static void ValidateUpdatePreferences(UpdateJobSeekerPreferencesCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        // 1. Kiểm tra MaxDistanceKm (SDD IV.1.2: max_distance_km > 0, DECIMAL(6,2))
        if (command.MaxDistanceKm <= 0 || command.MaxDistanceKm > MaxAllowedDistanceKm)
        {
            errors[nameof(command.MaxDistanceKm)] =
                [$"Maximum distance must be greater than 0 and at most {MaxAllowedDistanceKm} km."];
        }

        // 2. Kiểm tra ExpectedSalaryMin (SDD IV.1.1: VND/giờ, nếu có nhập phải > 0)
        if (command.ExpectedSalaryMin.HasValue &&
            (command.ExpectedSalaryMin.Value <= 0 || command.ExpectedSalaryMin.Value > MaxAllowedSalaryPerHour))
        {
            errors[nameof(command.ExpectedSalaryMin)] =
                ["Expected minimum salary must be greater than 0 VND/hour."];
        }

        // 3. Kiểm tra từng trọng số không âm (SDD IV.1.4: weights >= 0, DECIMAL(4,2))
        if (command.WeightDistance < 0 || command.WeightDistance > MaxAllowedWeight)
        {
            errors[nameof(command.WeightDistance)] =
                [$"Distance weight must be between 0 and {MaxAllowedWeight}."];
        }

        if (command.WeightSalary < 0 || command.WeightSalary > MaxAllowedWeight)
        {
            errors[nameof(command.WeightSalary)] =
                [$"Salary weight must be between 0 and {MaxAllowedWeight}."];
        }

        if (command.WeightCategory < 0 || command.WeightCategory > MaxAllowedWeight)
        {
            errors[nameof(command.WeightCategory)] =
                [$"Category weight must be between 0 and {MaxAllowedWeight}."];
        }

        // 4. Tổng trọng số W = wd + ws + wc phải lớn hơn 0 (SDD IV.1.4)
        var totalWeight = command.WeightDistance + command.WeightSalary + command.WeightCategory;
        if (totalWeight <= 0)
        {
            errors["Weights"] =
                ["The sum of distance, salary, and category weights must be strictly greater than 0."];
        }

        // 5. Danh sách PreferredCategoryIds không được chứa số <= 0 hoặc trùng nhau (SRS 3.3)
        if (command.PreferredCategoryIds != null && command.PreferredCategoryIds.Count > 0)
        {
            if (command.PreferredCategoryIds.Any(id => id <= 0))
            {
                errors[nameof(command.PreferredCategoryIds)] =
                    ["Category IDs must be positive integers."];
            }
            else if (command.PreferredCategoryIds.Distinct().Count() != command.PreferredCategoryIds.Count)
            {
                errors[nameof(command.PreferredCategoryIds)] =
                    ["Duplicate category IDs are not allowed."];
            }
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
```

#### Bước 1.5: Tạo 2 Handler `GetMyPreferencesHandler` và `UpdateJobSeekerPreferencesHandler`
1. Tạo file `src/CampusJob.Application/Features/Preferences/Queries/GetMyPreferences/GetMyPreferencesHandler.cs`:
```csharp
// File: src/CampusJob.Application/Features/Preferences/Queries/GetMyPreferences/GetMyPreferencesHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Preferences.DTOs;

namespace CampusJob.Application.Features.Preferences.Queries.GetMyPreferences;

public class GetMyPreferencesHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;

    public GetMyPreferencesHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
    }

    public async Task<Result<JobSeekerPreferencesDto>> HandleAsync(
        GetMyPreferencesQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var preference = await _jobSeekerRepository.GetPreferencesAsync(userId, cancellationToken);
        var preferredCategories = await _jobSeekerRepository.GetPreferredCategoriesWithDetailAsync(userId, cancellationToken);
        var allCategories = await _jobSeekerRepository.GetAllCategoriesAsync(cancellationToken);

        var preferredDtos = preferredCategories
            .Select(pc => new PreferredCategoryItemDto(pc.CategoryId, pc.Category.Name))
            .ToList();

        var availableDtos = allCategories
            .Select(c => new CategoryOptionDto(c.Id, c.Name, c.Description))
            .ToList();

        // Nếu sinh viên chưa từng lưu cấu hình, trả về giá trị mặc định chuẩn theo SDD 3.10
        var dto = new JobSeekerPreferencesDto(
            JobSeekerId: userId,
            ExpectedSalaryMin: preference?.ExpectedSalaryMin,
            MaxDistanceKm: preference?.MaxDistanceKm ?? 10.00m,
            WeightDistance: preference?.WeightDistance ?? 1.00m,
            WeightSalary: preference?.WeightSalary ?? 1.00m,
            WeightCategory: preference?.WeightCategory ?? 1.00m,
            PreferredCategories: preferredDtos,
            AvailableCategories: availableDtos
        );

        return Result<JobSeekerPreferencesDto>.Success(dto);
    }
}
```

2. Tạo file `src/CampusJob.Application/Features/Preferences/Commands/UpdatePreferences/UpdateJobSeekerPreferencesHandler.cs`:
```csharp
// File: src/CampusJob.Application/Features/Preferences/Commands/UpdatePreferences/UpdateJobSeekerPreferencesHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Preferences.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;

public class UpdateJobSeekerPreferencesHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateJobSeekerPreferencesHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<JobSeekerPreferencesDto>> HandleAsync(
        UpdateJobSeekerPreferencesCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Validate đầu vào theo SDD IV.1.4
        JobSeekerPreferenceRules.ValidateUpdatePreferences(command);

        // 2. Kiểm tra JobSeeker tồn tại
        if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // 3. Kiểm tra các CategoryId gửi lên có tồn tại trong 12 nhóm ngành không
        var requestedCategoryIds = command.PreferredCategoryIds ?? Array.Empty<int>();
        var selectedCategories = await _jobSeekerRepository.GetCategoriesByIdsAsync(
            requestedCategoryIds,
            cancellationToken);

        if (selectedCategories.Count != requestedCategoryIds.Count)
            throw new AppException(ErrorCode.PreferenceInvalidCategoryIds);

        // 4. Lưu vào DB
        var preferenceEntity = new JobSeekerPreference
        {
            JobSeekerId = userId,
            ExpectedSalaryMin = command.ExpectedSalaryMin.HasValue
                ? Math.Round(command.ExpectedSalaryMin.Value, 2)
                : null,
            MaxDistanceKm = Math.Round(command.MaxDistanceKm, 2),
            WeightDistance = Math.Round(command.WeightDistance, 2),
            WeightSalary = Math.Round(command.WeightSalary, 2),
            WeightCategory = Math.Round(command.WeightCategory, 2)
        };

        await _jobSeekerRepository.UpsertPreferencesAsync(
            preferenceEntity,
            requestedCategoryIds,
            cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // 5. Đọc danh mục 12 ngành để trả về DTO hoàn chỉnh
        var allCategories = await _jobSeekerRepository.GetAllCategoriesAsync(cancellationToken);

        var preferredDtos = selectedCategories
            .Select(c => new PreferredCategoryItemDto(c.Id, c.Name))
            .ToList();

        var availableDtos = allCategories
            .Select(c => new CategoryOptionDto(c.Id, c.Name, c.Description))
            .ToList();

        var resultDto = new JobSeekerPreferencesDto(
            JobSeekerId: userId,
            ExpectedSalaryMin: preferenceEntity.ExpectedSalaryMin,
            MaxDistanceKm: preferenceEntity.MaxDistanceKm,
            WeightDistance: preferenceEntity.WeightDistance,
            WeightSalary: preferenceEntity.WeightSalary,
            WeightCategory: preferenceEntity.WeightCategory,
            PreferredCategories: preferredDtos,
            AvailableCategories: availableDtos
        );

        return Result<JobSeekerPreferencesDto>.Success(resultDto);
    }
}
```

#### Bước 1.6: Đăng ký DI và tạo Controller `JobSeekerPreferencesController`
1. Mở `src/CampusJob.Infrastructure/DependencyInjection.cs`, thêm dòng đăng ký `IJobSeekerRepository` (nếu chưa có):
```csharp
services.AddScoped<IJobSeekerRepository, JobSeekerRepository>();
```
2. Mở `src/CampusJob.Application/DependencyInjection.cs`, thêm đăng ký 2 Handler của Chặng 1:
```csharp
services.AddScoped<GetMyPreferencesHandler>();
services.AddScoped<UpdateJobSeekerPreferencesHandler>();
```
3. Tạo file `src/CampusJob.API/Controllers/JobSeekerPreferencesController.cs` (tách riêng controller chuyên xử lý Tiêu chí tìm việc để tuân thủ Single Responsibility Principle):
```csharp
// File: src/CampusJob.API/Controllers/JobSeekerPreferencesController.cs
using CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;
using CampusJob.Application.Features.Preferences.DTOs;
using CampusJob.Application.Features.Preferences.Queries.GetMyPreferences;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers/me/preferences")]
public class JobSeekerPreferencesController : ControllerBase
{
    private readonly GetMyPreferencesHandler _getMyPreferencesHandler;
    private readonly UpdateJobSeekerPreferencesHandler _updatePreferencesHandler;

    public JobSeekerPreferencesController(
        GetMyPreferencesHandler getMyPreferencesHandler,
        UpdateJobSeekerPreferencesHandler updatePreferencesHandler)
    {
        _getMyPreferencesHandler = getMyPreferencesHandler;
        _updatePreferencesHandler = updatePreferencesHandler;
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("")]
    [ProducesResponseType(typeof(JobSeekerPreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobSeekerPreferencesDto>> GetMyPreferences(CancellationToken cancellationToken)
    {
        var result = await _getMyPreferencesHandler.HandleAsync(new GetMyPreferencesQuery(), cancellationToken);
        return Ok(result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPut("")]
    [ProducesResponseType(typeof(JobSeekerPreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobSeekerPreferencesDto>> UpdateMyPreferences(
        [FromBody] UpdateJobSeekerPreferencesCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _updatePreferencesHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }
}
```

---

### 🧪 3. Bật Swagger chạy thử ngay Chặng 1!
1. Chạy lệnh `dotnet run --project CampusJob_Backend/src/CampusJob.API/CampusJob.API.csproj` và mở Swagger.
2. Đăng nhập bằng tài khoản `JOBSEEKER` tại `POST /api/auth/login`, lấy `accessToken` gắn vào ổ khóa **Authorize**.
3. Gọi `GET /api/job-seekers/me/preferences`:
   - Bạn sẽ thấy `maxDistanceKm: 10`, các `weight: 1`, `preferredCategories: []`, và danh sách đủ **12 nhóm ngành** trong `availableCategories`!
4. Gọi `PUT /api/job-seekers/me/preferences` để chọn ngành `1` (*Bán lẻ và dịch vụ*), `2` (*Ăn uống – khách sạn*) và `7` (*Thiết kế và công nghệ*):
```json
{
  "expectedSalaryMin": 35000,
  "maxDistanceKm": 8.5,
  "weightDistance": 2.0,
  "weightSalary": 1.5,
  "weightCategory": 1.0,
  "preferredCategoryIds": [1, 2, 7]
}
```
5. Kiểm tra bảng `jobseeker_preferences` và `jobseeker_preferred_categories` trong MySQL -> Dữ liệu đã được lưu!

---

### 🧪 4. Chạy Bộ Unit Test Kiểm Chứng Riêng Cho Chặng 1 (39 Test Cases)

Để kiểm chứng toàn bộ các quy tắc nghiệp vụ (Validation, Xác thực, Lỗi nghiệp vụ, Làm tròn số, Upsert danh mục) mà không cần bật cơ sở dữ liệu, bộ test case riêng cho Chặng 1 đã được tạo tại:
`tests/CampusJob.Application.Tests/JobSeekerPreferencesTests.cs`

Bạn có thể chạy kiểm thử ngay lập tức bằng câu lệnh:
```bash
dotnet test tests/CampusJob.Application.Tests --filter "FullyQualifiedName~JobSeekerPreferencesTests"
```

**Bảng tóm tắt 39 trường hợp kiểm thử đã được phủ kín:**
| Nhóm Kiểm Thử | Trường Hợp Kiểm Thử (Test Cases) | Kết Quả Mong Đợi |
| :--- | :--- | :--- |
| **1. Validation Rules** | Dữ liệu hợp lệ chuẩn (`MaxDistanceKm = 10`, `Salary = 35k`, `Weights = 1.5, 2.0, 1.0`, categories `[1, 2, 7]`) | Không ném ngoại lệ |
| | Lương để trống (`ExpectedSalaryMin = null`) | Cho phép lưu (Lương là tùy chọn) |
| | Danh mục để trống (`PreferredCategoryIds` rỗng hoặc null) | Cho phép lưu (Sinh viên có thể chưa chọn ngành yêu thích) |
| | Giá trị cận biên cho phép (`MaxDistanceKm`: `0.01` & `500.00`; `Salary`: `0.01` & `100M`; Weights: `0.00` & `99.99`) | Không ném ngoại lệ |
| | `MaxDistanceKm` <= 0 (`0`, `-0.01`, `-10`) | Ném `ValidationException` với key `MaxDistanceKm` |
| | `MaxDistanceKm` > 500 (`500.01`, `1000`) | Ném `ValidationException` với key `MaxDistanceKm` |
| | `ExpectedSalaryMin` <= 0 (`0`, `-1`, `-25000`) | Ném `ValidationException` với key `ExpectedSalaryMin` |
| | `ExpectedSalaryMin` > 100,000,000 (`100000000.01`, `200000000`) | Ném `ValidationException` với key `ExpectedSalaryMin` |
| | Trọng số âm (`WeightDistance < 0`, `WeightSalary < 0`, `WeightCategory < 0`) | Ném `ValidationException` theo từng trường tương ứng |
| | Trọng số vượt quá 99.99 (> 99.99) | Ném `ValidationException` theo từng trường tương ứng |
| | Tổng trọng số $W \le 0$ (`0, 0, 0`) | Ném `ValidationException` với key `"Weights"` (tránh lỗi chia cho 0 ở MatchScore) |
| | `PreferredCategoryIds` chứa số <= 0 (`[0]`, `[1, -1]`, `[-5, 2]`) | Ném `ValidationException` với key `PreferredCategoryIds` |
| | `PreferredCategoryIds` chứa ID trùng lặp (`[1, 2, 2, 3]`) | Ném `ValidationException` với key `PreferredCategoryIds` |
| | Dồn nhiều lỗi validation cùng lúc (khoảng cách âm, lương = 0, weight âm, trùng ID) | Ném `ValidationException` chứa đầy đủ 4 key lỗi |
| **2. GetMyPreferences** | Người dùng chưa đăng nhập (`IsAuthenticated = false` hoặc `UserId = null`) | Ném `AppException(AuthenticationRequired)` (Mã 1001) |
| | `UserId` rỗng hoặc khoảng trắng | Ném `AppException(AuthenticationRequired)` (Mã 1001) |
| | Không tìm thấy hồ sơ JobSeeker (`ExistsAsync = false`) | Ném `AppException(JobSeekerNotFound)` (Mã 2001) |
| | Sinh viên chưa từng lưu cấu hình trước đó | Trả về mặc định: cự ly `10.00km`, 3 weights `1.00`, lương `null`, ngành ưu tiên rỗng, đủ 12 `AvailableCategories` |
| | Sinh viên đã lưu tiêu chí trước đó | Trả về đúng thông tin đã lưu, map đủ tên và ID ngành ưu tiên + 12 ngành có sẵn |
| **3. UpdatePreferences** | Người dùng chưa đăng nhập | Ném `AppException(AuthenticationRequired)` (Mã 1001), không lưu DB |
| | `UserId` rỗng hoặc khoảng trắng | Ném `AppException(AuthenticationRequired)` (Mã 1001), không lưu DB |
| | Lỗi validation đầu vào (ví dụ `MaxDistanceKm = -1`) | Ném `ValidationException` ngay trước khi truy cập Repository |
| | Không tìm thấy hồ sơ JobSeeker | Ném `AppException(JobSeekerNotFound)` (Mã 2001), không lưu DB |
| | Gửi lên category ID không tồn tại trong hệ thống (`[1, 999]`) | Ném `AppException(PreferenceInvalidCategoryIds)` (Mã 2002), không lưu DB |
| | Lưu thành công tiêu chí hợp lệ | Gọi `UpsertPreferencesAsync`, `SaveChangesAsync = 1`, trả về DTO đầy đủ |
| | Lưu thành công khi danh sách ngành rỗng (`[]`) | Lưu preference, bảng ngành ưu tiên rỗng, `SaveChangesAsync = 1` |
| | Lưu thành công khi lương `null` | Entity và DTO đều có `ExpectedSalaryMin = null`, `SaveChangesAsync = 1` |
| | Làm tròn số thập phân (số có > 2 chữ số thập phân) | Cự ly, lương và 3 trọng số đều được làm tròn chính xác 2 chữ số thập phân (`Math.Round(val, 2)`) |

---

## 🚀 CHẶNG 2: Làm API Xem Trọn Bộ Lịch Rảnh/Bận (`GET /api/job-seekers/me/schedule`)

### 🧠 1. Hiểu luồng logic của API Xem Lịch Rảnh/Bận (UC-23, SRS III.6.2 & III.6.3)

Khi sinh viên mở màn hình **My Schedule (Lịch rảnh/bận)**, giao diện cần 3 phần dữ liệu cùng lúc:
1. **`AvailableGridSlots`**: Danh sách 17 khung giờ chuẩn 60 phút (`06:00-07:00` ... `22:00-23:00`) từ bảng `time_slots` để vẽ các hàng của bảng lưới lịch tuần.
2. **`WeeklySchedule`**: Đủ 7 ngày trong tuần (`MONDAY` -> `SUNDAY`), mỗi ngày chứa danh sách các ô giờ bận cố định (`BusySlots`) mà sinh viên đã lưu trong bảng `jobseeker_schedules` + `jobseeker_busy_slots`.
3. **`SpecificBusyDates`**: Danh sách các lịch bận đột xuất theo ngày (từ hôm nay trở đi theo giờ Việt Nam `UTC+7`) đọc từ bảng `jobseeker_specific_busy_dates`.

```mermaid
sequenceDiagram
    participant Client
    participant Controller as JobSeekerSchedulesController
    participant Handler as GetMyScheduleHandler
    participant Repo as JobSeekerRepository (MySQL)

    Client->>Controller: GET /api/job-seekers/me/schedule
    Controller->>Handler: Gọi HandleAsync(query)
    Handler->>Handler: 1. Lấy userId từ ICurrentUser & tính ngày hôm nay theo giờ VN (UTC+7)
    Handler->>Repo: 2. Lấy danh sách các ô giờ chuẩn 60 phút từ bảng time_slots
    Handler->>Repo: 3. Lấy lịch bận hàng tuần (jobseeker_schedules + jobseeker_busy_slots)
    Handler->>Repo: 4. Lấy danh sách ngày bận đột xuất từ hôm nay trở đi (jobseeker_specific_busy_dates)
    Handler->>Handler: 5. Ghép đủ 7 ngày (MONDAY -> SUNDAY) để Frontend dễ hiển thị
    Handler-->>Controller: Trả về JobSeekerScheduleOverviewDto
    Controller-->>Client: 200 OK
```

---

### 💻 2. Các bước code cho Chặng 2

#### Bước 2.1: Tạo DTO trả về tổng quan Lịch Rảnh/Bận (`JobSeekerScheduleDto.cs`)
Tạo file `src/CampusJob.Application/Features/Schedules/DTOs/JobSeekerScheduleDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Schedules/DTOs/JobSeekerScheduleDto.cs
namespace CampusJob.Application.Features.Schedules.DTOs;

public record TimeSlotItemDto(
    long TimeSlotId,
    string StartTime,
    string EndTime
);

public record WeeklyDayScheduleDto(
    string DayOfWeek,
    IReadOnlyList<TimeSlotItemDto> BusySlots
);

public record SpecificBusyDateItemDto(
    long Id,
    DateOnly BusyDate,
    long TimeSlotId,
    string StartTime,
    string EndTime,
    string? Note
);

public record JobSeekerScheduleOverviewDto(
    string JobSeekerId,
    IReadOnlyList<TimeSlotItemDto> AvailableGridSlots,
    IReadOnlyList<WeeklyDayScheduleDto> WeeklySchedule,
    IReadOnlyList<SpecificBusyDateItemDto> SpecificBusyDates
);
```

#### Bước 2.2: Bổ sung 3 hàm đọc Lịch vào `IJobSeekerRepository` và `JobSeekerRepository`
1. Mở `src/CampusJob.Application/Abstractions/Persistence/IJobSeekerRepository.cs`, thêm 3 hàm sau:
```csharp
    // --- Các hàm cần cho Chặng 2 (Xem Lịch Rảnh/Bận - UC-23) ---
    Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpcomingSpecificBusyDatesAsync(
        string jobSeekerId,
        DateOnly fromDate,
        CancellationToken cancellationToken = default);
```

2. Mở `src/CampusJob.Infrastructure/Persistence/Repositories/JobSeekerRepository.cs`, viết phần thực thi cho 3 hàm vừa thêm:
```csharp
    public async Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(
        CancellationToken cancellationToken = default)
    {
        var allSlots = await _dbContext.TimeSlots
            .AsNoTracking()
            .OrderBy(ts => ts.StartTime)
            .ThenBy(ts => ts.EndTime)
            .ToListAsync(cancellationToken);

        // Chỉ lấy các khung giờ tròn 60 phút (ví dụ 07:00-08:00) cho lưới lịch tuần (SRS 6.2 & BR-26)
        return allSlots
            .Where(ts =>
                ts.StartTime.Minutes == 0 &&
                ts.StartTime.Seconds == 0 &&
                (ts.EndTime - ts.StartTime) == TimeSpan.FromHours(1))
            .ToList();
    }

    public async Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerSchedules
            .AsNoTracking()
            .Include(s => s.JobSeekerBusySlots)
                .ThenInclude(bs => bs.TimeSlot)
            .Where(s => s.JobSeekerId == jobSeekerId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpcomingSpecificBusyDatesAsync(
        string jobSeekerId,
        DateOnly fromDate,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerSpecificBusyDates
            .AsNoTracking()
            .Include(d => d.TimeSlot)
            .Where(d => d.JobSeekerId == jobSeekerId && d.BusyDate >= fromDate)
            .OrderBy(d => d.BusyDate)
            .ThenBy(d => d.TimeSlot.StartTime)
            .ToListAsync(cancellationToken);
    }
```
*(Tại sao hàm `GetHourlyGridTimeSlotsAsync` lại lọc `(ts.EndTime - ts.StartTime) == TimeSpan.FromHours(1)`? Vì ở Chặng 4, khi sinh viên thêm lịch bận đột xuất lẻ phút như `08:30 - 11:15`, khoảng giờ đó cũng được lưu vào bảng `time_slots`. Nhờ lọc đúng các ô tròn 60 phút, lưới lịch tuần của Frontend không bao giờ bị lẫn các giờ lẻ phút!)*

#### Bước 2.3: Tạo `GetMyScheduleQuery` và `GetMyScheduleHandler`
1. Tạo file `src/CampusJob.Application/Features/Schedules/Queries/GetMySchedule/GetMyScheduleQuery.cs`:
```csharp
// File: src/CampusJob.Application/Features/Schedules/Queries/GetMySchedule/GetMyScheduleQuery.cs
namespace CampusJob.Application.Features.Schedules.Queries.GetMySchedule;

public record GetMyScheduleQuery;
```

2. Tạo file `src/CampusJob.Application/Features/Schedules/Queries/GetMySchedule/GetMyScheduleHandler.cs`:
```csharp
// File: src/CampusJob.Application/Features/Schedules/Queries/GetMySchedule/GetMyScheduleHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Schedules.Queries.GetMySchedule;

public class GetMyScheduleHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;

    public GetMyScheduleHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
    }

    public async Task<Result<JobSeekerScheduleOverviewDto>> HandleAsync(
        GetMyScheduleQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // Lấy ngày hiện tại theo múi giờ Việt Nam (UTC+7) theo SDD IV
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var gridSlots = await _jobSeekerRepository.GetHourlyGridTimeSlotsAsync(cancellationToken);
        var weeklyRecords = await _jobSeekerRepository.GetWeeklySchedulesWithSlotsAsync(userId, cancellationToken);
        var specificDates = await _jobSeekerRepository.GetUpcomingSpecificBusyDatesAsync(userId, todayVn, cancellationToken);

        var gridSlotDtos = gridSlots
            .Select(ts => new TimeSlotItemDto(
                ts.Id,
                FormatTime(ts.StartTime),
                FormatTime(ts.EndTime)))
            .ToList();

        // Luôn trả về đủ 7 thứ từ MONDAY -> SUNDAY
        var scheduleByDay = weeklyRecords.ToDictionary(s => s.DayOfWeek);
        var weeklyDtos = new List<WeeklyDayScheduleDto>();

        foreach (var day in Enum.GetValues<ScheduleDay>())
        {
            var dayName = day.ToString().ToUpperInvariant();
            if (scheduleByDay.TryGetValue(day, out var record))
            {
                var busySlots = record.JobSeekerBusySlots
                    .OrderBy(bs => bs.TimeSlot.StartTime)
                    .Select(bs => new TimeSlotItemDto(
                        bs.TimeSlotId,
                        FormatTime(bs.TimeSlot.StartTime),
                        FormatTime(bs.TimeSlot.EndTime)))
                    .ToList();

                weeklyDtos.Add(new WeeklyDayScheduleDto(dayName, busySlots));
            }
            else
            {
                weeklyDtos.Add(new WeeklyDayScheduleDto(dayName, Array.Empty<TimeSlotItemDto>()));
            }
        }

        var specificDateDtos = specificDates
            .Select(d => new SpecificBusyDateItemDto(
                d.Id,
                d.BusyDate,
                d.TimeSlotId,
                FormatTime(d.TimeSlot.StartTime),
                FormatTime(d.TimeSlot.EndTime),
                d.Note))
            .ToList();

        var overview = new JobSeekerScheduleOverviewDto(
            JobSeekerId: userId,
            AvailableGridSlots: gridSlotDtos,
            WeeklySchedule: weeklyDtos,
            SpecificBusyDates: specificDateDtos
        );

        return Result<JobSeekerScheduleOverviewDto>.Success(overview);
    }

    private static string FormatTime(TimeSpan time) => time.ToString(@"hh\:mm");
}
```

#### Bước 2.4: Đăng ký DI và tạo Controller `JobSeekerSchedulesController`
1. Mở `src/CampusJob.Application/DependencyInjection.cs`, thêm:
```csharp
services.AddScoped<GetMyScheduleHandler>();
```
2. Tạo file `src/CampusJob.API/Controllers/JobSeekerSchedulesController.cs` (tách riêng controller chuyên xử lý lịch rảnh/bận):
```csharp
// File: src/CampusJob.API/Controllers/JobSeekerSchedulesController.cs
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Application.Features.Schedules.Queries.GetMySchedule;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers/me/schedule")]
public class JobSeekerSchedulesController : ControllerBase
{
    private readonly GetMyScheduleHandler _getMyScheduleHandler;

    public JobSeekerSchedulesController(GetMyScheduleHandler getMyScheduleHandler)
    {
        _getMyScheduleHandler = getMyScheduleHandler;
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("")]
    [ProducesResponseType(typeof(JobSeekerScheduleOverviewDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobSeekerScheduleOverviewDto>> GetMySchedule(CancellationToken cancellationToken)
    {
        var result = await _getMyScheduleHandler.HandleAsync(new GetMyScheduleQuery(), cancellationToken);
        return Ok(result.Value);
    }
}
```

---

### 🧪 3. Bật Swagger chạy thử ngay Chặng 2!
1. Gọi `GET /api/job-seekers/me/schedule` trên Swagger.
2. Bạn sẽ nhận được danh sách 17 khung giờ chuẩn trong `availableGridSlots`, danh sách 7 ngày `MONDAY` -> `SUNDAY` trong `weeklySchedule`, và `specificBusyDates: []`.

---

### 🧪 4. Chạy Bộ Unit Test Kiểm Chứng Riêng Cho Chặng 2 (16 Test Cases)

Để kiểm chứng tính đúng đắn của logic tải Lịch rảnh/bận (xác thực, 17 khung giờ chuẩn, đủ 7 ngày tuần, sắp xếp giờ bận, lọc ngày bận tương lai theo giờ Việt Nam UTC+7), bộ test case riêng cho Chặng 2 đã được tạo tại:
`tests/CampusJob.Application.Tests/JobSeekerScheduleTests.cs`

Bạn có thể chạy kiểm thử ngay lập tức bằng câu lệnh:
```bash
dotnet test tests/CampusJob.Application.Tests --filter "FullyQualifiedName~JobSeekerScheduleTests"
```

**Bảng tóm tắt 16 trường hợp kiểm thử đã được phủ kín:**
| Nhóm Kiểm Thử | Trường Hợp Kiểm Thử (Test Cases) | Kết Quả Mong Đợi |
| :--- | :--- | :--- |
| **1. Xác Thực & Profile** | Người dùng chưa đăng nhập (`IsAuthenticated = false` hoặc `UserId = null`) | Ném `AppException(AuthenticationRequired)` (Mã 1001) |
| | `UserId` rỗng hoặc chỉ có khoảng trắng (`""`, `"   "`) | Ném `AppException(AuthenticationRequired)` (Mã 1001) |
| | Hồ sơ JobSeeker không tồn tại trong hệ thống (`ExistsAsync = false`) | Ném `AppException(JobSeekerNotFound)` (Mã 2001) |
| **2. Lưới Khung Giờ 60 Phút** | Hệ thống chưa có khung giờ chuẩn nào | Trả về `AvailableGridSlots = []`, không ném lỗi |
| | Đã nạp 17 khung giờ chuẩn 60 phút (`06:00-07:00` đến `22:00-23:00`) | Trả về đúng 17 khung giờ, định dạng chuẩn `hh:mm` |
| **3. Lịch Tuần 7 Ngày** | Sinh viên chưa từng lưu lịch tuần nào | Trả về đầy đủ đúng 7 ngày (`MONDAY` -> `SUNDAY`), mỗi ngày có `BusySlots = []` |
| | Sinh viên có lịch bận ở một số ngày (ví dụ: Thứ Hai và Thứ Sáu) | Thứ Hai và Thứ Sáu có đủ các ô bận, các ngày còn lại có `BusySlots = []` |
| | Các ô bận trong một ngày được lưu lộn xộn trong DB | Tự động sắp xếp các ô bận tăng dần theo `StartTime` (Sáng -> Trưa -> Tối) |
| **4. Lịch Bận Đột Xuất** | Lọc ngày bận theo giờ Việt Nam (UTC+7) | Loại bỏ các ngày quá khứ, chỉ giữ lại ngày hôm nay và các ngày tương lai |
| | Ánh xạ chi tiết ngày bận có ghi chú và không có ghi chú | `Note` được giữ nguyên chuỗi hoặc `null`, `BusyDate` và `TimeSlotId` khớp |
| | Khung giờ lẻ phút (ví dụ: `08:30 - 11:45`) | Được định dạng chính xác `"08:30"` và `"11:45"` |
| | Sinh viên không có ngày bận đột xuất nào | Trả về `SpecificBusyDates = []` |
| **5. DTO Tổng Thể & Token** | Sinh viên có đầy đủ dữ liệu (Grid + Weekly + Specific) | Trả về DTO hoàn chỉnh, `JobSeekerId` khớp, `IsSuccess = true` |
| | Truyền `CancellationToken` khi gọi query | Token được truyền xuyên suốt qua tất cả các hàm gọi Repository |

---

## 🚀 CHẶNG 3: Làm API Cập Nhật Lưới Lịch Bận Hàng Tuần (`PUT /api/job-seekers/me/schedule/weekly`)

### 🧠 1. Hiểu luồng logic của API Cập nhật lịch tuần (UC-23, SRS III.6.2 & BR-26)

Khi sinh viên chọn các ô giờ bận cố định trên lưới 60 phút từ Thứ Hai đến Chủ Nhật rồi bấm **Lưu lịch (Save Schedule)**:

```mermaid
sequenceDiagram
    participant Client
    participant Controller as JobSeekerSchedulesController
    participant Handler as UpdateWeeklyScheduleHandler
    participant Rules as JobSeekerScheduleRules
    participant Repo as JobSeekerRepository (MySQL)

    Client->>Controller: PUT /api/job-seekers/me/schedule/weekly (Days: [{DayOfWeek, TimeSlotIds}])
    Controller->>Handler: Gọi HandleAsync(command)
    Handler->>Rules: 1. Validate: DayOfWeek hợp lệ (MONDAY..SUNDAY), không trùng thứ, không trùng TimeSlotId
    Handler->>Repo: 2. Kiểm tra mọi TimeSlotId gửi lên có nằm trong tập khung giờ 60 phút của bảng time_slots không?
    Handler->>Repo: 3. Đồng bộ (Replace) các ô bận của từng thứ trong jobseeker_schedules & jobseeker_busy_slots
    Handler->>Repo: 4. SaveChangesAsync() xuống MySQL
    Handler->>Repo: 5. Đọc lại lịch tuần 7 ngày mới nhất trả về cho Client
    Handler-->>Controller: Trả về IReadOnlyList<WeeklyDayScheduleDto>
    Controller-->>Client: 200 OK
```

---

### 💻 2. Các bước code cho Chặng 3

#### Bước 3.1: Thêm mã lỗi `ScheduleInvalidTimeSlotIds` vào `ErrorCode.cs`
Mở `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs`, thêm mã lỗi `2003`:
```csharp
    // --- Thêm vào cho Chặng 3 (Weekly Schedule) ---
    public static readonly ErrorCode ScheduleInvalidTimeSlotIds =
        new(2003, "One or more selected time slots do not exist or do not follow the 60-minute weekly grid.", ErrorType.Validation);
```

#### Bước 3.2: Tạo `UpdateWeeklyScheduleCommand.cs` và hàm Validate
1. Tạo file `src/CampusJob.Application/Features/Schedules/Commands/UpdateWeeklySchedule/UpdateWeeklyScheduleCommand.cs`:
```csharp
// File: src/CampusJob.Application/Features/Schedules/Commands/UpdateWeeklySchedule/UpdateWeeklyScheduleCommand.cs
namespace CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule;

public record WeeklyDayBusySlotsInput
{
    public string DayOfWeek { get; init; } = string.Empty;
    public IReadOnlyList<long> TimeSlotIds { get; init; } = Array.Empty<long>();
}

public record UpdateWeeklyScheduleCommand
{
    public IReadOnlyList<WeeklyDayBusySlotsInput> Days { get; init; } = Array.Empty<WeeklyDayBusySlotsInput>();
}
```

2. Tạo file `src/CampusJob.Application/Features/Schedules/JobSeekerScheduleRules.cs` để chứa các quy tắc kiểm tra tính hợp lệ của Lịch:
```csharp
// File: src/CampusJob.Application/Features/Schedules/JobSeekerScheduleRules.cs
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Schedules;
using CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Schedules;

public static class JobSeekerScheduleRules
{
    public const int MaxNoteLength = 255;

    public static void ValidateUpdateWeeklySchedule(UpdateWeeklyScheduleCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.Days == null)
        {
            errors[nameof(command.Days)] = ["Weekly schedule days list is required."];
            throw new ValidationException(errors);
        }

        var seenDays = new HashSet<ScheduleDay>();

        for (var i = 0; i < command.Days.Count; i++)
        {
            var item = command.Days[i];
            if (string.IsNullOrWhiteSpace(item.DayOfWeek) ||
                !Enum.TryParse<ScheduleDay>(item.DayOfWeek.Trim(), ignoreCase: true, out var parsedDay) ||
                !Enum.IsDefined(typeof(ScheduleDay), parsedDay))
            {
                errors[$"Days[{i}].DayOfWeek"] =
                    ["Invalid day of week. Allowed values: MONDAY, TUESDAY, WEDNESDAY, THURSDAY, FRIDAY, SATURDAY, SUNDAY."];
                continue;
            }

            if (!seenDays.Add(parsedDay))
            {
                errors[$"Days[{i}].DayOfWeek"] =
                    [$"Duplicate schedule entry for {parsedDay.ToString().ToUpperInvariant()}."];
            }

            if (item.TimeSlotIds != null && item.TimeSlotIds.Count > 0)
            {
                if (item.TimeSlotIds.Any(id => id <= 0))
                {
                    errors[$"Days[{i}].TimeSlotIds"] = ["Time slot IDs must be positive integers."];
                }
                else if (item.TimeSlotIds.Distinct().Count() != item.TimeSlotIds.Count)
                {
                    errors[$"Days[{i}].TimeSlotIds"] =
                        [$"Duplicate time slot IDs are not allowed within {parsedDay.ToString().ToUpperInvariant()}."];
                }
            }
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
```

#### Bước 3.3: Bổ sung hàm `ReplaceWeeklyScheduleAsync` vào `IJobSeekerRepository` và `JobSeekerRepository`
1. Mở `src/CampusJob.Application/Abstractions/Persistence/IJobSeekerRepository.cs`, thêm:
```csharp
    // --- Hàm cần cho Chặng 3 (Cập nhật Lịch Bận Hàng Tuần - UC-23) ---
    Task ReplaceWeeklyScheduleAsync(
        string jobSeekerId,
        IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay,
        CancellationToken cancellationToken = default);
```

2. Mở `src/CampusJob.Infrastructure/Persistence/Repositories/JobSeekerRepository.cs`, thêm phần cài đặt:
```csharp
    public async Task ReplaceWeeklyScheduleAsync(
        string jobSeekerId,
        IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay,
        CancellationToken cancellationToken = default)
    {
        var existingSchedules = await _dbContext.JobSeekerSchedules
            .Include(s => s.JobSeekerBusySlots)
            .Where(s => s.JobSeekerId == jobSeekerId)
            .ToListAsync(cancellationToken);

        var scheduleMap = existingSchedules.ToDictionary(s => s.DayOfWeek);

        foreach (var (day, slotIds) in busySlotsByDay)
        {
            var distinctSlotIds = slotIds.Distinct().ToList();

            if (!scheduleMap.TryGetValue(day, out var scheduleEntity))
            {
                if (distinctSlotIds.Count == 0)
                    continue;

                scheduleEntity = new JobSeekerSchedule
                {
                    JobSeekerId = jobSeekerId,
                    DayOfWeek = day,
                    JobSeekerBusySlots = distinctSlotIds
                        .Select(slotId => new JobSeekerBusySlot { TimeSlotId = slotId })
                        .ToList()
                };

                await _dbContext.JobSeekerSchedules.AddAsync(scheduleEntity, cancellationToken);
            }
            else
            {
                // Xóa các ô bận cũ của thứ đó và gán danh sách ô bận mới
                _dbContext.JobSeekerBusySlots.RemoveRange(scheduleEntity.JobSeekerBusySlots);
                scheduleEntity.JobSeekerBusySlots.Clear();

                foreach (var slotId in distinctSlotIds)
                {
                    scheduleEntity.JobSeekerBusySlots.Add(new JobSeekerBusySlot
                    {
                        ScheduleId = scheduleEntity.Id,
                        TimeSlotId = slotId
                    });
                }
            }
        }
    }
```

#### Bước 3.4: Tạo `UpdateWeeklyScheduleHandler.cs`
Tạo file `src/CampusJob.Application/Features/Schedules/Commands/UpdateWeeklySchedule/UpdateWeeklyScheduleHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Schedules/Commands/UpdateWeeklySchedule/UpdateWeeklyScheduleHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule;

public class UpdateWeeklyScheduleHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateWeeklyScheduleHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<IReadOnlyList<WeeklyDayScheduleDto>>> HandleAsync(
        UpdateWeeklyScheduleCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Validate cấu trúc thứ & danh sách TimeSlotIds
        JobSeekerScheduleRules.ValidateUpdateWeeklySchedule(command);

        if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // 2. Kiểm tra mọi TimeSlotId đều thuộc lưới 60 phút hợp lệ (BR-26)
        var validHourlySlots = await _jobSeekerRepository.GetHourlyGridTimeSlotsAsync(cancellationToken);
        var validSlotIds = validHourlySlots.Select(ts => ts.Id).ToHashSet();

        var allRequestedSlotIds = command.Days
            .SelectMany(d => d.TimeSlotIds ?? Array.Empty<long>())
            .Distinct()
            .ToList();

        if (allRequestedSlotIds.Any(id => !validSlotIds.Contains(id)))
            throw new AppException(ErrorCode.ScheduleInvalidTimeSlotIds);

        // 3. Gom nhóm theo ScheduleDay và lưu vào DB
        var busySlotsByDay = new Dictionary<ScheduleDay, IReadOnlyList<long>>();
        foreach (var dayInput in command.Days)
        {
            var parsedDay = Enum.Parse<ScheduleDay>(dayInput.DayOfWeek.Trim(), ignoreCase: true);
            busySlotsByDay[parsedDay] = dayInput.TimeSlotIds ?? Array.Empty<long>();
        }

        await _jobSeekerRepository.ReplaceWeeklyScheduleAsync(userId, busySlotsByDay, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // 4. Đọc lại lịch tuần vừa lưu để trả về cho Client
        var updatedRecords = await _jobSeekerRepository.GetWeeklySchedulesWithSlotsAsync(userId, cancellationToken);
        var scheduleByDay = updatedRecords.ToDictionary(s => s.DayOfWeek);

        var resultList = new List<WeeklyDayScheduleDto>();
        foreach (var day in Enum.GetValues<ScheduleDay>())
        {
            var dayName = day.ToString().ToUpperInvariant();
            if (scheduleByDay.TryGetValue(day, out var record))
            {
                var slots = record.JobSeekerBusySlots
                    .OrderBy(bs => bs.TimeSlot.StartTime)
                    .Select(bs => new TimeSlotItemDto(
                        bs.TimeSlotId,
                        bs.TimeSlot.StartTime.ToString(@"hh\:mm"),
                        bs.TimeSlot.EndTime.ToString(@"hh\:mm")))
                    .ToList();

                resultList.Add(new WeeklyDayScheduleDto(dayName, slots));
            }
            else
            {
                resultList.Add(new WeeklyDayScheduleDto(dayName, Array.Empty<TimeSlotItemDto>()));
            }
        }

        return Result<IReadOnlyList<WeeklyDayScheduleDto>>.Success(resultList);
    }
}
```

#### Bước 3.5: Đăng ký DI và thêm Endpoint vào `JobSeekerSchedulesController`
1. Mở `src/CampusJob.Application/DependencyInjection.cs`, thêm:
```csharp
services.AddScoped<UpdateWeeklyScheduleHandler>();
```
2. Mở `src/CampusJob.API/Controllers/JobSeekerSchedulesController.cs`, tiêm `UpdateWeeklyScheduleHandler` vào Constructor và thêm Endpoint `PUT weekly`:
```csharp
    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPut("weekly")]
    [ProducesResponseType(typeof(IReadOnlyList<WeeklyDayScheduleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<WeeklyDayScheduleDto>>> UpdateMyWeeklySchedule(
        [FromBody] UpdateWeeklyScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _updateWeeklyScheduleHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }
```

---

### 🧪 3. Bật Swagger chạy thử ngay Chặng 3!
1. Gọi `PUT /api/job-seekers/me/schedule/weekly` với JSON:
```json
{
  "days": [
    {
      "dayOfWeek": "MONDAY",
      "timeSlotIds": [2, 3, 4]
    },
    {
      "dayOfWeek": "WEDNESDAY",
      "timeSlotIds": [8, 9]
    }
  ]
}
```
2. Bạn sẽ nhận lại danh sách 7 ngày kèm các khung giờ bận vừa lưu của `MONDAY` và `WEDNESDAY`!

---

## 🚀 CHẶNG 4: Làm API Thêm & Xóa Lịch Bận Đột Xuất Theo Ngày (`POST` & `DELETE /api/job-seekers/me/schedule/specific-busy-dates`)

### 🧠 1. Hiểu luồng logic của API Lịch Bận Đột Xuất (UC-23, SRS III.6.3 & SDD IV.2.3)

Khi sinh viên có việc bận đột xuất vào một ngày cụ thể (ví dụ ngày `2026-10-28` bận thi giữa kỳ từ `08:30` đến `11:15`):
- Khác với lịch tuần cố định (chỉ chọn theo ô 60 phút), lịch bận đột xuất cho phép nhập **chính xác tới từng phút** (`StartTime`, `EndTime`) và kèm ghi chú (`Note` tối đa 255 ký tự).
- Hệ thống phải chặn:
  1. Ngày trong quá khứ (`BusyDate < today` theo giờ Việt Nam `UTC+7`).
  2. Giờ bắt đầu lớn hơn hoặc bằng giờ kết thúc (`StartTime >= EndTime`) — tức là từ chối khoảng giờ vắt qua nửa đêm như `22:00 -> 06:00` theo SDD IV.2.3.
  3. Lịch bận đột xuất bị trùng y hệt ngày và khung giờ đã tạo trước đó.

```mermaid
sequenceDiagram
    participant Client
    participant Controller as JobSeekerSchedulesController
    participant Handler as AddSpecificBusyDateHandler
    participant Rules as JobSeekerScheduleRules
    participant Repo as JobSeekerRepository (MySQL)

    Client->>Controller: POST /api/job-seekers/me/schedule/specific-busy-dates (BusyDate, StartTime, EndTime, Note)
    Controller->>Handler: Gọi HandleAsync(command)
    Handler->>Rules: 1. Validate: BusyDate >= hôm nay, StartTime < EndTime (không qua đêm), Note <= 255 ký tự
    Handler->>Repo: 2. Tìm hoặc tạo mới TimeSlot(StartTime, EndTime) trong bảng time_slots
    Handler->>Repo: 3. Kiểm tra (JobSeekerId, BusyDate, TimeSlotId) đã tồn tại chưa?
    Handler->>Repo: 4. Lưu dòng mới vào bảng jobseeker_specific_busy_dates
    Handler->>Repo: 5. SaveChangesAsync() xuống MySQL
    Handler-->>Controller: Trả về SpecificBusyDateItemDto
    Controller-->>Client: 201 Created
```

---

### 💻 2. Các bước code cho Chặng 4

#### Bước 4.1: Thêm 2 mã lỗi của Chặng 4 vào `ErrorCode.cs`
Mở `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs`, thêm mã lỗi `2004` và `2005`:
```csharp
    // --- Thêm vào cho Chặng 4 (Specific Busy Dates) ---
    public static readonly ErrorCode SpecificBusyDateAlreadyExists =
        new(2004, "An identical busy time interval already exists on this date.", ErrorType.Conflict);

    public static readonly ErrorCode SpecificBusyDateNotFound =
        new(2005, "The specified busy date entry was not found.", ErrorType.NotFound);
```

#### Bước 4.2: Tạo Command Thêm & Xóa Lịch Bận Đột Xuất + Hàm Validate
1. Tạo file `src/CampusJob.Application/Features/Schedules/Commands/AddSpecificBusyDate/AddSpecificBusyDateCommand.cs`:
```csharp
// File: src/CampusJob.Application/Features/Schedules/Commands/AddSpecificBusyDate/AddSpecificBusyDateCommand.cs
namespace CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;

public record AddSpecificBusyDateCommand
{
    public DateOnly BusyDate { get; init; }
    public string StartTime { get; init; } = string.Empty;
    public string EndTime { get; init; } = string.Empty;
    public string? Note { get; init; }
}
```

2. Tạo file `src/CampusJob.Application/Features/Schedules/Commands/DeleteSpecificBusyDate/DeleteSpecificBusyDateCommand.cs`:
```csharp
// File: src/CampusJob.Application/Features/Schedules/Commands/DeleteSpecificBusyDate/DeleteSpecificBusyDateCommand.cs
namespace CampusJob.Application.Features.Schedules.Commands.DeleteSpecificBusyDate;

public record DeleteSpecificBusyDateCommand(long BusyDateId);
```

3. Mở `src/CampusJob.Application/Features/Schedules/JobSeekerScheduleRules.cs`, thêm `using CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;` ở đầu file và thêm hàm `ValidateAddSpecificBusyDate`:
```csharp
    public static (TimeSpan StartTime, TimeSpan EndTime) ValidateAddSpecificBusyDate(
        AddSpecificBusyDateCommand command,
        DateOnly todayInVietnam)
    {
        var errors = new Dictionary<string, string[]>();

        // 1. Không cho phép chọn ngày trong quá khứ (SRS 6.3)
        if (command.BusyDate < todayInVietnam)
        {
            errors[nameof(command.BusyDate)] =
                ["Busy date cannot be in the past."];
        }

        // 2. Kiểm tra định dạng giờ HH:mm
        var isStartValid = TryParseTimeOfDay(command.StartTime, out var startTime);
        if (!isStartValid)
        {
            errors[nameof(command.StartTime)] =
                ["Start time is required and must be a valid time in HH:mm format (00:00 to 23:59)."];
        }

        var isEndValid = TryParseTimeOfDay(command.EndTime, out var endTime);
        if (!isEndValid)
        {
            errors[nameof(command.EndTime)] =
                ["End time is required and must be a valid time in HH:mm format (00:00 to 23:59)."];
        }

        // 3. Kiểm tra StartTime < EndTime; từ chối khoảng thời gian qua đêm (SDD IV.2.3)
        if (isStartValid && isEndValid && startTime >= endTime)
        {
            errors[nameof(command.EndTime)] =
                ["End time must be strictly later than start time on the same day. Cross-midnight ranges are not supported."];
        }

        // 4. Kiểm tra độ dài Note tối đa 255 ký tự (SDD 3.15)
        if (!string.IsNullOrWhiteSpace(command.Note) && command.Note.Trim().Length > MaxNoteLength)
        {
            errors[nameof(command.Note)] =
                [$"Note must not exceed {MaxNoteLength} characters."];
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);

        return (startTime, endTime);
    }

    private static bool TryParseTimeOfDay(string? input, out TimeSpan result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(input))
            return false;

        if (!TimeOnly.TryParse(input.Trim(), out var timeOnly))
            return false;

        result = timeOnly.ToTimeSpan();
        return true;
    }
```

#### Bước 4.3: Bổ sung các hàm xử lý Specific Busy Date vào `IJobSeekerRepository` và `JobSeekerRepository`
1. Mở `src/CampusJob.Application/Abstractions/Persistence/IJobSeekerRepository.cs`, thêm:
```csharp
    // --- Các hàm cần cho Chặng 4 (Lịch Bận Đột Xuất Theo Ngày - UC-23) ---
    Task<TimeSlot> GetOrCreateTimeSlotAsync(
        TimeSpan startTime,
        TimeSpan endTime,
        CancellationToken cancellationToken = default);

    Task<bool> SpecificBusyDateExistsAsync(
        string jobSeekerId,
        DateOnly busyDate,
        long timeSlotId,
        CancellationToken cancellationToken = default);

    Task AddSpecificBusyDateAsync(
        JobSeekerSpecificBusyDate entity,
        CancellationToken cancellationToken = default);

    Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(
        long id,
        string jobSeekerId,
        CancellationToken cancellationToken = default);

    void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity);
```

2. Mở `src/CampusJob.Infrastructure/Persistence/Repositories/JobSeekerRepository.cs`, cài đặt các hàm trên:
```csharp
    public async Task<TimeSlot> GetOrCreateTimeSlotAsync(
        TimeSpan startTime,
        TimeSpan endTime,
        CancellationToken cancellationToken = default)
    {
        var existingSlot = await _dbContext.TimeSlots
            .FirstOrDefaultAsync(
                ts => ts.StartTime == startTime && ts.EndTime == endTime,
                cancellationToken);

        if (existingSlot != null)
            return existingSlot;

        var newSlot = new TimeSlot
        {
            StartTime = startTime,
            EndTime = endTime
        };

        await _dbContext.TimeSlots.AddAsync(newSlot, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return newSlot;
    }

    public async Task<bool> SpecificBusyDateExistsAsync(
        string jobSeekerId,
        DateOnly busyDate,
        long timeSlotId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerSpecificBusyDates
            .AsNoTracking()
            .AnyAsync(
                d => d.JobSeekerId == jobSeekerId &&
                     d.BusyDate == busyDate &&
                     d.TimeSlotId == timeSlotId,
                cancellationToken);
    }

    public async Task AddSpecificBusyDateAsync(
        JobSeekerSpecificBusyDate entity,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.JobSeekerSpecificBusyDates.AddAsync(entity, cancellationToken);
    }

    public async Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(
        long id,
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.JobSeekerSpecificBusyDates
            .FirstOrDefaultAsync(
                d => d.Id == id && d.JobSeekerId == jobSeekerId,
                cancellationToken);
    }

    public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity)
    {
        _dbContext.JobSeekerSpecificBusyDates.Remove(entity);
    }
```

#### Bước 4.4: Tạo `AddSpecificBusyDateHandler` và `DeleteSpecificBusyDateHandler`
1. Tạo file `src/CampusJob.Application/Features/JobSeekers/Commands/AddSpecificBusyDate/AddSpecificBusyDateHandler.cs`:
```csharp
// File: src/CampusJob.Application/Features/JobSeekers/Commands/AddSpecificBusyDate/AddSpecificBusyDateHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Schedules.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;

public class AddSpecificBusyDateHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AddSpecificBusyDateHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<SpecificBusyDateItemDto>> HandleAsync(
        AddSpecificBusyDateCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var (startTime, endTime) = JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, todayVn);

        if (!await _jobSeekerRepository.ExistsAsync(userId, cancellationToken))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // Lấy hoặc tạo mới TimeSlot ứng với cặp (startTime, endTime)
        var timeSlot = await _jobSeekerRepository.GetOrCreateTimeSlotAsync(startTime, endTime, cancellationToken);

        // Chặn trùng lặp trên cùng ngày của cùng JobSeeker
        if (await _jobSeekerRepository.SpecificBusyDateExistsAsync(userId, command.BusyDate, timeSlot.Id, cancellationToken))
            throw new AppException(ErrorCode.SpecificBusyDateAlreadyExists);

        var entity = new JobSeekerSpecificBusyDate
        {
            JobSeekerId = userId,
            BusyDate = command.BusyDate,
            TimeSlotId = timeSlot.Id,
            Note = string.IsNullOrWhiteSpace(command.Note) ? null : command.Note.Trim()
        };

        await _jobSeekerRepository.AddSpecificBusyDateAsync(entity, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = new SpecificBusyDateItemDto(
            Id: entity.Id,
            BusyDate: entity.BusyDate,
            TimeSlotId: timeSlot.Id,
            StartTime: startTime.ToString(@"hh\:mm"),
            EndTime: endTime.ToString(@"hh\:mm"),
            Note: entity.Note
        );

        return Result<SpecificBusyDateItemDto>.Success(dto);
    }
}
```

2. Tạo file `src/CampusJob.Application/Features/JobSeekers/Commands/DeleteSpecificBusyDate/DeleteSpecificBusyDateHandler.cs`:
```csharp
// File: src/CampusJob.Application/Features/Schedules/Commands/DeleteSpecificBusyDate/DeleteSpecificBusyDateHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.Schedules.Commands.DeleteSpecificBusyDate;

public class DeleteSpecificBusyDateHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteSpecificBusyDateHandler(
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> HandleAsync(
        DeleteSpecificBusyDateCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var existing = await _jobSeekerRepository.GetSpecificBusyDateByIdAsync(
            command.BusyDateId,
            userId,
            cancellationToken);

        if (existing == null)
            throw new AppException(ErrorCode.SpecificBusyDateNotFound);

        _jobSeekerRepository.RemoveSpecificBusyDate(existing);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
```

#### Bước 4.5: Đăng ký DI và thêm 2 Endpoint vào `JobSeekerSchedulesController`
1. Mở `src/CampusJob.Application/DependencyInjection.cs`, thêm:
```csharp
services.AddScoped<AddSpecificBusyDateHandler>();
services.AddScoped<DeleteSpecificBusyDateHandler>();
```
2. Mở `src/CampusJob.API/Controllers/JobSeekerSchedulesController.cs`, tiêm 2 Handler vào Constructor và thêm 2 Endpoint:
```csharp
    [Authorize(Policy = "JobSeekerOnly")]
    [HttpPost("specific-busy-dates")]
    [ProducesResponseType(typeof(SpecificBusyDateItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SpecificBusyDateItemDto>> AddSpecificBusyDate(
        [FromBody] AddSpecificBusyDateCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _addSpecificBusyDateHandler.HandleAsync(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpDelete("specific-busy-dates/{busyDateId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteSpecificBusyDate(
        long busyDateId,
        CancellationToken cancellationToken)
    {
        await _deleteSpecificBusyDateHandler.HandleAsync(
            new DeleteSpecificBusyDateCommand(busyDateId),
            cancellationToken);

        return NoContent();
    }
```

---

### 🧪 3. Bật Swagger chạy thử ngay Chặng 4!
1. Gọi `POST /api/job-seekers/me/schedule/specific-busy-dates` với JSON:
```json
{
  "busyDate": "2026-10-28",
  "startTime": "08:30",
  "endTime": "11:15",
  "note": "Thi giữa kỳ môn Công nghệ phần mềm"
}
```
2. Gọi lại `GET /api/job-seekers/me/schedule` -> Thấy ngay mục bận đột xuất trong `specificBusyDates`!
3. Gọi `DELETE /api/job-seekers/me/schedule/specific-busy-dates/{busyDateId}` -> Nhận `204 No Content`.

---

## 🚀 CHẶNG 5: Viết Bộ Unit Test Tự Động Kiểm Chứng (`CampusJob.Application.Tests`)

Tạo file `tests/CampusJob.Application.Tests/JobSeekerScheduleAndPreferencesTests.cs` (đã tích hợp sẵn danh mục 12 nhóm ngành chuẩn trong `FakeJobSeekerRepository`):

```csharp
// File: tests/CampusJob.Application.Tests/JobSeekerScheduleAndPreferencesTests.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Preferences;
using CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;
using CampusJob.Application.Features.Preferences.Queries.GetMyPreferences;
using CampusJob.Application.Features.Schedules.Commands.AddSpecificBusyDate;
using CampusJob.Application.Features.Schedules.Commands.DeleteSpecificBusyDate;
using CampusJob.Application.Features.Schedules;
using CampusJob.Application.Features.Schedules.Commands.UpdateWeeklySchedule;
using CampusJob.Application.Features.Schedules.Queries.GetMySchedule;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class JobSeekerScheduleAndPreferencesTests
{
    [Fact]
    public async Task GetMyPreferences_ShouldReturnDefaultsAnd12Categories_WhenNoPreferencesSavedYet()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var handler = new GetMyPreferencesHandler(currentUser, repo);

        var result = await handler.HandleAsync(new GetMyPreferencesQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal("js-001", result.Value.JobSeekerId);
        Assert.Null(result.Value.ExpectedSalaryMin);
        Assert.Equal(10.00m, result.Value.MaxDistanceKm);
        Assert.Equal(1.00m, result.Value.WeightDistance);
        Assert.Equal(1.00m, result.Value.WeightSalary);
        Assert.Equal(1.00m, result.Value.WeightCategory);
        Assert.Empty(result.Value.PreferredCategories);
        Assert.Equal(12, result.Value.AvailableCategories.Count);
    }

    [Fact]
    public void ValidateUpdatePreferences_ShouldThrowValidationException_WhenAllWeightsAreZero()
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = 10m,
            WeightDistance = 0m,
            WeightSalary = 0m,
            WeightCategory = 0m
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));

        Assert.True(ex.Errors.ContainsKey("Weights"));
    }

    [Fact]
    public async Task UpdatePreferences_ShouldPersistPreferencesAndSelectedCategories_WhenValid()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateJobSeekerPreferencesHandler(currentUser, repo, uow);

        var command = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = 35000m,
            MaxDistanceKm = 7.5m,
            WeightDistance = 2.0m,
            WeightSalary = 1.5m,
            WeightCategory = 1.0m,
            PreferredCategoryIds = [1, 2, 7]
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(35000m, result.Value.ExpectedSalaryMin);
        Assert.Equal(7.5m, result.Value.MaxDistanceKm);
        Assert.Equal(3, result.Value.PreferredCategories.Count);
        Assert.Equal(1, uow.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateWeeklySchedule_ShouldSaveBusySlots_WhenTimeSlotsAreValid()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateWeeklyScheduleHandler(currentUser, repo, uow);

        var command = new UpdateWeeklyScheduleCommand
        {
            Days =
            [
                new WeeklyDayBusySlotsInput { DayOfWeek = "MONDAY", TimeSlotIds = [1, 2] },
                new WeeklyDayBusySlotsInput { DayOfWeek = "FRIDAY", TimeSlotIds = [2] }
            ]
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Value.Count);
        var monday = result.Value.Single(d => d.DayOfWeek == "MONDAY");
        Assert.Equal(2, monday.BusySlots.Count);
        Assert.Equal(1, uow.SaveChangesCount);
    }

    [Fact]
    public void ValidateAddSpecificBusyDate_ShouldRejectCrossMidnightRange()
    {
        var today = new DateOnly(2026, 10, 20);
        var command = new AddSpecificBusyDateCommand
        {
            BusyDate = today.AddDays(1),
            StartTime = "22:00",
            EndTime = "06:00",
            Note = "Ca đêm"
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerScheduleRules.ValidateAddSpecificBusyDate(command, today));

        Assert.True(ex.Errors.ContainsKey(nameof(AddSpecificBusyDateCommand.EndTime)));
    }

    [Fact]
    public async Task AddAndDeleteSpecificBusyDate_ShouldWorkCorrectly()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var addHandler = new AddSpecificBusyDateHandler(currentUser, repo, uow);
        var deleteHandler = new DeleteSpecificBusyDateHandler(currentUser, repo, uow);

        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(2);
        var addResult = await addHandler.HandleAsync(new AddSpecificBusyDateCommand
        {
            BusyDate = futureDate,
            StartTime = "08:30",
            EndTime = "10:45",
            Note = "Thi vấn đáp"
        });

        Assert.True(addResult.IsSuccess);
        Assert.Equal("08:30", addResult.Value.StartTime);
        Assert.Equal("10:45", addResult.Value.EndTime);

        var deleteResult = await deleteHandler.HandleAsync(new DeleteSpecificBusyDateCommand(addResult.Value.Id));
        Assert.True(deleteResult.IsSuccess);
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public FakeCurrentUser(string? userId, bool isAuthenticated = true)
        {
            UserId = userId;
            IsAuthenticated = isAuthenticated;
        }

        public string? UserId { get; }
        public string? Email => "student@campusjob.vn";
        public string? Role => "JOBSEEKER";
        public bool IsAuthenticated { get; }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeJobSeekerRepository : IJobSeekerRepository
    {
        public bool JobSeekerExists { get; set; } = true;
        public JobSeekerPreference? StoredPreference { get; private set; }
        private readonly List<Category> _catalogCategories =
        [
            new() { Id = 1,  Name = "Bán lẻ và dịch vụ",         Description = "Nhân viên cửa hàng tiện lợi, siêu thị, shop thời trang, thu ngân, tư vấn bán hàng" },
            new() { Id = 2,  Name = "Ăn uống – khách sạn",       Description = "Phục vụ bàn, pha chế, phụ bếp, lễ tân, buồng phòng, tổ chức tiệc" },
            new() { Id = 3,  Name = "Giao hàng và vận chuyển",   Description = "Shipper, giao đồ ăn, giao hàng theo ca, tài xế công nghệ" },
            new() { Id = 4,  Name = "Giáo dục",                  Description = "Gia sư, trợ giảng, giáo viên ngoại ngữ, dạy kỹ năng hoặc dạy trực tuyến" },
            new() { Id = 5,  Name = "Chăm sóc khách hàng",       Description = "Trực tổng đài, tư vấn online, trả lời tin nhắn, hỗ trợ khách hàng từ xa" },
            new() { Id = 6,  Name = "Marketing và truyền thông", Description = "Viết nội dung, quản trị fanpage, SEO, chạy quảng cáo, tiếp thị liên kết, quay dựng video" },
            new() { Id = 7,  Name = "Thiết kế và công nghệ",     Description = "Thiết kế đồ họa, chỉnh sửa ảnh/video, lập trình freelancer, kiểm thử website, nhập dữ liệu" },
            new() { Id = 8,  Name = "Ngôn ngữ",                  Description = "Biên dịch, phiên dịch, phụ đề phim, viết và hiệu đính nội dung" },
            new() { Id = 9,  Name = "Sự kiện và giải trí",       Description = "PG/PB, nhân viên sự kiện, hoạt náo viên, chụp ảnh, quay phim, MC" },
            new() { Id = 10, Name = "Du lịch",                   Description = "Hướng dẫn viên cộng tác, điều hành tour, lễ tân, hỗ trợ khách du lịch" },
            new() { Id = 11, Name = "Tư vấn và kinh doanh",      Description = "Môi giới bất động sản, tư vấn bảo hiểm, bán hàng online, môi giới dịch vụ" },
            new() { Id = 12, Name = "Việc làm tại nhà",          Description = "Nhập liệu, khảo sát trực tuyến, bán hàng livestream, chăm sóc thú cưng, làm đồ thủ công" }
        ];
        private readonly List<TimeSlot> _timeSlots =
        [
            new() { Id = 1, StartTime = TimeSpan.FromHours(7), EndTime = TimeSpan.FromHours(8) },
            new() { Id = 2, StartTime = TimeSpan.FromHours(8), EndTime = TimeSpan.FromHours(9) }
        ];
        private readonly List<JobSeekerPreferredCategory> _preferredCategories = [];
        private readonly List<JobSeekerSchedule> _weeklySchedules = [];
        private readonly List<JobSeekerSpecificBusyDate> _specificBusyDates = [];

        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(JobSeekerExists);

        public Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(StoredPreference);

        public Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>(_preferredCategories.ToList());

        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(_catalogCategories.ToList());

        public Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(_catalogCategories.Where(c => categoryIds.Contains(c.Id)).ToList());

        public Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default)
        {
            StoredPreference = preference;
            _preferredCategories.Clear();
            foreach (var catId in preferredCategoryIds.Distinct())
            {
                var cat = _catalogCategories.Single(c => c.Id == catId);
                _preferredCategories.Add(new JobSeekerPreferredCategory
                {
                    JobSeekerId = preference.JobSeekerId,
                    CategoryId = catId,
                    Category = cat
                });
            }
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeSlot>>(_timeSlots.Where(ts => (ts.EndTime - ts.StartTime) == TimeSpan.FromHours(1)).ToList());

        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSchedule>>(_weeklySchedules.ToList());

        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpcomingSpecificBusyDatesAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(_specificBusyDates.Where(d => d.BusyDate >= fromDate).ToList());

        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default)
        {
            foreach (var (day, slotIds) in busySlotsByDay)
            {
                _weeklySchedules.RemoveAll(s => s.DayOfWeek == day);
                var slots = slotIds.Select(id => new JobSeekerBusySlot
                {
                    TimeSlotId = id,
                    TimeSlot = _timeSlots.Single(t => t.Id == id)
                }).ToList();

                _weeklySchedules.Add(new JobSeekerSchedule
                {
                    JobSeekerId = jobSeekerId,
                    DayOfWeek = day,
                    JobSeekerBusySlots = slots
                });
            }
            return Task.CompletedTask;
        }

        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default)
        {
            var existing = _timeSlots.FirstOrDefault(t => t.StartTime == startTime && t.EndTime == endTime);
            if (existing != null) return Task.FromResult(existing);

            var created = new TimeSlot { Id = _timeSlots.Count + 1, StartTime = startTime, EndTime = endTime };
            _timeSlots.Add(created);
            return Task.FromResult(created);
        }

        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_specificBusyDates.Any(d => d.JobSeekerId == jobSeekerId && d.BusyDate == busyDate && d.TimeSlotId == timeSlotId));

        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate entity, CancellationToken cancellationToken = default)
        {
            entity.Id = _specificBusyDates.Count + 1;
            entity.TimeSlot = _timeSlots.Single(t => t.Id == entity.TimeSlotId);
            _specificBusyDates.Add(entity);
            return Task.CompletedTask;
        }

        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_specificBusyDates.FirstOrDefault(d => d.Id == id && d.JobSeekerId == jobSeekerId));

        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity) =>
            _specificBusyDates.Remove(entity);
    }
}
```
