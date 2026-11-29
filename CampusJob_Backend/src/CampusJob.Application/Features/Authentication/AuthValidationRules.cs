using CampusJob.Application.Common.Exceptions;
using CampusJob.Application.Features.Authentication.Commands.ChangePassword;
using CampusJob.Application.Features.Authentication.Commands.ForgotPassword;
using CampusJob.Application.Features.Authentication.Commands.GoogleLogin;
using CampusJob.Application.Features.Authentication.Commands.Login;
using CampusJob.Application.Features.Authentication.Commands.Register;
using CampusJob.Application.Features.Authentication.Commands.ResendOtp;
using CampusJob.Application.Features.Authentication.Commands.ResetPassword;
using CampusJob.Application.Features.Authentication.Commands.SendPhoneOtp;
using System.Text.RegularExpressions;

namespace CampusJob.Application.Features.Authentication;
public static class AuthValidationRules
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;
    public const int MaxEmailLength = 100;
    public const int MinUsernameLength = 4;
    public const int MaxUsernameLength = 30;
    public const int MaxFullNameLength = 100;
    public const int MaxPhoneLength = 20;
    public const int MaxCompanyNameLength = 255;

    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex PhoneRegex = new(@"^\+?[0-9]{9,15}$", RegexOptions.Compiled);
    private static readonly Regex UsernameRegex = new(@"^[a-zA-Z0-9_.-]+$", RegexOptions.Compiled);

    public static bool IsValidEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email)
        && email.Trim().Length <= MaxEmailLength
        && EmailRegex.IsMatch(email.Trim());

    public static bool IsValidPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return false;

        var compact = phone.Trim().Replace(" ", string.Empty);
        return compact.Length <= MaxPhoneLength && PhoneRegex.IsMatch(compact);
    }

    public static string NormalizeVietnamPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return string.Empty;

        var trimmed = phone.Trim().Replace(" ", string.Empty);
        if (trimmed.StartsWith("+84") && trimmed.Length >= 11)
            return "0" + trimmed.Substring(3);

        if (trimmed.StartsWith("84") && trimmed.Length >= 11)
            return "0" + trimmed.Substring(2);

        return trimmed;
    }

    public static bool IsStrongPassword(string? password) =>
        !string.IsNullOrWhiteSpace(password)
        && password.Length >= MinPasswordLength
        && password.Length <= MaxPasswordLength
        && password.Any(char.IsDigit)
        && password.Any(ch => !char.IsLetterOrDigit(ch));


    public static void ValidateRegister(RegisterCommand command)
    {
        var otpChannel = string.IsNullOrWhiteSpace(command.OtpChannel) ? "EMAIL" : command.OtpChannel.Trim().ToUpperInvariant();
        var accountType = command.AccountType?.Trim().ToUpperInvariant();
        var missingPhoneMessage = otpChannel == "SMS"
            ? "Phone number is required when using SMS verification."
            : accountType == "JOBSEEKER" ? "This field is required." : null;
        var errors = GetRegistrationErrors(command.FullName, command.Username, command.PhoneNumber,
            accountType, command.CompanyName, command.AgreeTerms, missingPhoneMessage);

        if (!IsValidEmail(command.Email))
            errors[nameof(command.Email)] = new[] { "Invalid email format. Please enter a valid email address." };

        if (otpChannel != "EMAIL" && otpChannel != "SMS")
            errors[nameof(command.OtpChannel)] = new[] { "OTP channel must be EMAIL or SMS." };

        if (!IsStrongPassword(command.Password))
            errors[nameof(command.Password)] = new[] { $"Password must be between {MinPasswordLength} and {MaxPasswordLength} characters long and include a number and a special character." };
        if (command.Password != command.ConfirmPassword)
            errors[nameof(command.ConfirmPassword)] = new[] { "Passwords do not match." };
        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    public static void ValidateGoogleRegistration(CompleteGoogleLoginCommand command, string? username, string accountType)
    {
        var errors = GetRegistrationErrors(command.FullName, username, command.PhoneNumber, accountType,
            command.CompanyName, command.AgreeTerms, "This field is required.");
        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    private static Dictionary<string, string[]> GetRegistrationErrors(string? fullName, string? username,
        string? phoneNumber, string? accountType, string? companyName, bool agreeTerms, string? missingPhoneMessage)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(fullName))
            errors[nameof(RegisterCommand.FullName)] = new[] { "This field is required." };
        else if (fullName.Trim().Length > MaxFullNameLength)
            errors[nameof(RegisterCommand.FullName)] = new[] { $"The input exceeds the maximum length of {MaxFullNameLength} characters." };

        var trimmedUsername = username?.Trim();
        if (string.IsNullOrEmpty(trimmedUsername))
            errors[nameof(RegisterCommand.Username)] = new[] { "This field is required." };
        else if (trimmedUsername.Length is < MinUsernameLength or > MaxUsernameLength)
            errors[nameof(RegisterCommand.Username)] = new[] { $"Username must be between {MinUsernameLength} and {MaxUsernameLength} characters." };
        else if (!UsernameRegex.IsMatch(trimmedUsername))
            errors[nameof(RegisterCommand.Username)] = new[] { "Username may only contain letters, numbers, underscores, dots, and hyphens." };

        if (string.IsNullOrWhiteSpace(phoneNumber))
        {
            if (missingPhoneMessage is not null)
                errors[nameof(RegisterCommand.PhoneNumber)] = new[] { missingPhoneMessage };
        }
        else if (!IsValidPhone(phoneNumber))
            errors[nameof(RegisterCommand.PhoneNumber)] = new[] { "Invalid phone number format. Please enter 9-15 digits." };

        if (!agreeTerms)
            errors[nameof(RegisterCommand.AgreeTerms)] = new[] { "You must agree to the terms and conditions." };
        if (accountType is not ("JOBSEEKER" or "RECRUITER"))
            errors[nameof(RegisterCommand.AccountType)] = new[] { "Public registration only permits JOBSEEKER or RECRUITER." };
        if (accountType == "RECRUITER")
        {
            if (string.IsNullOrWhiteSpace(companyName))
                errors[nameof(RegisterCommand.CompanyName)] = new[] { "Company name is required for Recruiter registration." };
            else if (companyName.Trim().Length > MaxCompanyNameLength)
                errors[nameof(RegisterCommand.CompanyName)] = new[] { $"Company name must not exceed {MaxCompanyNameLength} characters." };
        }
        return errors;
    }

    public static void ValidateResendOtp(ResendOtpCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        if (!IsValidEmail(command.Email))
        {
            errors[nameof(command.Email)] = new[] { "Invalid email format. Please enter a valid email address." };
        }

        var otpChannel = string.IsNullOrWhiteSpace(command.OtpChannel) ? "EMAIL" : command.OtpChannel.Trim().ToUpperInvariant();
        if (otpChannel != "EMAIL" && otpChannel != "SMS")
        {
            errors[nameof(command.OtpChannel)] = new[] { "OTP channel must be EMAIL or SMS." };
        }

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    public static void ValidateSendPhoneOtp(SendPhoneOtpCommand command)
    {
        if (!IsValidPhone(command.PhoneNumber))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                [nameof(command.PhoneNumber)] = new[] { "Invalid phone number format. Please enter 9-15 digits." }
            });
        }
    }

    public static void ValidateLogin(LoginCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(command.Identifier))
        {
            errors[nameof(command.Email)] = new[] { "This field is required." };
            errors[nameof(command.UsernameOrEmail)] = new[] { "This field is required." };
        }
        if (string.IsNullOrWhiteSpace(command.Password))
            errors[nameof(command.Password)] = new[] { "This field is required." };
        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    public static void ValidateForgotPassword(ForgotPasswordCommand command)
    {
        if (!IsValidEmail(command.Email))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                [nameof(command.Email)] = new[] { "Invalid email format. Please enter a valid email address." }
            });
        }
    }

    public static void ValidateResetPassword(ResetPasswordCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        if (!IsValidEmail(command.Email))
            errors[nameof(command.Email)] = new[] { "Invalid email format. Please enter a valid email address." };
        if (string.IsNullOrWhiteSpace(command.OtpCode))
            errors[nameof(command.OtpCode)] = new[] { "This field is required." };
        if (!IsStrongPassword(command.NewPassword))
            errors[nameof(command.NewPassword)] = new[] { "Password must be at least 8 characters long and include a number and a special character." };
        if (command.NewPassword != command.ConfirmNewPassword)
            errors[nameof(command.ConfirmNewPassword)] = new[] { "Passwords do not match." };
        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

    public static void ValidateChangePassword(ChangePasswordCommand command)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(command.CurrentPassword))
            errors[nameof(command.CurrentPassword)] = new[] { "This field is required." };
        if (!IsStrongPassword(command.NewPassword))
            errors[nameof(command.NewPassword)] = new[] { "Password must be at least 8 characters long and include a number and a special character." };
        if (command.NewPassword != command.ConfirmNewPassword)
            errors[nameof(command.ConfirmNewPassword)] = new[] { "Passwords do not match." };
        if (errors.Count > 0)
            throw new ValidationException(errors);
    }
}
