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
> - `06.10 TrackAsia Maps / Geocoding Integration` (Tích hợp tọa độ địa lý, bản đồ & địa giới hành chính mới 34 tỉnh/thành)
>
> **Nguyên tắc kiến trúc bắt buộc (Clean Architecture của `CampusJob_Backend`):**
> 1. **Tầng `Domain` (`CampusJob.Domain`):** Chứa Entities (`Job`, `SavedJob`, `Category`...), Enums, Domain Rules (`MatchingScoreCalculator`) và Value Objects (`GeoLocation`). Không phụ thuộc bất kỳ thư viện ngoài nào (trừ NetTopologySuite cho kiểu hình học `Point`).
> 2. **Tầng `Application` (`CampusJob.Application`):** Chứa DTOs, Queries/Commands, Handlers và các Interfaces (`IJobRepository`, `ISavedJobRepository`, `ILocationService`, `IUnitOfWork`).
>    - ⚠️ **Quy tắc vàng:** Tầng `Application` **TUYỆT ĐỐI KHÔNG** tham chiếu tới `CampusJob.Infrastructure` hay `Microsoft.EntityFrameworkCore`. Mọi truy vấn dữ liệu phải gọi qua Repository Interface (`IJobRepository`, `ISavedJobRepository`).
>    - ⚠️ **Xử lý ngoại lệ thống nhất:** Sử dụng `throw new AppException(ErrorCode.X)` thay vì tạo các class Exception rời rạc. Middleware toàn cục của API sẽ tự động ánh xạ `ErrorCode.Type` sang HTTP Status Code chuẩn (`400`, `401`, `403`, `404`, `409`).
> 3. **Tầng `Infrastructure` (`CampusJob.Infrastructure`):** Chứa `CampusJobDbContext`, EF Core Repositories (`JobRepository`, `SavedJobRepository`) và tích hợp dịch vụ ngoài (`TrackAsiaLocationService`).
> 4. **Tầng `API` (`CampusJob.API`):** Chứa Controllers (`LocationsController`, `CategoriesController`, `JobsController`, `SavedJobsController`) nhận HTTP Request, gọi Handler và trả về HTTP Response.

---

## 🗺️ Lộ Trình 6 Chặng Thực Hành

```mermaid
flowchart TD
    S0["Chặng 0: Chuẩn bị CSDL & Dữ liệu mẫu (Categories, Recruiter, Jobs có Point SRID 4326, Shifts) (5 phút)"] --> S1
    S1["Chặng 1: Tích hợp TrackAsia Maps Geocoding v2 & Địa giới 34 tỉnh mới (WBS 06.10) [ĐÃ HOÀN THÀNH]\nPOST /api/locations/geocode | POST /api/locations/convert-admin & Tính khoảng cách Haversine"] --> S2
    S2["Chặng 2: API Khám Phá Trang Chủ & Chi Tiết Công Việc (WBS 06.01, 06.05) [ĐÃ HOÀN THÀNH]\nGET /api/categories | GET /api/jobs/featured | GET /api/jobs/{id}"] --> S3
    S3["Chặng 3: API Tìm Kiếm & Lọc Việc Làm Đa Tiêu Chí + Gợi Ý (WBS 06.02, 06.03, 06.04) [BẠN TỰ THỰC HÀNH]\nGET /api/jobs (Search + Filter + Spatial Radius) | GET /api/matching/jobs/{jobSeekerId}"] --> S4
    S4["Chặng 4: Nhóm API Quản Lý Việc Làm Đã Lưu (WBS 06.06, 06.07, 06.08, 06.09) [ĐÃ HOÀN THÀNH]\nPOST /api/job-seekers/me/saved-jobs/{jobId} | GET .../saved-jobs | DELETE .../{jobId}"] --> S5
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
> **Quy ước hệ tọa độ WGS84 trong MySQL & NetTopologySuite (`Point`):**
> - Trong chuẩn không gian OGC (`POINT(X Y)` với `SRID 4326`):
>   - **`X` là Kinh độ (`Longitude`)** — đứng trước.
>   - **`Y` là Vĩ độ (`Latitude`)** — đứng sau.
> - Do đó trong MySQL: `ST_GeomFromText('POINT(106.6800 10.7721)', 4326)`.
> - Và trong C# khi đọc từ thuộc tính `job.Location` (kiểu `NetTopologySuite.Geometries.Point`):
>   - `job.Location.Y` chính là **`Latitude` (Vĩ độ)**.
>   - `job.Location.X` chính là **`Longitude` (Kinh độ)**.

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

---

## 🌐 CHẶNG 1: Tích Hợp TrackAsia Maps Geocoding v2 & Địa Giới Hành Chính Mới 34 Tỉnh/Thành (WBS 06.10) — *(Đã chuẩn hóa Clean Architecture)*

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.6.3, SDD IV.1.3 & TrackAsia Maps API v2)
- **Bài toán:** Khi Nhà tuyển dụng đăng tin tuyển dụng hoặc Ứng viên cập nhật vị trí tại Việt Nam, họ nhập một chuỗi địa chỉ văn bản (ví dụ: *"86 Cao Thắng, Quận 3, TP.HCM"*). Hệ thống sử dụng **TrackAsia Maps API v2** (`https://maps.track-asia.com/api/v2/geocode/json`) để phân giải địa chỉ thành tọa độ địa lý `(Latitude, Longitude)` lưu vào MySQL dưới dạng `POINT SRID 4326`, đồng thời trả về song song cả **địa giới hành chính mới 34 tỉnh/thành** (áp dụng từ 10.7.2025, `new_admin=true`) và **địa giới hành chính cũ 64 tỉnh/thành** (`include_old_admin=true`).
- **Chuyển đổi địa chỉ hành chính cũ ↔ mới:** Cung cấp thêm endpoint `POST /api/locations/convert-admin` tích hợp với TrackAsia Place Convert API v2 (`/api/v2/place/convert/json`) hỗ trợ chuyển đổi `old_to_new` (64 tỉnh -> 34 tỉnh) và `new_to_old` (34 tỉnh -> 64 tỉnh).
- **Ràng buộc hiệu năng từ SDD:** 
  > *"Initial distance-based filter is calculated in the .NET backend (Haversine/Spatial) rather than calling external Route API for every single comparison."*
  - Chỉ gọi TrackAsia Geocoding API khi cần **chuyển đổi địa chỉ sang tọa độ** (1 lần lúc tạo/sửa hoặc preview địa chỉ).
  - Khi tìm kiếm việc làm xung quanh hoặc tính điểm tương thích, backend tự tính toán khoảng cách nội bộ bằng công thức Haversine (`GeoLocation.CalculateDistanceKm`), tuyệt đối không spam API ngoài!

