/// Câu chữ về cam kết của việc hằng tuần, giống web.
library;

const List<String> _shortDays = ['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'];

String durationText(int minutes) {
  final hours = minutes ~/ 60;
  final rest = minutes % 60;
  return [
    if (hours > 0) '$hours giờ',
    if (rest > 0 || hours == 0) '$rest phút',
  ].join(' ');
}

String dayListText(Iterable<int> isoDays) => [
      for (final day in isoDays)
        if (day >= 1 && day <= 7) _shortDays[day - 1],
    ].join(', ');

/// "2027-03-31" → "31/03/2027".
String longDateText(String isoDate) {
  final parts = isoDate.split('T').first.split('-');
  return parts.length == 3 ? '${parts[2]}/${parts[1]}/${parts[0]}' : isoDate;
}

/// Câu cam kết của lời mời việc hằng tuần; null khi không đủ dữ liệu.
String? offerCommitmentText({
  required String? daysOfWeek,
  required String? endDate,
  required String startTime,
  required String endTime,
}) {
  // Chuỗi ngày có dạng "1,3,5" hoặc "[1,3,5]"; 0 và 7 đều là Chủ nhật.
  final days = {
    for (final match in RegExp(r'\d+').allMatches(daysOfWeek ?? ''))
      int.parse(match.group(0)!) == 0 ? 7 : int.parse(match.group(0)!),
  }.where((day) => day >= 1 && day <= 7).toList()
    ..sort();
  if (days.isEmpty || endDate == null || endDate.length < 10) return null;

  int? minutesOfDay(String value) {
    final parts = value.split(':');
    final hours = parts.length < 2 ? null : int.tryParse(parts[0]);
    final minutes = parts.length < 2 ? null : int.tryParse(parts[1]);
    return hours == null || minutes == null ? null : hours * 60 + minutes;
  }

  final start = minutesOfDay(startTime);
  final end = minutesOfDay(endTime);
  // Ca qua đêm kết thúc vào hôm sau.
  final weekly = start == null || end == null
      ? 0
      : ((end - start + 24 * 60) % (24 * 60)) * days.length;
  final total = weekly > 0
      ? ', tổng ${weekly % 60 > 0 ? '${weekly ~/ 60} giờ ${weekly % 60} phút' : '${weekly ~/ 60} giờ'} mỗi tuần'
      : '';
  return 'Bạn sẽ làm ${dayListText(days)} đến hết ${longDateText(endDate)}$total.';
}
