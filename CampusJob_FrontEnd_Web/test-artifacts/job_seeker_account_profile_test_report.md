# Báo Cáo Kết Quả Kiểm Thử Tự Động Frontend: Quản Lý Tài Khoản & Hồ Sơ Cá Nhân (Account & Profile Workspace)

> **Mục tiêu:** Kiểm thử E2E tự động hóa 100% bằng Puppeteer trên trình duyệt Chrome Headless độ phân giải 1440x960; bao phủ toàn diện 3 trang giao diện người dùng: Cài đặt tài khoản ứng viên (`/#/account`), Không gian quản lý hồ sơ ứng viên 4 Tabs (`/#/me`), và Cài đặt tài khoản nhà tuyển dụng (`/#/r/account`).  
> **Trạng thái thực thi:** **11/11 PASSED (100%)**  
> **Thời gian thực hiện:** 2026-11-05 17:33:28 - 17:34:02 UTC+7  
> **Môi trường:** Frontend React 19 + Tailwind v4 (`http://localhost:8443`), Backend ASP.NET Core 8 Web API (`http://127.0.0.1:5000`), MySQL 8.0 Windows Service (`campusjob`), Redis Cache.

---

## 1. Tóm Tắt Kết Quả Kiểm Thử (Executive Summary)

```mermaid
pie title Kết Quả Kiểm Thử E2E Account & Profile Workspace (11 Test Cases)
    "Passed (Thành công)" : 11
    "Failed (Thất bại)" : 0
```

- **Tổng số kịch bản kiểm thử:** 11 Test Cases
- **Số kịch bản đạt chuẩn (Passed):** 11 / 11 (100%)
- **Số kịch bản thất bại (Failed):** 0
- **Minh chứng hình ảnh:** 11 ảnh chụp toàn trang (Full Page Screenshots) được ghi nhận tự động.

---

## 2. Chi Tiết Thực Thi 11 Kịch Bản Kiểm Thử (Detailed Test Matrix)

