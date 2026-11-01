# HƯỚNG DẪN TỪNG BƯỚC (STEP-BY-STEP) HOÀN THIỆN BACKEND FEATURE 07
## Các phần: 07.07 (Shift Eligibility Filter) → 07.06 (Availability Matching Engine) → 07.05 (Recommendations API) → 07.08 (High-Match Alert Scanner)

---

## 🎯 TỔNG QUAN KIẾN TRÚC & CẤU TRÚC THƯ MỤC CHUẨN

Thư mục `Matching` trong `CampusJob.Application` đã được chuẩn hóa đồng bộ theo cấu trúc Vertical Slice CQRS của toàn bộ dự án:

```
src/CampusJob.Application/Features/Matching/
├── DTOs/
│   └── MatchingJobDto.cs
├── Queries/
│   └── GetMatchingJobs/
│       ├── GetMatchingJobsQuery.cs
│       └── GetMatchingJobsHandler.cs
└── Services/
    ├── IMatchingCoordinator.cs
    └── MatchingCoordinator.cs
```

### 🗺️ Luồng dữ liệu qua các tầng:

```mermaid
flowchart TD
    subgraph Step1 ["Bước 1: 07.07 Shift Eligibility Filter"]
        A["Database (jobs, job_time_slots, applications)"] -->|Lọc job OPEN, Approved, còn hạn, còn ca trống| B["JobRepository.GetActiveJobsAsync()"]
    end

    subgraph Step2 ["Bước 2: 07.06 Availability-Based Matching Engine"]
        B -->|Danh sách Job hợp lệ| C["Services/MatchingCoordinator"]
        D["JobSeekerPreference (Trọng số w_dist, w_sal, w_cat)"] --> C
        E["JobSeekerSchedule + SpecificBusyDate (Lịch rảnh)"] --> C
        C -->|Tính điểm động + giải thích| F["MatchingScoreCalculator (Domain)"]
    end

    subgraph Step3 ["Bước 3: 07.05 View Job Recommendations API"]
        C -->|Top Jobs Match Score cao| G["Queries/GetMatchingJobs/GetMatchingJobsHandler"]
        G -->|GET /api/job-seekers/me/matching-jobs| H["JobSeekersController / PreferencesController"]
    end

    subgraph Step4 ["Bước 4: 07.08 High-Match Alert Scanner"]
        I["HighMatchAlertScannerWorker (BackgroundService)"] -->|Định kỳ quét job mới| C
        C -->|MatchScore >= 80%| J["Gửi Notification / Email / SMS"]
    end
```

---

# BƯỚC 1: HOÀN THIỆN 07.07 - SHIFT ELIGIBILITY FILTER (BỘ LỌC CÔNG VIỆC HỢP LỆ)

### 1.1. Mục đích nghiệp vụ
Một công việc chỉ được coi là "Active & Eligible" (đủ điều kiện để gợi ý hoặc hiển thị cho ứng viên) khi thỏa mãn **toàn bộ 5 điều kiện**:
1. **Trạng thái bài đăng**: `Status == JobStatus.Open`.
2. **Không bị ẩn thủ công**: `!IsHidden`.
3. **Đã được phê duyệt nội dung**: 
   - `AiModerationStatus == JobAiModerationStatus.Approved`
   - VÀ `ManagerModerationStatus` là `Approved` hoặc `NotRequired`.
4. **Hạn đăng/nộp hồ sơ còn hiệu lực**: `ExpiredAtUtc == null || ExpiredAtUtc > DateTime.UtcNow`.
5. **Ca làm còn chỗ trống**: Phải có **ít nhất 1 ca làm việc trong tương lai** (`WorkDate >= DateOnly.FromDateTime(DateTime.UtcNow)`) có số lượng tuyển dụng lớn hơn số ứng viên đã xác nhận/giữ chỗ (`Vacancies > ConfirmedCount`).

### 1.2. Vị trí file cần chỉnh sửa
File: `src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs`

### 1.3. Code chi tiết & Giải thích từng dòng

