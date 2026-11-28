# KỊCH BẢN DEMO BẢO VỆ ĐỒ ÁN TỐT NGHIỆP — CAMPUSJOB SYSTEM (CJS) v2.0

- **Mã đồ án**: SEP490 — Nhóm **G50**
- **Hệ thống**: **CampusJob System (CJS)** — Nền tảng kết nối việc làm bán thời gian, theo ca linh hoạt và dự án ngắn hạn cho sinh viên (Web Portal + Flutter Mobile App + .NET 8 Backend + 15 Background Workers)
- **Thời lượng Demo mục tiêu**: **25–30 phút** (tập trung tinh gọn vào các luồng nghiệp vụ cốt lõi và điểm nhấn kỹ thuật nổi bật)
- **Bộ tài liệu đi kèm**:
  - Seed Data 50 bảng hoàn chỉnh: [seed_demo_defense.sql](../database/seed_demo_defense.sql)
  - Dữ liệu copy-paste 1-1 từng bước: [DEMO_INPUT_CHEATSHEET.md](./DEMO_INPUT_CHEATSHEET.md)
  - Toàn bộ 106 tài khoản & mật khẩu: [DEMO_ACCOUNTS_LIST.md](./DEMO_ACCOUNTS_LIST.md)

---

## 1. TỔNG QUAN SÂN KHẤU, PHÂN CÔNG & ĐIỂM NHẤN KỸ THUẬT

### 1.1. Phân công 5 thành viên trong buổi bảo vệ
| Thành viên | Vai trò trên sân khấu | Phụ trách chính |
|---|---|---|
| **Bùi Duy Khánh** | Thuyết trình Chính & Chốt kỹ thuật | Dẫn dắt tổng quan, **Phân cảnh 2** (Lịch 24/24h, Matching Engine 4 trọng số, Flutter Sync) & **Phân cảnh 4** (AI Screening 7 nguồn, Offer 12h, ACID Conflict & BR-17) |
| **Trương Trần Cường** | Thuyết trình luồng NTD & Thanh toán | **Phân cảnh 3** (Chặn Quota `BR-02`, chuyển khoản PayOS thật `2.000đ`, Xác minh NTD 3 cấp độ, đăng tin kích hoạt High-Match FCM) & **Phân cảnh 4** (vế Recruiter) |
| **Nguyễn Minh Hiếu** | Thuyết trình Manager & Cộng đồng | **Phân cảnh 5** (Cổng `/manager`: Kiểm duyệt tin AI gắn cờ, Duyệt xác minh 3-tier, Xử lý báo cáo vi phạm, Đối soát PayOS & Analytics 30 ngày) |
| **Nguyễn Huy Hoàng** | Thuyết trình Auth, Bảo mật & Admin | **Phân cảnh 1** (Auth, bảo mật phiên `__Host-cjs_rt` + Redis `sid` fail-closed) & **Phân cảnh 6** (`/admin`: Luật AI, Broadcast, Audit Log, Backup/Restore SHA-256) |
| **Hồ Minh Khánh** | **Operator (Bấm máy trung tâm + Điều khiển điện thoại Android)** | Vận hành 3 cửa sổ trình duyệt + máy Android/Flutter theo đúng [DEMO_INPUT_CHEATSHEET.md](./DEMO_INPUT_CHEATSHEET.md), giữ nhịp mượt mà |

### 1.2. Thiết lập 3 Trình duyệt + 1 Thiết bị Flutter Mobile (Không đăng xuất qua lại)
| Thiết bị / Cửa sổ | Tài khoản đăng nhập sẵn | Mục đích |
|---|---|---|
| **Chrome (Trình duyệt A)** | `minhanh.sv@campusjob.vn` (Nguyễn Minh Anh — Hòa Lạc, Hà Nội) | Job Seeker chính (đặt bên **Trái** khi Split-Screen ở Phân cảnh 4) |
| **Android / Flutter Mobile** | `minhanh.sv@campusjob.vn` (đã cấp quyền thông báo FCM) | Chứng minh đồng bộ đa nền tảng Web ↔ Mobile & nhận **Firebase FCM Push** thật ở Phân cảnh 3 |
| **Edge (Trình duyệt B — Tab 1)** | `recruiter@campusjob.vn` (Trần Minh Quân — Campus Hub Hòa Lạc) | Recruiter chính (`VERIFIED`, sở hữu Jobs `#1–#6, #8`, đặt bên **Phải** ở Phân cảnh 4) |
| **Edge (Trình duyệt B — Ẩn danh)** | `thuha.shop@campusjob.vn` (Lê Thu Hà — Tiệm Hoa Nắng) | Recruiter hết Quota (`0/0`, `UNVERIFIED`) cho demo chặn `BR-02`, PayOS thật `2.000đ` & nộp xác minh |
| **Firefox (Trình duyệt C — Tab 1)** | `manager@campusjob.vn` (Nguyễn Minh Hiếu) | Manager Portal (`/manager`) ở Phân cảnh 5 |
| **Firefox (Trình duyệt C — Ẩn danh)** | `admin@campusjob.vn` (Nguyễn Huy Hoàng) | System Admin (`/admin`) ở Phân cảnh 6 |

