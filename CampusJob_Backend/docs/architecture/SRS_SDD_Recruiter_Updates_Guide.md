# Hướng Dẫn Cập Nhật Toàn Diện SRS (`Report3.md`) & SDD (`Report4.md`) — Phân Hệ Recruiter (WBS 08 & WBS 09)

> **Tác giả phụ trách:** Hoàng (`Hoang1012`)
> - **WBS 08:** Quản lý Tin tuyển dụng, Lịch ca làm việc & Bộ tiêu chí sàng lọc AI (`Job Posting, Work Shifts & Custom AI Screening Criteria`)
> - **WBS 09:** Quản lý & Sàng lọc Ứng viên, Đề nghị nhận việc, Xác nhận hoàn thành ca, Báo vắng mặt & Đánh giá (`Recruiter Candidate Management, Job Offers, Shift Outcomes & Reviews`)
>
> **Tài liệu gốc đối chiếu:**
> - **SRS:** [`C:\SEP490_G50_CJOB\Tài Liệu\Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md)
> - **SDD:** [`C:\SEP490_G50_CJOB\Tài Liệu\Report4.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report4.md)

---

## 💡 Prompt Mẫu Dùng Cho ChatGPT Để Sửa SRS & SDD

Khi bạn muốn dùng ChatGPT để cập nhật file `Report3.md` (SRS) hoặc `Report4.md` (SDD), hãy đính kèm file này cùng phần nội dung tương ứng trong báo cáo và dán câu lệnh sau:

```text
Tôi đang cập nhật tài liệu SRS (Report3.md) và SDD (Report4.md) cho đồ án SEP490 - Hệ thống tìm việc làm theo ca CampusJob.
Dựa trên file hướng dẫn "SRS_SDD_Recruiter_Updates_Guide.md" đính kèm, hãy cập nhật chính xác các mục từ trạng thái "Before" sang "After" theo đúng văn phong tiếng Anh học thuật của tài liệu gốc.
Yêu cầu bắt buộc:
1. Giữ nguyên 100% cấu trúc bảng Markdown, ký tự escape (\_, \<, \>) và định dạng tiêu đề của tài liệu gốc.
2. Xóa bỏ các nhãn "[REVIEW REQUIRED]" tại các mục đã chốt quy tắc nghiệp vụ trong hướng dẫn (Ca qua đêm 1-12 giờ, Khóa tiêu chí AI khi đã có đơn, Chế độ lọc tiêu chí AI AND/OR, Bảo mật SĐT/Email ứng viên trước khi CONFIRMED).
3. Chỉ sửa đúng các mục được liệt kê, không tự ý rút gọn hay làm mất nội dung của các mục xung quanh.
```

---

## 📋 Tóm Tắt Tất Cả Các Thay Đổi Đã Chuẩn Hóa Trong Code

### WBS 08 — Kiểm tra loại công việc và lịch định kỳ

- Khoảng ngày của nhóm ca phải có ít nhất một buổi trùng với thứ đã chọn. Khi tự đóng tin theo lịch, hệ thống dùng giờ Việt Nam và xét cả giờ kết thúc ngày hôm sau.
- Danh sách tin áp dụng lọc kiểm duyệt trước khi phân trang. Tab Đang tuyển dùng điều kiện công khai hiện hành. Khi không tải được dữ liệu, hiển thị lỗi và thao tác Thử lại.

- **SRS (`Report3.md`, UC-53 và UC-54):** Khi tạo hoặc sửa tin định kỳ, mỗi nhóm ca phải có ít nhất một ngày làm từ Thứ Hai đến Chủ Nhật. Luồng sửa tin giữ loại công việc đã chọn khi tạo. Giới hạn chuẩn hóa cho cả 3 loại công việc: tối đa `10` ca (`SpecificShift`) / `10` nhóm ca (`RecurringParttime`), thời lượng ca `1–10` giờ (hỗ trợ ca qua đêm cho cả ca cụ thể và ca định kỳ), chỉ tiêu tuyển dụng (`Vacancies`) `1..20`, mức lương (`Salary`) **bắt buộc nhập (`NOT NULL`)**, và hạn nhận hồ sơ (`ExpiredAtUtc`) không được muộn hơn ngày ca/ngày bắt đầu sớm nhất (đồng bộ FE & BE).
- **SDD (`Report4.md`, API tạo và sửa tin):** `DaysOfWeek` là chuỗi chứa mảng JSON không rỗng gồm số nguyên `1`–`7`. Khi sửa tin, loại đã lưu quyết định quy tắc lương, lịch và hạn. Request có thể bỏ qua `JobType`. Nếu gửi loại khác, API trả `400 Bad Request` với lỗi tại `JobType`. Lỗi ngày làm được trả tại `RecurringShifts` kèm số thứ tự nhóm ca. Toàn bộ API thao tác/truy vấn job và ứng viên (`CloseJobPosting`, `UpdateJobVisibility`, `GetRecruiterJobDetail`, `GetJobCriteria`, `GetJobCandidates`, `GetRecruiterCandidateDetail`, `GetRecruiterCandidateCvAccess`, `SendJobOffer`, `ConfirmJobCompletion`, `RejectCandidate`, `ReportCandidateNoShow`, `SubmitCandidateReview`) dùng helper `EnsurePositiveJobId` / `EnsurePositiveJobAndApplicationId` để trả `400 Bad Request` (`ValidationException`) nếu `JobId <= 0` hoặc `ApplicationId <= 0`; `GetRecruiterJobs` giới hạn `Keyword <= 200` ký tự. Bảng `job_recurring_shifts` có 3 check constraint (`chk_recurring_shift_time`, `chk_recurring_shift_dates`, `chk_recurring_shift_vacancies`), bảng `jobs` có index `idx_jobs_status_expired`, và `ExpireOverdueJobsHandler` gửi thông báo `JOB_EXPIRED` cho NTD khi tin hết hạn.

### WBS 09 — Giới hạn báo vắng theo loại công việc

- Với nhóm định kỳ, báo vắng từ giờ bắt đầu buổi đầu và xác nhận hoàn thành sau giờ kết thúc **buổi làm đầu tiên** thực tế (hỗ trợ hoàn thành sớm nếu hai bên kết thúc trước hạn; vẫn giữ chỉ tiêu ghế đã tuyển và giải phóng lịch `Confirmed` tương lai của ứng viên). API chi tiết ứng viên trả hai mốc UTC để giao diện dùng cùng mốc với backend. Cửa sổ tự hoàn thành 72 giờ áp dụng cho cả ca cụ thể và ca định kỳ (tính từ mốc kết thúc buổi làm cuối cùng `EndUtc + 72h`, không áp dụng cho `ProjectDeadline`).

