using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Applications.Commands.ApplyForShift;
using Xunit;

namespace CampusJob.Application.Tests;

public class ApplyForShiftValidatorTests
{
    private readonly ApplyForShiftValidator _validator = new();

    [Fact]
    public void Validate_ShouldRejectInvalidShiftId()
    {
        // Arrange
        var command = new ApplyForShiftCommand(0);

        // Act & Assert
        Assert.Same(ErrorCode.ApplicationShiftIdInvalid, Assert.Throws<AppException>(() => _validator.Validate(command)).ErrorCode);
    }

    [Fact]
    public void Validate_ShouldPass_WhenCommandIsValid()
    {
        // Arrange
        var command = new ApplyForShiftCommand(1, "Looking forward to working.");

        // Act & Assert
        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }
}
