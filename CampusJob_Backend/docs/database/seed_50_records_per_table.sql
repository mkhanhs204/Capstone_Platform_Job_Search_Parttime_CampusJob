-- Dữ liệu demo CampusJob cho MySQL 8.0, sau khi chạy toàn bộ migration EF Core.
-- Chọn database local/test trước khi chạy. Trên database mới, 41 bảng có 50 dòng.
-- users có 102 dòng cho 50 ứng viên, 50 nhà tuyển dụng và 2 tài khoản lịch sử.
-- roles gồm 4 vai trò hệ thống và 46 vai trò mẫu để thử dữ liệu danh mục.
-- Tên, tổ chức và tình huống đều hư cấu. Tệp CV, portfolio và backup chỉ có metadata.
-- Tài khoản ứng viên và nhà tuyển dụng dùng mật khẩu demo CampusDemo50!.
-- Có thể đăng nhập bằng mai.an.nguyen@sinhvien.campusjob.test
-- hoặc nhu.quynh.do@tuyendung.campusjob.test. Hai tài khoản lịch sử ở trạng thái DEACTIVATED.
-- Các ID số từ 500001 đến 500050 được dành cho dữ liệu demo này ở những bảng dùng ID cố định.
-- Chạy lại giữ nguyên các dòng trùng khóa. Nạp bằng MySQL client ở chế độ batch, dừng khi lỗi.

SET NAMES utf8mb4;
SET @seed50_saved_time_zone = @@session.time_zone;
SET SESSION time_zone = '+00:00';
SET @seed50_base_id = 500000;
SET @seed50_admin_id = '50c00000-3000-4000-8000-000000000001';
SET @seed50_manager_id = '50c00000-3000-4000-8000-000000000002';
SET @seed50_password_hash = '$2a$11$HnuYbWVcrYzPxetQadYtkur7IRpD7CZTc46xxMJDIN5PpozMv3iGq';

DROP TEMPORARY TABLE IF EXISTS seed50_rows, seed50_people, seed50_positions, seed50_areas;

CREATE TEMPORARY TABLE seed50_areas (
    code CHAR(3) PRIMARY KEY,
    street VARCHAR(100) NOT NULL,
    area VARCHAR(80) NOT NULL,
    longitude DECIMAL(8,5) NOT NULL,
    latitude DECIMAL(7,5) NOT NULL
) DEFAULT CHARSET = utf8mb4;

INSERT INTO seed50_areas (code, street, area, longitude, latitude) VALUES
('CG', 'phố Duy Tân', 'Cầu Giấy', 105.78570, 21.02980),
('DD', 'phố Thái Hà', 'Đống Đa', 105.82020, 21.01160),
('HB', 'phố Tạ Quang Bửu', 'Hai Bà Trưng', 105.84510, 21.00650),
('TX', 'phố Nguyễn Tuân', 'Thanh Xuân', 105.80690, 20.99950),
('HD', 'khu Văn Quán', 'Hà Đông', 105.79020, 20.98070),
('LB', 'phố Ngọc Lâm', 'Long Biên', 105.87420, 21.04600),
('NTL', 'phố Nguyễn Hoàng', 'Nam Từ Liêm', 105.77000, 21.03420),
('BTL', 'khu Cổ Nhuế', 'Bắc Từ Liêm', 105.77930, 21.06150),
('BD', 'phố Đội Cấn', 'Ba Đình', 105.82730, 21.03500),
('HK', 'phố Tràng Tiền', 'Hoàn Kiếm', 105.85450, 21.02590);

CREATE TEMPORARY TABLE seed50_people (
    n INT PRIMARY KEY,
    seeker_name VARCHAR(100) NOT NULL,
    seeker_handle VARCHAR(40) NOT NULL,
    recruiter_name VARCHAR(100) NOT NULL,
    recruiter_handle VARCHAR(40) NOT NULL,
    company VARCHAR(150) NOT NULL,
    area_code CHAR(3) NOT NULL
) DEFAULT CHARSET = utf8mb4;

INSERT INTO seed50_people (n, seeker_name, seeker_handle, recruiter_name, recruiter_handle, company, area_code) VALUES
(1, 'Nguyễn Mai An', 'mai.an.nguyen', 'Phạm Quốc Hưng', 'quoc.hung.pham', 'Cà phê Mộc Sân', 'CG'),
(2, 'Trần Đức Minh', 'duc.minh.tran', 'Lê Thu Hạnh', 'thu.hanh.le', 'Tiệm Trà Hiên Nắng', 'DD'),
(3, 'Lê Ngọc Ánh', 'ngoc.anh.le', 'Nguyễn Hữu Long', 'huu.long.nguyen', 'Bếp Ngõ Nhỏ', 'HB'),
(4, 'Phạm Khánh Duy', 'khanh.duy.pham', 'Vũ Ngọc Dung', 'ngoc.dung.vu', 'Lò Bánh Mây Bột', 'TX'),
(5, 'Đỗ Thu Phương', 'thu.phuong.do', 'Trần Văn Hải', 'van.hai.tran', 'Bếp Cơm Nhà Sồi', 'HD'),
(6, 'Vũ Hoàng Nam', 'hoang.nam.vu', 'Đặng Thị Thủy', 'thi.thuy.dang', 'Cửa hàng Sớm Mai', 'LB'),
(7, 'Hoàng Bảo Châu', 'bao.chau.hoang', 'Đỗ Tú Uyên', 'tu.uyen.do', 'Tủ Đồ Tầng Hai', 'NTL'),
(8, 'Bùi Tuấn Kiệt', 'tuan.kiet.bui', 'Phan Minh Nguyệt', 'minh.nguyet.phan', 'Văn phòng phẩm Giấy Nâu', 'BTL'),
(9, 'Đặng Thanh Huyền', 'thanh.huyen.dang', 'Bùi Mạnh Đức', 'manh.duc.bui', 'Điểm gom hàng Gió Bắc', 'BD'),
(10, 'Phan Hải Đăng', 'hai.dang.phan', 'Hoàng Quang Vinh', 'quang.vinh.hoang', 'Kho Hàng Ngõ Chợ', 'HK'),
(11, 'Ngô Thảo Linh', 'thao.linh.ngo', 'Đinh Minh Châu', 'minh.chau.dinh', 'Lớp Anh ngữ Mầm Nói', 'CG'),
(12, 'Đinh Công Thành', 'cong.thanh.dinh', 'Lý Quốc Toàn', 'quoc.toan.ly', 'Lớp Toán Góc Sáng', 'DD'),
(13, 'Trịnh Yến Nhi', 'yen.nhi.trinh', 'Mai Thanh Tùng', 'thanh.tung.mai', 'Xưởng Học Cùng Máy', 'HB'),
(14, 'Mai Anh Tuấn', 'anh.tuan.mai', 'Trịnh Hồng Nhung', 'hong.nhung.trinh', 'Tủ Sách Hành Lang', 'TX'),
(15, 'Hồ Mỹ Duyên', 'my.duyen.ho', 'Ngô Thùy Trang', 'thuy.trang.ngo', 'Xưởng Vẽ Hạt Màu', 'HD'),
(16, 'Lý Gia Bảo', 'gia.bao.ly', 'Hồ Đức Tài', 'duc.tai.ho', 'Dịch vụ Gọi Gọn', 'LB'),
(17, 'Tạ Phương Anh', 'phuong.anh.ta', 'Tạ Ngọc Hà', 'ngoc.ha.ta', 'Nhà Đồ Dùng Cỏ Mềm', 'NTL'),
(18, 'Cao Nhật Minh', 'nhat.minh.cao', 'Cao Lan Chi', 'lan.chi.cao', 'Nhóm Nội Dung Dấu Chấm', 'BTL'),
(19, 'Võ Khánh Vy', 'khanh.vy.vo', 'Võ Tiến Đạt', 'tien.dat.vo', 'Xưởng Phim Nửa Khung', 'BD'),
(20, 'Dương Quốc Bảo', 'quoc.bao.duong', 'Dương Anh Thư', 'anh.thu.duong', 'Studio Bên Cửa Sổ', 'HK'),
(21, 'Nguyễn Thùy Dương', 'thuy.duong.nguyen', 'Lương Minh Hòa', 'minh.hoa.luong', 'Sự kiện Ba Nhịp', 'CG'),
(22, 'Trần Minh Khang', 'minh.khang.tran', 'Lưu Hải Yến', 'hai.yen.luu', 'Không gian Trưng bày Mở Cửa', 'DD'),
(23, 'Lê Bích Ngọc', 'bich.ngoc.le', 'Đào Nhật Tân', 'nhat.tan.dao', 'Tổ Sân Khấu Ánh Viền', 'HB'),
(24, 'Phạm Đình Phúc', 'dinh.phuc.pham', 'Đoàn Quỳnh Hoa', 'quynh.hoa.doan', 'Văn phòng Sổ Gọn', 'TX'),
(25, 'Vũ Kim Oanh', 'kim.oanh.vu', 'Vương Hải Nam', 'hai.nam.vuong', 'Vườn Nhỏ Ban Công', 'HD'),
(26, 'Hoàng Phương Thảo', 'phuong.thao.hoang', 'Đỗ Như Quỳnh', 'nhu.quynh.do', 'Cà phê Bậc Gỗ', 'LB'),
(27, 'Đỗ Quang Huy', 'quang.huy.do', 'Phạm Hoài An', 'hoai.an.pham', 'Quầy Nước Vườn Cam', 'NTL'),
(28, 'Bùi Ngọc Diệp', 'ngoc.diep.bui', 'Nguyễn Trọng Nhân', 'trong.nhan.nguyen', 'Nhà Hàng Vòm Tre', 'BTL'),
(29, 'Đặng Thành An', 'thanh.an.dang', 'Trần Bảo Ngân', 'bao.ngan.tran', 'Tiệm Bánh Mùa Lúa', 'BD'),
(30, 'Phan Hoài Thu', 'hoai.thu.phan', 'Lê Gia Lâm', 'gia.lam.le', 'Suất Ăn Hộp Tre', 'HK'),
(31, 'Ngô Thanh Tâm', 'thanh.tam.ngo', 'Vũ Thúy Vân', 'thuy.van.vu', 'Tạp Hóa Bờ Hiên', 'CG'),
(32, 'Đinh Bảo Trâm', 'bao.tram.dinh', 'Hoàng Văn Nghĩa', 'van.nghia.hoang', 'Tiệm Giày Vệt Nắng', 'DD'),
(33, 'Trịnh Minh Hiếu', 'minh.hieu.trinh', 'Bùi Khánh Ly', 'khanh.ly.bui', 'Quà Tặng Nơ Giấy', 'HB'),
(34, 'Mai Tường Vi', 'tuong.vi.mai', 'Đặng Hoàng Sơn', 'hoang.son.dang', 'Giao Hàng Ngõ Xanh', 'TX'),
(35, 'Hồ Xuân Bách', 'xuan.bach.ho', 'Phan Phương Liên', 'phuong.lien.phan', 'Kho Đóng Đơn Hộp Vàng', 'HD'),
(36, 'Lý Diệu Anh', 'dieu.anh.ly', 'Ngô Anh Dũng', 'anh.dung.ngo', 'Câu Lạc Bộ Nói Mỗi Ngày', 'LB'),
(37, 'Tạ Đức Anh', 'duc.anh.ta', 'Đinh Mai Hương', 'mai.huong.dinh', 'Lớp Khoa Học Túi Nhỏ', 'NTL'),
(38, 'Cao Ngọc Hà', 'ngoc.ha.cao', 'Trịnh Đăng Khoa', 'dang.khoa.trinh', 'Xưởng Robot Mạch Lá', 'BTL'),
(39, 'Võ Quốc Việt', 'quoc.viet.vo', 'Mai Thu Hằng', 'thu.hang.mai', 'Hiệu Sách Đầu Trang', 'BD'),
(40, 'Dương Hải Anh', 'hai.anh.duong', 'Hồ Quang Trung', 'quang.trung.ho', 'Xưởng Gốm Chạm Đất', 'HK'),
(41, 'Nguyễn Đình Khôi', 'dinh.khoi.nguyen', 'Lý Thảo Nguyên', 'thao.nguyen.ly', 'Nhà Nghỉ Phố Cây', 'CG'),
(42, 'Trần Hà My', 'ha.my.tran', 'Tạ Mạnh Hùng', 'manh.hung.ta', 'Gian Hàng Nếp Nhà', 'DD'),
(43, 'Lê Minh Nhật', 'minh.nhat.le', 'Cao Hồng Phúc', 'hong.phuc.cao', 'Thiết Kế Màu Nhẹ', 'HB'),
(44, 'Phạm Quỳnh Chi', 'quynh.chi.pham', 'Võ Hà Giang', 'ha.giang.vo', 'Xưởng Phụ Đề Nghe Rõ', 'TX'),
(45, 'Vũ Gia Hân', 'gia.han.vu', 'Dương Thành Vũ', 'thanh.vu.duong', 'Studio Phông Kem', 'HD'),
(46, 'Hoàng Anh Khoa', 'anh.khoa.hoang', 'Lương Mỹ Hạnh', 'my.hanh.luong', 'Nhà Trưng Bày Đường Nét', 'LB'),
(47, 'Đỗ Thanh Vân', 'thanh.van.do', 'Lưu Tuấn Vũ', 'tuan.vu.luu', 'Hội Chợ Trường Mở', 'NTL'),
(48, 'Bùi Quốc Trung', 'quoc.trung.bui', 'Đào Diệp Linh', 'diep.linh.dao', 'Sân Tập Nhịp Chân', 'BTL'),
(49, 'Đặng Hồng Anh', 'hong.anh.dang', 'Đoàn Trung Hiếu', 'trung.hieu.doan', 'Dịch Vụ Hồ Sơ Ngăn Nắp', 'BD'),
(50, 'Phan Minh Hạnh', 'minh.hanh.phan', 'Vương Thúy An', 'thuy.an.vuong', 'Tiệm Hoa Mùi Mưa', 'HK');

