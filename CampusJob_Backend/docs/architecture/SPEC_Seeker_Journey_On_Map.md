# Đặc tả: Hành trình đi làm trên bản đồ

| | |
|---|---|
| Trạng thái | GĐ 1 đến 6 đã code. Bản sửa lối vào và cách xếp ca 2 (GĐ 7) đang làm. |
| Ngày | 27/12/2026, sửa 29/12/2026 |
| Người dùng | Ứng viên (web trước, mobile sau) |
| Nền tảng có sẵn | `Features/Journeys`, `Features/Offers`, bản đồ việc làm (`BR-JMAP-*`) |

## 1. Mục tiêu

Ứng viên xem ngay trên CampusJob: đi đến chỗ làm bằng đường nào, mất bao lâu **vào đúng giờ đó**, có kịp ca không, làm xong về nhà hoặc đến trường có tiện không, và trong ngày còn nhận thêm được ca thứ hai nào.

Không cần mở Google Maps để nhập lại địa điểm.

### Ngoài phạm vi

- Tính năng cho nhà tuyển dụng.
- Sửa chức năng lịch nhận việc. Tính năng này chỉ **đọc** lịch.
- Dẫn đường trực tiếp theo GPS khi đang đi.
- Tự nhận, tự từ chối hoặc tự hủy ca thay ứng viên.
- AI. Mọi kết luận trong bản này tính bằng công thức.
- Ca thứ ba trong ngày.
- Dừng việc hằng tuần đã xác nhận trước ngày kết thúc (Q5).

## 2. Thuật ngữ

| Từ | Nghĩa |
|---|---|
| Ca 1 | Ca ưu tiên, được chọn trước |
| Ca 2 | Ca gợi ý thêm trong cùng ngày, không bắt buộc |
| Cặp ca | Ca 1 và ca 2 được ứng viên ghép với nhau, cho một ngày hoặc cho nhiều tuần |
| Lời mời | Đơn ở trạng thái `OFFERED`. Nhà tuyển dụng đã chọn, ứng viên chưa xác nhận |
| Xác nhận | Đơn chuyển sang `CONFIRMED`. Đây là cam kết đi làm |
| Ước tính cơ bản | Thời gian từ TrackAsia, không đổi theo giờ, chưa tính kẹt xe |
| Dự báo giao thông | Thời gian từ TomTom theo ngày và giờ xuất phát |

## 3. Quy tắc nghiệp vụ

### 3.1 Phạm vi và lối vào

| Mã | Quy tắc |
|---|---|
| BR-JNY-01 | Chỉ ứng viên và khách chưa đăng nhập dùng được tính năng. Ghép cặp ca và lời nhắc cần đăng nhập. |
| BR-JNY-02 | Lịch nhận việc và ngày bận chỉ được đọc, không được ghi. |
| BR-JNY-03 | Lối vào: nút trên Trang chủ; nút chuyển "Danh sách \| Bản đồ" ở trang Tìm việc; nút lớn trên bản đồ; thẻ việc (cả trong gợi ý matching); từng ca ở trang chi tiết việc; sau khi gửi đơn; thẻ đơn còn hiệu lực trong Việc của tôi. Tất cả mở cùng một màn hành trình. |
| BR-JNY-04 | Mốc là vị trí hiện tại, nhà/trọ, trường hoặc điểm tự chọn. Bán kính giữ như hiện có: 3, 5, 7, 10 km. |

### 3.2 Hành trình và đường đi

| Mã | Quy tắc |
|---|---|
| BR-JNY-05 | Mỗi hành trình là chuỗi điểm dừng. Từng chặng được tính theo **giờ xuất phát của chặng đó**: chặng đến theo giờ ứng viên rảnh, chặng sau ca theo giờ tan ca. |
| BR-JNY-06 | Chặng sau ca là tùy chọn: về nhà hoặc đến trường. Đến trường thì có thêm giờ phải có mặt. |
| BR-JNY-07 | Mỗi chặng hiện tối đa 3 tuyến. Tuyến đang chọn được tô đậm; bấm tuyến khác thì số km, số phút và kết luận đổi theo. |
| BR-JNY-08 | Danh sách nhiều việc dùng ước tính cơ bản, chỉ được ghi **"Có thể kịp"** kèm "Chưa tính kẹt xe". |
| BR-JNY-09 | **"Kịp giờ"** chỉ hiện khi đã có dự báo giao thông cho đúng ca đó. |
| BR-JNY-10 | Không có dự báo giao thông thì dùng ước tính cơ bản, giữ nhãn ở BR-JNY-08 và báo rõ lý do. |
| BR-JNY-11 | Không tự tạo khoảng thời gian "từ… đến…" từ một con số duy nhất (kế thừa BR-JMAP-07). |

### 3.3 Giờ về nhà và sắp xếp

