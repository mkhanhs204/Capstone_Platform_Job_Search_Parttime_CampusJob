using System.Text.RegularExpressions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using NetTopologySuite.Geometries;

namespace CampusJob.Integration.Tests;

// Opt in explicitly. The supplied connection's database is ignored; only this fixture's generated DB is changed.
public sealed class ApplicationMySqlTestDatabase : IAsyncLifetime
{
    public const string ConnectionVariable = "CAMPUSJOB_APPLICATION_TEST_MYSQL";
    public static readonly DateTime Now = new(2026, 11, 2, 10, 0, 0, DateTimeKind.Utc);
    private readonly string _name = "campusjob_app_test_" + Guid.NewGuid().ToString("N");
    private MySqlConnectionStringBuilder? _connection;
    private bool _created;

    public async Task InitializeAsync()
    {
        var connection = Environment.GetEnvironmentVariable(ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connection)) return;
        _connection = new(connection) { Database = string.Empty, Pooling = false, DateTimeKind = MySqlDateTimeKind.Utc };
        VerifyName();
        await ExecuteAsync($"CREATE DATABASE `{_name}` CHARACTER SET utf8mb4");
        _created = true;
        try
        {
            await using var context = Context();
            // Exercise the checked-in migrations, not a hand-written approximation of the schema.
            await context.Database.MigrateAsync();
        }
        catch { await DisposeAsync(); throw; }
    }

    public CampusJobDbContext Context()
    {
        if (!_created) throw new InvalidOperationException("The disposable MySQL fixture has not been initialized.");
        var connection = new MySqlConnectionStringBuilder(_connection!.ConnectionString) { Database = _name };
        return new(new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql(connection.ConnectionString, new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite()).Options);
    }

    public async Task<ApplicationScenario> SeedAsync()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var owner = "owner_" + suffix;
        var recruiterId = "rec_" + suffix;
        await using var context = Context();
        var seekerRole = await context.Roles.SingleAsync(role => role.Name == "JOBSEEKER");
        var recruiterRole = await context.Roles.SingleAsync(role => role.Name == "RECRUITER");
        var geometry = new GeometryFactory(new PrecisionModel(), 4326);
        Point Location() => geometry.CreatePoint(new Coordinate(106, 10));
        var profile = new JobSeeker
        {
            Id = owner, Location = Location(),
            User = new User { Id = owner, Username = owner, Email = owner + "@example.test", Role = seekerRole, AccountStatus = AccountStatus.Active }
        };
        var oldReference = Reference(owner);
        profile.SetCurrentCv(oldReference, "old.pdf", Now);
        context.JobSeekers.Add(profile);
        var job = new Job
        {
            Title = "Application concurrency test", Salary = 30000m, Status = JobStatus.Open,
            AiModerationStatus = JobAiModerationStatus.Approved, Location = Location(),
            Category = new Category { Name = "test-" + suffix },
            RecruiterId = recruiterId,
            Recruiter = new Recruiter
            {
                Id = recruiterId, Location = Location(), CompanyName = "Test company",
                User = new User { Id = recruiterId, Username = recruiterId, Email = recruiterId + "@example.test", Role = recruiterRole, AccountStatus = AccountStatus.Active }
            }
        };
        foreach (var hour in new[] { 8, 10, 12 })
            job.JobTimeSlots.Add(new JobTimeSlot { WorkDate = new DateOnly(2026, 11, 3), StartTime = TimeSpan.FromHours(hour), EndTime = TimeSpan.FromHours(hour + 4), Vacancies = 1 });
        job.JobCandidateCriteria.Add(new JobCandidateCriterion { CriterionName = "Skill", CriterionValue = "Service" });
        context.Jobs.Add(job);
        await context.SaveChangesAsync();
        var shifts = job.JobTimeSlots.OrderBy(shift => shift.StartTime).Select(shift => shift.Id).ToArray();
        return new(owner, job.Id, shifts[0], shifts[1], shifts[2], oldReference);
    }

    public static string Reference(string owner) => "https://res.cloudinary.com/test-cloud/raw/authenticated/campusjob/cvs/" +
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(owner))).ToLowerInvariant() +
        "/" + Guid.NewGuid().ToString("N") + ".pdf";

    public async Task WaitForRowLockAsync(CampusJobDbContext waitingContext, CancellationToken token, string tableName = "jobseeker")
    {
        // Recruiter preflight queries may open/close a different connection before the transaction.
        // Observe the connection that owns the mutation transaction, not a transient preflight read.
        while (waitingContext.Database.CurrentTransaction is null ||
            waitingContext.Database.GetDbConnection().State != System.Data.ConnectionState.Open)
            await Task.Delay(TimeSpan.FromMilliseconds(25), token);
        var connectionId = ((MySqlConnection)waitingContext.Database.GetDbConnection()).ServerThread;
        await using var observer = new MySqlConnection(_connection!.ConnectionString);
        await observer.OpenAsync(token);
        await using var command = new MySqlCommand("""
            SELECT COUNT(*) FROM performance_schema.data_lock_waits AS waits
            JOIN performance_schema.threads AS threads ON threads.THREAD_ID = waits.REQUESTING_THREAD_ID
            JOIN performance_schema.data_locks AS locks ON locks.ENGINE_LOCK_ID = waits.BLOCKING_ENGINE_LOCK_ID
            WHERE threads.PROCESSLIST_ID = @connectionId AND locks.OBJECT_SCHEMA = @database
                AND locks.OBJECT_NAME = @table
            """, observer);
        command.Parameters.AddWithValue("@connectionId", connectionId);
        command.Parameters.AddWithValue("@database", _name);
        command.Parameters.AddWithValue("@table", tableName);
        while (Convert.ToInt64(await command.ExecuteScalarAsync(token)) == 0)
            await Task.Delay(TimeSpan.FromMilliseconds(25), token);
    }

    public async Task DisposeAsync()
    {
        if (!_created) return;
        VerifyName();
        await ExecuteAsync($"DROP DATABASE IF EXISTS `{_name}`");
        _created = false;
    }

    private void VerifyName()
    {
        if (!Regex.IsMatch(_name, "\\Acampusjob_app_test_[a-f0-9]{32}\\z"))
            throw new InvalidOperationException("Refusing to modify an unexpected database.");
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new MySqlConnection(_connection!.ConnectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

public sealed record ApplicationScenario(string Owner, long JobId, long FirstShift, long OverlappingShift, long AdjacentShift, string OriginalCv);

public sealed class ApplicationMySqlFactAttribute : FactAttribute
{
    public ApplicationMySqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ApplicationMySqlTestDatabase.ConnectionVariable)))
            Skip = "Set CAMPUSJOB_APPLICATION_TEST_MYSQL to opt in; tests create/drop a disposable DB and require MySQL 8 performance_schema access.";
    }
}
