# GĐ 6. Mobile (Flutter)

[Về kế hoạch tổng](../PLAN_Seeker_Journey_On_Map.md) · Cần GĐ 5 · Backend không đổi

## 1. Kết quả cần có

Ứng dụng Flutter có cùng chức năng, cùng câu chữ và cùng nhãn với web. Mọi kết luận lấy từ backend; mobile không tự tính lại.

## 2. Đọc trước khi viết code

| File (`CampusJob_MobileApp/`) | Để lấy gì |
|---|---|
| `lib/models/journey_models.dart` | Mô hình, nhãn, hàm định dạng, `resolveJourneyDeadline` |
| `lib/core/services/job_discovery_api.dart` dòng 170 | Mẫu gọi `evaluate` |
| `lib/providers/job_map_discovery_provider.dart` dòng 225, 392, 1254–1410 | Trạng thái hành trình, `_journeyTracker`, `_currentJourneySignature` |
| `lib/screens/map/job_map_explorer_screen.dart` dòng 25–45, 262, 311, 653–690 | Màn bản đồ, `focusJobId`, lớp đường nối |
| `lib/widgets/map/journey_planner_sheet.dart` | Bảng nhập và danh sách kết quả |
| `lib/screens/jobs/job_detail_screen.dart` dòng 677 | Ứng tuyển |
| `lib/screens/applications/application_detail_screen.dart` | Lời mời |
| `test/map_zoom_clusterer_test.dart`, `test/offer_impact_screen_test.dart`, `test/notification_navigation_test.dart` | Mẫu kiểm thử |

---

## 3. Bước 6.1 — Mô hình và API

- `lib/core/constants/api_endpoints.dart`: `journeysRoutePlan`, `journeysSecondShift`, `journeysWeeklyCheck`, `shiftPairs`, `offerPairContext(id)`, `offerReminder(id)`.
- `lib/models/journey_route_models.dart` (mới): các lớp tương ứng DTO của GĐ 1, 2, 4. `fromJson` chịu được trường thiếu, theo cách `journey_models.dart` đang làm.
- `lib/models/shift_pair_models.dart` (mới): DTO của GĐ 5.
- `lib/core/utils/polyline_codec.dart` (mới): `List<LatLng> decodePolyline(String)`. `LatLng` nhận **vĩ độ trước**, ngược với web.
- `lib/core/utils/journey_home_by.dart` (mới): `resolveHomeBy`, cùng bảng kiểm thử với web ở GĐ 2.
- `lib/core/utils/journey_free_time.dart` (mới): `suggestFreeTime`, cùng bảng kiểm thử với web.
- `getJourneyVerdictMeta` thêm `basis` (mặc định `Baseline`) và `lateMinutes`; nhãn đúng bảng ở bước 1.6 của GĐ 1. Nhãn mốc bắt buộc theo bảng ở bước 2.2 của GĐ 2.
- Sửa nhãn ở `test/map_zoom_clusterer_test.dart` dòng 88: `Chưa đủ dự phòng` → `Có thể sát giờ`. Giữ nguyên kiểm tra "không chứa chữ trễ".

## 4. Bước 6.2 — Vẽ và chọn tuyến

- `lib/providers/journey_route_provider.dart` (mới), không thêm vào `job_map_discovery_provider.dart` vì file đó đã hơn 1.400 dòng. Có `open`, `selectRoute`, `close`, `status`, `plan`, `selected`. Dùng cùng cách theo dõi yêu cầu bằng số thứ tự và `CancelToken`.
- Đổi điểm đi, giờ, ngày, phương tiện, số phút đến sớm hoặc chặng sau ca thì gọi `close()`. Không dùng `_currentJourneySignature`, vì hàm đó gồm cả vùng bản đồ và bộ lọc.
- `lib/widgets/map/journey_route_layer.dart` (mới): `PolylineLayer` cho các tuyến, tuyến đang chọn vẽ sau cùng, màu theo loại chặng như web. Đặt trước `MarkerLayer`. Bấm chọn tuyến bằng `hitNotifier` của `PolylineLayer` (dự án dùng `flutter_map` 8.3.2).
- `lib/widgets/map/journey_route_sheet.dart` (mới): `DraggableScrollableSheet` có đủ nội dung của `JourneyRoutePanel`.
- Nút "Xem đường đi" ở từng ca trong `journey_planner_sheet.dart` và `map_bottom_sheet.dart`.
- Có tuyến thật thì ẩn đường chấm A–Việc–B.