CREATE TEMPORARY TABLE seed50_positions (
    n INT PRIMARY KEY,
    category_name VARCHAR(100) NOT NULL,
    skill_name VARCHAR(100) NOT NULL,
    job_title VARCHAR(150) NOT NULL,
    duties VARCHAR(250) NOT NULL,
    criterion VARCHAR(250) NOT NULL,
    hourly_salary INT NOT NULL
) DEFAULT CHARSET = utf8mb4;

INSERT INTO seed50_positions (n, category_name, skill_name, job_title, duties, criterion, hourly_salary) VALUES
(1, 'Quầy cà phê', 'Pha cà phê máy', 'Phụ quầy cà phê ca chiều', 'cân cà phê, chuẩn bị đá và lau quầy sau giờ cao điểm', 'Phân biệt được espresso và americano, có thể học thêm tại quầy.', 32000),
(2, 'Tiệm trà', 'Ủ trà theo định lượng', 'Nhân viên quầy trà trái cây', 'ủ trà nền, cắt trái cây và kiểm tra lượng đường theo phiếu món', 'Đọc được bảng định lượng và dùng cân điện tử.', 30000),
(3, 'Nhà hàng gia đình', 'Ghi món tại bàn', 'Phục vụ bàn tại quán cơm', 'đón khách, ghi món và dọn bàn để chuẩn bị lượt khách tiếp theo', 'Có thể ghi nhớ số bàn và xác nhận lại món với khách.', 30000),
(4, 'Lò bánh thủ công', 'Cân bột làm bánh', 'Phụ lò bánh mì và bánh ngọt', 'chia bột, lót khay và dán giờ ra lò lên từng mẻ bánh', 'Giữ vệ sinh khu cân bột và làm theo công thức có sẵn.', 34000),
(5, 'Bếp quán cơm', 'Sơ chế rau củ', 'Phụ bếp chuẩn bị nguyên liệu', 'rửa rau, chia nguyên liệu theo khay và ghi số lượng đã sơ chế', 'Biết tách dụng cụ dùng cho thực phẩm sống và chín.', 33000),
(6, 'Cửa hàng bán lẻ', 'Tính tiền bằng POS', 'Thu ngân cửa hàng tiện ích', 'quét mã hàng, in hóa đơn và đối chiếu tiền mặt khi bàn giao', 'Thực hiện được phép tính tiền thừa đơn giản.', 30000),
(7, 'Bán lẻ thời trang', 'Tư vấn kích cỡ quần áo', 'Nhân viên hỗ trợ thử đồ', 'tìm kích cỡ, sắp xếp phòng thử và gấp đồ theo mẫu trưng bày', 'Có thể hướng dẫn khách đọc bảng kích cỡ của cửa hàng.', 32000),
(8, 'Văn phòng phẩm', 'Sắp xếp kệ văn phòng phẩm', 'Nhân viên quầy bút và sổ', 'bổ sung hàng lên kệ và giúp khách tìm giấy in, sổ hoặc bút', 'Phân biệt được các khổ giấy A4 và A5.', 29000),
(9, 'Phân loại bưu kiện', 'Đọc nhãn vận đơn', 'Nhân viên chia kiện theo tuyến', 'quét mã, chia bưu kiện theo khu vực và đánh dấu kiện cần kiểm tra', 'Đọc chính xác mã tuyến trên phiếu giao hàng.', 35000),
(10, 'Kiểm kê hàng hóa', 'Kiểm đếm bằng máy quét', 'Cộng tác viên kiểm kho', 'đếm hàng trên từng kệ và đối chiếu kết quả với danh sách kiểm kê', 'Có thể nhập số liệu trên bảng tính đơn giản.', 38000),
(11, 'Gia sư tiếng Anh', 'Dạy từ vựng qua trò chơi', 'Trợ giảng tiếng Anh tiểu học', 'chuẩn bị thẻ từ và hướng dẫn các nhóm nhỏ luyện mẫu câu', 'Có thể hướng dẫn một trò chơi bằng tiếng Anh trong 5 phút.', 60000),
(12, 'Gia sư Toán', 'Hướng dẫn giải bài Toán', 'Gia sư Toán lớp 7 theo nhóm', 'chữa bài tập phân số và giúp học sinh trình bày từng bước', 'Giải thích được hai cách quy đồng mẫu số.', 68000),
(13, 'Lớp tin học', 'Hướng dẫn sử dụng Scratch', 'Trợ giảng lớp Scratch cơ bản', 'mở dự án mẫu và giúp học sinh sửa khối lệnh bị đặt sai', 'Tạo được một hoạt cảnh Scratch đơn giản.', 55000),
(14, 'Thư viện cộng đồng', 'Quản lý sổ mượn sách', 'Cộng tác viên bàn mượn sách', 'kiểm tra tình trạng sách, ghi lượt mượn và xếp sách trả lên kệ', 'Đối chiếu được mã cuốn sách với sổ mượn.', 28000),
(15, 'Lớp vẽ thiếu nhi', 'Hỗ trợ hoạt động mỹ thuật', 'Phụ lớp vẽ màu nước cuối tuần', 'chia giấy và cọ, hướng dẫn pha màu và dọn bàn sau buổi học', 'Có kinh nghiệm hướng dẫn trẻ dùng dụng cụ vẽ an toàn.', 40000),
(16, 'Chăm sóc khách hàng qua điện thoại', 'Ghi nhận yêu cầu qua cuộc gọi', 'Nhân viên trực hotline theo ca', 'tiếp nhận cuộc gọi, hỏi thông tin cần thiết và chuyển yêu cầu đúng nhóm', 'Diễn đạt rõ ràng và có thể tóm tắt một cuộc gọi ngắn.', 37000),
(17, 'Vận hành đơn trực tuyến', 'Đối chiếu thông tin đặt hàng', 'Nhân viên xác nhận đơn online', 'kiểm tra sản phẩm, địa chỉ nhận hàng và trạng thái thanh toán trong hệ thống', 'Gõ đúng thông tin từ phiếu đơn, kể cả khi có nhiều sản phẩm.', 34000),
(18, 'Nội dung mạng xã hội', 'Viết nội dung ngắn', 'Cộng tác viên viết bài cho cửa hàng', 'lên ý tưởng và viết đoạn giới thiệu ngắn cho lịch đăng trong tuần', 'Có hai mẫu bài viết giới thiệu sản phẩm bằng tiếng Việt.', 45000),
(19, 'Dựng video ngắn', 'Dựng clip bằng CapCut', 'Cộng tác viên dựng video dọc', 'chọn đoạn quay, cắt clip ngắn và kiểm tra âm lượng trước khi xuất', 'Đã dựng ít nhất một video dọc dài 30 đến 60 giây.', 55000),
(20, 'Chụp ảnh cửa hàng', 'Bố trí ánh sáng chụp sản phẩm', 'Phụ chụp ảnh menu và sản phẩm', 'đặt phông, chuẩn bị đèn và đánh dấu các góc đã chụp', 'Có thể chụp một bộ ảnh nhất quán bằng điện thoại.', 50000),
(21, 'Đăng ký sự kiện', 'Đối chiếu danh sách khách', 'Nhân viên bàn đón khách hội thảo', 'kiểm tra tên khách, phát thẻ và hướng dẫn vị trí ngồi', 'Có thể xử lý trường hợp khách chưa có tên trong danh sách.', 40000),
(22, 'Vận hành không gian trưng bày', 'Điều phối lối tham quan', 'Nhân viên trực phòng triển lãm', 'nhắc khách giữ khoảng cách với hiện vật và báo khi lối đi bị ùn', 'Có thể hướng dẫn khách theo sơ đồ phòng.', 36000),
(23, 'Hậu cần sân khấu', 'Bố trí đạo cụ theo sơ đồ', 'Phụ sân khấu cho đêm diễn nhỏ', 'kiểm tra đạo cụ và di chuyển thiết bị nhẹ theo tín hiệu của người phụ trách', 'Đọc được sơ đồ vị trí đạo cụ và tuân thủ tín hiệu bàn giao.', 42000),
(24, 'Nhập liệu hành chính', 'Nhập liệu bằng Excel', 'Cộng tác viên cập nhật bảng theo dõi', 'nhập biểu mẫu đã duyệt và đánh dấu các mục thiếu thông tin', 'Biết lọc dữ liệu và tìm bản ghi trùng trong Excel.', 38000),
(25, 'Chăm sóc cây cảnh', 'Tưới và phân loại cây chậu', 'Nhân viên chăm cây tại cửa hàng', 'kiểm tra độ ẩm đất, tưới theo lịch và lau kệ trưng bày', 'Nhận biết được chậu cây cần tưới và chậu đang bị úng.', 31000),
(26, 'Đồ uống mang đi', 'Đóng gói đồ uống', 'Nhân viên quầy cà phê mang đi', 'nhận phiếu món, chuẩn bị ly và kiểm tra nắp trước khi giao cho khách', 'Đọc được phiếu món và nhớ thứ tự đồ uống cần giao.', 33000),
(27, 'Quầy nước ép', 'Chuẩn bị nguyên liệu nước ép', 'Phụ quầy nước ép ca sáng', 'rửa và cân trái cây, rót nước theo cỡ ly rồi vệ sinh máy ép', 'Biết kiểm tra trái cây trước khi đưa vào máy ép.', 32000),
(28, 'Tiệc và hội nghị', 'Bày bàn tiệc', 'Phục vụ tiệc theo ca', 'bày bộ đồ ăn, châm nước và thu dọn theo phân công của trưởng ca', 'Nhận biết được thứ tự bày ly, đĩa và dao nĩa.', 42000),
(29, 'Đóng gói bánh', 'Kiểm tra nhãn thực phẩm', 'Nhân viên đóng hộp bánh tươi', 'đóng bánh theo đơn, kiểm tra hạn dùng và dán nhãn bảo quản', 'Đối chiếu được loại bánh, ngày sản xuất và số lượng trên đơn.', 30000),
(30, 'Suất ăn văn phòng', 'Chia suất ăn theo đơn', 'Phụ bếp chia phần cơm hộp', 'chia món theo định lượng và tách riêng phần có yêu cầu ăn chay', 'Phân biệt được các nhãn cho món chay và món thường.', 34000),
(31, 'Trưng bày hàng tiêu dùng', 'Xếp hàng theo hạn sử dụng', 'Nhân viên bổ sung hàng lên kệ', 'kiểm tra kệ còn trống và đưa sản phẩm cận hạn lên trước', 'Biết đọc ngày sản xuất và hạn dùng trên bao bì.', 30000),
(32, 'Bán lẻ giày dép', 'Tư vấn cỡ giày', 'Nhân viên hỗ trợ thử giày', 'đo chiều dài bàn chân, tìm cỡ theo mẫu và sắp hộp đã thử', 'Có thể tra bảng quy đổi kích cỡ EU và chiều dài bàn chân.', 35000),
(33, 'Cửa hàng quà tặng', 'Gói quà bằng giấy', 'Nhân viên gói quà và viết thiệp', 'chọn giấy, gói hộp và đối chiếu lời nhắn trên thiệp với đơn', 'Gói được hộp chữ nhật gọn và chắc trong vài phút.', 32000),
(34, 'Giao hàng nội khu', 'Đọc tuyến đường trên bản đồ', 'Nhân viên giao đơn quanh khu phố', 'nhận đơn tại điểm gom và xác nhận giao đúng địa chỉ trên phiếu', 'Biết dùng bản đồ để tìm số nhà trong ngõ.', 40000),
(35, 'Kho thương mại điện tử', 'Đóng gói hàng dễ vỡ', 'Nhân viên soạn và đóng đơn', 'soạn sản phẩm theo mã, chèn chống sốc và cân lại gói hàng', 'Biết kiểm tra mã SKU và bảo vệ góc hộp khi đóng gói.', 36000),
(36, 'Câu lạc bộ ngoại ngữ', 'Điều phối nhóm luyện nói', 'Trợ giảng câu lạc bộ tiếng Anh', 'chuẩn bị câu hỏi và điều phối lượt nói của các thành viên mới', 'Có thể dẫn một vòng giới thiệu bằng tiếng Anh.', 58000),
(37, 'Hoạt động STEM', 'Hướng dẫn thí nghiệm cơ bản', 'Trợ giảng buổi trải nghiệm khoa học', 'phát bộ dụng cụ và hỗ trợ học sinh ghi lại kết quả quan sát', 'Giải thích được cách ghi kết quả bằng một bảng đơn giản.', 62000),
(38, 'Lớp lắp ráp robot', 'Lắp ráp bộ robot học tập', 'Phụ lớp robot cho học sinh', 'kiểm tra pin, chia linh kiện và hỗ trợ nhóm lắp theo hướng dẫn', 'Lắp được một bộ xe mô hình theo sơ đồ.', 57000),
(39, 'Bán lẻ sách', 'Phân loại sách theo chủ đề', 'Nhân viên sắp xếp sách mới', 'dán nhãn chủ đề, trưng bày đầu sách mới và tìm sách theo danh mục', 'Phân biệt được nhóm sách thiếu nhi, văn học và kỹ năng.', 32000),
(40, 'Lớp thủ công', 'Chuẩn bị vật liệu làm gốm', 'Trợ lý lớp nặn gốm', 'chia đất, làm ẩm khăn và hỗ trợ dọn dụng cụ giữa các lượt khách', 'Biết cân phần đất và phân loại dụng cụ đã dùng.', 41000),
(41, 'Lễ tân lưu trú', 'Kiểm tra thông tin đặt phòng', 'Nhân viên lễ tân ca tối', 'tra cứu đặt phòng, hướng dẫn nhận phòng và bàn giao ghi chú cho ca sau', 'Có thể giao tiếp tiếng Anh cơ bản khi khách hỏi về giờ nhận phòng.', 45000),
(42, 'Hỗ trợ sàn trực tuyến', 'Phản hồi tin nhắn khách', 'Nhân viên trực chat cửa hàng online', 'trả lời câu hỏi về kích thước, phí giao hàng và tình trạng đổi trả', 'Soạn được câu trả lời ngắn, rõ và đúng chính sách cửa hàng.', 35000),
(43, 'Thiết kế nội dung số', 'Thiết kế ấn phẩm bằng Canva', 'Cộng tác viên thiết kế bài đăng', 'chỉnh mẫu ảnh, kiểm tra dấu tiếng Việt và xuất đúng kích thước', 'Có hai mẫu thiết kế bài đăng với bố cục rõ ràng.', 52000),
(44, 'Biên tập phụ đề', 'Căn thời gian phụ đề', 'Cộng tác viên làm phụ đề tiếng Việt', 'nghe lời thoại, sửa dấu câu và căn thời gian phụ đề theo đoạn nói', 'Biết xuất tệp SRT và kiểm tra đoạn phụ đề chồng thời gian.', 49000),
(45, 'Chuẩn bị bối cảnh chụp ảnh', 'Sắp xếp đạo cụ chụp ảnh', 'Phụ studio chuẩn bị bối cảnh', 'soạn đạo cụ theo danh sách và thay phông cho từng bộ ảnh', 'Có thể giữ bố cục cố định khi thay sản phẩm chụp.', 43000),
(46, 'Hướng dẫn khách triển lãm', 'Giới thiệu hiện vật theo kịch bản', 'Cộng tác viên hướng dẫn khách tham quan', 'đón nhóm khách, giới thiệu sơ đồ và nhắc lịch hoạt động trong ngày', 'Có thể nói trước nhóm nhỏ trong khoảng hai phút.', 42000),
(47, 'Hội chợ giáo dục', 'Hướng dẫn khách đến gian tư vấn', 'Nhân viên điều phối hội chợ tuyển sinh', 'phát sơ đồ, nhắc giờ tư vấn và hướng dẫn xếp hàng ở gian đông khách', 'Đọc được lịch tư vấn và phân biệt các khu theo ký hiệu.', 40000),
(48, 'Vận hành sân thể thao', 'Bàn giao dụng cụ tập luyện', 'Nhân viên hỗ trợ sân cầu lông', 'kiểm tra lịch sân, ghi giờ vào sân và thu dụng cụ thuê cuối ca', 'Đối chiếu được số sân với khung giờ đặt trước.', 35000),
(49, 'Số hóa chứng từ', 'Đặt tên tệp chứng từ', 'Cộng tác viên quét và lưu hóa đơn', 'quét chứng từ, kiểm tra trang bị mờ và xếp tệp vào đúng thư mục tháng', 'Đặt tên tệp đúng mã và phát hiện hóa đơn quét thiếu trang.', 39000),
(50, 'Cửa hàng hoa tươi', 'Sơ chế và bó hoa', 'Phụ tiệm hoa theo ca', 'cắt gốc, thay nước bình và gói các bó hoa theo mẫu đã chọn', 'Biết nhặt lá dưới mực nước và giữ giấy gói sạch.', 36000);

