-- ============================================================================
-- CAMPUSJOB (CJS) — BỘ DỮ LIỆU SEED KIỂM THỬ TOÀN DIỆN (MySQL 8.0+)
-- Database: campusjob
-- Character Set: utf8mb4
-- Nạp dữ liệu mẫu cho các chức năng chính sau khi chạy migration EF Core.
-- Lưu ý an toàn: Sử dụng dải ID 200+ và prefix 'usr-*' để KHÔNG BAO GIỜ xung đột
--               với dữ liệu thật hoặc tài khoản cá nhân của bạn hiện có trong DB!
--
-- MẬT KHẨU TẤT CẢ TÀI KHOẢN TEST: Password@123
-- ============================================================================

USE `campusjob`;

SET NAMES utf8mb4;
SET time_zone = '+07:00';
SET FOREIGN_KEY_CHECKS = 0;
SET SQL_SAFE_UPDATES = 0;

-- ----------------------------------------------------------------------------
-- 0. TỰ ĐỘNG DỌN SẠCH DỮ LIỆU CÁC BẢNG TRƯỚC KHI NẠP LẠI (Giữ __EFMigrationsHistory)
-- ----------------------------------------------------------------------------
TRUNCATE TABLE `restore_history`;
TRUNCATE TABLE `backup_records`;
TRUNCATE TABLE `system_logs`;
TRUNCATE TABLE `moderation_actions`;
TRUNCATE TABLE `moderation_rules`;
TRUNCATE TABLE `notification_outbox`;
TRUNCATE TABLE `notification`;
TRUNCATE TABLE `daily_analytics_snapshots`;
TRUNCATE TABLE `report`;
TRUNCATE TABLE `post_likes`;
TRUNCATE TABLE `post_comments`;
TRUNCATE TABLE `posts`;
TRUNCATE TABLE `review`;
TRUNCATE TABLE `application_criteria_results`;
TRUNCATE TABLE `ai_screening_tasks`;
TRUNCATE TABLE `saved_job`;
TRUNCATE TABLE `application_status_history`;
TRUNCATE TABLE `applications`;
TRUNCATE TABLE `job_candidate_criteria`;
TRUNCATE TABLE `job_recurring_shifts`;
TRUNCATE TABLE `job_time_slots`;
TRUNCATE TABLE `jobs`;
TRUNCATE TABLE `recruiter_quota_ledger`;
TRUNCATE TABLE `payment_events`;
TRUNCATE TABLE `recruiter_package_purchase`;
TRUNCATE TABLE `recruiter_quotas`;
TRUNCATE TABLE `package`;
TRUNCATE TABLE `jobseeker_specific_busy_dates`;
TRUNCATE TABLE `jobseeker_busy_slots`;
TRUNCATE TABLE `jobseeker_schedules`;
TRUNCATE TABLE `time_slots`;
TRUNCATE TABLE `jobseeker_preferred_categories`;
TRUNCATE TABLE `jobseeker_preferences`;
TRUNCATE TABLE `work_experience_evidence_cleanup`;
TRUNCATE TABLE `jobseeker_work_experience_evidence`;
TRUNCATE TABLE `jobseeker_work_experiences`;
TRUNCATE TABLE `jobseeker_portfolio_media`;
TRUNCATE TABLE `jobseeker_cv`;
TRUNCATE TABLE `jobseeker_skills`;
TRUNCATE TABLE `jobseeker`;
TRUNCATE TABLE `recruiter`;
TRUNCATE TABLE `skills`;
TRUNCATE TABLE `categories`;
TRUNCATE TABLE `users`;
TRUNCATE TABLE `roles`;

-- ----------------------------------------------------------------------------
-- 1. ROLES (4 Quyền chuẩn hệ thống)
-- ----------------------------------------------------------------------------
INSERT IGNORE INTO `roles` (`id`, `name`) VALUES
(1, 'ADMIN'),
(2, 'MANAGER'),
(3, 'JOBSEEKER'),
(4, 'RECRUITER'),
(6, 'STAFF');

-- ----------------------------------------------------------------------------
-- 2. CATEGORIES (8 Ngành nghề việc làm part-time)
-- ----------------------------------------------------------------------------
INSERT INTO `categories` (`id`, `name`, `description`) VALUES
(1, 'F&B - Nhà hàng & Quán cà phê', 'Phục vụ, pha chế, thu ngân và phụ bếp tại các quán cà phê, chuỗi đồ uống, nhà hàng ẩm thực.'),
(2, 'Gia sư & Dạy kèm', 'Dạy kèm các môn văn hóa phổ thông, ngoại ngữ và kỹ năng tin học cho học sinh, sinh viên.'),
(3, 'Bán hàng & Thu ngân', 'Tư vấn bán lẻ, sắp xếp quầy kệ và thu ngân tại siêu thị mini, cửa hàng tiện lợi, shop thời trang.'),
(4, 'Lễ tân & Sự kiện', 'Hỗ trợ check-in sự kiện, PG/PB quảng bá hình ảnh, điều phối khán giả tại hội chợ và rạp phim.'),
(5, 'Văn phòng & Nhập liệu', 'Hỗ trợ hành chính, nhập dữ liệu chứng từ số hóa, trực tổng đài và chăm sóc khách hàng.'),
(6, 'Giao hàng & Logistics', 'Giao nhận bưu kiện chặng cuối, phân loại hàng hóa kho bãi, đóng gói đơn hàng thương mại điện tử.'),
(7, 'Marketing & Sáng tạo nội dung', 'Viết bài fanpage, seeding diễn đàn, quay dựng video ngắn TikTok/Reels và hỗ trợ truyền thông.'),
(8, 'Thiết kế đồ họa & Media', 'Thiết kế banner, poster sự kiện qua Canva/Photoshop, chụp ảnh sản phẩm và chỉnh sửa media cơ bản.')
AS `new_row`
ON DUPLICATE KEY UPDATE `name` = `new_row`.`name`, `description` = `new_row`.`description`;

-- ----------------------------------------------------------------------------
-- 3. SKILLS (18 Kỹ năng sinh viên)
-- ----------------------------------------------------------------------------
INSERT INTO `skills` (`id`, `name`, `description`) VALUES
(1, 'Pha chế Barista / Bartender', 'Kỹ năng pha chế cà phê máy, trà sữa, thức uống đá xay và kiểm soát nguyên vật liệu.'),
(2, 'Giao tiếp & Tư vấn khách hàng', 'Khả năng lắng nghe, giải thích sản phẩm và xử lý khiếu nại với thái độ chuyên nghiệp.'),
(3, 'Tiếng Anh giao tiếp', 'Giao tiếp tiếng Anh tự tin trong môi trường dịch vụ và tiếp đón khách quốc tế.'),
(4, 'Tin học văn phòng & Excel', 'Thành thạo MS Word, Excel, Google Docs, gõ phím nhanh và xử lý số liệu chính xác.'),
(5, 'Quản lý thời gian & Làm việc nhóm', 'Lập kế hoạch làm việc, đúng giờ ca trực và phối hợp ăn ý với các thành viên trong nhóm.'),
(6, 'Kỹ năng thu ngân & Máy POS', 'Sử dụng phần mềm bán hàng, quét mã vạch, thanh toán thẻ, kiểm soát tiền mặt chính xác.'),
(7, 'Gia sư Toán & Khoa học', 'Nắm vững kiến thức toán cấp 1-2-3, phương pháp truyền đạt dễ hiểu, kiên nhẫn với học sinh.'),
(8, 'Gia sư Tiếng Anh (IELTS/TOEIC)', 'Phát âm chuẩn, ngữ pháp vững vàng, có kinh nghiệm luyện đề thi chứng chỉ tiếng Anh.'),
(9, 'Chụp ảnh & Quay video điện thoại', 'Căn góc máy, bắt khoảnh khắc, quay video ngắn phù hợp xu hướng mạng xã hội.'),
(10, 'Viết bài & Sáng tạo nội dung', 'Kỹ năng hành văn thu hút, nắm bắt xu hướng giới trẻ, viết caption và kịch bản video ngắn.'),
(11, 'Tư vấn bán hàng thời trang', 'Gu thẩm mỹ tốt, tư vấn phối đồ và hướng dẫn chọn size trang phục cho khách hàng.'),
(12, 'Chăm sóc khách hàng & Trực chat', 'Phản hồi tin nhắn nhanh nhẹn, giọng văn lịch sự, giải quyết thắc mắc đơn hàng online.'),
(13, 'Điều phối & Hoạt náo sự kiện', 'Năng lượng tích cực, kỹ năng dẫn dắt đám đông, hỗ trợ vận hành sân khấu sự kiện.'),
(14, 'Thiết kế đồ họa Canva / Photoshop', 'Sử dụng công cụ thiết kế cơ bản để tạo ấn phẩm truyền thông, story, banner trực tuyến.'),
(15, 'Lái xe an toàn & Định vị bản đồ', 'Thành thạo đường phố, sử dụng GPS/Google Maps, lái xe máy cẩn thận và đúng luật.'),
(16, 'Setup bàn tiệc & Phục vụ chu đáo', 'Bày trí bàn ăn theo tiêu chuẩn nhà hàng, bưng bê khéo léo, hỗ trợ khách dùng bữa.'),
(17, 'Sắp xếp hàng hóa & Kiểm kê kho', 'Phân loại hàng hóa logic, đóng gói cẩn thận, hỗ trợ kiểm đếm tồn kho định kỳ.'),
(18, 'Xử lý tình huống linh hoạt', 'Giữ bình tĩnh khi phát sinh sự cố, báo cáo quản lý kịp thời và đưa ra giải pháp thay thế.')
AS `new_row`
ON DUPLICATE KEY UPDATE `name` = `new_row`.`name`, `description` = `new_row`.`description`;

-- ----------------------------------------------------------------------------
-- 4. TIME_SLOTS (Khung giờ chuẩn & Lưới 24h hỗ trợ cả ca ngày và ca đêm)
-- ----------------------------------------------------------------------------
INSERT INTO `time_slots` (`id`, `start_time`, `end_time`) VALUES
(1, '07:00:00', '11:00:00'),
(2, '11:00:00', '15:00:00'),
(3, '15:00:00', '19:00:00'),
(4, '18:00:00', '22:00:00'),
(5, '19:00:00', '23:00:00'),
(6, '08:00:00', '17:00:00'),
(7, '12:00:00', '13:00:00'),
(8, '13:00:00', '14:00:00'),
(9, '14:00:00', '15:00:00'),
(10, '15:00:00', '16:00:00'),
(11, '16:00:00', '17:00:00'),
(12, '17:00:00', '18:00:00'),
(13, '18:00:00', '19:00:00'),
(14, '19:00:00', '20:00:00'),
(15, '20:00:00', '21:00:00'),
(16, '21:00:00', '22:00:00'),
(17, '22:00:00', '23:00:00'),
(19, '00:00:00', '01:00:00'),
(20, '01:00:00', '02:00:00'),
(21, '02:00:00', '03:00:00'),
(22, '03:00:00', '04:00:00'),
(23, '04:00:00', '05:00:00'),
(24, '05:00:00', '06:00:00'),
(25, '06:00:00', '07:00:00'),
(26, '07:00:00', '08:00:00'),
(27, '08:00:00', '09:00:00'),
(28, '09:00:00', '10:00:00'),
(29, '10:00:00', '11:00:00'),
(30, '11:00:00', '12:00:00'),
(31, '23:00:00', '24:00:00')
AS `new_row`
ON DUPLICATE KEY UPDATE `start_time` = `new_row`.`start_time`, `end_time` = `new_row`.`end_time`;

-- ----------------------------------------------------------------------------
-- 5. PACKAGE (Các gói đăng tin của Nhà tuyển dụng)
-- ----------------------------------------------------------------------------
INSERT INTO `package` (`id`, `name`, `price`, `normal_post_limit`, `urgent_post_limit`, `duration_days`, `is_active`, `description`) VALUES
(1, 'Gói Trải Nghiệm Khởi Đầu', 50000.00, 3, 0, 30, 1, 'Phù hợp quán nhỏ trải nghiệm đăng 3 tin thường trong 30 ngày.'),
(2, 'Gói Tiêu Chuẩn Tuyển Dụng', 150000.00, 10, 2, 30, 1, 'Gói phổ biến nhất: 10 tin thường + 2 tin tuyển gấp gắn huy hiệu nổi bật.'),
(3, 'Gói Tuyển Gấp Thần Tốc VIP', 300000.00, 20, 5, 30, 1, 'Ưu tiên hiển thị đầu trang với 5 tin khẩn cấp và 20 tin thường.'),
(4, 'Gói Doanh Nghiệp Mở Rộng', 800000.00, 60, 15, 60, 1, 'Dành cho chuỗi cửa hàng tuyển số lượng lớn sinh viên liên tục trong 2 tháng.'),
(5, 'Gói Khuyến Mãi Ngừng Bán', 10000.00, 1, 0, 7, 0, 'Gói khuyến mại cũ đã ngừng kinh doanh (dùng test kiểm tra bộ lọc active).')
AS `new_row`
ON DUPLICATE KEY UPDATE `name` = `new_row`.`name`, `price` = `new_row`.`price`, `is_active` = `new_row`.`is_active`;

