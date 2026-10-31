-- Demonstration records for the local CampusJob system log screen.
-- These describe sample scenarios; they do not execute the described actions.
-- Existing records are preserved. Stable trace IDs prevent duplicates on reruns.
SET NAMES utf8mb4;
START TRANSACTION;
SET @seed_now_utc = UTC_TIMESTAMP(3);

CREATE TEMPORARY TABLE seed_system_log_samples (
    sequence_no INT NOT NULL PRIMARY KEY,
    minutes_ago INT NOT NULL,
    event_type VARCHAR(100) NOT NULL,
    category VARCHAR(20) NOT NULL,
    level VARCHAR(20) NOT NULL,
    actor_name VARCHAR(255) NOT NULL,
    request_method VARCHAR(10) NOT NULL,
    request_path VARCHAR(2048) NOT NULL,
    status_code INT NOT NULL,
    duration_ms BIGINT NOT NULL,
    message VARCHAR(1000) NOT NULL,
    payload JSON NOT NULL
) CHARACTER SET utf8mb4;

INSERT INTO seed_system_log_samples VALUES
(1, 10020, 'SYSTEM_HEALTH_CHECK', 'SYSTEM', 'INFORMATION', 'Hệ thống (mẫu)', 'GET', '/health', 200, 24,
 'Kiểm tra kết nối cơ sở dữ liệu thành công.', JSON_OBJECT('component', 'database', 'result', 'healthy')),
(2, 9700, 'LOGIN_SUCCESS', 'AUTHENTICATION', 'INFORMATION', 'Người tìm việc (mẫu)', 'POST', '/api/auth/login', 200, 128,
 'Người tìm việc đăng nhập thành công.', JSON_OBJECT('demoActor', 'demo-jobseeker-01', 'method', 'password')),
(3, 9400, 'USER_CREATED', 'DATA_CHANGE', 'INFORMATION', 'Quản trị viên (mẫu)', 'POST', '/api/users', 201, 186,
 'Tạo tài khoản người tìm việc mới.', JSON_OBJECT('demoTarget', 'demo-user-01', 'role', 'JOBSEEKER', 'status', 'PENDING_VERIFICATION')),
(4, 9000, 'LOGIN_FAILED', 'AUTHENTICATION', 'WARNING', 'Khách (mẫu)', 'POST', '/api/auth/login', 401, 92,
 'Đăng nhập thất bại do thông tin xác thực không hợp lệ.', JSON_OBJECT('demoActor', 'demo-visitor-01', 'attempts', 1, 'reason', 'invalid_credentials')),
(5, 8600, 'ACCESS_DENIED', 'SECURITY', 'WARNING', 'Nhà tuyển dụng (mẫu)', 'GET', '/api/users', 403, 12,
 'Từ chối yêu cầu truy cập chức năng quản trị do không đủ quyền.', JSON_OBJECT('requiredRole', 'ADMIN', 'demoActorRole', 'RECRUITER')),
(6, 8200, 'SYSTEM_ERROR', 'SYSTEM', 'ERROR', 'Hệ thống (mẫu)', 'GET', '/api/jobs', 500, 3000,
 'Lỗi kết nối dịch vụ tìm kiếm trong tình huống kiểm thử.', JSON_OBJECT('component', 'job-search', 'errorCode', 'DEMO_SEARCH_TIMEOUT', 'retryable', 1)),
(7, 7800, 'USER_UPDATED', 'DATA_CHANGE', 'INFORMATION', 'Quản trị viên (mẫu)', 'PUT', '/api/users/demo-user-01', 200, 104,
 'Cập nhật họ tên và số điện thoại của tài khoản mẫu.', JSON_OBJECT('demoTarget', 'demo-user-01', 'changedFields', JSON_ARRAY('fullName', 'phoneNumber'))),
