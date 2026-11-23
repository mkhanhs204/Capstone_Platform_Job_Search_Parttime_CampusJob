# Optional UX & Business Rule Improvements

Tài liệu ghi nhận các đề xuất cải tiến tùy chọn về UI/UX và nghiệp vụ (chưa bắt buộc triển khai ngay, cần chốt phạm vi với nhóm trước khi thay đổi hành vi hiện tại).

---

## 1. Recruiter — Cho phép sửa giờ/ngày lịch làm việc khi chỉ còn đơn đã rút hoặc từ chối

- **Trạng thái hiện tại:**
  - `UpdateJobPostingHandler` và `JobRepository.ValidateShiftChangesForUpdateAsync` hiện chặn sửa ngày/giờ/thứ (`AppliedShiftTimeCannotBeChanged`) và chặn xóa (`AppliedShiftCannotBeDeleted`) ngay khi ca hoặc nhóm ca có **bất kỳ** bản ghi `Application` nào (kể cả `Withdrawn`, `Rejected`, `Declined`, `Expired`, `CancelledConflict`).
- **Vấn đề UI/UX:**
  - Nếu một ứng viên nộp rồi rút đơn ngay (hoặc bị từ chối hết), Recruiter không thể sửa lại giờ làm bị nhập nhầm trên ca/nhóm ca đó dù hiện không có ứng viên nào đang giữ chỗ hoặc chờ duyệt.
- **Hướng cải tiến đề xuất:**
  - **Sửa ngày/giờ/thứ:** Chỉ chặn khi còn ít nhất 1 đơn ở trạng thái hoạt động (`Pending`, `Offered`, `Confirmed`, `Completed`).
  - **Xóa hẳn dòng ca/nhóm ca:** Vẫn **giữ chặn** khi còn bất kỳ `Application` nào trỏ khóa ngoại tới để tránh lỗi Foreign Key MySQL và giữ nguyên lịch sử đơn.
- **Lưu ý / Rủi ro cần chốt với nhóm:**
  - `applications` đang tham chiếu trực tiếp tới `job_time_slots` / `job_recurring_shifts` (không snapshot giờ ca). Nếu cho sửa giờ khi đã có đơn `Withdrawn`/`Rejected`, màn hình chi tiết đơn cũ của Seeker sẽ hiển thị theo giờ mới sửa.
  - Cần cập nhật lại các unit/integration test đang kỳ vọng chặn sửa khi có đơn đã rút.

---

## 2. Recruiter — Nghiệm thu / Hoàn thành sớm cho `RecurringParttime` *(Đã chốt hướng triển khai)*

- **Quyết định:**
  - Cho phép Recruiter bấm `Completed` cho `RecurringParttime` sau khi **buổi làm đầu tiên kết thúc** (`GetShiftEndUtc(workDates.First, StartTime, EndTime)`), thay vì bắt đợi tới buổi cuối cùng.
  - **Có** áp dụng auto-complete 72 giờ cho cả 3 loại (`SpecificShift` từ kết thúc ca, `RecurringParttime` từ kết thúc buổi cuối cùng, `ProjectDeadline` từ `job.Deadline`).
  - Khi `Completed`, ghế tuyển dụng vẫn được tính là đã sử dụng (`Confirmed + Completed`), còn lịch `Confirmed` tương lai của ứng viên được giải phóng.

---

## 3. Recruiter & Seeker — Xử lý dự án (`ProjectDeadline`) không bàn giao sau `Confirmed` *(Đã triển khai 23/11/2026 — Hướng A)*

- **Quyết định & Triển khai:**
  - Mở `POST /api/jobs/{jobId}/applications/{applicationId}/no-show` (`ReportCandidateNoShowHandler`) cho `ProjectDeadline` trong cửa sổ **`job.Deadline` → `job.Deadline + 72 giờ`** (khớp tuyệt đối với `ConfirmJobCompletionHandler` và `ApplicationAutoCompletionPolicy`, ngăn auto-complete oan khi ứng viên bùng dự án).
  - Giữ nguyên enum `ApplicationStatus.NoShow` (0 migration DB, tương thích ngược 100% với Seeker/Analytics/Outbox); gửi thông báo *"Ghi nhận không bàn giao dự án"* kèm `jobType = "ProjectDeadline"` trong Outbox payload.
  - Web & Mobile hiển thị theo ngữ cảnh **`"Báo không bàn giao"`** / badge **`"Không bàn giao"`** cho `ProjectDeadline`, và **`"Vắng mặt / Không bàn giao"`** ở bộ lọc chung + chỉ số uy tín.

---

## 4. Recruiter — Khóa sửa tin có ứng viên, Giới hạn 60 ngày, Đổi `JobType` ở `Draft` & Tối ưu UI/UX `JobDetail` *(Đã triển khai)*

