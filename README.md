# CampusJob

[![CI](https://github.com/mkhanhs204/Capstone_Platform_Job_Search_Parttime_CampusJob/actions/workflows/ci.yml/badge.svg?branch=develop)](https://github.com/mkhanhs204/Capstone_Platform_Job_Search_Parttime_CampusJob/actions/workflows/ci.yml)

**Tìm việc bán thời gian vừa với lịch học và quãng đường của sinh viên.**

Web và ứng dụng Android · Bản chạy thật: https://campusjob.asia

![Bản đồ cho biết sinh viên tới kịp những ca làm nào sau giờ học](docs/images/journey-results.jpg)

Trang tìm việc thường cho biết ở đâu đang tuyển. Sinh viên còn cần biết: ca này có trùng lịch học không, tan học rồi có tới kịp không, và nơi tuyển có đáng tin không. CampusJob trả lời cả ba câu đó ngay lúc tìm việc.

[Có gì mới](#có-gì-mới) · [Cách hệ thống hoạt động](#cách-hệ-thống-hoạt-động) · [Kiến trúc](#kiến-trúc) · [Quy trình thực hiện](#quy-trình-thực-hiện) · [Kiểm thử](#kiểm-thử) · [Chạy trên máy](#chạy-trên-máy)

## Có gì mới

Nhóm đã khảo sát TopCV, Jobgether, JobsGO và Viecoday. Các nền tảng này mạnh về số lượng việc hoặc tìm theo khu vực, nhưng chưa tập trung ghép lịch rảnh, quãng đường, lương và ngành nghề cho sinh viên. CampusJob xây quanh khoảng trống đó.

### 1. Biết trước có tới kịp ca làm hay không

Sinh viên nhập trường và giờ tan học. Bản đồ đánh dấu ngay những ca có thể tới kịp. Chọn một ca để xem đường đi, giờ muộn nhất phải rời đi và dự báo kẹt xe vào đúng giờ đó.

Hệ thống chỉ ghi **"Kịp giờ"** khi đã có dự báo giao thông. Khi mới là ước tính, nó ghi **"Có thể kịp"** và nói rõ chưa tính kẹt xe.

### 2. Ghép hai ca trong một ngày

Sau ca thứ nhất, CampusJob tìm thêm một ca hợp với ngành và mức lương mong muốn, trừ sẵn thời gian di chuyển và nghỉ giữa hai ca. Mỗi gợi ý cho biết kiếm thêm bao nhiêu và đi thêm mấy phút.

![Gợi ý ca thứ hai kèm lý do phù hợp, tiền và thời gian đi thêm](docs/images/second-shift.jpg)

### 3. Gợi ý việc có giải thích

Mỗi việc được chấm theo bốn yếu tố: lịch rảnh, khoảng cách, lương và ngành nghề. Sinh viên tự chỉnh yếu tố nào quan trọng hơn, và luôn thấy lý do như "Gần bạn" hay "Đạt mức lương kỳ vọng". Yếu tố không áp dụng, chẳng hạn khoảng cách với việc làm online, được bỏ khỏi phép tính.

### 4. Che thông tin cá nhân trước khi AI đánh giá hồ sơ

Nhà tuyển dụng đặt tiêu chí riêng cho từng tin. AI chấm hồ sơ theo từng tiêu chí và nêu lý do, còn quyết định vẫn là của con người.

Trước khi gửi cho AI, máy chủ che họ tên, liên hệ, ngày sinh, giới tính và địa chỉ, rồi quét lại một lượt. Nếu phát hiện còn sót thì dừng và chuyển sang xem thủ công. Ứng viên phải tự đồng ý; không đồng ý vẫn nộp đơn bình thường.

| Nhà tuyển dụng thấy lý do của từng điểm | Ứng viên chọn có dùng AI hay không |
|---|---|
| ![Kết quả AI theo từng tiêu chí](docs/images/ai-screening.jpg) | ![Ô đồng ý dùng AI khi nộp đơn](docs/images/ai-consent.jpg) |

### 5. Lời mời giữ chỗ thật

Khi nhà tuyển dụng gửi lời mời, hệ thống giữ một chỗ trong ca, tối đa 12 giờ. Hết hạn thì chỗ được trả lại. Nếu nhận lời làm trùng với đơn khác, ứng viên được xem trước đơn nào bị ảnh hưởng rồi mới quyết định.

### 6. Hai lớp kiểm duyệt

AI đọc tin tuyển dụng và bài cộng đồng theo bộ luật do quản trị viên đặt. Trường hợp nghi ngờ, hoặc khi AI gặp sự cố, được chuyển cho quản lý xem. Nhà tuyển dụng có ba mức xác minh: cá nhân, hộ kinh doanh và doanh nghiệp.

*Ảnh trong trang này chụp từ dữ liệu demo, không phải người dùng thật.*

## Cách hệ thống hoạt động

1. **Đăng tin.** Nhà tuyển dụng tạo tin, AI và quản lý kiểm duyệt.
2. **Tìm việc.** Sinh viên xem việc hợp với lịch rảnh và đường đi, trên danh sách hoặc bản đồ.
3. **Ứng tuyển.** Sinh viên nộp đơn cho đúng ca muốn làm. Nếu sinh viên đồng ý, AI hỗ trợ đánh giá hồ sơ.
4. **Nhận việc.** Nhà tuyển dụng gửi lời mời và hệ thống giữ chỗ. Sinh viên xác nhận hoặc từ chối.
5. **Kết thúc.** Hoàn thành ca, nhà tuyển dụng đánh giá sinh viên.

Hệ thống hỗ trợ ba loại việc: **theo ca cụ thể**, **định kỳ hằng tuần** và **theo dự án**. Người dùng gồm khách, sinh viên, nhà tuyển dụng, quản lý và quản trị hệ thống. Ngoài luồng chính còn có gói đăng tin thanh toán qua PayOS, diễn đàn cộng đồng, báo cáo vi phạm, thống kê, nhật ký, sao lưu và khôi phục dữ liệu.

## Kiến trúc

```mermaid
flowchart LR
    W["Web<br/>React 19, TypeScript"] --> C["Caddy<br/>HTTPS"]
    M["Android<br/>Flutter"] --> C
    C --> A["API<br/>ASP.NET Core 8"]
    A --> D[("MySQL 8")]
    A --> R[("Redis 7")]
    A --- B["Tiến trình nền<br/>AI, thông báo, hết hạn, sao lưu"]
    B --> D
    A --> E["Dịch vụ ngoài<br/>TrackAsia, TomTom, PayOS, Cloudinary"]
    B --> G["Gemini, Firebase, Email"]
```

Backend theo [Clean Architecture](CampusJob_Backend/CleanArchitecture.md), chia thư mục theo tính năng. Web và mobile dùng chung một API, nhận thông báo tức thời qua SignalR. Hệ thống chạy bằng Docker trên AWS.

**Những bài toán khó và cách giải**

| Bài toán | Cách giải |
|---|---|
| Nhiều người cùng nhận chỗ cuối của một ca | Khóa dòng dữ liệu của ca trong giao dịch MySQL và kiểm tra lại số chỗ trước khi xác nhận |
| Đơn đã lưu nhưng thông báo mất vì dịch vụ gửi bị lỗi | Ghi thông báo vào bảng chờ trong cùng giao dịch với đơn; tiến trình nền gửi sau và tự thử lại |
| PayOS báo cùng một thanh toán nhiều lần | Kiểm tra chữ ký và mã sự kiện, nên quota chỉ được cộng một lần |
| AI chậm hoặc ngừng hoạt động | Chạy ở tiến trình nền để người dùng không phải chờ; khi lỗi thì chuyển cho người xử lý |
| Nhiều người tải CV đầu tiên cùng lúc làm MySQL khóa lẫn nhau | Đổi mức cô lập của giao dịch, vẫn khóa theo từng người dùng, và có kiểm thử tái hiện lỗi |

## Quy trình thực hiện

CampusJob là đồ án tốt nghiệp SEP490 của nhóm G50, Đại học FPT, làm trong 15 tuần từ 11/09 đến 18/12/2026. Sau đồ án, dự án được phát triển tiếp trên repo này: dự báo kẹt xe, ghép hai ca, che thông tin cá nhân trước khi dùng AI, và triển khai tự động.

| Tuần | Giai đoạn | Kết quả |
|---|---|---|
| 1 | Khảo sát nhu cầu, chốt phạm vi | Khoảng trống so với các nền tảng hiện có |
| 2–3 | Kế hoạch và yêu cầu | 98 use case · [Kế hoạch](Project%20Document/Report2_Project%20Management%20Plan_v3.pdf) · [Đặc tả yêu cầu](Project%20Document/Report3_Software%20Requirement%20Specification_v7.pdf) |
| 4–5 | Thiết kế, thử trước các phần rủi ro cao | Bản thử thanh toán, xử lý AI và giao dịch nhận ca · [Thiết kế](Project%20Document/Report%204%20%E2%80%93%20Software%20Design%20Specification_v3.pdf) |
| 6–11 | Xây dựng qua ba vòng | Vòng 1: tài khoản, tìm việc. Vòng 2: lịch, ứng tuyển, lời mời. Vòng 3: AI, thanh toán, quản trị |
| 12–15 | Kiểm thử, nghiệm thu, triển khai, bảo vệ | [Tài liệu kiểm thử](Project%20Document/Report%205%20%E2%80%93%20Software%20Test%20Documentation_v3.pdf) |

- **Làm trọn từng tính năng** từ backend, web đến mobile, nên cuối mỗi vòng đều có bản chạy được.
- **Code phải được review** trước khi vào `develop`, rồi mới lên `main`.
- **Họp đều:** mỗi tuần một lần với giảng viên, 3–5 lần trong nhóm. Xem [biên bản họp](Project%20Document/Bi%C3%AAn%20b%E1%BA%A3n%20cu%E1%BB%99c%20h%E1%BB%8Dp) và [báo cáo tuần](Project%20Document/Project%20Weekly%20Report.xlsx).

**Một góp ý được xử lý thế nào.** Hội đồng chỉ ra rằng AI đang nhận cả thông tin cá nhân của ứng viên. Kiểm tra lại code cho thấy góp ý đúng, với bốn chỗ lộ dữ liệu. Phần này được [lên kế hoạch lại](CampusJob_Backend/docs/architecture/PLAN_AI_Screening_Privacy.md), sửa và thử với các CV giả. Trên 5 CV so sánh trước và sau khi che, kết luận của AI không đổi ở cả 15 kết quả về kinh nghiệm, tiếng Anh và tin học. Mẫu này còn nhỏ; giới hạn của cách che được ghi rõ trong [báo cáo](CampusJob_Backend/docs/architecture/REPORT_AI_Screening_Privacy.md).

**Nhóm thực hiện**

| Thành viên | Mảng chính |
|---|---|
| Bùi Duy Khánh (trưởng nhóm) | Đăng nhập, xác minh nhà tuyển dụng, lịch rảnh, gợi ý việc |
| Trương Trần Cường | Gói đăng tin, thanh toán, quản lý tài khoản, chính sách kiểm duyệt |
| Nguyễn Minh Hiếu | Cộng đồng, kiểm duyệt, AI đánh giá hồ sơ, sao lưu, thống kê |
| Nguyễn Huy Hoàng | Tin tuyển dụng, đánh giá sau công việc |
| Hồ Minh Khánh | Hồ sơ và CV, ứng tuyển, lời mời, thông báo, bản đồ; phát triển tiếp sau đồ án |

## Kiểm thử

- **Lúc kết thúc đồ án:** đạt 193/193 ca chức năng và 88/88 ca phi chức năng. Nghiệm thu đạt 20/22 kịch bản, 2 kịch bản đạt một phần.
- **Kiểm thử tự động ngày 31/12/2026:** 4.544 ca đạt, 7 ca chưa đạt, 18 ca bỏ qua, tính cả backend, web và mobile. Trong 7 ca chưa đạt có 5 lỗi đã biết ở phần sao lưu, đọc tệp riêng tư, hồ sơ nhà tuyển dụng và kiểm duyệt, 1 ca lúc đạt lúc không, và 1 ca dùng ngày cố định đã qua.
- **Tự động hóa:** GitHub Actions kiểm thử mỗi pull request. Khi code vào `main`, hệ thống tự sao lưu database rồi [triển khai lên AWS](deploy/README.md).

## Chạy trên máy

Cần Docker, MySQL 8, .NET SDK 8 kèm `dotnet-ef`, và PowerShell 7. Chạy từ thư mục gốc:

```powershell
Copy-Item .env.example .env              # rồi điền mật khẩu MySQL và các khóa dịch vụ
.\scripts\Sync-EnvToUserSecrets.ps1      # chép cấu hình cho lệnh tạo bảng
dotnet ef database update --project CampusJob_Backend/src/CampusJob.Infrastructure --startup-project CampusJob_Backend/src/CampusJob.API
docker compose up --build
```

Web ở http://localhost:8443, API ở http://localhost:5042. Dữ liệu demo nằm trong [`seed_demo_defense.sql`](CampusJob_Backend/docs/database/seed_demo_defense.sql); file này **xóa sạch dữ liệu cũ** nên chỉ dùng cho database thử. Ứng dụng Android có [hướng dẫn riêng](CampusJob_MobileApp/README.md).

| Thư mục | Nội dung |
|---|---|
| `CampusJob_Backend/` | API, nghiệp vụ, database, kiểm thử |
| `CampusJob_FrontEnd_Web/` | Web cho mọi vai trò |
| `CampusJob_MobileApp/` | Ứng dụng Android cho khách, sinh viên, nhà tuyển dụng |
| `deploy/`, `.github/workflows/` | Máy chủ, kiểm thử và triển khai tự động |
| `Project Document/` | Báo cáo, biên bản họp, tài liệu kiểm thử |
