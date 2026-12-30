START TRANSACTION;

ALTER TABLE `applications` ADD `ai_consent_at` datetime NULL;

ALTER TABLE `applications` ADD `ai_consent_version` varchar(20) CHARACTER SET utf8mb4 NULL;

ALTER TABLE `ai_screening_tasks` MODIFY COLUMN `status` enum('PENDING','PROCESSING','COMPLETED','FAILED','MANUAL_REVIEW') CHARACTER SET utf8mb4 NOT NULL DEFAULT 'PENDING';

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261230111243_AddAiScreeningConsent', '8.0.11');

COMMIT;

