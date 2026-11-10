-- ============================================================================
-- CAMPUSJOB (CJS) - SEED 5 SAMPLE RECORDS PER TABLE
-- Database: campusjob (MySQL 8.0+)
-- Character Set: utf8mb4
-- ============================================================================

USE campusjob;

SET NAMES utf8mb4;
SET FOREIGN_KEY_CHECKS = 0;

-- ----------------------------------------------------------------------------
-- 1. roles (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `roles` (`id`, `name`) VALUES
(5, 'GUEST'),
(6, 'STAFF'),
(7, 'COLLABORATOR'),
(8, 'COORDINATOR'),
(9, 'ANALYST')
ON DUPLICATE KEY UPDATE `name` = VALUES(`name`);

-- ----------------------------------------------------------------------------
-- 2. categories (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `categories` (`id`, `name`, `description`) VALUES
(1, 'F&B - Nhà hàng & Quán cà phê', 'Phục vụ, pha chế, thu ngân và phụ bếp tại các quán cà phê, chuỗi đồ uống, nhà hàng.'),
(2, 'Gia sư & Luyện thi', 'Dạy kèm các môn văn hóa phổ thông, ngoại ngữ và kỹ năng tin học cho học sinh sinh viên.'),
(3, 'Bán hàng & Thu ngân', 'Tư vấn bán lẻ, sắp xếp quầy kệ và thu ngân tại siêu thị mini, cửa hàng tiện lợi, shop thời trang.'),
(4, 'Lễ tân & Sự kiện', 'Hỗ trợ check-in sự kiện, PG/PB quảng bá hình ảnh, điều phối khán giả tại hội chợ và rạp phim.'),
(5, 'Văn phòng & Nhập liệu', 'Hỗ trợ hành chính, nhập dữ liệu chứng từ số hóa, trực tổng đài và chăm sóc khách hàng.')
ON DUPLICATE KEY UPDATE `name` = VALUES(`name`), `description` = VALUES(`description`);

-- ----------------------------------------------------------------------------
-- 3. skills (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `skills` (`id`, `name`, `description`) VALUES
(1, 'Pha chế đồ uống (Barista/Bartender)', 'Kỹ năng pha chế cà phê máy, trà sữa, thức uống đá xay và kiểm soát chất lượng nguyên liệu.'),
(2, 'Giao tiếp & Tư vấn khách hàng', 'Khả năng lắng nghe, giải thích sản phẩm và xử lý khiếu nại của khách hàng với thái độ chuyên nghiệp.'),
(3, 'Tiếng Anh giao tiếp', 'Giao tiếp tiếng Anh tự tin trong môi trường làm việc dịch vụ và tiếp đón khách quốc tế.'),
(4, 'Tin học văn phòng & Nhập liệu', 'Thành thạo MS Word, Excel, Google Docs, gõ phím nhanh và xử lý số liệu chính xác.'),
(5, 'Quản lý thời gian & Làm việc nhóm', 'Lập kế hoạch làm việc, đúng giờ ca trực và phối hợp ăn ý với các thành viên trong nhóm.')
ON DUPLICATE KEY UPDATE `name` = VALUES(`name`), `description` = VALUES(`description`);

-- ----------------------------------------------------------------------------
-- 4. time_slots (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `time_slots` (`id`, `start_time`, `end_time`) VALUES
(1, '07:00:00', '11:00:00'),
(2, '11:00:00', '15:00:00'),
(3, '15:00:00', '19:00:00'),
(4, '18:00:00', '22:00:00'),
(5, '08:00:00', '17:00:00')
ON DUPLICATE KEY UPDATE `start_time` = VALUES(`start_time`), `end_time` = VALUES(`end_time`);

-- ----------------------------------------------------------------------------
-- 5. package (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `package` (`id`, `name`, `price`, `normal_post_limit`, `urgent_post_limit`, `duration_days`, `is_active`) VALUES
(1, 'Gói Trải Nghiệm Khởi Đầu', 50000.00, 3, 0, 30, 1),
(2, 'Gói Tiêu Chuẩn Tuyển Dụng', 150000.00, 10, 2, 30, 1),
(3, 'Gói Tuyển Gấp Thần Tốc VIP', 300000.00, 20, 5, 30, 1),
(4, 'Gói Mùa Cao Điểm & Khai Trương', 500000.00, 40, 10, 60, 1),
(5, 'Gói Doanh Nghiệp Không Giới Hạn', 1200000.00, 100, 30, 90, 1)
ON DUPLICATE KEY UPDATE `name` = VALUES(`name`), `price` = VALUES(`price`), `duration_days` = VALUES(`duration_days`);

-- ----------------------------------------------------------------------------
-- 6. users (+5 recruiter accounts, role_id = 4)
-- ----------------------------------------------------------------------------
INSERT INTO `users` (`id`, `username`, `email`, `google_subject`, `password_hash`, `full_name`, `date_of_birth`, `phone_number`, `gender`, `avatar_url`, `account_status`, `email_verified_at`, `phone_verified_at`, `role_id`, `created_at`, `updated_at`) VALUES
('user-rec-01', 'recruiter.coffeehouse', 'hr@thecoffeehouse.vn', NULL, '$2a$11$gfbE3cqKJ.YfDPHFBokz6uk.P2JJFAKmXnRxjPglQS4pitySLBIJW', 'Nguyễn Văn Thịnh (The Coffee House)', '1990-05-15', '0901234561', 'MALE', 'https://images.unsplash.com/photo-1507003211169-0a1dd7228f2d', 'ACTIVE', NOW(), NOW(), 4, NOW(), NOW()),
('user-rec-02', 'recruiter.phuclong', 'tuyendung@phuclong.com.vn', NULL, '$2a$11$gfbE3cqKJ.YfDPHFBokz6uk.P2JJFAKmXnRxjPglQS4pitySLBIJW', 'Trần Thị Thu Thảo (Phúc Long Tea)', '1992-08-20', '0901234562', 'FEMALE', 'https://images.unsplash.com/photo-1494790108377-be9c29b29330', 'ACTIVE', NOW(), NOW(), 4, NOW(), NOW()),
('user-rec-03', 'recruiter.cgv', 'careers@cgv.vn', NULL, '$2a$11$gfbE3cqKJ.YfDPHFBokz6uk.P2JJFAKmXnRxjPglQS4pitySLBIJW', 'Lê Minh Quân (CGV Cinemas)', '1988-12-10', '0901234563', 'MALE', 'https://images.unsplash.com/photo-1500648767791-00dcc994a43e', 'ACTIVE', NOW(), NOW(), 4, NOW(), NOW()),
('user-rec-04', 'recruiter.highlands', 'recruitment@highlands.com.vn', NULL, '$2a$11$gfbE3cqKJ.YfDPHFBokz6uk.P2JJFAKmXnRxjPglQS4pitySLBIJW', 'Phạm Hồng Nhung (Highlands Coffee)', '1994-03-25', '0901234564', 'FEMALE', 'https://images.unsplash.com/photo-1544005313-94ddf0286df2', 'ACTIVE', NOW(), NOW(), 4, NOW(), NOW()),
('user-rec-05', 'recruiter.fpt', 'tuyendung@fptshop.com.vn', NULL, '$2a$11$gfbE3cqKJ.YfDPHFBokz6uk.P2JJFAKmXnRxjPglQS4pitySLBIJW', 'Võ Quốc Huy (FPT Retail)', '1989-10-30', '0901234565', 'MALE', 'https://images.unsplash.com/photo-1472099645785-5658abf4ff4e', 'ACTIVE', NOW(), NOW(), 4, NOW(), NOW())
ON DUPLICATE KEY UPDATE `full_name` = VALUES(`full_name`), `email` = VALUES(`email`);

-- ----------------------------------------------------------------------------
-- 7. recruiter (5 records)
-- Lat Long for SRID 4326: POINT(Latitude Longitude)
-- ----------------------------------------------------------------------------
INSERT INTO `recruiter` (`id`, `company_name`, `company_address`, `location`, `description`, `logo_url`, `website_url`, `is_verified`, `citizen_id_hash`, `citizen_id_masked`, `verified_full_name`, `verified_at`, `privacy_consent_at`) VALUES
('user-rec-01', 'The Coffee House', '86-88 Cao Thắng, Phường 4, Quận 3, TP.HCM', ST_GeomFromText('POINT(10.7718 106.6823)', 4326), 'Chuỗi không gian cà phê trải nghiệm hàng đầu dành cho giới trẻ và sinh viên Việt Nam.', 'https://images.unsplash.com/photo-1501339847302-ac426a4a7cbb', 'https://thecoffeehouse.com', 1, 'hash_rec_01', '079***001', 'Nguyễn Văn Thịnh', NOW(), NOW()),
('user-rec-02', 'Phúc Long Coffee & Tea', '42 Ngô Đức Kế, Bến Nghé, Quận 1, TP.HCM', ST_GeomFromText('POINT(10.7725 106.7046)', 4326), 'Thương hiệu trà và cà phê truyền thống đậm vị Việt với hệ thống cửa hàng trải dài toàn quốc.', 'https://images.unsplash.com/photo-1554118811-1e0d58224f24', 'https://phuclong.com.vn', 1, 'hash_rec_02', '079***002', 'Trần Thị Thu Thảo', NOW(), NOW()),
('user-rec-03', 'CGV Cinemas Việt Nam', 'Tầng 5 Vạn Hạnh Mall, 11 Sư Vạn Hạnh, Quận 10, TP.HCM', ST_GeomFromText('POINT(10.7681 106.6685)', 4326), 'Cụm rạp chiếu phim hiện đại tiêu chuẩn quốc tế mang đến trải nghiệm điện ảnh đỉnh cao.', 'https://images.unsplash.com/photo-1489599849927-2ee91cede3ba', 'https://cgv.vn', 1, 'hash_rec_03', '079***003', 'Lê Minh Quân', NOW(), NOW()),
('user-rec-04', 'Highlands Coffee', '135 Nguyễn Huệ, Bến Nghé, Quận 1, TP.HCM', ST_GeomFromText('POINT(10.7741 106.7029)', 4326), 'Thương hiệu cà phê phục vụ nhanh nổi tiếng và gắn liền với lối sống năng động của người Việt.', 'https://images.unsplash.com/photo-1559925393-8be0ec4767c8', 'https://highlandscoffee.com.vn', 1, 'hash_rec_04', '079***004', 'Phạm Hồng Nhung', NOW(), NOW()),
('user-rec-05', 'FPT Retail', '261-263 Khánh Hội, Phường 2, Quận 4, TP.HCM', ST_GeomFromText('POINT(10.7584 106.6997)', 4326), 'Hệ thống chuỗi bán lẻ thiết bị công nghệ kỹ thuật số và phụ kiện chính hãng hàng đầu.', 'https://images.unsplash.com/photo-1526738549149-8e07eca6c147', 'https://fptshop.com.vn', 1, 'hash_rec_05', '079***005', 'Võ Quốc Huy', NOW(), NOW())
ON DUPLICATE KEY UPDATE `company_name` = VALUES(`company_name`), `company_address` = VALUES(`company_address`);

-- ----------------------------------------------------------------------------
-- 8. jobseeker (+5 records for user-sv-01 to user-sv-05)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker` (`id`, `address`, `location`, `self_introduction`, `profile_visibility`, `published_at`) VALUES
('user-sv-01', 'Ký túc xá Khu B ĐHQG, Dĩ An, Bình Dương', ST_GeomFromText('POINT(10.8753 106.8031)', 4326), 'Sinh viên năm 2 năng động, đam mê ngành dịch vụ F&B và chăm sóc khách hàng.', 'PUBLIC', NOW()),
('user-sv-02', 'Quận 10, TP.HCM', ST_GeomFromText('POINT(10.7723 106.6668)', 4326), 'Sinh viên năm 3 ngành CNTT, tìm việc part-time nhập liệu, hỗ trợ kỹ thuật và quản trị dữ liệu.', 'PUBLIC', NOW()),
('user-sv-03', 'Quận Bình Thạnh, TP.HCM', ST_GeomFromText('POINT(10.8035 106.7118)', 4326), 'Sinh viên năm 1 đam mê pha chế, từng có 6 tháng làm Barista tại chuỗi quán cà phê địa phương.', 'PUBLIC', NOW()),
('user-sv-04', 'Quận 5, TP.HCM', ST_GeomFromText('POINT(10.7547 106.6622)', 4326), 'Sinh viên chuyên ngành Sư phạm Toán, có kinh nghiệm gia sư dạy kèm cho học sinh cấp 2 và cấp 3.', 'PUBLIC', NOW()),
('user-sv-05', 'Quận Tân Bình, TP.HCM', ST_GeomFromText('POINT(10.7963 106.6541)', 4326), 'Nhiệt huyết, tự tin trong giao tiếp tiếng Anh, mong muốn tham gia công việc sự kiện và lễ tân.', 'PUBLIC', NOW())
ON DUPLICATE KEY UPDATE `address` = VALUES(`address`), `self_introduction` = VALUES(`self_introduction`);

-- ----------------------------------------------------------------------------
-- 9. jobseeker_skills (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_skills` (`jobseeker_id`, `skill_id`, `proficiency_level`) VALUES
('user-sv-01', 2, 'ADVANCED'),
('user-sv-02', 4, 'ADVANCED'),
('user-sv-03', 1, 'INTERMEDIATE'),
('user-sv-04', 5, 'ADVANCED'),
('user-sv-05', 3, 'ADVANCED')
ON DUPLICATE KEY UPDATE `proficiency_level` = VALUES(`proficiency_level`);

-- ----------------------------------------------------------------------------
-- 10. jobseeker_cv (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_cv` (`id`, `jobseeker_id`, `file_url`, `original_file_name`, `uploaded_at`) VALUES
(1, 'user-sv-01', 'https://campusjob.storage/cv/cv_tranthimailan.pdf', 'CV_Tran_Thi_Mai_Lan.pdf', NOW()),
(2, 'user-sv-02', 'https://campusjob.storage/cv/cv_lehoangnam.pdf', 'CV_Le_Hoang_Nam_IT.pdf', NOW()),
(3, 'user-sv-03', 'https://campusjob.storage/cv/cv_phamducanh.pdf', 'CV_Pham_Duc_Anh_Barista.pdf', NOW()),
(4, 'user-sv-04', 'https://campusjob.storage/cv/cv_vuthutrang.pdf', 'CV_Vu_Thu_Trang_Tutor.pdf', NOW()),
(5, 'user-sv-05', 'https://campusjob.storage/cv/cv_dangquochuy.pdf', 'CV_Dang_Quoc_Huy_Event.pdf', NOW())
ON DUPLICATE KEY UPDATE `file_url` = VALUES(`file_url`), `original_file_name` = VALUES(`original_file_name`);

-- ----------------------------------------------------------------------------
-- 11. jobseeker_portfolio_media (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_portfolio_media` (`id`, `jobseeker_id`, `media_type`, `media_url`, `caption`, `display_order`) VALUES
(1, 'user-sv-01', 'IMAGE', 'https://images.unsplash.com/photo-1517256064527-09c73fc73e38', 'Ảnh hoạt động tình nguyện Tiếp sức mùa thi 2025', 1),
(2, 'user-sv-02', 'LINK', 'https://github.com/lehoangnam-dev', 'Trang GitHub các dự án mã nguồn mở cá nhân', 1),
(3, 'user-sv-03', 'IMAGE', 'https://images.unsplash.com/photo-1509785307050-d4066910ec1e', 'Chứng chỉ khóa học Latte Art chuyên nghiệp', 1),
(4, 'user-sv-04', 'IMAGE', 'https://images.unsplash.com/photo-1434030216411-0b793f4b4173', 'Chứng nhận sinh viên 5 tốt cấp trường', 1),
(5, 'user-sv-05', 'VIDEO', 'https://youtube.com/watch?v=sample_intro_huy', 'Video giới thiệu bản thân 60 giây bằng Tiếng Anh', 1)
ON DUPLICATE KEY UPDATE `media_url` = VALUES(`media_url`), `caption` = VALUES(`caption`);

-- ----------------------------------------------------------------------------
-- 12. jobseeker_preferences (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_preferences` (`jobseeker_id`, `expected_salary_min`, `max_distance_km`, `weight_distance`, `weight_salary`, `weight_category`) VALUES
('user-sv-01', 25000.00, 10.00, 1.20, 1.00, 1.50),
('user-sv-02', 30000.00, 15.00, 1.00, 1.50, 1.20),
('user-sv-03', 28000.00, 8.00, 1.50, 1.00, 1.20),
('user-sv-04', 50000.00, 12.00, 1.00, 1.80, 1.00),
('user-sv-05', 35000.00, 20.00, 0.80, 1.20, 1.60)
ON DUPLICATE KEY UPDATE `expected_salary_min` = VALUES(`expected_salary_min`), `max_distance_km` = VALUES(`max_distance_km`);

-- ----------------------------------------------------------------------------
-- 13. jobseeker_preferred_categories (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_preferred_categories` (`jobseeker_id`, `category_id`) VALUES
('user-sv-01', 1),
('user-sv-02', 5),
('user-sv-03', 1),
('user-sv-04', 2),
('user-sv-05', 4)
ON DUPLICATE KEY UPDATE `category_id` = VALUES(`category_id`);

-- ----------------------------------------------------------------------------
-- 14. jobseeker_schedules (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_schedules` (`id`, `jobseeker_id`, `day_of_week`) VALUES
(1, 'user-sv-01', 'MONDAY'),
(2, 'user-sv-02', 'TUESDAY'),
(3, 'user-sv-03', 'WEDNESDAY'),
(4, 'user-sv-04', 'THURSDAY'),
(5, 'user-sv-05', 'SATURDAY')
ON DUPLICATE KEY UPDATE `day_of_week` = VALUES(`day_of_week`);

-- ----------------------------------------------------------------------------
-- 15. jobseeker_busy_slots (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_busy_slots` (`schedule_id`, `time_slot_id`) VALUES
(1, 1),
(2, 2),
(3, 3),
(4, 4),
(5, 5)
ON DUPLICATE KEY UPDATE `time_slot_id` = VALUES(`time_slot_id`);

-- ----------------------------------------------------------------------------
-- 16. jobseeker_specific_busy_dates (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker_specific_busy_dates` (`id`, `jobseeker_id`, `busy_date`, `time_slot_id`, `note`) VALUES
(1, 'user-sv-01', '2026-11-15', 1, 'Bận thi giữa kỳ môn Kinh tế vi mô'),
(2, 'user-sv-02', '2026-11-16', 2, 'Lịch học quân sự tập trung tại trung tâm GDQP'),
(3, 'user-sv-03', '2026-11-17', 3, 'Về quê thăm gia đình có việc hiếu hỉ'),
(4, 'user-sv-04', '2026-11-18', 4, 'Bảo vệ bài tập lớn môn Đại số tuyến tính'),
(5, 'user-sv-05', '2026-11-19', 5, 'Tham gia ngày hội hiến máu nhân đạo tại trường ĐH')
ON DUPLICATE KEY UPDATE `busy_date` = VALUES(`busy_date`), `note` = VALUES(`note`);

-- ----------------------------------------------------------------------------
-- 17. recruiter_quotas (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `recruiter_quotas` (`recruiter_id`, `normal_posts_remaining`, `urgent_posts_remaining`) VALUES
('user-rec-01', 15, 3),
('user-rec-02', 20, 5),
('user-rec-03', 8, 1),
('user-rec-04', 25, 6),
('user-rec-05', 12, 2)
ON DUPLICATE KEY UPDATE `normal_posts_remaining` = VALUES(`normal_posts_remaining`), `urgent_posts_remaining` = VALUES(`urgent_posts_remaining`);

-- ----------------------------------------------------------------------------
-- 18. recruiter_package_purchase (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `recruiter_package_purchase` (`id`, `recruiter_id`, `package_id`, `order_code`, `payment_status`, `price_paid`, `purchased_at`) VALUES
(1, 'user-rec-01', 2, 100000001, 'PAID', 150000.00, DATE_SUB(NOW(), INTERVAL 10 DAY)),
(2, 'user-rec-02', 3, 100000002, 'PAID', 300000.00, DATE_SUB(NOW(), INTERVAL 8 DAY)),
(3, 'user-rec-03', 1, 100000003, 'PAID', 50000.00, DATE_SUB(NOW(), INTERVAL 6 DAY)),
(4, 'user-rec-04', 4, 100000004, 'PAID', 500000.00, DATE_SUB(NOW(), INTERVAL 4 DAY)),
(5, 'user-rec-05', 2, 100000005, 'PAID', 150000.00, DATE_SUB(NOW(), INTERVAL 2 DAY))
ON DUPLICATE KEY UPDATE `payment_status` = VALUES(`payment_status`), `price_paid` = VALUES(`price_paid`);

-- ----------------------------------------------------------------------------
-- 19. recruiter_quota_ledger (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `recruiter_quota_ledger` (`id`, `recruiter_id`, `purchase_id`, `job_id`, `quota_type`, `quantity_change`, `reason`, `created_at`) VALUES
(1, 'user-rec-01', 1, NULL, 'NORMAL', 10, 'PACKAGE_PURCHASE', DATE_SUB(NOW(), INTERVAL 10 DAY)),
(2, 'user-rec-02', 2, NULL, 'NORMAL', 20, 'PACKAGE_PURCHASE', DATE_SUB(NOW(), INTERVAL 8 DAY)),
(3, 'user-rec-03', 3, NULL, 'NORMAL', 3, 'PACKAGE_PURCHASE', DATE_SUB(NOW(), INTERVAL 6 DAY)),
(4, 'user-rec-04', 4, NULL, 'URGENT', 10, 'PACKAGE_PURCHASE', DATE_SUB(NOW(), INTERVAL 4 DAY)),
(5, 'user-rec-05', 5, NULL, 'NORMAL', 10, 'PACKAGE_PURCHASE', DATE_SUB(NOW(), INTERVAL 2 DAY))
ON DUPLICATE KEY UPDATE `quantity_change` = VALUES(`quantity_change`), `reason` = VALUES(`reason`);

-- ----------------------------------------------------------------------------
-- 20. payment_events (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `payment_events` (`id`, `purchase_id`, `provider_event_id`, `payload`, `processed`, `created_at`) VALUES
(1, 1, 'EVT_PAYOS_001', '{"orderCode": 100000001, "amount": 150000, "status": "PAID", "gateway": "PAYOS"}', 1, DATE_SUB(NOW(), INTERVAL 10 DAY)),
(2, 2, 'EVT_PAYOS_002', '{"orderCode": 100000002, "amount": 300000, "status": "PAID", "gateway": "PAYOS"}', 1, DATE_SUB(NOW(), INTERVAL 8 DAY)),
(3, 3, 'EVT_PAYOS_003', '{"orderCode": 100000003, "amount": 50000, "status": "PAID", "gateway": "PAYOS"}', 1, DATE_SUB(NOW(), INTERVAL 6 DAY)),
(4, 4, 'EVT_PAYOS_004', '{"orderCode": 100000004, "amount": 500000, "status": "PAID", "gateway": "PAYOS"}', 1, DATE_SUB(NOW(), INTERVAL 4 DAY)),
(5, 5, 'EVT_PAYOS_005', '{"orderCode": 100000005, "amount": 150000, "status": "PAID", "gateway": "PAYOS"}', 1, DATE_SUB(NOW(), INTERVAL 2 DAY))
ON DUPLICATE KEY UPDATE `processed` = VALUES(`processed`), `payload` = VALUES(`payload`);

-- ----------------------------------------------------------------------------
-- 21. jobs (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `jobs` (`id`, `recruiter_id`, `category_id`, `title`, `description`, `requirements`, `urgent`, `address`, `location`, `salary`, `job_status`, `is_hidden`, `ai_moderation_status`, `ai_confidence_score`, `manager_moderation_status`, `version`, `ai_moderation_result_json`, `created_at`, `expired_at`) VALUES
(1, 'user-rec-01', 1, 'Nhân viên Phục vụ Part-time The Coffee House', 'Chào đón và phục vụ khách hàng chu đáo, dọn dẹp bàn ghế và giữ gìn vệ sinh không gian sảnh quán luôn thoáng mát, gọn gàng.', 'Sinh viên nhanh nhẹn, trung thực, có thái độ làm việc nhiệt tình và gắn bó ít nhất 3 tháng. Không yêu cầu kinh nghiệm.', 0, '86 Cao Thắng, Phường 4, Quận 3, TP.HCM', ST_GeomFromText('POINT(10.7718 106.6823)', 4326), 25000.00, 'OPEN', 0, 'APPROVED', 98.50, 'APPROVED', 'a0000001-0000-0000-0000-000000000001', '{"verdict": "CLEAN", "categories": []}', DATE_SUB(NOW(), INTERVAL 5 DAY), DATE_ADD(NOW(), INTERVAL 30 DAY)),
(2, 'user-rec-02', 1, 'Barista Pha Chế Phúc Long Tea & Coffee', 'Pha chế các dòng trà sữa, trà trái cây và cà phê theo đúng định lượng công thức chuẩn của thương hiệu Phúc Long.', 'Ưu tiên ứng viên có chứng chỉ hoặc kinh nghiệm làm việc pha chế thực tế từ 3 tháng trở lên.', 1, '42 Ngô Đức Kế, Bến Nghé, Quận 1, TP.HCM', ST_GeomFromText('POINT(10.7725 106.7046)', 4326), 30000.00, 'OPEN', 0, 'APPROVED', 99.00, 'APPROVED', 'a0000002-0000-0000-0000-000000000002', '{"verdict": "CLEAN", "categories": []}', DATE_SUB(NOW(), INTERVAL 4 DAY), DATE_ADD(NOW(), INTERVAL 30 DAY)),
(3, 'user-rec-03', 4, 'Nhân viên Soát vé & Hướng dẫn Cụm rạp CGV', 'Soát vé xem phim tại cửa vào, hỗ trợ hướng dẫn khán giả tìm đúng phòng chiếu, kiểm tra trật tự và an toàn rạp chiếu.', 'Ngoại hình sáng, giao tiếp tự tin, có thể làm việc linh hoạt vào các buổi tối hoặc các ngày cuối tuần.', 0, '11 Sư Vạn Hạnh, Quận 10, TP.HCM', ST_GeomFromText('POINT(10.7681 106.6685)', 4326), 27000.00, 'OPEN', 0, 'APPROVED', 95.00, 'APPROVED', 'a0000003-0000-0000-0000-000000000003', '{"verdict": "CLEAN", "categories": []}', DATE_SUB(NOW(), INTERVAL 3 DAY), DATE_ADD(NOW(), INTERVAL 30 DAY)),
(4, 'user-rec-04', 3, 'Thu ngân & Bán hàng Highlands Coffee', 'Tiếp nhận order món từ khách, tính tiền và in hóa đơn chính xác, hỗ trợ bàn giao đồ uống cho khách hàng niềm nở.', 'Cẩn thận, tính toán nhanh, trung thực, hòa đồng và có trách nhiệm bảo quản tốt quầy thu ngân.', 0, '135 Nguyễn Huệ, Bến Nghé, Quận 1, TP.HCM', ST_GeomFromText('POINT(10.7741 106.7029)', 4326), 26000.00, 'OPEN', 0, 'APPROVED', 97.20, 'APPROVED', 'a0000004-0000-0000-0000-000000000004', '{"verdict": "CLEAN", "categories": []}', DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_ADD(NOW(), INTERVAL 30 DAY)),
(5, 'user-rec-05', 5, 'Cộng tác viên Nhập liệu & Hỗ trợ kỹ thuật FPT Shop', 'Nhập liệu thông số linh kiện, kiểm tra mã sản phẩm, hỗ trợ khách hàng dán kính cường lực và cài đặt ứng dụng cơ bản.', 'Biết sử dụng máy tính thành thạo, cẩn thận, ham học hỏi, ưu tiên sinh viên đang theo học ngành CNTT/Kỹ thuật.', 1, '261 Khánh Hội, Phường 2, Quận 4, TP.HCM', ST_GeomFromText('POINT(10.7584 106.6997)', 4326), 32000.00, 'OPEN', 0, 'APPROVED', 96.80, 'APPROVED', 'a0000005-0000-0000-0000-000000000005', '{"verdict": "CLEAN", "categories": []}', DATE_SUB(NOW(), INTERVAL 1 DAY), DATE_ADD(NOW(), INTERVAL 30 DAY))
ON DUPLICATE KEY UPDATE `title` = VALUES(`title`), `description` = VALUES(`description`);

-- ----------------------------------------------------------------------------
-- 22. job_time_slots (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `job_time_slots` (`id`, `job_id`, `work_date`, `start_time`, `end_time`, `vacancies`) VALUES
(1, 1, DATE_ADD(CURDATE(), INTERVAL 3 DAY), '07:00:00', '12:00:00', 3),
(2, 2, DATE_ADD(CURDATE(), INTERVAL 4 DAY), '12:00:00', '17:00:00', 2),
(3, 3, DATE_ADD(CURDATE(), INTERVAL 5 DAY), '17:00:00', '22:00:00', 4),
(4, 4, DATE_ADD(CURDATE(), INTERVAL 6 DAY), '08:00:00', '13:00:00', 2),
(5, 5, DATE_ADD(CURDATE(), INTERVAL 7 DAY), '13:00:00', '18:00:00', 3)
ON DUPLICATE KEY UPDATE `work_date` = VALUES(`work_date`), `vacancies` = VALUES(`vacancies`);

-- ----------------------------------------------------------------------------
-- 23. job_required_skills (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `job_required_skills` (`job_id`, `skill_id`, `minimum_level`) VALUES
(1, 2, 'BEGINNER'),
(2, 1, 'INTERMEDIATE'),
(3, 2, 'BEGINNER'),
(4, 4, 'BEGINNER'),
(5, 4, 'INTERMEDIATE')
ON DUPLICATE KEY UPDATE `minimum_level` = VALUES(`minimum_level`);

-- ----------------------------------------------------------------------------
-- 24. job_candidate_criteria (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `job_candidate_criteria` (`id`, `job_id`, `criterion_name`, `criterion_value`, `is_required`) VALUES
(1, 1, 'Độ tuổi', 'Từ 18 đến 25 tuổi', 1),
(2, 2, 'Kinh nghiệm pha chế', 'Tối thiểu 3 tháng tại chuỗi quán cà phê hoặc F&B', 1),
(3, 3, 'Trình độ ngoại ngữ', 'Tiếng Anh giao tiếp cơ bản đón tiếp khách', 0),
(4, 4, 'Thời gian làm việc', 'Cam kết làm việc tối thiểu 3 ca/tuần', 1),
(5, 5, 'Kỹ năng máy tính', 'Đánh máy văn bản đạt tốc độ từ 40 từ/phút trở lên', 0)
ON DUPLICATE KEY UPDATE `criterion_name` = VALUES(`criterion_name`), `criterion_value` = VALUES(`criterion_value`);

-- ----------------------------------------------------------------------------
-- 25. applications (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `applications` (`id`, `jobseeker_id`, `job_id`, `job_time_slot_id`, `status`, `cover_letter`, `cv_snapshot_url`, `applied_at`, `offered_at`, `offer_expires_at`, `responded_at`, `confirmed_at`, `completed_at`, `status_reason`, `updated_at`) VALUES
(1, 'user-sv-01', 1, 1, 'CONFIRMED', 'Em rất mong muốn được trải nghiệm môi trường làm việc chuyên nghiệp tại The Coffee House.', 'https://campusjob.storage/cv/cv_tranthimailan.pdf', DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_SUB(NOW(), INTERVAL 1 DAY), DATE_ADD(NOW(), INTERVAL 1 DAY), DATE_SUB(NOW(), INTERVAL 12 HOUR), DATE_SUB(NOW(), INTERVAL 12 HOUR), NULL, 'CANDIDATE_ACCEPTED', DATE_SUB(NOW(), INTERVAL 12 HOUR)),
(2, 'user-sv-02', 5, 5, 'PENDING', 'Em là sinh viên ngành CNTT muốn ứng tuyển vị trí hỗ trợ kỹ thuật và nhập liệu linh kiện.', 'https://campusjob.storage/cv/cv_lehoangnam.pdf', DATE_SUB(NOW(), INTERVAL 1 DAY), NULL, NULL, NULL, NULL, NULL, NULL, DATE_SUB(NOW(), INTERVAL 1 DAY)),
(3, 'user-sv-03', 2, 2, 'OFFERED', 'Em đã có kinh nghiệm pha chế 6 tháng tại quán trà sữa địa phương và mong muốn học hỏi thêm tại Phúc Long.', 'https://campusjob.storage/cv/cv_phamducanh.pdf', DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_SUB(NOW(), INTERVAL 2 HOUR), DATE_ADD(NOW(), INTERVAL 10 HOUR), NULL, NULL, NULL, 'OFFER_EXTENDED', DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(4, 'user-sv-04', 3, 3, 'PENDING', 'Em tự tin với khả năng giao tiếp thân thiện và sắp xếp công việc chu đáo, cẩn thận.', 'https://campusjob.storage/cv/cv_vuthutrang.pdf', DATE_SUB(NOW(), INTERVAL 1 DAY), NULL, NULL, NULL, NULL, NULL, NULL, DATE_SUB(NOW(), INTERVAL 1 DAY)),
(5, 'user-sv-05', 4, 4, 'CONFIRMED', 'Em mong muốn thử sức tại vị trí thu ngân và học hỏi kỹ năng phục vụ khách hàng tại Highlands Coffee.', 'https://campusjob.storage/cv/cv_dangquochuy.pdf', DATE_SUB(NOW(), INTERVAL 3 DAY), DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_ADD(NOW(), INTERVAL 1 DAY), DATE_SUB(NOW(), INTERVAL 20 HOUR), DATE_SUB(NOW(), INTERVAL 20 HOUR), NULL, 'CANDIDATE_ACCEPTED', DATE_SUB(NOW(), INTERVAL 20 HOUR))
ON DUPLICATE KEY UPDATE `status` = VALUES(`status`), `cover_letter` = VALUES(`cover_letter`);

-- ----------------------------------------------------------------------------
-- 26. application_status_history (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `application_status_history` (`id`, `application_id`, `actor_user_id`, `old_status`, `new_status`, `reason_code`, `details`, `created_at`) VALUES
(1, 1, 'user-sv-01', NULL, 'PENDING', 'SUBMITTED', 'Ứng viên nộp hồ sơ ứng tuyển trực tuyến', DATE_SUB(NOW(), INTERVAL 2 DAY)),
(2, 1, 'user-rec-01', 'PENDING', 'OFFERED', 'INTERVIEW_PASSED', 'Nhà tuyển dụng gửi lời mời làm việc ca sáng', DATE_SUB(NOW(), INTERVAL 1 DAY)),
(3, 1, 'user-sv-01', 'OFFERED', 'CONFIRMED', 'CANDIDATE_ACCEPTED', 'Ứng viên chấp nhận lời mời làm việc ca sáng', DATE_SUB(NOW(), INTERVAL 12 HOUR)),
(4, 3, 'user-rec-02', 'PENDING', 'OFFERED', 'EXTENDED_OFFER', 'Gửi lời mời nhận việc vị trí Barista ca chiều', DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(5, 5, 'user-sv-05', 'OFFERED', 'CONFIRMED', 'CANDIDATE_ACCEPTED', 'Ứng viên xác nhận ca thu ngân Highlands Coffee', DATE_SUB(NOW(), INTERVAL 20 HOUR))
ON DUPLICATE KEY UPDATE `details` = VALUES(`details`);

-- ----------------------------------------------------------------------------
-- 27. saved_job (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `saved_job` (`jobseeker_id`, `job_id`, `saved_at`) VALUES
('user-sv-01', 2, DATE_SUB(NOW(), INTERVAL 2 DAY)),
('user-sv-02', 1, DATE_SUB(NOW(), INTERVAL 2 DAY)),
('user-sv-03', 4, DATE_SUB(NOW(), INTERVAL 1 DAY)),
('user-sv-04', 5, DATE_SUB(NOW(), INTERVAL 1 DAY)),
('user-sv-05', 3, NOW())
ON DUPLICATE KEY UPDATE `saved_at` = VALUES(`saved_at`);

-- ----------------------------------------------------------------------------
-- 28. ai_screening_tasks (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `ai_screening_tasks` (`id`, `application_id`, `status`, `retry_count`, `next_retry_at`, `worker_id`, `locked_until`, `last_error`, `created_at`, `started_at`, `completed_at`, `updated_at`) VALUES
(1, 1, 'COMPLETED', 0, NULL, 'worker-ai-01', NULL, NULL, DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_SUB(NOW(), INTERVAL 2 DAY)),
(2, 2, 'COMPLETED', 0, NULL, 'worker-ai-01', NULL, NULL, DATE_SUB(NOW(), INTERVAL 1 DAY), DATE_SUB(NOW(), INTERVAL 1 DAY), DATE_SUB(NOW(), INTERVAL 1 DAY), DATE_SUB(NOW(), INTERVAL 1 DAY)),
(3, 3, 'COMPLETED', 0, NULL, 'worker-ai-02', NULL, NULL, DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_SUB(NOW(), INTERVAL 2 DAY)),
(4, 4, 'PROCESSING', 0, NULL, 'worker-ai-02', DATE_ADD(NOW(), INTERVAL 5 MINUTE), NULL, DATE_SUB(NOW(), INTERVAL 1 HOUR), DATE_SUB(NOW(), INTERVAL 1 HOUR), NULL, DATE_SUB(NOW(), INTERVAL 1 HOUR)),
(5, 5, 'COMPLETED', 0, NULL, 'worker-ai-01', NULL, NULL, DATE_SUB(NOW(), INTERVAL 3 DAY), DATE_SUB(NOW(), INTERVAL 3 DAY), DATE_SUB(NOW(), INTERVAL 3 DAY), DATE_SUB(NOW(), INTERVAL 3 DAY))
ON DUPLICATE KEY UPDATE `status` = VALUES(`status`), `worker_id` = VALUES(`worker_id`);

-- ----------------------------------------------------------------------------
-- 29. application_criteria_results (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `application_criteria_results` (`id`, `application_id`, `criterion_id`, `match_status`, `ai_reason`, `evaluated_at`) VALUES
(1, 1, 1, 'MATCH', 'Ứng viên 20 tuổi, hoàn toàn đáp ứng độ tuổi yêu cầu từ 18 đến 25', DATE_SUB(NOW(), INTERVAL 2 DAY)),
(2, 2, 5, 'MATCH', 'Ứng viên có kỹ năng tin học văn phòng thành thạo, tốc độ gõ máy 55 từ/phút', DATE_SUB(NOW(), INTERVAL 1 DAY)),
(3, 3, 2, 'MATCH', 'Ứng viên có 6 tháng kinh nghiệm pha chế tại quán trà sữa, am hiểu công thức', DATE_SUB(NOW(), INTERVAL 2 DAY)),
(4, 4, 3, 'MATCH', 'Ứng viên đạt chứng chỉ TOEIC 750, giao tiếp tiếng Anh tự tin', DATE_SUB(NOW(), INTERVAL 1 HOUR)),
(5, 5, 4, 'MATCH', 'Ứng viên có thời gian biểu linh hoạt, sẵn sàng làm việc 4 ca/tuần', DATE_SUB(NOW(), INTERVAL 3 DAY))
ON DUPLICATE KEY UPDATE `match_status` = VALUES(`match_status`), `ai_reason` = VALUES(`ai_reason`);

-- ----------------------------------------------------------------------------
-- 30. review (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `review` (`id`, `application_id`, `recruiter_id`, `jobseeker_id`, `rating`, `comment`, `is_hidden`, `created_at`) VALUES
(1, 1, 'user-rec-01', 'user-sv-01', 5, 'Bạn Lan làm việc rất chăm chỉ, thái độ vui vẻ với khách hàng, luôn đến sớm 10 phút trước ca.', 0, DATE_SUB(NOW(), INTERVAL 5 HOUR)),
(2, 2, 'user-rec-05', 'user-sv-02', 5, 'Bạn Nam tiếp thu việc nhanh nhẹn, kỹ năng nhập liệu chính xác và có tinh thần trách nhiệm cao.', 0, DATE_SUB(NOW(), INTERVAL 4 HOUR)),
(3, 3, 'user-rec-02', 'user-sv-03', 4, 'Kỹ năng pha chế tốt, biết cách phối hợp nhịp nhàng khi quán đông khách vào giờ cao điểm.', 0, DATE_SUB(NOW(), INTERVAL 3 HOUR)),
(4, 4, 'user-rec-03', 'user-sv-04', 5, 'Nhiệt tình, chu đáo, hỗ trợ khán giả vào rạp tận tâm, rất phù hợp với môi trường dịch vụ rạp chiếu.', 0, DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(5, 5, 'user-rec-04', 'user-sv-05', 5, 'Bạn Huy thu ngân rất cẩn thận, không có sai sót doanh thu trong ca trực và giao tiếp rất niềm nở.', 0, DATE_SUB(NOW(), INTERVAL 1 HOUR))
ON DUPLICATE KEY UPDATE `rating` = VALUES(`rating`), `comment` = VALUES(`comment`);

-- ----------------------------------------------------------------------------
-- 31. posts (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `posts` (`id`, `user_id`, `content`, `type`, `moderation_status`, `ai_confidence_score`, `ai_moderation_result_json`, `is_hidden`, `created_at`) VALUES
(63, 'user-sv-01', 'Kinh nghiệm phỏng vấn part-time ngành F&B cho sinh viên mới ra nhập môi trường làm việc: Hãy luôn tự tin, ăn mặc gọn gàng và nhấn mạnh tinh thần ham học hỏi!', 'EXPERIENCE', 'PASSED', 99.00, '{"verdict":"PASSED"}', 0, DATE_SUB(NOW(), INTERVAL 5 HOUR)),
(64, 'user-sv-02', 'Tip sắp xếp thời gian biểu học tập và làm thêm hiệu quả: Hãy dùng Google Calendar chia các khung giờ trống cố định, tránh nhận ca trùng giờ thi!', 'TIP', 'PASSED', 98.50, '{"verdict":"PASSED"}', 0, DATE_SUB(NOW(), INTERVAL 4 HOUR)),
(65, 'user-sv-03', 'Cảnh giác chiêu trò tuyển dụng nạp tiền làm nhiệm vụ xem video tiktok kiếm tiền triệu mỗi ngày. Đều là lừa đảo, các bạn tân sinh viên tuyệt đối không cọc tiền!', 'WARNING', 'PASSED', 99.50, '{"verdict":"PASSED"}', 0, DATE_SUB(NOW(), INTERVAL 3 HOUR)),
(66, 'user-sv-04', 'Làm gia sư dạy kèm buổi tối cần chú ý an toàn cá nhân: Luôn thông báo địa chỉ dạy học cho bạn bè hoặc người thân trước khi đến nhận lớp nhé!', 'TIP', 'PASSED', 97.00, '{"verdict":"PASSED"}', 0, DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(67, 'user-rec-01', 'The Coffee House đang tuyển nhiều vị trí Barista và Phục vụ tại các chi nhánh Quận 1, Quận 3, Quận 10. Môi trường trẻ trung, linh động theo lịch học!', 'EXPERIENCE', 'PASSED', 99.00, '{"verdict":"PASSED"}', 0, DATE_SUB(NOW(), INTERVAL 1 HOUR))
ON DUPLICATE KEY UPDATE `content` = VALUES(`content`), `moderation_status` = VALUES(`moderation_status`);

-- ----------------------------------------------------------------------------
-- 32. post_comments (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `post_comments` (`id`, `post_id`, `user_id`, `content`, `is_deleted`, `created_at`) VALUES
(19, 61, 'user-sv-01', 'Chuẩn luôn bạn ơi, tuyệt đối đừng tin mấy việc xem video này!', 0, DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(20, 61, 'user-sv-02', 'Toàn bắt nạp tiền cọc rồi chiếm đoạt thôi mọi người cảnh giác nhé.', 0, DATE_SUB(NOW(), INTERVAL 90 MINUTE)),
(21, 60, 'user-sv-03', 'Chúc bạn may mắn lần sau nhé, cố gắng lên nào!', 0, DATE_SUB(NOW(), INTERVAL 1 HOUR)),
(22, 60, 'user-sv-04', 'Trời mưa gió đi lại cẩn thận nha bạn.', 0, DATE_SUB(NOW(), INTERVAL 45 MINUTE)),
(23, 61, 'user-sv-05', 'Cảm ơn bài viết cảnh báo rất kịp thời của bạn!', 0, DATE_SUB(NOW(), INTERVAL 30 MINUTE))
ON DUPLICATE KEY UPDATE `content` = VALUES(`content`);

-- ----------------------------------------------------------------------------
-- 33. post_likes (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `post_likes` (`post_id`, `user_id`, `created_at`) VALUES
(60, 'user-sv-01', DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(61, 'user-sv-01', DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(61, 'user-sv-02', DATE_SUB(NOW(), INTERVAL 90 MINUTE)),
(61, 'user-sv-03', DATE_SUB(NOW(), INTERVAL 1 HOUR)),
(61, 'user-sv-04', DATE_SUB(NOW(), INTERVAL 30 MINUTE))
ON DUPLICATE KEY UPDATE `created_at` = VALUES(`created_at`);

-- ----------------------------------------------------------------------------
-- 34. report (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `report` (`id`, `reporter_id`, `target_type`, `target_id`, `reason`, `status`, `created_at`) VALUES
(2, 'user-sv-01', 'POST', '62', 'Nội dung quảng cáo cờ bạc, kéo tài xỉu vi phạm tiêu chuẩn cộng đồng.', 'ACCEPTED', DATE_SUB(NOW(), INTERVAL 4 HOUR)),
(3, 'user-sv-02', 'POST', '59', 'Bài đăng có dấu hiệu lừa đảo, tuyển ctv gõ văn bản thu phí đặt cọc.', 'PENDING', DATE_SUB(NOW(), INTERVAL 3 HOUR)),
(4, 'user-sv-03', 'JOB', '1', 'Yêu cầu làm rõ thêm thông tin phụ cấp ăn uống trong mô tả công việc.', 'RESOLVED', DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(5, 'user-sv-04', 'COMMENT', '1', 'Bình luận chứa ngôn từ không phù hợp hoặc công kích cá nhân.', 'IN_REVIEW', DATE_SUB(NOW(), INTERVAL 1 HOUR)),
(6, 'user-sv-05', 'USER', 'user-rec-05', 'Cần kiểm tra giấy phép kinh doanh của chi nhánh mới.', 'PENDING', DATE_SUB(NOW(), INTERVAL 30 MINUTE))
ON DUPLICATE KEY UPDATE `reason` = VALUES(`reason`), `status` = VALUES(`status`);

-- ----------------------------------------------------------------------------
-- 35. moderation_rules (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `moderation_rules` (`id`, `rule_name`, `rule_scope`, `pattern`, `confidence_threshold`, `moderation_action`, `is_active`, `created_at`, `updated_at`) VALUES
(14, 'Chặn từ khóa cờ bạc, tài xỉu', 'POST', 'tài xỉu|kéo tài xỉu|nổ hũ|đánh bạc', 95.00, 'HIDE', 1, NOW(), NOW()),
(15, 'Phát hiện yêu cầu đặt cọc tiền', 'JOB', 'đặt cọc|nạp tiền làm nhiệm vụ|phí giữ chỗ', 90.00, 'FLAG', 1, NOW(), NOW()),
(16, 'Lọc liên kết độc hại ngoài hệ thống', 'ALL', 'bit\\.ly/|tinyurl\\.com/|t\\.me/', 85.00, 'PENDING_REVIEW', 1, NOW(), NOW()),
(17, 'Ngăn chặn quấy rối và từ ngữ thù ghét', 'COMMENT', 'đồ ngu|lừa đảo trắng trợn|chết tiệt', 90.00, 'FLAG', 1, NOW(), NOW()),
(18, 'Cảnh báo số điện thoại lạ trong bài viết', 'POST', '(0\\d{9,10})', 80.00, 'PENDING_REVIEW', 1, NOW(), NOW())
ON DUPLICATE KEY UPDATE `rule_name` = VALUES(`rule_name`), `pattern` = VALUES(`pattern`);

-- ----------------------------------------------------------------------------
-- 36. moderation_actions (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `moderation_actions` (`id`, `moderator_id`, `report_id`, `content_type`, `target_id`, `action`, `reason`, `previous_status`, `new_status`, `created_at`) VALUES
(3, '51360a56-7428-43b1-aa95-a5a179e6f072', 2, 'POST', '62', 'HIDE', 'Ẩn bài viết chứa quảng cáo cờ bạc tài xỉu', 'PASSED', 'HIDDEN', DATE_SUB(NOW(), INTERVAL 3 HOUR)),
(4, '51360a56-7428-43b1-aa95-a5a179e6f072', NULL, 'JOB', '1', 'APPROVE', 'Phê duyệt tin tuyển dụng đạt chuẩn sau khi kiểm tra', 'PENDING', 'APPROVED', DATE_SUB(NOW(), INTERVAL 5 DAY)),
(5, '51360a56-7428-43b1-aa95-a5a179e6f072', NULL, 'JOB', '2', 'APPROVE', 'Phê duyệt tin tuyển Barista Phúc Long Tea & Coffee', 'PENDING', 'APPROVED', DATE_SUB(NOW(), INTERVAL 4 DAY)),
(6, '2173f2af-d23b-41c8-9b86-26b2494b63dc', NULL, 'USER', 'user-rec-01', 'APPROVE', 'Xác thực hồ sơ doanh nghiệp The Coffee House thành công', 'PENDING_VERIFICATION', 'ACTIVE', DATE_SUB(NOW(), INTERVAL 5 DAY)),
(7, '2173f2af-d23b-41c8-9b86-26b2494b63dc', NULL, 'COMMENT', '1', 'HIDE', 'Ẩn bình luận vi phạm nguyên tắc ứng xử văn minh', 'PASSED', 'HIDDEN', DATE_SUB(NOW(), INTERVAL 1 HOUR))
ON DUPLICATE KEY UPDATE `reason` = VALUES(`reason`), `action` = VALUES(`action`);

-- ----------------------------------------------------------------------------
-- 37. daily_analytics_snapshots (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `daily_analytics_snapshots` (`stats_date`, `jobs_created`, `reports_created`, `calculated_at_utc`) VALUES
('2026-10-18', 3, 0, '2026-10-19 00:00:01'),
('2026-10-19', 5, 1, '2026-10-20 00:00:01'),
('2026-10-20', 4, 0, '2026-10-21 00:00:01'),
('2026-10-21', 6, 2, '2026-10-22 00:00:01'),
('2026-10-22', 8, 1, '2026-10-23 00:00:01')
ON DUPLICATE KEY UPDATE `jobs_created` = VALUES(`jobs_created`), `reports_created` = VALUES(`reports_created`);

-- ----------------------------------------------------------------------------
-- 38. notification (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `notification` (`id`, `user_id`, `notification_type`, `title`, `content`, `is_read`, `created_at`) VALUES
(61, 'user-sv-01', 'APPLICATION_OFFERED', 'Bạn nhận được lời mời nhận việc!', 'The Coffee House đã gửi lời mời làm việc cho ca sáng ngày sắp tới.', 1, DATE_SUB(NOW(), INTERVAL 1 DAY)),
(62, 'user-sv-02', 'APPLICATION_STATUS', 'Hồ sơ đã được gửi đi', 'Bạn đã ứng tuyển thành công vị trí Nhân viên nhập liệu tại FPT Retail.', 0, DATE_SUB(NOW(), INTERVAL 1 DAY)),
(63, 'user-sv-03', 'APPLICATION_OFFERED', 'Lời mời làm việc mới', 'Phúc Long Tea & Coffee đã gửi đề nghị nhận việc cho bạn.', 0, DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(64, 'user-rec-01', 'APPLICATION_CONFIRMED', 'Ứng viên đã xác nhận ca làm việc', 'Ứng viên Trần Thị Mai Lan đã xác nhận nhận ca phục vụ sáng.', 0, DATE_SUB(NOW(), INTERVAL 12 HOUR)),
(65, 'user-rec-02', 'PACKAGE_ACTIVATED', 'Gói dịch vụ đã được kích hoạt', 'Gói Tuyển Dụng Thần Tốc VIP của bạn đã được thanh toán và kích hoạt thành công.', 1, DATE_SUB(NOW(), INTERVAL 8 DAY))
ON DUPLICATE KEY UPDATE `title` = VALUES(`title`), `content` = VALUES(`content`);

-- ----------------------------------------------------------------------------
-- 39. notification_outbox (5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `notification_outbox` (`id`, `event_key`, `event_type`, `recipient_user_id`, `application_id`, `payload`, `delivery_status`, `attempt_count`, `next_attempt_at`, `delivered_at`, `last_error`, `created_at`) VALUES
(1, 'OBX_EVT_001_APP_OFFER', 'APPLICATION_OFFERED', 'user-sv-01', 1, '{"applicationId": 1, "type": "OFFER", "jobTitle": "Nhân viên Phục vụ"}', 'SENT', 1, NULL, DATE_SUB(NOW(), INTERVAL 1 DAY), NULL, DATE_SUB(NOW(), INTERVAL 1 DAY)),
(2, 'OBX_EVT_002_APP_CONFIRM', 'APPLICATION_CONFIRMED', 'user-rec-01', 1, '{"applicationId": 1, "type": "CONFIRM", "seekerName": "Trần Thị Mai Lan"}', 'SENT', 1, NULL, DATE_SUB(NOW(), INTERVAL 12 HOUR), NULL, DATE_SUB(NOW(), INTERVAL 12 HOUR)),
(3, 'OBX_EVT_003_JOB_APPROVED', 'JOB_MODERATION_APPROVED', 'user-rec-02', NULL, '{"jobId": 2, "status": "APPROVED"}', 'SENT', 1, NULL, DATE_SUB(NOW(), INTERVAL 4 DAY), NULL, DATE_SUB(NOW(), INTERVAL 4 DAY)),
(4, 'OBX_EVT_004_OFFER_ALERT', 'APPLICATION_OFFERED', 'user-sv-03', 3, '{"applicationId": 3, "type": "OFFER", "expiresInHours": 12}', 'PENDING', 0, DATE_ADD(NOW(), INTERVAL 1 MINUTE), NULL, NULL, DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(5, 'OBX_EVT_005_REPORT_NOTICE', 'REPORT_PROCESSED', 'user-sv-01', NULL, '{"reportId": 2, "action": "RESOLVED"}', 'SENT', 1, NULL, DATE_SUB(NOW(), INTERVAL 2 HOUR), NULL, DATE_SUB(NOW(), INTERVAL 2 HOUR))
ON DUPLICATE KEY UPDATE `delivery_status` = VALUES(`delivery_status`), `payload` = VALUES(`payload`);

-- ----------------------------------------------------------------------------
-- 40. system_logs (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `system_logs` (`id`, `actor_user_id`, `actor_display_name`, `event_type`, `category`, `level`, `message`, `source`, `trace_id`, `request_method`, `request_path`, `status_code`, `duration_milliseconds`, `details_json`, `created_at`) VALUES
(880, '51360a56-7428-43b1-aa95-a5a179e6f072', 'CampusJob Admin', 'SEED_SAMPLE_DATA', 'DATA_CHANGE', 'INFORMATION', 'Hoàn tất khởi tạo dữ liệu mẫu cho hệ thống', 'SeedService', 'trace-seed-001', 'POST', '/api/admin/seed', 200, 350, '{"seededTables": 42}', NOW()),
(881, 'user-rec-01', 'Nguyễn Văn Thịnh', 'RECRUITER_LOGIN', 'AUTHENTICATION', 'INFORMATION', 'Nhà tuyển dụng The Coffee House đăng nhập thành công', 'AuthService', 'trace-auth-002', 'POST', '/api/auth/login', 200, 120, '{"role": "RECRUITER"}', DATE_SUB(NOW(), INTERVAL 1 HOUR)),
(882, 'user-sv-01', 'Trần Thị Mai Lan', 'JOB_APPLICATION_SUBMIT', 'DATA_CHANGE', 'INFORMATION', 'Sinh viên nộp đơn ứng tuyển thành công', 'ApplicationService', 'trace-app-003', 'POST', '/api/applications', 201, 85, '{"jobId": 1, "shiftId": 1}', DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(883, NULL, 'System Cron Worker', 'ANALYTICS_CALCULATION', 'SYSTEM', 'INFORMATION', 'Tổng hợp số liệu thống kê hằng ngày thành công', 'AnalyticsJob', 'trace-sys-004', NULL, NULL, 200, 1420, '{"date": "2026-11-08"}', DATE_SUB(NOW(), INTERVAL 6 HOUR)),
(884, NULL, 'AI Screening Worker', 'AI_SCREENING_EVALUATED', 'SYSTEM', 'INFORMATION', 'AI hoàn tất đánh giá ứng viên hồ sơ tự động', 'AIScreeningWorker', 'trace-ai-005', NULL, NULL, 200, 2100, '{"applicationId": 1, "match": true}', DATE_SUB(NOW(), INTERVAL 12 HOUR))
ON DUPLICATE KEY UPDATE `message` = VALUES(`message`);

-- ----------------------------------------------------------------------------
-- 41. backup_records (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `backup_records` (`id`, `backup_name`, `status`, `created_at`, `requested_by_user_id`, `reason`, `started_at`, `completed_at`, `storage_key`, `size_bytes`, `sha256`, `error_message`, `execution_token`, `lease_until`, `attempt_count`) VALUES
(7, 'backup-seed-sample-01', 'COMPLETED', DATE_SUB(NOW(), INTERVAL 5 DAY), '51360a56-7428-43b1-aa95-a5a179e6f072', 'Sao lưu định kỳ tuần 1 tháng 11', DATE_SUB(NOW(), INTERVAL 5 DAY), DATE_ADD(DATE_SUB(NOW(), INTERVAL 5 DAY), INTERVAL 2 MINUTE), 'backups/backup-seed-sample-01.sql.gz', 68420, 'a1b2c3d4e5f60102030405060708091011121314151617181920212223242526', NULL, 'tok_seed_01', NULL, 1),
(8, 'backup-seed-sample-02', 'COMPLETED', DATE_SUB(NOW(), INTERVAL 4 DAY), '51360a56-7428-43b1-aa95-a5a179e6f072', 'Sao lưu trước khi bảo trì hệ thống', DATE_SUB(NOW(), INTERVAL 4 DAY), DATE_ADD(DATE_SUB(NOW(), INTERVAL 4 DAY), INTERVAL 3 MINUTE), 'backups/backup-seed-sample-02.sql.gz', 70150, 'b2c3d4e5f60102030405060708091011121314151617181920212223242526a1', NULL, 'tok_seed_02', NULL, 1),
(9, 'backup-seed-sample-03', 'COMPLETED', DATE_SUB(NOW(), INTERVAL 3 DAY), '51360a56-7428-43b1-aa95-a5a179e6f072', 'Sao lưu tự động hằng đêm', DATE_SUB(NOW(), INTERVAL 3 DAY), DATE_ADD(DATE_SUB(NOW(), INTERVAL 3 DAY), INTERVAL 2 MINUTE), 'backups/backup-seed-sample-03.sql.gz', 71200, 'c3d4e5f60102030405060708091011121314151617181920212223242526a1b2', NULL, 'tok_seed_03', NULL, 1),
(10, 'backup-seed-sample-04', 'COMPLETED', DATE_SUB(NOW(), INTERVAL 2 DAY), '51360a56-7428-43b1-aa95-a5a179e6f072', 'Sao lưu sau khi cập nhật dữ liệu tuyển dụng', DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_ADD(DATE_SUB(NOW(), INTERVAL 2 DAY), INTERVAL 2 MINUTE), 'backups/backup-seed-sample-04.sql.gz', 73500, 'd4e5f60102030405060708091011121314151617181920212223242526a1b2c3', NULL, 'tok_seed_04', NULL, 1),
(11, 'backup-seed-sample-05', 'COMPLETED', DATE_SUB(NOW(), INTERVAL 1 DAY), '51360a56-7428-43b1-aa95-a5a179e6f072', 'Sao lưu dự phòng snapshot mới nhất', DATE_SUB(NOW(), INTERVAL 1 DAY), DATE_ADD(DATE_SUB(NOW(), INTERVAL 1 DAY), INTERVAL 2 MINUTE), 'backups/backup-seed-sample-05.sql.gz', 75800, 'e5f60102030405060708091011121314151617181920212223242526a1b2c3d4', NULL, 'tok_seed_05', NULL, 1)
ON DUPLICATE KEY UPDATE `status` = VALUES(`status`), `size_bytes` = VALUES(`size_bytes`);

-- ----------------------------------------------------------------------------
-- 42. restore_history (+5 records)
-- ----------------------------------------------------------------------------
INSERT INTO `restore_history` (`id`, `backup_id`, `status`, `requested_by_user_id`, `reason`, `requested_at`, `started_at`, `completed_at`, `target_database`, `error_message`) VALUES
(11, 1, 'COMPLETED', '51360a56-7428-43b1-aa95-a5a179e6f072', 'Kiểm tra tính toàn vẹn bản sao lưu 1', DATE_SUB(NOW(), INTERVAL 5 DAY), DATE_SUB(NOW(), INTERVAL 5 DAY), DATE_ADD(DATE_SUB(NOW(), INTERVAL 5 DAY), INTERVAL 1 MINUTE), 'campusjob_restore_test_01', NULL),
(12, 3, 'COMPLETED', '51360a56-7428-43b1-aa95-a5a179e6f072', 'Diễn tập phục hồi dữ liệu định kỳ', DATE_SUB(NOW(), INTERVAL 4 DAY), DATE_SUB(NOW(), INTERVAL 4 DAY), DATE_ADD(DATE_SUB(NOW(), INTERVAL 4 DAY), INTERVAL 1 MINUTE), 'campusjob_restore_test_02', NULL),
(13, 4, 'COMPLETED', '51360a56-7428-43b1-aa95-a5a179e6f072', 'Khôi phục kiểm thử môi trường staging', DATE_SUB(NOW(), INTERVAL 3 DAY), DATE_SUB(NOW(), INTERVAL 3 DAY), DATE_ADD(DATE_SUB(NOW(), INTERVAL 3 DAY), INTERVAL 1 MINUTE), 'campusjob_restore_test_03', NULL),
(14, 5, 'COMPLETED', '51360a56-7428-43b1-aa95-a5a179e6f072', 'Xác minh dữ liệu trước cập nhật tính năng', DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_SUB(NOW(), INTERVAL 2 DAY), DATE_ADD(DATE_SUB(NOW(), INTERVAL 2 DAY), INTERVAL 1 MINUTE), 'campusjob_restore_test_04', NULL),
(15, 6, 'COMPLETED', '51360a56-7428-43b1-aa95-a5a179e6f072', 'Kiểm tra sao lưu tự động tháng 11', DATE_SUB(NOW(), INTERVAL 1 DAY), DATE_SUB(NOW(), INTERVAL 1 DAY), DATE_ADD(DATE_SUB(NOW(), INTERVAL 1 DAY), INTERVAL 1 MINUTE), 'campusjob_restore_test_05', NULL)
ON DUPLICATE KEY UPDATE `status` = VALUES(`status`), `target_database` = VALUES(`target_database`);

SET FOREIGN_KEY_CHECKS = 1;
