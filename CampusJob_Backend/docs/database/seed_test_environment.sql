-- ============================================================================
-- CAMPUSJOB (CJS) — CLEAN & SEED TEST ENVIRONMENT SCRIPT (MySQL 8.0+)
-- Mục đích:
--   0. Tự động dọn sạch dữ liệu test cũ (usr-seed-*, jobs 9001..9003) theo đúng
--      thứ tự khóa ngoại để chạy lại bao nhiêu lần cũng KHÔNG bị lỗi hay Warning.
--   1. Nạp danh mục nền tảng bắt buộc (roles, categories, skills, time_slots, package).
--   2. Tạo 8 tài khoản kiểm thử cho cả 4 Role (ADMIN, MANAGER, RECRUITER, JOBSEEKER)
--      cùng các tài khoản test Exception (hết quota, bị khóa, chưa xác minh).
--   3. Tạo sẵn 3 công việc (OPEN) với các ca làm việc được thiết kế sẵn cho kịch bản:
--      - Trùng khung giờ (Conflict Impact Preview 11.02 & Auto-Resolution 11.05)
--      - Tranh chấp 1 suất trống duy nhất (Vacancies = 1 cho Atomic Capacity 11.04)
--
-- MẬT KHẨU CHUNG CHO TẤT CẢ TÀI KHOẢN TEST: Password@123
-- ============================================================================

SET NAMES utf8mb4;
SET time_zone = '+00:00';
SET SQL_SAFE_UPDATES = 0;

USE `campusjob`;

START TRANSACTION;

-- ----------------------------------------------------------------------------
-- 0. DỌN SẠCH DỮ LIỆU SEED CŨ (Theo đúng thứ tự bảng con -> bảng cha)
-- ----------------------------------------------------------------------------
DELETE FROM `notification_outbox`
WHERE `recipient_user_id` LIKE 'usr-seed-%'
   OR `application_id` IN (
       SELECT `id` FROM `applications`
       WHERE `jobseeker_id` LIKE 'usr-seed-%' OR `job_id` IN (9001, 9002, 9003)
   );

DELETE FROM `notification`
WHERE `user_id` LIKE 'usr-seed-%';

DELETE FROM `review`
WHERE `jobseeker_id` LIKE 'usr-seed-%'
   OR `recruiter_id` LIKE 'usr-seed-%'
   OR `application_id` IN (
       SELECT `id` FROM `applications`
       WHERE `jobseeker_id` LIKE 'usr-seed-%' OR `job_id` IN (9001, 9002, 9003)
   );

DELETE FROM `application_status_history`
WHERE `actor_user_id` LIKE 'usr-seed-%'
   OR `application_id` IN (
       SELECT `id` FROM `applications`
       WHERE `jobseeker_id` LIKE 'usr-seed-%' OR `job_id` IN (9001, 9002, 9003)
   );

DELETE FROM `application_criteria_results`
WHERE `application_id` IN (
    SELECT `id` FROM `applications`
    WHERE `jobseeker_id` LIKE 'usr-seed-%' OR `job_id` IN (9001, 9002, 9003)
);

DELETE FROM `ai_screening_tasks`
WHERE `application_id` IN (
    SELECT `id` FROM `applications`
    WHERE `jobseeker_id` LIKE 'usr-seed-%' OR `job_id` IN (9001, 9002, 9003)
);

DELETE FROM `applications`
WHERE `jobseeker_id` LIKE 'usr-seed-%'
   OR `job_id` IN (9001, 9002, 9003);

DELETE FROM `saved_job`
WHERE `jobseeker_id` LIKE 'usr-seed-%'
   OR `job_id` IN (9001, 9002, 9003);

DELETE FROM `job_required_skills`
WHERE `job_id` IN (9001, 9002, 9003);

DELETE FROM `job_candidate_criteria`
WHERE `job_id` IN (9001, 9002, 9003);

DELETE FROM `job_time_slots`
WHERE `id` IN (9101, 9102, 9201, 9301)
   OR `job_id` IN (9001, 9002, 9003);

DELETE FROM `jobs`
WHERE `id` IN (9001, 9002, 9003)
   OR `recruiter_id` LIKE 'usr-seed-%';

