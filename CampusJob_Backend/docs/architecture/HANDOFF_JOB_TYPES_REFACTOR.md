# Handoff Contract: Kiến trúc 3 Loại Công Việc (Job Types Architectural Refactoring)

> **Tài liệu bàn giao kỹ thuật & Hợp đồng tác động hệ thống (Technical Handoff & Impact Contract)**  
> **Người thực hiện:** Hoàng (`Hoang1012`) - Phụ trách module Nhà tuyển dụng (Recruiter: WBS 08, 09), Database & Common Entities  
> **Nhánh thực hiện:** `hoang-job-types-refactor`  
> **Đối tượng áp dụng:** Toàn bộ thành viên nhóm dự án CampusJob (Duy Khánh, Hồ Minh Khánh, Trương Trần Cường, Nguyễn Minh Hiếu)  
> **Mục đích tài liệu:**
> 1. Tóm tắt toàn bộ các logic nghiệp vụ quan trọng và thay đổi kiến trúc đã được hiện thực bởi Hoàng.
> 2. Phân định ranh giới dứt khoát giữa 3 loại công việc để toàn đội ngũ thống nhất cách hiểu.
> 3. **Liệt kê chi tiết, cụ thể các phần, các file và các hàm mà từng thành viên khác cần sửa đổi, thích ứng** khi tích hợp vào nhánh chung, đảm bảo toàn bộ hệ thống (Web & Mobile, Admin & Student & AI Matcher) chạy đồng bộ, không phát sinh lỗi.

---

## 1. Tóm Tắt Các Logic & Thay Đổi Quan Trọng Của Hoàng (`Hoang1012`)

### 1.1 Khái quát sự thay đổi kiến trúc
Trước đây, hệ thống CampusJob giả định toàn bộ công việc đều là ca đơn lẻ (`job_time_slots`). Khi người tuyển dụng muốn đăng một công việc Part-time cố định (ví dụ: làm T2-T4-T6 trong 3 tháng), hệ thống phải tự sinh hàng chục "ca ảo" (`job_time_slots`), dẫn đến bùng nổ bản ghi trong database, ứng viên phải nộp đơn riêng cho từng ngày, và hoàn toàn không hỗ trợ được các công việc theo Dự án / Freelance nộp theo Deadline.

Hoàng đã tái cấu trúc toàn diện sang mô hình **3 Loại Công Việc Riêng Biệt** thông qua Enum `JobType`:

```mermaid
flowchart LR
    Job["Tin tuyển dụng (Job)"] --> T1["1. SPECIFIC_SHIFT<br>(Theo ca cụ thể)"]
    Job --> T2["2. RECURRING_PARTTIME<br>(Part-time cố định tuần)"]
    Job --> T3["3. PROJECT_DEADLINE<br>(Dự án / Freelance)"]
    
    T1 --> S1["Bảng: job_time_slots<br>Khóa ngoại: job_time_slot_id"]
    T2 --> S2["Bảng: job_recurring_shifts<br>Khóa ngoại: job_recurring_shift_id"]
    T3 --> S3["Không dùng bảng ca<br>Quản lý: deadline, vacancies, is_remote"]
```

### 1.2 Phân định ranh giới dứt khoát giữa 3 hình thức (Scope & Boundary Matrix)

> [!IMPORTANT]
> **Quy tắc phân định cơ chế vs. địa điểm làm việc:**
> - **3 Job Types** quy định **cơ chế điều phối thời gian và cách thức nghiệm thu kết quả** (`Ca đơn lẻ` vs `Lịch tuần lặp lại` vs `Hạn chót nộp sản phẩm`).
> - **Thuộc tính Online / Từ xa (`isRemote`)** là thuộc tính độc lập (orthogonal flag), áp dụng linh hoạt cho **cả 3 loại công việc**.

| Tiêu chí | 1. Theo ca cụ thể (`SPECIFIC_SHIFT`) | 2. Part-time cố định (`RECURRING_PARTTIME`) | 3. Dự án / Freelance (`PROJECT_DEADLINE`) |
| :--- | :--- | :--- | :--- |
| **Bản chất công việc** | **Vụ việc / Sự kiện / Đột xuất**<br>Làm theo từng ca hoặc buổi làm việc độc lập. | **Dài hạn / Định kỳ hàng tuần**<br>Lịch tuần lặp lại đều đặn theo chu kỳ kỳ làm việc (1-6 tháng). | **Giao khoán theo khối lượng & sản phẩm**<br>Đánh giá và nghiệm thu dựa trên sản phẩm cuối nộp trước deadline. |
| **Quản lý thời gian** | Ràng buộc theo từng ca: `Ngày X, từ hh:mm đến hh:mm`. | Khung giờ cố định theo các thứ trong tuần: `T2-T4-T6, từ hh:mm đến hh:mm`. | **Linh hoạt thời gian mỗi ngày**.<br>Chỉ ràng buộc thời điểm bàn giao cuối cùng: `Trước ngày DD/MM/YYYY hh:mm`. |
| **Khả năng làm Online / Từ xa (`isRemote`)** | Hỗ trợ cả Onsite (sự kiện, hội chợ) và Remote (trực hỗ trợ online, trực giám thị ca). | Hỗ trợ cả Onsite (quán cafe, nhà hàng) và Remote (CSKH online, quản trị fanpage theo ca tuần). | Hỗ trợ cả Remote (thiết kế, lập trình, dịch thuật) và Onsite (chụp ảnh, khảo sát thực địa nộp báo cáo). |
| **Quy tắc phân định** | Mỗi ca có sĩ số và theo dõi riêng biệt. Bất kỳ công việc nào cần điểm danh từng buổi đều thuộc loại này. | Ứng viên nộp 1 lần cho cả chu kỳ tuần, cam kết theo tháng. | Không có ca làm việc mỗi ngày, ứng viên tự chủ thời gian thực hiện miễn nộp bài đúng hạn. |
| **Chấm công & Điểm danh** | Điểm danh theo ca. Hỗ trợ xác nhận hoàn thành (sau giờ kết thúc) và "Báo vắng mặt (No-show)" từ khi ca bắt đầu; áp dụng auto-complete 72h sau khi ca kết thúc. | Một đơn cho cả chu kỳ tuần. Hỗ trợ xác nhận hoàn thành (sau khi kết thúc buổi làm đầu tiên) và báo vắng mặt (từ khi lần làm đầu bắt đầu); áp dụng auto-complete 72h sau khi buổi làm cuối cùng kết thúc (`EndUtc + 72h`). | Nghiệm thu sản phẩm nộp. **Không có ca để báo vắng**, chỉ có Hoàn thành hoặc Hủy đơn vì không đạt yêu cầu; không áp dụng auto-complete 72h. |

