# BỘ DỮ LIỆU COPY-PASTE DEMO HỘI ĐỒNG — CAMPUSJOB (CJS) v2.0

> **Mục đích**: File thao tác nhanh cho **Operator (người bấm máy)** trong suốt 25–30 phút bảo vệ đồ án. Mọi ô nhập liệu được đánh số khớp **1-1** với kịch bản tại [GRADUATION_DEMO_SCRIPT_v2.0.md](./GRADUATION_DEMO_SCRIPT_v2.0.md).
> **File Seed SQL đi kèm**: [seed_demo_defense.sql](../database/seed_demo_defense.sql) (106 tài khoản, 90 tin tuyển dụng phân bố toàn quốc, 50 bảng đồng bộ 100%).
> **Danh sách đầy đủ 106 tài khoản**: [DEMO_ACCOUNTS_LIST.md](./DEMO_ACCOUNTS_LIST.md) (Mật khẩu chung: `Password@123`).

---

## 0. LỆNH PRE-FLIGHT TRƯỚC GIỜ BẢO VỆ (T-15 PHÚT)

### 0.1. Reset sạch Database & Nạp lại Seed Data chuẩn (1 lệnh duy nhất)
Chạy trong PowerShell trước khi lên sân khấu (hoặc khi cần reset lại trạng thái ban đầu sau buổi tập duyệt):
```powershell
& "C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe" --default-character-set=utf8mb4 -u root -psa123 campusjob -e "SOURCE F:/ProjectCampusJob/CampusJob_Backend/docs/database/seed_demo_defense.sql"
```
> **Kiểm tra nhanh output kỳ vọng**: `users=106`, `jobseeker=53`, `recruiter=50`, `jobs=90`, `job_time_slots=165`, `job_recurring_shifts=74`, `applications=112`, `review=60`, `posts=60`, `report=55` và **0 lỗi SQL**.

### 0.2. Khởi chạy Backend API với chu kỳ Worker tăng tốc cho Demo
> **QUAN TRỌNG**: Mặc định `NotificationOutbox` quét mỗi `30s` và `HighMatchAlertScannerWorker (JOB-15)` quét mỗi `60s`. Bắt buộc truyền 2 biến môi trường sau để **SignalR Toast nhảy sau 5 giây** và **Firebase FCM Push bắn xuống Flutter Mobile sau 15 giây**:
```powershell
cd F:\ProjectCampusJob\CampusJob_Backend\src\CampusJob.API
$env:NotificationOutbox__IntervalSeconds = "5"
$env:HighMatchAlert__ScanIntervalSeconds = "15"
dotnet run --launch-profile http
```
- API chạy tại: `http://localhost:5042` (Swagger: `http://localhost:5042/swagger`)

### 0.3. Khởi chạy Web Frontend Portal
```powershell
cd F:\ProjectCampusJob\CampusJob_FrontEnd_Web
npm run dev
```
- Web chạy tại: `http://localhost:8443` (Vite tự proxy `/api` và `/hubs` sang `http://127.0.0.1:5042`)

### 0.4. Khởi chạy Flutter Mobile App (Máy thật Android hoặc Emulator)
```powershell
cd F:\ProjectCampusJob\CampusJob_MobileApp
flutter run
```
- Đảm bảo điện thoại/emulator đã bật **Thông báo (Notifications)** cho ứng dụng CampusJob và đã kết nối cùng mạng hoặc `adb reverse tcp:5042 tcp:5042`.

### 0.5. Chuẩn bị PayOS Chuyển khoản Thật (`2.000đ`)
- Mở tunnel public (ngrok/Cloudflare Tunnel) trỏ về `http://localhost:5042` và xác nhận Webhook URL trên Dashboard PayOS là `https://<domain-tunnel>/api/webhooks/payos`.
- Chuẩn bị sẵn App Ngân hàng có sẵn tối thiểu **10.000đ** để quét VietQR thanh toán thật `2.000đ` ở Phân cảnh 3.
- *(Nếu Wi-Fi hội trường chặn tunnel/ngrok, dùng ngay Script Fallback HMAC-SHA256 ở Mục 3.2b bên dưới.)*

---

## 1. BẢNG COPY NHANH TÀI KHOẢN CHO 3 TRÌNH DUYỆT + MOBILE

> **Mật khẩu chung cho TẤT CẢ tài khoản**: `Password@123`