START TRANSACTION;

-- Giữ cùng mốc thời gian ở các lần chạy lại, kể cả khi chạy vào ngày khác.
SET @seed50_now = COALESCE(
    (SELECT DATE_ADD(created_at, INTERVAL 120 DAY) FROM users WHERE id = @seed50_admin_id),
    UTC_TIMESTAMP()
);
SET @seed50_today = DATE(DATE_ADD(@seed50_now, INTERVAL 7 HOUR));

-- Mỗi dòng đại diện cho một ứng viên, một nhà tuyển dụng và một vị trí.
-- Hai ứng viên chia sẻ mỗi ca lịch sử. 25 vị trí còn lại có ca trong tương lai.
CREATE TEMPORARY TABLE seed50_rows AS
SELECT p.*, j.category_name, j.skill_name, j.job_title, j.duties, j.criterion, j.hourly_salary,
       a.area, CONCAT(a.street, ', ', a.area, ', Hà Nội') AS address,
       ST_GeomFromText(CONCAT('POINT(', a.longitude + 0.00025 * FLOOR((p.n - 1) / 10),
                              ' ', a.latitude + 0.00020 * FLOOR((p.n - 1) / 10), ')'),
                       4326, 'axis-order=long-lat') AS work_location,
       ST_GeomFromText(CONCAT('POINT(', a.longitude - 0.00180 - 0.00040 * FLOOR((p.n - 1) / 10),
                              ' ', a.latitude + 0.00150 + 0.00030 * FLOOR((p.n - 1) / 10), ')'),
                       4326, 'axis-order=long-lat') AS home_location,
       @seed50_base_id + p.n AS entity_id,
       CONCAT('50c00000-1000-4000-8000-', LPAD(p.n, 12, '0')) AS seeker_id,
       CONCAT('50c00000-2000-4000-8000-', LPAD(p.n, 12, '0')) AS recruiter_id,
       @seed50_base_id + 1 + MOD(p.n - 1, 25) AS application_job_id,
       @seed50_base_id + 26 + MOD(p.n - 1, 25) AS saved_job_id,
       DATE_SUB(@seed50_today, INTERVAL (4 + MOD(MOD(p.n - 1, 25), 9)) DAY) AS application_shift_date,
       CASE WHEN p.n <= 25 THEN DATE_SUB(@seed50_today, INTERVAL (4 + MOD(p.n - 1, 9)) DAY)
            ELSE DATE_ADD(@seed50_today, INTERVAL (2 + MOD(p.n - 26, 14)) DAY) END AS work_date,
       SEC_TO_TIME(21600 + (p.n - 1) * 900) AS busy_start,
       SEC_TO_TIME(21600 + p.n * 900) AS busy_end,
       (MOD(p.n, 6) = 0) AS urgent_job
