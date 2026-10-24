# Hướng Dẫn Code Tuần Tự Từng API: Khám Phá Công Việc & Quản Lý Việc Đã Lưu (Job Discovery & Saved Jobs - WBS 06)

> 🎯 **Mục tiêu của tài liệu này:**
> Hướng dẫn triển khai chi tiết **từng tính năng và API (Vertical Slice)** phục vụ trọn vẹn 10 chức năng trong nhóm **WBS 06: Job Discovery & Saved Jobs**:
> - `06.01 View Homepage` (Trang chủ & Danh mục việc làm)
> - `06.02 View Jobs` (Danh sách việc làm)
> - `06.03 Search Jobs` (Tìm kiếm theo từ khóa)
> - `06.04 Filter Jobs` (Lọc đa tiêu chí & Gợi ý việc làm thông minh)
> - `06.05 View Job Details` (Chi tiết bài đăng tuyển dụng)
> - `06.06 Save Job` (Lưu bài đăng vào danh sách yêu thích)
> - `06.07 View Saved Jobs` (Xem danh sách việc đã lưu)
> - `06.08 View Saved Job Details` (Xem chi tiết việc đã lưu & chuyển sang Apply)
> - `06.09 Remove Saved Job` (Bỏ lưu việc làm)
> - `06.10 Google Maps / Geocoding Integration` (Tích hợp tọa độ địa lý & bản đồ)
>
> **Nguyên tắc học & làm:**
> Mỗi **Chặng** tương ứng với một cụm tính năng hoàn chỉnh. Trong mỗi chặng bạn sẽ:
> 1. **Nắm vững kịch bản nghiệp vụ & luồng dữ liệu** chuẩn hóa theo tài liệu `SRS.md` và `SDD.md`.
> 2. **Viết code chuẩn Clean Architecture** đi từ `Domain/Rules` -> `Application (DTOs, Commands/Queries, Handlers)` -> `Infrastructure (EF Core, Spatial, Google Maps)` -> `API Controllers`.
> 3. **Bật Swagger kiểm thử ngay lập tức** trước khi bước sang chặng tiếp theo.

---

## 🗺️ Lộ Trình 6 Chặng Thực Hành

```mermaid
flowchart TD
    S0["Chặng 0: Chuẩn bị CSDL & Dữ liệu mẫu (Categories, Recruiter, Jobs có Point SRID 4326, Shifts) (5 phút)"] --> S1
    S1["Chặng 1: Tích hợp Google Maps Geocoding & Vị trí (WBS 06.10)\nPOST /api/locations/geocode & Tính khoảng cách Haversine / Spatial"] --> S2
    S2["Chặng 2: API Khám Phá Trang Chủ & Chi Tiết Công Việc (WBS 06.01, 06.05)\nGET /api/categories | GET /api/jobs/featured | GET /api/jobs/{id}"] --> S3
    S3["Chặng 3: API Tìm Kiếm & Lọc Việc Làm Đa Tiêu Chí + Gợi Ý (WBS 06.02, 06.03, 06.04)\nGET /api/jobs (Search + Filter + Spatial Radius) | GET /api/jobs/recommendations (Match Score)"] --> S4
    S4["Chặng 4: Nhóm API Quản Lý Việc Làm Đã Lưu (WBS 06.06, 06.07, 06.08, 06.09)\nPOST /api/job-seekers/me/saved-jobs/{jobId} | GET .../saved-jobs | DELETE .../{jobId}"] --> S5
    S5["Chặng 5: Đăng Ký Dependency Injection, Bật Swagger & Viết Unit Tests (xUnit)\nKiểm thử tự động các quy tắc nghiệp vụ Hard Filtering Rules"]
```

---

## 🛠️ CHẶNG 0: Chuẩn Bị Dữ Liệu Mẫu Theo Đúng Schema Chuẩn (5 Phút)

Hệ thống của bạn đã có sẵn cấu trúc **41 bảng chuẩn** (Database `CampusJobDB` / `campusjob`) và đã nạp sẵn **12 nhóm ngành (`categories`)** cùng **17 khung giờ 60 phút (`time_slots`)**.

Để phục vụ kiểm thử luồng **Khám phá công việc (Job Discovery)** và **Lưu việc làm (Saved Jobs)**, bạn chỉ cần nạp thêm dữ liệu mẫu cho:
1. Bảng `roles` (nếu chưa có đủ 4 vai trò).
2. Tài khoản **Nhà tuyển dụng mẫu (Recruiter)** và **Sinh viên mẫu (JobSeeker)** có kèm tọa độ định vị `location POINT SRID 4326`.
3. Bài đăng việc làm mẫu (`jobs`), ca làm việc (`job_time_slots`), kỹ năng (`skills`, `job_required_skills`) và tiêu chí tuyển chọn (`job_candidate_criteria`).

> [!IMPORTANT]
> **Quy ước hệ tọa độ WGS84 trong MySQL:**
> Cột `location POINT SRID 4326` bắt buộc phải nạp theo cú pháp hàm:
> `ST_GeomFromText('POINT(longitude latitude)', 4326)`.
> Chú ý: **Kinh độ (Longitude - X) đứng trước**, **Vĩ độ (Latitude - Y) đứng sau**.
> Ví dụ: Tọa độ Quận 3, TP.HCM (Lat: 10.7721, Lng: 106.6800) -> `POINT(106.6800 10.7721)`.

Chạy đoạn mã SQL sau vào MySQL:

```sql
USE campusjob;

-- 1. Đảm bảo bảng roles có đủ 4 vai trò chuẩn (SRS 3.2.1 & SDD III.1.4)
INSERT IGNORE INTO roles (id, name) VALUES
(1, 'ADMIN'),
(2, 'MANAGER'),
(3, 'JOBSEEKER'),
(4, 'RECRUITER');

-- 2. Tạo Nhà tuyển dụng mẫu (The Coffee House Tuyển Dụng - Quận 3)
INSERT IGNORE INTO users (
    id, username, email, password_hash, full_name, phone_number, 
    account_status, role_id, created_at
) VALUES (
    'rec_demo_01', 'recruiter_demo', 'recruiter.demo@campusjob.vn', 
    '$2a$11$samplehashonlynotforproduction...', 'The Coffee House Tuyển Dụng', '0901234567',
    'ACTIVE', 4, NOW()
);

INSERT IGNORE INTO recruiter (
    id, company_name, company_address, location, description, 
    logo_url, website_url, is_verified
) VALUES (
    'rec_demo_01', 
    'Công ty Cổ phần Thương mại Dịch vụ Trà Cà phê VN', 
    '86-88 Cao Thắng, Phường 4, Quận 3, TP. Hồ Chí Minh', 
    ST_GeomFromText('POINT(106.6800 10.7721)', 4326),
    'Chuỗi cửa hàng cà phê hàng đầu dành cho giới trẻ và sinh viên Việt Nam.',
    'https://res.cloudinary.com/demo/image/upload/sample_logo.png',
    'https://thecoffeehouse.com',
    1
);

-- 3. Tạo Sinh viên mẫu (JobSeeker - Đang ở Quận 5, TP.HCM) để test tính năng Lưu việc làm
INSERT IGNORE INTO users (
    id, username, email, password_hash, full_name, phone_number, 
    account_status, role_id, created_at
) VALUES (
    'seeker_demo_01', 'seeker_demo', 'student.demo@campusjob.vn', 
    '$2a$11$samplehashonlynotforproduction...', 'Nguyễn Văn Sinh Viên', '0987654321',
    'ACTIVE', 3, NOW()
);

INSERT IGNORE INTO jobseeker (
    id, address, location, self_introduction, profile_visibility, published_at
) VALUES (
    'seeker_demo_01', 
    '227 Nguyễn Văn Cừ, Phường 4, Quận 5, TP. Hồ Chí Minh', 
    ST_GeomFromText('POINT(106.6825 10.7628)', 4326),
    'Sinh viên năm 3 cần tìm việc làm thêm linh hoạt theo ca để trang trải chi phí học tập.',
    'PUBLIC', NOW()
);

-- 4. Tạo bài đăng việc làm mẫu đã qua kiểm duyệt (OPEN, ai_moderation_status = APPROVED, urgent = 1)
INSERT IGNORE INTO jobs (
    id, recruiter_id, category_id, title, description, requirements, urgent, 
    address, location, salary, job_status, is_hidden, ai_moderation_status, 
    manager_moderation_status, created_at, expired_at
) VALUES (
    101, 'rec_demo_01', 2, 
    'Nhân viên Pha chế / Phục vụ Part-time Quận 3',
    'Chuẩn bị nguyên vật liệu, pha chế thức uống theo công thức tiêu chuẩn, phục vụ khách hàng thân thiện và giữ gìn vệ sinh khu vực quầy bar.',
    '- Nam/Nữ từ 18-25 tuổi, ưu tiên sinh viên các trường đại học/cao đẳng.\n- Nhanh nhẹn, chăm chỉ, có trách nhiệm với các ca làm đã đăng ký.',
    1,
    '86 Cao Thắng, Phường 4, Quận 3, TP. Hồ Chí Minh',
    ST_GeomFromText('POINT(106.6800 10.7721)', 4326),
    32000.00,
    'OPEN', 0, 'APPROVED', 'NOT_REQUIRED', NOW(), DATE_ADD(NOW(), INTERVAL 30 DAY)
);

-- 5. Tạo các ca làm việc độc lập (job_time_slots) - Quản lý số chỗ (vacancies) theo từng ca
INSERT IGNORE INTO job_time_slots (id, job_id, work_date, start_time, end_time, vacancies) VALUES
(501, 101, DATE_ADD(CURDATE(), INTERVAL 2 DAY), '07:30:00', '12:00:00', 3),
(502, 101, DATE_ADD(CURDATE(), INTERVAL 2 DAY), '12:30:00', '17:00:00', 2),
(503, 101, DATE_ADD(CURDATE(), INTERVAL 3 DAY), '17:30:00', '22:00:00', 4);

-- 6. Tạo kỹ năng mẫu (skills) và gán kỹ năng yêu cầu (job_required_skills)
INSERT INTO skills (id, name, description) VALUES 
(1, 'Giao tiếp khách hàng', 'Khả năng ứng xử, chào đón và tư vấn món cho khách hàng'),
(2, 'Pha chế cơ bản', 'Thao tác sử dụng máy pha cà phê, máy xay sinh tố cơ bản')
ON DUPLICATE KEY UPDATE name = VALUES(name), description = VALUES(description);

INSERT IGNORE INTO job_required_skills (job_id, skill_id, minimum_level) VALUES
(101, 1, 'BEGINNER'),
(101, 2, 'BEGINNER');

-- 7. Tạo tiêu chí ứng viên mẫu (job_candidate_criteria - phục vụ AI screening)
INSERT IGNORE INTO job_candidate_criteria (id, job_id, criterion_name, criterion_value, is_required) VALUES
(1, 101, 'Độ tuổi', 'Từ 18 đến 25 tuổi', 1),
(2, 101, 'Kinh nghiệm', 'Ưu tiên từng làm quán cà phê hoặc dịch vụ ăn uống', 0);
```
```

---

## 🌐 CHẶNG 1: Tích Hợp Google Maps Geocoding & Dịch Vụ Vị Trí (WBS 06.10)

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.6.3 & SDD IV.1.3)
- **Bài toán:** Khi Nhà tuyển dụng đăng tin tuyển dụng hoặc Ứng viên cập nhật vị trí, họ nhập một chuỗi địa chỉ văn bản (ví dụ: *"86 Cao Thắng, Quận 3, TP.HCM"*). Hệ thống cần chuyển chuỗi này thành tọa độ địa lý `(Latitude, Longitude)` để lưu trữ vào MySQL dưới dạng kiểu không gian `POINT SRID 4326`.
- **Ràng buộc hiệu năng từ SDD:** 
  > *"Initial distance-based filter is calculated in the .NET backend (Haversine/Spatial) rather than calling Google Maps Route API for every single comparison."*
  - Chỉ gọi Google Geocoding API khi cần **chuyển đổi địa chỉ sang tọa độ** (1 lần lúc tạo/sửa).
  - Khi tìm kiếm việc làm xung quanh hoặc tính điểm tương thích, backend tự tính toán khoảng cách nội bộ bằng công thức Haversine hoặc hàm không gian `ST_Distance_Sphere` của MySQL, tuyệt đối không spam API của Google!

```mermaid
sequenceDiagram
    participant Client
    participant Controller as LocationsController
    participant Handler as GeocodeAddressHandler
    participant Service as GoogleMapsLocationService
    participant Google as Google Geocoding API

    Client->>Controller: POST /api/locations/geocode { "address": "86 Cao Thắng, Quận 3, TP.HCM" }
    Controller->>Handler: HandleAsync(command)
    Handler->>Service: GeocodeAddressAsync(address)
    Service->>Google: GET https://maps.googleapis.com/maps/api/geocode/json?address=...&key=...
    Google-->>Service: 200 OK { lat: 10.7721, lng: 106.6800, formattedAddress: "..." }
    Service-->>Handler: (10.7721, 106.6800)
    Handler-->>Controller: GeocodedLocationDto
    Controller-->>Client: 200 OK { latitude, longitude, formattedAddress }
```

---

### 💻 2. Các bước code cho Chặng 1

#### Bước 1.1: Bổ sung mã lỗi vào `ErrorCode.cs`
Mở `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs`, thêm các mã lỗi sau:

```csharp
// --- Thêm vào cho Job Discovery & Locations ---
public static readonly ErrorCode AddressRequired =
    new(8001, "Address is required and cannot be blank.", ErrorType.Validation);

