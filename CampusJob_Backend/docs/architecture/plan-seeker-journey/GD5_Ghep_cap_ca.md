# GĐ 5. Ghép cặp ca và xử lý lời mời

[Về kế hoạch tổng](../PLAN_Seeker_Journey_On_Map.md) · Luật: BR-JNY-23 đến 30, 33, 42, 43 · Cần GĐ 3 và 4A · **Thêm bảng `shift_pairs`**

Phần này đụng cơ sở dữ liệu và luồng lời mời. Nên để Opus làm hoặc xem kỹ từng bước.

## 1. Kết quả cần có

Hệ thống nhớ hai ca thuộc một cặp, giúp ứng viên quyết định khi lời mời đến không đúng thứ tự, nhắc theo giờ phải xuất phát, và báo khi một ca không thành.

**Không đổi:** handler xác nhận, từ chối, hết hạn, rút đơn. Hệ thống không tự nhận hay tự hủy ca nào.

## 2. Đọc trước khi viết code

| File | Để lấy gì |
|---|---|
| `Infrastructure/Persistence/Configurations/SchemaModelConfiguration.cs` dòng 411–486 | Kiểu ánh xạ `Application`, `SavedJob` |
| `tests/CampusJob.Integration.Tests/DatabaseEntityMappingTests.cs` | So mô hình EF với `schema.sql`, kể cả **số bảng** |
| `docs/database/migrations/20261214160116_…sql` và migration cùng tên | Mẫu migration mới nhất |
| `Application/Features/Offers/Commands/RespondToJobOffer/RespondToJobOfferHandler.cs` | Thứ tự khóa, kiểm tra tài khoản |
| `ApplicationRepository.Seeker.cs` dòng 21–100 | `GetSeekerOfferMutationSnapshotAsync` khóa gì |
| `pages/seeker/Applications.tsx` dòng 461–640 và 1912–2254, `src/api/offers.ts` | Hộp thoại lời mời |
| `pages/JobDetail.tsx` dòng 505–575 | Luồng ứng tuyển |

---

## 3. Bước 5.1 — Bảng `shift_pairs`

```sql
CREATE TABLE shift_pairs (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    jobseeker_id VARCHAR(50) NOT NULL,
    primary_application_id BIGINT NOT NULL,
    secondary_application_id BIGINT NOT NULL,
    rest_minutes INT NOT NULL DEFAULT 15,
    secondary_reminder_enabled BOOLEAN NOT NULL DEFAULT FALSE,
    primary_leave_at DATETIME NULL,
    secondary_leave_at DATETIME NULL,
    primary_outcome_notified_at DATETIME NULL,
    secondary_outcome_notified_at DATETIME NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_shift_pair_seeker FOREIGN KEY (jobseeker_id) REFERENCES jobseeker(id) ON DELETE CASCADE,
    CONSTRAINT fk_shift_pair_primary FOREIGN KEY (primary_application_id) REFERENCES applications(id) ON DELETE CASCADE,
    CONSTRAINT fk_shift_pair_secondary FOREIGN KEY (secondary_application_id) REFERENCES applications(id) ON DELETE CASCADE,
    CONSTRAINT uq_shift_pair_secondary UNIQUE (secondary_application_id),
    INDEX idx_shift_pair_primary (primary_application_id),
    INDEX idx_shift_pair_seeker (jobseeker_id),
    CONSTRAINT chk_shift_pair_rest CHECK (rest_minutes IN (0, 15, 30, 60))
) ENGINE=InnoDB;
```

- Đặt sau bảng `applications` trong `schema.sql`. Viết đúng kiểu `CREATE TABLE tên (` vì kiểm thử đọc bằng biểu thức chính quy.
- "Hai đơn phải khác nhau" kiểm tra ở handler.

| File | Việc |
|---|---|
| `Domain/Entities/ShiftPair.cs` | Thực thể, có điều hướng `JobSeeker`, `PrimaryApplication`, `SecondaryApplication` |
| `CampusJobDbContext.cs` | `DbSet<ShiftPair> ShiftPairs` |
| `SchemaModelConfiguration.cs` | Ánh xạ đúng tên cột, khóa ngoại, chỉ mục như trên. `WithMany()` không thêm danh sách vào `Application` |
| `Persistence/Migrations/` | `dotnet ef migrations add AddShiftPairs -p src/CampusJob.Infrastructure -s src/CampusJob.API -o Persistence/Migrations`. Đọc file sinh ra: chỉ được có bảng này |
| `docs/database/migrations/{mã}_AddShiftPairs.sql`, `docs/database/schema.sql` | Cùng nội dung |
| `DatabaseEntityMappingTests.cs` | Số bảng **56 → 57** |