(8, 7400, 'TOKEN_REFRESHED', 'AUTHENTICATION', 'INFORMATION', 'Nhà tuyển dụng (mẫu)', 'POST', '/api/auth/refresh', 200, 47,
 'Gia hạn phiên đăng nhập thành công.', JSON_OBJECT('demoActor', 'demo-recruiter-01', 'result', 'renewed')),
(9, 7000, 'API_RATE_LIMITED', 'SECURITY', 'WARNING', 'Khách (mẫu)', 'GET', '/api/jobs', 429, 6,
 'Giới hạn tần suất truy cập khi gửi quá nhiều yêu cầu.', JSON_OBJECT('limitPerMinute', 60, 'requestCount', 75, 'retryAfterSeconds', 30)),
(10, 6600, 'AI_POLICY_CREATED', 'DATA_CHANGE', 'INFORMATION', 'Quản trị viên (mẫu)', 'POST', '/api/admin/ai-moderation-policies', 201, 83,
 'Tạo quy tắc kiểm duyệt cho tin tuyển dụng mẫu.', JSON_OBJECT('demoPolicy', 'demo-policy-01', 'scope', 'JOB', 'threshold', 85, 'action', 'FLAG')),
(11, 6200, 'SYSTEM_WARNING', 'SYSTEM', 'WARNING', 'Hệ thống (mẫu)', 'GET', '/health', 200, 1240,
 'Thời gian phản hồi cơ sở dữ liệu vượt ngưỡng theo dõi.', JSON_OBJECT('component', 'database', 'durationMs', 1240, 'warningThresholdMs', 1000)),
(12, 5800, 'USER_LOGIN', 'AUTHENTICATION', 'INFORMATION', 'Quản lý (mẫu)', 'POST', '/api/auth/login', 200, 139,
 'Quản lý đăng nhập vào bảng điều khiển.', JSON_OBJECT('demoActor', 'demo-manager-01', 'method', 'password')),
(13, 5400, 'ACCOUNT_STATUS_CHANGED', 'DATA_CHANGE', 'INFORMATION', 'Quản trị viên (mẫu)', 'PATCH', '/api/users/demo-user-02/status', 200, 112,
 'Chuyển trạng thái tài khoản mẫu sang tạm khóa.', JSON_OBJECT('demoTarget', 'demo-user-02', 'oldStatus', 'ACTIVE', 'newStatus', 'SUSPENDED', 'reason', 'Tình huống kiểm thử trạng thái')),
(14, 5000, 'SUSPICIOUS_REQUEST', 'SECURITY', 'ERROR', 'Khách (mẫu)', 'POST', '/api/auth/login', 400, 15,
 'Phát hiện yêu cầu có định dạng bất thường trong tình huống kiểm thử.', JSON_OBJECT('rule', 'invalid_request_format', 'blocked', 1)),
(15, 4600, 'EMAIL_VERIFIED', 'AUTHENTICATION', 'INFORMATION', 'Người tìm việc (mẫu)', 'POST', '/api/auth/verify-email', 200, 76,
 'Xác minh email tài khoản mẫu thành công.', JSON_OBJECT('demoActor', 'demo-jobseeker-02', 'verified', 1)),
(16, 4200, 'USER_ROLE_CHANGED', 'DATA_CHANGE', 'INFORMATION', 'Quản trị viên (mẫu)', 'PUT', '/api/users/demo-user-03', 200, 143,
 'Thay đổi vai trò tài khoản mẫu từ người tìm việc sang quản lý.', JSON_OBJECT('demoTarget', 'demo-user-03', 'oldRole', 'JOBSEEKER', 'newRole', 'MANAGER')),
(17, 3800, 'SYSTEM_ERROR', 'SYSTEM', 'CRITICAL', 'Hệ thống (mẫu)', 'GET', '/health', 503, 5000,
 'Mô phỏng dịch vụ không sẵn sàng để kiểm tra bộ lọc mức nghiêm trọng.', JSON_OBJECT('component', 'database', 'errorCode', 'DEMO_SERVICE_UNAVAILABLE', 'simulated', 1)),