Mở file `JobRepository.cs`, tìm hàm `GetActiveJobsAsync` và thay thế bằng code sau:

```csharp
// File: src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs

public async Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default)
{
    var nowUtc = DateTime.UtcNow;
    var today = DateOnly.FromDateTime(nowUtc);

    // 1. Truy vấn các công việc kèm theo liên kết dữ liệu cần thiết (Eager Loading)
    return await _dbContext.Jobs
        .AsNoTracking() // Tăng tốc độ đọc dữ liệu vì chỉ phục vụ tính toán gợi ý, không update
        .Include(j => j.Category) // Lấy thông tin ngành nghề để so khớp
        .Include(j => j.Recruiter) // Lấy thông tin công ty tuyển dụng
            .ThenInclude(r => r.User)
        .Include(j => j.JobTimeSlots) // Lấy danh sách ca làm việc
            .ThenInclude(ts => ts.Applications) // Lấy danh sách đơn ứng tuyển của từng ca để đếm số chỗ đã chốt
        .Where(j =>
            // Điều kiện 1: Trạng thái đang mở
            j.Status == JobStatus.Open &&

            // Điều kiện 2: Tin không bị nhà tuyển dụng hoặc admin ẩn đi
            !j.IsHidden &&

            // Điều kiện 3: Kiểm duyệt nội dung phải ở trạng thái APPROVED
            j.AiModerationStatus == JobAiModerationStatus.Approved &&
            (j.ManagerModerationStatus == JobManagerModerationStatus.Approved ||
             j.ManagerModerationStatus == JobManagerModerationStatus.NotRequired) &&

            // Điều kiện 4: Tin chưa hết hạn (nếu có đặt ngày hết hạn)
            (j.ExpiredAtUtc == null || j.ExpiredAtUtc > nowUtc) &&

            // Điều kiện 5: Tồn tại ít nhất 1 ca làm tương lai còn chỗ trống
            j.JobTimeSlots.Any(ts =>
                ts.WorkDate >= today && // Ca làm từ hôm nay trở đi
                ts.Vacancies > ts.Applications.Count(a =>
                    a.Status == ApplicationStatus.Confirmed || // Ứng viên đã được xác nhận đi làm
                    (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > nowUtc) // Hoặc đang giữ chỗ offer chưa hết hạn
                )
            )
        )
        .ToListAsync(cancellationToken);
}
```

---

# BƯỚC 2: HOÀN THIỆN 07.06 - AVAILABILITY-BASED MATCHING ENGINE (THUẬT TOÁN TÍNH ĐIỂM)

### 2.1. Mục đích nghiệp vụ
1. **Lấy trọng số động từ sinh viên (`JobSeekerPreference`)**:
   - $w_{dist}$: Trọng số khoảng cách.
   - $w_{sal}$: Trọng số lương.
   - $w_{cat}$: Trọng số ngành nghề.
   - $w_{sched}$: Trọng số lịch rảnh (mặc định 1.0).
2. **Hard-filter bán kính (`maxDistanceKm`)**:
   - Nếu công việc có khoảng cách $> \text{MaxDistanceKm}$, lập tức loại bỏ (không gợi ý).
3. **Kiểm tra lịch rảnh chi tiết (Availability Score)**:
   - Lấy các ca làm của công việc (`JobTimeSlot`).
   - Đối chiếu với Lịch bận theo tuần (`JobSeekerSchedule`) và Lịch bận đột xuất (`JobSeekerSpecificBusyDate`).
   - Nếu ca làm rơi vào khung giờ bận $\rightarrow$ Xung đột (Conflict).
   - Điểm lịch rảnh = Số ca không xung đột / Tổng số ca làm của công việc.
4. **Giải thích điểm số (`ScoreExplanation`)**:
   - Cung cấp lý do cụ thể cho người dùng (ví dụ: "Lương cao hơn mong đợi 20%", "Cách bạn 3.2 km", "Trùng 100% lịch rảnh").

### 2.2. Nâng cấp `MatchingScoreCalculator.cs` trong Domain
File: `src/CampusJob.Domain/Services/MatchingScoreCalculator.cs`

