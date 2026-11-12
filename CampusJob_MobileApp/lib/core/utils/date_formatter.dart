class DateFormatter {
  static String formatDate(String? dateStr) {
    if (dateStr == null || dateStr.isEmpty) return '--';
    try {
      final date = DateTime.parse(dateStr);
      final day = date.day.toString().padLeft(2, '0');
      final month = date.month.toString().padLeft(2, '0');
      final year = date.year.toString();
      return '$day/$month/$year';
    } catch (_) {
      return dateStr;
    }
  }

  static String formatDateTime(String? dateStr) {
    if (dateStr == null || dateStr.isEmpty) return '--';
    try {
      final date = DateTime.parse(dateStr);
      final day = date.day.toString().padLeft(2, '0');
      final month = date.month.toString().padLeft(2, '0');
      final year = date.year.toString();
      final hour = date.hour.toString().padLeft(2, '0');
      final minute = date.minute.toString().padLeft(2, '0');
      return '$hour:$minute - $day/$month/$year';
    } catch (_) {
      return dateStr;
    }
  }

  static String formatTime(String? timeStr) {
    if (timeStr == null || timeStr.isEmpty) return '--:--';
    // Xử lý "08:00:00" -> "08:00"
    final parts = timeStr.split(':');
    if (parts.length >= 2) {
      return '${parts[0].padLeft(2, '0')}:${parts[1].padLeft(2, '0')}';
    }
    return timeStr;
  }

  static String formatShiftDuration(String? startTime, String? endTime) {
    final start = formatTime(startTime);
    final end = formatTime(endTime);
    return '$start - $end';
  }

  static String formatDayOfWeek(String? dayOfWeek) {
    switch (dayOfWeek?.toUpperCase()) {
      case 'MONDAY':
        return 'Thứ Hai';
      case 'TUESDAY':
        return 'Thứ Ba';
      case 'WEDNESDAY':
        return 'Thứ Tư';
      case 'THURSDAY':
        return 'Thứ Năm';
      case 'FRIDAY':
        return 'Thứ Sáu';
      case 'SATURDAY':
        return 'Thứ Bảy';
      case 'SUNDAY':
        return 'Chủ Nhật';
      default:
        return dayOfWeek ?? '';
    }
  }
}
