START TRANSACTION;

ALTER TABLE `backup_records` MODIFY COLUMN `status` enum('CREATING','COMPLETED','FAILED','DELETED','QUEUED') CHARACTER SET utf8mb4 NOT NULL DEFAULT 'CREATING';

ALTER TABLE `backup_records` ADD `attempt_count` int NOT NULL DEFAULT 0;

ALTER TABLE `backup_records` ADD `completed_at` datetime(6) NULL;

ALTER TABLE `backup_records` ADD `error_message` varchar(500) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `backup_records` ADD `execution_token` varchar(32) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `backup_records` ADD `lease_until` datetime(6) NULL;

ALTER TABLE `backup_records` ADD `reason` varchar(500) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `backup_records` ADD `request_id` varchar(32) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `backup_records` ADD `requested_by_user_id` varchar(50) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `backup_records` ADD `sha256` varchar(64) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `backup_records` ADD `size_bytes` bigint NULL;

ALTER TABLE `backup_records` ADD `started_at` datetime(6) NULL;

ALTER TABLE `backup_records` ADD `storage_key` varchar(255) CHARACTER SET utf8mb4 NULL;

CREATE INDEX `idx_backup_status_id` ON `backup_records` (`status`, `id`);

CREATE UNIQUE INDEX `ux_backup_request_actor` ON `backup_records` (`requested_by_user_id`, `request_id`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261023082600_AddManualBackupMetadata', '8.0.11');

COMMIT;