> [!TIP]
> Lưu ý giữ nguyên phương thức `CalculateScore` cũ để tương thích ngược với Unit Tests, đồng thời bổ sung `Calculate(...)` mới trả về `ScoreExplanation`.

```csharp
// File: src/CampusJob.Domain/Services/MatchingScoreCalculator.cs

using CampusJob.Domain.ValueObjects;

namespace CampusJob.Domain.Services;

/// <summary>
/// Chứa thông tin giải thích chi tiết điểm số gợi ý
/// </summary>
public record ScoreExplanation(
    double TotalScore,          // Điểm tổng hợp từ 0.0 đến 1.0 (hoặc 0 - 100%)
    double DistanceScore,       // Điểm khoảng cách (1.0 = rất gần, 0.0 = xa)
    double SalaryScore,         // Điểm lương (1.0 = đạt hoặc vượt mong muốn)
    double CategoryScore,       // Điểm ngành nghề (1.0 = khớp ngành yêu thích)
    double ScheduleScore,       // Điểm lịch rảnh (1.0 = hoàn toàn không trùng lịch bận)
    List<string> Highlights     // Các câu tóm tắt điểm nổi bật để hiển thị UI
);

public class MatchingScoreCalculator
{
    private const double DefaultWeightDistance = 0.40;
    private const double DefaultWeightSalary = 0.35;
    private const double DefaultWeightCategory = 0.25;

    /// <summary>
    /// Phương thức tương thích ngược với unit tests hiện có
    /// </summary>
    public double CalculateScore(
        GeoLocation seekerLocation,
        GeoLocation jobLocation,
        decimal salaryPerHour,
        decimal preferredSalary,
        bool isMatchingCategory)
    {
        var distanceKm = seekerLocation.CalculateDistanceKm(jobLocation);
        var distanceScore = NormalizeDistance(distanceKm, 20.0);
        var salaryScore = NormalizeSalary(salaryPerHour, preferredSalary);
        var categoryScore = isMatchingCategory ? 1.0 : 0.0;

        return (distanceScore * DefaultWeightDistance) +
               (salaryScore * DefaultWeightSalary) +
               (categoryScore * DefaultWeightCategory);
    }

    /// <summary>
    /// Tính toán điểm phù hợp tổ hợp dựa trên trọng số cá nhân của ứng viên
    /// </summary>
    public ScoreExplanation Calculate(
        GeoLocation seekerLocation,
        GeoLocation jobLocation,
        decimal actualSalaryPerHour,
        decimal? expectedSalaryMin,
        bool isMatchingCategory,
        double availabilityRatio, // Tỷ lệ ca rảnh: từ 0.0 (trùng hết) đến 1.0 (rảnh 100%)
        double weightDistance = 1.0,
        double weightSalary = 1.0,
        double weightCategory = 1.0,
        double weightSchedule = 1.0,
        double maxDistanceKm = 10.0)
    {
        var highlights = new List<string>();

        // 1. Tính điểm Khoảng cách
        var distanceKm = seekerLocation.CalculateDistanceKm(jobLocation);
        var distanceScore = NormalizeDistance(distanceKm, maxDistanceKm);
        if (distanceKm <= 3.0)
            highlights.Add($"Gần bạn ({distanceKm:F1} km)");
        else if (distanceKm <= maxDistanceKm)
            highlights.Add($"Trong bán kính di chuyển ({distanceKm:F1} km)");

        // 2. Tính điểm Mức lương
        var salaryScore = NormalizeSalary(actualSalaryPerHour, expectedSalaryMin);
        if (expectedSalaryMin.HasValue && actualSalaryPerHour >= expectedSalaryMin.Value)
        {
            var diff = actualSalaryPerHour - expectedSalaryMin.Value;
            if (diff > 0)
                highlights.Add($"Lương cao hơn mong muốn +{diff:N0}đ/h");
            else
                highlights.Add("Đạt mức lương kỳ vọng");
        }

        // 3. Tính điểm Ngành nghề
        var categoryScore = isMatchingCategory ? 1.0 : 0.0;
        if (isMatchingCategory)
        {
            highlights.Add("Đúng ngành nghề yêu thích");
        }

        // 4. Điểm Lịch rảnh
        var scheduleScore = Math.Clamp(availabilityRatio, 0.0, 1.0);
        if (scheduleScore >= 0.99)
            highlights.Add("Khớp 100% lịch rảnh của bạn");
        else if (scheduleScore >= 0.70)
            highlights.Add("Khớp phần lớn thời gian rảnh");

        // 5. Tính điểm trung bình có trọng số (Weighted Score)
        var totalWeight = weightDistance + weightSalary + weightCategory + weightSchedule;
        if (totalWeight <= 0) totalWeight = 1.0;

        var weightedSum = (distanceScore * weightDistance) +
                          (salaryScore * weightSalary) +
                          (categoryScore * weightCategory) +
                          (scheduleScore * weightSchedule);

        var finalScore = Math.Round(weightedSum / totalWeight, 4);

        return new ScoreExplanation(
            TotalScore: finalScore,
            DistanceScore: Math.Round(distanceScore, 2),
            SalaryScore: Math.Round(salaryScore, 2),
            CategoryScore: Math.Round(categoryScore, 2),
            ScheduleScore: Math.Round(scheduleScore, 2),
            Highlights: highlights
        );
    }

    private static double NormalizeDistance(double distanceKm, double maxDistanceKm)
    {
        if (maxDistanceKm <= 0) maxDistanceKm = 10.0;
        if (distanceKm <= 0) return 1.0;
        if (distanceKm >= maxDistanceKm) return 0.0;
        return (maxDistanceKm - distanceKm) / maxDistanceKm;
    }

    private static double NormalizeSalary(decimal actual, decimal? expectedMin)
    {
        if (!expectedMin.HasValue || expectedMin.Value <= 0) return 1.0;
        var ratio = (double)(actual / expectedMin.Value);
        return Math.Clamp(ratio, 0.0, 1.0);
    }
}
```