- **Nghiệp vụ & Chống lách Quota:**
  - Khóa chỉnh sửa toàn bộ tin `Open` đã có ứng viên (`4020` — `AppliedJobCannotBeModified`), trừ ngoại lệ `ManagerModerationStatus == ChangesRequested`.
  - Khi `Open` + có ứng viên + `ChangesRequested`: khóa cứng các trường điều kiện cốt lõi (`4023` — `AppliedJobCoreTermsCannotBeModified`), chỉ cho phép sửa `Title`, `Description`, `Requirements`, và tự động gửi thông báo `JOB_POSTING_UPDATED` qua `INotificationOutboxRepository` cho ứng viên `Pending`/`Offered`/`Confirmed` khi nội dung text thay đổi.
  - Giới hạn vòng đời tin tối đa **`60 ngày`** (`MaxJobLifetimeDays = 60`) tính từ `CreatedAtUtc` / `UtcNow`, ngăn lạm dụng gia hạn vô hạn để né quota.
  - Cho phép đổi `JobType` khi tin còn ở trạng thái `Draft` ở cả Backend (`UpdateJobPostingValidator`, `UpdateJobPostingHandler`), Web (`JobForm.tsx`) và Flutter Mobile (`recruiter_create_job_screen.dart`).
- **UI/UX & Bản đồ (`JobDetail.tsx`, `JobForm.tsx`, `recruiter.tsx`, `JobLocationMap.tsx`, `CandidateActionModals.tsx`):**
  - Cố định cụm nút action ở `RecruiterShell` header (`h-9` đồng bộ), giữ cụm pill `Trang chủ / Tìm việc / Cộng đồng` trên 1 dòng khi breadcrumb dài (ẩn gọn ở độ rộng tablet `< xl`), nút khóa rõ ràng khi đã có ứng viên, gộp banner chế độ sửa giới hạn + hộp nhắc khóa Tab 2 trên `JobForm.tsx`, Skeleton loading, 4 KPI cards có Progress bar & đếm ngược hạn nộp, banner gọn `Đang tạm ẩn`, Live Pulse Dot, và modal `📍 Xem vị trí` dùng `JobLocationMap` với prop `hideFooterActions` (giữ nguyên behavior cho Seeker).
  - Tách [`CandidateActionModals.tsx`](file:///c:/SEP490_G50_CJOB/Git/campusjob/CampusJob_FrontEnd_Web/src/components/CandidateActionModals.tsx) (`CandidateCompleteConfirmModal`, `CandidateNoShowModal`) dùng chung cho `Candidates.tsx` và `CandidateDetail.tsx`: giữ `Offer`/`Reject` dạng Panel inline để duyệt nhanh, chuyển `Hoàn thành` & `Báo vắng mặt` sang Modal đồng bộ (kèm hộp cảnh báo uy tín & 3 chip gợi ý lý do nhanh cho No-show, và thống nhất nhãn nút `Xác nhận hoàn thành` / `Xác nhận hoàn thành công việc`).

---

## 5. Recruiter — Siết Guard Vòng Đời Tin, Bảo Mật Liên Hệ & Việt Hóa Thông Báo Lỗi (20/11/2026) *(Đã triển khai)*

- **Backend:**
  - `UpdateJobPostingHandler`: chặn sửa tin bị `ManagerModerationStatus == Rejected` hoặc `AiModerationStatus == Rejected` (`4006` — `JobStatusNotEditable`).
  - `UpdateJobVisibilityHandler`: chỉ cho phép Ẩn/Hiện khi `Status == Open`, chưa hết hạn và không ở trạng thái `Pending` / `ChangesRequested`; cập nhật unit tests (`2014/2014` passed).
  - `JobPublicationRules.CanSendOffer` & `SendJobOfferHandler`: cho phép gửi Offer cho ứng viên `PENDING` đã nộp ngay cả khi tin đang tạm ẩn (`IsHidden = true`).
  - `ApplicationRepository`: chặn khớp `User.Email` khi tìm kiếm ứng viên ở trạng thái chưa mở liên hệ.
- **Web Frontend & Flutter Mobile:**
  - Web: sửa lọc kết hợp `Đang tuyển + Đang ẩn`, đếm tổng phân trang `totalCount`, ưu tiên badge `Đã đóng`, sửa `Dashboard.tsx` (`JobStatus.Open = 2`), sửa lấy SĐT/Email từ ca đã mở liên hệ trên nhóm ứng viên nhiều ca, bổ sung `errorMessages.ts` + đồng nhất `"Quản lý"`.
  - Mobile: tách `lib/core/network/api_error_messages.dart` đồng bộ bảng dịch lỗi BE, bật `flutter_localizations` (`vi_VN`) cho DatePicker/TimePicker, thêm lọc `Đang ẩn` & giữ filter sau thao tác, mở khóa `JobType` khi sửa `Draft`, global error handler trong `main.dart` (`88/88` tests passed).
  - System Test: cập nhật `Report-5.3_System Test_FR_v0.1s.xlsx` lên **47/47 Passed** (`DEF-REC-01..13`).

---

## 6. Recruiter — Tổng Kiểm Thử Cross-Stack (BE + Web + Mobile) & Đồng Bộ UI/UX Toàn Diện (22–23/11/2026) *(Đã triển khai)*

- **Backend:**
  - `RecruiterDashboardDto` & `AnalyticsRepository.RecruiterDashboard`: tách rõ `PendingApplicationsCount` (toàn thời gian) và `RangePendingApplicationsCount` (theo kỳ lọc `1d`/`7d`/`30d`), đồng nhất `activeOpenJobsQuery` cho cả `OpenJobsCount` và `RecentJobs`.
  - `JobRepository`: bổ sung `GetLatestModerationReasonAsync` và nâng cấp bộ lọc `JobStatus.Open`/`JobStatus.Expired` theo thời gian thực (`nowUtc`).
  - `GetRecruiterJobDetailHandler`: trả về `ModerationReason` cho tin `ChangesRequested`/`Rejected`/`Flagged`.
  - `GetJobCandidatesHandler`: khắc phục lỗi hấp thụ Boolean khi lọc đồng thời `OnlyRequiredCriteriaMatched` + `MatchMode = "OR"`.
  - `GetRecruiterCandidateDetailHandler`: bổ sung `Review.IsHidden` và khử trùng `ApplicationCriteriaResults` theo `CriterionId` (`EvaluatedAtUtc` mới nhất).
  - `GetCandidateHistoricalReviewsHandler` & `ReviewRepository`: nâng cấp phân trang tương thích ngược (`pageNumber`, `pageSize = 20`, tối đa `50`, `hasMore`).
- **Web Frontend (`CampusJob_FrontEnd_Web`):**
  - `Dashboard.tsx`: biểu đồ Donut dùng `rangePendingApplicationsCount`, gỡ mock fallback khi lỗi.
  - `JobDetail.tsx` & `JobForm.tsx`: hiển thị `moderationReason` cho AI `Flagged`/`Rejected` và Manager `ChangesRequested`/`Rejected`; gỡ link sửa chết trên tin `Rejected`.
  - `Jobs.tsx` & `Candidates.tsx`: tải nhiều trang vượt trần 50 bản ghi, chuẩn hóa nhãn `OLDEST`, khử trùng `advCount`, thanh AI đa ca, highlight tiêu chí bắt buộc.
  - `CandidateDetail.tsx`: cảnh báo `review.isHidden`, `handleReEvaluateAi` theo đúng trạng thái, auto-polling AI 5 giây, nút `"Xem thêm đánh giá"` theo `hasMore`.
- **Flutter Mobile (`CampusJob_MobileApp`):**
  - Đồng bộ 100% bảng màu & nhãn trạng thái (`status_badge.dart`), `RecruiterDashboardScreen` phân biệt rõ tồn đọng toàn thời gian vs theo kỳ lọc, `RecruiterJobsScreen` & `RecruiterCandidatesScreen` hỗ trợ phân trang `"Tải thêm"` + scoped state khi mở theo `initialJobId` + debounce tìm kiếm 350ms + tự làm mới khi chuyển tab (`MainNavScreen`).
  - `RecruiterCreateJobScreen`: 3 bước tinh gọn, validation theo trường chạm (`_touchedFields`), bản đồ Google Maps ↔ TrackAsia kèm tìm kiếm địa chỉ ngay trong sheet.
  - `RecruiterCandidateDetailScreen`: 4 tab đồng bộ Web (`Tổng quan`, `Đánh giá AI`, `Kinh nghiệm & CV`, `Lịch sử`), xem ảnh minh chứng kinh nghiệm toàn màn hình, BottomSheet lịch sử đánh giá phân trang, guard `isShiftFull` (phân biệt ca đủ người vs đang giữ chỗ), auto-polling AI 5 giây.
- **Bàn giao ngoài phạm vi (Out-of-scope — thuộc `minh-hieu2004`):**
  - Chặn báo cáo trùng lặp (`ReportRepository.cs` / `CreateReportHandler.cs`) thuộc module Reports không nằm trong phạm vi Recruiter (`Hoang1012`), ghi nhận để chủ module xử lý nếu cần.

---

## 7. Recruiter — Quản lý Bản nháp (`DELETE /api/jobs/{id}` & Giới hạn tối đa 10 bản nháp) *(Đã triển khai 23/11/2026)*

- **Backend:**
  - `JobPostingValidationRules.MaxDraftJobsPerRecruiter = 10`: chặn tạo bản nháp mới khi Recruiter đã có `>= 10` bản nháp (`4024` — `DraftJobLimitReached`); nút xuất bản ngay (`PublishNow = true`) không bị giới hạn này.
  - `DELETE /api/jobs/{id}` (`DeleteDraftJobPostingHandler`): xóa cứng bản nháp thuộc chủ sở hữu (`Status == Draft`, cascade xuống ca làm & tiêu chí AI); chặn xóa tin đã xuất bản/đóng/hết hạn (`4025` — `OnlyDraftJobCanBeDeleted`).
- **Web & Mobile:**
  - Bổ sung nút **"Xóa nháp"** + Modal / `AlertDialog` xác nhận trên Danh sách tin và Chi tiết tin khi tin ở trạng thái `DRAFT`, kèm dịch tiếng Việt mã `4024`/`4025`.
- **Ghi chú mở rộng (Future Work):** Tự động dọn bản nháp bỏ quên sau 30–60 ngày nếu bổ sung cột `updated_at` trên bảng `jobs`.
