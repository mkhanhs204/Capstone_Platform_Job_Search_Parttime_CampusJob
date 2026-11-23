import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/application_model.dart';
import '../../models/schedule_model.dart';
import '../../providers/application_provider.dart';
import '../../providers/schedule_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/empty_state.dart';
import '../applications/application_detail_screen.dart';
import 'busy_dates_screen.dart';
import 'preferences_screen.dart';

class WeeklyScheduleScreen extends StatefulWidget {
  const WeeklyScheduleScreen({super.key});

  @override
  State<WeeklyScheduleScreen> createState() => _WeeklyScheduleScreenState();
}

class _WeeklyScheduleScreenState extends State<WeeklyScheduleScreen> {
  int _calendarDays = 14;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<ScheduleProvider>().fetchMySchedule();
      context.read<ApplicationProvider>().fetchConfirmedApplications();
    });
  }

  void _saveSchedule() async {
    final scheduleProvider = context.read<ScheduleProvider>();
    final success = await scheduleProvider.saveWeeklySchedule();

    if (!mounted) return;

    if (success) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Đã cập nhật thời khóa biểu rảnh hàng tuần thành công!'),
          backgroundColor: AppColors.success,
        ),
      );
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(scheduleProvider.errorMessage ?? 'Cập nhật thất bại'),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  static const _cycleHours = [
    6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23,
    0, 1, 2, 3, 4, 5,
  ];

  static const _dayOrder = [
    ('MONDAY', 'Thứ Hai', 'T2', 1),
    ('TUESDAY', 'Thứ Ba', 'T3', 2),
    ('WEDNESDAY', 'Thứ Tư', 'T4', 3),
    ('THURSDAY', 'Thứ Năm', 'T5', 4),
    ('FRIDAY', 'Thứ Sáu', 'T6', 5),
    ('SATURDAY', 'Thứ Bảy', 'T7', 6),
    ('SUNDAY', 'Chủ Nhật', 'CN', 7),
  ];

  int _parseStartHour(TimeSlotItemDto slot) {
    final parts = slot.startTime.split(':');
    return int.tryParse(parts.first) ?? 0;
  }

  List<TimeSlotItemDto> _sortedHourlySlots(List<TimeSlotItemDto> raw) {
    final byHour = <int, TimeSlotItemDto>{};
    for (final s in raw) {
      final h = _parseStartHour(s);
      if (h >= 0 && h < 24) {
        byHour.putIfAbsent(h, () => s);
      }
    }
    final list = byHour.entries.toList()..sort((a, b) => a.key.compareTo(b.key));
    return list.map((e) => e.value).toList();
  }

  /// Ghép các khung giờ nhận việc theo chu kỳ 24h (06:00 → 23:00 → 00:00 → 05:00)
  /// đồng bộ với Web scheduleMapper.ts để ca qua đêm (22:00–06:00) hiển thị thành 1 chip duy nhất.
  List<_AvailRange> _buildAvailableRanges(
    String dayKey,
    List<TimeSlotItemDto> slots,
    ScheduleProvider provider,
  ) {
    final availHours = <int, TimeSlotItemDto>{};
    for (final s in slots) {
      if (!provider.isSlotBusy(dayKey, s.timeSlotId)) {
        availHours[_parseStartHour(s)] = s;
      }
    }
    if (availHours.isEmpty) return const [];
    if (availHours.length >= 24) {
      return [
        _AvailRange(
          startHour: 0,
          endHour: 24,
          label: 'Nhận việc trọn ngày 24/24',
          isOvernight: false,
          slotIds: availHours.values.map((e) => e.timeSlotId).toList(),
        ),
      ];
    }

    final ranges = <_AvailRange>[];
    int? runStartIdx;
    var ids = <int>[];

    for (int i = 0; i < _cycleHours.length; i++) {
      final h = _cycleHours[i];
      final slot = availHours[h];
      if (slot != null) {
        runStartIdx ??= i;
        ids.add(slot.timeSlotId);
      } else if (runStartIdx != null) {
        ranges.add(_makeCycleRange(runStartIdx, i - 1, ids));
        runStartIdx = null;
        ids = [];
      }
    }
    if (runStartIdx != null) {
      ranges.add(_makeCycleRange(runStartIdx, _cycleHours.length - 1, ids));
    }
    return ranges;
  }

  _AvailRange _makeCycleRange(int startIdx, int endIdx, List<int> ids) {
    final startH = _cycleHours[startIdx];
    final lastH = _cycleHours[endIdx];
    final endH = (lastH + 1) % 24;
    final crossesMidnight = startIdx < 18 && endIdx >= 18;
    final endsAtMidnight = lastH == 23;
    final sStr = '${startH.toString().padLeft(2, '0')}:00';
    final eStr = endsAtMidnight
        ? '24:00'
        : '${endH.toString().padLeft(2, '0')}:00';
    return _AvailRange(
      startHour: startH,
      endHour: endsAtMidnight ? 24 : endH,
      label: '$sStr–$eStr',
      isOvernight: crossesMidnight,
      slotIds: ids,
    );
  }

  Set<int> _hoursForRange(int startHour, int endHour) {
    final targetHours = <int>{};
    if (startHour < endHour) {
      for (int h = startHour; h < endHour; h++) {
        targetHours.add(h);
      }
    } else if (startHour > endHour) {
      for (int h = startHour; h < 24; h++) {
        targetHours.add(h);
      }
      for (int h = 0; h < endHour; h++) {
        targetHours.add(h);
      }
    }
    return targetHours;
  }

  ({bool isFull, bool isPartial}) _shiftRangeState(
    String dayKey,
    List<TimeSlotItemDto> slots,
    ScheduleProvider provider,
    int startHour,
    int endHour,
  ) {
    final targetHours = _hoursForRange(startHour, endHour);
    int matched = 0;
    int avail = 0;
    for (final s in slots) {
      if (targetHours.contains(_parseStartHour(s))) {
        matched++;
        if (!provider.isSlotBusy(dayKey, s.timeSlotId)) {
          avail++;
        }
      }
    }
    if (matched == 0) return (isFull: false, isPartial: false);
    return (isFull: avail == matched, isPartial: avail > 0 && avail < matched);
  }

  void _applyHourRangeForDays(
    ScheduleProvider provider,
    List<TimeSlotItemDto> slots,
    Iterable<String> dayKeys,
    int startHour,
    int endHour, {
    bool makeAvailable = true,
    bool clearOthers = false,
  }) {
    final targetHours = <int>{};
    if (startHour < endHour) {
      for (int h = startHour; h < endHour; h++) {
        targetHours.add(h);
      }
    } else if (startHour > endHour) {
      // Overnight e.g. 22 -> 6
      for (int h = startHour; h < 24; h++) {
        targetHours.add(h);
      }
      for (int h = 0; h < endHour; h++) {
        targetHours.add(h);
      }
    }

    for (final day in dayKeys) {
      for (final s in slots) {
        final h = _parseStartHour(s);
        if (clearOthers) {
          provider.setSlotBusy(day, s.timeSlotId, !targetHours.contains(h),
              notify: false);
        } else if (targetHours.contains(h)) {
          provider.setSlotBusy(day, s.timeSlotId, !makeAvailable,
              notify: false);
        }
      }
    }
    provider.batchNotify();
  }

  void _applyTemplate(
    ScheduleProvider provider,
    List<TimeSlotItemDto> slots,
    String templateKey,
  ) {
    final allDays = _dayOrder.map((d) => d.$1).toList();
    final weekdays = _dayOrder.take(5).map((d) => d.$1).toList();

    // First mark all busy
    for (final d in allDays) {
      for (final s in slots) {
        provider.setSlotBusy(d, s.timeSlotId, true, notify: false);
      }
    }

    switch (templateKey) {
      case 'AFTERNOON_EVENING':
        _applyHourRangeForDays(provider, slots, weekdays, 12, 22);
        break;
      case 'MORNING_EVENING':
        _applyHourRangeForDays(provider, slots, weekdays, 6, 12);
        _applyHourRangeForDays(provider, slots, weekdays, 18, 22);
        break;
      case 'EVENING':
        _applyHourRangeForDays(provider, slots, weekdays, 18, 22);
        break;
      case 'NIGHT':
        _applyHourRangeForDays(provider, slots, weekdays, 22, 6);
        break;
      case 'ALL_WEEK':
        _applyHourRangeForDays(provider, slots, allDays, 0, 24);
        break;
      case 'CLEAR':
        provider.batchNotify();
        break;
    }
  }

  void _openAddScheduleModal(
    BuildContext context,
    ScheduleProvider provider,
    List<TimeSlotItemDto> slots,
  ) {
    final selectedDays = <String>{'MONDAY', 'TUESDAY', 'WEDNESDAY', 'THURSDAY', 'FRIDAY'};
    int step = 1;
    int startHour = 18;
    int endHour = 22;

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
      ),
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setModalState) => Padding(
          padding: EdgeInsets.fromLTRB(
              18, 16, 18, MediaQuery.of(ctx).viewInsets.bottom + 20),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  Text(
                    step == 1
                        ? 'Bước 1/2: Chọn ngày trong tuần'
                        : 'Bước 2/2: Chọn khung giờ nhận việc',
                    style: const TextStyle(
                      fontWeight: FontWeight.w800,
                      fontSize: 16,
                      color: AppColors.navy,
                    ),
                  ),
                  IconButton(
                    icon: const Icon(Icons.close),
                    onPressed: () => Navigator.pop(ctx),
                  ),
                ],
              ),
              const SizedBox(height: 10),
              if (step == 1) ...[
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: [
                    for (final d in _dayOrder)
                      FilterChip(
                        label: Text(d.$2),
                        selected: selectedDays.contains(d.$1),
                        onSelected: (v) {
                          setModalState(() {
                            if (v) {
                              selectedDays.add(d.$1);
                            } else {
                              selectedDays.remove(d.$1);
                            }
                          });
                        },
                      ),
                  ],
                ),
                const SizedBox(height: 12),
                Wrap(
                  spacing: 8,
                  children: [
                    ActionChip(
                      label: const Text('T2–T6'),
                      onPressed: () => setModalState(() {
                        selectedDays
                          ..clear()
                          ..addAll(_dayOrder.take(5).map((e) => e.$1));
                      }),
                    ),
                    ActionChip(
                      label: const Text('Cuối tuần'),
                      onPressed: () => setModalState(() {
                        selectedDays
                          ..clear()
                          ..addAll(['SATURDAY', 'SUNDAY']);
                      }),
                    ),
                    ActionChip(
                      label: const Text('Cả tuần'),
                      onPressed: () => setModalState(() {
                        selectedDays
                          ..clear()
                          ..addAll(_dayOrder.map((e) => e.$1));
                      }),
                    ),
                  ],
                ),
                const SizedBox(height: 16),
                ElevatedButton(
                  onPressed: selectedDays.isEmpty
                      ? null
                      : () => setModalState(() => step = 2),
                  child: const Text('Tiếp tục'),
                ),
              ] else ...[
                const Text(
                  'Chọn nhanh buổi:',
                  style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13),
                ),
                const SizedBox(height: 8),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: [
                    ActionChip(
                      label: const Text('Sáng (06:00–12:00)'),
                      onPressed: () => setModalState(() {
                        startHour = 6;
                        endHour = 12;
                      }),
                    ),
                    ActionChip(
                      label: const Text('Chiều (12:00–18:00)'),
                      onPressed: () => setModalState(() {
                        startHour = 12;
                        endHour = 18;
                      }),
                    ),
                    ActionChip(
                      label: const Text('Tối (18:00–22:00)'),
                      onPressed: () => setModalState(() {
                        startHour = 18;
                        endHour = 22;
                      }),
                    ),
                    ActionChip(
                      label: const Text('🌙 Ca Đêm (22:00–06:00)'),
                      onPressed: () => setModalState(() {
                        startHour = 22;
                        endHour = 6;
                      }),
                    ),
                  ],
                ),
                const SizedBox(height: 14),
                Row(
                  children: [
                    Expanded(
                      child: DropdownButtonFormField<int>(
                        key: ValueKey('start-$startHour'),
                        initialValue: startHour,
                        decoration: const InputDecoration(labelText: 'Từ giờ'),
                        items: [
                          for (int h = 0; h < 24; h++)
                            DropdownMenuItem(
                              value: h,
                              child: Text('${h.toString().padLeft(2, '0')}:00'),
                            ),
                        ],
                        onChanged: (v) {
                          if (v != null) setModalState(() => startHour = v);
                        },
                      ),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: DropdownButtonFormField<int>(
                        key: ValueKey('end-$endHour'),
                        initialValue: endHour,
                        decoration: const InputDecoration(labelText: 'Đến giờ'),
                        items: [
                          for (int h = 1; h <= 24; h++)
                            DropdownMenuItem(
                              value: h,
                              child: Text('${h.toString().padLeft(2, '0')}:00'),
                            ),
                        ],
                        onChanged: (v) {
                          if (v != null) setModalState(() => endHour = v);
                        },
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                if (startHour == endHour)
                  const Text(
                    'Giờ bắt đầu và giờ kết thúc không được trùng nhau.',
                    style: TextStyle(
                      fontSize: 12,
                      color: AppColors.error,
                      fontWeight: FontWeight.w600,
                    ),
                  )
                else if (startHour > endHour)
                  Container(
                    padding: const EdgeInsets.symmetric(
                        horizontal: 10, vertical: 8),
                    decoration: BoxDecoration(
                      color: const Color(0xFFEDE9FE),
                      borderRadius: BorderRadius.circular(10),
                    ),
                    child: Text(
                      '🌙 Ca qua đêm (+1 ngày): ${startHour.toString().padLeft(2, '0')}:00 → ${endHour.toString().padLeft(2, '0')}:00 hôm sau (${(24 - startHour) + endHour}h)',
                      style: const TextStyle(
                        fontSize: 12,
                        fontWeight: FontWeight.w700,
                        color: Color(0xFF6D28D9),
                      ),
                    ),
                  )
                else
                  Text(
                    'Thời lượng: ${endHour - startHour} giờ (${startHour.toString().padLeft(2, '0')}:00 – ${endHour.toString().padLeft(2, '0')}:00)',
                    style: const TextStyle(
                      fontSize: 12,
                      color: AppColors.textSecondary,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                const SizedBox(height: 14),
                Row(
                  children: [
                    OutlinedButton(
                      onPressed: () => setModalState(() => step = 1),
                      child: const Text('Quay lại'),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: ElevatedButton(
                        onPressed: startHour == endHour
                            ? null
                            : () {
                                _applyHourRangeForDays(
                                  provider,
                                  slots,
                                  selectedDays,
                                  startHour,
                                  endHour,
                                  makeAvailable: true,
                                );
                                Navigator.pop(ctx);
                              },
                        child: const Text('Áp dụng khung giờ'),
                      ),
                    ),
                  ],
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }

  int? _parseSingleDayToken(dynamic token) {
    if (token is num) {
      final n = token.toInt();
      return (n >= 1 && n <= 7) ? n : null;
    }
    final s = token.toString().trim().toUpperCase();
    final asInt = int.tryParse(s);
    if (asInt != null && asInt >= 1 && asInt <= 7) return asInt;
    switch (s) {
      case 'MONDAY':
      case 'MON':
      case 'T2':
        return 1;
      case 'TUESDAY':
      case 'TUE':
      case 'T3':
        return 2;
      case 'WEDNESDAY':
      case 'WED':
      case 'T4':
        return 3;
      case 'THURSDAY':
      case 'THU':
      case 'T5':
        return 4;
      case 'FRIDAY':
      case 'FRI':
      case 'T6':
        return 5;
      case 'SATURDAY':
      case 'SAT':
      case 'T7':
        return 6;
      case 'SUNDAY':
      case 'SUN':
      case 'CN':
        return 7;
      default:
        return null;
    }
  }

  List<int> _parseDaysOfWeek(String? raw) {
    if (raw == null || raw.trim().isEmpty) return const [];
    final trimmed = raw.trim();
    if (trimmed.startsWith('[')) {
      try {
        final decoded = jsonDecode(trimmed);
        if (decoded is List) {
          return decoded
              .map(_parseSingleDayToken)
              .whereType<int>()
              .toList();
        }
      } catch (_) {}
    }
    return trimmed
        .split(RegExp(r'[,;\s]+'))
        .map(_parseSingleDayToken)
        .whereType<int>()
        .toList();
  }

  DateTime? _parseDateOnly(String? raw) {
    if (raw == null || raw.trim().isEmpty) return null;
    final clean = raw.trim().split('T').first;
    return DateTime.tryParse(clean);
  }

  DateTime? _parseUtcTimestamp(String? raw) {
    if (raw == null || raw.trim().isEmpty) return null;
    final trimmed = raw.trim();
    final hasTz = trimmed.endsWith('Z') ||
        RegExp(r'[+-]\d{2}:?\d{2}$').hasMatch(trimmed);
    return DateTime.tryParse(hasTz ? trimmed : '${trimmed}Z');
  }

  bool _isOvernightShift(String? start, String? end) {
    if (start == null || end == null) return false;
    final s = DateFormatter.formatTime(start);
    final e = DateFormatter.formatTime(end);
    if (s.isEmpty || e.isEmpty) return false;
    return e.compareTo(s) <= 0;
  }

  List<_WorkOccurrence> _buildWorkOccurrences(
    List<ApplicationSummaryDto> applications,
  ) {
    final confirmed =
        applications.where((a) => a.status.toUpperCase() == 'CONFIRMED');
    final nowVn = DateTime.now().toUtc().add(const Duration(hours: 7));
    final startDay = DateTime(nowVn.year, nowVn.month, nowVn.day);
    final endDay = startDay.add(Duration(days: _calendarDays));
    final items = <_WorkOccurrence>[];

    for (final app in confirmed) {
      if (app.jobType == 3) {
        // ProjectDeadline: hiển thị vào ngày deadline theo giờ Việt Nam
        final dlRaw = _parseUtcTimestamp(app.deadline);
        if (dlRaw != null) {
          final dlVn = dlRaw.toUtc().add(const Duration(hours: 7));
          final dlDay = DateTime(dlVn.year, dlVn.month, dlVn.day);
          if (!dlDay.isBefore(startDay) && !dlDay.isAfter(endDay)) {
            items.add(_WorkOccurrence(
              date: dlDay,
              applicationId: app.id,
              jobTitle: app.jobTitle,
              companyName: app.companyName,
              timeLabel:
                  'Hạn bàn giao ${dlVn.hour.toString().padLeft(2, '0')}:${dlVn.minute.toString().padLeft(2, '0')}',
              badge: 'Dự án',
              isRemote: app.isRemote,
              isOvernight: false,
            ));
          }
        }
      } else if (app.jobType == 2) {
        // RecurringParttime: mở rộng từng ngày khớp DaysOfWeek trong [StartDate, EndDate]
        final days = _parseDaysOfWeek(app.recurringDaysOfWeek).toSet();
        if (days.isEmpty) continue;
        final rStart = _parseDateOnly(app.recurringStartDate) ?? startDay;
        final rEnd = _parseDateOnly(app.recurringEndDate) ?? endDay;
        var cursor = rStart.isAfter(startDay) ? rStart : startDay;
        final limit = rEnd.isBefore(endDay) ? rEnd : endDay;
        final overnight = _isOvernightShift(app.startTime, app.endTime);
        while (!cursor.isAfter(limit)) {
          // DateTime.weekday: 1=Mon .. 7=Sun (khớp DaysOfWeek 1..7)
          if (days.contains(cursor.weekday)) {
            items.add(_WorkOccurrence(
              date: cursor,
              applicationId: app.id,
              jobTitle: app.jobTitle,
              companyName: app.companyName,
              timeLabel:
                  DateFormatter.formatShiftDuration(app.startTime, app.endTime),
              badge: app.recurringShiftName ?? 'Định kỳ',
              isRemote: app.isRemote,
              isOvernight: overnight,
            ));
          }
          cursor = cursor.add(const Duration(days: 1));
        }
      } else {
        // SpecificShift
        final d = _parseDateOnly(app.workDate);
        if (d != null && !d.isBefore(startDay) && !d.isAfter(endDay)) {
          items.add(_WorkOccurrence(
            date: d,
            applicationId: app.id,
            jobTitle: app.jobTitle,
            companyName: app.companyName,
            timeLabel:
                DateFormatter.formatShiftDuration(app.startTime, app.endTime),
            badge: 'Ca làm',
            isRemote: app.isRemote,
            isOvernight: _isOvernightShift(app.startTime, app.endTime),
          ));
        }
      }
    }

    items.sort((a, b) => a.date.compareTo(b.date));
    return items;
  }

  @override
  Widget build(BuildContext context) {
    final scheduleProvider = context.watch<ScheduleProvider>();
    ApplicationProvider? appProvider;
    try {
      appProvider = context.watch<ApplicationProvider>();
    } catch (_) {
      appProvider = null;
    }

    final availableSlots =
        scheduleProvider.scheduleOverview?.availableGridSlots ?? const [];
    final occurrences =
        _buildWorkOccurrences(appProvider?.confirmedApplications ?? const []);

    return DefaultTabController(
      length: 2,
      child: Scaffold(
        appBar: AppBar(
          title: const Text('Lịch rảnh & Ca làm'),
          actions: [
            IconButton(
              icon: const Icon(Icons.event_busy_outlined),
              tooltip: 'Ngày bận đột xuất',
              onPressed: () {
                Navigator.push(
                  context,
                  MaterialPageRoute(builder: (_) => const BusyDatesScreen()),
                );
              },
            ),
            IconButton(
              icon: const Icon(Icons.tune),
              tooltip: 'Tiêu chí tìm việc',
              onPressed: () {
                Navigator.push(
                  context,
                  MaterialPageRoute(builder: (_) => const PreferencesScreen()),
                );
              },
            ),
          ],
          bottom: const TabBar(
            labelColor: AppColors.primary,
            unselectedLabelColor: AppColors.textSecondary,
            indicatorColor: AppColors.primary,
            tabs: [
              Tab(text: 'Lịch rảnh tuần'),
              Tab(text: 'Lịch làm việc'),
            ],
          ),
        ),
        body: TabBarView(
          children: [
            // Tab 1: Lịch nhận ca cố định hàng tuần (đồng bộ giao diện Web)
            scheduleProvider.isLoading && availableSlots.isEmpty
                ? const Center(child: CircularProgressIndicator())
                : availableSlots.isEmpty
                    ? Center(
                        child: Padding(
                          padding: const EdgeInsets.all(24),
                          child: Column(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              const Icon(Icons.error_outline_rounded,
                                  size: 48, color: AppColors.error),
                              const SizedBox(height: 12),
                              Text(
                                scheduleProvider.errorMessage ??
                                    'Chưa tải được dữ liệu khung giờ từ máy chủ.',
                                textAlign: TextAlign.center,
                                style: const TextStyle(
                                    color: AppColors.textSecondary),
                              ),
                              const SizedBox(height: 14),
                              ElevatedButton.icon(
                                onPressed: () =>
                                    scheduleProvider.fetchMySchedule(),
                                icon: const Icon(Icons.refresh_rounded),
                                label: const Text('Tải lại lịch rảnh'),
                              ),
                            ],
                          ),
                        ),
                      )
                    : Builder(builder: (context) {
                        final slots = _sortedHourlySlots(availableSlots);
                        int totalWeeklyHours = 0;
                        for (final d in _dayOrder) {
                          for (final s in slots) {
                            if (!scheduleProvider.isSlotBusy(
                                d.$1, s.timeSlotId)) {
                              totalWeeklyHours++;
                            }
                          }
                        }

                        return ResponsiveContainer(
                          maxWidth: 980,
                          child: Column(
                            children: [
                              Expanded(
                                child: RefreshIndicator(
                                  onRefresh: () =>
                                      scheduleProvider.fetchMySchedule(),
                                  child: ListView(
                                    physics:
                                        const AlwaysScrollableScrollPhysics(),
                                    padding: const EdgeInsets.fromLTRB(
                                        16, 12, 16, 12),
                                    children: [
                                // Summary + Add button
                                Row(
                                  mainAxisAlignment:
                                      MainAxisAlignment.spaceBetween,
                                  children: [
                                    Container(
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 10, vertical: 6),
                                      decoration: BoxDecoration(
                                        color: AppColors.mint,
                                        borderRadius: BorderRadius.circular(10),
                                      ),
                                      child: Text(
                                        '${totalWeeklyHours}h nhận việc / tuần',
                                        style: const TextStyle(
                                          color: AppColors.success,
                                          fontWeight: FontWeight.w800,
                                          fontSize: 12.5,
                                        ),
                                      ),
                                    ),
                                    FilledButton.icon(
                                      onPressed: () => _openAddScheduleModal(
                                        context,
                                        scheduleProvider,
                                        slots,
                                      ),
                                      icon: const Icon(Icons.add, size: 18),
                                      label: const Text('Thêm giờ nhận việc'),
                                    ),
                                  ],
                                ),
                                const SizedBox(height: 10),
                                // Quick Templates
                                SingleChildScrollView(
                                  scrollDirection: Axis.horizontal,
                                  child: Row(
                                    children: [
                                      for (final tpl in const [
                                        ('AFTERNOON_EVENING', 'Chiều & Tối T2–T6'),
                                        ('MORNING_EVENING', 'Sáng & Tối T2–T6'),
                                        ('EVENING', 'Ca tối T2–T6'),
                                        ('NIGHT', '🌙 Ca đêm T2–T6'),
                                        ('ALL_WEEK', 'Nhận cả tuần'),
                                        ('CLEAR', 'Xóa trống'),
                                      ])
                                        Padding(
                                          padding:
                                              const EdgeInsets.only(right: 6),
                                          child: ActionChip(
                                            label: Text(
                                              tpl.$2,
                                              style:
                                                  const TextStyle(fontSize: 12),
                                            ),
                                            onPressed: () => _applyTemplate(
                                              scheduleProvider,
                                              slots,
                                              tpl.$1,
                                            ),
                                          ),
                                        ),
                                    ],
                                  ),
                                ),
                                const SizedBox(height: 10),
                                // 7 Day Cards
                                for (final d in _dayOrder) ...[
                                  Builder(builder: (context) {
                                    final ranges = _buildAvailableRanges(
                                        d.$1, slots, scheduleProvider);
                                    int dayHours = 0;
                                    for (final s in slots) {
                                      if (!scheduleProvider.isSlotBusy(
                                          d.$1, s.timeSlotId)) {
                                        dayHours++;
                                      }
                                    }
                                    final lockedOnDay = occurrences
                                        .where((o) => o.date.weekday == d.$4)
                                        .toList();

                                    return Card(
                                      margin: const EdgeInsets.only(bottom: 10),
                                      child: Padding(
                                        padding: const EdgeInsets.all(12),
                                        child: Column(
                                          crossAxisAlignment:
                                              CrossAxisAlignment.start,
                                          children: [
                                            Row(
                                              mainAxisAlignment:
                                                  MainAxisAlignment
                                                      .spaceBetween,
                                              children: [
                                                Row(
                                                  children: [
                                                    CircleAvatar(
                                                      radius: 15,
                                                      backgroundColor:
                                                          dayHours > 0
                                                              ? AppColors.sky
                                                              : AppColors
                                                                  .divider,
                                                      child: Text(
                                                        d.$3,
                                                        style: TextStyle(
                                                          fontSize: 11.5,
                                                          fontWeight:
                                                              FontWeight.w800,
                                                          color: dayHours > 0
                                                              ? AppColors
                                                                  .primary
                                                              : AppColors
                                                                  .textSecondary,
                                                        ),
                                                      ),
                                                    ),
                                                    const SizedBox(width: 10),
                                                    Column(
                                                      crossAxisAlignment:
                                                          CrossAxisAlignment
                                                              .start,
                                                      children: [
                                                        Text(
                                                          d.$2,
                                                          style:
                                                              const TextStyle(
                                                            fontWeight:
                                                                FontWeight.w700,
                                                            color:
                                                                AppColors.navy,
                                                          ),
                                                        ),
                                                        Text(
                                                          dayHours > 0
                                                              ? 'Nhận việc: ${dayHours}h'
                                                              : 'Nghỉ cả ngày',
                                                          style: TextStyle(
                                                            fontSize: 11.5,
                                                            color: dayHours > 0
                                                                ? AppColors
                                                                    .success
                                                                : AppColors
                                                                    .textSecondary,
                                                          ),
                                                        ),
                                                      ],
                                                    ),
                                                  ],
                                                ),
                                                // Quick shift toggles (active highlight + toggle OFF)
                                                Wrap(
                                                  spacing: 4,
                                                  runSpacing: 4,
                                                  alignment: WrapAlignment.end,
                                                  children: [
                                                    for (final p in const [
                                                      ('Sáng', 6, 12, false),
                                                      ('Chiều', 12, 18, false),
                                                      ('Tối', 18, 22, false),
                                                      ('🌙 Đêm', 22, 6, true),
                                                    ])
                                                      Builder(
                                                          builder: (context) {
                                                        final st =
                                                            _shiftRangeState(
                                                          d.$1,
                                                          slots,
                                                          scheduleProvider,
                                                          p.$2,
                                                          p.$3,
                                                        );
                                                        final activeBg = p.$4
                                                            ? const Color(
                                                                0xFFEDE9FE)
                                                            : AppColors.mint;
                                                        final activeFg = p.$4
                                                            ? const Color(
                                                                0xFF6D28D9)
                                                            : AppColors.success;
                                                        return InkWell(
                                                          borderRadius:
                                                              BorderRadius
                                                                  .circular(8),
                                                          onTap: () =>
                                                              _applyHourRangeForDays(
                                                            scheduleProvider,
                                                            slots,
                                                            [d.$1],
                                                            p.$2,
                                                            p.$3,
                                                            makeAvailable:
                                                                !st.isFull,
                                                          ),
                                                          child: Container(
                                                            padding:
                                                                const EdgeInsets
                                                                    .symmetric(
                                                                    horizontal:
                                                                        7,
                                                                    vertical:
                                                                        4),
                                                            decoration:
                                                                BoxDecoration(
                                                              color: st.isFull
                                                                  ? activeBg
                                                                  : (st.isPartial
                                                                      ? AppColors
                                                                          .sky
                                                                      : AppColors
                                                                          .snow),
                                                              borderRadius:
                                                                  BorderRadius
                                                                      .circular(
                                                                          8),
                                                              border: Border.all(
                                                                color: st.isFull
                                                                    ? activeFg
                                                                    : (st.isPartial
                                                                        ? AppColors
                                                                            .primary
                                                                        : AppColors
                                                                            .divider),
                                                              ),
                                                            ),
                                                            child: Text(
                                                              p.$1,
                                                              style: TextStyle(
                                                                fontSize: 11,
                                                                fontWeight: st
                                                                        .isFull
                                                                    ? FontWeight
                                                                        .w800
                                                                    : FontWeight
                                                                        .w600,
                                                                color: st.isFull
                                                                    ? activeFg
                                                                    : AppColors
                                                                        .textPrimary,
                                                              ),
                                                            ),
                                                          ),
                                                        );
                                                      }),
                                                    if (dayHours > 0)
                                                      InkWell(
                                                        borderRadius:
                                                            BorderRadius
                                                                .circular(8),
                                                        onTap: () {
                                                          for (final s
                                                              in slots) {
                                                            scheduleProvider
                                                                .setSlotBusy(
                                                              d.$1,
                                                              s.timeSlotId,
                                                              true,
                                                              notify: false,
                                                            );
                                                          }
                                                          scheduleProvider
                                                              .batchNotify();
                                                        },
                                                        child: Container(
                                                          padding:
                                                              const EdgeInsets
                                                                  .symmetric(
                                                                  horizontal: 6,
                                                                  vertical: 4),
                                                          decoration:
                                                              BoxDecoration(
                                                            color: AppColors
                                                                .errorLight,
                                                            borderRadius:
                                                                BorderRadius
                                                                    .circular(
                                                                        8),
                                                          ),
                                                          child: const Icon(
                                                            Icons
                                                                .clear_all_rounded,
                                                            size: 14,
                                                            color:
                                                                AppColors.error,
                                                          ),
                                                        ),
                                                      ),
                                                  ],
                                                ),
                                              ],
                                            ),
                                            if (ranges.isNotEmpty ||
                                                lockedOnDay.isNotEmpty) ...[
                                              const SizedBox(height: 8),
                                              Wrap(
                                                spacing: 6,
                                                runSpacing: 6,
                                                children: [
                                                  for (final r in ranges)
                                                    Chip(
                                                      visualDensity:
                                                          VisualDensity.compact,
                                                      backgroundColor: r
                                                              .isOvernight
                                                          ? const Color(
                                                              0xFFEDE9FE)
                                                          : AppColors.mint,
                                                      label: Text(
                                                        r.isOvernight &&
                                                                !r.label
                                                                    .contains(
                                                                        '24/24')
                                                            ? '${r.label} 🌙 Ca qua đêm'
                                                            : r.label,
                                                        style: TextStyle(
                                                          fontSize: 11.5,
                                                          fontWeight:
                                                              FontWeight.w700,
                                                          color: r.isOvernight
                                                              ? const Color(
                                                                  0xFF6D28D9)
                                                              : AppColors
                                                                  .success,
                                                        ),
                                                      ),
                                                      onDeleted: () {
                                                        for (final id
                                                            in r.slotIds) {
                                                          scheduleProvider
                                                              .setSlotBusy(
                                                            d.$1,
                                                            id,
                                                            true,
                                                            notify: false,
                                                          );
                                                        }
                                                        scheduleProvider
                                                            .batchNotify();
                                                      },
                                                    ),
                                                  for (final occ in lockedOnDay)
                                                    Container(
                                                      padding: const EdgeInsets
                                                          .symmetric(
                                                          horizontal: 8,
                                                          vertical: 5),
                                                      decoration: BoxDecoration(
                                                        color: AppColors
                                                            .warningLight,
                                                        borderRadius:
                                                            BorderRadius
                                                                .circular(10),
                                                        border: Border.all(
                                                            color: AppColors
                                                                .sunDeep),
                                                      ),
                                                      child: Text(
                                                        '🔒 ${occ.date.day.toString().padLeft(2, '0')}/${occ.date.month.toString().padLeft(2, '0')} · ${occ.timeLabel}',
                                                        style: const TextStyle(
                                                          fontSize: 11.5,
                                                          fontWeight:
                                                              FontWeight.w700,
                                                          color:
                                                              AppColors.navy,
                                                        ),
                                                      ),
                                                    ),
                                                ],
                                              ),
                                            ],
                                          ],
                                        ),
                                      ),
                                    );
                                  }),
                                ],
                              ],
                            ),
                          ),
                        ),
                          Padding(
                            padding: const EdgeInsets.fromLTRB(16, 4, 16, 12),
                            child: SizedBox(
                              width: double.infinity,
                              child: ElevatedButton.icon(
                                onPressed: scheduleProvider.isSaving
                                    ? null
                                    : _saveSchedule,
                                icon: scheduleProvider.isSaving
                                    ? const SizedBox(
                                        width: 20,
                                        height: 20,
                                        child: CircularProgressIndicator(
                                          strokeWidth: 2,
                                          color: Colors.white,
                                        ),
                                      )
                                    : const Icon(Icons.save_outlined),
                                label: Text(
                                  scheduleProvider.hasUnsavedWeeklyChanges
                                      ? 'Lưu thay đổi lịch rảnh tuần *'
                                      : 'Lưu lịch rảnh tuần',
                                ),
                              ),
                            ),
                          ),
                        ],
                      ),
                    );
                  }),

            // Tab 2: Lịch làm việc đã chốt (Work Calendar giống Web Schedule.tsx)
            ResponsiveContainer(
              maxWidth: 920,
              child: Column(
                children: [
                  Padding(
                    padding: const EdgeInsets.fromLTRB(16, 12, 16, 6),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        const Text(
                          'Các ca & mốc việc đã xác nhận',
                          style: TextStyle(
                            fontWeight: FontWeight.w700,
                            color: AppColors.navy,
                          ),
                        ),
                        const SizedBox(height: 8),
                        SegmentedButton<int>(
                          segments: const [
                            ButtonSegment(value: 7, label: Text('7 ngày')),
                            ButtonSegment(value: 14, label: Text('14 ngày')),
                            ButtonSegment(value: 30, label: Text('30 ngày')),
                          ],
                          selected: {_calendarDays},
                          onSelectionChanged: (v) =>
                              setState(() => _calendarDays = v.first),
                        ),
                      ],
                    ),
                  ),
                  Expanded(
                    child: RefreshIndicator(
                      onRefresh: () async {
                        await context
                            .read<ApplicationProvider>()
                            .fetchConfirmedApplications();
                      },
                      child: (appProvider?.isLoadingConfirmed == true &&
                              occurrences.isEmpty)
                          ? const Center(child: CircularProgressIndicator())
                          : occurrences.isEmpty
                              ? ListView(
                                  physics:
                                      const AlwaysScrollableScrollPhysics(),
                                  padding:
                                      const EdgeInsets.symmetric(vertical: 48),
                                  children: [
                                    EmptyState(
                                      icon: Icons.event_available_outlined,
                                      title: 'Chưa có ca làm nào sắp tới',
                                      description:
                                          'Khi bạn nhận Offer và xác nhận tham gia (CONFIRMED), lịch làm theo từng ngày sẽ hiển thị tại đây.',
                                      buttonText: 'Làm mới',
                                      onButtonPressed: () => context
                                          .read<ApplicationProvider>()
                                          .fetchConfirmedApplications(),
                                    ),
                                  ],
                                )
                              : ListView.builder(
                                  physics:
                                      const AlwaysScrollableScrollPhysics(),
                                  padding: const EdgeInsets.all(16),
                                  itemCount: occurrences.length,
                                  itemBuilder: (context, index) {
                                    final occ = occurrences[index];
                                    final dayStr =
                                        '${occ.date.day.toString().padLeft(2, '0')}/${occ.date.month.toString().padLeft(2, '0')}/${occ.date.year}';
                                    return Card(
                                      margin: const EdgeInsets.only(bottom: 10),
                                      child: ListTile(
                                        onTap: () => Navigator.push(
                                          context,
                                          MaterialPageRoute(
                                            builder: (_) =>
                                                ApplicationDetailScreen(
                                              applicationId: occ.applicationId,
                                            ),
                                          ),
                                        ),
                                        leading: Container(
                                          width: 52,
                                          padding: const EdgeInsets.symmetric(
                                              vertical: 6),
                                          decoration: BoxDecoration(
                                            color: AppColors.sky,
                                            borderRadius:
                                                BorderRadius.circular(12),
                                          ),
                                          child: Column(
                                            mainAxisAlignment:
                                                MainAxisAlignment.center,
                                            children: [
                                              Text(
                                                '${occ.date.day}',
                                                style: const TextStyle(
                                                  fontSize: 16,
                                                  fontWeight: FontWeight.w800,
                                                  color: AppColors.primary,
                                                ),
                                              ),
                                              Text(
                                                'Th${occ.date.month}',
                                                style: const TextStyle(
                                                  fontSize: 11,
                                                  fontWeight: FontWeight.w600,
                                                  color:
                                                      AppColors.textSecondary,
                                                ),
                                              ),
                                            ],
                                          ),
                                        ),
                                        title: Text(
                                          occ.jobTitle,
                                          style: const TextStyle(
                                            fontWeight: FontWeight.w700,
                                            color: AppColors.navy,
                                          ),
                                        ),
                                        subtitle: Column(
                                          crossAxisAlignment:
                                              CrossAxisAlignment.start,
                                          children: [
                                            const SizedBox(height: 2),
                                            Text(
                                              '${occ.companyName} • $dayStr • ${occ.timeLabel}${occ.isOvernight ? " 🌙 Ca qua đêm" : ""}',
                                            ),
                                          ],
                                        ),
                                        trailing: Container(
                                          padding: const EdgeInsets.symmetric(
                                              horizontal: 8, vertical: 4),
                                          decoration: BoxDecoration(
                                            color: occ.isOvernight
                                                ? const Color(0xFFEDE9FE)
                                                : AppColors.mint,
                                            borderRadius:
                                                BorderRadius.circular(10),
                                          ),
                                          child: Text(
                                            occ.badge,
                                            style: TextStyle(
                                              fontSize: 11,
                                              fontWeight: FontWeight.w700,
                                              color: occ.isOvernight
                                                  ? const Color(0xFF6D28D9)
                                                  : AppColors.success,
                                            ),
                                          ),
                                        ),
                                      ),
                                    );
                                  },
                                ),
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _AvailRange {
  final int startHour;
  final int endHour;
  final String label;
  final bool isOvernight;
  final List<int> slotIds;

  const _AvailRange({
    required this.startHour,
    required this.endHour,
    required this.label,
    required this.isOvernight,
    required this.slotIds,
  });
}

class _WorkOccurrence {
  final DateTime date;
  final int applicationId;
  final String jobTitle;
  final String companyName;
  final String timeLabel;
  final String badge;
  final bool isRemote;
  final bool isOvernight;

  const _WorkOccurrence({
    required this.date,
    required this.applicationId,
    required this.jobTitle,
    required this.companyName,
    required this.timeLabel,
    required this.badge,
    required this.isRemote,
    this.isOvernight = false,
  });
}