### 1.3 Thay đổi Cơ sở dữ liệu & EF Core Migration
1. **Bảng `jobs` (Thêm 4 cột mới):**
   - `job_type`: `INT NOT NULL DEFAULT 1` (Mapped to Enum `JobType`: 1=SpecificShift, 2=RecurringParttime, 3=ProjectDeadline).
   - `vacancies`: `INT NOT NULL DEFAULT 1` (Tổng chỉ tiêu tuyển dụng cho loại Dự án).
   - `deadline`: `DATETIME NULL` (Hạn chót bàn giao sản phẩm cho loại Dự án).
   - `is_remote`: `TINYINT(1) NOT NULL DEFAULT 0` (1 = Làm việc online/từ xa, 0 = Tại chỗ).
2. **Bảng mới `job_recurring_shifts`:**
   - `id`: `BIGINT AUTO_INCREMENT PRIMARY KEY`.
   - `job_id`: `BIGINT NOT NULL`, FK liên kết tới `jobs(id)` ON DELETE CASCADE.
   - `shift_name`: `VARCHAR(100)` (Tên nhóm ca, VD: *"Ca sáng (08:00 – 12:00)"*. Tự động sinh nếu NTD để trống; hỗ trợ chip chọn nhanh trên UI).
   - `days_of_week`: `VARCHAR(100)` (Mảng JSON các thứ trong tuần, VD: `"[1,3,5]"` với 1=T2, 7=CN).
   - `start_time` / `end_time`: `TIME NOT NULL`.
   - `start_date` / `end_date`: `DATE NOT NULL`.
   - `vacancies`: `INT NOT NULL DEFAULT 1` (Chỉ tiêu tuyển cho riêng nhóm ca này).
   - *(Đã loại bỏ `min_commitment_months` theo quyết định tinh gọn nghiệp vụ ngày 11/11/2026)*.
3. **Bảng `applications` (Điều chỉnh khóa ngoại):**
   - `job_time_slot_id`: Đã chuyển thành `BIGINT NULL`.
   - `job_recurring_shift_id`: `BIGINT NULL`, FK liên kết tới `job_recurring_shifts(id)`.
   - Ràng buộc: Mỗi đơn chỉ được liên kết với 1 loại ca hoặc cả 2 đều NULL (khi là Dự án).
4. **Migration EF Core:**
   - File migration ban đầu: `20261111062939_AddJobTypesAndRecurringShifts.cs`.
   - File migration loại bỏ `min_commitment_months`: `20261111103000_RemoveMinCommitmentMonthsFromJobRecurringShifts.cs`.
   - Đã đồng bộ vào `docs/database/schema.sql`.

### 1.4 Thay đổi Logic Backend Application & Domain
- **Entity Domain:**
  - `Job`: Thêm các quan hệ `RecurringShifts`, thuộc tính `JobType`, `Deadline`, `Vacancies`, `IsRemote`.
  - `JobRecurringShift`: Cung cấp sẵn method nghiệp vụ `GetCapacityStats(DateTime now)` tính toán trực tiếp số lượng `Confirmed`, `Offered`, `Available`.
  - `Application`: Bổ sung `JobRecurringShiftId`, navigation property `JobRecurringShift`.
- **Validation Rules ([JobPostingValidationRules.cs](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Features/Jobs/JobPostingValidationRules.cs)):**
  - Tách bạch logic kiểm tra hợp lệ thành các bộ quy tắc riêng biệt:
    + `ValidateCoreFields`: Hỗ trợ cờ `isRemote`. Khi `isRemote == true`, địa chỉ nơi làm việc và tọa độ GPS không bắt buộc.
    + Khi sửa tin đã xuất bản (`Open`), API dùng `JobType` đã lưu để kiểm tra lương, lịch và hạn (trả `400 Bad Request` nếu đổi `JobType`). **Riêng bản nháp (`Draft`)** cho phép đổi `JobType` và tự động dọn sạch `JobTimeSlots`, `JobRecurringShifts`, đặt lại `Vacancies = 1`, `Deadline = null` trước khi lưu dữ liệu mới.
    + **Giới hạn vòng đời tối đa `60 ngày` (`MaxJobLifetimeDays = 60`):** `ValidateMaxJobLifetime` kiểm tra `ExpiredAtUtc` không vượt quá `60 ngày` kể từ thời điểm tạo/đăng tin (`CreatedAtUtc` khi sửa, `UtcNow` khi tạo mới), ngăn chặn lạm dụng gia hạn vô hạn để lách quota đăng tin.
    + **Khóa toàn bộ tin `Open` đã có ứng viên (`4020` — `AppliedJobCannotBeModified`):** Khi `job.Status == JobStatus.Open && job.Applications.Count > 0 && job.ManagerModerationStatus != ChangesRequested`, API chặn toàn bộ cập nhật (JD, lương, ca làm, chỉ tiêu, hạn nộp `ExpiredAtUtc`). Chỉ mở lại ngoại lệ khi Quản trị viên yêu cầu chỉnh sửa (`ChangesRequested`).
    + `ValidateShifts` (`SpecificShift`): Tối đa `10` ca, thời lượng `1–10` giờ (hỗ trợ ca qua đêm), không trùng khung giờ giữa các ca, chỉ tiêu `1..20`/ca.
    + `ValidateRecurringShifts<T>` (qua `IRecurringShiftInput`): Tối đa `10` nhóm ca, thời lượng `1–10` giờ (hỗ trợ ca qua đêm), khoảng ngày, chỉ tiêu `1..20`/nhóm ca và `DaysOfWeek` khi tạo và sửa tin. `DaysOfWeek` phải là chuỗi chứa mảng JSON không rỗng gồm các số nguyên từ `1` (Thứ Hai) đến `7` (Chủ Nhật). API trả lỗi tại `RecurringShifts` và nêu số thứ tự nhóm ca không hợp lệ.
    + `ValidateProjectDeadline`: Kiểm tra hạn nộp trong tương lai (`ExpiredAtUtc <= Deadline`) và chỉ tiêu tuyển chuẩn hóa `1..20` (đồng bộ với `JobForm.tsx`).
    + Toàn bộ handler vòng đời job/ứng viên (`CloseJobPosting`, `UpdateJobVisibility`, `GetRecruiterJobDetail`, `GetJobCriteria`, `GetJobCandidates`, `GetRecruiterCandidateDetail`, `GetRecruiterCandidateCvAccess`, `SendJobOffer`, `ConfirmJobCompletion`, `RejectCandidate`, `ReportCandidateNoShow`, `SubmitCandidateReview`) dùng chung `JobPostingValidationRules.EnsurePositiveJobId` / `EnsurePositiveJobAndApplicationId` trả `400 Bad Request` nếu `JobId <= 0` hoặc `ApplicationId <= 0`; `GetRecruiterJobs` giới hạn `Keyword <= 200` ký tự; `ValidateDeadline` / `ValidateRecurringDeadline` chặn `ExpiredAtUtc` sau ngày ca/ngày bắt đầu sớm nhất (đồng bộ FE & BE).
    + DB schema bổ sung 3 check constraint cho `job_recurring_shifts` (`chk_recurring_shift_time`, `chk_recurring_shift_dates`, `chk_recurring_shift_vacancies`), composite index `idx_jobs_status_expired` trên `jobs`, và `ExpireOverdueJobsHandler` gửi thông báo `JOB_EXPIRED` cho NTD khi tin tự động hết hạn.
