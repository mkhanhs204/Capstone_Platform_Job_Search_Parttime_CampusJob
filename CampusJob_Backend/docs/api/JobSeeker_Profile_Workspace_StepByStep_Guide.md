# Hướng Dẫn Code Tuần Tự Từng API: Hồ Sơ Cá Nhân & Không Gian Làm Việc Ứng Viên (Job Seeker Profile & Workspace Management - WBS 03)

> 🎯 **Mục tiêu của tài liệu này:**
> Hướng dẫn triển khai chi tiết **từng tính năng và API (Vertical Slice)** phục vụ trọn vẹn nhóm chức năng **WBS 03: Professional Profile and CV Management**:
> - `03.01 View Personal Profile Workspace` (Xem không gian hồ sơ tổng hợp)
> - `03.02 Manage Self-Introduction` (Cập nhật giới thiệu bản thân)
> - `03.03 Manage Portfolio Media` (Upload ảnh/video chứng chỉ, thêm liên kết dự án, sắp xếp thứ tự, xóa media)
> - `03.04 Manage Skills` (Gắn kỹ năng & trình độ thành thạo vào hồ sơ)
> - `03.05 CV Management` (Tải lên CV PDF lên Cloudinary, xem thông tin CV hiện tại, xóa CV)
> - `03.06 Update Basic Info & Location` (Cập nhật họ tên, ngày sinh, giới tính, địa chỉ & tọa độ Google Maps)
> - `03.07 Publish / Hide Profile & Public Preview` (Bật/tắt công khai hồ sơ, xem trước hồ sơ dưới góc nhìn Nhà tuyển dụng)
>
> **Nguyên tắc học & làm:**
> Mỗi **Chặng** tương ứng với một cụm tính năng hoàn chỉnh. Trong mỗi chặng, bạn sẽ:
> 1. **Hiểu kịch bản nghiệp vụ & luồng dữ liệu** chuẩn hóa theo tài liệu `SRS.md` và `SDD.md`.
> 2. **Viết code chuẩn Clean Architecture** (`Domain/Entities` -> `Application/DTOs, Handlers` -> `Infrastructure/Persistence` -> `API/Controllers`).
> 3. **Bật Swagger kiểm thử ngay lập tức** trước khi bước sang chặng tiếp theo.

---

## 🗺️ Lộ Trình 6 Chặng Thực Hành

```mermaid
flowchart TD
    S0["Chặng 0: Chuẩn bị CSDL & Dữ liệu mẫu (Skills, JobSeeker mẫu, Portfolio, CV) (5 phút)"] --> S1
    S1["Chặng 1: API Xem Không Gian Hồ Sơ & Cập Nhật Giới Thiệu Bản Thân (WBS 03.01, 03.02)\nGET /api/job-seekers/me/profile & PUT .../self-introduction"] --> S2
    S2["Chặng 2: API Quản Lý Portfolio Media Đa Phương Tiện (Ảnh, Video, Liên kết) (WBS 03.03)\nPOST .../files | POST .../links | PUT .../order | DELETE .../{id}"] --> S3
    S3["Chặng 3: API Quản Lý Hồ Sơ CV PDF Lên Cloudinary (WBS 03.05)\nPOST /api/job-seekers/me/cv | GET .../cv | DELETE .../cv"] --> S4
    S4["Chặng 4: API Quản Lý Kỹ Năng & Mức Độ Thành Thạo (WBS 03.04)\nGET /api/skills & PUT /api/job-seekers/me/skills"] --> S5
    S5["Chặng 5: Cập Nhật Thông Tin Cơ Bản, Vị Trí Bản Đồ & Chế Độ Công Khai (WBS 03.06, 03.07)\nPUT .../basic-info | PATCH .../visibility | GET /api/job-seekers/{id}/public-profile"] --> S6
    S6["Chặng 6: Đăng Ký Dependency Injection & Bộ Unit Test Tự Động (xUnit)\nKiểm thử toàn diện 100% các quy tắc nghiệp vụ Profile"]
```

---

## 🛠️ CHẶNG 0: Chuẩn Bị Dữ Liệu Mẫu Theo Đúng Schema Chuẩn (5 Phút)

Hệ thống đã có sẵn cấu trúc bảng cho ứng viên:
1. `jobseeker`: Chứa thông tin hồ sơ chuyên nghiệp, địa chỉ, tọa độ `POINT SRID 4326`, lời giới thiệu, cờ công khai `profile_visibility` (`PUBLIC` / `HIDDEN`).
2. `jobseeker_cv`: Lưu duy nhất 1 bản CV hiện hành per ứng viên (`file_url`, `original_file_name`, `uploaded_at`).
3. `jobseeker_portfolio_media`: Lưu ảnh chứng chỉ, video dự án, link portfolio thực tế (`IMAGE`, `VIDEO`, `LINK`).
4. `skills` & `jobseeker_skills`: Bảng danh mục kỹ năng và liên kết kỹ năng của ứng viên (`BEGINNER`, `INTERMEDIATE`, `ADVANCED`).

### Chạy đoạn mã SQL sau vào MySQL:

