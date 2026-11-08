# Ghi nhật ký hệ thống

Nhật ký lưu vào bảng `system_logs` hiện có; thay đổi này không cần migration.

## Các điểm ghi log

| Nhóm | Điểm ghi | Nội dung |
|---|---|---|
| Lỗi hệ thống | `ExceptionHandlingMiddleware`, `HttpAudit` | HTTP status, mã lỗi ứng dụng/database, loại exception và stack trace; không lưu exception message, SQL hay request body |
| Xác thực | `LoginHandler`, `AuthController`, `GoogleAuthController`, `RequestLoggingMiddleware` | Đăng nhập thành công/thất bại, tài khoản bị từ chối, logout, phiên được gia hạn; actor được xác định từ DB/token và IP từ `RemoteIpAddress` |
| Tài khoản | `CampusJobDbContext.Auditing.cs` | Role/status trước và sau, người thao tác, tài khoản đích; thay đổi trạng thái qua moderation kèm lý do |
| Kiểm duyệt | Audit các entity `ModerationAction`, `ModerationRule`, `Report`, `Post`, `Review`, `Job` | ReportId, đối tượng, quyết định, lý do và trạng thái trước/sau; tránh tạo thêm sự kiện visibility khi đã có ModerationAction tương ứng |
| Tích hợp | `ExternalAudit`, Gemini, Resend, TrackAsia | Tên dịch vụ, thao tác, mã lỗi, thời lượng, attempt/retryCount; không lưu prompt, nội dung email, địa chỉ hay API key |
| Thanh toán | `PayOSWebhookController`, `ProcessWebhookHandler`, audit quota ledger | Kết quả xác minh, webhook trùng, giao dịch/orderCode/eventId, số lượt cộng/trừ và kết quả xử lý |
| Job | `AuditJob`, analytics, hết hạn job/đơn hàng | Bắt đầu/kết thúc/lỗi, thời lượng, số bản ghi khi có thể đếm; lần quét rỗng định kỳ không tạo thêm log |
| Backup/restore | Hai worker thực thi và audit yêu cầu mới | Yêu cầu, bắt đầu, hoàn tất, thất bại, hết lease, phục hồi công việc bỏ dở; ID, người yêu cầu, duration, attempt |
| Ứng tuyển/offer/ca | Entity `Application` và `ApplicationStatusHistory` | ApplicationId, JobTimeSlotId (shiftId) khi có, người thao tác, trạng thái trước/sau, ReasonCode/StatusReason |

`AIModerationWorker`, `AIScreeningWorker`, `OfferExpirationWorker` và `NotificationOutboxWorker` hiện là các vòng chờ chưa có nghiệp vụ xử lý. Chúng chỉ ghi `WORKER_STARTED` với `processingImplemented: false`. Kết quả kiểm duyệt thực sự được ghi khi handler lưu thay đổi trạng thái/điểm AI hoặc quyết định kiểm duyệt. Dự án chưa có job xóa tài khoản chưa xác minh; thay đổi này không tạo thêm nghiệp vụ xóa tài khoản.

## Luồng lưu

1. `AuditContextMiddleware` đặt actor, IP, trace và route template cho request sau xác thực.
2. Với thay đổi entity, DbContext chụp các trường được cho phép trước SaveChanges và lấy ID sau khi lưu thành công.
3. Không có transaction tường minh: ghi audit sau SaveChanges. Có transaction: đợi `AuditTransactionInterceptor` nhận commit; rollback loại bỏ audit đang chờ.
4. `SystemAudit` ghi cả batch trong một scope/DbContext riêng với timeout 3 giây. Log không làm SaveChanges cho entity nghiệp vụ đang chờ và không tự tạo log cho các bản ghi `SystemLog`.
5. Nếu lưu nhật ký thất bại, dữ liệu đã lọc được đưa ra `ILogger`. Đây là cơ chế best effort, chưa có durable outbox để tự phát lại sau khi database hoạt động trở lại.

Các thao tác dùng `ExecuteUpdateAsync` bỏ qua change tracker được ghi trực tiếp tại worker backup/restore. Khi bổ sung thao tác bulk khác, cần ghi audit tại điểm xác nhận số dòng thực sự cập nhật.

## Thêm log vào luồng mới

Inject `ISystemAudit` rồi gọi sau khi đã xác nhận kết quả nghiệp vụ:

```csharp
await audit.WriteAsync(AuditLog.Create(
    "CUSTOM_OPERATION_COMPLETED",
    "Hoàn tất thao tác nghiệp vụ.",
    new { targetId, result = "completed" },
    SystemLogCategory.DataChange), CancellationToken.None);
```

Không ghi thêm cùng sự kiện nếu entity của luồng đó đã được DbContext audit tự động. Log cho lỗi hệ thống và lỗi dịch vụ ngoài có thể cùng trace nhưng là hai sự kiện khác nhau: lỗi dịch vụ và kết quả lỗi của API.

`UpdateUserAccountCommand` nhận thêm `reason` tùy chọn, tối đa 1000 ký tự. Client gửi trường này khi cần lưu lý do thay đổi role; không cung cấp thì log để `null`, không suy diễn lý do. Các handler đổi trạng thái/kiểm duyệt đã có trường lý do riêng.

Worker mới có thể bọc phần xử lý bằng `AuditJob.RunAsync`; trả số bản ghi xử lý thực tế, hoặc `null` nếu không xác định được. Các service ngoài hiện không tự retry: mặc định `attempt = 1`, `retryCount = 0`; lỗi chưa cấu hình có `attempt = 0`.

## Dữ liệu được bảo vệ

- Chỉ chọn các trường nghiệp vụ được phép; không serialize cả entity, command, request/response hay payment payload.
- Lọc các key chứa password, token, secret, API key, authorization, cookie, OTP, signature, connection string và HTML body; lọc lồng nhau và giới hạn kích thước.
- Stack trace lấy từ `Exception.StackTrace`, không lấy `Exception.ToString()`/`Message`/`Data` có thể chứa tham số nhạy cảm.
- URL lưu route template, bỏ query string và fragment. IP dựa trên cấu hình forwarded headers hiện có của ứng dụng; không tự tin tưởng header do client gửi.
- Đọc/lọc/poll danh sách nhật ký thành công không tạo log mới. API danh sách kiểm tra quyền ADMIN đang hoạt động trong DB như API chi tiết.

## Kiểm tra

- Kiểm thử tự động dùng InMemory, gateway/HTTP stub và transaction manager kiểm soát; không gửi email, thanh toán hoặc chạy restore thật.
- Khởi động lại backend sau build. Đăng nhập, cập nhật một tài khoản hoặc thực hiện tác vụ hợp lệ rồi vào Nhật ký hệ thống, bấm Làm mới.
- Sự kiện mới có `Source` như `API`, `PayOS`, tên dịch vụ/worker; khác với dữ liệu mẫu có `DEMO_SEED_SYSTEM_LOGS`.
- Không cần tạo thêm seed để kiểm tra logging. Có thể truy vấn metadata, không lấy payload bí mật:

```sql
SELECT id, event_type, category, level, actor_user_id, source, created_at
FROM system_logs
WHERE source IS NULL OR source <> 'DEMO_SEED_SYSTEM_LOGS'
ORDER BY id DESC LIMIT 30;
```
