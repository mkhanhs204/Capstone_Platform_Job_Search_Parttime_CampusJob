# Báo Cáo Kiểm Thử Tự Động E2E: Tìm Kiếm, Lọc Nâng Cao, Sắp Xếp & Phân Trang Việc Làm

> **Trạng thái:** Toàn bộ **9/9 Test Cases ĐẠT (100% PASSED)**  
> **Dự án:** CampusJob - Nền tảng kết nối việc làm sinh viên theo ca  
> **Phân hệ kiểm thử:** Job Discovery Catalog (`/#/jobs` - [Jobs.tsx](file:///F:/ProjectCampusJob/CampusJob_FrontEnd_Web/src/pages/Jobs.tsx))  
> **Công cụ tự động hóa:** Puppeteer Core (Headless Chrome 1440x960), Node.js E2E Test Suite  
> **Thời gian thực thi:** 2026-11-04 10:34:26 – 10:34:44 (Tổng: 18.7s)

---

## 1. Tổng Quan Kết Quả Kiểm Thử

| # | Mã Kịch Bản | Mục Tiêu & Mô Tả Kiểm Thử | Trạng Thái | Thời Gian | Minh Chứng Ảnh |
|---|-------------|----------------------------|:----------:|:---------:|:--------------:|
| 1 | **TC1** | Tải danh mục ban đầu: Đếm tổng 12 việc làm, phân trang `Trang 1 / 2`, hiển thị đúng 6 card/trang, nút `‹` vô hiệu hóa | **PASSED** | 1.8s | [01_jobs_initial_load.png](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/01_jobs_initial_load.png) |
| 2 | **TC2** | Tìm kiếm từ khóa: Nhập `"Barista"`, submit form, hiển thị đúng 1 việc làm, xuất hiện chip lọc `Từ khóa: "Barista" ×` | **PASSED** | 1.6s | [02_keyword_search_barista.png](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/02_keyword_search_barista.png) |
| 3 | **TC3** | Xóa Filter Chip: Nhấp `×` trên chip, danh sách tự động hoàn nguyên về 12 việc làm và `Trang 1 / 2` | **PASSED** | 1.2s | [03_clear_filter_chip.png](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/03_clear_filter_chip.png) |
| 4 | **TC4** | Lọc theo Khu vực: Chọn `Cầu Giấy` từ dropdown, lọc đúng 3 công việc trong quận Cầu Giấy, sinh chip `Khu vực: Cầu Giấy ×` | **PASSED** | 1.2s | [04_area_filter_cau_giay.png](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/04_area_filter_cau_giay.png) |
| 5 | **TC5** | Lọc nâng cao theo Ngành: Bấm `+ Xem thêm`, tick chọn `"Thiết kế và công nghệ"`, lọc đúng 2 việc làm công nghệ | **PASSED** | 2.2s | [05_category_filter_design.png](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/05_category_filter_design.png) |
| 6 | **TC6** | Lọc theo Mức lương: Chọn radio `"Trên 40.000đ/giờ"`, API lọc chính xác 6 việc làm có mức lương từ 40.000đ đến 85.000đ | **PASSED** | 1.8s | [06_salary_range_high.png](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/06_salary_range_high.png) |
| 7 | **TC7** | Sắp xếp theo Lương cao nhất: Chọn sort `"pay"`, danh sách xếp giảm dần: Hạng 1 là 85.000đ/h, Hạng 2 là 70.000đ/h | **PASSED** | 2.0s | [07_sorted_by_salary_desc.png](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/07_sorted_by_salary_desc.png) |
| 8 | **TC8** | Điều khiển Phân trang: Bấm nút `2` chuyển sang `Trang 2 / 2`, nút `2` active, nút `›` disable, bấm `‹` quay lại `Trang 1 / 2` | **PASSED** | 2.0s | [08_pagination_page_2.png](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/08_pagination_page_2.png) |
| 9 | **TC9** | Xử lý Empty State: Tìm từ khóa không tồn tại, hiển thị thông báo "Không tìm thấy", bấm "Xóa tất cả bộ lọc" phục hồi 12 việc làm | **PASSED** | 3.2s | [09_jobs_empty_state.png](file:///C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/09_jobs_empty_state.png) |

---

## 2. Kiến Trúc Luồng Dữ Liệu & Tương Tác

```mermaid
flowchart TD
    UserAction["Người dùng thao tác (Tìm kiếm / Chọn ngành / Mức lương / Sắp xếp / Chuyển trang)"] --> StateHook["React Hook State Update (q, area, selectedCatId, pay, sort, page)"]
    StateHook --> QueryBuilder["Khởi tạo JobSearchQuery (page, pageSize=6, minSalary, maxSalary, sortBy, ...)"]
    QueryBuilder --> ApiCall["Gọi jobsApi.getJobs(query) -> GET /api/jobs"]
    ApiCall --> Backend["Backend ASP.NET Core: GetJobsListHandler & JobRepository.SearchActiveJobsAsync"]
    Backend --> DB[(MySQL: Jobs, Categories, JobTimeSlots, Applications)]
    DB --> Backend
    Backend --> PaginatedResp["Trả về PaginatedResult&lt;JobSummaryDto&gt; (items, totalCount, totalPages)"]
    PaginatedResp --> RenderList["Cập nhật DOM: 6 JobCards / Trang, Pagination Controls, Badges, Filter Chips"]
```

---

## 3. Chi Tiết Từng Kịch Bản Kiểm Thử & Bằng Chứng

### TC1: Khởi Tạo Danh Mục Việc Làm Ban Đầu & Phân Trang
- **URL truy cập:** `http://localhost:8443/#/jobs`
- **Kết quả kiểm chứng:**
  - Tiêu đề trang: *"Việc làm part-time sinh viên"*.
  - Badge thống kê: **12 việc làm đang mở tuyển dụng**.
  - Chỉ số phân trang: **Trang 1 / 2** (mỗi trang tối đa 6 việc làm theo hằng số `PER = 6`).
  - Danh sách 6 công việc đầu tiên hiển thị đầy đủ thông tin: Tiêu đề, Tên nhà tuyển dụng, Quận huyện, Mức lương theo giờ, Thẻ ca làm việc.
  - Trạng thái điều hướng phân trang: Nút trang trước (`‹`) bị vô hiệu hóa (`disabled`) do đang ở trang 1; nút trang sau (`›`) sẵn sàng hoạt động.
- **Minh chứng chụp màn hình:**
![TC1 - Khởi tạo danh mục việc làm](/C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/01_jobs_initial_load.png)

---

### TC2: Tìm Kiếm Theo Từ Khóa ("Barista") & Render Filter Chip
- **Thao tác:** Nhập từ khóa `"Barista"` vào thanh tìm kiếm và bấm nút `Tìm kiếm →`.
- **Kết quả kiểm chứng:**
  - Hệ thống tự động sinh Filter Chip phía trên danh sách: `Từ khóa: "Barista" × Bỏ lọc`.
  - Kết quả trả về chính xác **1 việc làm**: *"Nhân viên Barista pha chế cà phê sinh viên"*.
  - Chỉ số phân trang tự động điều chỉnh về **Trang 1 / 1**.
- **Minh chứng chụp màn hình:**
![TC2 - Tìm kiếm theo từ khóa](/C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/02_keyword_search_barista.png)

---

### TC3: Xóa Filter Chip ("×") & Tự Động Phục Hồi Danh Sách
- **Thao tác:** Nhấp chuột vào biểu tượng `×` trên Filter Chip `Từ khóa: "Barista"`.
- **Kết quả kiểm chứng:**
  - Filter chip lập tức biến mất khỏi vùng hiển thị.
  - Thanh input tự động làm sạch nội dung.
  - Danh mục lập tức gọi lại API và hoàn nguyên về **12 việc làm**, chỉ số phân trang phục hồi **Trang 1 / 2**.
- **Minh chứng chụp màn hình:**
![TC3 - Xóa Filter Chip phục hồi danh sách](/C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/03_clear_filter_chip.png)

---

### TC4: Lọc Theo Khu Vực / Quận Huyện ("Cầu Giấy")
- **Thao tác:** Lựa chọn quận `"Cầu Giấy"` từ dropdown danh sách khu vực và submit.
- **Kết quả kiểm chứng:**
  - Hiển thị chip lọc: `Khu vực: Cầu Giấy × Bỏ lọc`.
  - Kết quả trả về **3 việc làm** có địa chỉ nằm tại quận Cầu Giấy:
    1. *Nhân viên Barista pha chế cà phê sinh viên* (30.000đ/giờ)
    2. *Thực tập sinh Marketing & Quản trị Fanpage* (50.000đ/giờ)
    3. *Thiết kế Đồ họa Social Media & Banner* (55.000đ/giờ)
- **Minh chứng chụp màn hình:**
![TC4 - Lọc theo khu vực Cầu Giấy](/C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/04_area_filter_cau_giay.png)

---

### TC5: Lọc Nâng Cao Theo Ngành Nghề ("Thiết Kế Và Công Nghệ")
- **Thao tác:** Bấm nút `+ Xem thêm` trên sidebar bộ lọc để mở rộng toàn bộ các danh mục thực tế từ backend; đánh dấu checkbox `"Thiết kế và công nghệ"`.
- **Kết quả kiểm chứng:**
  - Hiển thị chip lọc: `Ngành: Thiết kế và công nghệ × Bỏ lọc`.
  - Kết quả trả về **2 việc làm** thuộc nhóm ngành công nghệ:
    1. *Lập trình viên React & TypeScript Part-time* (70.000đ/giờ)
    2. *Thiết kế Đồ họa Social Media & Banner* (55.000đ/giờ)
- **Minh chứng chụp màn hình:**
![TC5 - Lọc nâng cao theo ngành nghề](/C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/05_category_filter_design.png)

---

### TC6: Lọc Theo Khoảng Mức Lương ("Trên 40.000đ/giờ")
- **Thao tác:** Chọn radio `"Trên 40.000đ/giờ"` tại khối Mức lương theo giờ trên sidebar bộ lọc.
- **Kết quả kiểm chứng:**
  - Hiển thị chip lọc: `Trên 40.000đ/giờ × Bỏ lọc`.
  - Backend lọc qua mệnh đề `Salary >= 40000`, trả về đúng **6 việc làm lương cao**:
    - *Gia sư Tiếng Anh giao tiếp cho học sinh* (85.000đ/giờ)
    - *Lập trình viên React & TypeScript Part-time* (70.000đ/giờ)
    - *Thiết kế Đồ họa Social Media & Banner* (55.000đ/giờ)
    - *Thực tập sinh Marketing & Quản trị Fanpage* (50.000đ/giờ)
    - *Cộng tác viên Nhập liệu & Biên tập Content Online* (45.000đ/giờ)
    - *Nhân viên hỗ trợ Sự kiện & Hội thảo* (40.000đ/giờ)
- **Minh chứng chụp màn hình:**
![TC6 - Lọc theo khoảng mức lương](/C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/06_salary_range_high.png)

---

### TC7: Sắp Xếp Danh Mục Theo Lương Cao Nhất (Sort By Salary Descending)
- **Thao tác:** Lựa chọn mục sắp xếp `"Lương cao nhất"` (`sort = "pay"`) tại dropdown phía trên danh sách công việc.
- **Kết quả kiểm chứng:**
  - API truyền tham số `sortBy=salary&sortOrder=desc`.
  - Thứ tự các việc làm được sắp xếp giảm dần theo mức thu nhập mỗi giờ một cách chuẩn xác:
    - **Hạng 1:** *Gia sư Tiếng Anh giao tiếp cho học sinh* — **85.000đ/giờ**
    - **Hạng 2:** *Lập trình viên React & TypeScript Part-time* — **70.000đ/giờ**
    - **Hạng 3:** *Thiết kế Đồ họa Social Media & Banner* — **55.000đ/giờ**
    - **Hạng 4:** *Thực tập sinh Marketing & Quản trị Fanpage* — **50.000đ/giờ**
- **Minh chứng chụp màn hình:**
![TC7 - Sắp xếp theo lương cao nhất](/C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/07_sorted_by_salary_desc.png)

---

### TC8: Điều Khiển Phân Trang (Trang 1 -> Trang 2 -> Trang 1)
- **Thao tác:** Nhấp trực tiếp vào nút số `"2"` trên thanh điều khiển phân trang ở cuối trang; sau đó nhấp nút mũi tên lùi (`‹`).
- **Kết quả kiểm chứng:**
  - Khi nhấp số `"2"`:
    - Trạng thái trang đổi thành **Trang 2 / 2**.
    - Nút số `"2"` được gắn class active nổi bật (`bg-brand text-white font-bold`).
    - Nút trang sau (`›`) tự động bị vô hiệu hóa (`disabled = true`) do đã đến trang cuối cùng.
    - 6 việc làm của trang 2 (phân khúc mức lương thấp hơn) được hiển thị đầy đủ.
  - Khi nhấp nút lùi (`‹`):
    - Hệ thống chuyển mượt mà về **Trang 1 / 2**.
    - Nút số `"1"` chuyển thành active.
- **Minh chứng chụp màn hình:**
![TC8 - Điều khiển chuyển trang phân trang](/C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/08_pagination_page_2.png)

---

### TC9: Hiển Thị Trạng Thái Trống (Empty State) & Nút Phục Hồi Bộ Lọc
- **Thao tác:** Nhập từ khóa không khớp bất kỳ công việc nào (`TừKhóaKhôngTồnTại99999`) và submit.
- **Kết quả kiểm chứng:**
  - Giao diện ẩn lưới danh sách công việc và thanh phân trang.
  - Khối Empty State viền nét đứt được kích hoạt với thông điệp:
    - Tiêu đề: *"Không tìm thấy công việc phù hợp"*
    - Hướng dẫn: *"Hãy thử bỏ bớt bộ lọc hoặc tìm kiếm với từ khóa khác."*
    - Nút hành động: `Xóa tất cả bộ lọc`
  - Khi nhấp vào nút `Xóa tất cả bộ lọc`:
    - Toàn bộ từ khóa và tiêu chí được xóa sạch.
    - Danh sách lập tức phục hồi đầy đủ **12 việc làm** ban đầu.
- **Minh chứng chụp màn hình:**
![TC9 - Hiển thị Empty State và phục hồi](/C:/Users/ASUS/.gemini/antigravity/brain/cf35138f-3ffa-45d5-841e-0016c8875cf9/screenshots/09_jobs_empty_state.png)

---

## 4. Tổng Kết Kỹ Thuật & Khuyến Nghị

1. **Hiệu năng & Đồng bộ API - UI:**
   - Quá trình tìm kiếm, lọc theo danh mục, lọc theo mức lương, và sắp xếp theo giá trị đều tương tác mượt mà với API backend (`GET /api/jobs`), không xảy ra lỗi giật lag hay crash giao diện.
   - Khi có bộ lọc áp dụng, tổng số đếm `X việc làm phù hợp` và phân trang `Trang x / y` được cập nhật đồng bộ ngay lập tức.
2. **Kinh nghiệm tự động hóa (E2E Lessons Learned):**
   - Các nút có class Tailwind `uppercase` làm thay đổi thuộc tính `innerText` trên cây DOM của Chromium thành chữ in hoa toàn bộ (ví dụ: `"XÓA TẤT CẢ"` thay vì `"Xóa tất cả"`). Bộ test suite đã được chuẩn hóa với xử lý case-insensitive (`toLowerCase().includes(...)`) để đảm bảo tính ổn định tuyệt đối trong môi trường CI/CD.
3. **Mã nguồn kịch bản test:**
   - Kịch bản kiểm thử tự động đã được lưu trữ vĩnh viễn tại [test-jobs-discovery-e2e.mjs](file:///F:/ProjectCampusJob/CampusJob_FrontEnd_Web/scripts/test-jobs-discovery-e2e.mjs) và tích hợp vào `package.json` với script `npm run test:jobs-e2e`.
