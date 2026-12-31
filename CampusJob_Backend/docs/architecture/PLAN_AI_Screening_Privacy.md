# Plan: AI chấm hồ sơ không nhận thông tin cá nhân

Ngày lập: 30/12/2026. Trạng thái: **đã xong 5 đợt, chưa commit, chưa lên server.** Nhánh: `mkhanhs-ai-privacy`.

## 1. Vì sao làm

Hội đồng góp ý: prompt đang cho AI của nước ngoài đọc thông tin cá nhân của ứng viên. Đọc code thì có bốn chỗ lộ:

1. Prompt ghi thẳng họ tên, giới tính, ngày sinh, tuổi, địa chỉ (`CandidateEvaluationInputBuilder.cs`).
2. File CV PDF gốc được gửi nguyên, kể cả số điện thoại, email và ảnh chân dung.
3. Sinh viên không đính kèm CV thì hệ thống vẫn lấy CV trong hồ sơ để gửi.
4. Không có bước xin đồng ý. Trang Chính sách bảo mật chưa nhắc tới việc gửi hồ sơ cho AI.

**Kết quả cần đạt**

- Dữ liệu gửi ra ngoài không có họ tên, liên hệ, ngày sinh, giới tính, địa chỉ, ảnh hay file gốc.
- Nhà tuyển dụng vẫn thấy đủ hồ sơ và kết quả từng tiêu chí.
- Chỉ dùng AI khi sinh viên đã đồng ý.

## 2. Luật đã chốt

| Mã | Luật |
|---|---|
| AIP-01 | Không gửi file ra ngoài. Backend tự đọc chữ trong CV và chỉ gửi phần chữ đã che |
| AIP-02 | Không gửi họ tên, giới tính, ngày sinh, tuổi, địa chỉ, liên hệ, link cá nhân, số giấy tờ |
| AIP-03 | Tiêu chí giới tính không chấm tự động. Nhà tuyển dụng tự xem. Tiêu chí này không tính vào phần trăm phù hợp |
| AIP-04 | Tiêu chí tuổi, khu vực, số lần vắng ca, số việc đã hoàn thành do backend xét |
| AIP-05 | Không gửi ảnh và link portfolio. Chỉ gửi phần mô tả đã che |
| AIP-06 | Chỉ dùng AI khi sinh viên tự đánh dấu đồng ý. Ô này không đánh dấu sẵn |
| AIP-07 | Không đồng ý thì vẫn nộp đơn bình thường. Nhà tuyển dụng tự xem hồ sơ |
| AIP-08 | Không đính kèm CV thì không đọc CV |
| AIP-09 | CV đính kèm không đọc được chữ, hoặc quét lại vẫn còn thông tin cá nhân: không gọi AI, chuyển sang "Cần xem thủ công" |
| AIP-10 | Nhật ký chỉ ghi số lượng, không ghi nội dung hồ sơ |

## 3. Luồng mới

```
Sinh viên nộp đơn ── không đồng ý ──> không chấm, nhà tuyển dụng tự xem
        │ đồng ý
        ▼
Worker lấy việc ──> chia tiêu chí
        ├── giới tính ───────────────> chỉ hiện cho nhà tuyển dụng
        ├── tuổi, khu vực, uy tín ───> backend xét
        └── còn lại ──> đọc chữ trong CV ──> che ──> quét lại ──> Gemini
                              │ không đọc được      │ còn sót
                              └──────> Cần xem thủ công <──┘
        ▼
Gộp kết quả ──> lưu như hiện nay
```

**Ví dụ trước và sau**

```
Trước:  Nguyễn Văn An, Nam, sinh 15/05/2004, SĐT 0912 345 678, ở Cầu Giấy
        Phục vụ quán cà phê từ 01/2025 đến 08/2025. IELTS 6.5.

Sau:    [ỨNG VIÊN], SĐT [ĐÃ ẨN]
        Phục vụ quán cà phê, khoảng 8 tháng. IELTS 6.5.
```

## 4. Quyết định kỹ thuật

