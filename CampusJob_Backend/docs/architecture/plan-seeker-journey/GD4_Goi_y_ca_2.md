# GĐ 4. Gợi ý ca 2

[Về kế hoạch tổng](../PLAN_Seeker_Journey_On_Map.md) · Luật: BR-JNY-17 đến 22, 36 đến 42 · Cần GĐ 2 · Không đổi cơ sở dữ liệu

Chia hai phần, duyệt riêng: **4A** ca theo ngày, **4B** việc hằng tuần và lịch ở giữa. 4B rủi ro nhất trong cả kế hoạch, nên để Opus làm hoặc xem kỹ từng bước.

## 1. Kết quả cần có

Đã chọn ca 1, ứng viên thấy tối đa 5 ca làm thêm được sau đó, kèm tiền, phút đi lại và giờ về tăng thêm. Chọn một ca thì bản đồ vẽ đủ chuỗi.

Danh sách gợi ý dùng ước tính cơ bản nên **không tốn lượt TomTom** và chỉ ghi "Có thể". Chọn một ca mới gọi TomTom.

## 2. Đọc trước khi viết code

| File | Để lấy gì |
|---|---|
| `Application/Features/Applications/ApplicationWorkSchedule.cs` | `Overlaps`, `OverlapsBusyDate`, `GetRecurringDays`: dùng nguyên |
| `Application/Features/Matching/Services/MatchingCoordinator.cs` dòng 331–362 | Cách đổi lịch bận tuần thành ca giả để so trùng |
| `Domain/Rules/ShiftTimeRules.cs`, `Application/Common/Time/VietnamTimeHelper.cs` | Khoảng giờ ca, ngày hằng tuần |
| `EvaluateJourneyHandler.cs` | Trần ma trận, gom địa điểm, còn chỗ |
| `IJobDiscoveryReadRepository.cs`, `IJobSeekerRepository.cs`, `IApplicationRepository.cs` | Hàm đọc dữ liệu |

---

# Phần 4A. Ca theo ngày

## 3. Bước 4A.1 — Luật ghép ca (hàm thuần)

File mới `Application/Features/Journeys/SecondShift/SecondShiftRules.cs`:

```csharp
public sealed record ShiftOccurrence(DateOnly WorkDate, DateTime StartLocal, DateTime EndLocal);

public static class SecondShiftRules
{
    public const int MaxShiftsPerDay = 2;
    public const int MaxSuggestions = 5;
    public const double SearchRadiusKm = 10;
    public static bool IsAllowedRest(int minutes);                       // 0, 15, 30, 60

    public static ShiftOccurrence ToOccurrence(DateOnly workDate, TimeSpan start, TimeSpan end);

    /// Cùng ngày bắt đầu và ca 2 vào sau khi ca 1 tan.
    public static bool IsAfterFirst(ShiftOccurrence first, ShiftOccurrence second);

    /// Dư = giờ vào ca 2 − giờ tan ca 1 − đi − nghỉ. Âm là không đủ.
    public static int DirectSlackMinutes(ShiftOccurrence first, ShiftOccurrence second, int travelMin, int restMin);

    /// Từ 00:00 đến hết 06:00 là ngày hôm sau.
    public static DateTime ResolveHomeBy(DateOnly workDate, TimeSpan homeBy);
}
```

Hệ quả cần có kiểm thử: ca 1 qua đêm (22:00–02:00) thì **không có ca 2**, vì ca 2 phải bắt đầu cùng ngày mà lại sau 02:00 hôm sau.

File mới `Application/Features/Journeys/SecondShift/SeekerCalendar.cs`:

```csharp
public sealed record SeekerCalendar(
    IReadOnlyList<JobApplication> Applications,              // mọi đơn của ứng viên
    IReadOnlyList<JobSeekerSchedule> Weekly,
    IReadOnlyList<JobSeekerSpecificBusyDate> SpecificDates)
{
    bool HasApplied(long jobId, long? slotId, long? recurringId);      // mọi trạng thái
    bool ConflictsWithConfirmed(JobApplication target, JobApplication? except);
    bool ConflictsWithWeekly(JobApplication target, DateOnly from, DateOnly to);
    IReadOnlyList<DateOnly> SpecificDatesHit(JobApplication target);
    int ConfirmedShiftsOn(DateOnly date, JobApplication? except);       // không tính dự án
    IReadOnlyList<(DateTime Start, DateTime End)> BusyBlocks(DateOnly date);
}
```

