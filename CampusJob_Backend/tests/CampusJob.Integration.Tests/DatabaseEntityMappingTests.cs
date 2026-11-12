using System.Text.RegularExpressions;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Xunit;

namespace CampusJob.Integration.Tests;

public class DatabaseEntityMappingTests
{
    [Fact]
    public void ApplicationTargetsHaveIndependentUniquenessAndProtectRecurringJobOwnership()
    {
        using var context = CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;
        var entity = model.FindEntityType(typeof(CampusJob.Domain.Entities.Application))!;
        var project = entity.FindProperty("ProjectJobId")!;
        Assert.True(project.IsNullable);
        Assert.True(project.GetIsStored());
        Assert.Contains("job_time_slot_id IS NULL AND job_recurring_shift_id IS NULL", project.GetComputedColumnSql());
        foreach (var target in new[] { "JobTimeSlotId", "JobRecurringShiftId", "ProjectJobId" })
            Assert.Contains(entity.GetIndexes(), index => index.IsUnique &&
                index.Properties.Select(property => property.Name).SequenceEqual(new[] { "JobSeekerId", target }));
        var recurring = Assert.Single(entity.GetForeignKeys(), foreignKey => foreignKey.GetConstraintName() == "fk_app_recurring_shift");
        Assert.Equal(new[] { "JobRecurringShiftId", "JobId" }, recurring.Properties.Select(property => property.Name));
        Assert.Equal(new[] { "Id", "JobId" }, recurring.PrincipalKey.Properties.Select(property => property.Name));
        Assert.Equal(DeleteBehavior.Restrict, recurring.DeleteBehavior);
        Assert.Contains(entity.GetCheckConstraints(), constraint => constraint.Name == "chk_application_single_target");
    }

