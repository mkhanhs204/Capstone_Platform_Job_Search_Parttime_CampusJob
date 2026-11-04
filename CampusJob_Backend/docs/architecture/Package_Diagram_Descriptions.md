# 2. Package Diagrams & Package Descriptions

> **Tài liệu:** Bảng Mô Tả Chi Tiết Các Gói Kiến Trúc (Package Diagrams)  
> **Dự án:** CampusJob - Nền Tảng Kết Nối Việc Làm Sinh Viên Part-time  
> **Thư mục lưu trữ:** [`CampusJob_Backend/docs/architecture/`](file:///F:/ProjectCampusJob/CampusJob_Backend/docs/architecture)  
> **Tệp sơ đồ nguồn:** [`CampusJob_Package_Diagrams.drawio`](file:///F:/ProjectCampusJob/CampusJob_Backend/docs/architecture/CampusJob_Package_Diagrams.drawio), [`Backend_Package_Diagram.drawio`](file:///F:/ProjectCampusJob/CampusJob_Backend/docs/architecture/Backend_Package_Diagram.drawio), [`Frontend_React_Package_Diagram.drawio`](file:///F:/ProjectCampusJob/CampusJob_Backend/docs/architecture/Frontend_React_Package_Diagram.drawio), [`Frontend_Flutter_Package_Diagram.drawio`](file:///F:/ProjectCampusJob/CampusJob_Backend/docs/architecture/Frontend_Flutter_Package_Diagram.drawio)

---

## Mục Lục
1. [Sơ đồ 1: Backend Package Diagram - Subsystem & Repository View (3 Tiers)](#1-sơ-đồ-1-backend-package-diagram---subsystem--repository-view-3-tiers)
2. [Sơ đồ 2: Backend Package Diagram - Clean Architecture View (Full Folder Tree)](#2-sơ-đồ-2-backend-package-diagram---clean-architecture-view-full-folder-tree)
3. [Sơ đồ 3: Frontend Web Package Diagram (ReactJS Web App)](#3-sơ-đồ-3-frontend-web-package-diagram-reactjs-web-app)
4. [Sơ đồ 4: Frontend Mobile Package Diagram (Flutter Mobile App)](#4-sơ-đồ-4-frontend-mobile-package-diagram-flutter-mobile-app)
5. [Bảng Tổng Hợp Quy Chuẩn Đặt Tên Toàn Hệ Thống (Global Naming Conventions)](#5-bảng-tổng-hợp-quy-chuẩn-đặt-tên-toàn-hệ-thống-global-naming-conventions)

---

## 1. Sơ đồ 1: Backend Package Diagram - Subsystem & Repository View (3 Tiers)

Sơ đồ này mô tả hệ thống Backend theo mô hình phân tầng chức năng 3 lớp (3 Tiers): **API Interface** (tầng giao tiếp ngoại vi), **Domain/Application Business Modules** (tầng nghiệp vụ cốt lõi), và **Persistence & Adapters** (tầng truy xuất dữ liệu & cổng kết nối dịch vụ ngoài).

```mermaid
flowchart TD
    subgraph APIInterface["1. API Interface (CampusJob.API)"]
        Controllers["Controllers"]
        Webhooks["Webhooks"]
        NotificationHub["NotificationHub"]
        MiddlewareAndAuth["MiddlewareAndAuth"]
        BackgroundWorkers["BackgroundWorkers"]
    end

    subgraph BusinessModules["2. Application & Domain Business Modules"]
        JobAndShift["JobAndShift"]
        MatchingAndSchedule["MatchingAndSchedule"]
        ApplicationOffer["ApplicationOffer"]
        PaymentQuota["PaymentQuota"]
        IdentityAuth["IdentityAuth"]
        CommunityModeration["CommunityModeration"]
        NotificationOutbox["NotificationOutbox"]
    end

    subgraph PersistenceAdapters["3. Persistence & Infrastructure Adapters"]
        JobShiftRepository["JobShiftRepository"]
        UnitOfWorkContext["UnitOfWorkContext"]
        ApplicationRepository["ApplicationRepository"]
        PostRepository["PostRepository"]
        ExternalAdapters["ExternalAdapters\n(PayOS/TrackAsia/SpeedSMS)"]
        RedisAndSecurity["RedisAndSecurity"]
    end

    APIInterface -->|<<use>>| JobAndShift
    APIInterface -->|<<use>>| MatchingAndSchedule
    APIInterface -->|<<use>>| ApplicationOffer
    APIInterface -->|<<use>>| PaymentQuota
    APIInterface -->|<<needs>>| IdentityAuth

    MatchingAndSchedule -->|<<access>>| JobAndShift
    ApplicationOffer -->|<<access>>| MatchingAndSchedule
    PaymentQuota -->|<<needs>>| IdentityAuth
    ApplicationOffer -->|<<use>>| NotificationOutbox
    ApplicationOffer -->|<<access>>| CommunityModeration
    PaymentQuota -->|<<use>>| NotificationOutbox

    JobAndShift -->|<<import>>| JobShiftRepository
    MatchingAndSchedule -->|<<import>>| UnitOfWorkContext
    ApplicationOffer -->|<<import>>| ApplicationRepository
    CommunityModeration -->|<<import>>| PostRepository
    NotificationOutbox -->|<<import>>| ExternalAdapters
    IdentityAuth -->|<<needs>>| RedisAndSecurity
```

### Bảng Mô Tả Các Package (Package Descriptions)

| No | Package | Description |
|:--:|:--------|:------------|
| **01** | `Controllers` | **Mô tả:** Chịu trách nhiệm tiếp nhận HTTP REST requests từ Web/Mobile client, phân giải JWT token, validate sơ bộ dữ liệu đầu vào và chuyển tiếp request tới các Handler CQRS tương ứng.<br>**Class Naming Conventions:** Hậu tố `*Controller` kế thừa từ `ControllerBase`. Sử dụng thuộc tính `[ApiController]`, `[Route("api/[controller]")]`.<br>*Ví dụ:* `JobsController`, `ApplicationsController`, `AuthController`, `RecruitersController`, `JobSeekerPreferencesController`. |
| **02** | `Webhooks` | **Mô tả:** Tiếp nhận và xử lý các sự kiện bất đồng bộ gửi từ các cổng thanh toán hoặc dịch vụ bên thứ ba (PayOS, SMS Gateway) với cơ chế xác thực chữ ký (Checksum / HMAC Signature).<br>**Class Naming Conventions:** Hậu tố `*WebhookController` hoặc `*WebhookHandler`.<br>*Ví dụ:* `PaymentsController` (chứa action `[HttpPost("webhook")]`), `PayOSWebhookHandler`. |
| **03** | `NotificationHub` | **Mô tả:** Quản lý kết nối WebSocket thời gian thực (Realtime via SignalR) với client, duy trì danh sách connection mapping theo `UserId` và phân phối thông báo đẩy tức thì.<br>**Class Naming Conventions:** Hậu tố `*Hub` kế thừa từ `Hub` hoặc `Hub<T>`. Interface client contract có tiền tố `I*Client`.<br>*Ví dụ:* `NotificationHub`, `INotificationClient`. |
| **04** | `MiddlewareAndAuth` | **Mô tả:** Chặn bắt các request đi vào pipeline để xử lý logging tập trung, xử lý ngoại lệ toàn cục (`ExceptionHandlingMiddleware`), gắn kết ngữ cảnh `ICurrentUser` và thực thi chính sách phân quyền (RBAC Policies).<br>**Class Naming Conventions:** Hậu tố `*Middleware`, `*Requirement`, `*PolicyProvider`.<br>*Ví dụ:* `ExceptionHandlingMiddleware`, `CurrentUserMiddleware`, `PolicyNames`. |
| **05** | `BackgroundWorkers` | **Mô tả:** Thực thi các tác vụ nền định kỳ hoặc xử lý tác vụ bất đồng bộ dài hạn không chặn luồng chính (Cron jobs quét tin hết hạn, Outbox pattern quét email/SMS, nén ảnh).<br>**Class Naming Conventions:** Hậu tố `*BackgroundService` hoặc `*Worker` kế thừa `BackgroundService`.<br>*Ví dụ:* `OutboxNotificationWorker`, `JobExpirationWorker`, `ModerationProcessingWorker`. |
| **06** | `JobAndShift` | **Mô tả:** Quản lý toàn bộ vòng đời tin tuyển dụng part-time của doanh nghiệp: tạo tin, quản lý ca làm việc (`JobTimeSlot`), phân loại ngành nghề, quản lý tiêu chí ứng viên và duyệt tin.<br>**Class Naming Conventions:** Lệnh ghi dùng `*Command` / `*CommandHandler`; Lệnh đọc dùng `*Query` / `*QueryHandler`; Mô hình dữ liệu dùng `*Dto` (Positional Record).<br>*Ví dụ:* `CreateJobPostingCommand`, `GetJobsListQuery`, `JobSummaryDto`, `JobDetailDto`. |
| **07** | `MatchingAndSchedule` | **Mô tả:** Chứa Matching Engine (BF-05) tính toán điểm tương thích giữa hồ sơ sinh viên và việc làm; xử lý lịch bận/rảnh định kỳ hàng tuần chia theo ô 60 phút và ngày bận đột xuất.<br>**Class Naming Conventions:** Dịch vụ dùng `*Coordinator` / `*Service`; CQRS dùng `*Query`, `*Command`, `*Handler`; Quy tắc dùng `*Rules`.<br>*Ví dụ:* `MatchingCoordinator`, `GetMatchingJobsQuery`, `UpdateWeeklyScheduleCommand`, `JobSeekerPreferenceRules`. |
| **08** | `ApplicationOffer` | **Mô tả:** Xử lý luồng nộp đơn ứng tuyển (`Apply`), giữ chỗ ca làm, gửi lời mời làm việc (`Offer`), sinh mã bảo mật QR Check-in/Check-out khi hoàn thành ca làm.<br>**Class Naming Conventions:** Commands/Queries dùng `*Command`, `*Query`; Handlers dùng `*Handler`; DTOs dùng `*Dto`; Validators dùng `*Validator`.<br>*Ví dụ:* `ApplyForShiftCommand`, `RespondToOfferCommand`, `ApplicationDto`, `CheckInWithQrCommand`. |
| **09** | `PaymentQuota` | **Mô tả:** Quản lý gói dịch vụ tin đăng (`Package`), tạo liên kết thanh toán PayOS, cộng/trừ số lượt đăng tin thường/tin khẩn (`RecruiterQuota`) và lưu lịch sử giao dịch.<br>**Class Naming Conventions:** Commands dùng `*Command`; DTOs dùng `*Dto`; Dịch vụ cổng thanh toán dùng `*Service`.<br>*Ví dụ:* `PurchasePackageCommand`, `DeductPostingQuotaCommand`, `PackageDto`, `PaymentStatusDto`. |
| **10** | `IdentityAuth` | **Mô tả:** Xử lý đăng ký, đăng nhập (mật khẩu & Google OAuth2), cấp phát JWT Access Token / Refresh Token, xác thực số điện thoại OTP và phân quyền 4 role (JobSeeker, Recruiter, Manager, Admin).<br>**Class Naming Conventions:** Lớp thực thể dùng `User`, `Role`; Lệnh xác thực dùng `LoginCommand`, `RegisterCommand`; Token service dùng `ITokenService`.<br>*Ví dụ:* `LoginCommand`, `RegisterCommandHandler`, `AuthDtos`, `JwtTokenService`. |
| **11** | `CommunityModeration` | **Mô tả:** Quản lý cộng đồng sinh viên chia sẻ kinh nghiệm việc làm (bài viết, bình luận) và kiểm duyệt nội dung tự động thông qua AI (Gemini Flash) kết hợp duyệt thủ công bởi Manager.<br>**Class Naming Conventions:** Commands dùng `*Command`; DTOs dùng `*Dto`; Dịch vụ AI dùng `*AiScanner` / `*ModerationService`.<br>*Ví dụ:* `CreatePostCommand`, `ApproveJobByManagerCommand`, `AiModerationService`, `PostDto`. |
| **12** | `NotificationOutbox` | **Mô tả:** Lưu trữ tạm thời các sự kiện thông báo vào bảng Outbox trong cùng giao dịch cơ sở dữ liệu để đảm bảo tính nhất quán (Transactional Outbox), sau đó gửi qua FCM, Email, SMS.<br>**Class Naming Conventions:** Thực thể dùng `OutboxMessage`; Dịch vụ xử lý dùng `*OutboxProcessor` / `*NotificationPublisher`.<br>*Ví dụ:* `OutboxMessage`, `NotificationOutboxProcessor`, `SendNotificationCommand`. |
| **13** | `JobShiftRepository` | **Mô tả:** Tầng truy xuất dữ liệu chuyên biệt cho tin tuyển dụng và ca làm việc; thực thi các truy vấn không gian địa lý NetTopologySuite (`Point`) và lọc đa tiêu chí.<br>**Class Naming Conventions:** Interface có tiền tố `I*Repository`, implementation có hậu tố `*Repository`.<br>*Ví dụ:* `IJobRepository`, `JobRepository`, `IShiftRepository`, `ShiftRepository`. |
| **14** | `UnitOfWorkContext` | **Mô tả:** Quản lý Transaction cơ sở dữ liệu MySQL, đảm bảo tính toàn vẹn (ACID) khi một use-case cần cập nhật đồng thời nhiều Aggregate Root.<br>**Class Naming Conventions:** Interface `IUnitOfWork`, implementation `UnitOfWork`, DbContext là `CampusJobDbContext`.<br>*Ví dụ:* `IUnitOfWork`, `UnitOfWork`, `CampusJobDbContext`. |
| **15** | `ApplicationRepository` | **Mô tả:** Tầng lưu trữ dữ liệu đơn ứng tuyển, kiểm tra tình trạng xung đột ca làm việc và thống kê số chỗ trống còn lại trên từng ca.<br>**Class Naming Conventions:** Interface `IApplicationRepository`, implementation `ApplicationRepository`.<br>*Ví dụ:* `IApplicationRepository`, `ApplicationRepository`. |
| **16** | `PostRepository` | **Mô tả:** Thực hiện truy vấn bài đăng cộng đồng, hỗ trợ phân trang theo con trỏ thời gian (Cursor-based pagination) và đếm lượt tương tác.<br>**Class Naming Conventions:** Interface `IPostRepository`, implementation `PostRepository`.<br>*Ví dụ:* `IPostRepository`, `PostRepository`, `IReportRepository`. |
| **17** | `ExternalAdapters` | **Mô tả:** Đóng gói mã nguồn kết nối các cổng dịch vụ bên ngoài (PayOS SDK, TrackAsia Geocoding Maps API, SpeedSMS OTP Gateway, Resend Email API).<br>**Class Naming Conventions:** Interface trừu tượng `I*Service` / `I*Client`, implementation `*Adapter` hoặc `*Service`.<br>*Ví dụ:* `PayOSClientAdapter`, `TrackAsiaLocationAdapter`, `SpeedSmsOtpAdapter`, `ResendEmailAdapter`. |
| **18** | `RedisAndSecurity` | **Mô tả:** Hạ tầng bộ nhớ đệm phân tán Redis (Cache danh mục, Blacklist JWT token revoked, Distributed Lock khi tranh chấp giữ chỗ ca làm) và thuật toán mã hóa dữ liệu nhạy cảm.<br>**Class Naming Conventions:** Hậu tố `*CacheService`, `*DistributedLock`, `*CryptoHelper`.<br>*Ví dụ:* `RedisCacheService`, `DistributedLockManager`, `AesEncryptionHelper`. |

---

## 2. Sơ đồ 2: Backend Package Diagram - Clean Architecture View (Full Folder Tree)

Sơ đồ này mô tả chi tiết cây thư mục và cấu trúc phân gói chuẩn Clean Architecture của giải pháp Backend, bao gồm 4 layer chính của ASP.NET Core (`API`, `Application`, `Domain`, `Infrastructure`) và Microservice AI phụ trợ (`CampusJob_eKYC`).

```mermaid
flowchart TD
    subgraph API["1. CampusJob.API (Presentation Layer)"]
        Controllers_CA["Controllers"]
        Webhooks_CA["Webhooks"]
        Hubs_CA["Hubs"]
        Realtime_CA["Realtime"]
        Middleware_CA["Middleware"]
        Authorization_CA["Authorization"]
        Configuration_CA["Configuration"]
        Extensions_CA["Extensions"]
    end

    subgraph APP["2. CampusJob.Application (Features & CQRS)"]
        Identity_CA["Identity"]
        Jobs_CA["Jobs"]
        Shifts_CA["Shifts"]
        JobSeekers_CA["JobSeekers"]
        Schedules_CA["Schedules & Preferences"]
        Matching_CA["Matching"]
        Applications_CA["Applications"]
        Offers_CA["Offers"]
        Recruiters_CA["Recruiters"]
        Payments_CA["Payments & Packages"]
        Community_CA["Community"]
        Moderation_CA["Moderation & AIScreening"]
        Notifications_CA["Notifications"]
        Abstractions_CA["Abstractions"]
        Common_CA["Common"]
    end

    subgraph DOM["3. CampusJob.Domain (Enterprise Business Rules)"]
        Entities_CA["Entities"]
        ValueObjects_CA["ValueObjects"]
        Services_CA["Services"]
        Events_CA["Events"]
        Enums_CA["Enums"]
        Exceptions_CA["Exceptions"]
        Common_Dom["Common"]
    end

    subgraph INF["4. CampusJob.Infrastructure (Persistence & External)"]
        Repos_CA["Persistence.Repositories"]
        Transactions_CA["Persistence.Transactions"]
        Configs_CA["Persistence.Configurations"]
        Caching_CA["Caching"]
        Security_CA["Security"]
        BackgroundJobs_CA["BackgroundJobs"]
        Integrations_CA["Integrations\n(PayOS, Gemini, Resend, TrackAsia, Ekyc)"]
    end

    subgraph EKYC["5. CampusJob_eKYC (FastAPI AI Microservice)"]
        EkycApi["app.api.v1"]
        EkycOcr["app.services.ocr (PaddleOCR)"]
        EkycFace["app.services.face (DeepFace ArcFace)"]
    end

    API -->|<<use>>| APP
    API -->|<<import>>| INF
    APP -->|<<import>>| DOM
    INF -->|<<access>>| APP
    INF -->|<<import>>| DOM
    INF -->|<<http/rest>>| EKYC
```

### Bảng Mô Tả Các Package Theo Tầng Kiến Trúc

#### Tầng A: `CampusJob.API` (Presentation Layer)

| No | Package | Description |
|:--:|:--------|:------------|
| **01** | `Controllers` | **Mô tả:** Điểm tiếp nhận API Endpoints công khai cho các module nghiệp vụ, định tuyến URL và trả về kết quả chuẩn RFC 7807.<br>**Class Naming Conventions:** Hậu tố `*Controller`.<br>*Ví dụ:* `AuthController`, `JobsController`, `ApplicationsController`, `AdminReportsController`. |
| **02** | `Webhooks` | **Mô tả:** Tiếp nhận webhook bảo mật từ hệ thống thanh toán và dịch vụ ngoài.<br>**Class Naming Conventions:** Hậu tố `*WebhookHandler` hoặc Action chuyên biệt trong Controller.<br>*Ví dụ:* `PaymentsController.HandlePayOSWebhook`. |
| **03** | `Hubs` | **Mô tả:** Cung cấp kênh truyền thông thời gian thực SignalR Hub cho thông báo và cập nhật ca làm việc.<br>**Class Naming Conventions:** Hậu tố `*Hub`.<br>*Ví dụ:* `NotificationHub`. |
| **04** | `Realtime` | **Mô tả:** Đóng gói logic broadcast tin nhắn đến các group người dùng (SeekerGroup, RecruiterGroup).<br>**Class Naming Conventions:** Hậu tố `*RealtimeNotifier` / `*HubService`.<br>*Ví dụ:* `SignalRNotificationService`. |
| **05** | `Middleware` | **Mô tả:** Các pipeline component chặn lọc HTTP request: Bắt lỗi (`ExceptionHandlingMiddleware`), gắn định danh (`CurrentUserMiddleware`), chống tấn công (RateLimiting).<br>**Class Naming Conventions:** Hậu tố `*Middleware`.<br>*Ví dụ:* `ExceptionHandlingMiddleware`, `PerformanceLoggingMiddleware`. |
| **06** | `Authorization` | **Mô tả:** Định nghĩa các chính sách phân quyền tùy biến (Policy-based authorization, Claims requirements).<br>**Class Naming Conventions:** Hậu tố `*Requirement`, `*Handler`, hoặc hằng số `PolicyNames`.<br>*Ví dụ:* `JobSeekerOnlyRequirement`, `ManagerOrAdminPolicy`. |
| **07** | `Configuration` | **Mô tả:** Ánh xạ các section cấu hình từ `appsettings.json` sang strongly-typed classes (Options pattern).<br>**Class Naming Conventions:** Hậu tố `*Options` / `*Settings`.<br>*Ví dụ:* `JwtSettings`, `PayOSSettings`, `TrackAsiaSettings`, `GeminiAiOptions`. |
| **08** | `Extensions` | **Mô tả:** Các extension methods cấu hình Dependency Injection (`ServiceCollectionExtensions`).<br>**Class Naming Conventions:** Hậu tố `*Extensions`.<br>*Ví dụ:* `DependencyInjection`, `DatabaseExtensions`, `SwaggerExtensions`. |

#### Tầng B: `CampusJob.Application` (Features & CQRS)

| No | Package | Description |
|:--:|:--------|:------------|
| **09** | `Identity` | **Mô tả:** Quản lý xác thực người dùng, đổi mật khẩu, xác minh email, refresh JWT token.<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Dto`.<br>*Ví dụ:* `LoginCommand`, `RegisterCommand`, `ChangePasswordCommand`. |
| **10** | `Jobs` | **Mô tả:** Nghiệp vụ đăng tin, tìm kiếm, lọc đa tiêu chí, xem chi tiết và quản lý trạng thái tin tuyển dụng.<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Dto`.<br>*Ví dụ:* `CreateJobPostingCommand`, `GetJobsListQuery`, `GetJobDetailQuery`. |
| **11** | `Shifts` | **Mô tả:** Quản lý thông tin chi tiết từng ca làm việc, số lượng tuyển, giờ bắt đầu/kết thúc và địa điểm ca.<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Dto`.<br>*Ví dụ:* `GetShiftsByJobQuery`, `UpdateShiftVacanciesCommand`. |
| **12** | `JobSeekers` | **Mô tả:** Quản lý hồ sơ ứng viên sinh viên: thông tin cá nhân, tiểu sử, kỹ năng, portfolio và CV đính kèm.<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Dto`.<br>*Ví dụ:* `UpdateJobSeekerProfileCommand`, `UploadPortfolioMediaCommand`. |
| **13** | `Schedules & Preferences` | **Mô tả:** Cài đặt lịch bận định kỳ hàng tuần 60 phút, ngày bận đột xuất và trọng số ưu tiên tìm việc (ngành, lương, khoảng cách).<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Rules`.<br>*Ví dụ:* `UpdateWeeklyScheduleCommand`, `UpdateJobSeekerPreferencesCommand`. |
| **14** | `Matching` | **Mô tả:** Thuật toán tính toán điểm tương thích giữa nhu cầu của sinh viên và tin tuyển dụng (Matching Score).<br>**Class Naming Conventions:** `*Coordinator`, `*Query`, `*Handler`, `*Dto`.<br>*Ví dụ:* `MatchingCoordinator`, `GetMatchingJobsQuery`, `MatchingJobDto`. |
| **15** | `Applications` | **Mô tả:** Tiếp nhận đơn ứng tuyển, kiểm tra xung đột lịch học, rút đơn ứng tuyển và duyệt hồ sơ.<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Validator`.<br>*Ví dụ:* `ApplyForShiftCommand`, `WithdrawApplicationCommand`, `ApplyForShiftValidator`. |
| **16** | `Offers` | **Mô tả:** Quy trình gửi đề nghị làm việc từ nhà tuyển dụng, chấp nhận hoặc từ chối offer, tạo mã check-in.<br>**Class Naming Conventions:** `*Command`, `*Handler`, `*Dto`.<br>*Ví dụ:* `SendJobOfferCommand`, `AcceptJobOfferCommand`, `JobOfferDto`. |
| **17** | `Recruiters` | **Mô tả:** Quản lý hồ sơ công ty, thông tin đại diện pháp lý, địa chỉ trụ sở và số dư lượt đăng tin.<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Dto`.<br>*Ví dụ:* `UpdateCompanyProfileCommand`, `GetRecruiterProfileQuery`. |
| **18** | `Payments & Packages` | **Mô tả:** Xử lý mua gói dịch vụ tuyển dụng, tạo thanh toán qua PayOS và cộng hạn mức tin đăng.<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Dto`.<br>*Ví dụ:* `PurchasePackageCommand`, `CancelPaymentCommand`, `PackageDto`. |
| **19** | `Community` | **Mô tả:** Đăng bài, bình luận, tương tác giữa cộng đồng sinh viên về các địa điểm làm việc part-time.<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Dto`.<br>*Ví dụ:* `CreatePostCommand`, `AddCommentCommand`, `GetCommunityPostsQuery`. |
| **20** | `Moderation & AIScreening` | **Mô tả:** Kiểm duyệt tự động nội dung tin tuyển dụng bằng AI và giao diện kiểm duyệt cho Manager.<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Service`.<br>*Ví dụ:* `ScreenJobWithAiCommand`, `ApproveJobByManagerCommand`. |
| **21** | `Notifications` | **Mô tả:** Quản lý danh sách thông báo gửi đến người dùng, đánh dấu đã đọc và xóa thông báo.<br>**Class Naming Conventions:** `*Command`, `*Query`, `*Handler`, `*Dto`.<br>*Ví dụ:* `GetNotificationsQuery`, `MarkAsReadCommand`, `NotificationDto`. |
| **22** | `Abstractions` | **Mô tả:** Khai báo các interface hợp đồng của tầng Application để Infrastructure hiện thực hóa (DIP).<br>**Class Naming Conventions:** Tiền tố `I*` (Interface).<br>*Ví dụ:* `IJobRepository`, `IUnitOfWork`, `ICurrentUser`, `IPayOSService`. |
| **23** | `Common` | **Mô tả:** Các lớp cơ sở dùng chung: Result Pattern, Mô hình phân trang `PaginatedResult<T>`, danh mục mã lỗi `ErrorCode`.<br>**Class Naming Conventions:** `Result`, `Result<T>`, `ErrorCode`, `AppException`.<br>*Ví dụ:* `Result<T>`, `PaginatedResult<T>`, `ErrorCode`, `AppException`. |

#### Tầng C: `CampusJob.Domain` (Enterprise Business Rules)

| No | Package | Description |
|:--:|:--------|:------------|
| **24** | `Entities` | **Mô tả:** Các thực thể nghiệp vụ cốt lõi có định danh độc lập, biểu diễn các bảng trong CSDL MySQL.<br>**Class Naming Conventions:** Danh từ số ít theo chuẩn PascalCase.<br>*Ví dụ:* `Job`, `JobTimeSlot`, `Application`, `JobSeeker`, `Recruiter`, `User`. |
| **25** | `ValueObjects` | **Mô tả:** Các đối tượng giá trị bất biến, định danh bằng thuộc tính thay vì Id (Tọa độ GPS, Khoảng lương, Giờ làm).<br>**Class Naming Conventions:** PascalCase `record` hoặc `class`.<br>*Ví dụ:* `GeoLocation`, `SalaryRange`, `WorkShiftTime`. |
| **26** | `Services` | **Mô tả:** Các dịch vụ nghiệp vụ nội tại của Domain liên quan đến nhiều thực thể cùng lúc.<br>**Class Naming Conventions:** Hậu tố `*DomainService`.<br>*Ví dụ:* `JobPublicationRules`, `SalaryCalculationDomainService`. |
| **27** | `Events` | **Mô tả:** Các sự kiện miền (Domain Events) phát sinh khi trạng thái của Aggregate thay đổi.<br>**Class Naming Conventions:** Thì quá khứ `*Event` / `*DomainEvent`.<br>*Ví dụ:* `JobCreatedDomainEvent`, `ApplicationConfirmedDomainEvent`. |
| **28** | `Enums` | **Mô tả:** Các tập hằng số định danh trạng thái nghiệp vụ.<br>**Class Naming Conventions:** PascalCase số ít.<br>*Ví dụ:* `JobStatus`, `ApplicationStatus`, `UserRole`, `ShiftType`, `AiModerationStatus`. |
| **29** | `Exceptions` | **Mô tả:** Các ngoại lệ đặc thù của quy tắc nghiệp vụ tầng Domain.<br>**Class Naming Conventions:** Hậu tố `*DomainException`.<br>*Ví dụ:* `InvalidScheduleException`, `ShiftOverbookedException`. |
| **30** | `Common` | **Mô tả:** Các lớp cơ sở nền tảng cho Entity (`BaseEntity`, `AggregateRoot`, `AuditableEntity`).<br>**Class Naming Conventions:** Tiền tố `Base*` hoặc `I*`.<br>*Ví dụ:* `BaseEntity<TKey>`, `IAuditableEntity`, `ISoftDeletable`. |

#### Tầng D: `CampusJob.Infrastructure` (Persistence & Adapters)

| No | Package | Description |
|:--:|:--------|:------------|
| **31** | `Persistence.Repositories` | **Mô tả:** Cài đặt cụ thể các truy vấn Entity Framework Core tới cơ sở dữ liệu MySQL.<br>**Class Naming Conventions:** Hậu tố `*Repository` kế thừa interface tương ứng.<br>*Ví dụ:* `JobRepository`, `ApplicationRepository`, `JobSeekerRepository`, `UserRepository`. |
| **32** | `Persistence.Transactions` | **Mô tả:** Triển khai Unit of Work điều phối lưu dữ liệu an toàn và quản lý commit giao dịch.<br>**Class Naming Conventions:** Hậu tố `*UnitOfWork`.<br>*Ví dụ:* `UnitOfWork`, `TransactionScopeFactory`. |
| **33** | `Persistence.Configurations` | **Mô tả:** Cấu hình Fluent API ánh xạ Entity sang bảng MySQL (Khóa chính, quan hệ 1-N, N-N, Index B-tree, Spatial Index).<br>**Class Naming Conventions:** Hậu tố `*Configuration` kế thừa `IEntityTypeConfiguration<T>`.<br>*Ví dụ:* `JobConfiguration`, `ApplicationConfiguration`, `UserConfiguration`. |
| **34** | `Caching` | **Mô tả:** Quản lý lưu trữ tạm thời bằng Redis, thiết lập thời gian hết hạn (TTL) và xóa cache theo tag/key pattern.<br>**Class Naming Conventions:** Hậu tố `*CacheService`.<br>*Ví dụ:* `RedisCacheService`, `DistributedCacheExtensions`. |
| **35** | `Security` | **Mô tả:** Cài đặt sinh và xác thực mã JWT, mã hóa bcrypt mật khẩu, mã hóa AES cho số CCCD và dữ liệu nhạy cảm.<br>**Class Naming Conventions:** Hậu tố `*Service` / `*Helper`.<br>*Ví dụ:* `JwtTokenService`, `PasswordHasher`, `AesEncryptionService`. |
| **36** | `BackgroundJobs` | **Mô tả:** Cấu hình Background Workers chạy bằng Hosted Service hoặc Quartz/Hangfire định kỳ.<br>**Class Naming Conventions:** Hậu tố `*Job` / `*Worker`.<br>*Ví dụ:* `OutboxNotificationWorker`, `JobExpirationCheckWorker`. |
| **37** | `Integrations.PayOS` | **Mô tả:** Tích hợp SDK cổng thanh toán PayOS để tạo payment link và verify webhook signature.<br>**Class Naming Conventions:** Tiền tố `PayOS*`.<br>*Ví dụ:* `PayOSClientAdapter`, `PayOSSettings`. |
| **38** | `Integrations.Gemini` | **Mô tả:** Tích hợp Google Gemini API để rà quét kiểm duyệt từ ngữ độc hại, lừa đảo trong tin tuyển dụng.<br>**Class Naming Conventions:** Tiền tố `Gemini*`.<br>*Ví dụ:* `GeminiContentModerationClient`, `GeminiAiOptions`. |
| **39** | `Integrations.ResendSms` | **Mô tả:** Cổng tích hợp gửi tin nhắn SMS OTP qua SpeedSMS và gửi email thông báo qua Resend API.<br>**Class Naming Conventions:** Hậu tố `*Service` / `*Sender`.<br>*Ví dụ:* `SpeedSmsService`, `ResendEmailSender`. |
| **40** | `Integrations.TrackAsia` | **Mô tả:** Tích hợp dịch vụ bản đồ số TrackAsia (Geocoding địa chỉ thành tọa độ GPS, Reverse Geocoding, tính khoảng cách).<br>**Class Naming Conventions:** Tiền tố `TrackAsia*`.<br>*Ví dụ:* `TrackAsiaMapClient`, `TrackAsiaSettings`. |
| **41** | `Integrations.Ekyc` | **Mô tả:** HTTP Client giao tiếp với microservice Python FastAPI để nhận dạng CCCD và đối khớp khuôn mặt ứng viên.<br>**Class Naming Conventions:** Tiền tố `Ekyc*`.<br>*Ví dụ:* `EkycHttpClientAdapter`, `EkycOptions`. |

#### Tầng E: `CampusJob_eKYC` (Python FastAPI AI Microservice)

| No | Package | Description |
|:--:|:--------|:------------|
| **42** | `app.api.v1` | **Mô tả:** Cung cấp các endpoint REST tiếp nhận ảnh CCCD mặt trước/sau và ảnh chân dung selfie để xác thực danh tính.<br>**Class Naming Conventions:** Hậu tố `*router.py` hoặc `*endpoint.py`.<br>*Ví dụ:* `ekyc_router.py`, `schemas.py`. |
| **43** | `app.services.ocr` | **Mô tả:** Đóng gói mô hình học sâu PaddleOCR / VietOCR trích xuất họ tên, số CCCD, ngày sinh, quê quán từ ảnh giấy tờ.<br>**Class Naming Conventions:** Hậu tố `*service.py` / `*extractor.py`.<br>*Ví dụ:* `ocr_service.py`, `paddle_ocr_engine.py`. |
| **44** | `app.services.face` | **Mô tả:** Đóng gói mô hình DeepFace (ArcFace/Facenet) tính toán vector đặc trưng và so sánh khoảng cách khuôn mặt (Face Verification).<br>**Class Naming Conventions:** Hậu tố `*matcher.py` / `*service.py`.<br>*Ví dụ:* `face_matching_service.py`, `liveness_detector.py`. |

---

## 3. Sơ đồ 3: Frontend Web Package Diagram (ReactJS Web App)

Sơ đồ mô tả cấu trúc ứng dụng web ReactJS ([CampusJob_FrontEnd_Web](file:///F:/ProjectCampusJob/CampusJob_FrontEnd_Web)) theo 3 phân tầng: **Web Presentation** (giao diện 4 vai trò người dùng), **State & Feature Modules** (quản lý trạng thái và nghiệp vụ cục bộ), và **Web Data & Core** (client hạ tầng giao tiếp mạng, bảo mật và lưu trữ).

```mermaid
flowchart TD
    subgraph Pres["1. Web Presentation (Pages & Layouts)"]
        SeekerPortal["JobSeekerPortal"]
        RecruiterPortal["RecruiterPortal"]
        ManagerPortal["ManagerPortal"]
        AdminPortal["AdminPortal"]
        CommunityView["CommunityView"]
        AuthSharedView["AuthSharedView"]
    end

    subgraph State["2. State & Feature Modules (Zustand & Business Logic)"]
        JobMatching["JobMatching"]
        RecruitmentOffer["RecruitmentOffer"]
        PackagePayment["PackagePayment"]
        ModerationAdmin["ModerationAdmin"]
        AuthSession["AuthSession"]
        ScheduleAndPreference["ScheduleAndPreference"]
        RealtimeNotification["RealtimeNotification"]
    end

    subgraph Core["3. Web Data & Core (API Clients & Storage)"]
        RestClient["RestClient (Axios/Fetch)"]
        TrackAsiaLocation["TrackAsiaLocation"]
        CloudinaryViewer["CloudinaryViewer"]
        PayOSCheckout["PayOSCheckout"]
        SignalRClient["SignalRClient"]
        TokenCsrfStore["TokenCsrfStore"]
    end

    Pres -->|<<use>>| JobMatching
    Pres -->|<<use>>| RecruitmentOffer
    Pres -->|<<use>>| PackagePayment
    Pres -->|<<use>>| ModerationAdmin
    Pres -->|<<needs>>| AuthSession

    RecruitmentOffer -->|<<access>>| JobMatching
    RecruitmentOffer -->|<<access>>| ScheduleAndPreference
    ModerationAdmin -->|<<use>>| RealtimeNotification
    ModerationAdmin -->|<<needs>>| AuthSession

    JobMatching -->|<<import>>| RestClient
    JobMatching -->|<<needs>>| TrackAsiaLocation
    ScheduleAndPreference -->|<<import>>| CloudinaryViewer
    PackagePayment -->|<<import>>| PayOSCheckout
    RealtimeNotification -->|<<import>>| SignalRClient
    AuthSession -->|<<needs>>| TokenCsrfStore
```

### Bảng Mô Tả Các Package Frontend Web

| No | Package | Description |
|:--:|:--------|:------------|
| **01** | `JobSeekerPortal` | **Mô tả:** Phân hệ giao diện cho sinh viên tìm việc: tìm kiếm việc làm ([Jobs.tsx](file:///F:/ProjectCampusJob/CampusJob_FrontEnd_Web/src/pages/Jobs.tsx)), xem chi tiết tin, nộp đơn ứng tuyển, quản lý ca làm đã nhận, thiết lập lịch rảnh và danh mục tin đã lưu.<br>**Class/Component Naming:** PascalCase hậu tố `*Page` hoặc file React component dạng `*.tsx`.<br>*Ví dụ:* `Jobs.tsx`, `JobDetail.tsx`, `Schedule.tsx`, `Preferences.tsx`, `Profile.tsx`, `SavedJobs.tsx`. |
| **02** | `RecruiterPortal` | **Mô tả:** Phân hệ giao diện cho Nhà tuyển dụng: dashboard theo dõi ứng viên, đăng tin và chỉnh sửa ca làm việc ([JobForm.tsx](file:///F:/ProjectCampusJob/CampusJob_FrontEnd_Web/src/pages/recruiter/JobForm.tsx)), quản lý hạn mức và hồ sơ công ty.<br>**Class/Component Naming:** PascalCase, đặt trong thư mục `pages/recruiter/`.<br>*Ví dụ:* `RDash.tsx`, `RJobs.tsx`, `JobForm.tsx`, `Candidates.tsx`, `Company.tsx`. |
| **03** | `ManagerPortal` | **Mô tả:** Phân hệ giao diện dành cho ban điều hành: danh sách duyệt tin tuyển dụng chờ xử lý, kiểm tra cờ vi phạm AI và xử lý tố cáo từ sinh viên.<br>**Class/Component Naming:** PascalCase, đặt trong thư mục `pages/manager/`.<br>*Ví dụ:* `MDash.tsx`, `MJobs.tsx`, `Reports.tsx`, `Packages.tsx`. |
| **04** | `AdminPortal` | **Mô tả:** Phân hệ quản trị hệ thống cấp cao: quản lý danh sách tài khoản người dùng, phân quyền vai trò, cấu hình chính sách kiểm duyệt AI và xem log sao lưu dữ liệu.<br>**Class/Component Naming:** PascalCase, đặt trong thư mục `pages/admin/`.<br>*Ví dụ:* `ADash.tsx`, `Users.tsx`, `ModerationPolicies.tsx`, `SystemLogs.tsx`. |
| **05** | `CommunityView` | **Mô tả:** Giao diện mạng xã hội việc làm sinh viên: bảng tin chia sẻ kinh nghiệm, đăng bài, bình luận và gửi báo cáo vi phạm nội dung.<br>**Class/Component Naming:** PascalCase components.<br>*Ví dụ:* `Community.tsx`, `PostCard.tsx`, `CommentSection.tsx`. |
| **06** | `AuthSharedView` | **Mô tả:** Các màn hình xác thực dùng chung: đăng nhập, đăng ký theo vai trò (Seeker / Recruiter), xác thực email, OTP và quên mật khẩu.<br>**Class/Component Naming:** PascalCase components.<br>*Ví dụ:* `Login.tsx`, `Register.tsx`, `VerifyEmail.tsx`, `ForgotPassword.tsx`. |
| **07** | `JobMatching` | **Mô tả:** Module quản lý trạng thái tìm kiếm, lọc theo từ khóa, ngành nghề, mức lương, phân trang và tính toán điểm tương thích việc làm.<br>**Function/Hook Naming:** Tiền tố `use*` cho React hook; hàm xử lý dùng camelCase.<br>*Ví dụ:* `useJobsSearch`, `calculateMatchScore`, `jobsApi.getJobs`. |
| **08** | `RecruitmentOffer` | **Mô tả:** Quản lý trạng thái xử lý hồ sơ ứng viên của recruiter, gửi thư mời làm việc và tạo mã QR xác thực vào ca.<br>**Function/Hook Naming:** camelCase action trong store.<br>*Ví dụ:* `ractions.acceptCandidate`, `ractions.sendOffer`, `applicationsApi`. |
| **09** | `PackagePayment` | **Mô tả:** Quản lý trạng thái mua gói tin đăng, chuyển hướng thanh toán PayOS và theo dõi biến động hạn mức đăng tin.<br>**Function/Hook Naming:** camelCase action trong store.<br>*Ví dụ:* `ractions.purchasePackage`, `paymentsApi.createPaymentUrl`. |
| **10** | `ModerationAdmin` | **Mô tả:** Quản lý danh sách duyệt tin chờ, thay đổi trạng thái phê duyệt (Approved / Rejected) và lưu log kiểm duyệt.<br>**Function/Hook Naming:** camelCase action trong store.<br>*Ví dụ:* `mactions.approveJob`, `mactions.rejectJob`, `moderationApi`. |
| **11** | `AuthSession` | **Mô tả:** Quản lý phiên đăng nhập người dùng toàn cục (User info, Role, Token), tự động khôi phục phiên khi reload trang.<br>**Function/Hook Naming:** Store Zustand `useStore`, selector `state.user`, actions `login`, `logout`.<br>*Ví dụ:* `authStore`, `useAuth`, `authApi.login`, `authApi.logout`. |
| **12** | `ScheduleAndPreference` | **Mô tả:** Quản lý ma trận lịch rảnh 60 phút (7x24), danh sách ngày bận đột xuất và các thanh trượt trọng số tìm việc.<br>**Function/Hook Naming:** camelCase actions trong `actions`.<br>*Ví dụ:* `actions.updateSchedule`, `actions.savePreferences`, `schedulesApi`. |
| **13** | `RealtimeNotification` | **Mô tả:** Quản lý kết nối SignalR Web client, nhận thông báo thời gian thực và cập nhật số huy hiệu (Badge count) thông báo chưa đọc.<br>**Function/Hook Naming:** Hậu tố `*Service` hoặc Hook `useSignalR`.<br>*Ví dụ:* `signalRClient`, `useNotificationHub`, `notificationStore`. |
| **14** | `RestClient` | **Mô tả:** Module đóng gói `fetch` hoặc `axios` với cấu hình Base URL, interceptor tự động đính kèm `Authorization: Bearer <token>` và xử lý lỗi tập trung.<br>**Class/Function Naming:** Hậu tố `*Api` hoặc object `client`.<br>*Ví dụ:* `apiClient`, `authApi`, `jobsApi`, `applicationsApi`. |
| **15** | `TrackAsiaLocation` | **Mô tả:** Client tích hợp bản đồ số TrackAsia: hiển thị bản đồ trực quan vị trí nơi làm việc và hỗ trợ autocomplete gợi ý địa chỉ.<br>**Class/Function Naming:** Hậu tố `*Map` / `*LocationService`.<br>*Ví dụ:* `TrackAsiaMapComponent`, `getLocationFromAddress`. |
| **16** | `CloudinaryViewer` | **Mô tả:** Thành phần hiển thị và tối ưu hóa hình ảnh tải lên (Logo công ty, ảnh chân dung sinh viên, ảnh đính kèm bài viết).<br>**Class/Function Naming:** Hậu tố `*Image` / `*Viewer`.<br>*Ví dụ:* `CloudinaryImage`, `getOptimizedImageUrl`. |
| **17** | `PayOSCheckout` | **Mô tả:** Tích hợp giao diện nhúng hoặc popup chuyển tiếp cổng thanh toán PayOS Checkout.<br>**Class/Function Naming:** Hậu tố `*Checkout` / `*PaymentModal`.<br>*Ví dụ:* `PayOSCheckoutModal`, `redirectToPayOS`. |
| **18** | `SignalRClient` | **Mô tả:** Thư viện client `@microsoft/signalr` thiết lập và tự động kết nối lại (Auto-reconnect) tới máy chủ Backend.<br>**Class/Function Naming:** Hậu tố `*Client` / `*Connection`.<br>*Ví dụ:* `hubConnection`, `startSignalRConnection`. |
| **19** | `TokenCsrfStore` | **Mô tả:** Quản lý an toàn lưu trữ JWT Token và Refresh Token trong `localStorage` / `HttpOnly Cookies`, xử lý làm mới token tự động khi hết hạn.<br>**Class/Function Naming:** Hậu tố `*Storage` / `*TokenManager`.<br>*Ví dụ:* `tokenStorage`, `getAccessToken`, `setTokens`. |

---

## 4. Sơ đồ 4: Frontend Mobile Package Diagram (Flutter Mobile App)

Sơ đồ mô tả kiến trúc phân gói của ứng dụng di động Flutter dành riêng cho Job Seeker theo 3 tầng chuẩn Clean Architecture: **Presentation** (Widget UI & Màn hình), **Application / State** (Quản lý trạng thái BLoC / Riverpod / Provider), và **Data & Platform** (Cổng giao tiếp dịch vụ Native và API máy chủ).

```mermaid
flowchart TD
    subgraph Pres_M["1. Presentation Layer (Flutter Widgets & Screens)"]
        DiscoveryView["JobDiscoveryView"]
        ScheduleView["ScheduleView"]
        OfferView["ApplicationOfferView"]
        ProfileView["ProfileView"]
        CommunityView_M["CommunityView"]
        AuthView["AuthView"]
    end

    subgraph State_M["2. Application / State Packages (Controllers & State)"]
        Matching_M["JobMatching"]
        ScheduleMgmt["ScheduleManagement"]
        OfferMgmt["ApplicationOffer"]
        ProfileMgmt["ProfileManagement"]
        AuthSession_M["AuthSession"]
        CommunityReport["CommunityReport"]
        RealtimeNotif_M["RealtimeNotification"]
    end

    subgraph Data_M["3. Data & Platform Layer (Adapters & Native Services)"]
        DioClient["RestClient (Dio)"]
        LocationSvc["LocationService (Geolocator)"]
        SignalRSvc["SignalRClient"]
        FcmSvc["FcmService (Firebase Messaging)"]
        MediaSvc["MediaStorage (ImagePicker)"]
        SecureSvc["SecureStorage (FlutterSecureStorage)"]
    end

    Pres_M -->|<<use>>| Matching_M
    Pres_M -->|<<use>>| ScheduleMgmt
    Pres_M -->|<<use>>| OfferMgmt
    Pres_M -->|<<use>>| ProfileMgmt
    Pres_M -->|<<needs>>| AuthSession_M

    Matching_M -->|<<access>>| ScheduleMgmt
    OfferMgmt -->|<<access>>| ScheduleMgmt
    OfferMgmt -->|<<use>>| RealtimeNotif_M
    ProfileMgmt -->|<<needs>>| AuthSession_M
    Matching_M -->|<<use>>| CommunityReport

    CommunityReport -->|<<import>>| DioClient
    Matching_M -->|<<needs>>| LocationSvc
    RealtimeNotif_M -->|<<import>>| SignalRSvc
    RealtimeNotif_M -->|<<import>>| FcmSvc
    ProfileMgmt -->|<<import>>| MediaSvc
    AuthSession_M -->|<<needs>>| SecureSvc
```

### Bảng Mô Tả Các Package Frontend Mobile (Flutter)

| No | Package | Description |
|:--:|:--------|:------------|
| **01** | `JobDiscoveryView` | **Mô tả:** Màn hình khám phá và tìm kiếm việc làm: Lưới thẻ việc làm gần tôi, thanh tìm kiếm nhanh, bộ lọc ca làm và xem chi tiết công việc.<br>**Class Naming Conventions:** Hậu tố `*Screen`, `*Page`, `*Widget`.<br>*Ví dụ:* `JobDiscoveryScreen`, `JobCardWidget`, `JobFilterSheet`. |
| **02** | `ScheduleView` | **Mô tả:** Giao diện thời khóa biểu di động: ma trận lịch rảnh hàng tuần cảm ứng chạm (Touch toggle), đăng ký ngày bận đột xuất và xem ca làm sắp tới.<br>**Class Naming Conventions:** Hậu tố `*Screen`, `*GridWidget`.<br>*Ví dụ:* `WeeklyScheduleScreen`, `HourlyScheduleGrid`, `BusyDateDialog`. |
| **03** | `ApplicationOfferView` | **Mô tả:** Màn hình quản lý các ca làm việc đã ứng tuyển, nhận thông báo đề nghị làm việc (Offer card) và tạo mã QR check-in khi đến nơi làm việc.<br>**Class Naming Conventions:** Hậu tố `*Screen`, `*QrWidget`.<br>*Ví dụ:* `MyApplicationsScreen`, `OfferDetailScreen`, `QrCheckInScreen`. |
| **04** | `ProfileView` | **Mô tả:** Màn hình quản lý hồ sơ sinh viên: xem thông tin cá nhân, cập nhật kỹ năng, tải lên ảnh thẻ sinh viên và hồ sơ eKYC.<br>**Class Naming Conventions:** Hậu tố `*Screen`, `*View`.<br>*Ví dụ:* `ProfileScreen`, `EkycCameraScreen`, `SkillPickerView`. |
| **05** | `CommunityView` | **Mô tả:** Diễn đàn sinh viên di động: đọc review địa điểm làm việc, lướt tin bài và gửi câu hỏi thắc mắc.<br>**Class Naming Conventions:** Hậu tố `*Screen`, `*PostItem`.<br>*Ví dụ:* `CommunityFeedScreen`, `PostDetailScreen`, `CommentItemWidget`. |
| **06** | `AuthView` | **Mô tả:** Luồng xác thực đăng nhập / đăng ký trên mobile: Đăng nhập mật khẩu, Đăng nhập 1-chạm Google Sign-In, và nhập mã xác thực OTP qua SMS.<br>**Class Naming Conventions:** Hậu tố `*Screen`.<br>*Ví dụ:* `LoginScreen`, `RegisterScreen`, `OtpVerificationScreen`. |
| **07** | `JobMatching` | **Mô tả:** State Controller quản lý danh sách việc làm tải về, tính toán khoảng cách GPS thực tế từ thiết bị tới địa điểm làm việc.<br>**Class Naming Conventions:** Hậu tố `*Controller` / `*Cubit` / `*Notifier`.<br>*Ví dụ:* `JobDiscoveryController`, `MatchingJobsNotifier`. |
| **08** | `ScheduleManagement` | **Mô tả:** State Controller quản lý dữ liệu lịch rảnh, lưu trữ offline cục bộ và đồng bộ tự động lên máy chủ khi có mạng.<br>**Class Naming Conventions:** Hậu tố `*Controller` / `*Bloc`.<br>*Ví dụ:* `ScheduleController`, `ScheduleState`. |
| **09** | `ApplicationOffer` | **Mô tả:** State Controller xử lý nộp đơn nhanh, cập nhật trạng thái đơn tức thì và lắng nghe sự kiện chấp thuận từ nhà tuyển dụng.<br>**Class Naming Conventions:** Hậu tố `*Controller` / `*Bloc`.<br>*Ví dụ:* `ApplicationController`, `OfferAcceptanceNotifier`. |
| **10** | `ProfileManagement` | **Mô tả:** State Controller quản lý luồng cập nhật thông tin cá nhân, chuẩn bị tệp ảnh nén trước khi upload.<br>**Class Naming Conventions:** Hậu tố `*Controller` / `*Bloc`.<br>*Ví dụ:* `ProfileController`, `EkycUploadNotifier`. |
| **11** | `AuthSession` | **Mô tả:** Quản lý vòng đời phiên xác thực trên di động: Lưu trữ token an toàn, tự động refresh token ngầm và điều hướng màn hình khởi động.<br>**Class Naming Conventions:** Hậu tố `*Controller` / `*Service`.<br>*Ví dụ:* `AuthController`, `SessionManager`. |
| **12** | `CommunityReport` | **Mô tả:** Xử lý tương tác bài viết cộng đồng và gửi yêu cầu tố cáo vi phạm nội dung lên hệ thống kiểm duyệt.<br>**Class Naming Conventions:** Hậu tố `*Controller`.<br>*Ví dụ:* `CommunityController`, `ReportSubmissionNotifier`. |
| **13** | `RealtimeNotification` | **Mô tả:** Điều phối nhận thông báo từ 2 kênh: SignalR khi ứng dụng đang mở (Foreground) và Firebase Cloud Messaging khi tắt ứng dụng (Background/Terminated).<br>**Class Naming Conventions:** Hậu tố `*Service` / `*Manager`.<br>*Ví dụ:* `NotificationManager`, `PushNotificationHandler`. |
| **14** | `RestClient` | **Mô tả:** Client HTTP sử dụng thư viện `Dio` của Flutter với Interceptor tự động gán Bearer Token và quản lý Retry Policy.<br>**Class Naming Conventions:** Hậu tố `*ApiClient` / `*DioService`.<br>*Ví dụ:* `DioApiClient`, `ApiException`. |
| **15** | `LocationService` | **Mô tả:** Giao tiếp với dịch vụ định vị GPS Native của hệ điều hành Android/iOS thông qua plugin `geolocator`.<br>**Class Naming Conventions:** Hậu tố `*LocationService`.<br>*Ví dụ:* `DeviceLocationService`, `GpsCoordinate`. |
| **16** | `SignalRClient` | **Mô tả:** Thư viện kết nối Socket thời gian thực dành cho Flutter, duy trì kết nối bền bỉ với `NotificationHub` của Backend.<br>**Class Naming Conventions:** Hậu tố `*HubClient`.<br>*Ví dụ:* `FlutterSignalRClient`. |
| **17** | `FcmService` | **Mô tả:** Dịch vụ tích hợp Firebase Cloud Messaging (FCM), đăng ký thiết bị và hiển thị Heads-up notification trên thanh thông báo điện thoại.<br>**Class Naming Conventions:** Hậu tố `*FcmService`.<br>*Ví dụ:* `FirebaseNotificationService`. |
| **18** | `MediaStorage` | **Mô tả:** Giao tiếp với camera và thư viện ảnh thiết bị qua `image_picker`, thực hiện nén ảnh (`flutter_image_compress`) trước khi gửi lên API.<br>**Class Naming Conventions:** Hậu tố `*PickerService` / `*MediaHelper`.<br>*Ví dụ:* `CameraPickerService`, `ImageCompressionUtil`. |
| **19** | `SecureStorage` | **Mô tả:** Lưu trữ an toàn JWT Token và mật khẩu mã hóa trong Android KeyStore và iOS Keychain qua `flutter_secure_storage`.<br>**Class Naming Conventions:** Hậu tố `*SecureStorage`.<br>*Ví dụ:* `AppSecureStorage`, `TokenStorageManager`. |

---

## 5. Bảng Tổng Hợp Quy Chuẩn Đặt Tên Toàn Hệ Thống (Global Naming Conventions)

Nhằm đảm bảo tính đồng nhất tuyệt đối giữa các sơ đồ kiến trúc và mã nguồn thực tế của dự án, toàn bộ hệ thống tuân theo bảng quy ước sau:

| Thành phần kiến trúc | Quy tắc đặt tên (Naming Rule) | Ví dụ cụ thể |
|:---------------------|:------------------------------|:-------------|
| **C# Entity (Domain)** | PascalCase, danh từ số ít | `Job`, `JobTimeSlot`, `Application`, `User`, `Recruiter` |
| **C# Value Object** | PascalCase, định danh giá trị bất biến | `GeoLocation`, `SalaryRange`, `WorkShiftTime` |
| **C# CQRS Command** | PascalCase, động từ hành động + `Command` | `CreateJobPostingCommand`, `ApplyForShiftCommand` |
| **C# CQRS Query** | PascalCase, động từ truy vấn + `Query` | `GetJobsListQuery`, `GetMatchingJobsQuery` |
| **C# CQRS Handler** | Tên Command/Query + `Handler` | `CreateJobPostingHandler`, `GetJobsListHandler` |
| **C# DTO (Application)** | PascalCase, danh từ + `Dto` (Positional Record) | `JobSummaryDto`, `ApplicationDto`, `PackageDto` |
| **C# Repository Interface** | Tiền tố `I` + tên Aggregate + `Repository` | `IJobRepository`, `IApplicationRepository` |
| **C# Repository Implementation** | Tên Aggregate + `Repository` | `JobRepository`, `ApplicationRepository` |
| **C# Controller (API)** | Tên module số nhiều + `Controller` | `JobsController`, `ApplicationsController` |
| **React Component** | PascalCase, danh từ mô tả giao diện | `JobCard.tsx`, `JobForm.tsx`, `Schedule.tsx` |
| **React Hook** | Tiền tố `use` + camelCase | `useStore`, `useJobsSearch`, `useSignalR` |
| **Flutter Widget/Screen** | PascalCase + hậu tố `Screen` / `Widget` | `JobDiscoveryScreen`, `JobCardWidget` |
| **Flutter Controller/Cubit** | PascalCase + hậu tố `Controller` / `Cubit` | `JobDiscoveryController`, `ScheduleCubit` |
| **Python eKYC Router/Service** | snake_case theo chuẩn PEP 8 | `ekyc_router.py`, `ocr_service.py`, `face_matching.py` |