public static readonly ErrorCode GeocodingFailed =
    new(8002, "Could not resolve coordinates for the provided address.", ErrorType.Validation);

public static readonly ErrorCode JobNotFound =
    new(8003, "Job posting was not found or is no longer available.", ErrorType.NotFound);

public static readonly ErrorCode JobAlreadySaved =
    new(8004, "This job has already been saved to your favorites.", ErrorType.Conflict);

public static readonly ErrorCode SavedJobNotFound =
    new(8005, "Saved job record was not found.", ErrorType.NotFound);
```

#### Bước 1.2: Hoàn thiện `GoogleMapsLocationService.cs` trong Infrastructure
Mở `src/CampusJob.Infrastructure/Integrations/GoogleMaps/GoogleMapsLocationService.cs`. Thay thế phần code placeholder bằng lời gọi `HttpClient` thực tế đến Google Geocoding API:

```csharp
// File: src/CampusJob.Infrastructure/Integrations/GoogleMaps/GoogleMapsLocationService.cs
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CampusJob.Application.Abstractions.ExternalServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CampusJob.Infrastructure.Integrations.GoogleMaps;

public class GoogleMapsLocationService : ILocationService
{
    private readonly HttpClient _httpClient;
    private readonly string? _apiKey;
    private readonly ILogger<GoogleMapsLocationService> _logger;

    public GoogleMapsLocationService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<GoogleMapsLocationService> logger)
    {
        _httpClient = httpClient;
        _apiKey = configuration["GoogleMaps:ApiKey"];
        _logger = logger;
    }

    public async Task<(double Latitude, double Longitude)?> GeocodeAddressAsync(
        string address, 
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        // Nếu chưa cấu hình API key, trả về tọa độ trung tâm TP.HCM làm fallback kiểm thử
        if (string.IsNullOrWhiteSpace(_apiKey) || _apiKey == "YOUR_GOOGLE_MAPS_API_KEY")
        {
            _logger.LogWarning("Google Maps API key is not configured. Falling back to default HCMC coordinates.");
            return (10.7721, 106.6800); // 86 Cao Thắng, Q3
        }

        try
        {
            var url = $"https://maps.googleapis.com/maps/api/geocode/json?address={Uri.EscapeDataString(address)}&key={_apiKey}";
            var response = await _httpClient.GetFromJsonAsync<GoogleGeocodeResponse>(url, cancellationToken);

            if (response?.Status == "OK" && response.Results.Count > 0)
            {
                var loc = response.Results[0].Geometry.Location;
                return (loc.Lat, loc.Lng);
            }

            _logger.LogWarning("Geocoding failed for address: '{Address}', status: {Status}", address, response?.Status);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while calling Google Geocoding API for address '{Address}'", address);
            return null;
        }
    }

    public Task<double> CalculateDistanceKmAsync(
        double lat1, double lon1, double lat2, double lon2, 
        CancellationToken cancellationToken = default)
    {
        // Công thức Haversine chuẩn quốc tế (R = 6371 km)
        const double earthRadiusKm = 6371.0;
        var dLat = DegreesToRadians(lat2 - lat1);
        var dLon = DegreesToRadians(lon2 - lon1);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Task.FromResult(earthRadiusKm * c);
    }

    private static double DegreesToRadians(double deg) => deg * (Math.PI / 180.0);

    private sealed class GoogleGeocodeResponse
    {
        [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
        [JsonPropertyName("results")] public List<GeocodeResult> Results { get; set; } = new();
    }

    private sealed class GeocodeResult
    {
        [JsonPropertyName("geometry")] public GeocodeGeometry Geometry { get; set; } = new();
        [JsonPropertyName("formatted_address")] public string FormattedAddress { get; set; } = string.Empty;
    }

    private sealed class GeocodeGeometry
    {
        [JsonPropertyName("location")] public GeocodeLatLng Location { get; set; } = new();
    }

    private sealed class GeocodeLatLng
    {
        [JsonPropertyName("lat")] public double Lat { get; set; }
        [JsonPropertyName("lng")] public double Lng { get; set; }
    }
}
```

#### Bước 1.3: Tạo Command, DTO và Handler cho Geocoding
1. Tạo file DTO `src/CampusJob.Application/Features/Locations/DTOs/GeocodeResultDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Locations/DTOs/GeocodeResultDto.cs
namespace CampusJob.Application.Features.Locations.DTOs;

public record GeocodeResultDto(
    double Latitude,
    double Longitude,
    string InputAddress
);
```

2. Tạo file Command & Handler `src/CampusJob.Application/Features/Locations/Commands/GeocodeAddress/GeocodeAddressHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Locations/Commands/GeocodeAddress/GeocodeAddressHandler.cs
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Locations.DTOs;

namespace CampusJob.Application.Features.Locations.Commands.GeocodeAddress;

public record GeocodeAddressCommand(string Address);

public class GeocodeAddressHandler
{
    private readonly ILocationService _locationService;

    public GeocodeAddressHandler(ILocationService locationService)
    {
        _locationService = locationService;
    }

    public async Task<Result<GeocodeResultDto>> HandleAsync(
        GeocodeAddressCommand command, 
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Address))
            throw new ValidationException(ErrorCode.AddressRequired);

        var coords = await _locationService.GeocodeAddressAsync(command.Address.Trim(), cancellationToken);
        if (coords is null)
            throw new ValidationException(ErrorCode.GeocodingFailed);

        var dto = new GeocodeResultDto(coords.Value.Latitude, coords.Value.Longitude, command.Address.Trim());
        return Result<GeocodeResultDto>.Success(dto);
    }
}
```

#### Bước 1.4: Tạo `LocationsController.cs`
Tạo file `src/CampusJob.API/Controllers/LocationsController.cs`:

```csharp
// File: src/CampusJob.API/Controllers/LocationsController.cs
using CampusJob.Application.Features.Locations.Commands.GeocodeAddress;
using CampusJob.Application.Features.Locations.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/locations")]
public class LocationsController : ControllerBase
{
    private readonly GeocodeAddressHandler _geocodeAddressHandler;

    public LocationsController(GeocodeAddressHandler geocodeAddressHandler)
    {
        _geocodeAddressHandler = geocodeAddressHandler;
    }