- `ConflictsWithWeekly` chép cách làm của `MatchingCoordinator.WeeklyConflict` (ca giả hằng tuần, `StartDate = from − 1`, `EndDate = to + 1`, thứ = `(int)DayOfWeek + 1`). Không sửa `MatchingCoordinator`, không sửa code lịch.
- `HasApplied` tính mọi trạng thái, vì hệ thống không cho ứng tuyển lại đúng ca đó.
- `BusyBlocks` gồm lịch tuần và ngày bận đột xuất, đã gộp khoảng chồng hoặc liền nhau.

| Kiểm thử | Kết quả |
|---|---|
| Ca 1 tan 17:00, đi 25, nghỉ 15, ca 2 vào 17:40 | Dư 0, nhận |
| Như trên, ca 2 vào 17:39 | Dư −1, loại |
| Cùng chỗ làm, đi 0, nghỉ 0, ca 2 vào đúng 17:00 | Nhận |
| `ResolveHomeBy` với 00:00, 06:00, 06:01, 22:30 | Khớp bảng của `resolveHomeBy` ở GĐ 2 |
| Lịch bận 22:00–02:00 tối thứ Hai, ca thứ Ba 01:00–05:00 | Trùng |
| Chủ nhật | `DayOfWeek` 6 đổi thành 7 |

---

## 4. Bước 4A.2 — API `POST /api/journeys/second-shift-suggestions`

### DTO (`DTOs/SecondShiftDtos.cs`)

```csharp
public sealed record FirstShiftInputDto(long JobId, string ShiftRef, DateOnly WorkDate);

public sealed record SuggestSecondShiftRequest(
    FirstShiftInputDto First,
    string TravelMode = "moto",
    int RestMinutes = 15,
    JourneyOriginInputDto? Home = null,
    TimeSpan? HomeBy = null);

public sealed record SecondShiftSuggestionDto(
    long JobId, string Title, string CompanyName, string Address,
    double Latitude, double Longitude,
    JobType JobType, string ShiftRef, string? ShiftName,
    DateOnly WorkDate, string StartLocal, string EndLocal, bool IsOvernight, int RemainingSlots,
    int TravelMin, int? TravelMeters, int SlackMin,
    string? HomeArrivalLocal,
    int AddedWorkMinutes,
    int? AddedTravelMin,        // đi giữa hai ca + về từ ca 2 − về từ ca 1; không có điểm nhà thì chỉ tính đi giữa hai ca
    int? LaterHomeMin,
    decimal? AddedPay, string SalaryLabel,
    IReadOnlyList<string> Warnings);

public sealed record SuggestSecondShiftResponse(
    string Status,              // OK | EMPTY | DAY_FULL | NOT_SUPPORTED | ROUTE_UNAVAILABLE
    string? StatusText,
    bool ScheduleChecked,
    int HiddenByBusyBetween,
    string EstimateDisclaimer,
    IReadOnlyList<SecondShiftSuggestionDto> Suggestions);
```

### `SuggestSecondShiftHandler`, thứ tự từ rẻ đến tốn

**1. Kiểm tra đầu vào.** Nghỉ phải là 0, 15, 30, 60. Có `HomeBy` mà không có `Home` → "Chọn điểm Nhà/Trọ để tính giờ về." Tọa độ và phương tiện dùng `JourneyRequestRules` của GĐ 1.

**2. Ca 1.** Đọc và kiểm tra như `route-plan`. Dự án, từ xa → `NOT_SUPPORTED`. Riêng việc còn chỗ: ca 1 đã hết chỗ nhưng ứng viên **đã ứng tuyển** thì vẫn cho gợi ý.

**3. Người dùng.** Đã đăng nhập, vai ứng viên, tài khoản hoạt động thì nạp `SeekerCalendar` và `ScheduleChecked = true`. Còn lại coi như khách: bỏ các bước kiểm tra lịch và đơn, `ScheduleChecked = false`.

**4. Giới hạn ngày.** `ConfirmedShiftsOn(ngày, trừ ca 1) ≥ 1` → `DAY_FULL`: "Ngày này bạn đã có đủ 2 ca." Chỉ tính ca đã xác nhận, không tính đơn đang chờ.