### 1.3. 6 Điểm nhấn Kỹ thuật Nổi bật Cần Làm Rõ Trước Hội đồng
1. **Matching Engine 4 Trọng số + Tái chuẩn hóa động (Dynamic Weight Re-normalization)**:
   - Sinh viên tùy biến 4 trọng số `0.0 – 3.0` (Khoảng cách, Lương, Ngành nghề, Lịch làm) và xem rõ **4 chỉ số Match Breakdown** ngay trên thẻ việc làm ở cả Web và Flutter Mobile.
   - Tự động tái chuẩn hóa mẫu số khi một chiều không áp dụng (`W_distance = 0` với việc Remote/Online hoặc thiếu tọa độ; `W_schedule = 0` với `ProjectDeadline`; `W_salary = 0` khi chưa đặt lương kỳ vọng) — tránh lạm phát điểm giả.
   - Tối ưu hiệu năng truy vấn bằng **Spatial Index WGS84 (`SRID 4326`)** + Bounding Box trên MySQL 8.0 trước khi chấm điểm chi tiết.
2. **Hệ thống 15 Background Workers (`BackgroundService`) & Thông báo Đa kênh (SignalR + FCM + Email)**:
   - Kiến trúc **Transactional Outbox** (`NotificationOutboxWorker`) bảo đảm không mất thông báo, giao phát đa kênh (SignalR Toast realtime, Firebase Cloud Messaging Push cho Flutter Mobile, Email).
   - **`HighMatchAlertScannerWorker (JOB-15)`** tự động quét tin mới đăng, tính Match Score theo cấu hình từng sinh viên, chống gửi trùng (`high_match_alert_deliveries` unique `(jobseeker_id, job_id)`) và bắn **Push Notification FCM thật** xuống điện thoại.
   - **`JobExpirationWorker`** gộp 3 chu trình nhất quán: đóng tin hết hạn, tự động hoàn thành ca quá cửa sổ 72 giờ (`AutoCompleteOverdueApplications`), và gửi nhắc đánh giá sau ca làm.
3. **AI Candidate Screening 7 Nguồn Dữ liệu + Chịu lỗi `BR-28` + Khóa đồng thời `FOR UPDATE`**:
   - Tổng hợp đầy đủ **7 nguồn** (`CandidateEvaluationInputBuilder`): (1) Hồ sơ + Cover Letter, (2) Kỹ năng, (3) Kinh nghiệm làm việc, (4) Lịch rảnh tuần, (5) Trích xuất PDF CV Snapshot, (6) Portfolio (ảnh + liên kết), (7) Lịch sử uy tín/đánh giá thực tế (`AverageRating`, `CompletedCount`, `NoShowCount`).
   - Đánh giá từng tiêu chí `MATCH / NO_MATCH / UNKNOWN` kèm lý do tiếng Việt; lỗi Gemini API (`FAILED`) **không bao giờ tự động loại ứng viên (`BR-28`)**.
   - Khóa sửa tiêu chí khi đã có ứng viên (`BR-29`), đồng bộ chống Race Condition bằng `SELECT ... FOR UPDATE` trong giao dịch `ReadCommitted`.
4. **Quy trình Ứng tuyển – Offer 12h – Chống Overbooking `BR-17` – Tự hủy Trùng Ca ACID**:
   - Đếm suất trống nguyên tử (`Confirmed + ActiveOffered < Vacancies`) chống phát Offer lố suất trống (`409 Conflict`).
   - Khi sinh viên xác nhận một Offer, Transaction ACID tự động chuyển toàn bộ đơn/lời mời trùng khung giờ (kể cả ca đêm qua 00:00) sang **`CANCELLED_CONFLICT`** và trả lại suất trống cho NTD kia.
   - Che thông tin liên hệ (Email/SĐT) trước khi `CONFIRMED`, bảo vệ CV qua **Signed URL (`/cv/access`)**, và phân biệt nghiệp vụ theo loại công việc (`ProjectDeadline` dùng *"Nghiệm thu & Hoàn thành dự án"*, ẩn hoàn toàn `NO_SHOW`).
5. **Thanh toán PayOS VietQR Thật + Idempotent Webhook HMAC-SHA256 + Sổ cái Quota Ledger**:
   - Xác thực chữ ký `HMAC-SHA256`, chống cộng trùng bằng khóa `provider_event_id`, ghi bút toán đối chiếu 1-1 giữa `recruiter_quotas` và `SUM(recruiter_quota_ledger)`.
6. **Bảo mật Phiên, Kiểm duyệt 2 Tầng & An toàn Dữ liệu SHA-256**:
   - Refresh Token trong cookie **`__Host-cjs_rt`** (`HttpOnly; Secure; SameSite=Strict; Path=/`), phản hồi auth đặt `Cache-Control: no-store`, xác thực JWT **`sid` fail-closed trên Redis**.
   - Xác minh Nhà tuyển dụng **3 cấp độ** (`INDIVIDUAL` / `HOUSEHOLD_STORE` / `ENTERPRISE`), kiểm duyệt tin 2 tầng (AI Moderation + Manager Review với cơ chế **5-strike**: `CHANGES_REQUESTED` yêu cầu sửa không phạt, còn `REJECTED` hoàn `+1` quota `JOB_REJECTED_REFUND` và tăng `job_rejection_warning_count`, chạm ngưỡng `5/5` tự động khóa `BLOCKED`), báo cáo vi phạm bắt buộc đính kèm **1 ảnh bằng chứng** (`evidence_images_json`), và **`DatabaseRestoreWorker`** xác thực toàn vẹn **SHA-256** kèm cơ chế bảo toàn dữ liệu quản trị (`ADMIN`, `system_logs`, `backup_records`, `restore_history`).

---

