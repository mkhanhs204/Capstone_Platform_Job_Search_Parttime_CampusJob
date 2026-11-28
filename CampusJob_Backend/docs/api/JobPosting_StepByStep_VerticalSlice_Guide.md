# Hướng Dẫn Code Tuần Tự Từng API: 08 — Job Posting Management (Theo Luồng Vertical Slice)

> 🎯 **Mục tiêu của tài liệu này:**
> Tài liệu này được thiết kế nối tiếp phong cách **Vertical Slice (Code cuốn chiếu từng luồng API hoàn chỉnh)** của dự án `CampusJob_Backend`, bám sát 100% tài liệu **SRS (Report 3 - Mục 3.1, 3.2, 3.3, 7.1, 7.2; UC-50, UC-52, UC-53, UC-54, UC-55, UC-56, UC-57)** và **SDD (Report 4 - Bảng 3.16→3.19, Mục III.1.4, III.3.3, IV.4.3, IV.5.3)**.
>
> **Nguyên tắc thực hành:**
> Mỗi **Chặng** tương ứng với **1 luồng nghiệp vụ/API hoàn chỉnh**. Trong mỗi chặng, bạn sẽ:
> 1. **Hiểu bản chất nghiệp vụ & sơ đồ luồng dữ liệu (Sequence/State)** của riêng API đó.
> 2. **Chỉ viết đúng những đoạn code cần thiết** cho API đó đi xuyên từ `ErrorCode` $\rightarrow$ `Repository (Interface & EF Core)` $\rightarrow$ `DTO / Command / Query / Validator` $\rightarrow$ `Handler` $\rightarrow$ `DI` $\rightarrow$ `Controller`.
> 3. **Mở Swagger chạy thử ngay lập tức** để kiểm chứng kết quả dưới Database trước khi bước sang API tiếp theo!

---

## 🗺️ Lộ Trình 7 Chặng Thực Hành

```mermaid
flowchart TD
    S0["Chặng 0: Chuẩn bị dữ liệu mẫu (Category, Quota cho Recruiter)"] --> S1
    S1["Chặng 1: API Tạo tin tuyển dụng kèm nhiều ca làm (POST /api/jobs)\nLưu nháp (DRAFT) hoặc Đăng ngay (OPEN + Trừ Quota + Ghi Ledger + Điểm tọa độ SRID 4326)"] --> S2
    S2["Chặng 2: API Xem danh sách tin tuyển dụng của Recruiter (GET /api/jobs/my-jobs)\nLọc theo Status, IsHidden, Keyword + Phân trang + Thống kê số ca & số đơn"] --> S3
    S3["Chặng 3: API Xem chi tiết tin tuyển dụng của Recruiter (GET /api/jobs/{id}/manage)\nKiểm tra Resource Ownership + Xem chi tiết từng ca làm, yêu cầu, tiêu chí AI"] --> S4
    S4["Chặng 4: API Chỉnh sửa tin tuyển dụng & ca làm (PUT /api/jobs/{id})\nBảo vệ ca làm đã có ứng viên nộp đơn + Tự động kích hoạt AI Re-moderation khi đổi nội dung"] --> S5
    S5["Chặng 5: API Ẩn / Hiện tin tuyển dụng (PATCH /api/jobs/{id}/visibility)\nTách biệt cờ is_hidden với job_status + Chặn tự mở ẩn khi tin bị từ chối kiểm duyệt"] --> S6
    S6["Chặng 6: Xử lý tin tuyển dụng hết hạn tự động (JobExpirationWorker)\nHiểu cách dùng IServiceScopeFactory trong BackgroundService quét định kỳ 5 phút/lần"] --> S7
    S7["Chặng 7: API Đóng tin tuyển dụng (POST /api/jobs/{id}/close)\nChỉ đóng khi tin OPEN + Kiểm tra Resource Ownership + Chuyển status sang CLOSED"]
```

---

## 🧠 Tổng Quan Thiết Kế Bảng & Vòng Đời Tin Tuyển Dụng (Theo SRS & SDD)

Trước khi bắt đầu gõ code, bạn cần nắm vững **4 bảng cốt lõi** và **2 trục trạng thái** của một tin tuyển dụng trong SDD:

### 1. Mối quan hệ giữa 4 bảng trong phần Đăng tin
Một tin tuyển dụng (`Job`) là **Aggregate Root** quản lý 3 tập thực thể con:
- **`jobs` (`Job`)**: Lưu thông tin chung của tin đăng, tọa độ địa lý `Location` kiểu `POINT SRID 4326`, trạng thái vòng đời `Status` (`DRAFT`, `OPEN`, `CLOSED`, `EXPIRED`), cờ ẩn/hiện `IsHidden`, và trạng thái kiểm duyệt (`AiModerationStatus`, `ManagerModerationStatus`).
- **`job_time_slots` (`JobTimeSlot`)**: Một tin tuyển dụng có **1 hoặc nhiều ca làm việc có ngày cụ thể** (`WorkDate`, `StartTime`, `EndTime`, `Vacancies`). Theo SDD 3.17, **chỉ tiêu tuyển dụng (`Vacancies`) nằm ở từng ca làm việc**, không nằm ở bảng `jobs`!
- **`jobs.requirements`**: Yêu cầu đối với sinh viên, gồm cả kỹ năng, nhập dưới dạng văn bản tùy chọn tối đa 2.000 ký tự. Tiêu chí sàng lọc AI dùng `job_candidate_criteria`.
- **`job_candidate_criteria` (`JobCandidateCriterion`)**: Các tiêu chí sàng lọc ứng viên do Recruiter tự định nghĩa (ví dụ: `"TOEIC"` $\rightarrow$ `">= 650"`, `IsRequired = true`) để AI dựa vào đó chấm điểm CV khi ứng viên nộp đơn (UC-50).

### 2. Vòng đời `JobStatus` độc lập với cờ `IsHidden` và `AiModerationStatus`
```mermaid
stateDiagram-v2
    [*] --> DRAFT : Tạo mới (PublishNow = false)
    [*] --> OPEN : Tạo mới & Đăng ngay (PublishNow = true, trừ 1 Quota)
    DRAFT --> OPEN : Chỉnh sửa & chọn PublishNow = true (trừ 1 Quota)
    OPEN --> CLOSED : Recruiter đóng tin hoặc đã tuyển đủ
    OPEN --> EXPIRED : JobExpirationWorker quét khi ExpiredAtUtc <= Now
```

> [!IMPORTANT]
> **3 nguyên tắc vàng từ SRS 7.2 & SDD IV.5.3:**
> 1. **Lưu nháp (`DRAFT`) không tốn Quota:** Khi Recruiter lưu nháp, hệ thống chỉ lưu `Job` + `JobTimeSlots` + `Skills` + `Criteria` với `Status = DRAFT`, tuyệt đối không trừ lượt đăng tin.
> 2. **Đăng tin (`OPEN`) phải trừ Quota nguyên tử (Atomic Transaction):** Khi Recruiter chọn xuất bản (`PublishNow = true`), hệ thống phải kiểm tra bảng `recruiter_quotas` (`normal_posts_remaining` nếu `Urgent = false`, hoặc `urgent_posts_remaining` nếu `Urgent = true`), trừ đi `1`, đồng thời ghi 1 dòng âm (`QuantityChange = -1`, `Reason = JOB_POSTED`) vào bảng sổ cái `recruiter_quota_ledger` và đặt `AiModerationStatus = PENDING` **trong cùng 1 Transaction**.
> 3. **Tọa độ không gian `Point` trong NetTopologySuite:** Trong hệ tọa độ địa lý WGS84 (`SRID = 4326`), constructor `new Point(x, y)` quy ước **`x` là Kinh độ (`Longitude`)** và **`y` là Vĩ độ (`Latitude`)**. Đừng truyền ngược `new Point(latitude, longitude)`!

---

## 🛠️ CHẶNG 0: Chuẩn Bị Dữ Liệu Mẫu Trước Khi Code (5 Phút)

Để lát nữa test API Tạo tin tuyển dụng không bị lỗi khóa ngoại (`fk_jobs_category`, `fk_job_skill_skill`) và có sẵn lượt đăng tin (`recruiter_quotas`), bạn mở MySQL Workbench / DBeaver và chạy đoạn SQL chuẩn bị sau vào database `campusjob`:

```sql
USE campusjob;

-- 1. Thêm danh mục ngành nghề mẫu (bảng categories)
INSERT IGNORE INTO categories (id, name, description) VALUES
(1, 'F&B / Phục vụ', 'Pha chế, phục vụ bàn, thu ngân tại quán cafe, nhà hàng'),
(2, 'Gia sư / Trợ giảng', 'Dạy kèm, trợ giảng trung tâm ngoại ngữ, luyện thi'),
(3, 'Sự kiện / PG-PB', 'Hỗ trợ tổ chức sự kiện, hội thảo tại khuôn viên trường'),
(4, 'IT / Thiết kế / Content', 'Thực tập lập trình, thiết kế đồ họa, viết bài fanpage');

-- 3. Cấp sẵn 10 lượt đăng tin Thường và 5 lượt đăng tin Gấp cho mọi Recruiter đang có trong DB để test
INSERT INTO recruiter_quotas (recruiter_id, normal_posts_remaining, urgent_posts_remaining)
SELECT id, 10, 5
FROM recruiter
ON DUPLICATE KEY UPDATE
    normal_posts_remaining = 10,
    urgent_posts_remaining = 5;
```

---

## 🚀 CHẶNG 1: API Tạo Tin Tuyển Dụng Kèm Nhiều Ca Làm (`POST /api/jobs`)

Với tin định kỳ (`RecurringParttime`), mỗi nhóm ca gửi `DaysOfWeek` dưới dạng chuỗi chứa mảng JSON không rỗng, ví dụ `"[1,3,5]"`. Mỗi phần tử phải là số nguyên từ `1` (Thứ Hai) đến `7` (Chủ Nhật). Quy tắc dùng chung cho tạo và sửa tin trả `400 Bad Request` tại `RecurringShifts` nếu một nhóm ca không hợp lệ. Có thể kiểm tra bằng các giá trị `"[]"`, `"invalid"` và `"[9]"`.

### 🧠 1. Hiểu luồng logic của API Tạo tin tuyển dụng (UC-53 & UC-50)

Khi một Recruiter đã đăng nhập điền form Tạo tin tuyển dụng (gồm thông tin công việc + danh sách các ca làm việc + yêu cầu + tiêu chí AI) và bấm **Lưu nháp** hoặc **Đăng tin**, chuyện gì diễn ra?

```mermaid
sequenceDiagram
    participant Client as Recruiter (Swagger/React)
    participant Controller as JobsController
    participant Handler as CreateJobPostingHandler
    participant Validator as CreateJobPostingValidator
    participant Geo as ILocationService
    participant JobRepo as IJobRepository
    participant RecRepo as IRecruiterRepository
    participant UoW as IUnitOfWork (MySQL Transaction)

    Client->>Controller: POST /api/jobs (Bearer Token + CreateJobPostingRequest)
    Controller->>Handler: HandleAsync(command)
    Handler->>Handler: 1. Kiểm tra ICurrentUser (đã đăng nhập & lấy RecruiterId)
    Handler->>Validator: 2. Validate Title, Address, Shifts (StartTime != EndTime, 1h <= Duration <= 12h, hỗ trợ ca đêm/ca qua đêm, Vacancies > 0, không trùng giờ), Criteria...
    Handler->>JobRepo: 3. Kiểm tra CategoryId có tồn tại?
    alt Không gửi Latitude/Longitude
        Handler->>Geo: 4. GeocodeAddressAsync(Address) -> lấy (Lat, Lng)
    end
    Handler->>UoW: 5. BeginTransactionAsync()
    alt PublishNow == true (Đăng tin ngay)
        Handler->>RecRepo: 6a. Kiểm tra Quota (Urgent hoặc Normal >= 1)
        Handler->>RecRepo: 6b. Trừ 1 Quota của Recruiter
    end
    Handler->>JobRepo: 7. Tạo Entity Job (kèm JobTimeSlots và JobCandidateCriteria)
    Handler->>UoW: 8. SaveChangesAsync() (Để MySQL sinh ra job.Id tự tăng)
    alt PublishNow == true
        Handler->>RecRepo: 9. Ghi RecruiterQuotaLedger (JobId = job.Id, QuantityChange = -1, Reason = JOB_POSTED)
    end
    Handler->>UoW: 10. CommitTransactionAsync()
    Handler-->>Controller: Trả về Result<long> (JobId vừa tạo)
    Controller-->>Client: 201 Created (kèm JobId)
```

> [!TIP]
> **Tại sao ở Bước 8 phải `SaveChangesAsync()` trước khi ghi `RecruiterQuotaLedger` ở Bước 9?**
> Vì cột `id` của bảng `jobs` là `BIGINT AUTO_INCREMENT`. Phải lưu `Job` xuống DB trong Transaction trước thì EF Core mới lấy được `job.Id` thật để gán vào `RecruiterQuotaLedger.JobId`. Nhờ cả Bước 6, 7, 8, 9 đều nằm trong `BeginTransactionAsync()` $\rightarrow$ `CommitTransactionAsync()`, nếu bất kỳ bước nào lỗi thì toàn bộ sẽ `RollbackTransactionAsync()` an toàn 100%!

---

### 💻 2. Các bước code cho Chặng 1

#### Bước 1.1: Bổ sung mã lỗi cho Quản lý Tin tuyển dụng vào `ErrorCode.cs`
Mở file `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs` và cập nhật các mã lỗi chuẩn theo đúng quy hoạch dải mã lỗi phân hệ (`04` - Jobs, `05` - Quota, `08` - Geocoding):

```csharp
    // =========================================================================
    // 04 — Jobs Discovery & Management Error Codes (4000 - 4999)
    // =========================================================================
    public static readonly ErrorCode JobNotFound =
        new(4001, "The job posting was not found.", ErrorType.NotFound);

    public static readonly ErrorCode JobForbidden =
        new(4002, "You do not have permission to modify this job posting.", ErrorType.Forbidden);

    public static readonly ErrorCode JobShiftNotFound =
        new(4003, "The specified work shift does not belong to this job posting.", ErrorType.NotFound);

    public static readonly ErrorCode CategoryNotFound =
        new(4004, "The selected category does not exist.", ErrorType.Validation);

    public static readonly ErrorCode JobStatusNotEditable =
        new(4006, "Closed or expired job postings cannot be edited.", ErrorType.Validation);

    public static readonly ErrorCode AppliedShiftCannotBeDeleted =
        new(4007, "Cannot delete a work shift that already has candidate applications.", ErrorType.Conflict);

    public static readonly ErrorCode AppliedShiftTimeCannotBeChanged =
        new(4008, "Cannot change the work date, start time, or end time of a shift that already has candidate applications.", ErrorType.Conflict);

    public static readonly ErrorCode ShiftVacanciesBelowReservedCount =
        new(4009, "Shift vacancies cannot be reduced below the number of confirmed or active offered candidates.", ErrorType.Conflict);

    public static readonly ErrorCode AppliedJobCriteriaCannotBeModified =
        new(4010, "Custom AI screening criteria cannot be altered or removed once applications have been submitted.", ErrorType.Conflict);

    public static readonly ErrorCode CannotUnhideRejectedJob =
        new(4011, "Cannot unhide a job posting that was rejected by AI or Manager moderation.", ErrorType.Validation);

    public static readonly ErrorCode AppliedJobCannotBeModified =
        new(4020, "Cannot edit this job posting because candidates have already applied. You can close the job or create a new posting instead.", ErrorType.Conflict);

    public static readonly ErrorCode AppliedJobCoreTermsCannotBeModified =
        new(4023, "Cannot modify core job terms (category, salary, location, deadlines, vacancies, or shifts) after candidates have applied. Only title, description, and requirements can be updated.", ErrorType.Conflict);

    // =========================================================================
    // 05 — Payments, Packages & Posting Quota Error Codes (5000 - 5999)
    // =========================================================================
    public static readonly ErrorCode RecruiterProfileNotFound =
        new(5001, "Recruiter profile not found.", ErrorType.NotFound);

    public static readonly ErrorCode InsufficientNormalQuota =
        new(5002, "You do not have enough NORMAL posting quota. Please purchase a posting package or save as draft.", ErrorType.Validation);

    public static readonly ErrorCode InsufficientUrgentQuota =
        new(5003, "You do not have enough Urgent posting quota. Please purchase a posting package or save as draft.", ErrorType.Validation);

    // =========================================================================
    // 08 — Locations, Geocoding & External Services Error Codes (8000 - 8999)
    // =========================================================================
    public static readonly ErrorCode GeocodingFailed =
        new(8001, "Could not determine the location coordinates for the provided address.", ErrorType.Validation);
```

---

#### Bước 1.2: Mở rộng `IJobRepository` và `JobRepository` (Thêm hàm kiểm tra Category)
Khi tạo tin tuyển dụng, ta cần kiểm tra `CategoryId` có tồn tại trong bảng `categories` không.

1. Mở file `src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs` và cập nhật:
```csharp
// File: src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobRepository
{
    Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task AddAsync(Job job, CancellationToken cancellationToken = default);
    Task UpdateAsync(Job job, CancellationToken cancellationToken = default);

    // --- Thêm cho Chặng 1 (Create Job Posting) ---
    Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default);
}
```

2. Mở file `src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs` và thêm hàm thực thi vào cuối class `JobRepository`:
```csharp
    // --- Thêm vào cuối class JobRepository ---
    public async Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories.AnyAsync(c => c.Id == categoryId, cancellationToken);
    }
```

