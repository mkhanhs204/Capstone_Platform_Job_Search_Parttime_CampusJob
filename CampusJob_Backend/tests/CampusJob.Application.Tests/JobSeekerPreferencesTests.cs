using CampusJob.Application.Abstractions.Common;
using CampusJob.Application.Abstractions.Persistence;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Preferences;
using CampusJob.Application.Features.Preferences.Commands.UpdatePreferences;
using CampusJob.Application.Features.Preferences.Queries.GetMyPreferences;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Enums;

namespace CampusJob.Application.Tests;

public class JobSeekerPreferencesTests
{
    // =========================================================================
    // PHẦN 1: UNIT TESTS CHO JobSeekerPreferenceRules.ValidateUpdatePreferences
    // =========================================================================

    [Fact]
    public void ValidateUpdatePreferences_ShouldSucceed_WhenAllInputsAreValid()
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = 35000m,
            MaxDistanceKm = 10.0m,
            WeightDistance = 1.5m,
            WeightSalary = 2.0m,
            WeightCategory = 1.0m,
            PreferredCategoryIds = [1, 2, 7]
        };

        // Act & Assert (Không quăng exception)
        var exception = Record.Exception(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));
        Assert.Null(exception);
    }

    [Fact]
    public void ValidateUpdatePreferences_ShouldSucceed_WhenExpectedSalaryMinIsNull()
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = null,
            MaxDistanceKm = 15.0m,
            WeightDistance = 1.0m,
            WeightSalary = 1.0m,
            WeightCategory = 1.0m,
            PreferredCategoryIds = [3]
        };

        var exception = Record.Exception(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));
        Assert.Null(exception);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ValidateUpdatePreferences_ShouldSucceed_WhenPreferredCategoryIdsIsEmptyOrNull(bool isNull)
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = 25000m,
            MaxDistanceKm = 5.0m,
            WeightDistance = 1.0m,
            WeightSalary = 1.0m,
            WeightCategory = 1.0m,
            PreferredCategoryIds = isNull ? null! : []
        };

        var exception = Record.Exception(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));
        Assert.Null(exception);
    }

    [Fact]
    public void ValidateUpdatePreferences_ShouldSucceed_AtAllowedBoundaries()
    {
        // Kiểm tra cận biên:
        // MaxDistanceKm: 0.01 (nhỏ nhất > 0), 500.00 (lớn nhất)
        // ExpectedSalaryMin: 0.01, 100,000,000.00
        // Weights: 0.00 đến 99.99, tổng W > 0
        var commandMin = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = 0.01m,
            MaxDistanceKm = 0.01m,
            WeightDistance = 0.01m,
            WeightSalary = 0m,
            WeightCategory = 0m,
            PreferredCategoryIds = [1]
        };
        var exMin = Record.Exception(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(commandMin));
        Assert.Null(exMin);

        var commandMax = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = 100_000_000.00m,
            MaxDistanceKm = 500.00m,
            WeightDistance = 99.99m,
            WeightSalary = 99.99m,
            WeightCategory = 99.99m,
            PreferredCategoryIds = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]
        };
        var exMax = Record.Exception(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(commandMax));
        Assert.Null(exMax);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    [InlineData(-10)]
    public void ValidateUpdatePreferences_ShouldFail_WhenMaxDistanceKmIsZeroOrNegative(decimal invalidDistance)
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = invalidDistance,
            WeightDistance = 1.0m,
            WeightSalary = 1.0m,
            WeightCategory = 1.0m
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));

        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.MaxDistanceKm)));
    }

    [Theory]
    [InlineData(500.01)]
    [InlineData(1000)]
    public void ValidateUpdatePreferences_ShouldFail_WhenMaxDistanceKmExceedsLimit(decimal invalidDistance)
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = invalidDistance,
            WeightDistance = 1.0m,
            WeightSalary = 1.0m,
            WeightCategory = 1.0m
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));

        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.MaxDistanceKm)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-25000)]
    public void ValidateUpdatePreferences_ShouldFail_WhenExpectedSalaryMinIsZeroOrNegative(decimal invalidSalary)
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = invalidSalary,
            MaxDistanceKm = 10m,
            WeightDistance = 1.0m,
            WeightSalary = 1.0m,
            WeightCategory = 1.0m
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));

        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.ExpectedSalaryMin)));
    }

    [Theory]
    [InlineData(100_000_000.01)]
    [InlineData(200_000_000)]
    public void ValidateUpdatePreferences_ShouldFail_WhenExpectedSalaryMinExceedsLimit(decimal invalidSalary)
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = invalidSalary,
            MaxDistanceKm = 10m,
            WeightDistance = 1.0m,
            WeightSalary = 1.0m,
            WeightCategory = 1.0m
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));

        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.ExpectedSalaryMin)));
    }

    [Fact]
    public void ValidateUpdatePreferences_ShouldFail_WhenAnyWeightIsNegative()
    {
        var cmdNegativeDist = new UpdateJobSeekerPreferencesCommand
        {
            WeightDistance = -0.5m,
            WeightSalary = 1m,
            WeightCategory = 1m
        };
        var ex1 = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(cmdNegativeDist));
        Assert.True(ex1.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.WeightDistance)));

        var cmdNegativeSalary = new UpdateJobSeekerPreferencesCommand
        {
            WeightDistance = 1m,
            WeightSalary = -1m,
            WeightCategory = 1m
        };
        var ex2 = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(cmdNegativeSalary));
        Assert.True(ex2.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.WeightSalary)));

        var cmdNegativeCat = new UpdateJobSeekerPreferencesCommand
        {
            WeightDistance = 1m,
            WeightSalary = 1m,
            WeightCategory = -0.01m
        };
        var ex3 = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(cmdNegativeCat));
        Assert.True(ex3.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.WeightCategory)));
    }

    [Fact]
    public void ValidateUpdatePreferences_ShouldFail_WhenAnyWeightExceedsMaxAllowed()
    {
        var cmdHighDist = new UpdateJobSeekerPreferencesCommand
        {
            WeightDistance = 100.00m,
            WeightSalary = 1m,
            WeightCategory = 1m
        };
        var ex1 = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(cmdHighDist));
        Assert.True(ex1.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.WeightDistance)));

        var cmdHighSalary = new UpdateJobSeekerPreferencesCommand
        {
            WeightDistance = 1m,
            WeightSalary = 100.50m,
            WeightCategory = 1m
        };
        var ex2 = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(cmdHighSalary));
        Assert.True(ex2.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.WeightSalary)));

        var cmdHighCat = new UpdateJobSeekerPreferencesCommand
        {
            WeightDistance = 1m,
            WeightSalary = 1m,
            WeightCategory = 100.01m
        };
        var ex3 = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(cmdHighCat));
        Assert.True(ex3.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.WeightCategory)));
    }

    [Fact]
    public void ValidateUpdatePreferences_ShouldFail_WhenSumOfWeightsIsZeroOrNegative()
    {
        // Khi tất cả trọng số = 0 thì W = 0, gây chia cho 0 ở công thức MatchScore
        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = 10m,
            WeightDistance = 0m,
            WeightSalary = 0m,
            WeightCategory = 0m,
            WeightSchedule = 0m
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));

        Assert.True(ex.Errors.ContainsKey("Weights"));
    }

    [Theory]
    [InlineData(new int[] { 0 })]
    [InlineData(new int[] { 1, -1 })]
    [InlineData(new int[] { -5, 2 })]
    public void ValidateUpdatePreferences_ShouldFail_WhenPreferredCategoryIdsContainNonPositiveValue(int[] invalidCategoryIds)
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            PreferredCategoryIds = invalidCategoryIds
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));

        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.PreferredCategoryIds)));
        Assert.Contains("positive integers", ex.Errors[nameof(UpdateJobSeekerPreferencesCommand.PreferredCategoryIds)][0]);
    }

    [Fact]
    public void ValidateUpdatePreferences_ShouldFail_WhenPreferredCategoryIdsContainDuplicates()
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            PreferredCategoryIds = [1, 2, 2, 3]
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));

        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.PreferredCategoryIds)));
        Assert.Contains("Duplicate", ex.Errors[nameof(UpdateJobSeekerPreferencesCommand.PreferredCategoryIds)][0]);
    }

    [Fact]
    public void ValidateUpdatePreferences_ShouldAccumulateMultipleErrors_WhenMultipleFieldsAreInvalid()
    {
        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = -5m,
            ExpectedSalaryMin = 0m,
            WeightDistance = -1m,
            WeightSalary = 0m,
            WeightCategory = 0m,
            PreferredCategoryIds = [1, 1]
        };

        var ex = Assert.Throws<ValidationException>(() =>
            JobSeekerPreferenceRules.ValidateUpdatePreferences(command));

        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.MaxDistanceKm)));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.ExpectedSalaryMin)));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.WeightDistance)));
        Assert.True(ex.Errors.ContainsKey(nameof(UpdateJobSeekerPreferencesCommand.PreferredCategoryIds)));
    }

    // =========================================================================
    // PHẦN 2: UNIT TESTS CHO GetMyPreferencesHandler
    // =========================================================================

    [Fact]
    public async Task GetMyPreferences_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        var currentUser = new FakeCurrentUser(userId: null, isAuthenticated: false);
        var repo = new FakeJobSeekerRepository();
        var handler = new GetMyPreferencesHandler(currentUser, repo);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetMyPreferencesQuery()));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetMyPreferences_ShouldThrowAppException_WhenUserIdIsEmptyOrWhitespace(string invalidUserId)
    {
        var currentUser = new FakeCurrentUser(userId: invalidUserId, isAuthenticated: true);
        var repo = new FakeJobSeekerRepository();
        var handler = new GetMyPreferencesHandler(currentUser, repo);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetMyPreferencesQuery()));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task GetMyPreferences_ShouldThrowAppException_WhenJobSeekerDoesNotExist()
    {
        var currentUser = new FakeCurrentUser("non-existing-js");
        var repo = new FakeJobSeekerRepository { JobSeekerExists = false };
        var handler = new GetMyPreferencesHandler(currentUser, repo);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(new GetMyPreferencesQuery()));

        Assert.Equal(ErrorCode.JobSeekerNotFound.Code, ex.ErrorCode.Code);
    }

    [Fact]
    public async Task GetMyPreferences_ShouldReturnDefaultsAndAll12Categories_WhenNoPreferencesSavedYet()
    {
        const string jobSeekerId = "js-newbie";
        var currentUser = new FakeCurrentUser(jobSeekerId);
        var repo = new FakeJobSeekerRepository();
        var handler = new GetMyPreferencesHandler(currentUser, repo);

        var result = await handler.HandleAsync(new GetMyPreferencesQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(jobSeekerId, result.Value.JobSeekerId);
        Assert.Null(result.Value.ExpectedSalaryMin);
        Assert.Equal(10.00m, result.Value.MaxDistanceKm);
        Assert.Equal(1.00m, result.Value.WeightDistance);
        Assert.Equal(1.00m, result.Value.WeightSalary);
        Assert.Equal(1.00m, result.Value.WeightCategory);
        Assert.Empty(result.Value.PreferredCategories);
        Assert.Equal(12, result.Value.AvailableCategories.Count);

        // Kiểm tra danh mục 12 nhóm ngành có chuẩn hóa đầy đủ tên
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 1 && c.Name == "Bán lẻ và dịch vụ");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 2 && c.Name == "Ăn uống – khách sạn");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 3 && c.Name == "Giao hàng và vận chuyển");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 4 && c.Name == "Giáo dục");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 5 && c.Name == "Chăm sóc khách hàng");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 6 && c.Name == "Marketing và truyền thông");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 7 && c.Name == "Thiết kế và công nghệ");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 8 && c.Name == "Ngôn ngữ");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 9 && c.Name == "Sự kiện và giải trí");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 10 && c.Name == "Du lịch");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 11 && c.Name == "Tư vấn và kinh doanh");
        Assert.Contains(result.Value.AvailableCategories, c => c.CategoryId == 12 && c.Name == "Việc làm tại nhà");
    }

    [Fact]
    public async Task GetMyPreferences_ShouldReturnStoredPreferences_WhenPreferencesExist()
    {
        const string jobSeekerId = "js-experienced";
        var currentUser = new FakeCurrentUser(jobSeekerId);
        var repo = new FakeJobSeekerRepository();

        var existingPreference = new JobSeekerPreference
        {
            JobSeekerId = jobSeekerId,
            ExpectedSalaryMin = 45000m,
            MaxDistanceKm = 15.5m,
            WeightDistance = 2.0m,
            WeightSalary = 3.0m,
            WeightCategory = 1.5m
        };
        await repo.UpsertPreferencesAsync(existingPreference, [2, 4]);

        var handler = new GetMyPreferencesHandler(currentUser, repo);
        var result = await handler.HandleAsync(new GetMyPreferencesQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal(jobSeekerId, result.Value.JobSeekerId);
        Assert.Equal(45000m, result.Value.ExpectedSalaryMin);
        Assert.Equal(15.5m, result.Value.MaxDistanceKm);
        Assert.Equal(2.0m, result.Value.WeightDistance);
        Assert.Equal(3.0m, result.Value.WeightSalary);
        Assert.Equal(1.5m, result.Value.WeightCategory);

        Assert.Equal(2, result.Value.PreferredCategories.Count);
        Assert.Equal([2, 4], result.Value.PreferredCategories.Select(pc => pc.CategoryId));
        Assert.Equal(["Ăn uống – khách sạn", "Giáo dục"], result.Value.PreferredCategories.Select(pc => pc.CategoryName));
        Assert.Equal(12, result.Value.AvailableCategories.Count);
    }

    // =========================================================================
    // PHẦN 3: UNIT TESTS CHO UpdateJobSeekerPreferencesHandler
    // =========================================================================

    [Fact]
    public async Task UpdatePreferences_ShouldThrowAppException_WhenUserIsNotAuthenticated()
    {
        var currentUser = new FakeCurrentUser(userId: null, isAuthenticated: false);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateJobSeekerPreferencesHandler(currentUser, repo, uow);

        var command = new UpdateJobSeekerPreferencesCommand();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdatePreferences_ShouldThrowAppException_WhenUserIdIsEmptyOrWhitespace(string invalidUserId)
    {
        var currentUser = new FakeCurrentUser(userId: invalidUserId, isAuthenticated: true);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateJobSeekerPreferencesHandler(currentUser, repo, uow);

        var command = new UpdateJobSeekerPreferencesCommand();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.AuthenticationRequired.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task UpdatePreferences_ShouldThrowValidationException_BeforeAccessingRepository_WhenValidationFails()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateJobSeekerPreferencesHandler(currentUser, repo, uow);

        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = -1m // Không hợp lệ
        };

        await Assert.ThrowsAsync<ValidationException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(0, repo.ExistsCallsCount);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task UpdatePreferences_ShouldThrowAppException_WhenJobSeekerDoesNotExist()
    {
        var currentUser = new FakeCurrentUser("js-not-found");
        var repo = new FakeJobSeekerRepository { JobSeekerExists = false };
        var uow = new FakeUnitOfWork();
        var handler = new UpdateJobSeekerPreferencesHandler(currentUser, repo, uow);

        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = 10m
        };

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.JobSeekerNotFound.Code, ex.ErrorCode.Code);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task UpdatePreferences_ShouldThrowAppException_WhenCategoryIdsContainNonExistentId()
    {
        var currentUser = new FakeCurrentUser("js-001");
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateJobSeekerPreferencesHandler(currentUser, repo, uow);

        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = 10m,
            PreferredCategoryIds = [1, 999] // 999 không tồn tại trong 12 categories
        };

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            handler.HandleAsync(command));

        Assert.Equal(ErrorCode.PreferenceInvalidCategoryIds.Code, ex.ErrorCode.Code);
        Assert.Null(repo.StoredPreference);
        Assert.Equal(0, uow.SaveChangesCount);
    }

    [Fact]
    public async Task UpdatePreferences_ShouldPersistPreferences_AndReturnMappedDto_WhenInputsAreValid()
    {
        const string jobSeekerId = "js-001";
        var currentUser = new FakeCurrentUser(jobSeekerId);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateJobSeekerPreferencesHandler(currentUser, repo, uow);

        var command = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = 40000m,
            MaxDistanceKm = 12.5m,
            WeightDistance = 2.0m,
            WeightSalary = 1.5m,
            WeightCategory = 1.0m,
            PreferredCategoryIds = [1, 3, 7]
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, uow.SaveChangesCount);
        Assert.NotNull(repo.StoredPreference);

        // Kiểm tra dữ liệu được lưu vào entity
        Assert.Equal(jobSeekerId, repo.StoredPreference.JobSeekerId);
        Assert.Equal(40000m, repo.StoredPreference.ExpectedSalaryMin);
        Assert.Equal(12.5m, repo.StoredPreference.MaxDistanceKm);
        Assert.Equal(2.0m, repo.StoredPreference.WeightDistance);
        Assert.Equal(1.5m, repo.StoredPreference.WeightSalary);
        Assert.Equal(1.0m, repo.StoredPreference.WeightCategory);

        // Kiểm tra dữ liệu trả về DTO
        Assert.Equal(jobSeekerId, result.Value.JobSeekerId);
        Assert.Equal(40000m, result.Value.ExpectedSalaryMin);
        Assert.Equal(12.5m, result.Value.MaxDistanceKm);
        Assert.Equal(3, result.Value.PreferredCategories.Count);
        Assert.Equal([1, 3, 7], result.Value.PreferredCategories.Select(c => c.CategoryId));
        Assert.Equal(12, result.Value.AvailableCategories.Count);
    }

    [Fact]
    public async Task UpdatePreferences_ShouldSucceedWithEmptyPreferredCategories_WhenNoCategoriesSpecified()
    {
        const string jobSeekerId = "js-001";
        var currentUser = new FakeCurrentUser(jobSeekerId);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateJobSeekerPreferencesHandler(currentUser, repo, uow);

        var command = new UpdateJobSeekerPreferencesCommand
        {
            MaxDistanceKm = 8.0m,
            PreferredCategoryIds = []
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, uow.SaveChangesCount);
        Assert.Empty(result.Value.PreferredCategories);
        Assert.Equal(12, result.Value.AvailableCategories.Count);
    }

    [Fact]
    public async Task UpdatePreferences_ShouldSucceedWithNullExpectedSalaryMin_WhenSalaryIsNotProvided()
    {
        const string jobSeekerId = "js-001";
        var currentUser = new FakeCurrentUser(jobSeekerId);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateJobSeekerPreferencesHandler(currentUser, repo, uow);

        var command = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = null,
            MaxDistanceKm = 10m
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.ExpectedSalaryMin);
        Assert.Null(repo.StoredPreference!.ExpectedSalaryMin);
        Assert.Equal(1, uow.SaveChangesCount);
    }

    [Fact]
    public async Task UpdatePreferences_ShouldRoundValuesToTwoDecimalPlaces_WhenInputsHaveMoreDecimals()
    {
        const string jobSeekerId = "js-001";
        var currentUser = new FakeCurrentUser(jobSeekerId);
        var repo = new FakeJobSeekerRepository();
        var uow = new FakeUnitOfWork();
        var handler = new UpdateJobSeekerPreferencesHandler(currentUser, repo, uow);

        var command = new UpdateJobSeekerPreferencesCommand
        {
            ExpectedSalaryMin = 35000.555m,
            MaxDistanceKm = 12.3456m,
            WeightDistance = 1.234m,
            WeightSalary = 2.567m,
            WeightCategory = 0.888m,
            PreferredCategoryIds = [1]
        };

        var result = await handler.HandleAsync(command);

        Assert.True(result.IsSuccess);
        Assert.Equal(35000.56m, result.Value.ExpectedSalaryMin);
        Assert.Equal(12.35m, result.Value.MaxDistanceKm);
        Assert.Equal(1.23m, result.Value.WeightDistance);
        Assert.Equal(2.57m, result.Value.WeightSalary);
        Assert.Equal(0.89m, result.Value.WeightCategory);

        Assert.Equal(35000.56m, repo.StoredPreference!.ExpectedSalaryMin);
        Assert.Equal(12.35m, repo.StoredPreference.MaxDistanceKm);
        Assert.Equal(1.23m, repo.StoredPreference.WeightDistance);
        Assert.Equal(2.57m, repo.StoredPreference.WeightSalary);
        Assert.Equal(0.89m, repo.StoredPreference.WeightCategory);
    }

    // =========================================================================
    // FAKE TEST DOUBLES CHO CHẶNG 1
    // =========================================================================

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public FakeCurrentUser(string? userId, bool isAuthenticated = true)
        {
            UserId = userId;
            IsAuthenticated = isAuthenticated;
        }

        public string? UserId { get; }
        public string? Email => "student@campusjob.vn";
        public string? Role => "JOBSEEKER";
        public bool IsAuthenticated { get; }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveChangesCount++;
            return Task.FromResult(1);
        }

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeJobSeekerRepository : IJobSeekerRepository
    {
        public bool JobSeekerExists { get; set; } = true;
        public int ExistsCallsCount { get; private set; }
        public JobSeekerPreference? StoredPreference { get; private set; }

        private readonly List<Category> _catalogCategories =
        [
            new() { Id = 1,  Name = "Bán lẻ và dịch vụ",         Description = "Nhân viên cửa hàng tiện lợi, siêu thị, shop thời trang, thu ngân, tư vấn bán hàng" },
            new() { Id = 2,  Name = "Ăn uống – khách sạn",       Description = "Phục vụ bàn, pha chế, phụ bếp, lễ tân, buồng phòng, tổ chức tiệc" },
            new() { Id = 3,  Name = "Giao hàng và vận chuyển",   Description = "Shipper, giao đồ ăn, giao hàng theo ca, tài xế công nghệ" },
            new() { Id = 4,  Name = "Giáo dục",                  Description = "Gia sư, trợ giảng, giáo viên ngoại ngữ, dạy kỹ năng hoặc dạy trực tuyến" },
            new() { Id = 5,  Name = "Chăm sóc khách hàng",       Description = "Trực tổng đài, tư vấn online, trả lời tin nhắn, hỗ trợ khách hàng từ xa" },
            new() { Id = 6,  Name = "Marketing và truyền thông", Description = "Viết nội dung, quản trị fanpage, SEO, chạy quảng cáo, tiếp thị liên kết, quay dựng video" },
            new() { Id = 7,  Name = "Thiết kế và công nghệ",     Description = "Thiết kế đồ họa, chỉnh sửa ảnh/video, lập trình freelancer, kiểm thử website, nhập dữ liệu" },
            new() { Id = 8,  Name = "Ngôn ngữ",                  Description = "Biên dịch, phiên dịch, phụ đề phim, viết và hiệu đính nội dung" },
            new() { Id = 9,  Name = "Sự kiện và giải trí",       Description = "PG/PB, nhân viên sự kiện, hoạt náo viên, chụp ảnh, quay phim, MC" },
            new() { Id = 10, Name = "Du lịch",                   Description = "Hướng dẫn viên cộng tác, điều hành tour, lễ tân, hỗ trợ khách du lịch" },
            new() { Id = 11, Name = "Tư vấn và kinh doanh",      Description = "Môi giới bất động sản, tư vấn bảo hiểm, bán hàng online, môi giới dịch vụ" },
            new() { Id = 12, Name = "Việc làm tại nhà",          Description = "Nhập liệu, khảo sát trực tuyến, bán hàng livestream, chăm sóc thú cưng, làm đồ thủ công" }
        ];

        private readonly List<JobSeekerPreferredCategory> _preferredCategories = [];

        public Task<bool> ExistsAsync(string jobSeekerId, CancellationToken cancellationToken = default)
        {
            ExistsCallsCount++;
            return Task.FromResult(JobSeekerExists);
        }

        public Task<JobSeekerPreference?> GetPreferencesAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult(StoredPreference);

        public Task<IReadOnlyList<JobSeekerPreferredCategory>> GetPreferredCategoriesWithDetailAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerPreferredCategory>>(_preferredCategories.ToList());

        public Task<IReadOnlyList<Category>> GetAllCategoriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(_catalogCategories.ToList());

        public Task<IReadOnlyList<Category>> GetCategoriesByIdsAsync(IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(_catalogCategories.Where(c => categoryIds.Contains(c.Id)).ToList());

        public Task UpsertPreferencesAsync(JobSeekerPreference preference, IReadOnlyCollection<int> preferredCategoryIds, CancellationToken cancellationToken = default)
        {
            StoredPreference = preference;
            _preferredCategories.Clear();
            foreach (var catId in preferredCategoryIds.Distinct())
            {
                var cat = _catalogCategories.SingleOrDefault(c => c.Id == catId);
                if (cat != null)
                {
                    _preferredCategories.Add(new JobSeekerPreferredCategory
                    {
                        JobSeekerId = preference.JobSeekerId,
                        CategoryId = catId,
                        Category = cat
                    });
                }
            }
            return Task.CompletedTask;
        }

        public Task<JobSeeker?> GetProfileWorkspaceAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeeker?>(null);

        public Task<JobSeeker?> GetForUpdateAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeeker?>(null);

        public Task<IReadOnlyList<TimeSlot>> GetHourlyGridTimeSlotsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<TimeSlot>>(Array.Empty<TimeSlot>());

        public Task<IReadOnlyList<JobSeekerSchedule>> GetWeeklySchedulesWithSlotsAsync(string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSchedule>>(Array.Empty<JobSeekerSchedule>());

        public Task<IReadOnlyList<JobSeekerSpecificBusyDate>> GetUpComingSpecificBusyDateAsync(string jobSeekerId, DateOnly fromDate, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSeekerSpecificBusyDate>>(Array.Empty<JobSeekerSpecificBusyDate>());

        public Task ReplaceWeeklyScheduleAsync(string jobSeekerId, IReadOnlyDictionary<ScheduleDay, IReadOnlyList<long>> busySlotsByDay, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<TimeSlot> GetOrCreateTimeSlotAsync(TimeSpan startTime, TimeSpan endTime, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TimeSlot { Id = 1, StartTime = startTime, EndTime = endTime });

        public Task<bool> SpecificBusyDateExistsAsync(string jobSeekerId, DateOnly busyDate, long timeSlotId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task AddSpecificBusyDateAsync(JobSeekerSpecificBusyDate entity, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<JobSeekerSpecificBusyDate?> GetSpecificBusyDateByIdAsync(long id, string jobSeekerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<JobSeekerSpecificBusyDate?>(null);

        public void RemoveSpecificBusyDate(JobSeekerSpecificBusyDate entity) { }
    }
}
