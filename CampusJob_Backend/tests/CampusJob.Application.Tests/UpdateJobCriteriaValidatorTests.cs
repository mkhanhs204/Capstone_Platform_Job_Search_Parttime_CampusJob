using System;
using System.Collections.Generic;
using System.Linq;
using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Jobs.Commands.UpdateJobCriteria;
using Xunit;

namespace CampusJob.Application.Tests;

public class UpdateJobCriteriaValidatorTests
{
    private readonly UpdateJobCriteriaValidator _validator = new();

    [Fact]
    public void Validate_RejectsCriterionNameAndValueBelowMinimumAfterTrimming()
    {
        var command = CreateValidCommand() with
        {
            Criteria = [new JobCriterionInputDto { CriterionName = " A ", CriterionValue = " 1 " }]
        };

        var error = Assert.Throws<ValidationException>(() => _validator.Validate(command));

        Assert.Contains(error.Errors["Criteria"], message => message.Contains("CriterionName must be at least"));
        Assert.Contains(error.Errors["Criteria"], message => message.Contains("CriterionValue must be at least"));
    }

    private static UpdateJobCriteriaCommand CreateValidCommand(long jobId = 100)
    {
        return new UpdateJobCriteriaCommand
        {
            JobId = jobId,
            Criteria = new List<JobCriterionInputDto>
            {
                new() { Id = 1, CriterionName = "Tiêu chí 1", CriterionValue = "Giá trị 1", IsRequired = true },
                new() { Id = 2, CriterionName = "Tiêu chí 2", CriterionValue = "Giá trị 2", IsRequired = false }
            }
        };
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Validate_ShouldThrowValidationException_WhenJobIdIsZeroOrNegative(long invalidJobId)
    {
        var command = CreateValidCommand() with { JobId = invalidJobId };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("JobId"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCriteriaExceedsFive()
    {
        var command = CreateValidCommand() with
        {
            Criteria = Enumerable.Range(1, 6)
                .Select(i => new JobCriterionInputDto
                {
                    Id = i,
                    CriterionName = $"Tiêu chí {i}",
                    CriterionValue = $"Giá trị {i}",
                    IsRequired = true
                })
                .ToList()
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Criteria"));
        Assert.Contains("cannot have more than 5", ex.Errors["Criteria"][0]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldThrowValidationException_WhenCriterionNameIsEmpty(string? invalidName)
    {
        var command = CreateValidCommand() with
        {
            Criteria = new List<JobCriterionInputDto>
            {
                new() { Id = 1, CriterionName = invalidName!, CriterionValue = "Giá trị 1", IsRequired = true }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Criteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCriterionNameExceeds150Chars()
    {
        var command = CreateValidCommand() with
        {
            Criteria = new List<JobCriterionInputDto>
            {
                new() { Id = 1, CriterionName = new string('A', 151), CriterionValue = "Giá trị 1", IsRequired = true }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Criteria"));
        Assert.Contains("150", ex.Errors["Criteria"][0]);
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenDuplicateCriterionNamesExistCaseInsensitive()
    {
        var command = CreateValidCommand() with
        {
            Criteria = new List<JobCriterionInputDto>
            {
                new() { Id = 1, CriterionName = "TOEIC", CriterionValue = ">= 650", IsRequired = true },
                new() { Id = 2, CriterionName = " toeic  ", CriterionValue = ">= 700", IsRequired = false }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Criteria"));
        Assert.Contains("Duplicate", ex.Errors["Criteria"][0]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ShouldThrowValidationException_WhenCriterionValueIsEmpty(string? invalidValue)
    {
        var command = CreateValidCommand() with
        {
            Criteria = new List<JobCriterionInputDto>
            {
                new() { Id = 1, CriterionName = "TOEIC", CriterionValue = invalidValue!, IsRequired = true }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Criteria"));
    }

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenCriterionValueExceeds500Chars()
    {
        var command = CreateValidCommand() with
        {
            Criteria = new List<JobCriterionInputDto>
            {
                new() { Id = 1, CriterionName = "TOEIC", CriterionValue = new string('B', 501), IsRequired = true }
            }
        };

        var ex = Assert.Throws<ValidationException>(() => _validator.Validate(command));
        Assert.True(ex.Errors.ContainsKey("Criteria"));
        Assert.Contains("500", ex.Errors["Criteria"][0]);
    }

    [Fact]
    public void Validate_ShouldPass_WhenCriteriaIsEmpty()
    {
        var command = CreateValidCommand() with
        {
            Criteria = Array.Empty<JobCriterionInputDto>()
        };

        _validator.Validate(command);
    }

    [Fact]
    public void Validate_ShouldPass_WhenCriteriaIsNull()
    {
        var command = new UpdateJobCriteriaCommand
        {
            JobId = 100,
            Criteria = null!
        };

        _validator.Validate(command);
    }

    [Fact]
    public void Validate_ShouldPass_WhenCriteriaIsValid()
    {
        var command = CreateValidCommand();

        _validator.Validate(command);
    }
}