Không lưu ngày, thứ hay tọa độ trong bảng.

Kiểm tra migration trên một cơ sở dữ liệu trống và một bản sao có dữ liệu. **Không chạy trên máy chủ thật** khi chưa được chủ dự án đồng ý.

## 4. Bước 5.2 — API lưu và bỏ cặp

`IShiftPairRepository`:

```csharp
Task<ShiftPair?> GetBySecondaryAsync(long secondaryApplicationId, CancellationToken ct);
Task<ShiftPair?> GetOwnedAsync(long pairId, string jobSeekerId, CancellationToken ct);
Task<IReadOnlyList<ShiftPair>> GetByApplicationAsync(long applicationId, string jobSeekerId, CancellationToken ct);
Task AddAsync(ShiftPair pair, CancellationToken ct);
Task RemoveAsync(ShiftPair pair, CancellationToken ct);
```

### `POST /api/job-seekers/me/shift-pairs` (`JobSeekerOnly`)

```json
{ "primaryApplicationId": 10, "secondaryApplicationId": 11, "restMinutes": 15,
  "primaryLeaveAtLocal": "2026-12-29T12:20", "secondaryLeaveAtLocal": "2026-12-29T17:25" }
```

`CreateShiftPairHandler`, trong một giao dịch, dùng `GetSeekerOfferMutationSnapshotAsync` để khóa:

1. Hai mã khác nhau; nghỉ 0, 15, 30, 60. Sai → `ValidationException`.
2. Cả hai đơn thuộc ứng viên và có trong dữ liệu đã khóa. Không → `ApplicationNotFound`, không cho biết đơn có tồn tại hay không.
3. Cả hai ở `Pending`, `Offered` hoặc `Confirmed`. Không → `ShiftPairInvalid`.
4. Dùng `WeeklyPairPlanner` hoặc `SecondShiftRules`: có ít nhất một ngày chung, ca 2 sau ca 1 ở mọi ngày chung, không ngày nào quá 2 ca đã xác nhận. Sai → `ShiftPairInvalid`.
5. Đơn ca 2 đã ở trong cặp: cùng ca 1 thì cập nhật và trả lại cặp đó (gửi lại không lỗi); khác ca 1 → `ShiftPairSecondaryTaken`.
6. Giờ xuất phát chỉ nhận khi nằm trong 12 giờ trước **buổi đầu tiên** của ca tương ứng. Không thì lưu null, không báo lỗi. Hạn lời mời gắn với buổi đầu tiên nên giờ của buổi khác không dùng để nhắc được.

Nếu làm GĐ 5 trước 4B thì bước 4 chỉ nhận cặp theo ngày; việc hằng tuần trả `ShiftPairInvalid`.

### `DELETE /api/job-seekers/me/shift-pairs/{id}`

Chỉ xóa dòng ghép cặp, không đụng đơn. Sai chủ hoặc không có → `ShiftPairNotFound`.

Mã lỗi mới trong khối 3000 của `ErrorCode.cs` (đang dùng đến 3037):

| Mã | Tên | Loại | Câu trên web |
|---|---|---|---|
| 3038 | `ShiftPairNotFound` | NotFound | "Không tìm thấy cặp ca." |
| 3039 | `ShiftPairInvalid` | Conflict | "Hai ca này không ghép được với nhau." |
| 3040 | `ShiftPairSecondaryTaken` | Conflict | "Ca này đã được ghép với một ca khác." |

Câu tiếng Việt thêm vào `getApplicationErrorMessage` của web và bảng thông báo lỗi của mobile.

## 5. Bước 5.3 — Lưu cặp sau khi ứng tuyển ca 2 (web)

File mới `src/utils/pendingShiftPair.ts`, dùng `sessionStorage`, khóa `cjs:pending-shift-pair`, hết hạn sau 2 giờ:

```ts
interface PendingShiftPair {
  userId: string
  primaryApplicationId: number
  primaryTitle: string
  secondJobId: number
  secondShiftRef: string
  restMinutes: 0 | 15 | 30 | 60
  primaryLeaveAtLocal: string | null
  secondaryLeaveAtLocal: string | null
  savedAt: number
}
```