```mermaid
sequenceDiagram
    participant Client
    participant Controller as LocationsController (API)
    participant Handler as GeocodeAddressHandler (Application)
    participant Service as TrackAsiaLocationService (Infrastructure)
    participant TrackAsia as TrackAsia Geocoding API v2

    Client->>Controller: POST /api/locations/geocode { "address": "86 Cao Thắng, Quận 3, TP.HCM" }
    Controller->>Handler: HandleAsync(command)
    Handler->>Service: ILocationService.GeocodeAddressDetailedAsync(address)
    Service->>TrackAsia: GET /api/v2/geocode/json?address=...&key=...&new_admin=true&include_old_admin=true
    TrackAsia-->>Service: 200 OK { lat: 10.77099, lng: 106.68111, formatted_address (34 tỉnh), old_formatted_address (64 tỉnh) }
    Service-->>Handler: GeocodeResultDto
    Handler-->>Controller: Result<GeocodeResultDto>
    Controller-->>Client: 200 OK { latitude, longitude, inputAddress, formattedAddress, oldFormattedAddress }
```

---

### 💻 2. Cấu trúc code Chặng 1 (Chuẩn Clean Architecture)

#### Bước 1.1: Mã lỗi trong `ErrorCode.cs` (`CampusJob.Application`)
Trong `src/CampusJob.Application/Common/Exceptions/ErrorCode.cs`:

```csharp
public static readonly ErrorCode JobNotFound =
    new(4001, "The job posting was not found.", ErrorType.NotFound);

public static readonly ErrorCode SavedJobNotFound =
    new(4012, "The specified saved job was not found in your saved list.", ErrorType.NotFound);

public static readonly ErrorCode AddressRequired =
    new(8001, "Address is required and cannot be blank.", ErrorType.Validation);

public static readonly ErrorCode GeocodingFailed =
    new(8002, "Could not resolve coordinates for the provided address.", ErrorType.Validation);
```

#### Bước 1.2: Cấu hình `TrackAsiaSettings.cs` & Dịch vụ `TrackAsiaLocationService.cs` (`CampusJob.Infrastructure`)
- File `src/CampusJob.Infrastructure/Integrations/TrackAsia/TrackAsiaSettings.cs`: Ánh xạ section `"TrackAsia"` từ `appsettings.json` (`BaseUrl`, `ApiKey`, `NewAdmin = true`, `IncludeOldAdmin = true`, `TimeoutSeconds = 15`).
- File `src/CampusJob.Infrastructure/Integrations/TrackAsia/TrackAsiaLocationService.cs`: Thực thi interface `ILocationService` của tầng `Application` (gồm `GeocodeAddressAsync`, `GeocodeAddressDetailedAsync` và `ConvertAdminAddressAsync`) và được đăng ký qua `services.AddHttpClient<ILocationService, TrackAsiaLocationService>()`.

#### Bước 1.3: DTOs & Handlers (`CampusJob.Application`)
- File `src/CampusJob.Application/Features/Locations/DTOs/GeocodeResultDto.cs` (gồm `Latitude`, `Longitude`, `InputAddress`, `FormattedAddress` 34 tỉnh mới, `OldFormattedAddress` 64 tỉnh cũ).
- File `src/CampusJob.Application/Features/Locations/DTOs/ConvertAddressResultDto.cs`.
- File `src/CampusJob.Application/Features/Locations/Commands/GeocodeAddress/GeocodeAddressHandler.cs` và `src/CampusJob.Application/Features/Locations/Commands/ConvertAddress/ConvertAddressHandler.cs`.

#### Bước 1.4: Controller `LocationsController.cs` (`CampusJob.API`)
- File `src/CampusJob.API/Controllers/LocationsController.cs` cung cấp 2 endpoints:
  - `POST /api/locations/geocode`: Phân giải tọa độ kèm địa chỉ hành chính mới (34 tỉnh) & cũ (64 tỉnh).
  - `POST /api/locations/convert-admin`: Chuyển đổi qua lại địa chỉ hành chính cũ ↔ mới (`old_to_new` hoặc `new_to_old`).

---

## 🏠 CHẶNG 2: API Khám Phá Trang Chủ & Chi Tiết Công Việc (WBS 06.01, 06.05) — *(Đã chuẩn hóa Clean Architecture)*

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.5.1, III.5.5)
- **06.01 View Homepage:** Trang chủ cần 2 nguồn dữ liệu chính:
  1. Danh sách nhóm ngành công việc (`GET /api/categories`) kèm tổng số lượng việc làm đang mở (`TotalActiveJobs`).
  2. Danh sách việc làm tiêu biểu / việc tuyển gấp (`GET /api/jobs/featured?limit=6`).
- **06.05 View Job Details (`GET /api/jobs/{id}`):** Màn hình chi tiết bài đăng tải toàn bộ thông tin công khai:
  - Chi tiết công việc: Tên, mô tả, yêu cầu, mức lương, địa chỉ, tọa độ WGS84 (`Latitude = job.Location.Y`, `Longitude = job.Location.X`).
  - Nhà tuyển dụng (`RecruiterSummaryDto`): Tên công ty, địa chỉ, logo/avatar.
  - Các ca làm việc (`JobShiftDetailDto`): Ngày làm việc, giờ bắt đầu, giờ kết thúc, số lượng tuyển (`Vacancies`), số chỗ còn nhận (`RemainingVacancies = Vacancies - count(Confirmed + Unexpired Offered)`).
  - Trạng thái người dùng hiện tại (nếu đã đăng nhập): đã bookmark bài này chưa (`IsSaved`), đã nộp đơn vào ca nào chưa (`HasApplied`).

---

### 💻 2. Cấu trúc code Chặng 2 (Chuẩn Clean Architecture)

Toàn bộ các file của Chặng 2 đã được triển khai đúng chuẩn Clean Architecture:
1. **DTOs (`CampusJob.Application`):**
   - `src/CampusJob.Application/Features/Categories/DTOs/CategoryDto.cs`
   - `src/CampusJob.Application/Features/Jobs/DTOs/JobDetailsDto.cs`
   - `src/CampusJob.Application/Features/Jobs/DTOs/JobSummaryDto.cs`