| Mã | Quy tắc |
|---|---|
| BR-JNY-12 | Câu hỏi "Bạn muốn về nhà trước mấy giờ?" thay cho các tiêu chí nhanh nhất, ngắn nhất, dễ đi nhất, an toàn nhất. |
| BR-JNY-13 | Mặc định "Không giới hạn". Giờ từ 00:00 đến 06:00 được hiểu là rạng sáng hôm sau. |
| BR-JNY-14 | Đạt khi: giờ tan ca cuối cùng trong ngày + thời gian về nhà ≤ giờ đã chọn. |
| BR-JNY-15 | Cần có điểm nhà/trọ mới áp dụng được. Chưa có thì yêu cầu chọn, không tự đoán. |
| BR-JNY-16 | Thứ tự mặc định, dùng khi chưa có thông tin phù hợp (khách, hoặc ứng viên chưa khai ngành và lương mong muốn): tổng thời gian đi lại tăng dần, rồi giờ vào ca sớm hơn, rồi mã việc. |

### 3.4 Gợi ý ca 2

| Mã | Quy tắc |
|---|---|
| BR-JNY-17 | Tối đa 2 ca **mỗi ngày**, xét trên từng ngày làm việc. Ngày đã đủ 2 ca thì ngừng gợi ý, nhưng không chặn ứng viên tự ứng tuyển ca khác. |
| BR-JNY-18 | Vào ngày có cả hai ca, ca 2 bắt đầu sau ca 1. Ca qua đêm tính theo ngày bắt đầu. |
| BR-JNY-19 | Khi đi thẳng từ ca 1 sang ca 2: giờ vào ca 2 − giờ tan ca 1 ≥ thời gian di chuyển + thời gian nghỉ. Có lịch bận ở giữa thì theo BR-JNY-40. |
| BR-JNY-20 | Thời gian nghỉ do ứng viên chọn: 0, 15, 30 hoặc 60 phút. Mặc định 15 phút. |
| BR-JNY-21 | Ca 2 không trùng ca đã xác nhận, lịch bận hằng tuần hoặc ngày bận đột xuất; còn chỗ; còn hạn; ứng viên chưa ứng tuyển. |
| BR-JNY-22 | Mỗi gợi ý cho biết phần tăng thêm: tiền, phút đi lại, về muộn hơn bao lâu, và tổng giờ làm mỗi tuần nếu là việc hằng tuần. Lương tháng không quy đổi được thì hiện nguyên lương gốc, không cộng gộp. |
| BR-JNY-45 | Đường đi, giờ nghỉ và lịch chỉ dùng để **lọc**. Ứng viên đã khai ngành hoặc lương mong muốn thì danh sách ca 2 chia hai nhóm: **"Hợp với bạn"** và **"Ca khác vừa giờ"**. |
| BR-JNY-46 | "Hợp với bạn" là ca đạt mọi điều ứng viên đã khai trong hai mục ngành và lương. Trong mỗi nhóm: điểm phù hợp cao trước (công thức matching hiện có, theo trọng số đã lưu, khoảng cách tính **từ chỗ làm ca 1**, không xét lịch), rồi ít đi lại, rồi vào ca sớm, rồi mã việc. Vẫn tối đa 5 ca. |
| BR-JNY-47 | Mỗi gợi ý nêu lý do hợp hoặc không hợp. Nhóm đầu trống thì nói rõ. Độ phù hợp được xét **trước** bước cắt bớt địa điểm, để việc hợp nhưng hơi xa không bị loại sớm. |

### 3.5 Lời mời và xác nhận

| Mã | Quy tắc |
|---|---|
| BR-JNY-23 | Ca 1 có lời mời trước: xác nhận được ngay, đơn ca 2 giữ nguyên. |
| BR-JNY-24 | Ca 2 có lời mời khi ca 1 còn chờ: báo ca 1 chưa có kết quả, đưa ra **Chờ thêm**, **Từ chối ca 2**, **Vẫn nhận ca 2**. |
| BR-JNY-25 | "Từ chối ca 2" không ảnh hưởng đơn ca 1. |
| BR-JNY-26 | "Vẫn nhận ca 2" phải kèm cảnh báo: nếu ca 1 bị từ chối, ứng viên vẫn phải đi làm ca 2. |
| BR-JNY-27 | Chờ mà không trả lời thì lời mời tự hết hạn như hiện nay. Hệ thống không bao giờ tự nhận ca. |
| BR-JNY-28 | Ca 1 bị từ chối, hết hạn, đã rút hoặc ứng viên từ chối: báo ứng viên, tính lại hành trình chỉ có ca 2, để ứng viên chọn giữ hay bỏ. |
| BR-JNY-29 | Như trên nhưng ca 2 đã xác nhận: báo ca 2 **vẫn còn hiệu lực**, không đưa nút hủy, gợi ý ca khác. |
| BR-JNY-30 | Ca 2 kết thúc mà không được nhận: ca 1 không đổi, gợi ý ca 2 khác. |

### 3.6 Lời nhắc

| Mã | Quy tắc |
|---|---|
| BR-JNY-31 | Hạn hiệu lực = giờ sớm hơn giữa hạn lời mời và **giờ phải xuất phát**. Nhắc trước hạn hiệu lực 15 phút. |
| BR-JNY-32 | Lời nhắc ca 1 luôn bật. Đơn không thuộc cặp ca nào được coi là ca 1. |
| BR-JNY-33 | Lời nhắc ca 2 chỉ bật khi ứng viên chọn "Chờ thêm" và bật nhắc. |
| BR-JNY-34 | Hạn hiệu lực rơi vào 22:00–06:00 thì nhắc thêm lúc 21:30 của buổi tối trước đó, nếu lúc đó lời mời đã có và chưa qua. |
| BR-JNY-35 | Mỗi mốc chỉ nhắc một lần. Đã trả lời hoặc hết hạn thì không nhắc nữa. |

