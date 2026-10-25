# Hybrid Analytics Aggregator (NS-15)

## API overview

```http
GET /api/analytics/overview?from=2026-10-01&to=2026-10-22
Authorization: Bearer <manager-or-admin-token>
```

```json
{
  "from": "2026-10-01",
  "to": "2026-10-22",
  "jobsCreated": 1217,
  "reportsCreated": 86
}
```

- `from`, `to`: ngày Việt Nam (UTC+7), định dạng `yyyy-MM-dd`, bao gồm cả hai ngày. Hai tham số được bind vào `GetAnalyticsOverviewQuery`.
- Mặc định 30 ngày kết thúc hôm nay tại Việt Nam. Nếu chỉ có `to`, mặc định lùi 29 ngày từ ngày này.
- Tối đa 366 ngày. Ngày bắt đầu sau ngày kết thúc, ngày đầu tiên ngoài miền biểu diễn UTC hoặc sai định dạng trả HTTP 400, mã 7302. Ngày kết thúc trong tương lai theo giờ Việt Nam trả HTTP 400, mã 7303.
- Quyền `MANAGER`/`ADMIN`; handler kiểm tra lại role và trạng thái Active trong DB qua `AnalyticsAccessGuard`.
- Số liệu toàn hệ thống, không nhận bộ lọc recruiter/category/role.

`jobsCreated` đếm mọi job theo `Job.CreatedAtUtc`, bao gồm Draft, tin ẩn và tin đã đóng. `reportsCreated` đếm mọi report theo `Report.CreatedAtUtc`, kể cả report đã xử lý. Đây là số bản ghi **còn tồn tại** được tạo trong kỳ, không phải tổng sự kiện tạo suốt vòng đời. Các số liệu trạng thái hiện tại như job đang mở/report đang chờ tiếp tục dùng truy vấn nghiệp vụ riêng ở dashboard.

API này dùng UTC+7. Các API dashboard/operational-statistics hiện có giữ nguyên hợp đồng ngày UTC và chỉ số `jobsPosted` loại Draft; không so sánh trực tiếp hai chỉ số với cùng chuỗi ngày mà bỏ qua khác biệt này.

## Luồng đọc và tổng hợp

`HybridAnalyticsAggregator` đọc `daily_analytics_snapshots` cho các ngày trước hôm nay. Ngày lịch sử thiếu snapshot được tính trực tiếp, không coi là 0. Hôm nay luôn truy vấn từ đầu ngày Việt Nam tới `IClock.UtcNow` (cận trên không bao gồm). GET không ghi snapshot và không phụ thuộc Redis.

`VietnamAnalyticsCalendar.StartUtc(2026-10-22)` là `2026-10-21 17:00:00Z`. Mọi truy vấn dùng `CreatedAtUtc >= start && CreatedAtUtc < end`, không đếm trùng tại 00:00.

`RebuildDailyAnalyticsHandler.HandleAsync(date)` tính lại ngày đã hoàn tất, stage upsert rồi gọi `IUnitOfWork.SaveChangesAsync`. Khóa chính `StatsDate` bảo đảm mỗi ngày một bản ghi; chạy lại thay thế số liệu. Ngày không có phát sinh vẫn lưu snapshot 0.

`AnalyticsAggregationWorker` tạo scope và chạy bù ngay khi khởi động, sau đó lúc **00:05 Việt Nam (17:05 UTC ngày trước)**. Worker tìm ngày đầu tiên có dữ liệu, lấp ngày thiếu tới hôm qua và luôn tính lại hôm qua. Lỗi được log và thử lại trong tối đa 5 phút; cancellation của host dừng worker. Tác vụ refresh Redis analytics hiện có được chạy trong scope riêng.

`CampusJobDbContext` loại bỏ snapshot liên quan trong cùng `SaveChanges` với các thay đổi tạo mới/xóa cứng job/report hoặc thay đổi `CreatedAtUtc`. Đổi thời điểm tạo làm mất hiệu lực cả ngày cũ và mới. Thay đổi status/title không làm đổi chỉ số tạo mới. Lần đọc tiếp theo tính trực tiếp và worker bổ sung lại ngày thiếu.

Thay đổi bằng raw SQL, `ExecuteUpdate`/`ExecuteDelete` hoặc công cụ ngoài ứng dụng bỏ qua ChangeTracker. Khi bảo trì/import bằng các cách này, xóa snapshot của những ngày Việt Nam liên quan trong cùng transaction, hoặc gọi handler để tính lại sau khi hoàn tất.

## Migration và triển khai

Migration `AddDailyAnalyticsSnapshots` thêm bảng snapshot và index `created_at` cho `jobs`, `report`. File `docs/database/schema.sql` được đồng bộ cho database tạo mới.

Chạy từ thư mục `CampusJob_Backend` trước khi khởi động phiên bản mới:

```powershell
dotnet ef database update --project src/CampusJob.Infrastructure --startup-project src/CampusJob.API
```

Kết nối dùng `ConnectionStrings__MyCnn` theo factory hiện tại. Migration chưa được áp dụng tự động vào database. Sau deploy, worker sẽ backfill; API vẫn tính trực tiếp những ngày chưa hoàn tất backfill.

Nếu gặp `Table 'campusjob.daily_analytics_snapshots' doesn't exist`, database chưa được cập nhật migration này. Chạy lệnh trên trước khi khởi động lại API. Máy dùng EF CLI cần cài `dotnet-ef` phiên bản 8.x.

Nếu cập nhật bằng MySQL Workbench hoặc MySQL client, có thể chạy [script AddDailyAnalyticsSnapshots](../database/migrations/20261022033546_AddDailyAnalyticsSnapshots.sql) trên database đã áp dụng `20261022032617_ExpandSystemLogs`. Script tạo bảng, hai index và ghi nhận migration vào `__EFMigrationsHistory`; chỉ chạy một lần khi migration chưa được áp dụng. Không import lại toàn bộ `schema.sql` vào database đang có dữ liệu.

## Kiểm thử

```powershell
dotnet test CampusJob.sln
```

`HybridAnalyticsTests` kiểm tra tổng hybrid bằng truy vấn nguồn, biên 00:00 Việt Nam, giới hạn live tới hiện tại, chạy lại, ngày 0, backfill, thay đổi dữ liệu cũ và lịch 00:05. `AnalyticsEndpointTests` kiểm tra JSON, quyền truy cập, tài khoản bị khóa và mã lỗi query. `AnalyticsRepositoryTranslationTests` kiểm tra truy vấn được dịch thành SQL tổng hợp MySQL với cận thời gian chính xác; các test chạy offline, không thay thế kiểm thử với MySQL triển khai thực tế.