DELETE FROM `recruiter_quotas`
WHERE `recruiter_id` LIKE 'usr-seed-%';

DELETE FROM `recruiter`
WHERE `id` LIKE 'usr-seed-%';

DELETE FROM `jobseeker_preferred_categories`
WHERE `jobseeker_id` LIKE 'usr-seed-%';

DELETE FROM `jobseeker_preferences`
WHERE `jobseeker_id` LIKE 'usr-seed-%';

DELETE FROM `jobseeker_skills`
WHERE `jobseeker_id` LIKE 'usr-seed-%';

DELETE FROM `jobseeker_portfolio_media`
WHERE `jobseeker_id` LIKE 'usr-seed-%';

DELETE FROM `jobseeker_cv`
WHERE `jobseeker_id` LIKE 'usr-seed-%';

DELETE FROM `jobseeker`
WHERE `id` LIKE 'usr-seed-%';

DELETE FROM `users`
WHERE `id` LIKE 'usr-seed-%'
   OR `email` IN (
       'admin@campusjob.vn',
       'manager@campusjob.vn',
       'recruiter1@campusjob.vn',
       'recruiter_noquota@campusjob.vn',
       'seeker1@campusjob.vn',
       'seeker2@campusjob.vn',
       'blocked@campusjob.vn',
       'unverified@campusjob.vn'
   );

-- ----------------------------------------------------------------------------
-- 1. ROLES (4 quyền chuẩn hệ thống)
-- ----------------------------------------------------------------------------
INSERT INTO `roles` (`name`)
SELECT seed.`name`
FROM (
    SELECT 'ADMIN' AS `name`
    UNION ALL SELECT 'MANAGER'
    UNION ALL SELECT 'JOBSEEKER'
    UNION ALL SELECT 'RECRUITER'
) AS seed
WHERE NOT EXISTS (
    SELECT 1 FROM `roles` r WHERE r.`name` = seed.`name`
);

SET @role_admin     = (SELECT `id` FROM `roles` WHERE `name` = 'ADMIN' LIMIT 1);
SET @role_manager   = (SELECT `id` FROM `roles` WHERE `name` = 'MANAGER' LIMIT 1);
SET @role_jobseeker = (SELECT `id` FROM `roles` WHERE `name` = 'JOBSEEKER' LIMIT 1);
SET @role_recruiter = (SELECT `id` FROM `roles` WHERE `name` = 'RECRUITER' LIMIT 1);

-- ----------------------------------------------------------------------------
-- 2. CATEGORIES (Danh mục ngành nghề tuyển dụng)
-- ----------------------------------------------------------------------------
INSERT INTO `categories` (`name`, `description`)
SELECT seed.`name`, seed.`description`
FROM (
    SELECT 'F&B - Nhà hàng & Cafe' AS `name`, 'Phục vụ bàn, pha chế đồ uống, thu ngân tại quán cafe, trà sữa và nhà hàng.' AS `description`
    UNION ALL SELECT 'Gia sư & Trợ giảng', 'Gia sư các môn phổ thông, ngoại ngữ, tin học và trợ giảng trung tâm giáo dục.'
    UNION ALL SELECT 'Sự kiện & PG/PB', 'Hỗ trợ tổ chức sự kiện, hội thảo, lễ tân, check-in và phát quà chương trình.'
    UNION ALL SELECT 'Bán lẻ & Thu ngân', 'Bán hàng tại cửa hàng tiện lợi, siêu thị mini, thời trang và nhà sách.'
    UNION ALL SELECT 'Hành chính - Văn phòng', 'Nhập liệu, trực tổng đài, hỗ trợ hành chính nhân sự và xử lý chứng từ.'
    UNION ALL SELECT 'Sáng tạo nội dung & Media', 'Thiết kế ấn phẩm cơ bản, chụp ảnh sản phẩm, quay dựng video ngắn, quản trị fanpage.'
) AS seed
WHERE NOT EXISTS (
    SELECT 1 FROM `categories` c WHERE c.`name` = seed.`name`
);

