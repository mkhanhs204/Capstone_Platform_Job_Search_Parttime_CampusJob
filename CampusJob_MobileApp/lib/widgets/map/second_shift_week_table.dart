import 'package:flutter/material.dart';
import '../../models/journey_route_models.dart';
import '../../providers/second_shift_controller.dart';

const Map<String, (String, Color)> _verdicts = {
  'OK': ('Kịp', Color(0xFF047857)),
  'POSSIBLE': ('Có thể kịp', Color(0xFF047857)),
  'FAIL': ('Không kịp', Color(0xFFB91C1C)),
  'UNKNOWN': ('Chưa kiểm tra được', Color(0xFFB45309)),
};

({String travel, String slack}) _checkedCells(WeeklyCheckDayDto day) {
  final legs = day.legs.where((leg) => leg.kind != 'AFTER_SHIFT').toList();
  final travel =
      legs.fold<int>(0, (sum, leg) => sum + (leg.durationMin ?? 0));
  final slacks = [
    for (final leg in legs)
      if (leg.slackMin != null) leg.slackMin!,
  ];
  final ample =
      legs.isNotEmpty && legs.every((leg) => leg.status == 'AMPLE');
  return (
    travel: legs.isEmpty ? '—' : '$travel phút',
    slack: ample
        ? 'Dư trên 60 phút'
        : slacks.isEmpty
            ? '—'
            : '${slacks.reduce((a, b) => a < b ? a : b)} phút',
  );
}

/// Bảng cả tuần cho ca 2 của việc hằng tuần.
class SecondShiftWeekTable extends StatelessWidget {
  const SecondShiftWeekTable({
    super.key,
    required this.controller,
    required this.suggestion,
    required this.viewedDate,
  });

  final SecondShiftController controller;
  final SecondShiftSuggestionDto suggestion;

  /// Ngày đang xem, có sẵn số liệu từ danh sách gợi ý.
  final String viewedDate;

  @override
  Widget build(BuildContext context) {
    final result = controller.week;
    const header = TextStyle(fontSize: 11.5, color: Color(0xFF64748B));
    return Column(
      key: const Key('second-shift-week'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SizedBox(height: 8),
        Table(
          columnWidths: const {
            0: FlexColumnWidth(2),
            1: FlexColumnWidth(2),
            2: FlexColumnWidth(2.2),
            3: FlexColumnWidth(2.6),
          },
          children: [
            const TableRow(children: [
              Text('Thứ', style: header),
              Text('Đi', style: header),
              Text('Dư', style: header),
              Text('Kết quả', style: header),
            ]),
            for (final day in suggestion.days) _row(day, result),
          ],
        ),
        if (result != null)
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: Text(result.overallText,
                style: const TextStyle(
                    fontWeight: FontWeight.w800, color: Color(0xFF0F172A))),
          ),
        if (controller.weekError != null)
          Text(controller.weekError!,
              style: const TextStyle(
                  fontWeight: FontWeight.w600, color: Color(0xFFB91C1C))),
        if (result == null || result.overall == 'POSSIBLE')
          OutlinedButton(
            key: const Key('second-shift-week-check'),
            onPressed: controller.weekLoading ? null : controller.checkWeek,
            child: Text(controller.weekLoading
                ? 'Đang kiểm tra…'
                : result != null
                    ? 'Kiểm tra lại'
                    : 'Kiểm tra cả tuần'),
          ),
      ],
    );
  }

  TableRow _row(PairDayDto day, WeeklyCheckResponse? result) {
    final checked = result?.days
        .where((item) => item.isoDay == day.isoDay)
        .firstOrNull;
    final viewed = day.sampleDate == viewedDate;
    final cells = !day.hasFirstShift
        ? (travel: '—', slack: '—')
        : checked != null
            ? _checkedCells(checked)
            : viewed
                ? (
                    travel: '${suggestion.travelMin} phút',
                    slack: '${suggestion.slackMin} phút'
                  )
                : (travel: '—', slack: '—');
    final verdict = !day.hasFirstShift
        ? ('Chỉ có ca 2', const Color(0xFF64748B))
        : checked != null
            ? _verdicts[checked.verdict] ?? _verdicts['UNKNOWN']!
            : viewed
                ? _verdicts['POSSIBLE']!
                : ('—', const Color(0xFF94A3B8));
    Widget cell(String text, [TextStyle? style]) => Padding(
          padding: const EdgeInsets.symmetric(vertical: 3),
          child: Text(text, style: style ?? const TextStyle(fontSize: 12)),
        );
    return TableRow(
      key: ValueKey('second-shift-week-day-${day.isoDay}'),
      children: [
        cell(day.dayLabel,
            const TextStyle(fontSize: 12, fontWeight: FontWeight.w800)),
        cell(cells.travel),
        cell(cells.slack),
        cell(
            verdict.$1,
            TextStyle(
                fontSize: 12,
                fontWeight: FontWeight.w700,
                color: verdict.$2)),
      ],
    );
  }
}