FROM seed50_people AS p
JOIN seed50_positions AS j ON j.n = p.n
JOIN seed50_areas AS a ON a.code = p.area_code;

-- Vai trò, tài khoản và danh mục dùng chung.
INSERT INTO roles (name) VALUES ('ADMIN'), ('MANAGER'), ('JOBSEEKER'), ('RECRUITER')
ON DUPLICATE KEY UPDATE id = roles.id;

INSERT INTO roles (name)
SELECT CONCAT('SEED50_UNUSED_', LPAD(n, 2, '0')) FROM seed50_rows WHERE n <= 46
ON DUPLICATE KEY UPDATE id = roles.id;

INSERT INTO users (id, username, email, full_name, account_status, role_id, created_at, updated_at)
SELECT CASE r.name WHEN 'ADMIN' THEN @seed50_admin_id ELSE @seed50_manager_id END,
       CASE r.name WHEN 'ADMIN' THEN 'admin.history.cj50' ELSE 'moderation.history.cj50' END,
       CASE r.name WHEN 'ADMIN' THEN 'admin.history@campusjob.test' ELSE 'moderation.history@campusjob.test' END,
       CASE r.name WHEN 'ADMIN' THEN 'Nguyễn Hoàng Yến' ELSE 'Trần Quốc Đạt' END,
       'DEACTIVATED', r.id, DATE_SUB(@seed50_now, INTERVAL 120 DAY), @seed50_now
FROM roles AS r WHERE r.name IN ('ADMIN', 'MANAGER')
ON DUPLICATE KEY UPDATE id = users.id;

INSERT INTO users (id, username, email, password_hash, full_name, date_of_birth, account_status,
                   email_verified_at, role_id, created_at, updated_at)
SELECT f.seeker_id, CONCAT(f.seeker_handle, '.cj50'), CONCAT(f.seeker_handle, '@sinhvien.campusjob.test'),
       @seed50_password_hash, f.seeker_name, DATE_ADD('2002-01-01', INTERVAL MOD(f.n * 71, 1700) DAY),
       'ACTIVE', DATE_SUB(@seed50_now, INTERVAL (60 + f.n) DAY), r.id,
       DATE_SUB(@seed50_now, INTERVAL (60 + f.n) DAY), DATE_SUB(@seed50_now, INTERVAL 45 DAY)
FROM seed50_rows AS f JOIN roles AS r ON r.name = 'JOBSEEKER'
ON DUPLICATE KEY UPDATE id = users.id;

INSERT INTO users (id, username, email, password_hash, full_name, date_of_birth, account_status,
                   email_verified_at, role_id, created_at, updated_at)
SELECT f.recruiter_id, CONCAT(f.recruiter_handle, '.cj50'), CONCAT(f.recruiter_handle, '@tuyendung.campusjob.test'),
       @seed50_password_hash, f.recruiter_name, DATE_ADD('1984-01-01', INTERVAL MOD(f.n * 157, 6300) DAY),
       'ACTIVE', DATE_SUB(@seed50_now, INTERVAL (70 + f.n) DAY), r.id,
       DATE_SUB(@seed50_now, INTERVAL (70 + f.n) DAY), DATE_SUB(@seed50_now, INTERVAL 57 DAY)
FROM seed50_rows AS f JOIN roles AS r ON r.name = 'RECRUITER'
ON DUPLICATE KEY UPDATE id = users.id;

INSERT INTO categories (name, description)
SELECT f.category_name, CONCAT('Nhóm việc bán thời gian như ', LOWER(f.job_title), '.')
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = categories.id;

INSERT INTO skills (name, description)
SELECT f.skill_name, CONCAT('Kỹ năng áp dụng khi cần ', f.duties, '.')
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = skills.id;

INSERT INTO time_slots (start_time, end_time)
SELECT f.busy_start, f.busy_end FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = time_slots.id;

-- Hồ sơ ứng viên và nhà tuyển dụng.
INSERT INTO jobseeker (id, address, location, self_introduction, profile_visibility, published_at)
SELECT f.seeker_id, CONCAT('Khu vực ', f.area, ', Hà Nội'), f.home_location,
       CONCAT('Mình là ', f.seeker_name, ', hiện học và sinh hoạt ở khu ', f.area, '. ',
              ELT(1 + MOD(f.n - 1, 6),
                  'Mình tìm việc theo ca để cân đối với lịch học, thường rảnh buổi chiều.',
                  'Mình đã từng hỗ trợ một vài hoạt động ở trường và muốn làm thêm vào cuối tuần.',
                  'Mình có thể đi làm 2 đến 3 buổi mỗi tuần và sẽ báo sớm nếu trùng lịch thi.',
                  'Mình thích công việc có hướng dẫn rõ ràng và có thể học việc từ ca đầu.',
                  'Mình ưu tiên chỗ đi xe buýt được và ca kết thúc trước 20 giờ.',
                  'Mình đã quen làm việc theo nhóm nhỏ và có thể nhận ca linh hoạt.')),
       CASE WHEN MOD(f.n, 9) = 0 THEN 'HIDDEN' ELSE 'PUBLIC' END,
       CASE WHEN MOD(f.n, 9) <> 0 THEN DATE_SUB(@seed50_now, INTERVAL 44 DAY) END
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = jobseeker.id;