| Cửa sổ / Thiết bị | Vai trò | Email (Copy nhanh) | Mật khẩu | Ghi chú |
|---|---|---|---|---|
| **Trình duyệt A (Chrome) + Flutter Mobile** | **Job Seeker 1 (Chính)** | `minhanh.sv@campusjob.vn` | `Password@123` | Nguyễn Minh Anh (Hòa Lạc, Hà Nội) |
| **Trình duyệt B (Edge — Tab 1)** | **Recruiter 1 (Chính)** | `recruiter@campusjob.vn` | `Password@123` | Trần Minh Quân — Campus Hub Hòa Lạc (`VERIFIED`, Quota `55/13`) |
| **Trình duyệt B (Edge — Ẩn danh)** | **Recruiter 2 (PayOS)** | `thuha.shop@campusjob.vn` | `Password@123` | Lê Thu Hà — Tiệm Hoa Nắng (`UNVERIFIED`, Quota `0/0`) |
| **Trình duyệt C (Firefox — Tab 1)** | **Manager** | `manager@campusjob.vn` | `Password@123` | Nguyễn Minh Hiếu — `/manager` |
| **Trình duyệt C (Firefox — Ẩn danh)** | **System Admin** | `admin@campusjob.vn` | `Password@123` | Nguyễn Huy Hoàng — `/admin` |
| **Test Ngoại lệ 1** | Tài khoản bị khóa (`BLOCKED`) | `khoataikhoan@campusjob.vn` | `Password@123` | Hoàng Tuấn Anh — Chặn đăng nhập |
| **Test Ngoại lệ 2** | Chưa xác thực OTP | `chuaxacthuc@campusjob.vn` | `Password@123` | Đỗ Minh Khải — Kích hoạt OTP inline |
| **Test Tranh chấp `BR-17`** | Job Seeker 2 | `ducmanh.sv@campusjob.vn` | `Password@123` | Trần Đức Mạnh — Đã nộp Ca #5 (`Job #3`, `Vacancies=1`) |
| **Test Dynamic Weight** | Job Seeker 3 | `thaovy.sv@campusjob.vn` | `Password@123` | Lê Thảo Vy — `ExpectedSalaryMin = null`, Alert ON `> 75%` |

---

## 2. PHÂN CẢNH 1 — XÁC THỰC, PHÂN QUYỀN & BẢO MẬT PHIÊN

### Bước 1.1: Kiểm thử chặn tài khoản `BLOCKED` (tại `/#/login`)
```text
Email:    khoataikhoan@campusjob.vn
Mật khẩu: Password@123
```
- **Kết quả kỳ vọng**: Hệ thống từ chối đăng nhập, hiển thị thông báo tài khoản đã bị khóa (403/400) và không cấp JWT/cookie.

### Bước 1.2: Kiểm thử tài khoản `PENDING_VERIFICATION` (tại `/#/login`)
```text
Email:    chuaxacthuc@campusjob.vn
Mật khẩu: Password@123
```
- **Kết quả kỳ vọng**: Hệ thống nhận diện chưa xác thực email và mở luồng xác minh mã **OTP 6 số** inline.

### Bước 1.3: Đăng nhập thành công & Kiểm tra cơ chế bảo mật phiên
```text
Email:    minhanh.sv@campusjob.vn
Mật khẩu: Password@123
```
- **Kiểm tra DevTools nhanh (10 giây)**:
  - `Application → Cookies`: thấy cookie `__Host-cjs_rt` có cờ `HttpOnly`, `SameSite=Strict`, `Path=/`.
  - `Network → POST /api/auth/login`: thấy header `Cache-Control: no-store`.
  - Thử gõ URL `/admin` trên trình duyệt của Seeker → bị Guard chặn chuyển hướng về trang chủ.

---

## 3. PHÂN CẢNH 2 — JOB SEEKER (WEB + FLUTTER MOBILE), LỊCH 24/24H & MATCHING ENGINE

### Bước 2.1: Cập nhật Lịch rảnh & Thêm Ngày bận đột xuất (tại `/#/schedule`)
1. Trên **giao diện chọn ca theo từng thứ (T2–CN)**, bấm bật/tắt 1 nút ca tiêu chuẩn (**Sáng / Chiều / Tối / 🌙 Đêm `22:00–06:00`**) — ví dụ bật **🌙 Đêm** cho Thứ 5 (hệ thống tự tách `[22:00–24:00]` Thứ 5 + `[00:00–06:00]` Thứ 6).
2. Vào mục **Ngày bận đột xuất (`SpecificBusyDate`)**, nhập:
```text
Ngày bận:  [Chọn ngày T+6 hoặc T+7 tính từ hôm nay — TRÁNH chọn T+2 và T+3 để không cản bước Apply ở Phân cảnh 4]
Khung giờ: Cả ngày (hoặc Ca Sáng 08:00–12:00)
Lý do:     Thi cuối kỳ môn Kỹ nghệ Phần mềm (SEP490)
```
3. Bấm **Lưu lịch** → mở sang **Flutter Mobile App** (đã đăng nhập `minhanh.sv@campusjob.vn`), kéo làm mới màn hình **Lịch của tôi** để cho hội đồng thấy dữ liệu đồng bộ tức thì Web ↔ Mobile.