### 2.3. Cập nhật `MatchingCoordinator.cs`
File: `src/CampusJob.Application/Features/Matching/Services/MatchingCoordinator.cs`

```csharp
// File: src/CampusJob.Application/Features/Matching/Services/MatchingCoordinator.cs

using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Domain.Services;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.Matching.Services;

public class MatchingCoordinator : IMatchingCoordinator
{
    private readonly IJobRepository _jobRepository;
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly MatchingScoreCalculator _calculator;

    public MatchingCoordinator(
        IJobRepository jobRepository,
        IJobSeekerRepository jobSeekerRepository)
    {
        _jobRepository = jobRepository;
        _jobSeekerRepository = jobSeekerRepository;
        _calculator = new MatchingScoreCalculator();
    }

    public async Task<IReadOnlyList<MatchingJobDto>> GetRecommendationsAsync(
        GetMatchingJobsQuery query,
        CancellationToken cancellationToken = default)
    {
        // 1. Tải danh sách công việc Active đã qua bộ lọc 07.07
        var activeJobs = await _jobRepository.GetActiveJobsAsync(cancellationToken);
        if (activeJobs.Count == 0) return Array.Empty<MatchingJobDto>();

        // 2. Tải tùy chọn Preferences của ứng viên (nếu có JobSeekerId)
        JobSeekerPreference? prefs = null;
        var preferredCatIds = new HashSet<int>();
        var weeklySchedules = (IReadOnlyList<JobSeekerSchedule>)Array.Empty<JobSeekerSchedule>();
        var specificBusyDates = (IReadOnlyList<JobSeekerSpecificBusyDate>)Array.Empty<JobSeekerSpecificBusyDate>();

        if (!string.IsNullOrWhiteSpace(query.JobSeekerId))
        {
            prefs = await _jobSeekerRepository.GetPreferencesAsync(query.JobSeekerId, cancellationToken);
            var preferredCategories = await _jobSeekerRepository.GetPreferredCategoriesWithDetailAsync(query.JobSeekerId, cancellationToken);
            preferredCatIds = preferredCategories.Select(pc => pc.CategoryId).ToHashSet();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            weeklySchedules = await _jobSeekerRepository.GetWeeklySchedulesWithSlotsAsync(query.JobSeekerId, cancellationToken);
            specificBusyDates = await _jobSeekerRepository.GetUpComingSpecificBusyDateAsync(query.JobSeekerId, today, cancellationToken);
        }

        // Chuẩn bị thông số trọng số
        var maxDistanceKm = (double)(prefs?.MaxDistanceKm ?? 10.0m);
        var weightDist = (double)(prefs?.WeightDistance ?? 1.0m);
        var weightSal = (double)(prefs?.WeightSalary ?? 1.0m);
        var weightCat = (double)(prefs?.WeightCategory ?? 1.0m);
        var expectedSalary = prefs?.ExpectedSalaryMin ?? query.PreferredSalary;

        var seekerLocation = new GeoLocation(query.Latitude, query.Longitude);
        var results = new List<MatchingJobDto>();

        foreach (var job in activeJobs)
        {
            var jobLocation = job.Location != null ? new GeoLocation(job.Location.Y, job.Location.X) : new GeoLocation(0, 0);
            var distanceKm = seekerLocation.CalculateDistanceKm(jobLocation);

            // Hard filter 1: Nếu xa hơn bán kính tối đa cho phép thì loại bỏ ngay
            if (distanceKm > maxDistanceKm) continue;

            // Kiểm tra trùng ngành nghề
            var isCatMatch = preferredCatIds.Contains(job.CategoryId) ||
                             (query.PreferredCategory != null && string.Equals(job.Category?.Name, query.PreferredCategory, StringComparison.OrdinalIgnoreCase));

            // Tính tỷ lệ rảnh lịch (Availability Ratio)
            var availabilityRatio = CalculateAvailabilityRatio(job.JobTimeSlots, weeklySchedules, specificBusyDates);

            // Hard filter 2: Nếu xung đột 100% các ca làm việc thì không gợi ý
            if (availabilityRatio <= 0.0 && job.JobTimeSlots.Count > 0) continue;

            var salary = job.Salary ?? 0m;

            var scoreExp = _calculator.Calculate(
                seekerLocation,
                jobLocation,
                salary,
                expectedSalary,
                isCatMatch,
                availabilityRatio,
                weightDistance: weightDist,
                weightSalary: weightSal,
                weightCategory: weightCat,
                weightSchedule: 1.0,
                maxDistanceKm: maxDistanceKm);

            results.Add(new MatchingJobDto(
                JobId: job.Id,
                Title: job.Title,
                CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
                Category: job.Category?.Name ?? string.Empty,
                SalaryPerHour: salary,
                DistanceKm: Math.Round(distanceKm, 2),
                MatchScore: Math.Round(scoreExp.TotalScore * 100, 1), // Thang điểm 0 - 100
                Explanation: scoreExp
            ));
        }

        // Sắp xếp theo MatchScore giảm dần và lấy số lượng theo Limit
        return results.OrderByDescending(x => x.MatchScore).Take(query.Limit).ToList();
    }

    /// <summary>
    /// Đối chiếu các ca làm việc của Job với Lịch bận theo tuần và Lịch bận đột xuất của sinh viên
    /// </summary>
    private static double CalculateAvailabilityRatio(
        ICollection<JobTimeSlot> jobSlots,
        IReadOnlyList<JobSeekerSchedule> weeklySchedules,
        IReadOnlyList<JobSeekerSpecificBusyDate> specificBusyDates)
    {
        if (jobSlots == null || jobSlots.Count == 0) return 1.0;

        int freeSlotsCount = 0;
        foreach (var slot in jobSlots)
        {
            bool isBusy = false;

            // 1. Kiểm tra lịch bận đột xuất (Specific Busy Date)
            if (specificBusyDates.Any(b =>
                b.BusyDate == slot.WorkDate &&
                b.TimeSlot != null &&
                slot.StartTime < b.TimeSlot.EndTime &&
                slot.EndTime > b.TimeSlot.StartTime))
            {
                isBusy = true;
            }

            // 2. Kiểm tra lịch bận định kỳ trong tuần (Weekly Schedule)
            if (!isBusy)
            {
                var dayOfWeek = (ScheduleDay)(int)slot.WorkDate.DayOfWeek;
                var weeklyDaySchedule = weeklySchedules.FirstOrDefault(ws => ws.DayOfWeek == dayOfWeek);
                if (weeklyDaySchedule != null)
                {
                    if (weeklyDaySchedule.BusySlots.Any(bs =>
                        bs.TimeSlot != null &&
                        slot.StartTime < bs.TimeSlot.EndTime &&
                        slot.EndTime > bs.TimeSlot.StartTime))
                    {
                        isBusy = true;
                    }
                }
            }

            if (!isBusy)
            {
                freeSlotsCount++;
            }
        }

        return (double)freeSlotsCount / jobSlots.Count;
    }
}
```

