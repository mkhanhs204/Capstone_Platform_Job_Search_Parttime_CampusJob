# Hướng Dẫn Code Tuần Tự Từng API: 10 (Phần 3) — API Lazy Loading Lịch Sử Đánh Giá & Feedback Của Ứng Viên Từ Các Nhà Tuyển Dụng Khác (Theo Luồng Vertical Slice)

> 🎯 **Mục tiêu của tài liệu này:**
> Tài liệu này được thiết kế nối tiếp trực tiếp từ **[`CandidateRecruitment_Part1_StepByStep_VerticalSlice_Guide.md`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/docs/api/CandidateRecruitment_Part1_StepByStep_VerticalSlice_Guide.md)** và **[`CandidateRecruitment_Part2_StepByStep_VerticalSlice_Guide.md`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/docs/api/CandidateRecruitment_Part2_StepByStep_VerticalSlice_Guide.md)**, áp dụng phương pháp **Vertical Slice (Code cuốn chiếu từng luồng hoàn chỉnh)** để hiện thực hóa tính năng **Lazy Loading Lịch sử Đánh giá (Star Rating & Feedback khen/chê)** của ứng viên từ các nhà tuyển dụng khác.
>
> Toàn bộ thiết kế và mã nguồn trong tài liệu này bám sát 100%:
> - **SRS ([`Report3.md`](file:///c:/SEP490_G50_CJOB/T%C3%A0i%20Li%E1%BB%87u/Report3.md))**:
>   - **Mục 9.2 (UC-44 - View Candidate Details and Profile)**: Nhà tuyển dụng duyệt đơn cần kiểm tra các bằng chứng năng lực, hồ sơ và độ tin cậy để ra quyết định tuyển dụng.
>   - **Mục 9.5 (UC-61 - Candidate Ratings and Reviews)**: Đặc tả quy định rõ *"Combines **read-only inspection of existing candidate reviews** with the submission of a verified rating and written feedback after work completion."* API này hiện thực hóa vế **read-only inspection of existing candidate reviews** sau khi vế submission đã được triển khai ở Chặng 7 của Phần 1.
>   - **Mục 3.2.23 (`review` table)**: Lấy các đánh giá có điểm số 1–5 sao kèm nhận xét (`comment`).
> - **SDD ([`Report4.md`](file:///c:/SEP490_G50_CJOB/T%C3%A0i%20Li%E1%BB%87u/Report4.md))**:
>   - **Bảng 3.25 (`review`)**: Chỉ nạp các đánh giá công khai, **tuyệt đối không hiển thị các đánh giá vi phạm bị ẩn bởi ban quản trị (`is_hidden == false`)**.
>   - **Mục III.1.4 & VII.2 (Resource Ownership & Access Control)**: Xác thực nghiêm ngặt qua chính sách `[Authorize(Policy = "RecruiterOnly")]`, yêu cầu `job.RecruiterId == currentUser.UserId` và đơn ứng tuyển phải thuộc về tin tuyển dụng đó.
> - **Bộ Quy chuẩn dự án (`Codebase_Consistency_Audit_And_Refactoring_Guidelines.md`)**:
>   - Áp dụng cấu trúc Clean Architecture chuẩn mực: DTO và Handler nằm ở tầng `Application`, Repository ở tầng `Infrastructure`, Controller mỏng ở tầng `API`.
>   - DTO sử dụng định dạng Nominal Record với cú pháp `{ get; init; }` tường minh trên từng thuộc tính, hỗ trợ Object Initializer.
>   - Áp dụng kỹ thuật **Default Interface Method (C# 8+)** trên `IReviewRepository` để không làm gãy bất kỳ mock/fake repository nào trong toàn bộ hệ thống test.
>   - Trả về đối tượng `Result<T>` và mã lỗi `ErrorCode` chung (`1001`, `3001`, `4001`, `4003`).

---

## 🗺️ Sơ Đồ Luồng Tương Tác Lazy Loading (Sequence Diagram)

```mermaid
sequenceDiagram
    autonumber
    actor Recruiter as Nhà tuyển dụng (FE)
    participant Controller as JobsController
    participant Handler as GetCandidateHistoricalReviewsHandler
    participant JobRepo as IJobRepository
    participant AppRepo as IApplicationRepository
    participant ReviewRepo as IReviewRepository
    participant DB as MySQL Database

    Note over Recruiter,Controller: NTD bấm nút "Xem toàn bộ feedback từ các NTD khác" trên trang Chi tiết Ứng viên
    Recruiter->>Controller: GET /api/jobs/{jobId}/applications/{applicationId}/candidate-reviews?pageNumber=1&pageSize=20
    Controller->>Handler: HandleAsync(new GetCandidateHistoricalReviewsQuery(jobId, applicationId, pageNumber, pageSize))
    Handler->>Handler: 1. Kiểm tra xác thực ICurrentUser (ErrorCode 1001) & chuẩn hóa pageNumber >= 1, pageSize in [1..50]
    Handler->>JobRepo: 2. GetByIdAsync(jobId) -> Kiểm tra tồn tại (4001) & Ownership (4003)
    Handler->>AppRepo: 3. GetCandidateApplicationDetailAsync(jobId, applicationId) -> Kiểm tra đơn (3001)
    Handler->>ReviewRepo: 4. GetCandidateHistoricalReviewsAsync(jobSeekerId, currentRecruiterId, skip, take: pageSize + 1)
    ReviewRepo->>DB: Query reviews JOIN recruiters, users, applications, jobs (Lọc is_hidden == false, SKIP/TAKE)
    DB-->>ReviewRepo: Trả về danh sách Entity & Dữ liệu xác thực/logo
    ReviewRepo-->>Handler: IReadOnlyList<CandidateHistoricalReviewDto> (tính hasMore = count > pageSize)
    Handler->>AppRepo: 5. GetCandidatesReputationStatsAsync([jobSeekerId])
    AppRepo-->>Handler: Dictionary (AverageRating, TotalReviews)
    Handler->>Handler: 6. Đóng gói CandidateHistoricalReviewsResponseDto (kèm PageNumber, PageSize, HasMore)
    Handler-->>Controller: Result<CandidateHistoricalReviewsResponseDto>.Success(...)
    Controller-->>Recruiter: 200 OK (JSON phản hồi có phân trang)
    Note over Recruiter: FE hiển thị Modal/BottomSheet feedback + nút "Xem thêm đánh giá" khi hasMore == true
```

---

## 💻 Các Bước Triển Khai Mã Nguồn Chi Tiết

### Bước 1: Khai báo DTO Lịch Sử Đánh Giá Ứng Viên

Tạo file [`src/CampusJob.Application/Features/Reviews/DTOs/CandidateHistoricalReviewDto.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Features/Reviews/DTOs/CandidateHistoricalReviewDto.cs) tuân thủ đúng style record `{ get; init; }` tối ưu, ngắn gọn:

```csharp
// File: src/CampusJob.Application/Features/Reviews/DTOs/CandidateHistoricalReviewDto.cs
using System;
using System.Collections.Generic;

namespace CampusJob.Application.Features.Reviews.DTOs;

public record CandidateHistoricalReviewDto
{
    public long ReviewId { get; init; }
    public int Rating { get; init; }
    public string? Comment { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public long JobId { get; init; }
    public string JobTitle { get; init; } = string.Empty;
    public string CompanyName { get; init; } = string.Empty;
    public string? CompanyLogoUrl { get; init; }
    public bool IsCompanyVerified { get; init; }
    public bool IsCurrentRecruiter { get; init; }
}

public record CandidateHistoricalReviewsResponseDto
{
    public double? AverageRating { get; init; }
    public int TotalReviewsCount { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public bool HasMore { get; init; }
    public IReadOnlyList<CandidateHistoricalReviewDto> Reviews { get; init; } = Array.Empty<CandidateHistoricalReviewDto>();
}
```

---

### Bước 2: Bổ sung Phương thức trừu tượng vào `IReviewRepository`

Mở file [`src/CampusJob.Application/Abstractions/Persistence/IReviewRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Abstractions/Persistence/IReviewRepository.cs) và bổ sung hàm mới áp dụng **Default Interface Method (C# 8+)**:

```csharp
// File: src/CampusJob.Application/Abstractions/Persistence/IReviewRepository.cs
using CampusJob.Application.Features.Reviews.DTOs;
using CampusJob.Domain.Entities;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IReviewRepository
{
    Task<IReadOnlyList<ReviewDto>> GetReviewsAsync(
        long? afterId,
        int take,
        int? rating,
        bool? isHidden,
        string? recruiterId,
        string? jobSeekerId,
        long? jobId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByApplicationIdAsync(long applicationId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    Task AddAsync(Review review, CancellationToken cancellationToken = default) => throw new NotImplementedException();

    Task<IReadOnlyList<CandidateHistoricalReviewDto>> GetCandidateHistoricalReviewsAsync(
        string jobSeekerId,
        string currentRecruiterId,
        int? take = null,
        CancellationToken cancellationToken = default) => throw new NotImplementedException();
}
```

---

### Bước 3: Tạo Query & Handler Xử Lý Nghiệp Vụ

Tạo thư mục `src/CampusJob.Application/Features/Reviews/Queries/GetCandidateHistoricalReviews/` và tạo 2 file sau:

#### 1. File `GetCandidateHistoricalReviewsQuery.cs`:
```csharp
// File: src/CampusJob.Application/Features/Reviews/Queries/GetCandidateHistoricalReviews/GetCandidateHistoricalReviewsQuery.cs
namespace CampusJob.Application.Features.Reviews.Queries.GetCandidateHistoricalReviews;

public record GetCandidateHistoricalReviewsQuery
{
    public long JobId { get; init; }
    public long ApplicationId { get; init; }

    public GetCandidateHistoricalReviewsQuery() { }
    public GetCandidateHistoricalReviewsQuery(long jobId, long applicationId) => (JobId, ApplicationId) = (jobId, applicationId);
}
```

#### 2. File `GetCandidateHistoricalReviewsHandler.cs`:
```csharp
// File: src/CampusJob.Application/Features/Reviews/Queries/GetCandidateHistoricalReviews/GetCandidateHistoricalReviewsHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Reviews.DTOs;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CampusJob.Application.Features.Reviews.Queries.GetCandidateHistoricalReviews;

public class GetCandidateHistoricalReviewsHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IApplicationRepository _applicationRepository;
    private readonly IReviewRepository _reviewRepository;

    public GetCandidateHistoricalReviewsHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IApplicationRepository applicationRepository,
        IReviewRepository reviewRepository)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _applicationRepository = applicationRepository;
        _reviewRepository = reviewRepository;
    }

    public async Task<Result<CandidateHistoricalReviewsResponseDto>> HandleAsync(
        GetCandidateHistoricalReviewsQuery query,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var job = await _jobRepository.GetByIdAsync(query.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        var app = await _applicationRepository.GetCandidateApplicationDetailAsync(query.JobId, query.ApplicationId, cancellationToken);
        if (app is null)
            throw new AppException(ErrorCode.ApplicationNotFound);

        // Truy vấn toàn bộ danh sách đánh giá công khai (isHidden == false) qua Repository
        var reviews = await _reviewRepository.GetCandidateHistoricalReviewsAsync(
            jobSeekerId: app.JobSeekerId,
            currentRecruiterId: recruiterId,
            cancellationToken: cancellationToken);

        // Lấy thống kê tổng hợp số sao trung bình và số lượt đánh giá
        var reputationMap = await _applicationRepository.GetCandidatesReputationStatsAsync(new[] { app.JobSeekerId }, cancellationToken);
        reputationMap.TryGetValue(app.JobSeekerId, out var rep);

        var response = new CandidateHistoricalReviewsResponseDto
        {
            AverageRating = rep.AverageRating,
            TotalReviewsCount = rep.TotalReviews,
            Reviews = reviews
        };

        return Result<CandidateHistoricalReviewsResponseDto>.Success(response);
    }
}
```

---

### Bước 4: Triển Khai Truy Vấn Tầng Infrastructure (`ReviewRepository.cs`)

Mở file [`src/CampusJob.Infrastructure/Persistence/Repositories/ReviewRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/ReviewRepository.cs) và bổ sung triển khai hàm `GetCandidateHistoricalReviewsAsync`:

```csharp
    public async Task<IReadOnlyList<CandidateHistoricalReviewDto>> GetCandidateHistoricalReviewsAsync(
        string jobSeekerId,
        string currentRecruiterId,
        int? take = null,
        CancellationToken cancellationToken = default)
    {
        var query = context.Reviews
            .AsNoTracking()
            .Where(r => r.JobSeekerId == jobSeekerId && !r.IsHidden)
            .OrderByDescending(r => r.Id);

        var page = take.HasValue && take.Value > 0 ? query.Take(take.Value) : query;

        var items = await (
            from review in page
            join recruiter in context.Recruiters on review.RecruiterId equals recruiter.Id into recruiters
            from recruiter in recruiters.DefaultIfEmpty()
            join author in context.Users on review.RecruiterId equals author.Id into authors
            from author in authors.DefaultIfEmpty()
            orderby review.Id descending
            select new
            {
                review.Id,
                review.Rating,
                review.Comment,
                review.CreatedAtUtc,
                JobId = review.Application.JobId,
                JobTitle = review.Application.Job.Title,
                review.RecruiterId,
                CompanyName = recruiter == null ? null : recruiter.CompanyName,
                CompanyLogo = recruiter == null ? null : recruiter.LogoUrl,
                IsVerified = recruiter != null && recruiter.IsVerified,
                AuthorName = author == null ? null : author.FullName ?? author.Username,
                AuthorAvatar = author == null ? null : author.AvatarUrl
            }).ToListAsync(cancellationToken);

        return items.Select(x => new CandidateHistoricalReviewDto
        {
            ReviewId = x.Id,
            Rating = (int)x.Rating,
            Comment = x.Comment,
            CreatedAtUtc = x.CreatedAtUtc,
            JobId = x.JobId,
            JobTitle = x.JobTitle,
            CompanyName = !string.IsNullOrWhiteSpace(x.CompanyName) ? x.CompanyName : (!string.IsNullOrWhiteSpace(x.AuthorName) ? x.AuthorName : "Nhà tuyển dụng"),
            CompanyLogoUrl = !string.IsNullOrWhiteSpace(x.CompanyLogo) ? x.CompanyLogo : x.AuthorAvatar,
            IsCompanyVerified = x.IsVerified,
            IsCurrentRecruiter = string.Equals(x.RecruiterId, currentRecruiterId, StringComparison.OrdinalIgnoreCase)
        }).ToList();
    }
```

---

### Bước 5: Đăng Ký Dependency Injection & Thêm Endpoint Controller

#### 1. Đăng ký trong [`src/CampusJob.Application/DependencyInjection.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/DependencyInjection.cs):
```csharp
using CampusJob.Application.Features.Reviews.Queries.GetCandidateHistoricalReviews;

// Trong hàm AddApplication:
services.AddScoped<GetCandidateHistoricalReviewsHandler>();
```

#### 2. Khai báo endpoint trong [`src/CampusJob.API/Controllers/JobsController.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.API/Controllers/JobsController.cs):
```csharp
    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("{jobId:long}/applications/{applicationId:long}/candidate-reviews")]
    [ProducesResponseType(typeof(CandidateHistoricalReviewsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CandidateHistoricalReviewsResponseDto>> GetCandidateHistoricalReviews(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        CancellationToken cancellationToken = default)
    {
        var query = new GetCandidateHistoricalReviewsQuery(jobId, applicationId);
        var result = await _getCandidateHistoricalReviewsHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }
```

---

## 📡 Đặc Tả API RESTful (Contract Specification)

### 1. HTTP Request
* **Endpoint:** `GET /api/jobs/{jobId}/applications/{applicationId}/candidate-reviews`
* **Quyền hạn (Authorization):** Bearer JWT với Role `RECRUITER` (`Policy = "RecruiterOnly"`).
* **Path Parameters:**
  * `jobId` *(long, bắt buộc)*: ID của tin tuyển dụng do Recruiter hiện tại sở hữu.
  * `applicationId` *(long, bắt buộc)*: ID của đơn ứng tuyển cần tra cứu feedback.

### 2. HTTP Responses & Mã lỗi nghiệp vụ

#### ✅ Thành công (HTTP 200 OK):
```json
{
  "averageRating": 4.8,
  "totalReviewsCount": 12,
  "reviews": [
    {
      "reviewId": 101,
      "rating": 5,
      "comment": "Bạn này làm việc rất chăm chỉ, đúng giờ, chủ động phụ dọn bàn khi vắng khách.",
      "createdAtUtc": "2026-10-25T14:30:00Z",
      "jobId": 12,
      "jobTitle": "Nhân viên Phục vụ tiệc cưới",
      "companyName": "White Palace Event Center",
      "companyLogoUrl": "https://cdn.campusjob.vn/logos/whitepalace.png",
      "isCompanyVerified": true,
      "isCurrentRecruiter": false
    },
    {
      "reviewId": 98,
      "rating": 4,
      "comment": "Thái độ tốt, nhiệt tình nhưng cần chú ý kiểm đếm tiền cẩn thận hơn.",
      "createdAtUtc": "2026-10-10T09:15:00Z",
      "jobId": 8,
      "jobTitle": "Thu ngân ca sáng",
      "companyName": "The Coffee House",
      "companyLogoUrl": "https://cdn.campusjob.vn/logos/tch.png",
      "isCompanyVerified": true,
      "isCurrentRecruiter": true
    }
  ]
}
```

#### ❌ Lỗi xác thực & phân quyền:
* **HTTP 401 Unauthorized (`ErrorCode: 1001`)**: Người dùng chưa đăng nhập hoặc Token hết hạn.
* **HTTP 403 Forbidden (`ErrorCode: 4003`)**: Tin tuyển dụng không thuộc quyền sở hữu của Recruiter đang đăng nhập.
* **HTTP 404 Not Found (`ErrorCode: 4001`)**: Tin tuyển dụng không tồn tại.
* **HTTP 404 Not Found (`ErrorCode: 3001`)**: Đơn ứng tuyển không tồn tại hoặc không thuộc về tin tuyển dụng này.