---

#### Bước 1.3: Tạo Input DTOs và `CreateJobPostingCommand.cs` (Chuẩn Hybrid Record)
Theo chuẩn thiết kế hiện đại và tối ưu hóa tính bất biến (Immutability), toàn bộ Command và DTO trong module Job được áp dụng **Quy tắc Hybrid Record**:
- **Dưới 5 trường** (Input con, Sub-DTO, Value Object): Dùng **Positional `record(...)`** ngắn gọn, an toàn.
- **Từ 5 trường trở lên** (Command, DTO chi tiết): Dùng **`record { get; init; }`** với Named Properties để chống nhầm thứ tự tham số và hỗ trợ `with` expression khi viết Unit Test.

1. Tạo thư mục `src/CampusJob.Application/Features/Jobs/DTOs/` và tạo file `JobPostingInputs.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/DTOs/JobPostingInputs.cs
using CampusJob.Domain.Enums;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record CreateJobShiftInput(
    DateOnly WorkDate = default,
    TimeSpan StartTime = default,
    TimeSpan EndTime = default,
    int Vacancies = 0
);

public record CreateJobCriterionInput(
    string CriterionName = "",
    string CriterionValue = "",
    bool IsRequired = false
);
```

2. Trong thư mục `src/CampusJob.Application/Features/Jobs/Commands/CreateJobPosting/`, bạn mở (hoặc tạo) file `CreateJobPostingCommand.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/CreateJobPosting/CreateJobPostingCommand.cs
using CampusJob.Application.Features.Jobs.DTOs;

namespace CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;

public record CreateJobPostingCommand
{
    public int CategoryId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Requirements { get; init; }
    public bool Urgent { get; init; } = false;
    public string Address { get; init; } = string.Empty;
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public decimal? Salary { get; init; }
    public DateTime? ExpiredAtUtc { get; init; }
    public bool PublishNow { get; init; }

    public List<CreateJobShiftInput> Shifts { get; init; } = new();
    public List<CreateJobCriterionInput> CandidateCriteria { get; init; } = new();
}
```

> 💡 **Giải thích ưu điểm của quy tắc Hybrid Record:**
> - **Tính bất biến (Immutability)**: Ngăn chặn dữ liệu đầu vào của Command bị thay đổi ngoài ý muốn khi đi qua Pipeline Middleware, Validator hoặc Handler.
> - **Cú pháp `with` cực tiện cho Unit Test**: Dễ dàng clone và override từng thuộc tính kiểm thử mà không cần viết lại toàn bộ object (`var cmd = CreateValidCommand() with { Title = "" };`).
> - **Chống lỗi nhầm vị trí**: Các object lớn (>5 trường) dùng Named Properties `{ get; init; }` giúp code tường minh, không lo truyền nhầm vị trí tham số.
> - **Ý nghĩa các trường:**
>   - `PublishNow`: Nếu `false` $\rightarrow$ Lưu nháp (`Status = DRAFT`, không tốn quota). Nếu `true` $\rightarrow$ Xuất bản (`Status = OPEN`, trừ 1 quota tương ứng với `Urgent`, đặt `AiModerationStatus = PENDING`).
>   - `Shifts`: Danh sách các ca làm việc (`WorkDate`, `StartTime`, `EndTime`, `Vacancies`). Mỗi ca có số lượng tuyển `Vacancies` riêng biệt (SRS 7.2).
>   - `Latitude` / `Longitude`: Cho phép Frontend gửi tọa độ người dùng ghim trên bản đồ. Nếu người dùng chỉ nhập `Address`, Backend sẽ tự động gọi `ILocationService.GeocodeAddressAsync` để lấy tọa độ.

---

#### Bước 1.4: Xây dựng Bộ quy tắc kiểm thực dùng chung `JobPostingValidationRules.cs` và `CreateJobPostingValidator.cs`

