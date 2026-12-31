# GĐ 1. Đường đi một chặng

[Về kế hoạch tổng](../PLAN_Seeker_Journey_On_Map.md) · Luật: BR-JNY-05, 07 đến 11 · Không đổi cơ sở dữ liệu

## 1. Kết quả cần có

Ứng viên đã chọn điểm đi, ngày, giờ trên bản đồ web. Bấm **"Xem đường đi"** ở một ca thì thấy:

- Tối đa 3 tuyến theo đường thật. Đổi tuyến thì km, phút, giờ đến và kết luận đổi theo.
- Phút dự báo theo ngày giờ đi, và phút khi đường thoáng.
- Kết luận và giờ rời muộn nhất.
- Không có dự báo thì vẫn có một tuyến dự phòng, chỉ ghi "Có thể kịp" và nêu lý do.

**Chưa làm:** chặng sau ca, giờ về nhà, ba lối vào (GĐ 2); ca 2, lời nhắc, mobile; đổi nền bản đồ.

## 2. Đọc trước khi viết code

| File | Để lấy gì |
|---|---|
| `Infrastructure/Integrations/TrackAsia/TrackAsiaRouteProvider.cs` | Mẫu gọi HTTP, audit, làm tròn phút, kiểm tra tọa độ, không ghi URL |
| `Application/Abstractions/ExternalServices/IRouteEstimateProvider.cs` | `RoutePoint`, `RouteTravelMode`, `RouteEstimateBasis`, `RouteLegEstimate` |
| `Application/Features/Journeys/JourneyShiftEvaluator.cs` | Hàm kết luận, dùng lại nguyên vẹn |
| `Application/Features/Journeys/Queries/EvaluateJourney/EvaluateJourneyHandler.cs` | Cách đọc `shiftRef`, kiểm tra tin công khai, còn chỗ, buổi hằng tuần |
| `tests/CampusJob.Integration.Tests/TrackAsiaRouteProviderTests.cs` | `FakeHttpMessageHandler` |
| `tests/CampusJob.Application.Tests/JourneyEvaluationMilestone3Tests.cs` | `StubClock`, `StubDiscoveryRepo` (khoảng dòng 742) |
| Web: `src/api/journeys.ts`, `src/components/map/JourneyVerdictCard.tsx`, `JobMapExplorer.tsx` dòng 425–710, 1675–1712, 3148–3165 | Kiểu dữ liệu, luồng tính hiện tại, lớp vẽ `cjs-journey-link` |

Đường dẫn backend tính từ `CampusJob_Backend/src/CampusJob.{Application,Infrastructure,API}`.

---

## 3. Bước 1.1 — Kiểu dữ liệu và mã hóa tuyến

### File mới: `Application/Abstractions/ExternalServices/ITrafficRouteProvider.cs`

```csharp
public enum TrafficRouteStatus { Ok, NoRoute, Unavailable }

public enum TrafficFallbackReason { None, NotConfigured, DailyLimitReached, ProviderError }

/// Đúng một trong hai: DepartAt hoặc ArriveAt.
public sealed record TrafficRouteRequest(
    RoutePoint Origin,
    RoutePoint Destination,
    RouteTravelMode Mode,
    DateTimeOffset? DepartAt = null,
    DateTimeOffset? ArriveAt = null,
    int MaxRoutes = 3,
    bool IncludeSteps = true);

public sealed record TrafficRouteStep(string Text, int DistanceMeters);

public sealed record TrafficRoute(
    int DistanceMeters,
    int DurationMin,
    int? FreeFlowMin,
    DateTimeOffset? DepartAt,
    string Polyline,
    IReadOnlyList<TrafficRouteStep> Steps);

public sealed record TrafficRouteResult(
    TrafficRouteStatus Status,
    RouteEstimateBasis Basis,
    IReadOnlyList<TrafficRoute> Routes,
    TrafficFallbackReason FallbackReason,
    string Provider);

public interface ITrafficRouteProvider
{
    Task<TrafficRouteResult> GetRoutesAsync(TrafficRouteRequest request, CancellationToken cancellationToken = default);
}
```

- `DistanceMeters` của một `TrafficRouteStep` là quãng đường **từ bước đó đến bước kế tiếp**; bước cuối là 0.
- Cả hai hoặc không có `DepartAt`/`ArriveAt`: ném `ArgumentException`. Đây là lỗi lập trình, không phải lỗi người dùng.

### File mới: `Application/Common/Geo/PolylineCodec.cs`

`public static string Encode(IReadOnlyList<(double Latitude, double Longitude)> points)` theo thuật toán Google polyline, độ chính xác 5 chữ số. TrackAsia đã trả đúng dạng này (đã giải mã thử: điểm đầu 21.03673, 105.7825), nên cả hai nguồn dùng chung một dạng và web chỉ cần một hàm giải mã.

