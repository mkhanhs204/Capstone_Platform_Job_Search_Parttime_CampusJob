using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.CandidateEvaluations.Services;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;
using CampusJob.Infrastructure.Persistence;
using CampusJob.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CampusJob.Integration.Tests;

public sealed class CandidateScoringSettingsTests
{
    [Fact]
    public async Task AdminCanChangeSettingsAndASeparateRequestReadsTheSavedValues()
    {
        var options = new DbContextOptionsBuilder<CampusJobDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new CampusJobDbContext(options);
        await db.Database.EnsureCreatedAsync();
        db.Roles.AddRange(new Role { Id = 1, Name = "ADMIN" }, new Role { Id = 2, Name = "MANAGER" });
        db.Users.AddRange(
            new User { Id = "admin", Username = "admin", Email = "admin@test.local", RoleId = 1, AccountStatus = AccountStatus.Active },
            new User { Id = "manager", Username = "manager", Email = "manager@test.local", RoleId = 2, AccountStatus = AccountStatus.Active });
        await db.SaveChangesAsync();

        var repository = new CandidateScoringSettingsRepository(db);
        var admin = new CandidateScoringSettingsHandler(new Caller("admin"), new UserAccountRepository(db), repository);
        Assert.Equal(CandidateScoringSettings.Default, await admin.GetAsync(default));

        var update = new CandidateScoringSettingsUpdate(4, 2, 85, false, 75);
        var manager = new CandidateScoringSettingsHandler(new Caller("manager"), new UserAccountRepository(db), repository);
        var denied = await Assert.ThrowsAsync<AppException>(() => manager.UpdateAsync(update, default));
        Assert.Equal(ErrorCode.AdminAccessRequired, denied.ErrorCode);
        await Assert.ThrowsAsync<ValidationException>(() => admin.UpdateAsync(update with { RequiredWeight = 0 }, default));
        await Assert.ThrowsAsync<ValidationException>(() => admin.UpdateAsync(update with { GeneralCriterionPassThreshold = 0 }, default));
        await Assert.ThrowsAsync<ValidationException>(() => admin.UpdateAsync(update with { GeneralCriterionPassThreshold = 101 }, default));
        Assert.Equal(CandidateScoringSettings.Default, await admin.GetAsync(default));

        var saved = await admin.UpdateAsync(update, default);
        Assert.Equal(new CandidateScoringSettings(4, 2, 85, false, 75), saved);
        await using var newRequest = new CampusJobDbContext(options);
        var separateRepository = new CandidateScoringSettingsRepository(newRequest);
        Assert.Equal(saved, await separateRepository.GetAsync());
        await separateRepository.SaveAsync(saved with { GeneralCriterionPassThreshold = 90 });
        var legacyUpdate = await admin.UpdateAsync(new CandidateScoringSettingsUpdate(3, 1, 70, true), default);
        Assert.Equal(new CandidateScoringSettings(3, 1, 70, true, 90), legacyUpdate);
        Assert.Equal(legacyUpdate, await separateRepository.GetAsync());
        Assert.Equal(1, await newRequest.CandidateScoringSettings.CountAsync());
    }

    private sealed record Caller(string UserId) : ICurrentUser
    {
        public string? Email => null;
        public string Role => "ADMIN";
        public bool IsAuthenticated => true;
    }
}
