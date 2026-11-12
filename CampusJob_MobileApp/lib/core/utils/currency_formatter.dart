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
}
