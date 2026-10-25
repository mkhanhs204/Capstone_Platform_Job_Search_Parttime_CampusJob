# Dashboards và Operational Analytics

Triển khai backend cho Manager Dashboard, System Admin Dashboard, Operational Statistical Reports và Job Posting Performance, theo Clean Architecture + Vertical Slice của dự án.

API `/api/analytics/overview` và snapshot MySQL theo ngày Việt Nam được mô tả riêng tại [Hybrid Analytics (NS-15)](Hybrid_Analytics_Guide.md). Hợp đồng UTC và các chỉ số của những endpoint bên dưới được giữ nguyên.

## API

Tất cả endpoint dùng JWT Bearer. Ngoài policy ở controller, handler kiểm tra lại vai trò và trạng thái `Active` trong database. Token cũ không cấp quyền cho tài khoản đã bị khóa hoặc đổi vai trò.

| Method | Endpoint | Quyền |
| --- | --- | --- |
| GET | `/api/dashboards/manager` | MANAGER, ADMIN |
| GET | `/api/dashboards/system-admin` | ADMIN |
| GET | `/api/analytics/operational-statistics` | MANAGER, ADMIN |
| GET | `/api/analytics/job-posting-performance` | MANAGER, ADMIN |
| GET | `/api/analytics/operational-statistics/export` | MANAGER, ADMIN |
| GET | `/api/analytics/job-posting-performance/export` | MANAGER, ADMIN |

Các endpoint chỉ đọc dữ liệu nghiệp vụ. Aggregator chỉ ghi cache; không thay đổi job, hồ sơ ứng tuyển, quota hoặc giao dịch.

## Bộ lọc chung

- `fromDate`, `toDate`: định dạng `yyyy-MM-dd`, tính theo ngày UTC, **bao gồm cả hai ngày**. Truy vấn database dùng `[00:00 fromDate, 00:00 ngày sau toDate)` để không bỏ sót giây cuối ngày.
- Mặc định: 30 ngày, kết thúc hôm nay UTC. Nếu chỉ truyền `toDate`, ngày bắt đầu mặc định lùi 29 ngày từ ngày này.
- Khoảng thời gian tối đa 366 ngày; không chấp nhận ngày kết thúc ở tương lai.
- Khoảng thời gian sai, enum sai, mã lọc hoặc phân trang không hợp lệ trả HTTP 400 theo middleware có sẵn. HTTP 401 cho chưa đăng nhập, 403 cho không có quyền.

### Format lỗi ErrorCode

Validation dùng `throw new AppException(ErrorCode.Xxx)`; `ExceptionHandlingMiddleware` tạo response theo format chung của dự án:

```json
{
  "Code": 7304,
  "Title": "Application Error",
  "Status": 400,
  "Detail": "Role must be JOBSEEKER or RECRUITER."
}
```

| Code | ErrorCode | Ý nghĩa |
| --- | --- | --- |
| 7301 | `AnalyticsForbidden` | Không có quyền truy cập dashboard/báo cáo |
| 7302 | `AnalyticsDateRangeInvalid` | Ngày không hợp lệ, ngày bắt đầu sau ngày kết thúc hoặc khoảng vượt 366 ngày |
| 7303 | `AnalyticsFutureDateInvalid` | Ngày kết thúc ở tương lai UTC |
| 7304 | `AnalyticsRoleInvalid` | Vai trò lọc không hợp lệ |
| 7305 | `AnalyticsPaginationInvalid` | Số trang/kích thước trang/offset không hợp lệ |
| 7306 | `AnalyticsCategoryInvalid` | Mã danh mục không hợp lệ |
| 7307 | `AnalyticsRecruiterInvalid` | Mã recruiter rỗng hoặc quá 50 ký tự |
| 7308 | `AnalyticsJobStatusInvalid` | Trạng thái job không hợp lệ |
| 7309 | `AnalyticsSortInvalid` | Thứ tự sắp xếp không hợp lệ |
| 7310 | `AnalyticsExportLimitExceeded` | Kết quả xuất vượt 10.000 tin |
| 7311 | `AnalyticsQueryInvalid` | Lỗi query khác không thuộc các nhóm trên |

