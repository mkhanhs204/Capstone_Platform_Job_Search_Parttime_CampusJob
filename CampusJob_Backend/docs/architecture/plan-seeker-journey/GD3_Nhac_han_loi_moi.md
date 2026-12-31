# GĐ 3. Lời nhắc trước hạn lời mời

[Về kế hoạch tổng](../PLAN_Seeker_Journey_On_Map.md) · Luật: BR-JNY-31, 32, 34, 35, 44 · Độc lập với bản đồ · Không đổi cơ sở dữ liệu

## 1. Kết quả cần có

Mọi ứng viên có lời mời chưa trả lời được nhắc trước hạn 15 phút. Hạn rơi vào đêm thì được nhắc thêm lúc 21:30. Mỗi mốc nhắc một lần.

GĐ này chưa biết giờ phải xuất phát; phần đó thêm ở GĐ 5. Vì vậy hạn hiệu lực ở đây chính là hạn lời mời.

## 2. Đọc trước khi viết code

| File | Để lấy gì |
|---|---|
| `Application/Features/Offers/OfferDeadlinePolicy.cs` | Hạn hợp lệ của lời mời, xử lý `DateTimeKind` |
| `Application/Features/Offers/Commands/ExpireJobOffer/ExpireJobOfferHandler.cs` | Mẫu khóa, kiểm tra lại, ghi thông báo, rollback |
| `Application/Features/Offers/Queries/GetOfferExpirationCandidates/` | Mẫu truy vấn |
| `Infrastructure/BackgroundJobs/OfferExpirationWorker.cs`, `OfferExpirationOptions.cs` | Mẫu worker |
| `Infrastructure/Persistence/Repositories/ApplicationRepository.cs` dòng 56–80 | Mẫu quét theo mã đơn |
| Kiểm thử của `ExpireJobOfferHandler` và `OfferExpirationWorker` | Mẫu kiểm thử |

---

## 3. Bước 3.1 — Hàm tính mốc nhắc

File mới `Application/Features/Offers/OfferReminderPolicy.cs`:

```csharp
public enum OfferReminderMark { BeforeDeadline, Evening }

public sealed record OfferReminder(OfferReminderMark Mark, DateTime DueAtUtc, DateTime DeadlineUtc);

public static class OfferReminderPolicy
{
    public static readonly TimeSpan LeadTime = TimeSpan.FromMinutes(15);
    /// Khoảng xa nhất từ mốc nhắc đến hạn: 21:30 → 06:00.
    public static readonly TimeSpan MaximumLead = TimeSpan.FromMinutes(510);

    public static OfferReminder? GetDue(DateTime offeredAtUtc, DateTime deadlineUtc, DateTime nowUtc);
    public static string BuildEventKey(long applicationId, OfferReminder reminder);
}
```

Cách tính `GetDue`:

```
mốc_15   = hạn − 15 phút                    chỉ hợp lệ khi gửi_lúc ≤ mốc_15
giờ_hạn  = giờ Việt Nam của hạn
giờ_hạn ≥ 22:00  → mốc_tối = 21:30 cùng ngày
giờ_hạn ≤ 06:00  → mốc_tối = 21:30 ngày trước
còn lại          → không có mốc_tối
mốc_tối chỉ hợp lệ khi gửi_lúc < mốc_tối

bây_giờ ≥ hạn          → null
bây_giờ ≥ mốc_15       → mốc_15 nếu hợp lệ, không thì null
bây_giờ ≥ mốc_tối      → mốc_tối nếu hợp lệ
còn lại                → null
```

Đã đến mốc 15 phút thì **không bao giờ** trả mốc tối nữa. Nhờ vậy máy chủ tắt qua đêm rồi bật lúc 4:50 chỉ gửi một thông báo.

`BuildEventKey`: `OFFER_REMINDER:{đơn}:{hạn yyyyMMddHHmm theo UTC}:{T15|EVENING}`, luôn dưới 160 ký tự. Có hạn trong khóa để GĐ 5 đổi hạn hiệu lực thì vẫn nhắc đúng.

### Kiểm thử (`OfferReminderPolicyTests`), giờ Việt Nam