## 2. CHECKLIST PRE-FLIGHT (T-15 PHÚT TRƯỚC KHI LÊN SÂN KHẤU)

- [ ] Chạy lệnh reset & nạp lại [seed_demo_defense.sql](../database/seed_demo_defense.sql) → kiểm tra 106 users, 90 jobs, **0 lỗi SQL**.
- [ ] Khởi động Backend API với biến tăng tốc Demo: `NotificationOutbox__IntervalSeconds=5` và `HighMatchAlert__ScanIntervalSeconds=15`.
- [ ] Khởi động Web Frontend (`http://localhost:8443`) và kết nối điện thoại Android/Flutter (`minhanh.sv@campusjob.vn`).
- [ ] Kiểm tra kết nối tunnel PayOS Webhook (`POST /api/webhooks/payos`) và số dư tối thiểu `10.000đ` trong App Ngân hàng cho giao dịch thật **`2.000đ`**.
- [ ] Đăng nhập sẵn 3 trình duyệt + điện thoại theo Bảng 1.2 (riêng Trình duyệt A để sẵn màn `/#/login` cho Phân cảnh 1).
- [ ] Mở sẵn [DEMO_INPUT_CHEATSHEET.md](./DEMO_INPUT_CHEATSHEET.md) trên màn hình phụ của Operator.

---

## 3. LỘ TRÌNH KỊCH BẢN DEMO 6 PHÂN CẢNH (25–30 PHÚT)

| Phân cảnh | Nội dung trọng tâm | Nền tảng | Thời lượng |
|---|---|---|---:|
| **Phân cảnh 1** | Xác thực, Chặn tài khoản ngoại lệ, Phân quyền RBAC & Bảo mật phiên | Web | **3 phút** |
| **Phân cảnh 2** | Job Seeker: Quản lý Lịch 24/24h, Matching 4 Trọng số & Đồng bộ Flutter Mobile | Web + Flutter | **5 phút** |
| **Phân cảnh 3** | Recruiter: Chặn Quota → PayOS Thật `2.000đ` → Xác minh 3-tier → Đăng tin kích hoạt FCM Push | Web + Mobile + Ngân hàng | **6 phút** |
| **Phân cảnh 4** | Split-Screen: Apply → AI Screening 7 nguồn → Offer 12h & `BR-17` → Conflict Confirm → Complete/Review | Web (Split-Screen) | **8 phút** |
| **Phân cảnh 5** | Manager Portal (`/manager`): Duyệt tin bị gắn cờ, Duyệt xác minh 3-tier, Báo cáo, Đối soát PayOS & Analytics | Web | **4 phút** |
| **Phân cảnh 6** | System Admin (`/admin`): Luật kiểm duyệt AI, Broadcast Realtime, Audit Logs & Backup SHA-256 | Web | **3 phút** |
| **Tổng cộng** | | | **~29 phút** |

---

### PHÂN CẢNH 1: XÁC THỰC, NGOẠI LỆ & BẢO MẬT PHIÊN (~3 PHÚT)
- **Người trình bày**: Nguyễn Huy Hoàng | **Cửa sổ**: Trình duyệt A (`/#/login`)

| Bước | Hành động của Operator | Lời thuyết minh trọng tâm | Kết quả kiểm chứng |
|---|---|---|---|
| **1.1** | Đăng nhập bằng `khoataikhoan@campusjob.vn` / `Password@123`. | *"Hệ thống kiểm tra trạng thái tài khoản trước khi cấp token. Tài khoản bị khóa (`BLOCKED`) bị từ chối tuyệt đối."* | Báo lỗi tài khoản bị khóa, không cấp JWT. |
| **1.2** | Đăng nhập bằng `chuaxacthuc@campusjob.vn` / `Password@123`. | *"Với tài khoản chưa hoàn tất xác minh email (`PENDING_VERIFICATION`), màn đăng nhập kích hoạt trực tiếp luồng nhập OTP 6 số inline."* | Hiện khung xác minh OTP 6 số inline. |
| **1.3** | Đăng nhập thành công `minhanh.sv@campusjob.vn` / `Password@123`. Mở nhanh DevTools (Cookies + Network) rồi thử truy cập URL `/admin`. | *"Phiên đăng nhập áp dụng bảo mật chuẩn sản phẩm: Refresh Token nằm trong cookie `__Host-cjs_rt` có cờ `HttpOnly`, `SameSite=Strict`; phản hồi đặt `Cache-Control: no-store`; JWT chứa `sid` kiểm tra fail-closed trên Redis để thu hồi tức thì. Phân quyền RBAC chặn truy cập chéo cổng `/admin`."* | Thấy cookie `__Host-cjs_rt`, header `no-store`, và bị chặn khi vào `/admin`. |

---

### PHÂN CẢNH 2: JOB SEEKER — LỊCH 24/24H, MATCHING 4 TRỌNG SỐ & ĐỒNG BỘ FLUTTER (~5 PHÚT)
- **Người trình bày**: Bùi Duy Khánh | **Cửa sổ**: Trình duyệt A + **Flutter Mobile App**

