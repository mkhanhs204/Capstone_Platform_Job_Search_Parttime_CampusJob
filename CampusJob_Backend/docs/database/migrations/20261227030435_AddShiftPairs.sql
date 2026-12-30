START TRANSACTION;

CREATE TABLE `shift_pairs` (
    `id` bigint NOT NULL AUTO_INCREMENT,
    `jobseeker_id` varchar(50) CHARACTER SET utf8mb4 NOT NULL,
    `primary_application_id` bigint NOT NULL,
    `secondary_application_id` bigint NOT NULL,
    `rest_minutes` int NOT NULL DEFAULT 15,
    `secondary_reminder_enabled` tinyint(1) NOT NULL DEFAULT FALSE,
    `primary_leave_at` datetime NULL,
    `secondary_leave_at` datetime NULL,
    `primary_outcome_notified_at` datetime NULL,
    `secondary_outcome_notified_at` datetime NULL,
    `created_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `updated_at` datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT `PK_shift_pairs` PRIMARY KEY (`id`),
    CONSTRAINT `chk_shift_pair_rest` CHECK (rest_minutes IN (0, 15, 30, 60)),
    CONSTRAINT `fk_shift_pair_primary` FOREIGN KEY (`primary_application_id`) REFERENCES `applications` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_shift_pair_secondary` FOREIGN KEY (`secondary_application_id`) REFERENCES `applications` (`id`) ON DELETE CASCADE,
    CONSTRAINT `fk_shift_pair_seeker` FOREIGN KEY (`jobseeker_id`) REFERENCES `jobseeker` (`id`) ON DELETE CASCADE
) CHARACTER SET=utf8mb4;

CREATE INDEX `idx_shift_pair_primary` ON `shift_pairs` (`primary_application_id`);

CREATE INDEX `idx_shift_pair_seeker` ON `shift_pairs` (`jobseeker_id`);

CREATE UNIQUE INDEX `uq_shift_pair_secondary` ON `shift_pairs` (`secondary_application_id`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261227030435_AddShiftPairs', '8.0.11');

COMMIT;

