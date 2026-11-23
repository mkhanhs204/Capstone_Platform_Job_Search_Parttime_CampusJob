using System.Collections.Generic;
using CampusJob.Domain.Entities;
using CampusJob.Domain.Rules;
using Xunit;

namespace CampusJob.Domain.Tests;

public class JobCriteriaRulesTests
{
    [Fact]
    public void MaxCriteriaPerJob_ShouldBeFive()
    {
        Assert.Equal(5, JobCriteriaRules.MaxCriteriaPerJob);
    }

    [Fact]
    public void HasCriteriaChanged_ShouldReturnFalse_WhenBothCurrentAndIncomingAreEmpty()
    {
        var current = new List<JobCandidateCriterion>();
        var incoming = new List<(long? Id, string Name, string Value, bool IsRequired)>();

        var result = JobCriteriaRules.HasCriteriaChanged(current, incoming);

        Assert.False(result);
    }

    [Fact]
    public void HasCriteriaChanged_ShouldReturnTrue_WhenCriteriaCountDiffers()
    {
        var current = new List<JobCandidateCriterion>
        {
            new() { Id = 1, CriterionName = "Tiêu chí 1", CriterionValue = "Giá trị 1", IsRequired = true }
        };
        var incoming = new List<(long? Id, string Name, string Value, bool IsRequired)>();

        var result = JobCriteriaRules.HasCriteriaChanged(current, incoming);

        Assert.True(result);
    }

    [Fact]
    public void HasCriteriaChanged_ShouldReturnTrue_WhenIncomingCriterionHasNullId()
    {
        var current = new List<JobCandidateCriterion>
        {
            new() { Id = 1, CriterionName = "Tiêu chí 1", CriterionValue = "Giá trị 1", IsRequired = true }
        };
        var incoming = new List<(long? Id, string Name, string Value, bool IsRequired)>
        {
            (null, "Tiêu chí 1", "Giá trị 1", true)
        };

        var result = JobCriteriaRules.HasCriteriaChanged(current, incoming);

        Assert.True(result);
    }

    [Fact]
    public void HasCriteriaChanged_ShouldReturnTrue_WhenIncomingIdDoesNotExistInCurrent()
    {
        var current = new List<JobCandidateCriterion>
        {
            new() { Id = 1, CriterionName = "Tiêu chí 1", CriterionValue = "Giá trị 1", IsRequired = true }
        };
        var incoming = new List<(long? Id, string Name, string Value, bool IsRequired)>
        {
            (999, "Tiêu chí 1", "Giá trị 1", true)
        };

        var result = JobCriteriaRules.HasCriteriaChanged(current, incoming);

        Assert.True(result);
    }

    [Theory]
    [InlineData("Tiêu chí mới", "Giá trị 1", true)]
    [InlineData("Tiêu chí 1", "Giá trị mới", true)]
    [InlineData("Tiêu chí 1", "Giá trị 1", false)]
    public void HasCriteriaChanged_ShouldReturnTrue_WhenAnyFieldChanged(string name, string value, bool isRequired)
    {
        var current = new List<JobCandidateCriterion>
        {
            new() { Id = 1, CriterionName = "Tiêu chí 1", CriterionValue = "Giá trị 1", IsRequired = true }
        };
        var incoming = new List<(long? Id, string Name, string Value, bool IsRequired)>
        {
            (1, name, value, isRequired)
        };

        var result = JobCriteriaRules.HasCriteriaChanged(current, incoming);

        Assert.True(result);
    }

    [Fact]
    public void HasCriteriaChanged_ShouldReturnFalse_WhenExactMatchWithWhitespace()
    {
        var current = new List<JobCandidateCriterion>
        {
            new() { Id = 1, CriterionName = "Tiêu chí 1", CriterionValue = "Giá trị 1", IsRequired = true },
            new() { Id = 2, CriterionName = "Tiêu chí 2", CriterionValue = "Giá trị 2", IsRequired = false }
        };
        var incoming = new List<(long? Id, string Name, string Value, bool IsRequired)>
        {
            (1, "  Tiêu chí 1  ", "  Giá trị 1 ", true),
            (2, "Tiêu chí 2", "Giá trị 2", false)
        };

        var result = JobCriteriaRules.HasCriteriaChanged(current, incoming);

        Assert.False(result);
    }
}