`AnalyticsQueryValidationAttribute` áp dụng cho hai controller Analytics/Dashboards, chạy trước bộ lọc model state tự động của ASP.NET. Lỗi nhập sai kiểu như `fromDate=invalid`, `pageSize=abc`, enum không hợp lệ hoặc số vượt kiểu `int` cũng được chuyển thành `AppException` với mã tương ứng, thay vì response `ValidationProblemDetails`.

Guard quyền trong Application dùng lại `AuthenticationRequired` (1001), `AccountBlockedOrInactive` (1006) và `AnalyticsForbidden` (7301). Authorization policy/JWT của ASP.NET vẫn xử lý challenge/forbid theo cấu hình hiện có.

Ví dụ:

```http
GET /api/dashboards/manager?fromDate=2026-10-01&toDate=2026-10-21
Authorization: Bearer <manager-token>

GET /api/dashboards/system-admin?fromDate=2026-10-01&toDate=2026-10-21
Authorization: Bearer <admin-token>

GET /api/analytics/operational-statistics?fromDate=2026-10-01&toDate=2026-10-21&role=JOBSEEKER
Authorization: Bearer <manager-token>

GET /api/analytics/job-posting-performance?fromDate=2026-10-01&toDate=2026-10-21&categoryId=1&recruiterId=recruiter-id&status=Open&sortBy=Hired&pageNumber=1&pageSize=20
Authorization: Bearer <manager-token>
```

## Manager Dashboard

`attention` là snapshot hiện tại, không bị giới hạn theo kỳ báo cáo:

- Số job có `ManagerModerationStatus = Pending` và 5 job chờ lâu nhất (kèm ID).
- Số báo cáo vi phạm chưa xử lý xong: `Pending`, `InReview`, `Accepted`.
- Số tài khoản JOBSEEKER/RECRUITER chờ xác thực email, số recruiter chưa được xác minh.
- 10 báo cáo vi phạm gần nhất, kèm ID, mục tiêu, lý do và trạng thái.

`statistics` chứa doanh thu gói, số liệu vận hành và chuỗi hoạt động trong kỳ đã chọn. Frontend dùng ID trong danh sách để mở màn hình xử lý tương ứng.

## System Admin Dashboard

- `totalUsers`, `activeUsers`, `roleDistribution`: snapshot toàn bộ tài khoản hiện tại, bao gồm ADMIN/MANAGER.
- `newUsers`, `accountGrowth`: tài khoản tạo trong kỳ đã chọn; ngày không có đăng ký được trả số 0.
- `recentActivities`: tối đa 10 bản ghi `SystemLog` mới nhất trong kỳ.
- `latestBackup`: bản backup gần nhất trên toàn hệ thống, giữ nguyên trạng thái thực tế, kể cả `Failed`; trả `null` nếu chưa có backup.

`activeUsers` thể hiện tài khoản có `AccountStatus = Active`, không phải số người đang online. Schema hiện chưa lưu dữ liệu phiên hoạt động để suy ra DAU/MAU.

## Operational Statistical Reports

`role` tùy chọn: `JOBSEEKER` hoặc `RECRUITER` (không phân biệt hoa thường). Bộ lọc này chỉ áp dụng cho `activeUsers`, `newUsers` và phần người dùng trong biểu đồ. Job, đơn ứng tuyển, báo cáo và giao dịch vẫn là số liệu vận hành toàn nền tảng.

