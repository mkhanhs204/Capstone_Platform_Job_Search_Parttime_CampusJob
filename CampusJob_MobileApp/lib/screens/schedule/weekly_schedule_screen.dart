import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../models/schedule_model.dart';
import '../../providers/schedule_provider.dart';
import '../../widgets/touch_schedule_grid.dart';
import 'busy_dates_screen.dart';
import 'preferences_screen.dart';

class WeeklyScheduleScreen extends StatefulWidget {
  const WeeklyScheduleScreen({super.key});

  @override
  State<WeeklyScheduleScreen> createState() => _WeeklyScheduleScreenState();
}

class _WeeklyScheduleScreenState extends State<WeeklyScheduleScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<ScheduleProvider>().fetchMySchedule();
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

  @override
  Widget build(BuildContext context) {
    final scheduleProvider = context.watch<ScheduleProvider>();
    final availableSlots = scheduleProvider.scheduleOverview?.availableGridSlots
            .isNotEmpty ==
        true
        ? scheduleProvider.scheduleOverview!.availableGridSlots
        : _getDefaultSlots();

    return Scaffold(
      appBar: AppBar(
        title: const Text('Lịch rảnh theo tuần'),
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
      ),
      body: scheduleProvider.isLoading
          ? const Center(child: CircularProgressIndicator())
          : Padding(
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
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
                    onPressed:
                        scheduleProvider.isSaving ? null : _saveSchedule,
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
    );
  }
}
