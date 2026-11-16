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
  - **Có** áp dụng auto-complete 72 giờ cho `RecurringParttime` tính từ **mốc kết thúc buổi làm cuối cùng** (`GetRecurringShiftWindowUtc(recurring)?.EndUtc + 72h`), đồng bộ với `SpecificShift` (không áp dụng cho `ProjectDeadline`).
  - Khi `Completed`, ghế tuyển dụng vẫn được tính là đã sử dụng (`Confirmed + Completed`), còn lịch `Confirmed` tương lai của ứng viên được giải phóng.

---

## 3. Recruiter & Seeker — Hủy / Từ chối kết quả dự án (`ProjectDeadline`) sau `Confirmed`

- **Trạng thái hiện tại:**
  - `ReportCandidateNoShowHandler` chặn `ProjectDeadline` (`NoShowNotSupportedForProject`). Hiện chưa có trạng thái hoặc luồng riêng khi ứng viên đã `Confirmed` dự án nhưng không bàn giao sản phẩm hoặc sản phẩm không đạt.
- **Đề xuất:**
  - Nếu sản phẩm yêu cầu xử lý case này, cần thống nhất trạng thái chuyển tiếp mới cùng module `Applications`/`Offers` (Seeker) và `Reputation`.