**5. Lấy ứng viên ca 2.** `GetPublicDiscoveryCandidatesAsync` với `JobType = SpecificShift`, `WorkDate`, khung 10 km quanh **chỗ làm ca 1** (`ComputeRadiusBoundingBox`). Chỉ dùng `OnsiteJobs`.

**6. Lọc không cần bản đồ**, theo thứ tự: có tọa độ hợp lệ → khoảng cách thẳng ≤ 10 km → đúng ngày và `IsAfterFirst` → khoảng trống ≥ nghỉ → còn chỗ → chưa ứng tuyển → không trùng ca đã xác nhận, lịch tuần, ngày bận. Có lịch bận nằm giữa hai ca thì loại và tăng `HiddenByBusyBetween`; 4B sẽ xử lý.

**7. Thời gian đi**, gom theo địa điểm, ưu tiên gần ca 1:

| | Ô ma trận | Số địa điểm tối đa |
|---|---|---|
| Không có điểm nhà | n | 40 |
| Có điểm nhà | n (ca 1 → ca 2) + n (ca 2 → nhà) + 1 (ca 1 → nhà) | 19 |

Trần lấy từ cùng nguồn cấu hình với `EvaluateJourneyHandler`. Hai lời gọi chạy song song. Điểm nhà gắn `IsPrivate: true`.

**8. Loại** khi `DirectSlackMinutes < 0`, không có đường, hoặc về sau `HomeBy`. Mọi chặng đều lỗi → `ROUTE_UNAVAILABLE`.

**9. Sắp xếp** (BR-JNY-16): tổng phút đi (giữa hai ca + về) tăng dần → giờ vào ca sớm hơn → mã việc → mã ca. Lấy 5.

**10. Phần tăng thêm:**

| Loại lương | `AddedPay` |
|---|---|
| `Hourly` | lương × số giờ ca 2 |
| `Shift`, `Daily` | lương |
| `Monthly`, `Project`, hoặc không có lương | null, chỉ hiện `SalaryLabel` |

`SalaryLabel` dùng `JobDiscoverySalaryFormatter.FormatCompact`.

Controller: `[AllowAnonymous]`, giới hạn `JourneyEvaluate` sẵn có. Có tọa độ nhà nên phải là POST.

### Kiểm thử handler

| # | Trường hợp | Kết quả |
|---|---|---|
| 1 | Ví dụ đặc tả: tan 17:00, đi 25, nghỉ 15, ca 2 18:00–21:00, về 20 | Dư 20, về 21:20 |
| 2 | Như trên, về trước 21:20 / 21:19 | Nhận / loại |
| 3 | 6 ca hợp lệ | Trả 5, đúng thứ tự |
| 4 | Đã có 1 ca khác xác nhận trong ngày | `DAY_FULL`, không gọi bản đồ |
| 5 | Ca đó ở ngày khác | Vẫn gợi ý |
| 6 | Đơn đang chờ trong ngày | Vẫn gợi ý |
| 7 | Đã ứng tuyển, kể cả đã bị từ chối | Loại đúng ca đó |
| 8 | Bận 17:30–17:50, ca 2 18:00 | Loại, `HiddenByBusyBetween` = 1 |
| 9 | Khách | `ScheduleChecked = false`, không đọc lịch |
| 10 | Tài khoản nhà tuyển dụng | Như khách |
| 11 | Ca 1 qua đêm | `EMPTY` |
| 12 | Lương tháng | `AddedPay` null, có `SalaryLabel` |
| 13 | 30 địa điểm, có điểm nhà | Chỉ tính 19, gần nhất trước |
| 14 | Dự án trong danh sách ứng viên | Không bao giờ xuất hiện |
| 15 | Provider giả của TomTom | Được gọi 0 lần |

---

## 5. Bước 4A.3 — `route-plan` có ca 2

Thêm vào yêu cầu: `SecondShiftInputDto? SecondShift = null` với `(long JobId, string ShiftRef, int RestMinutes)`.