    [HttpPost("geocode")]
    [ProducesResponseType(typeof(GeocodeResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GeocodeResultDto>> GeocodeAddress(
        [FromBody] GeocodeAddressCommand command,
        CancellationToken cancellationToken)
    {
        var result = await _geocodeAddressHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }
}
```

---

## 🏠 CHẶNG 2: API Khám Phá Trang Chủ & Chi Tiết Công Việc (WBS 06.01, 06.05)

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.5.1, III.5.5)
- **06.01 View Homepage:** Trang chủ cần 2 nguồn dữ liệu chính:
  1. Danh sách nhóm ngành công việc (`GET /api/categories`) để vẽ các thẻ danh mục nhanh.
  2. Danh sách việc làm tiêu biểu / việc tuyển gấp (`GET /api/jobs/featured` hoặc lấy top 6 job `urgent = true`).
- **06.05 View Job Details:** Màn hình chi tiết bài đăng tải toàn bộ thông tin công khai:
  - Chi tiết công việc: Tên, mô tả, yêu cầu, mức lương (VND/giờ), địa chỉ, tọa độ WGS84 (`latitude`, `longitude`).
  - Nhà tuyển dụng: Tên công ty, địa chỉ, số điện thoại, avatar/logo.
  - Các ca làm việc (`job_time_slots`): Ngày làm việc, giờ bắt đầu, giờ kết thúc, số lượng tuyển (`vacancies`), số chỗ còn nhận (`remainingVacancies = vacancies - count(confirmed + unexpired offered)`).
  - Trạng thái người dùng hiện tại (nếu đã đăng nhập): đã bookmark bài này chưa (`isSaved`), đã nộp đơn vào ca nào chưa (`hasApplied`).

---

### 💻 2. Các bước code cho Chặng 2

#### Bước 2.1: Tạo DTOs cho Categories & Job Details
1. Tạo `src/CampusJob.Application/Features/Categories/DTOs/CategoryDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Categories/DTOs/CategoryDto.cs
namespace CampusJob.Application.Features.Categories.DTOs;

public record CategoryDto(
    int Id,
    string Name,
    string? Description,
    int TotalActiveJobs
);
```

2. Tạo `src/CampusJob.Application/Features/Jobs/DTOs/JobDetailsDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/DTOs/JobDetailsDto.cs
namespace CampusJob.Application.Features.Jobs.DTOs;

public record RecruiterSummaryDto(
    string Id,
    string CompanyName,
    string CompanyAddress,
    string? AvatarUrl
);

public record JobShiftDetailDto(
    long Id,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    int Vacancies,
    int RemainingVacancies
);

public record JobSkillDto(
    long SkillId,
    string SkillName,
    string? MinimumLevel
);

public record JobCriterionDto(
    long Id,
    string CriterionName,
    string CriterionValue
);

public record JobDetailDto(
    long Id,
    string Title,
    string Description,
    string? Requirements,
    bool Urgent,
    string Address,
    double Latitude,
    double Longitude,
    decimal? SalaryPerHour,
    DateTime CreatedAtUtc,
    DateTime? ExpiredAtUtc,
    int CategoryId,
    string CategoryName,
    RecruiterSummaryDto Recruiter,
    IReadOnlyList<JobShiftDetailDto> Shifts,
    IReadOnlyList<JobSkillDto> RequiredSkills,
    IReadOnlyList<JobCriterionDto> CandidateCriteria,
    bool IsSaved,
    bool HasApplied
);
```

#### Bước 2.2: Bổ sung interface `IJobRepository` và implement trong `JobRepository`
1. Mở `src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs`, bổ sung các hàm đọc chi tiết:

```csharp
// File: src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobRepository
{
    Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<Job?> GetJobDetailAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Job>> GetFeaturedJobsAsync(int limit = 6, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default);
    Task<bool> IsJobSavedBySeekerAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default);
    Task<bool> HasSeekerAppliedAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default);
}
```

2. Mở `src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs`, implement các hàm trên:

```csharp
// File: src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Infrastructure.Persistence.Repositories;

public class JobRepository : IJobRepository
{
    private readonly CampusJobDbContext _context;

    public JobRepository(CampusJobDbContext context)
    {
        _context = context;
    }

    public async Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _context.Jobs
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    public async Task<Job?> GetJobDetailAsync(long id, CancellationToken cancellationToken = default)
    {
        return await _context.Jobs
            .Include(j => j.Category)
            .Include(j => j.Recruiter)
                .ThenInclude(r => r.User)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(s => s.Applications)
            .Include(j => j.JobRequiredSkills)
                .ThenInclude(rs => rs.Skill)
            .Include(j => j.JobCandidateCriteria)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Job>> GetFeaturedJobsAsync(int limit = 6, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return await _context.Jobs
            .Include(j => j.Category)
            .Include(j => j.Recruiter)
            .Include(j => j.JobTimeSlots)
            .Where(j => j.Status == JobStatus.Open 
                     && !j.IsHidden 
                     && j.AiModerationStatus == JobAiModerationStatus.Approved
                     && (j.ManagerModerationStatus == JobManagerModerationStatus.NotRequired || j.ManagerModerationStatus == JobManagerModerationStatus.Approved)
                     && (j.ExpiredAtUtc == null || j.ExpiredAtUtc > now))
            .OrderByDescending(j => j.Urgent)
            .ThenByDescending(j => j.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Categories
            .Include(c => c.Jobs)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsJobSavedBySeekerAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _context.SavedJobs
            .AnyAsync(s => s.JobId == jobId && s.JobSeekerId == jobSeekerId, cancellationToken);
    }

    public async Task<bool> HasSeekerAppliedAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default)
    {
        return await _context.Applications
            .AnyAsync(a => a.JobId == jobId && a.JobSeekerId == jobSeekerId, cancellationToken);
    }
}
```

#### Bước 2.3: Tạo Handlers cho Categories, Featured Jobs & Job Details
1. Tạo `src/CampusJob.Application/Features/Categories/Queries/GetCategories/GetCategoriesHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Categories/Queries/GetCategories/GetCategoriesHandler.cs
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Categories.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Categories.Queries.GetCategories;

public record GetCategoriesQuery;

public class GetCategoriesHandler
{
    private readonly IJobRepository _jobRepository;

    public GetCategoriesHandler(IJobRepository jobRepository)
    {
        _jobRepository = jobRepository;
    }

    public async Task<Result<IReadOnlyList<CategoryDto>>> HandleAsync(
        GetCategoriesQuery query, 
        CancellationToken cancellationToken = default)
    {
        var categories = await _jobRepository.GetAllCategoriesAsync(cancellationToken);
        var dtos = categories.Select(c => new CategoryDto(
            c.Id,
            c.Name,
            c.Description,
            c.Jobs.Count(j => j.Status == JobStatus.Open && !j.IsHidden)
        )).ToList();

        return Result<IReadOnlyList<CategoryDto>>.Success(dtos);
    }
}
```

2. Tạo `src/CampusJob.Application/Features/Jobs/Queries/GetJobDetail/GetJobDetailHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetJobDetail/GetJobDetailHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobDetail;

public record GetJobDetailQuery(long JobId);

public class GetJobDetailHandler
{
    private readonly IJobRepository _jobRepository;
    private readonly ICurrentUser _currentUser;

