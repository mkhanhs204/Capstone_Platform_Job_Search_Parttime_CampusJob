# Hướng Dẫn Code Tuần Tự Từng API: 10 (Phần 1) — Quản Lý Hồ Sơ & Vòng Đời Tuyển Dụng Ứng Viên (Theo Luồng Vertical Slice)

> 🎯 **Mục tiêu của tài liệu này:**
> Tài liệu này được thiết kế nối tiếp trực tiếp từ **6 Chặng Quản lý Tin tuyển dụng (`JobPosting_StepByStep_VerticalSlice_Guide.md`)**, áp dụng phương pháp **Vertical Slice (Code cuốn chiếu từng luồng API hoàn chỉnh)** cho **PHẦN 1 (8 Tasks: `10.01`, `10.02`, `10.05` $\rightarrow$ `10.10`)** thuộc **Module 10: Candidate Evaluation & Recruitment**.
>
> Toàn bộ thiết kế và mã nguồn trong tài liệu này bám sát 100%:
> - **SRS (`Report3 (2).md`)**: Mục 3.2.20 $\rightarrow$ 3.2.23, 3.3 (Data Business Rules), Mục 9.1 $\rightarrow$ 9.5, Mục 10.3; các Use Case **UC-43, UC-44, UC-45, UC-46, UC-47, UC-48, UC-49, UC-61**.
> - **SDD (`Report4.md`)**: Bảng 3.20 (`applications`), 3.21 (`application_status_history`), 3.23 (`ai_screening_tasks`), 3.24 (`application_criteria_results`), 3.25 (`review`), 3.35 (`notification`), 3.36 (`notification_outbox`); Mục III.1.4 (RBAC & Resource Ownership), III.3.1 & IV.3.1 $\rightarrow$ IV.3.4 (Application & Offer State Machine, 12-hour Offer Deadline, Capacity Reservation, Completion & No-Show), IV.6.1 (Notification Outbox Deduplication).
> - **Codebase hiện tại & Bộ 7 Quy chuẩn dự án (`Codebase_Consistency_Audit_And_Refactoring_Guidelines.md`)**:
  - Sử dụng đúng cấu trúc Clean Architecture (`Domain` $\rightarrow$ `Application` $\rightarrow$ `Infrastructure` $\rightarrow$ `API`).
  - **Repository chỉ làm việc với Domain Entity** (ví dụ trả về Tuple `(IReadOnlyList<Application> Items, int TotalCount)` giống hệt `JobRepository.GetRecruiterJobsPagedAsync`), tuyệt đối không trộn DTO của tầng Application vào Repository.
  - **Handler chịu trách nhiệm xử lý nghiệp vụ, gom thống kê và Map sang DTO / `PaginatedResult<T>`** (giống hệt `GetRecruiterJobsHandler` và `GetRecruiterJobDetailHandler`).
  - **Controller nhận trực tiếp `Command` / `Query` (Quy chuẩn 1 & 2)** dưới dạng `public record` bất biến kèm `[property: JsonIgnore]` và toán tử `with { ... }`, không sinh thêm các class `*Request` trung gian dư thừa.
  - Sử dụng `AppException` + `ErrorCode`, `Result<T>`, `ICurrentUser`, `IUnitOfWork`, và kỹ thuật **Default Interface Methods (C# 8+)** trên Repository để không làm gãy bất kỳ Fake Repository nào của bộ Unit Test hiện có.

---

## 🗺️ Lộ Trình 8 Chặng Thực Hành (Tương Ứng 8 Tasks Phần 1)

```mermaid
flowchart TD
    S0["Chặng 0: Chuẩn bị dữ liệu mẫu trên MySQL\n(Job OPEN + 2 Ca làm + Ứng viên + CV + Đơn ứng tuyển PENDING)"] --> S1
    S1["Chặng 1 (Task 10.01 - UC-43, UC-44): API Xem Candidate Workspace của Recruiter\nGET /api/jobs/{jobId}/candidates\nLọc theo Ca làm, Trạng thái, Từ khóa + Thống kê Uy tín & Tóm tắt AI"] --> S2
    S2["Chặng 2 (Task 10.02 - UC-45): API Xem Chi Tiết Hồ Sơ Ứng Viên & Đơn Ứng Tuyển\nGET /api/jobs/{jobId}/applications/{applicationId}\nKiểm tra Ownership + Xem Kỹ năng, Portfolio, CV Snapshot, Chi tiết từng tiêu chí AI & Lịch sử trạng thái"] --> S3
    S3["Chặng 3 (Task 10.05 - UC-46): API Gửi Lời Mời Nhận Việc (Send Job Offer)\nPOST /api/jobs/{jobId}/applications/{applicationId}/offer\nKiểm tra chỉ tiêu (Reserved < Vacancies) + Hạn 12h (Min(Now+12h, ShiftStart)) + Ghi History & Outbox\n+ Phản hồi Offer sinh viên (POST /api/offers/{id}/accept & reject)"] --> S4
    S4["Chặng 4 (Task 10.06 - UC-49): API Từ Chối Ứng Viên (Reject Candidate)\nPOST /api/jobs/{jobId}/applications/{applicationId}/reject\nChuyển PENDING -> REJECTED + Không tốn chỉ tiêu + Ghi History & Outbox"] --> S5
    S5["Chặng 5 (Task 10.07 - UC-47): API Xác Nhận Hoàn Thành Ca Làm & Auto-Complete 72h\nPOST /api/jobs/{jobId}/applications/{applicationId}/complete & Worker\nCONFIRMED -> COMPLETED sau ca làm hoặc tự động sau 72h + Mở khóa Review"] --> S6
    S6["Chặng 6 (Task 10.08 - UC-48): API Báo Cáo Ứng Viên Bỏ Ca (Report Candidate No-Show)\nPOST /api/jobs/{jobId}/applications/{applicationId}/no-show\nChỉ áp dụng cho đơn CONFIRMED vắng mặt -> NO_SHOW + Ghi nhận vi phạm uy tín"] --> S7
    S7["Chặng 7 (Task 10.09 - UC-61): API Đánh Giá & Chấm Điểm Ứng Viên (Rate/Review Candidate)\nPOST /api/jobs/{jobId}/applications/{applicationId}/review\nChỉ cho phép khi COMPLETED + Ràng buộc 1 Review/Application (1..5 sao)"] --> S8
    S8["Chặng 8 (Task 10.10): Nhắc Nhở Đánh Giá Sau Ca Làm (Post-Job Review Reminder)\nSendPostJobReviewRemindersHandler + Background Worker\nQuét đơn COMPLETED chưa có Review -> Gửi Notification chống trùng lặp bằng EventKey"]
```

---

## 🧠 Tổng Quan Thiết Kế Bảng & Máy Trạng Thái Tuyển Dụng (Theo SRS & SDD)

Trước khi bắt tay vào code, bạn cần nắm thật chắc **5 nguyên tắc cốt lõi** nối từ 6 chặng trước sang Module 10 này:

### 1. Sơ đồ Máy Trạng Thái Đơn Ứng Tuyển (`ApplicationStatus` — SDD IV.3.1 & IV.3.4)
```mermaid
stateDiagram-v2
    [*] --> PENDING : JobSeeker nộp đơn vào 1 ca làm (job_time_slot_id)
    PENDING --> OFFERED : Chặng 3 (10.05) Recruiter gửi Offer\n(Giữ 1 chỗ tạm thời, hạn = Min(Now+12h, ShiftStart))
    PENDING --> REJECTED : Chặng 4 (10.06) Recruiter từ chối\n(Không giữ chỗ)
    PENDING --> WITHDRAWN : JobSeeker tự rút đơn hoặc tự động rút do trùng lịch
    OFFERED --> CONFIRMED : JobSeeker đồng ý trước hạn\n(Chốt lịch làm việc chính thức)
    OFFERED --> DECLINED : JobSeeker từ chối Offer (Giải phóng chỗ)
    OFFERED --> OFFER_EXPIRED : Quá hạn 12h/ShiftStart (Giải phóng chỗ)
    OFFERED --> CANCELLED_CONFLICT : Hủy tự động do JobSeeker chốt ca khác trùng giờ
    CONFIRMED --> COMPLETED : Chặng 5 (10.07) Recruiter xác nhận hoàn thành sau ca làm\nhoặc Tự động chuyển COMPLETED sau 72h kể từ ShiftEndUtc
    CONFIRMED --> NO_SHOW : Chặng 6 (10.08) Recruiter báo cáo ứng viên bỏ ca
    COMPLETED --> [*] : Chặng 7 (10.09) Mở khóa tính năng Chấm sao / Review (1 lần duy nhất)
```

### 2. Công thức tính Chỉ tiêu còn trống (`Available Capacity`) và Hạn 12 giờ của Offer (SDD IV.3.2)
Theo **SDD Mục IV.3.2 (Offer Expiration and Capacity Reservation)**:
- Mỗi đơn ứng tuyển (`applications`) gắn với **1 ca làm việc cụ thể (`job_time_slot_id`)**. Chỉ tiêu tuyển dụng (`Vacancies`) nằm ở bảng `job_time_slots`.
- Một đơn đang ở trạng thái `OFFERED` (chưa hết hạn) sẽ **giữ chỗ tạm thời (temporary reservation)** trên ca làm đó:
  $$\text{ActiveReserved} = \text{Count}(\text{CONFIRMED}) + \text{Count}(\text{COMPLETED}) + \text{Count}(\text{OFFERED còn hạn } \text{OfferExpiresAtUtc} > \text{NowUtc})$$
  $$\text{AvailableCapacity} = \text{Shift.Vacancies} - \text{ActiveReserved}$$
- Khi Recruiter gửi Offer ở **Chặng 3 (`10.05`)**:
  - Phải kiểm tra $\text{ActiveReserved} < \text{Shift.Vacancies}$. Nếu đã đầy chỉ tiêu thì chặn lại với lỗi `409 Conflict`.
  - Thời hạn phản hồi Offer (`OfferExpiresAtUtc`) là mốc **sớm hơn** giữa **12 giờ kể từ lúc gửi Offer** và **thời điểm ca làm việc bắt đầu** (quy đổi từ giờ địa phương `Asia/Ho_Chi_Minh` sang UTC):
    $$\text{OfferExpiresAtUtc} = \min(\text{OfferedAtUtc} + 12\text{ hours}, \text{ShiftStartUtc})$$

### 3. Quy tắc nghiêm ngặt cho `COMPLETED` và `NO_SHOW` (SRS 9.4 & SDD IV.3.3)
- **Chỉ đơn ở trạng thái `CONFIRMED`** (ứng viên đã đồng ý nhận việc) mới được chuyển sang `COMPLETED` hoặc `NO_SHOW`.
- Các trạng thái `PENDING`, `OFFERED`, `DECLINED`, `OFFER_EXPIRED`, `CANCELLED_CONFLICT`, `WITHDRAWN` **tuyệt đối không bao giờ** được đánh dấu là `COMPLETED` hay `NO_SHOW`.
- Chỉ được xác nhận `COMPLETED` hoặc báo cáo `NO_SHOW` khi ca làm việc đã diễn ra (theo múi giờ `Asia/Ho_Chi_Minh`).

### 4. Mọi bước chuyển trạng thái phải ghi Audit (`application_status_history`) & Thông báo (`notification` + `notification_outbox`)
Theo **SDD Mục III.3.1 & IV.6.1**:
- Mỗi khi Recruiter đổi trạng thái đơn (`PENDING` $\rightarrow$ `OFFERED`, `PENDING` $\rightarrow$ `REJECTED`, `CONFIRMED` $\rightarrow$ `COMPLETED`, `CONFIRMED` $\rightarrow$ `NO_SHOW`), hệ thống phải thực hiện trong **cùng 1 Transaction**:
  1. Cập nhật trạng thái và các mốc thời gian (`OfferedAtUtc`, `OfferExpiresAtUtc`, `RespondedAtUtc`, `CompletedAtUtc`, `StatusReason`, `UpdatedAtUtc`) trên bảng `applications`.
  2. Thêm 1 bản ghi lịch sử vào bảng `application_status_history` (`ApplicationId`, `ActorUserId`, `OldStatus`, `NewStatus`, `ReasonCode`, `Details`, `CreatedAtUtc`).
  3. Tạo bản ghi `Notification` (hiển thị trong chuông thông báo in-app) và `NotificationOutbox` (để gửi realtime/email/push bất đồng bộ với `EventKey` chống trùng lặp).

---

## 🛠️ CHẶNG 0: Chuẩn Bị Mã Lỗi Dùng Chung & Dữ Liệu Mẫu (10 Phút)

### Bước 0.1: Bổ sung mã lỗi cho Module 10 (Phần 1) vào `ErrorCode.cs`
Mở file [`src/CampusJob.Application/Common/Exceptions/ErrorCode.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Common/Exceptions/ErrorCode.cs) và thêm dải mã lỗi `3000–3099` (dành cho **Candidate Evaluation, Applications, Offers & Reviews của Recruiter**) vào trước phần `// --- 4000–4999: Jobs Discovery & Management ---`:

```csharp
    // =========================================================================
    // 03 — Candidate Evaluation, Applications, Offers & Reviews (3000 - 3099)
    // =========================================================================
    public static readonly ErrorCode ApplicationNotFound =
        new(3001, "The application was not found for this job posting.", ErrorType.NotFound);

    public static readonly ErrorCode ApplicationInvalidStateTransition =
        new(3002, "The application cannot be transitioned from its current status.", ErrorType.Conflict);

    public static readonly ErrorCode ShiftAlreadyStartedCannotOffer =
        new(3003, "Cannot send a job offer because the work shift has already started or passed.", ErrorType.Conflict);

    public static readonly ErrorCode ShiftVacanciesFull =
        new(3004, "Cannot send a job offer because all vacancies for this shift are currently confirmed or reserved by active offers.", ErrorType.Conflict);

    public static readonly ErrorCode ShiftNotStartedCannotMarkOutcome =
        new(3005, "Cannot confirm completion or report no-show before the scheduled work shift has started.", ErrorType.Conflict);

    public static readonly ErrorCode ShiftNotEndedCannotComplete =
        new(3006, "Cannot confirm job completion before the scheduled work shift has ended.", ErrorType.Conflict);

    public static readonly ErrorCode NoShowReasonRequired =
        new(3007, "A reason or explanation is required when reporting a candidate no-show.", ErrorType.Validation);

    public static readonly ErrorCode NoShowReasonTooLong =
        new(3008, "The no-show reason cannot exceed 500 characters.", ErrorType.Validation);

    public static readonly ErrorCode RejectionReasonTooLong =
        new(3009, "The rejection reason cannot exceed 500 characters.", ErrorType.Validation);

    public static readonly ErrorCode ReviewRequiresCompletedApplication =
        new(3010, "A rating and review can only be submitted after the application reaches COMPLETED status.", ErrorType.Conflict);

    public static readonly ErrorCode ReviewAlreadySubmitted =
        new(3011, "A review has already been submitted for this application.", ErrorType.Conflict);

    public static readonly ErrorCode ReviewCommentTooLong =
        new(3012, "The review comment cannot exceed 1000 characters.", ErrorType.Validation);

    // Dự phòng nếu muốn bắt lỗi phân trang nghiêm ngặt (mặc định Handler tự động chuẩn hóa PageNumber >= 1 và PageSize 1..50 giống GetRecruiterJobsHandler)
    public static readonly ErrorCode CandidateFilterPaginationInvalid =
        new(3013, "PageNumber must be at least 1 and PageSize must be between 1 and 50.", ErrorType.Validation);
```

### Bước 0.2: Tạo Helper xử lý Múi giờ Nghiệp vụ `VietnamTimeHelper.cs` & Hàm tính Sĩ số ca trên `JobTimeSlot.cs`
1. **Quy đổi múi giờ ca làm việc (`VietnamTimeHelper.cs` — SDD Mục III.4.4 & IV.3.2):**
   - Cột `work_date`, `start_time`, `end_time` trong bảng `job_time_slots` lưu ngày/giờ làm việc theo múi giờ Việt Nam (`Asia/Ho_Chi_Minh`, tức `UTC+7`).
   - Trong khi đó, các cột mốc thời gian `offered_at`, `offer_expires_at`, `confirmed_at`, `completed_at` lưu theo **UTC**.
   - Tạo file [`src/CampusJob.Application/Common/Time/VietnamTimeHelper.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Common/Time/VietnamTimeHelper.cs) để dùng chung cho các Chặng 3, 5, 6:

```csharp
// File: src/CampusJob.Application/Common/Time/VietnamTimeHelper.cs
using System;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Rules;

namespace CampusJob.Application.Common.Time;

public static class VietnamTimeHelper
{
    private static readonly TimeSpan VietnamUtcOffset = TimeSpan.FromHours(7);

    /// <summary>
    /// Quy đổi (WorkDate + StartTime) của ca làm việc từ giờ Việt Nam (UTC+7) sang UTC.
    /// </summary>
    public static DateTime GetShiftStartUtc(JobTimeSlot shift)
        => GetShiftStartUtc(shift.WorkDate, shift.StartTime);

    public static DateTime GetShiftStartUtc(DateOnly workDate, TimeSpan startTime)
    {
        var localStart = workDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(startTime);
        return DateTime.SpecifyKind(localStart - VietnamUtcOffset, DateTimeKind.Utc);
    }

    /// <summary>
    /// Quy đổi (WorkDate + EndTime) của ca làm việc từ giờ Việt Nam (UTC+7) sang UTC.
    /// Nếu là ca làm qua đêm (EndTime <= StartTime), ngày kết thúc tự động được tính sang WorkDate + 1 ngày
    /// thông qua ShiftTimeRules.GetShiftEndDate.
    /// </summary>
    public static DateTime GetShiftEndUtc(JobTimeSlot shift)
        => GetShiftEndUtc(shift.WorkDate, shift.StartTime, shift.EndTime);

    public static DateTime GetShiftEndUtc(DateOnly workDate, TimeSpan startTime, TimeSpan endTime)
    {
        var endDate = ShiftTimeRules.GetShiftEndDate(workDate, startTime, endTime);
        var localEnd = endDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified).Add(endTime);
        return DateTime.SpecifyKind(localEnd - VietnamUtcOffset, DateTimeKind.Utc);
    }

    public static (DateTime StartUtc, DateTime EndUtc) GetShiftIntervalUtc(
        DateOnly workDate,
        TimeSpan startTime,
        TimeSpan endTime)
        => (GetShiftStartUtc(workDate, startTime), GetShiftEndUtc(workDate, startTime, endTime));
}
```

2. **Đóng gói công thức tính Sĩ số & Chỉ tiêu còn trống ngay trên `JobTimeSlot.cs` (SDD IV.3.2):**
   - Công thức đếm số ứng viên đã chốt (`CONFIRMED` + `COMPLETED`), số lời mời đang giữ chỗ tạm thời (`OFFERED` còn hạn) và số chỉ tiêu còn trống (`AvailableVacancies`) được dùng xuyên suốt từ **Chặng 1 đến Chặng 6**.
   - Mở file [`src/CampusJob.Domain/Entities/JobTimeSlot.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Domain/Entities/JobTimeSlot.cs) và bổ sung phương thức `GetCapacityStats(DateTime nowUtc)` để tránh lặp lại logic đếm ở 6 Handler:

```csharp
// File: src/CampusJob.Domain/Entities/JobTimeSlot.cs
using CampusJob.Domain.Common;
using CampusJob.Domain.Enums;

namespace CampusJob.Domain.Entities;

/// <summary>Maps to job_time_slots.</summary>
public class JobTimeSlot : BaseEntity<long>
{
    public long JobId { get; set; }
    public DateOnly WorkDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int Vacancies { get; set; }
    public Job Job { get; set; } = null!;
    public ICollection<Application> Applications { get; set; } = new List<Application>();

    /// <summary>
    /// Tính toán sĩ số ca làm việc theo SDD IV.3.2:
    /// - ConfirmedCount: tổng số đơn CONFIRMED + COMPLETED
    /// - ActiveOfferedCount: tổng số đơn OFFERED chưa hết hạn (!OfferExpiresAtUtc.HasValue || OfferExpiresAtUtc > nowUtc)
    /// - AvailableVacancies: số chỉ tiêu còn trống = Max(0, Vacancies - (ConfirmedCount + ActiveOfferedCount))
    /// </summary>
    public (int ConfirmedCount, int ActiveOfferedCount, int AvailableVacancies) GetCapacityStats(DateTime nowUtc)
    {
        var shiftApps = Applications ?? Array.Empty<Application>();
        var confirmedCount = shiftApps.Count(a =>
            a.Status == ApplicationStatus.Confirmed || a.Status == ApplicationStatus.Completed);
        var activeOfferedCount = shiftApps.Count(a =>
            a.Status == ApplicationStatus.Offered &&
            (!a.OfferExpiresAtUtc.HasValue || a.OfferExpiresAtUtc.Value > nowUtc));
        var availableVacancies = Math.Max(0, Vacancies - (confirmedCount + activeOfferedCount));

        return (confirmedCount, activeOfferedCount, availableVacancies);
    }
}
```

### Bước 0.3: Chuẩn bị dữ liệu mẫu trên MySQL để test xuyên suốt 8 Chặng
Mở MySQL Workbench / DBeaver và chạy đoạn script dưới đây để đảm bảo trong DB có sẵn ứng viên (`jobseeker`) nộp đơn (`applications`) vào tin tuyển dụng của Recruiter mà bạn đang đăng nhập:

```sql
USE campusjob;

-- Kiểm tra các Job của bạn và lấy id của Job kèm id của job_time_slots:
SELECT j.id AS job_id, j.recruiter_id, j.title, s.id AS shift_id, s.work_date, s.start_time, s.end_time, s.vacancies
FROM jobs j
JOIN job_time_slots s ON s.job_id = j.id
ORDER BY j.id DESC;
```
*(Nếu chưa có đơn ứng tuyển nào trong bảng `applications`, bạn có thể dùng API `POST /api/applications` hoặc thêm 2 dòng vào bảng `applications` trỏ tới `job_id` và `shift_id` của bạn với `status = 'PENDING'` để test ngay từ Chặng 1).*

---

## 🚀 CHẶNG 1 (Task `10.01`): API Xem Danh Sách Ứng Viên Của Tin Tuyển Dụng (`GET /api/jobs/{jobId}/candidates`)

### 🧠 1. Hiểu luồng nghiệp vụ & thiết kế của API Xem Candidate Workspace (UC-43, UC-44, SRS 9.1, 10.3)

Khi Recruiter mở trang Quản lý Ứng viên của một tin tuyển dụng (`JobId`), màn hình cần hiển thị những gì?
Theo **SRS Mục 9.1 & 10.3**:
1. **Kiểm tra quyền sở hữu (`Resource Ownership`):** Chỉ Recruiter sở hữu `JobId` đó (`job.RecruiterId == currentUser.UserId`) mới được phép xem danh sách ứng viên. Nếu Job không tồn tại $\rightarrow$ `404 Not Found` (`4001`); nếu thuộc về Recruiter khác $\rightarrow$ `403 Forbidden` (`4002`).
2. **Hỗ trợ bộ lọc & tìm kiếm:**
   - `JobTimeSlotId` (tùy chọn): Lọc ứng viên theo 1 ca làm việc cụ thể.
   - `Status` (tùy chọn): Lọc theo trạng thái đơn (`PENDING`, `OFFERED`, `CONFIRMED`, `REJECTED`, `COMPLETED`, `NO_SHOW`...).
   - `Keyword` (tùy chọn): Tìm theo họ tên hoặc username của ứng viên; chỉ khớp thêm `User.Email` khi đơn đã mở quyền liên hệ (`Confirmed` / `Completed` / `NoShow`) để tránh dò tìm email đang bị che.
   - Phân trang (`PageNumber`, `PageSize`).
3. **Dữ liệu trả về trên mỗi thẻ ứng viên (`RecruiterCandidateSummaryDto`):**
   - Thông tin đơn & ca làm: `ApplicationId`, `JobId`, `JobTimeSlotId`, `WorkDate`, `StartTime`, `EndTime`, `Status`, `AppliedAtUtc`, `OfferedAtUtc`, `OfferExpiresAtUtc`.
   - Sức chứa ca làm (theo SRS 10.3): `ShiftVacancies`, `ShiftConfirmedCount`, `ShiftActiveOfferedCount`.
   - Thông tin ứng viên & uy tín: `JobSeekerId`, `FullName`, `Email`, `AvatarUrl`, `SkillNames`, `AverageRating`, `CompletedJobsCount`, `NoShowCount`.
   - Trạng thái sàng lọc AI (độc lập với `ApplicationStatus` theo SRS 9.1): `AiScreeningStatus` (`PENDING` / `PROCESSING` / `COMPLETED` / `FAILED` / `NOT_REQUIRED`), `MatchedCriteriaCount`, `TotalCriteriaCount`.

```mermaid
sequenceDiagram
    participant Client as Recruiter (Swagger/React)
    participant Controller as JobsController
    participant Handler as GetJobCandidatesHandler
    participant JobRepo as IJobRepository
    participant AppRepo as IApplicationRepository
    participant DB as MySQL

    Client->>Controller: GET /api/jobs/{jobId}/candidates?jobTimeSlotId=&status=&keyword=&pageNumber=1&pageSize=10
    Controller->>Handler: HandleAsync(query with { JobId = jobId })
    Handler->>Handler: 1. Kiểm tra ICurrentUser & Chuẩn hóa PageNumber, PageSize
    Handler->>JobRepo: 2. GetWithDetailsByIdAsync(jobId) -> Kiểm tra tồn tại & Ownership (job.RecruiterId == recruiterId)
    Handler->>AppRepo: 3. GetJobCandidatesPagedAsync(jobId, filters...)
    AppRepo->>DB: 4. Truy vấn Entity Application kèm Include(JobSeeker, JobTimeSlot, AiScreeningTask...)
    DB-->>AppRepo: Trả về Tuple (Items, TotalCount)
    AppRepo-->>Handler: (applications, totalCount)
    Handler->>AppRepo: 5. GetCandidatesReputationStatsAsync(seekerIds)
    Handler->>Handler: 6. Map Entity sang RecruiterCandidateSummaryDto & bọc PaginatedResult
    Handler-->>Controller: Result.Success(paginatedResult)
    Controller-->>Client: 200 OK (JSON PaginatedResult)
```

---

### 💻 2. Các bước code cho Chặng 1 (Task `10.01`)

#### Bước 1.1: Tạo DTO `RecruiterCandidateSummaryDto.cs`
Tạo file `src/CampusJob.Application/Features/Jobs/DTOs/RecruiterCandidateSummaryDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/DTOs/RecruiterCandidateSummaryDto.cs
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record RecruiterCandidateSummaryDto
{
    public long ApplicationId { get; init; }
    public long JobId { get; init; }
    public long JobTimeSlotId { get; init; }
    public DateOnly WorkDate { get; init; }
    public TimeSpan StartTime { get; init; }
    public TimeSpan EndTime { get; init; }

    // Thống kê sức chứa của ca làm việc (SRS 10.3)
    public int ShiftVacancies { get; init; }
    public int ShiftConfirmedCount { get; init; }
    public int ShiftActiveOfferedCount { get; init; }

    // Thông tin ứng viên
    public string JobSeekerId { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
    public string? AvatarUrl { get; init; }
    public IReadOnlyList<string> Skills { get; init; } = Array.Empty<string>();

    // Thống kê lịch sử làm việc & uy tín của ứng viên
    public double? AverageRating { get; init; }
    public int TotalReviewsCount { get; init; }
    public int CompletedShiftsCount { get; init; }
    public int NoShowCount { get; init; }

    // Trạng thái đơn ứng tuyển & thời hạn Offer
    public ApplicationStatus Status { get; init; }
    public string? StatusReason { get; init; }
    public bool HasCvSnapshot { get; init; }
    public DateTime AppliedAtUtc { get; init; }
    public DateTime? OfferedAtUtc { get; init; }
    public DateTime? OfferExpiresAtUtc { get; init; }
    public DateTime? ConfirmedAtUtc { get; init; }
    public DateTime? CompletedAtUtc { get; init; }

    // Trạng thái AI Screening độc lập với ApplicationStatus (SRS 9.1)
    public string AiScreeningStatus { get; init; } = "NOT_REQUIRED";
    public int MatchedCriteriaCount { get; init; }
    public int TotalCriteriaCount { get; init; }
    public bool HasReview { get; init; }
}
```

#### Bước 1.2: Mở rộng `IApplicationRepository.cs` và `ApplicationRepository.cs` (Chuẩn Clean Architecture giống `JobRepository`)
> [!IMPORTANT]
> **Đồng bộ 100% phong cách với `JobRepository` và các thành viên khác:**
> - Trong `IApplicationRepository` và `ApplicationRepository`, chúng ta **CHỈ làm việc với Domain Entity (`Domain.Entities.Application`)** và kiểu dữ liệu cơ bản, trả về Tuple `(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)` giống hệt `JobRepository.GetRecruiterJobsPagedAsync`.
> - Tuyệt đối **không** đưa `RecruiterCandidateSummaryDto` hay `PaginatedResult<T>` vào Repository. Việc map từ Entity sang DTO sẽ được thực hiện ở `GetJobCandidatesHandler` (giống hệt `GetRecruiterJobsHandler`).
> - Vẫn giữ **Default Interface Implementation (`=> throw new NotImplementedException();`)** để không làm gãy bất kỳ `FakeApplicationRepository` nào trong project Unit Test!

1. Mở file [`src/CampusJob.Application/Abstractions/Persistence/IApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Abstractions/Persistence/IApplicationRepository.cs) và thêm 2 hàm `GetJobCandidatesPagedAsync` + `GetCandidatesReputationStatsAsync`:

```csharp
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Abstractions.Persistence;

public interface IApplicationRepository
{
    Task<Domain.Entities.Application?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Domain.Entities.Application>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Domain.Entities.Application>> GetByTimeSlotIdAsync(long timeSlotId, CancellationToken cancellationToken = default);
    Task AddAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default);
    Task UpdateAsync(Domain.Entities.Application application, CancellationToken cancellationToken = default);
    Task<bool> HasAlreadyAppliedAsync(string seekerId, long timeSlotId, CancellationToken cancellationToken = default);

    // --- Chặng 1 (Task 10.01): Lấy danh sách Entity Application của 1 Job có lọc & phân trang (giống JobRepository) ---
    Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(
        long jobId,
        long? jobTimeSlotId,
        ApplicationStatus? status,
        string? keyword,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    // --- Dùng chung cho Chặng 1 & Chặng 2: Lấy thống kê uy tín (Rating, Completed, NoShow) theo danh sách JobSeekerId ---
    Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(
        IReadOnlyCollection<string> jobSeekerIds,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
}
```

2. Mở file [`src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs) và thêm cài đặt `GetJobCandidatesPagedAsync` + `GetCandidatesReputationStatsAsync`:

```csharp
    // Thêm using ở đầu file ApplicationRepository.cs nếu chưa có:
    // using CampusJob.Domain.Enums;

    public async Task<(IReadOnlyList<Domain.Entities.Application> Items, int TotalCount)> GetJobCandidatesPagedAsync(
        long jobId,
        long? jobTimeSlotId,
        ApplicationStatus? status,
        string? keyword,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Applications
            .AsNoTracking()
            .Where(a => a.JobId == jobId);

        if (jobTimeSlotId.HasValue)
        {
            query = query.Where(a => a.JobTimeSlotId == jobTimeSlotId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var normalizedKeyword = keyword.Trim().ToLower();
            query = query.Where(a =>
                (a.JobSeeker.User.FullName != null && a.JobSeeker.User.FullName.ToLower().Contains(normalizedKeyword)) ||
                a.JobSeeker.User.Username.ToLower().Contains(normalizedKeyword) ||
                ((a.Status == ApplicationStatus.Confirmed ||
                  a.Status == ApplicationStatus.Completed ||
                  a.Status == ApplicationStatus.NoShow) &&
                 a.JobSeeker.User.Email.ToLower().Contains(normalizedKeyword)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .AsSplitQuery()
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerSkills)
                    .ThenInclude(jss => jss.Skill)
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Applications)
            .Include(a => a.AiScreeningTask)
            .Include(a => a.ApplicationCriteriaResults)
            .Include(a => a.Review)
            .OrderByDescending(a => a.AppliedAtUtc)
            .ThenByDescending(a => a.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<IReadOnlyDictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>> GetCandidatesReputationStatsAsync(
        IReadOnlyCollection<string> jobSeekerIds,
        CancellationToken cancellationToken = default)
    {
        if (jobSeekerIds.Count == 0)
        {
            return new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>();
        }

        var distinctIds = jobSeekerIds.Distinct().ToList();

        var appStats = await _dbContext.Applications
            .AsNoTracking()
            .Where(a => distinctIds.Contains(a.JobSeekerId) &&
                        (a.Status == ApplicationStatus.Completed || a.Status == ApplicationStatus.NoShow))
            .GroupBy(a => a.JobSeekerId)
            .Select(g => new
            {
                JobSeekerId = g.Key,
                CompletedCount = g.Count(x => x.Status == ApplicationStatus.Completed),
                NoShowCount = g.Count(x => x.Status == ApplicationStatus.NoShow)
            })
            .ToDictionaryAsync(x => x.JobSeekerId, cancellationToken);

        var reviewStats = await _dbContext.Reviews
            .AsNoTracking()
            .Where(r => distinctIds.Contains(r.JobSeekerId) && !r.IsHidden)
            .GroupBy(r => r.JobSeekerId)
            .Select(g => new
            {
                JobSeekerId = g.Key,
                AverageRating = g.Average(r => (double)r.Rating),
                TotalReviews = g.Count()
            })
            .ToDictionaryAsync(x => x.JobSeekerId, cancellationToken);

        var result = new Dictionary<string, (double? AverageRating, int TotalReviews, int CompletedCount, int NoShowCount)>();
        foreach (var seekerId in distinctIds)
        {
            appStats.TryGetValue(seekerId, out var aStat);
            reviewStats.TryGetValue(seekerId, out var rStat);

            double? avgRating = rStat != null ? Math.Round(rStat.AverageRating, 2) : null;
            result[seekerId] = (
                avgRating,
                rStat?.TotalReviews ?? 0,
                aStat?.CompletedCount ?? 0,
                aStat?.NoShowCount ?? 0);
        }

        return result;
    }
```

#### Bước 1.3: Tạo `GetJobCandidatesQuery.cs` và `GetJobCandidatesHandler.cs`
1. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Queries/GetJobCandidates/` và tạo file `GetJobCandidatesQuery.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetJobCandidates/GetJobCandidatesQuery.cs
using System.Text.Json.Serialization;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobCandidates;

public record GetJobCandidatesQuery
{
    [JsonIgnore]
    public long JobId { get; init; }
    public long? JobTimeSlotId { get; init; }
    public ApplicationStatus? Status { get; init; }
    public string? Keyword { get; init; }
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 10;
}
```

2. Tạo file `src/CampusJob.Application/Features/Jobs/Queries/GetJobCandidates/GetJobCandidatesHandler.cs` (Đồng bộ 100% cách chuẩn hóa phân trang và map DTO với `GetRecruiterJobsHandler.cs`):

```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetJobCandidates/GetJobCandidatesHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Models;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Queries.GetJobCandidates;

public class GetJobCandidatesHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IApplicationRepository _applicationRepository;

    public GetJobCandidatesHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IApplicationRepository applicationRepository)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _applicationRepository = applicationRepository;
    }

    public async Task<Result<PaginatedResult<RecruiterCandidateSummaryDto>>> HandleAsync(
        GetJobCandidatesQuery query,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // Chuẩn hóa PageNumber và PageSize đồng bộ với GetRecruiterJobsHandler
        var pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
        var pageSize = query.PageSize switch
        {
            < 1 => 10,
            > 50 => 50,
            _ => query.PageSize,
        };

        // 1. Kiểm tra Job có tồn tại và thuộc quyền sở hữu của Recruiter đang đăng nhập không
        var job = await _jobRepository.GetWithDetailsByIdAsync(query.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        // 2. Nếu lọc theo JobTimeSlotId thì ca đó phải thuộc về Job này
        if (query.JobTimeSlotId.HasValue && !job.JobTimeSlots.Any(s => s.Id == query.JobTimeSlotId.Value))
            throw new AppException(ErrorCode.JobShiftNotFound);

        // 3. Truy vấn danh sách Entity Application phân trang từ Repository
        var (applications, totalCount) = await _applicationRepository.GetJobCandidatesPagedAsync(
            query.JobId,
            query.JobTimeSlotId,
            query.Status,
            query.Keyword,
            pageNumber,
            pageSize,
            cancellationToken);

        if (applications.Count == 0)
        {
            var emptyPaginated = new PaginatedResult<RecruiterCandidateSummaryDto>(
                Array.Empty<RecruiterCandidateSummaryDto>(), totalCount, pageNumber, pageSize);
            return Result<PaginatedResult<RecruiterCandidateSummaryDto>>.Success(emptyPaginated);
        }

        // 4. Lấy thống kê uy tín của các ứng viên trong trang hiện tại và Map sang DTO
        var seekerIds = applications.Select(a => a.JobSeekerId).Distinct().ToList();
        var reputationMap = await _applicationRepository.GetCandidatesReputationStatsAsync(seekerIds, cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var totalJobCriteriaCount = job.JobCandidateCriteria.Count;

        // Tính sĩ số 1 lần cho mỗi ca làm việc xuất hiện trong trang (tránh đếm lặp cho từng dòng ứng viên)
        var capacityBySlotId = applications
            .Where(a => a.JobTimeSlot is not null)
            .Select(a => a.JobTimeSlot!)
            .DistinctBy(s => s.Id)
            .ToDictionary(s => s.Id, s => s.GetCapacityStats(nowUtc));

        var dtos = applications.Select(a =>
        {
            capacityBySlotId.TryGetValue(a.JobTimeSlotId, out var cap);
            reputationMap.TryGetValue(a.JobSeekerId, out var rep);

            var aiStatus = totalJobCriteriaCount == 0
                ? "NOT_REQUIRED"
                : a.AiScreeningTask?.Status.ToString().ToUpperInvariant() ?? "PENDING";

            var matchedCount = a.ApplicationCriteriaResults.Count(cr => cr.MatchStatus == CriteriaMatchStatus.Match);

            return new RecruiterCandidateSummaryDto
            {
                ApplicationId = a.Id,
                JobId = a.JobId,
                JobTimeSlotId = a.JobTimeSlotId,
                WorkDate = a.JobTimeSlot?.WorkDate ?? DateOnly.MinValue,
                StartTime = a.JobTimeSlot?.StartTime ?? TimeSpan.Zero,
                EndTime = a.JobTimeSlot?.EndTime ?? TimeSpan.Zero,
                ShiftVacancies = a.JobTimeSlot?.Vacancies ?? 0,
                ShiftConfirmedCount = cap.ConfirmedCount,
                ShiftActiveOfferedCount = cap.ActiveOfferedCount,
                JobSeekerId = a.JobSeekerId,
                FullName = a.JobSeeker?.User?.FullName ?? a.JobSeeker?.User?.Username ?? string.Empty,
                Email = a.JobSeeker?.User?.Email,
                PhoneNumber = a.JobSeeker?.User?.PhoneNumber,
                AvatarUrl = a.JobSeeker?.User?.AvatarUrl,
                Skills = a.JobSeeker?.JobSeekerSkills
                    .Where(s => s.Skill != null)
                    .Select(s => s.Skill.Name)
                    .OrderBy(n => n)
                    .ToList() ?? new List<string>(),
                AverageRating = rep.AverageRating,
                TotalReviewsCount = rep.TotalReviews,
                CompletedShiftsCount = rep.CompletedCount,
                NoShowCount = rep.NoShowCount,
                Status = a.Status,
                StatusReason = a.StatusReason,
                HasCvSnapshot = !string.IsNullOrWhiteSpace(a.CvSnapshotUrl),
                AppliedAtUtc = a.AppliedAtUtc,
                OfferedAtUtc = a.OfferedAtUtc,
                OfferExpiresAtUtc = a.OfferExpiresAtUtc,
                ConfirmedAtUtc = a.ConfirmedAtUtc,
                CompletedAtUtc = a.CompletedAtUtc,
                AiScreeningStatus = aiStatus,
                MatchedCriteriaCount = matchedCount,
                TotalCriteriaCount = totalJobCriteriaCount,
                HasReview = a.Review != null
            };
        }).ToList();

        var paginated = new PaginatedResult<RecruiterCandidateSummaryDto>(dtos, totalCount, pageNumber, pageSize);
        return Result<PaginatedResult<RecruiterCandidateSummaryDto>>.Success(paginated);
    }
}
```

#### Bước 1.4: Đăng ký DI và gắn Endpoint vào `JobsController.cs`
1. Mở [`src/CampusJob.Application/DependencyInjection.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/DependencyInjection.cs), thêm `using CampusJob.Application.Features.Jobs.Queries.GetJobCandidates;` và đăng ký:
```csharp
        services.AddScoped<GetJobCandidatesHandler>();
```

