namespace CampusJob.Infrastructure.Restore;

internal enum RestoreStage { Create, Import, Verify }

internal readonly record struct MySqlDiagnostic(int? Number, string? SqlState, int? Line);

internal sealed class MySqlRestoreException(
    RestoreStage stage, int exitCode, MySqlDiagnostic diagnostic, string? table)
    : InvalidOperationException(Describe(stage, exitCode, diagnostic, table))
{
    public RestoreStage Stage { get; } = stage;
    public int ExitCode { get; } = exitCode;
    public MySqlDiagnostic Diagnostic { get; } = diagnostic;
    public string? Table { get; } = table;

    private static string Describe(RestoreStage stage, int exitCode, MySqlDiagnostic diagnostic, string? table)
    {
        var step = stage switch
        {
            RestoreStage.Create => "tạo database kiểm tra",
            RestoreStage.Import => "nhập bản sao lưu",
            _ => "kiểm tra dữ liệu sau khi nhập"
        };
        var detail = diagnostic.Number switch
        {
            1007 => "Database đích đã tồn tại. Hãy tạo yêu cầu khôi phục mới.",
            1044 or 1142 or 1227 => "Tài khoản khôi phục không đủ quyền thực hiện thao tác này.",
            1045 => "MySQL từ chối đăng nhập. Hãy kiểm tra cấu hình tài khoản khôi phục.",
            2026 or 2061 => "Hãy kiểm tra cấu hình TLS và phương thức xác thực của tài khoản khôi phục.",
            1049 => "Không tìm thấy database đích.",
            1146 => "Không tìm thấy bảng cần dùng.",
            1064 or 1273 => "Kiểm tra khả năng tương thích của bản sao lưu với phiên bản MySQL đích.",
            2002 or 2003 or 2006 or 2013 => "Không thể kết nối hoặc đã mất kết nối với MySQL.",
            _ => "Kiểm tra nhật ký máy chủ MySQL."
        };
        if (exitCode == 0 && diagnostic.Number is null)
            return $"Lỗi khi {step}. Không thể truyền hết dữ liệu cho MySQL.";
        var code = diagnostic.Number is int number ? $"MySQL {number}" : $"mã thoát mysql {exitCode}";
        if (table is not null) code += $", bảng {table}";
        if (stage == RestoreStage.Import && diagnostic.Line is int line) code += $", dòng {line}";
        return $"Lỗi khi {step} ({code}). {detail}";
    }
}
