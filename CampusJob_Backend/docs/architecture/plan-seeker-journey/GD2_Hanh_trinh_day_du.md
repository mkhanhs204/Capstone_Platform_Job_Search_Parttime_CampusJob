# GĐ 2. Hành trình đầy đủ

[Về kế hoạch tổng](../PLAN_Seeker_Journey_On_Map.md) · Luật: BR-JNY-01 đến 04, 06, 12 đến 16 · Cần GĐ 1 · Không đổi cơ sở dữ liệu

## 1. Kết quả cần có

- Xem trọn trường → việc → nhà, hoặc nhà → việc → trường, trên cùng bản đồ.
- Trả lời "Bạn muốn về nhà trước mấy giờ?" và biết ca đó có đáp ứng không.
- Mở được từ bản đồ, thẻ việc phù hợp, thẻ việc và trang chi tiết. Tất cả cùng dẫn đến một màn hành trình.
- Giờ rảnh được điền sẵn từ lịch khi có thể, luôn sửa được.

## 2. Đọc trước khi viết code

| File | Để lấy gì |
|---|---|
| `Application/Features/Journeys/JourneyAfterShiftEvaluator.cs` | Chiều đi, hạn đến, cách xét đạt hay không |
| `src/components/map/JourneyAfterShiftFields.tsx`, `JourneyPlannerBar.tsx` | Ô nhập hiện có |
| `JobMapExplorer.tsx`: `openJourneyForJob` (dòng 1285), `evaluateJourneyNow` (590), effect vẽ A–Việc–B (1682) | Chỗ nối |
| `src/api/schedules.ts` | **Chỉ đọc**: `getMySchedule()` |
| `src/pages/Jobs.tsx` dòng 187–440, 2288 | Cách đọc tham số URL và gắn bản đồ |
| `src/components/HomeStyleJobCard.tsx`, `src/pages/JobDetail.tsx` dòng 1348 | Nơi đặt nút |

---

## 3. Bước 2.1 — Backend: chặng sau ca

### Yêu cầu

Thêm trường cuối vào `PlanJourneyRouteRequest`:

```csharp
JourneyAfterShiftInputDto? AfterShift = null
```

Dùng **đúng kiểu của `/evaluate`**: `Direction`, `Destination`, `MustArriveByAt`, `DeadlineMode`, `BufferMinutes`. Nhờ vậy danh sách việc và màn đường đi luôn xét cùng một hạn. Trường `homeBy` trong bản đặc tả cũ được thay bằng `afterShift.mustArriveByAt`.

`JourneyAfterShiftEvaluator.Validate` hiện nhận `EvaluateJourneyRequest`. Tách phần thân thành `Validate(JourneyAfterShiftInputDto? input, DateTime departAtLocal)`, hàm cũ gọi hàm mới. Câu báo lỗi giữ nguyên.

### Phản hồi

```csharp
// Thêm vào JourneyRouteOptionDto
string? DeadlineStatus = null     // NOT_SET | MET | LATE, chỉ chặng AFTER_SHIFT
int? DeadlineSlackMinutes = null

// Thêm vào PlanJourneyRouteResponse
string? FinalArrivalLocal = null  // giờ về đến theo r0
bool? MeetsDeadline = null        // null khi không đặt hạn hoặc không tính được
JourneyAfterShiftDto? AfterShift = null
```

`Kind` có thêm `AFTER_SHIFT`. Với chặng này, `Verdict` để `""` và `LateMinutes` null; web chỉ đọc `DeadlineStatus`.

### Cách tính

```
tan_ca   = giờ kết thúc ca thật (qua đêm thì sang ngày sau)
lượt_3   = GetRoutes(việc → điểm đến, DepartAt = tan_ca, MaxRoutes 3)
về_đến   = tan_ca + DurationMin của tuyến
dư       = (hạn − BufferMinutes sau ca) − về_đến
MET khi dư ≥ 0, ngược lại LATE
```

- Lượt 3 chạy song song với hai lượt kia. Lỗi ở chặng sau ca không làm mất chặng đến ca, và ngược lại.
- Hạn chỉ áp dụng khi buổi đang xem là ngày của yêu cầu. `route-plan` luôn xem đúng một buổi nên luôn áp dụng.
- `DeadlineMode = preferred` vẫn trả `LATE`; web dùng màu vàng thay vì đỏ.