**Đọc PDF.** Dùng thư viện PdfPig (Apache 2.0), chạy ngay trong API. Giới hạn 10 trang và 20.000 ký tự. Dưới 100 chữ cái hoặc file có mật khẩu thì coi là không đọc được. Chưa làm nhận dạng chữ từ ảnh.

**Che thông tin, hai lớp**

| Lớp | Che gì |
|---|---|
| Giá trị đã biết trong hệ thống | Họ tên (có dấu, không dấu, chữ hoa, tên viết liền), tên đăng nhập, email, số điện thoại, địa chỉ, ngày sinh |
| Nhận ra theo mẫu | Email, số điện thoại Việt Nam, link, CCCD, mã sinh viên, dòng có nhãn như "Ngày sinh:", "Giới tính:", "Địa chỉ:", "Quê quán:", "Dân tộc:", mục "Người tham chiếu" |

- Tên gọi một chữ như "Minh" chỉ che khi đứng sau "em là", "tên", "mình là", để không che nhầm "thông minh".
- Không được che nhầm điểm IELTS, TOEIC, điểm thi, giờ làm, thứ trong tuần.

**Bớt dữ liệu không cần.** Bỏ lương mong muốn, bán kính di chuyển, tên file minh chứng, địa chỉ nơi làm. Địa chỉ nơi làm của tin gia sư có thể là nhà riêng của phụ huynh. Kinh nghiệm chỉ gửi số tháng, không gửi ngày cụ thể.

**Vẫn gửi:** kỹ năng, vị trí và nơi từng làm, tên trường, điểm học và chứng chỉ, ca đăng ký, số lần vắng ca, số việc đã hoàn thành. AI cần chúng để chấm. Các tiêu chí như "Cam kết đúng giờ" dùng số lần vắng ca.

**Chốt chặn cuối.** Quét toàn bộ nội dung ngay trước khi gửi, gồm cả mô tả công việc. Bỏ hẳn trường `Documents` khỏi `CandidateEvaluationInput` để không còn đường nào gửi file.

**Tiêu chí ghép**, ví dụ "Nữ, có kinh nghiệm bán hàng": không chấm tự động cả dòng, và form đăng tin nhắc nhà tuyển dụng tách ra.

**Điểm khi có tiêu chí giới tính.** Bỏ khỏi mẫu số khi tính phần trăm. Thứ tự xếp ứng viên không đổi, vì mọi người trong cùng một tin đều bị bỏ như nhau.

**Dữ liệu cũ.** Đơn đã chấm giữ nguyên kết quả. Đơn cũ chưa có đồng ý thì không gửi AI, kể cả khi bấm chấm lại. Bản app cũ chưa có ô đồng ý thì tính là không đồng ý.

## 5. Thay đổi cơ sở dữ liệu

Một migration duy nhất, `AddAiScreeningConsent`:

| Bảng | Thay đổi |
|---|---|
| `applications` | Thêm `ai_consent_at DATETIME NULL` và `ai_consent_version VARCHAR(20) NULL` |
| `ai_screening_tasks` | Thêm giá trị `MANUAL_REVIEW` cho cột `status`. Mã lý do ghi vào `last_error` có sẵn |

Cập nhật kèm: `schema.sql`, script trong `docs/database/migrations`, snapshot EF. File `seed_demo_defense.sql` thêm thời điểm đồng ý cho đơn mẫu, vì đó là dữ liệu giả.

## 6. Thay đổi API

| API | Thay đổi |
|---|---|
| Nộp đơn | Thêm trường tùy chọn `aiScreeningConsent`, mặc định `false` |
| Danh sách và chi tiết ứng viên | `aiScreeningStatus` có thêm `MANUAL_REVIEW` và `NOT_CONSENTED` |
| Chi tiết ứng viên | Thêm `aiManualReviewReason`, `hasAiConsent`. Mỗi tiêu chí thêm `evaluatedBy`: `AI`, `SYSTEM` hoặc `RECRUITER` |
| Danh sách ứng viên | Mỗi tiêu chí cũng có `evaluatedBy`. `totalCriteriaCount` chỉ đếm tiêu chí được chấm |
| Chi tiết tin của nhà tuyển dụng | Mỗi tiêu chí thêm `evaluatedBy`, để bộ lọc không hiện tiêu chí nhà tuyển dụng tự xem |
| Chấm lại | Chưa có đồng ý thì không gọi AI, trả về trạng thái hiện tại |

