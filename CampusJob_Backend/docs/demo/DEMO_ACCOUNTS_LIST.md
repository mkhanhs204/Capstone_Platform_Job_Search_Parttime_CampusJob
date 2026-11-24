# DANH SÁCH TOÀN BỘ 106 TÀI KHOẢN DEMO & KIỂM THỬ — CAMPUSJOB (CJS)

> **Mật khẩu chung cho toàn bộ 106 tài khoản**: `Password@123`
> **File Seed SQL tương ứng**: [seed_demo_defense.sql](../database/seed_demo_defense.sql)
> **Ghi chú**: Tất cả tài khoản đều sử dụng mã băm BCrypt chuẩn của Backend (`BCryptPasswordHasher`) và họ tên người Việt tự nhiên.

## 1. Tài khoản Demo Chính (Dùng trực tiếp trên sân khấu Hội đồng)

| Vai trò | Email đăng nhập | Username | Mật khẩu | Họ và tên | Ghi chú sử dụng |
|---|---|---|---|---|---|
| **JOB SEEKER 1 (Chính)** | `minhanh.sv@campusjob.vn` | `minhanh_sv` | `Password@123` | Nguyễn Minh Anh | **Sinh viên chính (Hòa Lạc, Hà Nội)**: Web Profile A + Flutter Mobile; demo Hồ sơ, Lịch 24/24h, Matching 4 trọng số, bật High-Match Alert FCM, Apply trùng ca & Chốt Offer 12h |
| **JOB SEEKER 2** | `ducmanh.sv@campusjob.vn` | `ducmanh_sv` | `Password@123` | Trần Đức Mạnh | **Sinh viên 2 (Hòa Lạc)**: Đã nộp cùng Ca #5 (`Vacancies=1`, Job #3) với Minh Anh → demo chặn Overbooking `BR-17` |
| **JOB SEEKER 3** | `thaovy.sv@campusjob.vn` | `thaovy_sv` | `Password@123` | Lê Thảo Vy | **Sinh viên 3 (Cầu Giấy)**: Đã bật sẵn High-Match Alert `> 75%`, `ExpectedSalaryMin = null` (Dynamic Weight Re-normalization) |
| **RECRUITER 1 (Chính)** | `recruiter@campusjob.vn` | `campushub_hr` | `Password@123` | Trần Minh Quân | **Chuỗi Campus Hub Hòa Lạc** (Enterprise, Đã xác minh): Sở hữu Jobs `#1`–`#6` & `#8`, demo AI Screening, Gửi Offer 12h, Hoàn thành ca & Đánh giá 5 sao |
| **RECRUITER 2 (PayOS)** | `thuha.shop@campusjob.vn` | `thuha_shop` | `Password@123` | Lê Thu Hà | **Tiệm Hoa Nắng Hòa Lạc** (`UNVERIFIED`, **Quota = 0/0**): Demo chặn đăng tin `BR-02`, **chuyển khoản PayOS thật 2.000đ** & nộp hồ sơ xác minh HKD |
| **RECRUITER 3 (Pending)** | `quocbao.hr@campusjob.vn` | `quocbao_hr` | `Password@123` | Phạm Quốc Bảo | **Anh ngữ Horizon Cầu Giấy** (`PENDING_REVIEW`): Hồ sơ xác minh đang chờ Manager duyệt ở `/manager/verifications` |
| **MANAGER (Chính)** | `manager@campusjob.vn` | `hieu.manager` | `Password@123` | Nguyễn Minh Hiếu | Cổng `/manager`: Kiểm duyệt tin `Job #7`, duyệt xác minh NTD, xử lý báo cáo vi phạm, đối soát PayOS & Analytics |
| **SYSTEM ADMIN** | `admin@campusjob.vn` | `hoang.admin` | `Password@123` | Nguyễn Huy Hoàng | Cổng `/admin`: Quản lý User, Luật kiểm duyệt AI (`/admin/moderation`), Broadcast, System Logs & Backup/Restore SHA-256 |
| **EXCEPTION (Khóa)** | `khoataikhoan@campusjob.vn` | `tuananh_blocked` | `Password@123` | Hoàng Tuấn Anh | Trạng thái `BLOCKED`: Demo chặn đăng nhập tại `/#/login` |
| **EXCEPTION (Chưa OTP)** | `chuaxacthuc@campusjob.vn` | `minhkhai_unverified` | `Password@123` | Đỗ Minh Khải | Trạng thái `PENDING_VERIFICATION`: Demo kích hoạt OTP xác minh email inline |

## 2. Quản trị & Kiểm duyệt (1 Admin + 2 Manager)