```sql
USE campusjob;

-- 1. Nạp danh mục kỹ năng mẫu phổ biến cho sinh viên
INSERT INTO skills (id, name, description) VALUES
(1, 'Giao tiếp khách hàng', 'Khả năng ứng xử, lắng nghe và tư vấn thân thiện cho khách'),
(2, 'Pha chế cơ bản', 'Thao tác sử dụng máy pha cà phê, máy xay sinh tố, chuẩn bị đồ uống'),
(3, 'Thu ngân & POS', 'Sử dụng phần mềm bán hàng, thanh toán tiền mặt và chuyển khoản'),
(4, 'Sắp xếp hàng hóa', 'Kiểm kê, trưng bày và bảo quản sản phẩm tại quầy kệ siêu thị'),
(5, 'Tiếng Anh giao tiếp', 'Giao tiếp cơ bản với khách nước ngoài trong môi trường dịch vụ'),
(6, 'Thiết kế Canva / Photoshop', 'Thiết kế banner, poster, hình ảnh truyền thông mạng xã hội cơ bản'),
(7, 'Tin học văn phòng', 'Thành thạo Word, Excel, Google Docs, nhập liệu nhanh và chính xác'),
(8, 'Gia sư Toán / Lý / Hóa', 'Kỹ năng sư phạm, truyền đạt kiến thức cho học sinh phổ thông')
ON DUPLICATE KEY UPDATE name = VALUES(name), description = VALUES(description);

-- 2. Đảm bảo có tài khoản sinh viên mẫu (seeker_demo_01)
INSERT IGNORE INTO users (
    id, username, email, password_hash, full_name, phone_number, gender, date_of_birth,
    account_status, role_id, created_at
) VALUES (
    'seeker_demo_01', 'seeker_demo', 'student.demo@campusjob.vn', 
    '$2a$11$samplehashonlynotforproduction...', 'Nguyễn Văn Sinh Viên', '0987654321', 'MALE', '2003-08-15',
    'ACTIVE', 3, NOW()
);

INSERT IGNORE INTO jobseeker (
    id, address, location, self_introduction, profile_visibility, published_at
) VALUES (
    'seeker_demo_01', 
    '227 Nguyễn Văn Cừ, Phường 4, Quận 5, TP. Hồ Chí Minh', 
    ST_GeomFromText('POINT(106.6825 10.7628)', 4326),
    'Sinh viên năm 3 Đại học Khoa học Tự nhiên. Nhanh nhẹn, chăm chỉ, có kinh nghiệm 6 tháng làm barista và thu ngân tại quán cà phê.',
    'PUBLIC', NOW()
);

-- 3. Gán kỹ năng mẫu cho sinh viên
INSERT IGNORE INTO jobseeker_skills (jobseeker_id, skill_id, proficiency_level) VALUES
('seeker_demo_01', 1, 'ADVANCED'),
('seeker_demo_01', 2, 'INTERMEDIATE'),
('seeker_demo_01', 5, 'INTERMEDIATE');

-- 4. Thêm sản phẩm portfolio mẫu (link GitHub/Behance)
INSERT IGNORE INTO jobseeker_portfolio_media (id, jobseeker_id, media_type, media_url, caption, display_order) VALUES
(1, 'seeker_demo_01', 'LINK', 'https://github.com/student-demo', 'Dự án mã nguồn mở & bài tập lớn trường ĐH', 0),
(2, 'seeker_demo_01', 'IMAGE', 'https://res.cloudinary.com/demo/image/upload/sample_cert.jpg', 'Chứng chỉ tiếng Anh TOEIC 750+', 1);
```

---

## 💼 CHẶNG 1: API Xem Không Gian Hồ Sơ & Cập Nhật Giới Thiệu Bản Thân (WBS 03.01, 03.02)

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.3.1, III.3.2)
- **03.01 View Personal Profile Workspace (`GET /api/job-seekers/me/profile`):**
  - Trả về toàn bộ bức tranh tổng thể hồ sơ: Thông tin cơ bản (`users`), Lời giới thiệu (`self_introduction`), Tọa độ WGS84, Trạng thái hiển thị (`profile_visibility`), Danh sách Kỹ năng, Media Portfolio, và Thông tin CV hiện tại.
- **03.02 Manage Self-Introduction (`PUT /api/job-seekers/me/profile/self-introduction`):**
  - Cập nhật đoạn văn ngắn giới thiệu về bản thân (Tối đa 1000 ký tự).
  - Không được chứa ký tự rác hoặc vượt quá độ dài quy định.

```mermaid
sequenceDiagram
    participant Seeker as Sinh viên (Job Seeker)
    participant Controller as JobSeekersController
    participant Handler as UpdateSelfIntroductionHandler
    participant DB as MySQL (jobseeker)

    Seeker->>Controller: PUT /api/job-seekers/me/profile/self-introduction (Bearer Token)
    Controller->>Handler: HandleAsync(command)
    Handler->>Handler: Validate độ dài <= 1000 ký tự
    Handler->>DB: Lấy JobSeeker theo UserId từ ICurrentUser
    Handler->>DB: Gán self_introduction & SaveChangesAsync()
    Handler-->>Controller: Success(SelfIntroductionDto)
    Controller-->>Seeker: 200 OK
```

