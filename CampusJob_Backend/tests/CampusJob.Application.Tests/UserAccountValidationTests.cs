using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Users.Commands.CreateUserAccount;
using CampusJob.Application.Features.Users.Commands.UpdateUserAccount;

namespace CampusJob.Application.Tests;

public class UserAccountValidationTests
{
    private static CreateUserAccountCommand Valid() => new(
        "nguyen_van-a.01", "test@example.com", "Nguyễn Văn An", "Password1!", "MANAGER", "+84912345678");

    [Fact]
    public void Create_ReportsAllInvalidFieldsTogether()
    {
        var command = new CreateUserAccountCommand("a", "a@", "a", "a", "ADMIN", "a");
        var error = Assert.Throws<ValidationException>(() => new CreateUserAccountValidator().Validate(command));
        Assert.Equal(new[] { "Email", "FullName", "Password", "PhoneNumber", "Role", "Username" }, error.Errors.Keys.OrderBy(key => key));
    }

    [Theory]
    [InlineData("MANAGER")]
    [InlineData("JOBSEEKER")]
    [InlineData("RECRUITER")]
    public void Create_AcceptsAllowedRolesAndVietnameseName(string role)
        => new CreateUserAccountValidator().Validate(Valid() with { Role = role });

    [Theory]
    [InlineData(null)]
    [InlineData("MANAGER")]
    [InlineData("JOBSEEKER")]
    [InlineData(" recruiter ")]
    public void Update_AcceptsManagedRolesAndOmittedRole(string? role)
        => new UpdateUserAccountValidator().Validate(new("user-1", "valid_user", "test@example.com", "Tên hợp lệ", Role: role));

    [Theory]
    [InlineData("ab")]
    [InlineData("   ")]
    [InlineData("user name")]
    [InlineData("tên")]
    [InlineData("user\nname")]
    public void Create_RejectsInvalidUsername(string value)
    {
        var error = Assert.Throws<ValidationException>(() => new CreateUserAccountValidator().Validate(Valid() with { Username = value }));
        Assert.Contains("Username", error.Errors.Keys);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("12")]
    [InlineData("Nguyễn 123")]
    [InlineData("Nguyễn\nAn")]
    [InlineData("   ")]
    public void Create_RejectsInvalidName(string value)
    {
        var error = Assert.Throws<ValidationException>(() => new CreateUserAccountValidator().Validate(Valid() with { FullName = value }));
        Assert.Contains("FullName", error.Errors.Keys);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("12345678")]
    [InlineData("1234567890123456")]
    [InlineData("09 12345678")]
    [InlineData("++84912345678")]
    public void CreateAndUpdate_RejectInvalidPhone(string value)
    {
        var command = Valid() with { PhoneNumber = value };
        var create = Assert.Throws<ValidationException>(() => new CreateUserAccountValidator().Validate(command));
        var update = Assert.Throws<ValidationException>(() => new UpdateUserAccountValidator().Validate(
            new("user-1", command.Username, command.Email, command.FullName, command.PhoneNumber)));
        Assert.Contains("PhoneNumber", create.Errors.Keys);
        Assert.Contains("PhoneNumber", update.Errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0912345678")]
    [InlineData("+84912345678")]
    public void CreateAndUpdate_AcceptOptionalOrValidPhone(string? value)
    {
        var command = Valid() with { PhoneNumber = value };
        new CreateUserAccountValidator().Validate(command);
        new UpdateUserAccountValidator().Validate(new("user-1", command.Username, command.Email, command.FullName, value));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("Abcdef1")]
    [InlineData("Abcdef12")]
    [InlineData("Abcdef!@")]
    [InlineData("        ")]
    public void Create_RejectsWeakPassword(string value)
    {
        var error = Assert.Throws<ValidationException>(() => new CreateUserAccountValidator().Validate(Valid() with { Password = value }));
        Assert.Contains("Password", error.Errors.Keys);
    }

    [Fact]
    public void CreateAndUpdate_ValidateLengthLimitsAndTrimProfileValues()
    {
        var valid = Valid() with { Username = " " + new string('a', 30) + " ", FullName = new string('A', 100), Email = new string('a', 88) + "@example.com" };
        new CreateUserAccountValidator().Validate(valid);
        var invalid = valid with { Username = new string('a', 31), FullName = new string('A', 101), Email = new string('a', 89) + "@example.com" };
        var error = Assert.Throws<ValidationException>(() => new UpdateUserAccountValidator().Validate(
            new("user-1", invalid.Username, invalid.Email, invalid.FullName)));
        Assert.Equal(new[] { "Email", "FullName", "Username" }, error.Errors.Keys.OrderBy(key => key));
    }
}