2. **Repository Abstraction & Implementation:**
   - `src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs`
   - `src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs`
3. **Use Case Handlers (`CampusJob.Application`):**
   - `src/CampusJob.Application/Features/Categories/Queries/GetCategories/GetCategoriesHandler.cs`
   - `src/CampusJob.Application/Features/Jobs/Queries/GetFeaturedJobs/GetFeaturedJobsHandler.cs`
   - `src/CampusJob.Application/Features/Jobs/Queries/GetJobDetail/GetJobDetailHandler.cs`
4. **Controllers (`CampusJob.API`):**
   - `src/CampusJob.API/Controllers/CategoriesController.cs` (`GET /api/categories`)
   - `src/CampusJob.API/Controllers/JobsController.cs` (`GET /api/jobs/featured` và `GET /api/jobs/{id:long}`)

---

## 🔍 CHẶNG 3: API Tìm Kiếm, Lọc Đa Tiêu Chí & Gợi Ý Việc Làm (WBS 06.02, 06.03, 06.04) — *(Hướng Dẫn Chi Tiết Để Bạn Tự Thực Hành)*

> [!IMPORTANT]
> **Tại sao Chặng 3 cần thiết kế lại theo đúng Clean Architecture?**
> Trong mô hình Clean Architecture của `CampusJob_Backend`:
> - Project `CampusJob.Application` **không có reference** tới `CampusJob.Infrastructure` và cũng **không cài đặt** gói `Microsoft.EntityFrameworkCore`.
> - Nếu bạn tiêm trực tiếp `CampusJobDbContext` vào `GetJobsListHandler` (như cách viết tắt trong các project Monolith thông thường), trình biên dịch C# sẽ báo lỗi ngay lập tức vì `GetJobsListHandler` nằm ở tầng `Application`.
> - **Cách làm chuẩn:**
>   1. Tầng **`Application`** tạo DTO bộ lọc `JobSearchCriteria` tại `Features/Jobs/DTOs/JobSearchCriteria.cs` (đồng bộ với convention `ModerationJobFilters`, `CommunityPostFilters` của dự án) và khai báo phương thức `SearchActiveJobsAsync(...)` + `GetSavedJobIdsBySeekerAsync(...)` trên interface `IJobRepository`.
>   2. Tầng **`Infrastructure`** (`JobRepository.cs`) sử dụng `CampusJobDbContext` và `EF Core` (`AsNoTracking`, `Include`, `Where`) để truy vấn cơ sở dữ liệu MySQL.
>   3. Tầng **`Application`** (`GetJobsListHandler.cs`) gọi `_jobRepository`, thực hiện tính toán khoảng cách địa lý qua Domain ValueObject `GeoLocation`, lọc theo bán kính `RadiusKm`, tính số ca còn trống, sắp xếp (`SortBy`) và phân trang (`PaginatedResult<JobSummaryDto>`).

---

### 🧠 1. Nắm Vững Luồng Hoạt Động Toàn Diện Của Chặng 3

Hãy quan sát sơ đồ tuần tự dưới đây để hiểu rõ trách nhiệm của từng tầng khi người dùng tìm kiếm & lọc việc làm:

```mermaid
sequenceDiagram
    actor User as Ứng viên / Khách (Client)
    participant API as JobsController (API)
    participant Handler as GetJobsListHandler (Application)
    participant Repo as JobRepository (Infrastructure - EF Core)
    participant Geo as GeoLocation (Domain)
    participant DB as MySQL (campusjob)

    User->>API: 1. GET /api/jobs?keyword=pha+che&categoryId=2&latitude=10.76&longitude=106.68&radiusKm=5
    API->>Handler: 2. HandleAsync(GetJobsListQuery)
    Handler->>Repo: 3. SearchActiveJobsAsync(criteria)
    Note over Repo,DB: Lọc tại Database (SQL WHERE):<br/>- Hard Rules (OPEN, !IsHidden, Approved, Chưa hết hạn)<br/>- Keyword (Title, Desc, Address, CompanyName)<br/>- CategoryId, MinSalary, MaxSalary, Urgent<br/>- WorkDate, StartTime, EndTime
    Repo->>DB: 4. SELECT ... FROM jobs INCLUDE Category, Recruiter, JobTimeSlots.Applications
    DB-->>Repo: 5. Danh sách Entities (IReadOnlyList<Job>)
    Repo-->>Handler: 6. Trả về danh sách Job thỏa điều kiện SQL

    opt Nếu người dùng đã đăng nhập (IsAuthenticated)
        Handler->>Repo: 7. GetSavedJobIdsBySeekerAsync(userId)
        Repo->>DB: 8. SELECT job_id FROM saved_job WHERE jobseeker_id = @userId
        DB-->>Handler: 9. HashSet<long> savedJobIds (Tra cứu O(1), chống lỗi N+1 query!)
    end

    loop 10. Duyệt từng Job trong bộ nhớ
        Handler->>Geo: Tính khoảng cách Haversine từ (userLat, userLng) tới (job.Location.Y, job.Location.X)
        Geo-->>Handler: distanceKm
        Note over Handler: - Nếu distanceKm > RadiusKm -> Bỏ qua (continue)<br/>- Đếm số ca còn chỗ (AvailableShiftsCount)<br/>- Tìm ca làm việc gần nhất từ hôm nay (NextShift)<br/>- Ánh xạ sang JobSummaryDto
    end

    Note over Handler: 11. Sắp xếp (SortBy: salary / distance / createdAt)<br/>12. Phân trang (Skip & Take -> PaginatedResult)
    Handler-->>API: 13. Result<PaginatedResult<JobSummaryDto>>
    API-->>User: 14. 200 OK (JSON PaginatedResult)
```

---

### 💻 2. Hướng Dẫn Code Từng Bước Cho Chặng 3 (Step-by-Step)

#### Bước 3.1: Kiểm tra `JobSummaryDto.cs` (Đã có sẵn từ Chặng 2)
Mở file `src/CampusJob.Application/Features/Jobs/DTOs/JobSummaryDto.cs` và kiểm tra xem đã có đủ 19 thuộc tính sau chưa:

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