## 5. Bước 6.3 — Chặng sau ca và lối vào

- Ô "Bạn muốn về nhà trước mấy giờ?" thay ô ngày giờ ở chiều về nhà. Chiều đến trường giữ nguyên.
- `JobMapExplorerScreen` thêm `initialJourneyJobId` và `initialShiftRef`. Mở xong thì chạy `_openJourneySheet(focusJobId: …)`, đúng một lần.
- Nút "Xem đường đi" ở `job_detail_screen.dart` và thẻ việc. Liên kết Google Maps trong `widgets/job_location_map.dart` giữ làm lựa chọn phụ.
- Giờ rảnh: `ScheduleProvider.fetchMySchedule()` **chỉ đọc**. Không gọi hàm lưu, thêm hay xóa nào của provider này.

## 6. Bước 6.4 — Ca 2

- `lib/widgets/map/second_shift_section.dart` (mới): thời gian nghỉ, danh sách gợi ý, câu hỏi "Lúc đó bạn ở đâu?".
- `lib/widgets/map/second_shift_week_table.dart` (mới): bảng từng thứ và nút "Kiểm tra cả tuần".
- Hộp cam kết việc hằng tuần trước khi ứng tuyển và trước khi xác nhận lời mời.
- Thông tin chờ ghép giữ trong bộ nhớ của một provider, không ghi xuống máy. Đăng xuất hoặc đổi tài khoản thì xóa.

## 7. Bước 6.5 — Lời mời và thông báo

- `lib/screens/applications/pair_offer_notice.dart` (mới), gắn vào `application_detail_screen.dart`, đủ các tình huống ở bước 5.6 của GĐ 5.
- Giờ hiển thị dùng `offerTime` trong `offer_notice.dart` để luôn là giờ Việt Nam.
- `notification_navigation.dart`: ba loại sự kiện của GĐ 5. Hai loại của GĐ 3 đã làm trước. `PAIR_SECONDARY_ENDED` mở `JobMapExplorerScreen` với ca 1.

---

## 8. Kiểm thử

| Nơi | Trường hợp |
|---|---|
| Đơn vị | Giải mã tuyến, giờ về nhà, giờ rảnh: cùng dữ liệu với web |
| Đơn vị | `Baseline` không bao giờ ra "Kịp giờ"; JSON thiếu trường không lỗi |
| Widget | Chọn tuyến đổi kết luận; dự phòng hiện "Chưa tính kẹt xe"; từng tình huống lời mời; hộp cam kết |
| Provider | Kết quả cũ về trễ bị bỏ; đổi giờ thì xóa tuyến |
| Thông báo | Mỗi loại mới mở đúng màn hình, đủ hai vai |
| Hồi quy | Toàn bộ `flutter test` và `flutter analyze` |

Lệnh, chạy trong `CampusJob_MobileApp`: `flutter pub get`, `flutter analyze`, `flutter test`.

Chạy thử trên máy ảo hoặc điện thoại: cỡ chữ lớn, màn nhỏ 360 px, mất mạng giữa chừng, mở từ thông báo khi ứng dụng đang tắt.

## 9. Xong khi

- Cùng một việc, giờ và điểm đi thì web và mobile cho cùng kết luận và cùng nhãn.
- Mọi luồng ở GĐ 1 đến 5 làm được trên điện thoại.
- Không có lời gọi ghi nào đến API lịch.