### 3.7 Theo loại hình công việc

| Loại hình | Là một "ca"? | Có hành trình? | Làm ca 2? |
|---|---|---|---|
| Ca theo ngày (`SpecificShift`) | Có, một ngày | Có | Có |
| Việc hằng tuần (`RecurringParttime`) | Có, lặp theo thứ từ `StartDate` đến `EndDate` | Có, theo từng thứ | Có |
| Dự án (`ProjectDeadline`) | Không, vì không có giờ làm | Không | Không gợi ý |

Các cách ghép:

| Ca 1 | Ca 2 | Kiểm tra |
|---|---|---|
| Theo ngày | Theo ngày | Ngày đó |
| Hằng tuần | Theo ngày | Ngày của ca 2 |
| Hằng tuần | Hằng tuần | Mọi thứ của ca 2, trong suốt thời gian ca 2 diễn ra |
| Theo ngày | Hằng tuần | Như trên. Kèm lưu ý: ca 1 chỉ một buổi, còn ca 2 kéo dài đến `EndDate` |

| Mã | Quy tắc |
|---|---|
| BR-JNY-36 | Việc hằng tuần được gợi ý làm ca 2 chỉ khi **mọi buổi** đều hợp. Một thứ không hợp là loại, vì ứng tuyển việc hằng tuần là nhận tất cả các thứ. |
| BR-JNY-37 | Buổi hợp là: không trùng ca đã xác nhận, không trùng lịch bận hằng tuần, đủ thời gian di chuyển và nghỉ, đạt giờ về nhà nếu có đặt. |
| BR-JNY-38 | Ngày bận đột xuất trùng một vài buổi của việc hằng tuần thì **cảnh báo kèm ngày**, không loại. Với ca theo ngày thì vẫn loại. |
| BR-JNY-39 | Thứ chỉ có ca 2 mà không có ca 1 thì tính hành trình như ngày một ca. Hai ca kết thúc khác ngày thì hiện rõ khoảng thời gian làm song song. |
| BR-JNY-40 | Có lịch bận nằm giữa hai ca thì hỏi "Lúc đó bạn ở đâu?": **Ở trường**, **Ở nhà**, hoặc **Không cần di chuyển**. Hai chặng được kiểm tra riêng: đến kịp trước giờ bận, và đến ca 2 sau giờ bận cộng thời gian nghỉ. |
| BR-JNY-41 | Kết luận "Kịp giờ cả tuần" chỉ hiện khi mọi thứ đã được kiểm tra bằng dự báo giao thông. Trước đó ghi "Có thể hợp cả tuần" và nêu rõ thứ nào đã kiểm tra. |
| BR-JNY-42 | Trước khi ứng tuyển hoặc xác nhận việc hằng tuần, hiện rõ các thứ, ngày kết thúc và tổng giờ mỗi tuần. |
| BR-JNY-43 | Lịch cá nhân thay đổi làm trùng với một cặp ca thì báo ứng viên. Hệ thống không tự hủy ca và không sửa lịch. |
| BR-JNY-44 | Dự án không tính vào giới hạn 2 ca, không xét trùng giờ. Lời nhắc trước hạn lời mời vẫn áp dụng. |

Lịch nhận việc chỉ lưu giờ **không nhận việc**, không lưu lý do hay địa điểm. Vì vậy hệ thống không được tự coi giờ bận là giờ học, mà phải hỏi theo BR-JNY-40.

### 3.8 Tên gọi, phương tiện, trường và ca của mình

| Mã | Quy tắc |
|---|---|
| BR-JNY-48 | Giao diện chỉ tính cho **xe máy**. API vẫn nhận `walk` để không đổi hợp đồng. |
| BR-JNY-49 | Trường được **gõ tên rồi chọn** từ gợi ý: danh mục của hệ thống trước, sau đó là tìm địa điểm TrackAsia. Đang gõ dở thì chưa tính. Không điền sẵn điểm đi mặc định. Chọn xong, bản đồ dời tới trường và tính lại nếu đang có kết quả. |
| BR-JNY-50 | Trường đã chọn chỉ giữ trong bộ nhớ của trang: không lưu xuống máy, không đưa vào đường dẫn. |
| BR-JNY-51 | Người có đơn đang chờ, được mời hoặc đã xác nhận ở **đúng ca đó** vẫn xem được đường và tìm ca 2, kể cả khi ca đã đủ người hoặc tin đã đóng. Người khác nhận phản hồi như cũ. |
| BR-JNY-52 | Hai tên gọi: **"Đi có kịp không?"** và **"Tìm ca 2 cùng ngày"**. Nút mở thẳng đường của một việc vẫn là "Xem đường đi". |
| BR-JNY-53 | Lần đầu mở bản đồ có thẻ hướng dẫn 3 bước. Đóng rồi thì chỉ còn nút. Trên máy chỉ lưu cờ "đã đóng". |

## 4. Cách tính

```
đến_nơi        = giờ_rảnh + đi(giờ_rảnh)
dư             = giờ_vào_ca − đến_nơi
rời_muộn_nhất  = giờ_vào_ca − đến_sớm − đi
về_đến         = giờ_tan_ca + về(giờ_tan_ca)
```

