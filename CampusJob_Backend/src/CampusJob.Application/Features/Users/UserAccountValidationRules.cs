using System.Text.RegularExpressions;
using CampusJob.Application.Features.Authentication;

namespace CampusJob.Application.Features.Users;

public static class UserAccountValidationRules
{
    private static readonly Regex UsernamePattern = new(@"\A[a-zA-Z0-9_.-]+\z", RegexOptions.Compiled);
    private static readonly Regex FullNamePattern = new(@"\A[\p{L}\p{M} .’'-]+\z", RegexOptions.Compiled);

    public static Dictionary<string, string[]> ValidateProfile(
        string? username, string? email, string? fullName, string? phoneNumber)
    {
        var errors = new Dictionary<string, string[]>();
        username = username?.Trim();
        fullName = fullName?.Trim();
        email = email?.Trim();

        if (string.IsNullOrEmpty(username))
            errors["Username"] = ["Vui lòng nhập tên đăng nhập."];
        else if (username.Length < AuthValidationRules.MinUsernameLength || username.Length > AuthValidationRules.MaxUsernameLength)
            errors["Username"] = [$"Tên đăng nhập phải từ {AuthValidationRules.MinUsernameLength} đến {AuthValidationRules.MaxUsernameLength} ký tự."];
        else if (!UsernamePattern.IsMatch(username))
            errors["Username"] = ["Chỉ dùng chữ không dấu, số, dấu chấm, gạch dưới hoặc gạch ngang."];

        if (string.IsNullOrEmpty(fullName))
            errors["FullName"] = ["Vui lòng nhập họ và tên."];
        else if (fullName.Length > AuthValidationRules.MaxFullNameLength || fullName.Count(char.IsLetter) < 2)
            errors["FullName"] = ["Họ và tên cần ít nhất 2 chữ cái và tối đa 100 ký tự."];
        else if (!FullNamePattern.IsMatch(fullName))
            errors["FullName"] = ["Họ và tên chỉ gồm chữ cái, khoảng trắng, dấu chấm, nháy hoặc gạch ngang."];

        if (string.IsNullOrEmpty(email))
            errors["Email"] = ["Vui lòng nhập email."];
        else if (email.Length > AuthValidationRules.MaxEmailLength)
            errors["Email"] = ["Email không được quá 100 ký tự."];
        else if (!AuthValidationRules.IsValidEmail(email))
            errors["Email"] = ["Email không đúng định dạng, ví dụ: ten@example.com."];

        if (!string.IsNullOrWhiteSpace(phoneNumber) && !AuthValidationRules.IsValidPhone(phoneNumber))
            errors["PhoneNumber"] = ["Số điện thoại phải có 9–15 chữ số, có thể bắt đầu bằng dấu +."];

        return errors;
    }
}