| Mã TC | Phân Hệ / URL | Mục Tiêu & Kịch Bản Kiểm Thử | Dữ Liệu Thực Nghiệm | Kết Quả Thực Tế | Trạng Thái |
|:---:|:---|:---|:---|:---|:---:|
| **TC1** | Seeker `/#/account` | **Tải dữ liệu ban đầu:** Đăng nhập ứng viên, mở Cài đặt tài khoản, kiểm tra đồng bộ dữ liệu từ API `GET /api/Account/profile`. | - Email: `test_seeker@campusjob.vn` (disabled)<br>- Họ tên, SĐT, Giới tính, Avatar/Initials | Tải chuẩn xác thông tin cá nhân; trường Email bị vô hiệu hóa chỉnh sửa theo đúng quy định bảo mật. | <span style="color:green;font-weight:bold;">PASSED</span> |
| **TC2** | Seeker `/#/account` | **Bắt lỗi Validation thông tin cá nhân:** Nhập rỗng họ tên, SĐT sai định dạng, ngày sinh dưới 15 tuổi, trường học rỗng và bấm Lưu thay đổi. | - Họ tên: `""`<br>- SĐT: `12345`<br>- Ngày sinh: `2024-01-01`<br>- Trường: `""` | Hiển thị đầy đủ 4 cảnh báo đỏ: yêu cầu họ tên, yêu cầu SĐT di động 10 số, độ tuổi từ 15-100 tuổi, yêu cầu trường học. | <span style="color:green;font-weight:bold;">PASSED</span> |
| **TC3** | Seeker `/#/account` | **Cập nhật thông tin cá nhân hợp lệ & Reload kiểm tra lưu trữ:** Điền thông tin mới, bấm Lưu thay đổi và reload trang. | - Họ tên: `Nguyễn Văn Test Updated`<br>- SĐT: `0987654321`<br>- Ngày sinh: `2002-05-15`<br>- Giới tính: `Nữ (Female)` | Nhận thông báo thành công `✓ Đã cập nhật thông tin thành công.`. Sau khi reload trang, dữ liệu mới được bảo toàn 100%. | <span style="color:green;font-weight:bold;">PASSED</span> |
| **TC4** | Seeker `/#/account` | **Validation form Đổi mật khẩu:** Kiểm tra cơ chế chặn mật khẩu mới yếu và mật khẩu xác nhận không khớp. | - Mật khẩu mới: `123`<br>- Xác nhận mật khẩu: `456` | Hiển thị lỗi mật khẩu mới cần tối thiểu 8 ký tự kèm chữ số và ký tự đặc biệt; lỗi mật khẩu xác nhận chưa khớp. | <span style="color:green;font-weight:bold;">PASSED</span> |
| **TC5** | Seeker `/#/account` | **Đổi mật khẩu thành công & Khôi phục mật khẩu gốc:** Đổi sang `NewPassword@2026`, đăng nhập lại xác thực session mới và khôi phục về `Password@123`. | - Mật khẩu mới: `NewPassword@2026`<br>- Mật khẩu khôi phục: `Password@123` | Đổi mật khẩu thành công; xác thực đăng nhập lại bằng mật khẩu mới thành công; sau đó khôi phục bảo toàn an toàn mật khẩu cũ. | <span style="color:green;font-weight:bold;">PASSED</span> |
| **TC6** | Seeker `/#/me` | **Tải không gian Hồ sơ (Tab 1: Tổng quan):** Kiểm tra cấu trúc 4 tab điều hướng, thông tin định danh, công tắc công khai và textarea giới thiệu. | URL: `/#/me`<br>Tab mặc định: `"Tổng quan"` | Hiển thị đủ 4 tab: Tổng quan, Kỹ năng & kinh nghiệm, CV, Xem trước. Tải đúng tiêu đề hồ sơ và bộ đếm `X/1000 ký tự`. | <span style="color:green;font-weight:bold;">PASSED</span> |
| **TC7** | Seeker `/#/me` | **Cập nhật Giới thiệu & Toggle Trạng thái công khai:** Nhập nội dung giới thiệu sinh viên năm 3, lưu API và bật/tắt công tắc tìm việc. | Nội dung: 87 ký tự giới thiệu thế mạnh part-time | Phản hồi thông báo "Đã lưu giới thiệu" màu xanh; bộ đếm cập nhật `87/1000 ký tự`; công tắc chuyển đổi giữa "Đang công khai" và "Đang ẩn" tức thì. | <span style="color:green;font-weight:bold;">PASSED</span> |
| **TC8** | Seeker `/#/me` | **Quản lý Kỹ năng (Tab 2: Kỹ năng & kinh nghiệm):** Chuyển sang Tab 2, chọn kỹ năng danh mục, chọn mức độ Thành thạo, thêm và xóa kỹ năng. | - Kỹ năng: `Chăm sóc khách hàng`<br>- Cấp độ: `Thành thạo (ADVANCED)` | Thẻ kỹ năng hiển thị badge xanh lá `Thành thạo`; hành động xóa kỹ năng phản hồi ngay lập tức trên giao diện. | <span style="color:green;font-weight:bold;">PASSED</span> |
| **TC9** | Seeker `/#/me` | **Quản lý CV hiện hành (Tab 3: CV):** Chuyển sang Tab 3, kiểm tra các ràng buộc tệp CV PDF và trạng thái tải lên. | Tệp quy chuẩn: PDF dung lượng ≤ 5 MB | Hiển thị hướng dẫn quy định lưu 01 bản CV PDF đám mây; nút mở hộp thoại tải tệp và trạng thái tệp hợp lệ. | <span style="color:green;font-weight:bold;">PASSED</span> |
| **TC10** | Seeker `/#/me` | **Xem trước hồ sơ theo góc nhìn Nhà tuyển dụng (Tab 4: Xem trước):** Chuyển sang Tab 4, kiểm tra bản Public Profile Preview. | Tab: `"Xem trước"` | Thẻ Card ứng viên định dạng chuẩn mực: Họ tên, Trạng thái Công khai, Giới thiệu bản thân và nút Làm mới bản xem trước. | <span style="color:green;font-weight:bold;">PASSED</span> |
| **TC11** | Recruiter `/#/r/account` | **Cài đặt tài khoản Nhà tuyển dụng:** Đăng nhập tài khoản Recruiter, mở trang tài khoản doanh nghiệp, kiểm tra và cập nhật người đại diện. | Session: `recruiter.demo@campusjob.vn` | Tải đúng email doanh nghiệp (disabled); cập nhật tên người phụ trách thành công với thông báo xanh `✓ Đã cập nhật thông tin thành công.`. | <span style="color:green;font-weight:bold;">PASSED</span> |