### Kiểm thử

| # | Trường hợp | Kết quả |
|---|---|---|
| 1 | Ca 18:00–22:00, về 20 phút | Lượt 3 có `DepartAt` 22:00; về đến 22:20 |
| 2 | Ca 22:00–02:00 | Lượt 3 có `DepartAt` 02:00 **ngày hôm sau** |
| 3 | Hạn 22:20, dự phòng 0 | `MET`, dư 0 |
| 4 | Hạn 22:19 | `LATE`, dư −1 |
| 5 | Hạn 01:00 hôm sau | `MET` |
| 6 | Chặng về lỗi | Chặng đến vẫn đủ; `MeetsDeadline` null |
| 7 | Chặng đến lỗi | Chặng về vẫn đủ |
| 8 | Không có `AfterShift` | Đúng như GĐ 1, provider được gọi 2 lần |
| 9 | Chiều đi sai, điểm đến (0,0) | `ValidationException` như `/evaluate` |

---

## 4. Bước 2.2 — Web: giờ muốn về nhà

### File mới: `src/utils/journeyHomeBy.ts`

```ts
/** "HH:mm" → "YYYY-MM-DDTHH:mm". Từ 00:00 đến hết 06:00 là rạng sáng hôm sau. */
export function resolveHomeBy(workDate: string, homeBy: string | null): string | null
export function describeHomeBy(resolved: string): string   // "trước 01:00 thứ Tư 30/12"
```

| `workDate` | `homeBy` | Kết quả |
|---|---|---|
| 2026-12-29 | `22:30` | `2026-12-29T22:30` |
| 2026-12-29 | `00:00` | `2026-12-30T00:00` |
| 2026-12-29 | `06:00` | `2026-12-30T06:00` |
| 2026-12-29 | `06:01` | `2026-12-29T06:01` |
| 2026-12-31 | `01:00` | `2027-01-01T01:00` |
| bất kỳ | null | null |

Cộng ngày bằng phép tính trên chuỗi ngày (UTC), không dùng múi giờ của máy người dùng.

**Giới hạn đã biết:** ca đêm tan sau 06:00 mà chọn "về trước 08:00" thì theo luật là 08:00 của ngày bắt đầu ca, nên không đạt. Màn hình luôn ghi kèm ngày để ứng viên nhìn ra.

### `JourneyAfterShiftFields.tsx`

Chỉ đổi khi chiều đi là **về nhà**:

- Câu hỏi: "Bạn muốn về nhà trước mấy giờ?"
- Hai lựa chọn: "Không giới hạn" (mặc định) và "Trước" kèm ô `type="time"`. Dưới ô hiện `describeHomeBy`.
- Mã kiểm thử: `journey-home-by-toggle`, `journey-home-by-time`.
- Chưa chọn điểm nhà mà đặt giờ: hiện "Chọn điểm Nhà/Trọ để tính giờ về." và không cho tính (BR-JNY-15).

Chiều **đến trường** giữ ô ngày giờ hiện có, mã `journey-after-deadline`.

Lưu `homeBy: "HH:mm" | ""` trong `JourneyAfterShiftDraft` và tính `mustArriveByAt` lúc gửi yêu cầu. Nhờ vậy khi đổi ngày làm, hạn tự đổi theo. Kiểm thử trình duyệt dòng 2171 và 2241 đang nhập thẳng vào `journey-after-deadline` ở chiều về nhà, cần đổi sang ô mới nhưng giữ nguyên ý kiểm tra.

Bỏ hiển thị "Bắt buộc / Ưu tiên" ở chiều về nhà, luôn gửi `required`. Chiều đến trường giữ nguyên.

### Sắp xếp danh sách (BR-JNY-16)

`compareJourneyOccurrences` hiện so: đạt mốc bắt buộc trước → tổng phút đi lại. Giữ hai mức này và thêm giờ vào ca sớm hơn. Mức cuối là mã việc, so ở `JourneyShiftComparison` vì hàm này không biết mã việc. Thêm kiểm thử cho từng mức.

### Nhãn của mốc bắt buộc