INSERT INTO recruiter (id, company_name, company_address, location, description, website_url,
                       is_verified, verified_full_name, verified_at, privacy_consent_at)
SELECT f.recruiter_id, f.company, f.address, f.work_location,
       CONCAT(f.company, ' hoạt động ở khu ', f.area, '. Đội ngũ sắp xếp việc theo ca. ',
              ELT(1 + MOD(f.n - 1, 4),
                  'Người mới được hướng dẫn tại chỗ trong buổi đầu.',
                  'Lịch làm được gửi trước để các bạn chủ động sắp xếp giờ học.',
                  'Mỗi ca có một người phụ trách để hỗ trợ khi cần.',
                  'Cuối ca có thời gian kiểm tra và bàn giao công việc.')),
       CONCAT('https://doitac.campusjob.test/', f.recruiter_handle),
       TRUE, f.recruiter_name, DATE_SUB(@seed50_now, INTERVAL 57 DAY), DATE_SUB(@seed50_now, INTERVAL 58 DAY)
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = recruiter.id;

INSERT INTO jobseeker_skills (jobseeker_id, skill_id, proficiency_level)
SELECT f.seeker_id, s.id, CASE WHEN MOD(f.n, 5) = 0 THEN 'ADVANCED' ELSE 'INTERMEDIATE' END
FROM seed50_rows AS f
JOIN seed50_positions AS p ON p.n = f.application_job_id - @seed50_base_id
JOIN skills AS s ON s.name = p.skill_name
ON DUPLICATE KEY UPDATE jobseeker_id = jobseeker_skills.jobseeker_id;

INSERT INTO jobseeker_cv (id, jobseeker_id, file_url, original_file_name, uploaded_at)
SELECT f.entity_id, f.seeker_id, CONCAT('https://hoso.campusjob.test/cv/', f.seeker_handle, '.pdf'),
       CONCAT('CV - ', f.seeker_name, '.pdf'), DATE_SUB(@seed50_now, INTERVAL 45 DAY)
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = jobseeker_cv.id;

INSERT INTO jobseeker_portfolio_media (id, jobseeker_id, media_type, media_url, caption, display_order)
SELECT f.entity_id, f.seeker_id, 'LINK', CONCAT('https://hoso.campusjob.test/portfolio/', f.seeker_handle),
       ELT(1 + MOD(f.n - 1, 5), 'Hoạt động câu lạc bộ trong học kỳ vừa rồi', 'Bài tập nhóm mình phụ trách',
           'Dự án cá nhân thực hiện vào dịp hè', 'Ảnh và ghi chú từ buổi tình nguyện', 'Sản phẩm từ khóa học ngắn hạn'), 0
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = jobseeker_portfolio_media.id;

INSERT INTO jobseeker_preferences (jobseeker_id, expected_salary_min, max_distance_km,
                                    weight_distance, weight_salary, weight_category)
SELECT f.seeker_id, f.hourly_salary - 2000, 3 + MOD(f.n, 8),
       CASE WHEN MOD(f.n, 2) = 0 THEN 0.50 ELSE 0.30 END,
       CASE WHEN MOD(f.n, 2) = 0 THEN 0.30 ELSE 0.50 END, 0.20
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE jobseeker_id = jobseeker_preferences.jobseeker_id;

INSERT INTO jobseeker_preferred_categories (jobseeker_id, category_id)
SELECT f.seeker_id, c.id
FROM seed50_rows AS f
JOIN seed50_positions AS p ON p.n = f.saved_job_id - @seed50_base_id
JOIN categories AS c ON c.name = p.category_name
ON DUPLICATE KEY UPDATE jobseeker_id = jobseeker_preferred_categories.jobseeker_id;

INSERT INTO jobseeker_schedules (id, jobseeker_id, day_of_week)
SELECT f.entity_id, f.seeker_id,
       ELT(1 + MOD(WEEKDAY(f.application_shift_date) + 1 + MOD(f.n, 5), 7),
           'MONDAY', 'TUESDAY', 'WEDNESDAY', 'THURSDAY', 'FRIDAY', 'SATURDAY', 'SUNDAY')
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = jobseeker_schedules.id;

INSERT INTO jobseeker_busy_slots (schedule_id, time_slot_id)
SELECT f.entity_id, t.id
FROM seed50_rows AS f JOIN time_slots AS t ON t.start_time = f.busy_start AND t.end_time = f.busy_end
ON DUPLICATE KEY UPDATE schedule_id = jobseeker_busy_slots.schedule_id;

INSERT INTO jobseeker_specific_busy_dates (id, jobseeker_id, busy_date, time_slot_id, note)
SELECT f.entity_id, f.seeker_id, DATE_ADD(@seed50_today, INTERVAL (2 + MOD(f.n, 21)) DAY), t.id,
       ELT(1 + MOD(f.n - 1, 5), 'Thảo luận nhóm ở trường', 'Thi giữa kỳ', 'Họp câu lạc bộ',
           'Lịch học bù', 'Bảo vệ bài tập nhóm')
FROM seed50_rows AS f JOIN time_slots AS t ON t.start_time = f.busy_start AND t.end_time = f.busy_end
ON DUPLICATE KEY UPDATE id = jobseeker_specific_busy_dates.id;

-- Công việc, ca làm và tiêu chí tuyển dụng.
INSERT INTO jobs (id, recruiter_id, category_id, title, description, requirements, urgent, address,
                  location, salary, salary_type, job_status, ai_moderation_status, ai_confidence_score,
                  manager_moderation_status, version, created_at, expired_at, view_count)
SELECT f.entity_id, f.recruiter_id, c.id, f.job_title,
       CONCAT(f.company, ' cần người hỗ trợ theo ca tại ', f.area, '. Công việc gồm ', f.duties, '. ',
              ELT(1 + MOD(f.n - 1, 4), 'Trưởng ca sẽ hướng dẫn trong buổi đầu.',
                  'Có thể thống nhất thêm lịch nếu hai bên làm việc phù hợp.',
                  'Khi đến, bạn gặp người phụ trách tại quầy để nhận bàn giao.',
                  'Báo trước nếu cần đổi giờ vì trùng lịch học.')),
       f.criterion, f.urgent_job, f.address, f.work_location,
       CASE WHEN MOD(f.n, 7) = 0 THEN f.hourly_salary * 3 ELSE f.hourly_salary END,
       CASE WHEN MOD(f.n, 7) = 0 THEN 'SHIFT' ELSE 'HOURLY' END,
       CASE WHEN f.n <= 25 THEN 'CLOSED' ELSE 'OPEN' END,
       'APPROVED', 90 + MOD(f.n * 13, 95) / 10,
       CASE WHEN MOD(f.n, 5) = 1 THEN 'APPROVED' ELSE 'NOT_REQUIRED' END, UUID(),
       CASE WHEN f.n <= 25 THEN TIMESTAMP(DATE_SUB(f.work_date, INTERVAL 10 DAY), '02:00:00')
            ELSE TIMESTAMP(DATE_SUB(@seed50_today, INTERVAL (1 + MOD(f.n, 6)) DAY), '02:00:00') END,
       TIMESTAMP(f.work_date, '00:00:00'), 8 + MOD(f.n * 37, 210)
FROM seed50_rows AS f JOIN categories AS c ON c.name = f.category_name
ON DUPLICATE KEY UPDATE id = jobs.id;

INSERT INTO job_time_slots (id, job_id, work_date, start_time, end_time, vacancies)
SELECT f.entity_id, f.entity_id, f.work_date,
       CASE WHEN f.n <= 25 THEN '14:00:00'
            ELSE ELT(1 + MOD(f.n - 26, 3), '08:00:00', '13:00:00', '17:00:00') END,
       CASE WHEN f.n <= 25 THEN '17:00:00'
            ELSE ELT(1 + MOD(f.n - 26, 3), '11:00:00', '16:00:00', '20:00:00') END,
       2 + MOD(f.n, 4)
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = job_time_slots.id;

INSERT INTO job_required_skills (job_id, skill_id, minimum_level)
SELECT f.entity_id, s.id, 'BEGINNER'
FROM seed50_rows AS f JOIN skills AS s ON s.name = f.skill_name
ON DUPLICATE KEY UPDATE job_id = job_required_skills.job_id;

INSERT INTO job_candidate_criteria (id, job_id, criterion_name, criterion_value, is_required)
SELECT f.entity_id, f.entity_id, f.skill_name, f.criterion, MOD(f.n, 3) <> 0
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = job_candidate_criteria.id;

-- Đơn ứng tuyển đã hoàn thành, có kết quả sàng lọc và đánh giá tương ứng.
INSERT INTO applications (id, jobseeker_id, job_id, job_time_slot_id, status, cover_letter, cv_snapshot_url,
                          applied_at, offered_at, offer_expires_at, responded_at, confirmed_at,
                          completed_at, status_reason, updated_at)
