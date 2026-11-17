import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../providers/schedule_provider.dart';
import '../../widgets/custom_text_field.dart';
import '../../widgets/empty_state.dart';

class BusyDatesScreen extends StatefulWidget {
  const BusyDatesScreen({super.key});

  @override
  State<BusyDatesScreen> createState() => _BusyDatesScreenState();
}

class _BusyDatesScreenState extends State<BusyDatesScreen> {
  final _dateController = TextEditingController();
  final _startTimeController = TextEditingController(text: '08:00');
  final _endTimeController = TextEditingController(text: '12:00');
  final _noteController = TextEditingController();

  @override
  void dispose() {
    _dateController.dispose();
    _startTimeController.dispose();
    _endTimeController.dispose();
    _noteController.dispose();
    super.dispose();
  }

  void _showAddDialog() {
    _dateController.text = DateTime.now().toIso8601String().split('T').first;

    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Thêm ngày bận đột xuất'),
        content: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              CustomTextField(
                controller: _dateController,
                label: 'Ngày bận (YYYY-MM-DD)',
                hint: 'vd: 2026-11-15',
                prefixIcon: Icons.calendar_today,
              ),
              const SizedBox(height: 10),
              Row(
                children: [
                  Expanded(
                    child: CustomTextField(
                      controller: _startTimeController,
                      label: 'Từ giờ',
                      hint: '08:00',
                    ),
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    child: CustomTextField(
                      controller: _endTimeController,
                      label: 'Đến giờ',
                      hint: '12:00',
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 10),
              CustomTextField(
                controller: _noteController,
                label: 'Lý do bận (tùy chọn)',
                hint: 'vd: Lịch thi giữa kỳ',
              ),
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () async {
              Navigator.pop(ctx);
              final scheduleProvider = context.read<ScheduleProvider>();
              final success = await scheduleProvider.addSpecificBusyDate(
                busyDate: _dateController.text,
                startTime: _startTimeController.text,
                endTime: _endTimeController.text,
                note: _noteController.text,
              );

              if (!mounted) return;

              if (success) {
                ScaffoldMessenger.of(context).showSnackBar(
                  const SnackBar(
                    content: Text('Đã thêm ngày bận thành công!'),
                    backgroundColor: AppColors.success,
                  ),
                );
              }
            },
            child: const Text('Lưu'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final scheduleProvider = context.watch<ScheduleProvider>();
    final busyDates =
        scheduleProvider.scheduleOverview?.specificBusyDates ?? [];

    return Scaffold(
      appBar: AppBar(
        title: const Text('Ngày bận đột xuất'),
      ),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: _showAddDialog,
        backgroundColor: AppColors.primary,
        icon: const Icon(Icons.add, color: Colors.white),
        label: const Text('Thêm ngày bận', style: TextStyle(color: Colors.white)),
      ),
      body: busyDates.isEmpty
          ? EmptyState(
              icon: Icons.event_available,
              title: 'Không có ngày bận đột xuất',
              description:
                  'Nếu có lịch thi hoặc công việc gia đình đột xuất, hãy thêm vào đây để thuật toán không gợi ý ca làm việc bị trùng.',
            )
          : ListView.builder(
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
              itemCount: busyDates.length,
              itemBuilder: (context, index) {
                final date = busyDates[index];
                return Card(
                  margin: const EdgeInsets.only(bottom: 10),
                  child: ListTile(
                    leading: Container(
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(
                        color: AppColors.errorLight,
                        borderRadius: BorderRadius.circular(10),
                      ),
                      child: const Icon(Icons.event_busy,
                          color: AppColors.error, size: 20),
                    ),
                    title: Text(
                      DateFormatter.formatDate(date.busyDate),
                      style: const TextStyle(fontWeight: FontWeight.w700),
                    ),
                    subtitle: Text(
                      '${DateFormatter.formatTime(date.startTime)} - ${DateFormatter.formatTime(date.endTime)} ${date.note != null ? "• ${date.note}" : ""}',
                    ),
                    trailing: IconButton(
                      icon: const Icon(Icons.delete_outline, color: AppColors.error),
                      tooltip: 'Xóa ngày bận',
                      onPressed: () =>
                          scheduleProvider.deleteSpecificBusyDate(date.id),
                    ),
                  ),
                );
              },
            ),
    );
  }
}