**🔍 Giải thích ý nghĩa các trường quan trọng trong `JobSummaryDto`:**
- `Latitude` & `Longitude`: Tọa độ địa lý của nơi làm việc để Frontend hiển thị chấm (Pin) trên bản đồ hoặc tính khoảng cách.
- `DistanceKm`: Khoảng cách đường chim bay (km) từ vị trí hiện tại của sinh viên đến nơi làm việc. Có giá trị `null` nếu sinh viên không truyền `Latitude`/`Longitude` lên khi tìm kiếm.
- `NextWorkDate`, `NextStartTime`, `NextEndTime`: Thông tin của **ca làm việc sắp tới gần nhất** (tính từ ngày hôm nay trở đi) để hiển thị ngay trên thẻ Job Card ngoài danh sách.
- `AvailableShiftsCount`: Số lượng ca làm việc của bài đăng này **vẫn còn chỗ trống** (`Vacancies > số người đã Confirmed + số người đang được Offered còn hạn`).
- `IsSaved`: Cho biết sinh viên đang đăng nhập đã thả tim (lưu) công việc này hay chưa để tô sáng icon Bookmark trên giao diện.

---

#### Bước 3.2: Tạo `JobSearchCriteria.cs`, mở rộng `IJobRepository.cs` và triển khai trong `JobRepository.cs`

##### 3.2.1. Tạo file `src/CampusJob.Application/Features/Jobs/DTOs/JobSearchCriteria.cs`
Để đồng bộ với convention tổ chức code của dự án (như `ModerationJobFilters` trong `Features/Moderation/DTOs` hay `CommunityPostFilters` trong `Features/Community/DTOs`), bạn tạo một file mới `JobSearchCriteria.cs` trong thư mục `src/CampusJob.Application/Features/Jobs/DTOs/`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/DTOs/JobSearchCriteria.cs
namespace CampusJob.Application.Features.Jobs.DTOs;