### Bước 2.2: Tinh chỉnh 4 Trọng số Matching & Bật High-Match Alert (tại `/#/preferences`)
```text
Lương mong muốn tối thiểu (VNĐ/giờ): 30000
Khoảng cách tối đa (km):              15
Trọng số Khoảng cách (0.0 – 3.0):     2.0
Trọng số Lương       (0.0 – 3.0):     1.0
Trọng số Ngành nghề  (0.0 – 3.0):     1.5
Trọng số Lịch làm    (0.0 – 3.0):     2.5
Bật cảnh báo việc làm khớp cao:       BẬT (ON)
Ngưỡng điểm kích hoạt (%):            75
```
- Bấm **Lưu cấu hình**.
- Quay lại **`/#/jobs`** (tab **Phù hợp nhất / Gợi ý cho bạn**):
  - Chỉ vào **4 chỉ số Match Breakdown** (`📍 Khoảng cách`, `💰 Lương`, `🏷️ Ngành`, `⏰ Lịch`) trên thẻ `Job #1` (Campus Hub Hòa Lạc, cách `0.07 km`) và `Job #6` (Thiết kế Online — chứng minh **Dynamic Weight Re-normalization**: không bị phạt khoảng cách và không bị phạt lịch vì là `ProjectDeadline` + `IsRemote=true`).
  - Mở **Flutter Mobile App** ở màn hình **Khám phá việc làm** để thấy thứ tự gợi ý & 4 chỉ số khớp y hệt Web, sau đó **nhấn nút Home đưa Flutter App xuống nền (background)** để chờ đón Push Notification FCM ở Phân cảnh 3!

---

## 4. PHÂN CẢNH 3 — RECRUITER: CHẶN QUOTA → PAYOS THẬT 2.000Đ → XÁC MINH 3-TIER → ĐĂNG TIN KÍCH HOẠT FCM

### Bước 3.1: Đăng nhập Recruiter hết Quota & Chặn đăng tin `BR-02`
Đăng nhập trên **Trình duyệt B (Ẩn danh)**:
```text
Email:    thuha.shop@campusjob.vn
Mật khẩu: Password@123
```
- Vào `/#/r/jobs/new`: hệ thống cảnh báo **Quota hiện tại: `0 tin thường / 0 tin gấp`**, chặn xuất bản tin (`BR-02`) và dẫn sang trang mua gói `/#/r/packages`.

### Bước 3.2a: Chuyển khoản VietQR PayOS thật `2.000đ` (tại `/#/r/packages`)
- Chọn gói: **`Gói Demo Hội đồng (Test PayOS)` — `2.000đ`** (`+3 tin thường`, `+1 tin tuyển gấp`).
- Bấm **Thanh toán qua PayOS** → Mở App Ngân hàng quét mã **VietQR `2.000đ`** → Xác nhận chuyển khoản.
- Chờ 3–5 giây: Webhook HMAC-SHA256 cập nhật đơn `PAID` → Số dư Quota tự động nhảy lên **`3 tin thường / 1 tin gấp`**, kèm thông báo SignalR Realtime!

### Bước 3.2b: [FALLBACK KHẨN CẤP] Giả lập PayOS Webhook HMAC-SHA256 nếu mạng mất tunnel
> **Chỉ chạy khi hội trường mất ngrok/tunnel!** Thay `$orderCode` bằng mã đơn hàng hiển thị trên trang PayOS (hoặc lấy từ DB `SELECT order_code FROM recruiter_package_purchase ORDER BY id DESC LIMIT 1;`) và thay `$checksumKey` bằng `PayOS:ChecksumKey` trong `appsettings.Development.json`:
```powershell
$orderCode   = 2026119999   # <-- THAY BẰNG orderCode VỪA TẠO
$amount      = 2000
$description = "Thanh toan Goi Demo Hoi dong"
$reference   = "FTDEMO$orderCode"
$checksumKey = "<PAYOS_CHECKSUM_KEY_TRONG_APPSETTINGS>"

$dataMap = [ordered]@{
    amount      = $amount
    description = $description
    orderCode   = $orderCode
    reference   = $reference
}
$signStr = ($dataMap.Keys | ForEach-Object { "$_=$($dataMap[$_])" }) -join "&"
$hmac = New-Object System.Security.Cryptography.HMACSHA256
$hmac.Key = [Text.Encoding]::UTF8.GetBytes($checksumKey)
$sig = ([BitConverter]::ToString($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes($signStr)))).Replace("-", "").ToLower()

$body = @{
    code = "00"
    desc = "success"
    data = $dataMap
    signature = $sig
} | ConvertTo-Json -Depth 5

Invoke-RestMethod -Method Post -Uri "http://localhost:5042/api/webhooks/payos" `
  -ContentType "application/json" -Headers @{ "x-payos-signature" = $sig } -Body $body