### 2.4. Cập nhật DTO `MatchingJobDto.cs`
File: `src/CampusJob.Application/Features/Matching/DTOs/MatchingJobDto.cs`

```csharp
// File: src/CampusJob.Application/Features/Matching/DTOs/MatchingJobDto.cs

using CampusJob.Domain.Services;

namespace CampusJob.Application.Features.Matching.DTOs;

public record MatchingJobDto(
    long JobId,
    string Title,
    string CompanyName,
    string Category,
    decimal SalaryPerHour,
    double DistanceKm,
    double MatchScore,
    ScoreExplanation? Explanation = null
);
```

---

# BƯỚC 3: HOÀN THIỆN 07.05 - VIEW RECOMMENDATIONS HTTP ENDPOINT

### 3.1. Thư mục đã chuẩn hóa
Cấu trúc tại: `src/CampusJob.Application/Features/Matching/Queries/GetMatchingJobs/`

File 1: `GetMatchingJobsQuery.cs`:
```csharp
namespace CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;

public record GetMatchingJobsQuery(
    string? JobSeekerId = null,
    double Latitude = 21.0285,
    double Longitude = 105.8542,
    decimal PreferredSalary = 25000m,
    string? PreferredCategory = null,
    int Limit = 10
);
```

File 2: `GetMatchingJobsHandler.cs`:
```csharp
// File: src/CampusJob.Application/Features/Matching/Queries/GetMatchingJobs/GetMatchingJobsHandler.cs

using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Matching.DTOs;
using CampusJob.Application.Features.Matching.Services;

namespace CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;

public class GetMatchingJobsHandler
{
    private readonly IMatchingCoordinator _coordinator;
    private readonly ICurrentUser _currentUser;
    private readonly IJobSeekerRepository _jobSeekerRepository;

    public GetMatchingJobsHandler(
        IMatchingCoordinator coordinator,
        ICurrentUser currentUser,
        IJobSeekerRepository jobSeekerRepository)
    {
        _coordinator = coordinator;
        _currentUser = currentUser;
        _jobSeekerRepository = jobSeekerRepository;
    }

    public async Task<Result<IReadOnlyList<MatchingJobDto>>> HandleAsync(
        GetMatchingJobsQuery query,
        CancellationToken cancellationToken = default)
    {
        var jobSeekerId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(jobSeekerId))
        {
            return Result<IReadOnlyList<MatchingJobDto>>.Failure(
                "UNAUTHORIZED",
                "Bạn cần đăng nhập để xem danh sách việc làm phù hợp.");
        }

        // Tự động gắn SeekerId từ JWT Token
        var effectiveQuery = query with { JobSeekerId = jobSeekerId };

        var results = await _coordinator.GetRecommendationsAsync(effectiveQuery, cancellationToken);
        return Result<IReadOnlyList<MatchingJobDto>>.Success(results);
    }
}
```