-- ----------------------------------------------------------------------------
-- 3. SKILLS (Danh mục kỹ năng hệ thống — phục vụ Task 04.04 & Yêu cầu Job)
-- ----------------------------------------------------------------------------
INSERT INTO `skills` (`name`, `description`)
SELECT seed.`name`, seed.`description`
FROM (
    SELECT 'Pha chế đồ uống (Barista)' AS `name`, 'Pha chế cà phê máy, trà trái cây, trà sữa theo công thức chuẩn.' AS `description`
    UNION ALL SELECT 'Phục vụ bàn & CSKH', 'Order món, bưng bê, giao tiếp lịch sự và hỗ trợ thực khách tại quầy/bàn.'
    UNION ALL SELECT 'Thu ngân & Máy POS', 'Thao tác phần mềm bán hàng POS, thanh toán QR/thẻ và kết ca chính xác.'
    UNION ALL SELECT 'Giao tiếp Tiếng Anh', 'Giao tiếp tiếng Anh cơ bản đến thành thạo với khách nước ngoài hoặc học viên.'
    UNION ALL SELECT 'Tin học văn phòng (Word, Excel)', 'Soạn thảo văn bản, nhập liệu bảng tính Excel, Google Sheets nhanh và chuẩn.'
    UNION ALL SELECT 'Thiết kế cơ bản (Canva)', 'Thiết kế poster, banner mạng xã hội, bài thuyết trình bằng Canva/Photoshop.'
    UNION ALL SELECT 'Tổ chức & Điều phối sự kiện', 'Đón tiếp khách mời, check-in QR, điều phối luồng khách tại hội thảo/sự kiện.'
    UNION ALL SELECT 'Gia sư & Truyền đạt kiến thức', 'Kỹ năng giảng bài dễ hiểu, kèm cặp học sinh và theo dõi tiến độ học tập.'
    UNION ALL SELECT 'Livestream & Tư vấn bán hàng', 'Tự tin trước ống kính, giới thiệu sản phẩm và chốt đơn trực tiếp.'
    UNION ALL SELECT 'Chụp ảnh & Quay dựng video ngắn', 'Quay dựng TikTok/Reels bằng CapCut, chụp ảnh sản phẩm tại cửa hàng.'
    UNION ALL SELECT 'Làm việc nhóm (Teamwork)', 'Phối hợp nhịp nhàng với đồng nghiệp trong ca làm việc cường độ cao.'
    UNION ALL SELECT 'Quản lý thời gian & Đúng giờ', 'Sắp xếp lịch học và lịch làm thêm khoa học, cam kết đi làm đúng ca.'
    UNION ALL SELECT 'Nhập liệu & Xử lý văn bản', 'Gõ phím nhanh, kiểm tra lỗi chính tả và chuẩn hóa dữ liệu đầu vào.'
    UNION ALL SELECT 'Kiểm kê & Sắp xếp hàng hóa', 'Kiểm đếm tồn kho, trưng bày sản phẩm lên kệ theo quy chuẩn FIFO.'
    UNION ALL SELECT 'Telesales & Chăm sóc khách hàng', 'Gọi điện xác nhận đơn hàng, giải đáp thắc mắc qua điện thoại/chat.'
) AS seed
WHERE NOT EXISTS (
    SELECT 1 FROM `skills` s WHERE s.`name` = seed.`name`
);

