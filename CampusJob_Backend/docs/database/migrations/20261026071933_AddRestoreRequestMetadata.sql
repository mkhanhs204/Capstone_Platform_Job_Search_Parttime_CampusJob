START TRANSACTION;

ALTER TABLE `restore_history` MODIFY COLUMN `status` enum('RUNNING','COMPLETED','FAILED','QUEUED') CHARACTER SET utf8mb4 NOT NULL DEFAULT 'QUEUED';

ALTER TABLE `restore_history` MODIFY COLUMN `started_at` datetime(6) NULL;

ALTER TABLE `restore_history` ADD `completed_at` datetime(6) NULL;

ALTER TABLE `restore_history` ADD `error_message` varchar(500) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `restore_history` ADD `reason` varchar(500) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `restore_history` ADD `requested_at` datetime(6) NULL;

UPDATE `restore_history` SET `requested_at` = COALESCE(`started_at`, UTC_TIMESTAMP(6)) WHERE `requested_at` IS NULL;

ALTER TABLE `restore_history` MODIFY COLUMN `requested_at` datetime(6) NOT NULL;

ALTER TABLE `restore_history` ADD `requested_by_user_id` varchar(50) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `restore_history` ADD `target_database` varchar(64) CHARACTER SET utf8mb4 NULL;

CREATE INDEX `idx_restore_status_id` ON `restore_history` (`status`, `id`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261026071933_AddRestoreRequestMetadata', '8.0.11');

COMMIT;

