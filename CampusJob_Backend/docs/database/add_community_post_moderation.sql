START TRANSACTION;

ALTER TABLE `posts` ADD `ai_confidence_score` decimal(5,2) NULL;

ALTER TABLE `posts` ADD `ai_moderation_result_json` json NULL;

ALTER TABLE `posts` ADD `moderation_status` enum('NOT_ANALYZED','PASSED','FLAGGED','PENDING_REVIEW','HIDDEN') CHARACTER SET utf8mb4 NOT NULL DEFAULT 'NOT_ANALYZED';

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261031122615_AddCommunityPostModeration', '8.0.11');

COMMIT;

