# Backup database thủ công

## Luồng thực thi

1. Admin đang hoạt động gửi `POST /api/admin/backups` với tên backup và lý do tùy chọn.
2. API kiểm tra quyền từ database, kiểm tra tên duy nhất rồi lưu `backup_records` ở trạng thái `QUEUED`. Phản hồi HTTP 202 có `backupId`, `status` và header `Location` trỏ tới API chi tiết.
3. `DatabaseBackupWorker` quét hàng đợi mỗi 5 giây. Worker claim yêu cầu bằng cập nhật có điều kiện và execution token riêng: `QUEUED → CREATING`. Hai worker không được thực thi cùng một yêu cầu đang có lease hợp lệ.
4. `MySqlDatabaseBackupEngine` chạy `mysqldump`, đọc stdout trực tiếp vào GZip và đọc stderr đồng thời. Không đưa mật khẩu lên command line, không giữ toàn bộ SQL trong RAM.
5. Khi process trả exit code 0 và có SQL, engine đóng file, tính kích thước và SHA-256 của file nén rồi đổi tên `.partial` thành `.sql.gz`. Worker còn sở hữu lease mới được lưu `COMPLETED` cùng metadata.
6. Process lỗi hoặc quá thời gian: dọn file dở, cập nhật `FAILED`, thời điểm kết thúc và thông báo lỗi an toàn. Khi ứng dụng tắt giữa chừng, giữ lease để instance tiếp theo phục hồi sau khi lease hết hạn; tối đa 3 lần claim cho tác vụ bị bỏ dở.

Các sự kiện `BACKUP_REQUESTED`, `BACKUP_STARTED`, `BACKUP_COMPLETED`, `BACKUP_FAILED` được ghi vào `system_logs`, kèm backup ID, người yêu cầu, thời lượng và số lần chạy.

## Cấu hình nhanh trên Windows local

Yêu cầu .NET 8 SDK, PowerShell 7, MySQL Server 8 và `mysqldump.exe` đã cài. API phải có connection string local hợp lệ trong `ConnectionStrings:MyCnn` hoặc `ConnectionStrings:DefaultConnection`.

Chạy từ thư mục `CampusJob_Backend`:

```powershell
dotnet build src/CampusJob.API/CampusJob.API.csproj
pwsh -File scripts/Configure-LocalBackup.ps1
```

Nếu MySQL nằm ở vị trí khác:

```powershell
pwsh -File scripts/Configure-LocalBackup.ps1 -MySqlDumpPath 'D:\MySQL\bin\mysqldump.exe'
```

Script chỉ cấu hình môi trường Development, không chạy backup hoặc sửa dữ liệu nghiệp vụ:

- Đọc connection string theo thứ tự ưu tiên appsettings → Development → cấu hình local → User Secrets → biến môi trường, không in thông tin đăng nhập.
- Tạo `.local/backup-runtime/mysql.cnf` với quyền đọc/ghi riêng cho Windows user hiện tại và SYSTEM.
- Dùng `.local/backups` để lưu artifact, ngoài thư mục phục vụ file tĩnh; toàn bộ `.local/` được git ignore.
- Ghi `Backup` vào `src/CampusJob.API/appsettings.Backup.local.json` (git ignore), bật backup thủ công và giữ `AutomaticEnabled = false`. API chỉ đọc file này ở môi trường Development; không sửa cấu hình dùng chung.

Khởi động lại API trong môi trường Development sau khi cấu hình. Nếu API chạy bằng Windows account khác, account đó cần quyền đọc credentials và ghi thư mục backup. Biến môi trường và User Secrets có thể ghi đè cấu hình Development. Khi đổi mật khẩu database, chạy lại script để cập nhật file credentials.

Database phải có migration `AddManualBackupMetadata` và `UseUniqueBackupNames` trước khi worker chạy; xem `docs/database/migrations` nếu cập nhật bằng SQL. Không cần thêm migration cho phần thực thi này.

## Cấu hình môi trường khác

Thiết lập bằng configuration provider của ứng dụng, với các đường dẫn tuyệt đối trên máy/container chạy API:

```json
{
  "Backup": {
    "Enabled": true,
    "MySqlDumpPath": "/usr/bin/mysqldump",
    "CredentialsFile": "/run/secrets/campusjob-backup.cnf",
    "DatabaseName": "campusjob",
    "StorageDirectory": "/var/lib/campusjob/backups",
    "TimeoutMinutes": 20,
    "LeaseMinutes": 30,
    "AutomaticEnabled": false,
    "DailyHourVietnam": 2
  }
}
```

File credentials dùng định dạng option file MySQL, ví dụ với giá trị thay thế:

```ini
[client]
host=127.0.0.1
port=3306
protocol=TCP
user="backup_user"
password="REPLACE_WITH_SECRET"
ssl-mode=REQUIRED
```

Giới hạn quyền file credentials và thư mục artifact cho account vận hành. Cấp quyền database cần thiết cho `mysqldump` theo phiên bản MySQL đang chạy. Backup có dữ liệu thật của ứng dụng; không đưa file credentials hoặc artifact vào git.

`LeaseMinutes` phải lớn hơn hoặc bằng `TimeoutMinutes + 5`. Khi cấu hình chưa bật, API trả HTTP 503 và không tạo yêu cầu nằm chờ vô hạn.

## Gọi API và theo dõi

Admin đăng nhập rồi gửi:

```http
POST /api/admin/backups
Authorization: Bearer <admin-access-token>
Content-Type: application/json

{"backupName":"backup-manual-2026-10-31-1430","reason":"Trước khi cập nhật dữ liệu"}
```

```json
{"backupId":42,"status":"QUEUED"}
```

Đọc `GET /api/admin/backups/42` hoặc theo header `Location` để theo dõi `QUEUED → CREATING → COMPLETED/FAILED`. API lịch sử và summary lấy trạng thái thật từ database. Chi tiết bao gồm `requestedByUserId`, `reason`, các thời điểm, `sizeBytes`, `sha256`, `attemptCount` và `errorMessage`; không trả đường dẫn credentials hoặc nội dung stderr. Tên backup trùng trả HTTP 409.

## Kiểm tra bản khôi phục trên trang quản trị

Chọn **Khôi phục vào Database kiểm tra độc lập** để kiểm tra bản sao lưu. Sau khi xác minh dung lượng, SHA-256 và GZip, worker tạo database mới, nhập dữ liệu và kiểm tra quyền đọc các bảng `roles`, `users`, `jobs`, `backup_records` và `restore_history`. Bước này không đối chiếu từng bản ghi. Bản sao lưu tạo từ `schema.sql` có thể thiếu `__EFMigrationsHistory` và vẫn qua kiểm tra độc lập. Khi áp dụng vào database chính, worker vẫn yêu cầu bảng lịch sử này trước khi thay đổi dữ liệu.

Nếu khôi phục thất bại, mở **Chi tiết khôi phục** và sự kiện `RESTORE_FAILED` trong **Nhật ký hệ thống**. Các lỗi từ MySQL có thông tin về bước tạo database, nhập dữ liệu hoặc kiểm tra sau khi nhập. Khi công cụ MySQL trả về mã lỗi, hệ thống hiển thị mã đó kèm tên bảng đang kiểm tra hoặc số dòng nhập nếu xác định được. Ví dụ, lỗi `1146` ở bước kiểm tra bảng `jobs` cho biết database vừa nhập thiếu bảng này. Lỗi `1142` cho biết tài khoản khôi phục không đủ quyền thực hiện thao tác.

Sau khi xử lý nguyên nhân, tạo yêu cầu kiểm tra độc lập mới. Mỗi yêu cầu dùng một database đích riêng để tránh ghi đè lên dữ liệu đã nhập dở.

## Kiểm thử

Kiểm thử mặc định không cần MySQL và không chạy backup database thật:

```powershell
dotnet test tests/CampusJob.Integration.Tests/CampusJob.Integration.Tests.csproj --filter 'FullyQualifiedName~BackupInfrastructureTests|FullyQualifiedName~BackupHistoryEndpointTests|FullyQualifiedName~BackupHistoryRepositoryTranslationTests'
```

Kiểm thử MySQL có opt-in bằng `CAMPUSJOB_RESTORE_TEST_MYSQL`, truyền qua secret environment của máy kiểm thử. Chỉ dùng connection local có quyền tạo database/user kiểm thử. Có thể đặt `CAMPUSJOB_RESTORE_TEST_MYSQL_BIN` nếu bộ công cụ MySQL không nằm ở đường dẫn mặc định trên Windows.

```powershell
dotnet test tests/CampusJob.Integration.Tests/CampusJob.Integration.Tests.csproj --filter 'FullyQualifiedName~RestoreFlowMySqlTests'
```

Luồng này tạo database/user/thư mục có tên ngẫu nhiên riêng cho kiểm thử và dọn đúng những đối tượng đó khi kết thúc. Nó kiểm tra HTTP queue, hai backup worker cạnh tranh, file GZip/size/SHA-256, metadata và audit, lỗi `mysqldump` và dọn `.partial`, rồi khôi phục artifact vào một database khác để xác nhận backup dùng được. Không backup hoặc restore vào database ứng dụng đang sử dụng.