(18, 3400, 'SYSTEM_RECOVERED', 'SYSTEM', 'INFORMATION', 'Hệ thống (mẫu)', 'GET', '/health', 200, 31,
 'Dịch vụ mẫu hoạt động trở lại sau tình huống gián đoạn.', JSON_OBJECT('component', 'database', 'previousEvent', 'DEMO_SERVICE_UNAVAILABLE', 'result', 'healthy')),
(19, 3000, 'SESSION_REVOKED', 'SECURITY', 'INFORMATION', 'Quản trị viên (mẫu)', 'POST', '/api/auth/logout', 200, 52,
 'Thu hồi phiên đăng nhập của tài khoản mẫu.', JSON_OBJECT('demoTarget', 'demo-user-02', 'revokedSessions', 2)),
(20, 2600, 'AI_POLICY_UPDATED', 'DATA_CHANGE', 'INFORMATION', 'Quản trị viên (mẫu)', 'PUT', '/api/admin/ai-moderation-policies/1', 200, 91,
 'Điều chỉnh ngưỡng phát hiện của quy tắc kiểm duyệt mẫu.', JSON_OBJECT('demoPolicy', 'demo-policy-01', 'oldThreshold', 80, 'newThreshold', 90)),
(21, 2200, 'LOGIN_FAILED', 'AUTHENTICATION', 'WARNING', 'Khách (mẫu)', 'POST', '/api/auth/login', 401, 118,
 'Đăng nhập thất bại lần thứ ba trên tài khoản mẫu.', JSON_OBJECT('demoActor', 'demo-visitor-02', 'attempts', 3, 'reason', 'invalid_credentials')),
(22, 1800, 'LOGIN_RATE_BLOCKED', 'SECURITY', 'ERROR', 'Khách (mẫu)', 'POST', '/api/auth/login', 429, 9,
 'Tạm chặn yêu cầu đăng nhập mẫu do vượt giới hạn thử lại.', JSON_OBJECT('demoActor', 'demo-visitor-02', 'attempts', 5, 'blockedForMinutes', 15)),
(23, 1320, 'JOB_UPDATED', 'DATA_CHANGE', 'INFORMATION', 'Nhà tuyển dụng (mẫu)', 'PUT', '/api/jobs/demo-job-01', 200, 167,
 'Cập nhật mô tả và lịch làm việc của tin tuyển dụng mẫu.', JSON_OBJECT('demoJob', 'demo-job-01', 'changedFields', JSON_ARRAY('description', 'schedule'))),
(24, 1050, 'LOG_EXPORT_REQUESTED', 'SYSTEM', 'INFORMATION', 'Quản trị viên (mẫu)', 'GET', '/api/system-logs', 200, 68,
 'Mô phỏng xuất trang nhật ký để kiểm tra dữ liệu báo cáo.', JSON_OBJECT('format', 'csv', 'pageSize', 20, 'simulated', 1)),
(25, 780, 'LOGIN_SUCCESS', 'AUTHENTICATION', 'INFORMATION', 'Quản trị viên (mẫu)', 'POST', '/api/auth/login', 200, 126,
 'Quản trị viên đăng nhập vào trang quản trị mẫu.', JSON_OBJECT('demoActor', 'demo-admin-01', 'method', 'password')),
(26, 510, 'AI_POLICY_STATUS_CHANGED', 'DATA_CHANGE', 'INFORMATION', 'Quản trị viên (mẫu)', 'PATCH', '/api/admin/ai-moderation-policies/1/status', 200, 74,
 'Kích hoạt quy tắc kiểm duyệt trong tình huống mẫu.', JSON_OBJECT('demoPolicy', 'demo-policy-01', 'isActive', 1)),