`NOT_CONSENTED` chỉ được tính khi trả kết quả, giống `NOT_REQUIRED` hiện nay. Không đổi hay xóa trường cũ.

## 7. Các đợt làm

Cách làm giống lần trước: Sonnet làm từng đợt, Opus tự đọc code và chạy lại kiểm thử rồi mới cho sang đợt sau.

| Đợt | Nội dung | Sonnet bàn giao | Opus xác nhận |
|---|---|---|---|
| 0 | Tách riêng phần bản đồ | ☑ 30/12 | ☑ Đợt 0 hoàn thành |
| 1 | Đồng ý và trạng thái mới (backend) | ☑ 30/12 | ☑ Đợt 1 hoàn thành |
| 2 | Đọc CV, che, chốt chặn, prompt mới (backend) | ☑ 30/12 | ☑ Đợt 2 hoàn thành |
| 3 | Backend tự xét tiêu chí cá nhân | ☑ 30/12 | ☑ Đợt 3 hoàn thành |
| 4 | Giao diện web và điện thoại | ☑ 30/12 | ☑ Đợt 4 hoàn thành |
| 5 | Kiểm tra tổng và tài liệu cho hội đồng | ☑ 30/12 | ☑ Đợt 5 hoàn thành |

### Đợt 0. Tách riêng phần bản đồ
Đang có khoảng 175 mục chưa commit của chức năng bản đồ, trong đó có những file đợt này cũng phải sửa: `ApplicationRepository.cs`, `schema.sql`, `seed_demo_defense.sql`, `JobDetail.tsx`.
- Commit phần bản đồ trước, không push. **Cần chủ dự án đồng ý.**
- Tạo nhánh mới cho phần AI.

### Đợt 1. Đồng ý và trạng thái mới (backend)
- Migration ở mục 5, thêm trường vào `Application.cs`, thêm `ManualReview` vào `AiScreeningTaskStatus.cs`.
- `ApplyForShiftCommand` và `ApplyForShiftHandler`: lưu thời điểm và phiên bản đồng ý. Chỉ tạo việc chờ chấm khi có đồng ý.
- `ClaimEligibleAiScreeningTasksAsync`: chỉ lấy đơn đã đồng ý.
- Bộ lọc "đang chờ" trong `ApplicationRepository.cs`: không đếm đơn chưa đồng ý.
- `ReEvaluateApplicationAsync`: chặn khi chưa đồng ý, trước khi đọc CV.
- `CandidateEvaluationInputBuilder.cs`: bỏ đoạn tự lấy CV trong hồ sơ.

**Đạt khi:** đơn không đồng ý thì không có việc chấm, không lần nào gọi AI hay đọc CV, kể cả khi bấm chấm lại. Đơn không kèm CV thì không đọc CV.

### Đợt 2. Đọc CV, che, chốt chặn, prompt mới (backend)
- `IPdfTextExtractor` và `PdfPigTextExtractor`: đọc chữ từ PDF.
- `CandidateTextRedactor`: che theo hai lớp ở mục 4. Lớp thuần, không gọi mạng, dễ kiểm thử.
- `AiPayloadPrivacyGuard`: quét lại lần cuối.
- `CandidateEvaluationInputBuilder.cs`: bỏ mục thông tin cá nhân, bớt dữ liệu không cần, che thư, giới thiệu, mô tả kinh nghiệm, mô tả portfolio và mô tả công việc.
- Bỏ hàm đọc ảnh portfolio và đường gửi file trong `GeminiCandidateEvaluationClient.cs`.
- `GeminiCandidateEvaluationPromptBuilder.cs`: bỏ yêu cầu xét giới tính, tuổi, địa chỉ. Thêm ba câu: dữ liệu đã ẩn danh; không đoán thông tin cá nhân; thiếu thông tin cá nhân không phải điểm trừ.
- `ProcessAiScreeningTasksHandler.cs`: thêm nhánh "Cần xem thủ công", không thử lại. Lỗi mạng khi tải CV vẫn thử lại như cũ. Đổi `[ỨNG VIÊN]` thành "Ứng viên" trước khi lưu nhận xét.
- Ghi nhật ký: mã đơn, số ký tự, số chỗ đã che theo từng loại.