- Chặng mới `BETWEEN_SHIFTS`: từ việc 1 đến việc 2, `DepartAt` = giờ tan ca 1.
- Kết luận bằng `EvaluateSingleOccurrence` với giờ đi = giờ tan ca 1 và `bufferMinutes = RestMinutes`: đủ nghỉ → `ON_TIME_WITH_BUFFER`, thiếu nghỉ nhưng kịp → `SHORT_BUFFER`, không kịp → `LATE`.
- Chặng `AFTER_SHIFT` đổi thành từ **việc 2**, xuất phát lúc tan ca 2. Hạn về nhà xét theo ca 2.
- Thêm `string? LatestDepartLocal` vào `JourneyRouteLegDto`. Với chặng giữa hai ca: giờ vào ca 2 − `BufferMinutes` − phút đi của r0. GĐ 5 dùng số này để nhắc. Ví dụ: 18:00 − 10 − 25 = 17:25.
- Ca 2 không hợp lệ hoặc không còn chỗ: vẫn trả đủ ca 1, kèm `SecondShiftStatusText`.
- Hai việc cùng chỗ (≤ 15 m): chặng giữa 0 phút, không gọi dịch vụ.

Kiểm thử: chuỗi 3 chặng đúng giờ xuất phát; hạn về tính theo ca 2; ca 2 hết chỗ thì ca 1 vẫn đủ; tổng số lần gọi provider là 4.

## 6. Bước 4A.4 — Web

File mới `src/components/map/SecondShiftPanel.tsx`, nằm cuối `JourneyRoutePanel`, và `useSecondShift.ts` (cùng kiểu với `useJourneyRoutePlan`). API: `journeysApi.suggestSecondShift`.

- Tiêu đề: "Làm thêm một ca trong ngày". Chỉ tải khi bấm "Tìm ca làm thêm".
- "Nghỉ giữa hai ca": Không nghỉ / 15 phút / 30 phút / 1 giờ. Mặc định 15.
- Giờ về nhà dùng lại ô của GĐ 2.
- Mỗi gợi ý: tên việc, giờ ca, "Có thể kịp, dư 20 phút", "+3 giờ · +105.000đ · đi thêm 25 phút · về muộn hơn 4 giờ 20 phút".
- Chọn một gợi ý: gọi `route-plan` có `secondShift`. Màu chặng giữa `#b45309`.
- Thanh thời gian: `… 13:00–17:00 làm ca 1 → 17:25 đến ca 2 → nghỉ → 18:00–21:00 làm ca 2 → 21:20 về tới nhà`.
- "Bỏ ca 2" quay về hành trình một ca, không gọi lại phần gợi ý.
- Nút "Ứng tuyển ca 2" mở `/job/{id}`. Lưu cặp để GĐ 5.

| Tình huống | Câu |
|---|---|
| Khách | "Chưa đối chiếu với lịch của bạn. Đăng nhập để kiểm tra trùng lịch." |
| `EMPTY` | "Không có ca nào vừa giờ sau ca này." |
| `HiddenByBusyBetween > 0` | "Có {n} ca bị ẩn vì bạn có lịch bận ở giữa." |
| Luôn hiện dưới danh sách | "Chưa tính kẹt xe. Chọn một ca để xem dự báo." |

Mã kiểm thử: `second-shift-find`, `second-shift-rest`, `second-shift-option-{shiftRef}`, `second-shift-remove`.

Kiểm thử trình duyệt: tìm, đổi thời gian nghỉ thì tải lại, chọn thì vẽ đủ chuỗi, bỏ ca 2, câu dành cho khách, đổi ca 1 thì xóa ca 2.

**Lượt TomTom:** chọn một ca 2 tốn tối đa 4 lượt.

**→ Dừng, chủ dự án duyệt 4A.**

---

# Phần 4B. Việc hằng tuần và lịch ở giữa

## 7. Bước 4B.1 — Ghép theo tuần (hàm thuần)

File mới `SecondShift/WeeklyPairPlanner.cs`:

```csharp
public sealed record PairDay(
    int IsoDay,                    // 1 = thứ Hai … 7 = Chủ nhật
    DateOnly SampleDate,           // buổi gần nhất của thứ này
    ShiftOccurrence? First,        // null: thứ này chỉ có ca 2
    ShiftOccurrence Second,
    (DateTime Start, DateTime End)? BusyBetween);

public static IReadOnlyList<PairDay> Build(JobApplication first, JobApplication second,
    DateOnly today, SeekerCalendar? calendar);
```

