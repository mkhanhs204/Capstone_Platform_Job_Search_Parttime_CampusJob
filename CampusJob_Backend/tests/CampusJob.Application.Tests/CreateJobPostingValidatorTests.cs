using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class CreateJobPostingValidatorTests
{
    private readonly CreateJobPostingValidator _validator = new();

    private static CreateJobPostingCommand CreateValidCommand()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        return new CreateJobPostingCommand
        {
            CategoryId = 1,
            Title = "Gia su toan cap 2",
            Description = "Day kem toan cho hoc sinh lop 8",
            Requirements = "Co kinh nghiem gia su",
            Urgent = false,
            Address = "123 Le Van Viet, Quan 9, TP.HCM",
            Latitude = 10.8412,
            Longitude = 106.8099,
            Salary = 150000,
            ExpiredAtUtc = DateTime.UtcNow.AddDays(7),
            PublishNow = true,
            Shifts = new List<CreateJobShiftInput>
            {
                new()
                {
                    WorkDate = tomorrow,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(11, 30, 0),
                    Vacancies = 2
                }
            },
            RequiredSkills = new List<CreateJobSkillInput>
            {
                new() { SkillId = 1, MinimumLevel = ProficiencyLevel.Intermediate }
            },
            CandidateCriteria = new List<CreateJobCriterionInput>
            {
                new() { CriterionName = "Nam sinh vien", CriterionValue = "Nam 2 tro len", IsRequired = true }
            }
        };
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Validate_ShouldThrowValidationException_WhenCategoryIdIsZeroOrNegative(int categoryId)
    {
        var command = CreateValidCommand();
        command.CategoryId = categoryId;

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CategoryId"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null!)]
    public void Validate_ShouldThrowValidationException_WhenTitleIsEmptyOrWhitespace(string title)
    {
        var command = CreateValidCommand();
        command.Title = title;

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Title"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenTitleExceeds150Characters()
    {
        var command = CreateValidCommand();
        command.Title = new string('A', 151);

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Title"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null!)]
    public void Validate_ShouldThrowValidationException_WhenDescriptionIsEmptyOrWhitespace(string desc)
    {
        var command = CreateValidCommand();
        command.Description = desc;

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Description"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null!)]
    public void Validate_ShouldThrowValidationException_WhenAddressIsEmptyOrWhitespace(string address)
    {
        var command = CreateValidCommand();
        command.Address = address;

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Address"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenAddressExceeds255Characters()
    {
        var command = CreateValidCommand();
        command.Address = new string('B', 256);

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Address"));
    }

    [Theory]
    [InlineData(10.84, null)]
    [InlineData(null, 106.80)]
    public void Validate_ShouldThrowValidationException_WhenOnlyLatitudeOrLongitudeIsProvided(double? lat, double? lon)
    {
        var command = CreateValidCommand();
        command.Latitude = lat;
        command.Longitude = lon;

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Location"));
    }

    [Theory]
    [InlineData(-90.1)]
    [InlineData(90.1)]
    public void Validate_ShouldThrowValidationException_WhenLatitudeIsOutOfRange(double lat)
    {
        var command = CreateValidCommand();
        command.Latitude = lat;
        command.Longitude = 100.0;

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Latitude"));
    }

    [Theory]
    [InlineData(-180.1)]
    [InlineData(180.1)]
    public void Validate_ShouldThrowValidationException_WhenLongitudeIsOutOfRange(double lon)
    {
        var command = CreateValidCommand();
        command.Latitude = 10.0;
        command.Longitude = lon;

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Longitude"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenSalaryIsNegative()
    {
        var command = CreateValidCommand();
        command.Salary = -1;

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Salary"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenExpiredAtUtcIsInPast()
    {
        var command = CreateValidCommand();
        command.ExpiredAtUtc = DateTime.UtcNow.AddMinutes(-5);

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("ExpiredAtUtc"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftsIsNull()
    {
        var command = CreateValidCommand();
        command.Shifts = null!;

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftsIsEmpty()
    {
        var command = CreateValidCommand();
        command.Shifts = new List<CreateJobShiftInput>();

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftWorkDateIsInPast()
    {
        var command = CreateValidCommand();
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        command.Shifts = new List<CreateJobShiftInput>
        {
            new()
            {
                WorkDate = yesterday,
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(12, 0, 0),
                Vacancies = 1
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftStartTimeIsAfterOrEqualToEndTime()
    {
        var command = CreateValidCommand();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        command.Shifts = new List<CreateJobShiftInput>
        {
            new()
            {
                WorkDate = tomorrow,
                StartTime = new TimeSpan(14, 0, 0),
                EndTime = new TimeSpan(10, 0, 0),
                Vacancies = 1
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Validate_ShouldThrowValidationException_WhenShiftVacanciesIsZeroOrNegative(int vacancies)
    {
        var command = CreateValidCommand();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        command.Shifts = new List<CreateJobShiftInput>
        {
            new()
            {
                WorkDate = tomorrow,
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(12, 0, 0),
                Vacancies = vacancies
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftsOverlapOnSameDay()
    {
        var command = CreateValidCommand();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        command.Shifts = new List<CreateJobShiftInput>
        {
            new()
            {
                WorkDate = tomorrow,
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(12, 0, 0),
                Vacancies = 1
            },
            new()
            {
                WorkDate = tomorrow,
                StartTime = new TimeSpan(10, 0, 0),
                EndTime = new TimeSpan(14, 0, 0),
                Vacancies = 2
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
        Assert.Contains("overlap", ex.Errors["Shifts"][0]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenShiftsAreAdjacentOnSameDay()
    {
        var command = CreateValidCommand();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        command.Shifts = new List<CreateJobShiftInput>
        {
            new()
            {
                WorkDate = tomorrow,
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(12, 0, 0),
                Vacancies = 1
            },
            new()
            {
                WorkDate = tomorrow,
                StartTime = new TimeSpan(12, 0, 0),
                EndTime = new TimeSpan(16, 0, 0),
                Vacancies = 2
            }
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }

    [Fact]
    public void Validate_ShouldPass_WhenSameShiftHoursOnDifferentDays()
    {
        var command = CreateValidCommand();
        var day1 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var day2 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        command.Shifts = new List<CreateJobShiftInput>
        {
            new()
            {
                WorkDate = day1,
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(12, 0, 0),
                Vacancies = 1
            },
            new()
            {
                WorkDate = day2,
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(12, 0, 0),
                Vacancies = 1
            }
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenDuplicateSkillIdsExist()
    {
        var command = CreateValidCommand();
        command.RequiredSkills = new List<CreateJobSkillInput>
        {
            new() { SkillId = 1, MinimumLevel = ProficiencyLevel.Beginner },
            new() { SkillId = 1, MinimumLevel = ProficiencyLevel.Advanced }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("RequiredSkills"));
        Assert.Contains("Duplicate", ex.Errors["RequiredSkills"][0]);
    }

    [Theory]
    [InlineData("", "Valid Value")]
    [InlineData("   ", "Valid Value")]
    public void Validate_ShouldThrowValidationException_WhenCriterionNameIsEmpty(string name, string val)
    {
        var command = CreateValidCommand();
        command.CandidateCriteria = new List<CreateJobCriterionInput>
        {
            new() { CriterionName = name, CriterionValue = val, IsRequired = true }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCriterionNameExceeds150Characters()
    {
        var command = CreateValidCommand();
        command.CandidateCriteria = new List<CreateJobCriterionInput>
        {
            new() { CriterionName = new string('C', 151), CriterionValue = "Value", IsRequired = true }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Theory]
    [InlineData("Valid Name", "")]
    [InlineData("Valid Name", "   ")]
    public void Validate_ShouldThrowValidationException_WhenCriterionValueIsEmpty(string name, string val)
    {
        var command = CreateValidCommand();
        command.CandidateCriteria = new List<CreateJobCriterionInput>
        {
            new() { CriterionName = name, CriterionValue = val, IsRequired = true }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCriterionValueExceeds500Characters()
    {
        var command = CreateValidCommand();
        command.CandidateCriteria = new List<CreateJobCriterionInput>
        {
            new() { CriterionName = "Tiêu chí 1", CriterionValue = new string('D', 501), IsRequired = true }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenDuplicateCriterionNamesExistCaseInsensitive()
    {
        var command = CreateValidCommand();
        command.CandidateCriteria = new List<CreateJobCriterionInput>
        {
            new() { CriterionName = "Chuyên ngành", CriterionValue = "CNTT", IsRequired = true },
            new() { CriterionName = "chuyên ngành ", CriterionValue = "Kinh tế", IsRequired = false }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
        Assert.Contains("Duplicate", ex.Errors["CandidateCriteria"][0]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenCommandIsValidWithMinimalRequiredFields()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var command = new CreateJobPostingCommand
        {
            CategoryId = 2,
            Title = "Nhan vien phuc vu quan cafe",
            Description = "Bung be va chao don khach hang tai quan",
            Address = "456 Nguyen Thi Minh Khai, Q3, TP.HCM",
            Shifts = new List<CreateJobShiftInput>
            {
                new()
                {
                    WorkDate = tomorrow,
                    StartTime = new TimeSpan(7, 0, 0),
                    EndTime = new TimeSpan(11, 0, 0),
                    Vacancies = 3
                }
            }
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }
}
