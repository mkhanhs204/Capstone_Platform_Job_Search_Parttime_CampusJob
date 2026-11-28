# BÁO CÁO RÀ SOÁT CÁC SƠ ĐỒ SWIMLANE TRONG SRS SO VỚI MÃ NGUỒN HIỆN TẠI

- **Dự án**: CampusJob System (CJS) — SEP490_G50
- **Ngày rà soát**: 24/11/2026
- **Tài liệu nguồn (Google Docs)**:
  - Tab chính `Report 3 - SRS (t.0)` — Mục `I.2 Main Business Flow`: https://docs.google.com/document/d/1HJv1rqKBgbHrlrn8Px4MevBu7roc5zU5nzY3OcyjIf0/edit?tab=t.0
  - Tab nháp `Flow (t.wdmx733gks6a)`: https://docs.google.com/document/d/1HJv1rqKBgbHrlrn8Px4MevBu7roc5zU5nzY3OcyjIf0/edit?tab=t.wdmx733gks6a
  - Tab `Mô tả BF5 (t.pjzz8rruwd1u)`: đối chiếu đồng bộ đặc tả BF-05
- **Phạm vi đối chiếu**: Toàn bộ 6 sơ đồ Swimlane (`BF-01`, `BF-02`, `BF-03`, `BF-04 [2 ảnh]`, `BF-05`) cùng 1 bản nháp ở tab `Flow` đối chiếu trực tiếp với mã nguồn thực tế của `CampusJob_Backend`, `CampusJob_FrontEnd_Web` và `CampusJob_MobileApp`.

---

## 1. Bảng Tổng Hợp Mức Độ Khớp & Mức Độ Ưu Tiên Sửa

| Mã luồng | Tên sơ đồ trong SRS | Object ID ảnh (`t.0`) | Mức độ khớp | Mức độ ưu tiên sửa | Tóm tắt sai lệch chính |
|---|---|---|---:|---|---|
| **BF-01** | Job Seeker Self-Service (Revised) | `kix.dgwztndisscp` | Trung bình | **Trung bình – Cao** | Lệch Trigger (*creates account* vs bắt đầu từ *profile*), sai đối tượng nhận thông báo khi rút đơn (thực tế báo cho Recruiter), thiếu nhánh AI Screening & Offer 12h. |
| **BF-02** | Recruiter Recruitment Lifecycle | `kix.iwyg15g1ins4` | Khá tốt | **Trung bình** | Thiếu check sức chứa `BR-17`, thiếu tự động hoàn thành sau **72 giờ**, chưa phản ánh `ProjectDeadline`, nhánh `No` ép sang `REJECTED`. |
| **BF-03** | Posting Package and Payment | `kix.k3oa3s1p5gnz` | Trung bình | **Cao** | **Sai thứ tự bảo mật** (`Payment Successful?` trước `Verify HMAC`), thiếu **Idempotency (`provider_event_id`)**, sai nhánh thiếu tiền/đơn đã hủy, typo **`RECUITER`**. |
| **BF-04 (1)** | Job Content Moderation | `kix.sn52pypsznqm` | **Lệch nặng** | **Nghiêm trọng (Sửa gấp)** | **Đặt sai lane** (`Display Validation Errors` nằm ở lane AI), **hardcode `>= 85%`** trong khi code dùng luật động & không auto-reject, **thiếu `CHANGES_REQUESTED`**, sai quy tắc cho sửa tin `REJECTED`. |
| **BF-04 (2)** | Violation Report Handling | `kix.j1d63absnrrp` | Khá tốt | **Thấp – Trung bình** | Thiếu thông báo gửi cho **chủ sở hữu nội dung vi phạm**, thiếu trạng thái `IN_REVIEW`, nhánh validate lý do từ chối không bắt buộc trong code. |
| **BF-05** | Availability-Based Matching | `kix.vui6gtzh2eeg` | **Lệch nặng nhất** | **Nghiêm trọng (Sửa gấp)** | **Đảo ngược màu Legend**, đặt `Show no suitable job shifts` **sai lane**, **chỉ vẽ 3 trọng số `D, S, C`** (thiếu `W_schedule` & tái chuẩn hóa động), thiếu `RecurringParttime`, `ProjectDeadline`, `Remote`, sai nhánh chặn khi thiếu Preferences. |

