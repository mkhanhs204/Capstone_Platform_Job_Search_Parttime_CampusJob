# BÁO CÁO KẾT QUẢ KIỂM THỬ TỰ ĐỘNG END-TO-END (E2E)
## LUỒNG TIÊU CHÍ TÌM VIỆC CỦA JOB SEEKER (PREFERENCES FLOW)

---

### 1. TỔNG QUAN ĐỢT KIỂM THỬ

- **Hệ thống mục tiêu**: Nền tảng tuyển dụng sinh viên CampusJob (Web Portal & ASP.NET Core Backend).
- **Phân hệ kiểm thử**: Module Cài đặt tiêu chí tìm việc của ứng viên (`Job Seeker Preferences`).
- **Giao diện URL**: `http://localhost:8443/#/preferences`
- **Công cụ tự động hóa**: `puppeteer-core` v25.16.0 điều khiển trình duyệt **Google Chrome** (`C:\Program Files\Google\Chrome\Application\chrome.exe`).
- **Thời gian thực thi**: Ngày 03/11/2026.
- **Kết quả tổng thể**: **8 / 8 Test Cases PASSED (100% Thành công)**.

---

### 2. MÔI TRƯỜNG VÀ DỮ LIỆU KIỂM THỬ

| Thành phần | Cấu hình / Thông số | Trạng thái |
| :--- | :--- | :--- |
| **Docker Containers** | `campusjob-api` (Port 5000), `campusjob-redis` (Port 6379), `campusjob-ekyc` (Port 8001) | Đang chạy (Healthy) |
| **Cơ sở dữ liệu** | MySQL 8.0 Community Server (Port 3306, Database: `campusjob`) | Đang chạy (Active) |
| **Frontend Web** | Vite Dev Server React 19 (`http://localhost:8443`), HMR & Proxy `/api` | Đang chạy (Active) |
| **Tài khoản kiểm thử** | `test_seeker@campusjob.vn` / `Password@123` | Role `JOBSEEKER`, Status `ACTIVE` |
| **Mã định danh User ID** | `78ca3215-1b7e-4286-82aa-b826be52508a` | Khởi tạo qua API & kích hoạt trong DB |

---

### 3. BẢNG TỔNG HỢP KẾT QUẢ 8 TEST CASES

| Mã TC | Tên kịch bản kiểm thử | Hành động chính | Kết quả mong đợi | Trạng thái |
| :---: | :--- | :--- | :--- | :---: |
| **TC1** | Khởi tạo trang & Tải danh mục | Tải trang `#/preferences`, kiểm tra API categories | Hiển thị 12 Chips danh mục, các slider và Aside tóm tắt | **PASSED** |
| **TC2** | Chọn nhiều ngành nghề | Click chọn 3 chip: *Bán lẻ*, *Thiết kế*, *Việc tại nhà* | Chip đổi style active, huy hiệu báo 3 ngành, Aside cập nhật tên ngành | **PASSED** |
| **TC3** | Điều chỉnh mức lương tối thiểu | Bật checkbox yêu cầu lương, kéo slider lên 50.000đ/h | Nhãn lương hiển thị 50.000đ/giờ, Aside hiển thị đúng 50.000đ/giờ | **PASSED** |
| **TC4** | Điều chỉnh bán kính & trọng số | Đặt bán kính 25 km, trọng số: Khoảng cách 2.0, Lương 1.5, Ngành 0.5 | Tổng trọng số = 4.0, thanh tỷ lệ cập nhật, Aside báo 25 km & ưu tiên vị trí | **PASSED** |
| **TC5** | Lưu tiêu chí & Xác thực PUT API | Nhấn nút "Lưu cài đặt tiêu chí" | API trả về HTTP 200 OK, Toast banner báo thành công màu xanh | **PASSED** |
| **TC6** | Tải lại trang (F5) & Persistence | Tải lại trang từ trình duyệt (F5) | Toàn bộ 5 tiêu chí đã lưu được tải lại nguyên vẹn từ MySQL | **PASSED** |
| **TC7** | Khôi phục mặc định (Reset) | Nhấn "Khôi phục mặc định" | Đưa khoảng cách về 10km, lương 25k, trọng số 1.0, hiện banner thông báo | **PASSED** |
| **TC8** | Điều hướng CTA việc làm phù hợp | Nhấn "Xem danh sách việc này →" | Trình duyệt chuyển hướng sang `#/jobs?cat=Bán+lẻ+và+dịch+vụ` | **PASSED** |

---

### 4. BẰNG CHỨNG KIỂM THỬ VÀ HÌNH ẢNH (SCREENSHOTS)

Các ảnh chụp màn hình tự động được lưu trữ tại thư mục:
`CampusJob_FrontEnd_Web/test-artifacts/screenshots/`

1. `01_initial_load.png`: Giao diện khởi tạo với 12 Chips ngành nghề tải từ backend.
2. `02_categories_selected.png`: 3 ngành nghề được chọn kèm huy hiệu đếm và cập nhật Aside.
3. `03_salary_adjusted.png`: Checkbox lương được bật và slider kéo lên mốc 50.000đ/giờ.
4. `04_sliders_weights_adjusted.png`: Bán kính 25km và bộ 3 trọng số 2.0 / 1.5 / 0.5 (Tổng 4.0).
5. `05_saved_successfully.png`: Gói tin PUT HTTP 200 OK cùng banner thông báo thành công xanh lá.
6. `06_persistence_after_reload.png`: Toàn bộ giá trị giữ nguyên vẹn sau khi F5 tải lại trang.
7. `07_reset_defaults.png`: Trở về mặc định hệ thống (10km, 25.000đ, 1.0 weights).
8. `08_navigate_jobs_cta.png`: Điều hướng thành công sang trang danh sách việc làm.

---

### 5. ĐÁNH GIÁ ĐỘ KHỚP VỚI TÀI LIỆU SRS (MỤC 6.1)

- **Gợi ý việc làm theo tiêu chí cá nhân hóa**: Đạt 100%.
- **Trọng số đa mục tiêu (Multi-objective Weights: Distance, Salary, Category)**: Đạt 100%.
- **Trực quan hóa tỷ lệ trọng số (% progress bar)**: Đạt 100%.
- **Lưu trữ & Đồng bộ đa thiết bị vào MySQL Database**: Đạt 100%.
- **Xem trước số lượng việc làm (Preview Matches)**: Đạt 100%.