**Không lưu tọa độ.** Khác `userId` hoặc quá hạn thì bỏ.

1. Trong `SecondShiftPanel`, bấm "Ứng tuyển ca 2": tìm đơn ca 1 bằng `applicationsApi.getApplicationsForJob(jobId1)`, khớp đúng ca và còn `PENDING`, `OFFERED` hoặc `CONFIRMED`.
2. Không có: "Bạn cần ứng tuyển ca 1 trước để ghép hai ca." Hai nút: **Ứng tuyển ca 1** và **Chỉ ứng tuyển ca 2** (không ghép).
3. Có: lưu thông tin chờ, mở `/job/{secondJobId}`.
4. `JobDetail` thấy thông tin chờ khớp việc: chọn sẵn ca và hiện "Ca 2, ghép với '{tên việc 1}'" kèm nút "Không ghép".
5. Ứng tuyển thành công **đúng ca đó**: gọi `POST shift-pairs` rồi xóa thông tin chờ. Lỗi ghép không làm hỏng kết quả ứng tuyển: "Đã ứng tuyển, nhưng chưa ghép được hai ca. Thử lại." Khi đó giữ thông tin chờ để thử lại.

## 6. Bước 5.4 — Ngữ cảnh cặp và bật nhắc

### `GET /api/offers/{id}/pair-context` (`JobSeekerOnly`)

```csharp
public sealed record OfferPairContextDto(long ApplicationId, string Role,   // PRIMARY | SECONDARY | NONE
    DateTime? EffectiveDeadlineUtc, IReadOnlyList<OfferPairItemDto> Pairs);

public sealed record OfferPairItemDto(long PairId, string Situation, long OtherApplicationId, string OtherJobTitle,
    string OtherCompanyName, ApplicationStatus OtherStatus, DateTime? OtherDeadlineUtc,
    DateTime? LeaveAtUtc, bool ReminderEnabled, int RestMinutes, int? TravelMin, bool? TravelFits);
```

`Pairs` là danh sách vì một ca hằng tuần có thể là ca 1 của nhiều cặp. Đơn không thuộc cặp: `Role = NONE`, danh sách rỗng, 200. Sai chủ: `ApplicationNotFound`.

| `Situation` | Ca 1 | Ca 2 |
|---|---|---|
| `SECOND_OFFER_FIRST_PENDING` | Đang chờ | Có lời mời |
| `FIRST_OFFER_SECOND_PENDING` | Có lời mời | Đang chờ |
| `BOTH_OFFERED` | Có lời mời | Có lời mời |
| `FIRST_CONFIRMED` | Đã xác nhận | Chưa kết thúc |
| `SECOND_CONFIRMED` | Chưa kết thúc | Đã xác nhận |
| `FIRST_ENDED` | Không thành | Chưa kết thúc hoặc đã xác nhận |
| `SECOND_ENDED` | Bất kỳ | Không thành |
| `BOTH_PENDING` | Đang chờ | Đang chờ |

"Không thành": `REJECTED`, `OFFER_EXPIRED`, `WITHDRAWN`, `DECLINED`, `CANCELLED_CONFLICT`. Xét `FIRST_ENDED` trước, sau đó `SECOND_ENDED`, rồi `FIRST_CONFIRMED`.

`TravelMin` tính lại bằng `IRouteEstimateProvider` giữa **hai chỗ làm** mỗi lần mở (mục 5.5 đặc tả). Không cần tọa độ nhà. Lỗi thì null. `TravelFits = false` → "Thời gian giữa hai ca có thể không đủ để di chuyển."

### `PUT /api/offers/{id}/reminder`

Yêu cầu `{ "enabled": true, "leaveAtLocal": "…" }`. Chỉ dùng cho đơn ca 2; đơn khác → `ShiftPairNotFound`. `leaveAtLocal` bỏ trống thì giữ giá trị cũ.

## 7. Bước 5.5 — Nhắc theo giờ phải xuất phát

Thêm vào `OfferReminderPolicy`:

```csharp
public static DateTime ResolveDeadline(DateTime offeredAtUtc, DateTime offerDeadlineUtc, DateTime? leaveAtUtc);
// leaveAt null, hoặc ≤ offeredAt, hoặc ≥ offerDeadline → offerDeadline; còn lại → leaveAt
```

