import 'package:flutter_test/flutter_test.dart';
import 'package:campusjob_mobileapp/core/utils/weekly_schedule_helper.dart';
import 'package:campusjob_mobileapp/models/schedule_model.dart';

List<TimeSlotItemDto> _build24Slots() {
  return List.generate(24, (h) {
    final start = '${h.toString().padLeft(2, '0')}:00:00';
    final end = h == 23
        ? '24:00:00'
        : '${(h + 1).toString().padLeft(2, '0')}:00:00';
    return TimeSlotItemDto(
      timeSlotId: h + 1,
      startTime: start,
      endTime: end,
    );
  });
}

void main() {
  group('WeeklyScheduleHelper overnight day-boundary alignment', () {
    test('Friday 22:00-06:00 maps 22..23 to FRIDAY and 00..05 to SATURDAY', () {
      final pairs = WeeklyScheduleHelper.expandIntervalToDayHours(
        ['FRIDAY'],
        22,
        6,
      );

      expect(pairs, [
        ('FRIDAY', 22),
        ('FRIDAY', 23),
        ('SATURDAY', 0),
        ('SATURDAY', 1),
        ('SATURDAY', 2),
        ('SATURDAY', 3),
        ('SATURDAY', 4),
        ('SATURDAY', 5),
      ]);
    });

    test('Sunday 22:00-06:00 wraps early morning cleanly into MONDAY', () {
      final pairs = WeeklyScheduleHelper.expandIntervalToDayHours(
        ['SUNDAY'],
        22,
        6,
      );

      expect(pairs.first, ('SUNDAY', 22));
      expect(pairs[2], ('MONDAY', 0));
      expect(pairs.last, ('MONDAY', 5));
      expect(pairs.length, 8);
    });

    test('buildAvailableRanges renders Friday overnight chip once with exact daySlotPairs and zero double counting', () {
      final slots = _build24Slots();
      final busy = <String, Set<int>>{
        for (final d in WeeklyScheduleHelper.dayKeys)
          d: {for (final s in slots) s.timeSlotId},
      };

      // Open Friday night (22..06) and Saturday afternoon (12..17)
      for (final p in WeeklyScheduleHelper.expandIntervalToDayHours(['FRIDAY'], 22, 6)) {
        busy[p.$1]!.remove(p.$2 + 1);
      }
      for (final p in WeeklyScheduleHelper.expandIntervalToDayHours(['SATURDAY'], 12, 17)) {
        busy[p.$1]!.remove(p.$2 + 1);
      }

      bool isBusy(String day, int slotId) => busy[day]?.contains(slotId) ?? true;

      final fridayRanges = WeeklyScheduleHelper.buildAvailableRanges('FRIDAY', slots, isBusy);
      final saturdayRanges = WeeklyScheduleHelper.buildAvailableRanges('SATURDAY', slots, isBusy);

      expect(fridayRanges.length, 1);
      expect(fridayRanges.first.label, '22:00–06:00');
      expect(fridayRanges.first.isOvernight, isTrue);
      expect(fridayRanges.first.durationHours, 8);
      expect(fridayRanges.first.daySlotPairs.where((p) => p.$1 == 'FRIDAY').length, 2);
      expect(fridayRanges.first.daySlotPairs.where((p) => p.$1 == 'SATURDAY').length, 6);

      expect(saturdayRanges.length, 1);
      expect(saturdayRanges.first.label, '12:00–17:00');
      expect(saturdayRanges.first.isOvernight, isFalse);
      expect(saturdayRanges.first.durationHours, 5);

      final totalHours = WeeklyScheduleHelper.dayKeys.fold<int>(
        0,
        (sum, d) =>
            sum +
            WeeklyScheduleHelper.buildAvailableRanges(d, slots, isBusy)
                .fold<int>(0, (acc, r) => acc + r.durationHours),
      );
      expect(totalHours, 13);
    });
  });
}