- Người dùng vận hành: chỉ JOBSEEKER/RECRUITER. `activeUsers` là snapshot hiện tại; `newUsers` theo `User.CreatedAtUtc` trong kỳ.
- `jobsPosted`: job tạo trong kỳ theo `CreatedAtUtc`, hiện có trạng thái khác `Draft`. Schema chưa có thời điểm publish riêng.
- `applications`: hồ sơ có `AppliedAtUtc` trong kỳ. `completedApplications` là số hồ sơ trong nhóm này hiện có trạng thái `Completed`.
- `completionRate = completedApplications / applications * 100`, làm tròn 2 chữ số; bằng 0 khi không có hồ sơ.
- `transactions`: số lần mua gói theo `PurchasedAtUtc`; `paidTransactions` chỉ tính trạng thái `Paid`.
- `revenue`: tổng `PricePaid` của các lần mua gói `Paid` trong kỳ theo `PurchasedAtUtc`. Không cộng `Pending`/`Failed`/`Cancelled`, không cộng từng webhook để tránh trùng tiền.
- `reportDistribution`: đầy đủ 6 loại JOB, POST, COMMENT, USER, APPLICATION, REVIEW theo ngày tạo báo cáo.
- `activity`: dữ liệu từng ngày UTC. `weeklyActivity`: nhóm các ngày được chọn theo tuần bắt đầu thứ Hai; tuần đầu/cuối chỉ tính phần nằm trong kỳ.

Trạng thái hồ sơ/giao dịch là trạng thái tại thời điểm tổng hợp. Báo cáo theo nhóm ngày tạo, không phải lịch sử chuyển trạng thái trong ngày.

## Job Posting Performance

Bộ lọc bổ sung: `categoryId > 0`, `recruiterId` dài 1-50 ký tự, `status` (`Draft`, `Open`, `Closed`, `Expired`), `sortBy` (`Applications`, `Hired`, `Newest`), `pageNumber >= 1`, `pageSize` từ 1 đến 100.

Phạm vi job gồm tin được tạo trước cuối kỳ và thỏa ít nhất một điều kiện: tạo trong kỳ, hết hạn trong kỳ, hoặc nhận hồ sơ trong kỳ. Nhờ vậy tin cũ vẫn nhận ứng tuyển được tính. Các bộ lọc danh mục/recruiter/trạng thái được kết hợp AND. Tin ẩn vẫn được tính cho Manager/Admin.

- Số liệu hồ sơ chỉ tính `AppliedAtUtc` trong kỳ và thuộc các job trong phạm vi lọc.
- `selectedApplications`: hồ sơ hiện ở `Offered`, `Confirmed`, `Completed` hoặc `NoShow`.
- `hiredApplications`: hồ sơ hiện ở `Confirmed` hoặc `Completed`; không tính `NoShow` là tuyển thành công.
- `hiringRate = hiredApplications / applications * 100`.
- `expiredJobs`: trong phạm vi job được chọn, tin có trạng thái `Expired` hoặc thời điểm hết hạn đã qua tại lúc đọc.
- `vacancies`: tổng số vị trí từ các `JobTimeSlot` của tin, không join vào hồ sơ để tránh nhân đôi số liệu.
- KPI và biểu đồ tính trên toàn bộ phạm vi lọc; `jobs` là bảng phân trang theo `PaginatedResult<T>` có sẵn. Khi bằng điểm, sắp xếp tiếp theo JobId giảm dần để phân trang ổn định.
- `activity` và `weeklyActivity` chứa số đơn và số tuyển thành công theo ngày ứng tuyển.

**Lượt xem chưa có nguồn dữ liệu trong schema.** `viewTrackingAvailable = false`, `views = null`, `viewToApplicationRate = null` ở KPI/bảng/biểu đồ tương ứng. Frontend nên hiển thị trạng thái chưa hỗ trợ theo dõi. Không dùng số 0 để biểu thị chưa đo được. Số ứng tuyển là số hồ sơ theo ca, không phải số ứng viên duy nhất.

## Cache và tổng hợp ban đêm