```

### Bước 3.3: Nộp Hồ sơ Xác minh Nhà tuyển dụng 3-tier (tại `/#/r/company`)
Chọn mô hình: **`Hộ kinh doanh / Cửa hàng (HOUSEHOLD_STORE)`** và copy-paste nhanh:
```text
Tên người liên hệ:       Lê Thu Hà
Chức vụ:                 Chủ tiệm
Số điện thoại liên hệ:   0983000002
Email liên hệ:           thuha.shop@campusjob.vn
Tên cửa hàng / HKD:      Tiệm Trà Chanh & Bánh Ngọt Hoa Nắng
Chủ hộ / Quản lý:        Lê Thu Hà
Mã số thuế HKD:          8100299881
Địa chỉ làm việc:        Thôn 3, Xã Thạch Hòa, Huyện Thạch Thất, Hà Nội
Link Google Maps / FB:   https://maps.google.com/?q=21.0148,105.5236
Mối quan hệ công việc:   Chủ cửa hàng trực tiếp tuyển dụng và quản lý ca
Mục đích tuyển dụng:     Tuyển sinh viên khu vực Hòa Lạc làm pha chế và phục vụ bán thời gian
```
- Tải lên 1 ảnh bất kỳ (biển hiệu / giấy ĐKKD mẫu) → Tích đồng ý điều khoản → Bấm **Gửi yêu cầu xác minh** → Trạng thái chuyển sang **`PENDING_REVIEW`**.

### Bước 3.4: Đăng Tin Sạch tại Hòa Lạc để kích hoạt AI Moderation + High-Match FCM Push (tại `/#/r/jobs/new`)
> **Mẹo sân khấu**: Sau khi bấm **Đăng tin**, giữ nguyên màn hình điện thoại Android ở chế độ khóa/home — trong vòng **15 giây**, `HighMatchAlertScannerWorker (JOB-15)` sẽ tính điểm khớp `> 85%` cho `Nguyễn Minh Anh` và bắn **Thông báo Đẩy (Firebase FCM Push)** kèm chuông lên điện thoại thật!

```text
Tiêu đề công việc:
Nhân viên Pha chế & Phục vụ Quán Trà Chanh Hoa Nắng - Hòa Lạc

Ngành nghề (Category):   F&B / Phục vụ / Pha chế (ID = 1)
Loại công việc:          Theo ca cụ thể (SPECIFIC_SHIFT)
Tin tuyển gấp (Urgent):  BẬT (dùng 1 suất Urgent vừa mua từ gói 2.000đ)
Loại lương:              Theo giờ (HOURLY)
Mức lương (VNĐ):         40000
Địa chỉ làm việc:        Thôn 3, Xã Thạch Hòa, Huyện Thạch Thất, Hà Nội
```

**Mô tả công việc (Copy-Paste)**:
```text
Tiệm Trà Chanh & Bánh Ngọt Hoa Nắng gần cổng ĐH FPT Hòa Lạc cần tuyển sinh viên làm việc theo ca linh hoạt. Công việc gồm pha chế đồ uống theo công thức có sẵn, phục vụ bàn, giữ gìn vệ sinh quầy pha chế và hỗ trợ thu ngân. Môi trường trẻ trung, hỗ trợ đồ uống miễn phí trong ca và trả lương đầy đủ cuối tuần.
```

**Yêu cầu ứng viên (Copy-Paste)**:
```text
Sinh viên khu vực Hòa Lạc - Thạch Thất, nhanh nhẹn, thân thiện, đúng giờ. Ưu tiên bạn đã từng làm F&B hoặc giao tiếp tốt, có thể nhận ca sáng hoặc ca chiều cuối tuần. Không yêu cầu đóng phí hay đặt cọc dưới mọi hình thức.
```

**Ca làm việc (Specific Shift)**:
```text
Ngày làm việc: [Chọn ngày T+5 tính từ hôm nay]
Giờ bắt đầu:   08:00
Giờ kết thúc:  12:00
Số lượng cần:  3
```