| Điều kiện | Mã hiện có | Khi có dự báo giao thông | Khi chỉ có ước tính cơ bản |
|---|---|---|---|
| dư ≥ đến_sớm | `ON_TIME_WITH_BUFFER` | Kịp giờ | Có thể kịp |
| 0 ≤ dư < đến_sớm | `SHORT_BUFFER` | Sát giờ | Có thể sát giờ |
| dư < 0 | `LATE` | Trễ khoảng N phút | Có thể trễ |

`đến_sớm` mặc định 10 phút như hiện nay. Giữ nguyên mã kết luận ở API; nhãn hiển thị chọn theo mã **và** `basis`.

`rời_muộn_nhất` lấy từ lần gọi TomTom theo giờ đến, vì thời gian đi thay đổi theo giờ xuất phát.

### Ví dụ hai ca trong ngày

Ca 1 tan 17:00. Đi sang ca 2 mất 25 phút, nghỉ 15 phút nên ca 2 phải bắt đầu từ **17:40**. Ca 2 từ 18:00 đến 21:00, về nhà mất 20 phút nên về đến **21:20**. Nếu ứng viên muốn về trước 21:00 thì ca này không được gợi ý.

### Ví dụ hai việc hằng tuần có buổi học ở giữa

Ca 1 từ 8:00 đến 13:00, học từ 14:00 đến 16:00, ca 2 từ 17:00 đến 21:00, thứ Hai đến thứ Sáu. Ứng viên chọn "Ở trường" và nghỉ 15 phút.

| Chặng | Khoảng trống | Điều kiện |
|---|---|---|
| Ca 1 → Trường | 13:00–14:00 | Đi tối đa 60 phút |
| Trường → Ca 2 | 16:00–17:00 | Đi tối đa 45 phút, vì đã trừ 15 phút nghỉ |

Đạt cả hai điều kiện ở cả 5 thứ thì ca 2 mới được gợi ý. Tổng giờ làm hiển thị: 45 giờ/tuần, chưa kể giờ học.

### Ví dụ lời nhắc

- Lời mời ca 2 còn hạn đến 18:00, cũng là giờ vào ca. Đi mất 25 phút, đến sớm 10 phút nên phải xuất phát lúc 17:25. Nhắc lúc **17:10**, không phải 17:45.
- Lời mời gửi lúc 17:00, hết hạn 5:00 sáng hôm sau. Nhắc lúc **21:30** và **4:45**.

## 5. Luồng màn hình

Mockup: https://claude.ai/artifact/9XeLxCvtDR7ZNMozqL6GJT (riêng tư).

Trên web, mọi bước nằm trong **một bảng bên trái** có nút quay lại: điền hành trình, ca tới kịp, đường đi, tìm ca 2. Quay lại không làm mất dữ liệu đã nhập. Sau khi tính, ghim trên bản đồ hiện kết luận thay cho lương.

### 5.1 Xem hành trình của một việc

1. Ứng viên bấm "Xem đường đi" hoặc "Đi có kịp không?" từ bất kỳ lối vào nào. Bản đồ mở và chọn sẵn việc (và ca) đó.
2. Nếu chưa có điểm đi hoặc giờ rảnh thì hỏi hai thông tin này, chọn xong tính tiếp đúng ca đó. Giờ rảnh được điền sẵn từ lịch khi có thể, và luôn sửa được.
3. Hệ thống tính và vẽ các tuyến. Trong lúc chờ, hiện ước tính cơ bản nếu đã có.
4. Bảng kết quả gồm: kết luận, giờ rời muộn nhất, km, phút, các tuyến khác, chỉ dẫn từng bước.
5. Ứng viên có thể thêm chặng "Về nhà" hoặc "Đến trường".

Việc làm từ xa hoặc theo dự án không có ca cố định: không hiện hành trình, chỉ ghi lý do.

### 5.2 Thêm ca 2

1. Khi đã chọn ca 1, bảng kết quả có nút "Tìm ca 2 cùng ngày". Nút này cũng có ngay sau khi gửi đơn và trong Việc của tôi.
2. Ứng viên chọn thời gian nghỉ và giờ muốn về nhà.
3. Hệ thống đưa tối đa 5 ca, đã lọc theo BR-JNY-17 đến 21 và BR-JNY-36 đến 40, xếp theo BR-JNY-45 đến 47.
4. Chọn một ca: bản đồ vẽ đủ chuỗi, thanh thời gian hiện đi, làm, nghỉ, làm, về.
5. Với việc hằng tuần, hiện bảng theo từng thứ. Mặc định tính buổi gần nhất; nút **"Kiểm tra cả tuần"** tính các thứ còn lại.
6. Ứng tuyển ca 2 qua luồng ứng tuyển hiện có. Thành công thì cặp ca được lưu, với điều kiện đã ứng tuyển ca 1. Chưa thì nhắc ứng tuyển ca 1 trước.

### 5.3 Mở lời mời ca 2 khi ca 1 còn chờ

> **Ca 1 "Phục vụ quán cà phê" chưa có kết quả.**
> Bạn cần trả lời ca 2 trước 17:25 để kịp xuất phát.
>
> [Chờ thêm] ☐ Nhắc tôi trước 15 phút
> [Từ chối ca 2]
> [Vẫn nhận ca 2] *Nếu ca 1 bị từ chối, bạn vẫn phải đi làm ca 2.*

