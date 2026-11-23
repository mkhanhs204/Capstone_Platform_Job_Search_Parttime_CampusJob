import 'package:intl/intl.dart';

class CurrencyFormatter {
  static final NumberFormat _formatter = NumberFormat.currency(
    locale: 'vi_VN',
    symbol: 'đ',
    decimalDigits: 0,
  );

  static String format(num? amount) {
    if (amount == null) return 'Thoả thuận';
    return _formatter.format(amount).trim();
  }

  static String formatPerHour(num? amount) {
    if (amount == null) return 'Thoả thuận / giờ';
    return '${format(amount)} / giờ';
  }

  static String formatSalaryDisplay({
    String? salaryDisplay,
    String? salaryType,
    num? salary,
    num? salaryPerHour,
  }) {
    if (salaryDisplay != null && salaryDisplay.trim().isNotEmpty) {
      return salaryDisplay.trim();
    }

    final amount = salary ?? salaryPerHour;
    if (amount == null || amount <= 0) {
      return 'Thoả thuận';
    }

    final formattedNumber = NumberFormat.decimalPattern('vi_VN').format(amount);
    final unit = switch ((salaryType ?? 'Hourly').toLowerCase()) {
      'shift' => '/ca',
      'daily' => '/ngày',
      'monthly' => '/tháng',
      'project' => '/dự án',
      _ => '/giờ',
    };

    return '$formattedNumber' 'đ$unit';
  }
}