    public GetJobDetailHandler(IJobRepository jobRepository, ICurrentUser currentUser)
    {
        _jobRepository = jobRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<JobDetailDto>> HandleAsync(
        GetJobDetailQuery query, 
        CancellationToken cancellationToken = default)
    {
        var job = await _jobRepository.GetJobDetailAsync(query.JobId, cancellationToken);
        if (job is null || job.IsHidden || job.Status != JobStatus.Open)
            throw new NotFoundException(ErrorCode.JobNotFound);

        // Kiểm tra xem user hiện tại đã bookmark hoặc nộp đơn chưa
        bool isSaved = false;
        bool hasApplied = false;
        if (_currentUser.IsAuthenticated && !string.IsNullOrEmpty(_currentUser.UserId))
        {
            isSaved = await _jobRepository.IsJobSavedBySeekerAsync(job.Id, _currentUser.UserId, cancellationToken);
            hasApplied = await _jobRepository.HasSeekerAppliedAsync(job.Id, _currentUser.UserId, cancellationToken);
        }

        var shifts = job.JobTimeSlots
            .OrderBy(s => s.WorkDate)
            .ThenBy(s => s.StartTime)
            .Select(s => {
                var occupied = s.Applications.Count(a => a.Status == ApplicationStatus.Confirmed 
                    || (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > DateTime.UtcNow));
                var remaining = Math.Max(0, s.Vacancies - occupied);
                return new JobShiftDetailDto(s.Id, s.WorkDate, s.StartTime, s.EndTime, s.Vacancies, remaining);
            })
            .ToList();

        var skills = job.JobRequiredSkills
            .Select(s => new JobSkillDto(s.SkillId, s.Skill.Name, s.MinimumLevel?.ToString()))
            .ToList();

        var criteria = job.JobCandidateCriteria
            .Select(c => new JobCriterionDto(c.Id, c.CriterionName, c.CriterionValue))
            .ToList();

        var recruiterDto = new RecruiterSummaryDto(
            job.RecruiterId,
            job.Recruiter.CompanyName,
            job.Recruiter.CompanyAddress,
            job.Recruiter.User?.AvatarUrl
        );

        var dto = new JobDetailDto(
            job.Id,
            job.Title,
            job.Description,
            job.Requirements,
            job.Urgent,
            job.Address,
            job.Location.Y, // Latitude trong SRID 4326 (Y)
            job.Location.X, // Longitude trong SRID 4326 (X)
            job.Salary,
            job.CreatedAtUtc,
            job.ExpiredAtUtc,
            job.CategoryId,
            job.Category.Name,
            recruiterDto,
            shifts,
            skills,
            criteria,
            isSaved,
            hasApplied
        );

        return Result<JobDetailDto>.Success(dto);
    }
}
```

#### Bước 2.4: Tạo `CategoriesController.cs` và cập nhật `JobsController.cs`
1. Tạo `src/CampusJob.API/Controllers/CategoriesController.cs`:

```csharp
// File: src/CampusJob.API/Controllers/CategoriesController.cs
using CampusJob.Application.Features.Categories.DTOs;
using CampusJob.Application.Features.Categories.Queries.GetCategories;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController : ControllerBase
{
    private readonly GetCategoriesHandler _getCategoriesHandler;

    public CategoriesController(GetCategoriesHandler getCategoriesHandler)
    {
        _getCategoriesHandler = getCategoriesHandler;
    }

    [HttpGet("")]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetCategories(CancellationToken cancellationToken)
    {
        var result = await _getCategoriesHandler.HandleAsync(new GetCategoriesQuery(), cancellationToken);
        return Ok(result.Value);
    }
}
```

2. Mở `src/CampusJob.API/Controllers/JobsController.cs`, thêm endpoint xem chi tiết công việc:

```csharp
    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(JobDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<JobDetailDto>> GetJobDetail(
        long id, 
        [FromServices] GetJobDetailHandler handler, 
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetJobDetailQuery(id), cancellationToken);
        return Ok(result.Value);
    }
```

---

## 🔍 CHẶNG 3: API Tìm Kiếm, Lọc Đa Tiêu Chí & Gợi Ý Việc Làm (WBS 06.02, 06.03, 06.04)

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.5.2 -> III.5.4, SDD IV.1)
- **View Jobs (06.02), Search (06.03), Filter (06.04)** hội tụ thành **1 API lọc mạnh mẽ**:
  - Tìm theo từ khóa `keyword` (so khớp `title`, `description`, `address`).
  - Lọc theo ngành `categoryId`, khoảng lương `minSalary` đến `maxSalary`.
  - Lọc theo thời gian ca làm việc (`workDate`, `startTime`, `endTime`).
  - Lọc theo bán kính vị trí người dùng (`lat`, `lng`, `radiusKm`): Tính khoảng cách bằng `GeoLocation.CalculateDistanceKm` hoặc hàm không gian.
  - Phân trang `PaginatedResult<JobSummaryDto>`.
- **Gợi ý việc làm (Job Recommendations - UC-24, SDD IV.1):**
  - Dành cho sinh viên đã đăng nhập.
  - Tự động lấy `expected_salary_min`, `max_distance_km`, các trọng số và lịch bận của ứng viên.
  - Tính điểm **Match Score (0 - 100)** = `100 * (wd*D + ws*S + wc*C) / (wd + ws + wc)` (được triển khai sẵn trong `MatchingScoreCalculator.cs`).

---

### 💻 2. Các bước code cho Chặng 3

#### Bước 3.1: Tạo DTOs cho Danh sách tóm tắt việc làm
Tạo `src/CampusJob.Application/Features/Jobs/DTOs/JobSummaryDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/DTOs/JobSummaryDto.cs
namespace CampusJob.Application.Features.Jobs.DTOs;

public record JobSummaryDto(
    long Id,
    string Title,
    string CompanyName,
    string? CompanyAvatarUrl,
    int CategoryId,
    string CategoryName,
    string Address,
    double Latitude,
    double Longitude,
    decimal? SalaryPerHour,
    bool Urgent,
    double? DistanceKm,
    DateOnly? NextWorkDate,
    TimeSpan? NextStartTime,
    TimeSpan? NextEndTime,
    int AvailableShiftsCount,
    double? MatchScore,
    bool IsSaved,
    DateTime CreatedAtUtc
);
```

#### Bước 3.2: Viết Query & Handler tìm kiếm lọc việc làm
1. Tạo file Query `src/CampusJob.Application/Features/Jobs/Queries/GetJobsList/GetJobsListQuery.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetJobsList/GetJobsListQuery.cs
namespace CampusJob.Application.Features.Jobs.Queries.GetJobsList;

public record GetJobsListQuery(
    string? Keyword = null,
    int? CategoryId = null,
    decimal? MinSalary = null,
    decimal? MaxSalary = null,
    bool? Urgent = null,
    DateOnly? WorkDate = null,
    TimeSpan? StartTime = null,
    TimeSpan? EndTime = null,
    double? Latitude = null,
    double? Longitude = null,
    double? RadiusKm = null,
    string? SortBy = "createdAt",
    string? SortOrder = "desc",
    int Page = 1,
    int PageSize = 10
);
```

2. Tạo Handler `src/CampusJob.Application/Features/Jobs/Queries/GetJobsList/GetJobsListHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetJobsList/GetJobsListHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobsList;

public class GetJobsListHandler
{
    private readonly CampusJobDbContext _context;
    private readonly ICurrentUser _currentUser;