- Ca 2 theo ngày: đúng một `PairDay`. Ca 2 hằng tuần: một `PairDay` cho mỗi thứ của ca 2.
- Thứ có cả hai ca khi: ca 1 có buổi trùng ngày với ít nhất một buổi của ca 2 từ hôm nay trở đi. `SampleDate` là ngày trùng gần nhất.
- `BusyBetween`: các khoảng bận nằm trong (tan ca 1, vào ca 2), gộp thành **một khối** từ khoảng đầu đến khoảng cuối.

Ca 2 hằng tuần được nhận khi **tất cả** đều đúng (BR-JNY-36, 37):

1. Có buổi vào đúng ngày đang xem của ca 1.
2. Mọi thứ có cả hai ca đều `IsAfterFirst`, đủ khoảng trống.
3. Không trùng ca đã xác nhận nào trong suốt thời gian diễn ra (`Overlaps`).
4. Không trùng lịch bận hằng tuần.
5. Không ngày nào vượt 2 ca, tính cả ca đã xác nhận khác. Duyệt từng buổi của ca 2, tối đa 400 ngày.
6. Đạt giờ về nhà nếu có đặt.

Ngày bận đột xuất trùng vài buổi: vẫn nhận, thêm cảnh báo "Trùng ngày bận: 05/01, 12/01" (BR-JNY-38). Quá 5 ngày thì ghi 5 ngày đầu và "và N ngày khác". Ca theo ngày thì vẫn loại.

**Giới hạn đã biết:** không tính thời gian đi giữa ca 2 và một ca đã xác nhận khác không phải ca 1.

| Kiểm thử | Kết quả |
|---|---|
| Đủ 4 cách ghép ở mục 3.7 của đặc tả | Số `PairDay` đúng |
| Ca 1 T2–T6, ca 2 T2, T4, T7 | T7 có `First = null` |
| Trùng lịch bận ở riêng thứ Tư | Loại cả việc |
| Thiếu 1 phút ở riêng thứ Sáu | Loại cả việc |
| Ca 1 kết thúc 31/01, ca 2 đến 28/02 | Nhận, có khoảng làm song song đến 31/01 |
| Ca 1 theo ngày 29/12, ca 2 hằng tuần không có buổi 29/12 | Không gợi ý |

## 8. Bước 4B.2 — Lịch bận ở giữa

Lịch không lưu địa điểm, nên phải hỏi: **"Lúc đó bạn ở đâu?"** Thêm vào yêu cầu gợi ý:

```csharp
JourneyOriginInputDto? School = null,
IReadOnlyList<MidStopInputDto>? MidStops = null

public sealed record MidStopInputDto(int IsoDay, string Place);   // SCHOOL | HOME | STAY
```

Với khối bận [B1, B2] giữa hai ca:

| Nơi | Điều kiện |
|---|---|
| `SCHOOL`, `HOME` | `tan1 + đi(ca1→nơi) ≤ B1` **và** `B2 + đi(nơi→ca2) + nghỉ ≤ vào2` |
| `STAY` (không cần đến nơi nào) | Đi thẳng ca 1 → ca 2 vừa khoảng trước hoặc khoảng sau: `tan1 + đi ≤ B1` và `B2 + nghỉ ≤ vào2`, **hoặc** `B2 + đi + nghỉ ≤ vào2` |

- Chọn `SCHOOL` mà không có `School`, hoặc `HOME` mà không có `Home` → `ValidationException`.
- Thứ chưa trả lời: chưa kết luận ca đó. Trả `MidStopQuestions: [{ isoDay, dayLabel, busyFrom, busyTo }]` và số ca đang chờ câu trả lời, thay cho `HiddenByBusyBetween`.
- Ô ma trận thêm cột trường → ca 2, nhà → ca 2 và 2 ô ca 1 → trường, ca 1 → nhà. Số địa điểm tối đa = `(40 − số ô cố định) / số cột đang dùng`, làm tròn xuống.

| Kiểm thử: ca 1 8–13, bận 14–16, ca 2 17–21, nghỉ 15 | Kết quả |
|---|---|
| Trường, đi 60 và 45 phút | Nhận |
| Trường, đi 61 và 45 phút | Loại |
| Trường, đi 60 và 46 phút | Loại |
| `STAY`, đi thẳng 60 phút | Nhận (đi trước giờ bận, còn 60 phút sau giờ bận ≥ 15 nghỉ) |
| `STAY`, đi thẳng 61 phút | Loại |
| T2, T4 trả lời Trường, T6 chưa trả lời | Chưa kết luận, hỏi riêng T6 |
| Tổng giờ mỗi tuần | 45 |

