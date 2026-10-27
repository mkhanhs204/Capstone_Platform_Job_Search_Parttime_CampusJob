# Kế Hoạch Triển Khai Hoàn Thiện Hệ Thống eKYC Nhà Tuyển Dụng & Bảo Mật Dữ Liệu CCCD

> **Tài liệu đề xuất pháp lý đi kèm:** `docs/architecture/EKYC_CCCD_Privacy_And_Security_Proposal.md`

---

## Giai đoạn 1: Chuẩn hóa Quyền riêng tư & Tối giản hóa dữ liệu tại `CampusJob_eKYC` (Python FastAPI)
1. Cập nhật `app/utils/cccd_validator.py`:
   - Thêm `mask_cccd_number(cccd: str) -> str` (`001*****2345`).
   - Thêm `get_province_name(cccd: str) -> Optional[str]`.
   - Thêm `is_cccd_expired(expiry_date_str: Optional[str]) -> bool`.
2. Cập nhật `app/models/schemas.py` & `app/services/ocr_service.py`:
   - Bổ sung `id_number_masked`, `province_name`, `is_expired` vào `CccdOcrData`.
   - Loại bỏ `place_of_origin`, `place_of_residence`, `raw_texts` khỏi kết quả trả về để tuân thủ nguyên tắc *Data Minimization* (Nghị định 13/2023/NĐ-CP).
3. Cập nhật `app/api/v1/ekyc_router.py` & `tests/test_ekyc_api.py`:
   - Kiểm tra giới hạn dung lượng ảnh (`MAX_IMAGE_SIZE_MB`).
   - Giải phóng bộ nhớ (`del card_bytes, selfie_bytes`) ngay khi xử lý xong.

## Giai đoạn 2: Cập nhật Domain Entity `Recruiter`, Cấu hình DB & Chạy EF Core Migration (`CampusJob_Backend`)
1. Cập nhật `src/CampusJob.Domain/Entities/Recruiter.cs`:
   - Bổ sung `CitizenIdHash`, `CitizenIdMasked`, `CitizenIdEncrypted`, `VerifiedFullName`, `CccdExpiryDate`, `FaceMatchScore`, `VerifiedAtUtc`, `PrivacyConsentAtUtc`.
2. Cập nhật `src/CampusJob.Infrastructure/Persistence/Configurations/SchemaModelConfiguration.cs`:
   - Cấu hình các cột mới cho bảng `recruiter` và tạo Unique Index `uq_recruiter_citizen_id_hash` trên cột `citizen_id_hash`.
3. Chạy EF Core Migration:
   - `dotnet ef migrations add AddRecruiterEkycSecurityFields --project src/CampusJob.Infrastructure --startup-project src/CampusJob.API`
   - `dotnet ef database update --project src/CampusJob.Infrastructure --startup-project src/CampusJob.API`

## Giai đoạn 3: Triển khai Mã hóa 3 Lớp (`ICccdSecurityService`) & API eKYC Nhà Tuyển Dụng (`CampusJob_Backend`)
1. Tạo `ICccdSecurityService` và `CccdSecurityService`:
   - `ComputeHash(rawCccd)` dùng `HMAC-SHA256`.
   - `Mask(rawCccd)` tạo chuỗi `001*****2345`.
   - `Encrypt(rawCccd)` / `Decrypt(cipher)` dùng `AES-256-GCM`.
2. Mở rộng `IRecruiterRepository` và `RecruiterRepository`:
   - Kiểm tra trùng lặp `CitizenIdHash` giữa các tài khoản Nhà tuyển dụng (chống tạo lại tài khoản sau khi bị khóa).
3. Tạo các Handler trong `CampusJob.Application/Features/Recruiters/`:
   - `GetMyRecruiterProfileHandler` (`GET /api/recruiters/me/profile`)
   - `UpdateMyRecruiterProfileHandler` (`PUT /api/recruiters/me/profile`)
   - `VerifyRecruiterEkycHandler` (`POST /api/recruiters/me/ekyc`)

## Giai đoạn 4: Tích hợp Giao diện eKYC Nhà Tuyển Dụng & Chống giả mạo Liveness (`CampusJob_FrontEnd_Web`)
1. Tạo `src/api/recruiters.ts` kết nối với `/api/recruiters/me/profile` và `/api/recruiters/me/ekyc`.
2. Nâng cấp `src/pages/recruiter/Company.tsx`:
   - Tích hợp luồng eKYC 3 bước: Tải ảnh mặt trước CCCD -> Chụp Selfie trực tiếp qua Webcam (Liveness) -> Tick đồng ý điều khoản bảo vệ dữ liệu cá nhân (Nghị định 13/2023/NĐ-CP) -> Gửi xác thực.
   - Hiển thị Huy hiệu Đã xác minh kèm số CCCD đã che (`001*****2345`), tên người đại diện và điểm khớp sinh trắc học.
