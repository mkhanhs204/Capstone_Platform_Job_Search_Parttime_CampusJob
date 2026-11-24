import '../../models/schedule_model.dart';

class WeeklyAvailRange {
  final int startHour;
  final int endHour;
  final String label;
  final bool isOvernight;
  final List<(String dayKey, int slotId)> daySlotPairs;

  const WeeklyAvailRange({
    required this.startHour,
    required this.endHour,
    required this.label,
    required this.isOvernight,
    required this.daySlotPairs,
  });

  int get durationHours => daySlotPairs.length;
}

/// Pure helper đồng bộ 100% logic ca qua đêm với Web scheduleMapper.ts & Backend MatchingCoordinator.
class WeeklyScheduleHelper {
  static const List<String> dayKeys = [
    'MONDAY',
    'TUESDAY',
    'WEDNESDAY',
    'THURSDAY',
    'FRIDAY',
    'SATURDAY',
    'SUNDAY',
  ];

  static String nextDay(String dayKey) {
    final idx = dayKeys.indexOf(dayKey);
    if (idx < 0) return dayKey;
    return dayKeys[(idx + 1) % dayKeys.length];
  }

  static String prevDay(String dayKey) {
    final idx = dayKeys.indexOf(dayKey);
    if (idx < 0) return dayKey;
    return dayKeys[(idx - 1 + dayKeys.length) % dayKeys.length];
  }

  static int parseStartHour(TimeSlotItemDto slot) {
    final parts = slot.startTime.split(':');
    return int.tryParse(parts.first) ?? 0;
  }

  static Map<int, TimeSlotItemDto> slotByHour(List<TimeSlotItemDto> slots) {
    final map = <int, TimeSlotItemDto>{};
    for (final s in slots) {
      final h = parseStartHour(s);
      if (h >= 0 && h < 24) {
        map.putIfAbsent(h, () => s);
      }
    }
    return map;
  }

  /// Tách khoảng [startHour, endHour) thành các cặp (dayKey, hour):
  /// - Ca ngày (startHour < endHour): giữ nguyên dayKey.
  /// - Ca qua đêm (startHour > endHour, vd FRIDAY 22:00–06:00):
  ///   [startHour..23] thuộc FRIDAY và [0..endHour-1] thuộc SATURDAY (nextDay).
  static List<(String dayKey, int hour)> expandIntervalToDayHours(
    Iterable<String> targetDays,
    int startHour,
    int endHour,
  ) {
    final result = <(String, int)>[];
    final seen = <String>{};
    if (startHour == endHour) return result;

    void addPair(String d, int h) {
      if (h >= 0 && h < 24) {
        final key = '$d:$h';
        if (seen.add(key)) {
          result.add((d, h));
        }
      }
    }

    for (final day in targetDays) {
      if (startHour < endHour) {
        for (int h = startHour; h < endHour; h++) {
          addPair(day, h);
        }
      } else {
        final next = nextDay(day);
        for (int h = startHour; h < 24; h++) {
          addPair(day, h);
        }
        for (int h = 0; h < endHour; h++) {
          addPair(next, h);
        }
      }
    }
    return result;
  }

  static bool _isAvailable(
    String dayKey,
    int hour,
    Map<int, TimeSlotItemDto> byHour,
    bool Function(String dayKey, int slotId) isSlotBusy,
  ) {
    final slot = byHour[hour];
    if (slot == null) return false;
    return !isSlotBusy(dayKey, slot.timeSlotId);
  }

  static bool _isFullDayAvailable(
    String dayKey,
    Map<int, TimeSlotItemDto> byHour,
    bool Function(String dayKey, int slotId) isSlotBusy,
  ) {
    if (byHour.length < 24) return false;
    for (int h = 0; h < 24; h++) {
      if (!_isAvailable(dayKey, h, byHour, isSlotBusy)) return false;
    }
    return true;
  }

  static String _fmtHour(int h) => '${h.toString().padLeft(2, '0')}:00';

  /// Ghép các slot rảnh thành danh sách khoảng hiển thị trên từng dòng thứ.
  /// Đảm bảo mỗi ô giờ rảnh trong 168 giờ/tuần thuộc về ĐÚNG 1 chip (không mất giờ, không trùng chip).
  static List<WeeklyAvailRange> buildAvailableRanges(
    String dayKey,
    List<TimeSlotItemDto> slots,
    bool Function(String dayKey, int slotId) isSlotBusy,
  ) {
    final byHour = slotByHour(slots);
    if (byHour.isEmpty) return const [];

    if (_isFullDayAvailable(dayKey, byHour, isSlotBusy)) {
      return [
        WeeklyAvailRange(
          startHour: 0,
          endHour: 24,
          label: 'Nhận việc trọn ngày 24/24',
          isOvernight: false,
          daySlotPairs: [
            for (int h = 0; h < 24; h++) (dayKey, byHour[h]!.timeSlotId),
          ],
        ),
      ];
    }

    final prev = prevDay(dayKey);
    final next = nextDay(dayKey);
    final prevOwnsLeadingMorning =
        !_isFullDayAvailable(prev, byHour, isSlotBusy) &&
        _isAvailable(prev, 23, byHour, isSlotBusy);

    int skipUntil = 0;
    if (prevOwnsLeadingMorning) {
      while (skipUntil < 6 && _isAvailable(dayKey, skipUntil, byHour, isSlotBusy)) {
        skipUntil++;
      }
    }

    final ranges = <WeeklyAvailRange>[];
    int? runStart;
    var pairs = <(String, int)>[];

    for (int h = skipUntil; h < 24; h++) {
      if (_isAvailable(dayKey, h, byHour, isSlotBusy)) {
        runStart ??= h;
        pairs.add((dayKey, byHour[h]!.timeSlotId));
      } else if (runStart != null) {
        ranges.add(WeeklyAvailRange(
          startHour: runStart,
          endHour: h,
          label: '${_fmtHour(runStart)}–${_fmtHour(h)}',
          isOvernight: false,
          daySlotPairs: pairs,
        ));
        runStart = null;
        pairs = [];
      }
    }

    if (runStart != null) {
      int carry = 0;
      if (!_isFullDayAvailable(next, byHour, isSlotBusy)) {
        while (carry < 6 && _isAvailable(next, carry, byHour, isSlotBusy)) {
          pairs.add((next, byHour[carry]!.timeSlotId));
          carry++;
        }
      }

      if (carry > 0) {
        ranges.add(WeeklyAvailRange(
          startHour: runStart,
          endHour: carry,
          label: '${_fmtHour(runStart)}–${_fmtHour(carry)}',
          isOvernight: true,
          daySlotPairs: pairs,
        ));
      } else {
        ranges.add(WeeklyAvailRange(
          startHour: runStart,
          endHour: 24,
          label: '${_fmtHour(runStart)}–24:00',
          isOvernight: false,
          daySlotPairs: pairs,
        ));
      }
    }

    return ranges;
  }
}