`route-plan` cũng nhận `MidStop` cho buổi đang xem: chặng giữa tách thành `TO_MID_STOP` và `FROM_MID_STOP`; `STAY` giữ một chặng `BETWEEN_SHIFTS` và chọn giờ xuất phát theo nhánh thỏa điều kiện.

## 9. Bước 4B.3 — API `POST /api/journeys/weekly-check`

Chỉ chạy khi bấm **"Kiểm tra cả tuần"**.

- Yêu cầu: `First`, `Second (JobId, ShiftRef)`, `TravelMode`, `RestMinutes`, `Home`, `HomeBy`, `School`, `MidStops`.
- Dựng `PairDay` lại ở backend và tính ước tính cơ bản trước. Chặng nào còn dư **≥ 60 phút** thì bỏ qua, ghi `AMPLE`.
- Các chặng còn lại gọi `ITrafficRouteProvider` theo giờ thật của `SampleDate`, tối đa 3 lời gọi cùng lúc, `MaxRoutes = 1`, không chỉ dẫn.
- Chặng về chỉ kiểm tra khi có `HomeBy`. Nhiều nhất 7 thứ × 3 chặng = 21 lượt.
- Giới hạn riêng `JourneyWeeklyCheck`: 5 lần/phút/IP.

```csharp
public sealed record WeeklyCheckDayDto(int IsoDay, string DayLabel, DateOnly SampleDate, bool HasFirstShift,
    string Verdict,                          // OK | FAIL | POSSIBLE | UNKNOWN
    IReadOnlyList<WeeklyCheckLegDto> Legs);
public sealed record WeeklyCheckLegDto(string Kind, string Basis, int? DurationMin, int? SlackMin, string Status); // OK | AMPLE | FAIL | UNKNOWN
public sealed record WeeklyCheckResponse(string Overall, string OverallText, IReadOnlyList<WeeklyCheckDayDto> Days);
```

| Điều kiện | `OverallText` |
|---|---|
| Mọi chặng `OK` bằng Forecast hoặc `AMPLE` | "Kịp giờ cả tuần" |
| Có chặng `FAIL` | "Không kịp vào {các thứ}" |
| Có chặng chỉ có Baseline hoặc lỗi | "Có thể hợp cả tuần. Chưa kiểm tra được: {các thứ}" |

`AMPLE` được tính là đã kiểm tra, để không tốn lượt cho chặng chắc chắn đủ; bảng vẫn ghi "Dư trên 60 phút". Thứ chỉ có ca 2 hiện "Chỉ có ca 2".

## 10. Bước 4B.4 — Web

- Mở rộng danh sách gợi ý với nhãn "Hằng tuần", các thứ và ngày kết thúc.
- Câu hỏi giữa ca: "Thứ Hai, bạn bận 14:00–16:00. Lúc đó bạn ở đâu?" với ba nút Ở trường / Ở nhà / Không cần di chuyển, và ô "Áp dụng cho mọi thứ có cùng giờ".
- `SecondShiftWeekTable.tsx`: mỗi dòng một thứ, cột Đi, Dư, Kết quả. Mặc định chỉ có buổi đang xem; nút "Kiểm tra cả tuần" điền phần còn lại.
- Trước khi ứng tuyển việc hằng tuần, hiện hộp cam kết (BR-JNY-42): "Bạn sẽ làm **T2, T3, T4, T5, T6** đến hết **28/02/2027**, tổng **45 giờ mỗi tuần** cho cả hai việc." Hộp này cũng dùng ở GĐ 5 trước khi xác nhận lời mời.
- Ca 1 chỉ một buổi, ca 2 hằng tuần: "Ca 1 chỉ có ngày 29/12. Ca 2 kéo dài đến 28/02/2027."

## 11. Xong khi

- Đúng cả 4 cách ghép và ví dụ 8–13, 14–16, 17–21.
- Dự án không bao giờ được gợi ý, không tính vào giới hạn 2 ca.
- Ứng viên vẫn tự ứng tuyển ca khác được dù ngày đã đủ 2 ca.
- Không có thay đổi nào trong code hoặc bảng của chức năng lịch, và `MatchingCoordinator` không bị sửa.