**Đạt khi:** kiểm thử chặn gói tin gửi Gemini và xác nhận không chứa giá trị cá nhân nào của ứng viên mẫu, không chứa file. Điểm IELTS, TOEIC, điểm thi, lịch vẫn còn nguyên.

**Giới hạn đã biết:** che bằng luật nên không bắt được hết. Còn có thể sót tên người khác viết trong câu văn thường, hoặc tên gọi một chữ của ứng viên nằm giữa câu. Ghi rõ điều này trong tài liệu cho hội đồng (Đợt 5).

### Đợt 3. Backend tự xét tiêu chí cá nhân
- `PersonalCriterionClassifier`: chia tiêu chí thành AI, hệ thống, nhà tuyển dụng.
- Tuổi: đọc các dạng "từ 18 tuổi", "18–25 tuổi", "sinh năm 2003–2006" và so với ngày sinh.
- Khu vực: so tên quận, phường với địa chỉ. Không đủ căn cứ thì "Chưa rõ", không suy đoán.
- Uy tín: chỉ xét khi tiêu chí nêu con số cụ thể, như "không vắng ca" hoặc "đã làm từ 3 việc". Các câu chung vẫn để AI chấm.
- Giới tính: không chấm, bỏ khỏi mẫu số trong `CandidateMatchPercentage.cs` và khỏi trọng số hiển thị.
- Tin chỉ có tiêu chí do hệ thống xét thì không gọi Gemini.
- Không nhầm "Nam Từ Liêm", "Việt Nam", "5 năm" với giới tính nam.

**Đạt khi:** 133 tiêu chí mẫu vẫn được phân loại sang AI như cũ. Có kiểm thử cho từng dạng tuổi, khu vực, uy tín, giới tính, và cho phần trăm khi bỏ tiêu chí giới tính.

**Đã làm thêm khi duyệt:** hôn nhân, dân tộc, tôn giáo, quê quán, đảng viên cũng do nhà tuyển dụng tự xem, vì AI không còn thấy dữ liệu này. Bộ lọc, cách xếp ứng viên và trang tổng quan đều bỏ qua tiêu chí nhà tuyển dụng tự xem. Kết quả AI chấm cũ của các tiêu chí này không hiện nữa.

**Giới hạn đã biết:** cách ghi lạ về tuổi hoặc khu vực, như "2K3-2K6" hay "Quận 1, 3, 5", thì để nhà tuyển dụng tự xem. Tiêu chí viết không dấu, như "Doi tuong: Nu", chưa được nhận ra.

### Đợt 4. Giao diện web và điện thoại

**Sinh viên, form nộp đơn.** Chỉ hiện khi tin có tiêu chí:
```
☐ Cho phép AI hỗ trợ đánh giá hồ sơ
  CampusJob che họ tên, liên hệ, ngày sinh, giới tính, địa chỉ rồi mới gửi
  phần kỹ năng, kinh nghiệm và CV đã che cho dịch vụ AI Gemini của Google
  (máy chủ ở nước ngoài). Không chọn thì bạn vẫn nộp đơn bình thường.
  Xem Chính sách bảo mật
```

**Nhà tuyển dụng**
```
Ứng viên không dùng AI          Hãy xem hồ sơ trực tiếp.
Cần xem thủ công                AI không đọc được CV này. Hãy mở CV để xem.
Giới tính: Nữ                   [Bạn tự xem]  Không tính vào điểm phù hợp
Từ 18 tuổi                      [Hệ thống xét]  Đạt
```

