class DateFormatter {
  static final RegExp _tzSuffixRegex = RegExp(r'(Z|[+-]\d{2}:?\d{2})$', caseSensitive: false);

  /// Parse chuỗi thời gian từ Backend (mặc định UTC nếu có phần giờ 'T' nhưng thiếu 'Z') về UTC.
  static DateTime? tryParseUtc(String? raw) {
    if (raw == null) return null;
    final trimmed = raw.trim();
    if (trimmed.isEmpty) return null;
    final hasTimePart = trimmed.contains('T') || trimmed.contains(' ');
    final normalized = (hasTimePart && !_tzSuffixRegex.hasMatch(trimmed))
        ? '${trimmed.replaceFirst(' ', 'T')}Z'
        : trimmed;
    return DateTime.tryParse(normalized)?.toUtc();
  }

  /// Parse chuỗi thời gian từ Backend về múi giờ Local của thiết bị (VN UTC+7).
  static DateTime? tryParseLocal(String? raw) {
    if (raw == null) return null;
    final trimmed = raw.trim();
    if (trimmed.isEmpty) return null;
    final hasTimePart = trimmed.contains('T') || trimmed.contains(' ');
    if (!hasTimePart) {
      return DateTime.tryParse(trimmed);
    }
    return tryParseUtc(trimmed)?.toLocal();
  }

  static String formatDate(String? dateStr) {
    if (dateStr == null || dateStr.isEmpty) return '--';
    final date = tryParseLocal(dateStr);
    if (date == null) return dateStr;
    final day = date.day.toString().padLeft(2, '0');
    final month = date.month.toString().padLeft(2, '0');
    final year = date.year.toString();
    return '$day/$month/$year';
  }

  static String formatDateTime(String? dateStr) {
    if (dateStr == null || dateStr.isEmpty) return '--';
    final date = tryParseLocal(dateStr);
    if (date == null) return dateStr;
    final day = date.day.toString().padLeft(2, '0');
    final month = date.month.toString().padLeft(2, '0');
    final year = date.year.toString();
    final hour = date.hour.toString().padLeft(2, '0');
    final minute = date.minute.toString().padLeft(2, '0');
    return '$hour:$minute - $day/$month/$year';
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
    final hasStart = startTime != null && startTime.trim().isNotEmpty;
    final hasEnd = endTime != null && endTime.trim().isNotEmpty;
    if (!hasStart && !hasEnd) return '';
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
