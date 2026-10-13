# Cấu trúc Backend CampusJob – ASP.NET Core 8 Clean Architecture

Dự án **CampusJob Backend** được thiết kế và tổ chức theo mô hình **Clean Architecture + Modular Monolith + Feature-Based Organization**.

Backend được chia thành 4 project chính trong thư mục `src/`, bên trong `CampusJob.Application` được tổ chức theo từng module/tính năng nghiệp vụ độc lập (Job, Shift, Application, Offer, Matching, AI Screening, Payment,...).

---

## 1. Cấu trúc Solution tổng thể

```text
CampusJob_Backend/
│
├── CampusJob.sln
├── CampusJob_Backend.sln
├── README.md
├── CleanArchitecture.md
├── .gitignore
├── .env.example
├── Dockerfile
├── docker-compose.yml
│
├── src/
│   ├── CampusJob.Domain/           # Entities, Value Objects, Enums, Domain Services (Không phụ thuộc layer khác)
│   ├── CampusJob.Application/      # Use Cases, Commands/Queries (CQRS), DTOs, Validators, Abstractions
│   ├── CampusJob.Infrastructure/   # EF Core, MySQL, Redis, PayOS, Gemini, Resend, Background Workers
│   └── CampusJob.API/              # ASP.NET Core Presentation, Controllers, SignalR Hubs, Middlewares, Auth
│
├── tests/
│   ├── CampusJob.Domain.Tests/
│   ├── CampusJob.Application.Tests/
│   ├── CampusJob.Integration.Tests/
│   └── CampusJob.Architecture.Tests/
│
└── docs/
    ├── architecture/
    ├── database/
    └── api/
```

### Trách nhiệm và phụ thuộc của từng project

| Project | Chức năng | Phụ thuộc |
| :--- | :--- | :--- |
| `CampusJob.Domain` | Entities, Enums, Value Objects, Domain Services, Domain Events, Rules nghiệp vụ | **Không phụ thuộc bất kỳ project nào** |
| `CampusJob.Application` | Use Cases (Commands, Queries), DTOs, Validators, Abstractions (Interfaces) | `CampusJob.Domain` |
| `CampusJob.Infrastructure` | EF Core DbContext, Repositories, Caching, Third-party APIs, Background Jobs | `CampusJob.Application`, `CampusJob.Domain` |
| `CampusJob.API` | REST API Controllers, JWT Auth, SignalR Hubs, Middlewares, Exception Handling | `CampusJob.Application`, `CampusJob.Infrastructure` |

> ⚠️ **Quy tắc bất biến:** `CampusJob.Application` tuyệt đối **KHÔNG ĐƯỢC** tham chiếu tới `CampusJob.Infrastructure` hoặc `CampusJob.API`. Quy tắc này được kiểm tra tự động bởi unit test trong `CampusJob.Architecture.Tests`.

---

## 2. Chi tiết từng tầng (Layers)

### 2.1. CampusJob.Domain – Domain Layer
Chứa các đối tượng và quy tắc nghiệp vụ cốt lõi, không phụ thuộc EF Core hoặc các tầng khác. NetTopologySuite chỉ được dùng cho kiểu hình học Point.
- `Entities/`: đủ 41 entity tương ứng schema MySQL; chi tiết tại [docs/database/README.md](docs/database/README.md). Khóa VARCHAR dùng string, BIGINT dùng long, category dùng int; Location dùng NetTopologySuite Point (SRID 4326). Các entity Payment/PostingQuota cũ được thay bằng RecruiterPackagePurchase, PaymentEvent, RecruiterQuota và RecruiterQuotaLedger.
- `Enums/`: 26 enum cho vai trò, trạng thái, lịch, hồ sơ, AI, thanh toán và kiểm duyệt; giá trị SQL được khai báo bằng EnumMember.
- `ValueObjects/`: `Money.cs`, `GeoLocation.cs`, `TimeRange.cs`.
- `Events/`: `ApplicationStatusChangedEvent.cs`, `OfferConfirmedEvent.cs`, `PaymentVerifiedEvent.cs`.
- `Services/`:
  - `MatchingScoreCalculator.cs`: Tính toán điểm phù hợp công việc (BF-05) với trọng số khoảng cách (40%), lương (35%), loại công việc (25%).
  - `ScheduleConflictChecker.cs`: Kiểm tra xung đột lịch trình và ca làm việc.
- `Exceptions/`: `DomainException.cs`.