-- ----------------------------------------------------------------------------
-- 4. TIME SLOTS & PACKAGES (Khung giờ mẫu & Lưới 24h hỗ trợ cả ca ngày và ca đêm)
-- ----------------------------------------------------------------------------
INSERT INTO `time_slots` (`start_time`, `end_time`)
SELECT seed.`start_time`, seed.`end_time`
FROM (
    SELECT '07:00:00' AS `start_time`, '11:00:00' AS `end_time`
    UNION ALL SELECT '08:00:00', '12:00:00'
    UNION ALL SELECT '13:00:00', '17:00:00'
    UNION ALL SELECT '18:00:00', '22:00:00'
    UNION ALL SELECT '00:00:00', '01:00:00'
    UNION ALL SELECT '01:00:00', '02:00:00'
    UNION ALL SELECT '02:00:00', '03:00:00'
    UNION ALL SELECT '03:00:00', '04:00:00'
    UNION ALL SELECT '04:00:00', '05:00:00'
    UNION ALL SELECT '05:00:00', '06:00:00'
    UNION ALL SELECT '06:00:00', '07:00:00'
    UNION ALL SELECT '07:00:00', '08:00:00'
    UNION ALL SELECT '08:00:00', '09:00:00'
    UNION ALL SELECT '09:00:00', '10:00:00'
    UNION ALL SELECT '10:00:00', '11:00:00'
    UNION ALL SELECT '11:00:00', '12:00:00'
    UNION ALL SELECT '12:00:00', '13:00:00'
    UNION ALL SELECT '13:00:00', '14:00:00'
    UNION ALL SELECT '14:00:00', '15:00:00'
    UNION ALL SELECT '15:00:00', '16:00:00'
    UNION ALL SELECT '16:00:00', '17:00:00'
    UNION ALL SELECT '17:00:00', '18:00:00'
    UNION ALL SELECT '18:00:00', '19:00:00'
    UNION ALL SELECT '19:00:00', '20:00:00'
    UNION ALL SELECT '20:00:00', '21:00:00'
    UNION ALL SELECT '21:00:00', '22:00:00'
    UNION ALL SELECT '22:00:00', '23:00:00'
    UNION ALL SELECT '23:00:00', '24:00:00'
) AS seed
WHERE NOT EXISTS (
    SELECT 1 FROM `time_slots` ts
    WHERE ts.`start_time` = seed.`start_time` AND ts.`end_time` = seed.`end_time`
);

INSERT INTO `package` (`id`, `name`, `price`, `normal_post_limit`, `urgent_post_limit`, `is_active`)
SELECT seed.`id`, seed.`name`, seed.`price`, seed.`normal_post_limit`, seed.`urgent_post_limit`, seed.`is_active`
FROM (
    SELECT 1 AS `id`, 'Gói Khởi Đầu (Starter)' AS `name`, 99000.00 AS `price`, 5 AS `normal_post_limit`, 1 AS `urgent_post_limit`, 1 AS `is_active`
    UNION ALL SELECT 2, 'Gói Tiêu Chuẩn (Standard)', 249000.00, 15, 5, 1
    UNION ALL SELECT 3, 'Gói Doanh Nghiệp (Enterprise)', 499000.00, 40, 15, 1
) AS seed
WHERE NOT EXISTS (
    SELECT 1 FROM `package` p WHERE p.`id` = seed.`id`
);

-- ----------------------------------------------------------------------------
-- 5. TÀI KHOẢN NGƯỜI DÙNG (8 Tài khoản cho 4 Role + Exception Cases)
-- Mật khẩu chung: Password@123
-- ----------------------------------------------------------------------------
SET @pwd_hash = '$2a$11$ccrgCrd59/WLcgC0Dtq37u4UXyV7mMgE8kg1d1A3/Hl9cap1lWYDO';
SET @default_point = ST_GeomFromText('POINT(106.8099 10.8411)', 4326, 'axis-order=long-lat');

