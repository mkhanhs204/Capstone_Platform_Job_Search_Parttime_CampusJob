# API Documentation

Tài liệu REST API và Webhooks:
- OpenAPI / Swagger Specification
- Webhooks PayOS
- SignalR Hubs (`/hubs/notifications`)
- Mã lỗi và định dạng phản hồi chuẩn (RFC 7807 Problem Details)
- [View all Ratings and Reviews cho Manager](Reviews_Implementation_Guide.md)
- [Bộ lọc Community Posts, Reports và Job Moderation](List_Filtering_Guide.md)
- [Manager/Admin Dashboards và Operational Analytics](Analytics_Implementation_Guide.md)
- [Hybrid Analytics Aggregator theo ngày Việt Nam (NS-15)](Hybrid_Analytics_Guide.md)
- [Backup database thủ công: cấu hình, worker MySQL và kiểm thử](Manual_Backup_Guide.md)

## Quy ước đầu vào Command / Query

Các module Community, Reports, Moderation (bao gồm Gemini), Reviews, Dashboards,
Analytics, System Logs và System Reports nhận trực tiếp kiểu đầu vào của Application:

- Thao tác ghi nhận `...Command` trong body. Tạo/sửa bài viết dùng `CreatePostCommand`
  và `UpdatePostCommand`, cùng các trường JSON `content`, `type`.
- Thao tác đọc nhận `...Query` qua query string; ID tài nguyên vẫn truyền qua route.
  System Logs dùng `GetSystemLogsQuery`, System Reports dùng `GetSystemLogReportQuery`.
- Chỉ tạo Request DTO riêng tại API khi đầu vào phụ thuộc HTTP, ví dụ `IFormFile`.
  Controller mở file stream rồi truyền `Stream` vào Command; Application không tham chiếu ASP.NET Core.

`GET /api/admin/system-logs` giữ các tham số `search`, `eventType`, `category`, `level`,
`fromUtc`, `toUtc`, `afterId`, `limit` (mặc định 20, tối đa 100). `fromUtc` bao gồm
mốc bắt đầu; `toUtc` loại trừ mốc kết thúc. Handler chuyển `toUtc` thành
`SystemLogFilters.ToUtcExclusive` và chuẩn hóa khoảng trắng trước khi truy vấn repository.

## View System Reports (System Admin)

`GET /api/admin/system-reports/system-logs?fromDate=2026-10-01&toDate=2026-10-22`

Yêu cầu Bearer token có role `ADMIN` và tài khoản vẫn đang hoạt động, giữ quyền `ADMIN` trong database.
Ngày dùng định dạng `yyyy-MM-dd`, tính theo `Asia/Ho_Chi_Minh` (UTC+7), bao gồm cả ngày đầu và cuối.
Không truyền ngày: lấy 30 ngày đến hôm nay. Chỉ truyền `toDate`: lấy 30 ngày kết thúc tại ngày đó.
Chỉ truyền `fromDate`: lấy từ ngày đó đến hôm nay. Khoảng ngày tối đa 366 ngày, `toDate` không được ở tương lai.

Phản hồi gồm `fromDate`, `toDate`, `timeZone`, `generatedAtUtc` và các chỉ số:

- `totalEvents`: tổng bản ghi trong `system_logs` thuộc khoảng ngày.
- `failedLogins`: số log có `EventType = LOGIN_FAILED`.
- `errorEvents`: số log có level `Error` hoặc `Critical`.
- `securityEvents` / `dataChanges`: số log thuộc category `Security` / `DataChange`.
- `byCategory` / `byLevel`: các nhóm `{ name, count }`, gồm cả nhóm có số lượng 0.
- `topEventTypes`: tối đa 20 loại sự kiện nhiều nhất; bằng số lượng thì sắp xếp theo tên.
- `dailyTrend`: các điểm `{ date, count }` liên tục, ngày không có log trả `count = 0`.

Các chỉ số có thể chồng lấp (ví dụ một sự kiện bảo mật có level `Critical`). API chỉ đọc log đã lưu;
khi chưa có luồng ghi vào `system_logs`, báo cáo sẽ trả 0. Đây là báo cáo hoạt động hệ thống, không tổng hợp bảng tố cáo `reports`.

## Các Hướng Dẫn Triển Khai Step-by-Step (Vertical Slice)
1. [Authentication Step-by-Step Guide](./Authentication_StepByStep_VerticalSlice_Guide.md): Hướng dẫn triển khai luồng Xác thực, Đăng ký, Đăng nhập, JWT, Redis Session và OTP.
2. [JobSeeker Schedule & Preferences Guide](./JobSeeker_Schedule_And_Preferences_StepByStep_Guide.md): Hướng dẫn triển khai Lịch rảnh/bận và Cấu hình tiêu chí tìm việc.
3. [Job Discovery & Saved Jobs Guide](./JobDiscovery_And_SavedJobs_StepByStep_Guide.md): Hướng dẫn triển khai Khám phá công việc, Tìm kiếm/Lọc đa tiêu chí, Lưu việc làm và Tích hợp Google Maps Geocoding (WBS 06).
4. [JobSeeker Profile & Workspace Guide](./JobSeeker_Profile_Workspace_StepByStep_Guide.md): Hướng dẫn triển khai Không gian hồ sơ chuyên nghiệp, Giới thiệu bản thân, Portfolio Media, Kỹ năng, Quản lý CV PDF và Chế độ công khai (WBS 03).
5. [Account Profile Step-by-Step Guide](./Account_Profile_StepByStep_Guide.md): Hướng dẫn triển khai Hồ sơ tài khoản cá nhân chung cho mọi người dùng (UC-10, UC-11: Họ tên, Ngày sinh, Giới tính, SĐT, Avatar Cloudinary).