| Bước | Hành động của Operator | Lời thuyết minh trọng tâm | Kết quả kiểm chứng |
|---|---|---|---|
| **2.1** | Mở `/#/me` lướt nhanh 15 giây: Hồ sơ Hòa Lạc (tọa độ WGS84 `SRID 4326`), Kỹ năng, Kinh nghiệm có minh chứng, CV PDF (`/sample_cv.pdf`), Portfolio và nút *"Xem trước hồ sơ công khai"*. | *"Tất cả 7 nhóm dữ liệu trên hồ sơ sinh viên đều là đầu vào thực tế cho AI Screening chứ không chỉ để hiển thị tĩnh. Khu vực trọng tâm demo là cụm đại học Hòa Lạc – Hà Nội trong tổng thể 90 tin phân bố khắp các tỉnh thành lớn."* | Hồ sơ đầy đủ, uy tín `5.0 sao` từ 2 ca hoàn thành trước đó. |
| **2.2** | Mở `/#/schedule`: thao tác trên **giao diện quản lý lịch nhận ca theo từng thứ (T2–CN)** — bấm bật/tắt 1 trong 4 nút ca tiêu chuẩn (**Sáng / Chiều / Tối / 🌙 Đêm `22:00–06:00`**) và thêm **1 Ngày bận đột xuất (`SpecificBusyDate`)** ngày `T+6` (*"Thi cuối kỳ SEP490"*), bấm **Lưu lịch**. | *"Thay vì bắt sinh viên tích thủ công từng ô trên lưới giờ rườm rà, UI được tối ưu thành 4 nút ca tiêu chuẩn theo từng thứ, 5 mẫu lịch nhanh (Presets) và hộp thoại tùy chỉnh giờ linh hoạt 24/24h. Riêng nút 🌙 Đêm (`22:00–06:00`) tự động tách 22–24h ngày D và 00–06h ngày D+1, sau đó đảo ngược lưu thành `jobseeker_busy_slots` dưới DB để đồng bộ tuyệt đối với Matching Engine."* | Lưu thành công; Ngày bận đột xuất hiện ngay trong danh sách. |
| **2.3** | Mở `/#/preferences`: kéo 4 thanh trượt trọng số (`0.0 – 3.0`: Khoảng cách `2.0`, Lương `1.0`, Ngành `1.5`, Lịch `2.5`), **bật công tắc Cảnh báo việc làm khớp cao (`High-Match Alert`) ở ngưỡng `75%`**, bấm **Lưu**. | *"Sinh viên toàn quyền ưu tiên tiêu chí nào quan trọng hơn trên thang `0.0–3.0` và bật ngưỡng nhận thông báo đẩy khi có việc làm khớp cao mới đăng."* | Cấu hình được lưu; Alert chuyển sang `ON (75%)`. |
| **2.4** | Vào `/#/jobs` (tab **Phù hợp nhất**): chỉ **4 chỉ số Match Breakdown** (`📍 Khoảng cách`, `💰 Lương`, `🏷️ Ngành`, `⏰ Lịch`) trên **`Job #1`** (`0.07 km` tại Hòa Lạc) và **`Job #6`** (`ProjectDeadline` Online). Sau đó chiếu **Flutter Mobile App** (cùng tài khoản `minhanh.sv@campusjob.vn`): cho thấy Lịch + Gợi ý việc làm đồng bộ tức thì, rồi **đưa app xuống nền (background)** để đón Push FCM ở Phân cảnh 3. | *"Mỗi thẻ việc làm giải trình minh bạch điểm thành phần 4 chiều. Riêng `Job #6` là dự án Online (`IsRemote=true`, `ProjectDeadline`), hệ thống tự tái chuẩn hóa trọng số động — bỏ khoảng cách và lịch ra khỏi mẫu số thay vì cộng điểm ảo. Toàn bộ dữ liệu đồng bộ thời gian thực sang ứng dụng di động Flutter."* | Web & Mobile hiển thị khớp 100% điểm số & lịch làm; điện thoại ở chế độ nền sẵn sàng nhận FCM. |

---

### PHÂN CẢNH 3: RECRUITER — QUOTA `BR-02`, PAYOS THẬT `2.000Đ`, XÁC MINH 3-TIER & KÍCH HOẠT FCM (~6 PHÚT)
- **Người trình bày**: Trương Trần Cường | **Cửa sổ**: Trình duyệt B (Ẩn danh `thuha.shop@campusjob.vn` + Tab 1 `recruiter@campusjob.vn`) + **Flutter Mobile**

