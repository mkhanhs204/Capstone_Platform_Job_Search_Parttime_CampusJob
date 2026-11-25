import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/schedule_model.dart';
import '../../providers/job_provider.dart';
import '../../providers/schedule_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/custom_text_field.dart';
import '../../widgets/empty_state.dart';

class BusyDatesScreen extends StatefulWidget {
  const BusyDatesScreen({super.key});

  @override
  State<BusyDatesScreen> createState() => _BusyDatesScreenState();
}

class _BusyDatesScreenState extends State<BusyDatesScreen> {
  final _noteController = TextEditingController();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final provider = context.read<ScheduleProvider>();
      if (provider.scheduleOverview == null && !provider.isLoading) {
        provider.fetchMySchedule();
      }
    });
  }

  @override
  void dispose() {
    _noteController.dispose();
    super.dispose();
  }

  DateTime _todayVietnam() {
    final vn = DateTime.now().toUtc().add(const Duration(hours: 7));
    return DateTime(vn.year, vn.month, vn.day);
  }

  String _formatDateIso(DateTime d) {
    return '${d.year.toString().padLeft(4, '0')}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';
  }

  String _formatTimeOfDay(TimeOfDay t) {
    return '${t.hour.toString().padLeft(2, '0')}:${t.minute.toString().padLeft(2, '0')}';
  }

  int _toMinutes(TimeOfDay t) => t.hour * 60 + t.minute;

  void _showAddDialog() {
    final todayVn = _todayVietnam();
    DateTime selectedDate = todayVn;
    TimeOfDay startTime = const TimeOfDay(hour: 8, minute: 0);
    TimeOfDay endTime = const TimeOfDay(hour: 12, minute: 0);
    bool isFullDay = false;
    bool submitting = false;
    String? inlineError;
    _noteController.clear();

    showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) {
          final startStr = isFullDay ? '00:00' : _formatTimeOfDay(startTime);
          final endStr = isFullDay ? '23:59' : _formatTimeOfDay(endTime);

          return AlertDialog(
            title: const Text('Thêm ngày bận đột xuất'),
            content: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  InkWell(
                    borderRadius: BorderRadius.circular(12),
                    onTap: submitting
                        ? null
                        : () async {
                            final picked = await showDatePicker(
                              context: ctx,
                              initialDate: selectedDate,
                              firstDate: todayVn,
                              lastDate: todayVn.add(const Duration(days: 365)),
                            );
                            if (picked != null) {
                              setDialogState(() {
                                selectedDate = picked;
                                inlineError = null;
                              });
                            }
                          },
                    child: InputDecorator(
                      decoration: const InputDecoration(
                        labelText: 'Ngày bận *',
                        prefixIcon: Icon(Icons.calendar_today_outlined),
                      ),
                      child: Text(
                        DateFormatter.formatDate(_formatDateIso(selectedDate)),
                        style: const TextStyle(fontWeight: FontWeight.w600),
                      ),
                    ),
                  ),
                  const SizedBox(height: 8),
                  SwitchListTile.adaptive(
                    contentPadding: EdgeInsets.zero,
                    value: isFullDay,
                    onChanged: submitting
                        ? null
                        : (v) => setDialogState(() {
                              isFullDay = v;
                              inlineError = null;
                            }),
                    title: const Text(
                      'Bận cả ngày (00:00 – 23:59)',
                      style: TextStyle(fontSize: 13.5, fontWeight: FontWeight.w600),
                    ),
                  ),
                  if (!isFullDay) ...[
                    Row(
                      children: [
                        Expanded(
                          child: InkWell(
                            borderRadius: BorderRadius.circular(12),
                            onTap: submitting
                                ? null
                                : () async {
                                    final picked = await showTimePicker(
                                      context: ctx,
                                      initialTime: startTime,
                                    );
                                    if (picked != null) {
                                      setDialogState(() {
                                        startTime = picked;
                                        inlineError = null;
                                      });
                                    }
                                  },
                            child: InputDecorator(
                              decoration:
                                  const InputDecoration(labelText: 'Từ giờ'),
                              child: Text(
                                _formatTimeOfDay(startTime),
                                style: const TextStyle(
                                    fontWeight: FontWeight.w700),
                              ),
                            ),
                          ),
                        ),
                        const SizedBox(width: 8),
                        Expanded(
                          child: InkWell(
                            borderRadius: BorderRadius.circular(12),
                            onTap: submitting
                                ? null
                                : () async {
                                    final picked = await showTimePicker(
                                      context: ctx,
                                      initialTime: endTime,
                                    );
                                    if (picked != null) {
                                      setDialogState(() {
                                        endTime = picked;
                                        inlineError = null;
                                      });
                                    }
                                  },
                            child: InputDecorator(
                              decoration:
                                  const InputDecoration(labelText: 'Đến giờ'),
                              child: Text(
                                _formatTimeOfDay(endTime),
                                style: const TextStyle(
                                    fontWeight: FontWeight.w700),
                              ),
                            ),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 10),
                  ],
                  CustomTextField(
                    controller: _noteController,
                    label: 'Lý do bận (tùy chọn, tối đa 255 ký tự)',
                    hint: 'vd: Lịch thi giữa kỳ',
                  ),
                  if (inlineError != null) ...[
                    const SizedBox(height: 10),
                    Container(
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(
                        color: AppColors.errorLight,
                        borderRadius: BorderRadius.circular(10),
                      ),
                      child: Text(
                        inlineError!,
                        style: const TextStyle(
                          color: AppColors.error,
                          fontSize: 12.5,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                    ),
                  ],
                ],
              ),
            ),
            actions: [
              TextButton(
                onPressed: submitting ? null : () => Navigator.pop(ctx),
                child: const Text('Hủy'),
              ),
              ElevatedButton(
                onPressed: submitting
                    ? null
                    : () async {
                        if (!isFullDay &&
                            _toMinutes(startTime) >= _toMinutes(endTime)) {
                          setDialogState(() => inlineError =
                              'Giờ kết thúc phải lớn hơn giờ bắt đầu.');
                          return;
                        }
                        final note = _noteController.text.trim();
                        if (note.length > 255) {
                          setDialogState(() => inlineError =
                              'Ghi chú lý do bận không vượt quá 255 ký tự.');
                          return;
                        }

                        final dateIso = _formatDateIso(selectedDate);
                        final scheduleProvider =
                            context.read<ScheduleProvider>();
                        final existing = scheduleProvider
                                .scheduleOverview?.specificBusyDates ??
                            const <SpecificBusyDateItemDto>[];
                        final hasDuplicate = existing.any((d) {
                          final dDate = d.busyDate.split('T').first;
                          final dStart = DateFormatter.formatTime(d.startTime);
                          final dEnd = DateFormatter.formatTime(d.endTime);
                          return dDate == dateIso &&
                              dStart == startStr &&
                              dEnd == endStr;
                        });
                        if (hasDuplicate) {
                          setDialogState(() => inlineError =
                              'Khung giờ bận này đã tồn tại trong ngày $dateIso.');
                          return;
                        }

                        setDialogState(() {
                          submitting = true;
                          inlineError = null;
                        });

                        final success =
                            await scheduleProvider.addSpecificBusyDate(
                          busyDate: dateIso,
                          startTime: startStr,
                          endTime: endStr,
                          note: note,
                        );

                        if (!mounted || !ctx.mounted) return;
                        if (success) {
                          context.read<JobProvider>().fetchMatchingJobs();
                          _noteController.clear();
                          Navigator.pop(ctx);
                          ScaffoldMessenger.of(context).showSnackBar(
                            const SnackBar(
                              content: Text('Đã thêm ngày bận thành công!'),
                              backgroundColor: AppColors.success,
                            ),
                          );
                        } else {
                          setDialogState(() {
                            submitting = false;
                            inlineError = scheduleProvider.errorMessage ??
                                'Không thể thêm ngày bận.';
                          });
                        }
                      },
                child: submitting
                    ? const SizedBox(
                        width: 18,
                        height: 18,
                        child: CircularProgressIndicator(
                          strokeWidth: 2,
                          color: Colors.white,
                        ),
                      )
                    : const Text('Lưu'),
              ),
            ],
          );
        },
      ),
    );
  }

  Future<void> _confirmDelete(SpecificBusyDateItemDto date) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xóa ngày bận đột xuất?'),
        content: Text(
          'Bạn có chắc muốn xóa lịch bận ngày ${DateFormatter.formatDate(date.busyDate)} (${DateFormatter.formatTime(date.startTime)} – ${DateFormatter.formatTime(date.endTime)})?',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xóa'),
          ),
        ],
      ),
    );

    if (confirmed != true || !mounted) return;
    final scheduleProvider = context.read<ScheduleProvider>();
    final ok = await scheduleProvider.deleteSpecificBusyDate(date.id);
    if (!mounted) return;
    if (ok) {
      context.read<JobProvider>().fetchMatchingJobs();
    }
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? 'Đã xóa ngày bận đột xuất.'
              : (scheduleProvider.errorMessage ?? 'Không thể xóa ngày bận.'),
        ),
        backgroundColor: ok ? AppColors.success : AppColors.error,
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
        onPressed: scheduleProvider.isSaving ? null : _showAddDialog,
        backgroundColor: AppColors.primary,
        icon: const Icon(Icons.add, color: Colors.white),
        label: const Text('Thêm ngày bận',
            style: TextStyle(color: Colors.white)),
      ),
      body: scheduleProvider.isLoading &&
              scheduleProvider.scheduleOverview == null
          ? const Center(child: CircularProgressIndicator())
          : (scheduleProvider.errorMessage != null &&
                  scheduleProvider.scheduleOverview == null)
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
                          scheduleProvider.errorMessage!,
                          textAlign: TextAlign.center,
                        ),
                        const SizedBox(height: 14),
                        ElevatedButton.icon(
                          onPressed: () => scheduleProvider.fetchMySchedule(),
                          icon: const Icon(Icons.refresh_rounded),
                          label: const Text('Thử lại'),
                        ),
                      ],
                    ),
                  ),
                )
              : RefreshIndicator(
                  onRefresh: () => scheduleProvider.fetchMySchedule(),
                  child: ResponsiveContainer(
                    maxWidth: 820,
                    child: busyDates.isEmpty
                        ? ListView(
                            physics: const AlwaysScrollableScrollPhysics(),
                            padding: const EdgeInsets.symmetric(vertical: 48),
                            children: const [
                              EmptyState(
                                icon: Icons.event_available,
                                title: 'Không có ngày bận đột xuất',
                                description:
                                    'Nếu có lịch thi hoặc công việc gia đình đột xuất, hãy thêm vào đây để thuật toán không gợi ý ca làm việc bị trùng.',
                              ),
                            ],
                          )
                        : ListView.builder(
                            physics: const AlwaysScrollableScrollPhysics(),
                            padding: const EdgeInsets.fromLTRB(16, 12, 16, 90),
                            itemCount: busyDates.length,
                            itemBuilder: (context, index) {
                              final date = busyDates[index];
                              final note = date.note?.trim() ?? '';
                              final timeText =
                                  '${DateFormatter.formatTime(date.startTime)} – ${DateFormatter.formatTime(date.endTime)}';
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
                                    style: const TextStyle(
                                        fontWeight: FontWeight.w700),
                                  ),
                                  subtitle: Text(
                                    note.isNotEmpty
                                        ? '$timeText • $note'
                                        : timeText,
                                  ),
                                  trailing: IconButton(
                                    icon: const Icon(Icons.delete_outline,
                                        color: AppColors.error),
                                    tooltip: 'Xóa ngày bận',
                                    onPressed: scheduleProvider.isSaving
                                        ? null
                                        : () => _confirmDelete(date),
                                  ),
                                ),
                              );
                            },
                          ),
                  ),
                ),
    );
  }
}