/// <summary>
/// Bộ tiêu chí lọc việc làm tại tầng Database (SQL Query).
/// Tách riêng khỏi GetJobsListQuery để IJobRepository không phụ thuộc ngược vào một Use Case cụ thể.
/// </summary>
public record JobSearchCriteria(
    string? Keyword = null,
    int? CategoryId = null,
    decimal? MinSalary = null,
    decimal? MaxSalary = null,
    bool? Urgent = null,
    DateOnly? WorkDate = null,
    TimeSpan? StartTime = null,
    TimeSpan? EndTime = null
);
```

##### 3.2.2. Khai báo hàm trong `src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs`
Mở file `src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs`, thêm `using CampusJob.Application.Features.Jobs.DTOs;` ở đầu file và bổ sung 2 phương thức `SearchActiveJobsAsync` & `GetSavedJobIdsBySeekerAsync` (kèm default implementation `=> Task.FromResult(...)` để các class `FakeJobRepository` trong project Unit Test không bị lỗi biên dịch):

```csharp
// File: src/CampusJob.Application/Abstractions/Persistence/IJobRepository.cs
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IJobRepository
{
    Task<Job?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<Job?> GetJobDetailAsync(long id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
    Task<IReadOnlyList<Job>> GetFeaturedJobsAsync(int limit = 6, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());
    Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Category>>(Array.Empty<Category>());
    Task<bool> IsJobSavedBySeekerAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    Task<bool> HasSeekerAppliedAsync(long jobId, string jobSeekerId, CancellationToken cancellationToken = default) => Task.FromResult(false);

    // --- Bổ sung cho Chặng 3 (Search & Filter Jobs) ---
    Task<IReadOnlyList<Job>> SearchActiveJobsAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());

    Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new HashSet<long>());

    Task<IReadOnlyList<Job>> GetActiveJobsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Job>> GetByRecruiterIdAsync(string recruiterId, CancellationToken cancellationToken = default);
    Task AddAsync(Job job, CancellationToken cancellationToken = default);
    Task UpdateAsync(Job job, CancellationToken cancellationToken = default);
    Task<bool> CategoryExistsAsync(int categoryId, CancellationToken cancellationToken = default) => Task.FromResult(true);
    Task<bool> AllSkillsExistAsync(IReadOnlyCollection<long> skillIds, CancellationToken cancellationToken = default) => Task.FromResult(true);
    Task<(IReadOnlyList<Job> Items, int TotalCount)> GetRecruiterJobsPagedAsync(string recruiterId, string? keyword, JobStatus? status, bool? isHidden, JobAiModerationStatus? aiModerationStatus, int pageNumber, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult<(IReadOnlyList<Job> Items, int TotalCount)>((Array.Empty<Job>(), 0));
    Task<Job?> GetWithDetailsByIdAsync(long id, CancellationToken cancellationToken = default) => GetByIdAsync(id, cancellationToken);
    Task<IReadOnlyList<Job>> GetOverdueOpenJobsAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Job>>(Array.Empty<Job>());
}
```

##### 3.2.3. Cài đặt `SearchActiveJobsAsync` và `GetSavedJobIdsBySeekerAsync` trong `JobRepository.cs`
Mở file `src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs`, thêm `using CampusJob.Application.Features.Jobs.DTOs;` ở đầu file và thêm 2 phương thức sau vào trong class `JobRepository`:

```csharp
    public async Task<IReadOnlyList<Job>> SearchActiveJobsAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        // 1. Áp dụng 5 Quy tắc lọc cứng (Hard Filtering Rules - SDD mục IV.1.2):
        // Chỉ lấy các bài đăng đang mở (OPEN), không bị ẩn (!IsHidden), đã được AI duyệt (Approved),
        // không bị Manager chặn, và chưa hết hạn (ExpiredAtUtc == null || ExpiredAtUtc > now).
        var jobsQuery = _dbContext.Jobs
            .AsNoTracking()
            .Include(j => j.Category)
            .Include(j => j.Recruiter)
                .ThenInclude(r => r.User)
            .Include(j => j.JobTimeSlots)
                .ThenInclude(s => s.Applications)
            .Where(j => j.Status == JobStatus.Open
                     && !j.IsHidden
                     && j.AiModerationStatus == JobAiModerationStatus.Approved
                     && (j.ManagerModerationStatus == JobManagerModerationStatus.NotRequired
                         || j.ManagerModerationStatus == JobManagerModerationStatus.Approved)
                     && (j.ExpiredAtUtc == null || j.ExpiredAtUtc > now));

        // 2. Lọc theo từ khóa (Keyword): tìm trong Tiêu đề, Mô tả, Địa chỉ hoặc Tên công ty
        if (!string.IsNullOrWhiteSpace(criteria.Keyword))
        {
            var kw = criteria.Keyword.Trim().ToLower();
            jobsQuery = jobsQuery.Where(j =>
                j.Title.ToLower().Contains(kw) ||
                j.Description.ToLower().Contains(kw) ||
                j.Address.ToLower().Contains(kw) ||
                j.Recruiter.CompanyName.ToLower().Contains(kw));
        }

        // 3. Lọc theo nhóm ngành (CategoryId)
        if (criteria.CategoryId.HasValue && criteria.CategoryId.Value > 0)
        {
            jobsQuery = jobsQuery.Where(j => j.CategoryId == criteria.CategoryId.Value);
        }

        // 4. Lọc theo khoảng lương (MinSalary / MaxSalary)
        if (criteria.MinSalary.HasValue && criteria.MinSalary.Value > 0)
        {
            jobsQuery = jobsQuery.Where(j => j.Salary >= criteria.MinSalary.Value);
        }

        if (criteria.MaxSalary.HasValue && criteria.MaxSalary.Value > 0)
        {
            jobsQuery = jobsQuery.Where(j => j.Salary <= criteria.MaxSalary.Value);
        }

        // 5. Lọc theo cờ Tuyển gấp (Urgent)
        if (criteria.Urgent.HasValue)
        {
            jobsQuery = jobsQuery.Where(j => j.Urgent == criteria.Urgent.Value);
        }

        // 6. Lọc theo ngày làm việc và khung giờ ca làm việc (WorkDate, StartTime, EndTime)
        if (criteria.WorkDate.HasValue || criteria.StartTime.HasValue || criteria.EndTime.HasValue)
        {
            jobsQuery = jobsQuery.Where(j => j.JobTimeSlots.Any(s =>
                (!criteria.WorkDate.HasValue || s.WorkDate == criteria.WorkDate.Value) &&
                (!criteria.StartTime.HasValue || s.StartTime >= criteria.StartTime.Value) &&
                (!criteria.EndTime.HasValue || s.EndTime <= criteria.EndTime.Value)));
        }

        return await jobsQuery.ToListAsync(cancellationToken);
    }

    public async Task<HashSet<long>> GetSavedJobIdsBySeekerAsync(
        string jobSeekerId,
        CancellationToken cancellationToken = default)
    {
        var ids = await _dbContext.SavedJobs
            .AsNoTracking()
            .Where(s => s.JobSeekerId == jobSeekerId)
            .Select(s => s.JobId)
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }
```

**🔍 Giải thích chi tiết kỹ thuật ở Bước 3.2:**
1. **Tại sao phải dùng `.AsNoTracking()`?**
   - Đây là truy vấn chỉ đọc (`Read-Only Query`). Khi bật `.AsNoTracking()`, EF Core không tạo Snapshot theo dõi thay đổi cho hàng trăm đối tượng `Job`, `JobTimeSlot`, `Application` trong bộ nhớ, giúp tốc độ truy vấn nhanh hơn 30–40% và giảm đáng kể RAM.
2. **Tại sao phải gộp điều kiện `WorkDate`, `StartTime`, `EndTime` vào chung một `.Any(s => ...)`?**
   - Một công việc (`Job`) có nhiều ca làm việc (`JobTimeSlots`). Nếu bạn tách thành 3 câu `.Where(j => j.JobTimeSlots.Any(...))` rời nhau, SQL sẽ hiểu nhầm là: *"Ca 1 thỏa mãn ngày làm việc, còn Ca 2 ở một ngày khác thỏa mãn giờ bắt đầu"*. Gộp chung vào **1 mệnh đề `.Any(...)` duy nhất** đảm bảo phải có **ít nhất một ca làm việc cụ thể** thỏa mãn đồng thời cả ngày lẫn khung giờ mà sinh viên tìm kiếm!
3. **Tại sao dùng `GetSavedJobIdsBySeekerAsync` trả về `HashSet<long>` thay vì gọi `IsJobSavedBySeekerAsync` trong vòng lặp?**
   - Nếu danh sách có 50 việc làm mà bạn gọi `IsJobSavedBySeekerAsync` trong vòng lặp `foreach`, hệ thống sẽ bắn 50 câu lệnh `SELECT` xuống MySQL (lỗi kinh điển **N+1 Query Problem**).
   - Thay vào đó, lấy toàn bộ `JobId` mà sinh viên đã lưu trong **1 câu lệnh SQL duy nhất** và đưa vào `HashSet<long>`. Khi lặp qua 50 hay 1.000 việc làm, phép kiểm tra `savedJobIds.Contains(job.Id)` trên RAM chỉ tốn độ phức tạp $O(1)$!

---

#### Bước 3.3: Tạo `GetJobsListQuery.cs` và `GetJobsListHandler.cs` (Tầng `Application`)

##### 3.3.1. Tạo file `src/CampusJob.Application/Features/Jobs/Queries/GetJobsList/GetJobsListQuery.cs`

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

##### 3.3.2. Tạo file `src/CampusJob.Application/Features/Jobs/Queries/GetJobsList/GetJobsListHandler.cs`

```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetJobsList/GetJobsListHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using CampusJob.Domain.ValueObjects;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobsList;

public class GetJobsListHandler
{
    private readonly IJobRepository _jobRepository;
    private readonly ICurrentUser _currentUser;