`GetDue` nhận thêm hạn lời mời: mốc tính theo hạn hiệu lực, nhưng chỉ ngừng khi **hạn lời mời** đã qua. Nhờ vậy máy chủ tắt qua đúng giờ xuất phát vẫn gửi được, vì lời mời còn hiệu lực.

| Đơn | Có nhắc? | Giờ xuất phát dùng |
|---|---|---|
| Không thuộc cặp nào | Luôn nhắc | Không có |
| Là ca 1 của ít nhất một cặp | Luôn nhắc | `primary_leave_at` sớm nhất |
| Chỉ là ca 2, ca 1 chưa kết thúc | Chỉ khi bật nhắc | `secondary_leave_at` |
| Chỉ là ca 2, ca 1 không thành | Luôn nhắc, vì giờ là ca duy nhất | Không có |

- Truy vấn quét mở rộng `latestDeadlineUtc` thành `now + 12 giờ`, vì giờ xuất phát có thể sớm hơn hạn nhiều hơn 8,5 giờ. Kèm thông tin cặp trong cùng truy vấn.
- Nội dung khi hạn là giờ xuất phát: "Bạn cần trả lời lời mời '{tên}' trước {HH:mm} để kịp xuất phát." Đã qua giờ đó: "Đã đến giờ xuất phát cho '{tên}' mà bạn chưa trả lời lời mời."

| Kiểm thử | Kết quả |
|---|---|
| Hạn 18:00, xuất phát 17:25 | Nhắc 17:10 |
| Ca 2, chưa bật nhắc | Không nhắc |
| Ca 2 bật nhắc rồi ca 1 bị từ chối | Nhắc theo hạn lời mời |
| Máy chủ tắt 17:05–17:30 | Gửi lúc 17:30, câu "Đã đến giờ xuất phát" |
| Giờ xuất phát trước lúc gửi lời mời | Dùng hạn lời mời |

## 8. Bước 5.6 — Màn hình lời mời (web)

File mới `src/components/seeker/PairOfferNotice.tsx`, gắn đầu hộp thoại lời mời. Tải `pair-context` song song với chi tiết; lỗi thì ẩn khối này, hộp thoại vẫn dùng bình thường.

| `Situation` | Nội dung |
|---|---|
| `SECOND_OFFER_FIRST_PENDING` | "Ca 1 '{tên}' chưa có kết quả. Bạn cần trả lời ca 2 trước {giờ} để kịp xuất phát." Ba lựa chọn bên dưới |
| `FIRST_OFFER_SECOND_PENDING` | "Nhận ca này không ảnh hưởng đến đơn ca 2 '{tên}'." |
| `BOTH_OFFERED` | Hạn của cả hai, ca 1 đặt trên |
| `FIRST_ENDED`, ca 2 có lời mời hoặc đang chờ | "Ca 1 '{tên}' không thành. Bạn muốn giữ hay bỏ ca 2?" |
| `FIRST_ENDED`, ca 2 đã xác nhận | "Ca 1 không thành. Ca 2 vẫn còn hiệu lực, bạn vẫn cần đi làm." Không có nút hủy |
| `SECOND_ENDED` | "Ca 2 không thành. Ca 1 không thay đổi." và "Tìm ca 2 khác" |

Ba lựa chọn của tình huống đầu:

- **Chờ thêm**, kèm ô "Nhắc tôi trước 15 phút". Lưu bằng `PUT reminder` rồi đóng. Còn dưới 15 phút: ẩn ô này, hiện "Còn {n} phút để trả lời".
- **Từ chối ca 2**: dùng bước xác nhận `confirmingDecline` đang có, thêm câu "Bạn sẽ không ứng tuyển lại được đúng ca này. Đơn ca 1 không bị ảnh hưởng."
- **Vẫn nhận ca 2**: vẫn qua luồng xác nhận và `impactVersion` hiện có. Phải hiện "Nếu ca 1 bị từ chối, bạn vẫn phải đi làm ca 2."

Việc hằng tuần: hiện hộp cam kết của GĐ 4B trước nút xác nhận, ở **mọi** lời mời hằng tuần. "Tính lại hành trình" mở `buildJourneyLink`.

## 9. Bước 5.7 — Báo kết quả và báo trùng lịch

### `PairOutcomeWorker` (60 giây, theo khung `OfferReminderWorker`)

Tìm cặp có ca 1 không thành mà `primary_outcome_notified_at` null, hoặc ca 2 tương tự. Mỗi cặp một giao dịch, khóa ứng viên rồi đọc lại trạng thái.

