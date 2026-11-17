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
import '../../widgets/touch_schedule_grid.dart';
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
      context
          .read<ApplicationProvider>()
          .fetchMyApplications(statusFilter: 'CONFIRMED');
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

  // Danh sách khung giờ chuẩn 60 phút từ 07:00 đến 22:00 nếu backend chưa cấp
  List<TimeSlotItemDto> _getDefaultSlots() {
    final slots = <TimeSlotItemDto>[];
    for (int hour = 7; hour < 22; hour++) {
      final start = '${hour.toString().padLeft(2, '0')}:00:00';
      final end = '${(hour + 1).toString().padLeft(2, '0')}:00:00';
      slots.add(TimeSlotItemDto(
        timeSlotId: hour,
        startTime: start,
        endTime: end,
      ));
    }
    return slots;
  }

  List<int> _parseDaysOfWeek(String? raw) {
    if (raw == null || raw.trim().isEmpty) return const [];
    try {
      final decoded = jsonDecode(raw);
      if (decoded is List) {
        return decoded
            .map((e) => (e as num?)?.toInt() ?? 0)
            .where((d) => d >= 1 && d <= 7)
            .toList();
      }
    } catch (_) {}
    return const [];
  }

  DateTime? _parseDateOnly(String? raw) {
    if (raw == null || raw.trim().isEmpty) return null;
    final clean = raw.trim().split('T').first;
    return DateTime.tryParse(clean);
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
        final dlRaw = DateTime.tryParse(app.deadline ?? '');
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
            ));
          }
        }
      } else if (app.jobType == 2) {
        // RecurringParttime: mở rộng từng ngày khớp DaysOfWeek trong [StartDate, EndDate]
        final days = _parseDaysOfWeek(app.recurringDaysOfWeek).toSet();
        final rStart = _parseDateOnly(app.recurringStartDate) ?? startDay;
        final rEnd = _parseDateOnly(app.recurringEndDate) ?? endDay;
        var cursor = rStart.isAfter(startDay) ? rStart : startDay;
        final limit = rEnd.isBefore(endDay) ? rEnd : endDay;
        while (!cursor.isAfter(limit)) {
          // DateTime.weekday: 1=Mon .. 7=Sun (khớp DaysOfWeek 1..7)
          if (days.isEmpty || days.contains(cursor.weekday)) {
            items.add(_WorkOccurrence(
              date: cursor,
              applicationId: app.id,
              jobTitle: app.jobTitle,
              companyName: app.companyName,
              timeLabel:
                  DateFormatter.formatShiftDuration(app.startTime, app.endTime),
              badge: app.recurringShiftName ?? 'Định kỳ',
              isRemote: app.isRemote,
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

    final availableSlots = scheduleProvider.scheduleOverview?.availableGridSlots
                .isNotEmpty ==
            true
        ? scheduleProvider.scheduleOverview!.availableGridSlots
        : _getDefaultSlots();
    final occurrences =
        _buildWorkOccurrences(appProvider?.applications ?? const []);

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
            // Tab 1: Lưới lịch rảnh tuần (giữ nguyên cho Matching)
            scheduleProvider.isLoading
                ? const Center(child: CircularProgressIndicator())
                : Padding(
                    padding: const EdgeInsets.symmetric(
                        horizontal: 16, vertical: 12),
                    child: ResponsiveContainer(
                      maxWidth: 980,
                      child: Column(
                        children: [
                          Expanded(
                            child: TouchScheduleGrid(
                              availableSlots: availableSlots,
                              isSlotBusy: (day, slotId) =>
                                  scheduleProvider.isSlotBusy(day, slotId),
                              onToggleSlot: (day, slotId) =>
                                  scheduleProvider.toggleSlotBusy(day, slotId),
                            ),
                          ),
                          const SizedBox(height: 12),
                          ElevatedButton.icon(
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
                            label: const Text('Lưu thời khóa biểu'),
                          ),
                        ],
                      ),
                    ),
                  ),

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
                            .fetchMyApplications(statusFilter: 'CONFIRMED');
                      },
                      child: occurrences.isEmpty
                          ? EmptyState(
                              icon: Icons.event_available_outlined,
                              title: 'Chưa có ca làm nào sắp tới',
                              description:
                                  'Khi bạn nhận Offer và xác nhận tham gia (CONFIRMED), lịch làm theo từng ngày sẽ hiển thị tại đây.',
                              buttonText: 'Làm mới',
                              onButtonPressed: () => context
                                  .read<ApplicationProvider>()
                                  .fetchMyApplications(
                                      statusFilter: 'CONFIRMED'),
                            )
                          : ListView.builder(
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
                                        borderRadius: BorderRadius.circular(12),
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
                                              color: AppColors.textSecondary,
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
                                            '${occ.companyName} • $dayStr • ${occ.timeLabel}'),
                                      ],
                                    ),
                                    trailing: Container(
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 8, vertical: 4),
                                      decoration: BoxDecoration(
                                        color: AppColors.mint,
                                        borderRadius: BorderRadius.circular(10),
                                      ),
                                      child: Text(
                                        occ.badge,
                                        style: const TextStyle(
                                          fontSize: 11,
                                          fontWeight: FontWeight.w700,
                                          color: AppColors.success,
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

class _WorkOccurrence {
  final DateTime date;
  final int applicationId;
  final String jobTitle;
  final String companyName;
  final String timeLabel;
  final String badge;
  final bool isRemote;

  const _WorkOccurrence({
    required this.date,
    required this.applicationId,
    required this.jobTitle,
    required this.companyName,
    required this.timeLabel,
    required this.badge,
    required this.isRemote,
  });
}