---

## 3. Minh Chứng Hình Ảnh Từng Bước Kiểm Thử (Visual Test Evidence)

````carousel
![01_account_initial_load](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/01_account_initial_load.png)
<!-- slide -->
![02_account_validation_errors](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/02_account_validation_errors.png)
<!-- slide -->
![03_account_updated_persisted](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/03_account_updated_persisted.png)
<!-- slide -->
![04_password_validation_errors](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/04_password_validation_errors.png)
<!-- slide -->
![05_password_change_success](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/05_password_change_success.png)
<!-- slide -->
![06_me_overview_tab](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/06_me_overview_tab.png)
<!-- slide -->
![07_me_intro_and_toggle](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/07_me_intro_and_toggle.png)
<!-- slide -->
![08_me_skills_tab](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/08_me_skills_tab.png)
<!-- slide -->
![09_me_cv_tab](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/09_me_cv_tab.png)
<!-- slide -->
![10_me_public_preview_tab](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/10_me_public_preview_tab.png)
<!-- slide -->
![11_recruiter_account](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/11_recruiter_account.png)
````

---

## 4. Tệp Cấu Hình & Kịch Bản Kiểm Thử Đi Kèm

- **File kịch bản tự động hóa:** [`test-account-profile-e2e.mjs`](file:///F:/ProjectCampusJob/CampusJob_FrontEnd_Web/scripts/test-account-profile-e2e.mjs)
- **Lệnh thực thi trong `package.json`:** `npm run test:account-profile-e2e`
- **Tệp lưu kết quả kiểm thử:** [`account_profile_test_run_results.json`](file:///F:/ProjectCampusJob/CampusJob_FrontEnd_Web/test-artifacts/account_profile_test_run_results.json)
- **Kho lưu trữ ảnh chứng minh:** [`screenshots/`](file:///F:/ProjectCampusJob/CampusJob_FrontEnd_Web/test-artifacts/screenshots/)

---

## 5. Kết Luận & Đánh Giá Chất Lượng

1. **Tính tương thích & Độ tin cậy (Reliability):** Phân hệ Quản lý Tài khoản & Hồ sơ đã vượt qua 100% các tiêu chí nghiêm ngặt từ xác thực frontend, bắt lỗi trường dữ liệu, xử lý phiên làm việc bảo mật khi đổi mật khẩu, đến tính bền vững của dữ liệu sau khi tải lại trang.
2. **Tính trải nghiệm người dùng (UX):** Phản hồi trạng thái tức thời qua các thẻ thông báo màu xanh, hỗ trợ đếm ký tự trực quan và công tắc chuyển đổi chế độ công khai mượt mà.
3. **Sẵn sàng triển khai:** Cả hai luồng nghiệp vụ Ứng viên (Seeker) và Nhà tuyển dụng (Recruiter) đều hoàn toàn sẵn sàng cho người dùng cuối và kiểm thử tích hợp mở rộng.