---

## 2. Chi Tiết Phát Hiện Theo Từng Sơ Đồ Swimlane

### 2.1. BF-01 — Job Seeker Self-Service (Revised)
- **Ảnh trong SRS**: `kix.dgwztndisscp` (Mục `I.2.1`)
- **Điểm khớp với code**:
  - Nộp đơn tạo bản ghi `PENDING` kèm chụp `cv_snapshot_url`.
  - Hỗ trợ rút đơn khi đang ở trạng thái `PENDING` kèm bước xác nhận `Confirm withdrawal?`.
- **Các điểm sai lệch / cần chỉnh sửa**:
  1. **[Lệch văn bản vs sơ đồ] Trigger không khớp điểm Start**:
     - Text mô tả phía trên ghi: `Trigger: Candidate creates an account.`
     - Tuy nhiên sơ đồ bắt đầu trực tiếp từ `Review / update profile and CV`, bỏ qua hoàn toàn Đăng ký, xác thực OTP 6 số và Đăng nhập.
     - *Đề xuất*: Đổi Trigger thành *"Authenticated Job Seeker accesses profile/job discovery to apply for an open job"* (hoặc bổ sung cụm Auth ở đầu luồng).
  2. **[Sai logic code] Sai đối tượng nhận thông báo khi rút đơn**:
     - Sơ đồ ghi: `Update status to Withdrawn and notify user`.
     - Source code (`CampusJob_Backend/src/CampusJob.Application/Features/Applications/Commands/WithdrawApplication/WithdrawApplicationHandler.cs`, dòng 51–68): Hệ thống gửi thông báo `APPLICATION_WITHDRAWN` (*"Ứng viên đã rút đơn"*) tới **Recruiter** (`RecipientUserId = recruiterId`) thông qua `notification` + `notification_outbox`.
     - *Đề xuất*: Đổi nhãn thành `Update status to WITHDRAWN & notify Recruiter` (kèm hiển thị kết quả cho Seeker).
  3. **[Lỗi đặt Lane & luồng điều hướng] Decision `Job Seeker want to withdraw?`**:
     - Decision này đang đặt trong lane `CAMPUSJOB SYSTEM` (lẽ ra thuộc quyền quyết định của `JOB SEEKER`), và nhánh `No -> End` ngay sau `Create PENDING application` làm luồng theo dõi tiến độ bị gãy.
     - *Đề xuất*: Chuyển `Open application tracking` sang ngay sau khi nộp đơn thành công; đưa quyết định rút đơn lên lane `JOB SEEKER`.
  4. **[Thiếu nghiệp vụ hiện tại] Chưa thể hiện AI Screening & 3 loại hình công việc**:
     - Khi nộp đơn (`Create PENDING application`), hệ thống hỗ trợ chọn **SpecificShift / RecurringParttime / ProjectDeadline**, đồng thời nếu tin có tiêu chí AI thì tự động đẩy tác vụ vào hàng đợi `ai_screening_tasks`.
  5. **[Thiếu kết nối liên luồng] Chưa có nhánh phản hồi Job Offer (12h)**:
     - Sơ đồ nhảy từ `Retrieve latest application status` sang `Outcome available? -> View recruitment outcome`, thiếu nhánh khi trạng thái là `OFFERED` (xem tác động trùng lịch và Confirm/Decline trong 12 giờ — giao điểm với BF-02).

---

### 2.2. BF-02 — Recruiter Recruitment Lifecycle
- **Ảnh trong SRS**: `kix.iwyg15g1ins4` (Mục `I.2.2`)
- **Điểm khớp với code**:
  - Quy trình gửi Offer có thời hạn **12 giờ** và giữ chỗ (`Reserve Shift Capacity`).
  - Xử lý từ chối / hết hạn 12 giờ (`DECLINED` / `OFFER_EXPIRED`) và giải phóng suất trống.
  - Quy tắc giải quyết trùng lịch khi chốt Offer (`OfferImpactCalculator.cs`, dòng 36–38): đơn `PENDING` trùng lịch chuyển thành `WITHDRAWN`, lời mời `OFFERED` trùng lịch chuyển thành `CANCELLED_CONFLICT`.
