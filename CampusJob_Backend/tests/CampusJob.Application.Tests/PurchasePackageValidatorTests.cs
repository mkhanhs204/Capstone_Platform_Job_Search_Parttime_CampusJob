using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Packages.Commands.PurchasePackage;
using Xunit;

namespace CampusJob.Application.Tests;

public class PurchasePackageValidatorTests
{
    private readonly PurchasePackageValidator _validator = new();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Validate_ShouldThrowValidationException_WhenPackageIdIsZeroOrNegative(long packageId)
    {
        var command = new PurchasePackageCommand(packageId);
        Assert.Throws<ValidationException>(() => _validator.Validate(command));
    }

    [Fact]
    public void Validate_ShouldPass_WhenCommandIsValid()
    {
        var command = new PurchasePackageCommand(1, "https://return.url", "https://cancel.url");
        var exception = Record.Exception(() => _validator.Validate(command));
        Assert.Null(exception);
    }
}