### 2.2. CampusJob.Application – Application Layer
Tổ chức theo **Feature-Based (Vertical Slice / CQRS)**:
- `Features/`:
  - `Applications/`:
    - `Commands/ApplyForShift/` (`ApplyForShiftCommand`, `ApplyForShiftHandler`, `ApplyForShiftValidator`)
    - `Commands/WithdrawApplication/` (`WithdrawApplicationCommand`, `WithdrawApplicationHandler`)
    - `Queries/GetMyApplications/` (`GetMyApplicationsQuery`, `GetMyApplicationsHandler`)
    - `Queries/GetApplicationDetail/` (`GetApplicationDetailQuery`, `GetApplicationDetailHandler`)
    - `DTOs/` (`ApplicationDto`, `ApplicationDetailDto`)
  - `Matching/`: Phối hợp lấy dữ liệu và tính điểm gợi ý công việc.
  - Các features khác: `Identity`, `JobSeekers`, `Recruiters`, `Jobs`, `Shifts`, `Schedules`, `Offers`, `AIScreening`, `Payments`, `Moderation`, `Notifications`.
- `Abstractions/`:
  - `Persistence/`: `IUnitOfWork`, `IJobRepository`, `IShiftRepository`, `IApplicationRepository`.
  - `Caching/`: `ICacheService`.
  - `ExternalServices/`: `IAIClient`, `IPaymentGateway`, `IEmailSender`, `IPushSender`, `IFileStorage`, `ILocationService`.
  - `Realtime/`: `IRealtimeNotifier`.
  - `Common/`: `ICurrentUser`, `IClock`.
- `Common/`: `Results/Result.cs`, `Exceptions/`, `Models/PaginatedResult.cs`.
- `DependencyInjection.cs`: Đăng ký toàn bộ use cases và validators vào DI container.

### 2.3. CampusJob.Infrastructure – Infrastructure Layer
Triển khai kỹ thuật cho các interface được định nghĩa ở Application:
- `Persistence/`:
  - `CampusJobDbContext.cs`: Entity Framework Core DbContext.
  - `Configurations/`: Entity Type Configurations Fluent API.
  - `Repositories/`: Triển khai các repository.
  - `Transactions/`: `EfUnitOfWork.cs`.
- `Caching/`: `RedisCacheService.cs`.
- `Integrations/`:
  - `PayOS/`: `PayOSPaymentGateway.cs` (Cổng thanh toán PayOS).
  - `Gemini/`: `GeminiAIClient.cs` (Sàng lọc hồ sơ và kiểm duyệt bằng Gemini AI).
  - `Resend/`: `ResendEmailSender.cs` (Gửi email giao dịch).
  - `Firebase/`: `FirebasePushSender.cs` (Push notification di động).
  - `Cloudinary/`: `CloudinaryFileStorage.cs` (Upload tài liệu / ảnh).
  - `GoogleMaps/`: `GoogleMapsLocationService.cs` (Geocoding & tính khoảng cách).
- `BackgroundJobs/`:
  - `AIScreeningWorker.cs`, `AIModerationWorker.cs`, `OfferExpirationWorker.cs`, `JobExpirationWorker.cs`, `NotificationOutboxWorker.cs`, `DatabaseBackupWorker.cs`.
- `Security/`: `TokenService.cs`.
- `DependencyInjection.cs`: Tích hợp các service kỹ thuật vào DI container.

### 2.4. CampusJob.API – Presentation Layer
Điểm đón nhận HTTP request và realtime SignalR:
- `Controllers/`: `AuthController`, `JobSeekersController`, `RecruitersController`, `JobsController`, `ShiftsController`, `ApplicationsController`, `OffersController`, `PaymentsController`, `NotificationsController`, `ModerationController`.
- `Webhooks/`: `PayOSWebhookController` tiếp nhận webhook từ PayOS.
- `Hubs/`: `NotificationHub.cs` quản lý kết nối realtime SignalR.
- `Realtime/`: `SignalRNotificationPublisher.cs` (triển khai `IRealtimeNotifier`).
- `Middleware/`:
  - `ExceptionHandlingMiddleware.cs`: Chuẩn hóa mã lỗi và HTTP status code.
  - `RequestLoggingMiddleware.cs`: Ghi log request/response time.
- `Extensions/`: Tách bạch cấu hình JWT, CORS, SignalR, DI khỏi `Program.cs`.

---

## 3. Hướng dẫn chạy và kiểm thử

### Build toàn bộ Solution
```bash
dotnet build CampusJob.sln
```

### Chạy Unit Tests và Architecture Tests
```bash
dotnet test CampusJob.sln
```

### Chạy API
```bash
dotnet run --project src/CampusJob.API/CampusJob.API.csproj
```
API Swagger khả dụng tại: `https://localhost:7000/swagger` (hoặc cổng cấu hình trong `launchSettings.json`).