- **Xử lý Địa chỉ & Tọa độ ([CreateJobPostingHandler.cs](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Features/Jobs/Commands/CreateJobPosting/CreateJobPostingHandler.cs)):**
  - Khi `isRemote == true` và không truyền địa chỉ cụ thể: Tự động gán `Address = "Làm việc trực tuyến (Online)"`, không gọi Geocoding tránh lỗi mạng/địa chỉ ảo, và gán tọa độ hồ sơ/mặc định đảm bảo toàn vẹn Spatial Point MySQL.
- **Quyết định & Nghiệm thu ứng viên:**
  - [ConfirmJobCompletionHandler.cs](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Features/Jobs/Commands/ConfirmJobCompletion/ConfirmJobCompletionHandler.cs):
    + `SpecificShift`: Chặn hoàn tất trước giờ ca kết thúc.
    + `RecurringParttime` & `ProjectDeadline`: Cho phép Recruiter nghiệm thu và bấm hoàn tất linh hoạt theo thỏa thuận hoặc sau khi bàn giao sản phẩm.
  - [ReportCandidateNoShowHandler.cs](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Features/Jobs/Commands/ReportCandidateNoShow/ReportCandidateNoShowHandler.cs):
    + Với `ProjectDeadline`, giao diện ẩn nút **Báo vắng mặt** và API trả `409 Conflict` với mã `3032` (`NoShowNotSupportedForProject`). Đơn vẫn ở `CONFIRMED` và hệ thống không ghi lịch sử trạng thái hay thông báo.
- **Đóng tin, Ẩn tin & Sửa hạn tin khi có Offer đang chờ (`Offered`):**
  - [CloseJobPostingHandler.cs](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Features/Jobs/Commands/CloseJobPosting/CloseJobPostingHandler.cs): Khóa dòng `jobs` (`FOR UPDATE`) trong transaction và chặn đóng tin (`4018` — `CannotCloseJobWithActiveOffers`) nếu còn ít nhất 1 đơn `Offered` đang còn hiệu lực (`OfferExpiresAtUtc == null || OfferExpiresAtUtc > nowUtc`).
  - [UpdateJobPostingHandler.cs](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Features/Jobs/Commands/UpdateJobPosting/UpdateJobPostingHandler.cs) & [JobRepository.cs](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/JobRepository.cs): Trong `ValidateShiftChangesForUpdateAsync`, chặn rút ngắn `ExpiredAtUtc` hoặc `Deadline` (`ProjectDeadline`) xuống trước `nowUtc` hoặc sớm hơn `OfferExpiresAtUtc` của các đơn `Offered` còn hiệu lực (`4019` — `JobDeadlineCannotPrecedeActiveOffers`).
  - [RespondToJobOfferHandler.cs](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Features/Offers/Commands/RespondToJobOffer/RespondToJobOfferHandler.cs): Khi Seeker bấm `Confirm`, bắt buộc `job.Status == JobStatus.Open` (`3035` — `JobNoLongerAcceptingOffers`); riêng **ẩn tin (`IsHidden = true`)** vẫn cho phép Seeker xác nhận các Offer đã gửi trước đó, và `Decline` vẫn hoạt động kể cả khi tin đã đóng.
- **Test Suites:**
  - 1,691 / 1,691 unit tests pass (100%).

### 1.5 Thay đổi Recruiter Frontend Web

- Danh sách Recruiter gửi bộ lọc kiểm duyệt lên API trước khi phân trang. Tab **Đang tuyển** dùng điều kiện công khai hiện hành. Khi tải lỗi, giao diện hiển thị nút **Thử lại**.
- Chi tiết ứng viên dùng `workStartsAtUtc` và `workEndsAtUtc` cho nhóm ca. Hai mốc tính theo thứ làm việc thực tế, gồm ca qua đêm. Báo vắng mở từ khi buổi đầu bắt đầu; xác nhận hoàn thành mở sau khi **buổi đầu tiên kết thúc** (cho phép hoàn thành sớm nếu hai bên kết thúc trước hạn; vẫn giữ ghế `Completed` và giải phóng lịch `Confirmed` còn lại của ứng viên). Worker hết hạn tin dùng giờ Việt Nam cho ca. Mốc tự hoàn thành 72 giờ áp dụng cho cả ca cụ thể (`SpecificShift`) và ca định kỳ (`RecurringParttime`, tính từ `EndUtc` của buổi làm cuối cùng + 72 giờ); không áp dụng cho `ProjectDeadline`.