SELECT f.entity_id, f.seeker_id, j.id, f.application_job_id, 'COMPLETED',
       CONCAT('Em là ', f.seeker_name, '. Em muốn ứng tuyển vị trí ', LOWER(j.title), '. ',
              ELT(1 + MOD(f.n - 1, 5), 'Em có thể đến sớm 15 phút để nhận bàn giao ca.',
                  'Lịch học của em không trùng với giờ đăng tuyển. Em có gửi kèm CV để anh chị xem.',
                  'Em từng làm công việc tương tự và có thể bắt đầu vào ngày đã đăng.',
                  'Em ở gần chỗ làm và có thể chủ động di chuyển. Mong anh chị xem hồ sơ của em.',
                  'Em rảnh khung giờ này và sẵn sàng học quy trình trong buổi đầu.')),
       cv.file_url,
       TIMESTAMP(DATE_SUB(f.application_shift_date, INTERVAL 3 DAY), '02:00:00'),
       TIMESTAMP(DATE_SUB(f.application_shift_date, INTERVAL 2 DAY), '01:00:00'),
       TIMESTAMP(DATE_SUB(f.application_shift_date, INTERVAL 2 DAY), '13:00:00'),
       TIMESTAMP(DATE_SUB(f.application_shift_date, INTERVAL 2 DAY), '03:30:00'),
       TIMESTAMP(DATE_SUB(f.application_shift_date, INTERVAL 2 DAY), '03:30:00'),
       TIMESTAMP(f.application_shift_date, '10:10:00'), 'SHIFT_COMPLETED',
       TIMESTAMP(f.application_shift_date, '10:10:00')
FROM seed50_rows AS f
JOIN jobs AS j ON j.id = f.application_job_id
JOIN jobseeker_cv AS cv ON cv.jobseeker_id = f.seeker_id
ON DUPLICATE KEY UPDATE id = applications.id;

INSERT INTO application_status_history (id, application_id, actor_user_id, old_status, new_status,
                                        reason_code, details, created_at)
SELECT f.entity_id, app.id, j.recruiter_id, 'CONFIRMED', 'COMPLETED', 'SHIFT_COMPLETED',
       'Trưởng ca xác nhận ứng viên đã làm đủ giờ và bàn giao công việc.', app.completed_at
FROM seed50_rows AS f
JOIN applications AS app ON app.id = f.entity_id
JOIN jobs AS j ON j.id = app.job_id
ON DUPLICATE KEY UPDATE id = application_status_history.id;

INSERT INTO saved_job (jobseeker_id, job_id, saved_at)
SELECT f.seeker_id, j.id, DATE_ADD(j.created_at, INTERVAL (1 + MOD(f.n, 7)) HOUR)
FROM seed50_rows AS f JOIN jobs AS j ON j.id = f.saved_job_id
ON DUPLICATE KEY UPDATE jobseeker_id = saved_job.jobseeker_id;

INSERT INTO ai_screening_tasks (id, application_id, status, retry_count, created_at,
                               started_at, completed_at, updated_at)
SELECT f.entity_id, app.id, 'COMPLETED', 0, app.applied_at, DATE_ADD(app.applied_at, INTERVAL 1 MINUTE),
       DATE_ADD(app.applied_at, INTERVAL 3 MINUTE), DATE_ADD(app.applied_at, INTERVAL 3 MINUTE)
FROM seed50_rows AS f JOIN applications AS app ON app.id = f.entity_id
ON DUPLICATE KEY UPDATE id = ai_screening_tasks.id;

INSERT INTO application_criteria_results (id, application_id, criterion_id, match_status, ai_reason, evaluated_at)
SELECT f.entity_id, app.id, c.id,
       CASE WHEN NOT c.is_required AND MOD(f.n, 2) = 0 THEN 'UNKNOWN' ELSE 'MATCH' END,
       CASE WHEN NOT c.is_required AND MOD(f.n, 2) = 0 THEN 'Hồ sơ chưa có ví dụ cụ thể cho tiêu chí này.'
            ELSE CONCAT('Hồ sơ mô tả công việc đã làm có liên quan đến kỹ năng ', LOWER(c.criterion_name), '.') END,
       DATE_ADD(app.applied_at, INTERVAL 3 MINUTE)
FROM seed50_rows AS f
JOIN applications AS app ON app.id = f.entity_id
JOIN job_candidate_criteria AS c ON c.id = app.job_id
ON DUPLICATE KEY UPDATE id = application_criteria_results.id;

INSERT INTO review (id, application_id, recruiter_id, jobseeker_id, rating, comment, created_at)
SELECT f.entity_id, app.id, j.recruiter_id, app.jobseeker_id, ELT(1 + MOD(f.n - 1, 7), 5, 4, 5, 3, 5, 4, 4),
       ELT(1 + MOD(f.n - 1, 7), CONCAT('Bạn đến đúng giờ và chủ động ', p.duties, '.'),
           'Bạn tiếp thu hướng dẫn nhanh. Nếu kiểm tra lại danh sách trước khi bàn giao thì sẽ tốt hơn.',
           'Làm việc cẩn thận, hỗ trợ cả nhóm lúc đông việc. Bên mình sẵn sàng mời bạn vào ca sau.',
           'Bạn hoàn thành ca nhưng đến hơi muộn. Mong bạn nhắn cho trưởng ca sớm hơn nếu có thay đổi.',
           'Phối hợp tốt với mọi người và nhớ được quy trình ngay sau khi hướng dẫn.',
           CONCAT('Bạn làm tốt phần ', p.duties, '. Nếu báo tiến độ sớm hơn thì cả nhóm dễ phối hợp hơn.'),
           'Thái độ tốt. Đầu ca còn hơi bỡ ngỡ nhưng cuối buổi đã tự làm được phần việc.'),
       DATE_ADD(app.completed_at, INTERVAL (1 + MOD(f.n, 6)) HOUR)
FROM seed50_rows AS f
JOIN applications AS app ON app.id = f.entity_id
JOIN jobs AS j ON j.id = app.job_id
JOIN seed50_positions AS p ON p.n = j.id - @seed50_base_id
ON DUPLICATE KEY UPDATE id = review.id;

-- Gói đăng tin, giao dịch PayOS giả lập và số dư sau một lần đăng tin.
INSERT INTO package (id, name, description, price, normal_post_limit, urgent_post_limit, is_active)
SELECT f.entity_id,
       CONCAT('Gói ', ELT(1 + MOD(f.n - 1, 5), 'Khởi động', 'Cửa hàng', 'Linh hoạt', 'Tăng tốc', 'Đồng hành'),
              ' ', 4 + f.n, ' lượt'),
       CONCAT('Có ', 4 + f.n, ' lượt đăng thường và ', 1 + FLOOR((f.n - 1) / 8), ' lượt đăng gấp.'),
       29000 + f.n * 9000, 4 + f.n, 1 + FLOOR((f.n - 1) / 8), MOD(f.n, 10) <> 0
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = package.id;

INSERT INTO recruiter_package_purchase (id, recruiter_id, package_id, order_code, payment_status, price_paid, purchased_at)
SELECT f.entity_id, f.recruiter_id, pk.id, 85000000 + f.n, 'PAID', pk.price,
       DATE_SUB(@seed50_now, INTERVAL (42 + MOD(f.n, 10)) DAY)
FROM seed50_rows AS f JOIN package AS pk ON pk.id = f.entity_id
ON DUPLICATE KEY UPDATE id = recruiter_package_purchase.id;

INSERT INTO payment_events (id, purchase_id, provider_event_id, payload, processed, created_at)
SELECT f.entity_id, p.id, CONCAT('seed50-payos-', p.order_code),
       JSON_OBJECT('code', '00', 'desc', 'success', 'success', TRUE,
                   'data', JSON_OBJECT('orderCode', p.order_code, 'amount', p.price_paid, 'currency', 'VND',
                                       'description', CONCAT('CAMPUSJOB ', p.order_code))),
       TRUE, DATE_ADD(p.purchased_at, INTERVAL 1 MINUTE)
FROM seed50_rows AS f JOIN recruiter_package_purchase AS p ON p.id = f.entity_id
ON DUPLICATE KEY UPDATE id = payment_events.id;

INSERT INTO recruiter_quotas (recruiter_id, normal_posts_remaining, urgent_posts_remaining)
SELECT f.recruiter_id, pk.normal_post_limit - (NOT j.urgent), pk.urgent_post_limit - j.urgent
FROM seed50_rows AS f
JOIN package AS pk ON pk.id = f.entity_id
JOIN jobs AS j ON j.id = f.entity_id
ON DUPLICATE KEY UPDATE recruiter_id = recruiter_quotas.recruiter_id;

INSERT INTO recruiter_quota_ledger (id, recruiter_id, purchase_id, job_id, quota_type, quantity_change, reason, created_at)
SELECT f.entity_id, j.recruiter_id, p.id, j.id, CASE WHEN j.urgent THEN 'URGENT' ELSE 'NORMAL' END,
       -1, 'JOB_POSTED', j.created_at
FROM seed50_rows AS f
JOIN jobs AS j ON j.id = f.entity_id
JOIN recruiter_package_purchase AS p ON p.id = f.entity_id
ON DUPLICATE KEY UPDATE id = recruiter_quota_ledger.id;