"Từ chối ca 2" cần bước xác nhận, vì trạng thái này không mở lại được và hệ thống không cho ứng tuyển lại đúng ca đó.

### 5.4 Bảng tình huống

| Ca 1 | Ca 2 | Hệ thống làm gì |
|---|---|---|
| Có lời mời | Đang chờ | Ghi "Ca 2 không bị ảnh hưởng"; nhắc trước hạn |
| Đang chờ | Có lời mời | Màn hình 5.3 |
| Có lời mời | Có lời mời | Hiện hạn của cả hai, đặt ca 1 lên trước |
| Đã xác nhận | Có lời mời | Xác nhận hoặc từ chối ca 2 bình thường |
| Không thành | Đang chờ hoặc có lời mời | BR-JNY-28 |
| Không thành | Đã xác nhận | BR-JNY-29 |
| Bất kỳ | Không thành | BR-JNY-30 |

"Không thành" gồm: `REJECTED`, `OFFER_EXPIRED`, `WITHDRAWN`, `DECLINED`, `CANCELLED_CONFLICT`.

### 5.5 Nhà tuyển dụng đổi giờ hoặc địa điểm

Code hiện tại **không cho** việc này xảy ra. Tin đang mở đã có người ứng tuyển thì bị khóa chỉnh sửa (`AppliedJobCannotBeModified`). Khi quản trị viên yêu cầu sửa lại tin, ngày giờ ca và địa chỉ vẫn bị khóa (`AppliedJobCoreTermsCannotBeModified`).

Vì vậy bản này không cần thông báo riêng cho việc đổi giờ hoặc địa điểm. Để an toàn, mỗi lần mở cặp ca hệ thống tính lại từ dữ liệu mới nhất; nếu không còn đủ thời gian di chuyển thì cảnh báo, không tự hủy ca nào. Nếu sau này cho phép sửa tin đã có ứng viên thì phải bổ sung thông báo.

## 6. Thiết kế kỹ thuật

### 6.1 Phân vai dịch vụ

| Việc | Dịch vụ | Lý do |
|---|---|---|
| Tính cho nhiều việc cùng lúc | TrackAsia Distance Matrix (đang dùng) | Có xe máy, một lượt cho nhiều điểm |
| Tính kỹ một việc, vẽ tuyến | TomTom Routing v1 | Có giờ cao điểm và tuyến thay thế |
| Dự phòng khi TomTom lỗi | TrackAsia Directions v2 | Có đường đi xe máy, nhưng 1 tuyến và không theo giờ |

Kết quả gọi thử ngày 27/12/2026, dự báo cho thứ Ba 29/12/2026, xe máy:

| Giờ đi | Xuân Thủy → Hồ Gươm | Xuân Thủy → Hà Đông |
|---|---|---|
| 03:00 | 23 phút | 16 phút |
| 08:00 | 37 phút | 30 phút |
| 14:00 | 29 phút | 20 phút |
| 17:30 | 35 phút | 36 phút |
| 21:00 | 24 phút | 17 phút |

### 6.2 Backend

Giữ Clean Architecture và handler như hiện tại.

- **`ITrafficRouteProvider`** (Application, mới): trả về các tuyến của **một** chặng, gồm hình tuyến, km, phút, phút khi đường thoáng, chỉ dẫn. Không sửa `IRouteEstimateProvider`.
- **`TomTomRouteProvider`** (Infrastructure, mới), cấu hình `TomTom__ApiKey`, `TomTom__TimeoutSeconds`, `TomTom__DailyRequestLimit`.
- **`PlanJourneyRouteHandler`**, **`SuggestSecondShiftHandler`** (Application, mới).
- **`JourneyShiftEvaluator`**: dùng lại, chỉ truyền `basis = Forecast`.
- **`OfferReminderWorker`** (Infrastructure, mới): quét 60 giây một lần như `OfferExpirationWorker`.

### 6.3 API

**`POST /api/journeys/route-plan`** — khách dùng được, tọa độ nằm trong body.

```json
{
  "jobId": 123,
  "shiftRef": "…",
  "workDate": "2026-12-29",
  "origin": { "latitude": 21.0368, "longitude": 105.7825, "label": "Trường" },
  "departTime": "17:00",
  "bufferMinutes": 10,
  "travelMode": "moto",
  "afterShift": { "direction": "…", "destination": { "latitude": 21.0285, "longitude": 105.7785, "label": "Trọ" }, "mustArriveByAt": "2026-12-29T22:30" }
}
```

`shiftRef` và toàn bộ `afterShift` dùng đúng kiểu của `/api/journeys/evaluate`. Giao diện đổi "về trước 01:00" thành ngày giờ đầy đủ theo BR-JNY-13 trước khi gửi.

```json
{
  "status": "OK",
  "latestDepartLocal": "2026-12-29T17:14",
  "latestDepartPassed": false,
  "finalArrivalLocal": "2026-12-29T22:13",
  "meetsDeadline": true,
  "legs": [
    {
      "kind": "TO_SHIFT",
      "status": "OK",
      "basis": "Forecast",
      "fallbackReason": null,
      "departLocal": "2026-12-29T17:00",
      "routes": [
        { "routeId": "r0", "distanceMeters": 9900, "durationMin": 35, "freeFlowMin": 23, "arriveLocal": "2026-12-29T17:35", "verdict": "ON_TIME_WITH_BUFFER", "polyline": "…", "steps": [] }
      ]
    }
  ]
}
```