- **Các điểm sai lệch / thiếu cần bổ sung**:
  1. **[Thiếu quy tắc nghiệp vụ `BR-17`] Không có bước kiểm tra sức chứa trước khi gửi Offer**:
     - Nhánh `Send Offer to Candidate? -> Yes` đi thẳng vào `Set Status to OFFERED`.
     - Source code (`SendJobOfferHandler`): Kiểm tra nguyên tử trong transaction (`SELECT ... FOR UPDATE`) điều kiện `Confirmed + ActiveOffered < Vacancies`; nếu hết suất sẽ chặn `409 Conflict`.
  2. **[Sai logic nhánh `No`] Không gửi Offer không đồng nghĩa ép sang `REJECTED`**:
     - Trong sơ đồ, `Send Offer to Candidate? -> No` đi thẳng sang `Set Status to REJECTED & Notify Candidate`.
     - Thực tế NTD có 3 lựa chọn trên đơn `PENDING`: (1) Gửi Offer, (2) Từ chối (`REJECTED`), hoặc (3) **Giữ `PENDING` để xem xét thêm**.
  3. **[Thiếu nghiệp vụ Worker] Chưa có cửa sổ 72 giờ & tự động hoàn thành (`AUTO_COMPLETED_AFTER_72H`)**:
     - Source code (`ConfirmJobCompletionHandler.cs`, dòng 73–100 & `JobExpirationWorker`): NTD chỉ có thể xác nhận `COMPLETED` hoặc `NO_SHOW` trong cửa sổ **72 giờ** sau khi kết thúc ca / quá hạn chót dự án. Nếu quá 72 giờ không thao tác, hệ thống tự động chuyển đơn sang `COMPLETED` (`AUTO_COMPLETED_AFTER_72H`) để bảo vệ quyền lợi sinh viên.
  4. **[Thiếu phân nhánh theo `JobType`] `ProjectDeadline` không có bước điểm danh ca (`Attendance`)**:
     - Hộp `Check Candidate Attendance -> Did the Candidate Show Up?` chỉ áp dụng cho `SpecificShift` / `RecurringParttime`.
     - Với `ProjectDeadline`: NTD nghiệm thu bàn giao dự án bất kỳ lúc nào trước `Deadline + 72h`, và nút *"Báo không bàn giao"* chỉ mở sau khi qua hạn chót dự án (trong vòng 72 giờ).
  5. **[Thiếu điểm nhấn bảo mật & AI]**:
     - Chưa thể hiện **mở khóa thông tin liên hệ** (Email/SĐT của sinh viên bị che trước khi `CONFIRMED`, chỉ hiển thị đầy đủ sau khi `CONFIRMED`).
     - Chưa thể hiện quy tắc chịu lỗi `BR-28`: nếu AI Screening lỗi (`FAILED`), đơn vẫn giữ nguyên `PENDING` để NTD tự xem xét.
  6. **[Dọn rác tài liệu] Bản nháp lỗi ở tab `Flow` (`t.wdmx733gks6a`)**:
     - Ảnh `kix.xhymtg80re49` trong tab `Flow` là bản nháp BF-02 cũ chứa **1 hộp chưa điền tên ghi chữ `"Process"`** và **lỗi chính tả tên lane `"Job JOB SEEKER"`**. Cần xóa tab hoặc ghi rõ là bản nháp cũ để tránh nhầm lẫn.

---

### 2.3. BF-03 — Posting Package and Payment
- **Ảnh trong SRS**: `kix.k3oa3s1p5gnz` (Mục `I.2.3`)
- **Điểm khớp với code**:
  - Đủ 4 lane (`Recruiter`, `CampusJob System`, `PayOS`, `Email Service`).
  - Khớp với `ProcessWebhookHandler.cs` (dòng 202–209): hệ thống có gọi `TrySendPaymentBillEmailAsync` để gửi email hóa đơn thanh toán sau khi cộng quota thành công.
