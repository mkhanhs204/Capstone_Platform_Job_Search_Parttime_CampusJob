# Kế hoạch triển khai: Hành trình đi làm trên bản đồ

| | |
|---|---|
| Trạng thái | Đã duyệt. Đã code và review xong cả 6 giai đoạn (GĐ 4 gồm 4A, 4B). Đã áp migration AddShiftPairs trên máy local (27/12/2026), chưa áp trên server. Chưa nghiệm thu tay, chưa thử trên điện thoại thật |
| Ngày | 27/12/2026 |
| Đặc tả | [SPEC_Seeker_Journey_On_Map.md](SPEC_Seeker_Journey_On_Map.md) |

File này là phần chung cho mọi giai đoạn. Mỗi giai đoạn có file riêng, đủ để một phiên khác làm mà không cần đọc lại cuộc trao đổi.

## 1. Sáu giai đoạn

| GĐ | Kết quả | Cần trước | Cơ sở dữ liệu | Lượt TomTom mỗi lần bấm |
|---|---|---|---|---|
| [1. Đường đi một chặng](plan-seeker-journey/GD1_Duong_di_mot_chang.md) | Đường thật, thời gian theo giờ, giờ rời muộn nhất | Không | Không đổi | 2 |
| [2. Hành trình đầy đủ](plan-seeker-journey/GD2_Hanh_trinh_day_du.md) | Trường → việc → nhà, bốn nơi mở, giờ rảnh từ lịch | 1 | Không đổi | 3 |
| [3. Nhắc hạn lời mời](plan-seeker-journey/GD3_Nhac_han_loi_moi.md) | Nhắc trước hạn 15 phút và 21:30 | Không | Không đổi | 0 |
| [4A. Ca 2 theo ngày](plan-seeker-journey/GD4_Goi_y_ca_2.md) | Tối đa 5 ca làm thêm trong ngày | 2 | Không đổi | 0 khi gợi ý, 4 khi chọn |
| [4B. Ca 2 hằng tuần](plan-seeker-journey/GD4_Goi_y_ca_2.md) | Bốn cách ghép, lịch ở giữa, kiểm tra cả tuần | 4A | Không đổi | Tối đa 21 khi kiểm tra cả tuần |
| [5. Ghép cặp ca](plan-seeker-journey/GD5_Ghep_cap_ca.md) | Nhớ cặp ca, xử lý lời mời, báo kết quả | 3, 4A | Thêm `shift_pairs` | 0 |
| [6. Mobile](plan-seeker-journey/GD6_Mobile.md) | Như web | 5 | Không đổi | Như web |

Số lượt chưa tính lần thử lại khi TomTom lỗi. Trần cả app là 600 lượt mỗi ngày; vượt thì dùng đường dự phòng.

Thứ tự: 1 → 2 → 3 → 4A → 4B → 5 → 6. Hết mỗi phần thì dừng để chủ dự án chạy thử và duyệt. GĐ 3 không phụ thuộc phần nào nên có thể làm sớm hơn.

## 2. Điểm bản chi tiết quyết định thêm

Những điểm dưới đây đặc tả chưa nói rõ hoặc plan cũ ghi sai. Cần chủ dự án đọc trước khi duyệt.

| # | Điểm | Chọn | GĐ |
|---|---|---|---|
| 1 | Việc theo dự án | Không hiện hành trình, đúng đặc tả. Plan cũ ghi "chỉ hiện đường đi" là sai | 1 |
| 2 | Giờ rời muộn nhất | Tính theo tuyến đề xuất, không tính riêng cho từng tuyến phụ | 1 |
| 3 | Nhãn trong danh sách | "Đủ dự phòng" đổi thành "Có thể kịp"; "Dự kiến trễ" thành "Có thể trễ" | 1 |
| 4 | Giờ muốn về nhà | Gửi bằng `afterShift.mustArriveByAt` đang có, bỏ trường `homeBy` riêng ở `route-plan` | 2 |
| 5 | Ngày đã đủ 2 ca | Chỉ đếm ca đã xác nhận, không đếm đơn đang chờ | 4A |
| 6 | Vùng tìm ca 2 | 10 km quanh chỗ làm ca 1 | 4A |
| 7 | Ca 1 qua đêm | Không gợi ý ca 2, vì ca 2 phải bắt đầu cùng ngày | 4A |
| 8 | "Không cần di chuyển" | Nhận nếu đi thẳng vừa khoảng trước hoặc khoảng sau giờ bận | 4B |
| 9 | "Kịp giờ cả tuần" | Chặng còn dư từ 60 phút được coi là đã kiểm tra, không gọi TomTom | 4B |
| 10 | Tự từ chối hoặc tự rút ca 2 | Không gửi thông báo "ca 2 không thành" cho chính người vừa bấm | 5 |
| 11 | Ca 1 không thành | Ca 2 thành ca duy nhất nên lời nhắc luôn bật | 5 |

## 3. Quy tắc cho mọi giai đoạn

**Không được làm**

