# Đề Xuất Pháp Lý, Quyền Riêng Tư & Bảo Mật Dữ Liệu CCCD Trong Phân Hệ eKYC Nhà Tuyển Dụng (CampusJob)

> **Tài liệu kiến trúc & tuân thủ pháp lý**
> **Phạm vi áp dụng:** `CampusJob_eKYC` (Python FastAPI), `CampusJob_Backend` (.NET Clean Architecture), `CampusJob_FrontEnd_Web` (React + Vite)
> **Căn cứ pháp lý:** Nghị định 13/2023/NĐ-CP về Bảo vệ dữ liệu cá nhân, Luật Căn cước 2023 (Luật số 26/2023/QH15), Luật An toàn thông tin mạng.
>
> **Cập nhật 30/12/2026:** Nghị định 13/2023/NĐ-CP đã được thay thế từ 01/01/2026 bởi Luật Bảo vệ dữ liệu cá nhân số 91/2025/QH15 và Nghị định 356/2025/NĐ-CP. Các điều khoản của Nghị định 13 trích trong tài liệu này **chưa được rà lại** theo văn bản mới, không dùng làm căn cứ trước khi rà.

---

## 1. Bối cảnh & Mục tiêu nghiệp vụ trong dự án CampusJob

Trong nền tảng việc làm bán thời gian cho sinh viên **CampusJob**, đối tượng **Nhà tuyển dụng (Recruiter)** thường bao gồm:
- Chủ cửa hàng, quán cà phê, nhà hàng, trà sữa, shop thời trang quanh khu vực trường đại học.
- Cá nhân hoặc hộ kinh doanh nhỏ lẻ chưa có pháp nhân công ty lớn, hoặc nhân sự phụ trách tuyển dụng đại diện cho cửa hàng.

**Vấn đề thực tiễn:**
Sinh viên là nhóm đối tượng rất dễ bị tổn thương trước các hình thức **lừa đảo việc làm thêm** (như thu phí đặt cọc đồng phục, đa cấp biến tướng, "việc nhẹ lương cao", quấy rối hoặc quỵt lương). Do đó, bắt buộc hoặc khuyến khích mạnh mẽ Nhà tuyển dụng thực hiện **eKYC qua thẻ Căn cước công dân (CCCD) gắn chip kết hợp so khớp khuôn mặt (Face Matching) & chống giả mạo (Liveness Detection)** mang lại 3 giá trị cốt lõi:
1. **Xác thực danh tính thật (Identity Verification):** Đảm bảo người đăng tin là người thật, ảnh chụp selfie trực tiếp trùng khớp với ảnh chân dung trên thẻ CCCD hợp lệ.
2. **Chống tạo lại tài khoản sau khi bị khóa (Anti Ban-Evading / Anti-Sybil):** Khi một Nhà tuyển dụng bị báo cáo lừa đảo và bị Admin khóa tài khoản (`BLOCKED`), hệ thống phải ngăn chặn người đó dùng lại chính thẻ CCCD cũ để đăng ký một email/tài khoản mới.
3. **Tăng độ tin cậy (Trust Badge):** Hiển thị huy hiệu *"Đã xác minh danh tính (eKYC)"* trên tin tuyển dụng và hồ sơ cửa hàng mà không làm lộ thông tin nhạy cảm của Nhà tuyển dụng.

---

## 2. Khung pháp lý hiện hành tại Việt Nam đối với dữ liệu CCCD & eKYC

Khi thu thập và xử lý thông tin từ thẻ CCCD và khuôn mặt của người dùng tại Việt Nam, hệ thống phần mềm phải tuân thủ nghiêm ngặt 2 văn bản pháp luật trọng tâm:

### 2.1. Nghị định 13/2023/NĐ-CP về Bảo vệ dữ liệu cá nhân (PDPD)
Theo Điều 2 Nghị định 13/2023/NĐ-CP, dữ liệu cá nhân được chia thành **Dữ liệu cá nhân cơ bản** và **Dữ liệu cá nhân nhạy cảm**:
- **Dữ liệu cá nhân cơ bản (Khoản 3 Điều 2):** Họ và tên, ngày tháng năm sinh, giới tính, nơi sinh, quê quán, nơi thường trú, quốc tịch, **hình ảnh của cá nhân**, **số định danh cá nhân (số CCCD)**.
- **Dữ liệu cá nhân nhạy cảm (Khoản 4 Điều 2):** Dữ liệu **sinh trắc học** (khuôn mặt, vector đặc trưng khuôn mặt / Face Embeddings dùng trong DeepFace/MediaPipe), dữ liệu vị trí của cá nhân.

**Các nguyên tắc bắt buộc theo Nghị định 13/2023/NĐ-CP:**
1. **Nguyên tắc Sự đồng ý rõ ràng (Explicit Consent - Điều 11):** Chủ thể dữ liệu phải được biết rõ mục đích xử lý dữ liệu và chủ động đánh dấu đồng ý (không được dùng trạng thái mặc định đã tick sẵn).
2. **Nguyên tắc Thu thập tối thiểu & Giới hạn mục đích (Data Minimization - Điều 3):** Chỉ thu thập và lưu trữ những trường dữ liệu thật sự cần thiết cho mục đích đã công bố.
3. **Nguyên tắc Bảo mật & Mã hóa (Điều 26, 27, 28):** Đối với dữ liệu cá nhân nhạy cảm và số định danh, bên kiểm soát/xử lý dữ liệu phải áp dụng biện pháp **mã hóa (encryption)**, **băm một chiều (hashing)** hoặc **khử nhận dạng (masking/redaction)** trong quá trình lưu trữ và truyền tải.

### 2.2. Luật Căn cước 2023 (Có hiệu lực từ 01/07/2024)
- Nghiêm cấm hành vi giữ thẻ Căn cước trái phép hoặc sử dụng thông tin Căn cước của người khác vào mục đích trái pháp luật.
- Các nền tảng dân sự/thương mại (không phải tổ chức tín dụng, ngân hàng hay dịch vụ công) **không nên lưu trữ vĩnh viễn ảnh chụp mặt trước/mặt sau thẻ CCCD dạng thô** trên ổ đĩa hoặc dịch vụ lưu trữ đám mây (Cloudinary/S3). Nếu kho ảnh này bị lộ (data breach), kẻ gian có thể dùng ảnh CCCD + ảnh Selfie để đi vay tín dụng đen (eKYC ngân hàng/fintech) hoặc mở tài khoản ngân hàng giả mạo, gây hậu quả pháp lý nghiêm trọng.

---

## 3. Đề xuất Kiến trúc Lưu trữ & Sử dụng dữ liệu CCCD (5 Nguyên tắc Vàng)

Để vừa đáp ứng trọn vẹn bài toán chống lừa đảo trên CampusJob, vừa **an toàn tuyệt đối về mặt pháp lý & bảo mật**, hệ thống áp dụng kiến trúc **Zero-Retention đối với ảnh thô** kết hợp **Bảo vệ 3 lớp đối với số CCCD**.

```mermaid
flowchart LR
    subgraph FE["1. Frontend (React + MediaPipe)"]
        Consent["Tick đồng ý NĐ 13/2023"] --> Liveness["MediaPipe Liveness (Chớp mắt)"]
        Liveness --> Upload["Gửi ảnh CCCD + Selfie qua HTTPS"]
    end

    subgraph BE_PY["2. CampusJob_eKYC (FastAPI - In-Memory)"]
        RAM["Đọc ảnh trực tiếp trên RAM (BytesIO)"] --> OCR["PaddleOCR + VietOCR + Check 12 số"]
        RAM --> Face["DeepFace Verify (ArcFace/Facenet)"]
        OCR --> Wipe["Giải phóng RAM ngay khi trả kết quả (Zero-Retention)"]
        Face --> Wipe
    end

    subgraph BE_NET["3. CampusJob_Backend (.NET Clean Arch)"]
        Hash["Lớp 1: HMAC-SHA256(CCCD, SecretKey) -> CitizenIdHash (UNIQUE)"]
        Mask["Lớp 2: Masking -> CitizenIdMasked (001*****2345)"]
        Enc["Lớp 3: AES-256-GCM(CCCD, MasterKey) -> CitizenIdEncrypted"]
    end

    Upload --> RAM
    Wipe --> Hash
    Wipe --> Mask
    Wipe --> Enc
```

