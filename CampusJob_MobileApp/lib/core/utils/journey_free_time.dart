import '../../models/schedule_model.dart';

/// Kết quả đọc thời khóa biểu cho một ca: gợi ý giờ đi, đang bận lúc vào ca, hoặc không có gì.
sealed class FreeTime {
  const FreeTime();
}

class FreeTimeSuggest extends FreeTime {
  final String time;
  const FreeTimeSuggest(this.time);
}

class FreeTimeConflict extends FreeTime {
  final String from;
  final String to;
  const FreeTimeConflict(this.from, this.to);
}

class FreeTimeNone extends FreeTime {
  const FreeTimeNone();
}

const List<String> _dayNames = [
  'MONDAY',
  'TUESDAY',
  'WEDNESDAY',
  'THURSDAY',
  'FRIDAY',
  'SATURDAY',
  'SUNDAY',
];

String _hhmm(String value) => value.length >= 5 ? value.substring(0, 5) : value;

/// Chỉ đọc thời khóa biểu để biết trước ca này bạn bận đến mấy giờ.
FreeTime suggestFreeTime(
  JobSeekerScheduleOverviewDto schedule,
  String workDate,
  String shiftStart,
) {
  final date = DateTime.tryParse('${workDate}T00:00:00Z');
  if (date == null) return const FreeTimeNone();
  final dayName = _dayNames[date.weekday - 1];
  final busy = <(String, String)>[
    for (final day in schedule.weeklySchedule)
      if (day.dayOfWeek.toUpperCase() == dayName)
        for (final slot in day.busySlots)
          (_hhmm(slot.startTime), _hhmm(slot.endTime)),
    for (final item in schedule.specificBusyDates)
      if (item.busyDate.startsWith(workDate))
        (_hhmm(item.startTime), _hhmm(item.endTime)),
  ]..sort((a, b) => a.$1.compareTo(b.$1));

  // Gộp các khoảng chồng hoặc nối tiếp nhau thành một khoảng bận liền.
  final merged = <(String, String)>[];
  for (final item in busy) {
    if (merged.isNotEmpty && item.$1.compareTo(merged.last.$2) <= 0) {
      if (item.$2.compareTo(merged.last.$2) > 0) {
        merged.last = (merged.last.$1, item.$2);
      }
    } else {
      merged.add(item);
    }
  }

  final start = _hhmm(shiftStart);
  String? freeFrom;
  for (final (from, to) in merged) {
    if (from.compareTo(start) <= 0 && start.compareTo(to) < 0) {
      return FreeTimeConflict(from, to);
    }
    if (to.compareTo(start) <= 0) freeFrom = to;
  }
  return freeFrom == null ? const FreeTimeNone() : FreeTimeSuggest(freeFrom);
}
