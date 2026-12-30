# AI đánh giá hồ sơ và dữ liệu cá nhân

Báo cáo gửi hội đồng. Ngày lập: 30/12/2026.

## 1. Góp ý của hội đồng

Prompt chấm hồ sơ cho AI đọc cả thông tin cá nhân của người dùng. Dịch vụ AI thuộc công ty nước ngoài, nên dữ liệu người dùng bị đưa ra ngoài.

Kiểm tra lại mã nguồn, góp ý đúng. Có bốn chỗ lộ: prompt ghi thẳng họ tên, giới tính, ngày sinh, tuổi, địa chỉ; tệp CV PDF gốc được gửi nguyên; không đính kèm CV thì hệ thống vẫn lấy CV trong hồ sơ để gửi; không có bước xin đồng ý.

## 2. Đã thay đổi

| Nội dung | Trước | Sau |
|---|---|---|
| Đồng ý | Không hỏi | Ô đồng ý lúc nộp đơn, không đánh dấu sẵn. Không đồng ý vẫn nộp đơn bình thường |
| CV | Gửi nguyên tệp PDF | Máy chủ của CampusJob tự đọc chữ, che thông tin cá nhân, chỉ gửi phần chữ |
| Họ tên, giới tính, ngày sinh, địa chỉ, liên hệ | Ghi trong prompt | Không gửi |
| Ảnh portfolio | Gửi ảnh | Không gửi. Chỉ gửi mô tả đã che |
| Tiêu chí tuổi, khu vực, ca vắng, việc đã làm | AI chấm | CampusJob tự tính |
| Tiêu chí giới tính, hôn nhân, dân tộc, tôn giáo, quê quán | AI chấm | Không chấm tự động, không tính điểm. Nhà tuyển dụng tự xem |
| CV không đọc được chữ, hoặc còn sót dữ liệu cá nhân | Vẫn gửi | Không gọi AI. Chuyển "Cần xem thủ công" |

Trước mỗi lần gọi AI, một bước quét thứ hai trên kết quả đã che tìm email, số điện thoại, link, số CCCD, họ tên, ngày sinh và địa chỉ. Còn sót thì dừng, không gửi.

Vẫn gửi cho Gemini: nội dung tin và tiêu chí, ca đăng ký, kỹ năng, số tháng kinh nghiệm, phần giới thiệu, CV và thư đã che, mô tả portfolio, ngành quan tâm, số ca đã hoàn thành, số lần vắng, điểm đánh giá.

## 3. Ví dụ trước và sau

CV giả dùng để thử (người và số liệu đều bịa):

```
TRẦN THỊ THU HÀ
Ngày sinh: 07/03/2005 | Giới tính: Nữ
Địa chỉ: Số 5 ngõ 12 Phố Chùa Láng, Phường Láng Thượng, Đống Đa, Hà Nội
Điện thoại: 0900 000 011 | Email: thuha.tran@example.com
Đại học Ngoại thương, sinh viên năm 3, MSSV: DH204567. GPA 3.4/4.0
Thu ngân tại Circle K, 8 tháng, ca 18:00 - 22:00.
IELTS 6.5
Em là Hà, mong muốn làm ca tối trong tuần.
```

Phần được gửi đi:

```
[ỨNG VIÊN]
Ngày sinh: [ĐÃ ẨN] | Giới tính: [ĐÃ ẨN]
Địa chỉ: [ĐÃ ẨN]
Điện thoại: [ĐÃ ẨN] | Email: [ĐÃ ẨN]
Đại học Ngoại thương, sinh viên năm 3, MSSV: [ĐÃ ẨN]. GPA 3.4/4.0
Thu ngân tại Circle K, 8 tháng, ca 18:00 - 22:00.
IELTS 6.5
Em là [ỨNG VIÊN], mong muốn làm ca tối trong tuần.
```

## 4. Kiểm thử

Sáu CV giả xuất từ trình duyệt: thường, hai cột, tiếng Anh, tiếng Việt không dấu, ảnh quét, có người tham chiếu. Chúng đi qua đúng đường xử lý của hệ thống, và bài kiểm thử tìm từng giá trị cá nhân trong phần sẽ gửi.

- Không CV nào còn họ tên, ngày sinh, địa chỉ, email, số điện thoại đã khai trong hệ thống.
- CV ảnh quét được chuyển sang xem thủ công.
- Lần chạy đầu phát hiện ba lỗi, đã sửa và có kiểm thử giữ lại: CV không dấu để lọt giới tính; tên phường trùng tên trường ("Bách Khoa") làm mất tên trường; che mã sinh viên nuốt luôn điểm GPA cùng dòng. Đồng thời bổ sung che nơi sinh.
- Lần duyệt lại phát hiện thêm một lỗi, đã sửa: mã sinh viên trộn chữ và số ("B21DCCN123") chỉ bị che một nửa.

