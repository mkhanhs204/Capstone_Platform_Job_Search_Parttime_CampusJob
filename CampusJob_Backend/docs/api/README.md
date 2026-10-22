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