- Web: `JobDetail.tsx`, `seeker/Applications.tsx`, `recruiter/CandidateDetail.tsx`, `recruiter/Candidates.tsx`, `recruiter/JobForm.tsx`, `recruiter/Dashboard.tsx`, `api/applications.ts`, `api/recruiters.ts`.
- Điện thoại: `job_detail_screen.dart`, `application_provider.dart`, `recruiter_candidate_detail_screen.dart`, `recruiter_model.dart`, `status_badge.dart`.
- Sửa câu "AI tổng hợp Giới tính, Năm sinh, Địa chỉ…". Ẩn nút chấm lại khi chưa có đồng ý.
- `Info.tsx`: Chính sách bảo mật nói rõ việc dùng Gemini, gửi gì, không gửi gì, cách rút đồng ý. Các màn nêu tên dịch vụ phải khớp nhau.

**Đạt khi:** ô đồng ý không đánh dấu sẵn, gửi đúng giá trị, không tràn ngang ở 390px. Mọi trạng thái mới hiện đúng trên cả hai nền tảng.

**Đã làm thêm khi duyệt:** bộ lọc ứng viên không còn hiện tiêu chí nhà tuyển dụng tự xem; hồ sơ chưa chấm thì không hiện "0 Đạt".

### Đợt 5. Kiểm tra tổng và tài liệu cho hội đồng
- Tạo 6 CV giả: thường, hai cột, tiếng Anh, không dấu, ảnh quét, có người tham chiếu. CV mẫu hiện tại chỉ 446 byte và không có nội dung, nên không dùng để thử được.
- Đi hết luồng trên máy local với CV giả.
- So kết quả chấm trước và sau khi che trên cùng bộ CV giả. **Bước này gọi Gemini thật bằng khóa của dự án nên cần chủ dự án đồng ý.**
- Viết tài liệu 1–2 trang cho hội đồng: góp ý, thay đổi, ví dụ trước và sau, kết quả kiểm thử, giới hạn còn lại.
- Rà căn cứ pháp lý trong `EKYC_CCCD_Privacy_And_Security_Proposal.md` theo Luật 91/2025/QH15.

**Đạt khi:** không CV giả nào để lộ giá trị cá nhân đã khai trong hệ thống. Tiêu chí nào đổi kết quả sau khi che đều được giải thích.

## 8. Kiểm thử

| Phần | Việc chạy |
|---|---|
| Backend | `CampusJob.Application.Tests`, các kiểm thử tích hợp về AI, nộp đơn, bảng dữ liệu |
| Web | `node --test tests/*.test.mjs`, `tsc`, `vite build` |
| Điện thoại | `flutter analyze`, `flutter test` |

- Kiểm thử tự động không gọi Gemini thật.
- Kiểm thử đang yêu cầu prompt có họ tên và giới tính (`HandleAsync_IncludesFullCandidateProfileTextSources…`) phải đổi thành yêu cầu ngược lại.
- Kiểm thử đang yêu cầu tải ảnh portfolio và kiểm thử "CV lỗi thì chấm bằng chữ" cũng đổi theo luật mới.

## 9. Giới hạn phải nói rõ
- Che không đạt 100%. Tên người khác trong CV, hoặc biệt danh không có trong hệ thống, có thể sót.
- Tên trường và nơi làm vẫn có thể gợi ra một người. Đây là khử định danh, không phải ẩn danh hoàn toàn.
- CV ảnh quét phải xem thủ công.
- AI không còn xem được ảnh sản phẩm thiết kế. Tiêu chí cần nhìn sản phẩm sẽ thường là "Chưa rõ".

## 10. Không làm trong lần này
- AI kiểm duyệt tin đăng và bài cộng đồng. Nội dung đó không kèm danh tính người đăng, để làm đợt sau.
- Nút tự rút đồng ý. Trước mắt gửi yêu cầu qua email ở Chính sách bảo mật.
- Nhận dạng chữ trong ảnh quét, và chạy AI trên máy chủ riêng.
- Không commit thêm, không push, không đụng server thật khi chưa được yêu cầu.

## 11. Việc của chủ dự án
1. Duyệt plan và cho phép commit phần bản đồ ở Đợt 0.
2. Kiểm tra khóa Gemini thuộc gói miễn phí hay trả phí. Nên dùng gói trả phí trước khi có người dùng thật.
3. Trước Đợt 5: cho phép gọi Gemini thật với CV giả.
4. Khi đưa lên server: cho phép chạy migration.