- **SRS (`Report3.md`, UC-48 và mục 9.4):** Dự án theo deadline (`ProjectDeadline`) không có ca để ghi nhận vắng mặt. Giao diện không hiển thị hành động **Báo vắng mặt** cho loại tin này.
- **SDD (`Report4.md`, mục IV.3.3):** Điều kiện chuyển từ `CONFIRMED` sang `NO_SHOW` loại trừ `ProjectDeadline`. API báo vắng trả `409 Conflict` với mã `3032` (`NoShowNotSupportedForProject`) trước khi mở transaction. Đơn vẫn ở `CONFIRMED` và không phát sinh lịch sử trạng thái, thông báo hay outbox.

### WBS 09 — Gửi offer và từ chối ứng viên theo loại công việc

- **SDD, luồng ca cụ thể đã triển khai:** API từ chối đọc lại trạng thái, quyền sở hữu và ca sau khi lấy khóa. Nếu đơn đã rút hoặc ca không còn hợp lệ, luồng dừng trước khi ghi trạng thái, lịch sử hoặc thông báo. Hạn phản hồi offer dùng thời lượng chung 12 giờ và được chặn tại giờ bắt đầu ca.
- **Bảo vệ Offer khi Đóng / Ẩn / Sửa hạn tin:**
  - **Đóng tin (`Closed`):** `CloseJobPostingHandler` khóa `jobs` (`FOR UPDATE`) và chặn đóng (`4018` — `CannotCloseJobWithActiveOffers`) khi tin còn đơn `Offered` chưa hết hạn. Đồng thời `RespondToJobOfferHandler` kiểm tra `job.Status == Open` khi Seeker bấm `Confirm` (`3035` — `JobNoLongerAcceptingOffers`), trong khi `Decline` vẫn được phép.
  - **Ẩn tin (`IsHidden = true`):** Chỉ ẩn khỏi danh sách công khai và chặn gửi Offer mới; các Offer đã gửi trước đó vẫn được phép `Confirm`.
  - **Sửa tin khi đã có ứng viên, Giới hạn 60 ngày & Bản nháp (`UpdateJobPostingHandler` / `JobPostingValidationRules`):**
    + **Khóa toàn bộ tin `Open` đã có ứng viên (`4020` — `AppliedJobCannotBeModified`):** Khi tin `Open` có `Applications.Count > 0` và `ManagerModerationStatus != ChangesRequested`, không cho phép sửa JD, lương, ca làm, chỉ tiêu hay gia hạn/rút ngắn `ExpiredAtUtc`.
    + **Chế độ sửa giới hạn khi `ChangesRequested` đã có ứng viên (`4023` — `AppliedJobCoreTermsCannotBeModified`):** Khi tin `Open` có `Applications.Count > 0` và `ManagerModerationStatus == ChangesRequested`, khóa cứng các trường điều kiện cốt lõi (`CategoryId`, `Salary`, `SalaryType`, `IsRemote`, `Address`, `ExpiredAtUtc`, `Deadline`, `Vacancies` và toàn bộ ca làm việc; so sánh thời gian theo phút `TruncateToMinuteUtc` và giữ nguyên mốc gốc trong DB), chỉ cho phép sửa `Title`, `Description`, `Requirements` (và giữ khóa `JobCandidateCriteria`). Nếu nội dung text (`Title`/`Description`/`Requirements`) thay đổi, hệ thống tự động tạo `Notification` + `NotificationOutbox` (`JOB_POSTING_UPDATED`) trong cùng transaction cho các ứng viên đang active (`Pending`, `Offered`, `Confirmed`, 1 thông báo/ứng viên). AI Candidate Screening không còn đọc `JobSeekerSchedules` / `JobSeekerSpecificBusyDates` khi chấm hồ sơ.
    + **Giới hạn vòng đời tối đa `60 ngày` (`MaxJobLifetimeDays = 60`):** `ExpiredAtUtc` không được vượt quá `60 ngày` kể từ lúc tạo/đăng tin (`CreatedAtUtc` khi sửa, `UtcNow` khi tạo mới).
    + **Bản nháp (`Draft`) được phép đổi `JobType`:** Khi `Status == Draft`, Recruiter có thể chuyển đổi qua lại giữa 3 loại hình (`SpecificShift`, `RecurringParttime`, `ProjectDeadline`); hệ thống tự động dọn dữ liệu ca/deadline cũ trước khi lưu.
    + **Sửa hạn tin khi có Offer (`ExpiredAtUtc` / `Deadline`):** Vẫn bảo vệ không rút ngắn xuống trước `nowUtc` hoặc sớm hơn `OfferExpiresAtUtc` của đơn `Offered` còn hiệu lực (`4019` — `JobDeadlineCannotPrecedeActiveOffers`).