`getJourneyRequirementMeta` đang ghi "Đạt các mốc bắt buộc" dù chỉ có ước tính cơ bản, trái với BR-JNY-08. Thêm tham số `basis`, mặc định `Baseline`:

| | `Baseline` | `Forecast` |
|---|---|---|
| Đạt | Có thể đạt các mốc | Đạt các mốc bắt buộc |
| Không đạt | Có thể không đạt mốc | Không đạt mốc bắt buộc |

Sửa chuỗi tương ứng trong kiểm thử cũ nếu có.

---

## 5. Bước 2.3 — Web: vẽ hai chặng

- `buildRouteFeatures` và lớp `main` tô màu theo `kind`: `TO_SHIFT` `#1847c6`, `AFTER_SHIFT` `#0f766e`. Đổi `line-color` sang biểu thức `match`.
- Panel có một khối cho mỗi chặng: "Đến chỗ làm" và "Về nhà" hoặc "Đến trường". Mỗi khối có danh sách tuyến riêng; `selected` đã lưu theo `kind` từ GĐ 1.
- Thanh thời gian ở đầu panel, chỉ bằng chữ: `17:00 đi → 17:36 đến → 18:00–22:00 làm → 22:20 về tới nhà`. Mã `journey-timeline`.
- Kết quả hạn: "Về trước 22:30: đạt, dư 10 phút" hoặc "Về muộn 15 phút so với 22:30". Có chữ "Có thể" ở đầu khi chặng đó là `Baseline`.
- Khi đã có tuyến thật cho hai chặng thì ẩn đường thẳng A–Việc–B. Giữ ba nhãn A, Việc, B. Đường thẳng chỉ còn dùng khi chưa bấm "Xem đường đi".

Đổi tuyến của chặng đến ca không làm đổi chặng về, vì chặng về bắt đầu từ giờ tan ca.

---

## 6. Bước 2.4 — Các lối vào

### Một cách mở duy nhất

`/jobs?view=map&journeyJob={jobId}` và tùy chọn `&journeyShift={shiftRef}`. URL chỉ có mã việc và mã ca, **không bao giờ có tọa độ**.

File mới `src/utils/journeyLink.ts`:

```ts
export function buildJourneyLink(jobId: number, shiftRef?: string): string
export function parseJourneyLink(params: URLSearchParams): { jobId: number; shiftRef?: string } | null
```

`jobId` phải là số nguyên dương; `shiftRef` phải khớp `^(slot|recurring):[1-9]\d*$`. Sai `jobId` thì trả null, sai `shiftRef` thì bỏ riêng trường đó.

### `JobMapExplorer`

Prop mới `initialJourney?: { jobId: number; shiftRef?: string } | null`. Khi bản đồ sẵn sàng hoặc đã rơi về chế độ không bản đồ:

1. Mở thanh hành trình và gọi `evaluateJourneyNow({ extraJobIds: [jobId] })`. Hàm này đã tính được việc không nằm trong danh sách đang hiện.
2. Có đúng một ca, hoặc `shiftRef` khớp một ca trong kết quả: gọi luôn `open(...)`.
3. Nhiều ca: panel hiện `JourneyVerdictCard` của việc đó để chọn ca.
4. Không có ca vào ngày đang chọn: dùng `nextAvailableWorkDate` và nút "Xem ngày …" đang có.

Chỉ chạy một lần cho mỗi giá trị `initialJourney`, giữ bằng `useRef`. Đổi ngày sau đó không tự chạy lại.

Panel nhận thêm trạng thái "đang chọn ca". Sao chép kết quả của việc đó từ `journeyResult.results` vào trạng thái của panel, vì `journeyResult` bị coi là cũ mỗi khi vùng bản đồ đổi. Chuỗi `signature` của GĐ 1 thêm chiều đi, điểm đến, hạn và dự phòng sau ca. Điểm đi mặc định hiện là trường đầu danh sách, nên panel phải ghi rõ "Đi từ: {nhãn}" kèm nút **Đổi**.

### Nơi đặt nút "Xem đường đi"