- **Các điểm sai lệch & lỗi trình bày cần sửa**:
  1. **[Sai thứ tự bảo mật nghiêm trọng] Kiểm tra `Payment Successful?` trước khi xác thực chữ ký Webhook**:
     - Sơ đồ vẽ: `Send Payment Result to System` → `Payment Successful?` → (Yes) → `Verify Payment Information`.
     - Source code (`ProcessWebhookHandler.cs`, dòng 45–53): Hệ thống **bắt buộc xác thực chữ ký `HMAC-SHA256` trước tiên** (`VerifyWebhookDataAsync`). Nếu sai chữ ký sẽ lập tức từ chối (`InvalidPaymentWebhookSignature`) và ghi log cảnh báo trước khi xử lý bất kỳ trạng thái nào.
  2. **[Thiếu cơ chế chống cộng trùng `BR-06`] Không có bước kiểm tra Idempotency**:
     - Source code (`ProcessWebhookHandler.cs`, dòng 62–77): Kiểm tra trùng `provider_event_id` trong bảng `payment_events` (`existingEvent.Processed == true`) và kiểm tra `purchase.Status == PaymentStatus.Paid`. Nếu là webhook lặp lại do PayOS retry, hệ thống bỏ qua (`PAYMENT_WEBHOOK_DUPLICATE`) và trả thành công mà **không cộng quota lần 2**.
  3. **[Sai nhánh ngoại lệ] Xử lý thanh toán thiếu tiền (`AmountMismatch`) và thanh toán sau khi đơn đã hủy (`Cancelled`)**:
     - Sơ đồ nối `Payment Valid? -> No` sang `Update Purchase Status to FAILED / CANCELLED`.
     - Source code (`ProcessWebhookHandler.cs`, dòng 80–126): Nếu `purchase.Status == Cancelled` hoặc `AmountPaid < PricePaid`, hệ thống **KHÔNG** ghi đè trạng thái sang `FAILED`, mà lưu bản ghi `payment_events` với `Processed = false` và trả thất bại để **đối soát thủ công (manual reconciliation)**.
  4. **[Thiếu 2 thao tác phía Recruiter]**:
     - Recruiter có thể chủ động **Hủy đơn đang chờ** (`POST /api/payments/{orderCode}/cancel`, kèm hộp thoại xác nhận trên cả Web và Mobile) và **Kiểm tra trạng thái thanh toán thủ công** (`GET /api/payments/{orderCode}/status`).
  5. **[Lỗi chính tả trên sơ đồ]**:
     - Trên khung Legend ghi sai **`RECUITER`** → cần sửa lại thành **`RECRUITER`**.

---

