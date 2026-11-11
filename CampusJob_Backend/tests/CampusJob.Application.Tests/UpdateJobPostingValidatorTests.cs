using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobPosting;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class UpdateJobPostingValidatorTests
{
    private readonly UpdateJobPostingValidator _validator = new();

    [Theory]
    [InlineData("[1,3,5]", true)]
    [InlineData(" [1, 7] ", true)]
    [InlineData("", false)]
    [InlineData("[]", false)]
    [InlineData("invalid", false)]
    [InlineData("[0]", false)]
    [InlineData("[9]", false)]
    [InlineData("[\"1\"]", false)]
    [InlineData("[1,2.5]", false)]
    [InlineData("{}", false)]
    public void Validate_RequiresRecurringDaysToBeAnArrayOfWeekdayNumbers(string daysOfWeek, bool isValid)
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            SalaryType = SalaryType.Monthly,
            Salary = 3000000,
            Shifts = [],
            RecurringShifts = [new UpdateRecurringShiftInput(DaysOfWeek: daysOfWeek,
                StartTime: TimeSpan.FromHours(8), EndTime: TimeSpan.FromHours(12),
                StartDate: start, EndDate: start.AddDays(7))]
        };

        if (isValid)
        {
            _validator.Validate(command);
            return;
        }

        var error = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.Contains("Recurring shift #1: DaysOfWeek", Assert.Single(error.Errors["RecurringShifts"]));
    }

    [Fact]
    public void Validate_RejectsInvalidRecurringScheduleAndSalaryType()
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            SalaryType = SalaryType.Project,
            Salary = 2500000,
            Shifts = [],
            RecurringShifts = [new UpdateRecurringShiftInput(10, new string('x', 101), "[]",
                TimeSpan.FromHours(8), TimeSpan.FromHours(8), start, start.AddDays(-1), 0)]
        };

        var error = Assert.Throws<ValidationException>(() => _validator.Validate(command));

        Assert.Contains("SalaryType", error.Errors.Keys);
        Assert.Equal(5, error.Errors["RecurringShifts"].Length);
    }

    [Theory]
    [InlineData(null, 0, "Deadline")]
    [InlineData(1, 501, "Vacancies")]
    [InlineData(-1, 1, "Deadline")]
    public void Validate_RejectsInvalidProjectDeadlineOrVacancies(int? daysUntilDeadline, int vacancies, string errorKey)
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.ProjectDeadline,
            SalaryType = SalaryType.Project,
            Salary = 2500000,
            Deadline = daysUntilDeadline.HasValue ? DateTime.UtcNow.AddDays(daysUntilDeadline.Value) : null,
            Vacancies = vacancies,
            Shifts = [],
            ExpiredAtUtc = null
        };

        var error = Assert.Throws<ValidationException>(() => _validator.Validate(command));

        Assert.Contains(errorKey, error.Errors.Keys);
    }

    [Fact]
    public void Validate_RejectsApplicationDeadlineAfterProjectDeliveryDeadline()
    {
        var deadline = DateTime.UtcNow.AddDays(8);
        var command = CreateValidCommand() with
        {
            JobType = JobType.ProjectDeadline,
            SalaryType = SalaryType.Project,
            Salary = 2500000,
            Deadline = deadline,
            ExpiredAtUtc = deadline.AddDays(1),
            Vacancies = 3,
            Shifts = []
        };

        var error = Assert.Throws<ValidationException>(() => _validator.Validate(command));

        Assert.Equal("Application deadline cannot be after the project delivery deadline.",
            Assert.Single(error.Errors["ExpiredAtUtc"]));
    }

    private static UpdateJobPostingCommand CreateValidCommand()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        return new UpdateJobPostingCommand
        {
            JobId = 1,
            CategoryId = 1,
            Title = "Nhân viên phục vụ quán cafe",
            Description = "Phục vụ đồ uống và order tại bàn",
            Requirements = "Nhanh nhẹn, trung thực",
            Urgent = false,
            Address = "123 Lê Văn Việt, TP Thủ Đức",
            Latitude = 10.8412,
            Longitude = 106.8099,
            Salary = 30000,
            ExpiredAtUtc = DateTime.UtcNow.AddDays(7),
            PublishNow = false,
            Shifts = new List<UpdateJobShiftInput>
            {
                new()
                {
                    Id = 10,
                    WorkDate = tomorrow,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = 3
                }
            },
            RequiredSkills = new List<UpdateJobSkillInput>
            {
                new() { SkillId = 1, MinimumLevel = ProficiencyLevel.Beginner }
            },
            CandidateCriteria = new List<UpdateJobCriterionInput>
            {
                new() { Id = 100, CriterionName = "Độ tuổi", CriterionValue = "18 - 25", IsRequired = true }
            }
        };
    }

    // =========================================================================
    // 1. KIỂM THỬ JOB ID
    // =========================================================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-999)]
    public void Validate_ShouldThrowValidationException_WhenJobIdIsZeroOrNegative(long invalidJobId)
    {
        // Arrange
        var command = CreateValidCommand() with { JobId = invalidJobId };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("JobId"));
    }

    // =========================================================================
    // 2. KIỂM THỬ CATEGORY ID
    // =========================================================================

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Validate_ShouldThrowValidationException_WhenCategoryIdIsZeroOrNegative(int categoryId)
    {
        // Arrange
        var command = CreateValidCommand() with { CategoryId = categoryId };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CategoryId"));
    }

    // =========================================================================
    // 3. KIỂM THỬ TITLE (TIÊU ĐỀ)
    // =========================================================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldThrowValidationException_WhenTitleIsEmptyOrWhitespace(string? emptyTitle)
    {
        // Arrange
        var command = CreateValidCommand() with { Title = emptyTitle! };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Title"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenTitleExceeds150Characters()
    {
        // Arrange
        var command = CreateValidCommand() with { Title = new string('A', 151) };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Title"));
    }

    // =========================================================================
    // 4. KIỂM THỬ DESCRIPTION (MÔ TẢ CÔNG VIỆC)
    // =========================================================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldThrowValidationException_WhenDescriptionIsEmptyOrWhitespace(string? emptyDesc)
    {
        // Arrange
        var command = CreateValidCommand() with { Description = emptyDesc! };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Description"));
    }

    // =========================================================================
    // 5. KIỂM THỬ ADDRESS (ĐỊA CHỈ NƠI LÀM VIỆC)
    // =========================================================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldThrowValidationException_WhenAddressIsEmptyOrWhitespace(string? emptyAddress)
    {
        // Arrange
        var command = CreateValidCommand() with { Address = emptyAddress! };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Address"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenAddressExceeds255Characters()
    {
        // Arrange
        var command = CreateValidCommand() with { Address = new string('X', 256) };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Address"));
    }

    // =========================================================================
    // 6. KIỂM THỬ TỌA ĐỘ VĨ ĐỘ & KINH ĐỘ (LOCATION)
    // =========================================================================

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenLatitudeProvidedWithoutLongitude()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Latitude = 10.8412,
            Longitude = null
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Location"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenLongitudeProvidedWithoutLatitude()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Latitude = null,
            Longitude = 106.8099
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Location"));
    }

    [Theory]
    [InlineData(-90.1)]
    [InlineData(90.1)]
    public void Validate_ShouldThrowValidationException_WhenLatitudeOutOfRange(double invalidLat)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Latitude = invalidLat,
            Longitude = 106.0
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Latitude"));
    }

    [Theory]
    [InlineData(-180.1)]
    [InlineData(180.1)]
    public void Validate_ShouldThrowValidationException_WhenLongitudeOutOfRange(double invalidLng)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Latitude = 10.0,
            Longitude = invalidLng
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Longitude"));
    }

    [Fact]
    public void Validate_ShouldPass_WhenBothLatitudeAndLongitudeAreNull()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Latitude = null,
            Longitude = null
        };

        // Act & Assert
        _validator.Validate(command);
    }

    // =========================================================================
    // 7. KIỂM THỬ LƯƠNG & HẠN NỘP (SALARY & EXPIRED AT)
    // =========================================================================

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenSalaryIsNegative()
    {
        // Arrange
        var command = CreateValidCommand() with { Salary = -1000 };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Salary"));
    }

    [Fact]
    public void Validate_ShouldPass_WhenSalaryIsNull()
    {
        // Arrange
        var command = CreateValidCommand() with { Salary = null };

        // Act & Assert
        _validator.Validate(command);
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenExpiredAtUtcIsInThePast()
    {
        // Arrange
        var command = CreateValidCommand() with { ExpiredAtUtc = DateTime.UtcNow.AddMinutes(-5) };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("ExpiredAtUtc"));
    }
    [Fact]
    public void Validate_ShouldThrowValidationException_WhenExpiredAtUtcIsNull()
    {
        // Arrange
        var command = CreateValidCommand() with { ExpiredAtUtc = null };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("ExpiredAtUtc"));
    }


    // =========================================================================
    // 8. KIỂM THỬ CA LÀM VIỆC (SHIFTS)
    // =========================================================================

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftsIsNull()
    {
        // Arrange
        var command = CreateValidCommand() with { Shifts = null! };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftsIsEmpty()
    {
        // Arrange
        var command = CreateValidCommand() with { Shifts = new List<UpdateJobShiftInput>() };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenNewShiftWorkDateIsInThePast()
    {
        // Arrange: Ca làm mới (Id == null) nhưng ngày làm ở quá khứ
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                new()
                {
                    Id = null,
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)),
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = 2
                }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
        Assert.Contains("cannot be in the past", ex.Errors["Shifts"][0]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenExistingShiftHasPastWorkDate()
    {
        // Arrange: Ca làm cũ đã tồn tại trong DB (Id != null) có ngày trong quá khứ là hợp lệ
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                new()
                {
                    Id = 15,
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)),
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = 2
                }
            }
        };

        // Act & Assert: Không được báo lỗi WorkDate ở quá khứ
        _validator.Validate(command);
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenStartTimeEqualsEndTime()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                new()
                {
                    Id = 1,
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                    StartTime = new TimeSpan(14, 0, 0),
                    EndTime = new TimeSpan(14, 0, 0),
                    Vacancies = 2
                }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
        Assert.Contains("cannot be identical", ex.Errors["Shifts"][0]);
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenOvernightShiftExceedsMaxDuration()
    {
        // Arrange: 14:00 -> 13:00 (+1 day) = 23 hours > 12 hours max
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                new()
                {
                    Id = 1,
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                    StartTime = new TimeSpan(14, 0, 0),
                    EndTime = new TimeSpan(13, 0, 0),
                    Vacancies = 2
                }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
        Assert.Contains("Shift duration cannot exceed 12 hours", ex.Errors["Shifts"][0]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenValidOvernightShiftCrossesMidnight()
    {
        // Arrange: 22:00 -> 06:00 (+1 day) = 8 hours
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                new()
                {
                    Id = 1,
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                    StartTime = new TimeSpan(22, 0, 0),
                    EndTime = new TimeSpan(6, 0, 0),
                    Vacancies = 2
                }
            }
        };

        // Act & Assert
        _validator.Validate(command);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_ShouldThrowValidationException_WhenShiftVacanciesIsZeroOrNegative(int invalidVacancies)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                new()
                {
                    Id = 1,
                    WorkDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = invalidVacancies
                }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenDuplicateShiftIdsPresentInRequest()
    {
        // Arrange: Có 2 ca cùng mang Id = 10 trong request
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                new() { Id = 10, WorkDate = tomorrow, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(11, 0, 0), Vacancies = 2 },
                new() { Id = 10, WorkDate = tomorrow, StartTime = new TimeSpan(13, 0, 0), EndTime = new TimeSpan(16, 0, 0), Vacancies = 2 }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
        Assert.Contains("Duplicate shift Id", ex.Errors["Shifts"][0]);
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftsOverlapOnSameWorkDate()
    {
        // Arrange: 2 ca trong cùng ngày giao nhau về thời gian (08:00 - 12:00 và 10:00 - 14:00)
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                new() { Id = 1, WorkDate = tomorrow, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 2 },
                new() { Id = 2, WorkDate = tomorrow, StartTime = new TimeSpan(10, 0, 0), EndTime = new TimeSpan(14, 0, 0), Vacancies = 2 }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
        Assert.Contains("overlap", ex.Errors["Shifts"][0]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenShiftsTouchBoundariesWithoutOverlap()
    {
        // Arrange: 2 ca liền kề (08:00-12:00 và 12:00-16:00) không coi là overlap
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var command = CreateValidCommand() with
        {
            Shifts = new List<UpdateJobShiftInput>
            {
                new() { Id = 1, WorkDate = tomorrow, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(12, 0, 0), Vacancies = 2 },
                new() { Id = 2, WorkDate = tomorrow, StartTime = new TimeSpan(12, 0, 0), EndTime = new TimeSpan(16, 0, 0), Vacancies = 2 }
            }
        };

        // Act & Assert
        _validator.Validate(command);
    }

    // =========================================================================
    // 9. KIỂM THỬ KỸ NĂNG YÊU CẦU (REQUIRED SKILLS)
    // =========================================================================

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenDuplicateSkillsFound()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            RequiredSkills = new List<UpdateJobSkillInput>
            {
                new() { SkillId = 5, MinimumLevel = ProficiencyLevel.Beginner },
                new() { SkillId = 5, MinimumLevel = ProficiencyLevel.Advanced }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("RequiredSkills"));
        Assert.Contains("Duplicate SkillId", ex.Errors["RequiredSkills"][0]);
    }

    // =========================================================================
    // 10. KIỂM THỬ TIÊU CHÍ AI (CANDIDATE CRITERIA)
    // =========================================================================

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldThrowValidationException_WhenCriterionNameIsEmpty(string? emptyName)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<UpdateJobCriterionInput>
            {
                new() { CriterionName = emptyName!, CriterionValue = "Hop le", IsRequired = true }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldThrowValidationException_WhenCriterionValueIsEmpty(string? emptyValue)
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<UpdateJobCriterionInput>
            {
                new() { CriterionName = "Hop le", CriterionValue = emptyValue!, IsRequired = true }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCriterionNameExceeds150Characters()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<UpdateJobCriterionInput>
            {
                new() { CriterionName = new string('A', 151), CriterionValue = "Hop le", IsRequired = true }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCriterionValueExceeds500Characters()
    {
        // Arrange
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<UpdateJobCriterionInput>
            {
                new() { CriterionName = "Hop le", CriterionValue = new string('V', 501), IsRequired = true }
            }
        };

        // Act & Assert
        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCandidateCriteriaExceedsLimit()
    {
        var command = CreateValidCommand() with
        {
            CandidateCriteria = Enumerable.Range(1, 6)
                .Select(i => new UpdateJobCriterionInput(null, $"Tiêu chí {i}", $"Giá trị {i}", true))
                .ToList()
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
        Assert.Contains("cannot have more than 5", ex.Errors["CandidateCriteria"][0]);
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenDuplicateCriterionNamesExistCaseInsensitive()
    {
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<UpdateJobCriterionInput>
            {
                new() { CriterionName = "Chuyên ngành", CriterionValue = "CNTT", IsRequired = true },
                new() { CriterionName = "chuyên ngành ", CriterionValue = "Kinh tế", IsRequired = false }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
        Assert.Contains("Duplicate", ex.Errors["CandidateCriteria"][0]);
    }

    // =========================================================================
    // 11. HỢP LỆ TOÀN DIỆN (SUCCESS CASE)
    // =========================================================================

    [Fact]
    public void Validate_ShouldPass_WhenCommandIsValid()
    {
        // Arrange
        var command = CreateValidCommand();

        // Act & Assert: Không ném bất kỳ ngoại lệ nào
        _validator.Validate(command);
    }
}
