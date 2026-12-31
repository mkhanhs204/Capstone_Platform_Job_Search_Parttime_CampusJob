/// Giờ "về trước" từ 00:00 đến hết 06:00 được hiểu là rạng sáng hôm sau ngày làm.
const String _lastEarlyMorning = '06:00';
const List<String> _weekdays = [
  'thứ Hai',
  'thứ Ba',
  'thứ Tư',
  'thứ Năm',
  'thứ Sáu',
  'thứ Bảy',
  'Chủ nhật',
];

String _two(int value) => value.toString().padLeft(2, '0');

/// "HH:mm" → "YYYY-MM-DDTHH:mm" theo ngày làm; chưa chọn giờ thì null.
String? resolveHomeBy(String workDate, String? homeBy) {
  if (!RegExp(r'^\d{4}-\d{2}-\d{2}$').hasMatch(workDate) ||
      !RegExp(r'^([01]\d|2[0-3]):[0-5]\d$').hasMatch(homeBy ?? '')) {
    return null;
  }
  // Cộng ngày theo UTC để không phụ thuộc múi giờ của máy người dùng.
  var date = DateTime.parse('${workDate}T00:00:00Z');
  if (homeBy!.compareTo(_lastEarlyMorning) <= 0) {
    date = date.add(const Duration(days: 1));
  }
  return '${date.year}-${_two(date.month)}-${_two(date.day)}T$homeBy';
}

/// "2026-12-30T01:00" → "trước 01:00 thứ Tư 30/12".
String describeHomeBy(String resolved) {
  final parts = resolved.split('T');
  final date = DateTime.parse('${parts[0]}T00:00:00Z');
  return 'trước ${parts[1].substring(0, 5)} ${_weekdays[date.weekday - 1]} '
      '${_two(date.day)}/${_two(date.month)}';
}