### 2.4. BF-04 (Phần 1) — Job Content Moderation *(Lệch nặng — Ưu tiên sửa gấp)*
- **Ảnh trong SRS**: `kix.sn52pypsznqm` (Mục `I.2.4`)
- **Các điểm sai lệch nghiêm trọng so với code**:
  1. **[Lỗi vẽ sai Swimlane] Hộp `Display Validation Errors` đặt nhầm trong lane `AI Moderation Service`**:
     - `Display Validation Errors` là xử lý kiểm tra đầu vào của **`CAMPUSJOB SYSTEM`** (trước khi gọi AI), không thể nằm ở lane màu tím của `AI Moderation Service`.
  2. **[Sai hoàn toàn logic AI] Hardcode ngưỡng `Is the Violation Score >= 85%?` và nhánh `Yes` bị cụt**:
     - Sơ đồ vẽ: `Does the Job Post Meet Moderation Criteria? -> No -> Is the Violation Score >= 85%? -> Yes` đi thẳng lên `Receive Moderation Notification` (thậm chí thiếu bước cập nhật trạng thái `REJECTED` và lưu lịch sử kiểm duyệt!).
     - Source code (`CampusJob_Backend/src/CampusJob.Application/Features/Jobs/JobAiModeration.cs`, dòng 32–64):
       - Không hardcode `85%`; hệ thống nạp các **`moderation_rules` đang bật** (`RuleScope == Job || All`) với `confidence_threshold` do Admin cấu hình động.
       - Khi AI phát hiện vi phạm (`analysis.Findings.Count > 0`), hệ thống **luôn** đặt `AiModerationStatus = FLAGGED` và `ManagerModerationStatus = PENDING` để đẩy sang Manager duyệt thủ công (nếu khớp luật có `ModerationAction == Hide` thì bật thêm `IsHidden = true`). **AI không tự động `REJECTED` tin tuyển dụng**.
       - Nếu AI Service gặp sự cố (`analysis.Status != Success`), hệ thống ném `AiModerationUnavailable` thay vì duyệt/từ chối sai.
  3. **[Thiếu trạng thái `CHANGES_REQUESTED` & sai quy tắc sửa tin bị `REJECTED`]**:
     - Sơ đồ chỉ cho Manager 2 lựa chọn (`Approve` / `Reject`), sau đó nhánh `Reject` lại cho NTD vòng lên `Revise Job Post -> Resubmit for Moderation`.
     - Source code (`JobManagerModerationStatus.cs` & `UpdateJobPostingHandler.cs`, dòng 80–111):
       - Manager có **3 quyết định**: `APPROVED`, **`CHANGES_REQUESTED`** (Yêu cầu chỉnh sửa), và `REJECTED` (Từ chối vĩnh viễn).
       - Tin đã bị **`REJECTED` bị khóa chỉnh sửa hoàn toàn** (`JobStatusNotEditable`).
       - Chỉ tin ở trạng thái **`CHANGES_REQUESTED`** mới được NTD chỉnh sửa và gửi duyệt lại (và nếu tin đã có ứng viên nộp đơn, hệ thống khóa các điều khoản cốt lõi như lương/ca làm/địa điểm qua `EnsureAppliedJobCoreTermsUnchanged`).
  4. **[Thiếu nhánh lưu bản nháp `DRAFT`]**:
     - Tin lưu nháp (`publishNow = false`) không chạy AI Moderation; chỉ khi xuất bản (`publishNow = true`) mới trừ quota và đưa qua luồng kiểm duyệt.

---

### 2.5. BF-04 (Phần 2) — Violation Report Handling
- **Ảnh trong SRS**: `kix.j1d63absnrrp` (Mục `I.2.4`)
- **Điểm khớp với code**:
  - Rất khớp ở các bước: User chọn đối tượng (`USER`, `JOB`, `APPLICATION`, `REVIEW`, `POST`, `COMMENT`) → nhập lý do → lưu `Report` (`PENDING`) → Manager xem xét → đặt `ACCEPTED / RESOLVED` hoặc `REJECTED` → ghi `moderation_actions` và gửi thông báo realtime.
- **Các điểm cần bổ sung / hiệu chỉnh**:
  1. **[Thiếu người nhận thông báo] Chưa vẽ nhánh thông báo cho Chủ sở hữu nội dung vi phạm**:
     - Sơ đồ chỉ có hộp `Notify Reporting User of Outcome`.
     - Source code (`CampusJob_Backend/src/CampusJob.Infrastructure/Persistence/Repositories/ReportRepository.cs`, dòng 172–219): Khi xử lý báo cáo vi phạm, hệ thống tạo và gửi thông báo realtime cho **cả 2 phía**: (1) Người gửi báo cáo (`ReporterId`) và (2) **Chủ sở hữu nội dung bị áp dụng chế tài (`targetOwnerId`)** kèm biện pháp xử lý và căn cứ vi phạm.
  2. **[Thiếu trạng thái `IN_REVIEW`]**:
     - `ReportStatus` enum (`ReportStatus.cs`) gồm 5 trạng thái: `PENDING`, `IN_REVIEW`, `ACCEPTED`, `REJECTED`, `RESOLVED`. Sơ đồ nên ghi nhận trạng thái `IN_REVIEW` khi Manager đang thụ lý.
  3. **[Lệch nhẹ validation] Nhánh `Is Rejection Reason Valid? -> Display Validation Error`**:
     - Trong `UpdateReportStatusValidator.cs` (dòng 8–14), Backend hiện chỉ validate `ReportStatus` hợp lệ; lý do từ chối (`Reason`) là tùy chọn (nếu để trống hệ thống dùng câu giải thích mặc định *"Nội dung được xác định phù hợp tiêu chuẩn cộng đồng"*). Nếu muốn giữ nhánh validation bắt buộc trên sơ đồ thì cần đồng bộ thêm rule bắt buộc nhập lý do trên UI/Validator, hoặc bỏ nhánh validation lỗi khỏi sơ đồ cho khớp code.