| Nơi | Việc |
|---|---|
| `pages/Jobs.tsx` | Đọc `parseJourneyLink(params)` và truyền xuống. Thẻ trong danh sách dưới bản đồ gọi thẳng explorer qua `explorerRef`, không đổi trang |
| `components/HomeStyleJobCard.tsx` | Nút phụ `navigate(buildJourneyLink(job.id))`. Dùng chung cho Trang chủ, việc phù hợp và danh sách. Nút phải chặn sự kiện bấm của cả thẻ |
| `components/JobSearchMapDialog.tsx` | `JourneyVerdictCard` ở dòng 204 nhận `onShowRoute`, gọi explorer trong hộp thoại |
| `pages/JobDetail.tsx` dòng 1348 | Nút chính "Xem đường đi" thay liên kết Google Maps. Giữ "Mở trên Google Maps" thành liên kết chữ nhỏ bên dưới |

Ẩn nút khi việc làm từ xa, thuộc dự án, hoặc không có tọa độ. `JobLocationMap` còn dùng ở trang nhà tuyển dụng nên **không sửa**.

`JobMapExplorerHandle.openJourneyForJob(jobId, shiftRef?)`: thêm tham số tùy chọn và dùng chung luồng ở trên.

---

## 7. Bước 2.5 — Điền sẵn giờ rảnh

File mới `src/utils/journeyFreeTime.ts` (hàm thuần):

```ts
export function suggestFreeTime(
  schedule: JobSeekerScheduleOverviewDto,
  workDate: string,
  shiftStart: string,          // "HH:mm"
): { kind: "suggest"; time: string } | { kind: "conflict"; from: string; to: string } | { kind: "none" }
```

1. Gom giờ bận của thứ tương ứng trong `weeklySchedule` và các `specificBusyDates` đúng ngày.
2. Giờ vào ca nằm trong một khoảng bận → `conflict`.
3. Lấy khoảng bận kết thúc muộn nhất mà vẫn ≤ giờ vào ca → `suggest` với giờ kết thúc đó.
4. Không có → `none`.

Quy tắc dùng:

- Chỉ gọi `getMySchedule()` khi đã đăng nhập vai ứng viên, một lần cho mỗi lần mở bản đồ. Lỗi thì bỏ qua, không báo.
- Chỉ điền khi ứng viên **chưa tự sửa giờ đi**. Dùng cờ `departTimeTouched`.
- Ghi dưới ô giờ: "Theo lịch của bạn, bạn bận đến 16:30." Không viết "bạn tan học", vì lịch không lưu lý do.
- `conflict`: "Ca này trùng giờ bạn đã đánh dấu bận (14:00–16:30)." Chỉ cảnh báo, không chặn.

| Lịch | Giờ vào ca | Kết quả |
|---|---|---|
| Bận 13:00–14:30 và 14:30–16:30 | 18:00 | Gợi ý 16:30 |
| Bận 19:00–21:00 | 18:00 | none |
| Bận 17:00–19:00 | 18:00 | conflict |
| Bận đến 18:00 | 18:00 | Gợi ý 18:00 |
| Ngày bận đột xuất đến 17:00, lịch tuần đến 15:00 | 18:00 | Gợi ý 17:00 |

---

## 8. Kiểm thử trình duyệt

1. `/jobs?view=map&journeyJob=301` mở đúng việc, chỉ gọi `evaluate` một lần.
2. Kèm `journeyShift=slot:9` thì gọi luôn `route-plan` cho ca đó.
3. `journeyJob=abc` → bản đồ mở bình thường.
4. Từ thẻ việc phù hợp ở Trang chủ, thẻ việc và trang chi tiết đều đến cùng địa chỉ.
5. Đặt "về trước 01:00" → yêu cầu có `mustArriveByAt` là ngày hôm sau.
6. Đổi ngày làm → hạn đổi theo.
7. Khách không có lời gọi nào đến API lịch.
8. Không có lời gọi `PUT`, `POST`, `DELETE` nào đến `/job-seekers/me/schedule`.

## 9. Xong khi

- Bốn nơi đặt nút mở cùng một màn hành trình và đúng việc.
- Chặng về tính theo giờ tan ca, đúng cả khi qua nửa đêm.
- `git diff` không có `pages/seeker/Schedule.tsx`, `api/schedules.ts` hay backend của lịch.

**Lượt TomTom:** tối đa 3 lượt mỗi lần bấm, chưa tính lần thử lại.