| # | Gửi lúc | Hạn | Bây giờ | Kết quả |
|---|---|---|---|---|
| 1 | 17:00 | 05:00 hôm sau | 21:29 | null |
| 2 | như trên | | 21:30 | EVENING |
| 3 | như trên | | 04:44 | EVENING (mốc cũ, `EventKey` đã chặn gửi lại) |
| 4 | như trên | | 04:45 | T15 |
| 5 | như trên | | 05:00 | null |
| 6 | 09:00 | 18:00 | 17:45 | T15 |
| 7 | 17:46 | 18:00 | 17:50 | null (gửi khi còn 14 phút) |
| 8 | 17:45 | 18:00 | 17:45 | T15 (còn đúng 15 phút) |
| 9 | 21:40 | 04:00 hôm sau | 22:00 | null (gửi sau mốc tối) |
| 10 | 12:00 | 22:00 | 21:30 | EVENING |
| 11 | 12:00 | 21:59 | 21:30 | null |
| 12 | 20:00 | 06:00 hôm sau | 21:30 | EVENING |
| 13 | 20:00 | 06:01 hôm sau | 21:30 | null |

---

## 4. Bước 3.2 — Truy vấn đơn cần nhắc

`Application/Features/Offers/DTOs/OfferReminderScanDtos.cs`:

```csharp
public sealed record OfferReminderScanRow(long ApplicationId, string JobSeekerId,
    DateTime OfferedAtUtc, DateTime OfferExpiresAtUtc, IReadOnlyList<string> SentEventKeys);

public sealed record OfferReminderScanPage(IReadOnlyList<OfferReminderCandidateDto> Due, long NextAfterId);
public sealed record OfferReminderCandidateDto(long ApplicationId, string JobSeekerId);
```

`IApplicationRepository` thêm:

```csharp
Task<IReadOnlyList<OfferReminderScanRow>> GetOfferReminderScanRowsAsync(
    DateTime nowUtc, DateTime latestDeadlineUtc, int batchSize, long afterApplicationId, CancellationToken ct = default);
Task<bool> HasOutboxEventAsync(string eventKey, CancellationToken ct = default);
```

- Lọc: `Status == Offered`, có `OfferedAtUtc`, `now < OfferExpiresAtUtc <= latestDeadlineUtc`, `Id > afterApplicationId`; sắp theo `Id`; `AsNoTracking`.
- `SentEventKeys`: các `NotificationOutboxes` của đơn có `EventType == "OFFER_REMINDER"`.
- Kiểu ngày đọc từ MySQL là `Unspecified`; đổi bằng `DateTime.SpecifyKind(…, Utc)` trước khi trả.
- Chỉ mục `idx_app_offer_expiry (status, offer_expires_at)` đang có là đủ, không cần thêm.

`Queries/GetOfferReminderCandidates/GetOfferReminderCandidatesHandler.cs`: gọi repository với `latestDeadline = now + MaximumLead`, áp `GetDue` cho từng dòng, bỏ dòng đã có khóa. `NextAfterId` là mã lớn nhất **đã quét**, bằng 0 khi trang chưa đầy. Dùng mã đã quét chứ không phải mã đến hạn, để không quét lặp mãi một trang.

Lớp giả nào trong bộ kiểm thử đang cài `IApplicationRepository` cũng phải thêm hai hàm này.

---

## 5. Bước 3.3 — Lệnh gửi nhắc

`Commands/SendOfferReminder/SendOfferReminderHandler.cs`, theo khung của `ExpireJobOfferHandler`:

1. `BeginReadCommittedTransactionAsync`.
2. `GetSeekerOfferMutationSnapshotAsync(jobSeekerId, applicationId)`; tìm đơn theo mã **và** chủ.
3. Đọc `clock.UtcNow` **sau** khi có khóa.
4. Không còn `Offered` hoặc `OfferDeadlinePolicy.Evaluate(...)` có `CanRespond = false` → rollback, trả `false`.
5. `GetDue(...)` null → rollback, trả `false`.
6. `HasOutboxEventAsync(key)` → rollback, trả `false`. Kiểm tra này an toàn vì mọi luồng ghi đều khóa ứng viên trước.
7. `AddNotificationWithOutboxAsync`, commit, trả `true`.

Lệnh này **không đổi trạng thái đơn** và không ghi lịch sử trạng thái.