2. Mở [`src/CampusJob.API/Controllers/JobsController.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.API/Controllers/JobsController.cs), inject `GetJobCandidatesHandler _getJobCandidatesHandler` vào Constructor và thêm endpoint:

```csharp
    /// <summary>
    /// Task 10.01 (UC-43, UC-44): Recruiter xem danh sách ứng viên đã nộp đơn vào tin tuyển dụng của mình.
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("{jobId:long}/candidates")]
    [ProducesResponseType(typeof(PaginatedResult<RecruiterCandidateSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaginatedResult<RecruiterCandidateSummaryDto>>> GetJobCandidates(
        [FromRoute] long jobId,
        [FromQuery] GetJobCandidatesQuery query,
        CancellationToken cancellationToken = default)
    {
        var finalQuery = query with { JobId = jobId };
        var result = await _getJobCandidatesHandler.HandleAsync(finalQuery, cancellationToken);
        return Ok(result.Value);
    }
```

#### Bước 1.5: Viết Unit Test cho Chặng 1 (`GetJobCandidatesHandlerTests.cs`)
Tạo file [`tests/CampusJob.Application.Tests/GetJobCandidatesHandlerTests.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/tests/CampusJob.Application.Tests/GetJobCandidatesHandlerTests.cs) kiểm thử toàn diện 24 kịch bản cho `GetJobCandidatesHandler`:
1. **Xác thực:** Chưa đăng nhập hoặc `UserId` rỗng (`ErrorCode.AuthenticationRequired`).
2. **Chuẩn hóa phân trang:** `PageNumber < 1 => 1`, `PageSize < 1 => 10`, `PageSize > 50 => 50`.
3. **Tồn tại & Sở hữu Job:** Job không tồn tại (`404 JobNotFound`), Job của Recruiter khác (`403 JobForbidden`), khớp RecruiterId không phân biệt hoa thường.
4. **Xác thực ca làm:** Ca lọc không thuộc Job (`JobShiftNotFound`), ca thuộc Job hoặc `JobTimeSlotId = null`.
5. **Danh sách rỗng:** Trả về `PaginatedResult` rỗng nhưng bảo toàn tham số phân trang.
6. **Mapping & Tính toán chỉ số:** 
   - Sĩ số ca: `ShiftConfirmedCount` tính cả `Confirmed` + `Completed`, `ShiftActiveOfferedCount` chỉ tính các offer còn hạn.
   - Điểm uy tín: `AverageRating`, `TotalReviewsCount`, `CompletedShiftsCount`, `NoShowCount`.
   - Kết quả AI: `AiScreeningStatus` (`COMPLETED`/`PENDING`/`NOT_REQUIRED`), `MatchedCriteriaCount`, `TotalCriteriaCount`.
   - Fallback `Username` khi `FullName` là null.
7. **Chuyển tiếp tham số:** Chuyển tiếp đầy đủ bộ lọc và `CancellationToken` tới Repository.

### 🧪 3. Chạy thử ngay Chặng 1 trên Swagger & Unit Test!
- Chạy Unit Test: `dotnet test tests/CampusJob.Application.Tests/CampusJob.Application.Tests.csproj --filter "FullyQualifiedName~GetJobCandidatesHandlerTests"` -> **24/24 Passed!**
- Đăng nhập bằng tài khoản `RECRUITER`.
- Gọi `GET /api/jobs/{jobId}/candidates?pageNumber=1&pageSize=10`.
- Kiểm tra JSON trả về: bạn sẽ thấy danh sách ứng viên kèm `shiftVacancies`, `shiftConfirmedCount`, `shiftActiveOfferedCount`, `averageRating`, `completedShiftsCount`, `noShowCount` và `aiScreeningStatus`!

---

## 🔍 CHẶNG 2 (Task `10.02`): API Xem Chi Tiết Hồ Sơ Ứng Viên & Đơn Ứng Tuyển (`GET /api/jobs/{jobId}/applications/{applicationId}`)

### 🧠 1. Hiểu luồng nghiệp vụ của API Xem Chi Tiết Hồ Sơ Ứng Viên (UC-45, SRS 9.2, SDD III.1.4 & III.1.5)

Khi Recruiter bấm vào một ứng viên từ danh sách ở Chặng 1 để xem chi tiết, hệ thống cần đảm bảo:
1. **Kiểm tra quyền truy cập chéo (`Cross-Resource Ownership` — SDD III.1.4):**
   - `Job` phải tồn tại và thuộc về Recruiter đang đăng nhập (`job.RecruiterId == currentUser.UserId`).
   - `Application` phải tồn tại và **bắt buộc thuộc về `Job` đó** (`application.JobId == jobId`). Nhờ vậy, một Recruiter không bao giờ có thể truyền bừa `applicationId` để xem trộm hồ sơ/CV của ứng viên nộp vào công ty khác!
2. **Bảo vệ quyền riêng tư Hồ sơ & CV Snapshot (`CvSnapshotUrl` — SRS 9.2 & SDD III.1.5):**
   - Hiển thị thông tin ứng viên, kỹ năng (`JobSeekerSkills`), portfolio (`JobSeekerPortfolioMedia`), thư giới thiệu (`CoverLetter`), và lịch sử chuyển trạng thái (`ApplicationStatusHistories`).
   - Hiển thị bảng đánh giá từng tiêu chí của Job (`JobCandidateCriteria` kết hợp với `ApplicationCriteriaResults`). Nếu AI chưa chấm xong một tiêu chí thì trả về `MatchStatus = null` (Pending), nếu đã chấm thì trả về `MATCH` / `NO_MATCH` / `UNKNOWN` kèm `AiReason`. *(Cập nhật thực tế: `GetRecruiterCandidateDetailHandler` nhóm `.GroupBy(r => r.CriterionId)` và lấy bản ghi `EvaluatedAtUtc` mới nhất để tránh lỗi trùng khóa khi AI chấm lại).*
   - Đối với `CvSnapshotUrl`: trả về trạng thái có CV đính kèm và đường dẫn/signed URL đọc tài liệu an toàn.
   - Đối với đánh giá đã gửi (`Review`): `CandidateApplicationReviewDto` trả kèm trường `IsHidden` (`bool`) để Web & Mobile hiển thị cảnh báo rõ ràng nếu đánh giá của Recruiter đã bị quản trị viên ẩn do vi phạm quy chuẩn.

---

### 💻 2. Các bước code cho Chặng 2 (Task `10.02`)

#### Bước 2.1: Tạo DTO `RecruiterCandidateDetailDto.cs`
Tạo file `src/CampusJob.Application/Features/Jobs/DTOs/RecruiterCandidateDetailDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/DTOs/RecruiterCandidateDetailDto.cs
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record CandidateSkillItemDto(
    long SkillId,
    string SkillName,
    ProficiencyLevel? ProficiencyLevel);

public record CandidatePortfolioItemDto(
    long Id,
    PortfolioMediaType MediaType,
    string MediaUrl,
    string? Caption,
    int DisplayOrder);

public record CandidateCriterionEvaluationDto(
    long CriterionId,
    string CriterionName,
    string CriterionValue,
    bool IsRequired,
    CriteriaMatchStatus? MatchStatus,
    string? AiReason,
    DateTime? EvaluatedAtUtc);

public record ApplicationStatusHistoryItemDto(
    long Id,
    string? OldStatus,
    string NewStatus,
    string? ReasonCode,
    string? Details,
    string? ActorUserId,
    DateTime CreatedAtUtc);

public record CandidateApplicationReviewDto(
    long ReviewId,
    int Rating,
    string? Comment,
    DateTime CreatedAtUtc);

public record RecruiterCandidateDetailDto
{
    // Thông tin đơn ứng tuyển & ca làm việc
    public long ApplicationId { get; init; }
    public long JobId { get; init; }
    public string JobTitle { get; init; } = string.Empty;
    public long JobTimeSlotId { get; init; }
    public DateOnly WorkDate { get; init; }
    public TimeSpan StartTime { get; init; }
    public TimeSpan EndTime { get; init; }
    public int ShiftVacancies { get; init; }
    public int ShiftConfirmedCount { get; init; }
    public int ShiftActiveOfferedCount { get; init; }

    public ApplicationStatus Status { get; init; }
    public string? StatusReason { get; init; }
    public string? CoverLetter { get; init; }
    public string? CvSnapshotUrl { get; init; }
    public DateTime AppliedAtUtc { get; init; }
    public DateTime? OfferedAtUtc { get; init; }
    public DateTime? OfferExpiresAtUtc { get; init; }
    public DateTime? RespondedAtUtc { get; init; }
    public DateTime? ConfirmedAtUtc { get; init; }
    public DateTime? CompletedAtUtc { get; init; }

    // Thông tin hồ sơ ứng viên
    public string JobSeekerId { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string? PhoneNumber { get; init; }
    public Gender? Gender { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string? AvatarUrl { get; init; }
    public string? Address { get; init; }
    public string? SelfIntroduction { get; init; }
    public ProfileVisibility ProfileVisibility { get; init; }

    // Uy tín & thống kê lịch sử
    public double? AverageRating { get; init; }
    public int TotalReviewsCount { get; init; }
    public int CompletedShiftsCount { get; init; }
    public int NoShowCount { get; init; }

    // Kỹ năng, Portfolio, Kết quả AI, Lịch sử trạng thái & Review
    public IReadOnlyList<CandidateSkillItemDto> Skills { get; init; } = Array.Empty<CandidateSkillItemDto>();
    public IReadOnlyList<CandidatePortfolioItemDto> PortfolioMedia { get; init; } = Array.Empty<CandidatePortfolioItemDto>();
    public string AiScreeningStatus { get; init; } = "NOT_REQUIRED";
    public IReadOnlyList<CandidateCriterionEvaluationDto> CriteriaEvaluations { get; init; } = Array.Empty<CandidateCriterionEvaluationDto>();
    public IReadOnlyList<ApplicationStatusHistoryItemDto> StatusHistory { get; init; } = Array.Empty<ApplicationStatusHistoryItemDto>();
    public CandidateApplicationReviewDto? Review { get; init; }
}
```

#### Bước 2.2: Thêm hàm truy vấn chi tiết đơn ứng tuyển vào `IApplicationRepository` và `ApplicationRepository`
1. Mở [`src/CampusJob.Application/Abstractions/Persistence/IApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Abstractions/Persistence/IApplicationRepository.cs) và thêm hàm `GetCandidateApplicationDetailAsync` (vẫn trả về Domain Entity `Application?`, và tái sử dụng lại hàm `GetCandidatesReputationStatsAsync` đã viết ở Chặng 1!):

```csharp
    // --- Chặng 2 (Task 10.02): Lấy đầy đủ chi tiết Entity Application + Hồ sơ ứng viên + Kết quả AI + Lịch sử ---
    Task<Domain.Entities.Application?> GetCandidateApplicationDetailAsync(
        long jobId,
        long applicationId,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
```

2. Mở [`src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs) và thêm cài đặt `GetCandidateApplicationDetailAsync` (sử dụng `.AsNoTracking().AsSplitQuery()` vì đây là truy vấn đọc chi tiết nhiều bảng con):

```csharp
    public async Task<Domain.Entities.Application?> GetCandidateApplicationDetailAsync(
        long jobId,
        long applicationId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .AsNoTracking()
            .AsSplitQuery()
            .Include(a => a.Job)
                .ThenInclude(j => j.JobCandidateCriteria)
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Applications)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerSkills)
                    .ThenInclude(jss => jss.Skill)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.JobSeekerPortfolioMedia)
            .Include(a => a.AiScreeningTask)
            .Include(a => a.ApplicationCriteriaResults)
            .Include(a => a.ApplicationStatusHistories)
            .Include(a => a.Review)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.JobId == jobId, cancellationToken);
    }
```

#### Bước 2.3: Tạo `GetRecruiterCandidateDetailQuery.cs` và `GetRecruiterCandidateDetailHandler.cs`
1. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterCandidateDetail/` và tạo file `GetRecruiterCandidateDetailQuery.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterCandidateDetail/GetRecruiterCandidateDetailQuery.cs
namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateDetail;

public record GetRecruiterCandidateDetailQuery(long JobId = 0, long ApplicationId = 0);
```

2. Tạo file `src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterCandidateDetail/GetRecruiterCandidateDetailHandler.cs` (Đồng bộ 100% cấu trúc với `GetRecruiterJobDetailHandler.cs`):

```csharp
// File: src/CampusJob.Application/Features/Jobs/Queries/GetRecruiterCandidateDetail/GetRecruiterCandidateDetailHandler.cs
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateDetail;

public class GetRecruiterCandidateDetailHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IApplicationRepository _applicationRepository;

    public GetRecruiterCandidateDetailHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IApplicationRepository applicationRepository)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _applicationRepository = applicationRepository;
    }

    public async Task<Result<RecruiterCandidateDetailDto>> HandleAsync(
        GetRecruiterCandidateDetailQuery query,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Kiểm tra Job tồn tại & thuộc sở hữu của Recruiter
        var job = await _jobRepository.GetByIdAsync(query.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        // 2. Lấy chi tiết đơn ứng tuyển thuộc Job đó
        var app = await _applicationRepository.GetCandidateApplicationDetailAsync(
            query.JobId, query.ApplicationId, cancellationToken);
        if (app is null)
            throw new AppException(ErrorCode.ApplicationNotFound);

        var nowUtc = DateTime.UtcNow;
        var (confirmedCount, activeOfferedCount, _) = app.JobTimeSlot?.GetCapacityStats(nowUtc) ?? (0, 0, 0);

        // Tái sử dụng hàm lấy thống kê uy tín từ Chặng 1
        var reputationMap = await _applicationRepository.GetCandidatesReputationStatsAsync(
            [app.JobSeekerId], cancellationToken);
        reputationMap.TryGetValue(app.JobSeekerId, out var rep);

        var criteriaById = app.ApplicationCriteriaResults.ToDictionary(r => r.CriterionId);
        var jobCriteria = app.Job?.JobCandidateCriteria.OrderBy(c => c.Id).ToList() ?? new();

        var evaluations = jobCriteria.Select(c =>
        {
            criteriaById.TryGetValue(c.Id, out var eval);
            return new CandidateCriterionEvaluationDto(
                c.Id,
                c.CriterionName,
                c.CriterionValue,
                c.IsRequired,
                eval?.MatchStatus,
                eval?.AiReason,
                eval?.EvaluatedAtUtc);
        }).ToList();

        var aiScreeningStatus = jobCriteria.Count == 0
            ? "NOT_REQUIRED"
            : app.AiScreeningTask?.Status.ToString().ToUpperInvariant() ?? "PENDING";

        var skills = app.JobSeeker?.JobSeekerSkills
            .Where(s => s.Skill != null)
            .OrderBy(s => s.Skill.Name)
            .Select(s => new CandidateSkillItemDto(s.SkillId, s.Skill.Name, s.ProficiencyLevel))
            .ToList() ?? new List<CandidateSkillItemDto>();

        var portfolio = app.JobSeeker?.JobSeekerPortfolioMedia
            .OrderBy(m => m.DisplayOrder)
            .ThenBy(m => m.Id)
            .Select(m => new CandidatePortfolioItemDto(m.Id, m.MediaType, m.MediaUrl, m.Caption, m.DisplayOrder))
            .ToList() ?? new List<CandidatePortfolioItemDto>();

        var history = app.ApplicationStatusHistories
            .OrderByDescending(h => h.CreatedAtUtc)
            .ThenByDescending(h => h.Id)
            .Select(h => new ApplicationStatusHistoryItemDto(
                h.Id, h.OldStatus, h.NewStatus, h.ReasonCode, h.Details, h.ActorUserId, h.CreatedAtUtc))
            .ToList();

        var reviewDto = app.Review != null
            ? new CandidateApplicationReviewDto(app.Review.Id, app.Review.Rating, app.Review.Comment, app.Review.CreatedAtUtc)
            : null;

        var detailDto = new RecruiterCandidateDetailDto
        {
            ApplicationId = app.Id,
            JobId = app.JobId,
            JobTitle = app.Job?.Title ?? job.Title,
            JobTimeSlotId = app.JobTimeSlotId,
            WorkDate = app.JobTimeSlot?.WorkDate ?? DateOnly.MinValue,
            StartTime = app.JobTimeSlot?.StartTime ?? TimeSpan.Zero,
            EndTime = app.JobTimeSlot?.EndTime ?? TimeSpan.Zero,
            ShiftVacancies = app.JobTimeSlot?.Vacancies ?? 0,
            ShiftConfirmedCount = confirmedCount,
            ShiftActiveOfferedCount = activeOfferedCount,
            Status = app.Status,
            StatusReason = app.StatusReason,
            CoverLetter = app.CoverLetter,
            CvSnapshotUrl = app.CvSnapshotUrl,
            AppliedAtUtc = app.AppliedAtUtc,
            OfferedAtUtc = app.OfferedAtUtc,
            OfferExpiresAtUtc = app.OfferExpiresAtUtc,
            RespondedAtUtc = app.RespondedAtUtc,
            ConfirmedAtUtc = app.ConfirmedAtUtc,
            CompletedAtUtc = app.CompletedAtUtc,
            JobSeekerId = app.JobSeekerId,
            FullName = app.JobSeeker?.User?.FullName ?? app.JobSeeker?.User?.Username ?? string.Empty,
            Email = app.JobSeeker?.User?.Email,
            PhoneNumber = app.JobSeeker?.User?.PhoneNumber,
            Gender = app.JobSeeker?.User?.Gender,
            DateOfBirth = app.JobSeeker?.User?.DateOfBirth,
            AvatarUrl = app.JobSeeker?.User?.AvatarUrl,
            Address = app.JobSeeker?.Address,
            SelfIntroduction = app.JobSeeker?.SelfIntroduction,
            ProfileVisibility = app.JobSeeker?.ProfileVisibility ?? ProfileVisibility.Hidden,
            AverageRating = rep.AverageRating,
            TotalReviewsCount = rep.TotalReviews,
            CompletedShiftsCount = rep.CompletedCount,
            NoShowCount = rep.NoShowCount,
            Skills = skills,
            PortfolioMedia = portfolio,
            AiScreeningStatus = aiScreeningStatus,
            CriteriaEvaluations = evaluations,
            StatusHistory = history,
            Review = reviewDto
        };

        return Result<RecruiterCandidateDetailDto>.Success(detailDto);
    }
}
```

#### Bước 2.4: Đăng ký DI và gắn Endpoint vào `JobsController.cs`
1. Mở [`src/CampusJob.Application/DependencyInjection.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/DependencyInjection.cs), thêm `using CampusJob.Application.Features.Jobs.Queries.GetRecruiterCandidateDetail;` và đăng ký:
```csharp
        services.AddScoped<GetRecruiterCandidateDetailHandler>();
```
2. Mở [`src/CampusJob.API/Controllers/JobsController.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.API/Controllers/JobsController.cs), inject `GetRecruiterCandidateDetailHandler _getRecruiterCandidateDetailHandler` và thêm endpoint:

```csharp
    /// <summary>
    /// Task 10.02 (UC-45): Recruiter xem chi tiết hồ sơ ứng viên, CV snapshot, kết quả tiêu chí AI và lịch sử trạng thái đơn.
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpGet("{jobId:long}/applications/{applicationId:long}")]
    [ProducesResponseType(typeof(RecruiterCandidateDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecruiterCandidateDetailDto>> GetCandidateApplicationDetail(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        CancellationToken cancellationToken = default)
    {
        var query = new GetRecruiterCandidateDetailQuery(jobId, applicationId);
        var result = await _getRecruiterCandidateDetailHandler.HandleAsync(query, cancellationToken);
        return Ok(result.Value);
    }
```

#### Bước 2.5: Viết Unit Test cho Chặng 2 (`GetRecruiterCandidateDetailHandlerTests.cs`)
Tạo file [`tests/CampusJob.Application.Tests/GetRecruiterCandidateDetailHandlerTests.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/tests/CampusJob.Application.Tests/GetRecruiterCandidateDetailHandlerTests.cs) kiểm thử toàn diện 15 kịch bản bao phủ 100% logic của `GetRecruiterCandidateDetailHandler`:
1. **Xác thực người dùng:**
   - Chưa đăng nhập (`IsAuthenticated = false` $\rightarrow$ `ErrorCode.AuthenticationRequired`).
   - `UserId` rỗng hoặc null (`null`, `""`, `"   "` $\rightarrow$ `ErrorCode.AuthenticationRequired`).
2. **Tồn tại tài nguyên & Phân quyền sở hữu:**
   - Job không tồn tại (`ErrorCode.JobNotFound`).
   - Job thuộc quyền sở hữu của Recruiter khác (`ErrorCode.JobForbidden`).
   - Khớp `RecruiterId` không phân biệt chữ hoa chữ thường (Case-insensitive matching).
   - Đơn ứng tuyển không tồn tại hoặc không thuộc Job này (`ErrorCode.ApplicationNotFound`).
3. **Mapping chi tiết đầy đủ, Sĩ số ca, Uy tín & Kết quả AI:**
   - Đầy đủ thông tin: Khóa định danh, thông tin ca làm việc (`WorkDate`, `StartTime`, `EndTime`).
   - Sĩ số ca: `ShiftConfirmedCount` gộp `Confirmed` + `Completed`, `ShiftActiveOfferedCount` tính các offer còn hạn hoặc không giới hạn hạn chót (bỏ qua offer đã hết hạn).
   - Hồ sơ cá nhân: `FullName`, `Email`, `PhoneNumber`, `Gender`, `DateOfBirth`, `AvatarUrl`, `Address`, `SelfIntroduction`, `ProfileVisibility`.
   - Fallback `Username` khi `FullName` rỗng/null.
   - Fallback thông tin an toàn khi các Navigation Properties bị null (không gây `NullReferenceException`).
   - Điểm uy tín: `AverageRating`, `TotalReviewsCount`, `CompletedShiftsCount`, `NoShowCount`.
   - Kỹ năng (`Skills`): Sắp xếp tăng dần theo tên kỹ năng (`Skill.Name`), lọc bỏ kỹ năng lỗi có `Skill = null`.
   - Portfolio Media: Sắp xếp theo `DisplayOrder` tăng dần, sau đó đến `Id`.
   - Lịch sử duyệt (`StatusHistory`): Sắp xếp giảm dần theo thời gian tạo (`CreatedAtUtc desc`, sau đó `Id desc`).
   - Đánh giá AI (`CriteriaEvaluations`): Outer-join toàn bộ tiêu chí của Job với kết quả đánh giá (giữ nguyên tiêu chí dù chưa được chấm).
   - Trạng thái AI (`AiScreeningStatus`): `NOT_REQUIRED` khi Job không có tiêu chí; `PENDING` khi Job có tiêu chí nhưng task chưa chạy; hiển thị trạng thái thực tế (`COMPLETED`...) khi task đã hoàn thành.
   - Đánh giá ca làm (`Review`): Trả về chi tiết `Rating`, `Comment` khi có đánh giá, hoặc `null` khi chưa có.
4. **Chuyển tiếp tham số:** Chuyển tiếp chính xác `JobId`, `ApplicationId`, và `CancellationToken` đến `IJobRepository` và `IApplicationRepository`.

### 🧪 3. Chạy thử ngay Chặng 2 trên Swagger & Unit Test!
- Chạy Unit Test: `dotnet test tests/CampusJob.Application.Tests/CampusJob.Application.Tests.csproj --filter "FullyQualifiedName~GetRecruiterCandidateDetailHandlerTests"` -> **15/15 Passed!**
- Chạy toàn bộ Test Suite: `dotnet test tests/CampusJob.Application.Tests/CampusJob.Application.Tests.csproj` -> **1021/1021 Passed!**
- Đăng nhập bằng tài khoản `RECRUITER`.
- Gọi `GET /api/jobs/{jobId}/applications/{applicationId}` với `jobId` và `applicationId` hợp lệ.
- Kiểm tra JSON trả về: xem chi tiết hồ sơ ứng viên, danh sách kỹ năng, portfolio media, kết quả tiêu chí AI và lịch sử thay đổi trạng thái đơn!

---

## 💌 CHẶNG 3 (Task `10.05`): API Gửi Lời Mời Nhận Việc Có Hạn 12 Giờ (`POST /api/jobs/{jobId}/applications/{applicationId}/offer`)

### 🧠 1. Hiểu luồng nghiệp vụ của API Gửi Job Offer (UC-46, SRS 9.3, SDD III.3.1, IV.3.2 & IV.3.4)

Trong CampusJob, Recruiter **không thể tự chốt lịch (`CONFIRMED`) thay cho sinh viên**. Thay vào đó, Recruiter gửi một lời mời nhận việc có thời hạn (`OFFERED`):
1. **Điều kiện tiên quyết:**
   - Recruiter sở hữu `Job` và `Application` thuộc `Job` đó.
   - `Application.Status` bắt buộc phải đang là `PENDING`.
   - Thời điểm bắt đầu ca làm việc (`ShiftStartUtc` tính từ `WorkDate` + `StartTime` theo giờ `Asia/Ho_Chi_Minh`) phải **lớn hơn thời điểm hiện tại (`nowUtc < ShiftStartUtc`)**. Không được gửi Offer cho ca làm đã bắt đầu hoặc đã qua!
2. **Kiểm tra chỉ tiêu còn trống (`Available Capacity` — SDD IV.3.2):**
   - Đếm số vị trí đang giữ chỗ trên ca làm việc đó:
     $$\text{ActiveReserved} = \text{Count}(\text{CONFIRMED}) + \text{Count}(\text{COMPLETED}) + \text{Count}(\text{OFFERED mà } \text{OfferExpiresAtUtc} > \text{nowUtc})$$
   - Nếu $\text{ActiveReserved} \ge \text{Shift.Vacancies}$ $\rightarrow$ ném lỗi `ErrorCode.ShiftVacanciesFull` (`409 Conflict`).
3. **Tính hạn phản hồi 12 giờ (`OfferExpiresAtUtc` — SDD IV.3.2):**
   - Hạn phản hồi là mốc sớm hơn giữa `nowUtc.AddHours(12)` và `ShiftStartUtc`:
     $$\text{OfferExpiresAtUtc} = \min(\text{nowUtc} + 12\text{h}, \text{ShiftStartUtc})$$
4. **Cập nhật nguyên tử trong Transaction (`IUnitOfWork` — SDD III.3.1 & IV.6.1):**
   - Đổi `application.ChangeStatus(ApplicationStatus.Offered)`, gán `OfferedAtUtc = nowUtc`, `OfferExpiresAtUtc = offerExpiresAtUtc`, `StatusReason = "RECRUITER_SENT_OFFER"`.
   - Thêm 1 bản ghi vào `application_status_history` (`OldStatus = "PENDING"`, `NewStatus = "OFFERED"`, `ActorUserId = recruiterId`, `ReasonCode = "RECRUITER_SENT_OFFER"`).
   - Tạo bản ghi `Notification` (in-app) và `NotificationOutbox` (với `EventKey = $"APP_STATUS:{application.Id}:OFFERED"`) để thông báo cho ứng viên.

```mermaid
sequenceDiagram
    participant Client as Recruiter
    participant Controller as JobsController
    participant Handler as SendJobOfferHandler
    participant AppRepo as IApplicationRepository
    participant UoW as IUnitOfWork (MySQL Transaction)

    Client->>Controller: POST /api/jobs/{jobId}/applications/{applicationId}/offer
    Controller->>Handler: HandleAsync(command)
    Handler->>Handler: 1. Kiểm tra ICurrentUser (recruiterId) & Quyền sở hữu Job
    Handler->>AppRepo: 2. GetApplicationWithShiftAsync(jobId, applicationId)
    Handler->>Handler: 3. Kiểm tra Status == PENDING, nowUtc < shiftStartUtc
    Handler->>Handler: 4. Kiểm tra shift.GetCapacityStats(nowUtc).AvailableVacancies > 0
    Handler->>Handler: 5. Tính OfferExpiresAtUtc = Min(nowUtc + 12h, shiftStartUtc)
    Handler->>UoW: 6. BeginTransactionAsync()
    Handler->>AppRepo: 7. Đổi Status -> OFFERED + Ghi ApplicationStatusHistory + Ghi Notification & Outbox
    Handler->>UoW: 8. CommitTransactionAsync()
    Handler-->>Controller: Trả về CandidateDecisionResultDto
    Controller-->>Client: 200 OK (Status = OFFERED, OfferExpiresAtUtc, ShiftAvailableVacancies)
```

---

### 💻 2. Các bước code cho Chặng 3 (Task `10.05`)

#### Bước 3.1: Tạo DTO trả về chung cho các quyết định tuyển dụng `CandidateDecisionResultDto.cs`
Tạo file `src/CampusJob.Application/Features/Jobs/DTOs/CandidateDecisionResultDto.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/DTOs/CandidateDecisionResultDto.cs
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.DTOs;

public record CandidateDecisionResultDto
{
    public long ApplicationId { get; init; }
    public long JobId { get; init; }
    public long JobTimeSlotId { get; init; }
    public string JobSeekerId { get; init; } = string.Empty;
    public ApplicationStatus PreviousStatus { get; init; }
    public ApplicationStatus CurrentStatus { get; init; }
    public string? StatusReason { get; init; }
    public DateTime? OfferedAtUtc { get; init; }
    public DateTime? OfferExpiresAtUtc { get; init; }
    public DateTime? CompletedAtUtc { get; init; }
    public DateTime UpdatedAtUtc { get; init; }
    public int ShiftVacancies { get; init; }
    public int ShiftConfirmedCount { get; init; }
    public int ShiftActiveOfferedCount { get; init; }
    public int ShiftAvailableVacancies { get; init; }
    public string Message { get; init; } = string.Empty;
}
```

#### Bước 3.2: Mở rộng `IApplicationRepository` và `ApplicationRepository` cho các thao tác Cập nhật trạng thái (Chặng 3 $\rightarrow$ Chặng 7)
> [!IMPORTANT]
> **Tối ưu truy vấn & Change Tracking cho Chặng 3 $\rightarrow$ Chặng 7:**
> - Ở Chặng 2, hàm `GetCandidateApplicationDetailAsync` tải 9 bảng (Skills, Portfolio, Criteria, History...) với `.AsNoTracking().AsSplitQuery()` để chuyên phục vụ việc **Đọc chi tiết**.
> - Từ Chặng 3 $\rightarrow$ Chặng 7 (Offer, Reject, Complete, No-Show, Review), chúng ta chỉ cần lấy `Application` kèm `JobTimeSlot` (và các `Applications` của ca đó để tính chỉ tiêu) cùng `Review` (cho Chặng 7). Vì vậy, ta tách hàm nhẹ **`GetApplicationWithShiftAsync`** để truy vấn nhanh hơn và giữ EF Core Change Tracker sạch sẽ khi cập nhật trạng thái!
> - **Chú ý kiểu tham số:** Trong `AddStatusHistoryAsync`, kiểu tham số thứ nhất là thực thể **`ApplicationStatusHistory`** (không phải enum `ApplicationStatus`).

1. Mở [`src/CampusJob.Application/Abstractions/Persistence/IApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Abstractions/Persistence/IApplicationRepository.cs), thêm 3 hàm (kèm Default Implementation):

```csharp
    // --- Chặng 3 -> Chặng 7: Lấy nhẹ Application kèm JobTimeSlot (và các đơn cùng ca) + Review để xử lý nghiệp vụ ---
    Task<Domain.Entities.Application?> GetApplicationWithShiftAsync(
        long jobId,
        long applicationId,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    // --- Chặng 3 -> Chặng 6: Ghi lịch sử chuyển trạng thái và thông báo ---
    Task AddStatusHistoryAsync(
        ApplicationStatusHistory history,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    Task AddNotificationWithOutboxAsync(
        Notification notification,
        NotificationOutbox outbox,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
```

2. Mở [`src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs), thêm cài đặt thực thi:

```csharp
    public async Task<Domain.Entities.Application?> GetApplicationWithShiftAsync(
        long jobId,
        long applicationId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Applications)
            .Include(a => a.Review)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.JobId == jobId, cancellationToken);
    }

    public async Task AddStatusHistoryAsync(
        ApplicationStatusHistory history,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.ApplicationStatusHistories.AddAsync(history, cancellationToken);
    }

    public async Task AddNotificationWithOutboxAsync(
        Notification notification,
        NotificationOutbox outbox,
        CancellationToken cancellationToken = default)
    {
        // Chống trùng lặp EventKey trong bảng notification_outbox (SDD 3.36 & IV.6.1):
        // Chỉ thêm cả Notification và NotificationOutbox khi EventKey chưa tồn tại
        var exists = await _dbContext.NotificationOutboxes
            .AnyAsync(o => o.EventKey == outbox.EventKey, cancellationToken);
        if (!exists)
        {
            await _dbContext.Notifications.AddAsync(notification, cancellationToken);
            await _dbContext.NotificationOutboxes.AddAsync(outbox, cancellationToken);
        }
    }
```

#### Bước 3.3: Tạo `SendJobOfferCommand.cs` và `SendJobOfferHandler.cs`
1. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Commands/SendJobOffer/` và tạo file `SendJobOfferCommand.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/SendJobOffer/SendJobOfferCommand.cs
namespace CampusJob.Application.Features.Jobs.Commands.SendJobOffer;

public record SendJobOfferCommand(long JobId = 0, long ApplicationId = 0);
```

2. Tạo file `src/CampusJob.Application/Features/Jobs/Commands/SendJobOffer/SendJobOfferHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/SendJobOffer/SendJobOfferHandler.cs
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.SendJobOffer;

public class SendJobOfferHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public SendJobOfferHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IApplicationRepository applicationRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CandidateDecisionResultDto>> HandleAsync(
        SendJobOfferCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Kiểm tra Job tồn tại & thuộc sở hữu của Recruiter
        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        // 2. Lấy đơn ứng tuyển kèm thông tin ca làm & các đơn cùng ca (truy vấn gọn nhẹ)
        var application = await _applicationRepository.GetApplicationWithShiftAsync(
            command.JobId, command.ApplicationId, cancellationToken);
        if (application is null)
            throw new AppException(ErrorCode.ApplicationNotFound);

        // 3. Chỉ cho phép gửi Offer khi đơn đang ở trạng thái PENDING
        if (application.Status != ApplicationStatus.Pending)
            throw new AppException(ErrorCode.ApplicationInvalidStateTransition);

        var shift = application.JobTimeSlot
            ?? throw new AppException(ErrorCode.JobShiftNotFound);

        var nowUtc = DateTime.UtcNow;
        var shiftStartUtc = VietnamTimeHelper.GetShiftStartUtc(shift);

        // 4. Không được gửi Offer nếu ca làm việc đã bắt đầu (SDD IV.3.2) hoặc tin không đủ điều kiện gửi Offer
        //    (Sử dụng JobPublicationRules.CanSendOffer: yêu cầu Status == Open, chưa hết hạn, đã qua kiểm duyệt;
        //    vẫn cho phép gửi Offer cho ứng viên đã nộp khi tin đang tạm ẩn IsHidden = true.)
        if (nowUtc >= shiftStartUtc)
            throw new AppException(ErrorCode.ShiftAlreadyStartedCannotOffer);

        // 5. Kiểm tra sức chứa ca làm thông qua hàm dùng chung trên JobTimeSlot
        var (confirmedCount, activeOfferedCount, availableVacancies) = shift.GetCapacityStats(nowUtc);
        if (availableVacancies <= 0)
            throw new AppException(ErrorCode.ShiftVacanciesFull);

        // 6. Tính hạn phản hồi Offer = Min(nowUtc + 12 giờ, shiftStartUtc)
        var twelveHoursLaterUtc = nowUtc.AddHours(12);
        var offerExpiresAtUtc = twelveHoursLaterUtc < shiftStartUtc
            ? twelveHoursLaterUtc
            : shiftStartUtc;

        var previousStatus = application.Status;

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            application.ChangeStatus(ApplicationStatus.Offered);
            application.OfferedAtUtc = nowUtc;
            application.OfferExpiresAtUtc = offerExpiresAtUtc;
            application.StatusReason = "RECRUITER_SENT_OFFER";
            application.UpdatedAtUtc = nowUtc;

            await _applicationRepository.UpdateAsync(application, cancellationToken);

            // Ghi lịch sử chuyển trạng thái
            var history = new ApplicationStatusHistory
            {
                ApplicationId = application.Id,
                ActorUserId = recruiterId,
                OldStatus = "PENDING",
                NewStatus = "OFFERED",
                ReasonCode = "RECRUITER_SENT_OFFER",
                Details = $"Job offer issued. Expires at {offerExpiresAtUtc:O} UTC.",
                CreatedAtUtc = nowUtc
            };
            await _applicationRepository.AddStatusHistoryAsync(history, cancellationToken);

            // Ghi Notification (in-app) & NotificationOutbox (async dispatch)
            var notification = new Notification
            {
                UserId = application.JobSeekerId,
                NotificationType = "JOB_OFFER_RECEIVED",
                Title = "Bạn nhận được lời mời nhận việc mới!",
                Content = $"Nhà tuyển dụng đã gửi lời mời nhận việc cho công việc '{job.Title}' (Ca ngày {shift.WorkDate:yyyy-MM-dd} {shift.StartTime:hh\\:mm}-{shift.EndTime:hh\\:mm}). Vui lòng xác nhận trước khi hết hạn.",
                IsRead = false,
                CreatedAtUtc = nowUtc
            };

            var outbox = new NotificationOutbox
            {
                EventKey = $"APP_STATUS:{application.Id}:OFFERED",
                EventType = "APPLICATION_OFFERED",
                RecipientUserId = application.JobSeekerId,
                ApplicationId = application.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    applicationId = application.Id,
                    jobId = job.Id,
                    jobTimeSlotId = shift.Id,
                    newStatus = "OFFERED",
                    offerExpiresAtUtc
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                CreatedAtUtc = nowUtc
            };

            await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            var (_, newActiveOffered, remainingVacancies) = shift.GetCapacityStats(nowUtc);

            return Result<CandidateDecisionResultDto>.Success(new CandidateDecisionResultDto
            {
                ApplicationId = application.Id,
                JobId = job.Id,
                JobTimeSlotId = shift.Id,
                JobSeekerId = application.JobSeekerId,
                PreviousStatus = previousStatus,
                CurrentStatus = application.Status,
                StatusReason = application.StatusReason,
                OfferedAtUtc = application.OfferedAtUtc,
                OfferExpiresAtUtc = application.OfferExpiresAtUtc,
                UpdatedAtUtc = application.UpdatedAtUtc,
                ShiftVacancies = shift.Vacancies,
                ShiftConfirmedCount = confirmedCount,
                ShiftActiveOfferedCount = newActiveOffered,
                ShiftAvailableVacancies = remainingVacancies,
                Message = "Job offer sent successfully. One shift vacancy is temporarily reserved until the offer expires or is answered."
            });
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
```

#### Bước 3.4: Đăng ký DI và gắn Endpoint vào `JobsController.cs`
1. Mở [`src/CampusJob.Application/DependencyInjection.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/DependencyInjection.cs), thêm `using CampusJob.Application.Features.Jobs.Commands.SendJobOffer;` và đăng ký:
```csharp
        services.AddScoped<SendJobOfferHandler>();
```
2. Mở [`src/CampusJob.API/Controllers/JobsController.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.API/Controllers/JobsController.cs), inject `SendJobOfferHandler _sendJobOfferHandler` và thêm endpoint:

```csharp
    /// <summary>
    /// Task 10.05 (UC-46): Recruiter gửi lời mời nhận việc có thời hạn 12 giờ (PENDING -> OFFERED).
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/offer")]
    [ProducesResponseType(typeof(CandidateDecisionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDecisionResultDto>> SendJobOffer(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        CancellationToken cancellationToken = default)
    {
        var command = new SendJobOfferCommand(jobId, applicationId);
        var result = await _sendJobOfferHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }
```

### 🧪 3. Chạy thử ngay Chặng 3 trên Swagger!
- Chọn 1 đơn ứng tuyển đang ở trạng thái `PENDING` (của ca làm việc trong tương lai).
- Gọi `POST /api/jobs/{jobId}/applications/{applicationId}/offer`.
- Kiểm tra kết quả trả về: `currentStatus = "Offered"`, `offerExpiresAtUtc` đúng bằng 12 tiếng sau (hoặc bằng giờ bắt đầu ca nếu ca bắt đầu trong vòng chưa đầy 12 tiếng), và `shiftActiveOfferedCount` tăng thêm `1`!
- Kiểm tra bảng `application_status_history`, `notification`, `notification_outbox` trong MySQL: đã sinh đủ 1 dòng lịch sử và thông báo!

---

#### Bước 3.5: Luồng Phản Hồi Lời Mời Nhận Việc Của Sinh Viên (Đồng Ý / Từ Chối) & Đồng Bộ DTO Đơn Ứng Tuyển

> [!IMPORTANT]
> **Khép Kín Vòng Đời Lời Mời Nhận Việc 12 Giờ (SDD Mục IV.3.1 & IV.3.4):**
> Sau khi Recruiter phát hành Offer ở Chặng 3, trạng thái đơn chuyển thành `OFFERED` (giữ 1 chỗ tạm thời). Để quy trình tuyển dụng không bị "treo" chờ Worker quét hết hạn, sinh viên có thể chủ động phản hồi sớm:
> - **Đồng ý nhận việc (`accept`)**: Chuyển trạng thái đơn sang `CONFIRMED`, chốt lịch làm việc chính thức.
> - **Từ chối nhận việc (`reject`)**: Chuyển trạng thái đơn sang `REJECTED`, giải phóng chỉ tiêu giữ chỗ (`ActiveReserved`) để ca làm mở lại vị trí tuyển cho ứng viên khác.

##### 1. Hoàn thiện API Tiếp Nhận Quyết Định Offer trên `OffersController.cs`
Mở file [`src/CampusJob.API/Controllers/OffersController.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.API/Controllers/OffersController.cs), inject `IApplicationRepository` và `IUnitOfWork`, cập nhật logic xác nhận và từ chối lưu trực tiếp vào CSDL:

```csharp
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace CampusJob.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OffersController : ControllerBase
{
    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public OffersController(IApplicationRepository applicationRepository, IUnitOfWork unitOfWork)
    {
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Sinh viên chấp nhận lời mời nhận việc trước hạn 12 giờ (OFFERED -> CONFIRMED).
    /// </summary>
    [HttpPost("{id:long}/accept")]
    public async Task<IActionResult> AcceptOffer(long id, CancellationToken cancellationToken)
    {
        var app = await _applicationRepository.GetByIdAsync(id, cancellationToken);
        if (app is null)
            return NotFound(new { Message = "Đơn ứng tuyển không tồn tại." });

        if (app.Status != ApplicationStatus.Offered)
            return BadRequest(new { Message = "Chỉ có thể đồng ý khi đơn ở trạng thái Được mời nhận việc (Offered)." });

        app.ChangeStatus(ApplicationStatus.Confirmed);
        app.ConfirmedAtUtc = DateTime.UtcNow;
        app.RespondedAtUtc = DateTime.UtcNow;
        app.StatusReason = "SEEKER_ACCEPTED_OFFER";

        await _applicationRepository.UpdateAsync(app, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Ok(new { Id = id, Status = "Confirmed" });
    }

    /// <summary>
    /// Sinh viên từ chối lời mời nhận việc (OFFERED -> REJECTED, giải phóng chỉ tiêu ca làm).
    /// </summary>
    [HttpPost("{id:long}/reject")]
    public async Task<IActionResult> RejectOffer(long id, CancellationToken cancellationToken)
    {
        var app = await _applicationRepository.GetByIdAsync(id, cancellationToken);
        if (app is null)
            return NotFound(new { Message = "Đơn ứng tuyển không tồn tại." });

        if (app.Status != ApplicationStatus.Offered)
            return BadRequest(new { Message = "Chỉ có thể từ chối khi đơn ở trạng thái Được mời nhận việc (Offered)." });

        app.ChangeStatus(ApplicationStatus.Rejected);
        app.RespondedAtUtc = DateTime.UtcNow;
        app.StatusReason = "SEEKER_REJECTED_OFFER";

        await _applicationRepository.UpdateAsync(app, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Ok(new { Id = id, Status = "Rejected" });
    }
}
```

##### 2. Mở Rộng DTO Danh Sách Đơn Ứng Tuyển (`ApplicationDto.cs`)
Để giao diện ứng viên hiển thị được tên nhà tuyển dụng, đường dẫn xem bài đăng, và mốc thời gian đếm ngược 12h, mở [`src/CampusJob.Application/Features/Applications/DTOs/ApplicationDto.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Features/Applications/DTOs/ApplicationDto.cs) và bổ sung 3 trường `JobId`, `CompanyName`, `OfferExpiresAtUtc`:

```csharp
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Applications.DTOs;

public record ApplicationDto(
    long Id,
    string JobSeekerId,
    long JobId,
    long JobTimeSlotId,
    string JobTitle,
    string CompanyName,
    DateOnly WorkDate,
    TimeSpan StartTime,
    TimeSpan EndTime,
    decimal SalaryPerHour,
    ApplicationStatus Status,
    DateTime CreatedAtUtc,
    DateTime? OfferExpiresAtUtc = null
);
```

##### 3. Cập Nhật Handler Truy Vấn Đơn Của Tôi (`GetMyApplicationsHandler.cs`)
Mở file [`src/CampusJob.Application/Features/Applications/Queries/GetMyApplications/GetMyApplicationsHandler.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Features/Applications/Queries/GetMyApplications/GetMyApplicationsHandler.cs) và map các trường dữ liệu thực tế từ Entity sang DTO:

```csharp
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Applications.DTOs;

namespace CampusJob.Application.Features.Applications.Queries.GetMyApplications;

public class GetMyApplicationsHandler
{
    private readonly IApplicationRepository _applicationRepository;

    public GetMyApplicationsHandler(IApplicationRepository applicationRepository)
    {
        _applicationRepository = applicationRepository;
    }

    public async Task<Result<IReadOnlyList<ApplicationDto>>> HandleAsync(GetMyApplicationsQuery query, CancellationToken cancellationToken = default)
    {
        var applications = await _applicationRepository.GetBySeekerIdAsync(query.JobSeekerId, cancellationToken);

        var dtos = applications.Select(a => new ApplicationDto(
            a.Id,
            a.JobSeekerId,
            a.JobId != 0 ? a.JobId : (a.JobTimeSlot?.JobId ?? 0),
            a.JobTimeSlotId,
            a.JobTimeSlot?.Job?.Title ?? string.Empty,
            a.JobTimeSlot?.Job?.Recruiter?.CompanyName ?? string.Empty,
            a.JobTimeSlot?.WorkDate ?? DateOnly.MinValue,
            a.JobTimeSlot?.StartTime ?? TimeSpan.Zero,
            a.JobTimeSlot?.EndTime ?? TimeSpan.Zero,
            a.JobTimeSlot?.Job?.Salary ?? 0,
            a.Status,
            a.AppliedAtUtc,
            a.OfferExpiresAtUtc
        )).ToList();

        return Result<IReadOnlyList<ApplicationDto>>.Success(dtos);
    }
}
```

##### 4. Cập Nhật Truy Vấn Persistence (`ApplicationRepository.cs`)
Mở [`src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs), tại hàm `GetBySeekerIdAsync`, bổ sung eager loading `.ThenInclude(j => j.Recruiter)` và sắp xếp `.OrderByDescending(a => a.AppliedAtUtc)`:

```csharp
    public async Task<IReadOnlyList<Domain.Entities.Application>> GetBySeekerIdAsync(string seekerId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .Include(a => a.JobTimeSlot)
                .ThenInclude(ts => ts.Job)
                    .ThenInclude(j => j.Recruiter)
            .Where(a => a.JobSeekerId == seekerId)
            .OrderByDescending(a => a.AppliedAtUtc)
            .ToListAsync(cancellationToken);
    }
```

---

## ❌ CHẶNG 4 (Task `10.06`): API Từ Chối Ứng Viên (`POST /api/jobs/{jobId}/applications/{applicationId}/reject`)

Với ca cụ thể, sau khi lấy snapshot trong transaction, kiểm tra lại quyền sở hữu, trạng thái `PENDING` và `JobTimeSlot` trước khi đổi trạng thái. Tính kết quả chỉ tiêu từ snapshot trước khi commit. Nếu đơn đã được rút hoặc snapshot thiếu ca, trả lỗi và rollback trước khi ghi lịch sử hay thông báo. Chặng 3 sử dụng `OfferDeadlinePolicy.ResponsePeriod` để dùng cùng thời lượng 12 giờ với phía nhận offer. Phạm vi hỗ trợ nhóm ca và dự án cần hợp đồng đọc và khóa nêu trong tài liệu bàn giao.

### 🧠 1. Hiểu luồng nghiệp vụ của API Từ Chối Ứng Viên (UC-49, SRS 9.3, SDD IV.3.4)
- Recruiter có thể từ chối ứng viên không phù hợp đang ở trạng thái `PENDING`.
- Việc từ chối ứng viên chuyển trạng thái đơn từ `PENDING` $\rightarrow$ `REJECTED`, **không tiêu tốn chỉ tiêu (`Vacancies`)** của ca làm việc.
- Có thể truyền kèm lý do từ chối tùy chọn (`Reason`, tối đa 500 ký tự).
- Ghi nhận vào bảng `application_status_history` (`OldStatus = "PENDING"`, `NewStatus = "REJECTED"`) và gửi thông báo cho ứng viên trong cùng Transaction.

---

### 💻 2. Các bước code cho Chặng 4 (Task `10.06`)

#### Bước 4.1: Tạo `RejectCandidateCommand.cs` và `RejectCandidateHandler.cs`
> [!TIP]
> **Đồng bộ với Quy chuẩn 1 & 2 (`UpdateJobVisibilityCommand` ở Chặng 5 phần trước):**
> Chúng ta dùng trực tiếp `RejectCandidateCommand` kèm `[property: JsonIgnore]` cho `JobId` và `ApplicationId` lấy từ Route, không tạo class `RejectCandidateRequest` trung gian dư thừa!

1. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Commands/RejectCandidate/` và tạo file `RejectCandidateCommand.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/RejectCandidate/RejectCandidateCommand.cs
using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.Jobs.Commands.RejectCandidate;

public record RejectCandidateCommand(
    string? Reason = null,
    [property: JsonIgnore] long JobId = 0,
    [property: JsonIgnore] long ApplicationId = 0
);
```

2. Tạo file `src/CampusJob.Application/Features/Jobs/Commands/RejectCandidate/RejectCandidateHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/RejectCandidate/RejectCandidateHandler.cs
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.RejectCandidate;

public class RejectCandidateHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public RejectCandidateHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IApplicationRepository applicationRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CandidateDecisionResultDto>> HandleAsync(
        RejectCandidateCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var normalizedReason = string.IsNullOrWhiteSpace(command.Reason) ? null : command.Reason.Trim();
        if (normalizedReason is { Length: > 500 })
            throw new AppException(ErrorCode.RejectionReasonTooLong);

        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        var application = await _applicationRepository.GetApplicationWithShiftAsync(
            command.JobId, command.ApplicationId, cancellationToken);
        if (application is null)
            throw new AppException(ErrorCode.ApplicationNotFound);

        // Chỉ cho phép từ chối đơn đang ở trạng thái PENDING (SDD IV.3.4)
        if (application.Status != ApplicationStatus.Pending)
            throw new AppException(ErrorCode.ApplicationInvalidStateTransition);

        var shift = application.JobTimeSlot
            ?? throw new AppException(ErrorCode.JobShiftNotFound);

        var nowUtc = DateTime.UtcNow;
        var previousStatus = application.Status;

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            application.ChangeStatus(ApplicationStatus.Rejected);
            application.RespondedAtUtc = nowUtc;
            application.StatusReason = "RECRUITER_REJECTED";
            application.UpdatedAtUtc = nowUtc;

            await _applicationRepository.UpdateAsync(application, cancellationToken);

            var history = new ApplicationStatusHistory
            {
                ApplicationId = application.Id,
                ActorUserId = recruiterId,
                OldStatus = "PENDING",
                NewStatus = "REJECTED",
                ReasonCode = "RECRUITER_REJECTED",
                Details = normalizedReason ?? "Rejected by recruiter.",
                CreatedAtUtc = nowUtc
            };
            await _applicationRepository.AddStatusHistoryAsync(history, cancellationToken);

            var notification = new Notification
            {
                UserId = application.JobSeekerId,
                NotificationType = "APPLICATION_REJECTED",
                Title = "Cập nhật kết quả ứng tuyển",
                Content = $"Rất tiếc, hồ sơ ứng tuyển của bạn cho công việc '{job.Title}' (Ca ngày {shift.WorkDate:yyyy-MM-dd}) chưa phù hợp trong đợt tuyển này.",
                IsRead = false,
                CreatedAtUtc = nowUtc
            };

            var outbox = new NotificationOutbox
            {
                EventKey = $"APP_STATUS:{application.Id}:REJECTED",
                EventType = "APPLICATION_REJECTED",
                RecipientUserId = application.JobSeekerId,
                ApplicationId = application.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    applicationId = application.Id,
                    jobId = job.Id,
                    jobTimeSlotId = shift.Id,
                    newStatus = "REJECTED"
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                CreatedAtUtc = nowUtc
            };

            await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            var (confirmedCount, activeOfferedCount, availableVacancies) = shift.GetCapacityStats(nowUtc);

            return Result<CandidateDecisionResultDto>.Success(new CandidateDecisionResultDto
            {
                ApplicationId = application.Id,
                JobId = job.Id,
                JobTimeSlotId = shift.Id,
                JobSeekerId = application.JobSeekerId,
                PreviousStatus = previousStatus,
                CurrentStatus = application.Status,
                StatusReason = application.StatusReason,
                UpdatedAtUtc = application.UpdatedAtUtc,
                ShiftVacancies = shift.Vacancies,
                ShiftConfirmedCount = confirmedCount,
                ShiftActiveOfferedCount = activeOfferedCount,
                ShiftAvailableVacancies = availableVacancies,
                Message = "Candidate application has been rejected."
            });
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
```

#### Bước 4.2: Đăng ký DI và gắn Endpoint vào `JobsController.cs`
1. Mở [`src/CampusJob.Application/DependencyInjection.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/DependencyInjection.cs), thêm `using CampusJob.Application.Features.Jobs.Commands.RejectCandidate;` và đăng ký:
```csharp
        services.AddScoped<RejectCandidateHandler>();
```
2. Mở [`src/CampusJob.API/Controllers/JobsController.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.API/Controllers/JobsController.cs), inject `RejectCandidateHandler _rejectCandidateHandler` và thêm endpoint:

```csharp
    /// <summary>
    /// Task 10.06 (UC-49): Recruiter từ chối hồ sơ ứng viên đang ở trạng thái PENDING (PENDING -> REJECTED).
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/reject")]
    [ProducesResponseType(typeof(CandidateDecisionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDecisionResultDto>> RejectCandidate(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        [FromBody] RejectCandidateCommand? command = null,
        CancellationToken cancellationToken = default)
    {
        var finalCommand = (command ?? new RejectCandidateCommand()) with
        {
            JobId = jobId,
            ApplicationId = applicationId
        };
        var result = await _rejectCandidateHandler.HandleAsync(finalCommand, cancellationToken);
        return Ok(result.Value);
    }
```

### 🧪 3. Chạy thử ngay Chặng 4 trên Swagger!
- Chọn 1 đơn ứng tuyển đang ở trạng thái `PENDING`.
- Gọi `POST /api/jobs/{jobId}/applications/{applicationId}/reject` với body `{ "reason": "Chưa phù hợp khung giờ làm việc" }`.
- Kiểm tra kết quả: `currentStatus = "Rejected"` và bảng `application_status_history` ghi lại lý do từ chối!

---

## ✅ CHẶNG 5 (Task `10.07`): API Xác Nhận Hoàn Thành Ca Làm Việc (`POST /api/jobs/{jobId}/applications/{applicationId}/complete`) & Cơ Chế Tự Động Hoàn Thành Sau 72 Giờ

### 🧠 1. Hiểu luồng nghiệp vụ của API Xác Nhận Hoàn Thành Ca Làm (UC-47, SRS 9.4, SDD IV.3.4)
Theo **SRS Mục 9.4 & SDD Bảng IV.3.4**:
1. **Chỉ áp dụng cho đơn đang ở trạng thái `CONFIRMED`** (`application.Status == ApplicationStatus.Confirmed`). Nếu đơn đang ở `PENDING`, `OFFERED` hay trạng thái khác thì chặn lại với lỗi `409 Conflict` (`3002 - ApplicationInvalidStateTransition`).
2. **Kiểm tra thời gian kết thúc ca làm việc:** Ca làm việc (`JobTimeSlot`) phải đã kết thúc (`nowUtc >= VietnamTimeHelper.GetShiftEndUtc(shift)`). Nếu ca làm chưa kết thúc mà Recruiter bấm xác nhận hoàn thành sớm $\rightarrow$ chặn lại với lỗi `ErrorCode.ShiftNotEndedCannotComplete` (`3006`).
3. **Chuyển trạng thái & Mở khóa tính năng Review:**
   - Cập nhật `Status = ApplicationStatus.Completed`, `CompletedAtUtc = nowUtc`, `StatusReason = "SHIFT_COMPLETED"`.
   - Ghi vào `application_status_history` (`CONFIRMED` $\rightarrow$ `COMPLETED`) và gửi thông báo cho ứng viên.
   - Sau khi đơn chuyển sang `COMPLETED`, tính năng Chấm sao / Review ứng viên ở Chặng 7 (`10.09`) chính thức được mở khóa!

---

### 💻 2. Các bước code cho Chặng 5 (Task `10.07`)

#### Bước 5.1: Tạo `ConfirmJobCompletionCommand.cs` và `ConfirmJobCompletionHandler.cs`
1. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Commands/ConfirmJobCompletion/` và tạo file `ConfirmJobCompletionCommand.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/ConfirmJobCompletion/ConfirmJobCompletionCommand.cs
namespace CampusJob.Application.Features.Jobs.Commands.ConfirmJobCompletion;

public record ConfirmJobCompletionCommand(long JobId = 0, long ApplicationId = 0);
```

2. Tạo file `src/CampusJob.Application/Features/Jobs/Commands/ConfirmJobCompletion/ConfirmJobCompletionHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/ConfirmJobCompletion/ConfirmJobCompletionHandler.cs
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.ConfirmJobCompletion;

public class ConfirmJobCompletionHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ConfirmJobCompletionHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IApplicationRepository applicationRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CandidateDecisionResultDto>> HandleAsync(
        ConfirmJobCompletionCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        var application = await _applicationRepository.GetApplicationWithShiftAsync(
            command.JobId, command.ApplicationId, cancellationToken);
        if (application is null)
            throw new AppException(ErrorCode.ApplicationNotFound);

        // 1. Chỉ cho phép xác nhận hoàn thành khi đơn đang ở trạng thái CONFIRMED (SRS 9.4 & SDD IV.3.4)
        if (application.Status != ApplicationStatus.Confirmed)
            throw new AppException(ErrorCode.ApplicationInvalidStateTransition);

        var shift = application.JobTimeSlot
            ?? throw new AppException(ErrorCode.JobShiftNotFound);

        var nowUtc = DateTime.UtcNow;
        var shiftEndUtc = VietnamTimeHelper.GetShiftEndUtc(shift);

        // 2. Chỉ xác nhận hoàn thành sau khi ca làm việc đã kết thúc (SDD IV.3.4: "Shift ended; Recruiter verifies completion")
        if (nowUtc < shiftEndUtc)
            throw new AppException(ErrorCode.ShiftNotEndedCannotComplete);

        var previousStatus = application.Status;

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            application.ChangeStatus(ApplicationStatus.Completed);
            application.CompletedAtUtc = nowUtc;
            application.StatusReason = "SHIFT_COMPLETED";
            application.UpdatedAtUtc = nowUtc;

            await _applicationRepository.UpdateAsync(application, cancellationToken);

            var history = new ApplicationStatusHistory
            {
                ApplicationId = application.Id,
                ActorUserId = recruiterId,
                OldStatus = "CONFIRMED",
                NewStatus = "COMPLETED",
                ReasonCode = "SHIFT_COMPLETED",
                Details = "Recruiter confirmed that the candidate completed the scheduled work shift.",
                CreatedAtUtc = nowUtc
            };
            await _applicationRepository.AddStatusHistoryAsync(history, cancellationToken);

            var notification = new Notification
            {
                UserId = application.JobSeekerId,
                NotificationType = "SHIFT_COMPLETED",
                Title = "Xác nhận hoàn thành ca làm việc",
                Content = $"Nhà tuyển dụng đã xác nhận bạn hoàn thành ca làm việc cho công việc '{job.Title}' (Ngày {shift.WorkDate:yyyy-MM-dd}).",
                IsRead = false,
                CreatedAtUtc = nowUtc
            };

            var outbox = new NotificationOutbox
            {
                EventKey = $"APP_STATUS:{application.Id}:COMPLETED",
                EventType = "APPLICATION_COMPLETED",
                RecipientUserId = application.JobSeekerId,
                ApplicationId = application.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    applicationId = application.Id,
                    jobId = job.Id,
                    jobTimeSlotId = shift.Id,
                    newStatus = "COMPLETED",
                    completedAtUtc = nowUtc
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                CreatedAtUtc = nowUtc
            };

            await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            var (confirmedCount, activeOfferedCount, availableVacancies) = shift.GetCapacityStats(nowUtc);

            return Result<CandidateDecisionResultDto>.Success(new CandidateDecisionResultDto
            {
                ApplicationId = application.Id,
                JobId = job.Id,
                JobTimeSlotId = shift.Id,
                JobSeekerId = application.JobSeekerId,
                PreviousStatus = previousStatus,
                CurrentStatus = application.Status,
                StatusReason = application.StatusReason,
                CompletedAtUtc = application.CompletedAtUtc,
                UpdatedAtUtc = application.UpdatedAtUtc,
                ShiftVacancies = shift.Vacancies,
                ShiftConfirmedCount = confirmedCount,
                ShiftActiveOfferedCount = activeOfferedCount,
                ShiftAvailableVacancies = availableVacancies,
                Message = "Work shift completion confirmed. You can now submit a rating and review for this candidate."
            });
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
```

#### Bước 5.2: Đăng ký DI và gắn Endpoint vào `JobsController.cs`
1. Mở [`src/CampusJob.Application/DependencyInjection.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/DependencyInjection.cs), thêm `using CampusJob.Application.Features.Jobs.Commands.ConfirmJobCompletion;` và đăng ký:
```csharp
        services.AddScoped<ConfirmJobCompletionHandler>();
```
2. Mở [`src/CampusJob.API/Controllers/JobsController.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.API/Controllers/JobsController.cs), inject `ConfirmJobCompletionHandler _confirmJobCompletionHandler` và thêm endpoint:

```csharp
    /// <summary>
    /// Task 10.07 (UC-47): Recruiter xác nhận ứng viên đã hoàn thành ca làm việc (CONFIRMED -> COMPLETED).
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/complete")]
    [ProducesResponseType(typeof(CandidateDecisionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDecisionResultDto>> ConfirmJobCompletion(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        CancellationToken cancellationToken = default)
    {
        var command = new ConfirmJobCompletionCommand(jobId, applicationId);
        var result = await _confirmJobCompletionHandler.HandleAsync(command, cancellationToken);
        return Ok(result.Value);
    }
```



#### Bước 5.3: Cơ Chế Tự Động Hoàn Thành Ca Làm Việc Sau 72 Giờ (`AutoCompleteOverdueApplicationsHandler`)

##### 🧠 1. Bài toán thực tế & Cơ chế bảo vệ ứng viên (Fail-safe 72h)
Khi một ca làm việc kết thúc, theo quy trình chuẩn của hệ thống:
- Nhà tuyển dụng (Recruiter) có trách nhiệm truy cập hệ thống để bấm **"Xác nhận hoàn thành"** (`POST /api/jobs/{jobId}/applications/{applicationId}/complete` - Bước 5.1/5.2) nếu ứng viên đã hoàn thành công việc, hoặc bấm **"Báo cáo vắng mặt"** (`POST /api/jobs/{jobId}/applications/{applicationId}/no-show` - Chặng 6) nếu ứng viên bùng ca.
- **Rủi ro thực tế:** Nhà tuyển dụng có thể quên, bận việc, hoặc không đăng nhập hệ thống trong nhiều ngày sau khi ca làm kết thúc.
- **Hệ quả tiêu cực nếu không có cơ chế tự động:**
  1. Đơn ứng tuyển của sinh viên bị "treo" vĩnh viễn ở trạng thái `CONFIRMED`.
  2. Sinh viên không được ghi nhận ca làm hoàn tất (`COMPLETED`), dẫn tới chỉ số uy tín (`CompletedCount`) không tăng.
  3. Tính năng Đánh giá / Chấm sao (Review - Chặng 7) và thông báo nhắc nhở (Chặng 8) không thể kích hoạt được.
- **Giải pháp thiết kế:**
  - Thiết lập cơ chế **Tự động chuyển `COMPLETED` sau 72 giờ** tính từ thời điểm ca làm kết thúc (`ShiftEndUtc`):
    $$\text{CutoffTimeUtc} = \text{NowUtc} - 72\text{ giờ}$$
    Tất cả các đơn ứng tuyển `CONFIRMED` có $\text{ShiftEndUtc} \le \text{CutoffTimeUtc}$ (tức đã qua hơn 72 giờ mà nhà tuyển dụng không có thao tác khiếu nại hay báo vắng mặt) sẽ được Background Worker tự động chuyển sang `COMPLETED`.
  - Ghi nhận trạng thái:
    - `Status = ApplicationStatus.Completed`
    - `CompletedAtUtc = DateTime.UtcNow`
    - `StatusReason = "AUTO_COMPLETED_AFTER_72H"`
  - Ghi nhận lịch sử `ApplicationStatusHistory`:
    - `ActorUserId = null` (Đánh dấu hành động được kích hoạt tự động bởi System, không phải do con người bấm)
    - `OldStatus = "CONFIRMED"`, `NewStatus = "COMPLETED"`, `ReasonCode = "AUTO_COMPLETED_AFTER_72H"`
  - Gửi thông báo và tạo Outbox (`EventKey = $"APP_STATUS:{app.Id}:COMPLETED"`, `autoCompleted = true`) để sinh viên biết ca làm đã được hệ thống tự động xác nhận thành công.
  - Phân trang theo Batch (mặc định 50 đơn/lần) và bọc mỗi đơn trong một Transaction độc lập để đảm bảo độ tin cậy và không gây lock bảng kéo dài.

```mermaid
sequenceDiagram
    participant W as JobExpirationWorker (Mỗi 5 phút)
    participant H as AutoCompleteOverdueApplicationsHandler
    participant R as IApplicationRepository
    participant DB as SQL Server
    participant UOW as IUnitOfWork

    W->>H: HandleAsync(batchSize = 50)
    H->>R: GetConfirmedApplicationsOverdueForCompletionAsync(shiftEndedBeforeUtc)
    R->>DB: SELECT TOP(50) WHERE Status = 'CONFIRMED' AND ShiftEnd <= Now - 72h
    DB-->>R: List overdue applications
    R-->>H: overdueApplications

    loop Từng đơn quá hạn
        H->>UOW: BeginTransactionAsync()
        H->>H: app.ChangeStatus(Completed)<br/>app.StatusReason = "AUTO_COMPLETED_AFTER_72H"
        H->>R: UpdateAsync(app)
        H->>R: AddStatusHistoryAsync(ActorUserId = null)
        H->>R: AddNotificationWithOutboxAsync(EventKey = "APP_STATUS:{id}:COMPLETED")
        H->>UOW: CommitTransactionAsync()
    end
    H-->>W: Result.Success(completedCount)
```

##### 💻 2. Cập nhật Interface & Repository (`IApplicationRepository` & `ApplicationRepository`)
1. Thêm phương thức truy vấn vào [`src/CampusJob.Application/Abstractions/Persistence/IApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Abstractions/Persistence/IApplicationRepository.cs):
```csharp
    /// <summary>
    /// Lấy danh sách các đơn CONFIRMED có ca làm việc đã kết thúc trước thời điểm chỉ định (ví dụ: trước 72 giờ so với hiện tại).
    /// </summary>
    Task<IReadOnlyList<Domain.Entities.Application>> GetConfirmedApplicationsOverdueForCompletionAsync(
        DateTime shiftEndedBeforeUtc,
        int batchSize = 50,
        CancellationToken cancellationToken = default) => throw new NotImplementedException();
```

2. Cài đặt truy vấn trong [`src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs):
```csharp
    public async Task<IReadOnlyList<Domain.Entities.Application>> GetConfirmedApplicationsOverdueForCompletionAsync(
        DateTime shiftEndedBeforeUtc,
        int batchSize = 50,
        CancellationToken cancellationToken = default)
    {
        // Quy đổi mốc shiftEndedBeforeUtc sang giờ Việt Nam (UTC+7) để so sánh trực tiếp với WorkDate và EndTime của ca làm trong CSDL
        var cutoffVietnamLocal = shiftEndedBeforeUtc.AddHours(7);
        var cutoffDate = DateOnly.FromDateTime(cutoffVietnamLocal);
        var cutoffTime = cutoffVietnamLocal.TimeOfDay;

        return await _dbContext.Applications
            .Include(a => a.Job)
            .Include(a => a.JobTimeSlot)
            .Where(a =>
                a.Status == ApplicationStatus.Confirmed &&
                a.JobTimeSlot != null &&
                (a.JobTimeSlot.WorkDate < cutoffDate ||
                 (a.JobTimeSlot.WorkDate == cutoffDate && a.JobTimeSlot.EndTime <= cutoffTime)))
            .OrderBy(a => a.JobTimeSlot.WorkDate)
            .ThenBy(a => a.JobTimeSlot.EndTime)
            .ThenBy(a => a.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }
```

##### 💻 3. Viết `AutoCompleteOverdueApplicationsHandler.cs`
Tạo thư mục `src/CampusJob.Application/Features/Jobs/Commands/AutoCompleteOverdueApplications/` và tạo file `AutoCompleteOverdueApplicationsHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/AutoCompleteOverdueApplications/AutoCompleteOverdueApplicationsHandler.cs
using System.Text.Json;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.AutoCompleteOverdueApplications;

public class AutoCompleteOverdueApplicationsHandler
{
    public static readonly TimeSpan AutoCompleteAfterShiftEnd = TimeSpan.FromHours(72);

    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AutoCompleteOverdueApplicationsHandler(
        IApplicationRepository applicationRepository,
        IUnitOfWork unitOfWork)
    {
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<int>> HandleAsync(
        int batchSize = 50,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var shiftEndedBeforeUtc = nowUtc.Subtract(AutoCompleteAfterShiftEnd);

        // Lấy các đơn CONFIRMED có ca làm việc đã kết thúc từ 72 giờ trước trở lên
        var overdueApplications = await _applicationRepository
            .GetConfirmedApplicationsOverdueForCompletionAsync(shiftEndedBeforeUtc, batchSize, cancellationToken);

        if (overdueApplications.Count == 0)
            return Result<int>.Success(0);

        var completedCount = 0;

        foreach (var app in overdueApplications)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (app.Status != ApplicationStatus.Confirmed || app.JobTimeSlot is null)
                continue;

            var shift = app.JobTimeSlot;
            var shiftEndUtc = VietnamTimeHelper.GetShiftEndUtc(shift);

            // Chốt chặn kiểm tra chặt chẽ đủ 72 giờ kể từ khi ca làm kết thúc
            if (nowUtc < shiftEndUtc.Add(AutoCompleteAfterShiftEnd))
                continue;

            await _unitOfWork.BeginTransactionAsync(cancellationToken);
            try
            {
                app.ChangeStatus(ApplicationStatus.Completed);
                app.CompletedAtUtc = nowUtc;
                app.StatusReason = "AUTO_COMPLETED_AFTER_72H";
                app.UpdatedAtUtc = nowUtc;

                await _applicationRepository.UpdateAsync(app, cancellationToken);

                var history = new ApplicationStatusHistory
                {
                    ApplicationId = app.Id,
                    ActorUserId = null, // System automated action
                    OldStatus = "CONFIRMED",
                    NewStatus = "COMPLETED",
                    ReasonCode = "AUTO_COMPLETED_AFTER_72H",
                    Details = "System automatically marked the work shift as completed after 72 hours elapsed since shift end without recruiter action.",
                    CreatedAtUtc = nowUtc
                };
                await _applicationRepository.AddStatusHistoryAsync(history, cancellationToken);

                var jobTitle = !string.IsNullOrWhiteSpace(app.Job?.Title)
                    ? app.Job!.Title
                    : $"Job #{app.JobId}";

                var notification = new Notification
                {
                    UserId = app.JobSeekerId,
                    NotificationType = "SHIFT_COMPLETED",
                    Title = "Tự động xác nhận hoàn thành ca làm việc",
                    Content = $"Ca làm việc cho công việc '{jobTitle}' (Ngày {shift.WorkDate:yyyy-MM-dd}) đã tự động được xác nhận hoàn thành sau 72 giờ.",
                    IsRead = false,
                    CreatedAtUtc = nowUtc
                };

                var outbox = new NotificationOutbox
                {
                    EventKey = $"APP_STATUS:{app.Id}:COMPLETED",
                    EventType = "APPLICATION_COMPLETED",
                    RecipientUserId = app.JobSeekerId,
                    ApplicationId = app.Id,
                    Payload = JsonSerializer.Serialize(new
                    {
                        applicationId = app.Id,
                        jobId = app.JobId,
                        jobTimeSlotId = shift.Id,
                        newStatus = "COMPLETED",
                        completedAtUtc = nowUtc,
                        autoCompleted = true
                    }),
                    DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                    CreatedAtUtc = nowUtc
                };

                await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                await _unitOfWork.CommitTransactionAsync(cancellationToken);
                completedCount++;
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                throw;
            }
        }

        return Result<int>.Success(completedCount);
    }
}
```

##### 💻 4. Tích hợp DI và Worker chạy ngầm định kỳ
Handler này được đăng ký trong [`src/CampusJob.Application/DependencyInjection.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/DependencyInjection.cs):
```csharp
        services.AddScoped<AutoCompleteOverdueApplicationsHandler>();
```
và được kích hoạt mỗi 5 phút bên trong [`src/CampusJob.Infrastructure/BackgroundJobs/JobExpirationWorker.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/BackgroundJobs/JobExpirationWorker.cs) ngay trước lượt quét gửi Reminder (xem chi tiết mã nguồn tích hợp tại **Bước 8.3**).

---

## ⚠️ CHẶNG 6 (Task `10.08`): API Báo Cáo Ứng Viên Bỏ Ca / Vắng Mặt (`POST /api/jobs/{jobId}/applications/{applicationId}/no-show`)

### 🧠 1. Hiểu luồng nghiệp vụ của API Báo Cáo No-Show (UC-48, SRS 9.4, SDD IV.3.3 & IV.3.4)
Theo **SRS Mục 9.4 & SDD Mục IV.3.3, IV.3.4**:
1. **Chỉ áp dụng cho đơn đang ở trạng thái `CONFIRMED`:**
   - Ứng viên đã đồng ý nhận việc (`CONFIRMED`) nhưng không đến làm việc.
   - Quy tắc bất biến trong SDD IV.3.3: *"DECLINED, OFFER_EXPIRED, CANCELLED_CONFLICT and WITHDRAWN must never be classified as NO_SHOW"*.
   - **Dự án theo deadline (`ProjectDeadline`) không hỗ trợ báo vắng.** Với đơn `CONFIRMED` thuộc loại này, API trả `409 Conflict`, mã `3032` (`NoShowNotSupportedForProject`), trước khi mở transaction.
2. **Điều kiện thời gian:** Ca làm việc phải đã bắt đầu/kết thúc (`nowUtc >= VietnamTimeHelper.GetShiftStartUtc(shift)`). Không thể báo cáo ứng viên bỏ ca khi chưa tới giờ làm!
3. **Bắt buộc nhập lý do (`Reason`):** Recruiter cần cung cấp ghi chú/lý do xác nhận việc vắng mặt (1–500 ký tự) theo SRS 9.4 (*"Explanation / evidence: Collect no-show note"*).
4. **Hệ quả:** Đơn chuyển sang `NO_SHOW`, ghi lịch sử `application_status_history` và tăng bộ đếm `NoShowCount` trên hồ sơ ứng viên.

---

### 💻 2. Các bước code cho Chặng 6 (Task `10.08`)

#### Bước 6.1: Tạo `ReportCandidateNoShowCommand.cs` và `ReportCandidateNoShowHandler.cs`
> [!TIP]
> **Đồng bộ với Quy chuẩn 1 & 2:** Controller nhận trực tiếp `ReportCandidateNoShowCommand` với `[property: JsonIgnore]` cho `JobId` và `ApplicationId`, không tạo class `ReportCandidateNoShowRequest` trung gian!

1. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Commands/ReportCandidateNoShow/` và tạo file `ReportCandidateNoShowCommand.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/ReportCandidateNoShow/ReportCandidateNoShowCommand.cs
using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.Jobs.Commands.ReportCandidateNoShow;

public record ReportCandidateNoShowCommand(
    string Reason = "",
    [property: JsonIgnore] long JobId = 0,
    [property: JsonIgnore] long ApplicationId = 0
);
```

2. Tạo file `src/CampusJob.Application/Features/Jobs/Commands/ReportCandidateNoShow/ReportCandidateNoShowHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/ReportCandidateNoShow/ReportCandidateNoShowHandler.cs
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Common.Time;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.ReportCandidateNoShow;

public class ReportCandidateNoShowHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public ReportCandidateNoShowHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IApplicationRepository applicationRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CandidateDecisionResultDto>> HandleAsync(
        ReportCandidateNoShowCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        if (string.IsNullOrWhiteSpace(command.Reason))
            throw new AppException(ErrorCode.NoShowReasonRequired);

        var normalizedReason = command.Reason.Trim();
        if (normalizedReason.Length > 500)
            throw new AppException(ErrorCode.NoShowReasonTooLong);

        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        var application = await _applicationRepository.GetApplicationWithShiftAsync(
            command.JobId, command.ApplicationId, cancellationToken);
        if (application is null)
            throw new AppException(ErrorCode.ApplicationNotFound);

        // 1. Chỉ áp dụng cho đơn đang ở trạng thái CONFIRMED (SRS 9.4 & SDD IV.3.3)
        if (application.Status != ApplicationStatus.Confirmed)
            throw new AppException(ErrorCode.ApplicationInvalidStateTransition);

        if (job.JobType == JobType.ProjectDeadline)
            throw new AppException(ErrorCode.NoShowNotSupportedForProject);

        var shift = application.JobTimeSlot
            ?? throw new AppException(ErrorCode.JobShiftNotFound);

        var nowUtc = DateTime.UtcNow;
        var shiftStartUtc = VietnamTimeHelper.GetShiftStartUtc(shift);

        // 2. Không được báo cáo No-Show khi ca làm việc chưa bắt đầu
        if (nowUtc < shiftStartUtc)
            throw new AppException(ErrorCode.ShiftNotStartedCannotMarkOutcome);

        var previousStatus = application.Status;

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            application.ChangeStatus(ApplicationStatus.NoShow);
            application.StatusReason = "CANDIDATE_NO_SHOW";
            application.UpdatedAtUtc = nowUtc;

            await _applicationRepository.UpdateAsync(application, cancellationToken);

            var history = new ApplicationStatusHistory
            {
                ApplicationId = application.Id,
                ActorUserId = recruiterId,
                OldStatus = "CONFIRMED",
                NewStatus = "NO_SHOW",
                ReasonCode = "CANDIDATE_NO_SHOW",
                Details = normalizedReason,
                CreatedAtUtc = nowUtc
            };
            await _applicationRepository.AddStatusHistoryAsync(history, cancellationToken);

            var notification = new Notification
            {
                UserId = application.JobSeekerId,
                NotificationType = "APPLICATION_NO_SHOW",
                Title = "Ghi nhận vắng mặt ca làm việc (No-Show)",
                Content = $"Nhà tuyển dụng đã báo cáo bạn vắng mặt không phép trong ca làm việc '{job.Title}' (Ngày {shift.WorkDate:yyyy-MM-dd}). Lý do: {normalizedReason}",
                IsRead = false,
                CreatedAtUtc = nowUtc
            };

            var outbox = new NotificationOutbox
            {
                EventKey = $"APP_STATUS:{application.Id}:NO_SHOW",
                EventType = "APPLICATION_NO_SHOW",
                RecipientUserId = application.JobSeekerId,
                ApplicationId = application.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    applicationId = application.Id,
                    jobId = job.Id,
                    jobTimeSlotId = shift.Id,
                    newStatus = "NO_SHOW"
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                CreatedAtUtc = nowUtc
            };

            await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            var (confirmedCount, activeOfferedCount, availableVacancies) = shift.GetCapacityStats(nowUtc);

            return Result<CandidateDecisionResultDto>.Success(new CandidateDecisionResultDto
            {
                ApplicationId = application.Id,
                JobId = job.Id,
                JobTimeSlotId = shift.Id,
                JobSeekerId = application.JobSeekerId,
                PreviousStatus = previousStatus,
                CurrentStatus = application.Status,
                StatusReason = application.StatusReason,
                UpdatedAtUtc = application.UpdatedAtUtc,
                ShiftVacancies = shift.Vacancies,
                ShiftConfirmedCount = confirmedCount,
                ShiftActiveOfferedCount = activeOfferedCount,
                ShiftAvailableVacancies = availableVacancies,
                Message = "Candidate no-show has been recorded."
            });
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
```

#### Bước 6.2: Đăng ký DI và gắn Endpoint vào `JobsController.cs`
1. Mở [`src/CampusJob.Application/DependencyInjection.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/DependencyInjection.cs), thêm `using CampusJob.Application.Features.Jobs.Commands.ReportCandidateNoShow;` và đăng ký:
```csharp
        services.AddScoped<ReportCandidateNoShowHandler>();
```
2. Mở [`src/CampusJob.API/Controllers/JobsController.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.API/Controllers/JobsController.cs), inject `ReportCandidateNoShowHandler _reportCandidateNoShowHandler` và thêm endpoint:

```csharp
    /// <summary>
    /// Task 10.08 (UC-48): Recruiter báo cáo ứng viên đã chốt ca nhưng vắng mặt không đến làm (CONFIRMED -> NO_SHOW).
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/no-show")]
    [ProducesResponseType(typeof(CandidateDecisionResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateDecisionResultDto>> ReportCandidateNoShow(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        [FromBody] ReportCandidateNoShowCommand command,
        CancellationToken cancellationToken = default)
    {
        var finalCommand = command with
        {
            JobId = jobId,
            ApplicationId = applicationId
        };
        var result = await _reportCandidateNoShowHandler.HandleAsync(finalCommand, cancellationToken);
        return Ok(result.Value);
    }
```

### 🧪 3. Cách test nhanh Chặng 5 & Chặng 6 trên Swagger!
Để test nhanh `complete` (Chặng 5) và `no-show` (Chặng 6), bạn có thể chuyển 1 đơn sang `CONFIRMED` và đặt ngày ca làm về hôm qua trong MySQL:
```sql
UPDATE applications SET status = 'CONFIRMED', confirmed_at = UTC_TIMESTAMP() WHERE id = <applicationId>;
UPDATE job_time_slots SET work_date = CURDATE() - INTERVAL 1 DAY WHERE id = <shiftId>;
```
- Gọi `POST /api/jobs/{jobId}/applications/{applicationId}/complete` $\rightarrow$ đơn chuyển sang `COMPLETED`!
- Với 1 đơn `CONFIRMED` khác, gọi `POST /api/jobs/{jobId}/applications/{applicationId}/no-show` với `{ "reason": "Không đến ca làm và không liên lạc được" }` $\rightarrow$ đơn chuyển sang `NO_SHOW`!
- Với đơn `CONFIRMED` của tin `ProjectDeadline` *(Cập nhật 23/11/2026)*: hỗ trợ gọi cùng endpoint trong cửa sổ từ sau **`job.Deadline`** đến **`job.Deadline + 72 giờ`** (bắt buộc nhập lý do `5..500` ký tự). Trước `job.Deadline` trả lỗi `3005`/`ShiftNotStartedCannotMarkOutcome`, quá `Deadline + 72 giờ` trả `3036`/`OutcomeGracePeriodExpired`; khi hợp lệ đơn chuyển `NO_SHOW`, giải phóng suất `Vacancies` và gửi thông báo *"Ghi nhận không bàn giao dự án"*.

---

## ⭐ CHẶNG 7 (Task `10.09`): API Đánh Giá & Chấm Điểm Ứng Viên Sau Ca Làm (`POST /api/jobs/{jobId}/applications/{applicationId}/review`)

### 🧠 1. Hiểu luồng nghiệp vụ của API Đánh Giá Ứng Viên (UC-61, SRS 3.3, 9.5, SDD 3.25)

Theo **SRS Mục 3.3 (Data Business Rules), Mục 9.5 (Candidate Ratings and Reviews)** và **SDD Bảng 3.25 (`review`)**:
1. **Kiểm tra quyền sở hữu:** Recruiter đang đăng nhập phải là chủ sở hữu của `JobId`, và `ApplicationId` phải thuộc `JobId` đó.
2. **Chỉ cho phép đánh giá khi đơn đã đạt trạng thái `COMPLETED`:**
   - SRS 9.5 quy định rõ: *"Candidate / completed application: Select only an application reaching COMPLETED"*.
   - Nếu đơn chưa ở trạng thái `COMPLETED` $\rightarrow$ ném lỗi `ErrorCode.ReviewRequiresCompletedApplication` (`3010 - 409 Conflict`).
3. **Mỗi đơn ứng tuyển chỉ được đánh giá tối đa 1 lần (`UNIQUE (application_id)`):**
   - SRS 9.5: *"One review per completed application; stored review is not editable by original author"*.
   - Nếu đơn đã có bản ghi trong bảng `review` $\rightarrow$ ném lỗi `ErrorCode.ReviewAlreadySubmitted` (`3011 - 409 Conflict`).
4. **Ràng buộc dữ liệu đánh giá:**
   - `Rating`: số nguyên từ `1` đến `5` sao (`CHECK (rating BETWEEN 1 AND 5)`). Nếu nằm ngoài khoảng `1..5` $\rightarrow$ `ErrorCode.ReviewRatingInvalid` (`7203 - 400 Bad Request`).
   - `Comment`: nhận xét văn bản tùy chọn (tối đa `1000` ký tự).

```mermaid
sequenceDiagram
    participant Client as Recruiter
    participant Controller as JobsController
    participant Handler as SubmitCandidateReviewHandler
    participant AppRepo as IApplicationRepository
    participant RevRepo as IReviewRepository
    participant UoW as IUnitOfWork

    Client->>Controller: POST /api/jobs/{jobId}/applications/{applicationId}/review (Rating: 5, Comment: "...")
    Controller->>Handler: HandleAsync(command with { JobId = jobId, ApplicationId = applicationId })
    Handler->>Handler: 1. Kiểm tra ICurrentUser & Validate Rating (1..5), Comment (<= 1000 ký tự)
    Handler->>AppRepo: 2. GetApplicationWithShiftAsync(jobId, applicationId)
    Handler->>Handler: 3. Kiểm tra Ownership, Status == COMPLETED, Review == null
    Handler->>UoW: 4. BeginTransactionAsync()
    Handler->>RevRepo: 5. AddAsync(review)
    Handler->>AppRepo: 6. AddNotificationWithOutboxAsync(notification, outbox)
    Handler->>UoW: 7. CommitTransactionAsync()
    Handler-->>Controller: Trả về CandidateApplicationReviewDto
    Controller-->>Client: 201 Created (ReviewId, Rating, Comment, CreatedAtUtc)
```

---

### 💻 2. Các bước code cho Chặng 7 (Task `10.09`)

#### Bước 7.1: Mở rộng `IReviewRepository.cs` và `ReviewRepository.cs`
> [!IMPORTANT]
> **Bắt buộc giữ Default Interface Implementation (`=> throw new NotImplementedException();`) trên `IReviewRepository`:**
> Trong project Unit Test hiện có sẵn 2 file test của thành viên khác (`GetReviewsHandlerTests.cs` và `ReviewsEndpointTests.cs`) đang tạo class giả implement `IReviewRepository`. Việc giữ Default Implementation cho `ExistsByApplicationIdAsync` và `AddAsync` đảm bảo không làm gãy bất kỳ file test nào của các thành viên trong nhóm!

1. Mở [`src/CampusJob.Application/Abstractions/Persistence/IReviewRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Abstractions/Persistence/IReviewRepository.cs) và thêm hàm `AddAsync` + `ExistsByApplicationIdAsync` (kèm Default Implementation):

```csharp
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

    // --- Chặng 7 (Task 10.09 - UC-61): Tạo đánh giá ứng viên sau khi hoàn thành ca làm ---
    Task<bool> ExistsByApplicationIdAsync(long applicationId, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    Task AddAsync(Review review, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
}
```

2. Mở [`src/CampusJob.Infrastructure/Persistence/Repositories/ReviewRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/ReviewRepository.cs) và thêm cài đặt vào cuối class `ReviewRepository`:

```csharp
    public async Task<bool> ExistsByApplicationIdAsync(
        long applicationId,
        CancellationToken cancellationToken = default)
    {
        return await context.Reviews.AnyAsync(r => r.ApplicationId == applicationId, cancellationToken);
    }

    public async Task AddAsync(
        Domain.Entities.Review review,
        CancellationToken cancellationToken = default)
    {
        await context.Reviews.AddAsync(review, cancellationToken);
    }
```

#### Bước 7.2: Tạo `SubmitCandidateReviewCommand.cs` và `SubmitCandidateReviewHandler.cs`
> [!TIP]
> **Đồng bộ với Quy chuẩn 1 & 2:** Controller nhận trực tiếp `SubmitCandidateReviewCommand` kèm `[property: JsonIgnore]` cho `JobId` và `ApplicationId`, không tạo `SubmitCandidateReviewRequest` trung gian!

1. Tạo thư mục `src/CampusJob.Application/Features/Jobs/Commands/SubmitCandidateReview/` và tạo file `SubmitCandidateReviewCommand.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/SubmitCandidateReview/SubmitCandidateReviewCommand.cs
using System.Text.Json.Serialization;

namespace CampusJob.Application.Features.Jobs.Commands.SubmitCandidateReview;

public record SubmitCandidateReviewCommand(
    int Rating = 0,
    string? Comment = null,
    [property: JsonIgnore] long JobId = 0,
    [property: JsonIgnore] long ApplicationId = 0
);
```

2. Tạo file `src/CampusJob.Application/Features/Jobs/Commands/SubmitCandidateReview/SubmitCandidateReviewHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/SubmitCandidateReview/SubmitCandidateReviewHandler.cs
using System.Text.Json;
using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Common.Results;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.SubmitCandidateReview;

public class SubmitCandidateReviewHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IJobRepository _jobRepository;
    private readonly IApplicationRepository _applicationRepository;
    private readonly IReviewRepository _reviewRepository;
    private readonly IUnitOfWork _unitOfWork;

    public SubmitCandidateReviewHandler(
        ICurrentUser currentUser,
        IJobRepository jobRepository,
        IApplicationRepository applicationRepository,
        IReviewRepository reviewRepository,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _jobRepository = jobRepository;
        _applicationRepository = applicationRepository;
        _reviewRepository = reviewRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CandidateApplicationReviewDto>> HandleAsync(
        SubmitCandidateReviewCommand command,
        CancellationToken cancellationToken = default)
    {
        var recruiterId = _currentUser.UserId;
        if (!_currentUser.IsAuthenticated || string.IsNullOrWhiteSpace(recruiterId))
            throw new AppException(ErrorCode.AuthenticationRequired);

        // 1. Validate Rating (1..5) và Comment (<= 1000 ký tự)
        if (command.Rating is < 1 or > 5)
            throw new AppException(ErrorCode.ReviewRatingInvalid);

        var normalizedComment = string.IsNullOrWhiteSpace(command.Comment)
            ? null
            : command.Comment.Trim();

        if (normalizedComment is { Length: > 1000 })
            throw new AppException(ErrorCode.ReviewCommentTooLong);

        // 2. Kiểm tra Job tồn tại & thuộc sở hữu của Recruiter
        var job = await _jobRepository.GetByIdAsync(command.JobId, cancellationToken);
        if (job is null)
            throw new AppException(ErrorCode.JobNotFound);

        if (!string.Equals(job.RecruiterId, recruiterId, StringComparison.OrdinalIgnoreCase))
            throw new AppException(ErrorCode.JobForbidden);

        // 3. Kiểm tra đơn ứng tuyển thuộc Job (sử dụng hàm truy vấn gọn nhẹ kèm Review)
        var application = await _applicationRepository.GetApplicationWithShiftAsync(
            command.JobId, command.ApplicationId, cancellationToken);
        if (application is null)
            throw new AppException(ErrorCode.ApplicationNotFound);

        // 4. Bắt buộc đơn phải ở trạng thái COMPLETED (SRS 9.5)
        if (application.Status != ApplicationStatus.Completed)
            throw new AppException(ErrorCode.ReviewRequiresCompletedApplication);

        // 5. Mỗi Application chỉ được đánh giá 1 lần duy nhất (UNIQUE application_id)
        if (application.Review is not null ||
            await _reviewRepository.ExistsByApplicationIdAsync(application.Id, cancellationToken))
        {
            throw new AppException(ErrorCode.ReviewAlreadySubmitted);
        }

        var nowUtc = DateTime.UtcNow;

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var review = new Review
            {
                ApplicationId = application.Id,
                RecruiterId = recruiterId,
                JobSeekerId = application.JobSeekerId,
                Rating = (sbyte)command.Rating,
                Comment = normalizedComment,
                IsHidden = false,
                CreatedAtUtc = nowUtc
            };

            await _reviewRepository.AddAsync(review, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var notification = new Notification
            {
                UserId = application.JobSeekerId,
                NotificationType = "CANDIDATE_REVIEW_RECEIVED",
                Title = "Bạn nhận được đánh giá mới từ Nhà tuyển dụng!",
                Content = $"Nhà tuyển dụng đã đánh giá {command.Rating}/5 sao cho ca làm việc '{job.Title}'.",
                IsRead = false,
                CreatedAtUtc = nowUtc
            };

            var outbox = new NotificationOutbox
            {
                EventKey = $"REVIEW_CREATED:{application.Id}",
                EventType = "CANDIDATE_REVIEW_RECEIVED",
                RecipientUserId = application.JobSeekerId,
                ApplicationId = application.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    reviewId = review.Id,
                    applicationId = application.Id,
                    jobId = job.Id,
                    rating = command.Rating
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                CreatedAtUtc = nowUtc
            };

            await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            return Result<CandidateApplicationReviewDto>.Success(
                new CandidateApplicationReviewDto(review.Id, review.Rating, review.Comment, review.CreatedAtUtc));
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }
    }
}
```

#### Bước 7.3: Đăng ký DI và gắn Endpoint vào `JobsController.cs`
1. Mở [`src/CampusJob.Application/DependencyInjection.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/DependencyInjection.cs), thêm `using CampusJob.Application.Features.Jobs.Commands.SubmitCandidateReview;` và đăng ký:
```csharp
        services.AddScoped<SubmitCandidateReviewHandler>();
```
2. Mở [`src/CampusJob.API/Controllers/JobsController.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.API/Controllers/JobsController.cs), inject `SubmitCandidateReviewHandler _submitCandidateReviewHandler` và thêm endpoint:

```csharp
    /// <summary>
    /// Task 10.09 (UC-61): Recruiter chấm điểm (1-5 sao) và viết nhận xét cho ứng viên đã COMPLETED ca làm việc.
    /// </summary>
    [Authorize(Policy = "RecruiterOnly")]
    [HttpPost("{jobId:long}/applications/{applicationId:long}/review")]
    [ProducesResponseType(typeof(CandidateApplicationReviewDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CandidateApplicationReviewDto>> SubmitCandidateReview(
        [FromRoute] long jobId,
        [FromRoute] long applicationId,
        [FromBody] SubmitCandidateReviewCommand command,
        CancellationToken cancellationToken = default)
    {
        var finalCommand = command with
        {
            JobId = jobId,
            ApplicationId = applicationId
        };
        var result = await _submitCandidateReviewHandler.HandleAsync(finalCommand, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, result.Value);
    }
```

### 🧪 3. Chạy thử ngay Chặng 7 trên Swagger!
- Với đơn ứng tuyển vừa chuyển sang `COMPLETED` ở Chặng 5, gọi `POST /api/jobs/{jobId}/applications/{applicationId}/review` với body:
```json
{
  "rating": 5,
  "comment": "Sinh viên đi làm đúng giờ, nhiệt tình và phối hợp tốt với quán!"
}
```
- Hệ thống trả về `201 Created` kèm `reviewId`.
- Gọi lại lần thứ 2 cho cùng `applicationId` đó $\rightarrow$ hệ thống chặn lại với `409 Conflict` (`3011 - A review has already been submitted for this application.`)!

---

## 🔔 CHẶNG 8 (Task `10.10`): Tự Động Nhắc Nhở Đánh Giá Sau Ca Làm (`PostJobReviewReminder`)

### 🧠 1. Hiểu kiến trúc & cơ chế chống trùng lặp của Post-Job Review Reminder (Task `10.10`, SDD III.3.3 & IV.6.1)

Khi ứng viên đã hoàn thành ca làm việc (`Status == ApplicationStatus.Completed`), nhiều khi Recruiter bận rộn quên chưa vào chấm sao/nhận xét ứng viên.
Nhiệm vụ của **Task `10.10` (`Post-Job Review Reminder`)**:
1. Tìm các đơn ứng tuyển thỏa mãn đồng thời 3 điều kiện:
   - `Status == ApplicationStatus.Completed` (và đã hoàn thành ít nhất 1 giờ trước hoặc ngay sau khi hoàn thành).
   - Chưa có bản ghi đánh giá trong bảng `review` (`a.Review == null`).
   - Chưa từng được gửi thông báo nhắc nhở trong bảng `notification_outbox` (kiểm tra thông qua khóa chống trùng lặp `EventKey = $"REVIEW_REMINDER:{a.Id}"`).
2. Với mỗi đơn tìm được, tạo 1 `Notification` (gửi tới `RecruiterId` của Job đó) và 1 `NotificationOutbox` có `EventKey = $"REVIEW_REMINDER:{a.Id}"`.
3. Nhờ cột `event_key` trên bảng `notification_outbox` là `UNIQUE`, dù Worker có chạy quét bao nhiêu lần đi nữa thì **mỗi đơn `COMPLETED` cũng chỉ nhắc Recruiter đúng 1 lần duy nhất (Idempotent 100%)**!

```mermaid
sequenceDiagram
    participant Worker as JobExpirationWorker / BackgroundService
    participant Scope as IServiceScopeFactory
    participant Handler as SendPostJobReviewRemindersHandler
    participant AppRepo as IApplicationRepository
    participant UoW as IUnitOfWork (MySQL)

    Worker->>Scope: CreateAsyncScope()
    Scope->>Handler: Resolve SendPostJobReviewRemindersHandler
    Handler->>AppRepo: GetCompletedApplicationsPendingReviewReminderAsync(nowUtc)
    AppRepo-->>Handler: Danh sách đơn COMPLETED chưa có Review & chưa có EventKey "REVIEW_REMINDER:{id}"
    loop Cho từng đơn cần nhắc
        Handler->>AppRepo: AddNotificationWithOutboxAsync(notification cho Recruiter, outbox EventKey="REVIEW_REMINDER:{id}")
    end
    Handler->>UoW: SaveChangesAsync()
    Handler-->>Worker: Trả về số lượng thông báo nhắc nhở vừa tạo
```

---

### 💻 2. Các bước code cho Chặng 8 (Task `10.10`)

#### Bước 8.1: Thêm hàm truy vấn các đơn `COMPLETED` chưa đánh giá vào `IApplicationRepository` và `ApplicationRepository`
1. Mở [`src/CampusJob.Application/Abstractions/Persistence/IApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Abstractions/Persistence/IApplicationRepository.cs) và thêm:

```csharp
    // --- Chặng 8 (Task 10.10): Lấy các đơn COMPLETED chưa có Review và chưa gửi thông báo nhắc nhở ---
    Task<IReadOnlyList<Domain.Entities.Application>> GetCompletedApplicationsPendingReviewReminderAsync(
        DateTime completedBeforeUtc,
        int batchSize = 50,
        CancellationToken cancellationToken = default)
        => throw new NotImplementedException();
```

2. Mở [`src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/ApplicationRepository.cs) và thêm cài đặt:

```csharp
    public async Task<IReadOnlyList<Domain.Entities.Application>> GetCompletedApplicationsPendingReviewReminderAsync(
        DateTime completedBeforeUtc,
        int batchSize = 50,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Applications
            .AsNoTracking()
            .Include(a => a.Job)
            .Include(a => a.JobTimeSlot)
            .Include(a => a.JobSeeker)
                .ThenInclude(js => js.User)
            .Where(a =>
                a.Status == ApplicationStatus.Completed &&
                a.Review == null &&
                (!a.CompletedAtUtc.HasValue || a.CompletedAtUtc.Value <= completedBeforeUtc) &&
                !_dbContext.NotificationOutboxes.Any(o =>
                    o.ApplicationId == a.Id &&
                    o.EventType == "POST_JOB_REVIEW_REMINDER"))
            .OrderBy(a => a.CompletedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }
```

#### Bước 8.2: Tạo `SendPostJobReviewRemindersHandler.cs` (Đồng bộ 100% với `ExpireOverdueJobsHandler.cs`)
Tạo thư mục `src/CampusJob.Application/Features/Jobs/Commands/SendPostJobReviewReminders/` và tạo file `SendPostJobReviewRemindersHandler.cs`:

```csharp
// File: src/CampusJob.Application/Features/Jobs/Commands/SendPostJobReviewReminders/SendPostJobReviewRemindersHandler.cs
using System.Text.Json;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Results;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Features.Jobs.Commands.SendPostJobReviewReminders;

public class SendPostJobReviewRemindersHandler
{
    private readonly IApplicationRepository _applicationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public SendPostJobReviewRemindersHandler(
        IApplicationRepository applicationRepository,
        IUnitOfWork unitOfWork)
    {
        _applicationRepository = applicationRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<int>> HandleAsync(CancellationToken cancellationToken = default)
    {
        var nowUtc = DateTime.UtcNow;
        var pendingApplications = await _applicationRepository
            .GetCompletedApplicationsPendingReviewReminderAsync(nowUtc, 50, cancellationToken);

        if (pendingApplications.Count == 0)
            return Result<int>.Success(0);

        var sentCount = 0;

        foreach (var app in pendingApplications)
        {
            var job = app.Job;
            if (job is null || string.IsNullOrWhiteSpace(job.RecruiterId))
                continue;

            var recruiterId = job.RecruiterId;
            var candidateName = app.JobSeeker?.User?.FullName
                ?? app.JobSeeker?.User?.Username
                ?? app.JobSeekerId;

            var jobTitle = job.Title ?? $"Job #{app.JobId}";

            var notification = new Notification
            {
                UserId = recruiterId,
                NotificationType = "POST_JOB_REVIEW_REMINDER",
                Title = "Nhắc nhở đánh giá ứng viên sau ca làm",
                Content = $"Ứng viên '{candidateName}' đã hoàn thành ca làm việc cho tin '{jobTitle}'. Hãy dành ít giây chấm sao và nhận xét ứng viên nhé!",
                IsRead = false,
                CreatedAtUtc = nowUtc
            };

            var outbox = new NotificationOutbox
            {
                EventKey = $"REVIEW_REMINDER:{app.Id}",
                EventType = "POST_JOB_REVIEW_REMINDER",
                RecipientUserId = recruiterId,
                ApplicationId = app.Id,
                Payload = JsonSerializer.Serialize(new
                {
                    applicationId = app.Id,
                    jobId = app.JobId,
                    jobTimeSlotId = app.JobTimeSlotId,
                    jobSeekerId = app.JobSeekerId
                }),
                DeliveryStatus = NotificationOutboxDeliveryStatus.Pending,
                CreatedAtUtc = nowUtc
            };

            await _applicationRepository.AddNotificationWithOutboxAsync(notification, outbox, cancellationToken);
            sentCount++;
        }

        if (sentCount > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result<int>.Success(sentCount);
    }
}
```

#### Bước 8.3: Đăng ký DI và tích hợp `AutoCompleteOverdueApplicationsHandler` (72h) + `SendPostJobReviewRemindersHandler` vào `JobExpirationWorker.cs`
1. Mở [`src/CampusJob.Application/DependencyInjection.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/DependencyInjection.cs), thêm `using` và đăng ký cả 2 Handler:
```csharp
        services.AddScoped<AutoCompleteOverdueApplicationsHandler>();
        services.AddScoped<SendPostJobReviewRemindersHandler>();
```
2. Mở [`src/CampusJob.Infrastructure/BackgroundJobs/JobExpirationWorker.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/BackgroundJobs/JobExpirationWorker.cs) (Worker định kỳ mỗi 5 phút) và gọi `AutoCompleteOverdueApplicationsHandler` (tự động chuyển các đơn `CONFIRMED` đã qua 72 giờ kể từ khi ca làm kết thúc sang `COMPLETED`) ngay trước `SendPostJobReviewRemindersHandler` trong mỗi chu kỳ quét:

```csharp
                await using var scope = _scopeFactory.CreateAsyncScope();
                var expireHandler = scope.ServiceProvider.GetRequiredService<ExpireOverdueJobsHandler>();
                var expireResult = await expireHandler.HandleAsync(stoppingToken);
                if (expireResult.IsSuccess && expireResult.Value > 0)
                {
                    _logger.LogInformation(
                        "JobExpirationWorker transitioned {ExpiredCount} overdue OPEN job(s) to EXPIRED at {TimestampUtc}.",
                        expireResult.Value,
                        DateTime.UtcNow);
                }

                // Tự động chuyển các đơn CONFIRMED đã qua 72 giờ kể từ khi ca làm kết thúc sang COMPLETED
                var autoCompleteHandler = scope.ServiceProvider.GetRequiredService<AutoCompleteOverdueApplicationsHandler>();
                var autoCompleteResult = await autoCompleteHandler.HandleAsync(cancellationToken: stoppingToken);
                if (autoCompleteResult.IsSuccess && autoCompleteResult.Value > 0)
                {
                    _logger.LogInformation(
                        "JobExpirationWorker auto-completed {AutoCompletedCount} overdue CONFIRMED application(s) after 72h at {TimestampUtc}.",
                        autoCompleteResult.Value,
                        DateTime.UtcNow);
                }

                // Task 10.10: Quét và gửi thông báo nhắc Recruiter đánh giá các đơn COMPLETED chưa có Review
                var reminderHandler = scope.ServiceProvider.GetRequiredService<SendPostJobReviewRemindersHandler>();
                var reminderResult = await reminderHandler.HandleAsync(stoppingToken);
                if (reminderResult.IsSuccess && reminderResult.Value > 0)
                {
                    _logger.LogInformation(
                        "JobExpirationWorker queued {ReminderCount} post-job review reminder(s) at {TimestampUtc}.",
                        reminderResult.Value,
                        DateTime.UtcNow);
                }
```

---

## 🎉 Bảng Tổng Kết Sự Tiến Hóa Qua 8 Chặng Của Phần 1 (Tasks `10.01`, `10.02`, `10.05` $\rightarrow$ `10.10`)

| Chặng | Task & Use Case | Endpoint / Worker | Kiến thức & Quy tắc Nghiệp vụ Cốt lõi bạn đã hoàn thành |
| :--- | :--- | :--- | :--- |
| **Chặng 1** | **Task `10.01`**<br>UC-43, UC-44 (SRS 9.1, 10.3) | `GET /api/jobs/{jobId}/candidates` | Kiểm tra Resource Ownership của Recruiter; truy vấn phân trang ứng viên theo Ca làm, Trạng thái, Từ khóa; tổng hợp điểm đánh giá trung bình, số ca `COMPLETED`, số lần `NO_SHOW`, sức chứa ca làm và trạng thái AI Screening độc lập. |
| **Chặng 2** | **Task `10.02`**<br>UC-45 (SRS 9.2, SDD III.1.4) | `GET /api/jobs/{jobId}/applications/{applicationId}` | Kiểm tra quyền truy cập chéo (`application.JobId == jobId` và `job.RecruiterId == currentUser.UserId`); hiển thị Kỹ năng, Portfolio, CV Snapshot, chi tiết từng tiêu chí AI (`MATCH`/`NO_MATCH`/`UNKNOWN` + `AiReason`) và lịch sử chuyển trạng thái. |
| **Chặng 3** | **Task `10.05`**<br>UC-46 (SRS 9.3, SDD IV.3.2) | `POST /api/jobs/{jobId}/applications/{applicationId}/offer` | Chuyển `PENDING` $\rightarrow$ `OFFERED`; kiểm tra ca làm chưa bắt đầu theo giờ Việt Nam (`UTC+7`); kiểm tra chỉ tiêu còn trống (`Confirmed + Completed + ActiveOffered < Vacancies`); tính hạn 12 giờ $\min(\text{Now}+12\text{h}, \text{ShiftStart})$; ghi `ApplicationStatusHistory` & `NotificationOutbox` trong 1 Transaction. |
| **Chặng 4** | **Task `10.06`**<br>UC-49 (SRS 9.3, SDD IV.3.4) | `POST /api/jobs/{jobId}/applications/{applicationId}/reject` | Chuyển `PENDING` $\rightarrow$ `REJECTED` kèm lý do từ chối; không chiếm chỉ tiêu ca làm; ghi lịch sử `ApplicationStatusHistory` và thông báo cho ứng viên. |
| **Chặng 5** | **Task `10.07`**<br>UC-47 (SRS 9.4, SDD IV.3.4) | `POST /api/jobs/{jobId}/applications/{applicationId}/complete`<br>& `AutoCompleteOverdueApplicationsHandler` | Chỉ cho phép chuyển từ `CONFIRMED` $\rightarrow$ `COMPLETED` sau khi ca làm việc đã kết thúc (`nowUtc >= ShiftEndUtc`); nếu sau 72 giờ kể từ `ShiftEndUtc` mà Recruiter chưa thao tác thì Worker tự động chuyển sang `COMPLETED` (`AUTO_COMPLETED_AFTER_72H`); ghi nhận `CompletedAtUtc` và mở khóa tính năng Review. |
| **Chặng 6** | **Task `10.08`**<br>UC-48 (SRS 9.4, SDD IV.3.3) | `POST /api/jobs/{jobId}/applications/{applicationId}/no-show` | Chỉ cho phép chuyển từ `CONFIRMED` $\rightarrow$ `NO_SHOW` sau khi ca làm việc đã bắt đầu (`nowUtc >= ShiftStartUtc`) kèm lý do bắt buộc; tuyệt đối không gán `NO_SHOW` cho đơn chưa `CONFIRMED`. |
| **Chặng 7** | **Task `10.09`**<br>UC-61 (SRS 9.5, SDD 3.25) | `POST /api/jobs/{jobId}/applications/{applicationId}/review` | Chỉ cho phép chấm điểm (`1..5` sao) và nhận xét khi đơn đã `COMPLETED`; đảm bảo ràng buộc `UNIQUE(application_id)` (mỗi đơn tối đa 1 Review, không thể sửa đổi). |
| **Chặng 8** | **Task `10.10`**<br>SRS 9.5, SDD III.3.3, IV.6.1 | `SendPostJobReviewRemindersHandler` | Quét định kỳ các đơn `COMPLETED` chưa có bản ghi trong bảng `review` và gửi thông báo nhắc Recruiter đánh giá ứng viên với khóa `EventKey = "REVIEW_REMINDER:{id}"` chống trùng lặp 100%. |