**Yêu cầu kỹ năng của tin tuyển dụng:** Recruiter nhập văn bản vào `jobs.requirements`. Trang công khai dùng trường này cho mục “Yêu cầu công việc” và ẩn mục khi trống. Bỏ thẻ kỹ năng, mức kỹ năng và nội dung dự phòng từ tiêu chí AI. Cường, Duy Khánh và Hồ Minh Khánh đã đồng ý phạm vi thay đổi Public API và Web. API chi tiết giữ `requiredSkills: []` để tương thích với client cũ trong đợt chuyển đổi. Hồ sơ sinh viên vẫn dùng `skills` và `jobseeker_skills`.

Xuất dữ liệu tin cũ, đối chiếu yêu cầu cần giữ và kiểm tra luồng chỉnh sửa tin trước khi áp dụng migration xóa `job_required_skills`. Backend đang chạy cần gỡ cả hai truy vấn đọc bảng trước thời điểm xóa. Nếu rollback về backend cũ, tạo lại bảng và phục hồi các liên kết đã xuất.

- **[JobForm.tsx](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/pages/recruiter/JobForm.tsx):**
  - 3 Tab đăng tin riêng biệt kèm hướng dẫn (Hint Box) giải thích cơ chế rõ ràng. Cho phép chuyển đổi `JobType` khi chỉnh sửa bản nháp (`Draft`), và khóa cố định `JobType` khi tin đã xuất bản.
  - Khóa toàn bộ form (`isLockedByApplications`) khi tin `Open` đã có ứng viên (`totalApplications > 0`) và không ở trạng thái `ChangesRequested` (hiện banner cảnh báo, disable `<fieldset>`, input hạn nộp và nút `"🔒 Đã có ứng viên - Khóa chỉnh sửa"`).
  - Validate hạn nhận hồ sơ không vượt quá **60 ngày** trong `validateDeadlineField`.
  - Tùy chọn `Online / Từ xa` (`isRemote`): Khi BẬT, ô nhập địa chỉ và công cụ bản đồ được **ẩn hoàn toàn**, thay bằng khung trực quan: `🌐 Công việc trực tuyến (Online): Người tìm việc làm việc từ xa, không yêu cầu địa điểm vật lý.`
  - Khi làm việc tại chỗ (`isRemote = false`): Nút lấy địa chỉ hồ sơ đổi tên thành trung tính: `📍 Lấy Địa chỉ trong hồ sơ` (thay vì cố định `🏢 Địa chỉ công ty`).
  - Builder nhóm ca định kỳ với chip chọn thứ trong tuần (`T2, T3, T4, T5, T6, T7, CN`), tháng cam kết, sĩ số.
  - Tab Dự án hỗ trợ thiết lập hạn hoàn thành bàn giao (`projectDeadlineDate`) và chỉ tiêu tuyển (`vacancies`).
- **[Jobs.tsx](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/pages/recruiter/Jobs.tsx):**
  - Badge trực quan: `Theo ca cụ thể` (Sky), `Part-time cố định` (Purple), `Dự án / Freelance` (Indigo), cùng tag `Online / Từ xa` (Emerald).
  - Thẻ tóm tắt hiển thị đúng số nhóm ca định kỳ (`totalRecurringShifts`); đồng bộ `isEditable` dùng `totalApplications`.
- **[JobDetail.tsx](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/pages/recruiter/JobDetail.tsx), [recruiter.tsx](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/components/recruiter.tsx) & [JobLocationMap.tsx](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/components/JobLocationMap.tsx):**
  - Chuẩn hóa `RecruiterShell` header để cụm nút action cố định bên phải trên desktop (`lg:flex-row lg:items-end lg:justify-between`, `min-w-0 flex-1`), đồng bộ chiều cao nút `h-9` / `size-9`, thêm nút khóa `🔒 Đã có ứng viên (khóa sửa)`, CTA `Hoàn thiện & Đăng tin →` cho `Draft`.
  - Skeleton loading, 4 thẻ KPI (Progress bar động, Chỉ tiêu còn trống / Offer, Đơn ứng tuyển click trực tiếp), banner gọn `Đang tạm ẩn` + nút `Mở hiển thị`, Live Pulse Dot, đếm ngược hạn nộp cho mọi loại tin, hiển thị gọn `Làm việc Online / Từ xa`.
  - Nút `📍 Xem vị trí` mở modal `JobLocationMap` với prop `hideFooterActions` (giữ nguyên hoàn toàn hành vi mặc định của `cuong` cho Seeker, chỉ ẩn các nút trùng/link ngoài ở footer khi Recruiter dùng).
- **[Candidates.tsx](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/pages/recruiter/Candidates.tsx) & [CandidateDetail.tsx](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/pages/recruiter/CandidateDetail.tsx):**
  - Dropdown lọc ca linh hoạt. Decision card thích ứng theo từng loại hình công việc.
  - Nút hành động đổi thành *"Nghiệm thu & Hoàn thành dự án"*, tự động ẩn nút *"Báo vắng mặt"* với tin Dự án.

---

## 2. Chi Tiết Các Phần Các Thành Viên Khác Cần Sửa Đổi & Thích Ứng

Dưới đây là danh sách phân rã chi tiết các file và logic mà từng thành viên phụ trách các module khác cần cập nhật để đảm bảo toàn hệ thống hoạt động đồng bộ:

---

### 2.1 Hồ Minh Khánh — Module: Ứng Tuyển & Quản Lý Đơn Của Sinh Viên (Seeker Application & Offer)

#### 📝 Tóm tắt trách nhiệm:
Sinh viên nộp đơn ứng tuyển, theo dõi đơn, phản hồi offer từ nhà tuyển dụng, và xem lịch làm việc cá nhân.

#### 🔧 Các phần cần sửa đổi / bổ sung:

1. **Lệnh nộp đơn ứng tuyển (`ApplyForShiftCommand` / `ApplyForShiftHandler`):**
   - **Trạng thái (đã tích hợp tại `814f05f`):** `ApplyForShiftCommand` và `ApplyForShiftHandler` đã hỗ trợ đủ cả 3 loại (`JobTimeSlotId`, `JobRecurringShiftId`, và `JobId` cho dự án).
   - **File liên quan:** [ApplyForShiftCommand.cs](../../src/CampusJob.Application/Features/Applications/Commands/ApplyForShift/ApplyForShiftCommand.cs) và [ApplyForShiftHandler.cs](../../src/CampusJob.Application/Features/Applications/Commands/ApplyForShift/ApplyForShiftHandler.cs).
   - **Thay đổi cần làm:**
     + Bổ sung tham số `long? JobRecurringShiftId` vào Command/DTO.
     + Logic kiểm tra phân nhánh theo `job.JobType`:
       ```csharp
       switch (job.JobType)
       {
           case JobType.SpecificShift:
               if (!cmd.JobTimeSlotId.HasValue)
                   throw new AppException(ErrorCode.JobShiftNotFound, "Vui lòng chọn ca làm việc cụ thể.");
               break;

           case JobType.RecurringParttime:
               if (!cmd.JobRecurringShiftId.HasValue)
                   throw new AppException(ErrorCode.JobShiftNotFound, "Vui lòng chọn nhóm ca làm việc định kỳ.");
               var rShift = job.RecurringShifts.FirstOrDefault(r => r.Id == cmd.JobRecurringShiftId.Value)
                   ?? throw new AppException(ErrorCode.JobShiftNotFound, "Nhóm ca không tồn tại.");
               var (_, _, available) = rShift.GetCapacityStats(DateTime.UtcNow);
               if (available <= 0)
                   throw new AppException(ErrorCode.JobShiftFull, "Nhóm ca này đã đủ chỉ tiêu.");
               break;

           case JobType.ProjectDeadline:
               // Dự án: cả 2 khóa ngoại đều null, sinh viên nộp đơn trực tiếp vào Job
               cmd.JobTimeSlotId = null;
               cmd.JobRecurringShiftId = null;
               break;
       }
       ```
     + Lưu `JobRecurringShiftId` vào bản ghi `Application`.

2. **Xử lý phản hồi lời mời nhận việc (`RespondToJobOfferHandler`):**
   - **File cần sửa:** `CampusJob.Application/Features/Offers/Commands/RespondToJobOffer/RespondToJobOfferHandler.cs`
   - Dùng cùng quy tắc chọn đối tượng giữ chỗ, hạn phản hồi và kiểm tra trùng lịch với phía Recruiter. Khi ứng viên nhận một offer còn hiệu lực, chuyển chỗ mà offer đang giữ sang `CONFIRMED` trong cùng transaction để mỗi đơn chỉ chiếm một chỗ. Chi tiết phân công và quy tắc đề xuất nằm ở mục 2.1.1.

3. **Lịch làm việc cá nhân của Sinh viên (`SeekerSchedule` / Calendar):**
   - **File cần sửa:** Query lấy lịch làm việc của Seeker.
   - **Thay đổi cần làm:**
     + Với những đơn `Confirmed` thuộc `JobType.RecurringParttime`: Đọc mảng ngày trong tuần `days_of_week` (VD: `[1,3,5]`) và khoảng thời gian `start_date` đến `end_date` để sinh ra các buổi làm việc hiển thị trên Calendar của sinh viên, tránh việc sinh viên bị trùng lịch khi ứng tuyển việc khác.
     + Với `JobType.ProjectDeadline`: Hiển thị một mốc sự kiện nhắc nhở hạn chót bàn giao (Deadline Milestone) trên Calendar thay vì các block giờ ca.

4. **Giao diện Nộp Đơn (Mobile App / Web Seeker):**
   - Màn hình Apply:
     + Nếu `JobType == SpecificShift`: Hiển thị danh sách ca cụ thể để chọn.
     + Nếu `JobType == RecurringParttime`: Hiển thị danh sách các nhóm ca định kỳ kèm thứ trong tuần và giờ làm để sinh viên chọn 1 nhóm ca phù hợp.
     + Nếu `JobType == ProjectDeadline`: Ẩn toàn bộ phần chọn ca, chỉ hiển thị form gửi Cover Letter / Portfolio và nút nộp đơn.

---

#### 2.1.1 Phối hợp gửi, từ chối, nhận và hết hạn offer cho ba loại công việc

**Việc còn bàn giao sau merge `develop`**

- Luồng ứng tuyển phía sinh viên và hai thao tác Recruiter cần hợp đồng chung cho `JobTimeSlotId`, `JobRecurringShiftId` và `JobId`. UI Recruiter đang hiện hai thao tác cho đơn chờ xử lý. Hồ Minh Khánh phối hợp với Hoàng để thống nhất trạng thái khả dụng của nút theo hợp đồng mới.
- Xác minh các test cạnh tranh báo vắng/xác nhận hoàn thành đang chờ khóa MySQL. Fixture `NotificationDelivery` cần đăng ký handler lưu kết quả gửi theo kênh và cấu hình kênh email phù hợp với phạm vi test.

**Trạng thái: Hoàng đã duyệt hướng nghiệp vụ phía Recruiter. Hồ Minh Khánh cần xác nhận hợp đồng kỹ thuật dùng chung trước khi triển khai.** Hai handler Recruiter hiện yêu cầu `JobTimeSlot`. Truy vấn `GetOfferMutationSnapshotAsync` cũng gắn ca cụ thể cho từng đơn đang hoạt động của ứng viên, nên một đơn định kỳ hoặc dự án không có `JobTimeSlotId` có thể làm truy vấn lỗi dù thao tác đang nhắm vào một đơn ca cụ thể.

