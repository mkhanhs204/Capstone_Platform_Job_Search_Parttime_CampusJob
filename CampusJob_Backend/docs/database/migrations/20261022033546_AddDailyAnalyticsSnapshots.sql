-- Apply after 20261022032617_ExpandSystemLogs, before starting analytics workers.
-- Equivalent to the EF Core AddDailyAnalyticsSnapshots migration.
CREATE TABLE `daily_analytics_snapshots` (
    `stats_date` date NOT NULL,
    `jobs_created` bigint NOT NULL,
    `reports_created` bigint NOT NULL,
    `calculated_at_utc` datetime(6) NOT NULL,
    CONSTRAINT `PK_daily_analytics_snapshots` PRIMARY KEY (`stats_date`)
) CHARACTER SET=utf8mb4;

CREATE INDEX `idx_report_created_at` ON `report` (`created_at`);

CREATE INDEX `idx_jobs_created_at` ON `jobs` (`created_at`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261022033546_AddDailyAnalyticsSnapshots', '8.0.11');
