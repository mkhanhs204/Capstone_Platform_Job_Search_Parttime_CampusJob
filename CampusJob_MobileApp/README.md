# CampusJob Mobile App (Flutter)

> **Dự án:** CampusJob - Nền tảng kết nối việc làm sinh viên Part-time  
> **Nền tảng:** Flutter (Android & iOS)  
> **Kiến trúc:** Clean Architecture + Feature-based CQRS & Provider State Management  
> **Tài liệu tham khảo:** [Kế hoạch kiến trúc & Phân tích tính năng](../../../Users/Hp/.gemini/antigravity/brain/410f338b-c1e1-4851-8094-e19075bdcfb6/flutter_mobile_app_architecture_and_feature_plan.md)

---

## 1. Phân Chia Chức Năng (Web vs. Mobile App)

### 1.1. Các chức năng CHỈ Web có (Web-Only)
- **Recruiter Portal (Nhà tuyển dụng):** Đăng tin nhiều bước (`JobForm` tạo ca `JobTimeSlot`, yêu cầu kỹ năng, chỉ tiêu), quản lý bảng Kanban ứng viên, mua gói tin PayOS, quản lý hạn mức tin đăng, xem thống kê tuyển dụng.
- **Manager Portal (Ban quản lý):** Kiểm duyệt tin tuyển dụng chờ duyệt, phân tích cờ vi phạm AI Gemini Flash, quản lý bảng giá gói dịch vụ, báo cáo doanh thu & giao dịch toàn sàn, xử lý khiếu nại báo cáo.
- **Admin Portal (Quản trị hệ thống):** Quản trị tài khoản toàn hệ thống (Active, Suspend, Ban), cấu hình chính sách AI, xem System Audit Logs và Database Backups.

### 1.2. Các chức năng CHỈ Mobile App có (Mobile-Only)
- **Định vị GPS Thiết bị Thực tế (Geolocator):** Tự động phát hiện vị trí GPS của sinh viên để tìm việc làm "Quanh tôi" trong bán kính 1km - 15km, tính khoảng cách chính xác theo km tới nơi làm việc.
- **Chấm công / Check-in Ca làm việc bằng mã QR (Mobile Scanner & QR Flutter):** Khi sinh viên đến địa điểm làm việc vào giờ ca làm, sinh viên quét mã QR tại quầy làm việc hoặc hiển thị mã QR ca làm việc trên điện thoại để quản lý chấm công vào/ra ca.
- **Chụp ảnh eKYC & Thẻ sinh viên trực tiếp từ Camera (ImagePicker):** Chụp trực tiếp chân dung selfie và thẻ sinh viên/CCCD từ camera thiết bị, chống giả mạo ảnh tải lên từ thư viện.
- **Thời khóa biểu chạm vuốt (Touch-friendly 60-min Weekly Schedule Grid):** Tối ưu thao tác vuốt chạm trên màn hình cảm ứng để bật/tắt các khung giờ rảnh theo ngày trong tuần cực kỳ trực quan và nhanh chóng.
- **Lưu trữ bảo mật Token Native (FlutterSecureStorage):** Mã hóa Access Token và Refresh Token trong Android Keystore / iOS Keychain, tự động refresh ngầm.

### 1.3. Các chức năng CẢ HAI cùng có (Job Seeker)
- **Xác thực (Authentication):** Đăng nhập (Email/Password, Google Sign-In), Đăng ký tài khoản Sinh viên, Xác thực OTP, Quên mật khẩu.
- **Khám phá Việc làm (Job Discovery):** Danh sách việc làm nổi bật, việc làm phù hợp (Matching Engine BF-05 theo lịch rảnh, khoảng cách, lương, ngành nghề), Tìm kiếm & Bộ lọc đa tiêu chí, Chi tiết việc làm.
- **Lưu việc làm (Saved Jobs):** Danh sách công việc yêu thích đã lưu, thêm/xóa nhanh.
- **Ứng tuyển & Quản lý Ca làm việc (Applications & Offers):** Chọn ca làm việc và nộp đơn ứng tuyển, theo dõi tiến trình đơn (`PENDING`, `OFFERED`, `CONFIRMED`, `COMPLETED`, v.v.), Chấp nhận hoặc Từ chối Offer nhận được từ nhà tuyển dụng, xem lịch sử trạng thái đơn.
- **Thời khóa biểu & Tiêu chí cá nhân (Schedule & Preferences):** Thiết lập lịch rảnh định kỳ hàng tuần, thêm ngày bận đột xuất, điều chỉnh trọng số Matching (khoảng cách, lương, ngành nghề).
- **Cộng đồng Sinh viên (Community):** Bảng tin việc làm, xem bài viết, tạo bài viết mới kèm ảnh, thích/bỏ thích (Like/Unlike), bình luận (Comments), báo cáo vi phạm nội dung (Report).
- **Thông báo (Notifications):** Danh sách thông báo, đánh dấu đã đọc, phân loại thông báo (Offer, Application, System).
- **Hồ sơ cá nhân (Job Seeker Profile):** Xem và chỉnh sửa thông tin cá nhân, cập nhật kỹ năng (`skills`), tải lên CV PDF, quản lý thông tin trường học/khoa/khóa.

---

## 2. Cấu Trúc Thư Mục Dự Án (`lib/`)

```
lib/
├── core/
│   ├── constants/        # AppColors, ApiEndpoints
│   ├── network/          # ApiClient (Dio, Interceptors, Token Refresh)
│   ├── services/         # LocationService (GPS), CameraService, QrService
│   ├── storage/          # SecureStorage (Android Keystore / iOS Keychain)
│   ├── theme/            # AppTheme (Material 3)
│   └── utils/            # CurrencyFormatter, DateFormatter
├── models/               # User, Job, Shift, Application, Schedule, Preference, Community, Notification
├── providers/            # AuthProvider, JobProvider, ApplicationProvider, ScheduleProvider, CommunityProvider, ProfileProvider, NotificationProvider
├── screens/
│   ├── auth/             # LoginScreen, RegisterScreen, ForgotPasswordScreen
│   ├── main_nav_screen.dart # BottomNavigationBar 5 tabs chính
│   ├── jobs/             # JobDiscoveryScreen, JobDetailScreen, JobFilterSheet, SavedJobsScreen
│   ├── applications/     # MyApplicationsScreen, ApplicationDetailScreen, QrCheckInScreen, QrScannerScreen
│   ├── schedule/         # WeeklyScheduleScreen, BusyDatesScreen, PreferencesScreen
│   ├── community/        # CommunityFeedScreen, CreatePostScreen, PostDetailScreen
│   ├── profile/          # ProfileScreen, EditProfileScreen, EkycCameraScreen
│   └── notifications/    # NotificationsScreen
└── widgets/              # JobCard, ShiftCard, StatusBadge, TouchScheduleGrid, EmptyState, CustomTextField
```

---

## 3. Hướng Dẫn Chạy Ứng Dụng

### Cài đặt dependencies
```bash
flutter pub get
```

### Chạy kiểm tra cú pháp và chất lượng mã nguồn
```bash
flutter analyze
flutter test
```

### Chạy ứng dụng
- **Android Emulator / Máy thật:**
```bash
flutter run
```

> **Lưu ý cấu hình IP Backend:**
> Mặc định ứng dụng kết nối tới `http://10.0.2.2:5000/api` (Android Emulator). Bạn có thể đổi IP máy chủ dễ dàng ngay trong ứng dụng tại màn hình **Cá nhân -> Cài đặt kết nối server** (biểu tượng bánh răng ở góc trên bên phải) mà không cần build lại app!
