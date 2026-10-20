using CampusJob.Application.Common.Exceptions;

namespace CampusJob.Application.Features.Packages.Commands.UpdatePackage;

public class UpdatePackageValidator
{
    public void Validate(UpdatePackageCommand command)
    {
        var errors = new Dictionary<string, string[]>();

        // 1. Validate ID gói
        if (command.Id <= 0)
        {
            errors[nameof(command.Id)] = new[] { "ID gói dịch vụ không hợp lệ." };
        }

        // 2. Validate Tên gói dịch vụ
        if (string.IsNullOrWhiteSpace(command.Name))
        {
            errors[nameof(command.Name)] = new[] { "Tên gói dịch vụ không được để trống." };
        }
        else if (command.Name.Trim().Length > 255)
        {
            errors[nameof(command.Name)] = new[] { "Tên gói dịch vụ không được vượt quá 255 ký tự." };
        }

        // 3. Validate Giá gói
        if (command.Price < 0)
        {
            errors[nameof(command.Price)] = new[] { "Giá gói dịch vụ phải là số không âm (>= 0)." };
        }

        // 4. Validate Thời hạn gói (DurationDays)
        if (command.DurationDays <= 0)
        {
            errors[nameof(command.DurationDays)] = new[] { "Thời hạn sử dụng gói phải là số nguyên dương lớn hơn 0 (ngày)." };
        }

        // 5. Validate Số lượng tin thường
        if (command.NormalPostLimit.HasValue && command.NormalPostLimit.Value < 0)
        {
            errors[nameof(command.NormalPostLimit)] = new[] { "Số lượng tin đăng thường không được âm." };
        }

        // 6. Validate Số lượng tin gấp
        if (command.UrgentPostLimit.HasValue && command.UrgentPostLimit.Value < 0)
        {
            errors[nameof(command.UrgentPostLimit)] = new[] { "Số lượng tin đăng gấp không được âm." };
        }

        // 7. Validate Tổng quyền lợi đăng tin
        var totalPosts = (command.NormalPostLimit ?? 0) + (command.UrgentPostLimit ?? 0);
        if (totalPosts <= 0)
        {
            errors["PostLimits"] = new[] { "Gói dịch vụ phải cung cấp ít nhất một quyền đăng tin (tin thường hoặc tin gấp lớn hơn 0)." };
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }
}