    public GetJobsListHandler(IJobRepository jobRepository, ICurrentUser currentUser)
    {
        _jobRepository = jobRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<PaginatedResult<JobSummaryDto>>> HandleAsync(
        GetJobsListQuery query,
        CancellationToken cancellationToken = default)
    {
        // 1. Chuẩn hóa tham số phân trang an toàn (tránh Page <= 0 hoặc PageSize quá lớn gây quá tải)
        var page = query.Page <= 0 ? 1 : query.Page;
        var pageSize = query.PageSize <= 0 ? 10 : Math.Min(query.PageSize, 50);

        // 2. Truy vấn danh sách Job thỏa mãn các điều kiện SQL thông qua IJobRepository
        var criteria = new JobSearchCriteria(
            Keyword: query.Keyword,
            CategoryId: query.CategoryId,
            MinSalary: query.MinSalary,
            MaxSalary: query.MaxSalary,
            Urgent: query.Urgent,
            WorkDate: query.WorkDate,
            StartTime: query.StartTime,
            EndTime: query.EndTime
        );

        var jobList = await _jobRepository.SearchActiveJobsAsync(criteria, cancellationToken);

        // 3. Nếu người dùng đã đăng nhập, lấy tập hợp các JobId đã lưu (1 query duy nhất -> O(1) lookup)
        var savedJobIds = new HashSet<long>();
        if (_currentUser.IsAuthenticated && !string.IsNullOrWhiteSpace(_currentUser.UserId))
        {
            savedJobIds = await _jobRepository.GetSavedJobIdsBySeekerAsync(_currentUser.UserId, cancellationToken);
        }

        // 4. Khởi tạo đối tượng tọa độ người dùng (nếu Client có gửi kèm Latitude & Longitude)
        GeoLocation? userLoc = null;
        if (query.Latitude.HasValue && query.Longitude.HasValue)
        {
            userLoc = new GeoLocation(query.Latitude.Value, query.Longitude.Value);
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var items = new List<JobSummaryDto>(jobList.Count);

        // 5. Duyệt qua từng Job để tính khoảng cách địa lý, lọc bán kính và tổng hợp thông tin ca làm
        foreach (var job in jobList)
        {
            double? distanceKm = null;
            if (userLoc is not null && job.Location is not null)
            {
                // Lưu ý: Trong SRID 4326, Location.Y là Vĩ độ (Latitude), Location.X là Kinh độ (Longitude)
                var jobLoc = new GeoLocation(job.Location.Y, job.Location.X);
                distanceKm = Math.Round(userLoc.CalculateDistanceKm(jobLoc), 2);

                // Nếu người dùng lọc theo bán kính (RadiusKm) mà khoảng cách vượt quá -> loại bỏ
                if (query.RadiusKm.HasValue && query.RadiusKm.Value > 0 && distanceKm > query.RadiusKm.Value)
                {
                    continue;
                }
            }

            // Tìm ca làm việc gần nhất tính từ hôm nay trở đi
            var nextShift = job.JobTimeSlots
                .Where(s => s.WorkDate >= today)
                .OrderBy(s => s.WorkDate)
                .ThenBy(s => s.StartTime)
                .FirstOrDefault()
                ?? job.JobTimeSlots
                    .OrderBy(s => s.WorkDate)
                    .ThenBy(s => s.StartTime)
                    .FirstOrDefault();

            // Đếm số lượng ca làm việc vẫn còn chỉ tiêu tuyển (Vacancies > Occupied)
            var availableShiftsCount = job.JobTimeSlots.Count(s =>
            {
                var occupied = s.Applications.Count(a =>
                    a.Status == ApplicationStatus.Confirmed ||
                    (a.Status == ApplicationStatus.Offered && a.OfferExpiresAtUtc > now));
                return s.Vacancies > occupied;
            });

            items.Add(new JobSummaryDto(
                Id: job.Id,
                Title: job.Title,
                CompanyName: job.Recruiter?.CompanyName ?? string.Empty,
                CompanyAvatarUrl: job.Recruiter?.LogoUrl ?? job.Recruiter?.User?.AvatarUrl,
                CategoryId: job.CategoryId,
                CategoryName: job.Category?.Name ?? string.Empty,
                Address: job.Address,
                Latitude: job.Location?.Y ?? 0,
                Longitude: job.Location?.X ?? 0,
                SalaryPerHour: job.Salary,
                Urgent: job.Urgent,
                DistanceKm: distanceKm,
                NextWorkDate: nextShift?.WorkDate,
                NextStartTime: nextShift?.StartTime,
                NextEndTime: nextShift?.EndTime,
                AvailableShiftsCount: availableShiftsCount,
                MatchScore: null,
                IsSaved: savedJobIds.Contains(job.Id),
                CreatedAtUtc: job.CreatedAtUtc
            ));
        }

        // 6. Sắp xếp kết quả theo tiêu chí (SortBy & SortOrder)
        var isAsc = string.Equals(query.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        items = (query.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "salary" => isAsc
                ? items.OrderBy(x => x.SalaryPerHour ?? 0m).ToList()
                : items.OrderByDescending(x => x.SalaryPerHour ?? 0m).ToList(),

            "distance" when userLoc is not null => isAsc
                ? items.OrderBy(x => x.DistanceKm ?? double.MaxValue).ToList()
                : items.OrderByDescending(x => x.DistanceKm ?? 0d).ToList(),

            _ => isAsc
                ? items.OrderBy(x => x.CreatedAtUtc).ToList()
                : items.OrderByDescending(x => x.Urgent).ThenByDescending(x => x.CreatedAtUtc).ToList()
        };

        // 7. Cắt trang (Skip / Take) và đóng gói vào PaginatedResult
        var totalCount = items.Count;
        var pagedItems = items
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        var paginatedResult = new PaginatedResult<JobSummaryDto>(pagedItems, totalCount, page, pageSize);
        return Result<PaginatedResult<JobSummaryDto>>.Success(paginatedResult);
    }
}
```

**🔍 Giải thích chi tiết luồng xử lý bên trong `GetJobsListHandler`:**
1. **Không còn bất kỳ phụ thuộc nào vào `Infrastructure`:**
   - Bạn có thể thấy ở phần `using` đầu file `GetJobsListHandler.cs` chỉ dùng `CampusJob.Application.*` và `CampusJob.Domain.*`. Điều này giúp Handler tuân thủ 100% nguyên lý **Dependency Inversion (SOLID)** và rất dễ viết Unit Test bằng Mock `IJobRepository`.
2. **Tại sao bước lọc bán kính (`RadiusKm`) và phân trang (`Skip/Take`) lại thực hiện sau khi gọi `SearchActiveJobsAsync`?**
   - Vì khoảng cách `DistanceKm` được tính động theo tọa độ `(Latitude, Longitude)` của từng người dùng tại thời điểm gửi request bằng công thức lượng giác cầu Haversine (`GeoLocation.CalculateDistanceKm`).
   - Sau khi loại bỏ các công việc nằm ngoài bán kính `RadiusKm`, tổng số lượng bản ghi thực tế (`totalCount = items.Count`) mới được xác định chính xác, từ đó sắp xếp theo khoảng cách (`SortBy = "distance"`) và phân trang (`Skip` / `Take`) mới không bị lệch trang!
3. **Cách tính `availableShiftsCount` đúng chuẩn nghiệp vụ ca làm việc (Shift Capacity):**
   - Trong CampusJob, một chỗ làm việc trong ca được coi là **đã bị chiếm (`occupied`)** khi:
     - Ứng viên đã xác nhận đi làm (`ApplicationStatus.Confirmed`), **HOẶC**
     - Nhà tuyển dụng vừa gửi lời mời nhận việc và lời mời đó vẫn còn trong thời hạn phản hồi 12 tiếng (`ApplicationStatus.Offered && OfferExpiresAtUtc > now`).
   - Do đó số chỗ trống còn lại của ca là `s.Vacancies - occupied`. Ca nào có `s.Vacancies > occupied` thì được tính là 1 ca còn nhận người (`availableShiftsCount`).
4. **Sắp xếp mặc định ưu tiên tin Tuyển gấp (`Urgent`):**
   - Khi người dùng không chọn sắp xếp theo lương hay khoảng cách, mặc định hệ thống ưu tiên đẩy các bài đăng `Urgent == true` lên đầu (`OrderByDescending(x => x.Urgent).ThenByDescending(x => x.CreatedAtUtc)`), đúng với quyền lợi gói đăng tin khẩn của Nhà tuyển dụng.

---

#### Bước 3.4: Cập nhật `JobsController.cs` và Đăng ký Dependency Injection

##### 3.4.1. Cập nhật `src/CampusJob.API/Controllers/JobsController.cs`
Mở file `src/CampusJob.API/Controllers/JobsController.cs`:
1. Thêm `using CampusJob.Application.Common.Models;` và `using CampusJob.Application.Features.Jobs.Queries.GetJobsList;` ở đầu file.
2. Tiêm `GetJobsListHandler _getJobsListHandler` vào constructor của `JobsController`.
3. Thay thế hàm `[HttpGet] GetJobs` đang là placeholder bằng đoạn code sau:

```csharp
    /// <summary>Tìm kiếm và lọc danh sách việc làm đa tiêu chí (WBS 06.02, 06.03, 06.04).</summary>
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PaginatedResult<JobSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedResult<JobSummaryDto>>> GetJobs(
        [FromQuery] GetJobsListQuery query,
        CancellationToken cancellationToken = default)
    {
        var result = await _getJobsListHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }
```

##### 3.4.2. Đăng ký `GetJobsListHandler` vào `src/CampusJob.Application/DependencyInjection.cs`
Mở `src/CampusJob.Application/DependencyInjection.cs`:
1. Thêm `using CampusJob.Application.Features.Jobs.Queries.GetJobsList;` ở đầu file.
2. Trong phương thức `AddApplication`, bổ sung dòng đăng ký:

```csharp
        // Categories, Locations & Jobs Discovery
        services.AddScoped<GeocodeAddressHandler>();
        services.AddScoped<GetCategoriesHandler>();
        services.AddScoped<GetJobDetailHandler>();
        services.AddScoped<GetFeaturedJobsHandler>();
        services.AddScoped<GetJobsListHandler>(); // <-- Bổ sung dòng này cho Chặng 3
```

---

#### Bước 3.5: Hiểu rõ Luồng Gợi Ý Việc Làm Thông Minh (`Matching` - Đã có sẵn trong hệ thống)
Ngoài API tìm kiếm chủ động `GET /api/jobs`, Chặng 3 còn có tính năng **Gợi ý việc làm thông minh theo hồ sơ & lịch rảnh của sinh viên** đã được cài đặt tại:
- **Controller:** `src/CampusJob.API/Controllers/MatchingController.cs` (`GET /api/matching/jobs/{jobSeekerId}`)
- **Query & Handler:** `src/CampusJob.Application/Features/Matching/Queries/GetMatchingJobsQuery.cs`
- **Service điều phối:** `src/CampusJob.Application/Features/Matching/Services/MatchingCoordinator.cs`
- **Thuật toán tính điểm (Domain Rule):** `src/CampusJob.Domain/Rules/MatchingScoreCalculator.cs`

**Công thức tính điểm tương thích (`MatchScore` từ `0` đến `100`):**
$$\text{MatchScore} = 100 \times \frac{w_d \cdot D + w_s \cdot S + w_c \cdot C}{w_d + w_s + w_c}$$
Trong đó:
- $D \in [0, 1]$: Điểm khoảng cách địa lý (càng gần vị trí của sinh viên so với `MaxDistanceKm` thì $D$ càng tiến về $1$).
- $S \in [0, 1]$: Điểm mức lương (nếu lương công việc $\ge$ `ExpectedSalaryMin` của sinh viên thì $S = 1$).
- $C \in \{0, 1\}$: Điểm ngành nghề yêu thích ($C = 1$ nếu `CategoryId` của công việc nằm trong danh sách ngành nghề ưa thích của sinh viên).
- $w_d, w_s, w_c$: Trọng số ưu tiên cá nhân hóa do sinh viên thiết lập trong bảng `jobseeker_preferences`.

---

## 🔖 CHẶNG 4: Nhóm API Quản Lý Việc Làm Đã Lưu (Saved Jobs - WBS 06.06 -> 06.09) — *(Đã chuẩn hóa Clean Architecture)*

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.5.7, SDD III.3.22)
- Bảng trong CSDL: `saved_job` `(jobseeker_id, job_id, saved_at)`.
- **06.06 Save Job (`POST /api/job-seekers/me/saved-jobs/{jobId}`):** Khi sinh viên bấm bookmark, lưu bản ghi thông qua `ISavedJobRepository` và `IUnitOfWork`. Nếu đã lưu rồi thì xử lý **Idempotent** (không báo lỗi trùng lặp, trả về `200 OK`).
- **06.07 & 06.08 View Saved Jobs (`GET /api/job-seekers/me/saved-jobs`):** Xem danh sách việc đã lưu có phân trang, hiển thị rõ trạng thái việc làm (`JobStatus`) và cờ hết hạn (`IsExpired`).
- **06.09 Remove Saved Job (`DELETE /api/job-seekers/me/saved-jobs/{jobId}`):** Xóa bản ghi trong `saved_job` khi sinh viên bỏ lưu.

```mermaid
sequenceDiagram
    participant Seeker as Sinh viên (Job Seeker)
    participant Controller as SavedJobsController (API)
    participant Handler as SaveJobHandler (Application)
    participant Repo as SavedJobRepository (Infrastructure)
    participant UoW as EfUnitOfWork (Infrastructure)
    participant DB as MySQL (saved_job)

    Seeker->>Controller: POST /api/job-seekers/me/saved-jobs/{jobId} (Bearer Token)
    Controller->>Handler: HandleAsync(SaveJobCommand)
    Handler->>Repo: IJobRepository.GetByIdAsync(jobId)
    Handler->>Repo: ISavedJobRepository.ExistsAsync(jobId, jobSeekerId)
    alt Chưa lưu
        Handler->>Repo: ISavedJobRepository.AddAsync(savedJob)
        Handler->>UoW: IUnitOfWork.SaveChangesAsync()
        UoW->>DB: INSERT INTO saved_job (jobseeker_id, job_id, saved_at)
    end
    Handler-->>Controller: Result<string>.Success("Job saved successfully.")
    Controller-->>Seeker: 200 OK
```

---

### 💻 2. Cấu trúc code Chặng 4 (Chuẩn Clean Architecture đã có trong dự án)

1. **DTO (`CampusJob.Application`):**
   - `src/CampusJob.Application/Features/SavedJobs/DTOs/SavedJobDto.cs`
2. **Repository Interface & Implementation:**
   - `src/CampusJob.Application/Abstractions/Persistence/ISavedJobRepository.cs`
   - `src/CampusJob.Infrastructure/Persistence/Repositories/SavedJobRepository.cs`
3. **Handlers (`CampusJob.Application` - dùng `ISavedJobRepository`, `IUnitOfWork` và `AppException`):**
   - `src/CampusJob.Application/Features/SavedJobs/Commands/SaveJob/SaveJobHandler.cs`
   - `src/CampusJob.Application/Features/SavedJobs/Commands/RemoveSavedJob/RemoveSavedJobHandler.cs`
   - `src/CampusJob.Application/Features/SavedJobs/Queries/GetMySavedJobs/GetMySavedJobsHandler.cs`
4. **Controller (`CampusJob.API`):**
   - `src/CampusJob.API/Controllers/SavedJobsController.cs`

---

## ⚙️ CHẶNG 5: Đăng Ký DI, Chạy Swagger & Viết Unit Tests (xUnit)

### 1. Kiểm tra đăng ký trong `DependencyInjection.cs`
Trong `src/CampusJob.Application/DependencyInjection.cs`:

```csharp
        // Categories, Locations & Jobs Discovery
        services.AddScoped<GeocodeAddressHandler>();
        services.AddScoped<ConvertAddressHandler>();
        services.AddScoped<GetCategoriesHandler>();
        services.AddScoped<GetJobDetailHandler>();
        services.AddScoped<GetFeaturedJobsHandler>();
        services.AddScoped<GetJobsListHandler>(); // Sau khi bạn hoàn thành Chặng 3

        // Saved Jobs
        services.AddScoped<SaveJobHandler>();
        services.AddScoped<RemoveSavedJobHandler>();
        services.AddScoped<GetMySavedJobsHandler>();
```

Và trong `src/CampusJob.Infrastructure/DependencyInjection.cs`:
```csharp
        services.AddScoped<IJobRepository, JobRepository>();
        services.AddScoped<ISavedJobRepository, SavedJobRepository>();
        services.Configure<TrackAsiaSettings>(configuration.GetSection(TrackAsiaSettings.SectionName));
        services.AddHttpClient<ILocationService, TrackAsiaLocationService>();
```

---

### 2. Bật Swagger & Kiểm Thử Từng API

Chạy lệnh khởi động Backend:
```bash
dotnet run --project src/CampusJob.API/CampusJob.API.csproj
```
Truy cập `http://localhost:5042/swagger` và thực hiện kiểm thử theo kịch bản:

1. **Test `POST /api/locations/geocode` & `POST /api/locations/convert-admin` (Chặng 1 - 06.10):**
   - Body `/api/locations/geocode`: `{ "address": "86 Cao Thắng, Phường 4, Quận 3, TP.HCM" }`
   - Kết quả mong đợi: `200 OK` kèm `latitude`, `longitude`, `formattedAddress` (địa giới mới 34 tỉnh/thành) và `oldFormattedAddress` (địa giới cũ 64 tỉnh/thành).
   - Body `/api/locations/convert-admin`: `{ "address": "Phường 4, Quận 3, Thành phố Hồ Chí Minh", "migrateType": "old_to_new" }`
   - Kết quả mong đợi: `200 OK` kèm địa chỉ hành chính mới sau sáp nhập (`formattedAddress: "Phường Bàn Cờ, Thành phố Hồ Chí Minh"`).
2. **Test `GET /api/categories` & `GET /api/jobs/featured` (Chặng 2 - 06.01):**
   - Kết quả: Trả về danh sách nhóm ngành kèm số lượng bài đăng còn hoạt động `totalActiveJobs` và danh sách việc làm nổi bật.
3. **Test `GET /api/jobs` (Chặng 3 - 06.02, 06.03, 06.04 - Sau khi bạn code xong Chặng 3):**
   - Thử truyền `keyword=Pha chế` -> Chỉ trả về bài đăng phù hợp.
   - Thử truyền `latitude=10.7721&longitude=106.6800&radiusKm=5&sortBy=distance&sortOrder=asc` -> Trả về bài đăng kèm trường `distanceKm` được sắp xếp từ gần đến xa.
4. **Test `GET /api/jobs/101` (Chặng 2 - 06.05):**
   - Trả về toàn bộ thông tin chi tiết bài đăng, danh sách ca làm việc và số chỗ còn lại (`remainingVacancies`).
5. **Test Lưu & Bỏ Lưu Việc Làm (Chặng 4 - 06.06 -> 06.09):**
   - Đăng nhập tài khoản sinh viên (`JOBSEEKER`), lấy `accessToken` dán vào nút `Authorize` trên Swagger.
   - Gọi `POST /api/job-seekers/me/saved-jobs/101` -> Trả về `200 OK`.
   - Gọi `GET /api/job-seekers/me/saved-jobs` -> Thấy bài đăng `101` xuất hiện trong danh sách.
   - Gọi `DELETE /api/job-seekers/me/saved-jobs/101` -> Trả về `200 OK`.
   - Gọi lại `GET` -> Danh sách trống.
