-- Sample policies for the local CampusJob database. Existing policies are preserved.
-- Automatic hiding starts disabled; FLAG/PENDING_REVIEW examples start enabled.
SET NAMES utf8mb4;
START TRANSACTION;
CREATE TEMPORARY TABLE seed_ai_policies (
    rule_name VARCHAR(150) NOT NULL,
    rule_scope VARCHAR(10) NOT NULL,
    confidence_threshold DECIMAL(5,2) NOT NULL,
    moderation_action VARCHAR(20) NOT NULL,
    is_active BOOLEAN NOT NULL,
    PRIMARY KEY (rule_name, rule_scope)
);
INSERT INTO seed_ai_policies VALUES
('Chờ duyệt tin tuyển dụng nghi vấn', 'JOB', 80.00, 'PENDING_REVIEW', TRUE),
('Ẩn tin tuyển dụng có rủi ro cao', 'JOB', 95.00, 'HIDE', FALSE),
('Gắn cờ bài viết cộng đồng nghi vấn', 'POST', 70.00, 'FLAG', TRUE),
('Chờ duyệt bài viết cộng đồng', 'POST', 85.00, 'PENDING_REVIEW', TRUE),
('Gắn cờ bình luận nghi vấn', 'COMMENT', 70.00, 'FLAG', TRUE),
('Ẩn bình luận có rủi ro cao', 'COMMENT', 95.00, 'HIDE', FALSE),
('Gắn cờ đánh giá nghi vấn', 'REVIEW', 75.00, 'FLAG', TRUE),
('Chờ duyệt đánh giá', 'REVIEW', 85.00, 'PENDING_REVIEW', TRUE),
('Gắn cờ nội dung có dấu hiệu vi phạm', 'ALL', 65.00, 'FLAG', TRUE),
('Ẩn nội dung có rủi ro rất cao', 'ALL', 98.00, 'HIDE', FALSE);

INSERT INTO moderation_rules (rule_name, rule_scope, confidence_threshold, moderation_action,
    is_active, created_at, updated_at)
SELECT sample.rule_name, sample.rule_scope, sample.confidence_threshold, sample.moderation_action,
    sample.is_active, UTC_TIMESTAMP(), UTC_TIMESTAMP()
FROM seed_ai_policies sample
WHERE NOT EXISTS (
    SELECT 1 FROM moderation_rules existing
    WHERE existing.rule_name = sample.rule_name AND existing.rule_scope = sample.rule_scope
);
SET @inserted_policies = ROW_COUNT();
COMMIT;

SELECT @inserted_policies AS inserted_policies;
SELECT COUNT(*) AS sample_policies, SUM(policy.is_active) AS enabled_policies,
    SUM(NOT policy.is_active) AS disabled_policies
FROM moderation_rules policy
JOIN seed_ai_policies sample ON sample.rule_name = policy.rule_name AND sample.rule_scope = policy.rule_scope;
SELECT policy.id, policy.rule_name, policy.rule_scope, policy.confidence_threshold,
    policy.moderation_action, policy.is_active
FROM moderation_rules policy
JOIN seed_ai_policies sample ON sample.rule_name = policy.rule_name AND sample.rule_scope = policy.rule_scope
ORDER BY policy.id;
DROP TEMPORARY TABLE seed_ai_policies;