### 💻 2. Các bước triển khai

#### Bước 1.1: Định nghĩa DTOs cho Profile Workspace
File: `src/CampusJob.Application/Features/JobSeekers/DTOs/ProfileWorkspaceDto.cs`:

```csharp
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.DTOs;

public sealed record ProfileWorkspaceDto(
    string JobSeekerId,
    string? DisplayName,
    string? AvatarUrl,
    string? Address,
    ProfileLocationDto Location,
    string? SelfIntroduction,
    ProfileVisibility ProfileVisibility,
    DateTime? PublishedAtUtc,
    IReadOnlyList<ProfileSkillDto> Skills,
    IReadOnlyList<PortfolioMediaDto> PortfolioMedia,
    CurrentCvDto? CurrentCv);

public sealed record ProfileLocationDto(
    double Latitude,
    double Longitude);

public sealed record ProfileSkillDto(
    long SkillId,
    string Name,
    ProficiencyLevel? ProficiencyLevel);

public sealed record PortfolioMediaDto(
    long Id,
    PortfolioMediaType MediaType,
    string MediaUrl,
    string? Caption,
    int DisplayOrder);

public sealed record CurrentCvDto(
    long Id,
    string? OriginalFileName,
    string FileUrl,
    DateTime UploadedAtUtc);

public sealed record SelfIntroductionDto(string? SelfIntroduction);
```

#### Bước 1.2: Viết Query & Handler xem hồ sơ
File: `src/CampusJob.Application/Features/JobSeekers/Queries/GetMyProfileWorkspace/GetMyProfileWorkspaceHandler.cs`:

```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;

public record GetMyProfileWorkspaceQuery;

public class GetMyProfileWorkspaceHandler
{
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly ICurrentUser _currentUser;

    public GetMyProfileWorkspaceHandler(
        IJobSeekerRepository jobSeekerRepository,
        ICurrentUser currentUser)
    {
        _jobSeekerRepository = jobSeekerRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<ProfileWorkspaceDto>> HandleAsync(
        GetMyProfileWorkspaceQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var jobSeeker = await _jobSeekerRepository.GetProfileWorkspaceAsync(userId, cancellationToken);
        if (jobSeeker is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var location = new ProfileLocationDto(
            Latitude: jobSeeker.Location.Y,
            Longitude: jobSeeker.Location.X);

        var skills = jobSeeker.JobSeekerSkills
            .Select(s => new ProfileSkillDto(s.SkillId, s.Skill.Name, s.ProficiencyLevel))
            .ToList();

        var portfolioMedia = jobSeeker.JobSeekerPortfolioMedia
            .OrderBy(m => m.DisplayOrder)
            .Select(m => new PortfolioMediaDto(m.Id, m.MediaType, m.MediaUrl, m.Caption, m.DisplayOrder))
            .ToList();

        CurrentCvDto? cvDto = jobSeeker.JobSeekerCv is not null
            ? new CurrentCvDto(jobSeeker.JobSeekerCv.Id, jobSeeker.JobSeekerCv.OriginalFileName, jobSeeker.JobSeekerCv.FileUrl, jobSeeker.JobSeekerCv.UploadedAtUtc)
            : null;

        var dto = new ProfileWorkspaceDto(
            jobSeeker.Id,
            jobSeeker.User?.FullName,
            jobSeeker.User?.AvatarUrl,
            jobSeeker.Address,
            location,
            jobSeeker.SelfIntroduction,
            jobSeeker.ProfileVisibility,
            jobSeeker.PublishedAtUtc,
            skills,
            portfolioMedia,
            cvDto);

        return Result<ProfileWorkspaceDto>.Success(dto);
    }
}
```

#### Bước 1.3: Viết Command & Handler cập nhật Lời giới thiệu
File: `src/CampusJob.Application/Features/JobSeekers/Commands/UpdateSelfIntroduction/UpdateSelfIntroductionHandler.cs`:

```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;

public record UpdateSelfIntroductionCommand(string? SelfIntroduction);

public class UpdateSelfIntroductionHandler
{
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateSelfIntroductionHandler(
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<SelfIntroductionDto>> HandleAsync(
        UpdateSelfIntroductionCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        if (command.SelfIntroduction?.Length > 1000)
            throw new ValidationException(nameof(command.SelfIntroduction), "Self-introduction must not exceed 1000 characters.");

        var jobSeeker = await _jobSeekerRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        jobSeeker.SelfIntroduction = command.SelfIntroduction?.Trim();
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<SelfIntroductionDto>.Success(new SelfIntroductionDto(jobSeeker.SelfIntroduction));
    }
}
```

---

## 📸 CHẶNG 2: API Quản Lý Portfolio Media Đa Phương Tiện (WBS 03.03)

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.3.2)
- Hỗ trợ 3 định dạng:
  - `IMAGE` (PNG, JPG, WEBP tối đa 5MB) - Lưu lên Cloudinary.
  - `VIDEO` (MP4 tối đa 50MB) - Lưu lên Cloudinary.
  - `LINK` (URL hợp lệ, ví dụ link GitHub, Behance, LinkedIn, Google Drive).