### Nguyên tắc 1: Chính sách "Zero-Retention" (Không lưu trữ) đối với Ảnh CCCD, Ảnh Selfie và Vector Sinh trắc học
* **Cách làm:**
  * Khi Nhà tuyển dụng gửi ảnh mặt trước CCCD và ảnh Selfie từ trình duyệt lên `.NET Backend` (`RecruitersController`) và chuyển tiếp sang microservice `CampusJob_eKYC` (FastAPI), toàn bộ luồng dữ liệu ảnh được giữ **100% trên bộ nhớ RAM** (`MemoryStream` trong C# và `io.BytesIO` / `numpy.ndarray` trong Python).
  * **Tuyệt đối không** lưu file ảnh CCCD hay ảnh Selfie xuống ổ cứng server, thư mục `tmp`, hay upload lên Cloudinary.
  * **Tuyệt đối không** lưu vector đặc trưng khuôn mặt (Face Embeddings) vào cơ sở dữ liệu sau khi phiên đối sánh kết thúc.
  * Ngay khi FastAPI trả kết quả JSON (`is_verified`, `ocr`, `face_match`), bộ nhớ chứa ma trận điểm ảnh được giải phóng ngay lập tức.
* **Lý do:**
  * Triệt tiêu 100% rủi ro lộ lọt hình ảnh CCCD và ảnh chân dung người dùng nếu hệ thống lưu trữ file (Cloudinary/Storage) hoặc Database bị tấn công.
  * Tuân thủ mức cao nhất đối với dữ liệu sinh trắc học theo Điều 28 Nghị định 13/2023/NĐ-CP (chỉ xử lý tức thời để xác thực, không lưu trữ lâu dài).
  * Tiết kiệm dung lượng lưu trữ và băng thông đám mây cho dự án.

---

### Nguyên tắc 2: Bảo vệ Số CCCD 12 số theo Mô hình 3 Lớp (Hash + Mask + AES-256-GCM)
Không bao giờ lưu số CCCD dạng văn bản thuần (Plaintext `001202012345`) trong bất kỳ cột nào của bảng `recruiter` hay `users`. Thay vào đó, tách mục đích sử dụng thành 3 trường chuyên biệt trong bảng `recruiter`:

| Tên trường trong DB (`recruiter`) | Kiểu dữ liệu | Phương pháp tạo | Mục đích sử dụng & Lý do kỹ thuật |
| :--- | :--- | :--- | :--- |
| **`citizen_id_hash`** | `varchar(64)` (`UNIQUE`) | `HMAC-SHA256(cccd_12_digits, ServerPepperKey)` | **Chống trùng lặp & Chống lách lệnh cấm (Anti-Fraud):** Khi một Nhà tuyển dụng thực hiện eKYC, hệ thống băm số CCCD với khóa bí mật của server (`ServerPepperKey`) và kiểm tra trong DB. Nếu `citizen_id_hash` đã tồn tại ở một tài khoản khác (đặc biệt là tài khoản đã bị khóa do lừa đảo), hệ thống lập tức từ chối xác minh. Vì dùng `HMAC-SHA256` kèm khóa bí mật trên server (thay vì SHA-256 thường), kể cả khi lộ toàn bộ bảng DB, kẻ tấn công cũng **không thể dùng bảng vét cạn (Rainbow Table)** đối với tập $10^{12}$ số CCCD để dịch ngược ra số gốc. |
| **`citizen_id_masked`** | `varchar(20)` | Che 5 chữ số giữa: `001*****2345` | **Hiển thị an toàn trên UI & Trang Quản trị:** Giữ lại 3 số đầu (mã tỉnh/thành phố) và 4 số cuối để chính Nhà tuyển dụng nhận diện thẻ của mình trong trang *Hồ sơ công ty / Tài khoản*, hoặc để Manager/Admin đối chiếu nhanh mà không nhìn thấy toàn bộ số CCCD. |
| **`citizen_id_encrypted`** | `varchar(255)` | `AES-256-GCM(cccd_12_digits, EncryptionKey)` | **Phục vụ hậu kiểm / Tranh chấp pháp lý (Audit & Compliance):** Mã hóa đối xứng xác thực (Authenticated Encryption `AES-256-GCM` với Nonce 12 bytes ngẫu nhiên và Tag 16 bytes). Chỉ có thể giải mã khi có `EncryptionKey` nằm trong biến môi trường bảo mật của Server trong trường hợp cơ quan chức năng yêu cầu cung cấp thông tin khi xảy ra vụ việc lừa đảo sinh viên. |

---

### Nguyên tắc 3: Tối giản hóa dữ liệu trích xuất từ OCR (Data Minimization & Log Redaction)
Trên mặt trước thẻ CCCD Việt Nam có 7 trường thông tin, nhưng CampusJob **không cần và không nên lưu tất cả**:

| Trường trên CCCD | Hành động xử lý tại CampusJob | Lý do |
| :--- | :--- | :--- |
| **Số CCCD (12 số)** | Băm `HMAC-SHA256`, che `Mask` và mã hóa `AES-256-GCM`. Không lưu plaintext. | Chống trùng tài khoản & xác thực cấu trúc 12 số hợp lệ. |
| **Họ và tên** | Lưu vào `recruiter.verified_full_name` và đồng bộ `users.full_name`. | Xác nhận tên thật của người đại diện tuyển dụng. |
| **Ngày sinh & Giới tính** | Đồng bộ vào `users.date_of_birth` và `users.gender` (và kiểm tra đủ $\ge 18$ tuổi). | Đảm bảo người tuyển dụng đủ tuổi chịu trách nhiệm dân sự. |
| **Có giá trị đến (Ngày hết hạn)** | Kiểm tra thẻ còn hạn hay không và lưu vào `recruiter.cccd_expiry_date`. | Ngăn chặn dùng thẻ CCCD đã hết giá trị sử dụng; nhắc xác minh lại khi thẻ hết hạn. |
| **Quê quán (`PlaceOfOrigin`)** | **Loại bỏ (Không lưu vào DB, xóa khỏi API response/log).** | Không phục vụ nghiệp vụ tuyển dụng, giảm thiểu rủi ro lộ thông tin cá nhân theo Điều 3 NĐ 13/2023. |
| **Nơi thường trú (`PlaceOfResidence`)** | **Loại bỏ địa chỉ chi tiết** (chỉ giữ mã tỉnh/thành phố suy ra từ 3 chữ số đầu của CCCD nếu cần). | Địa chỉ nhà riêng của cá nhân khác với địa chỉ cửa hàng tuyển dụng (`CompanyAddress`). Không lưu địa chỉ nhà riêng để bảo vệ quyền riêng tư. |
| **Chuỗi OCR thô (`raw_texts`)** | **Tắt trong môi trường thực tế & không ghi vào file Log.** | Tránh việc số CCCD và địa chỉ thường trú bị lưu vô tình dưới dạng plaintext trong console log / file log của hệ thống. |

---

### Nguyên tắc 4: Lưu vết Sự đồng ý (Consent Audit Trail) & Bằng chứng Xác thực
Theo Điều 11 Nghị định 13/2023/NĐ-CP, hệ thống phải chứng minh được người dùng đã đồng ý cho phép xử lý dữ liệu cá nhân:
- Trước khi bấm **"Bắt đầu xác minh eKYC"**, giao diện Frontend hiển thị rõ cam kết:
  > *"Tôi đồng ý cho phép CampusJob xử lý hình ảnh CCCD và khuôn mặt để xác thực danh tính Nhà tuyển dụng theo Nghị định 13/2023/NĐ-CP. Hình ảnh gốc chỉ được xử lý tức thời trong bộ nhớ và không được lưu trữ sau khi hoàn tất."*
- Khi người dùng tick chọn và gửi request kèm `agreePrivacyPolicy: true`, Backend ghi nhận thời điểm chính xác vào cột **`privacy_consent_at`** (`datetime`) cùng điểm số khớp khuôn mặt **`face_match_score`** (`decimal(5,2)`) và thời điểm hoàn tất **`verified_at`** (`datetime`).

---

### Nguyên tắc 5: Bảo mật đường truyền liên dịch vụ (Microservice Security)
- Giao tiếp từ Frontend lên `.NET Backend` bắt buộc yêu cầu JWT Bearer Token hợp lệ của vai trò `RECRUITER`.
- Giao tiếp nội bộ từ `.NET Backend` sang `CampusJob_eKYC` (FastAPI) được bảo vệ bằng khóa bí mật `X-Internal-Api-Key` và giới hạn kích thước ảnh tối đa (`MAX_IMAGE_SIZE_MB = 10MB`), chỉ chấp nhận định dạng ảnh hợp lệ (`image/jpeg`, `image/png`, `image/webp`) để chống tấn công DoS làm tràn bộ nhớ RAM khi chạy OCR/DeepFace.

---

## 4. Thiết kế Schema Bảng `recruiter` sau khi nâng cấp

Các trường bổ sung vào Entity `Recruiter` (bảng `recruiter` trong MySQL):

| Cột Database (`recruiter`) | Thuộc tính C# (`Recruiter.cs`) | Kiểu dữ liệu MySQL | Nullable | Mô tả |
| :--- | :--- | :--- | :---: | :--- |
| `is_verified` | `IsVerified` | `tinyint(1)` | Không | Trạng thái đã xác minh eKYC thành công (`true`/`false`). |
| `citizen_id_hash` | `CitizenIdHash` | `varchar(64)` (`UNIQUE`) | Có | Mã băm `HMAC-SHA256` của 12 số CCCD (chống dùng 1 CCCD cho nhiều tài khoản). |
| `citizen_id_masked` | `CitizenIdMasked` | `varchar(20)` | Có | Số CCCD đã che (`001*****2345`) để hiển thị trên UI. |
| `citizen_id_encrypted` | `CitizenIdEncrypted` | `varchar(255)` | Có | Chuỗi mã hóa `AES-256-GCM` (Base64 của `Nonce + Ciphertext + Tag`). |
| `verified_full_name` | `VerifiedFullName` | `varchar(100)` | Có | Họ và tên chuẩn trích xuất từ CCCD khi xác minh thành công. |
| `cccd_expiry_date` | `CccdExpiryDate` | `date` | Có | Ngày hết hạn của thẻ CCCD (`DateOnly?`). |
| `face_match_score` | `FaceMatchScore` | `decimal(5,2)` | Có | Độ tương đồng khuôn mặt (`0.00` - `100.00%`). |
| `verified_at` | `VerifiedAtUtc` | `datetime` | Có | Thời điểm hoàn tất xác minh eKYC (UTC). |
| `privacy_consent_at` | `PrivacyConsentAtUtc` | `datetime` | Có | Thời điểm người dùng đồng ý điều khoản xử lý dữ liệu cá nhân (NĐ 13/2023). |