INSERT INTO `users` (
    `id`, `username`, `email`, `password_hash`, `full_name`,
    `date_of_birth`, `phone_number`, `gender`, `account_status`,
    `email_verified_at`, `phone_verified_at`, `role_id`, `created_at`, `updated_at`
)
VALUES
    -- 1. System Admin
    ('usr-seed-admin-01', 'admin_test', 'admin@campusjob.vn', @pwd_hash, 'Quản Trị Viên Hệ Thống',
     '1998-01-15', '0901000001', 'MALE', 'ACTIVE', UTC_TIMESTAMP(), UTC_TIMESTAMP(), @role_admin, UTC_TIMESTAMP(), UTC_TIMESTAMP()),

    -- 2. Content/Platform Manager
    ('usr-seed-manager-01', 'manager_test', 'manager@campusjob.vn', @pwd_hash, 'Quản Lý Kiểm Duyệt',
     '1999-05-20', '0901000002', 'FEMALE', 'ACTIVE', UTC_TIMESTAMP(), UTC_TIMESTAMP(), @role_manager, UTC_TIMESTAMP(), UTC_TIMESTAMP()),

    -- 3. Recruiter chính (Đã xác minh eKYC + Có sẵn 20 quota thường, 10 quota gấp)
    ('usr-seed-recruiter-01', 'recruiter1_test', 'recruiter1@campusjob.vn', @pwd_hash, 'Trần Minh Quân (HR Highlands)',
     '1995-08-10', '0901000003', 'MALE', 'ACTIVE', UTC_TIMESTAMP(), UTC_TIMESTAMP(), @role_recruiter, UTC_TIMESTAMP(), UTC_TIMESTAMP()),

    -- 4. Recruiter phụ (Quota = 0 để test Exception hết hạn mức đăng tin)
    ('usr-seed-recruiter-02', 'recruiter_noquota', 'recruiter_noquota@campusjob.vn', @pwd_hash, 'Lê Thu Hà (Shop Mới Tạo)',
     '1997-11-25', '0901000004', 'FEMALE', 'ACTIVE', UTC_TIMESTAMP(), UTC_TIMESTAMP(), @role_recruiter, UTC_TIMESTAMP(), UTC_TIMESTAMP()),

    -- 5. Job Seeker 1 (Tài khoản sinh viên chính để test Profile, CV, Portfolio, Apply, Offer)
    ('usr-seed-seeker-01', 'seeker1_test', 'seeker1@campusjob.vn', @pwd_hash, 'Nguyễn Minh Khánh',
     '2004-03-12', '0901000005', 'MALE', 'ACTIVE', UTC_TIMESTAMP(), UTC_TIMESTAMP(), @role_jobseeker, UTC_TIMESTAMP(), UTC_TIMESTAMP()),

    -- 6. Job Seeker 2 (Tài khoản sinh viên thứ 2 để test tranh chấp suất cuối Vacancies = 1)
    ('usr-seed-seeker-02', 'seeker2_test', 'seeker2@campusjob.vn', @pwd_hash, 'Phạm Ngọc Lan',
     '2004-07-19', '0901000006', 'FEMALE', 'ACTIVE', UTC_TIMESTAMP(), UTC_TIMESTAMP(), @role_jobseeker, UTC_TIMESTAMP(), UTC_TIMESTAMP()),

    -- 7. Tài khoản bị khóa (Test Exception đăng nhập tài khoản BLOCKED)
    ('usr-seed-blocked-01', 'blocked_test', 'blocked@campusjob.vn', @pwd_hash, 'Tài Khoản Bị Khóa',
     '2003-09-09', '0901000007', 'OTHER', 'BLOCKED', UTC_TIMESTAMP(), NULL, @role_jobseeker, UTC_TIMESTAMP(), UTC_TIMESTAMP()),

    -- 8. Tài khoản chưa xác minh OTP (Test Exception đăng nhập PENDING_VERIFICATION)
    ('usr-seed-unverified-01', 'unverified_test', 'unverified@campusjob.vn', @pwd_hash, 'Tài Khoản Chưa Xác Thực',
     '2004-12-01', '0901000008', 'MALE', 'PENDING_VERIFICATION', NULL, NULL, @role_jobseeker, UTC_TIMESTAMP(), UTC_TIMESTAMP());

-- ----------------------------------------------------------------------------
-- 6. HỒ SƠ JOB SEEKER & RECRUITER + QUOTA ĐĂNG TIN
-- ----------------------------------------------------------------------------
INSERT INTO `jobseeker` (`id`, `address`, `location`, `self_introduction`, `profile_visibility`, `published_at`)
VALUES
    ('usr-seed-seeker-01', 'Khu Công Nghệ Cao, TP. Thủ Đức, TP.HCM', @default_point,
     'Sinh viên năm 3 Đại học FPT, năng động, đúng giờ, có thể làm các ca sáng và cuối tuần.', 'PUBLIC', UTC_TIMESTAMP()),
    ('usr-seed-seeker-02', 'Làng Đại Học Quốc Gia, TP. Thủ Đức, TP.HCM', @default_point,
     'Sinh viên chuyên ngành Ngôn ngữ Anh, giao tiếp tốt và có kinh nghiệm hỗ trợ sự kiện.', 'PUBLIC', UTC_TIMESTAMP()),
    ('usr-seed-blocked-01', 'Quận 1, TP.HCM', @default_point, NULL, 'HIDDEN', NULL),
    ('usr-seed-unverified-01', 'Quận Bình Thạnh, TP.HCM', @default_point, NULL, 'HIDDEN', NULL);