- **SRS/SDD, chờ tích hợp:** Quy tắc đã duyệt cho ca định kỳ và dự án nằm ở [mục 2.1.1 của tài liệu bàn giao](HANDOFF_JOB_TYPES_REFACTOR.md#211-phối-hợp-gửi-từ-chối-nhận-và-hết-hạn-offer-cho-ba-loại-công-việc). Cần có hợp đồng đọc và khóa cho ba loại đơn để mở rộng thao tác từ chối; gửi offer còn phụ thuộc vào khả năng phản hồi và hết hạn phía Seeker.

1. **Giới hạn thời lượng ca làm việc `1–12 giờ` & Hỗ trợ Ca Đêm / Ca Qua Đêm (`ShiftTimeRules`):**
   - **Thời lượng 1 ca (`MinShiftDuration` – `MaxShiftDuration`):** Từ **tối thiểu 1 giờ** đến **tối đa 12 giờ** (ngăn chặn lỗi nhập ngược giờ bắt đầu/kết thúc tạo ra ca 16–20 tiếng bất hợp lý).
   - **Ca trong ngày (`start_time < end_time`):** Bắt đầu và kết thúc trong cùng ngày `work_date` (múi giờ `Asia/Ho_Chi_Minh`, `UTC+7`).
   - **Ca qua đêm (`start_time > end_time`):** Bắt đầu vào ngày `work_date` và kết thúc lúc `end_time` ngày hôm sau (`work_date + 1 day`). Trên giao diện hiển thị chú thích tự nhiên `(sáng hôm sau)` / `(trưa hôm sau)` ngay sau giờ kết thúc và gắn nhãn `[Ca qua đêm]`.
   - **Nhãn Ca đêm (`IsNightShift`):** Ca làm việc có bất kỳ khoảng thời gian nào giao với khung giờ đêm **`22:00 – 06:00`** được gắn nhãn `[Ca đêm]`.
   - **Kiểm tra trùng lịch (`DoShiftsOverlap`):** Quy đổi về khoảng nửa mở `[StartUtc, EndUtc)` để bắt chính xác xung đột xuyên qua nửa đêm.
2. **Quy tắc khóa Ca làm việc & Tiêu chí AI khi chỉnh sửa tin (`UC-54`, `UC-50`):**
   - Các ca làm việc đã có ứng viên nộp đơn (`totalApplications > 0`) không được xóa hoặc đổi ngày/giờ; chỉ được phép giữ nguyên hoặc tăng số lượng chỉ tiêu (`vacancies`).
   - Bộ tiêu chí sàng lọc AI (`job_candidate_criteria`) tự động **khóa cố định (freeze)** ngay khi bài đăng đã có ứng viên nộp đơn hoặc khi bài đăng ở trạng thái `Closed` / `Expired`.
3. **Bộ lọc & Hiển thị Quản lý Ứng viên (`UC-43`, `UC-51`, `Screen 9.1`):**
   - **Chế độ mặc định `"Tất cả tin tuyển dụng"`:** Khi mở trang Quản lý ứng viên từ menu, hệ thống mặc định hiển thị tổng hợp ứng viên từ tất cả các tin đã xuất bản (loại bỏ các tin `Draft`, sắp xếp các tin có nhiều hồ sơ lên đầu danh sách) và hiển thị tên bài đăng (`💼 Tên công việc`) trên từng thẻ ứng viên.
   - **Gom nhóm ứng viên nộp nhiều ca trong cùng 1 tin (`Candidates.tsx`):** Gom thẻ theo `(jobId, jobSeekerId)`. Với ứng viên nộp $\ge 2$ ca trên cùng 1 tin: Cột 2 hiển thị danh sách từng ca (`Ngày · Giờ · Trạng thái`) bấm trực tiếp tới `applicationId` của ca đó (mặc định 3 ca ưu tiên nhất kèm nút `+ X ca khác ▾` mở rộng có thanh cuộn) và ẩn khối tiêu chí AI trên card nhiều ca; Cột 3 bỏ badge trạng thái đơn lẻ và giữ nút `Xem hồ sơ →` trỏ về ca ưu tiên nhất (`Pending` $\rightarrow$ `Offered` $\rightarrow$ `Confirmed` $\rightarrow$ `Completed`).
   - **Kết hợp nhiều tiêu chí AI:** Mặc định lọc theo chế độ **`AND`** (*Đạt tất cả tiêu chí đã chọn*) và cho phép Nhà tuyển dụng chuyển đổi linh hoạt giữa **`AND`** và **`OR`** (*Đạt ít nhất 1 tiêu chí*).
4. **Bảo mật Số điện thoại & Email của Ứng viên trước khi chốt ca (`Screen 9.1`, `Screen 9.2`):**
   - **Khi chưa chốt ca (`PENDING`, `OFFERED`, `REJECTED`, `WITHDRAWN`, `OFFER_EXPIRED`, `CANCELLED_CONFLICT`, `DECLINED`):**
     - Trên trang danh sách (`Candidates.tsx`): Hiển thị `🔒 Liên hệ mở sau khi chốt ca`.
     - Trên trang chi tiết (`CandidateDetail.tsx`): Che một phần Số điện thoại (`098••••321`) và Email (`ho••••@fpt.edu.vn`) kèm dòng chú thích hướng dẫn tự động mở khóa theo từng trạng thái.
   - **Khi 2 bên đã xác nhận ca làm (`CONFIRMED`, `COMPLETED`, `NO_SHOW`):** Tự động mở khóa và hiển thị đầy đủ 100% Số điện thoại & Email.
5. **Tinh gọn Giao diện Quản lý Tin tuyển dụng (`Screen 7.1`, `Screen 7.2`):**
   - Hỗ trợ chọn vị trí qua Bản đồ tương tác (`LocationPickerModal`) kèm mục thu gọn **`▼ Tùy chọn nâng cao: Nhập tọa độ thủ công`** (`Latitude` / `Longitude`) trên form tạo/sửa tin; ẩn dãy số tọa độ GPS thô và mã ID nội bộ (`#id`) trên các trang xem danh sách/chi tiết.
   - Ẩn nút `Xem ứng viên` / `Duyệt đơn ứng tuyển` đối với các tin đang ở trạng thái Bản nháp (`Draft`).
6. **Quy chuẩn Modal & Panel trong Vòng đời Ứng viên (`Screen 9.1`, `Screen 9.2`, `CandidateActionModals.tsx`):**
   - Trên danh sách (`Candidates.tsx`), nút thao tác nhanh (cho ứng viên 1 ca đã `CONFIRMED` sau giờ kết thúc) dùng nhãn `Xác nhận hoàn thành` (hoặc `Nghiệm thu dự án`) và mở Modal `CandidateCompleteConfirmModal`. Không hỗ trợ duyệt/hoàn thành gộp nhiều ca (`batch_offer` / `batch_complete`) để đảm bảo đọc đúng CV, lời nhắn và kết quả AI của từng ca.
   - Trên chi tiết (`CandidateDetail.tsx`), thanh `Các ca đã nộp (N)` hiển thị `Ngày (Giờ)` để chuyển nhanh giữa các đơn của cùng ứng viên; `Gửi lời mời` & `Từ chối` giữ dạng **Panel inline** để duyệt từng ca độc lập; `Xác nhận hoàn thành ca/công việc` (`CandidateCompleteConfirmModal`) và `Báo cáo vắng mặt` (`CandidateNoShowModal` kèm 3 chip lý do nhanh) mở dạng **Modal** đồng bộ trước khi tự bật `ReviewCandidateModal`.

---

## PHẦN 1: Các Mục Cần Cập Nhật Trong SRS (`Report3.md`)

Dưới đây là **9 vị trí** trong file [`Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md) thuộc phạm vi của Hoàng (`WBS 08 & WBS 09`):

---

### 1.1. Mục `3.2.17 job_time_slots` (Dòng `379–386`)

- **Vị trí trong [`Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md#L379-L386):** Bổ sung cột `vacancies`, ràng buộc `CHECK (start_time <> end_time)` và quy tắc ca trong ngày / ca qua đêm (`1–12 giờ`).

#### Nội dung hiện tại (Before):
```markdown
**3.2.17 job\_time\_slots**

| Field | Value |
| :---- | :---- |
| Purpose | Specifies the exact work dates and time slots for a particular job. |
| Key business attributes | id (PK), job\_id (FK), work\_date, start\_time, end\_time |
| Business identity / uniqueness | PRIMARY KEY (id); FK: job\_id → jobs.id |
| Status / lifecycle | No ENUM status/lifecycle field declared in the supplied DDL. |
```

#### Nội dung thay thế (After):
```markdown
**3.2.17 job\_time\_slots**

| Field | Value |
| :---- | :---- |
| Purpose | Specifies the exact work dates, start/end times (supporting both same-day shifts where start\_time \< end\_time and overnight shifts crossing midnight into work\_date + 1 day where start\_time \> end\_time, with duration between 1 and 12 hours), and per-shift vacancy capacities for a particular job. |
| Key business attributes | id (PK), job\_id (FK), work\_date, start\_time, end\_time, vacancies |
| Business identity / uniqueness | PRIMARY KEY (id); FK: job\_id → jobs.id; CHECK (start\_time \<\> end\_time); CHECK (vacancies \> 0) |
| Status / lifecycle | No ENUM status/lifecycle field declared in the supplied DDL. |
```

---

### 1.2. Mục `III.3.1 Create Job Posting (UC-53)` (Dòng `1059–1067`)

- **Vị trí trong [`Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md#L1059-L1067):** Thay thế `[REVIEW REQUIRED]` ở `A3. Overnight shifts` bằng quy tắc lưu trữ ca qua đêm và giới hạn thời lượng `1–12 giờ`.

#### Nội dung hiện tại (Before):
```markdown
| **Alternative Flows** | A1. Invalid dates/times, non-positive shift vacancies, overlapping owned slots, or no quota: block publication.  A2. AI moderation pending/flagged: job remains non-public until relevant Manager approval.  A3. Overnight shifts: \[REVIEW REQUIRED\] storage/time-zone policy. |  |  |
```

#### Nội dung thay thế (After):
```markdown
| **Alternative Flows** | A1. Invalid dates/times (start\_time = end\_time, shift duration outside 1–12 hours, or past shift start), non-positive shift vacancies, overlapping slots within the same posting (evaluated across calendar days in Asia/Ho\_Chi\_Minh), or no quota: block publication.  A2. AI moderation pending/flagged: job remains non-public until relevant Manager approval.  A3. Overnight shifts (start\_time \> end\_time): stored as a single job\_time\_slot anchored on the shift start date (work\_date in Asia/Ho\_Chi\_Minh) and ending at end\_time on work\_date + 1 day. |  |  |
```

---

### 1.3. Mục `III.3.2 Edit Job Posting (UC-54)` & `III.3.3 Manage Job Custom Criteria (UC-50)` (Dòng `1069–1088`)

- **Vị trí trong [`Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md#L1069-L1088):** Xóa `[REVIEW REQUIRED]` ở `UC-50` và làm rõ quy tắc khóa ca làm việc / khóa bộ tiêu chí AI khi tin tuyển dụng đã có ứng viên nộp đơn.

#### Nội dung hiện tại (Before):
```markdown
| **Alternative Flows** | A1. Recruiter attempts to change an applied-for shift or criterion affecting existing AI screening: reject or require a reviewed change/version policy.  A2. Invalid input, protected status or concurrent update: preserve persisted values. |  |  |
| **Postconditions** | The Recruiter’s editable job fields are updated without silently bypassing moderation rules. |  |  |

### **3.3 Manage Job Custom Criteria (UC-50)**

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | The Recruiter defines and manages custom criteria used to evaluate or identify suitable candidates for a job. |  |  |
| **Preconditions** | A valid active account is authenticated with actor role Recruiter; the operation is authorized for the current resource. Job and criteria records (if any) must belong to the Recruiter. |  |  |
| **Normal Flow** | 1\. Recruiter opens Create/Edit Job Posting and adds job-specific screening criteria.  2\. System shows each criterion name/value and Required option.  3\. Recruiter validates and saves the criteria for the owned job.  4\. System stores criteria in job\_candidate\_criteria.  5\. When an application is submitted, the AI worker evaluates saved criteria asynchronously and stores per-criterion results. |  |  |
| **Alternative Flows** | A1. Invalid/duplicate criterion or permitted count exceeded: show validation errors.  A2. Criteria altered after applications exist: \[REVIEW REQUIRED\] freeze/version existing criteria to protect result consistency. |  |  |
```

#### Nội dung thay thế (After):
```markdown
| **Alternative Flows** | A1. Recruiter attempts to delete or alter the date/time of an applied-for shift, reduce shift vacancies below active reservations/confirmations, or modify AI criteria after applications exist: block modification and preserve existing records.  A2. Invalid input, CLOSED/EXPIRED job status, or concurrent update: preserve persisted values. |  |  |
| **Postconditions** | The Recruiter’s editable job fields are updated without silently bypassing moderation rules. |  |  |

### **3.3 Manage Job Custom Criteria (UC-50)**

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | The Recruiter defines and manages custom criteria used to evaluate or identify suitable candidates for a job. |  |  |
| **Preconditions** | A valid active account is authenticated with actor role Recruiter; the operation is authorized for the current resource. Job and criteria records (if any) must belong to the Recruiter, and the job has not yet received applications nor reached CLOSED/EXPIRED status. |  |  |
| **Normal Flow** | 1\. Recruiter opens Create/Edit Job Posting or Job Detail Criteria Management and configures job-specific screening criteria.  2\. System shows each criterion name/value and Required option.  3\. Recruiter validates and saves the criteria for the owned job.  4\. System stores criteria in job\_candidate\_criteria.  5\. When an application is submitted, the AI worker evaluates saved criteria asynchronously and stores per-criterion results. |  |  |
| **Alternative Flows** | A1. Invalid/duplicate criterion or permitted count exceeded: show validation errors.  A2. Criteria altered after applications exist or when job is CLOSED/EXPIRED: freeze existing criteria (read-only lock) to protect AI evaluation consistency across applicants. |  |  |
```

---

### 1.4. Mục `III.4.2 Manage Candidates (UC-43)` & `III.4.3 Filter Candidates by Criteria Using AI (UC-51)` (Dòng `1101–1120`)

- **Vị trí trong [`Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md#L1101-L1120):** Cập nhật chế độ xem mặc định tất cả tin đã xuất bản, quy tắc ẩn SĐT/Email trước khi chốt ca (`CONFIRMED`), và xóa `[REVIEW REQUIRED]` ở chế độ lọc tiêu chí AI (`AND`/`OR`).

#### Nội dung hiện tại (Before):
```markdown
### **4.2 Manage Candidates (UC-43)**

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | Recruiter manages per-shift candidate applications and distinguishes applied, invited, confirmed and terminal outcomes. |  |  |
| **Preconditions** | Authenticated Recruiter owns selected Job Posting and its shift. |  |  |
| **Normal Flow** | 1\. Recruiter opens candidates for an owned job and selects a shift.  2\. System lists applications and current PENDING/OFFERED/CONFIRMED/final states for the selected shift.  3\. Recruiter filters by application status and saved AI criterion outcomes (MATCH/NO\_MATCH/UNKNOWN).  4\. Recruiter opens applicant details and may reject an eligible PENDING application or send a Job Offer using UC-46.  5\. System refreshes the list after a persisted decision. |  |  |
| **Alternative Flows** | A1. No candidates/AI results: show empty or not-yet-evaluated state.  A2. Screening FAILED or PROCESSING: do not display as NO\_MATCH.  A3. Another Recruiter owns the job: deny access. |  |  |
| **Postconditions** | Candidate and per-shift capacity are accurately displayed; viewing does not modify application state. |  |  |

### **4.3 Filter Candidates by Criteria Using AI (UC-51)**

| Primary Actors | Recruiter | Secondary Actors | AI evaluator runs separately before Recruiter filtering |
| :---- | :---- | :---- | :---- |
| **Description** | The Recruiter filters candidates for an owned job/shift using precomputed per-criterion AI results; this action does not call the AI model synchronously. |  |  |
| **Preconditions** | Recruiter owns selected shift; persisted AI results/tasks may exist. |  |  |
| **Normal Flow** | 1\. Recruiter opens Candidate Management for an owned job and selects a shift.  2\. System lists available job\_candidate\_criteria and status of AI evaluations.  3\. Recruiter selects one or more checkboxes.  4\. Backend queries application\_criteria\_results for persisted MATCH outcomes on selected criterion IDs and scopes results to the job/shift.  5\. System displays matched applications, making UNKNOWN, PROCESSING and FAILED distinct from NO\_MATCH. |  |  |
| **Alternative Flows** | A1. Missing evaluation: show unprocessed/unavailable, not failed criterion.  A2. AI worker error: show FAILED screening task; candidate application remains valid.  A3. Multiple-checkbox mode: AND/OR is still \[REVIEW REQUIRED\] unless separately approved; do not claim a definitive rule. |  |  |
| **Postconditions** | Filter results are returned from stored data; no new AI evaluation is triggered by viewing/filtering. |  |  |
```

#### Nội dung thay thế (After):
```markdown
### **4.2 Manage Candidates (UC-43)**

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | Recruiter manages candidate applications across all owned published jobs or for a specific job/shift, distinguishing applied, invited, confirmed and terminal outcomes while protecting candidate contact privacy prior to shift confirmation. |  |  |
| **Preconditions** | Authenticated Recruiter owns the queried Job Postings and shifts. |  |  |
| **Normal Flow** | 1\. Recruiter opens Candidate Management (defaulting to all owned published jobs sorted by application count, or scoped to a specific job and shift).  2\. System lists applications with their current PENDING/OFFERED/CONFIRMED/final states, masking direct contact info (phone/email) until an application reaches CONFIRMED/COMPLETED/NO\_SHOW.  3\. Recruiter filters by application status, keyword, and saved AI criterion outcomes (MATCH/NO\_MATCH/UNKNOWN).  4\. Recruiter opens applicant details and may reject an eligible PENDING application or send a Job Offer using UC-46.  5\. System refreshes the list after a persisted decision. |  |  |
| **Alternative Flows** | A1. No candidates/AI results: show empty or not-yet-evaluated state.  A2. Screening FAILED or PROCESSING: do not display as NO\_MATCH.  A3. Another Recruiter owns the job: deny access. |  |  |
| **Postconditions** | Candidate and per-shift capacity are accurately displayed; viewing does not modify application state. |  |  |

### **4.3 Filter Candidates by Criteria Using AI (UC-51)**

| Primary Actors | Recruiter | Secondary Actors | AI evaluator runs separately before Recruiter filtering |
| :---- | :---- | :---- | :---- |
| **Description** | The Recruiter filters candidates for an owned job/shift using precomputed per-criterion AI results; this action does not call the AI model synchronously. |  |  |
| **Preconditions** | Recruiter owns selected job/shift; persisted AI results/tasks may exist. |  |  |
| **Normal Flow** | 1\. Recruiter selects a specific owned job (and optionally a shift) in Candidate Management.  2\. System lists available job\_candidate\_criteria and status of AI evaluations.  3\. Recruiter selects one or more criterion checkboxes and chooses the combination mode (defaulting to AND, with an option to switch to OR or filter by all required criteria).  4\. Backend queries application\_criteria\_results for persisted MATCH outcomes according to the selected matchMode (AND/OR) and scopes results to the job/shift.  5\. System displays matched applications, making UNKNOWN, PROCESSING and FAILED distinct from NO\_MATCH. |  |  |
| **Alternative Flows** | A1. Missing evaluation: show unprocessed/unavailable, not failed criterion.  A2. AI worker error: show FAILED screening task; candidate application remains valid.  A3. All-jobs overview selected: per-job custom criterion checkboxes remain collapsed until a specific job is selected. |  |  |
| **Postconditions** | Filter results are returned from stored data; no new AI evaluation is triggered by viewing/filtering. |  |  |
```

---

### 1.5. Mục `III.5.3 Confirm Job Completion (UC-47)` (Dòng `1143–1151`)

- **Vị trí trong [`Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md#L1143-L1151):** Làm rõ cách tính thời điểm kết thúc ca cho cả ca trong ngày (`work_date`) và ca qua đêm (`work_date + 1 day`).

#### Nội dung hiện tại (Before):
```markdown
| **Preconditions** | The application belongs to an owned shift, has status CONFIRMED, and its scheduled work period has ended. |  |  |
| **Normal Flow** | 1\. Recruiter opens the CONFIRMED application after the shift.  2\. System shows shift and candidate details and a Confirm Completion action.  3\. Recruiter confirms completion.  4\. System verifies authorization, work time and current CONFIRMED status.  5\. System updates status to COMPLETED, records history and enables a permitted candidate review. |  |  |
```

#### Nội dung thay thế (After):
```markdown
| **Preconditions** | The application belongs to an owned shift, has status CONFIRMED, and its scheduled work period has ended (evaluated at end\_time on work\_date for same-day shifts, or end\_time on work\_date + 1 day for overnight shifts in Asia/Ho\_Chi\_Minh). |  |  |
| **Normal Flow** | 1\. Recruiter opens the CONFIRMED application after the shift.  2\. System shows shift and candidate details and a Confirm Completion action.  3\. Recruiter confirms completion.  4\. System verifies authorization, shift end instant (accounting for work\_date + 1 day when start\_time \> end\_time) and current CONFIRMED status.  5\. System updates status to COMPLETED, records history and enables a permitted candidate review. |  |  |
```

---

### 1.6. Mục `III.7.2 Create and Edit Job Postings — Field Description` (Dòng `2077–2095`)

- **Vị trí trong [`Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md#L2077-L2095):** Cập nhật mô tả trường `Workplace address / map location` (ghim bản đồ + tùy chọn nâng cao nhập tọa độ thủ công) và `Shift end time` (hỗ trợ ca qua đêm, thời lượng `1–12 giờ`).

#### Nội dung hiện tại (Before):
```markdown
| Workplace address / map location | Required work location when applicable; preserve selected address/coordinates. |
| Work date | Required for each dated shift; multiple work slots may belong to the posting. |
| Shift start time | Required exact TIME value; no 60-minute rounding. |
| Shift end time | Required and after start for a same-day shift; overnight support is not yet approved. |
```

#### Nội dung thay thế (After):
```markdown
| Workplace address / map location | Required work location; supports interactive map pinning, auto-geocoding, and a collapsible advanced manual Latitude/Longitude input option. |
| Work date | Required start calendar date (in Asia/Ho\_Chi\_Minh) for each shift; multiple work slots may belong to the posting. |
| Shift start time | Required exact TIME value on work\_date; no 60-minute rounding. |
| Shift end time | Required exact TIME value (end\_time \<\> start\_time); supports both same-day shifts (end\_time \> start\_time on work\_date) and overnight shifts crossing midnight (end\_time \< start\_time, ending on work\_date + 1 day), with total shift duration between 1 and 12 hours. |
```

---

### 1.7. Mục `III.9.1 Manage Candidates and AI Screening` (Dòng `2180–2201`)

- **Vị trí trong [`Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md#L2180-L2201):** Cập nhật hành vi mặc định `"Tất cả tin tuyển dụng"`, ẩn SĐT/Email khi chưa chốt ca, và xóa `[REVIEW REQUIRED]` ở quy tắc kết hợp tiêu chí AI.

#### Nội dung hiện tại (Before):
```markdown
**Screen behavior:** Checkbox filtering is proposed to use AND; \[REVIEW REQUIRED\] final combination policy. Distinguish MATCH, NO\_MATCH and UNKNOWN, and show pending/failed AI task states.

**Related use cases:** UC-43, UC-44, UC-50, UC-51.

#### **Field Description**

| Field Name | Description |
| :---- | :---- |
| Owned job / shift selector | Restrict candidate results to owned job and selected shift. |
| Candidate search | Search supported applicant identity keywords. |
| Application status filter | PENDING/OFFERED/CONFIRMED and eligible other states; independent of AI outcome. |
| Custom criteria checkboxes | Use saved job criterion names/conditions; UI must clearly indicate selected criteria. |
| Criteria combination | Multiple selected criteria proposed as AND; \[REVIEW REQUIRED\] confirm final filter logic. |
| Criterion results | Show MATCH, NO\_MATCH or UNKNOWN from stored application\_criteria\_results. |
| AI processing badge | Show task PENDING/PROCESSING/FAILED separately; no new AI request on checkbox change. |
| Candidate list/actions | Display candidate, matched criteria and permitted View/Offer/Reject controls. |

 

**Note:** AI criterion results are persisted asynchronously as MATCH, NO\_MATCH or UNKNOWN. Recruiter filtering queries stored results; it does not trigger a fresh AI evaluation. \[REVIEW REQUIRED\] Confirm the proposed AND rule for multiple selected criteria.
```

#### Nội dung thay thế (After):
```markdown
**Screen behavior:** Defaults to showing candidates across all published owned jobs (excluding DRAFT postings and prioritizing postings with applications) or scopes to a specific selected job and shift. Multi-shift applications from the same applicant on one job are grouped into a single candidate card showing clickable per-shift links (3 priority shifts visible by default with an inline expand toggle) while hiding aggregate AI criteria and single-status pills to prevent cross-shift ambiguity; each shift is reviewed and acted on individually. Multi-criterion checkbox filtering defaults to AND with a recruiter-selectable AND/OR toggle. Direct contact details (phone/email) remain hidden on the summary card until at least one shift reaches CONFIRMED/COMPLETED/NO\_SHOW.

**Related use cases:** UC-43, UC-44, UC-50, UC-51.

#### **Field Description**

| Field Name | Description |
| :---- | :---- |
| Owned job / shift selector | Defaults to all published owned jobs (sorted by application count descending, excluding DRAFT jobs) or restricts candidate results to a specific owned job and shift. |
| Candidate search | Search applicant name keywords. |
| Application status filter | PENDING/OFFERED/CONFIRMED and eligible other states; independent of AI outcome. |
| Custom criteria checkboxes | Use saved job criterion names/conditions when a specific job is selected; UI clearly indicates selected criteria. |
| Criteria combination | Defaults to AND (must match all selected criteria) with an explicit AND/OR mode selector. |
| Criterion results | Show MATCH, NO\_MATCH or UNKNOWN from stored application\_criteria\_results. |
| AI processing badge | Show task PENDING/PROCESSING/FAILED separately; no new AI request on checkbox change. |
| Candidate list/actions | Display candidate name, applied job title (when viewing all jobs), contact lock status (unlocked only for CONFIRMED/COMPLETED/NO\_SHOW), matched criteria and permitted actions. |

 

**Note:** AI criterion results are persisted asynchronously as MATCH, NO\_MATCH or UNKNOWN. Recruiter filtering queries stored results using the selected AND/OR combination mode; it does not trigger a fresh AI evaluation.
```

---

### 1.8. Mục `III.9.2 View Candidate Details and Profile` (Dòng `2219–2228`)

- **Vị trí trong [`Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md#L2219-L2228):** Bổ sung quy tắc che một phần Số điện thoại & Email (`098••••321`, `ho••••@domain`) kèm thông báo hướng dẫn trước khi 2 bên xác nhận ca làm việc.

#### Nội dung hiện tại (Before):
```markdown
| Field Name | Description |
| :---- | :---- |
| Candidate identity / profile | Display permitted identity, public skills and work experience. |
| Application evidence | Show CV snapshot and portfolio evidence where authorized. |
| Custom criterion table | Present criterion, AI outcome and short reason, including UNKNOWN. |
| Selected shift | Show exact date/time and applicant status for this application. |
| View public profile | Respect Job Seeker PUBLIC/HIDDEN visibility and Recruiter access scope. |
```

#### Nội dung thay thế (After):
```markdown
| Field Name | Description |
| :---- | :---- |
| Candidate identity / profile | Display full name, gender, date of birth, address, reputation metrics, and public skills. Direct contact fields (phone\_number and email) are partially masked (e.g., 098••••321, ho••••@domain) with a contextual status notice while the application is PENDING/OFFERED/unconfirmed, and automatically unlock in full once the application reaches CONFIRMED, COMPLETED, or NO\_SHOW. |
| Application evidence | Show CV snapshot and portfolio evidence where authorized. |
| Custom criterion table | Present criterion, AI outcome and short reason, including UNKNOWN. |
| Selected shift | Show exact date/time (including overnight shift end-period indicator when end\_time \< start\_time) and applicant status for this application. |
| View public profile | Respect Job Seeker PUBLIC/HIDDEN visibility and Recruiter access scope. |
```

---

### 1.9. Mục `V.1 Business Rules — BR-25` (Dòng `3545`)

- **Vị trí trong [`Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md#L3545):** Quy tắc nghiệp vụ `BR-25` về lập lịch ca làm việc (`1–12 giờ`, hỗ trợ ca qua đêm).

#### Nội dung hiện tại (Before):
```markdown
| ***BR-25*** | *Recruiter shifts retain exact work\_date, start\_time, and end\_time, with independent vacancies. Shift time is not rounded to hourly calendar cells.* | *Shift scheduling* | *Supports 1–2 hour and minute-specific work engagements.* | *Job-time-slot validation and persistence.* |
```

#### Nội dung thay thế (After):
```markdown
| ***BR-25*** | *Recruiter shifts retain exact work\_date, start\_time, and end\_time (with start\_time \<\> end\_time and duration between 1 and 12 hours), supporting both same-day shifts and overnight shifts ending on work\_date + 1 day, with independent vacancies. Shift time is not rounded to hourly calendar cells.* | *Shift scheduling* | *Supports minute-specific same-day and cross-midnight work engagements without splitting a single overnight shift.* | *ShiftTimeRules, Job-time-slot validation, and persistence.* |
```

---

## PHẦN 2: Các Mục Cần Cập Nhật Trong SDD (`Report4.md`)

Dưới đây là **5 vị trí** trong [`Report4.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report4.md) (gồm 3 vị trí trực tiếp của Hoàng và 2 vị trí đồng bộ với nhóm ở mục Overnight Shift):

---

### 2.1. Mục `II.3.17 job_time_slots` (Dòng `302–313`)

- **Vị trí trong [`Report4.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report4.md#L302-L313):** Cập nhật ràng buộc vật lý `CHECK (start_time <> end_time)` và quy tắc ca qua đêm `1–12 giờ`.

#### Nội dung hiện tại (Before):
```markdown
**3.17 job\_time\_slots**

| Column | Type | Constraints | Notes |
| :---- | :---- | :---- | :---- |
| id | BIGINT | PRIMARY KEY, AUTO\_INCREMENT, UNIQUE (composite) | Primary identifier of the record. |
| job\_id | BIGINT | NOT NULL, UNIQUE (composite), FK → jobs(id) \[ON DELETE CASCADE\] | Parent posting for the dated work shift. |
| work\_date | DATE | NOT NULL | Calendar date of this work shift. |
| start\_time | TIME | NOT NULL | Exact shift start time on work\_date. |
| end\_time | TIME | NOT NULL | Exact shift end time; schema requires end\_time \> start\_time. |
| vacancies | INT | NOT NULL, CHECK (start\_time \< end\_time), CHECK (vacancies \> 0\) | Authoritative positive capacity for this exact shift; not stored on jobs. |

*Indexes: idx\_shift\_job\_date (job\_id, work\_date, start\_time).*
```

#### Nội dung thay thế (After):
```markdown
**3.17 job\_time\_slots**

| Column | Type | Constraints | Notes |
| :---- | :---- | :---- | :---- |
| id | BIGINT | PRIMARY KEY, AUTO\_INCREMENT, UNIQUE (composite) | Primary identifier of the record. |
| job\_id | BIGINT | NOT NULL, UNIQUE (composite), FK → jobs(id) \[ON DELETE CASCADE\] | Parent posting for the dated work shift. |
| work\_date | DATE | NOT NULL | Start calendar date of this work shift in Asia/Ho\_Chi\_Minh. |
| start\_time | TIME | NOT NULL | Exact shift start time on work\_date. |
| end\_time | TIME | NOT NULL | Exact shift end time on work\_date (when end\_time \> start\_time) or on work\_date + 1 day for overnight shifts (when end\_time \< start\_time); duration must be 1–12 hours. |
| vacancies | INT | NOT NULL, CHECK (start\_time \<\> end\_time), CHECK (vacancies \> 0\) | Authoritative positive capacity for this exact shift; not stored on jobs. |

*Indexes: idx\_shift\_job\_date (job\_id, work\_date, start\_time).*
```

---

### 2.2. Mục `III.3.3 Background Workers, Outbox and Notifications — Job Expiration` (Dòng `843`)

- **Vị trí trong [`Report4.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report4.md#L838-L845):** Làm rõ logic hết hạn tin tuyển dụng khi có ca qua đêm (`work_date + 1 day`).

#### Nội dung hiện tại (Before):
```markdown
| Job Expiration | Every 5 minutes; OPEN jobs after expired\_at. | Change only matching state, never prematurely expire jobs. | jobs. |
```

#### Nội dung thay thế (After):
```markdown
| Job Expiration | Every 5 minutes; OPEN jobs past expired\_at or whose job\_time\_slots have all ended (evaluating overnight shifts at end\_time on work\_date + 1 day). | Change only matching state, never prematurely expire jobs with active overnight shifts. | jobs, job\_time\_slots. |
```

---

### 2.3. Mục `IV.2.3 Overnight Shift Handling` (Dòng `1057–1060`)

- **Vị trí trong [`Report4.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report4.md#L1057-L1060):** Cập nhật thiết kế xử lý ca qua đêm với giới hạn `1–12 giờ` và khoảng nửa mở `[StartUtc, EndUtc)`.

#### Nội dung hiện tại (Before):
```markdown
### **2.3 Overnight Shift Handling**

The current schema has CHECK (start\_time \< end\_time) on job\_time\_slots and time\_slots, so a single 22:00–06:00 shift or busy interval cannot be persisted. Design for this schema release: the API rejects cross-midnight ranges with an explicit validation error. Supporting one overnight shift in a later release requires start\_at/end\_at datetime schema changes and corresponding schedule queries. Do not silently split one shift into two independent vacancies.
```

#### Nội dung thay thế (After):
```markdown
### **2.3 Overnight Shift Handling**

The job\_time\_slots table enforces CHECK (start\_time \<\> end\_time), allowing a single overnight work shift (e.g., 22:00–06:00) to be persisted on its start date (work\_date) without splitting one shift into two independent vacancies. Domain rule ShiftTimeRules.GetShiftEndDate(work\_date, start\_time, end\_time) resolves the shift end date as work\_date when end\_time \> start\_time and work\_date + 1 day when end\_time \< start\_time, enforcing a shift duration between 1 and 12 hours. All interval overlap checks (within a job posting, against CONFIRMED commitments, and during job completion) convert shifts into half-open intervals \[StartUtc, EndUtc) via VietnamTimeHelper so cross-midnight overlaps with next-day morning shifts are accurately detected. Meanwhile, the weekly recurring busy-grid dictionary (time\_slots) retains 60-minute same-day cells (CHECK (start\_time \< end\_time)).
```

---

### 2.4. Mục `IV.2.4 Schedule Conflict Scenarios` (Dòng `1061–1073`)

- **Vị trí trong [`Report4.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report4.md#L1061-L1073):** Cập nhật kịch bản kiểm thử ca qua đêm và ca vượt quá 12 giờ.

#### Nội dung hiện tại (Before — Dòng `1072`):
```markdown
| Cross-midnight shift | 22:00–06:00 | API rejects due to schema constraint |
```

#### Nội dung thay thế (After — Dòng `1072`):
```markdown
| Cross-midnight shift | Date D 22:00–06:00 (+1d) and Date D+1 05:00–09:00 | Valid overnight shift; overlap with next-day morning shift is detected via \[StartUtc, EndUtc) interval comparison |
| Zero-duration or \>12h shift | 22:00–22:00 or 22:00–14:00 (+1d, 16h) | API rejects (start\_time \<\> end\_time and duration must be within 1–12 hours) |
```

---

### 2.5. Mục `IV.3.2 Offer Expiration and Capacity Reservation` (Dòng `1099–1105`)

- **Vị trí trong [`Report4.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report4.md#L1099-L1105):** Làm rõ công thức tính `shift_start_utc` và `shift_end_utc` cho cả ca trong ngày và ca qua đêm.

#### Nội dung hiện tại (Before):
```markdown
An Offer deadline is the earlier of 12 hours after issuance and shift start, after converting the local Asia/Ho\_Chi\_Minh shift start to UTC. No Offer may be issued after shift start; every Confirm revalidates time without depending on expiry worker timing.

| offer\_expires\_at\_utc \= min(offered\_at\_utc \+ 12 hours, shift\_start\_utc)  active\_reserved \= count(CONFIRMED) \+ count(OFFERED with offer\_expires\_at \> now\_utc)  available\_capacity \= job\_time\_slots.vacancies \- active\_reserved |
| :---- |
```

#### Nội dung thay thế (After):
```markdown
An Offer deadline is the earlier of 12 hours after issuance and shift start, after converting the local Asia/Ho\_Chi\_Minh shift start (work\_date + start\_time) to UTC. Shift end is evaluated at work\_date + end\_time for same-day shifts and (work\_date + 1 day) + end\_time for overnight shifts (end\_time \< start\_time). No Offer may be issued after shift start; every Confirm and Completion action revalidates UTC bounds without depending on worker timing.

| shift\_start\_utc \= ToUtc(work\_date \+ start\_time, Asia/Ho\_Chi\_Minh)  shift\_end\_date \= (end\_time \> start\_time) ? work\_date : work\_date.AddDays(1)  shift\_end\_utc \= ToUtc(shift\_end\_date \+ end\_time, Asia/Ho\_Chi\_Minh)  offer\_expires\_at\_utc \= min(offered\_at\_utc \+ 12 hours, shift\_start\_utc)  active\_reserved \= count(CONFIRMED) \+ count(OFFERED with offer\_expires\_at \> now\_utc)  available\_capacity \= job\_time\_slots.vacancies \- active\_reserved |
| :---- |
```


## Yêu cầu kỹ năng của tin tuyển dụng

- SRS §3.2.18 và quy tắc gán kỹ năng duy nhất theo tin (§3.3): bỏ quan hệ kỹ năng của tin; giữ quy tắc kỹ năng hồ sơ sinh viên.
- SRS UC-53, UC-54 và mô tả màn hình đăng tin: dùng “Yêu cầu đối với sinh viên” (trường `requirements`) cho kỹ năng và các điều kiện công khai. Giữ UC-50 cho tiêu chí sàng lọc AI.
- SDD §3.18: bỏ bảng `job_required_skills`, khóa liên kết và cột `minimum_level`. Giữ `skills`, `jobseeker_skills` và `job_candidate_criteria`.
- Chi tiết công khai hiển thị `requirements` khi có nội dung. API trả `requiredSkills: []` trong đợt chuyển đổi để tương thích với client cũ.
