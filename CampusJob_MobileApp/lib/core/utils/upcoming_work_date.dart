/// Ngày làm gần nhất còn đi được của một ca: ca một ngày thì chính ngày đó,
/// ca hằng tuần thì buổi kế tiếp. Trả null khi ca đã qua hết.
String? upcomingWorkDate({
  required String startTime,
  String? workDate,
  bool recurring = false,
  String? startDate,
  String? endDate,
  String? daysOfWeek,
  DateTime? now,
}) {
  final current = now ?? DateTime.now();
  final today = _isoDate(current);
  final clock = '${_pad(current.hour)}:${_pad(current.minute)}';
  if (startTime.length < 5) return null;
  final start = startTime.substring(0, 5);
  bool stillAhead(String date) =>
      date.compareTo(today) > 0 ||
      (date == today && start.compareTo(clock) > 0);

  if (!recurring) {
    final date = _datePart(workDate);
    return date != null && stillAhead(date) ? date : null;
  }

  final from = _datePart(startDate);
  final to = _datePart(endDate);
  // Thứ trong tuần tính 1 = Thứ Hai, trùng với DateTime.weekday.
  final days = RegExp('[1-7]')
      .allMatches(daysOfWeek ?? '')
      .map((match) => int.parse(match.group(0)!))
      .toSet();
  if (from == null || to == null || days.isEmpty) return null;

  var day = DateTime.parse(from.compareTo(today) > 0 ? from : today);
  // Hai tuần là đủ để gặp mọi thứ trong tuần, kể cả khi hôm nay đã qua giờ.
  for (var step = 0; step < 14; step++) {
    final date = _isoDate(day);
    if (date.compareTo(to) > 0) break;
    if (days.contains(day.weekday) && stillAhead(date)) return date;
    day = DateTime(day.year, day.month, day.day + 1);
  }
  return null;
}

String _pad(int value) => value.toString().padLeft(2, '0');

String _isoDate(DateTime day) =>
    '${day.year}-${_pad(day.month)}-${_pad(day.day)}';

String? _datePart(String? value) {
  final match = RegExp(r'^\d{4}-\d{2}-\d{2}').firstMatch(value ?? '');
  final date = match?.group(0);
  // API trả 0001-01-01 khi không có ngày.
  return date == null || date.startsWith('0001-') ? null : date;
}
