using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.CreateJobPosting;
using CampusJob.Application.Features.Jobs.DTOs;
using CampusJob.Domain.Enums;
using Xunit;

namespace CampusJob.Application.Tests;

public class CreateJobPostingValidatorTests
{
    private readonly CreateJobPostingValidator _validator = new();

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
            RecurringShifts = [new CreateRecurringShiftInput(DaysOfWeek: daysOfWeek,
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

    private static CreateJobPostingCommand CreateValidCommand()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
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
            ExpiredAtUtc = DateTime.UtcNow.AddHours(6),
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
        var command = CreateValidCommand() with { CategoryId = categoryId };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CategoryId"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null!)]
    public void Validate_ShouldThrowValidationException_WhenTitleIsEmptyOrWhitespace(string title)
    {
        var command = CreateValidCommand() with { Title = title };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Title"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenTitleExceeds150Characters()
    {
        var command = CreateValidCommand() with { Title = new string('A', 151) };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Title"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null!)]
    public void Validate_ShouldThrowValidationException_WhenDescriptionIsEmptyOrWhitespace(string desc)
    {
        var command = CreateValidCommand() with { Description = desc };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Description"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null!)]
    public void Validate_ShouldThrowValidationException_WhenAddressIsEmptyOrWhitespace(string address)
    {
        var command = CreateValidCommand() with { Address = address };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Address"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenAddressExceeds255Characters()
    {
        var command = CreateValidCommand() with { Address = new string('B', 256) };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Address"));
    }

    [Theory]
    [InlineData(10.84, null)]
    [InlineData(null, 106.80)]
    public void Validate_ShouldThrowValidationException_WhenOnlyLatitudeOrLongitudeIsProvided(double? lat, double? lon)
    {
        var command = CreateValidCommand() with { Latitude = lat, Longitude = lon };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Location"));
    }

    [Theory]
    [InlineData(-90.1)]
    [InlineData(90.1)]
    public void Validate_ShouldThrowValidationException_WhenLatitudeIsOutOfRange(double lat)
    {
        var command = CreateValidCommand() with { Latitude = lat, Longitude = 100.0 };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Latitude"));
    }

    [Theory]
    [InlineData(-180.1)]
    [InlineData(180.1)]
    public void Validate_ShouldThrowValidationException_WhenLongitudeIsOutOfRange(double lon)
    {
        var command = CreateValidCommand() with { Latitude = 10.0, Longitude = lon };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Longitude"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenSalaryIsNegative()
    {
        var command = CreateValidCommand() with { Salary = -1 };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Salary"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenExpiredAtUtcIsInPast()
    {
        var command = CreateValidCommand() with { ExpiredAtUtc = DateTime.UtcNow.AddMinutes(-5) };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("ExpiredAtUtc"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenExpiredAtUtcIsNull()
    {
        var command = CreateValidCommand() with { ExpiredAtUtc = null };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("ExpiredAtUtc"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftsIsNull()
    {
        var command = CreateValidCommand() with { Shifts = null! };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftsIsEmpty()
    {
        var command = CreateValidCommand() with { Shifts = new List<CreateJobShiftInput>() };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftWorkDateIsInPast()
    {
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        var command = CreateValidCommand() with
        {
            Shifts = new List<CreateJobShiftInput>
            {
                new()
                {
                    WorkDate = yesterday,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = 1
                }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftStartTimeEqualsEndTime()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var command = CreateValidCommand() with
        {
            Shifts = new List<CreateJobShiftInput>
            {
                new()
                {
                    WorkDate = tomorrow,
                    StartTime = new TimeSpan(14, 0, 0),
                    EndTime = new TimeSpan(14, 0, 0),
                    Vacancies = 1
                }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
        Assert.Contains("cannot be identical", ex.Errors["Shifts"][0]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenValidOvernightShiftCrossesMidnight()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var command = CreateValidCommand() with
        {
            Shifts = new List<CreateJobShiftInput>
            {
                new()
                {
                    WorkDate = tomorrow,
                    StartTime = new TimeSpan(22, 0, 0),
                    EndTime = new TimeSpan(6, 0, 0),
                    Vacancies = 2
                }
            }
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenOvernightShiftOverlapsNextDayMorningShift()
    {
        var day1 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var day2 = day1.AddDays(1);
        var command = CreateValidCommand() with
        {
            Shifts = new List<CreateJobShiftInput>
            {
                new()
                {
                    WorkDate = day1,
                    StartTime = new TimeSpan(22, 0, 0),
                    EndTime = new TimeSpan(6, 0, 0),
                    Vacancies = 1
                },
                new()
                {
                    WorkDate = day2,
                    StartTime = new TimeSpan(5, 0, 0),
                    EndTime = new TimeSpan(9, 0, 0),
                    Vacancies = 1
                }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
        Assert.Contains("overlap", ex.Errors["Shifts"][0]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Validate_ShouldThrowValidationException_WhenShiftVacanciesIsZeroOrNegative(int vacancies)
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var command = CreateValidCommand() with
        {
            Shifts = new List<CreateJobShiftInput>
            {
                new()
                {
                    WorkDate = tomorrow,
                    StartTime = new TimeSpan(8, 0, 0),
                    EndTime = new TimeSpan(12, 0, 0),
                    Vacancies = vacancies
                }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenShiftsOverlapOnSameDay()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var command = CreateValidCommand() with
        {
            Shifts = new List<CreateJobShiftInput>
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
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Shifts"));
        Assert.Contains("overlap", ex.Errors["Shifts"][0]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenShiftsAreAdjacentOnSameDay()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var command = CreateValidCommand() with
        {
            Shifts = new List<CreateJobShiftInput>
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
            }
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }

    [Fact]
    public void Validate_ShouldPass_WhenSameShiftHoursOnDifferentDays()
    {
        var day1 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var day2 = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var command = CreateValidCommand() with
        {
            Shifts = new List<CreateJobShiftInput>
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
            }
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }

    [Theory]
    [InlineData("", "Valid Value")]
    [InlineData("   ", "Valid Value")]
    public void Validate_ShouldThrowValidationException_WhenCriterionNameIsEmpty(string name, string val)
    {
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<CreateJobCriterionInput>
            {
                new() { CriterionName = name, CriterionValue = val, IsRequired = true }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCriterionNameExceeds150Characters()
    {
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<CreateJobCriterionInput>
            {
                new() { CriterionName = new string('C', 151), CriterionValue = "Value", IsRequired = true }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Theory]
    [InlineData("Valid Name", "")]
    [InlineData("Valid Name", "   ")]
    public void Validate_ShouldThrowValidationException_WhenCriterionValueIsEmpty(string name, string val)
    {
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<CreateJobCriterionInput>
            {
                new() { CriterionName = name, CriterionValue = val, IsRequired = true }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCriterionValueExceeds500Characters()
    {
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<CreateJobCriterionInput>
            {
                new() { CriterionName = "TiÃªu chÃ­ 1", CriterionValue = new string('D', 501), IsRequired = true }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenDuplicateCriterionNamesExistCaseInsensitive()
    {
        var command = CreateValidCommand() with
        {
            CandidateCriteria = new List<CreateJobCriterionInput>
            {
                new() { CriterionName = "ChuyÃªn ngÃ nh", CriterionValue = "CNTT", IsRequired = true },
                new() { CriterionName = "chuyÃªn ngÃ nh ", CriterionValue = "Kinh táº¿", IsRequired = false }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
        Assert.Contains("Duplicate", ex.Errors["CandidateCriteria"][0]);
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCandidateCriteriaExceedsLimit()
    {
        var command = CreateValidCommand() with
        {
            CandidateCriteria = Enumerable.Range(1, 6)
                .Select(i => new CreateJobCriterionInput($"TiÃªu chÃ­ {i}", $"GiÃ¡ trá»‹ {i}", true))
                .ToList()
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("CandidateCriteria"));
        Assert.Contains("cannot have more than 5", ex.Errors["CandidateCriteria"][0]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenCommandIsValidWithMinimalRequiredFields()
    {
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var command = new CreateJobPostingCommand
        {
            CategoryId = 2,
            Title = "Nhan vien phuc vu quan cafe",
            Description = "Bung be va chao don khach hang tai quan",
            Address = "456 Nguyen Thi Minh Khai, Q3, TP.HCM",
            Salary = 30000,
            ExpiredAtUtc = DateTime.UtcNow.AddHours(6),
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

    [Theory]
    [InlineData(SalaryType.Hourly, 5000, false)]
    [InlineData(SalaryType.Hourly, 35000, true)]
    [InlineData(SalaryType.Shift, 20000, false)]
    [InlineData(SalaryType.Shift, 150000, true)]
    [InlineData(SalaryType.Daily, 50000, false)]
    [InlineData(SalaryType.Daily, 500000, true)]
    [InlineData(SalaryType.Monthly, 500000, false)]
    [InlineData(SalaryType.Monthly, 3000000, true)]
    [InlineData(SalaryType.Project, 10000, false)]
    [InlineData(SalaryType.Project, 2500000, true)]
    public void Validate_SalaryBounds_AccordingToSalaryType(SalaryType salaryType, decimal salary, bool isValid)
    {
        var baseCmd = CreateValidCommand();
        var jobType = salaryType switch
        {
            SalaryType.Monthly => JobType.RecurringParttime,
            SalaryType.Project => JobType.ProjectDeadline,
            _ => JobType.SpecificShift
        };

        var command = baseCmd with
        {
            JobType = jobType,
            Salary = salary,
            SalaryType = salaryType,
            Deadline = jobType == JobType.ProjectDeadline ? DateTime.UtcNow.AddDays(7) : null,
            Vacancies = jobType == JobType.ProjectDeadline ? 3 : baseCmd.Vacancies,
            RecurringShifts = jobType == JobType.RecurringParttime
                ? new List<CreateRecurringShiftInput>
                {
                    new("Morning", "[1,2,3]", new TimeSpan(8, 0, 0), new TimeSpan(12, 0, 0), DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)), 2)
                }
                : null
        };

        if (isValid)
        {
            _validator.Validate(command);
        }
        else
        {
            var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
            Assert.True(ex.Errors.ContainsKey("Salary"));
        }
    }

    [Fact]
    public void Validate_Succeeds_ForRecurringParttime_WithValidRecurringShifts()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            Shifts = new(),
            RecurringShifts = new List<CreateRecurringShiftInput>
            {
                new(
                    ShiftName: "Ca Sáng T2-4-6",
                    DaysOfWeek: "[1,3,5]",
                    StartTime: new TimeSpan(8, 0, 0),
                    EndTime: new TimeSpan(12, 0, 0),
                    StartDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                    EndDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)),
                    Vacancies: 3
                )
            }
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }

    [Fact]
    public void Validate_RejectsRecurringShiftStartDateInPast()
    {
        var todayVn = DateOnly.FromDateTime(CampusJob.Application.Common.Time.VietnamTimeHelper.ToVietnamTime(DateTime.UtcNow));
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            Shifts = new(),
            ExpiredAtUtc = DateTime.UtcNow.AddHours(2),
            RecurringShifts = new List<CreateRecurringShiftInput>
            {
                new(
                    ShiftName: "Ca quá khứ",
                    DaysOfWeek: "[1,2,3,4,5,6,7]",
                    StartTime: new TimeSpan(8, 0, 0),
                    EndTime: new TimeSpan(12, 0, 0),
                    StartDate: todayVn.AddDays(-1),
                    EndDate: todayVn.AddDays(10),
                    Vacancies: 2
                )
            }
        };

        var error = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.Contains("RecurringShifts", error.Errors.Keys);
    }

    [Fact]
    public void Validate_RejectsExpiredAtSameDayAfterEarliestShiftStartTime()
    {
        var shiftDate = DateOnly.FromDateTime(CampusJob.Application.Common.Time.VietnamTimeHelper.ToVietnamTime(DateTime.UtcNow)).AddDays(2);
        var shiftStartUtc = CampusJob.Application.Common.Time.VietnamTimeHelper.GetShiftStartUtc(shiftDate, new TimeSpan(8, 0, 0));
        var command = CreateValidCommand() with
        {
            JobType = JobType.SpecificShift,
            ExpiredAtUtc = shiftStartUtc.AddHours(2),
            Shifts = new List<CreateJobShiftInput>
            {
                new(shiftDate, new TimeSpan(8, 0, 0), new TimeSpan(12, 0, 0), 2)
            }
        };

        var error = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.Contains("ExpiredAtUtc", error.Errors.Keys);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(21)]
    public void Validate_RejectsInvalidRecurringGroups(int groupCount)
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var group = new CreateRecurringShiftInput(
            new string('x', 101), " ", TimeSpan.FromHours(8), TimeSpan.FromHours(8),
            start, start.AddDays(-1), 101);
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            SalaryType = SalaryType.Monthly,
            Salary = 3000000,
            Shifts = [],
            RecurringShifts = Enumerable.Repeat(group, groupCount).ToList()
        };

        var error = Assert.Throws<ValidationException>(() => _validator.Validate(command));

        Assert.Equal(groupCount == 1 ? 5 : 1, error.Errors["RecurringShifts"].Length);
    }

    [Fact]
    public void Validate_Succeeds_WhenRecurringShiftNameIsEmpty()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            Shifts = new(),
            RecurringShifts = new List<CreateRecurringShiftInput>
            {
                new(
                    ShiftName: "",
                    DaysOfWeek: "[1,3,5]",
                    StartTime: new TimeSpan(8, 0, 0),
                    EndTime: new TimeSpan(12, 0, 0),
                    StartDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                    EndDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)),
                    Vacancies: 2
                )
            }
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenRecurringParttimeHasNoShifts()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            Shifts = new(),
            RecurringShifts = new()
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("RecurringShifts"));
    }

    [Fact]
    public void Validate_Succeeds_ForProjectDeadline_WithValidDeadlineAndVacancies()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.ProjectDeadline,
            SalaryType = SalaryType.Project,
            Salary = 2500000m,
            Shifts = new(),
            Deadline = DateTime.UtcNow.AddDays(14),
            Vacancies = 5,
            IsRemote = true
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenProjectDeadlineInThePast()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.ProjectDeadline,
            Shifts = new(),
            Deadline = DateTime.UtcNow.AddDays(-1),
            Vacancies = 5
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Deadline"));
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenProjectVacanciesExceeds20()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.ProjectDeadline,
            SalaryType = SalaryType.Project,
            Salary = 2500000m,
            Shifts = new(),
            Deadline = DateTime.UtcNow.AddDays(14),
            Vacancies = 21
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Vacancies"));
    }

    [Fact]
    public void Validate_Succeeds_WhenProjectVacanciesIs20()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.ProjectDeadline,
            SalaryType = SalaryType.Project,
            Salary = 2500000m,
            Shifts = new(),
            Deadline = DateTime.UtcNow.AddDays(14),
            Vacancies = 20
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenRecurringShiftExceeds10Hours()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            SalaryType = SalaryType.Hourly,
            Shifts = new(),
            RecurringShifts = new List<CreateRecurringShiftInput>
            {
                new("Ca dài", "[1,3]", new TimeSpan(8, 0, 0), new TimeSpan(19, 0, 0),
                    DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                    DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14)), 2)
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("RecurringShifts"));
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenRecurringShiftsExceeds10Groups()
    {
        var startDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14));
        var groups = Enumerable.Range(1, 11)
            .Select(i => new CreateRecurringShiftInput($"Ca {i}", "[1]", new TimeSpan(8, 0, 0), new TimeSpan(12, 0, 0), startDate, endDate, 1))
            .ToList();

        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            SalaryType = SalaryType.Hourly,
            Shifts = new(),
            RecurringShifts = groups
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("RecurringShifts"));
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenSalaryIsNull()
    {
        var command = CreateValidCommand() with { Salary = null };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Salary"));
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenExpiredAtUtcIsAfterEarliestShiftDate()
    {
        var command = CreateValidCommand() with
        {
            ExpiredAtUtc = DateTime.UtcNow.AddDays(5)
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("ExpiredAtUtc"));
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenExpiredAtUtcIsAfterEarliestRecurringStartDate()
    {
        var startDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14));
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            SalaryType = SalaryType.Hourly,
            ExpiredAtUtc = DateTime.UtcNow.AddDays(5),
            Shifts = new(),
            RecurringShifts = new List<CreateRecurringShiftInput>
            {
                new("Ca sáng", "[1,2,3,4,5,6,7]", new TimeSpan(8, 0, 0), new TimeSpan(12, 0, 0), startDate, endDate, 2)
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("ExpiredAtUtc"));
    }

    [Fact]
    public void Validate_Succeeds_WhenIsRemote_AndAddressIsEmpty()
    {
        var command = CreateValidCommand() with
        {
            IsRemote = true,
            Address = "",
            Latitude = null,
            Longitude = null
        };

        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenNotRemote_AndAddressIsEmpty()
    {
        var command = CreateValidCommand() with
        {
            IsRemote = false,
            Address = "",
            Latitude = null,
            Longitude = null
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Address"));
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenSpecificShiftUsesMonthlySalary()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.SpecificShift,
            SalaryType = SalaryType.Monthly,
            Salary = 5000000m
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("SalaryType"));
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenSpecificShiftUsesProjectSalary()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.SpecificShift,
            SalaryType = SalaryType.Project,
            Salary = 2000000m
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("SalaryType"));
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenRecurringParttimeUsesProjectSalary()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.RecurringParttime,
            SalaryType = SalaryType.Project,
            Salary = 2000000m,
            RecurringShifts = new List<CreateRecurringShiftInput>
            {
                new("Morning", "[1,2,3]", new TimeSpan(8, 0, 0), new TimeSpan(12, 0, 0), DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)), 2)
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("SalaryType"));
    }

    [Fact]
    public void Validate_ThrowsValidationException_WhenProjectDeadlineDoesNotUseProjectSalary()
    {
        var command = CreateValidCommand() with
        {
            JobType = JobType.ProjectDeadline,
            SalaryType = SalaryType.Hourly,
            Salary = 30000m,
            Shifts = new(),
            Deadline = DateTime.UtcNow.AddDays(7),
            Vacancies = 2,
            IsRemote = true
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("SalaryType"));
    }
}