-- Thảo luận cộng đồng và kiểm duyệt. Các quy tắc mẫu được lưu ở trạng thái tắt.
INSERT INTO posts (id, user_id, content, type, moderation_status, ai_confidence_score, is_hidden, created_at)
SELECT f.entity_id, CASE WHEN MOD(f.n, 5) = 0 THEN f.recruiter_id ELSE f.seeker_id END,
       CASE WHEN MOD(f.n, 10) = 0 THEN
                CONCAT('Mình còn phiếu bàn giao ca ở ', f.area,
                       ' có tên và số điện thoại của mọi người. Mình đăng cả ảnh phiếu lên nhóm để đối chiếu được không?')
            ELSE ELT(1 + MOD(f.n - 1, 9),
                CONCAT('Hôm trước mình thử đi ca ở ', f.area,
                       '. Đến sớm một chút để nghe bàn giao đỡ luống cuống hẳn, nhất là khi chỗ làm đông khách.'),
                CONCAT('Bạn nào đi làm thêm ở ', f.area,
                       ' nhớ hỏi giờ kết thúc ca trước. Mình từng tính thiếu thời gian đi bộ ra bến xe buýt.'),
                CONCAT('Mình đang tập ', LOWER(f.skill_name),
                       '. Mỗi lần làm xong mình ghi lại một lỗi nhỏ để ca sau không lặp lại, thấy dễ nhớ hơn hẳn.'),
                'Ca đầu mình mang theo cuốn sổ nhỏ để ghi các bước được hướng dẫn. Cuối ca đọc lại mới thấy có hai việc suýt quên.',
                CONCAT('Bên mình ở ', f.area,
                       ' thường gửi lịch ca trước vài ngày. Nếu trùng lịch thi thì nhắn từ sớm để mọi người kịp đổi ca nhé.'),
                'Mình vừa sửa CV để ghi cụ thể những việc đã làm ở câu lạc bộ. Ghi rõ phần mình phụ trách dễ nói chuyện hơn khi được hỏi.',
                'Nếu lịch đăng tuyển khác giờ được hẹn, mọi người nên xác nhận lại ngay trên ứng dụng để hai bên cùng nắm.',
                CONCAT('Mấy hôm mưa ở ', f.area,
                       ' mình để dư 20 phút đi đường. Lần trước đến sát giờ nên không kịp hỏi chỗ cất đồ.'),
                'Mình thường hỏi trước cuối ca cần bàn giao gì. Lúc đông khách không có thời gian xem lại cả danh sách đâu.') END,
       CASE WHEN MOD(f.n, 7) = 0 THEN 'WARNING' WHEN MOD(f.n, 3) = 0 THEN 'TIP' ELSE 'EXPERIENCE' END,
       CASE WHEN MOD(f.n, 10) = 0 THEN 'HIDDEN' ELSE 'PASSED' END,
       CASE WHEN MOD(f.n, 10) = 0 THEN 94.50 ELSE 7 + MOD(f.n, 15) END, MOD(f.n, 10) = 0,
       DATE_SUB(@seed50_now, INTERVAL (9 + MOD(f.n, 20)) DAY)
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = posts.id;

INSERT INTO post_comments (id, post_id, user_id, content, created_at)
SELECT f.entity_id, p.id, f.seeker_id,
       CASE WHEN p.is_hidden THEN 'Bạn che hết tên và số điện thoại rồi hãy chia sẻ nhé.'
            ELSE ELT(1 + MOD(f.n - 1, 7), 'Đọc bài này làm mình nhớ ca đầu. Hỏi kỹ trước lúc đông khách đỡ bối rối thật.',
                     'Cảm ơn bạn đã chia sẻ. Mình cũng mới bắt đầu đi làm theo ca trong học kỳ này.',
                     'Mình đã lưu lại, cuối tuần có ca đầu nên đang chuẩn bị dần.',
                     'Mình đồng ý. Lần trước mình nhắn trước một hôm nên đổi lịch khá dễ.',
                     'Bạn có thể chia sẻ thêm cách ghi chú sau ca không? Mình hay quên mấy việc nhỏ.',
                     'Mình ở gần đó. Đi buổi chiều thường phải tính thêm thời gian chờ xe.',
                     'Ca trước bên mình cũng làm tương tự. Cuối buổi có người kiểm tra lại nên yên tâm hơn.') END,
       DATE_ADD(p.created_at, INTERVAL (2 + MOD(f.n, 15)) HOUR)
FROM seed50_rows AS f
JOIN posts AS p ON p.id = @seed50_base_id + CASE WHEN f.n <= 40 THEN f.n + 1 ELSE 1 + MOD(f.n * 7, 29) END
ON DUPLICATE KEY UPDATE id = post_comments.id;

INSERT INTO post_likes (post_id, user_id, created_at)
SELECT p.id, f.seeker_id, DATE_ADD(p.created_at, INTERVAL (3 + MOD(f.n, 20)) HOUR)
FROM seed50_rows AS f
JOIN posts AS p ON p.id = @seed50_base_id + CASE WHEN f.n <= 36 THEN f.n + 4 ELSE 1 + MOD(f.n * 7, 35) END
ON DUPLICATE KEY UPDATE post_id = post_likes.post_id;

INSERT INTO report (id, reporter_id, target_type, target_id, reason, status, created_at)
SELECT f.entity_id, CASE WHEN MOD(f.n, 5) = 2 THEN f.recruiter_id ELSE f.seeker_id END,
       ELT(1 + MOD(f.n, 5), 'POST', 'JOB', 'COMMENT', 'REVIEW', 'USER'),
       CASE WHEN MOD(f.n, 5) = 4 THEN f.recruiter_id ELSE CAST(f.entity_id AS CHAR) END,
       CASE WHEN MOD(f.n, 10) = 0 THEN 'Bài viết đề nghị đăng ảnh phiếu có tên và số điện thoại của người khác.'
            ELSE ELT(1 + MOD(f.n, 5), 'Mình thấy bài này giống một bài đã đăng trước đó, nhờ kiểm tra có bị đăng lặp không.',
                     CONCAT('Nhờ kiểm tra tin của ', f.company, '. Mình chưa rõ mức trả ghi trong tin tính theo giờ hay theo ca.'),
                     'Mình thấy bình luận có thể gây hiểu nhầm, nhờ quản lý xem cả đoạn thảo luận giúp.',
                     'Mình muốn kiểm tra xem đánh giá này có đúng là về ca mình đã làm hay không.',
                     'Mình thấy tên hiển thị khá giống một tài khoản khác và muốn nhờ xác minh.') END,
       CASE WHEN MOD(f.n, 10) = 0 THEN 'RESOLVED' ELSE 'REJECTED' END,
       DATE_ADD(TIMESTAMP(DATE_SUB(@seed50_today, INTERVAL (1 + MOD(f.n, 3)) DAY), '06:30:00'),
                INTERVAL MOD(f.n * 19, 420) MINUTE)
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = report.id;

INSERT INTO moderation_rules (id, rule_name, rule_scope, pattern, confidence_threshold, moderation_action, is_active,
                              created_at, updated_at)
SELECT f.entity_id,
       CONCAT(ELT(1 + MOD(f.n - 1, 5), 'Yêu cầu đặt cọc', 'Chia sẻ thông tin riêng tư', 'Ngôn từ xúc phạm',
                  'Quảng cáo lặp lại', 'Cam kết thu nhập thiếu căn cứ'), ' - ',
              ELT(1 + FLOOR((f.n - 1) / 5), 'phụ lục tuyển dụng', 'bài hỏi đáp', 'nội dung đính kèm',
                  'thảo luận công khai', 'báo cáo người dùng', 'ca ngắn hạn', 'nhóm công việc',
                  'bàn giao ca', 'trao đổi ứng viên', 'bài chia sẻ kinh nghiệm')),
       ELT(1 + MOD(FLOOR((f.n - 1) / 5), 5), 'JOB', 'POST', 'COMMENT', 'REVIEW', 'ALL'),
       ELT(1 + MOD(f.n - 1, 5), 'đặt cọc trước', 'số điện thoại riêng', 'lăng mạ', 'đăng lại quảng cáo', 'thu nhập đảm bảo'),
       75 + MOD(f.n, 20), ELT(1 + MOD(f.n - 1, 3), 'FLAG', 'PENDING_REVIEW', 'HIDE'), FALSE,
       DATE_SUB(@seed50_now, INTERVAL (50 + f.n) DAY), DATE_SUB(@seed50_now, INTERVAL 45 DAY)
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = moderation_rules.id;

INSERT INTO moderation_actions (id, moderator_id, report_id, content_type, target_id, action, reason,
                                previous_status, new_status, created_at)
SELECT f.entity_id, @seed50_manager_id, r.id, CAST(r.target_type AS CHAR), r.target_id,
       CASE WHEN r.status = 'RESOLVED' THEN 'HIDE'
            WHEN r.target_type = 'USER' THEN 'UNBLOCK'
            WHEN r.target_type IN ('COMMENT', 'REVIEW') THEN 'SHOW'
            ELSE 'APPROVE' END,
       CASE WHEN r.status = 'RESOLVED' THEN 'Ẩn bài và đề nghị tác giả che thông tin liên hệ trước khi đăng lại.'
            ELSE ELT(1 + MOD(f.n, 5), 'Đã đối chiếu. Hai bài viết có nội dung khác nhau.',
                     'Tin đã ghi rõ đơn vị trả lương trong thông tin ca làm.',
                     'Đã xem ngữ cảnh của bình luận. Giữ nội dung hiển thị.',
                     'Đánh giá khớp với ca đã hoàn thành. Giữ đánh giá hiển thị.',
                     'Đã xác minh đây là hai tài khoản khác nhau và gỡ hạn chế tạm thời.') END,
       CASE WHEN r.target_type = 'USER' THEN 'BLOCKED'
            WHEN r.target_type = 'POST' THEN 'PENDING_REVIEW'
            WHEN r.target_type = 'JOB' THEN 'PENDING' ELSE 'HIDDEN' END,
       CASE WHEN r.status = 'RESOLVED' THEN 'HIDDEN'
            WHEN r.target_type = 'USER' THEN 'ACTIVE'
            WHEN r.target_type = 'POST' THEN 'PASSED'
            WHEN r.target_type = 'JOB' THEN 'APPROVED' ELSE 'VISIBLE' END,
       DATE_ADD(r.created_at, INTERVAL (20 + MOD(f.n, 45)) MINUTE)