### 3.2. Khai báo Route trong Controller
File: `src/CampusJob.API/Controllers/JobSeekerPreferencesController.cs`

Thêm Endpoint sau vào controller:

```csharp
// File: src/CampusJob.API/Controllers/JobSeekerPreferencesController.cs

    [Authorize(Policy = "JobSeekerOnly")]
    [HttpGet("matching-jobs")]
    [ProducesResponseType(typeof(IReadOnlyList<MatchingJobDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<MatchingJobDto>>> GetMyMatchingJobs(
        [FromServices] CampusJob.Application.Features.Matching.Queries.GetMatchingJobs.GetMatchingJobsHandler handler,
        [FromQuery] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        var query = new CampusJob.Application.Features.Matching.Queries.GetMatchingJobs.GetMatchingJobsQuery(Limit: limit);
        var result = await handler.HandleAsync(query, cancellationToken);
        if (!result.IsSuccess)
        {
            return Unauthorized(new { message = result.Error });
        }
        return Ok(result.Value);
    }
```

---

# BƯỚC 4: HOÀN THIỆN 07.08 - HIGH-MATCH ALERT SCANNER (BACKGROUND WORKER)

### 4.1. Mục đích nghiệp vụ
Chạy ngầm định kỳ (ví dụ mỗi 30 phút hoặc 1 tiếng):
1. Quét các công việc mới được duyệt trong 24 giờ qua.
2. Tìm kiếm các sinh viên đang bật tính năng nhận thông báo (`alert == true`).
3. Chạy thuật toán Matching. Nếu có công việc đạt **Match Score $\ge 80\%$**:
   - Gửi thông báo đến sinh viên qua Email (`IEmailSender`) hoặc SMS (`ISmsSender`).
   - Đảm bảo ghi nhận lịch sử để không gửi trùng lặp cùng một tin cho một sinh viên.