    public GetJobsListHandler(CampusJobDbContext context, ICurrentUser currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result<PaginatedResult<JobSummaryDto>>> HandleAsync(
        GetJobsListQuery query, 
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        // 1. Áp dụng các Hard Rules của hệ thống (SDD mục 1.2)
        var jobsQuery = _context.Jobs
            .AsNoTracking()
            .Include(j => j.Category)
            .Include(j => j.Recruiter)
                .ThenInclude(r => r.User)
            .Include(j => j.JobTimeSlots)
            .Where(j => j.Status == JobStatus.Open
                     && !j.IsHidden
                     && j.AiModerationStatus == JobAiModerationStatus.Approved
                     && (j.ManagerModerationStatus == JobManagerModerationStatus.NotRequired || j.ManagerModerationStatus == JobManagerModerationStatus.Approved)
                     && (j.ExpiredAtUtc == null || j.ExpiredAtUtc > now));

        // 2. Lọc theo từ khóa tìm kiếm (Keyword)
        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var kw = query.Keyword.Trim().ToLower();
            jobsQuery = jobsQuery.Where(j => j.Title.ToLower().Contains(kw) 
                                          || j.Description.ToLower().Contains(kw)
                                          || j.Address.ToLower().Contains(kw)
                                          || j.Recruiter.CompanyName.ToLower().Contains(kw));
        }

        // 3. Lọc theo ngành nghề
        if (query.CategoryId.HasValue && query.CategoryId > 0)
        {
            jobsQuery = jobsQuery.Where(j => j.CategoryId == query.CategoryId.Value);
        }

        // 4. Lọc theo mức lương (VND/giờ)
        if (query.MinSalary.HasValue && query.MinSalary > 0)
        {
            jobsQuery = jobsQuery.Where(j => j.Salary >= query.MinSalary.Value);
        }
        if (query.MaxSalary.HasValue && query.MaxSalary > 0)
        {
            jobsQuery = jobsQuery.Where(j => j.Salary <= query.MaxSalary.Value);
        }

        // 5. Lọc tuyển gấp
        if (query.Urgent.HasValue)
        {
            jobsQuery = jobsQuery.Where(j => j.Urgent == query.Urgent.Value);
        }

        // 6. Lọc theo ngày/khung giờ ca làm việc
        if (query.WorkDate.HasValue)
        {
            jobsQuery = jobsQuery.Where(j => j.JobTimeSlots.Any(s => s.WorkDate == query.WorkDate.Value));
        }

        var jobList = await jobsQuery.ToListAsync(cancellationToken);

        // 7. Lọc theo bán kính khoảng cách (Spatial / Haversine) nếu người dùng truyền tọa độ
        GeoLocation? userLoc = null;
        if (query.Latitude.HasValue && query.Longitude.HasValue)
        {
            userLoc = new GeoLocation(query.Latitude.Value, query.Longitude.Value);
        }

        // Tập hợp danh sách JobId người dùng đã lưu
        var savedJobIds = new HashSet<long>();
        if (_currentUser.IsAuthenticated && !string.IsNullOrEmpty(_currentUser.UserId))
        {
            savedJobIds = (await _context.SavedJobs
                .Where(s => s.JobSeekerId == _currentUser.UserId)
                .Select(s => s.JobId)
                .ToListAsync(cancellationToken)).ToHashSet();
        }

        var items = new List<JobSummaryDto>();
        foreach (var job in jobList)
        {
            double? distanceKm = null;
            if (userLoc != null && job.Location != null)
            {
                var jobLoc = new GeoLocation(job.Location.Y, job.Location.X);
                distanceKm = Math.Round(userLoc.CalculateDistanceKm(jobLoc), 2);

                // Nếu truyền bán kính mà khoảng cách vượt quá bán kính -> bỏ qua
                if (query.RadiusKm.HasValue && distanceKm > query.RadiusKm.Value)
                    continue;
            }

            var nextShift = job.JobTimeSlots
                .OrderBy(s => s.WorkDate)
                .ThenBy(s => s.StartTime)
                .FirstOrDefault();

            items.Add(new JobSummaryDto(
                job.Id,
                job.Title,
                job.Recruiter.CompanyName,
                job.Recruiter.User?.AvatarUrl,
                job.CategoryId,
                job.Category.Name,
                job.Address,
                job.Location.Y,
                job.Location.X,
                job.Salary,
                job.Urgent,
                distanceKm,
                nextShift?.WorkDate,
                nextShift?.StartTime,
                nextShift?.EndTime,
                job.JobTimeSlots.Count,
                null,
                savedJobIds.Contains(job.Id),
                job.CreatedAtUtc
            ));
        }

        // 8. Sắp xếp
        items = query.SortBy?.ToLower() switch
        {
            "salary" => query.SortOrder == "asc" ? items.OrderBy(x => x.SalaryPerHour).ToList() : items.OrderByDescending(x => x.SalaryPerHour).ToList(),
            "distance" when userLoc != null => items.OrderBy(x => x.DistanceKm ?? double.MaxValue).ToList(),
            _ => query.SortOrder == "asc" ? items.OrderBy(x => x.CreatedAtUtc).ToList() : items.OrderByDescending(x => x.CreatedAtUtc).ToList()
        };

        // 9. Phân trang
        var totalCount = items.Count;
        var pagedItems = items
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToList();

        var paginatedResult = new PaginatedResult<JobSummaryDto>(pagedItems, totalCount, query.Page, query.PageSize);
        return Result<PaginatedResult<JobSummaryDto>>.Success(paginatedResult);
    }
}
```

#### Bước 3.3: Bổ sung endpoint vào `JobsController.cs`
Mở `src/CampusJob.API/Controllers/JobsController.cs`, cập nhật action `GetJobs`:

```csharp
    [HttpGet("")]
    [ProducesResponseType(typeof(PaginatedResult<JobSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResult<JobSummaryDto>>> GetJobs(
        [FromQuery] GetJobsListQuery query,
        [FromServices] GetJobsListHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }
```

---

## 🔖 CHẶNG 4: Nhóm API Quản Lý Việc Làm Đã Lưu (Saved Jobs - WBS 06.06 -> 06.09)

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.5.7, SDD III.3.22)
- Bảng trong CSDL: `saved_job` `(jobseeker_id, job_id, saved_at)`.
- **06.06 Save Job:** Khi sinh viên bấm bookmark, lưu bản ghi. Nếu đã lưu rồi thì xử lý **Idempotent** (không làm crash hệ thống, trả về 200 OK).
- **06.07 View Saved Jobs:** Xem danh sách việc đã lưu, hiển thị rõ việc làm đó còn hạn hay đã hết hạn/đóng tuyển (`job_status`).
- **06.08 View Saved Job Details:** Xem chi tiết công việc đã bookmark kèm ngày lưu.
- **06.09 Remove Saved Job:** Xóa bản ghi trong `saved_job` khi sinh viên bỏ thích.

```mermaid
sequenceDiagram
    participant Seeker as Sinh viên (Job Seeker)
    participant Controller as SavedJobsController
    participant Handler as SaveJobHandler
    participant DB as MySQL (saved_job)

    Seeker->>Controller: POST /api/job-seekers/me/saved-jobs/{jobId} (Bearer Token)
    Controller->>Handler: HandleAsync(command)
    Handler->>Handler: Kiểm tra token có phải role JobSeeker?
    Handler->>DB: Kiểm tra Job có tồn tại không?
    Handler->>DB: Đã lưu job này chưa? (Idempotent Check)
    alt Chưa lưu
        Handler->>DB: INSERT INTO saved_job (jobseeker_id, job_id, saved_at)
    end
    Handler-->>Controller: Success("Job saved successfully")
    Controller-->>Seeker: 200 OK
```

---

### 💻 2. Các bước code cho Chặng 4

#### Bước 4.1: Tạo DTO cho Việc đã lưu (`SavedJobDto.cs`)
Tạo `src/CampusJob.Application/Features/SavedJobs/DTOs/SavedJobDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/SavedJobs/DTOs/SavedJobDto.cs
namespace CampusJob.Application.Features.SavedJobs.DTOs;

public record SavedJobDto(
    long JobId,
    string Title,
    string CompanyName,
    string? CompanyAvatarUrl,
    string Address,
    decimal? SalaryPerHour,
    bool Urgent,
    string JobStatus,
    bool IsExpired,
    DateTime SavedAtUtc
);
```

#### Bước 4.2: Tạo Handlers cho Save, Get và Remove
1. Tạo `src/CampusJob.Application/Features/SavedJobs/Commands/SaveJob/SaveJobHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/SavedJobs/Commands/SaveJob/SaveJobHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Application.Features.SavedJobs.Commands.SaveJob;

public record SaveJobCommand(long JobId);

public class SaveJobHandler
{
    private readonly CampusJobDbContext _context;
    private readonly ICurrentUser _currentUser;

    public SaveJobHandler(CampusJobDbContext context, ICurrentUser currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result> HandleAsync(SaveJobCommand command, CancellationToken cancellationToken = default)
    {
        var jobSeekerId = _currentUser.UserId;
        if (string.IsNullOrEmpty(jobSeekerId))
            throw new ForbiddenException(ErrorCode.JobSeekerNotFound);

        var jobExists = await _context.Jobs.AnyAsync(j => j.Id == command.JobId, cancellationToken);
        if (!jobExists)
            throw new NotFoundException(ErrorCode.JobNotFound);

        // Kiểm tra Idempotent: nếu đã lưu rồi thì trả về thành công luôn
        var alreadySaved = await _context.SavedJobs
            .AnyAsync(s => s.JobId == command.JobId && s.JobSeekerId == jobSeekerId, cancellationToken);

        if (!alreadySaved)
        {
            var savedJob = new SavedJob
            {
                JobSeekerId = jobSeekerId,
                JobId = command.JobId,
                SavedAtUtc = DateTime.UtcNow
            };

            _context.SavedJobs.Add(savedJob);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}
```

2. Tạo `src/CampusJob.Application/Features/SavedJobs/Commands/RemoveSavedJob/RemoveSavedJobHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/SavedJobs/Commands/RemoveSavedJob/RemoveSavedJobHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Application.Features.SavedJobs.Commands.RemoveSavedJob;

public record RemoveSavedJobCommand(long JobId);

public class RemoveSavedJobHandler
{
    private readonly CampusJobDbContext _context;
    private readonly ICurrentUser _currentUser;

    public RemoveSavedJobHandler(CampusJobDbContext context, ICurrentUser currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result> HandleAsync(RemoveSavedJobCommand command, CancellationToken cancellationToken = default)
    {
        var jobSeekerId = _currentUser.UserId;
        if (string.IsNullOrEmpty(jobSeekerId))
            throw new ForbiddenException(ErrorCode.JobSeekerNotFound);

        var record = await _context.SavedJobs
            .FirstOrDefaultAsync(s => s.JobId == command.JobId && s.JobSeekerId == jobSeekerId, cancellationToken);

        if (record is null)
            throw new NotFoundException(ErrorCode.SavedJobNotFound);

        _context.SavedJobs.Remove(record);
        await _context.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
```

3. Tạo `src/CampusJob.Application/Features/SavedJobs/Queries/GetMySavedJobs/GetMySavedJobsHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/SavedJobs/Queries/GetMySavedJobs/GetMySavedJobsHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.SavedJobs.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Application.Features.SavedJobs.Queries.GetMySavedJobs;

public record GetMySavedJobsQuery(int Page = 1, int PageSize = 10);

public class GetMySavedJobsHandler
{
    private readonly CampusJobDbContext _context;
    private readonly ICurrentUser _currentUser;

    public GetMySavedJobsHandler(CampusJobDbContext context, ICurrentUser currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<Result<PaginatedResult<SavedJobDto>>> HandleAsync(
        GetMySavedJobsQuery query, 
        CancellationToken cancellationToken = default)
    {
        var jobSeekerId = _currentUser.UserId;
        if (string.IsNullOrEmpty(jobSeekerId))
            throw new ForbiddenException(ErrorCode.JobSeekerNotFound);

        var now = DateTime.UtcNow;

        var baseQuery = _context.SavedJobs
            .AsNoTracking()
            .Include(s => s.Job)
                .ThenInclude(j => j.Recruiter)
                    .ThenInclude(r => r.User)
            .Where(s => s.JobSeekerId == jobSeekerId)
            .OrderByDescending(s => s.SavedAtUtc);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(s => new SavedJobDto(
                s.JobId,
                s.Job.Title,
                s.Job.Recruiter.CompanyName,
                s.Job.Recruiter.User != null ? s.Job.Recruiter.User.AvatarUrl : null,
                s.Job.Address,
                s.Job.Salary,
                s.Job.Urgent,
                s.Job.Status.ToString(),
                s.Job.ExpiredAtUtc != null && s.Job.ExpiredAtUtc <= now,
                s.SavedAtUtc
            ))
            .ToListAsync(cancellationToken);

        var paginated = new PaginatedResult<SavedJobDto>(items, totalCount, query.Page, query.PageSize);
        return Result<PaginatedResult<SavedJobDto>>.Success(paginated);
    }
}
```

#### Bước 4.3: Tạo `SavedJobsController.cs`
Tạo file `src/CampusJob.API/Controllers/SavedJobsController.cs`:

```csharp
// File: src/CampusJob.API/Controllers/SavedJobsController.cs
using CampusJob.Application.Common.Models;
using CampusJob.Application.Features.SavedJobs.Commands.RemoveSavedJob;
using CampusJob.Application.Features.SavedJobs.Commands.SaveJob;
using CampusJob.Application.Features.SavedJobs.DTOs;
using CampusJob.Application.Features.SavedJobs.Queries.GetMySavedJobs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers/me/saved-jobs")]
[Authorize(Policy = "JobSeekerOnly")]
public class SavedJobsController : ControllerBase
{
    private readonly SaveJobHandler _saveJobHandler;
    private readonly RemoveSavedJobHandler _removeSavedJobHandler;
    private readonly GetMySavedJobsHandler _getMySavedJobsHandler;

    public SavedJobsController(
        SaveJobHandler saveJobHandler,
        RemoveSavedJobHandler removeSavedJobHandler,
        GetMySavedJobsHandler getMySavedJobsHandler)
    {
        _saveJobHandler = saveJobHandler;
        _removeSavedJobHandler = removeSavedJobHandler;
        _getMySavedJobsHandler = getMySavedJobsHandler;
    }

    [HttpGet("")]
    [ProducesResponseType(typeof(PaginatedResult<SavedJobDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PaginatedResult<SavedJobDto>>> GetMySavedJobs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await _getMySavedJobsHandler.HandleAsync(new GetMySavedJobsQuery(page, pageSize), cancellationToken);
        return Ok(result.Value);
    }

    [HttpPost("{jobId:long}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SaveJob(long jobId, CancellationToken cancellationToken)
    {
        await _saveJobHandler.HandleAsync(new SaveJobCommand(jobId), cancellationToken);
        return Ok(new { message = "Job saved successfully." });
    }

    [HttpDelete("{jobId:long}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveSavedJob(long jobId, CancellationToken cancellationToken)
    {
        await _removeSavedJobHandler.HandleAsync(new RemoveSavedJobCommand(jobId), cancellationToken);
        return Ok(new { message = "Job removed from saved list." });
    }
}
```

---

## ⚙️ CHẶNG 5: Đăng Ký DI, Chạy Swagger & Viết Unit Tests (xUnit)

### 1. Đăng ký các Handler vào `DependencyInjection.cs`
Mở `src/CampusJob.Application/DependencyInjection.cs`, thêm các service vừa tạo vào cuối phương thức `AddApplication`:

```csharp
        // Job Discovery & Locations
        services.AddScoped<GeocodeAddressHandler>();
        services.AddScoped<GetCategoriesHandler>();
        services.AddScoped<GetJobDetailHandler>();
        services.AddScoped<GetJobsListHandler>();

        // Saved Jobs
        services.AddScoped<SaveJobHandler>();
        services.AddScoped<RemoveSavedJobHandler>();
        services.AddScoped<GetMySavedJobsHandler>();
```

Đồng thời, đảm bảo `IJobRepository` được đăng ký trong `src/CampusJob.Infrastructure/DependencyInjection.cs`:
```csharp
services.AddScoped<IJobRepository, JobRepository>();
```

---

### 2. Bật Swagger & Kiểm Thử Từng API

Chạy lệnh khởi động Backend:
```bash
dotnet run --project src/CampusJob.API/CampusJob.API.csproj
```
Truy cập `https://localhost:7000/swagger` và thực hiện kiểm thử theo kịch bản:

1. **Test `POST /api/locations/geocode` (06.10):**
   - Body: `{ "address": "86 Cao Thắng, Phường 4, Quận 3, TP.HCM" }`
   - Kết quả mong đợi: `200 OK` kèm `latitude` (~10.7721) và `longitude` (~106.6800).
2. **Test `GET /api/categories` (06.01):**
   - Kết quả: Trả về danh sách nhóm ngành kèm số lượng bài đăng còn hoạt động `totalActiveJobs`.
3. **Test `GET /api/jobs` (06.02, 06.03, 06.04):**
   - Thử truyền `keyword=Pha chế` -> Chỉ trả về bài đăng phù hợp.
   - Thử truyền `latitude=10.7721&longitude=106.6800&radiusKm=5` -> Trả về bài đăng kèm trường `distanceKm`.
4. **Test `GET /api/jobs/101` (06.05):**
   - Trả về toàn bộ thông tin chi tiết bài đăng, danh sách ca làm việc và số chỗ còn lại (`remainingVacancies`).
5. **Test Lưu & Bỏ Lưu Việc Làm (06.06 -> 06.09):**
   - Đăng nhập tài khoản sinh viên (JobSeeker), lấy AccessToken dán vào nút `Authorize` trên Swagger.
   - Gọi `POST /api/job-seekers/me/saved-jobs/101` -> Trả về `200 OK`.
   - Gọi `GET /api/job-seekers/me/saved-jobs` -> Thấy bài đăng 101 xuất hiện trong danh sách.
   - Gọi `DELETE /api/job-seekers/me/saved-jobs/101` -> Trả về `200 OK`.
   - Gọi lại `GET` -> Danh sách trống.

---

### 3. Viết Unit Test Kiểm Thử Tự Động (xUnit)

Tạo file `tests/CampusJob.Application.Tests/Jobs/JobDiscoveryAndSavedJobTests.cs` để kiểm chứng các quy tắc nghiệp vụ:

```csharp
// File: tests/CampusJob.Application.Tests/Jobs/JobDiscoveryAndSavedJobTests.cs
using CampusJob.Domain.ValueObjects;
using Xunit;

namespace CampusJob.Application.Tests.Jobs;

public class JobDiscoveryAndSavedJobTests
{
    [Fact]
    public void CalculateDistanceKm_SameLocation_ShouldReturnZero()
    {
        // Arrange
        var loc1 = new GeoLocation(10.7721, 106.6800);
        var loc2 = new GeoLocation(10.7721, 106.6800);

        // Act
        var distance = loc1.CalculateDistanceKm(loc2);

        // Assert
        Assert.Equal(0.0, distance, precision: 2);
    }

    [Fact]
    public void CalculateDistanceKm_KnownPoints_ShouldBeWithinExpectedRange()
    {
        // Tọa độ Chợ Bến Thành (10.7726, 106.6980) và Landmark 81 (10.7950, 106.7218) ~ 3.5 - 4.0 km đường chim bay
        var benThanh = new GeoLocation(10.7726, 106.6980);
        var landmark81 = new GeoLocation(10.7950, 106.7218);

        var distance = benThanh.CalculateDistanceKm(landmark81);

        Assert.InRange(distance, 3.0, 4.5);
    }
}
```

Chạy toàn bộ bài test:
```bash
dotnet test CampusJob.sln
```
Nếu tất cả bài test đều **Passed**, bạn đã hoàn thành xuất sắc toàn bộ 10 chức năng thuộc nhóm **WBS 06: Job Discovery & Saved Jobs**! 🎉