| ID | Role | Email | Username | Mật khẩu | Họ và tên | Trạng thái | Ghi chú |
|---|---|---|---|---|---|---|---|
| `usr-admin-01` | ADMIN | `admin@campusjob.vn` | `hoang.admin` | `Password@123` | Nguyễn Huy Hoàng | `ACTIVE` | System Admin chính (Phân cảnh 6: /admin) |
| `usr-mgr-01` | MANAGER | `manager@campusjob.vn` | `hieu.manager` | `Password@123` | Nguyễn Minh Hiếu | `ACTIVE` | Manager demo chính (Phân cảnh 5: /manager) |
| `usr-mgr-02` | MANAGER | `linh.manager@campusjob.vn` | `linh.manager` | `Password@123` | Trần Phương Linh | `ACTIVE` | Manager phụ (kiểm duyệt nội dung & xác minh NTD) |

## 3. Tài khoản Ngoại lệ / Kiểm thử Bảo mật (3 tài khoản)

| ID | Email | Username | Mật khẩu | Họ và tên | Trạng thái | Mục đích kiểm thử |
|---|---|---|---|---|---|---|
| `usr-exc-01` | `khoataikhoan@campusjob.vn` | `tuananh_blocked` | `Password@123` | Hoàng Tuấn Anh | `BLOCKED` | Demo chặn đăng nhập tài khoản bị khóa (BLOCKED) |
| `usr-exc-02` | `tamkhoa@campusjob.vn` | `ngocdiep_suspended` | `Password@123` | Vũ Ngọc Diệp | `SUSPENDED` | Tài khoản bị tạm khóa tự động bởi Redis Anti-Spam (SUSPENDED) |
| `usr-exc-03` | `chuaxacthuc@campusjob.vn` | `minhkhai_unverified` | `Password@123` | Đỗ Minh Khải | `PENDING_VERIFICATION` | Demo kích hoạt OTP xác minh email inline tại màn Login |

## 4. Danh sách đầy đủ 50 Tài khoản Nhà tuyển dụng (Recruiters)