**Tiêu chí AI Screening (thêm 2 tiêu chí)**:
```text
Tiêu chí 1 (Bắt buộc = CÓ):
- Tên:    Kinh nghiệm F&B hoặc Phục vụ
- Mô tả:  Đã từng làm pha chế, phục vụ quán cà phê/trà sữa hoặc tham gia phục vụ sự kiện sinh viên

Tiêu chí 2 (Bắt buộc = KHÔNG):
- Tên:    Tác phong đúng giờ & Linh hoạt ca sáng
- Mô tả:  Lịch rảnh phù hợp khung 08:00–12:00 và có thái độ làm việc trách nhiệm
```

### Bước 3.5: Demo Chỉnh sửa & Khóa cứng Tiêu chí AI (`BR-29` + `SELECT ... FOR UPDATE`)
Chuyển sang **Trình duyệt B (Tab 1 — `recruiter@campusjob.vn`)**:
1. Mở **`/#/r/job/8`** (*Nhân viên Phân loại & Đóng gói Quà tặng Cuối tuần - Hòa Lạc* — **0 đơn ứng tuyển**):
   - Bấm **Sửa tiêu chí AI**, thêm tiêu chí thứ 3:
```text
Tên tiêu chí:  Khả năng làm việc nhóm cuối tuần
Mô tả:         Sẵn sàng phối hợp đóng gói theo dây chuyền và kiểm đếm cẩn thận
Bắt buộc:      KHÔNG
```
   - Bấm **Lưu tiêu chí** → Thành công (transaction khóa hàng `FOR UPDATE`).
2. Mở **`/#/r/job/1`** (*Nhân viên Pha chế & Phục vụ Ca Sáng - Campus Hub Hòa Lạc* — **đã có ứng viên**):
   - Quan sát nút chỉnh sửa tiêu chí đã bị **khóa cứng (`LOCKED`)** để bảo toàn tính công bằng của kết quả chấm AI trước đó.

---

## 5. PHÂN CẢNH 4 — SPLIT-SCREEN: APPLY → AI SCREENING 7 NGUỒN → OFFER 12H → BR-17 → CONFLICT CONFIRM → REVIEW

> **Bố cục màn hình**: Chia đôi màn hình (**Trái**: Seeker `minhanh.sv@campusjob.vn` | **Phải**: Recruiter `recruiter@campusjob.vn`).

### Bước 4.1: Seeker Nộp đơn vào 2 Ca Trùng giờ (`Job #1` Ca #1 & `Job #2` Ca #4)
1. Bên **Trái** mở **`/#/jobs/1`** (*Nhân viên Pha chế & Phục vụ Ca Sáng - Campus Hub Hòa Lạc*):
   - Chọn **Ca 1 (`T+2 | 08:00 – 12:00`)**, dán Cover Letter:
```text
Em là Nguyễn Minh Anh, sinh viên năm 3 ĐH FPT Hòa Lạc. Em đã có 1 năm kinh nghiệm pha chế đồ uống, giao tiếp Tiếng Anh cơ bản (IELTS 6.5) và có điểm đánh giá 5.0 sao từ các ca làm trước trên CampusJob. Em cam kết có mặt trước ca 10 phút!
```
   - Bấm **Ứng tuyển ngay**.
2. Tiếp tục mở **`/#/jobs/2`** (*CTV Check-in & Điều phối Hội thảo Công nghệ Sinh viên Hòa Lạc*):
   - Chọn **Ca 4 (`T+2 | 09:00 – 13:00` — trùng 3 tiếng với Ca 1 ở trên!)**, dán Cover Letter:
```text
Em từng tham gia điều phối check-in QR cho 3 hội thảo công nghệ tại khu CNC Hòa Lạc, giao tiếp tự tin và xử lý tình huống nhanh. Em rất mong được hỗ trợ sự kiện cùng anh/chị!
```
   - Bấm **Ứng tuyển ngay**.

### Bước 4.2: Recruiter Xem AI Screening 7 Nguồn, Multi-shift & Masked Contact
Bên **Phải** (`recruiter@campusjob.vn`) mở **`/#/r/job/1`** (tab **Ứng viên**):
- Quan sát ứng viên `Nguyễn Minh Anh` vừa xuất hiện (trạng thái `PENDING`), AI Screening tự động chấm **7 nguồn** (Hồ sơ + Cover Letter + Kỹ năng + Kinh nghiệm + Lịch rảnh + CV PDF Snapshot + Portfolio + Uy tín 5.0 sao) → hiển thị badge `MATCH / NO_MATCH / UNKNOWN` + giải thích chi tiết bằng tiếng Việt.
- *(Nếu Gemini API phản hồi chậm > 15s, chỉ ngay sang thẻ ứng viên đã seed sẵn trên cùng `Job #1`: `Phạm Gia Huy` có nhóm **Multi-shift `2 ca`** và `Bùi Khánh Linh` có trạng thái AI **`FAILED`** nhưng vẫn giữ nguyên `PENDING` theo `BR-28`!)*
- Chỉ vào cột liên hệ của `Nguyễn Minh Anh`: **Email & SĐT đang bị che (Masked)** trước khi xác nhận nhận việc; bấm **Xem CV** để chứng minh **Signed CV URL (`/cv/access`)** bảo mật.