| Tình huống | Thông báo | Mở đến |
|---|---|---|
| Ca 1 không thành, ca 2 đang chờ | `PAIR_PRIMARY_ENDED`: "Ca 1 '{A}' không thành. Bạn muốn giữ hay bỏ ca 2 '{B}'?" | Đơn ca 2 |
| Ca 1 không thành, ca 2 có lời mời | Như trên | Lời mời ca 2 |
| Ca 1 không thành, ca 2 đã xác nhận | "Ca 1 '{A}' không thành. Ca 2 '{B}' vẫn còn hiệu lực, bạn vẫn cần đi làm." | Đơn ca 2 |
| Ca 2 bị từ chối, hết hạn hoặc hủy do trùng | `PAIR_SECONDARY_ENDED`: "Ca 2 '{B}' không thành. Ca 1 '{A}' không thay đổi." | Hành trình của ca 1 |
| Ca 2 do chính ứng viên từ chối hoặc rút | Chỉ đánh dấu, không gửi | |
| Cả hai không thành | Chỉ đánh dấu, không gửi | |

- Ca 1 không thành: đồng thời xóa `secondary_leave_at`, vì điểm xuất phát đã đổi.
- `EventKey`: `PAIR_PRIMARY_ENDED:{cặp}`, `PAIR_SECONDARY_ENDED:{cặp}`. `NotificationType` trùng `EventType`.
- Đánh dấu và ghi thông báo trong **cùng** giao dịch.

### `PAIR_SCHEDULE_CONFLICT` (BR-JNY-43)

- Chạy trong cùng worker, mỗi ngày một lần sau 08:00 giờ Việt Nam. Ngày đã chạy giữ trong bộ nhớ; khởi động lại chạy lại cũng không gửi trùng nhờ `EventKey`.
- Xét cặp mà cả hai ca chưa kết thúc và còn buổi trong tương lai. Dùng `SeekerCalendar` để tìm phần trùng với lịch tuần và ngày bận.
- `EventKey`: `PAIR_SCHEDULE_CONFLICT:{cặp}:{16 ký tự đầu SHA-256 của danh sách phần trùng đã sắp xếp}`. Lịch đổi sang phần trùng khác thì báo lại.
- Nội dung: "Lịch của bạn trùng với '{tên}' vào {ngày hoặc thứ}. Hệ thống không tự hủy ca nào."
- Chỉ **đọc** lịch.

Thêm ba loại sự kiện vào `NotificationOutboxMessageFormatter`, `notificationTarget.ts` và `notification_navigation.dart`.

---

## 10. Kiểm thử

| Nơi | Trường hợp |
|---|---|
| Mô hình | `DatabaseEntityMappingTests` với 57 bảng |
| Tạo cặp | Từng dòng ở bước 5.2; gửi lại hai lần; đơn của người khác và đơn không tồn tại trả lỗi giống nhau |
| Bỏ cặp | Hai đơn không đổi trạng thái |
| Ngữ cảnh | Mỗi dòng `Situation`; ca 1 thuộc hai cặp |
| Luồng lời mời | Xác nhận ca 1 → đơn ca 2 giữ nguyên; từ chối ca 2 → đơn ca 1 giữ nguyên; không trả lời → `OFFER_EXPIRED`, không bao giờ `CONFIRMED` |
| Nhắc | Bảng ở bước 5.5 |
| Kết quả | Mỗi dòng ở bước 5.7; chạy worker hai lần chỉ một thông báo |
| Trùng lịch | Trùng một lần báo một lần; phần trùng đổi thì báo lại; bảng lịch không thay đổi |
| Web | Ba lựa chọn; chữ cảnh báo; `pair-context` lỗi vẫn trả lời được lời mời; thông tin chờ của tài khoản khác bị bỏ; `sessionStorage` không có tọa độ |
| MySQL (tùy chọn) | Hai yêu cầu ghép cùng lúc → một cặp; ghép cùng lúc với xác nhận → không treo khóa |

## 11. Xong khi

- Đi hết bảng 5.4 của đặc tả trên ứng dụng thật với hai tài khoản.
- Migration chạy được trên cơ sở dữ liệu trống và có dữ liệu.
- `git diff` không có `RespondToJobOfferHandler`, `ExpireJobOfferHandler`, `WithdrawApplicationHandler` và không có file của chức năng lịch.
