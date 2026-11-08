-- Five editorial community posts for the local CampusJob database.
-- Idempotent: existing posts and user accounts are preserved.
SET NAMES utf8mb4;
SET time_zone = '+00:00';
START TRANSACTION;
SET @author = (SELECT u.id FROM users u JOIN roles r ON r.id=u.role_id WHERE r.name='ADMIN' AND u.account_status='ACTIVE' ORDER BY u.id LIMIT 1);
INSERT INTO posts (user_id, content, type, is_hidden, created_at)
SELECT @author, seed.content, seed.type, 0, UTC_TIMESTAMP()
FROM (
 SELECT 'Chuẩn bị gì cho buổi phỏng vấn việc làm thêm?\n\nTrước buổi hẹn, hãy đọc kỹ mô tả công việc, tìm hiểu địa điểm và chuẩn bị phần giới thiệu ngắn về bản thân. Ghi rõ những khung giờ có thể làm để trao đổi lịch ngay từ đầu.\n\nBạn có thể hỏi thêm về công việc trong ca, người hướng dẫn, cách ghi nhận giờ làm và thời điểm nhận lương. Mang theo CV gọn một trang và đến sớm khoảng 10 phút để có thời gian ổn định.\n\nBạn thường chuẩn bị điều gì trước mỗi buổi phỏng vấn?' AS content, 'TIP' AS type
 UNION ALL SELECT 'Sắp xếp lịch học và lịch làm để tránh trùng ca\n\nMột cách dễ bắt đầu là ghi lịch học cố định trước, sau đó thêm thời gian di chuyển, tự học và nghỉ ngơi. Chỉ đăng ký ca trong những khoảng còn phù hợp, thay vì lấp kín toàn bộ thời gian trống.\n\nKhi sắp có tuần thi hoặc lịch học thay đổi, hãy báo sớm cho người phụ trách và xác nhận lại ca đã nhận. Theo dõi lịch theo tuần giúp bạn chủ động hơn và tránh nhận hai công việc cùng thời điểm.\n\nHãy chia sẻ cách bạn quản lý lịch làm thêm nhé!', 'EXPERIENCE'
 UNION ALL SELECT 'Nhận diện tin tuyển dụng có dấu hiệu đáng ngờ\n\nHãy kiểm tra kỹ những tin hứa hẹn thu nhập rất cao nhưng không mô tả rõ công việc, yêu cầu chuyển tiền trước khi nhận việc hoặc thúc ép cung cấp mã OTP. Không chia sẻ mật khẩu, mã xác thực hay quyền truy cập tài khoản cá nhân.\n\nTìm hiểu thông tin đơn vị tuyển dụng qua kênh chính thức và lưu lại nội dung trao đổi. Nếu gặp tin có dấu hiệu bất thường trên CampusJob, bạn có thể dùng chức năng báo cáo để đội ngũ quản lý xem xét.\n\nCùng giữ cộng đồng tìm việc an toàn và minh bạch.', 'WARNING'
 UNION ALL SELECT 'CV một trang cho sinh viên chưa có nhiều kinh nghiệm\n\nBạn chưa từng làm thêm vẫn có thể trình bày điểm mạnh bằng dự án môn học, hoạt động câu lạc bộ hoặc nhiệm vụ tình nguyện đã tham gia. Với mỗi hoạt động, nêu rõ phần việc của bạn và kết quả cụ thể nếu có.\n\nGiữ thông tin liên hệ dễ đọc, kiểm tra lỗi chính tả và chỉ liệt kê kỹ năng phù hợp với vị trí ứng tuyển. Một CV ngắn gọn, trung thực sẽ giúp nhà tuyển dụng hiểu bạn nhanh hơn.\n\nBạn đang muốn cải thiện phần nào trong CV của mình?', 'TIP'
 UNION ALL SELECT 'Ngày đầu đi làm: những thông tin nên hỏi người hướng dẫn\n\nTrong ca đầu tiên, hãy xác nhận người phụ trách trực tiếp, các nhiệm vụ cần ưu tiên và cách bàn giao khi kết thúc ca. Nếu công việc có thiết bị hoặc quy trình mới, nên nhờ hướng dẫn trước khi tự thực hiện.\n\nGhi lại những điều chưa rõ để hỏi vào lúc phù hợp. Khi gặp tình huống vượt khả năng xử lý, chủ động báo người phụ trách thay vì tự đoán. Thái độ đúng giờ, lắng nghe và sẵn sàng học hỏi sẽ giúp bạn bắt nhịp công việc tốt hơn.\n\nĐiều gì khiến bạn nhớ nhất về ngày đầu đi làm?', 'EXPERIENCE'
) seed
WHERE @author IS NOT NULL AND NOT EXISTS (SELECT 1 FROM posts p WHERE p.content=seed.content);
SELECT ROW_COUNT() AS inserted_posts;
COMMIT;
SELECT id, SUBSTRING_INDEX(content, CHAR(10), 1) AS title, type, is_hidden FROM posts WHERE user_id=@author ORDER BY id DESC LIMIT 5;