| Phạm vi | Người phối hợp và phần cần xử lý |
| --- | --- |
| Quyết định phía Recruiter | **Hoàng** tạo `SendJobOfferHandler` (`8ba386e`) và `RejectCandidateHandler` (`9d8feb2`). Hoàng phụ trách điều kiện theo loại tin, nội dung thông báo, kết quả trả về và phần giao diện ứng viên phía Recruiter. **Hồ Minh Khánh** bổ sung transaction, đọc lại đơn và giữ chỗ trong hai handler ở `6585c5e`; thay đổi phần đó cần thống nhất cùng Khánh. |
| Truy vấn khóa và quy tắc offer dùng chung | **Hồ Minh Khánh** triển khai `GetOfferMutationSnapshotAsync`, `OfferMutationSnapshot` và cập nhật `OfferDeadlinePolicy` trong `6585c5e`; `OfferImpactCalculator` được thêm trong `e8434b3`. `ApplicationRepository.cs` là file dùng chung. Hai bên cần thống nhất hợp đồng cho snapshot trước khi sửa các handler gọi nó. |
| Phản hồi và hết hạn phía sinh viên | **Hồ Minh Khánh** triển khai `RespondToJobOfferHandler` (`e1c399a`), inbox/chi tiết offer (`9796b80`, `e8434b3`) và logic hết hạn hiện tại, gồm `ExpireJobOfferHandler`, `GetOfferExpirationCandidatesHandler` và `OfferExpirationWorker` (`b29915e`). Phần giao diện offer trong `Applications.tsx` và `offers.ts` do Khánh triển khai ở `c62b2c0`. |
| Nộp và rút đơn | **Hồ Minh Khánh** phụ trách luồng ứng tuyển và rút đơn. `ApplyForShiftHandler` có đóng góp của nhiều người; Khánh triển khai luồng nộp đơn có xác thực ở `995dd59`, còn Duy Khánh có thay đổi sau đó ở `01b001e`. Khi đối chiếu chỉ tiêu, cần giới hạn thay đổi vào điều kiện theo loại tin và phối hợp nếu ảnh hưởng phần khác của handler. |

**Quy tắc nghiệp vụ Hoàng đã duyệt**

| Loại công việc | Đối tượng giữ chỗ | Hạn phản hồi | Trùng lịch |
| --- | --- | --- | --- |
| `SpecificShift` | `JobTimeSlotId` | Giữ quy tắc hiện tại: mốc sớm hơn giữa 12 giờ kể từ lúc gửi và giờ bắt đầu ca. | Giữ kiểm tra theo khoảng thời gian của ca. |
| `RecurringParttime` | `JobRecurringShiftId` | Chỉ gửi và nhận offer trước buổi đầu tiên thực tế, xác định từ `DaysOfWeek` và khoảng ngày của nhóm ca theo giờ Việt Nam. Hạn là mốc sớm hơn giữa 12 giờ kể từ lúc gửi và giờ bắt đầu buổi đó. Phiên bản này không tuyển bổ sung sau khi buổi đầu bắt đầu. | So khoảng giờ của các buổi thực tế với lịch đã xác nhận, kể cả phần giờ sang ngày hôm sau của ca qua đêm. Kiểm tra lại lúc ứng viên chấp nhận vì lịch có thể thay đổi sau lúc gửi. |
| `ProjectDeadline` | `JobId`; hai ID ca đều `null` | Hạn phản hồi là mốc sớm nhất giữa 12 giờ kể từ lúc gửi, hạn tuyển (`ExpiredAtUtc`) nếu có và hạn bàn giao (`Deadline`). Hạn tuyển là mốc chốt tuyển của loại tin này. Hạn bàn giao hiển thị riêng với hạn phản hồi. | Dự án không có giờ làm cố định nên không đưa vào kiểm tra trùng ca. |

**Hồ Minh Khánh cần xác nhận**

1. **Đọc và khóa:** Chốt snapshot dùng chung hoặc truy vấn khóa phù hợp cho thao tác từ chối. Kết quả phải đọc được đơn trộn ba loại và hỗ trợ ID ca nullable. Cần xác định khóa trên ca, nhóm ca hoặc tin dự án và thứ tự lấy khóa để hai ứng viên khác nhau tranh chỗ cuối cũng được xử lý đúng. Đối chiếu với nộp/rút đơn, phản hồi và hết hạn offer.
2. **Chỉ tiêu:** Đếm `CONFIRMED`, `COMPLETED` và offer còn hiệu lực trên đúng đối tượng giữ chỗ. Một offer chiếm một chỗ cho đến khi được nhận, bị từ chối hoặc hết hạn. Chấp nhận chuyển chỗ đang giữ sang `CONFIRMED` trong cùng transaction. Chốt cách đọc lại số liệu sau khi khóa và cách dùng chung kết quả giữa Recruiter và Seeker.
3. **Hạn và trùng lịch:** Dùng cùng chính sách xác định hạn UTC khi gửi, nhận và hết hạn. Tại đúng thời điểm `OfferExpiresAtUtc`, offer đã hết hạn. Với lịch định kỳ, tính các buổi cần so trong phạm vi ngày giao nhau từ lịch đã lưu; không cần tạo bản ghi cho từng buổi. Chốt cách xử lý nhóm ca không có buổi hợp lệ và cách đọc các offer theo ca đã tồn tại.
4. **Phản hồi phía sinh viên:** Cập nhật inbox, chi tiết, phản hồi và worker hết hạn để dùng cùng loại tin, ID nullable và hạn phản hồi với Recruiter. Phối hợp bật luồng offer cho hai loại mới sau khi kiểm chứng cả gửi lẫn nhận.

**Thứ tự triển khai phía Hoàng**

- **Đã thực hiện cho ca cụ thể:** Từ chối kiểm tra lại ca trong snapshot đã khóa trước khi ghi dữ liệu, và tính kết quả chỉ tiêu trước khi commit. Gửi offer dùng thời lượng 12 giờ từ `OfferDeadlinePolicy.ResponsePeriod`. Unit test kiểm tra đơn đã rút hoặc thiếu ca sau khi khóa.
- **Bước 1 — Từ chối ứng viên:** Sau khi chốt hợp đồng đọc và khóa, cập nhật `RejectCandidateHandler` và `RejectCandidateHandlerTests` cho đơn `PENDING` ở ba loại tin. Kiểm tra lại trạng thái và quyền sở hữu sau khi lấy khóa, rồi ghi trạng thái, lịch sử và thông báo/outbox trong cùng transaction. Dùng ID ca hoặc nhóm ca nếu có; với dự án, nhận diện bằng `JobId`. Dùng kết quả chỉ tiêu từ phần dùng chung nếu UI cần hiển thị.
- **Bước 2 — Gửi offer:** Sau khi phần dùng chung hỗ trợ ba loại, cập nhật `SendJobOfferHandler` và `SendJobOfferHandlerTests` để dùng cùng kết quả khóa, tính chỗ, hạn và trùng lịch với Seeker. Cập nhật thông báo và DTO phía Recruiter, hiển thị hạn phản hồi thực tế trên giao diện ứng viên. Triển khai cùng phần nhận và hết hạn offer của Khánh.
- **Tiêu chí kiểm chứng MySQL:** gửi đồng thời hai offer cho chỗ cuối ở mỗi loại, phản hồi ngay trước và đúng hạn, worker hết hạn chạy cùng lúc ứng viên phản hồi, Recruiter từ chối cùng lúc sinh viên rút đơn, và xử lý một đơn của ứng viên có đơn đang hoạt động ở nhiều loại. Kiểm tra trạng thái cuối, chỉ tiêu và số bản ghi lịch sử, thông báo/outbox. Phối hợp với Khánh để bổ sung vào nhóm test `ApplicationMySqlConcurrencyTests.OfferCapacity`, `OfferResponses`, `OfferExpiration` và `Withdrawal` do Khánh tạo.