---

### 2.6. BF-05 — Availability-Based Matching *(Lệch nặng nhất — Ưu tiên sửa gấp)*
- **Ảnh trong SRS**: `kix.vui6gtzh2eeg` (Mục `I.2.5`)
- **Mâu thuẫn nội bộ ngay trong chính SRS**: Đoạn text `End condition` ngay phía trên ảnh ghi đúng là *"Eligible jobs across 3 Job Types (SpecificShift, RecurringParttime, ProjectDeadline) and Remote jobs are ranked..."*, nhưng hình ảnh bên dưới vẫn là sơ đồ thế hệ cũ.
- **Các điểm sai lệch nghiêm trọng cần vẽ lại**:
  1. **[Lỗi vẽ sơ đồ nghiêm trọng — 3 lỗi hiển thị]**:
     - **Đảo ngược màu Legend**: Khung chú thích ghi xanh nhạt = `CAMPUSJOB SYSTEM`, xanh đậm = `JOB SEEKER`; nhưng trong hình vẽ thực tế lane `JOB SEEKER` lại dùng hộp xanh nhạt còn lane `CAMPUSJOB SYSTEM` dùng hộp xanh đậm.
     - **Đặt sai Swimlane**: Hộp `Show no suitable job shifts` là hành động hiển thị của hệ thống nhưng lại đặt nằm trong lane `JOB SEEKER`.
     - **Mũi tên `Retry` sai logic**: `Retry` nối thẳng sang `Matching data valid?` mà bỏ qua hộp `Load schedule, location and preferences` (không tải lại dữ liệu mới sau khi người dùng sửa).
  2. **[Sai công thức chấm điểm] Chỉ vẽ 3 chiều `Normalize D, S, C (0 to 1)` — thiếu chiều `Schedule` & Dynamic Weight Re-normalization**:
     - Source code (`MatchingCoordinator.cs`, dòng 94–98 & 226–247):
       - Tính điểm theo **4 trọng số** (`W_distance`, `W_salary`, `W_category`, `W_schedule`), thang `0.0 – 3.0`.
       - Áp dụng **Dynamic Weight Re-normalization**: tự đặt `W_distance_eff = 0` khi `IsRemote = true` hoặc thiếu tọa độ `(0,0)`; `W_schedule_eff = 0` khi `JobType == ProjectDeadline`; `W_salary_eff = 0` khi `ExpectedSalaryMin == null` — tính lại mẫu số để không làm méo điểm.
  3. **[Thiếu 2 JobType, Remote & Spatial Bounding Box]**:
     - Sơ đồ chỉ nhắc `job shifts` (`SpecificShift`), thiếu hẳn phân nhánh xử lý cho **3 Job Types** và **Remote**:
       - `SpecificShift`: lọc từng `job_time_slots` còn chỗ và không trùng lịch.
       - `RecurringParttime`: lọc từng `job_recurring_shifts` còn chỗ và không trùng lịch.
       - `ProjectDeadline`: bỏ qua kiểm tra lịch rảnh tuần (`availabilityRatio = 1.0`), loại các dự án sinh viên đã có đơn hoạt động (`activeAppliedProjectJobIds`).
       - `IsRemote = true`: bỏ qua bộ lọc bán kính tối đa và tách riêng tập truy vấn Remote trong SQL (`JobRepository.cs`, dòng 331–355) kết hợp **MySQL Spatial Bounding Box (`SRID 4326`)** cho tin onsite.
  4. **[Sai hành vi khi thiếu Preferences/Location]**:
     - Sơ đồ vẽ `Matching data valid? -> No -> Complete missing matching information` (chặn luồng).
     - Source code (`MatchingCoordinator.cs`, dòng 89–98): Hệ thống **không chặn lỗi** khi sinh viên chưa cấu hình Preferences hay tọa độ, mà tự fallback về cấu hình mặc định an toàn (`maxDistanceKm = 10 km`, 4 trọng số `= 1.0`, tọa độ mặc định Hà Nội `21.0285, 105.8542`).
  5. **[Thiếu đầy đủ 3 nguồn kiểm tra lịch]**:
     - Hộp `Check busy schedule and overnight shifts` chưa nêu rõ code đối chiếu đủ **3 nguồn**: (1) Lịch tuần `jobseeker_schedules` / `jobseeker_busy_slots` (có ca qua đêm `22:00–06:00`), (2) Lịch nghỉ đột xuất `jobseeker_specific_busy_dates`, và (3) Các ca/lịch đã chốt `CONFIRMED` (`confirmedApps`).
  6. **[Đồng bộ tab phụ] Tab `Mô tả BF5` (`t.pjzz8rruwd1u`)**:
     - Tab này hiện vẫn mô tả bản thiết kế cũ (3 trọng số `D, S, C` + chặn khi thiếu dữ liệu). Cần cập nhật hoặc gỡ bỏ khỏi bản nộp chính thức để không mâu thuẫn với mục `I.2.5`.