-- ----------------------------------------------------------------------------
-- 6. USERS (15 Tài khoản kiểm thử cho 4 Role + Edge Cases)
-- BCrypt Hash: $2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO => Password@123
-- ----------------------------------------------------------------------------
INSERT INTO `users` (`id`, `username`, `email`, `google_subject`, `password_hash`, `full_name`, `date_of_birth`, `phone_number`, `gender`, `avatar_url`, `account_status`, `email_verified_at`, `phone_verified_at`, `role_id`, `created_at`, `updated_at`) VALUES
('usr-admin-01', 'admin.campusjob', 'admin@campusjob.vn', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Ban Quản Trị Hệ Thống', '1990-01-01', '0900000001', 'MALE', 'https://images.unsplash.com/photo-1534528741775-53994a69daeb', 'ACTIVE', NOW(), NOW(), 1, NOW(), NOW()),
('usr-staff-01', 'moderator.hieu', 'moderator@campusjob.vn', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Nguyễn Minh Hiếu (Kiểm Duyệt Viên)', '1998-05-12', '0900000002', 'MALE', 'https://images.unsplash.com/photo-1507003211169-0a1dd7228f2d', 'ACTIVE', NOW(), NOW(), 2, NOW(), NOW()),
('usr-rec-01', 'recruiter.coffeehouse', 'hr@thecoffeehouse.vn', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'The Coffee House Tuyển Dụng', '1992-04-15', '0901234501', 'MALE', 'https://images.unsplash.com/photo-1501339847302-ac426a4a7cbb', 'ACTIVE', NOW(), NOW(), 4, NOW(), NOW()),
('usr-rec-02', 'recruiter.phuclong', 'careers@phuclong.com.vn', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Phúc Long Coffee & Tea', '1991-08-20', '0901234502', 'FEMALE', 'https://images.unsplash.com/photo-1554118811-1e0d58224f24', 'ACTIVE', NOW(), NOW(), 4, NOW(), NOW()),
('usr-rec-03', 'recruiter.banhmicoba', 'banhmicoba@gmail.com', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Bánh Mì Chảo Cô Ba (Cửa hàng)', '1988-12-10', '0901234503', 'FEMALE', 'https://images.unsplash.com/photo-1555396273-367ea4eb4db5', 'ACTIVE', NOW(), NOW(), 4, NOW(), NOW()),
('usr-rec-04', 'recruiter.giasukhoitri', 'khoitri.edu@gmail.com', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Thầy Nguyễn Văn Khởi (Gia sư)', '1985-07-22', '0901234504', 'MALE', 'https://images.unsplash.com/photo-1500648767791-00dcc994a43e', 'ACTIVE', NOW(), NOW(), 4, NOW(), NOW()),
('usr-rec-05', 'recruiter.fashion20s', 'shop20s.fashion@gmail.com', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Tiệm Thời Trang 20s (Hết Quota)', '1995-11-03', '0901234505', 'FEMALE', 'https://images.unsplash.com/photo-1494790108377-be9c29b29330', 'ACTIVE', NOW(), NOW(), 4, NOW(), NOW()),
('usr-rec-06', 'recruiter.blocked', 'spammer.recruiter@gmail.com', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Đơn Vị Vi Phạm (Bị Khóa)', '1990-09-09', '0901234506', 'OTHER', NULL, 'BLOCKED', NOW(), NOW(), 4, NOW(), NOW()),
('usr-sv-01', 'seeker.khanh', 'duykhanh.student@gmail.com', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Bùi Duy Khánh', '2004-03-15', '0981234501', 'MALE', 'https://images.unsplash.com/photo-1535713875002-d1d0cf377fde', 'ACTIVE', NOW(), NOW(), 3, NOW(), NOW()),
('usr-sv-02', 'seeker.hieu', 'minhhieu.student@gmail.com', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Nguyễn Minh Hiếu', '2004-07-20', '0981234502', 'MALE', 'https://images.unsplash.com/photo-1570295999919-56ceb5ecca61', 'ACTIVE', NOW(), NOW(), 3, NOW(), NOW()),
('usr-sv-03', 'seeker.cuong', 'vancuong.student@gmail.com', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Trần Văn Cường', '2003-10-12', '0981234503', 'MALE', 'https://images.unsplash.com/photo-1527980965255-d3b416303d12', 'ACTIVE', NOW(), NOW(), 3, NOW(), NOW()),
('usr-sv-04', 'seeker.hoang', 'huyhoang.student@gmail.com', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Nguyễn Huy Hoàng', '2004-12-05', '0981234504', 'MALE', 'https://images.unsplash.com/photo-1580489944761-15a19d654956', 'ACTIVE', NOW(), NOW(), 3, NOW(), NOW()),
('usr-sv-05', 'seeker.trang', 'thutrang.student@gmail.com', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Phạm Thu Trang', '2004-09-18', '0981234505', 'FEMALE', 'https://images.unsplash.com/photo-1438761681033-6461ffad8d80', 'ACTIVE', NOW(), NOW(), 3, NOW(), NOW()),
('usr-sv-06', 'seeker.unverified', 'unverified.ghost@gmail.com', NULL, '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO', 'Tài Khoản Ảo Chưa Xác Thực', '2005-01-01', '0981234506', 'OTHER', NULL, 'PENDING_VERIFICATION', NULL, NULL, 3, DATE_SUB(NOW(), INTERVAL 3 DAY), DATE_SUB(NOW(), INTERVAL 3 DAY)),
('usr-sv-07', 'seeker.google', 'google.user@gmail.com', 'google-oauth2|10987654321', NULL, 'Lê Hoàng Nam (Google Auth)', '2004-06-25', '0981234507', 'MALE', 'https://images.unsplash.com/photo-1628157582853-a796fa650a6a', 'ACTIVE', NOW(), NOW(), 3, NOW(), NOW())
AS `new_row`
ON DUPLICATE KEY UPDATE `username` = `new_row`.`username`, `password_hash` = `new_row`.`password_hash`, `account_status` = `new_row`.`account_status`, `email_verified_at` = `new_row`.`email_verified_at`;

-- ----------------------------------------------------------------------------
-- 7. RECRUITER (Hồ sơ Nhà tuyển dụng — Point GIS Hà Nội)
-- ----------------------------------------------------------------------------
INSERT INTO `recruiter` (`id`, `company_name`, `company_address`, `location`, `description`, `logo_url`, `website_url`, `is_verified`, `citizen_id_hash`, `citizen_id_masked`, `citizen_id_encrypted`, `verified_full_name`, `cccd_expiry_date`, `face_match_score`, `verified_at`, `privacy_consent_at`) VALUES
('usr-rec-01', 'The Coffee House Hà Nội', 'Số 241 Xuân Thủy, Phường Dịch Vọng Hậu, Quận Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0368 105.7832)', 4326), 'Chuỗi cà phê trải nghiệm hàng đầu với môi trường làm việc năng động, linh hoạt cho sinh viên.', 'https://images.unsplash.com/photo-1501339847302-ac426a4a7cbb', 'https://thecoffeehouse.com', 1, 'hash_rec_01', '079***001', 'enc_001', 'Nguyễn Văn Thịnh', '2030-12-31', 96.50, NOW(), NOW()),
('usr-rec-02', 'Phúc Long Tea & Coffee Chùa Bộc', 'Số 82 Chùa Bộc, Phường Quang Trung, Quận Đống Đa, Hà Nội', ST_GeomFromText('POINT(21.0185 105.8272)', 4326), 'Thương hiệu trà và cà phê đậm vị Việt, hỗ trợ đăng ký ca làm linh hoạt theo lịch học.', 'https://images.unsplash.com/photo-1554118811-1e0d58224f24', 'https://phuclong.com.vn', 1, 'hash_rec_02', '079***002', 'enc_002', 'Trần Thị Thu Thảo', '2032-05-15', 98.20, NOW(), NOW()),
('usr-rec-03', 'Quán Bánh Mì Chảo Cô Ba', 'Số 15 Ngõ 130 Xuân Thủy, Dịch Vọng Hậu, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0381 105.7925)', 4326), 'Quán ăn phục vụ sinh viên khu vực Cầu Giấy, tuyển nhân viên chạy bàn và phụ bếp buổi sáng/trưa.', 'https://images.unsplash.com/photo-1555396273-367ea4eb4db5', NULL, 1, 'hash_rec_03', '079***003', 'enc_003', 'Nguyễn Thị Ba', '2028-10-20', 94.00, NOW(), NOW()),
('usr-rec-04', 'Trung Tâm Gia Sư Khởi Trí', 'Số 120 Nguyễn Trãi, Thượng Đình, Thanh Xuân, Hà Nội', ST_GeomFromText('POINT(20.9982 105.8085)', 4326), 'Kết nối gia sư sinh viên giỏi từ ĐH Quốc Gia, ĐH Bách Khoa dạy kèm Toán, Lý, Hóa, Tiếng Anh.', 'https://images.unsplash.com/photo-1500648767791-00dcc994a43e', 'https://khoitri.edu.vn', 1, 'hash_rec_04', '079***004', 'enc_004', 'Nguyễn Văn Khởi', '2029-08-30', 97.00, NOW(), NOW()),
('usr-rec-05', 'Tiệm Thời Trang Nữ 20s', 'Số 45 Phố Huế, Hàng Bài, Hai Bà Trưng, Hà Nội', ST_GeomFromText('POINT(21.0112 105.8521)', 4326), 'Shop thời trang phong cách trẻ, cần tuyển nhân viên trực fanpage chốt đơn và bán hàng part-time.', 'https://images.unsplash.com/photo-1494790108377-be9c29b29330', NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL),
('usr-rec-06', 'Cửa Hàng Điện Tử FastTech (Vi phạm)', 'Số 10 Kim Mã, Giảng Võ, Ba Đình, Hà Nội', ST_GeomFromText('POINT(21.0355 105.8342)', 4326), 'Tài khoản giả mạo đăng tin thu phí ứng viên, đã bị hệ thống khóa.', NULL, NULL, 0, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL)
AS `new_row`
ON DUPLICATE KEY UPDATE `company_name` = `new_row`.`company_name`, `company_address` = `new_row`.`company_address`, `is_verified` = `new_row`.`is_verified`;

-- ----------------------------------------------------------------------------
-- 8. JOBSEEKER (Hồ sơ Sinh viên — Point GIS Hà Nội)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker` (`id`, `address`, `location`, `self_introduction`, `profile_visibility`, `published_at`) VALUES
('usr-sv-01', 'Ký túc xá ĐHQG, 144 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0375 105.7845)', 4326), 'Sinh viên năm 3 ĐH Công Nghệ - ĐHQGHN. Nhanh nhẹn, chăm chỉ, có kinh nghiệm 1 năm pha chế cà phê và phục vụ F&B.', 'PUBLIC', NOW()),
('usr-sv-02', 'Số 12 Chùa Bộc, Quang Trung, Đống Đa, Hà Nội', ST_GeomFromText('POINT(21.0201 105.8250)', 4326), 'Sinh viên năm 2 Học viện Ngân Hàng. Thích công việc văn phòng, nhập liệu chứng từ và gia sư môn Toán cấp 2.', 'PUBLIC', NOW()),
('usr-sv-03', 'Số 5 Lê Đức Thọ, Mỹ Đình 2, Nam Từ Liêm, Hà Nội', ST_GeomFromText('POINT(21.0255 105.7735)', 4326), 'Sinh viên ĐH Thương Mại. Có kỹ năng tư vấn bán hàng, sử dụng thành thạo máy POS thu ngân và trực page.', 'PUBLIC', NOW()),
('usr-sv-04', 'Số 20 Đội Cấn, Đội Cấn, Ba Đình, Hà Nội', ST_GeomFromText('POINT(21.0340 105.8310)', 4326), 'Sinh viên ĐH Ngoại Thương. Tiếng Anh giao tiếp lưu loát, năng động, thích hợp làm lễ tân, sự kiện và PG hội chợ.', 'PUBLIC', NOW()),
('usr-sv-05', 'Số 88 Trần Phú, Mộ Lao, Hà Đông, Hà Nội', ST_GeomFromText('POINT(20.9725 105.7780)', 4326), 'Sinh viên Học viện Bưu chính Viễn thông. Có gu thẩm mỹ, biết viết content, sử dụng Canva và chỉnh sửa video ngắn.', 'PUBLIC', NOW()),
('usr-sv-06', 'Cầu Giấy, Hà Nội (Chưa kích hoạt)', ST_GeomFromText('POINT(21.0360 105.7820)', 4326), 'Tài khoản đăng ký thử chưa xác thực email.', 'HIDDEN', NULL),
('usr-sv-07', 'Số 50 Nguyễn Trãi, Thanh Xuân, Hà Nội', ST_GeomFromText('POINT(20.9995 105.8060)', 4326), 'Sinh viên ĐH Khoa học Tự nhiên. Tìm việc part-time phụ kho, giao hàng hoặc trợ giảng buổi tối.', 'PUBLIC', NOW())
AS `new_row`
ON DUPLICATE KEY UPDATE `address` = `new_row`.`address`, `self_introduction` = `new_row`.`self_introduction`, `profile_visibility` = `new_row`.`profile_visibility`;

-- ----------------------------------------------------------------------------
-- 9. JOBSEEKER_SKILLS (proficiency_level: BEGINNER, INTERMEDIATE, ADVANCED)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_skills` (`jobseeker_id`, `skill_id`, `proficiency_level`) VALUES
('usr-sv-01', 1, 'ADVANCED'),
('usr-sv-01', 2, 'INTERMEDIATE'),
('usr-sv-01', 5, 'INTERMEDIATE'),
('usr-sv-01', 16, 'ADVANCED'),
('usr-sv-02', 4, 'ADVANCED'),
('usr-sv-02', 7, 'ADVANCED'),
('usr-sv-02', 8, 'INTERMEDIATE'),
('usr-sv-02', 5, 'INTERMEDIATE'),
('usr-sv-03', 2, 'ADVANCED'),
('usr-sv-03', 6, 'ADVANCED'),
('usr-sv-03', 11, 'INTERMEDIATE'),
('usr-sv-03', 12, 'INTERMEDIATE'),
('usr-sv-04', 2, 'ADVANCED'),
('usr-sv-04', 3, 'ADVANCED'),
('usr-sv-04', 13, 'ADVANCED'),
('usr-sv-04', 18, 'INTERMEDIATE'),
('usr-sv-05', 9, 'INTERMEDIATE'),
('usr-sv-05', 10, 'ADVANCED'),
('usr-sv-05', 14, 'ADVANCED'),
('usr-sv-07', 5, 'INTERMEDIATE'),
('usr-sv-07', 15, 'ADVANCED'),
('usr-sv-07', 17, 'INTERMEDIATE')
AS `new_row`
ON DUPLICATE KEY UPDATE `proficiency_level` = `new_row`.`proficiency_level`;

-- ----------------------------------------------------------------------------
-- 10. JOBSEEKER_CV
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_cv` (`id`, `jobseeker_id`, `file_url`, `original_file_name`, `uploaded_at`) VALUES
(201, 'usr-sv-01', '/sample_cv.pdf', 'CV_BuiDuyKhanh_Barista.pdf', NOW()),
(202, 'usr-sv-02', '/sample_cv.pdf', 'CV_NguyenMinhHieu_Admin.pdf', NOW()),
(203, 'usr-sv-03', '/sample_cv.pdf', 'CV_TranVanCuong_Sales.pdf', NOW()),
(204, 'usr-sv-04', '/sample_cv.pdf', 'CV_NguyenHuyHoang_Events.pdf', NOW()),
(205, 'usr-sv-05', '/sample_cv.pdf', 'CV_PhamThuTrang_Marketing.pdf', NOW())
AS `new_row`
ON DUPLICATE KEY UPDATE `file_url` = `new_row`.`file_url`, `original_file_name` = `new_row`.`original_file_name`;

-- ----------------------------------------------------------------------------
-- 11. JOBSEEKER_PORTFOLIO_MEDIA
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_portfolio_media` (`id`, `jobseeker_id`, `media_type`, `media_url`, `caption`, `display_order`) VALUES
(201, 'usr-sv-01', 'IMAGE', 'https://images.unsplash.com/photo-1514432324607-a09d9b4aefdd', 'Kỹ thuật đổ sữa Latte Art tại quán cũ', 1),
(202, 'usr-sv-01', 'IMAGE', 'https://images.unsplash.com/photo-1495474472287-4d71bcdd2085', 'Chứng chỉ pha chế Cà phê Espresso cơ bản', 2),
(203, 'usr-sv-02', 'IMAGE', 'https://images.unsplash.com/photo-1434030216411-0b793f4b4173', 'Chứng chỉ Tin học văn phòng MOS Excel 920/1000', 1),
(204, 'usr-sv-03', 'IMAGE', 'https://images.unsplash.com/photo-1556740758-90de374c12ad', 'Hình ảnh hỗ trợ khách hàng tại quầy thu ngân', 1),
(205, 'usr-sv-04', 'IMAGE', 'https://images.unsplash.com/photo-1511578314322-379afb476865', 'Check-in điều phối sự kiện Festival Thanh Niên 2025', 1),
(206, 'usr-sv-05', 'IMAGE', 'https://images.unsplash.com/photo-1618005182384-a83a8bd57fbe', 'Ấn phẩm poster truyền thông thiết kế bằng Canva', 1)
AS `new_row`
ON DUPLICATE KEY UPDATE `media_url` = `new_row`.`media_url`, `caption` = `new_row`.`caption`;

-- ----------------------------------------------------------------------------
-- 12. JOBSEEKER_WORK_EXPERIENCES (Mới 10/11)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_work_experiences` (`id`, `jobseeker_id`, `role`, `organization`, `employment_type`, `start_date`, `end_date`, `is_current`, `recurring_shift`, `description`, `created_at_utc`, `updated_at_utc`, `version`) VALUES
(201, 'usr-sv-01', 'Nhân viên Pha chế (Barista)', 'Aroma Coffee & Tea Cầu Giấy', 'PART_TIME', '2024-02-01', '2024-08-31', 0, 'Ca sáng (07:00 - 12:00)', 'Phụ trách pha chế cà phê, trà trái cây và kiểm soát vệ sinh quầy bar.', UTC_TIMESTAMP(), UTC_TIMESTAMP(), 'e1a2b3c4-0001-4000-8000-000000000201'),
(202, 'usr-sv-01', 'Trưởng ca Pha chế Part-time', 'Katinat Saigon Kafe Cầu Giấy', 'PART_TIME', '2024-09-01', NULL, 1, 'Ca tối (18:00 - 23:00)', 'Quản lý 3 nhân viên phục vụ, pha chế đồ uống theo định lượng chuẩn.', UTC_TIMESTAMP(), UTC_TIMESTAMP(), 'e1a2b3c4-0001-4000-8000-000000000202'),
(203, 'usr-sv-02', 'Gia sư môn Toán lớp 8-9', 'Trung tâm Gia sư Khởi Trí', 'PART_TIME', '2023-10-01', '2024-05-30', 0, 'Tối Thứ 3 - Thứ 5 (19:00 - 21:00)', 'Kèm 2 học sinh mất gốc đạt điểm 8.0 thi vào lớp 10 công lập.', UTC_TIMESTAMP(), UTC_TIMESTAMP(), 'e1a2b3c4-0001-4000-8000-000000000203'),
(204, 'usr-sv-02', 'Thực tập sinh Nhập liệu & Hành chính', 'Công ty Cổ phần Số Hóa Việt', 'INTERNSHIP', '2024-06-01', NULL, 1, 'Chiều Thứ 2 - Thứ 6 (13:30 - 17:30)', 'Nhập chứng từ hóa đơn GTGT, kiểm tra đối soát số liệu trên hệ thống ERP.', UTC_TIMESTAMP(), UTC_TIMESTAMP(), 'e1a2b3c4-0001-4000-8000-000000000204'),
(205, 'usr-sv-03', 'Nhân viên Thu ngân kiêm Bán hàng', 'Circle K Mỹ Đình', 'PART_TIME', '2024-01-15', '2024-07-20', 0, 'Ca xoay (06:00 - 14:00)', 'Thanh toán tiền mặt, kiểm hàng tồn kho, trưng bày sản phẩm kệ bánh kẹo.', UTC_TIMESTAMP(), UTC_TIMESTAMP(), 'e1a2b3c4-0001-4000-8000-000000000205'),
(206, 'usr-sv-04', 'PG Sự kiện & Lễ tân đón khách', 'Vietnam Event Hub', 'VOLUNTEER', '2024-03-10', '2024-03-15', 0, 'Cả ngày (08:00 - 18:00)', 'Đón tiếp đại biểu tại Triển lãm Quốc tế Vietbuild 2024.', UTC_TIMESTAMP(), UTC_TIMESTAMP(), 'e1a2b3c4-0001-4000-8000-000000000206'),
(207, 'usr-sv-05', 'Cộng tác viên Viết bài Fanpage', 'Báo Sinh Viên Việt Nam Online', 'PART_TIME', '2024-04-01', NULL, 1, 'Linh hoạt từ xa', 'Viết bài truyền thông chuyên mục kỹ năng sống và việc làm sinh viên.', UTC_TIMESTAMP(), UTC_TIMESTAMP(), 'e1a2b3c4-0001-4000-8000-000000000207')
AS `new_row`
ON DUPLICATE KEY UPDATE `role` = `new_row`.`role`, `organization` = `new_row`.`organization`, `is_current` = `new_row`.`is_current`;

-- ----------------------------------------------------------------------------
-- 13. JOBSEEKER_WORK_EXPERIENCE_EVIDENCE (Minh chứng kinh nghiệm — Mới 10/11)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_work_experience_evidence` (`id`, `work_experience_id`, `storage_reference`, `original_file_name`, `content_type`, `uploaded_at_utc`) VALUES
(201, 201, 'campusjob/evidence/evidence_exp1_cert.jpg', 'GiayXacNhan_AromaCoffee.jpg', 'image/jpeg', UTC_TIMESTAMP()),
(202, 202, 'campusjob/evidence/evidence_exp2_contract.jpg', 'HinhAnh_LamViec_Katinat.jpg', 'image/jpeg', UTC_TIMESTAMP()),
(203, 203, 'campusjob/evidence/evidence_exp3_feedback.png', 'DanhGiaPhuHuynh_Toan8.png', 'image/png', UTC_TIMESTAMP()),
(204, 204, 'campusjob/evidence/evidence_exp4_internship.jpg', 'GiayXacNhan_ThucTap_SoHoaViet.jpg', 'image/jpeg', UTC_TIMESTAMP()),
(205, 205, 'campusjob/evidence/evidence_exp5_circlek.jpg', 'TheNhanVien_CircleK.jpg', 'image/jpeg', UTC_TIMESTAMP())
AS `new_row`
ON DUPLICATE KEY UPDATE `storage_reference` = `new_row`.`storage_reference`;

-- ----------------------------------------------------------------------------
-- 14. WORK_EXPERIENCE_EVIDENCE_CLEANUP
-- ----------------------------------------------------------------------------
INSERT INTO `work_experience_evidence_cleanup` (`id`, `owner_id`, `work_experience_id`, `storage_reference`, `attempts`, `next_attempt_at_utc`) VALUES
(201, 'usr-sv-01', 201, 'campusjob/evidence/temp_deleted_contract.pdf', 0, UTC_TIMESTAMP()),
(202, 'usr-sv-03', 205, 'campusjob/evidence/temp_corrupted_image.png', 1, DATE_ADD(UTC_TIMESTAMP(), INTERVAL 1 HOUR))
AS `new_row`
ON DUPLICATE KEY UPDATE `attempts` = `new_row`.`attempts`;

-- ----------------------------------------------------------------------------
-- 15. JOBSEEKER_PREFERENCES (Tiêu chí gợi ý AI: Lương, Khoảng cách & Trọng số)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_preferences` (`jobseeker_id`, `expected_salary_min`, `max_distance_km`, `weight_distance`, `weight_salary`, `weight_category`) VALUES
('usr-sv-01', 25000.00, 8.00, 1.20, 1.00, 1.50),
('usr-sv-02', 30000.00, 12.00, 0.80, 1.40, 1.20),
('usr-sv-03', 24000.00, 6.00, 1.50, 0.90, 1.10),
('usr-sv-04', 35000.00, 15.00, 1.00, 1.30, 1.40),
('usr-sv-05', 28000.00, 10.00, 1.00, 1.00, 1.60),
('usr-sv-07', 22000.00, 10.00, 1.00, 1.00, 1.00)
AS `new_row`
ON DUPLICATE KEY UPDATE `expected_salary_min` = `new_row`.`expected_salary_min`, `max_distance_km` = `new_row`.`max_distance_km`;

-- ----------------------------------------------------------------------------
-- 16. JOBSEEKER_PREFERRED_CATEGORIES
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_preferred_categories` (`jobseeker_id`, `category_id`) VALUES
('usr-sv-01', 1), ('usr-sv-01', 3),
('usr-sv-02', 2), ('usr-sv-02', 5),
('usr-sv-03', 3), ('usr-sv-03', 6),
('usr-sv-04', 4), ('usr-sv-04', 7),
('usr-sv-05', 7), ('usr-sv-05', 8),
('usr-sv-07', 1), ('usr-sv-07', 6)
AS `new_row`
ON DUPLICATE KEY UPDATE `category_id` = `new_row`.`category_id`;

-- ----------------------------------------------------------------------------
-- 17. JOBSEEKER_SCHEDULES & BUSY SLOTS (day_of_week: MONDAY..SUNDAY)
-- Dọn sạch schedule cũ của các tài khoản test usr-sv-* trước để không clash Unique key
-- ----------------------------------------------------------------------------
DELETE FROM `jobseeker_busy_slots` WHERE `schedule_id` IN (SELECT `id` FROM `jobseeker_schedules` WHERE `jobseeker_id` LIKE 'usr-sv-%');
DELETE FROM `jobseeker_schedules` WHERE `jobseeker_id` LIKE 'usr-sv-%';

INSERT INTO `jobseeker_schedules` (`id`, `jobseeker_id`, `day_of_week`) VALUES
(201, 'usr-sv-01', 'MONDAY'),
(202, 'usr-sv-01', 'WEDNESDAY'),
(203, 'usr-sv-01', 'FRIDAY'),
(204, 'usr-sv-02', 'TUESDAY'),
(205, 'usr-sv-02', 'THURSDAY'),
(206, 'usr-sv-03', 'MONDAY'),
(207, 'usr-sv-04', 'SATURDAY'),
(208, 'usr-sv-05', 'SUNDAY');

INSERT INTO `jobseeker_busy_slots` (`schedule_id`, `time_slot_id`) VALUES
(201, 1), (201, 3),
(202, 1), (202, 4),
(203, 1),
(204, 1), (204, 2),
(205, 1),
(206, 6),
(207, 2), (207, 3),
(208, 1);

INSERT INTO `jobseeker_specific_busy_dates` (`id`, `jobseeker_id`, `busy_date`, `time_slot_id`, `note`) VALUES
(201, 'usr-sv-01', CURDATE() + INTERVAL 2 DAY, 1, 'Trùng lịch kiểm tra giữa kỳ'),
(202, 'usr-sv-02', CURDATE() + INTERVAL 5 DAY, 2, 'Sinh nhật bạn cùng phòng'),
(203, 'usr-sv-03', CURDATE() + INTERVAL 3 DAY, 4, 'Về quê ăn giỗ'),
(204, 'usr-sv-04', CURDATE() + INTERVAL 7 DAY, 3, 'Tham gia hiến máu tình nguyện')
AS `new_row`
ON DUPLICATE KEY UPDATE `note` = `new_row`.`note`;

-- ----------------------------------------------------------------------------
-- 18. RECRUITER_QUOTAS, PURCHASES, PAYMENTS & LEDGER
-- ----------------------------------------------------------------------------
INSERT INTO `recruiter_quotas` (`recruiter_id`, `normal_posts_remaining`, `urgent_posts_remaining`) VALUES
('usr-rec-01', 12, 4),
('usr-rec-02', 25, 6),
('usr-rec-03', 3, 1),
('usr-rec-04', 2, 0),
('usr-rec-05', 0, 0),
('usr-rec-06', 0, 0)
AS `new_row`
ON DUPLICATE KEY UPDATE `normal_posts_remaining` = `new_row`.`normal_posts_remaining`, `urgent_posts_remaining` = `new_row`.`urgent_posts_remaining`;

INSERT INTO `recruiter_package_purchase` (`id`, `recruiter_id`, `package_id`, `order_code`, `payment_status`, `price_paid`, `purchased_at`) VALUES
(201, 'usr-rec-01', 2, 20001, 'PAID', 150000.00, NOW() - INTERVAL 15 DAY),
(202, 'usr-rec-02', 3, 20002, 'PAID', 300000.00, NOW() - INTERVAL 5 DAY),
(203, 'usr-rec-03', 1, 20003, 'PAID', 50000.00, NOW() - INTERVAL 10 DAY),
(204, 'usr-rec-04', 1, 20004, 'PAID', 50000.00, NOW() - INTERVAL 1 DAY),
(205, 'usr-rec-05', 2, 20005, 'CANCELLED', 150000.00, NOW() - INTERVAL 2 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `payment_status` = `new_row`.`payment_status`;

INSERT INTO `payment_events` (`id`, `purchase_id`, `provider_event_id`, `payload`, `processed`, `created_at`) VALUES
(201, 201, 'pay_evt_20001', '{"code":"00","desc":"Success","paymentLinkId":"pay_201"}', 1, NOW() - INTERVAL 15 DAY),
(202, 202, 'pay_evt_20002', '{"code":"00","desc":"Success","paymentLinkId":"pay_202"}', 1, NOW() - INTERVAL 5 DAY),
(203, 203, 'pay_evt_20003', '{"code":"00","desc":"Success","paymentLinkId":"pay_203"}', 1, NOW() - INTERVAL 10 DAY),
(204, 204, 'pay_evt_20004', '{"code":"00","desc":"Success","paymentLinkId":"pay_204"}', 1, NOW() - INTERVAL 1 DAY),
(205, 205, 'pay_evt_20005', '{"code":"01","desc":"User Cancelled","paymentLinkId":"pay_205"}', 1, NOW() - INTERVAL 2 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `processed` = `new_row`.`processed`;

INSERT INTO `recruiter_quota_ledger` (`id`, `recruiter_id`, `purchase_id`, `job_id`, `quota_type`, `quantity_change`, `reason`, `created_at`) VALUES
(201, 'usr-rec-01', 201, NULL, 'NORMAL', 10, 'PACKAGE_PURCHASE', NOW() - INTERVAL 15 DAY),
(202, 'usr-rec-01', 201, NULL, 'URGENT', 2, 'PACKAGE_PURCHASE', NOW() - INTERVAL 15 DAY),
(203, 'usr-rec-01', NULL, NULL, 'NORMAL', -1, 'JOB_POSTED', NOW() - INTERVAL 14 DAY),
(204, 'usr-rec-02', 202, NULL, 'NORMAL', 20, 'PACKAGE_PURCHASE', NOW() - INTERVAL 5 DAY),
(205, 'usr-rec-02', 202, NULL, 'URGENT', 5, 'PACKAGE_PURCHASE', NOW() - INTERVAL 5 DAY),
(206, 'usr-rec-03', 203, NULL, 'NORMAL', 3, 'PACKAGE_PURCHASE', NOW() - INTERVAL 10 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `quantity_change` = `new_row`.`quantity_change`;

-- ============================================================================
-- (Các bảng test đã được dọn sạch hoàn toàn ở bước 0 bằng TRUNCATE TABLE)
-- ============================================================================

-- ----------------------------------------------------------------------------
-- 19. JOBS (28 Công việc đa dạng — Đầy đủ 3 Loại hình tuyển dụng, Phân trang, Trạng thái)
--     1) SPECIFIC_SHIFT: Tin theo ca làm việc cụ thể (IDs 201..218)
--     2) RECURRING_PARTTIME: Tin part-time định kỳ theo tuần (IDs 221..225)
--     3) PROJECT_DEADLINE: Tin dự án / freelance giao theo deadline (IDs 231..235)
-- ----------------------------------------------------------------------------
INSERT INTO `jobs` (`id`, `recruiter_id`, `category_id`, `title`, `description`, `requirements`, `urgent`, `address`, `location`, `salary`, `salary_type`, `job_type`, `vacancies`, `deadline`, `is_remote`, `cover_image_url`, `job_status`, `is_hidden`, `ai_moderation_status`, `ai_confidence_score`, `manager_moderation_status`, `version`, `view_count`, `featured_score`, `created_at`, `expired_at`) VALUES
-- 19.1 SPECIFIC_SHIFT: Tin khẩn cấp (Urgent = 1)
(201, 'usr-rec-01', 1, '[GẤP] Nhân viên Pha chế Cà phê (Barista) Ca Sáng', 'The Coffee House Xuân Thủy cần tuyển gấp 2 bạn Barista ca sáng. Công việc: Đón tiếp khách, pha chế cà phê, sinh tố theo công thức, hỗ trợ dọn dẹp đầu ca.', 'Ưu tiên sinh viên có kinh nghiệm pha chế từ 3 tháng trở lên, nhiệt tình, đúng giờ.', 1, 'Số 241 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0368 105.7832)', 4326), 28000.00, 'HOURLY', 'SPECIFIC_SHIFT', 2, NULL, 0, 'https://images.unsplash.com/photo-1501339847302-ac426a4a7cbb', 'OPEN', 0, 'APPROVED', 98.00, 'APPROVED', UUID(), 154, 85.5, NOW() - INTERVAL 2 DAY, NOW() + INTERVAL 28 DAY),
(202, 'usr-rec-02', 1, '[GẤP] Phục vụ Quán Trà & Cà phê Buổi Tối', 'Phúc Long Chùa Bộc tuyển 3 bạn phục vụ bàn ca tối. Công việc: Order món, bưng bê đồ uống, lau dọn bàn ghế sau khi khách về.', 'Ngoại hình sáng, giao tiếp thân thiện, ưu tiên sinh viên các trường khu vực Đống Đa.', 1, 'Số 82 Chùa Bộc, Đống Đa, Hà Nội', ST_GeomFromText('POINT(21.0185 105.8272)', 4326), 27000.00, 'HOURLY', 'SPECIFIC_SHIFT', 3, NULL, 0, 'https://images.unsplash.com/photo-1554118811-1e0d58224f24', 'OPEN', 0, 'APPROVED', 99.00, 'APPROVED', UUID(), 210, 89.0, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 29 DAY),
(203, 'usr-rec-03', 1, '[TUYỂN GẤP HÔM NAY] Phụ Bếp Bánh Mì Chảo', 'Cần 1 bạn phụ quán chuẩn bị nguyên liệu: thái thịt, sơ chế rau, nướng bánh mì từ 06:00 đến 11:00 sáng.', 'Nhanh nhẹn, sạch sẽ, chăm chỉ, không yêu cầu kinh nghiệm, được hướng dẫn cụ thể.', 1, 'Số 15 Ngõ 130 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0381 105.7925)', 4326), 130000.00, 'SHIFT', 'SPECIFIC_SHIFT', 2, NULL, 0, 'https://images.unsplash.com/photo-1509722747041-616f39b57569', 'OPEN', 0, 'APPROVED', 95.00, 'APPROVED', UUID(), 89, 78.0, NOW() - INTERVAL 12 HOUR, NOW() + INTERVAL 10 DAY),
(204, 'usr-rec-04', 2, '[GẤP] Gia Sư Toán Ôn Thi Vào Lớp 10', 'Cần 1 bạn sinh viên Sư phạm / Bách Khoa dạy kèm Toán lớp 9 tại nhà học sinh vào tối Thứ 3 và Thứ 5.', 'Điểm thi THPT Quốc gia môn Toán từ 8.5 trở lên, có phương pháp sư phạm dễ hiểu.', 1, 'Số 120 Nguyễn Trãi, Thanh Xuân, Hà Nội', ST_GeomFromText('POINT(20.9982 105.8085)', 4326), 200000.00, 'SHIFT', 'SPECIFIC_SHIFT', 1, NULL, 0, 'https://images.unsplash.com/photo-1434030216411-0b793f4b4173', 'OPEN', 0, 'APPROVED', 97.50, 'APPROVED', UUID(), 145, 82.0, NOW() - INTERVAL 3 DAY, NOW() + INTERVAL 27 DAY),

-- 19.2 SPECIFIC_SHIFT: Tin thường Page 1
(205, 'usr-rec-01', 1, 'Nhân viên Thu ngân kiêm Chăm sóc khách hàng', 'Thực hiện thanh toán thẻ/tiền mặt, in hóa đơn, giải đáp câu hỏi của khách hàng về chương trình tích điểm.', 'Trung thực, cẩn thận, biết sử dụng máy tính và phần mềm bán hàng là lợi thế.', 0, 'Số 241 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0368 105.7832)', 4326), 26000.00, 'HOURLY', 'SPECIFIC_SHIFT', 2, NULL, 0, 'https://images.unsplash.com/photo-1556742049-0a67e5572293', 'OPEN', 0, 'APPROVED', 96.00, 'NOT_REQUIRED', UUID(), 76, 55.0, NOW() - INTERVAL 3 DAY, NOW() + INTERVAL 27 DAY),
(206, 'usr-rec-02', 3, 'Nhân viên Bán hàng Quầy Trà Đóng Hộp', 'Tư vấn các dòng trà hộp, bánh trung thu, quà tặng cho khách vãng lai tại cửa hàng.', 'Giao tiếp tốt, nụ cười thân thiện, khả năng thuyết phục khách hàng tốt.', 0, 'Số 82 Chùa Bộc, Đống Đa, Hà Nội', ST_GeomFromText('POINT(21.0185 105.8272)', 4326), 25000.00, 'HOURLY', 'SPECIFIC_SHIFT', 2, NULL, 0, 'https://images.unsplash.com/photo-1563245372-f21724e3856d', 'OPEN', 0, 'APPROVED', 97.00, 'NOT_REQUIRED', UUID(), 62, 50.0, NOW() - INTERVAL 4 DAY, NOW() + INTERVAL 26 DAY),
(207, 'usr-rec-04', 2, 'Gia sư Tiếng Anh Giao Tiếp Cơ Bản', 'Dạy kèm phát âm và ngữ pháp tiếng Anh cơ bản cho học sinh lớp 6, tuần 2 buổi.', 'Phát âm chuẩn, có chứng chỉ IELTS 6.5+ hoặc tương đương.', 0, 'Số 120 Nguyễn Trãi, Thanh Xuân, Hà Nội', ST_GeomFromText('POINT(20.9982 105.8085)', 4326), 180000.00, 'SHIFT', 'SPECIFIC_SHIFT', 1, NULL, 0, 'https://images.unsplash.com/photo-1546410531-bb4caa6b424d', 'OPEN', 0, 'APPROVED', 98.00, 'NOT_REQUIRED', UUID(), 110, 60.0, NOW() - INTERVAL 5 DAY, NOW() + INTERVAL 25 DAY),
(208, 'usr-rec-03', 1, 'Nhân viên Rửa bát & Dọn bàn Giờ Cao Điểm', 'Hỗ trợ dọn dẹp khay bát đĩa, vận hành máy rửa bát trong khung giờ trưa từ 11:30 đến 14:00.', 'Chăm chỉ, khỏe khoắn, có trách nhiệm với công việc.', 0, 'Số 15 Ngõ 130 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0381 105.7925)', 4326), 25000.00, 'HOURLY', 'SPECIFIC_SHIFT', 2, NULL, 0, 'https://images.unsplash.com/photo-1581578731548-c64695cc6952', 'OPEN', 0, 'APPROVED', 94.00, 'NOT_REQUIRED', UUID(), 45, 40.0, NOW() - INTERVAL 6 DAY, NOW() + INTERVAL 24 DAY),
(209, 'usr-rec-01', 5, 'Trợ lý Nhập liệu Chứng từ Part-time', 'Nhập liệu hóa đơn nguyên vật liệu vào file Excel, scan chứng từ lưu trữ kho nội bộ.', 'Gõ phím nhanh, thành thạo Excel cơ bản, có laptop cá nhân mang theo.', 0, 'Số 241 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0368 105.7832)', 4326), 30000.00, 'HOURLY', 'SPECIFIC_SHIFT', 2, NULL, 0, 'https://images.unsplash.com/photo-1450133064473-71024230f91b', 'OPEN', 0, 'APPROVED', 99.00, 'NOT_REQUIRED', UUID(), 180, 70.0, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 29 DAY),
(210, 'usr-rec-02', 4, 'PG Check-in Sự kiện Giới thiệu Vị Trà Mới', 'Hỗ trợ phát tờ rơi, mời khách dùng thử đồ uống và hướng dẫn khách quét mã QR nhận quà.', 'Ngoại hình sáng, cao từ 1m60 (nữ) hoặc 1m70 (nam), hoạt bát, vui vẻ.', 0, 'Số 82 Chùa Bộc, Đống Đa, Hà Nội', ST_GeomFromText('POINT(21.0185 105.8272)', 4326), 250000.00, 'SHIFT', 'SPECIFIC_SHIFT', 4, NULL, 0, 'https://images.unsplash.com/photo-1511578314322-379afb476865', 'OPEN', 0, 'APPROVED', 96.50, 'NOT_REQUIRED', UUID(), 135, 65.0, NOW() - INTERVAL 2 DAY, NOW() + INTERVAL 10 DAY),

-- 19.3 SPECIFIC_SHIFT: Tin Page 2 (Phân trang kiểm thử)
(211, 'usr-rec-01', 1, 'Nhân viên Pha chế Ca Đêm (Overnight Shift)', 'The Coffee House tuyển 2 bạn nam trực ca đêm (22:00 - 06:00), phục vụ khách hàng học bài đêm.', 'Có sức khỏe tốt, chịu khó, được phụ cấp ca đêm 30% lương.', 0, 'Số 241 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0368 105.7832)', 4326), 35000.00, 'HOURLY', 'SPECIFIC_SHIFT', 2, NULL, 0, 'https://images.unsplash.com/photo-1447933601403-0c6688de566e', 'OPEN', 0, 'APPROVED', 95.00, 'NOT_REQUIRED', UUID(), 95, 68.0, NOW() - INTERVAL 3 DAY, NOW() + INTERVAL 27 DAY),
(212, 'usr-rec-04', 2, 'Gia sư Luyện Thi Tiếng Anh Vào Lớp 6 CLC', 'Dạy kèm ôn thi trường chuyên/chất lượng cao Cầu Giấy, Ams. Tuần 3 buổi chiều.', 'Có kinh nghiệm luyện thi, sinh viên chuyên ngành Sư phạm Anh hoặc Ngoại ngữ.', 0, 'Số 120 Nguyễn Trãi, Thanh Xuân, Hà Nội', ST_GeomFromText('POINT(20.9982 105.8085)', 4326), 250000.00, 'SHIFT', 'SPECIFIC_SHIFT', 1, NULL, 0, 'https://images.unsplash.com/photo-1503676260728-1c00da094a0b', 'OPEN', 0, 'APPROVED', 98.50, 'NOT_REQUIRED', UUID(), 88, 62.0, NOW() - INTERVAL 4 DAY, NOW() + INTERVAL 26 DAY),
(213, 'usr-rec-03', 3, 'Nhân viên Đóng gói Bánh Mì Mang Đi', 'Phết pate, kẹp thịt, cho rau và đóng gói hộp bánh mì giao cho shipper Grab/ShopeeFood.', 'Khéo tay, cẩn thận, đảm bảo tiêu chuẩn an toàn vệ sinh thực phẩm.', 0, 'Số 15 Ngõ 130 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0381 105.7925)', 4326), 24000.00, 'HOURLY', 'SPECIFIC_SHIFT', 2, NULL, 0, 'https://images.unsplash.com/photo-1528735602780-2552fd46c7af', 'OPEN', 0, 'APPROVED', 94.00, 'NOT_REQUIRED', UUID(), 52, 45.0, NOW() - INTERVAL 5 DAY, NOW() + INTERVAL 25 DAY),
(214, 'usr-rec-02', 1, 'Giám sát Ca Part-time Sinh viên', 'Hỗ trợ quản lý chấm công, kiểm ca, nhắc nhở đồng phục và hỗ trợ giải quyết tình huống khách.', 'Từng có ít nhất 6 tháng làm việc tại chuỗi F&B, kỹ năng lãnh đạo tốt.', 0, 'Số 82 Chùa Bộc, Đống Đa, Hà Nội', ST_GeomFromText('POINT(21.0185 105.8272)', 4326), 32000.00, 'HOURLY', 'SPECIFIC_SHIFT', 2, NULL, 0, 'https://images.unsplash.com/photo-1498837167922-ddd27525d352', 'OPEN', 0, 'APPROVED', 97.00, 'NOT_REQUIRED', UUID(), 115, 60.0, NOW() - INTERVAL 6 DAY, NOW() + INTERVAL 24 DAY),
(215, 'usr-rec-04', 5, 'Trợ lý Soạn thảo Tài liệu & Đề thi', 'Gõ đề thi trắc nghiệm Toán trên Word và Mathtype, chỉnh sửa định dạng chuẩn.', 'Gõ phím nhanh, nắm vững công thức toán học, cẩn thận từng chi tiết.', 0, 'Số 120 Nguyễn Trãi, Thanh Xuân, Hà Nội', ST_GeomFromText('POINT(20.9982 105.8085)', 4326), 150000.00, 'SHIFT', 'SPECIFIC_SHIFT', 2, NULL, 0, 'https://images.unsplash.com/photo-1455390582262-044cdead277a', 'OPEN', 0, 'APPROVED', 99.00, 'NOT_REQUIRED', UUID(), 70, 52.0, NOW() - INTERVAL 7 DAY, NOW() + INTERVAL 23 DAY),

-- 19.4 Trạng thái đặc biệt: DRAFT, CLOSED, EXPIRED
(216, 'usr-rec-01', 1, '[Bản Nháp] Nhân viên Tiếp thực Cuối tuần', 'Tin tuyển dụng đang soạn thảo dở dang, chưa xuất bản lên cổng tìm việc.', 'Yêu cầu cơ bản.', 0, 'Số 241 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0368 105.7832)', 4326), 25000.00, 'HOURLY', 'SPECIFIC_SHIFT', 1, NULL, 0, NULL, 'DRAFT', 1, 'PENDING', NULL, 'NOT_REQUIRED', UUID(), 0, 0, NOW(), NULL),
(217, 'usr-rec-02', 1, 'Nhân viên Phục vụ Sự kiện Khai trương (Đã đóng)', 'Đã tuyển đủ 10 bạn phục vụ tiệc khai trương chi nhánh Chùa Bộc.', 'Đủ người.', 1, 'Số 82 Chùa Bộc, Đống Đa, Hà Nội', ST_GeomFromText('POINT(21.0185 105.8272)', 4326), 300000.00, 'SHIFT', 'SPECIFIC_SHIFT', 1, NULL, 0, NULL, 'CLOSED', 0, 'APPROVED', 95.00, 'APPROVED', UUID(), 340, 20.0, NOW() - INTERVAL 20 DAY, NOW() - INTERVAL 5 DAY),
(218, 'usr-rec-03', 1, 'Nhân viên Phụ bếp Tháng trước (Hết hạn)', 'Tin tuyển dụng đã quá hạn nộp hồ sơ.', 'Hết hạn.', 0, 'Số 15 Ngõ 130 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0381 105.7925)', 4326), 22000.00, 'HOURLY', 'SPECIFIC_SHIFT', 1, NULL, 0, NULL, 'EXPIRED', 0, 'APPROVED', 92.00, 'NOT_REQUIRED', UUID(), 120, 10.0, NOW() - INTERVAL 40 DAY, NOW() - INTERVAL 10 DAY),

-- 19.5 RECURRING_PARTTIME: Part-time định kỳ theo tuần (5 Công việc mẫu)
(221, 'usr-rec-01', 1, '[Part-time Cố Định] Barista Ca Sáng T2-T4-T6 (Cam kết 3 tháng)', 'The Coffee House tuyển nhân viên pha chế làm cố định các buổi sáng Thứ 2, 4, 6 hàng tuần. Môi trường trẻ trung, đào tạo chuyên sâu.', 'Ưu tiên ứng viên có thể gắn bó tối thiểu 3 tháng, có phương tiện đi lại.', 1, 'Số 241 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0368 105.7832)', 4326), 3500000.00, 'MONTHLY', 'RECURRING_PARTTIME', 5, NULL, 0, 'https://images.unsplash.com/photo-1495474472287-4d71bcdd2085', 'OPEN', 0, 'APPROVED', 99.00, 'APPROVED', UUID(), 245, 92.0, NOW() - INTERVAL 3 DAY, NOW() + INTERVAL 27 DAY),
(222, 'usr-rec-02', 1, '[Part-time Cố Định] Phục Vụ Quán Trà T3-T5-T7 Phúc Long Chùa Bộc', 'Phúc Long tuyển nhân sự phục vụ bàn lịch cố định Thứ 3, 5, 7. Hỗ trợ xoay ca giữa ca trưa và ca tối theo tuần học.', 'Ngoại hình ưa nhìn, tác phong nhanh nhẹn, trung thực và tận tâm.', 0, 'Số 82 Chùa Bộc, Đống Đa, Hà Nội', ST_GeomFromText('POINT(21.0185 105.8272)', 4326), 28000.00, 'HOURLY', 'RECURRING_PARTTIME', 5, NULL, 0, 'https://images.unsplash.com/photo-1517248135467-4c7edcad34c4', 'OPEN', 0, 'APPROVED', 98.00, 'APPROVED', UUID(), 188, 86.0, NOW() - INTERVAL 2 DAY, NOW() + INTERVAL 28 DAY),
(223, 'usr-rec-05', 3, '[Part-time Cố Định] Bán Hàng & Trực Fanpage Cuối Tuần T7-CN', 'Tiệm Thời Trang 20s tuyển 2 bạn nữ tư vấn bán đồ tại shop và trực chat fanpage chốt đơn vào Thứ 7 và Chủ Nhật.', 'Yêu thích thời trang, giao tiếp khéo léo, biết dùng Canva cơ bản là lợi thế.', 1, 'Số 45 Phố Huế, Hàng Bài, Hai Bà Trưng, Hà Nội', ST_GeomFromText('POINT(21.0112 105.8521)', 4326), 30000.00, 'HOURLY', 'RECURRING_PARTTIME', 2, NULL, 0, 'https://images.unsplash.com/photo-1441986300917-64674bd600d8', 'OPEN', 0, 'APPROVED', 97.00, 'APPROVED', UUID(), 130, 80.0, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 29 DAY),
(224, 'usr-rec-04', 2, '[Part-time Định Kỳ] Gia Sư Toán & Tiếng Anh Cố Định Tuần', 'Trung tâm tuyển 2 gia sư dạy kèm cố định các buổi tối trong tuần cho học sinh THCS khu vực Thanh Xuân.', 'Sinh viên các trường ĐH TOP đầu, điểm thi ĐH môn chuyên từ 8.0 trở lên.', 0, 'Số 120 Nguyễn Trãi, Thượng Đình, Thanh Xuân, Hà Nội', ST_GeomFromText('POINT(20.9982 105.8085)', 4326), 200000.00, 'DAILY', 'RECURRING_PARTTIME', 2, NULL, 0, 'https://images.unsplash.com/photo-1427504494785-3a9ca7044f45', 'OPEN', 0, 'APPROVED', 98.50, 'APPROVED', UUID(), 165, 84.0, NOW() - INTERVAL 4 DAY, NOW() + INTERVAL 26 DAY),
(225, 'usr-rec-01', 5, '[Part-time Cố Định] Trực Tổng Đài CSKH Online Thứ 2 đến Thứ 6', 'Trực kênh hotline tiếp nhận phản hồi của khách hàng qua phần mềm ảo trên máy tính cá nhân. Có đào tạo bài bản.', 'Giọng nói truyền cảm, không ngọng, có tai nghe mic và máy tính kết nối internet ổn định.', 0, 'Làm việc trực tuyến (Online)', ST_GeomFromText('POINT(21.0368 105.7832)', 4326), 4200000.00, 'MONTHLY', 'RECURRING_PARTTIME', 2, NULL, 1, 'https://images.unsplash.com/photo-1534536281715-e28d76689b4d', 'OPEN', 0, 'APPROVED', 99.00, 'APPROVED', UUID(), 290, 95.0, NOW() - INTERVAL 2 DAY, NOW() + INTERVAL 28 DAY),