### Kiểm thử (`Application.Tests/PolylineCodecTests.cs`)

| Đầu vào | Kết quả |
|---|---|
| (38.5, −120.2), (40.7, −120.95), (43.252, −126.453) | ``_p~iF~ps|U_ulLnnqC_mqNvxq`@`` |
| Danh sách rỗng | Chuỗi rỗng |

---

## 4. Bước 1.2 — TomTom

### File mới: `Infrastructure/Integrations/TomTom/TomTomSettings.cs`

```csharp
public sealed class TomTomSettings
{
    public const string SectionName = "TomTom";
    public string BaseUrl { get; set; } = "https://api.tomtom.com";
    public string ApiKey { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 6;       // cho mỗi lần gọi
    public int TotalBudgetSeconds { get; set; } = 10;  // gồm cả lần thử lại
    public int DailyRequestLimit { get; set; } = 600;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && ApiKey != "your-tomtom-api-key";
}
```

### File mới: `Infrastructure/Integrations/TomTom/RedisTomTomDailyBudget.cs`

```csharp
public interface ITomTomDailyBudget { Task<TomTomBudgetResult> TryConsumeAsync(CancellationToken ct); }
public enum TomTomBudgetResult { Allowed, LimitReached, Unavailable }
```

- Interface này nằm ở Infrastructure, Application không cần biết.
- Khóa Redis: `{Redis:InstanceName}tomtom:requests:{yyyyMMdd theo giờ Việt Nam}`. Ngày lấy từ `IClock`.
- Tăng và đặt hạn trong **một** lệnh Lua, theo cách `RedisGoogleSignInTicketStore` đang chạy script:

```lua
local n = redis.call('INCR', KEYS[1])
if n == 1 then redis.call('EXPIRE', KEYS[1], ARGV[1]) end
return n
```

- `ARGV[1]` = 172800 (48 giờ). `n > DailyRequestLimit` → `LimitReached`.
- `RedisException`, `TimeoutException` hoặc `!redis.IsConnected` → `Unavailable`, ghi một cảnh báo không kèm dữ liệu người dùng.
- `ICacheService` không có lệnh tăng nguyên tử nên **không dùng** cho việc này.

### File mới: `Infrastructure/Integrations/TomTom/TomTomRouteProvider.cs`

Constructor: `(HttpClient, IOptions<TomTomSettings>, ITomTomDailyBudget, IClock, ILogger<TomTomRouteProvider>, ISystemAudit? = null)`.

Địa chỉ gọi:

```
GET {BaseUrl}/routing/1/calculateRoute/{lat},{lng}:{lat},{lng}/json
    ?key=…&traffic=true&computeTravelTimeFor=all
    &travelMode=motorcycle|pedestrian
    &maxAlternatives={MaxRoutes-1}
    &departAt=2026-12-29T17:30:00%2B07:00     (hoặc arriveAt)
    &instructionsType=coded                    (chỉ khi IncludeSteps)
```

- Tọa độ in bằng `CultureInfo.InvariantCulture`, 6 chữ số. Thời gian đổi sang múi giờ +07:00 rồi `Uri.EscapeDataString`.
- `Moto` → `motorcycle`, `Walk` → `pedestrian`. Cả hai đã gọi thử thành công ở Hà Nội.

Thứ tự xử lý:

1. `!IsConfigured` → `Unavailable`, `NotConfigured`. Không gọi mạng, không đếm lượt.
2. `TryConsumeAsync`: `LimitReached` → `DailyLimitReached`; `Unavailable` → `ProviderError`.
3. Gọi HTTP với thời gian chờ `TimeoutSeconds` qua `ExternalAudit.RunAsync(_audit, "TomTom", "CalculateRoute", …)`.
4. Đọc kết quả theo bảng dưới.

| Phản hồi | Xử lý |
|---|---|
| 200 có `routes` | Đọc tuyến |
| 200 nhưng không có `routes` hoặc JSON hỏng | `ProviderError` |
| 400, `detailedError.code` là `MAP_MATCHING_FAILURE` hoặc `NO_ROUTE_FOUND` | `NoRoute`, `Basis = Forecast` |
| 400 khác | `ProviderError`; log mã lỗi, không log nội dung |
| 401, 403 | `ProviderError`, không thử lại; log mức Error "TomTom từ chối khóa, kiểm tra cấu hình" |
| 429, 5xx, hết thời gian chờ, lỗi mạng | Thử lại **một** lần sau 300 ms nếu tổng thời gian còn dưới `TotalBudgetSeconds`. Lần thử lại cũng phải `TryConsumeAsync` |
| Người dùng hủy yêu cầu | Ném lại `OperationCanceledException`, không coi là lỗi TomTom |

`MAP_MATCHING_FAILURE` đã thấy khi gọi thật với điểm ngoài biển. `NO_ROUTE_FOUND` lấy từ tài liệu, chưa gặp thật.

Đọc một tuyến:

| Trường | Nguồn |
|---|---|
| `DistanceMeters` | `summary.lengthInMeters` |
| `DurationMin` | `ceil(summary.travelTimeInSeconds / 60)`, tối thiểu 1 |
| `FreeFlowMin` | `ceil(summary.noTrafficTravelTimeInSeconds / 60)`, thiếu thì null |
| `DepartAt` | `summary.departureTime` |
| `Polyline` | `PolylineCodec.Encode` của toàn bộ `legs[].points[]` |
| `Steps` | Bước 1.4 |

`Basis = Forecast`, `Provider = "TomTom"`. Giữ thứ tự TomTom trả về; tuyến đầu là tuyến đề xuất. Bỏ tuyến có dưới 2 điểm.

### Kiểm thử (`Integration.Tests/TomTomRouteProviderTests.cs`, phản hồi giả)

| # | Trường hợp | Kết quả |
|---|---|---|
| 1 | 3 tuyến, 2106 giây, thoáng 1363 giây | 3 tuyến; tuyến đầu 36 phút, thoáng 23 phút |
| 2 | `DepartAt` 17:30 giờ Việt Nam đưa vào dạng UTC | URL có `departAt=…17%3A30%3A00%2B07%3A00` |
| 3 | `ArriveAt` | URL có `arriveAt`, không có `departAt` |
| 4 | Không có khóa, và khóa mẫu | `NotConfigured`, số lần gọi HTTP bằng 0 |
| 5 | Vượt trần | `DailyLimitReached`, số lần gọi HTTP bằng 0 |
| 6 | 403 | Gọi đúng 1 lần |
| 7 | 429 rồi 200 | Gọi 2 lần, trả `Ok`, trừ 2 lượt |
| 8 | 503 hai lần | Gọi 2 lần, `ProviderError` |
| 9 | 400 `MAP_MATCHING_FAILURE` | `NoRoute` |
| 10 | JSON hỏng | `ProviderError`, không ném lỗi |
| 11 | Người gọi hủy | Ném `OperationCanceledException` |
| 12 | Bắt toàn bộ log của các ca trên | Không chứa khóa, không chứa tọa độ |

---

## 5. Bước 1.3 — Đường dự phòng và ghép nối

### File mới: `Infrastructure/Integrations/TrackAsia/TrackAsiaDirectionsProvider.cs`

```
GET {TrackAsia BaseUrl}/route/v2/directions/json
    ?origin=lat,lng&destination=lat,lng&mode=motorcycling|walking&key=…
```

- `status` khác `OK`: `ZERO_RESULTS` hoặc `NOT_FOUND` → `NoRoute`; còn lại → `Unavailable`.
- Tổng `legs[].distance.value` (mét) và `legs[].duration.value` (giây). `Polyline` = `overview_polyline.points`, dùng nguyên văn.
- **Bắt buộc kiểm tra điểm đầu và điểm cuối của tuyến**: lệch quá 5.000 m so với điểm yêu cầu → `NoRoute`. Khi thử một điểm ngoài biển, dịch vụ trả `OK` với tuyến 1.024 km. Cần `PolylineCodec.Decode` cho việc này, thêm vào bước 1.1 cùng kiểm thử mã hóa rồi giải mã.
- `Steps[].Text` = `html_instructions` bỏ thẻ HTML và `WebUtility.HtmlDecode`.
- `Basis = Baseline`, `FreeFlowMin = null`, `DepartAt = null`, `Provider = "TrackAsia"`. Luôn chỉ 1 tuyến.
- Dùng lại `TrackAsiaSettings`, không thêm biến môi trường.

### File mới: `Infrastructure/Integrations/FallbackTrafficRouteProvider.cs`

```
kết_quả = TomTom(request)
Ok hoặc NoRoute            → trả nguyên
request có ArriveAt        → trả nguyên (không gọi dự phòng)
còn lại                    → TrackAsia(request), giữ FallbackReason của TomTom
```

Không gọi dự phòng cho `ArriveAt` vì TrackAsia không tính theo giờ. Handler tự suy ra giờ rời muộn nhất từ lượt đầu.

### Đăng ký và cấu hình

`Infrastructure/DependencyInjection.cs`, ngay sau khối `TrackAsiaRouteProvider`:

- `services.Configure<TomTomSettings>(…)`, `AddSingleton<ITomTomDailyBudget, RedisTomTomDailyBudget>()`.
- `AddHttpClient<TomTomRouteProvider>().RemoveAllLoggers()` và `AddHttpClient<TrackAsiaDirectionsProvider>().RemoveAllLoggers()`. **Bắt buộc có `.RemoveAllLoggers()`** vì URL chứa khóa và tọa độ.
- `AddScoped<ITrafficRouteProvider, FallbackTrafficRouteProvider>()`.

| File | Thêm |
|---|---|
| `API/appsettings.json` | Khối `TomTom` cạnh `TrackAsia`, `ApiKey` là `your-tomtom-api-key` |
| `.env.example` (gốc) | `TOMTOM_API_KEY=your-tomtom-api-key` cạnh `TRACKASIA_API_KEY`, ghi chú "không bắt buộc" |
| `docker-compose.yml` (gốc) và `CampusJob_Backend/docker-compose.yml` | `- TomTom__ApiKey=${TOMTOM_API_KEY:-your-tomtom-api-key}` |
| `deploy/docker-compose.prod.yml` | `TomTom__ApiKey: ${TOMTOM_API_KEY:-}` |
| `deploy/.env.example` | `TOMTOM_API_KEY=` |

Không mở, in hay sửa file `.env` thật. Khóa đã có sẵn ở đó.

### Kiểm thử

- `TrackAsiaDirectionsProviderTests`: một tuyến; `ZERO_RESULTS`; điểm cuối lệch trên 5 km → `NoRoute`; thẻ HTML bị bỏ; log không chứa khóa và tọa độ.
- `FallbackTrafficRouteProviderTests`: TomTom `Ok` thì không gọi TrackAsia; `NoRoute` không gọi TrackAsia; từng lý do dự phòng được giữ; cả hai lỗi → `Unavailable`; `ArriveAt` lỗi không gọi TrackAsia.

---

## 6. Bước 1.4 — Chỉ dẫn tiếng Việt

File mới `Infrastructure/Integrations/TomTom/TomTomInstructionFormatter.cs`: `public static string Format(string? maneuver, string? street)`.

TomTom với `vi-VN` vẫn trả tiếng Anh, nên tự ghép câu. `{đường}` rỗng thì dùng cột cuối.

| `maneuver` | Có tên đường | Không có tên đường |
|---|---|---|
| `DEPART` | Xuất phát trên {đường} | Xuất phát |
| `TURN_LEFT` / `TURN_RIGHT` | Rẽ trái / phải vào {đường} | Rẽ trái / phải |
| `SHARP_LEFT` / `SHARP_RIGHT` | Rẽ ngoặt trái / phải vào {đường} | Rẽ ngoặt trái / phải |
| `BEAR_LEFT` / `BEAR_RIGHT` | Chếch trái / phải vào {đường} | Chếch trái / phải |
| `KEEP_LEFT` / `KEEP_RIGHT` | Đi bên trái / phải vào {đường} | Đi bên trái / phải |
| `STRAIGHT`, `FOLLOW` | Đi thẳng theo {đường} | Đi thẳng |
| `MAKE_UTURN` | Quay đầu vào {đường} | Quay đầu |
| Bắt đầu bằng `ROUNDABOUT_` | Qua vòng xuyến, ra {đường} | Đi qua vòng xuyến |
| `TAKE_EXIT` | Ra lối {đường} | Ra lối kế tiếp |
| `ARRIVE_LEFT` / `ARRIVE_RIGHT` | Đến nơi, điểm đến bên trái / phải | như bên |
| Bắt đầu bằng `ARRIVE` | Đã đến nơi | Đã đến nơi |
| Khác hoặc null | Đi tiếp vào {đường} | Đi tiếp |

Kiểm thử mỗi dòng một ca. Mã lạ không được làm hỏng cả tuyến.

---

## 7. Bước 1.5 — API `POST /api/journeys/route-plan`

### DTO mới: `Application/Features/Journeys/DTOs/JourneyRoutePlanDtos.cs`

```csharp
public sealed record PlanJourneyRouteRequest(
    long JobId,
    string ShiftRef,                 // "slot:{id}" hoặc "recurring:{id}"
    DateOnly WorkDate,
    JourneyOriginInputDto Origin,
    TimeSpan DepartTime,
    string TravelMode = "moto",
    int BufferMinutes = 10);

public sealed record JourneyRouteOptionDto(
    string RouteId,                  // "r0", "r1", "r2"
    int DistanceMeters,
    int DurationMin,
    int? FreeFlowMin,
    string ArriveLocal,              // yyyy-MM-ddTHH:mm
    string Verdict,                  // JourneyVerdictCodes
    int? LateMinutes,
    string ReasonText,
    string Polyline,
    IReadOnlyList<JourneyRouteStepDto> Steps);

public sealed record JourneyRouteStepDto(string Text, int DistanceMeters);

public sealed record JourneyRouteLegDto(
    string Kind,                     // GĐ 1: chỉ "TO_SHIFT"
    string Status,                   // OK | NO_ROUTE | ROUTE_UNAVAILABLE
    string? StatusText,
    string Basis,                    // Forecast | Baseline | Unknown
    string? FallbackReason,          // NOT_CONFIGURED | DAILY_LIMIT | PROVIDER_ERROR
    string DepartLocal,
    double FromLatitude, double FromLongitude,
    double ToLatitude, double ToLongitude,
    IReadOnlyList<JourneyRouteOptionDto> Routes);

public sealed record JourneyRouteShiftDto(
    string ShiftRef, string? ShiftName, DateOnly WorkDate,
    string StartLocal, string EndLocal, bool IsOvernight,
    RecurringScheduleScopeDto? RecurringScope);

public sealed record PlanJourneyRouteResponse(
    DateTime CalculatedAtUtc,
    long JobId, string Title, string CompanyName, string Address,
    string Status,                   // OK | UNAVAILABLE
    string? StatusText,
    string TravelMode,
    JourneyRouteShiftDto? Shift,
    string? LatestDepartLocal,       // theo tuyến đề xuất r0
    bool LatestDepartPassed,
    IReadOnlyList<JourneyRouteLegDto> Legs);
```

`Basis` giữ cách viết hoa như API `evaluate` để web dùng chung kiểu dữ liệu.

### Handler: `Application/Features/Journeys/Queries/PlanJourneyRoute/PlanJourneyRouteHandler.cs`

Constructor: `(IJobDiscoveryReadRepository, ITrafficRouteProvider, IClock)`.

**a. Kiểm tra đầu vào**, gom lỗi vào một `ValidationException`:

| Trường | Điều kiện | Câu báo |
|---|---|---|
| `Origin` | Như `EvaluateJourneyHandler.ValidateRequest` | Dùng lại câu đang có |
| `BufferMinutes` | 0–180 | Dùng lại câu đang có |
| `TravelMode` | `moto`, `walk` | Dùng lại câu đang có |
| `ShiftRef` | Đúng một trong hai dạng, mã > 0 | "Ca làm việc không hợp lệ." |
| Giờ đi | `workDate + departTime` ≥ hiện tại − 5 phút | "Giờ đi đã qua. Vui lòng chọn giờ khác." |

Giờ đi trễ dưới 5 phút thì dùng **giờ hiện tại, làm tròn lên phút** cho cả lời gọi lẫn kết luận. TomTom vẫn nhận giờ đã qua và trả 200, nên app phải tự chặn.

`ValidateRequest` và `TryParsePrefixedId` đang là `private`. Chuyển hai hàm dùng chung sang `Features/Journeys/JourneyRequestRules.cs` (internal static) và cho handler cũ gọi lại. Không đổi hành vi; kiểm thử Mốc 3 và 4 phải giữ nguyên kết quả.

**b. Đọc việc.** `GetJobsByIdsForJourneyAsync([jobId])`. Các trường hợp sau trả 200, `Status = UNAVAILABLE`, `Legs` rỗng, **không gọi dịch vụ bản đồ**:

| Điều kiện | `StatusText` |
|---|---|
| Không thấy hoặc không công khai (`JobPublicationRules.IsPublic`) | "Không tìm thấy tin tuyển dụng." Hai trường hợp phải giống hệt nhau, để trống tiêu đề, công ty và địa chỉ |
| Làm từ xa | "Việc làm từ xa nên không cần tính đường đi." |
| `ProjectDeadline` | "Việc theo dự án không có giờ làm cố định nên chưa tính được giờ đi." |
| Không có tọa độ hợp lệ | "Tin này chưa có vị trí làm việc chính xác." |
| `shiftRef` không thuộc việc | "Không tìm thấy ca làm việc." |
| Hết chỗ hoặc đã qua (`JobAvailability.Remaining` ≤ 0) | "Ca này đã hết chỗ hoặc không còn nhận đơn." |
| Ca theo ngày, `workDate` khác ngày ca | "Ca này không diễn ra vào ngày đã chọn." |
| Hằng tuần, `workDate` ngoài khoảng ngày hoặc khác thứ | Như trên |

**c. Gọi dịch vụ.** Giờ ca luôn lấy từ cơ sở dữ liệu.

```
vào_ca   = GetShiftStartUtc(workDate, startTime) đổi sang +07:00
phải_đến = vào_ca − bufferMinutes
lượt_1   = GetRoutes(origin → việc, DepartAt = giờ_đi, MaxRoutes 3, có chỉ dẫn)
lượt_2   = phải_đến > hiện_tại
           ? GetRoutes(origin → việc, ArriveAt = phải_đến, MaxRoutes 1, không chỉ dẫn)
           : bỏ qua
chạy song song bằng Task.WhenAll
```

Tọa độ gửi đi là `job.Location` đầy đủ, không phải tọa độ đã làm tròn. Origin và việc cách nhau ≤ 15 m thì không gọi, trả một tuyến 0 phút, 0 m.

**d. Kết luận từng tuyến.** Tạo `RouteLegEstimate(Ok, DurationMin, DurationMin, DurationMin, DistanceMeters, Basis, Provider, now, null, false)` rồi gọi `JourneyShiftEvaluator.EvaluateSingleOccurrence`. Lấy `Verdict`, `LateMinutes`, `ReasonText`, `ExpectedArrivalLocal`. Không tạo khoảng "từ… đến…" (BR-JNY-11).

**e. Giờ rời muộn nhất:**

| Lượt 1 | Lượt 2 | `LatestDepartLocal` |
|---|---|---|
| Forecast | `Ok` | `DepartAt` của lượt 2, bỏ phần giây (làm sớm hơn) |
| Forecast | lỗi hoặc bỏ qua | null |
| Baseline | bất kỳ | `phải_đến − DurationMin` của r0 |
| Không có tuyến | bất kỳ | null |

`LatestDepartPassed = true` khi `phải_đến` đã qua, hoặc giờ rời muộn nhất nhỏ hơn hiện tại. Không trộn hai nguồn trong cùng một kết quả.

### Controller và giới hạn

- Thêm action vào `JourneysController`: `[HttpPost("route-plan")]`, `[AllowAnonymous]`, `[EnableRateLimiting("JourneyRoutePlan")]`. Thuộc tính ở action thay cho thuộc tính ở lớp.
- Chính sách mới trong `ServiceCollectionExtensions.cs`: chép `JourneyEvaluate`, `PermitLimit = 20`.
- Đăng ký handler trong `Application/DependencyInjection.cs` cạnh `EvaluateJourneyHandler`.

### Kiểm thử (`Application.Tests/PlanJourneyRouteHandlerTests.cs`)

Đồng hồ giả: 29/12/2026 08:00. Ca 18:00–22:00, đến sớm 10 phút, đi lúc 17:00.

| # | Trường hợp | Kết quả |
|---|---|---|
| 1 | Đi 50 phút | Đến 17:50, `ON_TIME_WITH_BUFFER` (dư đúng 10) |
| 2 | Đi 51 phút | `SHORT_BUFFER` (dư 9) |
| 3 | Đi 60 phút | `SHORT_BUFFER` (dư 0) |
| 4 | Đi 61 phút | `LATE`, trễ 1 phút |
| 5 | Ba tuyến 50, 60, 61 phút | Ba kết luận khác nhau, `RouteId` r0 đến r2 |
| 6 | Lượt 2 trả 17:14:58 | `LatestDepartLocal` là 17:14 |
| 7 | Lượt 2 lỗi | Vẫn có tuyến, giờ rời muộn nhất null |
| 8 | Baseline 36 phút | Giờ rời muộn nhất 17:14, `Basis = Baseline` |
| 9 | Provider trả `NoRoute` / `Unavailable` | Trạng thái chặng tương ứng, không có kết luận kịp hay trễ |
| 10 | Ca 22:00–02:00 | `IsOvernight`, `EndLocal` sang ngày sau |
| 11 | Hằng tuần, đúng thứ và sai thứ | Có tuyến / `UNAVAILABLE` |
| 12 | Mỗi dòng ở bảng b | `UNAVAILABLE`, số lần gọi provider bằng 0 |
| 13 | Giờ đi trễ 3 phút / 6 phút | Dùng giờ hiện tại / `ValidationException` |
| 14 | Tin ẩn và tin không tồn tại | Hai phản hồi giống nhau |

---

## 8. Bước 1.6 — Web: dữ liệu và nhãn

### `src/api/journeys.ts`

- Thêm các interface tương ứng DTO ở trên và `journeysApi.planRoute(request, signal)` gọi `POST /journeys/route-plan`, theo đúng cách `evaluate` đang làm.
- Đổi `getJourneyVerdictMeta(verdict, twoLegs = false, basis: string = "Baseline", lateMinutes?: number | null)`. Màu và biểu tượng giữ nguyên, chỉ đổi nhãn:

| Mã | `Baseline` (mặc định) | `Forecast` |
|---|---|---|
| `ON_TIME_WITH_BUFFER` | Có thể kịp | Kịp giờ |
| `SHORT_BUFFER` | Có thể sát giờ | Sát giờ |
| `LATE` | Có thể trễ | Trễ khoảng N phút (thiếu N: "Trễ giờ") |

  Mặc định là `Baseline` để chỗ nào quên truyền cũng không thể hiện nhầm "Kịp giờ" (BR-JNY-09).
- Nơi gọi: `JourneyVerdictCard` và `JourneyPlannerBar` truyền `outboundLeg?.basis`. `getJourneyRequirementMeta` giữ nguyên ở GĐ 1.
- Dòng "Ước tính thông thường" trong `JourneyVerdictCard` đổi thành "Chưa tính kẹt xe".

**Kiểm thử cũ phải sửa theo nhãn mới:** `tests/job-map-browser.test.mjs` dòng 2070, 2073, 2075, 2093 và `tests/job-map-discovery.test.mjs` dòng 301–302. Chỉ sửa chuỗi nhãn, không bỏ kiểm tra.

### File mới: `src/utils/journeyRoutes.ts` (hàm thuần)

```ts
export function decodePolyline(encoded: string): [lng: number, lat: number][]
export function buildRouteFeatures(legs: JourneyRouteLegDto[], selected: Record<string, string>): GeoJSON.FeatureCollection
export function getRoutesBounds(legs: JourneyRouteLegDto[]): [[west, south], [east, north]] | null
```

- `decodePolyline` trả **[kinh độ, vĩ độ]**, đúng thứ tự MapLibre cần.
- Mỗi tuyến là một `LineString` với `properties: { kind, routeId, selected }`. Tuyến đang chọn nằm **cuối** mảng để vẽ trên cùng.

---

## 9. Bước 1.7 — Web: vẽ và chọn tuyến

### File mới: `src/components/map/useJourneyRoutePlan.ts`

```ts
useJourneyRoutePlan(signature: string): {
  status: "idle" | "loading" | "ready" | "error"
  plan: PlanJourneyRouteResponse | null
  error: string | null
  activeKey: string | null              // `${jobId}:${shiftRef}:${workDate}`
  selected: Record<string, string>      // kind → routeId, mặc định r0
  open: (request: PlanJourneyRouteRequest) => void
  selectRoute: (kind: string, routeId: string) => void
  close: () => void
}
```

- Dùng `createSequencedRequestTracker()` của `src/api/jobDiscovery.ts`: kết quả cũ về trễ thì bỏ.
- `signature` là chuỗi **mới**, chỉ gồm: tọa độ điểm đi, giờ đi, ngày, phương tiện, số phút đến sớm. Đổi thì xóa tuyến ngay.
- **Không dùng `buildJourneySignature`** (dòng 556). Chuỗi đó có cả vùng bản đồ và bộ lọc, nên `fitBounds` hay kéo bản đồ sẽ làm mất tuyến vừa vẽ.
- Lỗi lấy câu theo đúng cách `evaluateJourneyNow` đang bóc `errors` rồi `message`. Riêng 429: "Bạn xem quá nhanh. Vui lòng đợi một phút rồi thử lại."

### File mới: `src/components/map/JourneyRoutePanel.tsx`

Vị trí: màn rộng nằm bên phải, `w-[340px]`, tối đa bằng chiều cao bản đồ và tự cuộn; màn hẹp dưới 768 px nằm sát đáy, cao tối đa 55%. Mở panel thì đóng thẻ xem nhanh của ghim; ở màn hẹp thu luôn thanh nhập hành trình.

Nội dung từ trên xuống:

1. Tên việc, công ty, giờ ca, nút đóng.
2. Nhãn kết luận của tuyến đang chọn và `reasonText`.
3. "Rời muộn nhất **17:14** để đến sớm 10 phút". Đã qua: "Đã quá giờ nên đi". Null: ẩn dòng này. Khi tuyến đang chọn khác r0, thêm "(tính theo tuyến đề xuất)".
4. Danh sách tuyến: "36 phút · 9,9 km · đến 17:36", dòng phụ "Đường thoáng: 23 phút". Tuyến đầu có chữ "Đề xuất".
5. Chỉ dẫn từng bước, thu gọn sẵn bằng `<details>`.
6. Khi `Basis = Baseline`: "Chưa tính kẹt xe. " cộng lý do.

| `fallbackReason` | Câu |
|---|---|
| `NOT_CONFIGURED` | "Hệ thống chưa bật dự báo giao thông." |
| `DAILY_LIMIT` | "Hôm nay đã hết lượt dự báo giao thông." |
| `PROVIDER_ERROR` | "Chưa lấy được dự báo giao thông." |

Trạng thái khác: đang tải "Đang tìm đường…"; `NO_ROUTE` "Không tìm được đường phù hợp."; `ROUTE_UNAVAILABLE` "Chưa tính được đường đi." kèm nút **Thử lại**; `UNAVAILABLE` hiện `statusText`.

Đi bộ: ẩn dòng "Đường thoáng".

Mã kiểm thử: `journey-route-panel`, `journey-route-option-{routeId}`, `journey-route-verdict`, `journey-latest-depart`, `journey-route-fallback`, `journey-route-close`. Mỗi tuyến là `<button aria-pressed>`.

### `JobMapExplorer.tsx` (chỉ thêm phần nối)

- Nguồn mới `cjs-journey-routes` và 3 lớp, thêm trong `setupDiscoveryLayers` ngay sau `cjs-journey-link-line` để nằm dưới ghim việc làm:

| Lớp | Lọc | Vẽ |
|---|---|---|
| `cjs-journey-routes-alt` | `selected = false` | `#94a3b8`, rộng 5 |
| `cjs-journey-routes-main` | `selected = true` | `#1847c6`, rộng 6 |
| `cjs-journey-routes-hit` | tất cả | trong suốt, rộng 18, để dễ bấm |

- Effect cập nhật dữ liệu phụ thuộc `mapStatus`, `styleVersion`, `plan`, `selected`. Thiếu `styleVersion` thì đổi nền bản đồ sẽ mất tuyến.
- Bấm lớp `hit` → `selectRoute`. Bỏ qua khi đang chấm điểm trên bản đồ.
- `fitBounds` chỉ khi có kết quả mới, không chạy khi đổi tuyến.
- Truyền `onShowRoute` cho hai chỗ dùng `JourneyVerdictCard` trong explorer (khoảng dòng 2842 và 3001).
- `handleClearJourney` gọi thêm `close()`.

### `JourneyVerdictCard.tsx`

Prop mới `onShowRoute?: (occurrence: JourneyOccurrenceEvaluationDto) => void` và `activeRouteKey?: string | null`. Nút "Xem đường đi" ở mỗi ca, mã `journey-show-route-{jobId}-{shiftRef}`. Ẩn nút khi không có `onShowRoute`. Yêu cầu dùng `occurrence.workDate`, không dùng ngày trên thanh nhập, vì buổi hằng tuần có thể khác ngày.

### Kiểm thử web

Đơn vị (`tests/journey-routes.test.mjs`, chép phần `registerHooks` của `job-map-discovery.test.mjs`): giải mã mẫu ở bước 1.1 ra đúng kinh độ trước, vĩ độ sau; tuyến đang chọn nằm cuối; nhãn theo từng `basis`; `LATE` có và không có số phút.

Trình duyệt (`tests/job-map-browser.test.mjs`, thêm một test, tắt WebGL như test Mốc 3):

1. Bấm "Xem đường đi" → panel có 3 tuyến; API được gọi đúng 1 lần với đúng `shiftRef` và `workDate`.
2. Chọn r1 → kết luận và số phút đổi, API không bị gọi lại.
3. Đổi giờ đi → panel biến mất.
4. Phản hồi `Baseline` → có "Có thể kịp" và "Chưa tính kẹt xe", không có chữ "Kịp giờ" trong panel.
5. Yêu cầu đầu về sau yêu cầu thứ hai → giữ kết quả thứ hai.
6. URL trang không chứa tọa độ.
7. Kéo bản đồ hoặc đổi bộ lọc khi đang có tuyến → tuyến vẫn còn.

---

## 10. Bước 1.8 — Chạy thật và đối chiếu

1. Chạy ứng dụng ở máy có khóa TomTom. Xem một ca trong giờ cao điểm và một ca buổi trưa, phút phải khác nhau.
2. Bỏ khóa, chạy lại: vẫn có đường, ghi "Hệ thống chưa bật dự báo giao thông."
3. Thử đi bộ, ca qua đêm, việc hằng tuần, đổi nền bản đồ khi đang có tuyến, màn hình rộng 390 px.
4. Xem log API: không có khóa, không có tọa độ.
5. So lại chuyến thật: thứ Ba 17:30, Cầu Giấy → Hà Đông, thực tế 40 phút; TomTom dự báo 36 phút từ Xuân Thủy. Một chuyến chưa đủ để kết luận về độ chính xác.

## 11. Xong khi

- Mọi mục ở phần 1 chạy được trên ứng dụng thật.
- Kiểm thử mới và cũ đều đạt; chỉ các dòng nhãn nêu ở bước 1.6 được sửa.
- `/api/journeys/evaluate` không đổi yêu cầu, phản hồi hay kết quả.
- `git diff` không có file nào của chức năng thời khóa biểu.

**Lượt TomTom:** 2 lượt mỗi lần bấm, tối đa 4 nếu cả hai đều phải thử lại.