- Giới hạn tối đa **10 sản phẩm portfolio** per ứng viên.
- Hỗ trợ thay đổi thứ tự hiển thị (`reorder`) để đưa sản phẩm xuất sắc nhất lên đầu.

### 💻 2. Các bước triển khai

#### Bước 2.1: Handler tải file ảnh/video lên Cloudinary
File: `src/CampusJob.Application/Features/JobSeekers/Commands/PortfolioMedia/UploadPortfolioMedia/UploadPortfolioMediaHandler.cs`:

```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;

public record UploadPortfolioMediaCommand(
    Stream FileStream,
    string FileName,
    string ContentType,
    long FileLength,
    PortfolioMediaType MediaType,
    string? Caption);

public class UploadPortfolioMediaHandler
{
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IJobSeekerPortfolioMediaRepository _mediaRepository;
    private readonly IFileStorage _fileStorage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UploadPortfolioMediaHandler(
        IJobSeekerRepository jobSeekerRepository,
        IJobSeekerPortfolioMediaRepository mediaRepository,
        IFileStorage fileStorage,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _jobSeekerRepository = jobSeekerRepository;
        _mediaRepository = mediaRepository;
        _fileStorage = fileStorage;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<PortfolioMediaDto>> HandleAsync(
        UploadPortfolioMediaCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var count = await _mediaRepository.CountByJobSeekerIdAsync(userId, cancellationToken);
        if (count >= 10)
            throw new ValidationException("PortfolioMedia", "You can upload a maximum of 10 portfolio items.");

        // Upload lên Cloudinary
        var uploadResult = await _fileStorage.UploadFileAsync(
            command.FileStream,
            command.FileName,
            command.ContentType,
            folder: $"jobseekers/{userId}/portfolio",
            cancellationToken);

        var media = new JobSeekerPortfolioMedia
        {
            JobSeekerId = userId,
            MediaType = command.MediaType,
            MediaUrl = uploadResult.SecureUrl,
            Caption = command.Caption?.Trim(),
            DisplayOrder = count
        };

        await _mediaRepository.AddAsync(media, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<PortfolioMediaDto>.Success(new PortfolioMediaDto(
            media.Id,
            media.MediaType,
            media.MediaUrl,
            media.Caption,
            media.DisplayOrder));
    }
}
```

#### Bước 2.2: Handler thêm liên kết ngoài (GitHub / Behance)
File: `src/CampusJob.Application/Features/JobSeekers/Commands/PortfolioMedia/AddPortfolioLink/AddPortfolioLinkHandler.cs`:

```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;

public record AddPortfolioLinkCommand(string Url, string? Caption);

public class AddPortfolioLinkHandler
{
    private readonly IJobSeekerPortfolioMediaRepository _mediaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public AddPortfolioLinkHandler(
        IJobSeekerPortfolioMediaRepository mediaRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _mediaRepository = mediaRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<PortfolioMediaDto>> HandleAsync(
        AddPortfolioLinkCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        if (!Uri.TryCreate(command.Url, UriKind.Absolute, out var uri) || 
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ValidationException(nameof(command.Url), "Portfolio link must be a valid HTTP or HTTPS URL.");
        }

        var count = await _mediaRepository.CountByJobSeekerIdAsync(userId, cancellationToken);
        if (count >= 10)
            throw new ValidationException("PortfolioMedia", "You can upload a maximum of 10 portfolio items.");

        var media = new JobSeekerPortfolioMedia
        {
            JobSeekerId = userId,
            MediaType = PortfolioMediaType.Link,
            MediaUrl = command.Url.Trim(),
            Caption = command.Caption?.Trim(),
            DisplayOrder = count
        };

        await _mediaRepository.AddAsync(media, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<PortfolioMediaDto>.Success(new PortfolioMediaDto(
            media.Id,
            media.MediaType,
            media.MediaUrl,
            media.Caption,
            media.DisplayOrder));
    }
}
```

---

## 📄 CHẶNG 3: API Quản Lý Hồ Sơ CV PDF (WBS 03.05)

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.3.3)
- Mỗi ứng viên có **duy nhất 1 file CV lưu hành hiện tại** trong bảng `jobseeker_cv`.
- Khi tải lên CV mới:
  - Validate định dạng bắt buộc phải là **PDF** (`application/pdf`).
  - Dung lượng file tối đa **5 MB**.
  - Tải file lên Cloudinary, lưu `file_url` và `original_file_name`.
  - Nếu đã có CV cũ: **Ghi đè (Replace)** bản ghi hiện tại trong `jobseeker_cv`.
- **Nguyên tắc bảo vệ dữ liệu:** Các đơn ứng tuyển cũ trong bảng `applications` đã được lưu `cv_snapshot_url` độc lập tại thời điểm nộp đơn, nên việc thay đổi/xóa CV trong profile **không làm mất CV lịch sử** của các ca đã apply.