FROM seed50_rows AS f JOIN report AS r ON r.id = f.entity_id
ON DUPLICATE KEY UPDATE id = moderation_actions.id;

-- Thông báo đã gửi và các sự kiện vận hành trong lịch sử.
INSERT INTO notification (id, user_id, notification_type, title, content, is_read, created_at)
SELECT f.entity_id, app.jobseeker_id, 'SHIFT_COMPLETED', 'Xác nhận hoàn thành ca làm việc',
       CONCAT('Ca ', LOWER(j.title), ' ngày ', DATE_FORMAT(f.application_shift_date, '%d/%m/%Y'),
              ' đã được nhà tuyển dụng xác nhận hoàn thành.'),
       MOD(f.n, 3) <> 0, app.completed_at
FROM seed50_rows AS f
JOIN applications AS app ON app.id = f.entity_id
JOIN jobs AS j ON j.id = app.job_id
ON DUPLICATE KEY UPDATE id = notification.id;

INSERT INTO notification_outbox (id, event_key, event_type, recipient_user_id, application_id, payload,
                                 delivery_status, attempt_count, delivered_at, created_at)
SELECT f.entity_id, CONCAT('APP_STATUS:', app.id, ':COMPLETED'), 'APPLICATION_COMPLETED',
       app.jobseeker_id, app.id,
       JSON_OBJECT('applicationId', app.id, 'jobId', app.job_id, 'jobTimeSlotId', app.job_time_slot_id,
                   'newStatus', 'COMPLETED', 'completedAtUtc', DATE_FORMAT(app.completed_at, '%Y-%m-%dT%H:%i:%sZ')),
       'SENT', 1, DATE_ADD(app.completed_at, INTERVAL 1 MINUTE), app.completed_at
FROM seed50_rows AS f JOIN applications AS app ON app.id = f.entity_id
ON DUPLICATE KEY UPDATE id = notification_outbox.id;

INSERT INTO system_logs (id, actor_user_id, actor_display_name, event_type, category, level, message,
                         source, trace_id, duration_milliseconds, details_json, created_at)
SELECT f.entity_id,
       CASE MOD(f.n, 5) WHEN 0 THEN NULL WHEN 1 THEN f.seeker_id WHEN 2 THEN f.recruiter_id
            WHEN 3 THEN app_job.recruiter_id ELSE @seed50_manager_id END,
       CASE MOD(f.n, 5) WHEN 0 THEN 'PayOS Webhook' WHEN 1 THEN f.seeker_name WHEN 2 THEN f.recruiter_name
            WHEN 3 THEN recruiter_user.full_name ELSE 'Trần Quốc Đạt' END,
       ELT(1 + MOD(f.n, 5), 'PAYMENT_WEBHOOK_PROCESSED', 'AUTH_LOGIN_SUCCEEDED', 'JOB_CREATED',
           'SHIFT_COMPLETED', 'REPORT_REVIEWED'),
       ELT(1 + MOD(f.n, 5), 'SYSTEM', 'AUTHENTICATION', 'DATA_CHANGE', 'DATA_CHANGE', 'DATA_CHANGE'),
       'INFORMATION',
       ELT(1 + MOD(f.n, 5), CONCAT('Đã ghi nhận thanh toán gói đăng tin của ', f.company, '.'),
           CONCAT(f.seeker_name, ' đăng nhập vào CampusJob.'), CONCAT('Đã đăng tin ', LOWER(j.title), '.'),
           CONCAT('Nhà tuyển dụng xác nhận ca làm của ', f.seeker_name, '.'), 'Đã xem xét báo cáo từ cộng đồng.'),
       ELT(1 + MOD(f.n, 5), 'PayOSWebhook', 'Authentication', 'RecruiterJobs', 'Applications', 'Moderation'),
       CONCAT('seed50-trace-', LPAD(f.n, 4, '0')), 25 + MOD(f.n * 31, 480),
       CASE MOD(f.n, 5) WHEN 0 THEN JSON_OBJECT('orderCode', p.order_code)
            WHEN 1 THEN JSON_OBJECT('clientType', 'WEB')
            WHEN 2 THEN JSON_OBJECT('jobId', j.id)
            WHEN 3 THEN JSON_OBJECT('applicationId', app.id)
            ELSE JSON_OBJECT('reportId', r.id) END,
       CASE MOD(f.n, 5) WHEN 0 THEN DATE_ADD(p.purchased_at, INTERVAL 1 MINUTE)
            WHEN 1 THEN DATE_SUB(@seed50_now, INTERVAL MOD(f.n, 48) HOUR)
            WHEN 2 THEN j.created_at WHEN 3 THEN app.completed_at ELSE m.created_at END
FROM seed50_rows AS f
JOIN jobs AS j ON j.id = f.entity_id
JOIN applications AS app ON app.id = f.entity_id
JOIN jobs AS app_job ON app_job.id = app.job_id
JOIN users AS recruiter_user ON recruiter_user.id = app_job.recruiter_id
JOIN recruiter_package_purchase AS p ON p.id = f.entity_id
JOIN report AS r ON r.id = f.entity_id
JOIN moderation_actions AS m ON m.report_id = r.id AND m.id = f.entity_id
ON DUPLICATE KEY UPDATE id = system_logs.id;

INSERT INTO backup_records (id, backup_name, status, created_at, requested_by_user_id, reason, started_at,
                            completed_at, storage_key, size_bytes, sha256, attempt_count)
SELECT f.entity_id, CONCAT('campusjob-demo-', DATE_FORMAT(DATE_SUB(@seed50_today, INTERVAL (7 + f.n) DAY), '%Y%m%d')),
       'COMPLETED', DATE_SUB(@seed50_now, INTERVAL (7 + f.n) DAY), @seed50_admin_id,
       ELT(1 + MOD(f.n - 1, 4), 'Bản sao trước đợt cập nhật hệ thống', 'Lưu lại dữ liệu sau khi kết thúc kỳ tuyển dụng',
           'Sao lưu định kỳ để đối chiếu số liệu', 'Sao lưu trước khi kiểm tra dữ liệu trên môi trường thử nghiệm'),
       DATE_ADD(DATE_SUB(@seed50_now, INTERVAL (7 + f.n) DAY), INTERVAL 1 MINUTE),
       DATE_ADD(DATE_SUB(@seed50_now, INTERVAL (7 + f.n) DAY), INTERVAL (2 + MOD(f.n, 8)) MINUTE),
       CONCAT('seed50/fixtures/campusjob-demo-', LPAD(f.n, 2, '0'), '.sql.gz'),
       1800000 + f.n * 20813, SHA2(CONCAT('campusjob-seed50-backup-', f.n), 256), 1
FROM seed50_rows AS f
ON DUPLICATE KEY UPDATE id = backup_records.id;

INSERT INTO restore_history (id, backup_id, status, requested_by_user_id, reason, requested_at, started_at,
                             completed_at, target_database, error_message)
SELECT f.entity_id, b.id, CASE WHEN MOD(f.n, 8) = 0 THEN 'FAILED' ELSE 'COMPLETED' END, @seed50_admin_id,
       ELT(1 + MOD(f.n - 1, 3), 'Đối chiếu số lượng hồ sơ sau khi khôi phục thử',
           'Kiểm tra bản sao trước ngày bảo trì', 'Diễn tập khôi phục vào database kiểm thử'),
       DATE_ADD(b.completed_at, INTERVAL 1 DAY), DATE_ADD(b.completed_at, INTERVAL 1442 MINUTE),
       DATE_ADD(b.completed_at, INTERVAL (1445 + MOD(f.n, 6)) MINUTE),
       CONCAT('campusjob_restore_demo_', LPAD(f.n, 2, '0')),
       CASE WHEN MOD(f.n, 8) = 0 THEN 'Không khớp mã kiểm tra của tệp sao lưu.' END
FROM seed50_rows AS f JOIN backup_records AS b ON b.id = f.entity_id
ON DUPLICATE KEY UPDATE id = restore_history.id;

-- Mỗi dòng thống kê là một ngày đã kết thúc theo giờ Việt Nam.
INSERT INTO daily_analytics_snapshots (stats_date, jobs_created, reports_created, calculated_at_utc)
SELECT d.stats_date,
       (SELECT COUNT(*) FROM jobs AS j WHERE j.created_at >= d.start_utc AND j.created_at < d.end_utc),
       (SELECT COUNT(*) FROM report AS r WHERE r.created_at >= d.start_utc AND r.created_at < d.end_utc),
       @seed50_now
FROM (
    SELECT DATE_SUB(@seed50_today, INTERVAL n DAY) AS stats_date,
           TIMESTAMP(DATE_SUB(@seed50_today, INTERVAL (n + 1) DAY), '17:00:00') AS start_utc,
           TIMESTAMP(DATE_SUB(@seed50_today, INTERVAL n DAY), '17:00:00') AS end_utc
    FROM seed50_rows
) AS d
ON DUPLICATE KEY UPDATE stats_date = daily_analytics_snapshots.stats_date;

COMMIT;

DROP TEMPORARY TABLE seed50_rows, seed50_people, seed50_positions, seed50_areas;
SET SESSION time_zone = @seed50_saved_time_zone;