Để tuân thủ nguyên tắc **DRY (Don't Repeat Yourself)** và đảm bảo tính nhất quán tuyệt đối giữa Tạo tin (`Create`) và Chỉnh sửa tin (`Update`), toàn bộ quy tắc kiểm thực số liệu (độ dài ký tự, mức lương nguyên số, thời lượng ca 1-12h, số lượng tuyển 1-100, chống giao nhau ca làm việc, tọa độ GPS) được gom vào **`JobPostingValidationRules.cs`**. Khi đó, `CreateJobPostingValidator.cs` đóng vai trò bộ điều phối (Orchestrator) gọn gàng.

1. File quy tắc dùng chung `src/CampusJob.Application/Features/Jobs/JobPostingValidationRules.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/JobPostingValidationRules.cs
using System;
using System.Collections.Generic;
using System.Linq;
using CampusJob.Application.Features.Jobs.DTOs;

namespace CampusJob.Application.Features.Jobs;

public static class JobPostingValidationRules
{
    public const int MinTitleLength = 5;
    public const int MaxTitleLength = 150;

    public const int MinDescriptionLength = 10;
    public const int MaxDescriptionLength = 2000;

    public const int MaxRequirementsLength = 2000;

    public const int MinAddressLength = 5;
    public const int MaxAddressLength = 255;

    public const decimal MinSalary = 10_000m;
    public const decimal MaxSalary = 100_000_000m;

    public static readonly TimeSpan MinShiftDuration = ShiftTimeRules.MinShiftDuration;
    public static readonly TimeSpan MaxShiftDuration = ShiftTimeRules.MaxShiftDuration; // 10 hours

    public const int MinShiftVacancies = 1;
    public const int MaxShiftVacancies = 20;
    public const int MaxShiftsPerJob = 10;
    public const int MaxRecurringShiftsPerJob = 10;

    public static void ValidateCoreFields(
        string? title,
        string? description,
        string? requirements,
        string? address,
        decimal? salary,
        double? latitude,
        double? longitude,
        Dictionary<string, string[]> errors)
    {
        // Tieu de
        if (string.IsNullOrWhiteSpace(title))
        {
            errors["Title"] = ["Job title is required."];
        }
        else
        {
            var trimmedTitle = title.Trim();
            if (trimmedTitle.Length < MinTitleLength)
                errors["Title"] = [$"Job title must be at least {MinTitleLength} characters."];
            else if (trimmedTitle.Length > MaxTitleLength)
                errors["Title"] = [$"Job title cannot exceed {MaxTitleLength} characters."];
        }

        // Mo ta cong viec
        if (string.IsNullOrWhiteSpace(description))
        {
            errors["Description"] = ["Job description is required."];
        }
        else
        {
            var trimmedDesc = description.Trim();
            if (trimmedDesc.Length < MinDescriptionLength)
                errors["Description"] = [$"Job description must be at least {MinDescriptionLength} characters."];
            else if (trimmedDesc.Length > MaxDescriptionLength)
                errors["Description"] = [$"Job description cannot exceed {MaxDescriptionLength} characters."];
        }

        // Yeu cau cong viec (tuy chon, toi da 2000 ky tu)
        if (!string.IsNullOrWhiteSpace(requirements) && requirements.Trim().Length > MaxRequirementsLength)
        {
            errors["Requirements"] = [$"Requirements cannot exceed {MaxRequirementsLength} characters."];
        }

        // Dia chi lam viec
        if (string.IsNullOrWhiteSpace(address))
        {
            errors["Address"] = ["Workplace address is required."];
        }
        else
        {
            var trimmedAddress = address.Trim();
            if (trimmedAddress.Length < MinAddressLength)
                errors["Address"] = [$"Workplace address must be at least {MinAddressLength} characters."];
            else if (trimmedAddress.Length > MaxAddressLength)
                errors["Address"] = [$"Workplace address cannot exceed {MaxAddressLength} characters."];
        }

        // Muc luong (neu nhap: 10.000 - 100.000.000 VND/gio, so nguyen)
        if (salary.HasValue)
        {
            if (decimal.Truncate(salary.Value) != salary.Value)
            {
                errors["Salary"] = ["Salary must be a whole integer amount without decimals."];
            }
            else if (salary.Value < MinSalary || salary.Value > MaxSalary)
            {
                errors["Salary"] = [$"Salary must be between {MinSalary:N0} and {MaxSalary:N0} VNĐ/hour."];
            }
        }

        // Toa do GPS (cung co hoac cung rong)
        if (latitude.HasValue != longitude.HasValue)
        {
            errors["Location"] = ["Both Latitude and Longitude must be provided together, or both omitted."];
        }
        else if (latitude.HasValue && longitude.HasValue)
        {
            if (latitude.Value is < -90 or > 90)
                errors["Latitude"] = ["Latitude must be between -90 and 90."];
            if (longitude.Value is < -180 or > 180)
                errors["Longitude"] = ["Longitude must be between -180 and 180."];
        }
    }

    public static void ValidateShifts<TShift>(
        IReadOnlyList<TShift>? shifts,
        bool isCreate,
        Dictionary<string, string[]> errors) where TShift : IJobShiftInput
    {
        if (shifts is null || shifts.Count == 0)
        {
            errors["Shifts"] = ["At least one work shift (job_time_slot) is required."];
            return;
        }

        if (shifts.Count > MaxShiftsPerJob)
        {
            errors["Shifts"] = [$"A job posting cannot contain more than {MaxShiftsPerJob} work shifts."];
            return;
        }

        var shiftErrors = new List<string>();
        var nowUtc = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(nowUtc);

        // Kiem tra duplicate Id neu co
        var duplicateShiftIds = shifts
            .Where(s => s.Id.HasValue)
            .GroupBy(s => s.Id!.Value)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicateShiftIds.Count > 0)
            shiftErrors.Add($"Duplicate shift Id(s) in request: {string.Join(", ", duplicateShiftIds)}.");

        for (int i = 0; i < shifts.Count; i++)
        {
            var shift = shifts[i];

            // Ca moi khong duoc o qua khu
            if ((isCreate || !shift.Id.HasValue) && shift.WorkDate < today)
                shiftErrors.Add($"Shift #{i + 1}: WorkDate ({shift.WorkDate:yyyy-MM-dd}) cannot be in the past.");

            if (!ShiftTimeRules.IsValidTimeBounds(shift.StartTime, shift.EndTime))
            {
                shiftErrors.Add($"Shift #{i + 1}: StartTime ({shift.StartTime}) and EndTime ({shift.EndTime}) must be valid times within 00:00-24:00 and cannot be identical.");
            }
            else
            {
                var duration = ShiftTimeRules.GetShiftDuration(shift.StartTime, shift.EndTime);
                if (duration < MinShiftDuration)
                    shiftErrors.Add($"Shift #{i + 1}: Shift duration must be at least 1 hour ({duration.TotalMinutes} minutes provided).");
                else if (duration > MaxShiftDuration)
                    shiftErrors.Add($"Shift #{i + 1}: Shift duration cannot exceed {MaxShiftDuration.TotalHours:0} hours ({duration.TotalHours:0.#} hours provided).");
            }

            if (shift.Vacancies < MinShiftVacancies || shift.Vacancies > MaxShiftVacancies)
                shiftErrors.Add($"Shift #{i + 1}: Vacancies must be an integer between {MinShiftVacancies} and {MaxShiftVacancies}.");
        }

        // Kiem tra cac ca khong duoc giao nhau (bao gom ca truong hop ca qua dem ngay D tran sang sang ngay D + 1)
        var validTimedShifts = shifts
            .Select((s, index) => new
            {
                Shift = s,
                Index = index + 1,
                IsTimeValid = s.WorkDate != DateOnly.MinValue
                              && ShiftTimeRules.IsValidTimeBounds(s.StartTime, s.EndTime)
            })
            .Where(x => x.IsTimeValid)
            .Select(x =>
            {
                var (startUtc, endUtc) = VietnamTimeHelper.GetShiftIntervalUtc(x.Shift.WorkDate, x.Shift.StartTime, x.Shift.EndTime);
                return new
                {
                    x.Shift,
                    x.Index,
                    StartUtc = startUtc,
                    EndUtc = endUtc
                };
            })
            .OrderBy(x => x.StartUtc)
            .ThenBy(x => x.EndUtc)
            .ToList();

        for (int i = 0; i < validTimedShifts.Count; i++)
        {
            for (int j = i + 1; j < validTimedShifts.Count; j++)
            {
                var current = validTimedShifts[i];
                var next = validTimedShifts[j];

                if (next.StartUtc >= current.EndUtc)
                    break;

                if (current.StartUtc < next.EndUtc && next.StartUtc < current.EndUtc)
                {
                    var currentNextDay = ShiftTimeRules.IsOvernightShift(current.Shift.StartTime, current.Shift.EndTime) ? " (+1d)" : "";
                    var nextNextDay = ShiftTimeRules.IsOvernightShift(next.Shift.StartTime, next.Shift.EndTime) ? " (+1d)" : "";
                    shiftErrors.Add(
                        $"Shift #{current.Index} and Shift #{next.Index} on {current.Shift.WorkDate:yyyy-MM-dd} overlap ({current.Shift.StartTime:hh\\:mm}-{current.Shift.EndTime:hh\\:mm}{currentNextDay} vs {next.Shift.WorkDate:yyyy-MM-dd} {next.Shift.StartTime:hh\\:mm}-{next.Shift.EndTime:hh\\:mm}{nextNextDay}).");
                }
            }
        }

        if (shiftErrors.Count > 0)
            errors["Shifts"] = shiftErrors.ToArray();
    }

    public static void ValidateDeadline<TShift>(
        DateTime? expiredAtUtc,
        IReadOnlyList<TShift>? shifts,
        Dictionary<string, string[]> errors) where TShift : IJobShiftInput
    {
        if (!expiredAtUtc.HasValue)
            return;

        var nowUtc = DateTime.UtcNow;
        if (expiredAtUtc.Value <= nowUtc)
        {
            errors["ExpiredAtUtc"] = ["Job expiration time must be in the future."];
            return;
        }
    }
}
```

2. File điều phối `src/CampusJob.Application/Features/Jobs/Commands/CreateJobPosting/CreateJobPostingValidator.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/CreateJobPosting/CreateJobPostingValidator.cs
using System.Collections.Generic;
using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;

public class CreateJobPostingValidator
{
    public void Validate(CreateJobPostingCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        if (command.CategoryId <= 0)
            errors["CategoryId"] = ["A valid CategoryID greater than 0 is required."];

        JobPostingValidationRules.ValidateCoreFields(
            command.Title,
            command.Description,
            command.Requirements,
            command.Address,
            command.Salary,
            command.Latitude,
            command.Longitude,
            errors);

        JobPostingValidationRules.ValidateShifts(command.Shifts, isCreate: true, errors);
        JobPostingValidationRules.ValidateDeadline(command.ExpiredAtUtc, command.Shifts, errors);
        JobCriteriaValidationRules.ValidateCriteria(command.CandidateCriteria, errors);

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
```

---

#### Bước 1.5: Tạo `CreateJobPostingHandler.cs`
Tạo file `src/CampusJob.Application/Features/Jobs/Commands/CreateJobPosting/CreateJobPostingHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/CreateJobPosting/CreateJobPostingHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;

public class CreateJobPostingHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly ILocationService _locationService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly CreateJobPostingValidator _validator;

    public CreateJobPostingHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IRecruiterRepository recruiterRepository,
        ILocationService locationService,
        IUnitOfWork unitOfWork,
        CreateJobPostingValidator validator)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _recruiterRepository = recruiterRepository;
        _locationService = locationService;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Result<long>> HandleAsync(
        CreateJobPostingCommand command,
        CancellationToken cancellationToken = default)
    {
        // 1. Xác thực người dùng hiện tại là Recruiter
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 2. Validate dữ liệu đầu vào
        _validator.Validate(command);

        // 3. Kiểm tra hồ sơ Recruiter có tồn tại không
        var recruiterExists = await _recruiterRepository.ExistsAsync(recruiterId, cancellationToken);
        if (!recruiterExists)
            throw new AppException(ErrorCode.RecruiterProfileNotFound);

        // 4. Kiểm tra CategoryId có tồn tại trong DB không
        var categoryExists = await _jobRepository.CategoryExistsAsync(command.CategoryId, cancellationToken);
        if (!categoryExists)
            throw new AppException(ErrorCode.CategoryNotFound);

        // 5. Xác định tọa độ địa lý (Point SRID 4326: X = Longitude, Y = Latitude)
        double latitude;
        double longitude;
        if (command.Latitude.HasValue && command.Longitude.HasValue)
        {
            latitude = command.Latitude.Value;
            longitude = command.Longitude.Value;
        }
        else
        {
            var geocoded = await _locationService.GeocodeAddressAsync(command.Address.Trim(), cancellationToken);
            if (geocoded is null)
                throw new AppException(ErrorCode.GeocodingFailed);

            latitude = geocoded.Value.Latitude;
            longitude = geocoded.Value.Longitude;
        }

        var locationPoint = new Point(longitude, latitude) { SRID = 4326 };

        // 6. Mở Transaction để đảm bảo tạo Job + Shifts + Skills + Criteria + Trừ Quota nguyên tử (SDD IV.5.3)
        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            if (command.PublishNow)
            {
                var quota = await _recruiterRepository.GetQuotaByRecruiterIdAsync(recruiterId, cancellationToken);
                if (command.Urgent)
                {
                    if (quota is null || quota.UrgentPostsRemaining < 1)
                        throw new AppException(ErrorCode.InsufficientUrgentQuota);

                    quota.UrgentPostsRemaining -= 1;
                    await _recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);
                }
                else
                {
                    if (quota is null || quota.NormalPostsRemaining < 1)
                        throw new AppException(ErrorCode.InsufficientNormalQuota);

                    quota.NormalPostsRemaining -= 1;
                    await _recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);
                }
            }

            var nowUtc = DateTime.UtcNow;
            var job = new Job
            {
                RecruiterId = recruiterId,
                CategoryId = command.CategoryId,
                Title = command.Title.Trim(),
                Description = command.Description.Trim(),
                Requirements = string.IsNullOrWhiteSpace(command.Requirements) ? null : command.Requirements.Trim(),
                Urgent = command.Urgent,
                Address = command.Address.Trim(),
                Location = locationPoint,
                Salary = command.Salary,
                Status = command.PublishNow ? JobStatus.Open : JobStatus.Draft,
                IsHidden = false,
                AiModerationStatus = JobAiModerationStatus.Pending,
                ManagerModerationStatus = JobManagerModerationStatus.NotRequired,
                CreatedAtUtc = nowUtc,
                ExpiredAtUtc = command.ExpiredAtUtc,
                JobTimeSlots = command.Shifts.Select(s => new JobTimeSlot
                {
                    WorkDate = s.WorkDate,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    Vacancies = s.Vacancies
                }).ToList(),
                JobCandidateCriteria = command.CandidateCriteria?.Select(c => new JobCandidateCriterion
                {
                    CriterionName = c.CriterionName.Trim(),
                    CriterionValue = c.CriterionValue.Trim(),
                    IsRequired = c.IsRequired
                }).ToList() ?? new List<JobCandidateCriterion>()
            };

            await _jobRepository.AddAsync(job, cancellationToken);

            // Lưu xuống DB để nhận được job.Id (AUTO_INCREMENT)
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Nếu PublishNow == true, ghi bút toán âm (-1) vào sổ cái RecruiterQuotaLedger gắn với job.Id vừa sinh
            if (command.PublishNow)
            {
                var ledgerEntry = new RecruiterQuotaLedger
                {
                    RecruiterId = recruiterId,
                    JobId = job.Id,
                    QuotaType = command.Urgent
                        ? RecruiterQuotaLedgerQuotaType.Urgent
                        : RecruiterQuotaLedgerQuotaType.Normal,
                    QuantityChange = -1,
                    Reason = RecruiterQuotaLedgerReason.JobPosted,
                    CreatedAtUtc = nowUtc
                };

                await _recruiterRepository.AddQuotaLedgerAsync(ledgerEntry, cancellationToken);
            }

            // Commit toàn bộ Transaction (EfUnitOfWork sẽ tự động SaveChangesAsync lần nữa trước khi Commit)
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return Result<long>.Success(job.Id);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
```

---

#### Bước 1.6: Đăng ký DI và gắn Endpoint `POST /api/jobs` vào `JobsController`

1. Mở file `src/CampusJob.Application/DependencyInjection.cs`:
   - Thêm `using CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;` ở đầu file.
   - Thêm vào bên trong hàm `AddApplication`:
```csharp
        // Jobs (08 — Job Posting Management)
        services.AddScoped<CreateJobPostingValidator>();
        services.AddScoped<CreateJobPostingHandler>();
```

2. Mở file `src/CampusJob.Api/Controllers/JobsController.cs` và cập nhật endpoint `POST /api/jobs`:
```csharp
// File: src/CampusJob.Api/Controllers/JobsController.cs
using CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class JobsController : ControllerBase
{
    private readonly CreateJobPostingHandler _createJobPostingHandler;

    public JobsController(CreateJobPostingHandler createJobPostingHandler)
    {
        _createJobPostingHandler = createJobPostingHandler;
    }

    /// <summary>
    /// UC-53 & UC-50: Recruiter tạo tin tuyển dụng mới kèm nhiều ca làm việc, yêu cầu và tiêu chí AI.
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateJob(
        [FromBody] CreateJobPostingCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _createJobPostingHandler.HandleAsync(command, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, new
        {
            JobId = result.Value,
            Status = command.PublishNow ? "OPEN" : "DRAFT",
            AiModerationStatus = "PENDING",
            Message = command.PublishNow
                ? "Job posting created and submitted for AI moderation. 1 posting quota was deducted."
                : "Job posting saved as draft. No posting quota was consumed."
        });
    }
}
```

---

### 🧪 3. Chạy thử ngay Chặng 1 trên Swagger!

1. Chạy lệnh:
```bash
dotnet run --project src/CampusJob.API/CampusJob.API.csproj
```
2. Đăng nhập bằng tài khoản **Recruiter** qua `POST /api/auth/login`, copy `accessToken` dán vào nút **Authorize** (`Bearer <token>`) trên Swagger.
3. Gọi thử `POST /api/jobs` với JSON mẫu sau:
```json
{
  "categoryId": 1,
  "title": "Nhân viên Pha chế & Phục vụ Part-time (Khu vực ĐH FPT)",
  "description": "Pha chế đồ uống theo công thức có sẵn, phục vụ khách tại quầy và giữ vệ sinh khu vực làm việc.",
  "requirements": "Nhanh nhẹn, trung thực, ưu tiên sinh viên có thể làm ca sáng hoặc tối.",
  "urgent": false,
  "address": "Khu Công Nghệ Cao Hòa Lạc, Thạch Thất, Hà Nội",
  "latitude": 21.0124,
  "longitude": 105.5253,
  "salary": 28000,
  "expiredAtUtc": "2026-12-31T17:00:00Z",
  "publishNow": true,
  "shifts": [
    {
      "workDate": "2026-11-15",
      "startTime": "07:30:00",
      "endTime": "11:30:00",
      "vacancies": 3
    },
    {
      "workDate": "2026-11-15",
      "startTime": "13:30:00",
      "endTime": "17:30:00",
      "vacancies": 2
    }
  ],
  "candidateCriteria": [
    {
      "criterionName": "Kinh nghiệm pha chế",
      "criterionValue": "Tối thiểu 3 tháng làm tại quán cafe hoặc trà sữa",
      "isRequired": true
    },
    {
      "criterionName": "Tiếng Anh giao tiếp",
      "criterionValue": "Giao tiếp cơ bản với khách nước ngoài",
      "isRequired": false
    }
  ]
}
```
4. **Kiểm tra kết quả:**
   - Nhận về `201 Created` kèm `jobId: 1`.
   - Kiểm tra API `GET /api/recruiters/{recruiterId}/quota`: thấy `normalPostsRemaining` giảm từ `10` xuống `9`!
   - Kiểm tra API `GET /api/recruiters/{recruiterId}/quota/history`: thấy có 1 dòng lịch sử `-1 (JOB_POSTED)` gắn đúng `jobId = 1`!
   - Thử sửa `"startTime": "10:00:00"` ở ca thứ 2 (để giao với ca 1 `07:30 - 11:30`) rồi bấm Execute: thấy hệ thống chặn ngay với lỗi `400 Validation Failed` báo trùng giờ!

---

## 📋 CHẶNG 2: API Xem Danh Sách Tin Tuyển Dụng Của Recruiter (`GET /api/jobs/my-jobs`)

**Bộ lọc kiểm duyệt:** `moderationFilter` nhận `Pending`, `Approved`, `ChangesRequested` hoặc `Rejected`. Dùng `publicOnly=true` cho tab Đang tuyển. Backend áp dụng bộ lọc trước khi tính tổng và phân trang. Web hiển thị lỗi tải và cho thử lại nếu request thất bại.

### 🧠 1. Hiểu luồng logic của API Xem danh sách tin đăng (UC-52 & UC-55, SRS 7.1)
Trên màn hình **Manage Job Postings (SRS 7.1)**, Recruiter cần:
- Chỉ nhìn thấy các tin tuyển dụng **thuộc quyền sở hữu của chính mình** (`RecruiterId == currentUser.UserId`).
- Tìm kiếm theo từ khóa (`Keyword` trong `Title`), lọc theo trạng thái `Status` (`DRAFT`, `OPEN`, `CLOSED`, `EXPIRED`), lọc theo trạng thái ẩn/hiện (`IsHidden`), hoặc lọc theo trạng thái kiểm duyệt AI (`AiModerationStatus`).
- Xem các con số tổng hợp nhanh trên từng dòng:
  - Tổng số ca làm việc (`TotalShifts`)
  - Tổng số lượng cần tuyển của tất cả các ca (`TotalVacancies`)
  - Tổng số đơn ứng tuyển đã nộp vào tin đó (`TotalApplications`)
- Phân trang (`PageNumber`, `PageSize`) bằng lớp `PaginatedResult<T>` có sẵn của hệ thống.

---

### 💻 2. Các bước code cho Chặng 2

#### Bước 2.1: Tạo DTO `RecruiterJobSummaryDto.cs`
Tạo thư mục `src/CampusJob.Application/Features/Jobs/DTOs/` và tạo file `RecruiterJobSummaryDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/DTOs/RecruiterJobSummaryDto.cs
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record RecruiterJobSummaryDto
{
    public long Id { get; init; }
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public bool Urgent { get; init; }
    public string Address { get; init; } = string.Empty;
    public decimal? Salary { get; init; }
    public JobStatus Status { get; init; }
    public bool IsHidden { get; init; }
    public JobAiModerationStatus AiModerationStatus { get; init; }
    public JobManagerModerationStatus ManagerModerationStatus { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime? ExpiredAtUtc { get; init; }
    public int TotalShifts { get; init; }
    public int TotalVacancies { get; init; }
    public int TotalApplications { get; init; }
}
```

---

#### Bước 2.2: Bổ sung hàm truy vấn phân trang cho Recruiter vào `IJobRepository` và `JobRepository`

1. Mở `src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs`, thêm `using CampusJob.Domain.Enums;` (đã có) và khai báo thêm hàm `GetRecruiterJobsPagedAsync`:
```csharp
    // --- Thêm cho Chặng 2 (View Recruiter's Job Postings) ---
    Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(
        string recruiterId,
        string? keyword,
        JobStatus? status,
        bool? isHidden,
        JobAiModerationStatus? aiModerationStatus,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);
```

2. Mở `src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs` và thêm cài đặt hàm `GetRecruiterJobsPagedAsync`:
```csharp
    // --- Thêm cho Chặng 2 (View Recruiter's Job Postings) ---
    public async Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(
        string recruiterId,
        string? keyword,
        JobStatus? status,
        bool? isHidden,
        JobAiModerationStatus? aiModerationStatus,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Jobs
            .AsNoTracking()
            .Include(j => j.Category)
            .Include(j => j.JobTimeSlots)
            .Include(j => j.Applications)
            .Where(j => j.RecruiterId == recruiterId);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var normalizedKeyword = keyword.Trim();
            query = query.Where(j => j.Title.Contains(normalizedKeyword));
        }

        if (status.HasValue)
        {
            query = query.Where(j => j.Status == status.Value);
        }

        if (isHidden.HasValue)
        {
            query = query.Where(j => j.IsHidden == isHidden.Value);
        }

        if (aiModerationStatus.HasValue)
        {
            query = query.Where(j => j.AiModerationStatus == aiModerationStatus.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(j => j.CreatedAtUtc)
            .ThenByDescending(j => j.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
```

> 💡 **Tại sao dùng `.AsNoTracking()` ở đây?**
> Vì đây là một **Query (Chỉ đọc dữ liệu)** trong mô hình CQRS. `.AsNoTracking()` bảo EF Core không cần tạo Snapshot theo dõi thay đổi cho từng Entity, giúp giảm bộ nhớ RAM và tăng tốc độ truy vấn danh sách đáng kể!

---

#### Bước 2.3: Tạo `GetRecruiterJobsQuery.cs` và `GetRecruiterJobsHandler.cs`
1. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterJobs/` và tạo file `GetRecruiterJobsQuery.cs` (áp dụng `public record` với `{ get; init; }` bảo toàn tính bất biến và hỗ trợ model binding `[FromQuery]` chuẩn mực):
```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterJobs/GetRecruiterJobsQuery.cs
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs;

public record GetRecruiterJobsQuery
{
    public string? Keyword { get; init; }
    public JobStatus? Status { get; init; }
    public bool? IsHidden { get; init; }
    public JobAiModerationStatus? AiModerationStatus { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}
```

2. Tạo file `src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterJobs/GetRecruiterJobsHandler.cs`:
```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterJobs/GetRecruiterJobsHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs;

public class GetRecruiterJobsHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;

    public GetRecruiterJobsHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
    }

    public async Task<Result<PaginatedResult<RecruiterJobSummaryDto>>> HandleAsync(
        GetRecruiterJobsQuery query,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
        var pageSize = query.PageSize switch
        {
            < 1 => 10,
            > 50 => 50,
            _ => query.PageSize
        };

        var (jobs, totalCount) = await _jobRepository.GetRecruiterJobsPagedAsync(
            recruiterId,
            query.Keyword,
            query.Status,
            query.IsHidden,
            query.AiModerationStatus,
            pageNumber,
            pageSize,
            cancellationToken);

        var dtos = jobs.Select(j => new RecruiterJobSummaryDto
        {
            Id = j.Id,
            CategoryId = j.CategoryId,
            CategoryName = j.Category?.Name ?? string.Empty,
            Title = j.Title,
            Urgent = j.Urgent,
            Address = j.Address,
            Salary = j.Salary,
            Status = j.Status,
            IsHidden = j.IsHidden,
            AiModerationStatus = j.AiModerationStatus,
            ManagerModerationStatus = j.ManagerModerationStatus,
            CreatedAtUtc = j.CreatedAtUtc,
            ExpiredAtUtc = j.ExpiredAtUtc,
            TotalShifts = j.JobTimeSlots.Count,
            TotalVacancies = j.JobTimeSlots.Sum(s => s.Vacancies),
            TotalApplications = j.Applications.Count
        }).ToList();

        var paginated = new PaginatedResult<RecruiterJobSummaryDto>(dtos, totalCount, pageNumber, pageSize);
        return Result<PaginatedResult<RecruiterJobSummaryDto>>.Success(paginated);
    }
}
```

---

#### Bước 2.4: Đăng ký DI và thêm Endpoint `GET /api/jobs/my-jobs` vào `JobsController`
1. Trong `src/CampusJob.Application/DependencyInjection.cs`:
   - Thêm `using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs;`
   - Đăng ký:
```csharp
        services.AddScoped<GetRecruiterJobsHandler>();