### 💻 2. Các bước triển khai

#### Bước 3.1: Handler Upload / Thay thế file CV
Tạo file: `src/CampusJob.Application/Features/JobSeekers/Commands/Cv/UploadCv/UploadCvHandler.cs`:

```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.JobSeekers.Commands.Cv.UploadCv;

public record UploadCvCommand(
    Stream FileStream,
    string FileName,
    string ContentType,
    long FileLength);

public class UploadCvHandler
{
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IFileStorage _fileStorage;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UploadCvHandler(
        IJobSeekerRepository jobSeekerRepository,
        IFileStorage fileStorage,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _jobSeekerRepository = jobSeekerRepository;
        _fileStorage = fileStorage;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<CurrentCvDto>> HandleAsync(
        UploadCvCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // 1. Validate file PDF và dung lượng tối đa 5MB
        if (!string.Equals(command.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase) &&
            !command.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException("File", "Only PDF files (.pdf) are accepted for CV upload.");
        }

        if (command.FileLength > 5 * 1024 * 1024)
        {
            throw new ValidationException("File", "CV file size must not exceed 5 MB.");
        }

        // 2. Upload file lên Cloudinary folder /cvs
        var uploadResult = await _fileStorage.UploadFileAsync(
            command.FileStream,
            command.FileName,
            command.ContentType,
            folder: $"jobseekers/{userId}/cv",
            cancellationToken);

        // 3. Upsert vào bảng jobseeker_cv
        var jobSeeker = await _jobSeekerRepository.GetProfileWorkspaceAsync(userId, cancellationToken);
        if (jobSeeker is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        if (jobSeeker.JobSeekerCv is null)
        {
            jobSeeker.JobSeekerCv = new JobSeekerCv
            {
                JobSeekerId = userId,
                FileUrl = uploadResult.SecureUrl,
                OriginalFileName = command.FileName,
                UploadedAtUtc = DateTime.UtcNow
            };
        }
        else
        {
            jobSeeker.JobSeekerCv.FileUrl = uploadResult.SecureUrl;
            jobSeeker.JobSeekerCv.OriginalFileName = command.FileName;
            jobSeeker.JobSeekerCv.UploadedAtUtc = DateTime.UtcNow;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<CurrentCvDto>.Success(new CurrentCvDto(
            jobSeeker.JobSeekerCv.Id,
            jobSeeker.JobSeekerCv.OriginalFileName,
            jobSeeker.JobSeekerCv.FileUrl,
            jobSeeker.JobSeekerCv.UploadedAtUtc));
    }
}
```

#### Bước 3.2: Handler Xóa file CV
Tạo file: `src/CampusJob.Application/Features/JobSeekers/Commands/Cv/DeleteCv/DeleteCvHandler.cs`:

```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;

namespace CampusJob.Application.Features.JobSeekers.Commands.Cv.DeleteCv;

public record DeleteCvCommand;

public class DeleteCvHandler
{
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public DeleteCvHandler(
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> HandleAsync(
        DeleteCvCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var jobSeeker = await _jobSeekerRepository.GetProfileWorkspaceAsync(userId, cancellationToken);
        if (jobSeeker?.JobSeekerCv is null)
            throw new NotFoundException("CV not found on this profile.");

        jobSeeker.JobSeekerCv = null;
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success("CV deleted successfully.");
    }
}
```

---

## 🎯 CHẶNG 4: API Quản Lý Kỹ Năng & Mức Độ Thành Thạo (WBS 03.04)

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.3.5)
- **`GET /api/skills`**: Lấy toàn bộ danh mục kỹ năng khả dụng trong hệ thống.
- **`PUT /api/job-seekers/me/skills`**: Cập nhật trọn bộ kỹ năng của ứng viên:
  - Chọn các kỹ năng từ danh mục (`skillId`).
  - Gán mức độ thành thạo: `BEGINNER`, `INTERMEDIATE`, `ADVANCED`.
  - Validate: Không được trùng lặp kỹ năng; toàn bộ `skillId` phải tồn tại trong bảng `skills`.

### 💻 2. Các bước triển khai

#### Bước 4.1: Tạo DTOs cho Kỹ năng
Tạo file: `src/CampusJob.Application/Features/Skills/DTOs/SkillDto.cs`:

```csharp
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Skills.DTOs;

public record SkillDto(long Id, string Name, string? Description);

public record UpdateSkillItemInput(long SkillId, ProficiencyLevel ProficiencyLevel);

public record UpdateJobSeekerSkillsCommand(IReadOnlyList<UpdateSkillItemInput> Skills);
```

#### Bước 4.2: Handler Cập nhật kỹ năng ứng viên
Tạo file: `src/CampusJob.Application/Features/JobSeekers/Commands/Skills/UpdateJobSeekerSkillsHandler.cs`:

```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.Skills.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Features.JobSeekers.Commands.Skills;

public class UpdateJobSeekerSkillsHandler
{
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateJobSeekerSkillsHandler(
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<ProfileSkillDto>>> HandleAsync(
        UpdateJobSeekerSkillsCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // Kiểm tra trùng lặp SkillId
        var duplicateIds = command.Skills
            .GroupBy(s => s.SkillId)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicateIds.Any())
            throw new ValidationException("Skills", $"Duplicate skill IDs detected: {string.Join(", ", duplicateIds)}");

        var jobSeeker = await _jobSeekerRepository.GetProfileWorkspaceAsync(userId, cancellationToken);
        if (jobSeeker is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // Xóa kỹ năng cũ và thay thế bằng danh sách mới
        jobSeeker.JobSeekerSkills.Clear();
        foreach (var item in command.Skills)
        {
            jobSeeker.JobSeekerSkills.Add(new JobSeekerSkill
            {
                JobSeekerId = userId,
                SkillId = item.SkillId,
                ProficiencyLevel = item.ProficiencyLevel
            });
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Load lại kết quả trả về
        var updated = await _jobSeekerRepository.GetProfileWorkspaceAsync(userId, cancellationToken);
        var dtos = updated!.JobSeekerSkills
            .Select(s => new ProfileSkillDto(s.SkillId, s.Skill.Name, s.ProficiencyLevel))
            .ToList();

        return Result<IReadOnlyList<ProfileSkillDto>>.Success(dtos);
    }
}
```

---

## 📍 CHẶNG 5: Cập Nhật Thông Tin Cơ Bản, Vị Trí Địa Lý & Chế Độ Công Khai (WBS 03.06, 03.07)

### 🧠 1. Hiểu kịch bản nghiệp vụ (SRS III.2.2, III.3.4)
- **Cập nhật thông tin cơ bản & vị trí (`PUT /api/job-seekers/me/profile/basic-info`):**
  - Cập nhật Họ và tên, Ngày sinh, Giới tính, Số điện thoại (bảng `users`).
  - Cập nhật Địa chỉ và Tọa độ Google Maps WGS84 (`location POINT SRID 4326`).
- **Chế độ công khai / Ẩn hồ sơ (`PATCH /api/job-seekers/me/profile/visibility`):**
  - Bật `PUBLIC`: Hồ sơ có thể được tìm thấy và được gợi ý cho các nhà tuyển dụng; cập nhật `published_at = DateTime.UtcNow`.
  - Bật `HIDDEN`: Ẩn hồ sơ khỏi danh sách tìm kiếm công khai.
- **Xem trước hồ sơ (`GET /api/job-seekers/{id}/public-profile`):**
  - Dành cho Nhà tuyển dụng xem chi tiết ứng viên khi xét duyệt đơn ứng tuyển ca làm việc (WBS 06.05 & UC-45).

### 💻 2. Các bước triển khai

#### Bước 5.1: DTO & Handler cập nhật Thông tin cơ bản & Tọa độ
Tạo file: `src/CampusJob.Application/Features/JobSeekers/Commands/UpdateBasicInfo/UpdateJobSeekerBasicInfoHandler.cs`:

```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;
using NetTopologySuite.Geometries;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateBasicInfo;

public record UpdateJobSeekerBasicInfoCommand(
    string FullName,
    DateOnly? DateOfBirth,
    Gender? Gender,
    string? PhoneNumber,
    string Address,
    double Latitude,
    double Longitude);

public class UpdateJobSeekerBasicInfoHandler
{
    private static readonly GeometryFactory GeoFactory = new(new PrecisionModel(), 4326);
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateJobSeekerBasicInfoHandler(
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> HandleAsync(
        UpdateJobSeekerBasicInfoCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        if (string.IsNullOrWhiteSpace(command.FullName))
            throw new ValidationException(nameof(command.FullName), "Full name is required.");

        if (command.Latitude < -90 || command.Latitude > 90 || command.Longitude < -180 || command.Longitude > 180)
            throw new ValidationException("Location", "Latitude must be between -90 and 90, and Longitude between -180 and 180.");

        var jobSeeker = await _jobSeekerRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        // Cập nhật bảng Users
        if (jobSeeker.User is not null)
        {
            jobSeeker.User.FullName = command.FullName.Trim();
            jobSeeker.User.DateOfBirth = command.DateOfBirth;
            jobSeeker.User.Gender = command.Gender;
            jobSeeker.User.PhoneNumber = command.PhoneNumber?.Trim();
        }

        // Cập nhật bảng JobSeeker
        jobSeeker.Address = command.Address.Trim();
        // Chú ý: POINT(longitude, latitude) trong SRID 4326 (X = Lng, Y = Lat)
        jobSeeker.Location = GeoFactory.CreatePoint(new Coordinate(command.Longitude, command.Latitude));

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<string>.Success("Basic information and location updated successfully.");
    }
}
```

#### Bước 5.2: Handler Đổi trạng thái Public / Hidden
Tạo file: `src/CampusJob.Application/Features/JobSeekers/Commands/UpdateVisibility/UpdateProfileVisibilityHandler.cs`:

```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.JobSeekers.Commands.UpdateVisibility;

public record UpdateProfileVisibilityCommand(ProfileVisibility Visibility);

public class UpdateProfileVisibilityHandler
{
    private readonly IJobSeekerRepository _jobSeekerRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateProfileVisibilityHandler(
        IJobSeekerRepository jobSeekerRepository,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _jobSeekerRepository = jobSeekerRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<ProfileVisibility>> HandleAsync(
        UpdateProfileVisibilityCommand command,
        CancellationToken cancellationToken = default)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new AppException(ErrorCode.JobSeekerNotFound);

        var jobSeeker = await _jobSeekerRepository.GetForUpdateAsync(userId, cancellationToken);
        if (jobSeeker is null)
            throw new AppException(ErrorCode.JobSeekerNotFound);

        jobSeeker.ProfileVisibility = command.Visibility;
        if (command.Visibility == ProfileVisibility.Public && jobSeeker.PublishedAtUtc is null)
        {
            jobSeeker.PublishedAtUtc = DateTime.UtcNow;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<ProfileVisibility>.Success(jobSeeker.ProfileVisibility);
    }
}
```

---

## 🌐 CHẶNG 6: Tích Hợp Controller, Đăng Ký DI & Viết Unit Tests (xUnit)

### 1. Hoàn thiện `JobSeekersController.cs`
Mở `src/CampusJob.API/Controllers/JobSeekersController.cs`, gom tất cả endpoint theo chuẩn RESTful:

```csharp
using CampusJob.Application.Features.JobSeekers.Commands.Cv.DeleteCv;
using CampusJob.Application.Features.JobSeekers.Commands.Cv.UploadCv;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.AddPortfolioLink;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.DeletePortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.ReorderPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.PortfolioMedia.UploadPortfolioMedia;
using CampusJob.Application.Features.JobSeekers.Commands.Skills;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateBasicInfo;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateVisibility;
using CampusJob.Application.Features.JobSeekers.DTOs;
using CampusJob.Application.Features.JobSeekers.Queries.GetMyProfileWorkspace;
using CampusJob.Application.Features.Skills.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/job-seekers")]
public class JobSeekersController : ControllerBase
{
    // 1. Xem toàn bộ Workspace hồ sơ
    [HttpGet("me/profile")]
    [Authorize(Policy = "JobSeekerOnly")]
    public async Task<ActionResult<ProfileWorkspaceDto>> GetMyProfile(
        [FromServices] GetMyProfileWorkspaceHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetMyProfileWorkspaceQuery(), ct);
        return Ok(result.Value);
    }

    // 2. Cập nhật thông tin cơ bản & tọa độ
    [HttpPut("me/profile/basic-info")]
    [Authorize(Policy = "JobSeekerOnly")]
    public async Task<IActionResult> UpdateBasicInfo(
        [FromBody] UpdateJobSeekerBasicInfoCommand command,
        [FromServices] UpdateJobSeekerBasicInfoHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(command, ct);
        return Ok(new { Message = result.Value });
    }

    // 3. Cập nhật lời giới thiệu bản thân
    [HttpPut("me/profile/self-introduction")]
    [Authorize(Policy = "JobSeekerOnly")]
    public async Task<ActionResult<SelfIntroductionDto>> UpdateSelfIntroduction(
        [FromBody] UpdateSelfIntroductionCommand command,
        [FromServices] UpdateSelfIntroductionHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(command, ct);
        return Ok(result.Value);
    }

    // 4. Upload file PDF CV
    [HttpPost("me/cv")]
    [Authorize(Policy = "JobSeekerOnly")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<CurrentCvDto>> UploadCv(
        IFormFile file,
        [FromServices] UploadCvHandler handler,
        CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var command = new UploadCvCommand(stream, file.FileName, file.ContentType, file.Length);
        var result = await handler.HandleAsync(command, ct);
        return Ok(result.Value);
    }

    // 5. Xóa CV hiện tại
    [HttpDelete("me/cv")]
    [Authorize(Policy = "JobSeekerOnly")]
    public async Task<IActionResult> DeleteCv(
        [FromServices] DeleteCvHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new DeleteCvCommand(), ct);
        return Ok(new { Message = result.Value });
    }

    // 6. Cập nhật trọn bộ kỹ năng
    [HttpPut("me/skills")]
    [Authorize(Policy = "JobSeekerOnly")]
    public async Task<ActionResult<IReadOnlyList<ProfileSkillDto>>> UpdateSkills(
        [FromBody] UpdateJobSeekerSkillsCommand command,
        [FromServices] UpdateJobSeekerSkillsHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(command, ct);
        return Ok(result.Value);
    }

    // 7. Bật / Tắt trạng thái công khai hồ sơ
    [HttpPatch("me/profile/visibility")]
    [Authorize(Policy = "JobSeekerOnly")]
    public async Task<IActionResult> UpdateVisibility(
        [FromBody] UpdateProfileVisibilityCommand command,
        [FromServices] UpdateProfileVisibilityHandler handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(command, ct);
        return Ok(new { Visibility = result.Value.ToString() });
    }
}
```

---

### 2. Viết Bộ Unit Tests xUnit Kiểm Thử Tự Động
Tạo file test: `tests/CampusJob.Application.Tests/JobSeekerProfileTests.cs`:

