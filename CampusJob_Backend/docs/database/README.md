# Database entities

The domain contains one entity per table in the supplied 41-table MySQL schema.
`schema.sql` is the normalized SQL from **Đề tài G50.md** (Markdown escapes removed).
It is a reference for a new database, not a migration for an existing deployment.

- User, JobSeeker and Recruiter IDs are strings (VARCHAR(50)); profile IDs are also their user foreign keys.
- BIGINT identifiers use long; category IDs use int. Join tables use their original composite keys.
- Timestamps are named *AtUtc in C# and mapped to the original SQL column names. WorkDate/BusyDate use DateOnly; times use TimeSpan.
- Location uses NetTopologySuite Point, SRID 4326 (X = longitude, Y = latitude). MySQL spatial support is enabled through Pomelo.
- ENUM properties use explicit conversions to the original uppercase SQL values, including underscores.
- JSON payloads remain JSON strings; optional fields are nullable. Defaults, lengths, checks, indexes and delete behaviors are configured in SchemaModelConfiguration.
- Applications reference both JobId and the composite (JobTimeSlotId, JobId) shift key. Vacancies belongs to JobTimeSlot.
- Review.RecruiterId/JobSeekerId, RecruiterQuotaLedger.JobId and SystemLog.ActorUserId have no foreign keys in the supplied DDL. No extra EF relationships are invented.
- Report.TargetId and ModerationAction.TargetId are polymorphic identifiers and have no target navigation.
- Payment and PostingQuota placeholders are replaced by RecruiterPackagePurchase, PaymentEvent, RecruiterQuota and RecruiterQuotaLedger.

Existing repositories, application DTOs/commands, events and controller route parameters use the corresponding new ID types. Application detail no longer reads the removed aggregate AI score/feedback fields; per-criterion results and task state are represented by ApplicationCriteriaResult and AiScreeningTask.

Scope: entities and persistence mapping. Offer locking, overlap validation, 12-hour deadlines, append-only auditing, workers, quota policies and RBAC require application-service implementations; EF mappings do not enforce cross-row business rules. No migration or database deployment is performed by this change.

Verification: run `dotnet test CampusJob.sln`. DatabaseEntityMappingTests builds the MySQL EF model without connecting to a server, compares tables/columns/nullability/keys/relationships with schema.sql, checks ENUM conversions and spatial mapping, and generates CREATE SQL. Live MySQL execution requires a configured test database.