(27, 240, 'SYSTEM_ERROR', 'SYSTEM', 'ERROR', 'Hệ thống (mẫu)', 'GET', '/api/admin/reports', 500, 2500,
 'Mô phỏng truy vấn báo cáo hết thời gian xử lý.', JSON_OBJECT('component', 'admin-reports', 'errorCode', 'DEMO_REPORT_TIMEOUT', 'retryable', 1)),
(28, 90, 'USER_UPDATED', 'DATA_CHANGE', 'INFORMATION', 'Quản trị viên (mẫu)', 'PUT', '/api/users/demo-user-04', 200, 98,
 'Cập nhật thông tin hồ sơ tài khoản mẫu.', JSON_OBJECT('demoTarget', 'demo-user-04', 'changedFields', JSON_ARRAY('fullName'))),
(29, 20, 'ACCESS_DENIED', 'SECURITY', 'WARNING', 'Người tìm việc (mẫu)', 'GET', '/api/admin/backups', 403, 11,
 'Từ chối yêu cầu mẫu truy cập quản lý sao lưu khi không có quyền quản trị.', JSON_OBJECT('requiredRole', 'ADMIN', 'demoActorRole', 'JOBSEEKER')),
(30, 2, 'USER_LOGIN', 'AUTHENTICATION', 'INFORMATION', 'Quản trị viên (mẫu)', 'POST', '/api/auth/login', 200, 117,
 'Đăng nhập quản trị thành công trong tình huống mẫu mới nhất.', JSON_OBJECT('demoActor', 'demo-admin-01', 'method', 'password'));

INSERT INTO system_logs (actor_user_id, actor_display_name, event_type, category, level,
    message, source, trace_id, request_method, request_path, status_code,
    duration_milliseconds, details_json, created_at)
SELECT NULL, sample.actor_name, sample.event_type, sample.category, sample.level,
    CONCAT('[Mẫu] ', sample.message), 'DEMO_SEED_SYSTEM_LOGS',
    CONCAT('campusjob-demo-log-v1-', LPAD(sample.sequence_no, 3, '0')),
    sample.request_method, sample.request_path, sample.status_code, sample.duration_ms,
    JSON_OBJECT('isDemo', CAST('true' AS JSON), 'seed', 'campusjob-system-logs-v1',
        'eventType', sample.event_type,
        'timestampUtc', DATE_FORMAT(TIMESTAMPADD(MINUTE, -sample.minutes_ago, @seed_now_utc), '%Y-%m-%dT%H:%i:%s.%fZ'),
        'scenario', sample.payload),
    TIMESTAMPADD(MINUTE, -sample.minutes_ago, @seed_now_utc)
FROM seed_system_log_samples sample
WHERE NOT EXISTS (
    SELECT 1 FROM system_logs existing
    WHERE existing.source = 'DEMO_SEED_SYSTEM_LOGS'
      AND existing.trace_id = CONCAT('campusjob-demo-log-v1-', LPAD(sample.sequence_no, 3, '0'))
)
ORDER BY sample.minutes_ago DESC, sample.sequence_no;
SET @inserted_system_logs = ROW_COUNT();
COMMIT;

SELECT @inserted_system_logs AS inserted_system_logs;
SELECT COUNT(*) AS demo_records, COUNT(DISTINCT category) AS categories,
    COUNT(DISTINCT level) AS levels,
    SUM(JSON_EXTRACT(details_json, '$.isDemo') = CAST('true' AS JSON)) AS marked_demo,
    SUM(actor_user_id IS NULL) AS unattributed_demo_actors,
    MIN(created_at) AS earliest_utc, MAX(created_at) AS latest_utc
FROM system_logs WHERE source = 'DEMO_SEED_SYSTEM_LOGS';
SELECT category, level, COUNT(*) AS records FROM system_logs
WHERE source = 'DEMO_SEED_SYSTEM_LOGS' GROUP BY category, level ORDER BY category, level;
DROP TEMPORARY TABLE seed_system_log_samples;
