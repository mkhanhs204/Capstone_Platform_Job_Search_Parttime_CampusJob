# CampusJob - FrontEnd Web (Vite + React 19 + TypeScript)

Dự án giao diện người dùng Web dành cho nền tảng tìm kiếm việc làm sinh viên **CampusJob**.

## 1. Cấu hình kết nối API Backend
* Mặc định Vite được cấu hình Proxy chuyển tiếp các request bắt đầu bằng `/api` sang máy chủ ASP.NET Core Backend tại `http://localhost:5042`.
* Tùy biến địa chỉ Backend qua file `.env`:
```env
VITE_API_BASE_URL=http://localhost:5042
```

## 2. Các API Authentication đã được tích hợp

| Nghiệp vụ | Phương thức & Endpoint | Mô tả |
| :--- | :--- | :--- |
| **Đăng nhập** | `POST /api/Auth/login` | Đăng nhập tài khoản, nhận `AccessToken` và lưu `RefreshToken` qua HttpOnly cookie |
| **Đăng ký** | `POST /api/Auth/register` | Đăng ký tài khoản Sinh viên / Doanh nghiệp mới |
| **Xác thực Email OTP** | `POST /api/Auth/verify-email` | Nhập mã OTP 6 số để kích hoạt tài khoản |
| **Gửi lại mã OTP** | `POST /api/Auth/resend-otp` | Yêu cầu gửi lại mã OTP mới qua email |
| **Quên mật khẩu** | `POST /api/Auth/forgot-password` | Gửi yêu cầu đặt lại mật khẩu về email |
| **Đặt lại mật khẩu** | `POST /api/Auth/reset-password` | Nhập mã OTP và mật khẩu mới |
| **Làm mới Token** | `POST /api/Auth/refresh-token` | Tự động làm mới AccessToken ngầm khi token hết hạn (401 Interceptor) |
| **Đăng xuất** | `POST /api/Auth/logout` | Hủy session và xóa cookie phiên đăng nhập |
| **Hồ sơ cá nhân** | `GET /api/Account/profile` | Đồng bộ dữ liệu người dùng khi tải trang |
| **Cập nhật hồ sơ** | `PUT /api/Account/profile` | Cập nhật họ tên, số điện thoại |
| **Đổi mật khẩu** | `POST /api/Auth/change-password` | Đổi mật khẩu trong trang quản lý tài khoản |

## 3. Các API SavedJobs & Schedule đã được tích hợp

| Nghiệp vụ | Phương thức & Endpoint | Mô tả |
| :--- | :--- | :--- |
| **Lấy danh sách việc đã lưu** | `GET /api/job-seekers/me/saved-jobs` | Lấy danh sách việc làm đã đánh dấu lưu phân trang |
| **Lưu tin tuyển dụng** | `POST /api/job-seekers/me/saved-jobs/{jobId}` | Đánh dấu lưu tin (hỗ trợ Optimistic UI trên JobCard & JobDetail) |
| **Bỏ lưu tin tuyển dụng** | `DELETE /api/job-seekers/me/saved-jobs/{jobId}` | Bỏ lưu tin tuyển dụng khỏi danh sách cá nhân |
| **Lấy thời khóa biểu sinh viên** | `GET /api/job-seekers/me/schedule` | Lấy thông tin lưới khung giờ mẫu, lịch tuần rảnh/bận và ngày bận đột xuất |
| **Cập nhật lịch tuần** | `PUT /api/job-seekers/me/schedule/weekly` | Tự động đồng bộ ma trận 21 ô rảnh/bận lên máy chủ |
| **Thêm ngày bận đột xuất** | `POST /api/job-seekers/me/schedule/specific-busy-dates` | Thêm lịch thi, việc bận cụ thể kèm ngày, giờ và ghi chú |
| **Xóa ngày bận đột xuất** | `DELETE /api/job-seekers/me/schedule/specific-busy-dates/{id}` | Xóa ngày bận cụ thể |

## 4. Khởi chạy dự án

### Cài đặt thư viện:
```powershell
npm install
```

### Chạy chế độ phát triển (Development):
```powershell
npm run dev
```

### Đóng gói sản phẩm (Build Production):
```powershell
npm run build
```