    private static CampusJobDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseMySql("Server=localhost;Database=CampusJobDB;User=root;",
                new MySqlServerVersion(new Version(8, 0, 21)), mysql => mysql.UseNetTopologySuite())
            .Options;
        return new CampusJobDbContext(options);
    }

    [Fact]
    public void Model_MatchesEveryTableColumnAndNullabilityInSuppliedSchema()
    {
        using var context = CreateContext();
        var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.sql"));
        var tables = Regex.Matches(sql, @"CREATE TABLE (\w+) \(([\s\S]*?)\) ENGINE=InnoDB;");
        var entities = context.GetService<IDesignTimeModel>().Model.GetEntityTypes().ToList();
        Assert.Equal(45, tables.Count);
        Assert.Equal(tables.Count, entities.Count);

        foreach (Match table in tables)
        {
            var tableName = table.Groups[1].Value;
            var entity = Assert.Single(entities, e => e.GetTableName() == tableName);
            var store = StoreObjectIdentifier.Table(tableName, null);
            var properties = entity.GetProperties().ToDictionary(p => p.GetColumnName(store)!);
            var body = Regex.Replace(table.Groups[2].Value, @"ENUM\(([\s\S]*?)\)\s+(NOT NULL|NULL)",
                m => "ENUM(" + Regex.Replace(m.Groups[1].Value, @"\s+", "") + ") " + m.Groups[2].Value);
            var columns = Regex.Matches(body,
                @"^\s*(\w+)\s+(BIGINT|INT|TINYINT|(?:VAR)?CHAR\(\d+\)|TEXT|DATE(?:TIME(?:\(\d+\))?)?|TIMESTAMP|TIME|BOOLEAN|DECIMAL\(\d+,\d+\)|DOUBLE|JSON|POINT(?: SRID \d+)?|ENUM\([^)]*\))([^\r\n]*)", RegexOptions.Multiline);
            Assert.Equal(columns.Count, properties.Count);
            Assert.DoesNotContain(entity.GetProperties(), p => p.IsShadowProperty() && p.GetComputedColumnSql() is null);
            foreach (Match column in columns)
            {
                var name = column.Groups[1].Value;
                Assert.True(properties.TryGetValue(name, out var property), tableName + "." + name);
                var nullable = !column.Groups[3].Value.Contains("NOT NULL") && !column.Groups[3].Value.Contains("PRIMARY KEY");
                Assert.Equal(nullable, property!.IsNullable);
                var expectedType = column.Groups[2].Value.Replace(" SRID 4326", "");
                var actualType = property.GetColumnType();
                if (expectedType == "BOOLEAN")
                {
                    if (string.Equals(actualType, "tinyint(1)", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(actualType, "tinyint", StringComparison.OrdinalIgnoreCase))
                    {
                        actualType = "BOOLEAN";
                    }
                    else
                    {
                        actualType = actualType?.Replace("(1)", "");
                    }
                }
                Assert.True(string.Equals(expectedType.Replace(" ", ""), actualType?.Replace(" ", ""), StringComparison.OrdinalIgnoreCase),
                    tableName + "." + name + ": " + property.GetColumnType());
                if (column.Groups[3].Value.Contains("AUTO_INCREMENT"))
                    Assert.Equal(ValueGenerated.OnAdd, property.ValueGenerated);
            }

            var primaryKey = Regex.Match(body, @"PRIMARY KEY \(([^)]+)\)");
            var expectedKeys = primaryKey.Success
                ? primaryKey.Groups[1].Value.Split(',').Select(c => c.Trim()).ToArray()
                : columns.Cast<Match>().Where(c => c.Groups[3].Value.Contains("PRIMARY KEY")).Select(c => c.Groups[1].Value).ToArray();
            Assert.Equal(expectedKeys, entity.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName(store)).ToArray());

            var foreignKeys = Regex.Matches(body,
                @"CONSTRAINT (\w+) FOREIGN KEY \(([^)]+)\)\s*REFERENCES (\w+)\(([^)]+)\) ON DELETE (CASCADE|RESTRICT|SET NULL)");
            Assert.Equal(foreignKeys.Count, entity.GetForeignKeys().Count());
            foreach (Match expected in foreignKeys)
            {
                var foreignKey = Assert.Single(entity.GetForeignKeys(), f => f.GetConstraintName() == expected.Groups[1].Value);
                Assert.Equal(expected.Groups[2].Value.Split(',').Select(c => c.Trim()),
                    foreignKey.Properties.Select(p => p.GetColumnName(store)));
                Assert.Equal(expected.Groups[3].Value, foreignKey.PrincipalEntityType.GetTableName());
                var principalStore = StoreObjectIdentifier.Table(expected.Groups[3].Value, null);
                Assert.Equal(expected.Groups[4].Value.Split(',').Select(c => c.Trim()),
                    foreignKey.PrincipalKey.Properties.Select(p => p.GetColumnName(principalStore)));
                Assert.Equal(expected.Groups[5].Value switch
                {
                    "CASCADE" => DeleteBehavior.Cascade,
                    "SET NULL" => DeleteBehavior.SetNull,
                    _ => DeleteBehavior.Restrict
                }, foreignKey.DeleteBehavior);
            }

            foreach (Match expected in Regex.Matches(body, @"UNIQUE KEY (\w+) \(([^)]+)\)"))
            {
                var expectedColumns = expected.Groups[2].Value.Split(',').Select(c => c.Trim()).ToArray();
                Assert.True(entity.GetIndexes().Any(i => i.IsUnique && i.Properties.Select(p => p.GetColumnName(store)).SequenceEqual(expectedColumns))
                    || entity.GetKeys().Any(k => k.Properties.Select(p => p.GetColumnName(store)).SequenceEqual(expectedColumns)),
                    tableName + ": " + expected.Groups[1].Value);
            }
        }
    }

    [Theory]
    [InlineData(ApplicationStatus.Offered, "OFFERED")]
    [InlineData(ApplicationStatus.OfferExpired, "OFFER_EXPIRED")]
    [InlineData(ApplicationStatus.CancelledConflict, "CANCELLED_CONFLICT")]
    [InlineData(ApplicationStatus.NoShow, "NO_SHOW")]
    public void ApplicationStatus_ConvertsToAndFromExactDatabaseValue(ApplicationStatus status, string sqlValue)
    {
        using var context = CreateContext();
        var property = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(CampusJob.Domain.Entities.Application))!.FindProperty("Status")!;
        var converter = property.GetValueConverter()!;
        Assert.Equal(sqlValue, converter.ConvertToProvider(status));
        Assert.Equal(status, converter.ConvertFromProvider(sqlValue));
    }

    [Theory]
    [InlineData(nameof(SystemLog.Category), SystemLogCategory.Authentication, "AUTHENTICATION")]
    [InlineData(nameof(SystemLog.Category), SystemLogCategory.DataChange, "DATA_CHANGE")]
    [InlineData(nameof(SystemLog.Category), SystemLogCategory.System, "SYSTEM")]
    [InlineData(nameof(SystemLog.Category), SystemLogCategory.Security, "SECURITY")]
    [InlineData(nameof(SystemLog.Level), SystemLogLevel.Information, "INFORMATION")]
    [InlineData(nameof(SystemLog.Level), SystemLogLevel.Warning, "WARNING")]
    [InlineData(nameof(SystemLog.Level), SystemLogLevel.Error, "ERROR")]
    [InlineData(nameof(SystemLog.Level), SystemLogLevel.Critical, "CRITICAL")]
    public void SystemLogEnums_ConvertToAndFromExactDatabaseValue(string propertyName, object value, string sqlValue)
    {
        using var context = CreateContext();
        var property = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(SystemLog))!
            .FindProperty(propertyName)!;
        var converter = property.GetValueConverter()!;
        Assert.Equal(sqlValue, converter.ConvertToProvider(value));
        Assert.Equal(value, converter.ConvertFromProvider(sqlValue));
    }

    [Fact]
    public void SystemLogCategory_UsesSystemAsTheUnsetValueForDatabaseDefaults()
    {
        using var context = CreateContext();
        var property = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(SystemLog))!
            .FindProperty(nameof(SystemLog.Category))!;

        Assert.Equal(SystemLogCategory.System, property.Sentinel);
        Assert.Equal(SystemLogCategory.System, property.GetDefaultValue());
        Assert.NotEqual(SystemLogCategory.Authentication, property.Sentinel);
    }

    [Fact]
    public void NewRestoreRequest_IsQueuedWithoutAnExecutionTimestamp()
    {
        var restore = new RestoreHistory();
        Assert.Equal(RestoreHistoryStatus.Queued, restore.Status);
        Assert.Equal(DateTimeKind.Utc, restore.RequestedAtUtc.Kind);
        Assert.Null(restore.StartedAtUtc);
        Assert.Null(restore.CompletedAtUtc);

        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(RestoreHistory))!;
        var status = entity.FindProperty(nameof(RestoreHistory.Status))!;
        Assert.Equal(RestoreHistoryStatus.Queued, status.Sentinel);
        Assert.Equal(RestoreHistoryStatus.Queued, status.GetDefaultValue());
        Assert.NotEqual(RestoreHistoryStatus.Running, status.Sentinel);
        Assert.True(entity.FindProperty(nameof(RestoreHistory.StartedAtUtc))!.IsNullable);
        Assert.False(entity.FindProperty(nameof(RestoreHistory.RequestedAtUtc))!.IsNullable);
        Assert.Contains(entity.GetIndexes(), index => index.GetDatabaseName() == "idx_restore_status_id" &&
            index.Properties.Select(property => property.Name).SequenceEqual(new[] { "Status", "Id" }));
    }

    [Theory]
    [InlineData(RestoreHistoryStatus.Running, "RUNNING")]
    [InlineData(RestoreHistoryStatus.Completed, "COMPLETED")]
    [InlineData(RestoreHistoryStatus.Failed, "FAILED")]
    [InlineData(RestoreHistoryStatus.Queued, "QUEUED")]
    public void RestoreStatus_RetainsExistingDatabaseValues(RestoreHistoryStatus status, string sqlValue)
    {
        using var context = CreateContext();
        var property = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(RestoreHistory))!
            .FindProperty(nameof(RestoreHistory.Status))!;
        Assert.Equal(sqlValue, property.GetValueConverter()!.ConvertToProvider(status));
        Assert.Equal(status, property.GetValueConverter()!.ConvertFromProvider(sqlValue));
    }

    [Fact]
    public void SpatialColumns_UsePointSrid4326AndSpatialIndexes()
    {
        using var context = CreateContext();
        foreach (var type in new[] { typeof(Job), typeof(JobSeeker), typeof(Recruiter) })
        {
            var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(type)!;
            var property = entity.FindProperty("Location")!;
            Assert.Equal("point", property.GetColumnType());
            Assert.Equal(4326, property.GetSpatialReferenceSystem());
            Assert.Contains(entity.GetIndexes(), index => index.IsSpatial() == true && index.Properties.Contains(property));
        }
        Assert.Contains("SRID 4326", context.Database.GenerateCreateScript());
    }
}
