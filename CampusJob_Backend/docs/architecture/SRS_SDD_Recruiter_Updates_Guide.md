# Hướng Dẫn Cập Nhật Toàn Diện SRS (`Report3.md`) & SDD (`Report4.md`) — Phân Hệ Recruiter (WBS 08 & WBS 09) & Các Module Liên Quan

> **Tác giả phụ trách chính:** Hoàng (`Hoang1012`)
> - **WBS 08 (Recruiter):** Quản lý Tin tuyển dụng, Lịch ca làm việc & Bộ tiêu chí sàng lọc AI (`Job Posting, Work Shifts & Custom AI Screening Criteria`)
> - **WBS 09 (Recruiter):** Quản lý & Sàng lọc Ứng viên, Đề nghị nhận việc, Xác nhận hoàn thành ca, Báo vắng mặt & Đánh giá (`Recruiter Candidate Management, Job Offers, Shift Outcomes & Reviews`)
>
> **Cấu trúc tài liệu hướng dẫn này (Đã phân tách rõ ranh giới trách nhiệm):**
> - **PHẦN 1:** Các mục cập nhật trong **SRS (`Report3.md`) thuộc phạm vi trực tiếp của Recruiter (WBS 08 & WBS 09 — Hoàng)**.
> - **PHẦN 2:** Các mục cập nhật trong **SDD (`Report4.md`) thuộc phạm vi trực tiếp của Recruiter (WBS 08 & WBS 09 — Hoàng)**.
> - **PHẦN 3 (Tách riêng):** Các mục trong **SRS & SDD thuộc phạm vi các thành viên khác** (Hồ Minh Khánh, Bùi Duy Khánh, Trương Trần Cường, Nguyễn Minh Hiếu — *Job Seeker Profile/Application/Offer, Recruiter Verification & Manager Moderation, PayOS Packages*).
> - **PHẦN 4 (Tách riêng):** Danh mục **Hình ảnh, Sơ đồ & Wireframe** cần sửa (được chia làm 2 bảng riêng: **4.1. Hình của Recruiter** và **4.2. Hình của các phân hệ khác / dùng chung**).
>
> **Tài liệu gốc đối chiếu (Bản mới nhất ngày 19/11/2026):**
> - **SRS:** [`C:\Users\Hoa\Downloads\Report3.md`](file:///C:/Users/Hoa/Downloads/Report3.md) (hoặc [`C:\SEP490_G50_CJOB\Tài Liệu\Report3.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report3.md))
> - **SDD:** [`C:\SEP490_G50_CJOB\Tài Liệu\Report4.md`](file:///C:/SEP490_G50_CJOB/Tài%20Liệu/Report4.md) (`Report 4 – Software Design Specification.pdf`)

---

## 💡 Prompt Mẫu Dùng Cho ChatGPT Để Sửa SRS & SDD

Khi bạn muốn dùng ChatGPT để cập nhật file `Report3.md` (SRS) hoặc `Report4.md` (SDD), hãy đính kèm file này cùng phần nội dung tương ứng trong báo cáo và dán câu lệnh sau:

```text
Tôi đang cập nhật tài liệu SRS (Report3.md) và SDD (Report4.md) cho đồ án SEP490 - Hệ thống tìm việc làm theo ca CampusJob.
Dựa trên file hướng dẫn "SRS_SDD_Recruiter_Updates_Guide.md" đính kèm, hãy cập nhật chính xác các mục từ trạng thái "Before" sang "After" theo đúng văn phong tiếng Anh học thuật của tài liệu gốc.
Yêu cầu bắt buộc:
1. Giữ nguyên 100% cấu trúc bảng Markdown, ký tự escape (\_, \<, \>) và định dạng tiêu đề của tài liệu gốc.
2. Xóa bỏ toàn bộ các nhãn "[REVIEW REQUIRED]" còn sót lại tại các mục đã chốt quy tắc nghiệp vụ trong hướng dẫn (Ca qua đêm 1–10 giờ, Khóa tiêu chí AI khi đã có đơn, Chế độ lọc tiêu chí AI AND/OR, Bảo mật SĐT/Email ứng viên trước khi CONFIRMED, Báo vắng mặt No-Show, Đối soát thanh toán PayOS).
3. Chỉ sửa đúng các mục được liệt kê, không tự ý rút gọn hay làm mất nội dung của các mục xung quanh.
```

---

## 📋 Tóm Tắt Tất Cả Các Thay Đổi Đã Chuẩn Hóa Trong Code Của Recruiter (WBS 08 & WBS 09)

### WBS 08 — Kiểm tra loại công việc, lịch định kỳ và quy tắc khóa sửa tin

- Khoảng ngày của nhóm ca (`StartDate..EndDate`) phải có ít nhất một buổi thực tế trùng với thứ đã chọn trong `DaysOfWeek`. Khi tự đóng/hết hạn tin theo lịch, hệ thống dùng giờ Việt Nam (`Asia/Ho_Chi_Minh`) và xét cả giờ kết thúc ngày hôm sau đối với ca qua đêm.
- Danh sách tin của Recruiter áp dụng lọc kiểm duyệt trước khi phân trang. Tab **Đang tuyển** không còn gắn cứng `publicOnly=true` để hỗ trợ lọc kết hợp `Đang tuyển + Đang ẩn`, hiển thị đúng tổng số lượng `totalCount` khi phân trang, và ưu tiên badge `Đã đóng` trước `Đã hết hạn`. Khi không tải được dữ liệu, hiển thị lỗi và thao tác **Thử lại**.
- **SRS (`Report3.md`, UC-53, UC-54, UC-96):**
  - Khi tạo hoặc sửa tin định kỳ (`RecurringParttime`), mỗi nhóm ca phải có ít nhất một ngày làm từ Thứ Hai đến Chủ Nhật (`1..7`).
  - **Bản nháp (`Draft`):** Cho phép chuyển đổi linh hoạt `JobType` qua lại giữa 3 loại hình (`SpecificShift`, `RecurringParttime`, `ProjectDeadline`) trên cả Backend, Web và Flutter Mobile; hệ thống tự động dọn dữ liệu ca/deadline cũ trước khi lưu. Khi tin đã xuất bản (`Open`), khóa cứng `JobType`. Giới hạn tối đa **`10` bản nháp/Recruiter** (`4024` — `DraftJobLimitReached`, `JobPostingValidationRules.MaxDraftJobsPerRecruiter = 10`) và hỗ trợ xóa vĩnh viễn bản nháp qua `DELETE /api/jobs/{id}` (`DeleteDraftJobPostingHandler`, chặn xóa tin không phải Draft với mã `4025` — `OnlyDraftJobCanBeDeleted`).
  - **Chặn sửa tin bị từ chối kiểm duyệt & tin đã quá hạn (`4006` — `JobStatusNotEditable`):** `UpdateJobPostingHandler` (đồng bộ Web `JobDetail`/`Jobs` & Mobile `canEditJob`) chặn hoàn toàn việc chỉnh sửa tin đã có `ManagerModerationStatus == Rejected`, `AiModerationStatus == Rejected`, hoặc tin `Open` đã quá `ExpiredAtUtc <= nowUtc` (tránh hồi sinh tin hết hạn không tốn quota; vẫn cho sửa tin `Draft` có `ExpiredAtUtc` cũ). Đồng thời re-check `HasApplicationsForJobForUpdateAsync` bên trong transaction sau khi chờ AI moderation để chặn race condition vi phạm BR-23.
  - **Đồng bộ quy tắc Sửa tin & Sửa tiêu chí AI (`UpdateJobCriteriaHandler` & `GetJobCriteriaHandler`, cập nhật 25/11/2026):**
    + Quy tắc khóa do quá hạn (`ExpiredAtUtc <= nowUtc`) chỉ áp dụng cho tin `Open`, không khóa nhầm tin `Draft` lưu lâu ngày.
    + Khi tin `Open` đang ở trạng thái `ManagerModerationStatus == ChangesRequested`, cả `PUT /api/jobs/{id}` và `PUT /api/jobs/{id}/criteria` đều **bỏ qua bước gọi lại AI moderation** và chuyển thẳng sang `ManagerModerationStatus = Pending` để Quản trị viên duyệt lại.
  - **Siết guard Ẩn / Hiện tin (`UpdateJobVisibilityHandler`):** Chỉ cho phép Ẩn/Hiện khi `Status == Open`, chưa hết hạn (`ExpiredAtUtc > nowUtc`), và không ở trạng thái `Pending` / `ChangesRequested` / `Rejected` (cả AI & Manager); riêng thao tác mở ẩn tin `Rejected` tiếp tục trả `4011` (`CannotUnhideRejectedJob`), còn ẩn tin `Rejected` trả `4006` (`JobStatusNotEditable`). Trên Flutter Mobile, `toggleJobVisibility` tự động gọi lại `fetchDashboard()` để đồng bộ số tin đang mở trên trang Tổng quan.
  - **Giới hạn chuẩn hóa cho cả 3 loại công việc (`JobPostingValidationRules` & `ShiftTimeRules`):**
    + Tối đa **`10` ca** (`SpecificShift`) hoặc **`10` nhóm ca** (`RecurringParttime`).
    + Thời lượng mỗi ca **`1–10 giờ`** (`MinShiftDuration = 1h`, `MaxShiftDuration = 10h`), hỗ trợ ca qua đêm (`start_time > end_time`, kết thúc vào `work_date + 1 day`) cho cả ca cụ thể và ca định kỳ.
    + Chỉ tiêu tuyển dụng (`Vacancies`): **`1..20`** vị trí/ca, nhóm ca hoặc dự án.
    + Mức lương (`Salary`): **Bắt buộc nhập (`NOT NULL`)**, là số nguyên dương nằm trong khoảng quy định theo từng `SalaryType` (`HOURLY: 10.000–1.000.000`, `SHIFT: 50.000–5.000.000`, `DAILY: 100.000–10.000.000`, `MONTHLY: 1.000.000–50.000.000`, `PROJECT: 50.000–100.000.000`).
    + Hạn nhận hồ sơ (`ExpiredAtUtc`): Không được vượt quá **`60 ngày`** (`MaxJobLifetimeDays = 60`) kể từ lúc tạo/đăng tin (`CreatedAtUtc` khi sửa, `UtcNow` khi tạo mới), và không được muộn hơn ngày ca/ngày bắt đầu sớm nhất (hoặc `Deadline` bàn giao của dự án).
  - **Hai chế độ khóa khi tin `Open` đã có ứng viên (`Applications.Count > 0`):**
    + **Khóa toàn bộ (`4020` — `AppliedJobCannotBeModified`):** Khi `Status == Open`, `Applications.Count > 0` và `ManagerModerationStatus != ChangesRequested`, chặn toàn bộ chỉnh sửa (JD, lương, ca làm, chỉ tiêu, hạn nộp `ExpiredAtUtc`).
    + **Chế độ sửa giới hạn khi Quản trị viên yêu cầu chỉnh sửa (`4023` — `AppliedJobCoreTermsCannotBeModified`):** Khi `Status == Open`, `Applications.Count > 0` và `ManagerModerationStatus == ChangesRequested`, khóa cứng toàn bộ điều kiện cốt lõi (`CategoryId`, `Salary`, `SalaryType`, `IsRemote`, `Address`, `ExpiredAtUtc`, `Deadline`, `Vacancies`, toàn bộ ca làm việc và `JobCandidateCriteria`), chỉ cho phép sửa `Title`, `Description`, `Requirements`. Nếu nội dung văn bản thay đổi, hệ thống tự động tạo `Notification` + `NotificationOutbox` (`JOB_POSTING_UPDATED`) trong cùng transaction cho các ứng viên đang active (`Pending`, `Offered`, `Confirmed`).
- **SDD (`Report4.md`, Database & API tạo/sửa tin của Recruiter):**
  - Bảng `jobs`: Cột `cover_image_url` đã được khôi phục (`20261123083706_RestoreJobCoverImage`, quản lý qua `PUT/DELETE /api/jobs/{id}/cover-image` trong `JobCoverHandler`, tự động dọn ảnh khi xóa bản nháp), chuyển **`salary` thành `NOT NULL`** (`20261116185633_HardenJobAndRecurringShiftSchema`), và bổ sung 3 index `idx_jobs_created_at`, `idx_jobs_featured_score`, **`idx_jobs_status_expired (job_status, expired_at)`**.
  - Bảng `job_recurring_shifts`: Bổ sung 3 check constraint vật lý (`chk_recurring_shift_time: start_time <> end_time`, `chk_recurring_shift_dates: start_date <= end_date`, `chk_recurring_shift_vacancies: vacancies > 0`).
  - Toàn bộ API thao tác/truy vấn job và ứng viên của Recruiter (`CloseJobPosting`, `UpdateJobVisibility`, `GetRecruiterJobDetail`, `GetJobCriteria`, `GetJobCandidates`, `GetRecruiterCandidateDetail`, `GetRecruiterCandidateCvAccess`, `SendJobOffer`, `ConfirmJobCompletion`, `RejectCandidate`, `ReportCandidateNoShow`, `SubmitCandidateReview`) dùng helper `EnsurePositiveJobId` / `EnsurePositiveJobAndApplicationId` để trả `400 Bad Request` (`ValidationException`) nếu `JobId <= 0` hoặc `ApplicationId <= 0`; `GetRecruiterJobs` giới hạn `Keyword <= 200` ký tự.
- **Chuẩn hóa Kiểm duyệt, Thời hạn & Tổng quan Recruiter (22–23/11/2026):**
  - `GetRecruiterJobDetailHandler` + `RecruiterJobDetailDto`: bổ sung `ModerationReason` (truy vấn `GetLatestModerationReasonAsync` khi tin ở trạng thái `ChangesRequested`, `Rejected`, hoặc AI `Flagged`/`Rejected`) để Web & Mobile hiển thị lý do kiểm duyệt nhất quán trên trang chi tiết và form chỉnh sửa.
  - `JobRepository.GetRecruiterJobsPagedAsync`: lọc `JobStatus.Open` và `JobStatus.Expired` theo thời gian thực (`ExpiredAtUtc <= nowUtc` được xếp vào `Expired` và loại khỏi `Open`, không phụ thuộc độ trễ worker 5 phút).
  - `AnalyticsRepository.RecruiterDashboard` + `RecruiterDashboardDto`: tách rõ `PendingApplicationsCount` (tồn đọng chờ duyệt toàn thời gian) và `RangePendingApplicationsCount` (chờ duyệt trong kỳ lọc `1d`/`7d`/`30d` để biểu đồ Donut nhất quán 100% với tổng đơn trong kỳ); thống nhất `activeOpenJobsQuery` (`Open && !IsHidden && chưa hết hạn && ModerationApproved`) cho cả `OpenJobsCount` và `RecentJobs`. Trên giao diện Web & Flutter Mobile, khu vực **Hồ sơ ứng viên cần xử lý** ở Dashboard không hiển thị badge điểm AI rời rạc để tránh hiểu nhầm tiêu chí bắt buộc (`*`) và giữ bố cục gọn sạch (chi tiết đánh giá AI xem tại trang Ứng viên & Chi tiết ứng viên).
- **Định vị 2 chiều Địa chỉ ↔ Tọa độ, Reverse Geocoding & Đồng bộ `LocationSource` (26/11/2026):**
  - **Mở rộng schema bảng `jobs` & danh mục hành chính kép** (`20261124051957_AddJobLocationSourceAndAdminCatalog`): bổ sung 6 cột (`location_source`, `location_confirmed_at_utc`, `province_code`, `ward_code`, `legacy_district_code`, `area_resolved_by`) + 4 index trên `jobs` và 5 bảng danh mục (`admin_provinces`, `admin_wards`, `legacy_districts`, `ward_legacy_districts`, `campuses`).
  - **API Reverse Geocoding mới (`POST /api/locations/reverse-geocode`):** Bổ sung `ILocationService.ReverseGeocodeAsync` (default interface method tương thích ngược), `TrackAsiaLocationService.ReverseGeocodeAsync` (gọi TrackAsia v2 `/api/v2/geocode/json?latlng=...&new_admin=...&include_old_admin=true&size=1`, gán nhất quán `IsFallback: true/false`), `ReverseGeocodeHandler` và endpoint `[AllowAnonymous]` tại `LocationsController`.
  - **Đồng bộ 2 chiều Recruiter trên BE, Web (`JobForm.tsx`) & Flutter Mobile (`recruiter_create_job_screen.dart`, `recruiter_provider.dart`, `recruiter_model.dart`):**
    + Sửa địa chỉ thực sự (`nextVal.trim() !== address.trim()`) sẽ xóa tọa độ cũ + đặt `locationOrigin = GeocodedAddress` để tự động geocode tọa độ mới (kể cả khi bấm *"Lấy địa chỉ trong hồ sơ"*); gõ/xóa khoảng trắng thừa không làm mất ghim đang có.
    + Sửa tin cũ không đổi địa chỉ gửi `locationOrigin = Unchanged` (rule `BR-JMAP-01`), bảo toàn nguyên `LocationSource` & `LocationConfirmedAtUtc`; ngược lại nếu đổi địa chỉ mà tọa độ vẫn giống cũ không có cờ `RecruiterConfirmedPin` (rule `P1-1`), BE từ chối tọa độ cũ và tự geocode lại + resolve mã tỉnh/phường mới.
    + Chỉ hiển thị badge xanh **`✓ Đã xác thực bản đồ`** khi `locationSource == RECRUITER_CONFIRMED_PIN` (hoặc vừa ghim trên bản đồ); chặn nạp tọa độ giả định `isFallback == true` vào form/bản đồ trên cả Web lẫn Mobile.
    + Tin làm việc từ xa (`IsRemote = true`) gán `LocationSource = FallbackCoordinate`, để trống mã tỉnh/phường, không ghim pin sai vị trí trên bản đồ quét việc mà hiển thị riêng trong mục `+N Online`.
  - **Mobile Job Seeker (`edit_account_screen.dart` + `UpdateAddressHandler`):** Tự điền ngược địa chỉ qua `POST /api/locations/reverse-geocode` khi ghim bản đồ hoặc lấy GPS máy (có disable nút Xác nhận khi đang tải chống race condition), tự lưu & đồng bộ `JobProvider`, đồng thời dùng cờ `_preserveCoordsWhileTyping` để không xóa ghim bản đồ nếu ô địa chỉ ban đầu đang trống và `reverseGeocode` lỗi mạng; `UpdateAddressHandler` hỗ trợ fallback reverse-geocode khi nhận tọa độ hợp lệ kèm `Address` rỗng.

### WBS 09 — Quản lý Ứng viên, Gửi Offer, Từ chối, Hoàn thành ca, Báo vắng mặt & Sàng lọc AI

- **Gửi Offer (`SendJobOfferHandler`) & Từ chối ứng viên (`RejectCandidateHandler`) cho cả 3 loại công việc:**
  - **Hạn phản hồi Offer (`OfferDeadlinePolicy.GetMaximumDeadlineUtc`):**
    + `SpecificShift`: $\min(\text{offered\_at\_utc} + 12\text{h}, \text{shift\_start\_utc})$.
    + `RecurringParttime`: $\min(\text{offered\_at\_utc} + 12\text{h}, \text{first\_occurrence\_start\_utc})$.
    + `ProjectDeadline`: $\min(\text{offered\_at\_utc} + 12\text{h}, \text{expired\_at\_utc}, \text{deadline\_utc})$ (bỏ qua kiểm tra trùng lịch ca).
  - **Chỉ tiêu giữ chỗ (`active_reserved`):** Đếm `CONFIRMED + COMPLETED + OFFERED (còn hạn)` trên đúng đối tượng giữ chỗ (`job_time_slots.vacancies`, `job_recurring_shifts.vacancies`, hoặc `jobs.vacancies`).
- **Bảo vệ Offer khi Đóng / Ẩn / Sửa hạn tin:**
  - **Đóng tin (`Closed`):** `CloseJobPostingHandler` chỉ cho phép đóng tin `OPEN` chưa quá hạn (`ExpiredAtUtc > nowUtc`), chặn đóng khi tin đang bị giữ kiểm duyệt hoặc bị từ chối ở cả AI & Manager (`ManagerModerationStatus` là `Pending`/`ChangesRequested`/`Rejected` hoặc `AiModerationStatus` là `Pending`/`Rejected` — `CannotCloseModeratedJob`), khóa dòng `jobs` (`FOR UPDATE`) và **chặn đóng (`4018` — `CannotCloseJobWithActiveOffers`) khi tin còn đơn `Offered` chưa hết hạn**.
  - **Ẩn tin (`IsHidden = true`):** Ẩn khỏi danh sách công khai và ngừng nhận đơn ứng tuyển mới; **vẫn cho phép Recruiter gửi Offer cho các ứng viên đã nộp (`PENDING`) thông qua `JobPublicationRules.CanSendOffer`** (miễn tin còn `Open`, chưa hết hạn và đã qua kiểm duyệt), và các Offer đã gửi vẫn được phép `Confirm`.
  - **Sửa hạn tin khi có Offer (`ExpiredAtUtc` / `Deadline`):** Chặn rút ngắn xuống trước `nowUtc` hoặc sớm hơn `OfferExpiresAtUtc` của đơn `Offered` còn hiệu lực (`4019` — `JobDeadlineCannotPrecedeActiveOffers`).
- **Xác nhận hoàn thành (`ConfirmJobCompletionHandler`), Tự động hoàn thành 72h (`AutoCompleteOverdueApplicationsHandler`) & Báo vắng mặt (`ReportCandidateNoShowHandler`):**
  - **Xác nhận hoàn thành thủ công (`UC-47`):**
    + `SpecificShift`: Mở sau khi ca làm kết thúc (`work_date + end_time`, hoặc `work_date + 1 day + end_time` với ca qua đêm).
    + `RecurringParttime`: Mở sau khi **buổi làm đầu tiên thực tế kết thúc** (`GetRecurringFirstShiftEndUtc` — hỗ trợ nghiệm thu/hoàn thành sớm nếu hai bên kết thúc trước hạn; vẫn giữ ghế đã tuyển và giải phóng lịch `Confirmed` tương lai của ứng viên).
    + `ProjectDeadline`: Mở ngay sau khi đơn ở trạng thái `CONFIRMED` để Recruiter nghiệm thu sản phẩm bàn giao bất kỳ lúc nào.
  - **Tự động hoàn thành sau 72 giờ (`JobExpirationWorker` / `ApplicationAutoCompletionPolicy`):**
    + Chạy định kỳ mỗi 5 phút trong `JobExpirationWorker`, tự động chuyển đơn `CONFIRMED` sang `COMPLETED` (`AUTO_COMPLETED_AFTER_72H`) sau 72 giờ kể từ mốc kết thúc ca đối với `SpecificShift`, mốc kết thúc **buổi làm cuối cùng** đối với `RecurringParttime`, và mốc **`job.Deadline`** đối với `ProjectDeadline`.
  - **Giới hạn báo vắng / không bàn giao theo loại công việc (`UC-48`):**
    + `SpecificShift` & `RecurringParttime`: Mở từ giờ bắt đầu ca hoặc giờ bắt đầu buổi làm đầu tiên đến `+72 giờ` sau mốc kết thúc; bắt buộc nhập lý do (`5..500` ký tự).
    + `ProjectDeadline` *(Cập nhật 23/11/2026)*: Mở báo **`NO_SHOW`** trong cửa sổ từ sau **`job.Deadline`** đến **`job.Deadline + 72 giờ`** (khớp tuyệt đối với `ConfirmJobCompletion` và `AutoComplete 72h`, giải phóng suất `Vacancies` và chặn auto-complete oan khi ứng viên bùng dự án). Giao diện Web/Mobile hiển thị theo ngữ cảnh là **"Báo không bàn giao"** / badge **"Không bàn giao"** (và `"Vắng mặt / Không bàn giao"` ở bộ lọc chung).
- **Bộ lọc Quản lý Ứng viên, Bảo mật Liên hệ & AI Screening (`UC-43`, `UC-51`, `JOB-01`):**
  - **Chế độ mặc định `"Tất cả tin tuyển dụng"`:** Loại bỏ tin `Draft`, ưu tiên tin có nhiều hồ sơ lên đầu.
  - **Gom nhóm ứng viên nộp nhiều ca trong cùng 1 tin (`Candidates.tsx`):** Gom thẻ theo `(jobId, jobSeekerId)`, hiển thị danh sách từng ca (`Ngày · Giờ · Trạng thái`) bấm trực tiếp tới `applicationId` của ca đó (3 ca ưu tiên + nút mở rộng `+ X ca khác ▾`), ẩn khối tiêu chí AI trên thẻ gộp và duyệt riêng từng ca (không dùng `batch_offer` / `batch_complete`).
  - **Bảo mật SĐT & Email trước khi chốt ca (`CandidateContactPolicy`):** Che hoàn toàn (`Email = null`, `PhoneNumber = null`) trên cả danh sách và trang chi tiết khi đơn ở `PENDING`/`OFFERED`/trạng thái chưa chốt (Web hiển thị `🔒 Chưa mở quyền liên hệ`, Mobile hiển thị banner khóa theo trạng thái đơn); **chặn dò tìm ứng viên theo `User.Email` khi đơn chưa mở liên hệ** (`ApplicationRepository`), và với ứng viên nộp nhiều ca trên Web lấy liên hệ từ ca đã chốt nếu nhóm đã mở khóa. Tự động mở khóa 100% khi đạt `CONFIRMED`, `COMPLETED` hoặc `NO_SHOW`.
  - **Đồng bộ Flutter Mobile Recruiter & Việt hóa thông báo lỗi:** Đã đồng bộ hoàn chỉnh luồng Recruiter trên Mobile (`RecruiterJobDetailScreen`, `RecruiterJobsScreen` hỗ trợ lọc `Đang ẩn` & lọc kết hợp, mở khóa `JobType` khi sửa `Draft`, `api_error_messages.dart` + `flutter_localizations` tiếng Việt cho DatePicker/TimePicker, global error handler tại `main.dart`); kiểm thử đạt **88/88 Flutter tests**, **2014/2014 Backend Application tests**, và **47/47 System Test TCs Passed**.
  - **AI Candidate Screening (`CandidateEvaluationInputBuilder`):** Đánh giá từ thông tin cá nhân/nhân khẩu học, kỹ năng, kinh nghiệm làm việc + minh chứng, ca/nhóm ca ứng viên đã chọn, kỳ vọng & chỉ số uy tín (`CompletedCount`, `NoShowCount`, `AverageRating`), thư giới thiệu, CV PDF và tối đa 3 ảnh portfolio. **Không đọc lịch rảnh tuần `JobSeekerSchedules` / `JobSeekerSpecificBusyDates`** khi chấm AI để tránh đánh rớt oan ứng viên. Hỗ trợ Recruiter bấm chấm lại AI (`POST /api/jobs/{jobId}/applications/{applicationId}/re-evaluate-ai`).
  - **Sàng lọc AI, Đánh giá lịch sử & Đồng bộ Web–Mobile (22–23/11/2026):**
    + `GetJobCandidatesHandler`: tách `requiredCriterionIds` khỏi `optionalSelectedIds` khi bật đồng thời `OnlyRequiredCriteriaMatched = true` và `MatchMode = "OR"`, khắc phục triệt để luật hấp thụ Boolean `A AND (A OR B) == A`.
    + `GetRecruiterCandidateDetailHandler`: bổ sung `CandidateApplicationReviewDto.IsHidden` (cảnh báo khi đánh giá bị quản trị viên ẩn), đồng bộ `FirstShiftEndsAtUtc` cho cả `SpecificShift` lẫn `RecurringParttime`, chuẩn hóa `WorkDate` của `ProjectDeadline` theo giờ Việt Nam (`Asia/Ho_Chi_Minh`) ở cả danh sách & chi tiết ứng viên, và khử trùng `ApplicationCriteriaResults` theo `CriterionId` (ưu tiên `EvaluatedAtUtc` mới nhất ở cả danh sách & chi tiết).
    + `GetCandidateHistoricalReviewsHandler` (`GET /candidate-reviews`): nâng cấp phân trang tương thích ngược (`pageNumber = 1`, `pageSize = 20`, tối đa `50`, trả kèm `hasMore`).
    + **Web–Mobile UI/UX Parity:** Đồng bộ 100% bảng màu & nhãn trạng thái (`REJECTED -> Đã từ chối`, `DECLINED -> Từ chối lời mời`, `CONFIRMED -> Đã chốt ca / Đã nhận việc`), phân trang tải thêm trên danh sách Tin & Ứng viên, 4 tab chi tiết ứng viên trên Mobile (`Tổng quan`, `Đánh giá AI`, `Kinh nghiệm & CV`, `Lịch sử`), xem ảnh minh chứng kinh nghiệm làm việc, auto-polling AI 5 giây, và tự động làm mới dữ liệu khi chuyển tab.

---

## PHẦN 1: Các Mục Cần Cập Nhật Trong SRS (`Report3.md`) — Thuộc Phạm Vi Trực Tiếp Của Recruiter (WBS 08 & WBS 09)

Dưới đây là **9 vị trí** trong file [`Report3.md`](file:///C:/Users/Hoa/Downloads/Report3.md) thuộc phạm vi trực tiếp của **Hoàng (`WBS 08 & WBS 09`)**:

---

### 1.1. Mục `I.3.2.19 jobs`, `I.3.2.20 job_time_slots` & `I.3.2.21 job_recurring_shifts` (Dòng `685–711`)

- **Vị trí trong [`Report3.md`](file:///C:/Users/Hoa/Downloads/Report3.md#L685-L711):** Xóa `cover_image_url` đã bỏ, sửa lỗi copy-paste nhầm constraint của `job_time_slots` vào `jobs`, đổi `CHECK (start_time < end_time)` thành `CHECK (start_time <> end_time)` (thời lượng `1–10 giờ`), và bổ sung 3 check constraint cho `job_recurring_shifts`.

#### Nội dung hiện tại (Before):
```markdown
**3.2.19 jobs**

| Field | Value |
| :---- | :---- |
| Purpose | Core entity representing job postings created by recruiters across 3 distinct job types (SPECIFIC\_SHIFT, RECURRING\_PARTTIME, PROJECT\_DEADLINE) and flexible work modes (Onsite / Remote). Includes moderation, status, salary, cover image, and location information. |
| Key business attributes | id (PK), recruiter\_id (FK), category\_id (FK), title, description, requirements, cover\_image\_url, urgent, address, location (Point, SRID 4326), job\_type, vacancies, deadline, is\_remote, salary, salary\_type, job\_status, is\_hidden, ai\_moderation\_status, ai\_confidence\_score, manager\_moderation\_status, version, view\_count, featured\_score, featured\_score\_updated\_at, created\_at, expired\_at, ai\_moderation\_result\_json |
| Business identity / uniqueness | PRIMARY KEY (id); UNIQUE KEY uq\_shift\_id\_job (id, job\_id); FK: job\_id → jobs.id ON DELETE CASCADE; CHECK (start\_time \<\> end\_time); CHECK (vacancies \> 0\) |
| Status / lifecycle | job\_status: DRAFT \| OPEN \| CLOSED \| EXPIRED; job\_type: SPECIFIC\_SHIFT \| RECURRING\_PARTTIME \| PROJECT\_DEADLINE; salary\_type: HOURLY \| SHIFT \| DAILY \| MONTHLY \| PROJECT; is\_remote: TRUE (1) \| FALSE (0); ai\_moderation\_status: PENDING \| APPROVED \| FLAGGED \| REJECTED; manager\_moderation\_status: NOT\_REQUIRED \| PENDING \| APPROVED \| REJECTED \| CHANGES\_REQUESTED |

**3.2.20 job\_time\_slots**

| Field | Value |
| :---- | :---- |
| Purpose | Specifies the exact work dates, time intervals (including overnight shifts), and independent vacancy capacity for SPECIFIC\_SHIFT jobs. |
| Key business attributes | id (PK), job\_id (FK), work\_date, start\_time, end\_time, vacancies |
| Business identity / uniqueness | PRIMARY KEY (id); UNIQUE KEY uq\_shift\_id\_job (id, job\_id); FK: job\_id → jobs.id ON DELETE CASCADE; CHECK (start\_time \< end\_time); CHECK (vacancies \> 0\) |
| Status / lifecycle | No ENUM status/lifecycle field declared in the supplied DDL. |

**3.2.21 job\_recurring\_shifts**

| Field | Value |
| :---- | :---- |
| Purpose | Defines recurring weekly shifts (e.g., Mon-Wed-Fri 08:00–12:00) with independent capacity for RECURRING\_PARTTIME jobs over an active date range (start\_date to end\_date). Supports overnight / night shifts. |
| Key business attributes | id (PK), job\_id (FK), shift\_name, days\_of\_week, start\_time, end\_time, start\_date, end\_date, vacancies, created\_at\_utc |
| Business identity / uniqueness | PRIMARY KEY (id); FK: job\_id → jobs.id ON DELETE CASCADE; INDEX idx\_recurring\_shifts\_job\_id (job\_id) |
| Status / lifecycle | days\_of\_week stores a JSON string array of ISO weekday integers (e.g. "\[1, 3, 5\]" where 1=Monday .. 7=Sunday); vacancies \> 0\. |
```

#### Nội dung thay thế (After):
```markdown
**3.2.19 jobs**

| Field | Value |
| :---- | :---- |
| Purpose | Core entity representing job postings created by recruiters across 3 distinct job types (SPECIFIC\_SHIFT, RECURRING\_PARTTIME, PROJECT\_DEADLINE) and flexible work modes (Onsite / Remote). Includes moderation, status, mandatory salary, cover image, verified location source, and dual administrative area metadata. |
| Key business attributes | id (PK), recruiter\_id (FK), category\_id (FK), title, description, requirements, cover\_image\_url, urgent, address, location (Point, SRID 4326), province\_code, ward\_code, legacy\_district\_code, area\_resolved\_by, location\_source, location\_confirmed\_at\_utc, job\_type, vacancies, deadline, is\_remote, salary (NOT NULL), salary\_type, job\_status, is\_hidden, ai\_moderation\_status, ai\_confidence\_score, manager\_moderation\_status, version, view\_count, featured\_score, featured\_score\_updated\_at, created\_at, expired\_at, ai\_moderation\_result\_json |
| Business identity / uniqueness | PRIMARY KEY (id); FK: recruiter\_id → recruiter.id ON DELETE RESTRICT; FK: category\_id → categories.id ON DELETE RESTRICT; SPATIAL INDEX idx\_jobs\_location (location); INDEX idx\_jobs\_status\_expired (job\_status, expired\_at); INDEX idx\_jobs\_created\_at (created\_at); INDEX idx\_jobs\_featured\_score (featured\_score); INDEX idx\_jobs\_location\_source (location\_source); INDEX idx\_jobs\_province\_code (province\_code); INDEX idx\_jobs\_ward\_code (ward\_code); INDEX idx\_jobs\_legacy\_district\_code (legacy\_district\_code) |
| Status / lifecycle | job\_status: DRAFT \| OPEN \| CLOSED \| EXPIRED; job\_type: SPECIFIC\_SHIFT \| RECURRING\_PARTTIME \| PROJECT\_DEADLINE; salary\_type: HOURLY \| SHIFT \| DAILY \| MONTHLY \| PROJECT; is\_remote: TRUE (1) \| FALSE (0); location\_source: LEGACY\_UNVERIFIED \| RECRUITER\_CONFIRMED\_PIN \| GEOCODED\_ADDRESS \| FALLBACK\_COORDINATE; area\_resolved\_by: UNRESOLVED \| POLYGON \| REVERSE\_GEOCODE \| TEXT\_MATCH \| MANUAL; ai\_moderation\_status: PENDING \| APPROVED \| FLAGGED \| REJECTED; manager\_moderation\_status: NOT\_REQUIRED \| PENDING \| APPROVED \| REJECTED \| CHANGES\_REQUESTED |

**3.2.20 job\_time\_slots**

| Field | Value |
| :---- | :---- |
| Purpose | Specifies the exact work dates, start/end times (supporting both same-day shifts where start\_time \< end\_time and overnight shifts crossing midnight into work\_date + 1 day where start\_time \> end\_time, with duration between 1 and 10 hours), and independent vacancy capacity (1..20) for SPECIFIC\_SHIFT jobs. |
| Key business attributes | id (PK), job\_id (FK), work\_date, start\_time, end\_time, vacancies |
| Business identity / uniqueness | PRIMARY KEY (id); UNIQUE KEY uq\_shift\_id\_job (id, job\_id); FK: job\_id → jobs.id ON DELETE CASCADE; CHECK (start\_time \<\> end\_time); CHECK (vacancies \> 0); INDEX idx\_shift\_job\_date (job\_id, work\_date, start\_time) |
| Status / lifecycle | No ENUM status/lifecycle field declared in the supplied DDL. |

**3.2.21 job\_recurring\_shifts**

| Field | Value |
| :---- | :---- |
| Purpose | Defines recurring weekly shift groups (e.g., Mon-Wed-Fri 08:00–12:00) with independent capacity (1..20) for RECURRING\_PARTTIME jobs over an active date range (start\_date to end\_date). Supports same-day and overnight shifts with duration between 1 and 10 hours. |
| Key business attributes | id (PK), job\_id (FK), shift\_name, days\_of\_week, start\_time, end\_time, start\_date, end\_date, vacancies, created\_at\_utc |
| Business identity / uniqueness | PRIMARY KEY (id); FK: job\_id → jobs.id ON DELETE CASCADE; CHECK (start\_time \<\> end\_time); CHECK (start\_date \<= end\_date); CHECK (vacancies \> 0); INDEX idx\_recurring\_shifts\_job\_id (job\_id) |
| Status / lifecycle | days\_of\_week stores a non-empty JSON array of ISO weekday integers (e.g. "\[1, 3, 5\]" where 1=Monday .. 7=Sunday) occurring at least once between start\_date and end\_date; vacancies 1..20. |
```

---

### 1.2. Mục `II.3.1 Create Job Posting (UC-53)`, `II.3.2 Edit Job Posting (UC-54)` & `II.3.4 Close Job Posting (UC-96)` (Dòng `1445–1484`)

- **Vị trí trong [`Report3.md`](file:///C:/Users/Hoa/Downloads/Report3.md#L1445-L1484):** Chuẩn hóa giới hạn `10` ca/nhóm ca, thời lượng `1–10 giờ`, chỉ tiêu `1..20`, hạn nhận hồ sơ tối đa `60 ngày`, cho phép đổi `JobType` ở bản nháp (`Draft`), phân biệt rõ 2 chế độ khóa tin `Open` đã có ứng viên (`4020` vs `4023`), và chặn đóng tin (`UC-96`) khi còn Offer đang hiệu lực (`4018`) hoặc khi đang chờ kiểm duyệt.

#### Nội dung hiện tại (Before):
```markdown
### **3.1 Create Job Posting (UC-53)** {#3.1-create-job-posting-(uc-53)}

| Primary Actors | Recruiter | Secondary Actors | Google Gemini API (background), TrackAsia v2 when geocoding |
| :---- | :---- | :---- | :---- |
| **Description** | Recruiter creates an owned job posting as SpecificShift, RecurringParttime or ProjectDeadline, with the corresponding schedule or delivery deadline, capacity and optional AI screening criteria. |  |  |
| **Preconditions** | Recruiter has posting rights and sufficient quota when publishing. |  |  |
| **Normal Flow** | 1\. Open the three-step Create Job Posting workspace and enter title, category, description, requirements, salary/pay unit and onsite/remote setting. 2\. For onsite work, select an address and map coordinates or reuse the recruiter profile address. 3\. Configure dated shifts and vacancies for SpecificShift; recurring weekday/time groups, effective date range and capacity for RecurringParttime; or delivery deadline and capacity for ProjectDeadline. 4\. Optionally add up to five required or preferred screening criteria. Set the application deadline and NORMAL/URGENT posting type. 5\. Save a draft or submit for publication. The system validates the selected job type, schedule, quota and moderation policy before discovery eligibility. |  |  |
| **Alternative Flows** | A1. Invalid required fields, schedule/deadline, non-positive capacity or insufficient matching quota: block publication and retain recoverable input; display step-level validation. A2. A draft does not represent a published vacancy. Pending/flagged moderation does not make the job discoverable before required approval. A3. Overnight shifts retain exact start/end times and an explicit next-day end; validate the complete interval rather than rejecting it solely because the end clock time precedes the start clock time. |  |  |
| **Postconditions** | The owned draft or submitted job contains the validated type-specific schedule/deadline, capacity and criteria. Publication remains subject to quota and moderation rules. |  |  |

### **3.2 Edit Job Posting (UC-54)** {#3.2-edit-job-posting-(uc-54)}

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | The Recruiter modifies information in an existing job posting. This use case extends Manage Job Postings. |  |  |
| **Preconditions** | A valid active account is authenticated with actor role Recruiter; the operation is authorized for the current resource. Job and criteria records (if any) must belong to the Recruiter. |  |  |
| **Normal Flow** | 1\. Open an owned posting in Edit mode and load its type-specific fields and criteria. 2\. When applications already exist, display restricted editing: permit title, job description and candidate requirements; lock category, pay, workplace, job type, schedule/capacity, application deadline and screening criteria. 3\. Save permitted changes without consuming another publication credit. 4\. Validate ownership, current state and protected fields on the server. 5\. Persist permitted changes, apply the relevant moderation re-review and notify existing applicants about the content update. |  |  |
| **Alternative Flows** | A1. An attempt to change protected fields after applications exist is rejected; disabled UI controls do not replace server validation. A2. Invalid input, protected status or concurrent update: retain persisted values and explain the failure. A3. A changes-requested posting remains non-public until the required moderation decision permits publication. |  |  |
| **Postconditions** | The Recruiter’s editable job fields are updated without silently bypassing moderation rules. |  |  |
```

#### Nội dung thay thế (After — `UC-53` & `UC-54`):
```markdown
### **3.1 Create Job Posting (UC-53)** {#3.1-create-job-posting-(uc-53)}

| Primary Actors | Recruiter | Secondary Actors | Google Gemini API (background), TrackAsia v2 when geocoding |
| :---- | :---- | :---- | :---- |
| **Description** | Recruiter creates an owned job posting as SpecificShift, RecurringParttime or ProjectDeadline, with the corresponding schedule or delivery deadline, capacity and optional AI screening criteria. |  |  |
| **Preconditions** | Recruiter has posting rights and sufficient quota when publishing. |  |  |
| **Normal Flow** | 1\. Open the three-step Create Job Posting workspace and enter title, category, description, requirements, mandatory integer salary/pay unit and onsite/remote setting. 2\. For onsite work, select an address and map coordinates (or manual Latitude/Longitude in advanced options) or reuse the recruiter profile address. 3\. Configure up to 10 dated shifts (duration 1–10 hours, vacancies 1..20 per shift, non-overlapping) for SpecificShift; up to 10 recurring weekday/time groups (non-empty DaysOfWeek 1..7 occurring at least once within StartDate..EndDate, duration 1–10 hours, vacancies 1..20) for RecurringParttime; or delivery deadline and project capacity (1..20) for ProjectDeadline. 4\. Optionally add up to five required or preferred screening criteria. Set the application deadline (within 60 days from creation and not after the earliest shift/start date or project delivery deadline) and NORMAL/URGENT posting type. 5\. Save a draft or submit for publication. The system validates the selected job type, schedule, quota and moderation policy before discovery eligibility. |  |  |
| **Alternative Flows** | A1. Invalid required fields, shift duration outside 1–10 hours, vacancies outside 1..20, application deadline exceeding 60 days or after earliest shift/start date, or insufficient matching quota: block publication and retain recoverable input; display step-level validation. A2. A draft does not represent a published vacancy. Pending/flagged moderation does not make the job discoverable before required approval. A3. Overnight shifts (start\_time \> end\_time) retain exact start/end times anchored on work\_date and ending at end\_time on work\_date + 1 day in Asia/Ho\_Chi\_Minh; overlap checks evaluate half-open \[StartUtc, EndUtc) intervals across midnight. |  |  |
| **Postconditions** | The owned draft or submitted job contains the validated type-specific schedule/deadline, capacity and criteria. Publication remains subject to quota and moderation rules. |  |  |

### **3.2 Edit Job Posting (UC-54)** {#3.2-edit-job-posting-(uc-54)}

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | The Recruiter modifies information in an existing DRAFT or OPEN job posting according to application and moderation lock rules. This use case extends Manage Job Postings. |  |  |
| **Preconditions** | A valid active account is authenticated with actor role Recruiter; the job belongs to the Recruiter and is in DRAFT or OPEN status. |  |  |
| **Normal Flow** | 1\. Open an owned posting in Edit mode and load its type-specific fields and criteria. 2\. If the posting is a DRAFT, allow full editing including switching JobType (automatically clearing prior shift/deadline data). If the posting is OPEN with no applications, allow editing fields while keeping JobType fixed and enforcing the 60-day maximum lifetime from CreatedAtUtc. 3\. If the posting is OPEN with existing applications and manager\_moderation\_status is CHANGES\_REQUESTED, enable restricted text-only editing: permit title, description and requirements while locking category, pay, workplace, job type, schedule/capacity, application deadline and AI screening criteria. 4\. Save permitted changes without consuming another publication credit. 5\. Persist permitted changes, trigger AI/Manager moderation re-review as required, and automatically queue JOB\_POSTING\_UPDATED notifications for active applicants (PENDING, OFFERED, CONFIRMED) when text fields change. |  |  |
| **Alternative Flows** | A1. Posting is OPEN with existing applications and manager\_moderation\_status is not CHANGES\_REQUESTED: block all modifications (4020 AppliedJobCannotBeModified). A2. Attempt to alter locked core terms/schedules/criteria on an applied CHANGES\_REQUESTED job (4023 AppliedJobCoreTermsCannotBeModified), shorten deadlines before active offer expirations (4019 JobDeadlineCannotPrecedeActiveOffers), or edit a CLOSED/EXPIRED job: reject and preserve persisted values. A3. A changes-requested posting remains non-public until the required moderation decision permits publication. |  |  |
| **Postconditions** | The Recruiter’s editable job fields are updated without silently bypassing moderation or active-application protection rules. |  |  |
```

#### Nội dung hiện tại & thay thế cho `UC-96 Close Job Posting` (Dòng `1480–1483`):
- **Before:**
```markdown
| **Preconditions** | The Recruiter is authenticated, owns the selected posting and the server allows closing its current state. |  |  |
| **Normal Flow** | 1\. Open an owned posting from Job Postings or its detail view and choose Close Job Posting. 2\. Display a confirmation identifying the posting and explaining that new applications stop, existing candidates/schedules remain, and the closing action cannot be undone through this workflow. 3\. Recruiter selects Confirm Close. 4\. Revalidate ownership and current state on the server and persist CLOSED. 5\. Refresh the list/detail state; stop new applications while retaining authorized access to earlier applications and work records. |  |  |
| **Alternative Flows** | A1. Cancel: retain the current job state. A2. Posting is already closed, ineligible or changed concurrently: return authoritative state and explain the result without duplicate effects. A3. Unauthorized access or failed persistence: reject the action; do not claim success. A4. Hide Job Posting (UC-57) is a separate reversible visibility action; it does not replace closing. |  |  |
```
- **After:**
```markdown
| **Preconditions** | The Recruiter is authenticated, owns the selected posting, the posting is currently OPEN, is not held in moderation (PENDING, CHANGES\_REQUESTED, or REJECTED), and has no active unexpired OFFERED applications. |  |  |
| **Normal Flow** | 1\. Open an owned OPEN posting from Job Postings or its detail view and choose Close Job Posting. 2\. Display a confirmation identifying the posting and explaining that new applications stop, existing candidates/schedules remain, and the closing action cannot be undone through this workflow. 3\. Recruiter selects Confirm Close. 4\. In a database transaction locking the job row (FOR UPDATE), revalidate ownership, OPEN status, moderation eligibility, and absence of unexpired OFFERED applications, then persist CLOSED. 5\. Refresh the list/detail state; stop new applications while retaining authorized access to earlier applications and work records. |  |  |
| **Alternative Flows** | A1. Cancel: retain the current job state. A2. Unexpired OFFERED applications exist (4018 CannotCloseJobWithActiveOffers) or job is under moderation hold (CannotCloseModeratedJob): reject closing and explain the blocking condition. A3. Posting is already closed, not OPEN, or unauthorized: reject the action without duplicate effects. A4. Hide Job Posting (UC-57) is a separate reversible visibility action; it does not replace closing. |  |  |
```

---

### 1.3. Mục `II.4.2 Manage Candidates (UC-43)` & `II.4.3 Filter Candidates by Criteria Using AI (UC-51)` (Dòng `1497–1516`)

- **Vị trí trong [`Report3.md`](file:///C:/Users/Hoa/Downloads/Report3.md#L1497-L1516):** Cập nhật chế độ xem mặc định tất cả tin đã xuất bản, gom nhóm ứng viên nộp nhiều ca trong cùng 1 tin, và ẩn SĐT/Email trước khi chốt ca (`CONFIRMED`).

#### Nội dung hiện tại (Before):
```markdown
### **4.2 Manage Candidates (UC-43)** {#4.2-manage-candidates-(uc-43)}

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | Recruiter manages per-shift candidate applications and distinguishes applied, invited, confirmed and terminal outcomes. |  |  |
| **Preconditions** | Authenticated Recruiter owns selected Job Posting and its shift. |  |  |
| **Normal Flow** | 1\. Recruiter opens candidates for an owned job and selects a shift.  2\. System lists applications and current PENDING/OFFERED/CONFIRMED/final states for the selected shift.  3\. Recruiter filters by application status and saved AI criterion outcomes (MATCH/NO\_MATCH/UNKNOWN).  4\. Recruiter opens applicant details and may reject an eligible PENDING application or send a Job Offer using UC-46.  5\. System refreshes the list after a persisted decision. |  |  |
| **Alternative Flows** | A1. No candidates/AI results: show empty or not-yet-evaluated state.  A2. Screening FAILED or PROCESSING: do not display as NO\_MATCH.  A3. Another Recruiter owns the job: deny access. |  |  |
| **Postconditions** | Candidate and per-shift capacity are accurately displayed; viewing does not modify application state. |  |  |
```

#### Nội dung thay thế (After):
```markdown
### **4.2 Manage Candidates (UC-43)** {#4.2-manage-candidates-(uc-43)}

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | Recruiter manages candidate applications across all owned published jobs or for a specific job/shift, distinguishing applied, invited, confirmed and terminal outcomes while protecting candidate contact privacy prior to shift confirmation. |  |  |
| **Preconditions** | Authenticated Recruiter owns the queried Job Postings and shifts. |  |  |
| **Normal Flow** | 1\. Recruiter opens Candidate Management (defaulting to all owned published jobs sorted by application count descending and excluding DRAFT jobs, or scoped to a specific job and dated/recurring shift).  2\. System lists applications (grouping multi-shift applications by the same candidate on the same job into a single card with per-shift direct links), masking direct contact info (phone/email) until an application reaches CONFIRMED, COMPLETED or NO\_SHOW.  3\. Recruiter filters by application status, keyword, and saved AI criterion outcomes (MATCH/NO\_MATCH/UNKNOWN).  4\. Recruiter opens a specific shift application detail and may reject an eligible PENDING application or send a Job Offer using UC-46.  5\. System refreshes the list after a persisted decision. |  |  |
| **Alternative Flows** | A1. No candidates/AI results: show empty or not-yet-evaluated state.  A2. Screening FAILED or PROCESSING: do not display as NO\_MATCH.  A3. Another Recruiter owns the job: deny access. |  |  |
| **Postconditions** | Candidate and per-shift/project capacity are accurately displayed; viewing does not modify application state. |  |  |
```

---

### 1.4. Mục `II.5.1 Send Job Offer (UC-46)` (Dòng `1519–1527`)

- **Vị trí trong [`Report3.md`](file:///C:/Users/Hoa/Downloads/Report3.md#L1519-L1527):** Mở rộng quy tắc gửi Offer của Recruiter cho cả 3 loại công việc (`SpecificShift`, `RecurringParttime`, `ProjectDeadline`).

#### Nội dung hiện tại (Before):
```markdown
| **Normal Flow** | 1\. Recruiter opens a PENDING candidate in Manage Candidates for an owned shift and selects Send Offer.  2\. System displays shift, vacancy availability and response deadline.  3\. Recruiter confirms the action.  4\. .NET backend atomically checks shift capacity and current application state, then writes OFFERED, offered\_at and offer\_expires\_at \= min(offered\_at \+ 12 hours, shift start).  5\. System records status history and notification outbox entries in the same transaction.  6\. Job Seeker receives an Offer notification and can perform UC-90. |  |  |
```

#### Nội dung thay thế (After):
```markdown
| **Normal Flow** | 1\. Recruiter opens a PENDING candidate in Manage Candidates for an owned dated shift, recurring shift group, or project and selects Send Offer.  2\. System displays the work target, vacancy availability and response deadline.  3\. Recruiter confirms the action.  4\. .NET backend locks the offer mutation snapshot, verifies that the job is public and the target has available capacity, checks for CONFIRMED schedule conflicts, and writes OFFERED, offered\_at and offer\_expires\_at \= min(offered\_at \+ 12 hours, shift\_start\_utc) for SpecificShift, min(offered\_at \+ 12 hours, first\_occurrence\_start\_utc) for RecurringParttime, or min(offered\_at \+ 12 hours, expired\_at\_utc, deadline\_utc) for ProjectDeadline.  5\. System records status history and notification outbox entries in the same transaction.  6\. Job Seeker receives an Offer notification and can perform UC-90. |  |  |
```

---

### 1.5. Mục `II.5.3 Confirm Job Completion (UC-47)` & `II.5.4 Report Candidate No-Show (UC-48)` (Dòng `1539–1558`)

- **Vị trí trong [`Report3.md`](file:///C:/Users/Hoa/Downloads/Report3.md#L1539-L1558):** Sửa lỗi mâu thuẫn ở `UC-47 A3` (đang ghi không có auto-complete 72h), bổ sung quy tắc nghiệm thu cho cả 3 loại việc, xóa `[REVIEW REQUIRED]` ở `UC-48 A3` và loại trừ `ProjectDeadline` khỏi Báo vắng mặt (`3032`).

#### Nội dung hiện tại (Before):
```markdown
### **5.3 Confirm Job Completion (UC-47)** {#5.3-confirm-job-completion-(uc-47)}

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | The Recruiter confirms that the Job Seeker completed a specific work shift previously CONFIRMED by the Job Seeker. |  |  |
| **Preconditions** | The application belongs to an owned shift, has status CONFIRMED, and its scheduled work period has ended. |  |  |
| **Normal Flow** | 1\. Recruiter opens the CONFIRMED application after the shift.  2\. System shows shift and candidate details and a Confirm Completion action.  3\. Recruiter confirms completion.  4\. System verifies authorization, work time and current CONFIRMED status.  5\. System updates status to COMPLETED, records history and enables a permitted candidate review. |  |  |
| **Alternative Flows** |  A1. Not CONFIRMED, shift not completed, or status already final: reject the action.  A2. Database update fails: retain current state.  A3. No automatic COMPLETED transition after 72 hours in this release. |  |  |
| **Postconditions** | Only the selected confirmed shift application is COMPLETED; history captures the change. |  |  |

### **5.4 Report Candidate No-Show (UC-48)** {#5.4-report-candidate-no-show-(uc-48)}

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | The Recruiter reports that a Job Seeker who already CONFIRMED a particular shift failed to attend it. |  |  |
| **Preconditions** | Owned application is CONFIRMED and the relevant shift has reached the permitted no-show reporting time. |  |  |
| **Normal Flow** | 1\. Recruiter opens the candidate’s confirmed shift and selects Report No-Show.  2\. System presents shift identity, confirmation and reason/evidence fields where supported.  3\. Recruiter submits the no-show confirmation.  4\. System verifies current CONFIRMED state, eligibility and ownership; then sets NO\_SHOW and records history and evidence reference if supported.  5\. Recruiter receives a success state. |  |  |
| **Alternative Flows** | A1. PENDING, OFFERED, CANCELLED\_CONFLICT or OFFER\_EXPIRED: NO\_SHOW prohibited.  A2. Duplicate/no longer eligible report: preserve persisted state.  A3. Evidence storage details: \[REVIEW REQUIRED\] define retention and evidence fields. |  |  |
| **Postconditions** | Application status is NO\_SHOW with a traceable history event; it is not treated as job completion. |  |  |
```

#### Nội dung thay thế (After):
```markdown
### **5.3 Confirm Job Completion (UC-47)** {#5.3-confirm-job-completion-(uc-47)}

| Primary Actors | Recruiter | Secondary Actors | JobExpirationWorker (72-hour automatic completion for shift-based jobs). |
| :---- | :---- | :---- | :---- |
| **Description** | The Recruiter confirms that an accepted candidate completed a CONFIRMED dated shift, recurring part-time commitment, or project assignment. |  |  |
| **Preconditions** | The application belongs to an owned job, has status CONFIRMED, and has reached the eligible completion time: after shift end for SpecificShift (accounting for work\_date + 1 day on overnight shifts), after the first scheduled session ends for RecurringParttime, or at any time after CONFIRMED for ProjectDeadline. |  |  |
| **Normal Flow** | 1\. Recruiter opens the CONFIRMED application and selects Confirm Completion.  2\. System displays the confirmation modal identifying the candidate and work commitment.  3\. Recruiter confirms completion.  4\. System locks the snapshot, verifies authorization, eligible completion time and current CONFIRMED status.  5\. System updates status to COMPLETED (SHIFT\_COMPLETED), records history and outbox notification, preserves the filled vacancy count, releases future recurring calendar blocks where applicable, and opens the candidate rating/review modal. |  |  |
| **Alternative Flows** | A1. Not CONFIRMED, shift/first session has not yet ended, or status already final: reject the action.  A2. Database update fails: roll back and retain current state.  A3. If the Recruiter takes no manual action within 72 hours after the shift ends (SpecificShift) or after the final scheduled session ends (RecurringParttime), JobExpirationWorker automatically transitions the CONFIRMED application to COMPLETED (AUTO\_COMPLETED\_AFTER\_72H); ProjectDeadline is excluded from 72-hour auto-completion. |  |  |
| **Postconditions** | The selected application is COMPLETED with a traceable history and notification record. |  |  |

### **5.4 Report Candidate No-Show (UC-48)** {#5.4-report-candidate-no-show-(uc-48)}

| Primary Actors | Recruiter | Secondary Actors | None identified in the existing workflow. |
| :---- | :---- | :---- | :---- |
| **Description** | The Recruiter reports that a Job Seeker who already CONFIRMED a SpecificShift or RecurringParttime commitment failed to attend the scheduled work. |  |  |
| **Preconditions** | Owned application is CONFIRMED, belongs to a SpecificShift or RecurringParttime job (not ProjectDeadline), and current UTC time is at or after the shift start (or first session start for RecurringParttime). |  |  |
| **Normal Flow** | 1\. Recruiter opens the candidate’s confirmed shift and selects Report No-Show.  2\. System opens the Report No-Show modal with a reputation-impact warning, three quick-reason chips and a required reason input (up to 500 characters).  3\. Recruiter enters/selects a reason and confirms.  4\. System locks the snapshot, verifies current CONFIRMED state, shift start time and ownership, transitions status to NO\_SHOW (CANDIDATE\_NO\_SHOW), persists the reason in application\_status\_history.details, and queues an outbox notification.  5\. Recruiter receives the updated status and capacity summary. |  |  |
| **Alternative Flows** | A1. PENDING, OFFERED, CANCELLED\_CONFLICT, DECLINED, WITHDRAWN or OFFER\_EXPIRED: NO\_SHOW is prohibited.  A2. Job type is ProjectDeadline: UI hides the Report No-Show action and the API rejects requests with 409 Conflict (ErrorCode 3032 NoShowNotSupportedForProject) before opening a transaction.  A3. Missing reason or reason exceeding 500 characters: reject with validation error. |  |  |
| **Postconditions** | Application status is NO\_SHOW with the persisted reason in status history; the released seat is reflected in shift capacity and the candidate's no-show count is incremented. |  |  |
```

---

### 1.6. Mục `III.7.2 Create and Edit Job Postings` (Dòng `2727–2750`)

- **Vị trí trong [`Report3.md`](file:///C:/Users/Hoa/Downloads/Report3.md#L2727-L2750):** Bổ sung rõ tùy chọn nâng cao nhập tọa độ thủ công (`Latitude`/`Longitude`), giới hạn `1–10 giờ`, tối đa `10` ca/nhóm ca, chỉ tiêu `1..20`, hạn nhận hồ sơ tối đa `60 ngày`, cho phép đổi `JobType` ở bản nháp, và khóa toàn bộ form khi tin `Open` đã có ứng viên (trừ khi `ChangesRequested`).

#### Nội dung cần cập nhật trong bảng `Field Description` (Dòng `2735–2750`):
```markdown
| Workplace address / map location | Onsite: require the supported address (5–255 characters) and map coordinates; allow reuse of profile address, search/geocoding, interactive TrackAsia/MapLibre pin selection, or a collapsible advanced manual Latitude/Longitude input option. Remote: display Online / Từ xa and do not require an onsite work address. |
| Work date | SpecificShift: up to 10 dated slots, each with a calendar date and exact interval. RecurringParttime: up to 10 recurring groups, each with effective start/end dates, weekdays (occurring at least once in the range) and daily hours. ProjectDeadline: enter delivery deadline and project capacity rather than dated shifts. |
| Shift start time | Required exact TIME value; no 60-minute rounding. |
| Shift end time | Required exact end time (start\_time \<\> end\_time) with total shift duration between 1 and 10 hours. Same-day shifts end on work\_date; overnight shifts (end\_time \< start\_time) end on work\_date + 1 day. |
| Shift vacancies | Required integer capacity between 1 and 20 at the applicable level: dated slot for SpecificShift, recurring group for RecurringParttime or project vacancies for ProjectDeadline. |
| Application deadline / job expiry | Required future timestamp within 60 days of job creation/publication, and not after the earliest shift/start date or project delivery deadline. Cannot be shortened before active offer expiration timestamps. |
| Job type selector | Select SpecificShift, RecurringParttime or ProjectDeadline; editable while the posting is a DRAFT (clearing prior schedule/deadline data on switch) and locked once published. |
| Restricted editing / criteria lock | When an OPEN job has applications and manager\_moderation\_status != CHANGES\_REQUESTED, lock the entire form (4020 AppliedJobCannotBeModified). When manager\_moderation\_status == CHANGES\_REQUESTED on an applied job, permit editing only title, description and candidate requirements while locking all core terms, schedules and AI criteria (4023 AppliedJobCoreTermsCannotBeModified). |
```

---

### 1.7. Mục `III.9.1 Manage Candidates and AI Screening` & `III.9.4 Confirm Job Completion and Report No-Show` (Dòng `2835–2856` & `2930–2945`)

- **Tại `III.9.1` ([`Report3.md` dòng 2845–2853](file:///C:/Users/Hoa/Downloads/Report3.md#L2845-L2853)):**
  - Cập nhật `Owned job / shift selector`: Mặc định hiển thị ứng viên từ tất cả các tin đã xuất bản (loại trừ các tin `DRAFT`, sắp xếp tin có nhiều đơn ứng tuyển lên đầu) hoặc lọc theo một tin và ca/nhóm ca cụ thể.
  - Cập nhật `Candidate list/actions`: Gom ứng viên nộp $\ge 2$ ca trên cùng 1 tin thành 1 thẻ theo `(jobId, jobSeekerId)`, hiển thị danh sách từng ca (`Ngày · Giờ · Trạng thái`, mặc định hiện 3 ca ưu tiên kèm nút mở rộng `+ X ca khác ▾`) để bấm duyệt trực tiếp từng ca; ẩn khối tiêu chí AI gộp trên thẻ nhiều ca và không dùng thao tác duyệt/hoàn thành gộp (`batch_offer`/`batch_complete`). Ẩn thông tin liên hệ (`🔒 Liên hệ mở sau khi chốt ca`) cho tới khi đơn đạt `CONFIRMED`/`COMPLETED`/`NO_SHOW`.
- **Tại `III.9.4` ([`Report3.md` dòng 2941–2943](file:///C:/Users/Hoa/Downloads/Report3.md#L2941-L2943)):**
  - Cập nhật `Confirm completion`: Cho phép xác nhận sau khi ca kết thúc (`SpecificShift`), sau khi **buổi làm đầu tiên kết thúc** (`RecurringParttime`), hoặc bất kỳ lúc nào sau khi `CONFIRMED` đối với `ProjectDeadline` (nhãn nút *"Nghiệm thu & Hoàn thành dự án"*).
  - Cập nhật `Report No-Show`: Chỉ khả dụng từ thời điểm bắt đầu ca (`SpecificShift`) hoặc bắt đầu buổi đầu tiên (`RecurringParttime`); **ẩn hoàn toàn đối với `ProjectDeadline`**. Modal hiển thị hộp cảnh báo uy tín, 3 chip chọn nhanh lý do và ô nhập lý do bắt buộc (tối đa 500 ký tự).

---

### 1.8. Mục `III.5.1 Asynchronous AI Criteria Evaluator (JOB-01)` & `III.5.4 Expired Job Posting Sweeper (JOB-04)` (Dòng `3849–3860` & `3927–3950`)

- **Tại `III.5.1 (JOB-01)` ([`Report3.md` dòng 3853](file:///C:/Users/Hoa/Downloads/Report3.md#L3853)):**
  - **Before:** `2. Load the application and job_candidate_criteria. Build five profile inputs: personal and demographic information (including age), skills, work experience and its evidence references, selected shift and weekly availability, and work preferences and reputation (including Completed and NoShow counts).`
  - **After:** `2. Load the application and job_candidate_criteria. Build five profile inputs: personal and demographic information (including age), skills, work experience and its evidence references, the selected work shift/recurring group and job context (excluding personal weekly availability grids JobSeekerSchedules/JobSeekerSpecificBusyDates so candidates are not penalized for outdated personal calendars when they have explicitly committed to the applied shift), and work preferences and reputation (including average rating, Completed count and NoShow count).`
- **Tại `III.5.4 (JOB-04)` ([`Report3.md` dòng 3929–3942](file:///C:/Users/Hoa/Downloads/Report3.md#L3929-L3942)):**
  - Bổ sung rõ 3 bước thực thi trong mỗi chu kỳ 5 phút của `JobExpirationWorker`:
    1. `ExpireOverdueJobsHandler`: Chuyển các tin `OPEN` quá hạn (`expired_at <= nowUtc` hoặc toàn bộ ca đã kết thúc theo giờ Việt Nam, tính cả `work_date + 1 day` cho ca qua đêm) sang `EXPIRED` và tạo `Notification` + `NotificationOutbox` (`JOB_EXPIRED`) gửi cho Recruiter.
    2. `AutoCompleteOverdueApplicationsHandler`: Tự động chuyển các đơn `CONFIRMED` của `SpecificShift` và `RecurringParttime` đã qua 72 giờ kể từ khi kết thúc ca (hoặc buổi làm cuối cùng của nhóm ca định kỳ) sang `COMPLETED` (`AUTO_COMPLETED_AFTER_72H`).
    3. `SendPostJobReviewRemindersHandler`: Tạo thông báo nhắc Recruiter đánh giá ứng viên cho các ca đã hoàn thành.

---

### 1.9. Mục `V.1 Business Rules — BR-25` (Dòng `4299`)

- **Vị trí trong [`Report3.md`](file:///C:/Users/Hoa/Downloads/Report3.md#L4299):** Cập nhật quy tắc `BR-25` về thời lượng ca `1–10 giờ` và hỗ trợ ca qua đêm.

#### Nội dung hiện tại (Before):
```markdown
| ***BR-25*** | *Recruiter shifts retain exact work\_date, start\_time, and end\_time, with independent vacancies. Shift time is not rounded to hourly calendar cells.* | *Shift scheduling* | *Supports 1–2 hour and minute-specific work engagements.* | *Job-time-slot validation and persistence.* |
```

#### Nội dung thay thế (After):
```markdown
| ***BR-25*** | *Recruiter shifts retain exact work\_date, start\_time, and end\_time (with start\_time \<\> end\_time and duration between 1 and 10 hours), supporting both same-day shifts and overnight shifts ending on work\_date + 1 day, with independent vacancies (1..20, up to 10 shifts or recurring groups per job). Shift time is not rounded to hourly calendar cells.* | *Shift scheduling* | *Supports minute-specific same-day and cross-midnight work engagements without splitting a single overnight shift.* | *ShiftTimeRules, JobPostingValidationRules, and persistence.* |
```

---

## PHẦN 2: Các Mục Cần Cập Nhật Trong SDD (`Report4.md` / `Report 4.pdf`) — Thuộc Phạm Vi Trực Tiếp Của Recruiter (WBS 08 & WBS 09)

Dưới đây là **4 nhóm vị trí** trong `Report4.md` thuộc phạm vi trực tiếp của **Hoàng (`WBS 08 & WBS 09`)**:

---

### 2.1. Mục `I.3 Database Design` — Bảng `3.19 jobs`, `3.20 job_time_slots` & `3.21 job_recurring_shifts` (Trang 27–29 & Trang 68)

1. **Bảng `3.19 jobs` (Trang 27–28) & Mục `IV.1.4` (Trang 68):**
   - **Xóa dòng `cover_image_url`** (đã bỏ qua migration `20261115155103_DropJobCoverImage`).
   - **Cột `salary`:** Cập nhật `Constraints` từ `—` thành **`NOT NULL`** (`DECIMAL(12,2) NOT NULL`). Đồng thời **xóa đoạn ghi chú** *"Schema limitation: A posting may have NULL jobs.salary in the schema..."* ở Trang 68 (Mục `IV.1.4`).
   - **Dòng `Indexes` cuối bảng `3.19 jobs`:** Cập nhật thành:
     `*Indexes: idx_jobs_location (location) [SPATIAL], idx_jobs_status_expired (job_status, expired_at), idx_jobs_created_at (created_at), idx_jobs_featured_score (featured_score).*`

2. **Bảng `3.20 job_time_slots` (Trang 28–29):**
   - Tại cột `end_time`, sửa phần Notes từ *"Exact shift end time; schema requires end_time > start_time"* thành:
     *"Exact shift end time on work\_date (when end\_time \> start\_time) or on work\_date + 1 day for overnight shifts (when end\_time \< start\_time); duration must be 1–10 hours."*

3. **Bảng `3.21 job_recurring_shifts` (Trang 29):**
   - Cập nhật cột `Constraints` của `end_time`, `end_date` và `vacancies` để phản ánh đủ 3 check constraint vật lý từ migration `20261116185633`:
     + `end_time`: `NOT NULL, CHECK chk_recurring_shift_time (start_time <> end_time)` (hỗ trợ ca qua đêm, thời lượng `1–10 giờ`).
     + `end_date`: `NOT NULL, CHECK chk_recurring_shift_dates (start_date <= end_date)`.
     + `vacancies`: `NOT NULL, DEFAULT 1, CHECK chk_recurring_shift_vacancies (vacancies > 0)` (giới hạn ứng dụng `1..20`).

---

### 2.2. Mục `III.3.3 Background Workers, Outbox and Notifications — JobExpirationWorker (JOB-04)` (Trang 60)

- **Vị trí trong `Report4.md` (Trang 60):** Cập nhật đầy đủ 3 bước xử lý của `JobExpirationWorker` (hết hạn tin kèm thông báo `JOB_EXPIRED`, tự động hoàn thành đơn `CONFIRMED` sau 72h, và nhắc đánh giá sau ca làm).

#### Nội dung hiện tại (Before):
```markdown
| JobExpirationWorker (JOB-04) | Periodic job-expiration scan. | Revalidate OPEN state and expiry before transition. | jobs |
```

#### Nội dung thay thế (After):
```markdown
| JobExpirationWorker (JOB-04) | Every 5 minutes: overdue OPEN job scan, 72h automatic shift completion, and post-job review reminders. | 1) Transition overdue OPEN jobs (past expired\_at or all shifts ended in Asia/Ho\_Chi\_Minh, including work\_date + 1 day for overnight shifts) to EXPIRED and enqueue JOB\_EXPIRED notifications. 2) Auto-complete CONFIRMED SpecificShift and RecurringParttime applications 72h after shift/final-session end (AUTO\_COMPLETED\_AFTER\_72H). 3) Queue post-job review reminders. | jobs, job\_time\_slots, job\_recurring\_shifts, applications, application\_status\_history, notification, notification\_outbox |
```

---

### 2.3. Mục `IV.3.2 Offer Expiration and Capacity Reservation`, `IV.3.3 Confirmation and Conflict Resolution` & `IV.3.4 State Transition Rules` (Trang 70–71)

- **Vị trí trong `Report4.md` (Trang 70–71):** Mở rộng công thức hạn phản hồi Offer và giữ chỗ cho cả 3 loại công việc, bổ sung quy tắc khóa đóng tin khi còn Offer (`4018`), kiểm tra `job.Status == OPEN` khi Seeker nhận Offer (`3035`), và quy tắc chuyển sang `COMPLETED` / `NO_SHOW` theo từng `JobType`.

#### Nội dung hiện tại (Before — Mục `IV.3.2` Trang 70):
```markdown
An Offer deadline is the earlier of 12 hours after issuance and shift start, after converting the local Asia/Ho\_Chi\_Minh shift start to UTC. No Offer may be issued after shift start; every Confirm revalidates time without depending on expiry worker timing.

```
offer_expires_at_utc = min(offered_at_utc + 12 hours, shift_start_utc)
active_reserved = count(CONFIRMED) + count(OFFERED with offer_expires_at > now_utc)
available_capacity = job_time_slots.vacancies - active_reserved
```
```

#### Nội dung thay thế (After — Mục `IV.3.2` Trang 70):
```markdown
An Offer deadline is capped at 12 hours after issuance and the applicable work/recruitment boundary in UTC (converted from Asia/Ho\_Chi\_Minh for shift times, where overnight shifts end on work\_date + 1 day and shift duration is 1–10 hours). No Offer may be issued after work start or deadline; every Confirm and Completion action revalidates UTC bounds and requires job.job\_status == OPEN (ErrorCode 3035 JobNoLongerAcceptingOffers; temporarily hidden is\_hidden = true jobs still allow confirming existing offers). Closing a job is blocked while any unexpired OFFERED application exists (ErrorCode 4018 CannotCloseJobWithActiveOffers).

```
SpecificShift:     offer_expires_at_utc = min(offered_at_utc + 12 hours, shift_start_utc)
RecurringParttime: offer_expires_at_utc = min(offered_at_utc + 12 hours, first_occurrence_start_utc)
ProjectDeadline:   offer_expires_at_utc = min(offered_at_utc + 12 hours, expired_at_utc, deadline_utc)

target_vacancies   = job_time_slots.vacancies | job_recurring_shifts.vacancies | jobs.vacancies
active_reserved    = count(CONFIRMED) + count(COMPLETED) + count(OFFERED with offer_expires_at > now_utc)
available_capacity = target_vacancies - active_reserved
```
```

#### Nội dung cập nhật tại bảng `IV.3.4 State Transition Rules` (Trang 71 — 2 dòng cuối `CONFIRMED -> COMPLETED` và `CONFIRMED -> NO_SHOW`):
```markdown
| CONFIRMED | SpecificShift: shift ended; RecurringParttime: first session ended (or 72h after final session end via auto-complete); ProjectDeadline: any time after CONFIRMED (no 72h auto-complete) | COMPLETED | Store completed\_at\_utc and status\_reason (SHIFT\_COMPLETED or AUTO\_COMPLETED\_AFTER\_72H); retain filled seat count; unlock candidate review. |
| CONFIRMED | SpecificShift / RecurringParttime: shift or first session has started and Recruiter submits required reason (\<= 500 chars). Excluded for ProjectDeadline (returns 409 Conflict ErrorCode 3032 NoShowNotSupportedForProject) | NO\_SHOW | Store CANDIDATE\_NO\_SHOW reason in application\_status\_history.details, release seat reservation, and queue notification\_outbox. |
```

---

### 2.4. Mục `IV.4.1 AI Candidate Screening Pipeline` (Trang 71)

- **Vị trí trong `Report4.md` (Trang 71):** Làm rõ các nguồn dữ liệu đầu vào của `CandidateEvaluationInputBuilder` và API chấm lại AI (`ReEvaluateCandidateAi` trong `JobsController`).

#### Nội dung hiện tại (Before):
```markdown
AIScreeningWorker invokes ProcessAiScreeningTasksHandler. CandidateEvaluationInputBuilder assembles profile, CV and up to three portfolio images; CloudinaryCandidateDocumentReader (ICandidateDocumentReader) retrieves evidence and GeminiCandidateEvaluationClient (ICandidateEvaluationClient) evaluates stored job criteria. Lease/retry ai\_screening\_tasks and persist MATCH, NO\_MATCH or UNKNOWN in application\_criteria\_results. AI never autonomously offers or rejects a candidate.
```

#### Nội dung thay thế (After):
```markdown
AIScreeningWorker invokes ProcessAiScreeningTasksHandler (and Recruiters can manually trigger re-evaluation via POST /api/jobs/{jobId}/applications/{applicationId}/re-evaluate-ai). CandidateEvaluationInputBuilder assembles structured profile inputs (personal/demographic info with calculated age, skills, work experiences with evidence filenames, applied shift/recurring group context, preferences, and reputation metrics including average rating, Completed count and NoShow count—intentionally excluding personal weekly busy grids JobSeekerSchedules/JobSeekerSpecificBusyDates), cover letter, PDF CV snapshot and up to three portfolio images. CloudinaryCandidateDocumentReader (ICandidateDocumentReader) retrieves evidence and GeminiCandidateEvaluationClient (ICandidateEvaluationClient) evaluates stored job criteria. Lease/retry ai\_screening\_tasks and persist MATCH, NO\_MATCH or UNKNOWN in application\_criteria\_results. AI never autonomously offers or rejects a candidate.
```

---

## 👥 PHẦN 3 (Tách Riêng): Các Mục Cần Cập Nhật Thuộc Phạm Vi Các Phân Hệ / Thành Viên Khác (Ngoài WBS 08 & WBS 09)

> [!NOTE]
> Các mục dưới đây **không thuộc WBS 08 & WBS 09 của Hoàng** (hoặc là phần giao tiếp dùng chung với các thành viên khác như **Hồ Minh Khánh**, **Bùi Duy Khánh**, **Nguyễn Minh Hiếu**, **Trương Trần Cường**). Toàn bộ nội dung chi tiết (`Before` / `After`) vẫn được giữ nguyên vẹn tại phần riêng này để từng thành viên đối chiếu hoặc dùng khi ghép báo cáo tổng của cả nhóm.

---

### 3.1. Phân Hệ Xác Minh Nhà Tuyển Dụng Thủ Công Đa Loại Hình (UC-94, UC-95) & Kiểm Duyệt (Manager Moderation)

#### a) SRS — Mục `I.3.2.6 recruiter` (Dòng `568–576`) & Bổ sung 2 bảng `3.2.46`, `3.2.47` (Dòng `927`)

- **Nội dung hiện tại (Before — Dòng `568–576`):**
```markdown
**3.2.6 recruiter**

| Field | Value |
| :---- | :---- |
| Purpose | Recruiter profile for individuals/households, stores/small businesses and enterprises/organizations. Public profile information is used by the manual verification workflow in Sections III.2.5 and III.12.6. Recruiters submit type-specific information and evidence for Manager review and can track feedback and verification history. |
| Key business attributes | id (PK, FK), company\_name, company\_address, location (Point, SRID 4326), description, logo\_url, website\_url, is\_verified, citizen\_id\_hash, citizen\_id\_masked, citizen\_id\_encrypted, verified\_full\_name, cccd\_expiry\_date, verified\_at, privacy\_consent\_at |
| Business identity / uniqueness | PRIMARY KEY (id); UNIQUE (citizen\_id\_hash); FK: id → users.id |
| Status / lifecycle | The UI offers INDIVIDUAL, STORE and ENTERPRISE and stores this selection locally in the browser. The supplied Recruiter entity has no persisted recruiter\_type column; cross-device type persistence is not implemented. |
```

- **Nội dung thay thế (After — Dòng `568–576`):**
```markdown
**3.2.6 recruiter**

| Field | Value |
| :---- | :---- |
| Purpose | Recruiter profile for individuals/households, stores/small businesses and enterprises/organizations. Stores public profile information, persisted employer classification, current verification lifecycle state, and verified tax/identity metadata used by Sections III.2.5 and III.12.6. |
| Key business attributes | id (PK, FK), company\_name, company\_address, location (Point, SRID 4326), description, logo\_url, website\_url, is\_verified, employer\_type, verification\_status, verified\_employer\_type, verified\_tax\_code, citizen\_id\_hash, citizen\_id\_masked, citizen\_id\_encrypted, verified\_full\_name, cccd\_expiry\_date, verified\_at, privacy\_consent\_at |
| Business identity / uniqueness | PRIMARY KEY (id); UNIQUE (citizen\_id\_hash); FK: id → users.id; SPATIAL INDEX idx\_recruiter\_location (location) |
| Status / lifecycle | employer\_type / verified\_employer\_type: INDIVIDUAL \| HOUSEHOLD\_STORE \| ENTERPRISE; verification\_status: UNVERIFIED \| PENDING\_REVIEW \| VERIFIED \| CHANGES\_REQUESTED \| REJECTED \| REVOKED |
```

- **Nội dung bổ sung thêm sau `3.2.45 restore_history` (Dòng `927`):**
```markdown
**3.2.46 recruiter\_verification\_requests**

| Field | Value |
| :---- | :---- |
| Purpose | Persists manual recruiter verification submissions across INDIVIDUAL, HOUSEHOLD\_STORE and ENTERPRISE types, including contact details, type-specific declarations, Manager review notes, rejection/revision reasons and concurrency version. |
| Key business attributes | id (PK), recruiter\_id (FK), employer\_type, status, contact\_person\_name, contact\_person\_role, contact\_phone, contact\_email, workplace\_address, relation\_to\_job, recruitment\_purpose, social\_profile\_url, backup\_contact\_phone, citizen\_id\_masked\_snapshot, store\_name, owner\_or\_manager\_name, household\_tax\_code, storefront\_public\_url, legal\_company\_name, brand\_name, enterprise\_tax\_code, registered\_hq\_address, branch\_address, legal\_representative\_name, company\_website\_url, privacy\_consent\_at\_utc, submitted\_at\_utc, reviewed\_by\_manager\_id (FK), reviewed\_at\_utc, review\_notes, rejection\_reason, version |
| Business identity / uniqueness | PRIMARY KEY (id); FK: recruiter\_id → recruiter.id ON DELETE CASCADE; FK: reviewed\_by\_manager\_id → users.id ON DELETE SET NULL; INDEX idx\_rec\_verif\_recruiter\_time (recruiter\_id, submitted\_at\_utc); INDEX idx\_rec\_verif\_status\_time (status, submitted\_at\_utc) |
| Status / lifecycle | employer\_type: INDIVIDUAL \| HOUSEHOLD\_STORE \| ENTERPRISE; status: UNVERIFIED \| PENDING\_REVIEW \| VERIFIED \| CHANGES\_REQUESTED \| REJECTED \| REVOKED |

**3.2.47 recruiter\_verification\_documents**

| Field | Value |
| :---- | :---- |
| Purpose | Stores protected Cloudinary document and image evidence attached to a recruiter verification request. |
| Key business attributes | id (PK), verification\_request\_id (FK), document\_type, storage\_reference, original\_file\_name, content\_type, file\_size\_bytes, uploaded\_at\_utc |
| Business identity / uniqueness | PRIMARY KEY (id); FK: verification\_request\_id → recruiter\_verification\_requests.id ON DELETE CASCADE |
| Status / lifecycle | document\_type: BUSINESS\_LICENSE \| STOREFRONT\_PHOTO \| AUTHORIZATION\_LETTER \| REPRESENTATIVE\_ID\_CARD \| OTHER\_PROOF |
```

#### b) SDD — Mục `I.1 Software Architecture` (Trang 6, 8), `I.2 Package Diagram` (Trang 18, 19), Bảng `3.6 recruiter` (Trang 23), Bảng `3.41 moderation_actions` (Trang 38–39) & Bảng `3.46`–`3.47` (Trang 41)

- **Kiến trúc & Package Diagram (Trang 6, 8, 18, 19):** Bổ sung **Luồng Xác Minh Nhà Tuyển Dụng Thủ Công Đa Loại Hình (`Features/Recruiters/Verification`)** cho 3 nhóm đối tượng (`INDIVIDUAL`, `HOUSEHOLD_STORE`, `ENTERPRISE`), lưu trữ tài liệu minh chứng bảo mật qua `CloudinaryRecruiterVerificationDocumentStorage` (`IRecruiterVerificationDocumentStorage`) và duyệt thủ công bởi Manager (`SubmitRecruiterVerificationHandler`, `ReviewRecruiterVerificationHandler`).
- **Bảng `3.6 recruiter` (SDD Trang 23) — Bổ sung 4 cột xác minh:**
```markdown
| employer\_type | ENUM | NULLABLE | Selected recruiter classification: INDIVIDUAL, HOUSEHOLD\_STORE, ENTERPRISE. |
| verification\_status | ENUM | NOT NULL, DEFAULT UNVERIFIED | Manual verification lifecycle state. Allowed: UNVERIFIED, PENDING\_REVIEW, VERIFIED, CHANGES\_REQUESTED, REJECTED, REVOKED. |
| verified\_employer\_type | ENUM | NULLABLE | Approved employer classification after Manager verification. |
| verified\_tax\_code | VARCHAR(20) | NULLABLE | Verified household/enterprise tax code recorded upon approval. |
```
- **Bảng `3.41 moderation_actions` (SDD Trang 38–39):** Bổ sung cột **`report_id`** (`BIGINT`, `NULLABLE`, `Optional associated violation report identifier`).
- **Bổ sung định nghĩa bảng `3.46 recruiter_verification_requests` & `3.47 recruiter_verification_documents` vào cuối Mục `I.3 Database Design` (SDD Trang 41)** và thêm `RecruiterVerificationConfiguration.cs` vào danh sách cấu hình EF Core ở Trang 51.

---

### 3.2. Phân Hệ Job Seeker — Ứng Tuyển (`UC-40`), Phản Hồi Offer (`UC-90`), Hồ Sơ Kinh Nghiệm & Idempotency (Hồ Minh Khánh & Bùi Duy Khánh)

#### a) SRS — Mục `II.4.1 Apply for Job (UC-40)` (Dòng `1487–1496`)

- **Nội dung hiện tại (Before):**
```markdown
| **Description** | The Job Seeker submits an application for one specific job\_time\_slot, allowing applications to other overlapping shifts while no conflicting shift has been CONFIRMED. |  |  |
| **Preconditions** | Authenticated ACTIVE Job Seeker; selected job and shift are eligible and open; the seeker has not previously applied to that exact shift; no conflicting CONFIRMED work commitment. |  |  |
| **Normal Flow** | 1\. Job Seeker opens an eligible job and selects a specific work shift.  2\. System shows the date, exact start/end time, Recruiter, and CV/portfolio evidence available for submission.  3\. Job Seeker completes the application and confirms.  4\. System validates shift eligibility, ownership, and uniqueness (jobseeker\_id, job\_time\_slot\_id).  5\. System creates applications.status \= PENDING and preserves the submitted CV snapshot where applicable.  6\. System queues ai\_screening\_tasks for configured job\_candidate\_criteria; Job Seeker sees the pending application. |  |  |
```
- **Nội dung thay thế (After):**
```markdown
| **Description** | The Job Seeker submits an application for a dated shift (SpecificShift), a recurring shift group (RecurringParttime), or a deadline-based project (ProjectDeadline), allowing concurrent PENDING/OFFERED applications while no overlapping shift has been CONFIRMED. |  |  |
| **Preconditions** | Authenticated ACTIVE Job Seeker; selected job and target shift/group/project are eligible, public, and have available capacity; the seeker has not previously applied to that exact target; no overlapping CONFIRMED work commitment exists for dated or recurring shifts. |  |  |
| **Normal Flow** | 1\. Job Seeker opens an eligible job and selects a dated shift (SpecificShift), a recurring shift group (RecurringParttime), or applies at project level (ProjectDeadline).  2\. System shows the work schedule/delivery deadline, Recruiter, and CV/portfolio evidence available for submission.  3\. Job Seeker completes the optional cover letter/CV selection and confirms.  4\. System validates target eligibility, remaining capacity, schedule conflicts against CONFIRMED commitments, and per-target uniqueness (job\_time\_slot\_id, job\_recurring\_shift\_id, or job\_id).  5\. System creates applications.status \= PENDING and preserves the submitted CV snapshot where applicable.  6\. System queues ai\_screening\_tasks for configured job\_candidate\_criteria; Job Seeker sees the pending application. |  |  |
```

#### b) SRS — Mục `II.5.2 Confirm or Decline Job Offer (UC-90)` (Dòng `1529–1538`)
- Tại `Preconditions` (dòng 1534), bổ sung thêm: *"For Confirm, the associated job must still be in OPEN status (3035 JobNoLongerAcceptingOffers; temporarily hidden IsHidden = true jobs still permit confirming previously issued offers, and Decline remains permitted even if the job is closed), and the client must supply the current 64-character SHA-256 impactVersion hash."*

#### c) SRS — Mục `III.3.5 Manage Skills and Work Experience` (Dòng `2139`)
- **Before:** `**Note:** [REVIEW REQUIRED] Verify that work experience data and evidence attachments in the old UI are supported by the final database schema.`
- **After:** `**Note:** Work experience records, up to three evidence attachments per experience, and asynchronous orphaned-file cleanup are persisted in jobseeker\_work\_experiences, jobseeker\_work\_experience\_evidence, and work\_experience\_evidence\_cleanup.`

#### d) SRS & SDD — Bổ sung bảng thứ 48 `3.2.48 / 3.48 jobseeker_portfolio_idempotency` & sửa kiểu `weight_schedule`
- **Thêm vào cuối `I.3.2 Entity Descriptions` (SRS Dòng 927) và `I.3 Database Design` (SDD Trang 41):**
```markdown
**3.2.48 jobseeker\_portfolio\_idempotency**

| Field | Value |
| :---- | :---- |
| Purpose | Stores idempotency keys and request fingerprints for Job Seeker portfolio link/file creation to prevent duplicate portfolio items on network retries. |
| Key business attributes | id (PK), jobseeker\_id (FK), operation\_type, idempotency\_key, request\_fingerprint, media\_id, response\_media\_type, response\_media\_url, response\_caption, response\_display\_order, created\_at |
| Business identity / uniqueness | PRIMARY KEY (id); UNIQUE uq\_portfolio\_idempotency\_owner\_op\_key (jobseeker\_id, operation\_type, idempotency\_key); FK: jobseeker\_id → jobseeker.id ON DELETE CASCADE |
| Status / lifecycle | operation\_type: LINK \| FILE; response\_media\_type: IMAGE \| VIDEO \| LINK |
```
- **Tại bảng `3.10 jobseeker_preferences` (SDD Trang 24):** Sửa kiểu cột `weight_schedule` từ `DECIMAL(3,2)` thành **`DECIMAL(4,2)`** (`NOT NULL, DEFAULT 1.00`).

---

### 3.3. Phân Hệ Mua Gói Đăng Tin, Thanh Toán PayOS & Tên Class Chung Trong SDD (`UC-59`, `UC-60`, SDD Mục `I.2.1` & `II.2`)

1. **SRS — Mục `II.6.2 Process Payment (UC-60)` (Dòng `1578`):**
   - **Before:** `A3. Database failure: roll back, retain retryable event; reconciliation policy [REVIEW REQUIRED].`
   - **After:** `A3. Database failure or delayed webhook: roll back incomplete writes and reconcile pending purchases every 10 seconds via PaymentExpirationWorker (JOB-13), which credits verified PAID orders idempotently and cancels orders still unpaid after 5 minutes.`
2. **SRS & SDD — Route Webhook PayOS & Bảng `3.29 package`:**
   - **Tên Route Webhook PayOS (SRS Mục `I.6.2 API-01B` dòng 4096 & SDD Trang 60 Mục `III.3.2`):** Route thực tế trong [`PayOSWebhookController.cs` dòng 12](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_Backend/src/CampusJob.API/Webhooks/PayOSWebhookController.cs#L12) là **`POST /api/webhooks/payos`** (nhận header `x-payos-signature` hoặc trường `signature` trong payload, đồng thời hỗ trợ trả `200 OK` cho gói tin test kích hoạt webhook `orderCode = 123` / `description = "VQRIO123"` từ cổng PayOS).
   - **Bảng `3.29 package` (SDD Trang 33):** Cột `description` trong code EF Core là **`VARCHAR(500)`** (SDD đang ghi `TEXT`).
3. **SDD — Đồng bộ tên Class thực tế trong Mục `I.2.1 Backend Package Diagram` (Trang 10–18) & `II.2 Posting Package Payment` (Trang 45–48):**
   - Tạo đơn mua gói (`POST /api/payments/create-checkout` trong `PaymentsController`): Đổi `CreatePackagePurchaseHandler` $\rightarrow$ **`PurchasePackageHandler`** (`PurchasePackageCommand`), gọi **`IPackageRepository`**, **`IPackagePurchaseRepository`**, **`IRecruiterRepository`** và **`IPaymentGateway`** (`PayOSPaymentGateway`).
   - Xử lý Webhook PayOS (`POST /api/webhooks/payos` trong `PayOSWebhookController`): Đổi `ProcessPaymentWebhookHandler` $\rightarrow$ **`ProcessWebhookHandler`** (`ProcessWebhookCommand`), gửi email hóa đơn qua **`IEmailSender.SendPaymentBillEmailAsync`**.
   - Xuất bản tin và trừ hạn mức: Đổi `PublishJobHandler` $\rightarrow$ **`CreateJobPostingHandler`** / **`UpdateJobPostingHandler`** / **`DeductPostingQuotaHandler`**.
   - Tên các Class ví dụ trong bảng `I.2.1 Backend Package Diagram` (SDD Trang 10–18):
     + Package `Webhooks` (Trang 10): `PaymentsController.HandlePayOSWebhook` $\rightarrow$ **`PayOSWebhookController.HandleWebhook`**.
     + Package `Realtime` (Trang 11): `SignalRNotificationService` $\rightarrow$ **`SignalRNotificationPublisher`**.
     + Package `Security` (Trang 16): **`TokenService`**, **`PasswordHasher`**, **`RedisAuthSessionService`**, **`CccdSecurityService`**, **`RedisAnomalySpamTracker`**.
     + Package `Integrations` (Trang 17–18): **`PayOSPaymentGateway`**, **`GeminiAIClient`**, **`GeminiCandidateEvaluationClient`**, **`GeminiOptions`**, **`TrackAsiaLocationService`**, **`TrackAsiaSettings`**, **`CloudinaryFileStorage`**, **`CloudinaryProtectedDocumentStorage`**, **`CloudinaryWorkExperienceEvidenceStorage`**, **`CloudinaryRecruiterVerificationDocumentStorage`**, **`CloudinaryCandidateDocumentReader`**.

---

## 🖼️ PHẦN 4: Danh Mục Riêng Tất Cả Các Hình Ảnh, Sơ Đồ & Wireframe Cần Cập Nhật / Vẽ Lại

Danh sách hình ảnh cần cập nhật được tách riêng thành **2 nhóm**:
- **Mục 4.1:** Các hình ảnh, wireframe và sơ đồ UML **thuộc phạm vi trực tiếp của Recruiter (WBS 08 & WBS 09 — Hoàng)**.
- **Mục 4.2:** Các hình ảnh, ERD, sơ đồ kiến trúc và wireframe **thuộc phạm vi các thành viên khác hoặc sơ đồ tổng dùng chung toàn hệ thống**.

---

### 4.1. Hình Ảnh, Wireframe & Sơ Đồ Thuộc Phạm Vi Trực Tiếp Của Recruiter (WBS 08 & WBS 09 — Hoàng)

| STT | Tài liệu & Vị trí | Mã hình / Tên sơ đồ hiện tại | Lý do bị lệch & Nội dung cần sửa / chụp lại |
| :-: | :--- | :--- | :--- |
| **1** | **SRS (`Report3.md`)**<br>Mục `I.4.3.5 UCs for Recruiter`<br>*(Dòng 1112)* | **`[image14]`**<br>**Figure I-UC-5. Recruiter Use Case Diagram** | - Kiểm tra và đảm bảo sơ đồ Use Case tổng của Recruiter có đủ **`UC-94 Manage Recruiter Verification`** và **`UC-96 Close Job Posting`** (bên cạnh hình phụ `Figure I-4.3-R96` ở dòng 1126). |
| **2** | **SRS (`Report3.md`)**<br>Mục `III.7.1 Manage Job Postings`<br>*(Dòng 2661, 2665)* | **`[image96]` & `[image97]`**<br>**Figure III-7.1-R25** *(Manage owned job postings)* & **Figure III-7.1-R02** *(Owned job details)* | - Giao diện [`JobDetail.tsx`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/pages/recruiter/JobDetail.tsx) và [`RecruiterShell`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/components/recruiter.tsx) vừa được nâng cấp ở commit `044f2842`:<br>  + Cụm nút action ở header nằm cố định bên phải (`h-9` đồng bộ), hiển thị nút khóa **`🔒 Đã có ứng viên (khóa sửa)`** khi tin `Open` đã có ứng viên, hoặc nút **`Hoàn thiện & Đăng tin →`** cho tin `Draft` (ẩn nút `Xem ứng viên` đối với tin `Draft`).<br>  + 4 thẻ KPI có Progress bar động, đếm ngược hạn nộp hồ sơ, và nút **`📍 Xem vị trí`** mở modal bản đồ `JobLocationMap`. |
| **3** | **SRS (`Report3.md`)**<br>Mục `III.7.2 Create and Edit Job Postings`<br>*(Dòng 2697, 2717)* | **`[image100]` & `[image105]`**<br>**Figure III-7.2-R12** *(Create posting)* & **Figure III-7.2-R01** *(Edit posting — restricted fields)* | - Trên [`JobForm.tsx`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/pages/recruiter/JobForm.tsx):<br>  + Hình `R12`: Đã có mục thu gọn **`▼ Tùy chọn nâng cao: Nhập tọa độ thủ công`** (`Latitude`/`Longitude`) và ghi chú giới hạn hạn nhận hồ sơ tối đa **60 ngày**, thời lượng ca **1–10 giờ**, chỉ tiêu **1–20**.<br>  + Hình `R01`: Đã phân tách rõ banner **Khóa toàn bộ form** (`🔒 Đã có ứng viên - Khóa chỉnh sửa` khi `Open` có ứng viên) và banner **Chế độ sửa giới hạn** (chỉ cho sửa Tiêu đề, Mô tả, Yêu cầu khi Manager yêu cầu `ChangesRequested`). |
| **4** | **SRS (`Report3.md`)**<br>Mục `III.9.1` & `III.9.2`<br>*(Dòng 2823, 2827, 2860)* | **`[image108]`, `[image109]`, `[image111]`**<br>**Figure III-9.1-R21, R22** *(Candidates list)* & **Figure III-9.2-R19** *(Candidate details)* | - Giao diện [`Candidates.tsx`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/pages/recruiter/Candidates.tsx) và [`CandidateDetail.tsx`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/pages/recruiter/CandidateDetail.tsx) vừa được refactor trong các commit `0a1f4f8b`, `21c1bb05`, `0d0d17bc`:<br>  + **Đã bỏ nút duyệt/hoàn thành gộp nhiều ca (`batch_offer` / `batch_complete`)** trên thẻ ứng viên nộp $\ge 2$ ca.<br>  + Thẻ ứng viên nộp nhiều ca trên `Candidates.tsx` hiển thị danh sách từng ca (`Ngày · Giờ · Trạng thái`) bấm trực tiếp vào từng ca (3 ca ưu tiên + nút `+ X ca khác ▾`), ẩn khối tiêu chí AI ở cột giữa và bỏ pill trạng thái đơn lẻ ở cột phải.<br>  + Trên `CandidateDetail.tsx`, thanh chuyển nhanh **`Các ca đã nộp (N)`** hiển thị cho cả `SpecificShift` và `RecurringParttime`. |
| **5** | **SRS (`Report3.md`)**<br>Mục `III.9.4 Confirm Job Completion and Report No-Show`<br>*(Dòng 2922, 2926)* | **`[image116]` & `[image117]`**<br>**Figure III-9.4-R11** *(Confirm completed work)* & **Figure III-9.4-R06** *(Confirm candidate no-show)* | - Trong commit `0a1f4f8b`, 2 thao tác này đã được tách sang component dùng chung [`CandidateActionModals.tsx`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/components/CandidateActionModals.tsx) dưới dạng **Popup Modal đồng bộ** (`CandidateCompleteConfirmModal` và `CandidateNoShowModal` có hộp cảnh báo uy tín + 3 chip chọn nhanh lý do vắng mặt), thay vì panel inline cũ. |
| **6** | **SDD (`Report 4.pdf`)**<br>**Trang 43**<br>Mục `II.1.3 Send a Time-Limited Job Offer` | **`Send a Time-Limited Job Offer — Sequence Diagram`** | - Lifeline thứ 3 đang ghi **`OffersController`** và bước 7 ghi **`expiresAt = min(now + 12h, shiftStartUtc)`**.<br>- **Thực tế trong code của Recruiter:**<br>  1) Endpoint gửi Offer (`POST /api/jobs/{jobId}/applications/{applicationId}/offer`) nằm ở **`JobsController`** (không phải `OffersController`).<br>  2) Bước 7 tính hạn Offer theo cả 3 loại việc qua `OfferDeadlinePolicy.GetMaximumDeadlineUtc`: `min(now + 12h, shiftStartUtc | firstOccurrenceStartUtc | min(expiredAtUtc, deadlineUtc))`. |

---

### 4.2. Hình Ảnh, ERD & Sơ Đồ Thuộc Phạm Vi Các Phân Hệ Khác / Dùng Chung Toàn Hệ Thống

| STT | Tài liệu & Vị trí | Mã hình / Tên sơ đồ hiện tại | Phân hệ phụ trách & Nội dung cần sửa trên hình |
| :-: | :--- | :--- | :--- |
| **1** | **SRS (`Report3.md`)**<br>Mục `I.3.1 Entity Relationship Diagram`<br>*(Dòng 519)* | **`[image9]`**<br>**Conceptual Data Model (ERD)** | - **Phạm vi:** Sơ đồ ERD tổng dùng chung (48 bảng).<br>- **Cần sửa trên hình:**<br>  1) Thêm **3 bảng mới**: `recruiter_verification_requests`, `recruiter_verification_documents`, `jobseeker_portfolio_idempotency`.<br>  2) Bảng `jobs`: Xóa cột `cover_image_url`, đánh dấu `salary` là `NOT NULL`.<br>  3) Bảng `recruiter`: Thêm 4 cột `employer_type`, `verification_status`, `verified_employer_type`, `verified_tax_code`.<br>  4) Bảng `moderation_actions`: Đảm bảo có cột `report_id`. |
| **2** | **SRS (`Report3.md`)**<br>Mục `III.10.2 Job Offer Details and Conflict Impact Confirmation`<br>*(Dòng 3001 & 3007)* | **Chưa có hình**<br>**`[TO BE COMPLETED] No approved updated mock-up is available`** | - **Phạm vi:** Phân hệ **Job Seeker Offer Inbox & Confirmation (`UC-90` — Hồ Minh Khánh)**.<br>- **Cần bổ sung:** Chụp 1 hình wireframe Modal xác nhận nhận việc phía Job Seeker hiển thị danh sách đơn `PENDING` sẽ bị rút (`WITHDRAWN`) và đơn `OFFERED` trùng giờ sẽ bị hủy (`CANCELLED_CONFLICT`) để xóa nhãn `[TO BE COMPLETED]` cuối cùng trong SRS. |
| **3** | **SDD (`Report 4.pdf`)**<br>**Trang 6, 10, 19, 21**<br>Mục `I.1`, `I.2`, `I.3` | **System Architecture (Trang 6)**, **Backend/Frontend Package Diagrams (Trang 10, 19)** & **Database 45 Tables Diagram (Trang 21)** | - **Phạm vi:** Sơ đồ kiến trúc & Database tổng dùng chung.<br>- **Cần sửa trên hình:**<br>  1) Trang 6 & Trang 21: Đổi `"45 tables"` $\rightarrow$ **`"48 tables"`**; thêm 3 bảng mới vào cụm `Identity and profile` ở Trang 21.<br>  2) Trang 6 & Trang 19: Cập nhật mô tả xác minh NTD từ `"simple CCCD verification"` sang `"multi-type manual recruiter verification (INDIVIDUAL / HOUSEHOLD_STORE / ENTERPRISE)"`. |
| **4** | **SDD (`Report 4.pdf`)**<br>**Trang 41, 42, 44**<br>Mục `II.1.1`, `II.1.2`, `II.1.4` | **Class Diagram (1.1)**, **Apply for a Job Sequence (1.2)** & **Confirm or Decline Offer Sequence (1.4)** | - **Phạm vi:** Phân hệ **Job Seeker Application & Offer Confirmation (Hồ Minh Khánh)** phối hợp với Recruiter.<br>- **Cần sửa trên hình:**<br>  1) Trang 41 (Class Diagram 1.1): Thêm `JobsController` gọi `SendJobOfferHandler` (tách biệt với `ApplicationsController` gọi `ApplyForShiftHandler` và `OffersController` gọi `RespondToJobOfferHandler`).<br>  2) Trang 44 (Sequence 1.4): Bước Confirm bổ sung kiểm tra `job.Status == OPEN` (`3035`) và `impactVersion` (SHA-256 hash). |
| **5** | **SDD (`Report 4.pdf`)**<br>**Trang 45, 46, 47, 48**<br>Mục `II.2.1` – `II.2.4` | **Posting Package Payment and Quota Management — Class & Sequence Diagrams** | - **Phạm vi:** Phân hệ **Packages & PayOS Payment (`UC-59`, `UC-60`)**.<br>- **Nếu muốn khớp tuyệt đối tên class trong code C#:** Đổi `CreatePackagePurchaseHandler` $\rightarrow$ `PurchasePackageHandler`; `ProcessPaymentWebhookHandler` $\rightarrow$ `ProcessWebhookHandler`; `PublishJobHandler` $\rightarrow$ `CreateJobPostingHandler` / `DeductPostingQuotaHandler`; `PayOSClientAdapter` $\rightarrow$ `PayOSPaymentGateway`. |

---

## Yêu cầu kỹ năng của tin tuyển dụng (Đã đồng bộ)

- **SRS §3.2.19 & §3.3:** Bỏ bảng `job_required_skills` và quan hệ kỹ năng cứng của tin; giữ quy tắc kỹ năng hồ sơ sinh viên (`skills`, `jobseeker_skills`).
- **SRS UC-53, UC-54 và màn hình đăng tin:** Dùng trường văn bản tự do `jobs.requirements` (*"Yêu cầu đối với sinh viên"*, tối đa 2000 ký tự) cho kỹ năng và các điều kiện công khai. Giữ UC-50 (`job_candidate_criteria`) cho bộ tiêu chí sàng lọc AI.
- **Public API:** Chi tiết công khai hiển thị `requirements` khi có nội dung và trả `requiredSkills: []` để tương thích ngược với client cũ.