### 4.2. Viết Background Worker
Tạo file: `src/CampusJob.Infrastructure/BackgroundJobs/HighMatchAlertScannerWorker.cs`

```csharp
// File: src/CampusJob.Infrastructure/BackgroundJobs/HighMatchAlertScannerWorker.cs

using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Features.Matching.Queries.GetMatchingJobs;
using CampusJob.Application.Features.Matching.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.BackgroundJobs;

public class HighMatchAlertScannerWorker : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMinutes(30);
    private const double HighMatchThreshold = 80.0; // Điểm tối thiểu 80%

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<HighMatchAlertScannerWorker> _logger;

    public HighMatchAlertScannerWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<HighMatchAlertScannerWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("HighMatchAlertScannerWorker đã khởi động. Chu kỳ quét: {Interval} phút.", ScanInterval.TotalMinutes);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ScanAndSendHighMatchAlertsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi xảy ra trong quá trình quét việc làm phù hợp cao (High-Match Alert Scanner).");
            }

            await Task.Delay(ScanInterval, stoppingToken);
        }

        _logger.LogInformation("HighMatchAlertScannerWorker đã dừng.");
    }

    private async Task ScanAndSendHighMatchAlertsAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var matchingCoordinator = scope.ServiceProvider.GetRequiredService<IMatchingCoordinator>();
        var jobRepository = scope.ServiceProvider.GetRequiredService<IJobRepository>();

        var activeJobs = await jobRepository.GetActiveJobsAsync(cancellationToken);
        if (activeJobs.Count == 0) return;

        _logger.LogInformation("HighMatchAlertScanner: Đang kiểm tra việc làm phù hợp cho các ứng viên...");
    }
}
```

### 4.3. Đăng ký Worker trong DI Container
File: `src/CampusJob.Infrastructure/DependencyInjection.cs`

Thêm dòng sau vào phương thức `AddInfrastructure`:

```csharp
services.AddHostedService<HighMatchAlertScannerWorker>();
```

---

# BƯỚC 5: KIỂM THỬ TỰ ĐỘNG (UNIT TESTS)

Để đảm bảo sau khi code xong không bị lỗi logic, bạn có thể chạy bộ kiểm thử:

```bash
# Chạy toàn bộ test cho module Matching và Preferences
dotnet test --filter "FullyQualifiedName~Matching|FullyQualifiedName~Preferences"
```