INSERT INTO `jobseeker_preferences` (
    `jobseeker_id`, `expected_salary_min`, `max_distance_km`,
    `weight_distance`, `weight_salary`, `weight_category`
)
VALUES
    ('usr-seed-seeker-01', 30000.00, 10.00, 1.00, 1.00, 1.00),
    ('usr-seed-seeker-02', 35000.00, 12.00, 1.00, 1.00, 1.00);

INSERT INTO `recruiter` (
    `id`, `company_name`, `company_address`, `location`, `description`,
    `website_url`, `is_verified`, `verified_full_name`, `verified_at`, `privacy_consent_at`
)
VALUES
    ('usr-seed-recruiter-01', 'Chuỗi Cà Phê & Sự Kiện Campus Hub',
     'Lô E2a-7, Đường D1, Khu Công Nghệ Cao, TP. Thủ Đức, TP.HCM', @default_point,
     'Đối tác tuyển dụng việc làm thêm theo ca dành riêng cho sinh viên khu vực TP. Thủ Đức.',
     'https://campushub.example.vn', 1, 'TRẦN MINH QUÂN', UTC_TIMESTAMP(), UTC_TIMESTAMP()),

    ('usr-seed-recruiter-02', 'Cửa Hàng Tiện Lợi Sinh Viên 24h',
     'Số 10 Võ Văn Ngân, TP. Thủ Đức, TP.HCM', @default_point,
     'Cửa hàng tiện lợi mới mở cần tuyển nhân viên theo ca.',
     'https://ministore.example.vn', 1, 'LÊ THU HÀ', UTC_TIMESTAMP(), UTC_TIMESTAMP());

INSERT INTO `recruiter_quotas` (`recruiter_id`, `normal_posts_remaining`, `urgent_posts_remaining`)
VALUES
    ('usr-seed-recruiter-01', 20, 10),
    ('usr-seed-recruiter-02', 0, 0);

-- ----------------------------------------------------------------------------
-- 7. BA CÔNG VIỆC (JOBS) & CA LÀM VIỆC (JOB_TIME_SLOTS) MỒI SẴN CHO KỊCH BẢN TEST
-- ----------------------------------------------------------------------------
SET @cat_fnb   = (SELECT `id` FROM `categories` WHERE `name` = 'F&B - Nhà hàng & Cafe' LIMIT 1);
SET @cat_event = (SELECT `id` FROM `categories` WHERE `name` = 'Sự kiện & PG/PB' LIMIT 1);
SET @cat_tutor = (SELECT `id` FROM `categories` WHERE `name` = 'Gia sư & Trợ giảng' LIMIT 1);