-- 19.6 PROJECT_DEADLINE: Dự án / Freelance giao việc theo deadline (5 Công việc mẫu)
(231, 'usr-rec-01', 5, '[Dự án / Freelance] Thiết Kế Bộ Menu Mùa Hè & Banner Khuyến Mãi', 'Thiết kế trọn gói bộ nhận diện menu trà hoa quả mùa hè 2026: 1 Menu chính 6 trang, 3 banner ngang facebook và 5 story template.', 'Thành thạo Photoshop, Illustrator, có portfolio thiết kế F&B gửi kèm đơn.', 1, 'Làm việc trực tuyến (Online)', ST_GeomFromText('POINT(21.0368 105.7832)', 4326), 3500000.00, 'PROJECT', 'PROJECT_DEADLINE', 2, NOW() + INTERVAL 14 DAY, 1, 'https://images.unsplash.com/photo-1626785774573-4b799315345d', 'OPEN', 0, 'APPROVED', 99.00, 'APPROVED', UUID(), 312, 96.0, NOW() - INTERVAL 2 DAY, NOW() + INTERVAL 28 DAY),
(232, 'usr-rec-02', 4, '[Dự án / Freelance] Quay & Dựng 10 Video Ngắn TikTok/Reels Trà Trái Cây', 'Đến chi nhánh Phúc Long quay hình thực tế và dựng hoàn chỉnh 10 video ngắn (dưới 60s) bắt trend giới thiệu thức uống mới.', 'Có điện thoại quay nét (iPhone 13 trở lên hoặc máy ảnh), thành thạo CapCut/Premiere.', 1, 'Số 82 Chùa Bộc, Đống Đa, Hà Nội', ST_GeomFromText('POINT(21.0185 105.8272)', 4326), 5000000.00, 'PROJECT', 'PROJECT_DEADLINE', 2, NOW() + INTERVAL 20 DAY, 0, 'https://images.unsplash.com/photo-1574717024653-61fd2cf4d44d', 'OPEN', 0, 'APPROVED', 98.00, 'APPROVED', UUID(), 280, 91.0, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 29 DAY),
(233, 'usr-rec-04', 2, '[Dự án / Freelance] Dịch Thuật & Hiệu Đính Tài Liệu Du Học 50 Trang', 'Dịch tài liệu cẩm nang du học từ tiếng Anh sang tiếng Việt, định dạng file word chuẩn chỉnh trước hạn nộp.', 'Tiếng Anh xuất sắc (IELTS 7.5+), hành văn tiếng Việt mượt mà, đúng thuật ngữ.', 0, 'Làm việc trực tuyến (Online)', ST_GeomFromText('POINT(20.9982 105.8085)', 4326), 2500000.00, 'PROJECT', 'PROJECT_DEADLINE', 2, NOW() + INTERVAL 25 DAY, 1, 'https://images.unsplash.com/photo-1456513080510-7bf3a84b82f8', 'OPEN', 0, 'APPROVED', 97.00, 'APPROVED', UUID(), 140, 75.0, NOW() - INTERVAL 3 DAY, NOW() + INTERVAL 27 DAY),
(234, 'usr-rec-03', 3, '[Dự án / Freelance] Chụp Ảnh Bộ Sưu Tập Bánh Mì & Món Ăn Sáng', 'Thực hiện 1 buổi chụp ảnh món ăn (Food Photography) tại quán để làm tư liệu đăng Fanpage và app giao hàng ShopeeFood.', 'Có máy ảnh DSLR/Mirrorless và lens khẩu độ lớn chụp món ăn, biết setup ánh sáng.', 0, 'Số 15 Ngõ 130 Xuân Thủy, Cầu Giấy, Hà Nội', ST_GeomFromText('POINT(21.0381 105.7925)', 4326), 2000000.00, 'PROJECT', 'PROJECT_DEADLINE', 1, NOW() + INTERVAL 10 DAY, 0, 'https://images.unsplash.com/photo-1555396273-367ea4eb4db5', 'OPEN', 0, 'APPROVED', 96.00, 'APPROVED', UUID(), 115, 70.0, NOW() - INTERVAL 4 DAY, NOW() + INTERVAL 26 DAY),
(235, 'usr-rec-05', 5, '[Dự án / Freelance] Thiết Kế Website Landing Page Giới Thiệu BST Mới', 'Xây dựng trang landing page tĩnh (HTML/Tailwind/React) giới thiệu bộ sưu tập thời trang mùa đông, tối ưu hiển thị Mobile.', 'Có kinh nghiệm cắt giao diện web responsive, code sạch, bàn giao đúng deadline.', 0, 'Làm việc trực tuyến (Online)', ST_GeomFromText('POINT(21.0112 105.8521)', 4326), 4500000.00, 'PROJECT', 'PROJECT_DEADLINE', 2, NOW() + INTERVAL 30 DAY, 1, 'https://images.unsplash.com/photo-1460925895917-afdab827c52f', 'OPEN', 0, 'APPROVED', 99.00, 'APPROVED', UUID(), 360, 97.0, NOW() - INTERVAL 2 DAY, NOW() + INTERVAL 28 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `title` = `new_row`.`title`, `job_type` = `new_row`.`job_type`, `salary` = `new_row`.`salary`, `salary_type` = `new_row`.`salary_type`, `vacancies` = `new_row`.`vacancies`, `deadline` = `new_row`.`deadline`, `is_remote` = `new_row`.`is_remote`, `cover_image_url` = `new_row`.`cover_image_url`, `job_status` = `new_row`.`job_status`;

-- ----------------------------------------------------------------------------
-- 20. JOB_TIME_SLOTS (Ca làm việc — Đầy đủ cho cả 3 Loại hình công việc)
--     Đảm bảo MỌI công việc đều có ca làm việc thực tế, gồm:
--     - Ca đang mở/thiếu người (remaining > 0): Cho phép sinh viên nộp đơn ứng tuyển
--     - Ca đã đầy (remaining = 0): Hiển thị huy hiệu "Đã đủ suất"
-- ----------------------------------------------------------------------------
INSERT INTO `job_time_slots` (`id`, `job_id`, `work_date`, `start_time`, `end_time`, `vacancies`) VALUES
-- 20.1 SPECIFIC_SHIFT: Ca việc làm cụ thể (Jobs 201..215)
-- Job 201: Barista Ca Sáng (2 ca đầy, 1 ca đang thiếu)
(2001, 201, CURDATE() + INTERVAL 1 DAY, '07:00:00', '12:00:00', 2), -- 2 Confirmed -> ĐÃ ĐẦY (0/2)
(2002, 201, CURDATE() + INTERVAL 2 DAY, '07:00:00', '12:00:00', 2), -- 1 Confirmed + 1 Offered -> ĐÃ ĐẦY (0/2)
(2003, 201, CURDATE() + INTERVAL 3 DAY, '07:00:00', '12:00:00', 3), -- 1 Confirmed -> ĐANG THIẾU (CÒN 2/3)

-- Job 202: Phúc Long Phục vụ (1 ca đầy, 1 ca đang thiếu)
(2004, 202, CURDATE() + INTERVAL 1 DAY, '18:00:00', '22:30:00', 3), -- 3 Confirmed -> ĐÃ ĐẦY (0/3)
(2005, 202, CURDATE() + INTERVAL 2 DAY, '18:00:00', '22:30:00', 3), -- 1 Confirmed -> ĐANG THIẾU (CÒN 2/3)

-- Job 203: Phụ Bếp Bánh Mì Chảo (Ca 2006 & 2025 CÒN TRỐNG 1 CHỖ - APPLY ĐƯỢC; Ca 2027 ĐÃ ĐỦ SUẤT 1/1)
(2006, 203, CURDATE() + INTERVAL 1 DAY, '06:00:00', '11:00:00', 2), -- 1 Confirmed -> CÒN TRỐNG 1/2 (APPLY ĐƯỢC!)
(2025, 203, CURDATE() + INTERVAL 2 DAY, '06:00:00', '11:00:00', 2), -- 1 Confirmed -> CÒN TRỐNG 1/2 (APPLY ĐƯỢC!)
(2027, 203, CURDATE() + INTERVAL 3 DAY, '06:00:00', '11:00:00', 1), -- 1 Confirmed -> ĐÃ NHẬN ĐỦ 1/1 (HẾT CHỖ)

-- Job 204: Gia Sư Toán Ôn Thi (1 ca đầy, 1 ca đang thiếu)
(2007, 204, CURDATE() + INTERVAL 1 DAY, '18:30:00', '20:30:00', 1), -- 1 Confirmed -> ĐÃ ĐẦY (0/1)
(2008, 204, CURDATE() + INTERVAL 3 DAY, '18:30:00', '20:30:00', 1), -- 0 Confirmed -> ĐANG THIẾU (CÒN 1/1)

-- Job 205: Thu Ngân (1 ca đang thiếu, 1 ca đầy)
(2009, 205, CURDATE() + INTERVAL 2 DAY, '12:00:00', '17:00:00', 2), -- 1 Confirmed -> ĐANG THIẾU (CÒN 1/2)
(2010, 205, CURDATE() + INTERVAL 4 DAY, '12:00:00', '17:00:00', 1), -- 1 Confirmed -> ĐÃ ĐẦY (0/1)

-- Job 206: Bán Hàng Trà Hộp (2 ca đang thiếu)
(2015, 206, CURDATE() + INTERVAL 2 DAY, '08:30:00', '13:30:00', 2), -- 1 Confirmed -> ĐANG THIẾU (CÒN 1/2)
(2016, 206, CURDATE() + INTERVAL 3 DAY, '13:30:00', '18:30:00', 2), -- 0 Confirmed -> ĐANG THIẾU (CÒN 2/2)

-- Job 207: Gia sư Tiếng Anh (1 ca đang thiếu)
(2017, 207, CURDATE() + INTERVAL 2 DAY, '19:00:00', '21:00:00', 1), -- 0 Confirmed -> ĐANG THIẾU (CÒN 1/1)

-- Job 208: Rửa Bát Giờ Cao Điểm (1 ca đầy, 1 ca đang thiếu)
(2018, 208, CURDATE() + INTERVAL 1 DAY, '11:30:00', '14:00:00', 2), -- 2 Confirmed -> ĐÃ ĐẦY (0/2)
(2019, 208, CURDATE() + INTERVAL 2 DAY, '11:30:00', '14:00:00', 2), -- 0 Confirmed -> ĐANG THIẾU (CÒN 2/2)

-- Job 209: Nhập Liệu Chứng Từ (1 ca đang thiếu)
(2011, 209, CURDATE() + INTERVAL 1 DAY, '13:30:00', '17:30:00', 2), -- 1 Confirmed -> ĐANG THIẾU (CÒN 1/2)

-- Job 210: PG Check-in Sự Kiện (1 ca đang thiếu)
(2014, 210, CURDATE() + INTERVAL 5 DAY, '08:00:00', '16:00:00', 4), -- 2 Confirmed -> ĐANG THIẾU (CÒN 2/4)

-- Job 211: Pha Chế Ca Đêm (1 ca đang thiếu, 1 ca đầy)
(2012, 211, CURDATE() + INTERVAL 1 DAY, '22:00:00', '06:00:00', 2), -- 0 Confirmed -> ĐANG THIẾU (CÒN 2/2)
(2013, 211, CURDATE() + INTERVAL 2 DAY, '22:00:00', '06:00:00', 2), -- 2 Confirmed -> ĐÃ ĐẦY (0/2)

-- Job 212: Gia sư Luyện Thi Lớp 6 (1 ca đang thiếu)
(2020, 212, CURDATE() + INTERVAL 3 DAY, '15:00:00', '17:00:00', 1), -- 0 Confirmed -> ĐANG THIẾU (CÒN 1/1)

-- Job 213: Đóng Gói Bánh Mì (1 ca đầy, 1 ca đang thiếu)
(2021, 213, CURDATE() + INTERVAL 1 DAY, '06:30:00', '10:30:00', 2), -- 2 Confirmed -> ĐÃ ĐẦY (0/2)
(2022, 213, CURDATE() + INTERVAL 2 DAY, '06:30:00', '10:30:00', 2), -- 0 Confirmed -> ĐANG THIẾU (CÒN 2/2)

-- Job 214: Giám Sát Ca Sinh Viên (1 ca đang thiếu CÒN 1/2, 1 ca ĐÃ ĐỦ 0/1)
(2023, 214, CURDATE() + INTERVAL 2 DAY, '17:00:00', '22:00:00', 2), -- 1 Confirmed -> ĐANG THIẾU (CÒN 1/2 SUẤT - APPLY ĐƯỢC!)
(2026, 214, CURDATE() + INTERVAL 4 DAY, '17:00:00', '22:00:00', 1), -- 1 Confirmed -> ĐÃ ĐỦ SUẤT (0/1)

-- Job 215: Trợ Lý Soạn Thảo (1 ca đang thiếu)
(2024, 215, CURDATE() + INTERVAL 3 DAY, '08:30:00', '11:30:00', 2),  -- 0 Confirmed -> ĐANG THIẾU (CÒN 2/2)

-- 20.2 RECURRING_PARTTIME: Ca làm việc hiển thị công khai cho sinh viên (Jobs 221..225)
-- Job 221: Barista Ca Sáng T2-T4-T6 (1 ca đầy 0/2, 1 ca thiếu 2/3)
(2031, 221, CURDATE() + INTERVAL 2 DAY, '07:30:00', '11:30:00', 2), -- 2 Confirmed -> ĐÃ ĐỦ (0/2)
(2032, 221, CURDATE() + INTERVAL 4 DAY, '13:00:00', '17:00:00', 3), -- 1 Confirmed -> ĐANG THIẾU (CÒN 2/3)

-- Job 222: Phúc Long T3-T5-T7 (1 ca thiếu 1/3, 1 ca đầy 0/2)
(2033, 222, CURDATE() + INTERVAL 3 DAY, '18:00:00', '22:30:00', 3), -- 1 Confirmed + 1 Offered -> ĐANG THIẾU (CÒN 1/3)
(2034, 222, CURDATE() + INTERVAL 5 DAY, '11:00:00', '15:00:00', 2), -- 2 Confirmed -> ĐÃ ĐỦ (0/2)

-- Job 223: Bán hàng T7-CN (1 ca thiếu 1/2)
(2035, 223, CURDATE() + INTERVAL 2 DAY, '09:00:00', '17:00:00', 2), -- 1 Confirmed -> ĐANG THIẾU (CÒN 1/2)

-- Job 224: Gia sư cố định tuần (1 ca đầy 0/1, 1 ca thiếu 1/1)
(2036, 224, CURDATE() + INTERVAL 2 DAY, '19:00:00', '21:00:00', 1), -- 1 Confirmed -> ĐÃ ĐỦ (0/1)
(2037, 224, CURDATE() + INTERVAL 4 DAY, '19:00:00', '21:00:00', 1), -- 0 Confirmed -> ĐANG THIẾU (CÒN 1/1)

-- Job 225: CSKH Online T2-T6 (1 ca thiếu 1/2)
(2038, 225, CURDATE() + INTERVAL 5 DAY, '08:30:00', '12:30:00', 2), -- 1 Confirmed -> ĐANG THIẾU (CÒN 1/2)

-- 20.3 PROJECT_DEADLINE: Ca bàn giao / Đợt thực hiện dự án (Jobs 231..235)
-- Job 231: Thiết Kế Menu & Banner (1 ca thiếu 1/2 - APPLY ĐƯỢC!)
(2051, 231, CURDATE() + INTERVAL 14 DAY, '09:00:00', '18:00:00', 2), -- 1 Confirmed -> ĐANG THIẾU (CÒN 1/2 SUẤT)

-- Job 232: Quay Video TikTok (1 ca thiếu 1/2 - APPLY ĐƯỢC!)
(2052, 232, CURDATE() + INTERVAL 20 DAY, '09:00:00', '18:00:00', 2), -- 1 Confirmed -> ĐANG THIẾU (CÒN 1/2 SUẤT)

-- Job 233: Dịch Thuật 50 Trang (1 ca thiếu 2/2 - APPLY ĐƯỢC!)
(2053, 233, CURDATE() + INTERVAL 25 DAY, '09:00:00', '18:00:00', 2), -- 0 Confirmed -> ĐANG THIẾU (CÒN 2/2 SUẤT)

-- Job 234: Chụp Ảnh Món Ăn (1 ca đầy 0/1)
(2054, 234, CURDATE() + INTERVAL 10 DAY, '08:30:00', '12:00:00', 1), -- 1 Confirmed -> ĐÃ ĐỦ SUẤT (0/1)

-- Job 235: Thiết Kế Website Landing Page (1 ca thiếu 1/2 - APPLY ĐƯỢC!)
(2055, 235, CURDATE() + INTERVAL 30 DAY, '09:00:00', '18:00:00', 2)  -- 1 Confirmed -> ĐANG THIẾU (CÒN 1/2 SUẤT)
AS `new_row`
ON DUPLICATE KEY UPDATE `work_date` = `new_row`.`work_date`, `start_time` = `new_row`.`start_time`, `end_time` = `new_row`.`end_time`, `vacancies` = `new_row`.`vacancies`;

-- ----------------------------------------------------------------------------
-- 20b. JOB_RECURRING_SHIFTS (Nhóm ca định kỳ tuần — Dành riêng cho RECURRING_PARTTIME)
--      Gồm cả nhóm ca đã đầy (0 chỗ trống) và nhóm ca đang thiếu người (> 0 chỗ trống)
--      days_of_week: JSON mảng các ngày trong tuần (1=T2, 2=T3, 3=T4, 4=T5, 5=T6, 6=T7, 7=CN)
-- ----------------------------------------------------------------------------
INSERT INTO `job_recurring_shifts` (`id`, `job_id`, `shift_name`, `days_of_week`, `start_time`, `end_time`, `start_date`, `end_date`, `vacancies`, `created_at_utc`) VALUES
-- Job 221: Barista Ca Sáng T2-T4-T6 (Nhóm 3001 ĐÃ ĐỦ, Nhóm 3002 ĐANG THIẾU)
(3001, 221, 'Ca sáng T2-T4-T6 (07:30 - 11:30)', '[1,3,5]', '07:30:00', '11:30:00', CURDATE() + INTERVAL 2 DAY, CURDATE() + INTERVAL 90 DAY, 2, NOW()), -- 2 Confirmed -> ĐÃ ĐỦ (0/2 trống, 100%)
(3002, 221, 'Ca chiều T2-T4-T6 (13:00 - 17:00)', '[1,3,5]', '13:00:00', '17:00:00', CURDATE() + INTERVAL 2 DAY, CURDATE() + INTERVAL 90 DAY, 3, NOW()), -- 1 Confirmed -> ĐANG THIẾU (2/3 trống, 33%)

-- Job 222: Phục Vụ Quán Trà T3-T5-T7 (Nhóm 3003 ĐANG THIẾU, Nhóm 3004 ĐÃ ĐỦ)
(3003, 222, 'Ca tối T3-T5-T7 (18:00 - 22:30)', '[2,4,6]', '18:00:00', '22:30:00', CURDATE() + INTERVAL 3 DAY, CURDATE() + INTERVAL 60 DAY, 3, NOW()), -- 1 Confirmed + 1 Offered -> ĐANG THIẾU (1/3 trống, 67%)
(3004, 222, 'Ca trưa T3-T5-T7 (11:00 - 15:00)', '[2,4,6]', '11:00:00', '15:00:00', CURDATE() + INTERVAL 3 DAY, CURDATE() + INTERVAL 60 DAY, 2, NOW()), -- 2 Confirmed -> ĐÃ ĐỦ (0/2 trống, 100%)

-- Job 223: Bán Hàng & Trực Page Cuối Tuần (Nhóm 3005 ĐANG THIẾU)
(3005, 223, 'Ca Cuối Tuần T7-CN (09:00 - 17:00)', '[6,7]', '09:00:00', '17:00:00', CURDATE() + INTERVAL 1 DAY, CURDATE() + INTERVAL 45 DAY, 2, NOW()), -- 1 Confirmed -> ĐANG THIẾU (1/2 trống, 50%)

-- Job 224: Gia Sư Định Kỳ Cố Định (Nhóm 3006 ĐÃ ĐỦ, Nhóm 3007 ĐANG THIẾU)
(3006, 224, 'Lớp Toán T2-T5 (19:00 - 21:00)', '[1,4]', '19:00:00', '21:00:00', CURDATE() + INTERVAL 2 DAY, CURDATE() + INTERVAL 90 DAY, 1, NOW()), -- 1 Confirmed -> ĐÃ ĐỦ (0/1 trống, 100%)
(3007, 224, 'Lớp Tiếng Anh T3-T6 (19:00 - 21:00)', '[2,5]', '19:00:00', '21:00:00', CURDATE() + INTERVAL 2 DAY, CURDATE() + INTERVAL 90 DAY, 1, NOW()), -- 0 Confirmed -> ĐANG THIẾU (1/1 trống, 0%)

-- Job 225: CSKH Online T2-T6 (Nhóm 3008 ĐANG THIẾU)
(3008, 225, 'Ca hành chính Online T2-T6 (08:30 - 12:30)', '[1,2,3,4,5]', '08:30:00', '12:30:00', CURDATE() + INTERVAL 5 DAY, CURDATE() + INTERVAL 90 DAY, 2, NOW()) -- 1 Confirmed -> ĐANG THIẾU (1/2 trống, 50%)
AS `new_row`
ON DUPLICATE KEY UPDATE `shift_name` = `new_row`.`shift_name`, `days_of_week` = `new_row`.`days_of_week`, `start_time` = `new_row`.`start_time`, `end_time` = `new_row`.`end_time`, `vacancies` = `new_row`.`vacancies`;

-- ----------------------------------------------------------------------------
-- 21. JOB_CANDIDATE_CRITERIA (Tiêu chí tuyển dụng cho đầy đủ 3 loại hình)
-- ----------------------------------------------------------------------------
INSERT INTO `job_candidate_criteria` (`id`, `job_id`, `criterion_name`, `criterion_value`, `is_required`) VALUES
(201, 201, 'Kinh nghiệm Pha chế', 'Từng làm việc tại quán cà phê ít nhất 3 tháng', 1),
(202, 201, 'Thái độ đúng giờ', 'Cam kết không đi muộn, tác phong gọn gàng', 1),
(203, 201, 'Kỹ năng giao tiếp', 'Chào hỏi khách hàng niềm nở, tươi cười', 0),
(204, 204, 'Thành tích học tập Toán', 'Điểm thi Đại học môn Toán từ 8.5 trở lên', 1),
(205, 204, 'Phương pháp sư phạm', 'Kiên nhẫn, giải thích bài tập rõ ràng', 0),
(206, 210, 'Ngoại hình & Tiếng Anh', 'Ngoại hình thanh lịch, giao tiếp tiếng Anh cơ bản', 1),
(207, 221, 'Cam kết thời gian', 'Cam kết làm việc cố định tối thiểu 3 tháng', 1),
(208, 221, 'Kỹ năng pha chế Espresso', 'Biết cân chỉnh shot cà phê và đánh sữa bọt mịn', 0),
(209, 222, 'Tác phong dịch vụ', 'Luôn tuân thủ quy chuẩn phục vụ chuỗi Phúc Long', 1),
(210, 225, 'Kỹ năng giao tiếp Online', 'Giọng nói chuẩn, đánh máy tối thiểu 45 WPM', 1),
(211, 231, 'Portfolio Thiết kế', 'Có sẵn portfolio mẫu menu hoặc ấn phẩm F&B', 1),
(212, 232, 'Kỹ năng Dựng Video Short', 'Thành thạo CapCut/Premiere, có link video triệu view', 1),
(213, 235, 'Kỹ năng Lập trình Web', 'Thành thạo React / Tailwind CSS, Responsive chuẩn', 1)
AS `new_row`
ON DUPLICATE KEY UPDATE `criterion_name` = `new_row`.`criterion_name`, `criterion_value` = `new_row`.`criterion_value`;

-- ----------------------------------------------------------------------------
-- 22. SAVED_JOB (Lưu công việc cho sinh viên test trải nghiệm)
-- ----------------------------------------------------------------------------
INSERT INTO `saved_job` (`jobseeker_id`, `job_id`, `saved_at`) VALUES
('usr-sv-01', 201, NOW() - INTERVAL 1 DAY),
('usr-sv-01', 221, NOW() - INTERVAL 2 DAY),
('usr-sv-01', 231, NOW() - INTERVAL 2 DAY),
('usr-sv-02', 204, NOW() - INTERVAL 1 DAY),
('usr-sv-02', 224, NOW() - INTERVAL 2 DAY),
('usr-sv-02', 232, NOW() - INTERVAL 3 DAY),
('usr-sv-03', 202, NOW() - INTERVAL 4 DAY),
('usr-sv-03', 222, NOW() - INTERVAL 1 DAY),
('usr-sv-04', 210, NOW() - INTERVAL 2 DAY),
('usr-sv-05', 223, NOW() - INTERVAL 1 DAY),
('usr-sv-05', 235, NOW() - INTERVAL 1 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `saved_at` = `new_row`.`saved_at`;

-- ----------------------------------------------------------------------------
-- 23. APPLICATIONS & STATUS HISTORY
--     Phân bổ chính xác cho 3 loại hình, đảm bảo tính toàn vẹn khóa ngoại (job_time_slot_id, job_id)
-- ----------------------------------------------------------------------------
INSERT INTO `applications` (`id`, `jobseeker_id`, `job_id`, `job_time_slot_id`, `job_recurring_shift_id`, `status`, `cover_letter`, `cv_snapshot_url`, `applied_at`, `offered_at`, `offer_expires_at`, `responded_at`, `confirmed_at`, `completed_at`, `status_reason`, `updated_at`) VALUES
-- 23.1 Đơn ứng tuyển SPECIFIC_SHIFT
(201, 'usr-sv-01', 201, 2001, NULL, 'CONFIRMED', 'Em có 1 năm kinh nghiệm Barista, rất mong được làm việc tại The Coffee House.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 12 HOUR, NOW() - INTERVAL 12 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(202, 'usr-sv-02', 201, 2001, NULL, 'CONFIRMED', 'Em đã từng học khóa pha chế cơ bản, sẵn sàng nhận ca sáng.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 10 HOUR, NOW() - INTERVAL 10 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(203, 'usr-sv-03', 201, 2002, NULL, 'CONFIRMED', 'Em có thể làm ca sáng ngày kia suôn sẻ ạ.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() - INTERVAL 8 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(204, 'usr-sv-04', 201, 2002, NULL, 'OFFERED', 'Em đăng ký ca sáng ngày kia.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 2 HOUR, NOW() + INTERVAL 22 HOUR, NULL, NULL, NULL, 'RECRUITER_INVITED', NOW()),
(205, 'usr-sv-01', 201, 2003, NULL, 'CONFIRMED', 'Em đăng ký tiếp ca ngày thứ 3 trong tuần.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 10 HOUR, NOW() + INTERVAL 14 HOUR, NOW() - INTERVAL 4 HOUR, NOW() - INTERVAL 4 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(206, 'usr-sv-01', 202, 2004, NULL, 'CONFIRMED', 'Em muốn đăng ký thêm ca tối phục vụ tại Phúc Long.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 12 HOUR, NOW() + INTERVAL 12 HOUR, NOW() - INTERVAL 6 HOUR, NOW() - INTERVAL 6 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(207, 'usr-sv-02', 202, 2004, NULL, 'CONFIRMED', 'Em chào anh chị, em đăng ký phục vụ bàn ca tối.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 12 HOUR, NOW() + INTERVAL 12 HOUR, NOW() - INTERVAL 5 HOUR, NOW() - INTERVAL 5 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(208, 'usr-sv-03', 202, 2004, NULL, 'CONFIRMED', 'Em có kinh nghiệm bưng bê order món nhanh nhẹn.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 10 HOUR, NOW() + INTERVAL 14 HOUR, NOW() - INTERVAL 3 HOUR, NOW() - INTERVAL 3 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(209, 'usr-sv-04', 202, 2005, NULL, 'CONFIRMED', 'Em xin nhận ca tối ngày thứ 2.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() + INTERVAL 16 HOUR, NOW() - INTERVAL 2 HOUR, NOW() - INTERVAL 2 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(210, 'usr-sv-05', 202, 2005, NULL, 'PENDING', 'Em là sinh viên năm nhất ĐH Thủy Lợi muốn tìm việc làm thêm.', '/sample_cv.pdf', NOW() - INTERVAL 3 HOUR, NULL, NULL, NULL, NULL, NULL, NULL, NOW()),
-- Job 203: Bánh Mì Chảo (Slot 2006 có 1 confirmed -> CÒN 1/2; Slot 2025 có 1 confirmed -> CÒN 1/2; Slot 2027 có 1 confirmed -> ĐÃ ĐỦ 1/1)
(211, 'usr-sv-01', 203, 2006, NULL, 'CONFIRMED', 'Em xin phụ bếp ca sáng bánh mì chảo.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 12 HOUR, NOW() + INTERVAL 12 HOUR, NOW() - INTERVAL 6 HOUR, NOW() - INTERVAL 6 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(226, 'usr-sv-02', 203, 2025, NULL, 'CONFIRMED', 'Em đăng ký phụ bếp ca sáng ngày kia.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 10 HOUR, NOW() + INTERVAL 14 HOUR, NOW() - INTERVAL 4 HOUR, NOW() - INTERVAL 4 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(245, 'usr-sv-03', 203, 2027, NULL, 'CONFIRMED', 'Em xin nhận ca sáng ngày thứ 3 đã kín chỗ.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() + INTERVAL 16 HOUR, NOW() - INTERVAL 2 HOUR, NOW() - INTERVAL 2 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 204: Gia Sư Toán
(212, 'usr-sv-02', 204, 2007, NULL, 'CONFIRMED', 'Em từng đạt giải Nhì Toán tỉnh, rất mong nhận lớp gia sư này.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 12 HOUR, NOW() - INTERVAL 12 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 205: Thu Ngân
(213, 'usr-sv-03', 205, 2009, NULL, 'CONFIRMED', 'Em đăng ký làm thu ngân ca chiều.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 10 HOUR, NOW() + INTERVAL 14 HOUR, NOW() - INTERVAL 4 HOUR, NOW() - INTERVAL 4 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(214, 'usr-sv-05', 205, 2010, NULL, 'CONFIRMED', 'Em có kinh nghiệm dùng máy POS thu ngân.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() - INTERVAL 8 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 206: Bán Hàng Trà
(215, 'usr-sv-04', 206, 2015, NULL, 'CONFIRMED', 'Em muốn thử sức bán hàng quầy trà Phúc Long.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 6 HOUR, NOW() + INTERVAL 18 HOUR, NOW() - INTERVAL 2 HOUR, NOW() - INTERVAL 2 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 208: Rửa Bát
(216, 'usr-sv-02', 208, 2018, NULL, 'CONFIRMED', 'Em nhận ca phụ quán trưa.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() + INTERVAL 16 HOUR, NOW() - INTERVAL 3 HOUR, NOW() - INTERVAL 3 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(217, 'usr-sv-03', 208, 2018, NULL, 'CONFIRMED', 'Em nhận ca dọn bàn trưa cùng bạn.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() + INTERVAL 16 HOUR, NOW() - INTERVAL 3 HOUR, NOW() - INTERVAL 3 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 209: Nhập Liệu
(218, 'usr-sv-01', 209, 2011, NULL, 'CONFIRMED', 'Em đánh máy nhanh 60 WPM, thành thạo Excel văn phòng.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 10 HOUR, NOW() + INTERVAL 14 HOUR, NOW() - INTERVAL 4 HOUR, NOW() - INTERVAL 4 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 210: PG Sự Kiện
(219, 'usr-sv-04', 210, 2014, NULL, 'CONFIRMED', 'Em cao 1m78, từng làm PB cho sự kiện Honda.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() - INTERVAL 8 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(220, 'usr-sv-05', 210, 2014, NULL, 'CONFIRMED', 'Em cao 1m65, giao tiếp tiếng Anh tốt, nụ cười sáng.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 6 HOUR, NOW() - INTERVAL 6 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 211: Trực Đêm
(221, 'usr-sv-02', 211, 2013, NULL, 'CONFIRMED', 'Em sức khỏe tốt, cam kết trực đêm nghiêm túc.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 12 HOUR, NOW() + INTERVAL 12 HOUR, NOW() - INTERVAL 6 HOUR, NOW() - INTERVAL 6 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(222, 'usr-sv-04', 211, 2013, NULL, 'CONFIRMED', 'Em quen thức khuya học bài nên xin làm ca đêm.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 12 HOUR, NOW() + INTERVAL 12 HOUR, NOW() - INTERVAL 4 HOUR, NOW() - INTERVAL 4 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 213: Bánh Mì Mang Đi
(223, 'usr-sv-01', 213, 2021, NULL, 'CONFIRMED', 'Em nhận đóng gói bánh mì buổi sáng.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() + INTERVAL 16 HOUR, NOW() - INTERVAL 2 HOUR, NOW() - INTERVAL 2 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(224, 'usr-sv-03', 213, 2021, NULL, 'CONFIRMED', 'Em làm ca sáng cùng bạn Khánh.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() + INTERVAL 16 HOUR, NOW() - INTERVAL 2 HOUR, NOW() - INTERVAL 2 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 214: Giám Sát Ca (Slot 2023 có 1 confirmed -> CÒN 1/2 SUẤT; Slot 2026 có 1 confirmed -> ĐÃ ĐỦ 0/1)
(225, 'usr-sv-01', 214, 2023, NULL, 'CONFIRMED', 'Em có 1 năm kinh nghiệm giám sát ca tại chuỗi quán cà phê.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 6 HOUR, NOW() - INTERVAL 6 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(227, 'usr-sv-03', 214, 2026, NULL, 'CONFIRMED', 'Em nhận làm giám sát ca tối.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() + INTERVAL 16 HOUR, NOW() - INTERVAL 2 HOUR, NOW() - INTERVAL 2 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- 23.2 Đơn ứng tuyển RECURRING_PARTTIME (Đồng bộ cả job_recurring_shift_id và job_time_slot_id)
-- Job 221 (Nhóm 3001 ĐÃ ĐỦ 2/2, Slot 2031 ĐÃ ĐỦ 2/2)
(228, 'usr-sv-01', 221, 2031, 3001, 'CONFIRMED', 'Em cam kết làm ca sáng T2-T4-T6 cố định suốt học kỳ này.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() - INTERVAL 8 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(229, 'usr-sv-02', 221, 2031, 3001, 'CONFIRMED', 'Em sắp xếp được lịch học cả tuần, sẵn sàng nhận ca T2-T4-T6.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 6 HOUR, NOW() - INTERVAL 6 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 221 (Nhóm 3002 CÒN 2/3, Slot 2032 CÒN 2/3)
(230, 'usr-sv-03', 221, 2032, 3002, 'CONFIRMED', 'Em đăng ký ca chiều T2-T4-T6.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 12 HOUR, NOW() + INTERVAL 12 HOUR, NOW() - INTERVAL 4 HOUR, NOW() - INTERVAL 4 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 222 (Nhóm 3003 CÒN 1/3, Slot 2033 CÒN 1/3)
(231, 'usr-sv-04', 222, 2033, 3003, 'CONFIRMED', 'Em nhận ca tối T3-T5-T7 cố định ạ.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 10 HOUR, NOW() - INTERVAL 10 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(232, 'usr-sv-05', 222, 2033, 3003, 'OFFERED', 'Em muốn làm ca tối Phúc Long.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 2 HOUR, NOW() + INTERVAL 22 HOUR, NULL, NULL, NULL, 'RECRUITER_INVITED', NOW()),

-- Job 222 (Nhóm 3004 ĐÃ ĐỦ 2/2, Slot 2034 ĐÃ ĐỦ 2/2)
(233, 'usr-sv-01', 222, 2034, 3004, 'CONFIRMED', 'Em có kinh nghiệm chuỗi đồ uống, nhận ca trưa T3-T5-T7.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 12 HOUR, NOW() - INTERVAL 12 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),
(234, 'usr-sv-03', 222, 2034, 3004, 'CONFIRMED', 'Em đăng ký ca trưa Phúc Long cùng các bạn.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() - INTERVAL 8 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 223 (Nhóm 3005 CÒN 1/2, Slot 2035 CÒN 1/2)
(235, 'usr-sv-05', 223, 2035, 3005, 'CONFIRMED', 'Em rảnh cả ngày T7 và CN, rất mong được làm việc tại shop.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() + INTERVAL 16 HOUR, NOW() - INTERVAL 2 HOUR, NOW() - INTERVAL 2 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 224 (Nhóm 3006 ĐÃ ĐỦ 1/1, Slot 2036 ĐÃ ĐỦ 1/1)
(236, 'usr-sv-02', 224, 2036, 3006, 'CONFIRMED', 'Em nhận lớp dạy kèm Toán T2 và T5.', '/sample_cv.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 6 HOUR, NOW() - INTERVAL 6 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 225 (Nhóm 3008 CÒN 1/2, Slot 2038 CÒN 1/2)
(237, 'usr-sv-03', 225, 2038, 3008, 'CONFIRMED', 'Em có máy tính và headset, cam kết trực tổng đài đúng giờ.', '/sample_cv.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 10 HOUR, NOW() + INTERVAL 14 HOUR, NOW() - INTERVAL 3 HOUR, NOW() - INTERVAL 3 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- 23.3 Đơn ứng tuyển PROJECT_DEADLINE (Có slot đại diện để sinh viên xem & apply)
-- Job 231 (Slot 2051 chỉ tiêu 2, có 1 Confirmed -> CÒN 1/2 SUẤT - APPLY ĐƯỢC!)
(241, 'usr-sv-01', 231, 2051, NULL, 'CONFIRMED', 'Em gửi portfolio thiết kế menu F&B, rất mong nhận dự án thiết kế này.', '/sample_portfolio.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 10 HOUR, NOW() - INTERVAL 10 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 232 (Slot 2052 chỉ tiêu 2, có 1 Confirmed -> CÒN 1/2 SUẤT - APPLY ĐƯỢC!)
(242, 'usr-sv-02', 232, 2052, NULL, 'CONFIRMED', 'Em có kênh TikTok 50k follower, chuyên quay review đồ uống.', '/sample_portfolio.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 8 HOUR, NOW() + INTERVAL 16 HOUR, NOW() - INTERVAL 2 HOUR, NOW() - INTERVAL 2 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 234 (Slot 2054 chỉ tiêu 1, có 1 Confirmed -> ĐÃ ĐỦ 0/1 SUẤT)
(243, 'usr-sv-03', 234, 2054, NULL, 'CONFIRMED', 'Em có máy ảnh Sony A7III và lens chụp đồ ăn chuyên nghiệp.', '/sample_portfolio.pdf', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 1 DAY, NOW() + INTERVAL 1 DAY, NOW() - INTERVAL 12 HOUR, NOW() - INTERVAL 12 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW()),

-- Job 235 (Slot 2055 chỉ tiêu 2, có 1 Confirmed -> CÒN 1/2 SUẤT - APPLY ĐƯỢC!)
(244, 'usr-sv-02', 235, 2055, NULL, 'CONFIRMED', 'Em là sinh viên IT Bách Khoa, thành thạo React và Tailwind CSS.', '/sample_portfolio.pdf', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 10 HOUR, NOW() + INTERVAL 14 HOUR, NOW() - INTERVAL 4 HOUR, NOW() - INTERVAL 4 HOUR, NULL, 'CANDIDATE_CONFIRMED', NOW())
AS `new_row`
ON DUPLICATE KEY UPDATE `status` = `new_row`.`status`, `status_reason` = `new_row`.`status_reason`, `job_time_slot_id` = `new_row`.`job_time_slot_id`, `job_recurring_shift_id` = `new_row`.`job_recurring_shift_id`;

INSERT INTO `application_status_history` (`id`, `application_id`, `actor_user_id`, `old_status`, `new_status`, `reason_code`, `details`, `created_at`) VALUES
(201, 201, 'usr-rec-01', 'PENDING', 'OFFERED', 'RECRUITER_INVITED', 'Mời ứng viên nhận ca làm', NOW() - INTERVAL 1 DAY),
(202, 201, 'usr-sv-01', 'OFFERED', 'CONFIRMED', 'CANDIDATE_CONFIRMED', 'Ứng viên xác nhận đi làm', NOW() - INTERVAL 12 HOUR),
(203, 202, 'usr-rec-01', 'PENDING', 'OFFERED', 'RECRUITER_INVITED', 'Gửi lời mời nhận ca pha chế', NOW() - INTERVAL 1 DAY),
(204, 202, 'usr-sv-02', 'OFFERED', 'CONFIRMED', 'CANDIDATE_CONFIRMED', 'Ứng viên nhận ca', NOW() - INTERVAL 10 HOUR),
(205, 204, 'usr-rec-01', 'PENDING', 'OFFERED', 'RECRUITER_INVITED', 'Mời phỏng vấn ca sáng', NOW() - INTERVAL 2 HOUR),
(206, 206, 'usr-rec-02', 'PENDING', 'OFFERED', 'RECRUITER_INVITED', 'Mời nhận ca tối Phúc Long', NOW() - INTERVAL 12 HOUR),
(207, 206, 'usr-sv-01', 'OFFERED', 'CONFIRMED', 'CANDIDATE_CONFIRMED', 'Ứng viên đồng ý nhận việc', NOW() - INTERVAL 6 HOUR),
(208, 228, 'usr-rec-01', 'PENDING', 'OFFERED', 'RECRUITER_INVITED', 'Mời nhận lịch cố định T2-T4-T6', NOW() - INTERVAL 1 DAY),
(209, 228, 'usr-sv-01', 'OFFERED', 'CONFIRMED', 'CANDIDATE_CONFIRMED', 'Ứng viên cam kết lịch 3 tháng', NOW() - INTERVAL 8 HOUR),
(210, 229, 'usr-rec-01', 'PENDING', 'OFFERED', 'RECRUITER_INVITED', 'Mời nhận nhóm ca sáng 3001', NOW() - INTERVAL 1 DAY),
(211, 229, 'usr-sv-02', 'OFFERED', 'CONFIRMED', 'CANDIDATE_CONFIRMED', 'Ứng viên xác nhận ca định kỳ', NOW() - INTERVAL 6 HOUR),
(212, 241, 'usr-rec-01', 'PENDING', 'OFFERED', 'RECRUITER_INVITED', 'Đồng ý giao dự án thiết kế Menu', NOW() - INTERVAL 1 DAY),
(213, 241, 'usr-sv-01', 'OFFERED', 'CONFIRMED', 'CANDIDATE_CONFIRMED', 'Ứng viên nhận dự án và cam kết deadline', NOW() - INTERVAL 10 HOUR),
(214, 242, 'usr-rec-02', 'PENDING', 'OFFERED', 'RECRUITER_INVITED', 'Giao dự án quay video TikTok', NOW() - INTERVAL 8 HOUR),
(215, 242, 'usr-sv-02', 'OFFERED', 'CONFIRMED', 'CANDIDATE_CONFIRMED', 'Ứng viên xác nhận bắt đầu quay', NOW() - INTERVAL 2 HOUR)
AS `new_row`
ON DUPLICATE KEY UPDATE `new_status` = `new_row`.`new_status`, `reason_code` = `new_row`.`reason_code`;

-- ----------------------------------------------------------------------------
-- 24. AI_SCREENING_TASKS & APPLICATION_CRITERIA_RESULTS
-- ----------------------------------------------------------------------------
INSERT INTO `ai_screening_tasks` (`id`, `application_id`, `status`, `retry_count`, `worker_id`, `created_at`, `completed_at`) VALUES
(201, 201, 'COMPLETED', 0, 'worker-ai-01', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 2 DAY),
(202, 202, 'COMPLETED', 0, 'worker-ai-01', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 2 DAY),
(203, 206, 'COMPLETED', 0, 'worker-ai-01', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 1 DAY),
(204, 212, 'COMPLETED', 0, 'worker-ai-01', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 2 DAY),
(205, 228, 'COMPLETED', 0, 'worker-ai-01', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 2 DAY),
(206, 241, 'COMPLETED', 0, 'worker-ai-01', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 2 DAY),
(207, 242, 'COMPLETED', 0, 'worker-ai-01', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 1 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `status` = `new_row`.`status`;

INSERT INTO `application_criteria_results` (`id`, `application_id`, `criterion_id`, `match_status`, `ai_reason`, `evaluated_at`) VALUES
(201, 201, 201, 'MATCH', 'Kinh nghiệm 1 năm pha chế tại chuỗi cà phê', NOW() - INTERVAL 2 DAY),
(202, 201, 202, 'MATCH', 'Cam kết đúng giờ làm việc', NOW() - INTERVAL 2 DAY),
(203, 201, 203, 'MATCH', 'Khả năng giao tiếp hòa đồng', NOW() - INTERVAL 2 DAY),
(204, 212, 204, 'MATCH', 'Điểm thi môn Toán THPT đạt 9.2', NOW() - INTERVAL 2 DAY),
(205, 228, 207, 'MATCH', 'Xác nhận cam kết làm việc cố định 3 tháng theo kỳ', NOW() - INTERVAL 2 DAY),
(206, 241, 211, 'MATCH', 'Portfolio thể hiện kỹ năng Photoshop và Illustrator rất tốt', NOW() - INTERVAL 2 DAY),
(207, 242, 212, 'MATCH', 'Có tài khoản TikTok 50k followers và phong cách năng động', NOW() - INTERVAL 1 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `match_status` = `new_row`.`match_status`, `ai_reason` = `new_row`.`ai_reason`;

-- ----------------------------------------------------------------------------
-- 25. REVIEW (Đánh giá sau hoàn thành ca làm / dự án)
-- ----------------------------------------------------------------------------
INSERT INTO `review` (`id`, `application_id`, `recruiter_id`, `jobseeker_id`, `rating`, `comment`, `is_hidden`, `created_at`) VALUES
(201, 201, 'usr-rec-01', 'usr-sv-01', 5, 'Bạn Khánh làm việc rất nhanh nhẹn, pha chế chuẩn vị và thái độ tuyệt vời!', 0, NOW() - INTERVAL 1 DAY),
(202, 206, 'usr-rec-02', 'usr-sv-01', 5, 'Phục vụ bàn chu đáo, order nhanh, khách hàng khen ngợi.', 0, NOW() - INTERVAL 1 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `rating` = `new_row`.`rating`, `comment` = `new_row`.`comment`;

-- ----------------------------------------------------------------------------
-- 26. POSTS, POST_COMMENTS & POST_LIKES (Diễn đàn Cộng đồng — Đủ phân trang)
-- ----------------------------------------------------------------------------
INSERT INTO `posts` (`id`, `user_id`, `content`, `type`, `is_hidden`, `created_at`, `ai_confidence_score`, `ai_moderation_result_json`, `moderation_status`) VALUES
(201, 'usr-sv-01', 'Kinh nghiệm đi làm Barista part-time không lo trễ giờ học: Chào mọi người, sau hơn 1 năm vừa học vừa làm cà phê, mình xin chia sẻ tips sắp xếp thời gian: Luôn đăng ký ca cố định và dùng ma trận lịch rảnh để không bị trùng lịch thi...', 'EXPERIENCE', 0, NOW() - INTERVAL 5 DAY, 99.00, '{"safe":true}', 'PASSED'),
(202, 'usr-sv-02', 'Cảnh giác các chiêu trò lừa đảo tuyển dụng nộp cọc tiền đồng phục: Bất kỳ quán cà phê hoặc công việc văn phòng nào yêu cầu đóng trước 200k-500k tiền hồ sơ hoặc giữ thẻ CCCD thì 100% là lừa đảo nhé!', 'WARNING', 0, NOW() - INTERVAL 4 DAY, 98.50, '{"safe":true}', 'PASSED'),
(203, 'usr-rec-01', 'The Coffee House tuyển dụng sinh viên năng động mùa lễ hội: Chào các bạn sinh viên, The Coffee House đang mở đợt tuyển dụng lớn cho chi nhánh Cầu Giấy và Đống Đa. Hỗ trợ xoay ca linh hoạt theo lịch học.', 'TIP', 0, NOW() - INTERVAL 3 DAY, 97.00, '{"safe":true}', 'PASSED'),
(204, 'usr-sv-04', 'Làm PG/PB sự kiện cuối tuần: Mỗi show sự kiện 1 ngày có thể kiếm 250k - 500k nhưng các bạn cần lưu ý mang giày bệt sơ cua và chuẩn bị sức khỏe vì đứng liên tục 6-8 tiếng nhé.', 'EXPERIENCE', 0, NOW() - INTERVAL 2 DAY, 96.00, '{"safe":true}', 'PASSED'),
(205, 'usr-sv-03', 'Kinh nghiệm phỏng vấn vị trí thu ngân siêu thị mini: Luôn trung thực và nắm vững cách kiểm soát tiền mặt khi bàn giao ca...', 'TIP', 0, NOW() - INTERVAL 1 DAY, 95.00, '{"safe":true}', 'PASSED'),
(206, 'usr-sv-05', 'Top 5 công cụ AI miễn phí hỗ trợ sinh viên làm nội dung Marketing: Canva, CapCut, ChatGPT...', 'TIP', 0, NOW() - INTERVAL 18 HOUR, 98.00, '{"safe":true}', 'PASSED'),
(207, 'usr-rec-02', 'Phúc Long tuyển dụng nhân viên phục vụ bàn ca tối tại Chùa Bộc, chế độ hấp dẫn.', 'TIP', 0, NOW() - INTERVAL 12 HOUR, 96.00, '{"safe":true}', 'PASSED'),
(208, 'usr-sv-01', 'Học Bách Khoa có nên đi làm thêm part-time? Cá nhân mình thấy 15h/tuần là vừa đẹp.', 'EXPERIENCE', 0, NOW() - INTERVAL 8 HOUR, 94.00, '{"safe":true}', 'PASSED'),
(209, 'usr-sv-02', 'Tìm bạn cùng trọ gần Đại học Thủy Lợi / Ngân Hàng, phòng rộng khép kín.', 'TIP', 0, NOW() - INTERVAL 6 HOUR, 92.00, '{"safe":true}', 'PASSED'),
(210, 'usr-sv-04', 'Review công tâm các quán cà phê có không gian tự học đỉnh nhất Cầu Giấy...', 'EXPERIENCE', 0, NOW() - INTERVAL 4 HOUR, 97.00, '{"safe":true}', 'PASSED'),
(211, 'usr-rec-04', 'Tuyển dụng Gia sư Tiếng Anh dạy kèm học sinh cấp 2 khu vực Thanh Xuân, 200k/buổi.', 'TIP', 0, NOW() - INTERVAL 2 HOUR, 95.00, '{"safe":true}', 'PASSED'),
(212, 'usr-rec-06', 'Tuyển người nộp tiền cọc nhận mã gõ captcha tại nhà lương 500k/ngày...', 'WARNING', 1, NOW() - INTERVAL 1 DAY, 15.00, '{"spam":true}', 'HIDDEN')
AS `new_row`
ON DUPLICATE KEY UPDATE `content` = `new_row`.`content`, `moderation_status` = `new_row`.`moderation_status`;

INSERT INTO `post_comments` (`id`, `post_id`, `user_id`, `content`, `is_deleted`, `created_at`) VALUES
(201, 201, 'usr-sv-02', 'Bài viết rất hữu ích, cảm ơn bạn Khánh!', 0, NOW() - INTERVAL 4 DAY),
(202, 201, 'usr-sv-03', 'Cho mình hỏi lúc mới vào học công thức pha chế có khó không bạn?', 0, NOW() - INTERVAL 3 DAY),
(203, 201, 'usr-sv-01', '@usr-sv-03 Quán có sổ tay công thức đào tạo 3 ngày đầu bạn nhé!', 0, NOW() - INTERVAL 3 DAY),
(204, 202, 'usr-sv-04', 'Chuẩn luôn, tuần trước bạn mình vừa suýt bị lừa ở khu Giải Phóng!', 0, NOW() - INTERVAL 3 DAY),
(205, 203, 'usr-sv-01', 'Em vừa nộp hồ sơ ca sáng, mong sớm được anh/chị phản hồi ạ!', 0, NOW() - INTERVAL 2 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `content` = `new_row`.`content`;

INSERT INTO `post_likes` (`post_id`, `user_id`, `created_at`) VALUES
(201, 'usr-sv-02', NOW() - INTERVAL 4 DAY),
(201, 'usr-sv-03', NOW() - INTERVAL 4 DAY),
(201, 'usr-sv-04', NOW() - INTERVAL 3 DAY),
(201, 'usr-sv-05', NOW() - INTERVAL 3 DAY),
(202, 'usr-sv-01', NOW() - INTERVAL 3 DAY),
(202, 'usr-sv-03', NOW() - INTERVAL 3 DAY),
(203, 'usr-sv-01', NOW() - INTERVAL 2 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `created_at` = `new_row`.`created_at`;

-- ----------------------------------------------------------------------------
-- 27. REPORT, MODERATION_RULES & MODERATION_ACTIONS
-- ----------------------------------------------------------------------------
INSERT INTO `report` (`id`, `reporter_id`, `target_type`, `target_id`, `reason`, `status`, `created_at`) VALUES
(201, 'usr-sv-02', 'POST', '212', 'Bài viết lừa đảo việc nhẹ lương cao yêu cầu nạp tiền cọc', 'RESOLVED', NOW() - INTERVAL 1 DAY),
(202, 'usr-sv-01', 'JOB', '218', 'Nhà tuyển dụng không trả lương đúng hẹn sau khi hoàn thành ca làm', 'IN_REVIEW', NOW() - INTERVAL 2 DAY),
(203, 'usr-rec-01', 'USER', 'usr-sv-06', 'Tài khoản ảo spam đơn ứng tuyển liên tục', 'PENDING', NOW() - INTERVAL 6 HOUR),
(204, 'usr-sv-03', 'USER', 'usr-rec-06', 'Đơn vị tuyển dụng có dấu hiệu quấy rối tin nhắn ứng viên', 'ACCEPTED', NOW() - INTERVAL 3 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `status` = `new_row`.`status`;

INSERT INTO `moderation_rules` (`id`, `rule_name`, `rule_scope`, `pattern`, `confidence_threshold`, `moderation_action`, `is_active`, `created_at`, `updated_at`) VALUES
(1, 'Chặn từ khóa Lừa đảo / Đặt cọc tiền', 'ALL', 'đặt cọc|nộp cọc|phí giữ chỗ|việc nhẹ lương cao|gõ mã', 90.00, 'HIDE', 1, NOW(), NOW()),
(2, 'Phát hiện số điện thoại nhạy cảm / Đa cấp', 'POST', '09[0-9]{8}|kết bạn zalo nhận việc', 85.00, 'FLAG', 1, NOW(), NOW()),
(3, 'Kiểm duyệt ngôn từ xúc phạm thô tục', 'ALL', 'lừa đảo|chửi bậy|đồ tồi', 80.00, 'PENDING_REVIEW', 1, NOW(), NOW())
AS `new_row`
ON DUPLICATE KEY UPDATE `rule_name` = `new_row`.`rule_name`;

INSERT INTO `moderation_actions` (`id`, `moderator_id`, `report_id`, `content_type`, `target_id`, `action`, `reason`, `previous_status`, `new_status`, `created_at`) VALUES
(201, 'usr-staff-01', 201, 'POST', '212', 'HIDE', 'Nội dung spam lừa đảo sinh viên', 'ACTIVE', 'HIDDEN', NOW() - INTERVAL 12 HOUR),
(202, 'usr-admin-01', 204, 'USER', 'usr-rec-06', 'BLOCK', 'Vi phạm điều khoản cộng đồng nghiêm trọng', 'ACTIVE', 'BLOCKED', NOW() - INTERVAL 2 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `reason` = `new_row`.`reason`;

-- ----------------------------------------------------------------------------
-- 28. NOTIFICATION & NOTIFICATION_OUTBOX
-- ----------------------------------------------------------------------------
INSERT INTO `notification` (`id`, `user_id`, `source_event_key`, `source_event_type`, `source_application_id`, `notification_type`, `title`, `content`, `is_read`, `created_at`) VALUES
(201, 'usr-sv-01', 'evt-app-offer-201', 'APPLICATION_OFFERED', 202, 'OFFER', 'Bạn nhận được lời mời làm việc từ Phúc Long!', 'Phúc Long Coffee & Tea vừa gửi cho bạn lời mời ca tối ngày mai. Hãy kiểm tra Offer Inbox trước khi hết hạn.', 0, NOW() - INTERVAL 2 HOUR),
(202, 'usr-sv-01', 'evt-app-confirm-201', 'APPLICATION_CONFIRMED', 201, 'CONFIRMATION', 'Xác nhận ca làm việc thành công', 'Bạn đã xác nhận ca làm việc sáng mai tại The Coffee House Xuân Thủy. Chúc bạn có một ca làm việc hiệu quả!', 1, NOW() - INTERVAL 12 HOUR),
(203, 'usr-rec-01', 'evt-new-app-201', 'NEW_APPLICATION', 201, 'APPLICATION', 'Có ứng viên mới ứng tuyển ca làm', 'Ứng viên Bùi Duy Khánh vừa nộp đơn ứng tuyển vị trí Nhân viên Pha chế.', 1, NOW() - INTERVAL 2 DAY),
(204, 'usr-rec-02', 'evt-new-app-202', 'NEW_APPLICATION', 202, 'APPLICATION', 'Có ứng viên mới ứng tuyển ca làm', 'Ứng viên Bùi Duy Khánh vừa ứng tuyển ca tối phục vụ bàn.', 0, NOW() - INTERVAL 1 DAY),
(205, 'usr-sv-02', 'evt-broadcast-201', 'SYSTEM_BROADCAST', NULL, 'BROADCAST', 'Bảo trì hệ thống định kỳ', 'CampusJob sẽ bảo trì nâng cấp máy chủ từ 02:00 đến 04:00 sáng Chủ nhật tuần này.', 0, NOW() - INTERVAL 1 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `title` = `new_row`.`title`, `is_read` = `new_row`.`is_read`;

INSERT INTO `notification_outbox` (`id`, `event_key`, `event_type`, `recipient_user_id`, `application_id`, `notification_id`, `payload_version`, `notification_type`, `title`, `content`, `payload`, `delivery_status`, `attempt_count`, `next_attempt_at`, `delivered_at`, `last_error`, `claim_token`, `claimed_until`, `realtime_delivered_at`, `email_delivered_at`, `created_at`) VALUES
(201, 'outbox-evt-201', 'APPLICATION_OFFERED', 'usr-sv-01', 202, 201, 1, 'OFFER', 'Lời mời làm việc mới', 'Bạn nhận được lời mời làm việc từ Phúc Long', '{"jobTitle":"Phục vụ bàn ca tối","company":"Phúc Long"}', 'SENT', 1, NULL, NOW() - INTERVAL 2 HOUR, NULL, NULL, NULL, NOW() - INTERVAL 2 HOUR, NOW() - INTERVAL 2 HOUR, NOW() - INTERVAL 2 HOUR),
(202, 'outbox-evt-202', 'SYSTEM_BROADCAST', 'usr-sv-02', NULL, 205, 1, 'BROADCAST', 'Thông báo bảo trì', 'CampusJob sẽ bảo trì định kỳ', '{"scope":"ALL"}', 'PENDING', 0, NOW(), NULL, NULL, NULL, NULL, NULL, NULL, NOW() - INTERVAL 1 HOUR),
(203, 'outbox-evt-203', 'APPLICATION_CONFIRMED', 'usr-sv-01', 201, 202, 1, 'CONFIRMATION', 'Xác nhận ca làm', 'Xác nhận thành công ca làm The Coffee House', '{"shiftId":2001}', 'SENT', 1, NULL, NOW() - INTERVAL 12 HOUR, NULL, NULL, NULL, NOW() - INTERVAL 12 HOUR, NOW() - INTERVAL 12 HOUR, NOW() - INTERVAL 12 HOUR),
(204, 'outbox-evt-204', 'EMAIL_VERIFICATION', 'usr-sv-06', NULL, NULL, 1, 'SECURITY', 'Mã xác thực OTP', 'Mã OTP của bạn là 482910', '{"otp":"482910"}', 'FAILED', 3, DATE_ADD(NOW(), INTERVAL 1 HOUR), NULL, 'SMTP Timeout connection to mail server', NULL, NULL, NULL, NULL, NOW() - INTERVAL 2 DAY)
AS `new_row`
ON DUPLICATE KEY UPDATE `delivery_status` = `new_row`.`delivery_status`;

-- ----------------------------------------------------------------------------
-- 29. DAILY_ANALYTICS_SNAPSHOTS (14 ngày gần nhất để vẽ Dashboard)
-- ----------------------------------------------------------------------------
INSERT INTO `daily_analytics_snapshots` (`stats_date`, `jobs_created`, `reports_created`, `calculated_at_utc`) VALUES
(CURDATE() - INTERVAL 13 DAY, 4, 0, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 12 DAY, 6, 1, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 11 DAY, 5, 0, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 10 DAY, 8, 2, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 9 DAY, 7, 0, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 8 DAY, 12, 1, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 7 DAY, 15, 3, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 6 DAY, 10, 0, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 5 DAY, 14, 1, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 4 DAY, 18, 2, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 3 DAY, 16, 1, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 2 DAY, 22, 0, UTC_TIMESTAMP()),
(CURDATE() - INTERVAL 1 DAY, 25, 2, UTC_TIMESTAMP()),
(CURDATE(), 18, 1, UTC_TIMESTAMP())
AS `new_row`
ON DUPLICATE KEY UPDATE `jobs_created` = `new_row`.`jobs_created`, `reports_created` = `new_row`.`reports_created`;

-- ----------------------------------------------------------------------------
-- 30. SYSTEM_LOGS (20 Audit Logs — Đủ phân trang Server-side)
-- ----------------------------------------------------------------------------
INSERT INTO `system_logs` (`id`, `actor_user_id`, `actor_display_name`, `event_type`, `category`, `level`, `message`, `source`, `trace_id`, `request_method`, `request_path`, `status_code`, `duration_milliseconds`, `details_json`, `created_at`) VALUES
(201, 'usr-admin-01', 'Ban Quản Trị Hệ Thống', 'LOGIN_SUCCESS', 'AUTHENTICATION', 'INFORMATION', 'Admin đăng nhập thành công vào trang quản trị', 'AuthService', 'trace-201', 'POST', '/api/auth/login', 200, 125, '{"ip":"::1","role":"ADMIN"}', UTC_TIMESTAMP() - INTERVAL 5 DAY),
(202, 'usr-rec-01', 'The Coffee House Tuyển Dụng', 'LOGIN_SUCCESS', 'AUTHENTICATION', 'INFORMATION', 'Nhà tuyển dụng The Coffee House đăng nhập hệ thống', 'AuthService', 'trace-202', 'POST', '/api/auth/login', 200, 95, '{"ip":"::1"}', UTC_TIMESTAMP() - INTERVAL 4 DAY),
(203, 'usr-rec-01', 'The Coffee House Tuyển Dụng', 'JOB_MODERATION_CHANGED', 'DATA_CHANGE', 'INFORMATION', 'Tạo mới tin tuyển dụng: [GẤP] Nhân viên Pha chế Cà phê (Barista)', 'JobService', 'trace-203', 'POST', '/api/jobs', 201, 310, '{"jobId":201,"urgent":true}', UTC_TIMESTAMP() - INTERVAL 4 DAY),
(204, 'usr-sv-01', 'Bùi Duy Khánh', 'LOGIN_SUCCESS', 'AUTHENTICATION', 'INFORMATION', 'Ứng viên Bùi Duy Khánh đăng nhập thành công', 'AuthService', 'trace-204', 'POST', '/api/auth/login', 200, 110, '{"ip":"::1"}', UTC_TIMESTAMP() - INTERVAL 3 DAY),
(205, 'usr-sv-01', 'Bùi Duy Khánh', 'APPLICATION_CREATED', 'DATA_CHANGE', 'INFORMATION', 'Ứng tuyển thành công ca làm #2001 tại The Coffee House', 'ApplicationService', 'trace-205', 'POST', '/api/applications', 201, 240, '{"shiftId":2001,"jobId":201}', UTC_TIMESTAMP() - INTERVAL 2 DAY),
(206, 'usr-rec-01', 'The Coffee House Tuyển Dụng', 'OFFER_SENT', 'DATA_CHANGE', 'INFORMATION', 'Gửi lời mời nhận việc tới ứng viên Bùi Duy Khánh', 'OfferService', 'trace-206', 'POST', '/api/offers', 200, 180, '{"applicationId":201}', UTC_TIMESTAMP() - INTERVAL 1 DAY),
(207, 'usr-sv-01', 'Bùi Duy Khánh', 'OFFER_CONFIRMED', 'DATA_CHANGE', 'INFORMATION', 'Ứng viên xác nhận đồng ý đi làm ca #2001', 'OfferService', 'trace-207', 'POST', '/api/offers/confirm', 200, 290, '{"applicationId":201}', UTC_TIMESTAMP() - INTERVAL 12 HOUR),
(208, 'usr-staff-01', 'Nguyễn Minh Hiếu (Kiểm Duyệt Viên)', 'MODERATION_ACTION', 'DATA_CHANGE', 'WARNING', 'Ẩn bài viết vi phạm #212 do nghi vấn lừa đảo đa cấp', 'ModerationService', 'trace-208', 'POST', '/api/moderation/actions', 200, 150, '{"postId":212,"action":"HIDE"}', UTC_TIMESTAMP() - INTERVAL 12 HOUR),
(209, 'usr-admin-01', 'Ban Quản Trị Hệ Thống', 'BACKUP_COMPLETED', 'SYSTEM', 'INFORMATION', 'Kích hoạt sao lưu toàn bộ cơ sở dữ liệu thủ công', 'BackupWorker', 'trace-209', 'POST', '/api/admin/backups', 202, 1200, '{"type":"MANUAL"}', UTC_TIMESTAMP() - INTERVAL 10 HOUR),
(210, 'usr-sv-02', 'Nguyễn Minh Hiếu', 'POST_VISIBILITY_CHANGED', 'DATA_CHANGE', 'INFORMATION', 'Cập nhật lại chế độ hiển thị hồ sơ cá nhân', 'ScheduleService', 'trace-210', 'PUT', '/api/seeker/schedule', 200, 85, '{"busySlotsCount":6}', UTC_TIMESTAMP() - INTERVAL 8 HOUR),
(211, 'usr-rec-02', 'Phúc Long Coffee & Tea', 'POSTING_QUOTA_CHANGED', 'DATA_CHANGE', 'INFORMATION', 'Cộng quota tin đăng tuyển dụng ca tối Phúc Long Chùa Bộc', 'JobService', 'trace-211', 'POST', '/api/jobs', 201, 275, '{"jobId":202}', UTC_TIMESTAMP() - INTERVAL 7 HOUR),
(212, 'usr-sv-03', 'Trần Văn Cường', 'AI_POLICY_UPDATED', 'DATA_CHANGE', 'INFORMATION', 'Điều chỉnh trọng số AI Matching: Tăng trọng số Khoảng cách lên 1.5', 'MatchingService', 'trace-212', 'PUT', '/api/seeker/preferences', 200, 95, '{"weightDistance":1.5}', UTC_TIMESTAMP() - INTERVAL 6 HOUR),
(213, 'usr-admin-01', 'Ban Quản Trị Hệ Thống', 'COMMUNITY_POST_FLAGGED', 'SYSTEM', 'INFORMATION', 'Hệ thống AI phát hiện bài viết chứa từ khóa nhạy cảm', 'NotificationService', 'trace-213', 'POST', '/api/admin/notifications/broadcast', 200, 450, '{"targetsCount":15}', UTC_TIMESTAMP() - INTERVAL 5 HOUR),
(214, NULL, 'System Background Worker', 'JOB_COMPLETED', 'SYSTEM', 'INFORMATION', 'Worker NS-14 quét và dọn dẹp các tài khoản chưa xác thực quá 24h', 'UnverifiedAccountPrunerWorker', 'trace-214', NULL, NULL, NULL, 65, '{"scanned":1,"deleted":0}', UTC_TIMESTAMP() - INTERVAL 4 HOUR),
(215, NULL, 'System Background Worker', 'WORKER_STARTED', 'SYSTEM', 'INFORMATION', 'Worker NS-09 khởi động tiến trình quét session token đã hết hạn', 'ExpiredTokenSweeperWorker', 'trace-215', NULL, NULL, NULL, 40, '{"expiredTokensCount":3}', UTC_TIMESTAMP() - INTERVAL 3 HOUR),
(216, 'usr-sv-04', 'Nguyễn Huy Hoàng', 'AI_MODERATION_RESULT', 'DATA_CHANGE', 'INFORMATION', 'Hệ thống AI kiểm duyệt tự động hồ sơ CV ứng viên đạt 95 điểm', 'CvService', 'trace-216', 'GET', '/api/seeker/cv', 200, 110, '{"cvId":204}', UTC_TIMESTAMP() - INTERVAL 2 HOUR),
(217, 'usr-sv-05', 'Phạm Thu Trang', 'REPORT_CREATED', 'DATA_CHANGE', 'INFORMATION', 'Người dùng gửi báo cáo vi phạm nội dung diễn đàn cộng đồng', 'CommunityService', 'trace-217', 'POST', '/api/community/posts', 201, 190, '{"postId":206}', UTC_TIMESTAMP() - INTERVAL 1 HOUR),
(218, 'usr-rec-03', 'Bánh Mì Chảo Cô Ba', 'PAYMENT_STATUS_CHANGED', 'DATA_CHANGE', 'INFORMATION', 'Mua Gói Trải Nghiệm Khởi Đầu qua cổng thanh toán PayOS', 'PaymentService', 'trace-218', 'POST', '/api/packages/purchase', 200, 320, '{"orderCode":20003}', UTC_TIMESTAMP() - INTERVAL 30 MINUTE),
(219, 'usr-admin-01', 'Ban Quản Trị Hệ Thống', 'REPORT_STATUS_CHANGED', 'DATA_CHANGE', 'INFORMATION', 'Xử lý hoàn tất khiếu nại báo cáo vi phạm #201', 'ReportService', 'trace-219', 'PUT', '/api/admin/reports/201', 200, 140, '{"reportId":201,"action":"RESOLVED"}', UTC_TIMESTAMP() - INTERVAL 15 MINUTE),
(220, 'usr-sv-01', 'Bùi Duy Khánh', 'APPLICATION_COMPLETED', 'DATA_CHANGE', 'INFORMATION', 'Xác nhận hoàn thành ca làm việc: Trưởng ca Pha chế', 'WorkExperienceService', 'trace-220', 'POST', '/api/seeker/work-experiences', 201, 210, '{"experienceId":202}', UTC_TIMESTAMP() - INTERVAL 5 MINUTE)
AS `new_row`
ON DUPLICATE KEY UPDATE
  `actor_user_id` = `new_row`.`actor_user_id`,
  `actor_display_name` = `new_row`.`actor_display_name`,
  `event_type` = `new_row`.`event_type`,
  `category` = `new_row`.`category`,
  `level` = `new_row`.`level`,
  `message` = `new_row`.`message`,
  `source` = `new_row`.`source`,
  `trace_id` = `new_row`.`trace_id`,
  `request_method` = `new_row`.`request_method`,
  `request_path` = `new_row`.`request_path`,
  `status_code` = `new_row`.`status_code`,
  `duration_milliseconds` = `new_row`.`duration_milliseconds`,
  `details_json` = `new_row`.`details_json`,
  `created_at` = `new_row`.`created_at`;

-- ----------------------------------------------------------------------------
-- 31. BACKUP_RECORDS & RESTORE_HISTORY
-- ----------------------------------------------------------------------------
INSERT INTO `backup_records` (`id`, `backup_name`, `status`, `created_at`, `requested_by_user_id`, `reason`, `started_at`, `completed_at`, `storage_key`, `size_bytes`, `sha256`, `error_message`, `execution_token`, `lease_until`, `attempt_count`) VALUES
(201, 'backup_campusjob_auto_daily_20261108.sql.gz', 'COMPLETED', NOW() - INTERVAL 2 DAY, NULL, 'Sao lưu tự động định kỳ hàng ngày', NOW() - INTERVAL 2 DAY, NOW() - INTERVAL 2 DAY + INTERVAL 2 MINUTE, 'backups/campusjob_20261108.sql.gz', 4521980, 'a1b2c3d4e5f67890123456789abcdef0123456789abcdef0123456789abcdef0', NULL, 'tok-201', NULL, 1),
(202, 'backup_campusjob_manual_pre_migration_20261109.sql.gz', 'COMPLETED', NOW() - INTERVAL 1 DAY, 'usr-admin-01', 'Sao lưu thủ công trước khi chạy Migration mới', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 1 DAY + INTERVAL 3 MINUTE, 'backups/campusjob_20261109.sql.gz', 4680210, 'b2c3d4e5f67890123456789abcdef0123456789abcdef0123456789abcdef01a', NULL, 'tok-202', NULL, 1),
(203, 'backup_campusjob_scheduled_nightly_20261110.sql.gz', 'COMPLETED', NOW() - INTERVAL 5 HOUR, NULL, 'Sao lưu tự động lúc 02:00 sáng', NOW() - INTERVAL 5 HOUR, NOW() - INTERVAL 5 HOUR + INTERVAL 2 MINUTE, 'backups/campusjob_20261110.sql.gz', 4890120, 'c3d4e5f67890123456789abcdef0123456789abcdef0123456789abcdef01a2b', NULL, 'tok-203', NULL, 1),
(204, 'backup_campusjob_test_failure.sql.gz', 'FAILED', NOW() - INTERVAL 10 HOUR, 'usr-admin-01', 'Test kịch bản sao lưu bị lỗi đĩa đầy', NOW() - INTERVAL 10 HOUR, NOW() - INTERVAL 10 HOUR + INTERVAL 30 SECOND, NULL, 0, NULL, 'Disk space threshold exceeded (Error Code: DISK_FULL)', 'tok-204', NULL, 2)
AS `new_row`
ON DUPLICATE KEY UPDATE `status` = `new_row`.`status`, `error_message` = `new_row`.`error_message`;

INSERT INTO `restore_history` (`id`, `backup_id`, `status`, `requested_by_user_id`, `reason`, `requested_at`, `started_at`, `completed_at`, `error_message`, `target_database`) VALUES
(201, 201, 'COMPLETED', 'usr-admin-01', 'Phục hồi kiểm tra tính toàn vẹn của bản sao lưu tuần trước', NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 1 DAY, NOW() - INTERVAL 1 DAY + INTERVAL 4 MINUTE, NULL, 'campusjob_staging'),
(202, 202, 'COMPLETED', 'usr-admin-01', 'Thử nghiệm khôi phục môi trường Staging', NOW() - INTERVAL 12 HOUR, NOW() - INTERVAL 12 HOUR, NOW() - INTERVAL 12 HOUR + INTERVAL 5 MINUTE, NULL, 'campusjob_test')
AS `new_row`
ON DUPLICATE KEY UPDATE `status` = `new_row`.`status`;

SET SQL_SAFE_UPDATES = 1;
SET FOREIGN_KEY_CHECKS = 1;

-- ============================================================================
-- HOÀN TẤT NẠP DỮ LIỆU MẪU CAMPUSJOB
-- ============================================================================
