START TRANSACTION;

CREATE UNIQUE INDEX `ux_backup_name` ON `backup_records` (`backup_name`);

ALTER TABLE `backup_records` DROP INDEX `ux_backup_request_actor`;

ALTER TABLE `backup_records` DROP COLUMN `request_id`;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261023090000_UseUniqueBackupNames', '8.0.11');

COMMIT;