```

2. Trong `src/CampusJob.Api/Controllers/JobsController.cs`:
   - Inject thêm `GetRecruiterJobsHandler _getRecruiterJobsHandler` vào Constructor.
   - Thêm endpoint (bind thẳng `[FromQuery] GetRecruiterJobsQuery query` gọn gàng giống `UsersController` và `CommunityPostsController`):
```csharp
    /// <summary>
    /// UC-52 & UC-55: Recruiter xem danh sách các tin tuyển dụng của mình (có tìm kiếm, lọc và phân trang).
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("my-jobs")]
    [ProducesResponseType(typeof(PaginatedResult<RecruiterJobSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PaginatedResult<RecruiterJobSummaryDto>>> GetMyJobs(
        [FromQuery] GetRecruiterJobsQuery query,
        CancellationToken cancellationToken = default)
    {
        var result = await _getRecruiterJobsHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }
```
*(Nhớ thêm `using CampusJob.Application.Common.Models;`, `using CampusJob.Application.Features.Jobs.DTOs;`, `using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs;` ở đầu `JobsController.cs`).*

---

### 🧪 3. Chạy thử ngay Chặng 2 trên Swagger!
- Bấm gọi `GET /api/jobs/my-jobs?pageNumber=1&pageSize=10`.
- Bạn sẽ thấy tin tuyển dụng vừa tạo ở Chặng 1 xuất hiện cùng với `"totalShifts": 2`, `"totalVacancies": 5`, `"totalApplications": 0`, `"status": "OPEN"`, `"aiModerationStatus": "PENDING"`.

> **Cập nhật thực tế (`JobRepository.GetRecruiterJobsPagedAsync`):** Bộ lọc `status=OPEN` và `status=EXPIRED` đã được nâng cấp theo thời gian thực (`nowUtc`): tin `OPEN` có `ExpiredAtUtc <= nowUtc` được tự động loại khỏi `OPEN` và gộp vào kết quả lọc `EXPIRED`, không phụ thuộc chu kỳ quét 5 phút của `JobExpirationWorker`. Ngoài ra, tin ở trạng thái `DRAFT` được giới hạn tối đa **10 bản nháp/Recruiter** (`4024` — `DraftJobLimitReached`) và hỗ trợ xóa cứng qua `DELETE /api/jobs/{id}` (`DeleteDraftJobPostingHandler`, chỉ cho xóa tin `DRAFT`, mã `4025` — `OnlyDraftJobCanBeDeleted`).

---

## 🔍 CHẶNG 3: API Xem Chi Tiết Tin Tuyển Dụng Của Recruiter (`GET /api/jobs/{id:long}/manage`)

### 🧠 1. Hiểu luồng logic của API Xem chi tiết tin đăng (UC-56 & SDD III.1.4)
Khi Recruiter bấm vào 1 tin tuyển dụng trong danh sách để xem chi tiết hoặc nạp dữ liệu vào form Chỉnh sửa:
1. Hệ thống tải `Job` cùng với:
   - `Category`
   - `JobTimeSlots` + `Applications` của từng ca (để đếm xem mỗi ca đã có bao nhiêu ứng viên nộp đơn `TotalApplications`, bao nhiêu ứng viên đang giữ chỗ `ReservedCount` gồm `CONFIRMED` hoặc `OFFERED` còn hạn $\rightarrow$ giúp UI biết ca nào được phép xóa/sửa giờ!).
   - `JobCandidateCriteria`
   - `ModerationReason` *(Cập nhật mới)*: Khi `ManagerModerationStatus` là `ChangesRequested`/`Rejected` hoặc `AiModerationStatus` là `Flagged`/`Rejected`, `GetRecruiterJobDetailHandler` gọi thêm `_jobRepository.GetLatestModerationReasonAsync(job.Id)` để trả về lý do kiểm duyệt mới nhất trong `RecruiterJobDetailDto.ModerationReason` (để Web & Mobile hiển thị trực tiếp cho Recruiter).
2. **Kiểm tra Quyền sở hữu tài nguyên (Resource Ownership - SDD III.1.4)**:
   - Nếu `job.RecruiterId != currentUser.UserId` $\rightarrow$ ném ngay `AppException(ErrorCode.JobForbidden)` (`403 Forbidden`). Recruiter A tuyệt đối không được xem thông tin quản lý nội bộ (như `AiConfidenceScore`, `ManagerModerationStatus`, số lượng đơn từng ca) của Recruiter B!

---

### 💻 2. Các bước code cho Chặng 3

#### Bước 3.1: Tạo DTO `RecruiterJobDetailDto.cs`
Tạo file `src/CampusJob.Application/Features/Jobs/DTOs/RecruiterJobDetailDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/DTOs/RecruiterJobDetailDto.cs
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record JobTimeSlotDetailDto
{
    public long Id { get; init; }
    public DateOnly WorkDate { get; init; }
    public TimeSpan StartTime { get; init; }
    public TimeSpan EndTime { get; init; }
    public int Vacancies { get; init; }
    public int TotalApplications { get; init; }
    public int ConfirmedCount { get; init; }
    public int ActiveOfferedCount { get; init; }
    public bool HasApplications { get; init; }
}

public record JobCandidateCriterionDetailDto(
    long Id = 0,
    string CriterionName = "",
    string CriterionValue = "",
    bool IsRequired = false
);

public record RecruiterJobDetailDto
{
    public long Id { get; init; }
    public string RecruiterId { get; init; } = string.Empty;
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Requirements { get; init; }
    public bool Urgent { get; init; }
    public string Address { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public decimal? Salary { get; init; }
    public JobStatus Status { get; init; }
    public bool IsHidden { get; init; }
    public JobAiModerationStatus AiModerationStatus { get; init; }
    public decimal? AiConfidenceScore { get; init; }
    public JobManagerModerationStatus ManagerModerationStatus { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public DateTime? ExpiredAtUtc { get; init; }
    public IReadOnlyList<JobTimeSlotDetailDto> Shifts { get; init; } = Array.Empty<JobTimeSlotDetailDto>();
    public IReadOnlyList<JobCandidateCriterionDetailDto> CandidateCriteria { get; init; } = Array.Empty<JobCandidateCriterionDetailDto>();
}
```

---

#### Bước 3.2: Thêm hàm `GetWithDetailsByIdAsync` vào `IJobRepository` và `JobRepository`
1. Mở `src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs`, thêm:
```csharp
    // --- Thêm cho Chặng 3 & Chặng 4 (View Detail & Edit Job Posting) ---
    Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default);
```

2. Mở `src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs`, thêm cài đặt:
```csharp
    // --- Thêm cho Chặng 3 & Chặng 4 (View Detail & Edit Job Posting) ---
    public async Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Jobs
            .Include(j => j.Category)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(s => s.Applications)
            .Include(j => j.JobCandidateCriteria)
            .Include(j => j.Applications)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }
```

---

#### Bước 3.3: Tạo `GetRecruiterJobDetailQuery.cs` và `GetRecruiterJobDetailHandler.cs`
1. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterJobDetail/` và tạo file `GetRecruiterJobDetailQuery.cs` (áp dụng Positional Record gọn gàng):
```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterJobDetail/GetRecruiterJobDetailQuery.cs
namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;

public record GetRecruiterJobDetailQuery(long JobId = 0);
```

2. Tạo file `src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterJobDetail/GetRecruiterJobDetailHandler.cs`:
```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterJobDetail/GetRecruiterJobDetailHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;

public class GetRecruiterJobDetailHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;

    public GetRecruiterJobDetailHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
    }

    public async Task<Result<RecruiterJobDetailDto>> HandleAsync(
        GetRecruiterJobDetailQuery query,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var job = await _jobRepository.GetWithDetailsByIdAsync(query.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        // Kiểm tra quyền sở hữu (Resource Ownership - SDD III.1.4)
        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.Ordinal))
            throw new AppException(ErrorCode.JobForbidden);

        return Result<RecruiterJobDetailDto>.Success(MapToDetailDto(job));
    }

    public static RecruiterJobDetailDto MapToDetailDto(Job job)
    {
        var nowUtc = DateTime.UtcNow;

        var shifts = job.JobTimeSlots
            .OrderBy(s => s.WorkDate)
            .ThenBy(s => s.StartTime)
            .Select(s =>
            {
                var totalApps = s.Applications.Count;
                var confirmedCount = s.Applications.Count(a => a.Status == ApplicationStatus.Confirmed);
                var activeOfferedCount = s.Applications.Count(a =>
                    a.Status == ApplicationStatus.Offered &&
                    (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc));

                return new JobTimeSlotDetailDto
                {
                    Id = s.Id,
                    WorkDate = s.WorkDate,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    Vacancies = s.Vacancies,
                    TotalApplications = totalApps,
                    ConfirmedCount = confirmedCount,
                    ActiveOfferedCount = activeOfferedCount,
                    HasApplications = totalApps > 0
                };
            })
            .ToList();

        var criteria = job.JobCandidateCriteria
            .OrderBy(c => c.Id)
            .Select(c => new JobCandidateCriterionDetailDto
            {
                Id = c.Id,
                CriterionName = c.CriterionName,
                CriterionValue = c.CriterionValue,
                IsRequired = c.IsRequired
            })
            .ToList();

        // Lưu ý: Trong NetTopologySuite Point (SRID 4326), X là Longitude và Y là Latitude!
        return new RecruiterJobDetailDto
        {
            Id = job.Id,
            RecruiterId = job.RecruiterId,
            CategoryId = job.CategoryId,
            CategoryName = job.Category?.Name ?? string.Empty,
            Title = job.Title,
            Description = job.Description,
            Requirements = job.Requirements,
            Urgent = job.Urgent,
            Address = job.Address,
            Latitude = job.Location?.Y ?? 0,
            Longitude = job.Location?.X ?? 0,
            Salary = job.Salary,
            Status = job.Status,
            IsHidden = job.IsHidden,
            AiModerationStatus = job.AiModerationStatus,
            AiConfidenceScore = job.AiConfidenceScore,
            ManagerModerationStatus = job.ManagerModerationStatus,
            CreatedAtUtc = job.CreatedAtUtc,
            ExpiredAtUtc = job.ExpiredAtUtc,
            Shifts = shifts,
            CandidateCriteria = criteria
        };
    }
}
```

---

#### Bước 3.4: Đăng ký DI và thêm Endpoint `GET /api/jobs/{id:long}/manage` vào `JobsController`
1. Trong `src/CampusJob.Application/DependencyInjection.cs`:
   - Thêm `using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;`
   - Đăng ký:
```csharp
        services.AddScoped<GetRecruiterJobDetailHandler>();
```

2. Trong `src/CampusJob.Api/Controllers/JobsController.cs`:
   - Thêm `using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;`
   - Inject `GetRecruiterJobDetailHandler _getRecruiterJobDetailHandler` vào Constructor.
   - Thêm endpoint:
```csharp
    /// <summary>
    /// UC-56: Recruiter xem chi tiết tin tuyển dụng của mình kèm danh sách ca làm, yêu cầu và tiêu chí AI.
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("{id:long}/manage")]
    [ProducesResponseType(typeof(RecruiterJobDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecruiterJobDetailDto>> GetMyJobDetail(
        long id,
        CancellationToken cancellationToken)
    {
        var query = new GetRecruiterJobDetailQuery(id);
        var result = await _getRecruiterJobDetailHandler.HandleAsync(query, cancellationToken);

        return Ok(result.Value);
    }
```

---

### 🧪 3. Chạy thử ngay Chặng 3 trên Swagger!
- Gọi `GET /api/jobs/1/manage` trên Swagger:
  - Bạn sẽ thấy toàn bộ thông tin chi tiết của tin tuyển dụng số `1`: tọa độ `latitude: 21.0124`, `longitude: 105.5253`, mảng `shifts` có `id` của từng ca kèm cờ `"hasApplications": false`, `requirements` dạng văn bản, và mảng `candidateCriteria`!
- Thử gọi `GET /api/jobs/9999/manage`: nhận về `404 Not Found` (`Code: 4001`).

---

## ✏️ CHẶNG 4: API Chỉnh Sửa Tin Tuyển Dụng & Ca Làm (`PUT /api/jobs/{id:long}`)

Sau khi tải tin và kiểm tra quyền sở hữu, handler truyền `job.JobType` đã lưu vào validator. Validator dùng loại đó để kiểm tra lương, lịch và hạn. Client có thể bỏ qua `JobType` hoặc gửi đúng loại đã lưu. Khi gửi loại khác, API trả `400 Bad Request` với lỗi tại `JobType` trước khi thay đổi dữ liệu. Ví dụ, request khai `SpecificShift` cho một tin `ProjectDeadline` phải bị từ chối và giữ nguyên đơn vị lương cùng hạn bàn giao.

### 🧠 1. Hiểu luồng logic phức tạp nhất của phần 08: Edit Job Posting (UC-54 & UC-50)
Chỉnh sửa tin tuyển dụng không đơn thuần là ghi đè (`overwrite`) dữ liệu! Theo **SRS UC-54 (Normal Flow bước 4-5 & Alternative Flow A1)** và **UC-50 (Alternative Flow A2)**, hệ thống phải xử lý **5 bài toán nghiệp vụ sống còn**:

```mermaid
flowchart TD
    A["Recruiter gửi PUT /api/jobs/{id}"] --> B{"1. Kiểm tra Ownership & Status"}
    B -- "Không phải chủ sở hữu" --> E1["403 Forbidden (JobForbidden)"]
    B -- "Status là CLOSED/EXPIRED hoặc bị REJECTED" --> E2["400 Bad Request (JobStatusNotEditable)"]
    B -- "Hợp lệ (DRAFT hoặc OPEN)" --> C{"2. Đối chiếu danh sách Ca làm (JobTimeSlots)"}
    
    C -- "Ca cũ bị xóa khỏi request\nnhưng ĐÃ CÓ đơn ứng tuyển" --> E3["409 Conflict (AppliedShiftCannotBeDeleted)"]
    C -- "Ca cũ sửa WorkDate/StartTime/EndTime\nnhưng ĐÃ CÓ đơn ứng tuyển" --> E4["409 Conflict (AppliedShiftTimeCannotBeChanged)"]
    C -- "Ca cũ giảm Vacancies < số lượng\nCONFIRMED + OFFERED còn hạn" --> E5["409 Conflict (ShiftVacanciesBelowReservedCount)"]
    
    C -- "Hợp lệ" --> D{"3. Đối chiếu Tiêu chí AI (JobCandidateCriteria)"}
    D -- "Job ĐÃ CÓ đơn ứng tuyển\nmà sửa/xóa tiêu chí cũ" --> E6["409 Conflict (AppliedJobCriteriaCannotBeModified)"]
    
    D -- "Hợp lệ" --> F{"4. Tin đang DRAFT và PublishNow == true?"}
    F -- "Có" --> G["Kiểm tra & Trừ 1 Quota + Ghi RecruiterQuotaLedger\nChuyển Status: DRAFT -> OPEN"]
    F -- "Không" --> H{"5. Nội dung văn bản có thay đổi?"}
    G --> H
    H -- "Title / Description / Requirements / Address thay đổi" --> I["Đặt lại AiModerationStatus = PENDING\n(Kích hoạt AI kiểm duyệt lại - UC-54 Step 5)"]
    H -- "Không đổi nội dung văn bản" --> J["Giữ nguyên trạng thái kiểm duyệt"]
    I --> K["Lưu Transaction & trả về RecruiterJobDetailDto"]
    J --> K
```

> [!WARNING]
> **Tại sao không được xóa hết `JobTimeSlots` cũ rồi `Add` lại từ đầu khi Edit?**
> Vì bảng `applications` có khóa ngoại `fk_app_shift_job` (`ON DELETE RESTRICT`) trỏ trực tiếp tới `(id, job_id)` của `job_time_slots`. Nếu bạn xóa hết `JobTimeSlots` cũ rồi tạo mới, các `id` ca làm sẽ bị thay đổi hoặc văng lỗi khóa ngoại MySQL ngay lập tức!
> Do đó, thuật toán chuẩn trong `UpdateJobPostingHandler` là **Diffing (So khớp theo `Shift.Id`)**:
> - Ca nào có `Id == null` $\rightarrow$ **Thêm mới (Insert)**.
> - Ca nào có `Id` khớp với ca đang có trong DB $\rightarrow$ **Cập nhật tại chỗ (Update in-place)** (và nếu ca đó đã có ứng viên nộp đơn thì chỉ cho phép tăng/giảm `Vacancies >= ReservedCount`, cấm đổi ngày/giờ!).
> - Ca nào đang có trong DB mà không còn xuất hiện trong request $\rightarrow$ Kiểm tra nếu chưa có đơn ứng tuyển nào thì **Xóa (Remove)**; nếu đã có đơn ứng tuyển thì **Chặn ngay với lỗi `409 Conflict` (`AppliedShiftCannotBeDeleted`)**!

---

### 💻 2. Các bước code cho Chặng 4

#### Bước 4.1: Bổ sung Input DTOs cho Update và tạo `UpdateJobPostingCommand.cs`
1. Mở file `src/CampusJob.Application/Features/Jobs/DTOs/JobPostingInputs.cs` (đã tạo ở Bước 1.3) và thêm 3 Input record dành cho chỉnh sửa vào cuối file (áp dụng quy tắc Hybrid Record):
```csharp
// --- Thêm vào cuối file src/CampusJob.Application/Features/Jobs/DTOs/JobPostingInputs.cs ---
public record UpdateJobShiftInput
{
    public long? Id { get; init; }
    public DateOnly WorkDate { get; init; }
    public TimeSpan StartTime { get; init; }
    public TimeSpan EndTime { get; init; }
    public int Vacancies { get; init; }
}

public record UpdateJobCriterionInput(
    long? Id = null,
    string CriterionName = "",
    string CriterionValue = "",
    bool IsRequired = false
);
```

2. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Commands/UpdateJobPosting/` và tạo file `UpdateJobPostingCommand.cs` (áp dụng `public record`, giữ `public long JobId { get; set; }` kèm `[JsonIgnore]` để gán từ Route `{id:long}` giống `UsersController` gán `command.UserId = id`, các trường còn lại dùng `{ get; init; }`):

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/UpdateJobPosting/UpdateJobPostingCommand.cs
using System.Text.Json.Serialization;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;

public record UpdateJobPostingCommand
{
    [JsonIgnore]
    public long JobId { get; set; }

    public int CategoryId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string? Requirements { get; init; }
    public bool Urgent { get; init; }
    public string Address { get; init; } = string.Empty;
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public decimal? Salary { get; init; }
    public SalaryType SalaryType { get; init; } = SalaryType.Hourly;
    public JobType? JobType { get; init; }
    public int Vacancies { get; init; } = 1;
    public DateTime? Deadline { get; init; }
    public bool IsRemote { get; init; }
    public DateTime? ExpiredAtUtc { get; init; }
    public bool PublishNow { get; init; }
    public List<UpdateJobShiftInput> Shifts { get; init; } = new();
    public List<UpdateRecurringShiftInput> RecurringShifts { get; init; } = new();
    public List<UpdateJobCriterionInput> CandidateCriteria { get; init; } = new();
}
```

---

#### Bước 4.2: Tạo `UpdateJobPostingValidator.cs` (Tối ưu hóa gọi quy tắc dùng chung)
Tạo file `src/CampusJob.Application/Features/Jobs/Commands/UpdateJobPosting/UpdateJobPostingValidator.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/UpdateJobPosting/UpdateJobPostingValidator.cs
using System.Collections.Generic;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;

public class UpdateJobPostingValidator
{
    public void Validate(UpdateJobPostingCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        CollectCommonErrors(command, errors);
        CollectJobTypeErrors(command, command.JobType ?? JobType.SpecificShift, errors);
        ThrowIfInvalid(errors);
    }

    public void ValidateCommonFields(UpdateJobPostingCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        CollectCommonErrors(command, errors);
        ThrowIfInvalid(errors);
    }

    public void ValidateForStoredJobType(
        UpdateJobPostingCommand command,
        JobType storedJobType,
        bool allowJobTypeChange = false)
    {
        var errors = new Dictionary<string, string[]>();
        if (!allowJobTypeChange && command.JobType.HasValue && command.JobType.Value != storedJobType)
            errors["JobType"] = ["The job type cannot be changed when editing a job posting."];

        var effectiveJobType = allowJobTypeChange && command.JobType.HasValue
            ? command.JobType.Value
            : storedJobType;

        CollectJobTypeErrors(command, effectiveJobType, errors);
        ThrowIfInvalid(errors);
    }

    private static void CollectCommonErrors(UpdateJobPostingCommand command, Dictionary<string, string[]> errors)
    {
        if (command.JobId <= 0)
            errors["JobId"] = ["A valid JobId is required."];

        if (command.CategoryId <= 0)
            errors["CategoryId"] = ["A valid CategoryId greater than 0 is required."];

        JobPostingValidationRules.ValidateCoreFields(
            command.Title,
            command.Description,
            command.Requirements,
            command.Address,
            command.Salary,
            command.Latitude,
            command.Longitude,
            errors,
            command.SalaryType,
            command.IsRemote);

        JobCriteriaValidationRules.ValidateCriteria(command.CandidateCriteria, errors);
    }

    private static void CollectJobTypeErrors(UpdateJobPostingCommand command, JobType jobType, Dictionary<string, string[]> errors)
    {
        JobPostingValidationRules.ValidateSalaryTypeForJobType(jobType, command.SalaryType, errors);

        switch (jobType)
        {
            case JobType.SpecificShift:
                JobPostingValidationRules.ValidateShifts(command.Shifts, isCreate: false, errors);
                JobPostingValidationRules.ValidateDeadline(command.ExpiredAtUtc, command.Shifts, errors);
                break;
            case JobType.RecurringParttime:
                JobPostingValidationRules.ValidateRecurringShifts(command.RecurringShifts, errors);
                JobPostingValidationRules.ValidateApplicationDeadline(command.ExpiredAtUtc, errors);
                break;
            case JobType.ProjectDeadline:
                JobPostingValidationRules.ValidateProjectDeadline(command.Deadline, command.Vacancies, command.ExpiredAtUtc, errors);
                JobPostingValidationRules.ValidateApplicationDeadline(command.ExpiredAtUtc, errors);
                break;
        }
    }

    private static void ThrowIfInvalid(Dictionary<string, string[]> errors)
    {
        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
```

---

#### Bước 4.3: Tạo `UpdateJobPostingHandler.cs`
Tạo file `src/CampusJob.Application/Features/Jobs/Commands/UpdateJobPosting/UpdateJobPostingHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/UpdateJobPosting/UpdateJobPostingHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;

public class UpdateJobPostingHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IRecruiterRepository _recruiterRepository;
    private readonly ILocationService _locationService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly UpdateJobPostingValidator _validator;

    public UpdateJobPostingHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IRecruiterRepository recruiterRepository,
        ILocationService locationService,
        IUnitOfWork unitOfWork,
        UpdateJobPostingValidator validator)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _recruiterRepository = recruiterRepository;
        _locationService = locationService;
        _unitOfWork = unitOfWork;
        _validator = validator;
    }

    public async Task<Result<RecruiterJobDetailDto>> HandleAsync(
        UpdateJobPostingCommand command,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra xác thực
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 2. Kiểm tra các trường chung trước khi truy vấn
        _validator.ValidateCommonFields(command);

        // 3. Tải Job kèm Shifts, Applications, Criteria
        var job = await _jobRepository.GetWithDetailsByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        // 4. Kiểm tra quyền sở hữu (Resource Ownership)
        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        // 5. Chỉ cho phép chỉnh sửa khi Job đang ở trạng thái DRAFT hoặc OPEN (UC-54 Alternative Flow A2)
        if (job.Status is JobStatus.Closed or JobStatus.Expired)
            throw new AppException(ErrorCode.JobStatusNotEditable);

        // 5b. Khóa chỉnh sửa toàn bộ tin OPEN đã có ứng viên nộp hồ sơ (trừ khi Quản trị viên yêu cầu chỉnh sửa)
        if (job.Status == JobStatus.Open &&
            job.Applications.Count > 0 &&
            job.ManagerModerationStatus != JobManagerModerationStatus.ChangesRequested)
            throw new AppException(ErrorCode.AppliedJobCannotBeModified);

        // 5c. Nếu Open + đã có ứng viên + ChangesRequested:
        // - EnsureAppliedJobCoreTermsUnchanged: khóa cứng CategoryId, Salary, SalaryType, IsRemote, Address,
        //   ExpiredAtUtc (so sánh theo phút TruncateToMinuteUtc), Deadline, Vacancies và toàn bộ Shifts/RecurringShifts
        //   (ném 4023 - AppliedJobCoreTermsCannotBeModified nếu thay đổi); chỉ cho phép sửa Title, Description, Requirements.
        // - Giữ nguyên ExpiredAtUtc/Deadline gốc trong DB (tránh lệch giây từ input HTML time).
        // - Trong cùng READ COMMITTED transaction, nếu Title/Description/Requirements thay đổi và có INotificationOutboxRepository:
        //   EnqueueApplicantJobUpdatedNotificationsAsync gửi Notification + NotificationOutbox ("JOB_POSTING_UPDATED")
        //   cho ứng viên đang active (Pending, Offered, Confirmed), gom nhóm 1 thông báo / JobSeekerId.

        // Cho phép đổi JobType khi đang là bản nháp (Draft)
        var allowJobTypeChange = job.Status == JobStatus.Draft;
        _validator.ValidateForStoredJobType(command, job.JobType, allowJobTypeChange);

        // Giới hạn vòng đời tối đa 60 ngày kể từ ngày tạo/đăng tin (chống gia hạn vô hạn lách quota)
        var lifetimeErrors = new Dictionary<string, string[]>();
        JobPostingValidationRules.ValidateMaxJobLifetime(command.ExpiredAtUtc, job.CreatedAtUtc, lifetimeErrors);
        if (lifetimeErrors.Count > 0)
            throw new ValidationException(lifetimeErrors);

        // Nếu Draft đổi JobType -> dọn sạch dữ liệu ca/deadline cũ trước khi gán lại
        if (allowJobTypeChange && command.JobType.HasValue && command.JobType.Value != job.JobType)
        {
            job.JobType = command.JobType.Value;
            job.JobTimeSlots.Clear();
            job.RecurringShifts.Clear();
            job.Vacancies = 1;
            job.Deadline = null;
        }

        // 6. Kiểm tra CategoryId tồn tại
        if (job.CategoryId != command.CategoryId)
        {
            var categoryExists = await _jobRepository.CategoryExistsAsync(command.CategoryId, cancellationToken);
            if (!categoryExists)
                throw new AppException(ErrorCode.CategoryNotFound);
        }

        // 7. Xử lý đồng bộ danh sách Ca làm việc (Shifts Diffing & Bảo vệ ca đã có ứng viên - UC-54 A1)
        var nowUtc = DateTime.UtcNow;
        var existingShiftsById = job.JobTimeSlots.ToDictionary(s => s.Id);
        var incomingShiftIds = command.Shifts
            .Where(s => s.Id.HasValue)
            .Select(s => s.Id!.Value)
            .ToHashSet();

        // 7a. Kiểm tra các ca cũ bị xóa khỏi request
        var shiftsToRemove = job.JobTimeSlots
            .Where(s => !incomingShiftIds.Contains(s.Id))
            .ToList();

        foreach (var removedShift in shiftsToRemove)
        {
            if (removedShift.Applications.Count > 0)
                throw new AppException(ErrorCode.AppliedShiftCannotBeDeleted);

            job.JobTimeSlots.Remove(removedShift);
        }

        // 7b. Cập nhật ca cũ hoặc thêm mới ca chưa có Id
        foreach (var shiftInput in command.Shifts)
        {
            if (shiftInput.Id.HasValue)
            {
                if (!existingShiftsById.TryGetValue(shiftInput.Id.Value, out var existingShift))
                {
                    throw new AppException(ErrorCode.JobShiftNotFound);
                }

                bool hasApplications = existingShift.Applications.Count > 0;
                if (hasApplications)
                {
                    // Nếu ca đã có ứng viên nộp đơn: CẤM đổi WorkDate, StartTime, EndTime
                    if (existingShift.WorkDate != shiftInput.WorkDate ||
                        existingShift.StartTime != shiftInput.StartTime ||
                        existingShift.EndTime != shiftInput.EndTime)
                    {
                        throw new AppException(ErrorCode.AppliedShiftTimeCannotBeChanged);
                    }

                    // CẤM giảm Vacancies xuống thấp hơn số vị trí đã CONFIRMED + OFFERED còn hạn
                    var reservedCount = existingShift.Applications.Count(a =>
                        a.Status == ApplicationStatus.Confirmed ||
                        (a.Status == ApplicationStatus.Offered && (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc)));

                    if (shiftInput.Vacancies < reservedCount)
                        throw new AppException(ErrorCode.ShiftVacanciesBelowReservedCount);
                }

                existingShift.WorkDate = shiftInput.WorkDate;
                existingShift.StartTime = shiftInput.StartTime;
                existingShift.EndTime = shiftInput.EndTime;
                existingShift.Vacancies = shiftInput.Vacancies;
            }
            else
            {
                job.JobTimeSlots.Add(new JobTimeSlot
                {
                    JobId = job.Id,
                    WorkDate = shiftInput.WorkDate,
                    StartTime = shiftInput.StartTime,
                    EndTime = shiftInput.EndTime,
                    Vacancies = shiftInput.Vacancies
                });
            }
        }

        // 8. Xử lý Tiêu chí AI (JobCandidateCriteria - UC-50 Alternative Flow A2)
        var incomingCriteria = command.CandidateCriteria ?? new List<UpdateJobCriterionInput>();
        bool jobHasApplications = job.Applications.Count > 0;

        if (jobHasApplications)
        {
            // Khi Job đã có ứng viên ứng tuyển, đóng băng không cho phép thay đổi bộ tiêu chí AI (BR-23 / UC-50 A2 - dùng chung JobCriteriaRules)
            var incomingTuples = incomingCriteria
                .Select(c => (c.Id, c.CriterionName, c.CriterionValue, c.IsRequired))
                .ToList();

            if (JobCriteriaRules.HasCriteriaChanged(job.JobCandidateCriteria, incomingTuples))
            {
                throw new AppException(ErrorCode.AppliedJobCriteriaCannotBeModified);
            }
        }
        else
        {
            // Chưa có ứng viên nào nộp đơn -> cho phép cập nhật tự do danh sách tiêu chí AI
            job.JobCandidateCriteria.Clear();
            foreach (var cInput in incomingCriteria)
            {
                job.JobCandidateCriteria.Add(new JobCandidateCriterion
                {
                    JobId = job.Id,
                    CriterionName = cInput.CriterionName.Trim(),
                    CriterionValue = cInput.CriterionValue.Trim(),
                    IsRequired = cInput.IsRequired
                });
            }
        }

        // 10. Kiểm tra xem nội dung văn bản có thay đổi không (để kích hoạt AI Re-moderation theo UC-54 Step 5)
        var newTitle = command.Title.Trim();
        var newDescription = command.Description.Trim();
        var newRequirements = string.IsNullOrWhiteSpace(command.Requirements) ? null : command.Requirements.Trim();
        var newAddress = command.Address.Trim();

        bool contentChanged =
            !string.Equals(job.Title, newTitle, StringComparison.Ordinal) ||
            !string.Equals(job.Description, newDescription, StringComparison.Ordinal) ||
            !string.Equals(job.Requirements, newRequirements, StringComparison.Ordinal) ||
            !string.Equals(job.Address, newAddress, StringComparison.Ordinal);

        // 11. Cập nhật tọa độ Location nếu có truyền tọa độ mới hoặc đổi địa chỉ
        if (command.Latitude.HasValue && command.Longitude.HasValue)
        {
            job.Location = new Point(command.Longitude.Value, command.Latitude.Value) { SRID = 4326 };
        }
        else if (!string.Equals(job.Address, newAddress, StringComparison.Ordinal))
        {
            var geocoded = await _locationService.GeocodeAddressAsync(newAddress, cancellationToken);
            if (geocoded is null)
                throw new AppException(ErrorCode.GeocodingFailed);

            job.Location = new Point(geocoded.Value.Longitude, geocoded.Value.Latitude) { SRID = 4326 };
        }

        // 12. Mở Transaction cập nhật Job & Trừ Quota nếu chuyển từ DRAFT sang OPEN
        bool publishingFromDraft = job.Status == JobStatus.Draft && command.PublishNow;

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            if (publishingFromDraft)
            {
                var quota = await _recruiterRepository.GetQuotaByRecruiterIdAsync(recruiterId, cancellationToken);
                if (command.Urgent)
                {
                    if (quota is null || quota.UrgentPostsRemaining < 1)
                        throw new AppException(ErrorCode.InsufficientUrgentQuota);

                    quota.UrgentPostsRemaining -= 1;
                    await _recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);
                }
                else
                {
                    if (quota is null || quota.NormalPostsRemaining < 1)
                        throw new AppException(ErrorCode.InsufficientNormalQuota);

                    quota.NormalPostsRemaining -= 1;
                    await _recruiterRepository.UpdateQuotaAsync(quota, cancellationToken);
                }

                job.Status = JobStatus.Open;
                job.Urgent = command.Urgent;

                await _recruiterRepository.AddQuotaLedgerAsync(new RecruiterQuotaLedger
                {
                    RecruiterId = recruiterId,
                    JobId = job.Id,
                    QuotaType = command.Urgent
                        ? RecruiterQuotaLedgerQuotaType.Urgent
                        : RecruiterQuotaLedgerQuotaType.Normal,
                    QuantityChange = -1,
                    Reason = RecruiterQuotaLedgerReason.JobPosted,
                    CreatedAtUtc = nowUtc
                }, cancellationToken);
            }
            else if (job.Status == JobStatus.Draft)
            {
                // Nếu vẫn đang ở trạng thái DRAFT thì cho phép đổi cờ Urgent tự do
                job.Urgent = command.Urgent;
            }

            job.CategoryId = command.CategoryId;
            job.Title = newTitle;
            job.Description = newDescription;
            job.Requirements = newRequirements;
            job.Address = newAddress;
            job.Salary = command.Salary;
            job.ExpiredAtUtc = command.ExpiredAtUtc;

            // UC-54 Step 5: Khi nội dung thay đổi hoặc khi xuất bản từ bản nháp, kích hoạt kiểm duyệt lại
            if (contentChanged || publishingFromDraft)
            {
                job.AiModerationStatus = JobAiModerationStatus.Pending;
                job.AiConfidenceScore = null;
                if (job.ManagerModerationStatus == JobManagerModerationStatus.ChangesRequested)
                {
                    job.ManagerModerationStatus = JobManagerModerationStatus.Pending;
                }
            }

            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            // Tải lại bản ghi đầy đủ (kèm Category) để trả về DTO
            var updatedJob = await _jobRepository.GetWithDetailsByIdAsync(job.Id, cancellationToken) ?? job;
            return Result<RecruiterJobDetailDto>.Success(GetRecruiterJobDetailHandler.MapToDetailDto(updatedJob));
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
```

---

#### Bước 4.4: Đăng ký DI và thêm Endpoint `PUT /api/jobs/{id:long}` vào `JobsController`
1. Trong `src/CampusJob.Application/DependencyInjection.cs`:
   - Thêm `using CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;`
   - Đăng ký:
```csharp
        services.AddScoped<UpdateJobPostingValidator>();
        services.AddScoped<UpdateJobPostingHandler>();
```

2. Trong `src/CampusJob.Api/Controllers/JobsController.cs`:
   - Thêm `using CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;`
   - Inject `UpdateJobPostingHandler _updateJobPostingHandler` vào Constructor.
   - Thêm endpoint `PUT /api/jobs/{id:long}` (nhận trực tiếp `[FromBody] UpdateJobPostingCommand command` và gán `command.JobId = id;` giống hệt cách `UsersController` đang làm):
```csharp
    /// <summary>
    /// UC-54 & UC-50: Recruiter chỉnh sửa thông tin tin tuyển dụng, ca làm việc, yêu cầu và tiêu chí AI.
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPut("{id:long}")]
    [ProducesResponseType(typeof(RecruiterJobDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RecruiterJobDetailDto>> UpdateJob(
        [FromRoute] long id,
        [FromBody] UpdateJobPostingCommand command,
        CancellationToken cancellationToken)
    {
        command.JobId = id;

        var result = await _updateJobPostingHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }
```

---

### 🧪 3. Chạy thử ngay Chặng 4 trên Swagger!
1. Gọi `GET /api/jobs/1/manage` để lấy `id` của 2 ca làm việc hiện tại (giả sử `id: 1` và `id: 2`).
2. Gọi `PUT /api/jobs/1` với body giữ lại ca `id: 1` (tăng `vacancies` từ `3` lên `5`), bỏ ca `id: 2` (vì chưa có đơn ứng tuyển nên xóa được!), và thêm 1 ca mới có `"id": null` vào ngày `"2026-11-16"`:
   - Bạn sẽ thấy ca `id: 1` giữ nguyên `id = 1` với `vacancies = 5`, ca `id: 2` đã được xóa sạch, và ca mới được sinh `id = 3`!

---

## 🙈 CHẶNG 5: API Ẩn / Hiện Tin Tuyển Dụng (`PATCH /api/jobs/{id:long}/visibility`)

### 🧠 1. Hiểu luồng logic của API Ẩn / Hiện tin tuyển dụng (UC-57 & SDD 3.16)
Theo **SRS UC-57 (Hide Job Posting)** và **SDD 3.16 (`jobs.is_hidden`)**:
- Khi Recruiter muốn tạm ngừng nhận hồ sơ hoặc ẩn tin khỏi danh sách tìm kiếm công khai của ứng viên mà không làm mất trạng thái `OPEN`/`DRAFT` hay lịch sử đơn ứng tuyển, Recruiter gọi API thay đổi `IsHidden`.
- **Quy tắc bảo mật & kiểm duyệt:**
  1. Chỉ chủ sở hữu tin đăng (`job.RecruiterId == currentUser.UserId`) mới được phép ẩn/hiện tin.
  2. Nếu tin đăng đã bị từ chối kiểm duyệt (`AiModerationStatus == Rejected` hoặc `ManagerModerationStatus == Rejected`), hệ thống đã buộc `IsHidden = true`. Khi đó, nếu Recruiter cố tình gửi `IsHidden = false` để tự mở ẩn lách kiểm duyệt, hệ thống phải chặn lại bằng mã lỗi `CannotUnhideRejectedJob` (`4011`)!

---

### 💻 2. Các bước code cho Chặng 5

#### Bước 5.1: Tạo DTO `JobVisibilityResultDto.cs`, `UpdateJobVisibilityCommand.cs` và `UpdateJobVisibilityHandler.cs`

1. Tạo file DTO `JobVisibilityResultDto.cs` trong thư mục dùng chung `src/CampusJob.Application/Features/Jobs/DTOs/` (áp dụng Positional Record gọn gàng theo chuẩn module Jobs):
```csharp
// File: src/CampusJob.Application/Features/Jobs/DTOs/JobVisibilityResultDto.cs
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record JobVisibilityResultDto(
    long JobId = 0,
    JobStatus Status = JobStatus.Draft,
    bool IsHidden = false,
    string Message = ""
);
```

2. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Commands/UpdateJobVisibility/` và tạo file `UpdateJobVisibilityCommand.cs`:
```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/UpdateJobVisibility/UpdateJobVisibilityCommand.cs
using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobVisibility;

public record UpdateJobVisibilityCommand(
    bool IsHidden = false,
    [property: JsonIgnore] long JobId = 0
);
```

3. Tạo file `src/CampusJob.Application/Features/Jobs/Commands/UpdateJobVisibility/UpdateJobVisibilityHandler.cs`:
```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/UpdateJobVisibility/UpdateJobVisibilityHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.UpdateJobVisibility;

public class UpdateJobVisibilityHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateJobVisibilityHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<JobVisibilityResultDto>> HandleAsync(
        UpdateJobVisibilityCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        // Kiểm tra quyền sở hữu (Resource Ownership)
        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        // Chặn việc tự mở ẩn (IsHidden = false) nếu tin đã bị từ chối bởi AI hoặc Manager
        if (!command.IsHidden &&
            (job.AiModerationStatus == JobAiModerationStatus.Rejected ||
             job.ManagerModerationStatus == JobManagerModerationStatus.Rejected))
        {
            throw new AppException(ErrorCode.CannotUnhideRejectedJob);
        }

        // Chỉ cho phép ẩn/hiện tin đang OPEN, chưa hết hạn và không đang chờ duyệt/cần sửa
        if (job.Status != JobStatus.Open
            || (job.ExpiredAtUtc.HasValue && job.ExpiredAtUtc.Value <= DateTime.UtcNow)
            || job.ManagerModerationStatus is JobManagerModerationStatus.Pending
                or JobManagerModerationStatus.ChangesRequested
            || job.AiModerationStatus == JobAiModerationStatus.Pending)
        {
            throw new AppException(ErrorCode.JobStatusNotEditable);
        }

        if (job.IsHidden != command.IsHidden)
        {
            job.IsHidden = command.IsHidden;
            await _jobRepository.UpdateAsync(job, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var message = job.IsHidden
            ? "Job posting is now hidden from public discovery and will not accept new applications."
            : "Job posting visibility has been restored.";

        return Result<JobVisibilityResultDto>.Success(new JobVisibilityResultDto(
            job.Id,
            job.Status,
            job.IsHidden,
            message));
    }
}
```

---

#### Bước 5.2: Đăng ký DI và thêm Endpoint `PATCH /api/jobs/{id:long}/visibility` vào `JobsController`
1. Trong `src/CampusJob.Application/DependencyInjection.cs`:
   - Thêm `using CampusJob.Application.Features.Jobs.Commands.UpdateJobVisibility;
using CampusJob.Application.Features.Jobs.Commands.CloseJobPosting;`
   - Đăng ký:
```csharp
        services.AddScoped<UpdateJobVisibilityHandler>();
```

2. Trong `src/CampusJob.Api/Controllers/JobsController.cs`:
   - Thêm `using CampusJob.Application.Features.Jobs.Commands.UpdateJobVisibility;`
   - Inject `UpdateJobVisibilityHandler _updateJobVisibilityHandler` vào Constructor.
   - Thêm endpoint:
```csharp
    /// <summary>
    /// UC-57: Recruiter ẩn hoặc hiện lại tin tuyển dụng của mình (độc lập với job_status).
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPatch("{id:long}/visibility")]
    [ProducesResponseType(typeof(JobVisibilityResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobVisibilityResultDto>> UpdateVisibility(
        [FromRoute] long id,
        [FromBody] UpdateJobVisibilityCommand command,
        CancellationToken cancellationToken)
    {
        var finalCommand = command with { JobId = id };

        var result = await _updateJobVisibilityHandler.HandleAsync(finalCommand, cancellationToken);
        return Ok(result.Value);
    }
```

---

### 🧪 3. Chạy thử ngay Chặng 5 trên Swagger!
- Gọi `PATCH /api/jobs/1/visibility` với body `{ "isHidden": true }`.
- Gọi lại `GET /api/jobs/my-jobs?isHidden=true`: thấy tin số `1` nằm trong danh sách đã ẩn nhưng vẫn bảo toàn `"status": "OPEN"`!

---

## ⏰ CHẶNG 6: Xử Lý Tin Tuyển Dụng Hết Hạn Tự Động (`JobExpirationWorker`)

### 🧠 1. Hiểu kiến trúc Background Worker xử lý tin hết hạn (SDD III.3.3)
Theo **SDD Bảng III.3.3 (Background Workers, Outbox and Notifications - dòng 843)**:
- **Worker:** `JobExpirationWorker` (nằm tại `src/CampusJob.Infrastructure/BackgroundJobs/JobExpirationWorker.cs`).
- **Chu kỳ chạy (Interval):** Mỗi **5 phút** (`TimeSpan.FromMinutes(5)`).
- **Quy tắc nghiệp vụ:**
  - Chỉ quét các tin đang có `Status == JobStatus.Open`.
  - Một tin `OPEN` được coi là đã hết hạn khi:
    1. Có thiết lập `ExpiredAtUtc` và thời điểm hiện tại `nowUtc >= ExpiredAtUtc`.
    2. **Hoặc** tất cả các ca làm việc (`JobTimeSlots`) của tin đó đều đã qua ngày làm việc (`WorkDate < todayUtcDate`, hoặc `WorkDate == todayUtcDate && EndTime <= nowUtc.TimeOfDay`).
  - Khi thỏa điều kiện, chuyển `Status` sang `JobStatus.Expired` (*"Change only matching state, never prematurely expire jobs"*).

```mermaid
sequenceDiagram
    participant Host as .NET HostedService Runtime
    participant Worker as JobExpirationWorker (Singleton)
    participant Scope as IServiceScopeFactory
    participant Handler as ExpireOverdueJobsHandler (Scoped)
    participant Repo as IJobRepository (Scoped)
    participant DB as MySQL (jobs)

    loop Mỗi 5 phút (PeriodicTimer / Task.Delay)
        Host->>Worker: Wake up
        Worker->>Scope: CreateAsyncScope()
        Scope->>Handler: Resolve ExpireOverdueJobsHandler
        Handler->>Repo: GetOverdueOpenJobsAsync(DateTime.UtcNow)
        Repo->>DB: SELECT * FROM jobs WHERE job_status = 'OPEN' AND ...
        DB-->>Repo: Danh sách các Job quá hạn
        loop Cho từng Job quá hạn
            Handler->>Handler: job.Status = JobStatus.Expired
        end
        Handler->>DB: SaveChangesAsync()
        Handler-->>Worker: Trả về số lượng Job vừa chuyển sang EXPIRED
        Worker->>Worker: LogInformation("Expired {Count} overdue jobs")
    end
```

> [!CAUTION]
> **Lỗi kinh điển khi viết `BackgroundService` trong ASP.NET Core:**
> `BackgroundService` (`JobExpirationWorker`) được đăng ký với vòng đời **Singleton** (`AddHostedService`), trong khi `CampusJobDbContext`, `IJobRepository`, `IUnitOfWork` được đăng ký với vòng đời **Scoped** (`AddScoped`).
> Vì vậy, bạn **TUYỆT ĐỐI KHÔNG ĐƯỢC** inject trực tiếp `IJobRepository` hay `CampusJobDbContext` vào Constructor của `JobExpirationWorker` (sẽ bị lỗi `Cannot consume scoped service from singleton` ngay khi khởi động app!).
> **Cách làm chuẩn Clean Architecture:** Inject `IServiceScopeFactory` vào `JobExpirationWorker`, và mỗi lần thức dậy sau 5 phút thì gọi `await using var scope = _scopeFactory.CreateAsyncScope();` để lấy `ExpireOverdueJobsHandler` ra thực thi!

---

### 💻 2. Các bước code cho Chặng 6

#### Bước 6.1: Thêm hàm tìm các tin `OPEN` đã quá hạn vào `IJobRepository` và `JobRepository`
1. Mở `src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs`, thêm:
```csharp
    // --- Thêm cho Chặng 6 (Job Expiration Worker) ---
    Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default);
```

2. Mở `src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs`, thêm cài đặt:
```csharp
    // --- Thêm cho Chặng 6 (Job Expiration Worker) ---
    public async Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var todayDate = DateOnly.FromDateTime(nowUtc);
        var yesterdayDate = todayDate.AddDays(-1);
        var currentTime = nowUtc.TimeOfDay;

        // Lấy các tin đang OPEN mà:
        // 1. Đã quá hạn ExpiredAtUtc (ExpiredAtUtc != null && ExpiredAtUtc <= nowUtc)
        // 2. Hoặc có ca làm việc và TẤT CẢ các ca làm việc đều đã kết thúc (hỗ trợ cả ca qua đêm kết thúc vào WorkDate + 1)
        return await _dbContext.Jobs
            .Where(j => j.Status == JobStatus.Open &&
                ((j.ExpiredAtUtc.HasValue && j.ExpiredAtUtc.Value <= nowUtc) ||
                 (j.JobTimeSlots.Any() && j.JobTimeSlots.All(s =>
                     s.StartTime < s.EndTime
                         ? (s.WorkDate < todayDate || (s.WorkDate == todayDate && s.EndTime <= currentTime))
                         : (s.WorkDate < yesterdayDate || (s.WorkDate == yesterdayDate && s.EndTime <= currentTime))))))
            .ToListAsync(cancellationToken);
    }
```

---

#### Bước 6.2: Tạo Use Case `ExpireOverdueJobsHandler.cs` trong tầng Application
Tách logic hết hạn ra một Handler riêng trong tầng `Application` giúp bạn vừa gọi được từ `JobExpirationWorker` (chạy ngầm), vừa dễ dàng viết Unit Test hoặc gắn vào API trigger khi kiểm thử!

Tạo thư mục `src/CampusJob.Application/Features/Jobs/Commands/ExpireOverdueJobs/` và tạo file `ExpireOverdueJobsHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/ExpireOverdueJobs/ExpireOverdueJobsHandler.cs
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;

public class ExpireOverdueJobsHandler
{
    private readonly IJobRepository _jobRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ExpireOverdueJobsHandler(
        IJobRepository jobRepository,
        IUnitOfWork unitOfWork)
    {
        _jobRepository = jobRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<int>> HandleAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var overdueJobs = await _jobRepository.GetOverdueOpenJobsAsync(nowUtc, cancellationToken);

        if (overdueJobs.Count == 0)
            return Result<int>.Success(0);

        foreach (var job in overdueJobs)
        {
            // SDD III.3.3: Change only matching OPEN state, never prematurely expire jobs
            if (job.Status == JobStatus.Open)
            {
                job.Status = JobStatus.Expired;
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Result<int>.Success(overdueJobs.Count);
    }
}
```

---

#### Bước 6.3: Hoàn thiện `JobExpirationWorker.cs` trong tầng Infrastructure
Mở file có sẵn `src/CampusJob.Infrastructure/BackgroundJobs/JobExpirationWorker.cs` (hiện đang là khung rỗng chỉ có `Task.Delay`) và thay thế bằng code hoàn chỉnh chuẩn SDD III.3.3 (chu kỳ 5 phút):

```csharp
// File: src/CampusJob.Infrastructure/BackgroundJobs/JobExpirationWorker.cs
using CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class JobExpirationWorker : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<JobExpirationWorker> _logger;

    public JobExpirationWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<JobExpirationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("JobExpirationWorker started. Scan interval: {IntervalMinutes} minutes.", ScanInterval.TotalMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<ExpireOverdueJobsHandler>();

                var result = await handler.HandleAsync(stoppingToken);
                if (result.IsSuccess && result.Value > 0)
                {
                    _logger.LogInformation(
                        "JobExpirationWorker transitioned {ExpiredCount} overdue OPEN job(s) to EXPIRED at {TimestampUtc}.",
                        result.Value,
                        DateTime.UtcNow);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while scanning and expiring overdue jobs.");
            }

            await Task.Delay(ScanInterval, stoppingToken);
        }

        _logger.LogInformation("JobExpirationWorker stopped.");
    }
}
```

---

#### Bước 6.4: Đăng ký `ExpireOverdueJobsHandler` vào DI
Mở `src/CampusJob.Application/DependencyInjection.cs`:
- Thêm `using CampusJob.Application.Features.Jobs.Commands.ExpireOverdueJobs;`
- Đăng ký:
```csharp
        services.AddScoped<ExpireOverdueJobsHandler>();
```
*(Lưu ý: `services.AddHostedService<JobExpirationWorker>()` đã được đăng ký sẵn ở dòng 87 của `src/CampusJob.Infrastructure/DependencyInjection.cs` rồi!).*

---

### 🧪 3. Cách test ngay `JobExpirationWorker` trên máy của bạn!

Để tận mắt thấy Worker tự động chuyển một tin từ `OPEN` sang `EXPIRED` mà không phải chờ lâu:
1. Mở MySQL và đổi `expired_at` của tin tuyển dụng số `1` về quá khứ (ví dụ 5 phút trước):
```sql
UPDATE jobs
SET job_status = 'OPEN',
    expired_at = DATE_SUB(UTC_TIMESTAMP(), INTERVAL 5 MINUTE)
WHERE id = 1;
```
2. Khởi động lại ứng dụng (`dotnet run --project src/CampusJob.API/CampusJob.API.csproj`). Vì trong `JobExpirationWorker.ExecuteAsync`, vòng lặp `while` chạy lượt quét đầu tiên **ngay khi khởi động** trước khi `await Task.Delay(ScanInterval, stoppingToken)`, bạn nhìn vào màn hình Terminal sẽ thấy ngay dòng log:
```text
info: CampusJob.Infrastructure.BackgroundJobs.JobExpirationWorker[0]
      JobExpirationWorker started. Scan interval: 5 minutes.
info: CampusJob.Infrastructure.BackgroundJobs.JobExpirationWorker[0]
      JobExpirationWorker transitioned 1 overdue OPEN job(s) to EXPIRED at ...
```
3. Mở Swagger gọi lại `GET /api/jobs/1/manage`: bạn sẽ thấy `"status": "EXPIRED"`!
4. Thử gọi `PUT /api/jobs/1` để sửa tin đã `EXPIRED` đó: hệ thống sẽ chặn lại với lỗi `400 Bad Request` (`Code: 4006 - "Closed or expired job postings cannot be edited."`) đúng chuẩn SRS!

---

---

## 🛑 CHẶNG 7: API Đóng Tin Tuyển Dụng (`POST /api/jobs/{id:long}/close`)

### 🧠 1. Hiểu luồng logic của API Đóng tin tuyển dụng

Khi một công việc đã tuyển đủ chỉ tiêu hoặc nhà tuyển dụng muốn ngừng tiếp nhận thêm đơn ứng tuyển ngay lập tức trước ngày hết hạn tự nhiên, họ sẽ thực hiện thao tác **Đóng tin tuyển dụng** (`JobStatus.Closed`).

```mermaid
sequenceDiagram
    participant Client as Recruiter (Swagger/React)
    participant Controller as JobsController
    participant Handler as CloseJobPostingHandler
    participant JobRepo as JobRepository
    participant UoW as UnitOfWork
    participant DB as MySQL Database

    Client->>Controller: POST /api/jobs/{id}/close (Bearer JWT)
    Controller->>Handler: HandleAsync(CloseJobPostingCommand(id))
    Handler->>Handler: Kiểm tra Authentication & UserId
    Handler->>JobRepo: GetByIdAsync(id)
    JobRepo-->>Handler: Trả về đối tượng Job
    Handler->>Handler: Kiểm tra Resource Ownership (job.RecruiterId == recruiterId)
    Handler->>Handler: Kiểm tra trạng thái: job.Status == JobStatus.Open?
    alt Tin không ở trạng thái Open (Draft, Expired, Closed)
        Handler-->>Controller: Ném AppException(ErrorCode.OnlyOpenJobCanBeClosed [4016])
        Controller-->>Client: 400 Bad Request
    else Tin hợp lệ (Open)
        Handler->>Handler: job.Status = JobStatus.Closed
        Handler->>JobRepo: UpdateAsync(job)
        Handler->>UoW: SaveChangesAsync()
        UoW->>DB: UPDATE jobs SET status = 'CLOSED' WHERE id = @id
        Handler-->>Controller: CloseJobPostingResultDto(id, Closed, Message)
        Controller-->>Client: 200 OK
    end
```

> [!IMPORTANT]
> **3 quy tắc vàng của trạng thái ĐÃ ĐÓNG (CLOSED):**
> 1. **Chỉ tin `OPEN` hợp lệ mới được phép đóng:** Không thể đóng tin đang là `DRAFT` (chưa xuất bản), đã `EXPIRED` (hết hạn), hoặc đang bị tạm giữ kiểm duyệt (`CHANGES_REQUESTED`, `PENDING`, `REJECTED`). Cố tình thao tác sẽ trả về mã lỗi `4016` (`OnlyOpenJobCanBeClosed`) hoặc `4017` (`CannotCloseModeratedJob`).
> 2. **Bảo toàn dữ liệu ứng viên & ca làm:** Khi tin chuyển sang `CLOSED`, tất cả các đơn ứng tuyển (`applications`) và ca làm việc (`job_time_slots`) hiện tại vẫn được bảo toàn nguyên vẹn để tiếp tục quy trình phỏng vấn, duyệt ứng viên hoặc hoàn thành công việc.
> 3. **Bất biến với chỉnh sửa:** Theo quy định tại Chặng 4 (`PUT /api/jobs/{id}`), tin đã ở trạng thái `CLOSED` sẽ không thể chỉnh sửa (`ErrorCode 4006 - JobStatusNotEditable`).

---

### 💻 2. Các bước code cho Chặng 7

#### Bước 7.1: Thêm mã lỗi nghiệp vụ vào `ErrorCode.cs`
File: `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs`
```csharp
    public static readonly ErrorCode OnlyOpenJobCanBeClosed =
        new(4016, "Only open job postings can be closed.", ErrorType.Validation);

    public static readonly ErrorCode CannotCloseModeratedJob =
        new(4017, "Cannot close a job posting that is currently under moderation review or requires changes.", ErrorType.Validation);
```

#### Bước 7.2: Tạo Command và DTO kết quả
File: `src/CampusJob.Application/Features/Jobs/Commands/CloseJobPosting/CloseJobPostingCommand.cs`
```csharp
namespace CampusJob.Application.Features.Jobs.Commands.CloseJobPosting;

public record CloseJobPostingCommand(long JobId);
```

File: `src/CampusJob.Application/Features/Jobs/DTOs/CloseJobPostingResultDto.cs`
```csharp
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record CloseJobPostingResultDto(
    long JobId,
    JobStatus Status,
    string Message
);
```

#### Bước 7.3: Viết Handler xử lý nghiệp vụ (`CloseJobPostingHandler.cs`)
File: `src/CampusJob.Application/Features/Jobs/Commands/CloseJobPosting/CloseJobPostingHandler.cs`
```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.CloseJobPosting;

public class CloseJobPostingHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IUnitOfWork _unitOfWork;

    public CloseJobPostingHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CloseJobPostingResultDto>> HandleAsync(CloseJobPostingCommand command, CancellationToken cancellationToken = default)
    {
        // 1. Kiem tra xac thuc nguoi dung
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 2. Kiem tra tin ton tai
        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        // 3. Kiem tra quyen so huu tin tuyen dung
        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.Ordinal))
            throw new AppException(ErrorCode.JobForbidden);

        // 4. Rang buoc nghiep vu: Chi cho phep dong tin khi tin dang o trang thai Open
        if (job.Status != JobStatus.Open)
        {
            throw new AppException(ErrorCode.OnlyOpenJobCanBeClosed);
        }

        // 5. Chan dong tin khi tin dang bi tam giu kiem duyet hoac yeu cau chinh sua
        if (job.ManagerModerationStatus == JobManagerModerationStatus.ChangesRequested ||
            job.ManagerModerationStatus == JobManagerModerationStatus.Pending ||
            job.ManagerModerationStatus == JobManagerModerationStatus.Rejected)
        {
            throw new AppException(ErrorCode.CannotCloseModeratedJob);
        }

        // 6. Cap nhat trang thai sang Closed va luu thay doi
        job.Status = JobStatus.Closed;
        await _jobRepository.UpdateAsync(job, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // 7. Tra ve ket qua thanh cong
        return Result<CloseJobPostingResultDto>.Success(new CloseJobPostingResultDto(
            job.Id,
            job.Status,
            "Job posting has been closed successfully."));
    }
}
```

#### Bước 7.4: Đăng ký Dependency Injection
File: `src/CampusJob.Application/DependencyInjection.cs`
```csharp
        services.AddScoped<CloseJobPostingHandler>();
```

#### Bước 7.5: Thêm Action Endpoint vào `JobsController.cs`
File: `src/CampusJob.API/Controllers/JobsController.cs`
```csharp
    // POST /api/jobs/{id:long}/close
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{id:long}/close")]
    [ProducesResponseType(typeof(CloseJobPostingResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CloseJobPostingResultDto>> CloseJob(
        [FromRoute] long id,
        CancellationToken cancellationToken = default)
    {
        var result = await _closeJobPostingHandler.HandleAsync(new CloseJobPostingCommand(id), cancellationToken);
        return Ok(result.Value);
    }
```

#### Bước 7.6: Viết Unit Test kiểm thử (`CloseJobPostingHandlerTests.cs`)
File: `tests/CampusJob.Application.Tests/CloseJobPostingHandlerTests.cs`
Kiểm thử 5 kịch bản then chốt:
1. `HandleAsync_ShouldThrowAppException_WhenUserIsNotAuthenticated`: Chặn khi chưa đăng nhập $\rightarrow$ `401`.
2. `HandleAsync_ShouldThrowAppException_WhenJobNotFound`: Chặn khi `JobId` không tồn tại $\rightarrow$ `404`.
3. `HandleAsync_ShouldThrowAppException_WhenJobBelongsToDifferentRecruiter`: Chặn khi người gọi không phải chủ sở hữu $\rightarrow$ `403`.
4. `HandleAsync_ShouldThrowAppException_WhenJobIsNotOpen`: Chặn khi tin là `Draft`, `Closed`, `Expired` $\rightarrow$ `400` (`Code 4016`).
5. `HandleAsync_ShouldCloseJobSuccessfully_WhenJobIsOpenAndOwner`: Đóng thành công tin `Open` $\rightarrow$ `200` (`Status = Closed`).

---

### 🧪 3. Chạy thử ngay Chặng 7 trên Swagger!

1. Mở Swagger `http://localhost:5042/swagger`, chọn `POST /api/jobs/{id}/close` với `id` của tin đang tuyển (`OPEN`).
2. Nhận kết quả `200 OK`:
```json
{
  "jobId": 100,
  "status": "Closed",
  "message": "Job posting has been closed successfully."
}
```
3. Thử gọi lại `POST /api/jobs/{id}/close` lần 2: nhận ngay `400 Bad Request` với mã lỗi `4016` (`"Only open job postings can be closed."`).
4. Thử gọi `PUT /api/jobs/{id}` để sửa tin vừa đóng: nhận ngay `400 Bad Request` với mã lỗi `4006` (`"Closed or expired job postings cannot be edited."`).


## 📄 Phụ Lục: Toàn Bộ Code Hoàn Chỉnh Của `JobsController.cs` Sau 7 Chặng

Sau khi đi qua đủ 7 chặng, file `src/CampusJob.Api/Controllers/JobsController.cs` của bạn sẽ trông gọn gàng, sạch sẽ và chuẩn Clean Architecture như sau:

```csharp
// File: src/CampusJob.Api/Controllers/JobsController.cs
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobVisibility;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobDetail;
using CampusJob.Application.Features.Jobs.Queries.GetRecruiterJobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class JobsController : ControllerBase
{
    private readonly CreateJobPostingHandler _createJobPostingHandler;
    private readonly GetRecruiterJobsHandler _getRecruiterJobsHandler;
    private readonly GetRecruiterJobDetailHandler _getRecruiterJobDetailHandler;
    private readonly UpdateJobPostingHandler _updateJobPostingHandler;
    private readonly UpdateJobVisibilityHandler _updateJobVisibilityHandler;
    private readonly CloseJobPostingHandler _closeJobPostingHandler;

    public JobsController(
        CreateJobPostingHandler createJobPostingHandler,
        GetRecruiterJobsHandler getRecruiterJobsHandler,
        GetRecruiterJobDetailHandler getRecruiterJobDetailHandler,
        UpdateJobPostingHandler updateJobPostingHandler,
        UpdateJobVisibilityHandler updateJobVisibilityHandler,
        CloseJobPostingHandler closeJobPostingHandler)
    {
        _createJobPostingHandler = createJobPostingHandler;
        _getRecruiterJobsHandler = getRecruiterJobsHandler;
        _getRecruiterJobDetailHandler = getRecruiterJobDetailHandler;
        _updateJobPostingHandler = updateJobPostingHandler;
        _updateJobVisibilityHandler = updateJobVisibilityHandler;
        _closeJobPostingHandler = closeJobPostingHandler;
    }

    [HttpGet]
    public IActionResult GetJobs([FromQuery] string? category, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        return Ok(new { Page = page, PageSize = pageSize, Items = Array.Empty<object>() });
    }

    [HttpGet("{id:long}")]
    public IActionResult GetJob(long id)
    {
        return Ok(new { Id = id, Title = "Sample Job" });
    }

    /// <summary>
    /// UC-53 & UC-50: Recruiter tạo tin tuyển dụng mới kèm nhiều ca làm việc, yêu cầu và tiêu chí AI.
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateJob(
        [FromBody] CreateJobPostingCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _createJobPostingHandler.HandleAsync(command, cancellationToken);

        return StatusCode(StatusCodes.Status201Created, new
        {
            JobId = result.Value,
            Status = command.PublishNow ? "OPEN" : "DRAFT",
            AiModerationStatus = "PENDING",
            Message = command.PublishNow
                ? "Job posting created and submitted for AI moderation. 1 posting quota was deducted."
                : "Job posting saved as draft. No posting quota was consumed."
        });
    }

    /// <summary>
    /// UC-52 & UC-55: Recruiter xem danh sách các tin tuyển dụng của mình (có tìm kiếm, lọc và phân trang).
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("my-jobs")]
    [ProducesResponseType(typeof(PaginatedResult<RecruiterJobSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PaginatedResult<RecruiterJobSummaryDto>>> GetMyJobs(
        [FromQuery] GetRecruiterJobsQuery query,
        CancellationToken cancellationToken = default)
    {
        var result = await _getRecruiterJobsHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>
    /// UC-56: Recruiter xem chi tiết tin tuyển dụng của mình kèm danh sách ca làm, yêu cầu và tiêu chí AI.
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("{id:long}/manage")]
    [ProducesResponseType(typeof(RecruiterJobDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecruiterJobDetailDto>> GetMyJobDetail(
        long id,
        CancellationToken cancellationToken)
    {
        var query = new GetRecruiterJobDetailQuery(id);
        var result = await _getRecruiterJobDetailHandler.HandleAsync(query, cancellationToken);

        return Ok(result.Value);
    }

    /// <summary>
    /// UC-54 & UC-50: Recruiter chỉnh sửa thông tin tin tuyển dụng, ca làm việc, yêu cầu và tiêu chí AI.
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPut("{id:long}")]
    [ProducesResponseType(typeof(RecruiterJobDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RecruiterJobDetailDto>> UpdateJob(
        [FromRoute] long id,
        [FromBody] UpdateJobPostingCommand command,
        CancellationToken cancellationToken)
    {
        command.JobId = id;

        var result = await _updateJobPostingHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }

    /// <summary>
    /// UC-57: Recruiter ẩn hoặc hiện lại tin tuyển dụng của mình (độc lập với job_status).
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPatch("{id:long}/visibility")]
    [ProducesResponseType(typeof(JobVisibilityResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobVisibilityResultDto>> UpdateVisibility(
        [FromRoute] long id,
        [FromBody] UpdateJobVisibilityCommand command,
        CancellationToken cancellationToken)
    {
        var finalCommand = command with { JobId = id };

        var result = await _updateJobVisibilityHandler.HandleAsync(finalCommand, cancellationToken);
        return Ok(result.Value);
    }
}
```

---

## 🎉 Bảng Tổng Kết Sự Tiến Hóa Qua 7 Chặng

| Chặng | API / Worker hoàn thành | Use Case & SDD | Kiến thức & Kỹ thuật cốt lõi bạn đã nắm vững |
| :--- | :--- | :--- | :--- |
| **Chặng 1** | `POST /api/jobs` | UC-53, UC-50<br>SDD 3.16→3.19, IV.5.3 | Lưu Aggregate `Job` + `JobTimeSlots` + `JobCandidateCriteria`; kiểm tra ca làm việc giao nhau (`[Start, End)`); tạo tọa độ không gian `Point(longitude, latitude) { SRID = 4326 }`; tách biệt `DRAFT` (không trừ quota) và `OPEN` (trừ quota + ghi `RecruiterQuotaLedger` trong cùng Transaction). |
| **Chặng 2** | `GET /api/jobs/my-jobs` | UC-52, UC-55<br>SRS 7.1 | Truy vấn danh sách tin tuyển dụng của riêng Recruiter đang đăng nhập với `.AsNoTracking()`, tìm kiếm, lọc đa tiêu chí, phân trang `PaginatedResult<T>` và tổng hợp số ca/chỉ tiêu/đơn ứng tuyển. |
| **Chặng 3** | `GET /api/jobs/{id}/manage` | UC-56<br>SDD III.1.4 | Kiểm tra quyền sở hữu tài nguyên (`Resource Ownership` $\rightarrow$ `403 Forbidden`); Eager Loading nhiều nhánh (`Include` / `ThenInclude`) và thống kê trạng thái đơn ứng tuyển trên từng ca làm việc. |
| **Chặng 4** | `PUT /api/jobs/{id}` | UC-54, UC-50<br>SDD IV.4.3 | Kỹ thuật **Collection Diffing** theo `Shift.Id`; bảo vệ các ca làm việc và tiêu chí AI đã có ứng viên nộp đơn (`409 Conflict`); tự động đặt lại `AiModerationStatus = PENDING` khi nội dung văn bản thay đổi; hỗ trợ xuất bản từ `DRAFT` sang `OPEN`. |
| **Chặng 5** | `PATCH /api/jobs/{id}/visibility` | UC-57<br>SDD 3.16 | Tách biệt cờ hiển thị `IsHidden` khỏi vòng đời `JobStatus`; ngăn chặn Recruiter tự ý mở ẩn khi tin đăng đã bị từ chối bởi AI hoặc Manager. |
| **Chặng 6** | `JobExpirationWorker`<br>`ExpireOverdueJobsHandler` | SDD III.3.3 | Cách dùng `IServiceScopeFactory` bên trong `BackgroundService` (Singleton) để gọi Handler/Repository (Scoped) định kỳ mỗi 5 phút nhằm chuyển các tin `OPEN` quá hạn sang `EXPIRED`. |
| **Chặng 7** | `POST /api/jobs/{id:long}/close` | SDD 3.16 | Kiểm tra quyền sở hữu (`Resource Ownership`); ràng buộc chuyển đổi trạng thái vòng đời tin đăng chỉ cho phép đóng khi tin đang `OPEN` (`ErrorCode 4016`); chuyển trạng thái tin sang `CLOSED` và lưu database an toàn. |

---

## 🛡️ Bảng Ma Trận Tổng Quát Ràng Buộc Kiểm Thực (Validation Hardening Matrix)

Bảng tổng hợp chi tiết toàn bộ các quy tắc kiểm thực (Validation Rules) đã được hoàn thiện và đồng bộ xuyên suốt từ giao diện Frontend (`JobForm.tsx`, `CandidateDetail.tsx`) đến các lớp nghiệp vụ Backend (`JobPostingValidationRules.cs`, `JobCriteriaValidationRules.cs`, các Handlers và Domain Rules), đối chiếu trực tiếp với các yêu cầu kỹ thuật trong **SRS (Report 3)** và **SDD (Report 4)**:

### 1. Chi tiết kiểm thực từng trường dữ liệu

| STT | Tên trường (Field Name) | Kiểu dữ liệu / Format | Ràng buộc kiểm thực (Validation Rules) | Xử lý tại Backend (BE) | Xử lý tại Frontend (FE) | Mã lỗi / Thông điệp phản hồi | Căn cứ SRS / SDD / BR |
| :---: | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **1** | `Title`<br>(Tiêu đề công việc) | String (Unicode) | • Bắt buộc nhập (`NOT NULL`)<br>• Tối thiểu: **5 ký tự**<br>• Tối đa: **150 ký tự** (sau khi `Trim`) | `JobPostingValidationRules.ValidateCoreFields`<br>Báo lỗi vào dictionary `errors["Title"]` | `JobForm.tsx` (`submit`)<br>Chặn submit, đếm số ký tự `title.length/150` | `400 Bad Request`<br>• "Job title is required."<br>• "Job title must be at least 5 characters."<br>• "Job title cannot exceed 150 characters." | SDD 3.16<br>UC-53, UC-54 |
| **2** | `CategoryId`<br>(Ngành nghề tuyển dụng) | Integer (`long` FK) | • Bắt buộc chọn<br>• Giá trị nguyên: **`CategoryId > 0`** | `CreateJobPostingValidator`<br>`UpdateJobPostingValidator`<br>Gán `errors["CategoryId"]` | Dropdown Select trong `JobForm.tsx`<br>Hiển thị danh mục từ `GET /api/categories` | `400 Bad Request`<br>"A valid CategoryID greater than 0 is required." | SDD 3.16 (FK to `categories.id`) |
| **3** | `Description`<br>(Mô tả công việc & nhiệm vụ) | Text (Unicode) | • Bắt buộc nhập (`NOT NULL`)<br>• Tối thiểu: **10 ký tự**<br>• Tối đa: **2000 ký tự** | `JobPostingValidationRules.ValidateCoreFields`<br>Gán `errors["Description"]` | Textarea có `maxLength={2000}`<br>Bộ đếm `desc.length/2000`<br>Cảnh báo nếu `< 10` ký tự | `400 Bad Request`<br>• "Job description is required."<br>• "Job description must be at least 10 characters."<br>• "Job description cannot exceed 2000 characters." | SDD 3.16<br>UC-53, UC-54 |
| **4** | `Requirements`<br>(Yêu cầu khác đối với SV) | Text (Unicode) | • Không bắt buộc (cho phép `null`/rỗng)<br>• Nếu nhập: Tối đa **2000 ký tự** | `JobPostingValidationRules.ValidateCoreFields`<br>Gán `errors["Requirements"]` | Textarea có `maxLength={2000}`<br>Bộ đếm `req.length/2000` | `400 Bad Request`<br>"Requirements cannot exceed 2000 characters." | SDD 3.16 |
| **5** | `Address`<br>(Địa chỉ nơi làm việc) | String (Unicode) | • Bắt buộc nhập (`NOT NULL`)<br>• Tối thiểu: **5 ký tự**<br>• Tối đa: **255 ký tự** | `JobPostingValidationRules.ValidateCoreFields`<br>Gán `errors["Address"]` | Input có `maxLength={255}`<br>Bộ đếm `address.length/255` | `400 Bad Request`<br>• "Workplace address is required."<br>• "Workplace address must be at least 5 characters."<br>• "Workplace address cannot exceed 255 characters." | SDD 3.16 |
| **6** | `Salary` & `SalaryType`<br>(Mức lương & Đơn vị tính) | Decimal (VNĐ) + Enum (`SalaryType`) | • **Bắt buộc nhập (`NOT NULL`)**<br>• **Bắt buộc số nguyên** (không có thập phân)<br>• Giới hạn theo từng đơn vị tính:<br>&nbsp;&nbsp;+ **HOURLY (Giờ):** 10.000 – 1.000.000 VNĐ/giờ<br>&nbsp;&nbsp;+ **SHIFT (Ca):** 50.000 – 5.000.000 VNĐ/ca<br>&nbsp;&nbsp;+ **DAILY (Ngày):** 100.000 – 10.000.000 VNĐ/ngày<br>&nbsp;&nbsp;+ **MONTHLY (Tháng):** 1.000.000 – 50.000.000 VNĐ/tháng<br>&nbsp;&nbsp;+ **PROJECT (Dự án):** 50.000 – 100.000.000 VNĐ/dự án | `JobPostingValidationRules.ValidateCoreFields`<br>Kiểm tra `!salary.HasValue`, `Truncate(val) == val`<br>và giới hạn min/max tương ứng theo `SalaryType` | Input số `step={1000}` + Select `SalaryType`<br>Hiển thị format tiền tệ realtime kèm đơn vị (đ/giờ, đ/ca, đ/ngày, đ/tháng, đ/dự án) | `400 Bad Request`<br>• "Salary is required."<br>• "Salary must be a whole integer amount without decimals."<br>• "Salary for {SalaryType} must be between {min} and {max} VNĐ/{unit}." | SDD 3.16<br>BR-Nghiệp vụ tiền tệ VNĐ |
| **7** | `Latitude` & `Longitude`<br>(Tọa độ GPS bản đồ) | Double (WGS84) | • Hoặc cùng có, hoặc cùng rỗng<br>• Vĩ độ: **`-90 <= Latitude <= 90`**<br>• Kinh độ: **`-180 <= Longitude <= 180`** | `JobPostingValidationRules.ValidateCoreFields`<br>Tạo `Point(lng, lat) { SRID = 4326 }` | Tích hợp trong Accordion GPS<br>Cho phép nhập hoặc bấm Xóa tọa độ | `400 Bad Request`<br>• "Both Latitude and Longitude must be provided together..."<br>• "Latitude must be between -90 and 90."<br>• "Longitude must be between -180 and 180." | SDD IV.5.3<br>SRS 3.1.2 (Tìm việc theo bán kính) |
| **8** | `Shifts` (Số lượng ca làm)<br>(Danh sách ca làm việc) | Collection of TimeSlots | • Bắt buộc có **ít nhất 1 ca**<br>• Tối đa **10 ca làm việc** / tin | `JobPostingValidationRules.ValidateShifts`<br>Gán `errors["Shifts"]` | Nút "Thêm ca làm" chặn khi `shifts.length >= 10`<br>Cảnh báo trực quan | `400 Bad Request`<br>• "At least one work shift (job_time_slot) is required."<br>• "A job posting cannot contain more than 10 work shifts." | SDD 3.17<br>UC-53, UC-54 |
| **9** | `WorkDate` (Ngày làm ca) | Date (`yyyy-MM-dd`) | • Đối với ca mới: **Không được trong quá khứ** (`WorkDate >= Today`)<br>• Ca cũ (khi Update): Được bảo lưu | `JobPostingValidationRules.ValidateShifts`<br>Check `isCreate || !shift.Id.HasValue` | Date picker có `min={todayStr}`<br>Chặn thêm ca ngày quá khứ | `400 Bad Request`<br>"Shift #X: WorkDate (yyyy-MM-dd) cannot be in the past." | SRS 7.2 |
| **10** | `StartTime` & `EndTime`<br>(Khung giờ ca làm việc) | TimeSpan (`hh:mm:ss`) | • Không được trùng nhau (`StartTime != EndTime`)<br>• Hỗ trợ cả **ca trong ngày** (`StartTime < EndTime`) và **ca qua đêm** (`StartTime > EndTime`, kết thúc vào `WorkDate + 1 ngày`)<br>• Thời lượng tối thiểu: **$\ge 1$ giờ (60 phút)**<br>• Thời lượng tối đa: **$\le 10$ giờ (600 phút)** | `JobPostingValidationRules.ValidateShifts` + `ShiftTimeRules.GetShiftDuration`<br>So sánh với `MinShiftDuration` và `MaxShiftDuration` | Select giờ bắt đầu & kết thúc + `shiftTimeHelper.ts`<br>Hiển thị gợi ý `🌙 Ca làm qua đêm` & badge `🌙 Qua đêm → sáng DD/MM` | `400 Bad Request`<br>• "StartTime and EndTime must be valid times within 00:00-24:00 and cannot be identical."<br>• "Shift duration must be at least 1 hour..."<br>• "Shift duration cannot exceed 10 hours..." | SDD 3.17 (`chk_shift_time`: `start_time <> end_time`)<br>Bộ luật Lao động 2019 (Đ.106 - Giờ làm đêm 22:00-06:00) |
| **11** | `Overlap Shifts`<br>(Giao thoa khung giờ) | Range `[StartUtc, EndUtc)` | • Các ca làm việc **không được giao nhau** theo mốc thời gian thực (bao gồm cả trường hợp ca qua đêm ngày $D$ tràn sang sáng ngày $D+1$):<br>`StartUtc1 < EndUtc2 && StartUtc2 < EndUtc1` | `JobPostingValidationRules.ValidateShifts`<br>Quy đổi qua `VietnamTimeHelper.GetShiftIntervalUtc`, sort theo `StartUtc` và check giao thoa | Kiểm tra overlap bằng `getShiftIntervalMs` trong `shiftTimeHelper.ts` khi thêm ca và trong hàm `submit` | `400 Bad Request`<br>"Shift #A and Shift #B on yyyy-MM-dd overlap..." | UC-53 Alternative Flow A1 |
| **12** | `Vacancies` (Chỉ tiêu ca) | Integer | • Bắt buộc số nguyên: **$1 \le Vacancies \le 20$**<br>• Khi sửa: Không được giảm thấp hơn số người đã chốt (`Confirmed + Offered`) | `JobPostingValidationRules.ValidateShifts`<br>`UpdateJobPostingHandler` kiểm tra `minVac` | Input số lượng tuyển 1 – 20<br>Khóa nút giảm khi đã chạm ngưỡng `Confirmed` | `400 Bad Request` / `409 Conflict`<br>• "Vacancies must be an integer between 1 and 20."<br>• "Cannot reduce vacancies below current confirmed candidates." | SDD 3.17<br>UC-54 Business Rule |
| **14** | `CandidateCriteria`<br>(Tiêu chí sàng lọc AI) | List of Criteria | • Tối đa: **5 tiêu chí**<br>• Tên tiêu chí: **2 – 150 ký tự**<br>• Mô tả tiêu chí: **2 – 500 ký tự**<br>• **Không được trùng tên tiêu chí** (case-insensitive) | `JobCriteriaValidationRules.ValidateCriteria`<br>Dùng chung cho cả Create, Update Job và Update Job Criteria | Form thêm tiêu chí AI:<br>• Chặn thêm khi `criteria.length >= 5`<br>• Chặn trùng tên tiêu chí đã có | `400 Bad Request`<br>• "A job posting cannot have more than 5 custom screening criteria."<br>• "Criterion #X: Duplicate CriterionName 'Y' is not allowed." | SDD 3.19<br>UC-50 AI Screening |
| **15** | `ExpiredAtUtc`<br>(Hạn chót nộp đơn) | DateTime (UTC) | • Bắt buộc **lớn hơn thời điểm hiện tại** (`> UtcNow`)<br>• Không được muộn hơn ngày ca/ngày bắt đầu sớm nhất (`SpecificShift`, `RecurringParttime`) hoặc `Deadline` (`ProjectDeadline`) | `JobPostingValidationRules.ValidateDeadline` / `ValidateRecurringDeadline`<br>Check `ExpiredAtUtc > UtcNow` và `<= earliestDate` | Date & Time picker kết hợp<br>Chặn nếu muộn hơn ngày bắt đầu sớm nhất | `400 Bad Request`<br>"Job expiration time must be in the future." / "Application deadline cannot be after the earliest..." | BR-11, BR-12 |
| **16** | `ConfirmJobCompletion`<br>(Xác nhận hoàn thành ca) | Command | • Đơn ở trạng thái `CONFIRMED`<br>• **Ca làm việc phải kết thúc** (`NowUtc >= ShiftEndUtc`)<br>• **Trong khung giờ 72 giờ** (`NowUtc <= ShiftEndUtc + 72h`) | `ConfirmJobCompletionHandler.cs`<br>Kiểm tra `nowUtc < shiftEndUtc` và `nowUtc > shiftEndUtc.AddHours(72)` | `CandidateDetail.tsx`<br>Vô hiệu hóa nút bấm kèm thông báo nếu ca chưa kết thúc hoặc đã quá hạn 72h | `400 Bad Request`<br>• `ErrorCode 3012`: "Shift has not ended yet..."<br>• `ErrorCode 3017`: "Shift grace period (72 hours) has expired..." | BR-19 (72h Grace Period)<br>UC-Candidate Outcome |
| **17** | `ReportCandidateNoShow`<br>(Báo vắng mặt không lý do) | Command | • Đơn ở trạng thái `CONFIRMED`<br>• **Ca làm việc đã bắt đầu** (`NowUtc >= ShiftStartUtc`)<br>• **Trong khung giờ 72 giờ** (`NowUtc <= ShiftEndUtc + 72h`)<br>• **Lý do vắng mặt:** Tối thiểu **5 ký tự**, tối đa **500 ký tự** | `ReportCandidateNoShowHandler.cs`<br>Kiểm tra thời gian và `normalizedReason.Length < 5` | `CandidateDetail.tsx`<br>Modal nhập lý do có `minLength={5}`, `maxLength={500}` | `400 Bad Request`<br>• `ErrorCode 3018`: "No-show reason must be at least 5 characters."<br>• `ErrorCode 3016`: "No-show reason cannot exceed 500 characters." | BR-19<br>Chống spam lý do rỗng |

---

### 2. Kiến trúc Kiểm Thực Tối Ưu Hóa (Architectural Pattern)

```mermaid
flowchart TD
    subgraph Frontend["Frontend Layer (React / Vite)"]
        JF["JobForm.tsx\n- Realtime Character Counters\n- Input Type & Bounds Enforcing\n- Pre-submit Validation Map"]
        CD["CandidateDetail.tsx\n- Shift Status Timeline\n- 72h Grace Period Enforcer\n- Reason Length Validator"]
    end

    subgraph BackendAPI["Backend API Layer"]
        CTRL["JobsController.cs / RecruiterController.cs"]
        MDW["Global Exception Middleware\n(Converts ValidationException to HTTP 400 JSON)"]
    end

    subgraph AppLayer["Backend Application Layer"]
        CJV["CreateJobPostingValidator.cs\n(Slim Orchestrator)"]
        UJV["UpdateJobPostingValidator.cs\n(Slim Orchestrator)"]
        JPVR["JobPostingValidationRules.cs (Static)\n- ValidateCoreFields\n- ValidateShifts\n- ValidateDeadline"]
        JCVR["JobCriteriaValidationRules.cs (Static)\n- ValidateCriteria (AI)"]
        CH["ConfirmJobCompletionHandler.cs\n(72h Shift Lifecycle Check)"]
        RH["ReportCandidateNoShowHandler.cs\n(5-500 char reason + 72h Check)"]
    end

    JF -->|POST / PUT JSON| CTRL
    CD -->|POST Action JSON| CTRL
    CTRL --> CJV & UJV & CH & RH
    CJV --> JPVR & JCVR
    UJV --> JPVR & JCVR
    CJV -.->|Throws| MDW
    UJV -.->|Throws| MDW
    JPVR -.->|Populates errors dictionary| CJV & UJV
```

> [!TIP]
> **Điểm ưu việt của thiết kế tái cấu trúc:**
> 1. **Zero Logic Drift:** Không còn sự sai lệch về điều kiện biên giữa Tạo tin và Cập nhật tin nhờ sử dụng chung lớp tĩnh `JobPostingValidationRules`.
> 2. **Phòng thủ đa lớp (Defense-in-depth):** Mọi điều kiện biên đều được kiểm tra ngay trên Frontend để tạo phản hồi tức thì cho người dùng, đồng thời được chốt chặn nghiêm ngặt tại Backend nhằm ngăn chặn hoàn toàn việc bypass qua API trực tiếp.
> 3. **Bảo toàn 100% kiểm thử:** Hệ thống vượt qua toàn bộ bộ test tự động liên quan (Application, TrackAsia Integration, Web Map Discovery và Flutter Mobile).

---

## 📍 Phụ Lục Cập Nhật (26/11/2026): Định Vị 2 Chiều, Reverse Geocoding & `LocationSource`

Để đồng bộ hoàn toàn giữa **Đăng tin / Sửa tin Recruiter**, **Bản đồ quét việc (Job Map Discovery)** và **Địa chỉ Job Seeker** trên cả Backend, Web và Flutter Mobile, các quy tắc sau đã được bổ sung:

1. **Endpoint Reverse Geocoding mới (`POST /api/locations/reverse-geocode`):**
   - Nhận `{ "latitude": double, "longitude": double }` (kiểm tra `[-90, 90]`, `[-180, 180]`, chặn `NaN`/`Infinity`), gọi TrackAsia v2 `/api/v2/geocode/json?latlng={lat},{lng}&new_admin=true&include_old_admin=true&size=1` và trả về `GeocodeResultDto` kèm `IsFallback` (`true` khi thiếu API key, `false` khi gọi API thật).
   - Dùng cho Mobile Recruiter (`recruiter_create_job_screen.dart`), Mobile Job Seeker (`edit_account_screen.dart`) khi chạm bản đồ/lấy GPS, và fallback tự điền địa chỉ trong `UpdateAddressHandler`.
2. **Trường mới trong `POST /api/jobs` & `PUT /api/jobs/{id}`:**
   - `LocationOrigin` (`Unchanged` | `RecruiterConfirmedPin` | `GeocodedAddress` | `FallbackCoordinate`, mặc định `Unchanged` khi sửa tin) và `IsGeocodeFallback` (`bool`, mặc định `false`).
   - **Rule `BR-JMAP-01`:** Khi sửa tin mà không đổi địa chỉ/tọa độ (`LocationOrigin = Unchanged`), `UpdateJobPostingHandler` giữ nguyên `Location`, `LocationSource`, `LocationConfirmedAtUtc` và mã khu vực cũ.
   - **Rule `P1-1`:** Khi đổi `Address` mới nhưng tọa độ gửi lên giống tọa độ cũ và không có `RecruiterConfirmedPin`, BE từ chối tọa độ cũ và tự động geocode lại `newAddress` + gọi `IAdminAreaResolver` cập nhật `ProvinceCode`, `WardCode`, `LegacyDistrictCode`.
3. **Trường mới trả về trong `GET /api/jobs/{id}/manage` (`RecruiterJobDetailDto`):**
   - Bổ sung `LocationSource`, `LocationConfirmedAtUtc`, `ProvinceCode`, `WardCode`, `LegacyDistrictCode`.
   - Web (`JobForm.tsx`) và Mobile (`recruiter_create_job_screen.dart`) chỉ hiển thị badge xanh **`✓ Đã xác thực bản đồ`** khi `locationSource == RECRUITER_CONFIRMED_PIN`, còn lại hiển thị **`📍 Vị trí ước tính`**; đồng thời chặn nạp tọa độ fallback (`isFallback == true`) vào form/bản đồ.
4. **Luồng tin làm việc từ xa (`IsRemote = true`):**
   - BE gán `LocationSource = FallbackCoordinate` và để trống mã tỉnh/phường; bản đồ quét việc loại tin `IsRemote = true` khỏi tập ghim tọa độ nhưng đếm và hiển thị riêng trong cụm `+N Online`.