| Bước | Hành động của Operator | Lời thuyết minh trọng tâm | Kết quả kiểm chứng |
|---|---|---|---|
| **3.1** | Trên Trình duyệt B (Ẩn danh — `thuha.shop@campusjob.vn`, `Quota = 0/0`), bấm vào `/#/r/jobs/new`. | *"Chính sách `BR-02` bảo vệ doanh thu: nhà tuyển dụng có số dư `0/0` bị chặn đăng tin và điều hướng sang trang mua gói dịch vụ."* | Hiện cảnh báo hết Quota & nút mua gói. |
| **3.2** | Vào `/#/r/packages` → chọn **`Gói Demo Hội đồng (Test PayOS)` — `2.000đ`** → bấm **Thanh toán qua PayOS** → **Dùng App Ngân hàng quét mã VietQR chuyển khoản thật `2.000đ`**. *(Nếu mất tunnel mạng, chạy Fallback 3.2b trong Cheat-sheet.)* | *"Giao dịch diễn ra thật qua cổng PayOS VietQR. Khi ngân hàng báo có, PayOS gọi Webhook về Backend, hệ thống xác thực chữ ký `HMAC-SHA256`, kiểm tra chống xử lý trùng (`Idempotent` theo `provider_event_id`) và ghi bút toán cộng `+3 tin thường, +1 tin gấp` vào sổ cái `recruiter_quota_ledger`."* | Sau 3–5s, giao dịch chuyển `PAID`, số dư nhảy lên **`3 thường / 1 gấp`**, Toast realtime xuất hiện. |
| **3.3** | Vào `/#/r/company` → chọn mô hình **`Hộ kinh doanh / Cửa hàng (HOUSEHOLD_STORE)`** → dán bộ dữ liệu trong Cheat-sheet + 1 ảnh minh chứng → bấm **Gửi yêu cầu xác minh**. | *"Hệ thống nâng cấp xác minh NTD theo 3 cấp độ (`Cá nhân`, `Hộ kinh doanh`, `Doanh nghiệp`) với bộ chứng từ đặc thù, chuyển sang hàng đợi cho Manager duyệt thay vì cấp tích xanh tự động."* | Trạng thái hồ sơ chuyển **`PENDING_REVIEW`**. |
| **3.4** | Vào `/#/r/jobs/new` → dán tin tuyển dụng **Pha chế Hòa Lạc (`40.000đ/h`, Ca `T+5 08:00–12:00`, bật Tuyển gấp, kèm 2 Tiêu chí AI)** → bấm **Đăng tin**. **Đưa điện thoại Android vào khung hình và chờ ~15 giây!** | *"Ngay khi xuất bản, 3 quy trình chạy nối tiếp: (1) Trừ 1 suất Urgent trong sổ cái Quota; (2) AI Moderation quét nội dung sạch → tự động duyệt `APPROVED`; (3) Trong vòng 15 giây, `HighMatchAlertScannerWorker (JOB-15)` tính điểm khớp `> 85%` cho Nguyễn Minh Anh (vừa bật ngưỡng `75%` ở Phân cảnh 2) và đẩy **Firebase FCM Push Notification** thật xuống điện thoại Android!"* | Tin hiển thị `OPEN / APPROVED`, Quota gấp còn `0`; **điện thoại Android rung/kêu chuông hiện Push Notification việc làm khớp cao**, bấm vào mở thẳng chi tiết tin trên Flutter! |
| **3.5** | Chuyển sang Trình duyệt B (Tab 1 — `recruiter@campusjob.vn`): mở `/#/r/job/8` (0 ứng viên) thêm 1 tiêu chí AI → Lưu thành công; sau đó mở `/#/r/job/1` (đã có ứng viên) chỉ nút sửa tiêu chí đã bị khóa. | *"Theo `BR-29`, NTD chỉ được sửa tiêu chí AI khi chưa có đơn ứng tuyển, có khóa đồng thời `SELECT ... FOR UPDATE` chống chèn đơn cùng lúc. Khi đã có ứng viên, tiêu chí khóa cứng để đảm bảo công bằng đánh giá."* | `Job #8` thêm tiêu chí thành công; `Job #1` khóa chỉnh sửa. |

---

### PHÂN CẢNH 4: SPLIT-SCREEN — APPLY, AI SCREENING 7 NGUỒN, OFFER 12H, `BR-17` & CONFLICT CONFIRM (~8 PHÚT)
- **Người trình bày**: Bùi Duy Khánh & Trương Trần Cường | **Bố cục**: **Split-Screen** (**Trái**: Seeker `minhanh.sv` | **Phải**: Recruiter `recruiter@campusjob.vn`)

