START TRANSACTION;

ALTER TABLE `users` ADD `warning_count` int NOT NULL DEFAULT 0;

ALTER TABLE `users` ADD `next_warning_decay_at` datetime(6) NULL;

UPDATE users AS u
INNER JOIN recruiter AS r ON r.id = u.id
LEFT JOIN (
    SELECT user_id, MAX(created_at) AS warned_at
    FROM notification
    WHERE source_event_type = 'JOB_MOD_REJECTED' AND LOWER(title) LIKE '%cảnh cáo%'
    GROUP BY user_id
) AS n ON n.user_id = u.id
SET u.warning_count = r.job_rejection_warning_count,
    u.next_warning_decay_at = DATE_ADD(COALESCE(n.warned_at, UTC_TIMESTAMP(6)), INTERVAL 3 DAY)
WHERE r.job_rejection_warning_count > 0;

CREATE INDEX `idx_users_warning_decay` ON `users` (`next_warning_decay_at`);

ALTER TABLE `recruiter` DROP COLUMN `job_rejection_warning_count`;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261214160116_MoveModerationWarningsToUsers', '8.0.11');

COMMIT;