### Bước 4.3: Gửi Offer 12 giờ trên cả 2 Công việc trùng giờ
- Trên **`/#/r/job/1`**, bấm **Gửi lời mời (Offer)** cho `Nguyễn Minh Anh` (Ca #1 `T+2 08:00–12:00`).
- Chuyển sang **`/#/r/job/2`**, bấm **Gửi lời mời (Offer)** cho `Nguyễn Minh Anh` (Ca #4 `T+2 09:00–13:00`).
- Bên **Trái** (`minhanh.sv@campusjob.vn`): **SignalR Realtime Toast** bật lên ở góc màn hình trong ~5 giây, đồng hồ đếm ngược **12 giờ** bắt đầu chạy!

### Bước 4.4: Demo Chặn Overbooking `BR-17` (`Vacancies = 1`) trên `Job #3`
- Bên **Phải** (`recruiter@campusjob.vn`) mở **`/#/r/job/3`** (*Trợ giảng Lớp Giao tiếp Tiếng Anh Buổi Tối - Hòa Lạc* — **Ca #5 chỉ còn `1` suất trống**, đã có sẵn 2 đơn `PENDING`: `Nguyễn Minh Anh` và `Trần Đức Mạnh`).
- Bấm **Gửi lời mời (Offer)** cho `Nguyễn Minh Anh` → Thành công (`0` suất trống khả dụng vì Offer đang giữ chỗ).
- Bấm **Gửi lời mời (Offer)** tiếp cho `Trần Đức Mạnh` → **Hệ thống lập tức chặn `409 Conflict`** (Không cho phép gửi Offer vượt quá số lượng cần tuyển `BR-17`)!

### Bước 4.5: Seeker Chốt Offer → Tự động Hủy Đơn Trùng Ca (`CANCELLED_CONFLICT`) & Mở khóa Liên hệ
- Bên **Trái** (`minhanh.sv@campusjob.vn`) vào **`/#/applications?tab=offers`**:
  - Thấy cả 2 lời mời đang mở (`Job #1` Ca `08:00–12:00` và `Job #2` Ca `09:00–13:00`).
  - Bấm **Chấp nhận nhận việc (Confirm)** cho **`Job #1`**.
- **Quan sát 3 hiệu ứng ACID tức thì**:
  1. Đơn **`Job #1`** chuyển **`CONFIRMED`**, hiện vào Lịch làm việc (`/#/schedule`).
  2. Đơn **`Job #2`** lập tức tự động chuyển **`CANCELLED_CONFLICT`** trong cùng Transaction và tự trả lại suất trống cho Recruiter.
  3. Bên **Phải** (`recruiter@campusjob.vn`) F5 lại chi tiết `Nguyễn Minh Anh` trên `Job #1`: **Email (`minhanh.sv@campusjob.vn`) và SĐT (`0912000001`) lập tức được mở khóa đầy đủ**!

### Bước 4.6: Hoàn thành Ca trong Cửa sổ 72 giờ, Nghiệm thu Dự án & Đánh giá 5 sao
1. Bên **Phải** mở **`/#/r/job/4`** (*Nhân viên Thu ngân Ca Sáng - Campus Hub Hòa Lạc* — Ca #6 ngày hôm qua `T-1`, `Nguyễn Minh Anh` đang `CONFIRMED`):
   - Bấm **Xác nhận hoàn thành ca (`COMPLETED`)**.
   - Bấm **Đánh giá ứng viên**, chọn **5 sao (⭐⭐⭐⭐⭐)** và dán nhận xét:
```text
Minh Anh làm việc cực kỳ chỉn chu, đối soát thu ngân cuối ca chính xác tuyệt đối 100%, thái độ vui vẻ và hỗ trợ đồng đội rất nhiệt tình. Chắc chắn sẽ ưu tiên mời lại!
```
   - Bấm **Gửi đánh giá** → điểm uy tín sinh viên tự cập nhật ngay.
2. Mở nhanh **`/#/r/job/6`** (*Thiết kế Bộ Ấn phẩm Truyền thông Sự kiện Sinh viên — Dự án Online*, ứng viên `Đỗ Hoàng Nam` đang `CONFIRMED`):
   - Chỉ cho hội đồng thấy nút **"Nghiệm thu & Hoàn thành dự án"** (không hiển thị nút `Vắng mặt / NO_SHOW` vì là loại `ProjectDeadline` làm theo deadline).

---

## 6. PHÂN CẢNH 5 — MANAGER PORTAL (`/manager`) & CỘNG ĐỒNG

Đăng nhập trên **Trình duyệt C (Tab 1)**:
```text
Email:    manager@campusjob.vn
Mật khẩu: Password@123
```

### Bước 5.1: Kiểm duyệt Tin bị AI gắn cờ (`Job #7`) tại `/manager/jobs`
- Chọn tin **`Cộng tác viên Tư vấn Sự kiện & Bán vé Hội chợ Sinh viên (Chờ duyệt)` (`Job #7` — `FLAGGED / PENDING`)**.
- Bấm **Yêu cầu chỉnh sửa (`CHANGES_REQUESTED`)** (hoặc **Phê duyệt** — *nhắc hội đồng: nếu bấm **Từ chối thẳng (`REJECTED`)**, hệ thống tự động hoàn `+1` lượt quota `JOB_REJECTED_REFUND` và tăng bộ đếm cảnh cáo **5-strike** `job_rejection_warning_count`, chạm mốc `5/5` sẽ tự động khóa `BLOCKED`*) và dán ghi chú:
```text
Nội dung mô tả có đề cập 'hoa hồng doanh số', đã đối chiếu xác nhận đơn vị uy tín và không thu phí sinh viên. Đề nghị làm rõ mức lương cứng tối thiểu 35.000đ/giờ trước khi công khai.
```

### Bước 5.2: Phê duyệt Hồ sơ Xác minh Nhà tuyển dụng 3-tier tại `/manager/verifications`
- Mở yêu cầu đang `PENDING_REVIEW` của **`Trung tâm Anh ngữ Horizon Cầu Giấy`** (`quocbao.hr@campusjob.vn` — mô hình `ENTERPRISE`) hoặc **`Tiệm Trà Chanh & Bánh Ngọt Hoa Nắng`** (`thuha.shop@campusjob.vn` vừa nộp ở Phân cảnh 3).
- Bấm **Phê duyệt xác minh (Approve)** và dán ghi chú:
```text
Đã đối chiếu đầy đủ giấy phép kinh doanh, mã số thuế và hình ảnh cơ sở thực tế tại địa chỉ đăng ký. Đạt chuẩn cấp tích xanh Nhà tuyển dụng xác minh.
```

### Bước 5.3: Xử lý Báo cáo Vi phạm (có Ảnh Bằng chứng bắt buộc) tại `/manager/reports`
- Mở 1 báo cáo `PENDING` ở đầu danh sách (chỉ rõ **1 ảnh bằng chứng bắt buộc `evidence_images_json`** đã được đính kèm theo quy định mới và lý do báo cáo ứng viên tách riêng trước/sau ca làm), chọn hành động xử lý và dán ghi chú:
```text
Đã xác minh nội dung vi phạm chính sách không thu phí sinh viên của CampusJob. Tiến hành ẩn nội dung và gửi cảnh báo tới chủ tài khoản.
```

### Bước 5.4: Đối soát Giao dịch PayOS & Phân tích dữ liệu
- Mở **`/manager/tx`**: chỉ ngay vào giao dịch **`2.000đ` (`PAID`)** vừa chuyển khoản thật của `Tiệm Trà Chanh & Bánh Ngọt Hoa Nắng` ở đầu bảng đối soát.
- Mở **`/manager/analytics`**: cho hội đồng xem chuỗi số liệu **30 ngày `daily_analytics_snapshots`**, thống kê 90 tin tuyển dụng phân bố khắp các tỉnh thành lớn.

---

## 7. PHÂN CẢNH 6 — SYSTEM ADMIN (`/admin`) & AN TOÀN DỮ LIỆU

Đăng nhập trên **Trình duyệt C (Ẩn danh)**:
```text
Email:    admin@campusjob.vn
Mật khẩu: Password@123
```

### Bước 6.1: Quản lý Luật Kiểm duyệt AI tại `/admin/moderation`
- Xem danh sách 9 luật kiểm duyệt đang hoạt động (`JOB`, `POST`, `COMMENT`, `REVIEW`), bật/tắt hoặc sửa ngưỡng tin cậy (`confidence_threshold`) 1 luật để minh họa quản trị động không cần deploy lại code.

### Bước 6.2: Gửi Thông báo Toàn hệ thống (Broadcast) tại `/admin/notifications`
```text
Đối tượng nhận: Toàn bộ người dùng (ALL)
Tiêu đề:        [Thông báo Hội đồng] Chào mừng Lễ Bảo vệ Đồ án SEP490 - CampusJob G50
Nội dung:       Hệ thống CampusJob vận hành ổn định 100% trên nền tảng Web, Android/Flutter và 15 Background Workers. Chúc hội đồng và các bạn sinh viên một ngày làm việc hiệu quả!
```
- Bấm **Gửi Broadcast** → Trình duyệt A (Seeker) & Trình duyệt B (Recruiter) nhận Toast Realtime ngay sau ~5 giây!

### Bước 6.3: Kiểm tra Nhật ký Kiểm toán & Sao lưu SHA-256
1. Mở **`/admin/logs`**: lọc theo `SECURITY` / `DATA_CHANGE` → thấy toàn bộ dấu vết thao tác vừa diễn ra trong buổi demo (PayOS webhook, phê duyệt xác minh, thay đổi luật, broadcast).
2. Mở **`/admin/backups`**:
   - Nhập lý do tạo bản sao lưu mới:
```text
Snapshot kiểm thử trực tiếp trước Hội đồng Bảo vệ SEP490 G50
```
   - Bấm **Tạo Backup ngay** → chứng minh Worker chạy ngầm xuất file `.sql`, tính mã kiểm toàn vẹn **SHA-256** và lưu lịch sử.
   - *(Lưu ý an toàn: KHÔNG bấm Restore trực tiếp trên sân khấu để tránh làm gián đoạn phiên live; chỉ giải thích cơ chế `DatabaseRestoreWorker` đối chiếu SHA-256 và bảo toàn `ADMIN`, `system_logs`, `backup_records`, `restore_history`.)*

---

## 8. BẢNG THAM CHIẾU NHANH ID DỮ LIỆU TRỌNG TÂM (CHỐNG BẤM NHẦM)

| Job ID | Tên công việc | Loại hình | Trạng thái | Vai trò trong Demo |
|---:|---|---|---|---|
| **`#1`** | Nhân viên Pha chế & Phục vụ Ca Sáng - Campus Hub Hòa Lạc | `SPECIFIC_SHIFT` (3 ca: `T+2 08-12`, `T+3 13-17`, `T+4 22-06`) | `OPEN` (`URGENT`) | Demo Apply, AI Screening 7 nguồn, Multi-shift (`usr-js-04`), AI `FAILED` `BR-28` (`usr-js-07`), Offer 12h & Confirm mở khóa liên hệ |
| **`#2`** | CTV Check-in & Điều phối Hội thảo Công nghệ Sinh viên Hòa Lạc | `SPECIFIC_SHIFT` (Ca #4: `T+2 09-13`) | `OPEN` (`URGENT`) | Trùng 3 tiếng với `Job #1` Ca #1 → Tự động chuyển **`CANCELLED_CONFLICT`** khi chốt Job #1 |
| **`#3`** | Trợ giảng Lớp Giao tiếp Tiếng Anh Buổi Tối - Hòa Lạc | `SPECIFIC_SHIFT` (Ca #5: `Vacancies = 1`) | `OPEN` | Demo chặn Overbooking **`BR-17`** giữa `minhanh.sv` & `ducmanh.sv` |
| **`#4`** | Nhân viên Thu ngân Ca Sáng - Campus Hub Hòa Lạc | `SPECIFIC_SHIFT` (Ca #6: `T-1` hôm qua) | `OPEN` | `minhanh.sv` đã `CONFIRMED` trong cửa sổ 72h → 1-click **`COMPLETED`** + **Đánh giá 5 sao** |
| **`#5`** | CTV Nhập liệu & Trực quầy Thư viện Số (T2-T4-T6) | `RECURRING_PARTTIME` | `OPEN` | Minh họa lịch làm việc lặp định kỳ theo thứ |
| **`#6`** | Thiết kế Bộ Ấn phẩm Truyền thông Sự kiện Sinh viên (Online) | `PROJECT_DEADLINE` (`is_remote=1`) | `OPEN` (`URGENT`) | Minh họa Dynamic Weight Re-normalization & nút **"Nghiệm thu & Hoàn thành dự án"** (ẩn `NO_SHOW`) |
| **`#7`** | CTV Tư vấn Sự kiện & Bán vé Hội chợ Sinh viên (Chờ duyệt) | `SPECIFIC_SHIFT` | `FLAGGED / PENDING` | Demo Manager kiểm duyệt tin tại `/manager/jobs` |
| **`#8`** | Nhân viên Phân loại & Đóng gói Quà tặng Cuối tuần - Hòa Lạc | `SPECIFIC_SHIFT` (0 đơn ứng tuyển) | `OPEN` | Demo sửa/thêm Tiêu chí AI Screening (`FOR UPDATE`) khi chưa có ứng viên |