| Bước | Hành động của Operator | Lời thuyết minh trọng tâm | Kết quả kiểm chứng |
|---|---|---|---|
| **4.1** | **Trái**: Mở `/#/jobs/1` nộp vào **Ca #1 (`T+2 08:00–12:00`)** + dán Cover Letter. Sau đó mở `/#/jobs/2` nộp vào **Ca #4 (`T+2 09:00–13:00` — trùng 3 tiếng!)**. | *"Sinh viên được phép nộp song song nhiều ca trùng giờ để tối đa cơ hội, vì chưa có ca nào được chốt. Ngay khi nộp, hệ thống chụp Snapshot CV PDF và đẩy tác vụ AI Screening vào hàng đợi bất đồng bộ."* | Cả 2 đơn đều ở trạng thái `PENDING`. |
| **4.2** | **Phải**: Mở `/#/r/job/1` (tab Ứng viên): mở kết quả AI Screening của `Nguyễn Minh Anh` (hoặc thẻ seed sẵn `Phạm Gia Huy` có nhóm **Multi-shift `2 ca`** & `Bùi Khánh Linh` có trạng thái `FAILED`). Chỉ cột **Email/SĐT đang bị che (Masked)** và bấm **Xem CV (Signed URL)**. | *"AI Screening tổng hợp **7 nguồn dữ liệu** (bao gồm CV PDF Snapshot và điểm uy tín 5.0 sao từ 2 ca trước) trả về `MATCH/NO_MATCH/UNKNOWN` kèm giải thích tiếng Việt. Nếu ứng viên nộp nhiều ca của cùng 1 tin, UI tự gom nhóm thẻ Multi-shift. Nếu Gemini API lỗi (`FAILED`), đơn vẫn giữ nguyên `PENDING` (`BR-28`), tuyệt đối không tự loại. Trước khi xác nhận nhận việc, thông tin liên hệ được ẩn để bảo vệ quyền riêng tư sinh viên."* | Thấy giải trình AI theo từng tiêu chí, badge Multi-shift `2 ca`, trạng thái `FAILED` giữ nguyên `PENDING`, liên hệ bị che và mở được PDF qua Signed URL. |
| **4.3** | **Phải**: Gửi **Lời mời nhận việc (Offer 12h)** cho `Nguyễn Minh Anh` trên **cả `Job #1` (Ca #1) và `Job #2` (Ca #4)**. | *"Mỗi lời mời có đồng hồ đếm ngược 12 giờ (`OfferExpirationWorker` tự thu hồi nếu quá hạn). Qua Transactional Outbox, **SignalR Realtime Toast** bắn thẳng sang trình duyệt Trái của sinh viên sau vài giây."* | Bên Trái bật Toast Realtime cho cả 2 Offer, hiển thị đếm ngược 12 giờ. |
| **4.4** | **Phải**: Mở `/#/r/job/3` (Ca #5 chỉ có **`Vacancies = 1`**, đã có 2 ứng viên `PENDING`: `Nguyễn Minh Anh` & `Trần Đức Mạnh`). Gửi Offer cho `Nguyễn Minh Anh` → Thành công → Thử gửi Offer tiếp cho `Trần Đức Mạnh`. | *"Đây là quy tắc `BR-17` chống tuyển lố suất (Overbooking): suất đang có Offer còn hiệu lực được giữ chỗ nguyên tử trong Transaction. Khi đã đủ `1/1`, hệ thống chặn cứng lời mời thứ hai với mã `409 Conflict`."* | Offer đầu thành công; Offer thứ hai bị chặn ngay với thông báo hết suất trống. |
| **4.5** | **Trái**: Vào `/#/applications?tab=offers` → bấm **Chấp nhận nhận việc (Confirm)** cho **`Job #1` (Ca #1 `08:00–12:00`)**. **Phải**: F5 chi tiết `Nguyễn Minh Anh` trên `Job #1` và mở `Job #2`. | *"Quan sát 3 hiệu ứng nguyên tử (ACID) trong đúng 1 click: (1) Đơn `Job #1` chuyển `CONFIRMED` và ghi vào Lịch làm việc; (2) Đơn `Job #2` trùng 3 tiếng lập tức tự chuyển **`CANCELLED_CONFLICT`** và trả lại suất trống cho NTD kia; (3) Thông tin liên hệ thật (Email & SĐT) của Minh Anh được **mở khóa hoàn toàn** bên phía Recruiter."* | `Job #1` = `CONFIRMED`, `Job #2` = `CANCELLED_CONFLICT`, Email/SĐT hiện đầy đủ bên Phải. |
| **4.6** | **Phải**: Mở `/#/r/job/4` (Ca #6 hôm qua `T-1`, nằm trong cửa sổ 72 giờ) → bấm **Hoàn thành (`COMPLETED`)** cho `Nguyễn Minh Anh` → đánh giá **5 sao** + nhận xét. Tiếp tục mở nhanh `/#/r/job/6` (`ProjectDeadline` Online — `Đỗ Hoàng Nam`) chỉ nút **"Nghiệm thu & Hoàn thành dự án"**. | *"Sau ca làm, NTD có cửa sổ 72 giờ để xác nhận `COMPLETED` hoặc `NO_SHOW`; quá 72h Worker sẽ tự chốt `COMPLETED` để bảo vệ quyền lợi sinh viên. Riêng loại công việc `ProjectDeadline` làm theo deadline online, hệ thống tự ẩn nút `NO_SHOW` và đổi sang luồng nghiệm thu dự án."* | `Job #4` chuyển `COMPLETED` và lưu đánh giá 5 sao; `Job #6` chỉ hiển thị nút nghiệm thu dự án. |

---

### PHÂN CẢNH 5: MANAGER PORTAL (`/manager`) & VẬN HÀNH KIỂM DUYỆT (~4 PHÚT)
- **Người trình bày**: Nguyễn Minh Hiếu | **Cửa sổ**: Trình duyệt C (Tab 1 — `manager@campusjob.vn`)

| Bước | Hành động của Operator | Lời thuyết minh trọng tâm | Kết quả kiểm chứng |
|---|---|---|---|
| **5.1** | Mở `/manager/jobs` → chọn **`Job #7`** (*CTV Tư vấn Sự kiện...* đang `FLAGGED / PENDING` bởi AI) → nhập ghi chú kiểm duyệt và bấm **Yêu cầu chỉnh sửa (`CHANGES_REQUESTED`)** (hoặc **Phê duyệt**). | *"Cơ chế kiểm duyệt 2 tầng giúp giảm tải 80% công việc vận hành: chỉ tin nhạy cảm bị AI gắn cờ mới đẩy vào hàng đợi Manager. Hệ thống tách rõ 3 quyết định: `APPROVED`, `CHANGES_REQUESTED` (yêu cầu sửa, không trừ cảnh cáo) và `REJECTED` (từ chối thẳng: tự động hoàn `+1` lượt quota `JOB_REJECTED_REFUND` và cộng cảnh cáo **5-strike** `job_rejection_warning_count` — chạm mốc `5/5` sẽ tự khóa `BLOCKED`)."* | Trạng thái tin cập nhật, lưu vào lịch sử kiểm duyệt (`/manager/history`). |
| **5.2** | Mở `/manager/verifications` → mở hồ sơ `PENDING_REVIEW` của **`Trung tâm Anh ngữ Horizon Cầu Giấy`** (`ENTERPRISE`) hoặc **`Tiệm Hoa Nắng`** (`HOUSEHOLD_STORE` vừa nộp ở Phân cảnh 3) → bấm **Phê duyệt xác minh**. | *"Manager kiểm tra đầy đủ thông tin pháp lý, mã số thuế và ảnh chứng từ theo từng loại hình 3-tier trước khi cấp huy hiệu xác minh cho đơn vị."* | NTD chuyển `VERIFIED` (`is_verified = 1`). |
| **5.3** | Mở `/manager/reports` mở 1 báo cáo vi phạm `PENDING` (chỉ **ảnh bằng chứng bắt buộc `evidence_images_json`**) và xử lý → mở `/manager/tx` chỉ ngay giao dịch **`2.000đ PAID`** vừa chuyển khoản thật ở Phân cảnh 3 → mở `/manager/analytics` xem chuỗi 30 ngày. | *"Mọi báo cáo vi phạm đều bắt buộc đính kèm **1 ảnh bằng chứng** (`MaxEvidenceImages = 1`) và phân tách rõ lý do báo cáo ứng viên trước/sau ca làm để tránh tố cáo ảo. Manager đồng thời đối soát minh bạch mọi giao dịch PayOS theo `orderCode` và theo dõi biểu đồ tăng trưởng 30 ngày từ bảng tổng hợp `daily_analytics_snapshots`."* | Hiện rõ ảnh bằng chứng báo cáo; giao dịch thật `2.000đ` xuất hiện đầu danh sách đối soát; biểu đồ 30 ngày render mượt mà. |

---

### PHÂN CẢNH 6: SYSTEM ADMIN (`/admin`) & AN TOÀN DỮ LIỆU (~3 PHÚT)
- **Người trình bày**: Nguyễn Huy Hoàng | **Cửa sổ**: Trình duyệt C (Ẩn danh — `admin@campusjob.vn`)

| Bước | Hành động của Operator | Lời thuyết minh trọng tâm | Kết quả kiểm chứng |
|---|---|---|---|
| **6.1** | Mở `/admin/moderation` (9 luật kiểm duyệt AI theo phạm vi `JOB / POST / COMMENT / REVIEW`) và `/admin/notifications` gửi **1 Thông báo Broadcast toàn hệ thống**. | *"Admin điều chỉnh luật kiểm duyệt AI linh hoạt không cần deploy lại code, và có thể phát thông báo khẩn toàn nền tảng qua Outbox + SignalR tới tất cả vai trò."* | Broadcast Toast hiển thị tức thì trên cả Trình duyệt A (Seeker) và Trình duyệt B (Recruiter). |
| **6.2** | Mở `/admin/logs` lọc theo `SECURITY` / `DATA_CHANGE` → mở `/admin/backups` nhập lý do và bấm **Tạo Backup ngay**. | *"Mọi thao tác trọng yếu trong buổi demo (PayOS, duyệt xác minh, Broadcast) đều để lại Audit Log đầy đủ. Cơ chế Sao lưu/Phục hồi chạy ngầm qua `DatabaseBackupWorker` & `DatabaseRestoreWorker`: tự động tính mã kiểm toàn vẹn **SHA-256** trước khi khôi phục và luôn bảo toàn tài khoản `ADMIN`, `system_logs`, `backup_records`, `restore_history` để tránh mất dấu vết kiểm toán."* | Log hiện đúng thời gian thực; bản Backup mới được tạo kèm kích thước và mã băm **SHA-256**. |

---

## 4. KẾ HOẠCH DỰ PHÒNG SỰ CỐ (CONTINGENCY PLAN)

| Tình huống rủi ro trên sân khấu | Phương án xử lý tức thì (< 15 giây) |
|---|---|
| **Mạng hội trường chặn tunnel/ngrok khiến PayOS Webhook không gọi về Local** | Giữ nguyên đơn hàng vừa tạo ở Bước 3.2, Operator chạy ngay **Script Fallback HMAC-SHA256** ở Mục `3.2b` của [DEMO_INPUT_CHEATSHEET.md](./DEMO_INPUT_CHEATSHEET.md) — Backend vẫn xác thực chữ ký thật và cộng Quota ngay lập tức! |
| **Gemini API chậm (> 15s) hoặc chạm Rate Limit (429) khi chấm AI Screening** | Trên cùng **`Job #1`** đã có sẵn kết quả AI Screening hoàn chỉnh cho `Phạm Gia Huy` (Multi-shift `2 ca`) và `Vũ Ngọc Hân`, cộng thêm 1 case `FAILED` có chủ đích (`Bùi Khánh Linh`) để giải thích cơ chế chịu lỗi `BR-28`. |
| **Firebase FCM Push chậm hoặc điện thoại mất thông báo nền** | Mở thẳng tab **Thông báo** trong Flutter Mobile App (kéo làm mới) — bản ghi `HIGH_MATCH_JOB` trong bảng `notification` & `high_match_alert_deliveries` đã được `JOB-15` tạo sẵn, chứng minh worker chạy chuẩn và chỉ phụ thuộc trễ mạng FCM. |
| **Cần reset nhanh toàn bộ dữ liệu giữa hai lượt thử/bảo vệ** | Chạy duy nhất 1 lệnh `mysql ... -e "SOURCE F:/ProjectCampusJob/CampusJob_Backend/docs/database/seed_demo_defense.sql"` (mất ~5 giây) — toàn bộ 50 bảng sạch sẽ về trạng thái ban đầu. |

---

## 5. BỘ 8 CÂU HỎI PHẢN BIỆN KỸ THUẬT THƯỜNG GẶP TỪ HỘI ĐỒNG (Q&A CHEAT-SHEET)

1. **Hỏi: Tại sao Matching Score của công việc Online/Dự án (`ProjectDeadline`) không bị kéo tụt điểm vì thiếu tọa độ hoặc không có ca giờ cố định?**
   - **Trả lời**: Backend triển khai **Dynamic Weight Re-normalization** — khi `IsRemote = true` (hoặc tọa độ `(0,0)`), `W_distance_eff = 0`; với `ProjectDeadline`, `W_schedule_eff = 0`; khi sinh viên chưa đặt `ExpectedSalaryMin`, `W_salary_eff = 0`. Mẫu số tổng trọng số được tính lại trên đúng các chiều hợp lệ, vừa không phạt oan tin Online, vừa không thổi phồng điểm bằng cách cộng giả `W × 1.0`.
2. **Hỏi: Xử lý ca làm qua đêm (`22:00–06:00`) như thế nào ở cả Lịch rảnh và Kiểm tra trùng ca?**
   - **Trả lời**: Ca đêm ngày `D` được ánh xạ thành 2 đoạn liên tiếp: `[22:00–24:00]` ngày `D` và `[00:00–06:00]` ngày `D+1`. Khi tính Matching và kiểm tra xung đột (`CANCELLED_CONFLICT`), hệ thống chuyển đổi toàn bộ về mốc UTC tuyệt đối (`VietnamTimeHelper`) nên phát hiện chính xác cả trường hợp ca đêm `22:00–06:00` trùng với ca sáng `05:00–09:00` ngày hôm sau.
3. **Hỏi: Làm sao chống Race Condition khi 2 nhà tuyển dụng/2 tab cùng bấm gửi Offer cho suất trống cuối cùng (`Vacancies = 1`), hoặc khi sinh viên nộp đơn đúng lúc NTD đang sửa tiêu chí AI?**
   - **Trả lời**: Tất cả thao tác thay đổi trạng thái Offer/Confirm và `UpdateJobCriteriaHandler` đều chạy trong transaction `ReadCommitted` kèm khóa mức hàng **`SELECT ... FOR UPDATE`** trên MySQL InnoDB (`GetOfferMutationSnapshotAsync` / job row lock), kết hợp kiểm tra nguyên tử `Confirmed + ActiveOffered < Vacancies` (`BR-17`).
4. **Hỏi: Nếu PayOS gửi Webhook lặp lại 2–3 lần (retry mạng), số dư Quota của NTD có bị cộng nhân đôi không?**
   - **Trả lời**: Tuyệt đối không. Mỗi Webhook đều xác thực chữ ký **HMAC-SHA256**, đối chiếu trạng thái đơn và khóa duy nhất theo **`provider_event_id`** trong bảng `payment_events` trước khi ghi bút toán vào `recruiter_quota_ledger` và cập nhật `recruiter_quotas` trong cùng một Transaction.
5. **Hỏi: Nếu Gemini API gặp sự cố (timeout/429), ứng viên có bị đánh rớt tự động không?**
   - **Trả lời**: Không (`BR-28`). `AiScreeningWorker` có cơ chế retry tối đa 3 lần với backoff; nếu vẫn lỗi sẽ đánh dấu tác vụ `FAILED` kèm `last_error`, nhưng trạng thái đơn ứng tuyển **giữ nguyên `PENDING`** để Recruiter xem hồ sơ thủ công và tự quyết định.
6. **Hỏi: Tại sao cần tới 15 Background Workers thay vì xử lý trực tiếp trong HTTP Request?**
   - **Trả lời**: Tách các tác vụ nặng/định kỳ (AI Screening gọi LLM, AI Moderation, Outbox phát SignalR/FCM/Email, `HighMatchAlertScannerWorker`, `OfferExpirationWorker`, `JobExpirationWorker` 3-in-1, Backup/Restore MySQL, tính `FeaturedScore`, tổng hợp `daily_analytics_snapshots`) ra khỏi luồng HTTP giúp API phản hồi dưới `200ms`, có cơ chế retry chịu lỗi và tránh mất dữ liệu nhờ mẫu Transactional Outbox.
7. **Hỏi: Hệ thống bảo mật phiên đăng nhập và dữ liệu nhạy cảm (CV, SĐT, Email) của sinh viên ra sao?**
   - **Trả lời**: Refresh Token lưu trong cookie **`__Host-cjs_rt`** (`HttpOnly; Secure; SameSite=Strict; Path=/`) ngăn XSS đánh cắp; Access Token gắn `sid` kiểm tra **fail-closed trên Redis** để thu hồi ngay khi đổi mật khẩu/khóa tài khoản; Email/SĐT ứng viên bị che cho tới khi đơn đạt `CONFIRMED` (chặn cả tìm kiếm theo email trước khi xác nhận); file CV cấp quyền qua **Signed URL (`/cv/access`)** có thời hạn.
8. **Hỏi: Khi Admin phục hồi bản Backup cũ, có bị mất tài khoản Admin hiện tại hoặc mất dấu vết Audit Log của chính thao tác Restore không?**
   - **Trả lời**: Không. `DatabaseRestoreWorker` luôn kiểm tra mã băm **SHA-256** của tệp sao lưu trước khi nạp; khi áp dụng vào cơ sở dữ liệu chính (`[APPLY_TO_PRIMARY]`), hệ thống chủ động bảo toàn nhóm bảng quản trị & kiểm toán gồm tài khoản `ADMIN`, `system_logs`, `backup_records` và `restore_history`.
