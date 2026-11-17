# Báo cáo Review & Danh sách Chỉnh sửa SDD (Report 4 – Software Design Specification)

**Tài liệu đối chiếu:**
1. **SDD hiện tại**: `CampusJob_–_Report_4_–_Software_Design_Document.pdf` (68 trang, đang tham chiếu snapshot DB `CampusJobDB_Shift_Offers_12h_Confirmed_v4(1).sql` ngày 11/10/2026).
2. **SRS chuẩn mới nhất**: [Report3_Software Requirement Specification_v6.pdf](file:///F:/ProjectCampusJob/Project%20Document/Report3_Software%20Requirement%20Specification_v6.pdf) (136 trang, cập nhật đến 15/11/2026).
3. **Source Code thực tế**: `CampusJob_Backend`, `CampusJob_FrontEnd_Web`, `CampusJob_eKYC` (branch `duykhanh`).

---

## Tóm tắt các nhóm sai lệch nghiêm trọng nhất

| # | Nhóm vấn đề | Hiện trạng trong SDD (68 trang) | Thực tế Code & SRS v6 | Mức độ |
|---|---|---|---|---|
| 1 | **Database Schema (Mục I.3)** | 41 bảng theo SQL v4 cũ (11/10/2026); còn `job_required_skills`; thiếu 5 bảng mới; thiếu hàng loạt cột ở `users`, `recruiter`, `jobseeker_preferences`, `jobs`, `applications`, `package`, `notification_outbox`, `moderation_rules`, `system_logs`, `backup_records`, `restore_history`. | **45 bảng** (đã xóa `job_required_skills`, thêm 5 bảng mới). | **Rất cao** |
| 2 | **Matching & Lịch 24h / Ca đêm (Mục IV.1–IV.2)** | Chỉ có 3 trọng số (`distance`, `salary`, `category`); khẳng định *"API rejects cross-midnight ranges 22:00–06:00"* và `CHECK (start_time < end_time)`. | Đã có **4 trọng số** (thêm `weight_schedule`), phân nhánh **3 Job Types** (`SpecificShift`, `RecurringParttime`, `ProjectDeadline`), hỗ trợ **Remote (`is_remote`)**, lưới lịch **24h (`00:00–24:00`)** & **ca qua đêm** (`start_time <> end_time`). | **Rất cao** |
| 3 | **Bỏ SMS OTP & eKYC Face Matching** | Vẫn mô tả `SpeedSmsService`, eKYC OCR/Face Matching với Python FastAPI (`CampusJob_eKYC`), dù DB đã bỏ `phone_verified_at` và `face_match_score`. | Đã bỏ SMS OTP; xác thực Recruiter dùng **CCCD đơn giản (Phương án A: quét QR / nhập thông tin, không lưu ảnh & không Face Matching)**. | **Cao** |
| 4 | **Dịch vụ bản đồ & Giới hạn CV** | Mục I.1 & III ghi **Google Maps Platform**; Mục III ghi **CV PDF ≤ 10 MB**. | Dùng **TrackAsia v2 + MapLibre GL**; giới hạn CV trong `UploadCvValidator` và SRS v6 là **≤ 5 MB** (`5 * 1024 * 1024`). | **Cao** |
| 5 | **Background Workers & Project Structure** | Nhắc `Quartz/Hangfire`, tách project `CampusJob.Worker`, chỉ liệt kê 6 worker ở Mục III.3.3. | Chỉ có **4 `.csproj`** (`API`, `Application`, `Domain`, `Infrastructure`); dùng **`BackgroundService`** (`AddHostedService`), có **15 worker** đã đăng ký trong DI. | **Cao** |
| 6 | **Mục lục, Change Log & Bảng trống** | Mục lục còn placeholder (`3.1 table_name1`, `<Feature/Function Name1>`); Change Log trang 3 trống; bảng Web Frontend Package Descriptions (trang 16–17) trống toàn bộ. | Cần điền đầy đủ trước khi nộp Report 4. | **Trung bình** |

---

## 0. Bìa, Mục lục (TOC) & Change Log (Trang 1–3)

### Cần sửa:
1. **Mục lục (Trang 1–2)**:
   - Thay toàn bộ placeholder mẫu của template:
     - `3.1 table_name1` ... `3.3 table_name3` → liệt kê đúng 45 bảng (`3.1 roles` ... `3.45 restore_history`).
     - `<Feature/Function Name1>`, `<Sequence Diagram Name1>` → đổi thành tên 3 cụm chức năng thực tế trong Phần II (`1. Job Application and Offer Confirmation`, `2. Posting Package Payment and Quota Management`, `3. Asynchronous AI Candidate Screening`).
   - Cập nhật lại số trang toàn bộ TOC (hiện đang dừng ở trang 8).
2. **Change Log (Trang 3)**:
   - Bảng Change Log hiện đang trắng hoàn toàn. Cần thêm ít nhất 2 dòng lịch sử (bản khởi tạo Oct 2026 và bản đồng bộ SRS v6 / Code Nov 2026).

---

## Phần I.1. Software Architecture (Trang 4–7)

### Cần sửa trong sơ đồ `CAMPUSJOB - SYSTEM OVERALL DESIGN v4` & văn bản mô tả:
1. **External Services — Bản đồ**:
   - **Hiện tại (SDD tr.4–6)**: Ghi `Google Maps Platform`.
   - **Sửa thành**: **`TrackAsia v2 (Geocoding) & MapLibre GL (Client Map)`** (khớp SRS v6 Mục I.4.1 #6, Mục I.5.2 API-02 và `TrackAsiaLocationService.cs`).
2. **External Services / Microservice — eKYC & SMS**:
   - **Hiện tại (SDD tr.4–7)**: Vẫn coi `CampusJob_eKYC` (OCR ảnh + DeepFace Face Matching) và SMS OTP là luồng hoạt động chính.
   - **Sửa thành**: Ghi rõ đã tinh gọn bỏ SMS OTP (`SpeedSmsSender` không còn dùng trong luồng đăng ký/xác thực chính, `phone_verified_at` đã bỏ) và bỏ Face Matching sinh trắc học (`face_match_score` đã bỏ); xác thực Recruiter sử dụng **xác thực CCCD đơn giản (QR/khai báo thông tin, kiểm tra cấu trúc 12 số & mã hóa/băm bảo mật)** ngay trong `VerifyRecruiterEkycHandler`. *(Lưu ý: nếu vẫn giữ `CampusJob_eKYC` trong repo như thành phần legacy/optional thì ghi rõ trạng thái `Deprecated / Not used in active flow`).*
3. **External Services — FCM**:
   - Ghi chú rõ trong kiến trúc: `Firebase Cloud Messaging (FCM)` là kênh đẩy thông báo thiết bị được thiết kế cho Mobile (`API-04`), nhưng trong bản phát hành backend hiện tại `FirebasePushSender` đang ở trạng thái **placeholder/stub** (trả về `Task.CompletedTask`), thông báo thời gian thực hiện đi qua **SignalR (`NotificationHub`)** và **Email (`Resend` / `SMTP`)**.

---

## Phần I.2. Package Diagrams (Trang 7–17)

### 1. Backend Package Diagram (Trang 7–15)
- **Trang 7 (Sơ đồ)**:
  - Khối `CampusJob_eKYC (FastAPI) Microservice` (`PaddleOCR / VietOCR`, `DeepFace ArcFace`): đánh dấu **Deprecated / Removed from active verification flow** hoặc gỡ khỏi sơ đồ chính nếu không còn triển khai eKYC sinh trắc học.
  - Bổ sung thư mục thực tế còn thiếu trong `CampusJob.Infrastructure` và `CampusJob.Application`:
    - `CampusJob.Infrastructure`: hiện có `BackgroundJobs`, `Backup`, `Caching`, `Common`, `Integrations`, `Logging`, `Persistence`, `Restore`, `Security`.
    - `CampusJob.Application/Features`: hiện có `Account`, `AIModerationPolicies`, `AIScreening`, `Analytics`, `Applications`, `Authentication`, `BackupAndRestore`, `CandidateEvaluations`, `Categories`, `Community`, `Identity`, `Jobs`, `JobSeekers`, `Locations`, `Matching`, `Moderation`, `Notifications`, `Offers`, `Packages`, `Payments`, `Preferences`, `Recruiters`, `Report`, `Reviews`, `SavedJobs`, `Schedules`, `Shifts`, `SystemLog`, `Users`.
- **Trang 10 (`Offers` package)**:
  - **Hiện tại**: Ghi *"tạo mã check-in"* (QR check-in).
  - **Sửa**: Bỏ *"tạo mã check-in"* (SRS v6 và `OffersController` / `CampusJob.Application.Features.Offers` chỉ quản lý Offer Inbox, Offer Detail, `OfferDeadlinePolicy`, `OfferImpactCalculator`, `RespondToJobOfferHandler`, `ExpireJobOfferHandler` — không có tính năng QR check-in ở Backend).
- **Trang 14 (`BackgroundJobs` package)**:
  - **Hiện tại**: Ghi dùng `Quartz/Hangfire`, nêu tên `OutboxNotificationWorker`, `JobExpirationCheckWorker`.
  - **Sửa thành**: Dùng **`ASP.NET Core BackgroundService` (`IHostedService`)** đăng ký trong `CampusJob.Infrastructure/DependencyInjection.cs` (không dùng Quartz hay Hangfire). Đổi tên class cho đúng với code:
    - `NotificationOutboxWorker` (không phải `OutboxNotificationWorker`)
    - `JobExpirationWorker` (không phải `JobExpirationCheckWorker`)
    - `OfferExpirationWorker`, `AIScreeningWorker`, `AIModerationWorker`, `FeaturedJobScoringWorker`, `PaymentExpirationWorker`, `DatabaseBackupWorker`, `DatabaseRestoreWorker`, `AnalyticsAggregationWorker`, `HighMatchAlertScannerWorker`, `UnverifiedAccountPrunerWorker`, `ExpiredTokenSweeperWorker`, `AnomalySpamDetectionWorker`, `WorkExperienceEvidenceCleanupWorker`.
- **Trang 15 (`Integrations.*`)**:
  - `Integrations.ResendSms`: Đổi thành `Integrations.Resend` & `Integrations.Smtp` (`ResendEmailSender`, `SmtpEmailSender`). Ghi chú `Integrations.SpeedSms` (`SpeedSmsSender`) đã ngưng sử dụng do bỏ SMS OTP.
  - `Integrations.Ekyc`: Cập nhật rằng luồng hiện tại dùng `VerifyRecruiterEkycHandler` (xác thực CCCD đơn giản bằng QR/nhập liệu + `CccdSecurityService`), không gọi DeepFace Face Matching.

### 2. Web Frontend Package Diagram (Trang 15–17)
- **Trang 15 (Đánh số mục)**:
  - **Hiện tại**: Ghi `3.1 Web Frontend Package Diagram - React` (bị trùng số `3.1` với `3.1 Backend Package Diagram` ở trang 7).
  - **Sửa thành**: `3.2 Web Frontend Package Diagram - React`.
- **Trang 16–17 (Bảng mô tả Package bị TRỐNG hoàn toàn)**:
  - Hiện toàn bộ cột Description đang để trống. Cần điền đầy đủ theo cấu trúc thực tế của `CampusJob_FrontEnd_Web/src` (`api`, `components`, `data`, `pages`, `services`, `utils`):

| Package (theo sơ đồ / thực tế) | Mô tả đề xuất (điền vào bảng trang 16–17) |
|---|---|
| `pages` (`JobSeekerPortal`, `RecruiterPortal`, `ManagerPortal`, `AdminPortal`, `CommunityView`, `AuthSharedView`) | Chứa các trang giao diện theo vai trò: Job Seeker (tìm việc, matching, lịch rảnh/bận 24h, Offer Inbox, hồ sơ & kinh nghiệm), Recruiter (đăng tin 3 loại việc, quản lý ứng viên & lọc AI, gói đăng tin & thanh toán, xác thực CCCD), Manager (kiểm duyệt tin/cộng đồng/đánh giá, xử lý báo cáo), System Admin (quản lý user, quy tắc AI, backup/restore, system logs, broadcast), cùng trang Cộng đồng và Auth dùng chung. |
| `services` & `api` (`RestClient`, `AuthSession`, `SignalRClient`) | Tầng giao tiếp HTTP (`axios`/fetch client kèm JWT Access Token & Cookie Refresh Token `__Host-cjs_rt`), quản lý phiên đăng nhập/Google OAuth, và kết nối WebSocket thời gian thực tới SignalR `/hubs/notifications`. |
| `components` (`ScheduleAndPreference`, `JobMatching`, `RecruitmentOffer`, `PackagePayment`, `ModerationAdmin`, `RealtimeNotification`) | Các UI component tái sử dụng: lưới lịch 24h & modal thêm ca đêm (`CYCLE_HOURS`), bộ lọc & thẻ gợi ý Match Score (%), modal xác nhận Offer 12h & cảnh báo xung đột, luồng checkout PayOS, bảng kiểm duyệt Manager/Admin, và chuông thông báo realtime. |
| `utils` & `data` (`TrackAsiaLocation`, `CloudinaryViewer`, `PayOSCheckout`, `TokenCsrfStore`) | Tiện ích xử lý dữ liệu địa giới hành chính 34 tỉnh/3.321 xã phường, bản đồ MapLibre GL + LocationPickerModal, xem trước CV/ảnh Cloudinary, format tiền tệ/giờ qua đêm, và lưu trữ trạng thái phiên phía client. |

---

## Phần I.3. Database Design (Trang 18–33)

> [!IMPORTANT]
> SDD hiện tại đang bám theo file SQL cũ `CampusJobDB_Shift_Offers_12h_Confirmed_v4(1).sql` (41 bảng, ngày 11/10/2026). Cần đồng bộ lên **45 bảng** khớp 100% với `SchemaModelConfiguration.cs`, 3 file configuration riêng (`JobSeekerWorkExperienceConfiguration.cs`, `WorkExperienceEvidenceConfiguration.cs`, `DailyAnalyticsSnapshotConfiguration.cs`) và SRS v6.

### A. Danh sách bảng cần XÓA & THÊM MỚI
1. **XÓA mục `3.18 job_required_skills` (SDD tr.23–24)**:
   - Bảng này đã bị xóa khỏi DB (migration `DropJobRequiredSkills`) và đã loại bỏ khỏi SRS v6. Yêu cầu kỹ năng hiện lưu dạng văn bản tự do trong `jobs.requirements`.
2. **THÊM MỚI 5 bảng** (đánh số lại từ `3.1` đến `3.45` khớp SRS v6 Mục I.3.2):
   - **`jobseeker_work_experiences`** (SRS v6: `3.2.12`):
     - Attributes: `id (PK)`, `jobseeker_id (FK)`, `role`, `organization`, `employment_type`, `start_date`, `end_date`, `is_current`, `recurring_shift`, `description`, `created_at_utc`, `updated_at_utc`, `version`.
     - Constraints: `FK jobseeker_id -> jobseeker.id ON DELETE CASCADE`; `CHECK ck_work_experience_period ((is_current = 1 AND end_date IS NULL) OR (is_current = 0 AND end_date IS NOT NULL AND end_date >= start_date))`; `INDEX ix_work_experience_owner_order (jobseeker_id, is_current, start_date, id)`.
     - Enum: `employment_type`: `FULL_TIME | PART_TIME | INTERNSHIP | VOLUNTEER | OTHER`.
   - **`jobseeker_work_experience_evidence`** (SRS v6: `3.2.13`):
     - Attributes: `id (PK)`, `work_experience_id (FK)`, `storage_reference`, `original_file_name`, `content_type`, `uploaded_at_utc`.
     - Constraints: `FK work_experience_id -> jobseeker_work_experiences.id ON DELETE CASCADE`.
   - **`work_experience_evidence_cleanup`** (SRS v6: `3.2.14`):
     - Attributes: `id (PK)`, `owner_id`, `work_experience_id`, `storage_reference`, `attempts`, `next_attempt_at_utc`.
     - Constraints: `INDEX ix_experience_cleanup_due (next_attempt_at_utc)`.
   - **`job_recurring_shifts`** (SRS v6: `3.2.21`):
     - Attributes: `id (PK)`, `job_id (FK)`, `shift_name`, `days_of_week`, `start_time`, `end_time`, `start_date`, `end_date`, `vacancies`, `created_at_utc`.
     - Constraints: `FK job_id -> jobs.id ON DELETE CASCADE`; `INDEX idx_recurring_shifts_job_id (job_id)`. `days_of_week` lưu JSON array số thứ ISO (VD `"[1, 3, 5]"`).
   - **`daily_analytics_snapshots`** (SRS v6: `3.2.42`):
     - Attributes: `stats_date (PK)`, `jobs_created`, `reports_created`, `calculated_at_utc`.

### B. Danh sách bảng cần CẬP NHẬT cột / kiểu / ràng buộc

| Bảng (Mục trong SDD) | Sai lệch trong SDD hiện tại | Cách sửa chuẩn theo `SchemaModelConfiguration.cs` & SRS v6 |
|---|---|---|
| **`users`** (`3.2`, tr.18–19) | Thiếu `google_subject`; ghi `password_hash NOT NULL`. | Thêm `google_subject (UNIQUE, nullable)`; sửa `password_hash` thành **nullable** (hỗ trợ Google OAuth); đảm bảo **không có** `phone_verified_at`. |
| **`recruiter`** (`3.6`, tr.19–20) | Chỉ có tới `is_verified`, thiếu các cột xác thực CCCD. | Bổ sung 7 cột: `citizen_id_hash (UNIQUE)`, `citizen_id_masked`, `citizen_id_encrypted`, `verified_full_name`, `cccd_expiry_date`, `verified_at`, `privacy_consent_at`. (**Không có** `face_match_score`). |
| **`jobseeker_preferences`** (`3.10`, tr.21) | Thiếu `weight_schedule`. | Thêm **`weight_schedule`** (`decimal(3,2)`, default `1.00`) vào cùng `weight_distance`, `weight_salary`, `weight_category`. |
| **`jobs`** (`3.16`, tr.22–23) | Thiếu tới 11 cột quan trọng của bản v6. | Bổ sung: `cover_image_url`, `job_type` (`SPECIFIC_SHIFT \| RECURRING_PARTTIME \| PROJECT_DEADLINE`), `vacancies`, `deadline`, `is_remote`, `salary_type` (`HOURLY \| SHIFT \| DAILY \| MONTHLY \| PROJECT`), `version`, `view_count`, `featured_score`, `featured_score_updated_at`, `ai_moderation_result_json`. |
| **`job_time_slots`** (`3.17`, tr.23) | Ghi `CHECK (start_time < end_time)`. | Sửa thành **`CHECK (start_time <> end_time)`** (`chk_shift_time` trong `SchemaModelConfiguration.cs` dòng 304) để hỗ trợ ca qua đêm. *(Lưu ý: bảng `time_slots` cho lưới 24h vẫn giữ `chk_time_slots_0: start_time < end_time`).* |
| **`applications`** (`3.20`, tr.24–25) | Ghi `job_time_slot_id NOT NULL`; thiếu `job_recurring_shift_id`. | Sửa `job_time_slot_id` thành **NULLABLE**; thêm **`job_recurring_shift_id (FK, NULLABLE)`** (`fk_app_recurring_shift -> job_recurring_shifts.id ON DELETE SET NULL`). |
| **`package`** (`3.26`, tr.27–28) | Ghi `duration_days` và `UNIQUE (name)`. | Đổi `duration_days` → **`description`**; bỏ `UNIQUE (name)`. |
| **`recruiter_package_purchase`** (`3.27`, tr.28) | Kiểm tra enum `payment_status`. | Đảm bảo enum chuẩn: `PENDING \| PAID \| CANCELLED \| FAILED` (không dùng `COMPLETED`). |
| **`recruiter_quota_ledger`** (`3.30`, tr.29) | Kiểm tra enum `reason`. | Đảm bảo đủ enum: `reason: PACKAGE_PURCHASE \| JOB_POSTED \| PACKAGE_EXPIRED`. |
| **`posts`** (`3.31`, tr.29) | Thiếu các cột kiểm duyệt AI. | Bổ sung `moderation_status` (`NOT_ANALYZED \| PASSED \| FLAGGED \| PENDING_REVIEW \| HIDDEN`), `ai_confidence_score`, `ai_moderation_result_json`. |
| **`notification`** (`3.35`, tr.30–31) | Thiếu cột truy vết idempotency. | Bổ sung `source_event_key (UNIQUE)`, `source_event_type`, `source_application_id`. |
| **`notification_outbox`** (`3.36`, tr.31) | Thiếu cột lease & delivery checkpoints. | Đảm bảo đủ: `event_key (UNIQUE)`, `event_type`, `recipient_user_id`, `application_id`, `notification_id`, `payload_version`, `notification_type`, `title`, `content`, `claim_token`, `claimed_until`, `realtime_delivered_at`, `email_delivered_at`, `payload`, `delivery_status` (`PENDING \| PROCESSING \| SENT \| FAILED`), `attempt_count`, `next_attempt_at`, `delivered_at`, `last_error`, `created_at`. |
| **`moderation_rules`** (`3.37`, tr.31) | Thiếu `rule_scope`, `confidence_threshold`, `moderation_action`. | Cập nhật đúng cột trong `SchemaModelConfiguration.cs`: `id`, `rule_name`, `rule_scope` (`JOB \| POST \| COMMENT \| REVIEW \| ALL`), `pattern`, `confidence_threshold`, `moderation_action` (`FLAG \| HIDE \| PENDING_REVIEW`), `is_active`, `created_at`, `updated_at`. |
| **`system_logs`** (`3.39`, tr.32) | Thiếu nhiều cột request/trace. | Bổ sung: `actor_user_id`, `actor_display_name`, `event_type`, `category` (`AUTHENTICATION \| DATA_CHANGE \| SYSTEM \| SECURITY`), `level` (`INFORMATION \| WARNING \| ERROR \| CRITICAL`), `message`, `source`, `trace_id`, `request_method`, `request_path`, `status_code`, `duration_milliseconds`, `details_json`, `created_at`. |
| **`backup_records`** (`3.40`, tr.32–33) | Thiếu cột lease/checksum/retry. | Bổ sung: `requested_by_user_id`, `reason`, `started_at`, `completed_at`, `storage_key`, `size_bytes`, `sha256`, `error_message`, `execution_token`, `lease_until`, `attempt_count`; thêm status `QUEUED` (`QUEUED \| CREATING \| COMPLETED \| FAILED \| DELETED`). |
| **`restore_history`** (`3.41`, tr.33) | Thiếu cột target/reason/timestamps. | Bổ sung: `requested_by_user_id`, `reason`, `requested_at`, `started_at`, `completed_at`, `target_database`, `error_message`; status `QUEUED \| RUNNING \| COMPLETED \| FAILED`. |

---

## Phần II. Detailed Code Design (Trang 33–44)

### Cần sửa tên Class / Handler cho khớp 100% Source Code:
1. **Cụm 1: Job Application and Offer Confirmation (Trang 34–38)**:
   - SDD đang ghi `ConfirmJobOfferHandler`.
   - **Sửa thành**: **`RespondToJobOfferHandler`** (`ConfirmAsync`, `DeclineAsync`), phối hợp cùng `OfferDeadlinePolicy`, `OfferImpactCalculator`, `OffersController`, `ApplicationsController`, `ApplyForShiftHandler`, `SendJobOfferHandler`.
   - Cập nhật Sequence Diagram / mô tả luồng: `ApplyForShiftHandler` hỗ trợ 3 loại việc (`job_time_slot_id` cho `SpecificShift`, `job_recurring_shift_id` cho `RecurringParttime`, cả 2 `NULL` cho `ProjectDeadline`).
2. **Cụm 3: Asynchronous AI Candidate Screening (Trang 41–44)**:
   - SDD đang ghi `EvaluateApplicationHandler` và `GetCandidatesByCriteriaHandler`.
   - **Sửa thành**:
     - Worker & Handler xử lý nền: **`AIScreeningWorker`** → **`ProcessAiScreeningTasksHandler`** + **`CandidateEvaluationInputBuilder`** → **`GeminiCandidateEvaluationClient`** (`ICandidateEvaluationClient`) + **`CloudinaryCandidateDocumentReader`** (`ICandidateDocumentReader`).
     - Đồng bộ giới hạn ảnh portfolio đính kèm khi chấm AI: tối đa 3 ảnh (`SRS v6` Mục III.5.1).

---

## Phần III. Design for Non-Functional Requirements (Trang 44–57)

1. **Tham chiếu SQL cũ (Trang 44)**:
   - Xóa dòng tham chiếu `CampusJobDB_Shift_Offers_12h_Confirmed_v4(1).sql (41 tables; 11 October 2026)`, thay bằng **`45 tables` theo EF Core Migrations mới nhất**.
2. **Bản đồ (Trang 44, 59)**:
   - Đổi `Google Maps` → **`TrackAsia v2 (Geocoding) & MapLibre GL`**.
3. **Giới hạn kích thước file CV (Trang 49)**:
   - **Hiện tại**: Ghi `CV PDF ≤ 10 MB`.
   - **Sửa thành**: **`CV PDF ≤ 5 MB`** (khớp `UploadCvValidator.MaxFileBytes = 5 * 1024 * 1024` trong code và SRS v6 Mục III.3.3).
4. **Cấu trúc Deployment / Worker Project (Trang 52, 55)**:
   - **Hiện tại**: Mô tả `CampusJob.Worker` như một project độc lập riêng biệt.
   - **Sửa thành**: Hệ thống backend gồm 4 project (`CampusJob.API`, `CampusJob.Application`, `CampusJob.Domain`, `CampusJob.Infrastructure`). Toàn bộ 15 `BackgroundService` workers được đăng ký qua `AddHostedService<...>()` trong `CampusJob.Infrastructure/DependencyInjection.cs` và chạy trực tiếp trong host **`CampusJob.API`**.
5. **Mục `3.3 Background Workers, Outbox and Notifications` (Trang 53)**:
   - **Hiện tại**: Chỉ liệt kê 6 worker cũ.
   - **Sửa thành**: Liệt kê đầy đủ **15 `BackgroundService` workers** đang chạy thực tế trong code (khớp SRS v6 Mục I.5.3 & III.5):
     1. `AIScreeningWorker` (`JOB-01`)
     2. `OfferExpirationWorker` (`JOB-02`)
     3. `NotificationOutboxWorker` (`JOB-03`)
     4. `JobExpirationWorker` (`JOB-04`)
     5. `AIModerationWorker` (`JOB-05`)
     6. `DatabaseBackupWorker` (`JOB-06`)
     7. `UnverifiedAccountPrunerWorker` (`JOB-07`)
     8. `ExpiredTokenSweeperWorker` (`JOB-08`)
     9. `AnomalySpamDetectionWorker` (`JOB-09`)
     10. `DatabaseRestoreWorker` (`JOB-10`)
     11. `AnalyticsAggregationWorker` (`JOB-11`)
     12. `FeaturedJobScoringWorker` (`JOB-12`)
     13. `PaymentExpirationWorker` (`JOB-13`)
     14. `WorkExperienceEvidenceCleanupWorker` (`JOB-14`)
     15. `HighMatchAlertScannerWorker` (`NS-07`)
   - Ghi chú rõ: `FirebasePushSender` (`IPushSender`) hiện đang là placeholder (no-op); thông báo thực tế giao qua SignalR (`NotificationHub`) và Email (`ResendEmailSender` / `SmtpEmailSender`).

---

## Phần IV. Other Design Specifications (Trang 58–68)

### 1. Job Recommendation Algorithm Design (Trang 58–59) — CẦN VIẾT LẠI
- **Sửa tên lớp**: Đổi `GetJobRecommendationsHandler` thành **`GetMatchingJobsHandler`** & **`MatchingCoordinator`** (`IMatchingCoordinator`).
- **Sửa công thức Match Score (từ 3 trọng số → 4 trọng số)**:
  - **Hiện tại (SDD)**: Chỉ cộng `weight_distance + weight_salary + weight_category`, thiếu `weight_schedule`.
  - **Sửa chuẩn theo Code & SRS v6 (Mục III.6.1)**:
    $$\text{MatchScore (\%)} = 100 \times \frac{W_{\text{schedule}} S_{\text{schedule}} + W_{\text{distance}} S_{\text{distance}} + W_{\text{salary}} S_{\text{salary}} + W_{\text{category}} S_{\text{category}}}{W_{\text{schedule}} + W_{\text{distance}} + W_{\text{salary}} + W_{\text{category}}}$$
- **Bổ sung xử lý Remote Jobs (`is_remote = true`)**:
  - Bỏ qua bộ lọc bán kính `max_distance_km` (GPS distance filter bypassed).
  - Gán `distance = 0.0 km`, $S_{\text{distance}} = 1.0$, $W_{\text{distance}} = 0.0$ khi tính điểm (khớp SRS v6 Mục III.6.1, BR-14, BR-15).
- **Bổ sung phân nhánh 3 Job Types**:
  - `SpecificShift`: Đánh giá từng `job_time_slot`, loại tin nếu 100% ca bị trùng lịch bận / `CONFIRMED`; $S_{\text{schedule}}$ là tỷ lệ ca không trùng.
  - `RecurringParttime`: Đánh giá `job_recurring_shifts` (`DaysOfWeek` JSON + `[StartTime, EndTime]`, hỗ trợ ca qua đêm); yêu cầu ít nhất 1 ca còn chỗ (`AvailableVacancies > 0`) mà ứng viên rảnh toàn bộ các thứ trong tuần đó ($S_{\text{schedule}} = 1.0$).
  - `ProjectDeadline`: Bỏ qua kiểm tra trùng lịch ($S_{\text{schedule}} = 1.0$).

### 2. Schedule Matching and Conflict Detection Design (Trang 59–62) — CẦN VIẾT LẠI MỤC 2.3 & 2.4
- **Lưới lịch 24h**: Cập nhật từ 16 khung giờ lên trọn vẹn **24 khung giờ (`00:00–24:00`)**, sắp xếp theo chu kỳ làm việc tự nhiên (`CYCLE_HOURS`: `06:00–23:00`, `00:00–05:00`).
- **Xóa bỏ khẳng định lỗi thời ở Mục 2.3 & 2.4 (Trang 60–61)**:
  - **Hiện tại (SDD)**: Ghi *"The current schema has CHECK (start_time < end_time)... API rejects cross-midnight ranges 22:00–06:00"*.
  - **Sửa thành**: Đã hỗ trợ đầy đủ **ca đêm (`22:00–06:00`) và ca qua đêm (cross-midnight)** trên cả UI (Modal 2 bước, quick toggle `🌙 Đêm`, preset `🌌 Ca đêm T2–T6`), `job_time_slots` (`CHECK (start_time <> end_time)`), `job_recurring_shifts`, `jobseeker_specific_busy_dates` và bộ kiểm tra xung đột lịch trong `MatchingCoordinator` / `ApplyForShiftHandler` / `OfferImpactCalculator`.

### 3. Posting Quota Allocation (Mục 5.3, Trang 65)
- **Hiện tại**: Nhắc tới `package.duration_days`.
- **Sửa thành**: Bỏ `package.duration_days` (cột này đã đổi thành `description` trong bảng `package` và SRS v6).

### 4. FCM and Email Notification (Mục 6.4, Trang 67)
- Ghi chú rõ: `FirebasePushSender` trong backend hiện tại là **placeholder** (chưa gửi FCM thật); kênh thông báo đang hoạt động thực tế là **In-app (`notification` + SignalR `NotificationHub`)** và **Email (`Resend` / `SMTP`)** qua `NotificationOutboxWorker`.