| # | ID | Email | Username | Mật khẩu | Đại diện | Đơn vị / Công ty | Mô hình | Khu vực | Xác minh | Số dư Quota |
|---:|---|---|---|---|---|---|---|---|---|---|
| 1 | `usr-rec-01` | `recruiter@campusjob.vn` | `campushub_hr` | `Password@123` | Trần Minh Quân | Chuỗi Cà Phê & Sự Kiện Campus Hub Hòa Lạc | `ENTERPRISE` | Hà Nội - Hòa Lạc | `VERIFIED` | 55 thường / 13 gấp |
| 2 | `usr-rec-02` | `thuha.shop@campusjob.vn` | `thuha_shop` | `Password@123` | Lê Thu Hà | Tiệm Trà Chanh & Bánh Ngọt Hoa Nắng | `HOUSEHOLD_STORE` | Hà Nội - Hòa Lạc | `UNVERIFIED` | 0 thường / 0 gấp |
| 3 | `usr-rec-03` | `quocbao.hr@campusjob.vn` | `quocbao_hr` | `Password@123` | Phạm Quốc Bảo | Trung tâm Anh ngữ Horizon Cầu Giấy | `ENTERPRISE` | Hà Nội - Cầu Giấy | `PENDING_REVIEW` | 85 thường / 20 gấp |
| 4 | `usr-rec-04` | `ntd04@campusjob.vn` | `ntd04_campus` | `Password@123` | Nguyễn Thanh Tùng | Highlands Coffee - Cơ sở Hòa Lạc | `ENTERPRISE` | Hà Nội - Hòa Lạc | `PENDING_REVIEW` | 17 thường / 4 gấp |
| 5 | `usr-rec-05` | `ntd05@campusjob.vn` | `ntd05_campus` | `Password@123` | Hoàng Mai Chi | Nhà sách Trí Tuệ Hòa Lạc | `HOUSEHOLD_STORE` | Hà Nội - Hòa Lạc | `PENDING_REVIEW` | 43 thường / 11 gấp |
| 6 | `usr-rec-06` | `ntd06@campusjob.vn` | `ntd06_campus` | `Password@123` | Vũ Tuấn Kiệt | Cửa hàng Tiện lợi Circle K Hòa Lạc | `ENTERPRISE` | Hà Nội - Hòa Lạc | `PENDING_REVIEW` | 109 thường / 27 gấp |
| 7 | `usr-rec-07` | `ntd07@campusjob.vn` | `ntd07_campus` | `Password@123` | Đặng Thị Bích Ngọc | Phở Cuốn & Bún Chả Phố Cổ Thạch Thất | `HOUSEHOLD_STORE` | Hà Nội - Hòa Lạc | `PENDING_REVIEW` | 84 thường / 21 gấp |
| 8 | `usr-rec-08` | `ntd08@campusjob.vn` | `ntd08_campus` | `Password@123` | Bùi Hải Đăng | Công ty Cổ phần Công nghệ FPT Retail Cầu Giấy | `ENTERPRISE` | Hà Nội - Đống Đa | `PENDING_REVIEW` | 19 thường / 3 gấp |
| 9 | `usr-rec-09` | `ntd09@campusjob.vn` | `ntd09_campus` | `Password@123` | Ngô Thùy Linh | The Coffee House - Chùa Láng | `ENTERPRISE` | Hà Nội - Đống Đa | `PENDING_REVIEW` | 43 thường / 11 gấp |
| 10 | `usr-rec-10` | `ntd10@campusjob.vn` | `ntd10_campus` | `Password@123` | Đỗ Văn Hùng | Rạp chiếu phim Beta Cinemas Thanh Xuân | `ENTERPRISE` | Hà Nội - Thanh Xuân | `CHANGES_REQUESTED` | 108 thường / 28 gấp |
| 11 | `usr-rec-11` | `ntd11@campusjob.vn` | `ntd11_campus` | `Password@123` | Trịnh Bảo Trâm | Trung tâm Gia sư Olympia Hà Nội | `ENTERPRISE` | Hà Nội - Thanh Xuân | `CHANGES_REQUESTED` | 84 thường / 21 gấp |
| 12 | `usr-rec-12` | `ntd12@campusjob.vn` | `ntd12_campus` | `Password@123` | Phan Minh Đức | Tiệm Bánh Ngọt Maison Marou Hai Bà Trưng | `ENTERPRISE` | Hà Nội - Hoàn Kiếm | `REJECTED` | 19 thường / 4 gấp |
| 13 | `usr-rec-13` | `ntd13@campusjob.vn` | `ntd13_campus` | `Password@123` | Lý Quốc Khánh | Kho Vận Giao Hàng Nhanh Nam Từ Liêm | `ENTERPRISE` | Hà Nội - Nam Từ Liêm | `REJECTED` | 45 thường / 10 gấp |
| 14 | `usr-rec-14` | `ntd14@campusjob.vn` | `ntd14_campus` | `Password@123` | Võ Thu Phương | Hộ Kinh Doanh Quán Cơm Gà Xối Mỡ Bách Khoa | `HOUSEHOLD_STORE` | Hà Nội - Hai Bà Trưng | `VERIFIED` | 109 thường / 28 gấp |
| 15 | `usr-rec-15` | `ntd15@campusjob.vn` | `ntd15_campus` | `Password@123` | Nguyễn Xuân Bách | Studio Sáng Tạo & Truyền Thông NovaMedia | `ENTERPRISE` | Hà Nội - Cầu Giấy | `VERIFIED` | 83 thường / 21 gấp |
| 16 | `usr-rec-16` | `ntd16@campusjob.vn` | `ntd16_campus` | `Password@123` | Trần Kim Dung | Shop Thời trang Nữ Mây Boutique | `HOUSEHOLD_STORE` | Hà Nội - Đống Đa | `VERIFIED` | 4 thường / 1 gấp |
| 17 | `usr-rec-17` | `ntd17@campusjob.vn` | `ntd17_campus` | `Password@123` | Lê Anh Tuấn | Công ty Sự kiện & Triển lãm Việt Expo | `ENTERPRISE` | Hà Nội - Nam Từ Liêm | `VERIFIED` | 14 thường / 2 gấp |
| 18 | `usr-rec-18` | `ntd18@campusjob.vn` | `ntd18_campus` | `Password@123` | Phạm Thị Hương Giang | Phụ huynh Phạm Hương Giang (Tìm Gia sư) | `INDIVIDUAL` | Hà Nội - Nam Từ Liêm | `VERIFIED` | 30 thường / 7 gấp |
| 19 | `usr-rec-19` | `ntd19@campusjob.vn` | `ntd19_campus` | `Password@123` | Vũ Đình Nam | Siêu thị WinMart+ Hà Đông | `ENTERPRISE` | Hà Nội - Hà Đông | `VERIFIED` | 79 thường / 20 gấp |
| 20 | `usr-rec-20` | `ntd20@campusjob.vn` | `ntd20_campus` | `Password@123` | Đặng Thanh Sơn | Phúc Long Coffee & Tea Tây Hồ | `ENTERPRISE` | Hà Nội - Tây Hồ | `VERIFIED` | 4 thường / 1 gấp |
| 21 | `usr-rec-21` | `ntd21@campusjob.vn` | `ntd21_campus` | `Password@123` | Nguyễn Hữu Phước | Chuỗi Cà Phê Katinat TP. Thủ Đức | `ENTERPRISE` | TP.HCM - Thủ Đức | `VERIFIED` | 13 thường / 3 gấp |
| 22 | `usr-rec-22` | `ntd22@campusjob.vn` | `ntd22_campus` | `Password@123` | Trần Ngọc Bích | Trung tâm Anh ngữ IELTS Fighter Thủ Đức | `ENTERPRISE` | TP.HCM - Thủ Đức | `VERIFIED` | 29 thường / 7 gấp |
| 23 | `usr-rec-23` | `ntd23@campusjob.vn` | `ntd23_campus` | `Password@123` | Lê Hoàng Sơn | Nhà hàng Pizza 4P's Bến Thành | `ENTERPRISE` | TP.HCM - Quận 1 | `VERIFIED` | 78 thường / 20 gấp |
| 24 | `usr-rec-24` | `ntd24@campusjob.vn` | `ntd24_campus` | `Password@123` | Phạm Thanh Ngân | Cửa hàng Tiện lợi GS25 Quận 1 | `ENTERPRISE` | TP.HCM - Quận 1 | `VERIFIED` | 3 thường / 1 gấp |
| 25 | `usr-rec-25` | `ntd25@campusjob.vn` | `ntd25_campus` | `Password@123` | Vũ Minh Khang | Công ty Tổ chức Sự kiện Saigon Vibe | `ENTERPRISE` | TP.HCM - Bình Thạnh | `VERIFIED` | 14 thường / 2 gấp |
| 26 | `usr-rec-26` | `ntd26@campusjob.vn` | `ntd26_campus` | `Password@123` | Đỗ Thị Hồng Vân | Tiệm Trà Sữa Gong Cha Bình Thạnh | `HOUSEHOLD_STORE` | TP.HCM - Bình Thạnh | `VERIFIED` | 28 thường / 8 gấp |
| 27 | `usr-rec-27` | `ntd27@campusjob.vn` | `ntd27_campus` | `Password@123` | Bùi Quang Huy | Agency Digital Marketing SkyLine HCM | `ENTERPRISE` | TP.HCM - Quận 3 | `VERIFIED` | 79 thường / 19 gấp |
| 28 | `usr-rec-28` | `ntd28@campusjob.vn` | `ntd28_campus` | `Password@123` | Đặng Mỹ Linh | Nhà sách Phương Nam Quận 3 | `ENTERPRISE` | TP.HCM - Quận 3 | `VERIFIED` | 3 thường / 1 gấp |
| 29 | `usr-rec-29` | `ntd29@campusjob.vn` | `ntd29_campus` | `Password@123` | Ngô Quốc Cường | Kho Phân loại Shopee Express Tân Bình | `ENTERPRISE` | TP.HCM - Tân Bình | `VERIFIED` | 13 thường / 3 gấp |
| 30 | `usr-rec-30` | `ntd30@campusjob.vn` | `ntd30_campus` | `Password@123` | Dương Thúy Kiều | Cửa hàng Thời trang Routine Gò Vấp | `ENTERPRISE` | TP.HCM - Gò Vấp | `VERIFIED` | 29 thường / 7 gấp |
| 31 | `usr-rec-31` | `ntd31@campusjob.vn` | `ntd31_campus` | `Password@123` | Lý Gia Thịnh | Phụ huynh Lý Gia Thịnh (Tìm Gia sư Q7) | `INDIVIDUAL` | TP.HCM - Quận 7 | `VERIFIED` | 79 thường / 20 gấp |
| 32 | `usr-rec-32` | `ntd32@campusjob.vn` | `ntd32_campus` | `Password@123` | Hoàng Bảo Châu | Tiệm Bánh Mì & Cà Phê Làng Đại Học | `HOUSEHOLD_STORE` | TP.HCM - Thủ Đức | `VERIFIED` | 3 thường / 1 gấp |
| 33 | `usr-rec-33` | `ntd33@campusjob.vn` | `ntd33_campus` | `Password@123` | Trịnh Công Danh | Công ty Du lịch Vietravel Chi nhánh HCM | `ENTERPRISE` | TP.HCM - Quận 3 | `VERIFIED` | 14 thường / 2 gấp |
| 34 | `usr-rec-34` | `ntd34@campusjob.vn` | `ntd34_campus` | `Password@123` | Phan Văn Thành | Cà Phê Cộng - Bạch Đằng Đà Nẵng | `ENTERPRISE` | Đà Nẵng - Hải Châu | `VERIFIED` | 28 thường / 8 gấp |
| 35 | `usr-rec-35` | `ntd35@campusjob.vn` | `ntd35_campus` | `Password@123` | Võ Thị Thanh Tâm | Khách sạn & Resort Biển Mỹ Khê | `ENTERPRISE` | Đà Nẵng - Sơn Trà | `VERIFIED` | 78 thường / 20 gấp |
| 36 | `usr-rec-36` | `ntd36@campusjob.vn` | `ntd36_campus` | `Password@123` | Nguyễn Đình Trung | Trung tâm Công nghệ & Thiết kế DanangHub | `ENTERPRISE` | Đà Nẵng - Ngũ Hành Sơn | `VERIFIED` | 3 thường / 1 gấp |
| 37 | `usr-rec-37` | `ntd37@campusjob.vn` | `ntd37_campus` | `Password@123` | Trần Hoài Thương | Nhà hàng Hải Sản Bé Mặn Đà Nẵng | `HOUSEHOLD_STORE` | Đà Nẵng - Sơn Trà | `VERIFIED` | 14 thường / 3 gấp |
| 38 | `usr-rec-38` | `ntd38@campusjob.vn` | `ntd38_campus` | `Password@123` | Lê Quang Đạo | Cửa hàng Tiện lợi WinMart Hải Châu | `ENTERPRISE` | Đà Nẵng - Hải Châu | `VERIFIED` | 30 thường / 6 gấp |
| 39 | `usr-rec-39` | `ntd39@campusjob.vn` | `ntd39_campus` | `Password@123` | Phạm Minh Thùy | Trung tâm Ngoại ngữ ILA Đà Nẵng | `ENTERPRISE` | Đà Nẵng - Thanh Khê | `VERIFIED` | 79 thường / 20 gấp |
| 40 | `usr-rec-40` | `ntd40@campusjob.vn` | `ntd40_campus` | `Password@123` | Vũ Hải Yến | Highlands Coffee Lạch Tray Hải Phòng | `ENTERPRISE` | Hải Phòng | `VERIFIED` | 4 thường / 1 gấp |
| 41 | `usr-rec-41` | `ntd41@campusjob.vn` | `ntd41_campus` | `Password@123` | Đỗ Quốc Việt | Trung tâm Sự kiện & Tiệc cưới Lạc Hồng HP | `ENTERPRISE` | Hải Phòng | `VERIFIED` | 14 thường / 3 gấp |
| 42 | `usr-rec-42` | `ntd42@campusjob.vn` | `ntd42_campus` | `Password@123` | Bùi Ngọc Ánh | Cà Phê Bến Ninh Kiều Cần Thơ | `HOUSEHOLD_STORE` | Cần Thơ | `VERIFIED` | 28 thường / 8 gấp |
| 43 | `usr-rec-43` | `ntd43@campusjob.vn` | `ntd43_campus` | `Password@123` | Đặng Minh Tấn | Trung tâm Anh ngữ AMA Cần Thơ | `ENTERPRISE` | Cần Thơ | `VERIFIED` | 79 thường / 19 gấp |
| 44 | `usr-rec-44` | `ntd44@campusjob.vn` | `ntd44_campus` | `Password@123` | Ngô Hoàng Yến | Khách sạn Hương Giang Boutique Huế | `ENTERPRISE` | Thừa Thiên Huế | `VERIFIED` | 4 thường / 0 gấp |
| 45 | `usr-rec-45` | `ntd45@campusjob.vn` | `ntd45_campus` | `Password@123` | Dương Văn Lâm | Tiệm Cà Phê Muối & Bánh Huế Cố Đô | `HOUSEHOLD_STORE` | Thừa Thiên Huế | `VERIFIED` | 14 thường / 3 gấp |
| 46 | `usr-rec-46` | `ntd46@campusjob.vn` | `ntd46_campus` | `Password@123` | Lý Thị Thu Hiền | Công ty Logistics Kinh Bắc - Bắc Ninh | `ENTERPRISE` | Bắc Ninh | `VERIFIED` | 28 thường / 8 gấp |
| 47 | `usr-rec-47` | `ntd47@campusjob.vn` | `ntd47_campus` | `Password@123` | Hoàng Tiến Dũng | Chuỗi Cửa hàng Điện máy Xanh Bắc Ninh | `ENTERPRISE` | Bắc Ninh | `VERIFIED` | 79 thường / 20 gấp |
| 48 | `usr-rec-48` | `ntd48@campusjob.vn` | `ntd48_campus` | `Password@123` | Trịnh Thanh Bình | AEON Mall Canary Bình Dương (Tuyển Part-time) | `ENTERPRISE` | Bình Dương | `VERIFIED` | 3 thường / 1 gấp |
| 49 | `usr-rec-49` | `ntd49@campusjob.vn` | `ntd49_campus` | `Password@123` | Phan Thị Kim Liên | Chuỗi Trà Sữa Phúc Long Biên Hòa | `ENTERPRISE` | Đồng Nai | `VERIFIED` | 14 thường / 3 gấp |
| 50 | `usr-rec-50` | `ntd50@campusjob.vn` | `ntd50_campus` | `Password@123` | Võ Tấn Tài | Công ty Du lịch Biển Đảo Nha Trang | `ENTERPRISE` | Khánh Hòa - Nha Trang | `VERIFIED` | 30 thường / 7 gấp |