`route-plan`, gợi ý ca 2 và kiểm tra cả tuần cho phép ca đã đầy hoặc tin đã đóng khi người gọi có đơn ở đúng ca đó (BR-JNY-51).

Kết luận nằm ở từng tuyến (BR-JNY-07). Danh sách trường đầy đủ ở kế hoạch GĐ 1 và GĐ 2.

**`POST /api/journeys/second-shift-suggestions`** — nhận ca 1, `restMinutes`, `homeBy`, điểm về. Có thêm `midStops` cho lịch bận ở giữa (thứ, địa điểm). Trả tối đa 5 ca, gồm cả theo ngày và hằng tuần, kèm phần tăng thêm (BR-JNY-22) và kết quả từng thứ. Mỗi ca có thêm hai trường tùy chọn `fitGroup` (`MATCH`, `OTHER`, hoặc trống) và `fitReasons` (BR-JNY-45 đến 47). Khách dùng được, khi đó bỏ qua phần kiểm tra lịch cá nhân.

**`POST /api/journeys/weekly-check`** — kiểm tra từng thứ của một cặp có việc hằng tuần, chỉ chạy khi ứng viên bấm "Kiểm tra cả tuần".

**`POST /api/job-seekers/me/shift-pairs`** và **`DELETE /api/job-seekers/me/shift-pairs/{id}`** — lưu hoặc bỏ ghép cặp. Bỏ ghép **không** rút đơn nào.

**`GET /api/offers/{id}/pair-context`** — trạng thái ca kia và hạn hiệu lực, dùng cho màn hình 5.3.

**`PUT /api/offers/{id}/reminder`** — bật hoặc tắt nhắc ca 2, kèm giờ phải xuất phát.

Xác nhận và từ chối vẫn dùng `/api/offers/{id}/confirm` và `/decline`, không đổi hợp đồng.

### 6.4 Dữ liệu

Bảng mới `shift_pairs`:

| Cột | Ghi chú |
|---|---|
| `id` | Khóa chính |
| `jobseeker_id` | Chủ của cặp ca |
| `primary_application_id` | Ca 1. Một ca hằng tuần có thể là ca 1 của nhiều cặp ở các ngày khác nhau |
| `secondary_application_id` | Ca 2. Duy nhất, mỗi đơn chỉ là ca 2 của một cặp |
| `rest_minutes` | 0, 15, 30, 60 |
| `secondary_reminder_enabled` | Mặc định tắt |
| `primary_leave_at`, `secondary_leave_at` | Giờ phải xuất phát của **buổi đầu tiên**, có thể trống |
| `primary_outcome_notified_at`, `secondary_outcome_notified_at` | Chống báo trùng |
| `created_at`, `updated_at` | |

- Không lưu ngày hay thứ trong bảng này; luôn đọc từ ca làm để tránh lệch dữ liệu. Khi ghép phải kiểm tra lại BR-JNY-17 trên từng ngày.
- Cả hai đơn phải thuộc chính ứng viên. Sai chủ trả về "không tìm thấy", không tiết lộ đơn có tồn tại.
- **Không lưu tọa độ nhà.** Chỉ lưu giờ phải xuất phát. Trống thì nhắc theo hạn lời mời.
- Ca 1 không thành thì xóa `secondary_leave_at`, vì điểm xuất phát đã đổi, và tính lại khi ứng viên mở.
- Cần migration và cập nhật `docs/database/schema.sql`.

### 6.5 Lời nhắc và thông báo

Worker quét, không sửa các handler từ chối, hết hạn hay rút đơn. Đổi lại thông báo có thể chậm tối đa khoảng một phút.

| `EventType` | Khi nào | `EventKey` chống trùng |
|---|---|---|
| `OFFER_REMINDER` | Trước hạn 15 phút, hoặc 21:30 | `OFFER_REMINDER:{đơn}:{hạn}:{T15 hoặc EVENING}` |
| `PAIR_PRIMARY_ENDED` | BR-JNY-28, 29 | `PAIR_PRIMARY_ENDED:{cặp}` |
| `PAIR_SECONDARY_ENDED` | BR-JNY-30 | `PAIR_SECONDARY_ENDED:{cặp}` |
| `PAIR_SCHEDULE_CONFLICT` | BR-JNY-43, kiểm tra mỗi ngày một lần | `PAIR_SCHEDULE_CONFLICT:{cặp}:{mã băm phần trùng}` |

`PAIR_SCHEDULE_CONFLICT` chỉ so giờ (dùng lại `ApplicationWorkSchedule`), không cần tọa độ nên không gọi dịch vụ bản đồ.

Gửi qua `notification_outbox` sẵn có. Ngay trước khi ghi, kiểm tra lại đơn còn `OFFERED` và còn hạn. Bỏ lỡ mốc vì máy chủ tắt thì gửi ngay khi chạy lại, nếu lời mời vẫn còn hạn. Lời mời được gửi khi đã sát hạn dưới 15 phút thì không nhắc thêm. Bật nhắc khi còn dưới 15 phút: không hẹn giờ, hiện thời gian còn lại ngay trên màn hình.