- Sửa code, bảng, API hay giao diện của **chức năng thời khóa biểu**. Đây là code của thành viên khác, chỉ được đọc.
- Đổi yêu cầu, phản hồi hay kết quả của API đang có. Phần mới là API mới hoặc trường tùy chọn.
- Đưa khóa TomTom vào web, mobile, log, kiểm thử hay tài liệu. Không in nội dung file `.env`.
- Đưa tọa độ vào URL, log, `sessionStorage` hay cơ sở dữ liệu.
- Gọi TomTom hay TrackAsia thật trong kiểm thử tự động.
- Đưa `seed_production.sql` vào git. Repo này công khai.
- Commit hay push khi chủ dự án chưa yêu cầu. Không đụng `deploy/load-seed.sh`.

**Cách viết**

- Backend: handler, DTO `sealed record`, đăng ký tường minh trong `DependencyInjection.cs`. Application không tham chiếu Infrastructure; kiểm thử kiến trúc sẽ chặn.
- Giờ Việt Nam dùng `VietnamTimeHelper`. Ngày đọc từ MySQL phải `SpecifyKind(Utc)`. Giờ địa phương trong API có dạng `yyyy-MM-ddTHH:mm`.
- Logic tính toán là hàm thuần, tách khỏi màn hình và cơ sở dữ liệu.
- `JobMapExplorer.tsx` đã hơn 3.300 dòng: chỉ thêm phần nối, logic mới để file riêng.
- Giao diện bằng tiếng Việt, ngắn, có dấu. Dùng đúng câu trong file giai đoạn.
- Số dòng trong tài liệu lấy ngày 27/12/2026, có thể lệch sau mỗi bước. Tìm theo tên hàm.

**Mỗi bước**

1. Đọc các file ở mục "Đọc trước".
2. Viết kiểm thử theo bảng trong tài liệu, rồi viết code.
3. Chạy các lệnh ở phần 4.
4. Báo lại: đã đổi file nào, kiểm thử nào chạy, kết quả, và chỗ nào khác tài liệu.

Gặp chỗ tài liệu không khớp code thật thì **dừng và hỏi**, không tự đổi luật nghiệp vụ.

## 4. Lệnh kiểm tra

Backend, trong `CampusJob_Backend`:

```powershell
dotnet build tests/CampusJob.Application.Tests
```
```powershell
dotnet test tests/CampusJob.Application.Tests
```
```powershell
dotnet test tests/CampusJob.Architecture.Tests
```
```powershell
dotnet test tests/CampusJob.Integration.Tests --filter "FullyQualifiedName~TrackAsia|FullyQualifiedName~TomTom|FullyQualifiedName~DatabaseEntityMapping"
```

Web, trong `CampusJob_FrontEnd_Web`. Kiểm thử trình duyệt chạy trên thư mục `dist` nên phải build trước:

```powershell
npm ci
```
```powershell
npm run build
```
```powershell
node --test tests/job-map-discovery.test.mjs tests/job-map-browser.test.mjs
```

Mobile, trong `CampusJob_MobileApp`: `flutter analyze` và `flutter test`.

**Mốc ngày 27/12/2026, trước khi có code mới:**

| Bộ | Kết quả |
|---|---|
| Application | 2.312 đạt |
| Architecture | 2 đạt |
| Integration (TrackAsia, ánh xạ bảng) | 31 đạt, 2 bỏ qua |
| Web | 19 đạt (`job-map-discovery`, `job-map-browser`) |
| Mobile | Chưa chạy. Ghi mốc trước GĐ 6 |

## 5. Giao cho phiên code

| Phần | Nên dùng |
|---|---|
| GĐ 1, 2, 3, 6 và 4A | Sonnet, có xem lại sau mỗi bước |
| GĐ 4B và 5 | Opus, hoặc Sonnet với việc xem lại kỹ từng bước |

Giao **từng bước**, không giao cả giai đoạn. Mẫu:

> Đọc `CampusJob_Backend/docs/architecture/PLAN_Seeker_Journey_On_Map.md` (phần 3 và 4), rồi làm đúng **bước 1.1** trong `plan-seeker-journey/GD1_Duong_di_mot_chang.md`. Không làm bước khác. Không commit. Chạy kiểm thử và báo lại file đã đổi, kết quả, chỗ nào khác tài liệu.

## 6. Rủi ro

| Rủi ro | Cách xử lý |
|---|---|
| `JobMapExplorer.tsx` lớn, dễ hỏng chỗ khác | Chạy lại toàn bộ kiểm thử trình duyệt sau mỗi bước có đụng file này |
| Độ đúng của dự báo với xe máy | Mới có một chuyến thật: 40 phút, dự báo 36 phút. Ghi thêm chuyến khi có, giữ thời gian đến sớm |
| Mới thử TomTom với ngày cách 2 ngày | Ca xa hơn mà TomTom từ chối thì tự dùng đường dự phòng |
| Lời nhắc có thể chậm khoảng một phút | Chấp nhận, do quét mỗi 60 giây |
| Migration ở GĐ 5 | Thử trên bản sao trước, sao lưu trước khi chạy thật |
| Khóa TomTom đã từng xuất hiện trong đoạn chat | Thay khóa trước khi chạy thật |

## 7. Ngoài kế hoạch này

AI dự đoán thời gian, dừng việc hằng tuần đã nhận trước ngày kết thúc, gợi ý ca trước ca 1, ca thứ ba trong ngày, tính di chuyển giữa ca 2 và một ca khác ngoài ca 1.