- `AnalyticsAggregationWorker` làm nóng 366 ngày lịch sử UTC khi khởi động và làm mới lúc 00:05 Việt Nam (17:05 UTC ngày trước), cùng tác vụ backfill snapshot MySQL theo ngày Việt Nam.
- `AnalyticsAggregator` cache từng ngày lịch sử qua `ICacheService`, TTL 26 giờ; dùng Redis và fallback bộ nhớ đã có trong dự án.
- Ngày hôm nay luôn truy vấn trực tiếp. Lịch sử cache miss được tổng hợp từ database rồi cache. Các khoảng cũ hơn cửa sổ làm nóng cũng được nạp theo nhu cầu.
- Các truy vấn lịch sử `GROUP BY` tại database, chỉ tải kết quả theo ngày. Các truy vấn EF trên cùng DbContext được chạy tuần tự.
- `historicalDataAsOfUtc` cho biết mốc cũ nhất của dữ liệu lịch sử đang sử dụng. Thay đổi trạng thái ở dữ liệu lịch sử có thể chưa xuất hiện đến lần làm mới ban đêm hoặc khi cache hết hạn.
- Nếu truy vấn dữ liệu thất bại, API trả lỗi; không cache dữ liệu lỗi thành số 0. Ngày không có bản ghi sau truy vấn thành công được trả số 0.

## Xuất CSV

Thêm `/export` sau endpoint báo cáo và giữ cùng bộ lọc. Trả file UTF-8 có BOM, phù hợp để mở bằng Excel. Chuỗi có dấu phẩy/ngoặc kép/xuống dòng được escape; chuỗi có khả năng trở thành công thức được thêm dấu nháy đơn.

Operational export gồm KPI, dữ liệu theo ngày và phân bố báo cáo. Job performance export gồm KPI và toàn bộ job phù hợp, bỏ qua trang đang xem, tối đa 10.000 tin. Nếu vượt giới hạn, HTTP 400 yêu cầu thu hẹp bộ lọc.

## Cấu trúc mã

```text
src/CampusJob.Application/
  Abstractions/Persistence/IAnalyticsRepository.cs
  Features/Analytics/
    DTOs/AnalyticsDtos.cs
    Queries/GetManagerDashboard/
    Queries/GetSystemAdminDashboard/
    Queries/GetOperationalStatistics/
    Queries/GetJobPostingPerformance/
    Services/IAnalyticsAggregator.cs
    Services/AnalyticsAggregator.cs
    AnalyticsAccessGuard.cs
    AnalyticsDateRangeQuery.cs
    AnalyticsQueryValidator.cs
src/CampusJob.Infrastructure/
  Persistence/Repositories/AnalyticsRepository.cs
  BackgroundJobs/AnalyticsAggregationWorker.cs
  Common/SystemClock.cs
src/CampusJob.API/
  Controllers/DashboardsController.cs
  Controllers/AnalyticsController.cs
  Filters/AnalyticsQueryValidationAttribute.cs
  Services/AnalyticsCsvWriter.cs
```

Các dependency đã được đăng ký qua `AddApplication()` và `AddInfrastructure()` hiện có. Phiên bản bổ sung Hybrid Analytics cần migration `AddDailyAnalyticsSnapshots` trước khi khởi động; xem [hướng dẫn triển khai](Hybrid_Analytics_Guide.md#migration-và-triển-khai).

## Kiểm thử

```powershell
dotnet test CampusJob.sln
```

`AnalyticsAggregatorTests` kiểm tra cache lịch sử, dữ liệu live, cập nhật trạng thái và lỗi nguồn dữ liệu. `AnalyticsEndpointTests` chạy HTTP với database InMemory để kiểm tra quyền, bộ lọc, mã lỗi và cấu trúc response, KPI, bảng phân trang, CSV và giới hạn xuất báo cáo. `AnalyticsRepositoryTranslationTests` dùng MySQL provider thật và command interceptor để kiểm tra SQL tổng hợp/phân trang được dịch thành công mà không cần MySQL đang chạy.