| Trường | Giá trị |
|---|---|
| `NotificationType` | `JOB_OFFER_REMINDER` |
| `EventType` | `OFFER_REMINDER` |
| Tiêu đề | "Sắp hết hạn trả lời lời mời" |
| Nội dung | "Bạn cần trả lời lời mời '{tên việc}' trước {HH:mm} ngày {dd/MM}. Quá giờ, lời mời sẽ tự hết hạn." |
| `ApplicationId` | Mã đơn |
| `Payload` | `applicationId`, `jobId`, `targetUrl = ApplicationNotificationLinks.Offer(id)`, `deadlineUtc`, `mark` |

Giờ trong câu là giờ Việt Nam. Hệ thống hiện gửi email cho mọi sự kiện trong hàng đợi khi email được bật, nên lời nhắc cũng có email. Không thêm nhánh riêng.

Dự án (`ProjectDeadline`) cũng được nhắc vì có hạn lời mời (BR-JNY-44).

---

## 6. Bước 3.4 — Worker

- `OfferReminderOptions`: `SectionName = "OfferReminder"`, `BatchSize = 100`, kiểm tra 1–500 bằng `ValidateOnStart`.
- `OfferReminderWorker`: chép cấu trúc `OfferExpirationWorker`; quét 60 giây; mỗi đơn một scope; lỗi một đơn không chặn đơn sau; `AuditJob.RunAsync(..., recordEmptyRuns: false)`.
- Đăng ký options và `AddHostedService` cạnh `OfferExpirationWorker`; khối `OfferReminder` trong `appsettings.json`; hai handler trong `Application/DependencyInjection.cs`.

## 7. Bước 3.5 — Hiển thị và mở đúng đơn

| File | Việc |
|---|---|
| `Infrastructure/BackgroundJobs/NotificationOutboxMessageFormatter.cs` | Nhánh `"OFFER_REMINDER"`: tiêu đề như trên; nội dung dự phòng "Lời mời làm việc cho {jobLabel} sắp hết hạn. Vui lòng xác nhận hoặc từ chối." |
| Web `src/utils/notificationTarget.ts` | `received` nhận thêm `JOB_OFFER_REMINDER` và `OFFER_REMINDER` → mở `/applications?tab=offers&applicationId={id}` |
| Mobile `lib/core/services/notification_navigation.dart` | `received` nhận thêm hai mã trên → mở `ApplicationDetailScreen`. Làm ngay ở GĐ này vì ứng dụng cũ sẽ nhận được thông báo mới |

Kiểm tra thêm nơi web và mobile chọn biểu tượng hay nhóm thông báo theo `notificationType`; loại lạ phải rơi về mặc định, không lỗi.

---

## 8. Kiểm thử

| Nơi | Trường hợp |
|---|---|
| Handler | Gửi một thông báo và một dòng hàng đợi; đã trả lời; đã hết hạn; sai chủ; khóa đã có; hạn không hợp lệ; lỗi khi ghi thì rollback |
| Handler | Đơn sau khi nhắc vẫn `OFFERED`, `UpdatedAtUtc` không đổi |
| Worker | Gọi `RunOnceAsync` hai lần → một thông báo; lỗi ở đơn đầu thì đơn sau vẫn được nhắc; quét đủ khi số đơn vượt một trang |
| Quét | Trang toàn đơn chưa đến mốc vẫn sang trang kế |
| Web | `notificationTarget("seeker", "OFFER_REMINDER", …)` và `JOB_OFFER_REMINDER` ra đúng địa chỉ; vai nhà tuyển dụng không ra địa chỉ của ứng viên |
| Mobile | `notification_navigation_test.dart` thêm hai mã |
| MySQL (tùy chọn, cần `CAMPUSJOB_APPLICATION_TEST_MYSQL`) | Hai worker chạy cùng lúc → một thông báo; ứng viên xác nhận cùng lúc với lời nhắc → không treo khóa |

## 9. Xong khi

- Chạy thật: tạo lời mời có hạn sau khoảng 16 phút, nhận đúng một thông báo ở phút 15 trước hạn.
- Bấm thông báo mở đúng lời mời.
- Khởi động lại API không gửi lại.
- Không sửa handler xác nhận, từ chối, hết hạn và rút đơn.