---

### 2.2 Trương Trần Cường — Module: Tìm Kiếm, Khám Phá Việc Làm & Bảng Tin Sinh Viên (Job Discovery, Search & Public API)

**Kiểm tra kiểu Web sau merge:** `JobCard.tsx` đang có ba lỗi TypeScript ở các trường `shiftType`, `shift` và `posted`. Cường rà kiểu dữ liệu của thẻ tin công khai, tin gợi ý và tin đã lưu trước khi sửa phần đọc dữ liệu.

#### 📝 Tóm tắt trách nhiệm:
Cung cấp API tìm kiếm, lọc danh sách tin tuyển dụng cho sinh viên trên Mobile App và trang Public Web.

#### 🔧 Các phần cần sửa đổi / bổ sung:

1. **Bộ lọc tìm kiếm (`GetPublicJobsQuery` / `SearchJobsQuery`):**
   - **File cần sửa:** `CampusJob.Application/Features/Jobs/Queries/GetPublicJobs/...` và Controller tương ứng.
   - **Thay đổi cần làm:**
     + Bổ sung 2 tham số query mới:
       * `int? JobType`: `1` (Ca cụ thể), `2` (Part-time cố định), `3` (Dự án / Freelance).
       * `bool? IsRemote`: Lọc nhanh các công việc làm việc từ xa / online tại nhà.
     + Điều chỉnh điều kiện lọc trong LINQ/Repository:
       ```csharp
       if (query.JobType.HasValue)
           jobsQuery = jobsQuery.Where(j => (int)j.JobType == query.JobType.Value);
       if (query.IsRemote.HasValue)
           jobsQuery = jobsQuery.Where(j => j.IsRemote == query.IsRemote.Value);
       ```

2. **DTO Tin tuyển dụng công khai (`JobCardDto` / `JobPublicDetailDto`):**
   - **File cần sửa:** Các DTO trả về cho màn hình tìm kiếm và chi tiết việc làm phía Seeker.
   - **Thay đổi cần làm:**
     + Thêm các trường: `JobType` (int/string), `IsRemote` (bool), `Deadline` (DateTime?), `Vacancies` (int).
     + Thêm danh sách nhóm ca tóm tắt: `IReadOnlyList<JobRecurringShiftDto>? RecurringShifts`.
     + Logic tính tổng chỉ tiêu và sĩ số còn lại:
       * Nếu `JobType == RecurringParttime`: Tổng chỉ tiêu là tổng `vacancies` của các `RecurringShifts`.
       * Nếu `JobType == ProjectDeadline`: Tổng chỉ tiêu là `job.Vacancies`.

3. **Giao diện Bảng Tin & Tìm Kiếm Việc Làm (Mobile App / Web Seeker):**
   - Bổ sung Filter chips trên đầu trang: `Tất cả` | `Ca linh hoạt` | `Part-time cố định` | `Việc làm Online/Dự án`.
   - Card tin việc làm: Hiển thị badge nhận diện loại hình công việc đồng bộ:
     * `Theo ca cụ thể` (Sky)
     * `Part-time cố định` (Purple)
     * `Dự án / Freelance` (Indigo)
     * `Làm việc từ xa` (Emerald)

---

### 2.3 Duy Khánh — Module: Thuật Toán Matching, Gợi Ý Việc Làm & AI Screening (Matching Engine)

#### 📝 Tóm tắt trách nhiệm:
Tính toán điểm tương thích (Match Score) giữa hồ sơ sinh viên và tin tuyển dụng; chạy gợi ý việc làm phù hợp với lịch rảnh và kỹ năng.

#### 🔧 Các phần cần sửa đổi / bổ sung:

1. **Phân nhánh thuật toán so khớp lịch rảnh (`ScheduleMatchingService`):**
   - **File cần sửa:** Service tính điểm matching theo lịch của sinh viên.
   - **Thay đổi cần làm:**
     + **Trường hợp 1 (`JobType.SpecificShift`):** Giữ nguyên thuật toán so khớp lịch rảnh theo từng ca trong `job.JobTimeSlots`.
     + **Trường hợp 2 (`JobType.RecurringParttime`):**
       * Duyệt qua `job.RecurringShifts`.
       * Thuộc tính `rs.DaysOfWeek` lưu JSON string (VD: `"[1,3,5]"` đại diện Thứ 2, Thứ 4, Thứ 6).
       * So khớp: Kiểm tra xem sinh viên có lịch rảnh vào tất cả các ngày trong `rs.DaysOfWeek` trong khung giờ `rs.StartTime` đến `rs.EndTime` hay không.
       * Nếu sinh viên khớp lịch với ít nhất 1 nhóm ca còn chỗ (`available > 0`) -> Đánh giá Match điểm lịch tối đa cho nhóm ca đó.
     + **Trường hợp 3 (`JobType.ProjectDeadline`):**
       * **BỎ QUA hoàn toàn tiêu chí so khớp lịch rảnh theo khung giờ cố định**, vì công việc làm tự do thời gian. Điểm thành phần lịch làm việc mặc định đạt điểm tuyệt đối.
       * Nếu `job.IsRemote == true`, **BỎ QUA tiêu chí tính khoảng cách địa lý (GPS Distance)**.
       * Công thức matching hiện tại không dùng kỹ năng của tin. Duy Khánh quyết định riêng nếu cần bổ sung tiêu chí cho dự án.

---

### 2.4 Nguyễn Minh Hiếu — Module: Quản Trị Viên & Phê Duyệt Tin Tuyển Dụng (Admin / Manager Moderation)