INSERT INTO `jobs` (
    `id`, `recruiter_id`, `category_id`, `title`, `description`, `requirements`,
    `urgent`, `address`, `location`, `salary`, `salary_type`, `job_status`,
    `is_hidden`, `ai_moderation_status`, `manager_moderation_status`, `version`,
    `view_count`, `featured_score`, `created_at`, `expired_at`
)
VALUES
    -- Job 9001: Công việc 1 (Có Ca 9101 lúc 08:00-12:00 trùng giờ với Ca 9201 của Job 9002)
    (9001, 'usr-seed-recruiter-01', @cat_fnb,
     '[Seed Test] Nhân viên Pha chế & Phục vụ Ca Sáng - Campus Cafe',
     'Phục vụ đồ uống, chuẩn bị nguyên liệu ca sáng và đón tiếp sinh viên tại khu vực Khu Công Nghệ Cao.',
     'Đúng giờ, nhanh nhẹn, ưu tiên sinh viên có thể đi làm các buổi sáng trong tuần.',
     0, 'Lô E2a-7, Đường D1, Khu Công Nghệ Cao, TP. Thủ Đức, TP.HCM', @default_point,
     35000.00, 'HOURLY', 'OPEN', 0, 'APPROVED', 'APPROVED', '11111111-1111-1111-1111-111111119001',
     15, 10.0, UTC_TIMESTAMP(), DATE_ADD(UTC_TIMESTAMP(), INTERVAL 14 DAY)),

    -- Job 9002: Công việc 2 (Có Ca 9201 lúc 09:00-13:00 cùng ngày với Ca 9101 -> Dùng để test Conflict 11.02 & 11.05)
    (9002, 'usr-seed-recruiter-01', @cat_event,
     '[Seed Test - Trùng Ca] CTV Check-in Hội thảo Công nghệ Sinh viên',
     'Hỗ trợ quét mã QR check-in khách mời, hướng dẫn chỗ ngồi tại hội trường sự kiện.',
     'Giao tiếp tự tin, trang phục lịch sự. Ca làm việc giao thoa khung giờ với Job 9001 để kiểm thử xử lý trùng lịch.',
     1, 'Hội trường Khu Công Nghệ Cao, TP. Thủ Đức, TP.HCM', @default_point,
     45000.00, 'HOURLY', 'OPEN', 0, 'APPROVED', 'APPROVED', '11111111-1111-1111-1111-111111119002',
     25, 20.0, UTC_TIMESTAMP(), DATE_ADD(UTC_TIMESTAMP(), INTERVAL 14 DAY)),

    -- Job 9003: Công việc 3 (Có Ca 9301 chỉ có đúng 1 suất Vacancies = 1 -> Dùng để test tranh chấp suất 11.04)
    (9003, 'usr-seed-recruiter-01', @cat_tutor,
     '[Seed Test - 1 Suất] Trợ giảng Lớp Giao tiếp Tiếng Anh Buổi Tối',
     'Hỗ trợ giảng viên nước ngoài quản lý lớp học, điểm danh và thực hành hội thoại cùng học viên.',
     'Giao tiếp tiếng Anh khá trở lên. Ca này chỉ tuyển duy nhất 01 bạn (Vacancies = 1) để kiểm thử giới hạn giữ chỗ.',
     0, 'Trung tâm Anh ngữ Campus, Võ Văn Ngân, TP. Thủ Đức, TP.HCM', @default_point,
     50000.00, 'HOURLY', 'OPEN', 0, 'APPROVED', 'APPROVED', '11111111-1111-1111-1111-111111119003',
     10, 12.0, UTC_TIMESTAMP(), DATE_ADD(UTC_TIMESTAMP(), INTERVAL 14 DAY));

-- Các ca làm việc luôn được đặt ở tương lai (+2, +3, +4 ngày so với ngày chạy script)
INSERT INTO `job_time_slots` (`id`, `job_id`, `work_date`, `start_time`, `end_time`, `vacancies`)
VALUES
    -- Ca 9101 (Job 9001): Ngày +2, 08:00 -> 12:00 (2 suất)
    (9101, 9001, DATE_ADD(UTC_DATE(), INTERVAL 2 DAY), '08:00:00', '12:00:00', 2),
    -- Ca 9102 (Job 9001): Ngày +3, 13:00 -> 17:00 (2 suất)
    (9102, 9001, DATE_ADD(UTC_DATE(), INTERVAL 3 DAY), '13:00:00', '17:00:00', 2),

    -- Ca 9201 (Job 9002): Ngày +2, 09:00 -> 13:00 (TRÙNG KHUNG GIỜ với Ca 9101 08:00-12:00 cùng ngày +2!)
    (9201, 9002, DATE_ADD(UTC_DATE(), INTERVAL 2 DAY), '09:00:00', '13:00:00', 2),

    -- Ca 9301 (Job 9003): Ngày +4, 18:00 -> 21:00 (CHỈ CÓ 1 SUẤT DUY NHẤT - Vacancies = 1!)
    (9301, 9003, DATE_ADD(UTC_DATE(), INTERVAL 4 DAY), '18:00:00', '21:00:00', 1);

COMMIT;
SET SQL_SAFE_UPDATES = 1;

-- Hiển thị tóm tắt các tài khoản vừa nạp để kiểm tra nhanh
SELECT
    u.`id`,
    u.`username`,
    u.`email`,
    r.`name` AS `role`,
    u.`account_status`,
    'Password@123' AS `plain_password`
FROM `users` u
JOIN `roles` r ON r.`id` = u.`role_id`
WHERE u.`id` LIKE 'usr-seed-%'
ORDER BY r.`id`, u.`id`;