### 6.6 Hạn mức và lỗi

Mỗi lần mở một việc cần **tối đa 3 lượt** TomTom: chặng đến theo giờ rảnh, chặng đến theo giờ vào ca, chặng sau ca. Thêm ca 2 cần thêm 1 lượt. Gói miễn phí 20.000 lượt/tháng tương ứng khoảng **6.600 lần mở**.

"Kiểm tra cả tuần" tốn nhiều hơn: ví dụ ở mục 4 có 2 chặng sát giờ × 5 thứ = **10 lượt**. Để tiết kiệm, chỉ chạy khi ứng viên bấm nút, và bỏ qua chặng còn dư từ 60 phút trở lên sau khi trừ ước tính cơ bản. Chặng về nhà chỉ kiểm tra khi có đặt giờ về.

| Tình huống | Xử lý |
|---|---|
| Vượt trần ngày của app (đề xuất 600 lượt) | Dùng TrackAsia, theo BR-JNY-10 |
| TomTom hết thời gian chờ, lỗi 5xx hoặc 429 | Thử lại tối đa 1 lần nếu còn thời gian, rồi dùng TrackAsia |
| 403 | Không thử lại. Ghi log lỗi cấu hình, không ghi khóa |
| Không có đường | "Không tìm được đường phù hợp", không kết luận kịp hay trễ |
| Cả hai dịch vụ lỗi | "Chưa tính được", giữ nguyên thông tin việc và cho thử lại |

Giới hạn `route-plan`: 20 lượt/phút/IP. Chỉ gọi khi ứng viên mở việc hoặc đổi thông tin, không gọi khi rê chuột.

### 6.7 Bảo mật và riêng tư

- Khóa TomTom chỉ nằm ở backend, không dùng biến `VITE_*`.
- URL của TomTom chứa cả khóa lẫn tọa độ, nên tắt log HTTP của client này như đã làm với TrackAsia.
- Chỉ gửi tọa độ và giờ cho dịch vụ bản đồ, không gửi tên, email hay mã ứng viên. Màn hình cần ghi rõ điều này.
- Không lưu đệm kết quả có điểm nhà. Chưa lưu đệm bất kỳ kết quả TomTom nào cho đến khi rõ điều khoản.

## 7. Kiểm thử và nghiệm thu

| Nhóm | Phải đạt |
|---|---|
| Kết luận | Đúng tại các mốc dư bằng 10, 9, 0 và −1 phút |
| Nhãn | Ước tính cơ bản không bao giờ hiện "Kịp giờ" |
| Giờ xuất phát | Chặng sau ca gọi theo giờ tan ca, không theo giờ rảnh |
| Qua đêm | Ca 22:00–02:00 và giờ về nhà 01:00 tính đúng ngày |
| Ca 2 | Khoảng trống bằng đúng đi + nghỉ thì nhận, thiếu 1 phút thì loại |
| Giới hạn | Ngày đủ 2 ca thì không gợi ý, ngày khác vẫn gợi ý; vẫn ứng tuyển được ca khác |
| Hằng tuần | Một thứ bị trùng hoặc thiếu 1 phút di chuyển thì loại cả việc; ngày bận đột xuất chỉ cảnh báo |
| Lịch ở giữa | Đúng ví dụ 8–13, 14–16, 17–21: đi 45 phút thì nhận, 46 phút thì loại |
| Loại hình | Đủ 4 cách ghép ở mục 3.7; dự án không được gợi ý và không tính vào giới hạn |
| Lời mời | Xác nhận ca 1 không làm đổi đơn ca 2; từ chối ca 2 không làm đổi đơn ca 1 |
| Hết hạn | Không trả lời thì chuyển `OFFER_EXPIRED`, không bao giờ `CONFIRMED` |
| Lời nhắc | Đúng hai ví dụ ở mục 4; chạy worker hai lần chỉ có một thông báo |
| Quyền | Không đọc hoặc ghép được đơn của người khác |
| Dự phòng | TomTom lỗi vẫn xem được kết quả, có ghi "Chưa tính kẹt xe" |
| Riêng tư | Log không chứa khóa hoặc tọa độ nhà |
| Lịch | Không có thay đổi nào trong code hoặc bảng của chức năng lịch |

Kiểm thử tự động dùng dữ liệu giả cho TomTom, không gọi API thật.

## 8. Các giai đoạn triển khai

Kế hoạch chi tiết: [PLAN_Seeker_Journey_On_Map.md](PLAN_Seeker_Journey_On_Map.md), kèm một file cho mỗi giai đoạn. Phần 2 của kế hoạch liệt kê các điểm được quyết định thêm.