## 5. Danh sách đầy đủ 50 Tài khoản Sinh viên (Job Seekers)

| # | ID | Email | Username | Mật khẩu | Họ và tên | Khu vực cư trú | High-Match Alert | Ghi chú |
|---:|---|---|---|---|---|---|---|---|
| 1 | `usr-js-01` | `minhanh.sv@campusjob.vn` | `minhanh_sv` | `Password@123` | Nguyễn Minh Anh | Hà Nội - Hòa Lạc | `OFF` (>80%) | Seeker demo chính (Hà Nội - Hòa Lạc): Hồ sơ, Lịch 24/24h, Matching 4 trọng số, bật High-Match Alert & Chốt Offer trùng ca |
| 2 | `usr-js-02` | `ducmanh.sv@campusjob.vn` | `ducmanh_sv` | `Password@123` | Trần Đức Mạnh | Hà Nội - Hòa Lạc | `ON` (>80%) | Seeker demo 2 (Hòa Lạc): Tranh chấp suất trống cuối cùng (Vacancies=1 trên Job #3) |
| 3 | `usr-js-03` | `thaovy.sv@campusjob.vn` | `thaovy_sv` | `Password@123` | Lê Thảo Vy | Hà Nội - Cầu Giấy | `ON` (>75%) | Seeker demo 3 (Cầu Giấy): Đã bật sẵn High-Match Alert > 75% & ExpectedSalaryMin=null (tái chuẩn hóa trọng số) |
| 4 | `usr-js-04` | `giahuy.sv@campusjob.vn` | `giahuy_sv` | `Password@123` | Phạm Gia Huy | Hà Nội - Hòa Lạc | `ON` (>70%) | Sinh viên khu vực Hà Nội - Hòa Lạc (ngành ưa thích: 4,7,10) |
| 5 | `usr-js-05` | `ngochan.sv@campusjob.vn` | `ngochan_sv` | `Password@123` | Vũ Ngọc Hân | Hà Nội - Hòa Lạc | `OFF` (>75%) | Sinh viên khu vực Hà Nội - Hòa Lạc (ngành ưa thích: 5,8,11) |
| 6 | `usr-js-06` | `hoangnam.sv@campusjob.vn` | `hoangnam_sv` | `Password@123` | Đỗ Hoàng Nam | Hà Nội - Cầu Giấy | `OFF` (>80%) | Sinh viên khu vực Hà Nội - Cầu Giấy (ngành ưa thích: 6,9,12) |
| 7 | `usr-js-07` | `sv07@campusjob.vn` | `sv07_campus` | `Password@123` | Bùi Khánh Linh | Hà Nội - Đống Đa | `OFF` (>85%) | Sinh viên khu vực Hà Nội - Đống Đa (ngành ưa thích: 1,7,10) |
| 8 | `usr-js-08` | `sv08@campusjob.vn` | `sv08_campus` | `Password@123` | Đặng Quang Vinh | Hà Nội - Hai Bà Trưng | `ON` (>70%) | Sinh viên khu vực Hà Nội - Hai Bà Trưng (ngành ưa thích: 2,8,11) |
| 9 | `usr-js-09` | `sv09@campusjob.vn` | `sv09_campus` | `Password@123` | Ngô Phương Thảo | Hà Nội - Thanh Xuân | `OFF` (>75%) | Sinh viên khu vực Hà Nội - Thanh Xuân (ngành ưa thích: 3,9,12) |
| 10 | `usr-js-10` | `sv10@campusjob.vn` | `sv10_campus` | `Password@123` | Dương Tiến Đạt | Hà Nội - Hòa Lạc | `OFF` (>80%) | Sinh viên khu vực Hà Nội - Hòa Lạc (ngành ưa thích: 1,4,10) |
| 11 | `usr-js-11` | `sv11@campusjob.vn` | `sv11_campus` | `Password@123` | Lý Thanh Trúc | Hà Nội - Nam Từ Liêm | `OFF` (>85%) | Sinh viên khu vực Hà Nội - Nam Từ Liêm (ngành ưa thích: 2,5,11) |
| 12 | `usr-js-12` | `sv12@campusjob.vn` | `sv12_campus` | `Password@123` | Hoàng Bảo Long | Hà Nội - Hoàng Mai | `ON` (>70%) | Sinh viên khu vực Hà Nội - Hoàng Mai (ngành ưa thích: 3,6,12) |
| 13 | `usr-js-13` | `sv13@campusjob.vn` | `sv13_campus` | `Password@123` | Trịnh Thu Trang | Hà Nội - Hà Đông | `OFF` (>75%) | Sinh viên khu vực Hà Nội - Hà Đông (ngành ưa thích: 1,4,7) |
| 14 | `usr-js-14` | `sv14@campusjob.vn` | `sv14_campus` | `Password@123` | Phan Anh Khoa | Hà Nội - Bắc Từ Liêm | `OFF` (>80%) | Sinh viên khu vực Hà Nội - Bắc Từ Liêm (ngành ưa thích: 2,5,8) |
| 15 | `usr-js-15` | `sv15@campusjob.vn` | `sv15_campus` | `Password@123` | Võ Thị Kim Ngân | Hà Nội - Tây Hồ | `OFF` (>85%) | Sinh viên khu vực Hà Nội - Tây Hồ (ngành ưa thích: 3,6,9) |
| 16 | `usr-js-16` | `sv16@campusjob.vn` | `sv16_campus` | `Password@123` | Nguyễn Tấn Phát | Hà Nội - Cầu Giấy | `ON` (>70%) | Sinh viên khu vực Hà Nội - Cầu Giấy (ngành ưa thích: 4,7,10) |
| 17 | `usr-js-17` | `sv17@campusjob.vn` | `sv17_campus` | `Password@123` | Trần Hải Yến | Hà Nội - Hai Bà Trưng | `OFF` (>75%) | Sinh viên khu vực Hà Nội - Hai Bà Trưng (ngành ưa thích: 5,8,11) |
| 18 | `usr-js-18` | `sv18@campusjob.vn` | `sv18_campus` | `Password@123` | Lê Quốc Hưng | Hà Nội - Hòa Lạc | `OFF` (>80%) | Sinh viên khu vực Hà Nội - Hòa Lạc (ngành ưa thích: 6,9,12) |
| 19 | `usr-js-19` | `sv19@campusjob.vn` | `sv19_campus` | `Password@123` | Phạm Quỳnh Chi | Hà Nội - Đống Đa | `OFF` (>85%) | Sinh viên khu vực Hà Nội - Đống Đa (ngành ưa thích: 1,7,10) |
| 20 | `usr-js-20` | `sv20@campusjob.vn` | `sv20_campus` | `Password@123` | Vũ Trung Kiên | Hà Nội - Long Biên | `ON` (>70%) | Sinh viên khu vực Hà Nội - Long Biên (ngành ưa thích: 2,8,11) |
| 21 | `usr-js-21` | `sv21@campusjob.vn` | `sv21_campus` | `Password@123` | Đỗ Mỹ Duyên | TP.HCM - Thủ Đức | `OFF` (>75%) | Sinh viên khu vực TP.HCM - Thủ Đức (ngành ưa thích: 3,9,12) |
| 22 | `usr-js-22` | `sv22@campusjob.vn` | `sv22_campus` | `Password@123` | Bùi Nhật Minh | TP.HCM - Thủ Đức | `OFF` (>80%) | Sinh viên khu vực TP.HCM - Thủ Đức (ngành ưa thích: 1,4,10) |
| 23 | `usr-js-23` | `sv23@campusjob.vn` | `sv23_campus` | `Password@123` | Đặng Minh Thư | TP.HCM - Bình Thạnh | `OFF` (>85%) | Sinh viên khu vực TP.HCM - Bình Thạnh (ngành ưa thích: 2,5,11) |
| 24 | `usr-js-24` | `sv24@campusjob.vn` | `sv24_campus` | `Password@123` | Ngô Đức Thịnh | TP.HCM - Quận 5 | `ON` (>70%) | Sinh viên khu vực TP.HCM - Quận 5 (ngành ưa thích: 3,6,12) |
| 25 | `usr-js-25` | `sv25@campusjob.vn` | `sv25_campus` | `Password@123` | Dương Lan Anh | TP.HCM - Quận 10 | `OFF` (>75%) | Sinh viên khu vực TP.HCM - Quận 10 (ngành ưa thích: 1,4,7) |
| 26 | `usr-js-26` | `sv26@campusjob.vn` | `sv26_campus` | `Password@123` | Lý Hoàng Phúc | TP.HCM - Quận 7 | `OFF` (>80%) | Sinh viên khu vực TP.HCM - Quận 7 (ngành ưa thích: 2,5,8) |
| 27 | `usr-js-27` | `sv27@campusjob.vn` | `sv27_campus` | `Password@123` | Hoàng Diệu Linh | TP.HCM - Gò Vấp | `OFF` (>85%) | Sinh viên khu vực TP.HCM - Gò Vấp (ngành ưa thích: 3,6,9) |
| 28 | `usr-js-28` | `sv28@campusjob.vn` | `sv28_campus` | `Password@123` | Trịnh Văn Hiếu | TP.HCM - Thủ Đức | `ON` (>70%) | Sinh viên khu vực TP.HCM - Thủ Đức (ngành ưa thích: 4,7,10) |
| 29 | `usr-js-29` | `sv29@campusjob.vn` | `sv29_campus` | `Password@123` | Phan Thùy Dương | TP.HCM - Quận 3 | `OFF` (>75%) | Sinh viên khu vực TP.HCM - Quận 3 (ngành ưa thích: 5,8,11) |
| 30 | `usr-js-30` | `sv30@campusjob.vn` | `sv30_campus` | `Password@123` | Võ Minh Trí | TP.HCM - Tân Phú | `OFF` (>80%) | Sinh viên khu vực TP.HCM - Tân Phú (ngành ưa thích: 6,9,12) |
| 31 | `usr-js-31` | `sv31@campusjob.vn` | `sv31_campus` | `Password@123` | Nguyễn Hà My | TP.HCM - Quận 5 | `OFF` (>85%) | Sinh viên khu vực TP.HCM - Quận 5 (ngành ưa thích: 1,7,10) |
| 32 | `usr-js-32` | `sv32@campusjob.vn` | `sv32_campus` | `Password@123` | Trần Xuân Trường | TP.HCM - Bình Thạnh | `ON` (>70%) | Sinh viên khu vực TP.HCM - Bình Thạnh (ngành ưa thích: 2,8,11) |
| 33 | `usr-js-33` | `sv33@campusjob.vn` | `sv33_campus` | `Password@123` | Lê Bảo Ngọc | TP.HCM - Tân Bình | `OFF` (>75%) | Sinh viên khu vực TP.HCM - Tân Bình (ngành ưa thích: 3,9,12) |
| 34 | `usr-js-34` | `sv34@campusjob.vn` | `sv34_campus` | `Password@123` | Phạm Hữu Nghĩa | TP.HCM - Thủ Đức | `OFF` (>80%) | Sinh viên khu vực TP.HCM - Thủ Đức (ngành ưa thích: 1,4,10) |
| 35 | `usr-js-35` | `sv35@campusjob.vn` | `sv35_campus` | `Password@123` | Vũ Yến Nhi | Đà Nẵng - Ngũ Hành Sơn | `OFF` (>85%) | Sinh viên khu vực Đà Nẵng - Ngũ Hành Sơn (ngành ưa thích: 2,5,11) |
| 36 | `usr-js-36` | `sv36@campusjob.vn` | `sv36_campus` | `Password@123` | Đỗ Gia Bảo | Đà Nẵng - Liên Chiểu | `ON` (>70%) | Sinh viên khu vực Đà Nẵng - Liên Chiểu (ngành ưa thích: 3,6,12) |
| 37 | `usr-js-37` | `sv37@campusjob.vn` | `sv37_campus` | `Password@123` | Bùi Thanh Hằng | Đà Nẵng - Ngũ Hành Sơn | `OFF` (>75%) | Sinh viên khu vực Đà Nẵng - Ngũ Hành Sơn (ngành ưa thích: 1,4,7) |
| 38 | `usr-js-38` | `sv38@campusjob.vn` | `sv38_campus` | `Password@123` | Đặng Thành Công | Đà Nẵng - Hải Châu | `OFF` (>80%) | Sinh viên khu vực Đà Nẵng - Hải Châu (ngành ưa thích: 2,5,8) |
| 39 | `usr-js-39` | `sv39@campusjob.vn` | `sv39_campus` | `Password@123` | Ngô Kiều Oanh | Đà Nẵng - Thanh Khê | `OFF` (>85%) | Sinh viên khu vực Đà Nẵng - Thanh Khê (ngành ưa thích: 3,6,9) |
| 40 | `usr-js-40` | `sv40@campusjob.vn` | `sv40_campus` | `Password@123` | Dương Việt Anh | Đà Nẵng - Sơn Trà | `ON` (>70%) | Sinh viên khu vực Đà Nẵng - Sơn Trà (ngành ưa thích: 4,7,10) |
| 41 | `usr-js-41` | `sv41@campusjob.vn` | `sv41_campus` | `Password@123` | Lý Mai Phương | Hải Phòng | `OFF` (>75%) | Sinh viên khu vực Hải Phòng (ngành ưa thích: 5,8,11) |
| 42 | `usr-js-42` | `sv42@campusjob.vn` | `sv42_campus` | `Password@123` | Hoàng Đình Khôi | Hải Phòng | `OFF` (>80%) | Sinh viên khu vực Hải Phòng (ngành ưa thích: 6,9,12) |
| 43 | `usr-js-43` | `sv43@campusjob.vn` | `sv43_campus` | `Password@123` | Trịnh Hồng Nhung | Cần Thơ | `OFF` (>85%) | Sinh viên khu vực Cần Thơ (ngành ưa thích: 1,7,10) |
| 44 | `usr-js-44` | `sv44@campusjob.vn` | `sv44_campus` | `Password@123` | Phan Trọng Tấn | Cần Thơ | `ON` (>70%) | Sinh viên khu vực Cần Thơ (ngành ưa thích: 2,8,11) |
| 45 | `usr-js-45` | `sv45@campusjob.vn` | `sv45_campus` | `Password@123` | Võ Cẩm Tú | Thừa Thiên Huế | `OFF` (>75%) | Sinh viên khu vực Thừa Thiên Huế (ngành ưa thích: 3,9,12) |
| 46 | `usr-js-46` | `sv46@campusjob.vn` | `sv46_campus` | `Password@123` | Nguyễn Thế Anh | Thừa Thiên Huế | `OFF` (>80%) | Sinh viên khu vực Thừa Thiên Huế (ngành ưa thích: 1,4,10) |
| 47 | `usr-js-47` | `sv47@campusjob.vn` | `sv47_campus` | `Password@123` | Trần Ánh Nguyệt | Bắc Ninh | `OFF` (>85%) | Sinh viên khu vực Bắc Ninh (ngành ưa thích: 2,5,11) |
| 48 | `usr-js-48` | `sv48@campusjob.vn` | `sv48_campus` | `Password@123` | Lê Chí Thành | Bình Dương | `ON` (>70%) | Sinh viên khu vực Bình Dương (ngành ưa thích: 3,6,12) |
| 49 | `usr-js-49` | `sv49@campusjob.vn` | `sv49_campus` | `Password@123` | Phạm Tuyết Mai | Đồng Nai | `OFF` (>75%) | Sinh viên khu vực Đồng Nai (ngành ưa thích: 1,4,7) |
| 50 | `usr-js-50` | `sv50@campusjob.vn` | `sv50_campus` | `Password@123` | Vũ Khắc Tiệp | Khánh Hòa - Nha Trang | `OFF` (>80%) | Sinh viên khu vực Khánh Hòa - Nha Trang (ngành ưa thích: 2,5,8) |