Toàn bộ kiểm thử tự động không gọi AI thật: backend 2.735 kiểm thử đơn vị đạt; kiểm thử tích hợp còn 5 lỗi có từ trước thay đổi này (sao lưu, đọc tệp riêng tư, hồ sơ nhà tuyển dụng, kiểm duyệt), không thuộc phần AI; web 253 đạt, 16 bỏ qua; điện thoại 283 đạt.

**So kết quả chấm trước và sau khi che.** Chạy mã cũ và mã mới trên cùng 5 CV giả đọc được chữ, cùng một tin 6 tiêu chí, bằng Gemini thật (`gemini-3.5-flash-lite`), mỗi CV một lần:

| Nhóm tiêu chí | Số kết quả | Giống nhau | Khác nhau và lý do |
|---|---|---|---|
| Kinh nghiệm, tiếng Anh, tin học (AI chấm) | 15 | 15 | Kết luận giống hết. Một điểm số đổi từ 80 lên 100 |
| Độ tuổi (hệ thống xét) | 5 | 5 | |
| Khu vực (hệ thống xét) | 5 | 3 | 2 kết quả "Không đạt" thành "Chưa rõ". Khác quận chưa chứng minh được là ở quá xa, nên hệ thống không tự loại |
| Giới tính (nhà tuyển dụng tự xem) | 5 | 0 | Trước đây AI chấm đạt hoặc loại theo giới tính. Nay không chấm |

Trong bộ thử này, che thông tin cá nhân không làm đổi kết luận của AI về năng lực. Mẫu nhỏ và mỗi CV chỉ chạy một lần, nên chưa đủ để kết luận cho mọi hồ sơ.

**Chạy thử toàn luồng trên máy local** với web, cơ sở dữ liệu, kho tệp và Gemini thật: nộp đơn có đồng ý, không đồng ý, và CV ảnh quét. Cả ba cho đúng trạng thái ở màn nhà tuyển dụng. Nhật ký máy chủ chỉ ghi số lượng giá trị đã che, không có nội dung hồ sơ.

## 5. Giới hạn còn lại

- Che theo quy tắc nên không đạt 100%. Tên người khác viết trong câu văn, hoặc biệt danh không có trong hệ thống, có thể sót.
- Tên trường và nơi làm vẫn có thể gợi ra một người. Đây là khử định danh, chưa phải ẩn danh hoàn toàn.
- CV ảnh quét phải xem thủ công. AI không còn xem được ảnh sản phẩm.
- Tiêu chí cá nhân viết không dấu (ví dụ "Doi tuong: Nu") chưa được nhận ra.
- Chưa có nút tự rút đồng ý. Hiện gửi yêu cầu qua email ghi ở Chính sách bảo mật.
- Tính năng AI kiểm duyệt tin đăng chưa nằm trong đợt này.

## 6. Căn cứ pháp lý

Từ 01/01/2026, Luật Bảo vệ dữ liệu cá nhân số 91/2025/QH15 có hiệu lực, cùng Nghị định 356/2025/NĐ-CP hướng dẫn thi hành và thay thế Nghị định 13/2023/NĐ-CP. Luật có quy định riêng về chuyển dữ liệu cá nhân xuyên biên giới, kèm yêu cầu đánh giá tác động.

Các thay đổi ở trên giảm dữ liệu gửi đi và thêm bước đồng ý, nhưng chưa đủ để kết luận đã tuân thủ. **Trước khi có người dùng thật** cần người hiểu luật xem:

1. Phần chữ đã che có còn là dữ liệu cá nhân và CampusJob có phải lập hồ sơ đánh giá tác động chuyển dữ liệu xuyên biên giới hay không. Hiện chưa lập hồ sơ này.
2. Nội dung ô đồng ý và Chính sách bảo mật đã đủ theo luật mới chưa.
3. Gói Gemini đang dùng có cho phép nhà cung cấp dùng dữ liệu để huấn luyện hay không.

Tài liệu tham khảo: [Luật 91/2025/QH15](https://thuvienphapluat.vn/van-ban/Bo-may-hanh-chinh/Luat-Bao-ve-du-lieu-ca-nhan-2025-so-91-2025-QH15-625628.aspx), [Nghị định 356/2025/NĐ-CP](https://thuvienphapluat.vn/van-ban/Quyen-dan-su/Nghi-dinh-356-2025-ND-CP-huong-dan-Luat-Bao-ve-du-lieu-ca-nhan-687428.aspx), [tổng quan của PwC Việt Nam](https://www.pwc.com/vn/vn/publications/legal-news-brief/20260128-new-rules-personal-data-protection.html).