| GĐ | Nội dung | Quy tắc chính | Cần trước | Xong khi |
|---|---|---|---|---|
| 0 | Kiểm chứng: xin TomTom xác nhận quyền sử dụng, so với chuyến đi thật, nền bản đồ TrackAsia | Mục 9 | Không | Biết chắc dùng được TomTom và nền bản đồ nào |
| 1 | Đường đi một chặng: TomTom (bật khi có khóa), API `route-plan`, vẽ tuyến, chọn tuyến, dự phòng TrackAsia | BR-JNY-05, 07 đến 11 | GĐ 0 phần kỹ thuật | Chọn một việc trên bản đồ web là thấy đường, thời gian theo giờ, kết luận và giờ rời muộn nhất |
| 2 | Hành trình đầy đủ: chặng về nhà/đến trường, giờ muốn về nhà, ba lối vào, điền sẵn giờ rảnh | BR-JNY-01 đến 04, 06, 12 đến 16 | GĐ 1 | Từ matching, tìm việc hay bản đồ đều mở cùng một màn hành trình |
| 3 | Lời nhắc trước hạn cho mọi lời mời | BR-JNY-31, 32, 34, 35, 44 | Không | Nhắc đúng giờ, không nhắc trùng, không nhắc khi đã trả lời |
| 4 | Gợi ý ca 2: ca theo ngày trước, việc hằng tuần và lịch ở giữa sau | BR-JNY-17 đến 22, 36 đến 42 | GĐ 2 | Đúng 4 cách ghép và ví dụ 8–13, 14–16, 17–21 |
| 5 | Ghép cặp ca: lưu cặp, màn hình lời mời, thông báo kết quả, báo trùng lịch | BR-JNY-23 đến 30, 33, 43 | GĐ 3, 4 | Qua hết bảng tình huống 5.4 |
| 6 | Mobile | Như web | GĐ 5 | Có đủ chức năng như web |
| 7 | Lối vào, một bảng, nhập trường, chỉ xe máy, xếp ca 2 theo độ phù hợp | BR-JNY-03, 16, 45 đến 53 | GĐ 6 | Người mới thấy lối vào ngay; ca 2 hợp ứng viên đứng trước |

GĐ 5 cũng bổ sung giờ phải xuất phát của cặp ca vào lời nhắc của GĐ 3. Việc hằng tuần là phần rủi ro nhất của GĐ 4 nên làm sau khi ca theo ngày đã chạy đúng.

## 9. Rủi ro và điểm chờ quyết định

### Phải làm rõ trước khi chạy thật

1. **Quyền dùng TomTom cho người dùng thật chưa rõ.** Đọc [điều khoản](https://docs.tomtom.com/legal/terms-and-conditions) bản cập nhật 1/12/2026 (không phải tư vấn pháp lý):
   - Giấy phép miễn phí chỉ cho **đánh giá và thử nghiệm nội bộ** (mục 2.2 và định nghĩa "Evaluation Use").
   - Dùng trong ứng dụng cho người dùng cuối cần gói đăng ký, và ứng dụng phải thuộc loại "Permitted Solution", được định nghĩa là có chức năng quản lý tài sản di động (mục 2.1). Chưa rõ CampusJob có thuộc loại này không.
   - Không lưu kết quả ở máy chủ để phục vụ nhiều người (11.4); không tạo cơ sở dữ liệu phái sinh (11.6.1).
   - Không dùng cùng sản phẩm của đối thủ để so sánh, đo chuẩn khi chưa được đồng ý bằng văn bản (11.6.10).
   - Phải hiện ghi nguồn và logo theo Copyright API của họ (17.3).
   - Chưa thấy điều khoản nói rõ về hiển thị tuyến trên bản đồ của bên khác.

   **Quyết định ngày 27/12/2026:** đây là dự án cá nhân, không thương mại, nên chủ dự án tạm gác phần điều khoản. Xem lại nếu mở cho người dùng rộng rãi hoặc thương mại hóa. Dịch vụ được tách qua `ITrafficRouteProvider` để thay được khi cần.
2. **Nền bản đồ** hiện lấy ảnh trực tiếp từ máy chủ Google (`mt*.google.com`), không qua API chính thức. Nên chuyển sang nền TrackAsia đã có cấu hình trong `mapConfig.ts`.
3. **Độ đúng với xe máy** chưa được kiểm chứng. Ở hai mốc đã so, TomTom trả thời gian xe máy giống hệt ô tô. Cần so với vài chuyến đi thật.
4. **TomTom không có chỉ dẫn tiếng Việt.** Đã thử `vi-VN`, kết quả vẫn là tiếng Anh. Backend sẽ tự ghép câu tiếng Việt từ loại rẽ và tên đường.
5. **Khóa TomTom** hiện tại đã xuất hiện trong đoạn chat, cần thay trước khi chạy thật.

### Đã quyết định

| # | Điểm | Kết quả |
|---|---|---|
| Q1 | Ca 2 là việc hằng tuần | **Cho phép**, theo BR-JNY-36 đến 43 |
| Q2 | Gợi ý ca trước ca 1 | Chưa làm, chỉ gợi ý ca sau |
| Q3 | Nhắc trước hạn cho mọi lời mời | Có, kể cả ứng viên không dùng bản đồ |
| Q4 | Chặn xác nhận khi không kịp di chuyển | Không chặn, chỉ cảnh báo |
| Q5 | Dừng việc hằng tuần đã xác nhận trước `EndDate` | Tách thành tính năng riêng, ngoài bản này. Trước mắt hiện rõ cam kết theo BR-JNY-42 |
| Q6 | Ngày bận đột xuất trùng vài buổi của việc hằng tuần | Cảnh báo kèm ngày, không loại (BR-JNY-38) |