---

## 3. Khuyến Nghị Bổ Sung Trước Khi Nộp & Bảo Vệ

1. **Vẽ lại ưu tiên số 1 (trước khi chốt bản nộp SRS)**:
   - **BF-05** (`Availability-Based Matching`): sửa Legend + Lane, cập nhật đủ **4 trọng số + Dynamic Weight Re-normalization**, **3 Job Types + Remote**, **Spatial Index `SRID 4326`**, 3 nguồn lịch, và fallback mặc định thay vì chặn lỗi.
   - **BF-04 (1)** (`Job Content Moderation`): chuyển `Display Validation Errors` về lane System, bỏ mốc cứng `>= 85%` sang cơ chế `moderation_rules` động (`FLAGGED / PENDING`), bổ sung nhánh `CHANGES_REQUESTED` cho phép sửa & gửi duyệt lại và khóa sửa tin `REJECTED`.
2. **Hiệu chỉnh ưu tiên số 2 (chống bị Hội đồng bắt lỗi kỹ thuật)**:
   - **BF-03**: đảo `Verify HMAC-SHA256 Signature` lên đầu, thêm nhánh `Idempotency (Duplicate provider_event_id)`, sửa nhánh `Amount mismatch / Cancelled` thành đối soát thủ công, sửa typo `RECUITER` → `RECRUITER`.
   - **BF-01**: chỉnh Trigger cho khớp hình, đổi `notify user` → `notify Recruiter` khi rút đơn, chuyển `Job Seeker want to withdraw?` lên đúng lane.
   - **BF-02**: thêm check `Vacancies (BR-17)`, nhánh giữ `PENDING`, cửa sổ & auto-complete **72 giờ**, phân biệt `ProjectDeadline`, và xóa/đánh dấu bỏ bản nháp lỗi ở tab `Flow`.
3. **Cân nhắc bổ sung BF-06 (Tùy chọn nâng điểm tài liệu)**:
   - Thêm sơ đồ Swimlane cho luồng **Recruiter Verification 3-tier (`UC-93`, `UC-94`)** (`Recruiter` → `CampusJob System` → `Manager`) với các trạng thái `UNVERIFIED` → `PENDING_REVIEW` → `VERIFIED` / `CHANGES_REQUESTED` / `REJECTED` / `REVOKED` để đồng bộ với tính năng nổi bật hiện có trong hệ thống.
