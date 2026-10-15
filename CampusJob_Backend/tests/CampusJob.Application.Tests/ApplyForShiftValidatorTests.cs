using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using Xunit;

namespace CampusJob.Application.Tests;

public class ApplyForShiftValidatorTests
{
    private readonly ApplyForShiftValidator _validator = new();

    [Fact]
    public void Validate_ShouldThrowValidationException_WhenRequiredFieldsAreEmpty()
    {
        // Arrange
        var command = new ApplyForShiftCommand(string.Empty, 0, null);

        // Act & Assert
        Assert.Throws<ValidationException>(() => _validator.Validate(command));
    }

    [Fact]
    public void Validate_ShouldPass_WhenCommandIsValid()
    {
        // Arrange
        var command = new ApplyForShiftCommand("jobseeker-1", 1, "Looking forward to working.");

        // Act & Assert
        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }
}