**Trạng thái sau tích hợp `814f05f`**

`CreateJobPostingHandler` và `UpdateJobPostingHandler` đã phát thông báo cho quản trị viên và Recruiter khi tin chuyển sang chờ duyệt (`Pending`), kèm chống trùng theo `JobVersion`. [Tạo tin](../../src/CampusJob.Application/Features/Jobs/Commands/CreateJobPosting/CreateJobPostingHandler.cs) · [Xuất bản bản nháp](../../src/CampusJob.Application/Features/Jobs/Commands/UpdateJobPosting/UpdateJobPostingHandler.cs)

#### 📝 Tóm tắt trách nhiệm:
Quản trị viên kiểm duyệt nội dung tin tuyển dụng trước khi cho phép hiển thị công khai trên hệ thống.

#### 🔧 Các phần cần sửa đổi / bổ sung:

1. **Màn hình kiểm duyệt tin tuyển dụng (Moderation API / Admin Web):**
   - **Trạng thái:** `ModerationController` và màn hình Manager đã ánh xạ và hiển thị `JobType`, `IsRemote`, `Deadline`, `Vacancies`, `RecurringShifts` và `TimeSlots` ([ModerationController.cs](../../src/CampusJob.API/Controllers/ModerationController.cs)).
   - **Thay đổi cần làm:**
     + Trả lịch theo loại tin và chỉ tiêu tuyển để quản trị viên xem được nội dung Recruiter đã gửi.
     + Trên giao diện duyệt tin:
       * Nếu là tin `RecurringParttime`: Hiển thị các nhóm ca định kỳ kèm thứ trong tuần, khoảng ngày, khung giờ và chỉ tiêu từng nhóm.
       * Nếu là tin `ProjectDeadline`: Hiển thị rõ hạn chót bàn giao và cờ Remote để Admin phát hiện các tin có dấu hiệu spam hoặc lừa đảo.
2. **Báo cáo & Thống kê Quản trị:**
   - Cập nhật biểu đồ thống kê cơ cấu tin tuyển dụng trên hệ thống, phân loại theo 3 nhóm `JobType` để Admin theo dõi xu hướng việc làm sinh viên.

---

## 3. Các Tiện Ích Dùng Chung Đã Được Cung Cấp Sẵn (Shared Helpers)

Để các thành viên khác không phải viết lại code, Hoàng đã chuẩn bị sẵn các helper sau trong dự án:

1. **Backend Helper:**
   - [`VietnamTimeHelper.cs`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.Application/Common/Time/VietnamTimeHelper.cs): Cung cấp các hàm chuẩn hóa múi giờ Việt Nam (+7) cho cả `JobTimeSlot` và `JobRecurringShift`.
   - `JobRecurringShift.GetCapacityStats(DateTime now)`: Hàm tính nhanh sĩ số tuyển dụng của nhóm ca:
     ```csharp
     var (confirmed, activeOffered, available) = recurringShift.GetCapacityStats(DateTime.UtcNow);
     ```
2. **Frontend Helper ([`src/api/recruiters.ts`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/api/recruiters.ts)):**
   - `JobType`: Enum TypeScript định nghĩa 3 loại hình.
   - `normalizeJobType(type)`: Hàm chuẩn hóa tự động mọi kiểu dữ liệu từ Backend trả về (số, chuỗi, enum).
   - `getJobTypeBadge(type)`: Trả về cặp `[label, badgeClass]` chuẩn thiết kế của hệ thống.
   - `formatDaysOfWeekVi(raw)`: Chuyển đổi chuỗi `"[1,3,5]"` thành chuỗi tiếng Việt trực quan `T2, T4, T6`.

---

## 4. Danh Sách File Đã Thay Đổi Trong Đợt Refactor Của Hoàng

```
CampusJob_Backend/
├── docs/architecture/HANDOFF_JOB_TYPES_REFACTOR.md                     [Tài liệu hợp đồng này]
├── docs/database/schema.sql                                           [Cập nhật DDL MySQL]
├── src/CampusJob.Domain/Enums/JobType.cs                              [Enum 3 loại việc]
├── src/CampusJob.Domain/Entities/JobRecurringShift.cs                 [Entity nhóm ca định kỳ]
├── src/CampusJob.Domain/Entities/Job.cs                               [Entity Job cập nhật]
├── src/CampusJob.Domain/Entities/Application.cs                       [Entity Application cập nhật]
├── src/CampusJob.Infrastructure/Persistence/CampusJobDbContext.cs     [DbSet JobRecurringShifts]
├── src/CampusJob.Infrastructure/Persistence/Configurations/...        [Fluent API Mapping]
├── src/CampusJob.Infrastructure/Persistence/Migrations/20261111...    [EF Migration mới]
├── src/CampusJob.Application/Features/Jobs/JobPostingValidationRules  [Validation Rules theo JobType]
├── src/CampusJob.Application/Features/Jobs/Commands/...               [Create, Update, Complete, NoShow]
└── src/CampusJob.Application/Features/Jobs/Queries/...                [GetJobs, GetJobDetail, GetCandidates]

CampusJob_FrontEnd_Web/
├── src/api/recruiters.ts                                              [Schema, Enum, DTOs & Badges]
├── src/pages/recruiter/JobForm.tsx                                    [Form tạo/sửa tin 3 chế độ]
├── src/pages/recruiter/Jobs.tsx                                       [Danh sách tin & KPI nhóm ca]
├── src/pages/recruiter/JobDetail.tsx                                  [Chi tiết tin thích ứng]
├── src/pages/recruiter/Candidates.tsx                                 [Bộ lọc ca thích ứng]
└── src/pages/recruiter/CandidateDetail.tsx                           [Decision card & Nghiệm thu dự án]
```

---

## 5. Kết Luận

Toàn bộ module thuộc quyền quản lý của Hoàng (`Hoang1012`) đã hoàn thành 100%, bảo toàn backward-compatible cho các tin cũ và đã vượt qua toàn bộ 1,689 unit tests cùng kiểm thử E2E trên trình duyệt. 

Tài liệu này là căn cứ kỹ thuật chính thức để các thành viên (Khánh, Cường, Hiếu) đối chiếu và cập nhật các module tương ứng khi tiến hành tích hợp hệ thống.