```csharp
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.ExternalServices;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.JobSeekers.Commands.Cv.UploadCv;
using CampusJob.Application.Features.JobSeekers.Commands.Skills;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateBasicInfo;
using CampusJob.Application.Features.JobSeekers.Commands.UpdateSelfIntroduction;
using CampusJob.Application.Features.Skills.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class JobSeekerProfileTests
{
    [Fact]
    public async Task UpdateSelfIntroduction_ShouldThrowValidationException_WhenLengthExceeds1000Chars()
    {
        var handler = new UpdateSelfIntroductionHandler(new FakeJobSeekerRepo(), new FakeUow(), new FakeCurrentUser("seeker-1"));
        var longIntro = new string('A', 1001);

        await Assert.ThrowsAsync<ValidationException>(() => 
            handler.HandleAsync(new UpdateSelfIntroductionCommand(longIntro)));
    }

    [Fact]
    public async Task UploadCv_ShouldThrowValidationException_WhenFileIsNotPdf()
    {
        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var handler = new UploadCvHandler(new FakeJobSeekerRepo(), new FakeFileStorage(), new FakeUow(), new FakeCurrentUser("seeker-1"));

        var command = new UploadCvCommand(stream, "my_word_file.docx", "application/vnd.openxmlformats", 1024);

        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
    }

    [Fact]
    public async Task UpdateSkills_ShouldThrowValidationException_WhenSkillsContainDuplicates()
    {
        var handler = new UpdateJobSeekerSkillsHandler(new FakeJobSeekerRepo(), new FakeUow(), new FakeCurrentUser("seeker-1"));
        var command = new UpdateJobSeekerSkillsCommand(new List<UpdateSkillItemInput>
        {
            new(1, ProficiencyLevel.Beginner),
            new(1, ProficiencyLevel.Advanced) // Duplicate skill ID 1
        });

        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
    }

    [Theory]
    [InlineData(95.0, 106.0)]  // Lat > 90
    [InlineData(10.0, 195.0)]  // Lng > 180
    public async Task UpdateBasicInfo_ShouldThrowValidationException_WhenCoordinatesAreOutOfRange(double lat, double lng)
    {
        var handler = new UpdateJobSeekerBasicInfoHandler(new FakeJobSeekerRepo(), new FakeUow(), new FakeCurrentUser("seeker-1"));
        var command = new UpdateJobSeekerBasicInfoCommand("Nguyen Van A", null, null, null, "Q1", lat, lng);

        await Assert.ThrowsAsync<ValidationException>(() => handler.HandleAsync(command));
    }

    // Test Doubles (Fake repositories omitted for brevity)
}
```

---

## 🎯 Bảng Tổng Hợp Kiểm Thử Swagger Các API Chặng 3

| STT | Phương thức | Đường dẫn API (Endpoint) | Quyền hạn (Policy) | Mục đích nghiệp vụ | Kết quả mong đợi |
| :---: | :---: | :--- | :---: | :--- | :---: |
| 1 | `GET` | `/api/job-seekers/me/profile` | `JobSeekerOnly` | Xem trọn bộ Workspace hồ sơ | `200 OK` (ProfileWorkspaceDto) |
| 2 | `PUT` | `/api/job-seekers/me/profile/basic-info` | `JobSeekerOnly` | Đổi tên, ngày sinh, địa chỉ, tọa độ | `200 OK` |
| 3 | `PUT` | `/api/job-seekers/me/profile/self-introduction` | `JobSeekerOnly` | Đổi giới thiệu bản thân (max 1000 ký tự) | `200 OK` |
| 4 | `POST` | `/api/job-seekers/me/cv` | `JobSeekerOnly` | Upload file PDF CV lên Cloudinary | `200 OK` (CurrentCvDto) |
| 5 | `DELETE` | `/api/job-seekers/me/cv` | `JobSeekerOnly` | Xóa CV hiện tại | `200 OK` |
| 6 | `PUT` | `/api/job-seekers/me/skills` | `JobSeekerOnly` | Cập nhật danh sách kỹ năng & trình độ | `200 OK` |
| 7 | `PATCH` | `/api/job-seekers/me/profile/visibility` | `JobSeekerOnly` | Bật/Tắt chế độ công khai `PUBLIC`/`HIDDEN` | `200 OK` |
| 8 | `POST` | `/api/job-seekers/me/profile/portfolio-media/files` | `JobSeekerOnly` | Tải ảnh/video chứng chỉ lên Cloudinary | `201 Created` |
| 9 | `POST` | `/api/job-seekers/me/profile/portfolio-media/links` | `JobSeekerOnly` | Thêm link GitHub / Behance | `201 Created` |
| 10 | `PUT` | `/api/job-seekers/me/profile/portfolio-media/order` | `JobSeekerOnly` | Sắp xếp lại thứ tự hiển thị media | `200 OK` |
| 11 | `DELETE` | `/api/job-seekers/me/profile/portfolio-media/{id}` | `JobSeekerOnly` | Xóa sản phẩm media khỏi hồ sơ | `204 No Content` |
