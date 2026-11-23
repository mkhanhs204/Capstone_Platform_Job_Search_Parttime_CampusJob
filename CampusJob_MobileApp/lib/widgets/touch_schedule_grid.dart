import 'package:flutter/material.dart';
import '../core/constants/app_colors.dart';
import '../core/utils/date_formatter.dart';
import '../models/schedule_model.dart';

class TouchScheduleGrid extends StatefulWidget {
  final List<TimeSlotItemDto> availableSlots;
  final Function(String dayOfWeek, int slotId) onToggleSlot;
  final bool Function(String dayOfWeek, int slotId) isSlotBusy;

  const TouchScheduleGrid({
    super.key,
    required this.availableSlots,
    required this.onToggleSlot,
    required this.isSlotBusy,
  });

  @override
  State<TouchScheduleGrid> createState() => _TouchScheduleGridState();
}

class _TouchScheduleGridState extends State<TouchScheduleGrid> {
  final List<String> _days = [
    'MONDAY',
    'TUESDAY',
    'WEDNESDAY',
    'THURSDAY',
    'FRIDAY',
    'SATURDAY',
    'SUNDAY',
  ];

  late String _selectedDay;

  @override
  void initState() {
    super.initState();
    _selectedDay = _days.first;
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        // Chú thích Rảnh / Bận
        Container(
          width: double.infinity,
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
          decoration: BoxDecoration(
            color: Colors.white,
            borderRadius: BorderRadius.circular(10),
            border: Border.all(color: AppColors.border),
          ),
          child: Wrap(
            alignment: WrapAlignment.spaceEvenly,
            crossAxisAlignment: WrapCrossAlignment.center,
            spacing: 12,
            runSpacing: 6,
            children: [
              _buildLegend(
                color: AppColors.primary,
                label: 'Rảnh (Nhận việc)',
              ),
              _buildLegend(
                color: AppColors.error,
                label: 'Bận (Bận học/Việc riêng)',
              ),
            ],
          ),
        ),
        const SizedBox(height: 14),

        // Thanh chọn ngày trong tuần (Horizontal Day Selector)
        SizedBox(
          height: 48,
          child: ListView.builder(
            scrollDirection: Axis.horizontal,
            itemCount: _days.length,
            itemBuilder: (context, index) {
              final day = _days[index];
              final isSelected = day == _selectedDay;

              // Đếm số giờ bận trong ngày
              int busyCount = 0;
              for (final slot in widget.availableSlots) {
                if (widget.isSlotBusy(day, slot.timeSlotId)) {
                  busyCount++;
                }
              }

              return Padding(
                padding: const EdgeInsets.only(right: 8),
                child: FilterChip(
                  selected: isSelected,
                  selectedColor: AppColors.primary,
                  checkmarkColor: Colors.white,
                  backgroundColor: Colors.white,
                  side: BorderSide(
                    color: isSelected ? AppColors.primary : AppColors.border,
                  ),
                  label: Text(
                    '${DateFormatter.formatDayOfWeek(day)} ($busyCount bận)',
                    style: TextStyle(
                      color: isSelected ? Colors.white : AppColors.textPrimary,
                      fontWeight:
                          isSelected ? FontWeight.w700 : FontWeight.w500,
                      fontSize: 13,
                    ),
                  ),
                  onSelected: (_) {
                    setState(() {
                      _selectedDay = day;
                    });
                  },
                ),
              );
            },
          ),
        ),
        const SizedBox(height: 14),

        // Lưới các ô 60 phút cảm ứng chạm (Touch Grid 60 mins)
        Expanded(
          child: widget.availableSlots.isEmpty
              ? _buildEmptySlots()
              : GridView.builder(
                  gridDelegate:
                      const SliverGridDelegateWithFixedCrossAxisCount(
                    crossAxisCount: 3,
                    childAspectRatio: 1.6,
                    crossAxisSpacing: 10,
                    mainAxisSpacing: 10,
                  ),
                  itemCount: widget.availableSlots.length,
                  itemBuilder: (context, index) {
                    final slot = widget.availableSlots[index];
                    final isBusy =
                        widget.isSlotBusy(_selectedDay, slot.timeSlotId);

                    return InkWell(
                      onTap: () {
                        widget.onToggleSlot(_selectedDay, slot.timeSlotId);
                      },
                      borderRadius: BorderRadius.circular(10),
                      child: AnimatedContainer(
                        duration: const Duration(milliseconds: 200),
                        decoration: BoxDecoration(
                          color: isBusy
                              ? AppColors.errorLight
                              : AppColors.primaryContainer,
                          borderRadius: BorderRadius.circular(10),
                          border: Border.all(
                            color: isBusy
                                ? AppColors.error
                                : AppColors.primaryLight,
                            width: 1.5,
                          ),
                        ),
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            Text(
                              '${DateFormatter.formatTime(slot.startTime)} - ${DateFormatter.formatTime(slot.endTime)}',
                              style: TextStyle(
                                fontSize: 13,
                                fontWeight: FontWeight.w700,
                                color: isBusy
                                    ? AppColors.error
                                    : AppColors.primaryDark,
                              ),
                            ),
                            const SizedBox(height: 3),
                            Row(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                Icon(
                                  isBusy ? Icons.block : Icons.check_circle,
                                  size: 14,
                                  color: isBusy
                                      ? AppColors.error
                                      : AppColors.primaryDark,
                                ),
                                const SizedBox(width: 4),
                                Text(
                                  isBusy ? 'BẬN' : 'RẢNH',
                                  style: TextStyle(
                                    fontSize: 11,
                                    fontWeight: FontWeight.w700,
                                    color: isBusy
                                        ? AppColors.error
                                        : AppColors.primaryDark,
                                  ),
                                ),
                              ],
                            ),
                          ],
                        ),
                      ),
                    );
                  },
                ),
        ),
      ],
    );
  }

  Widget _buildLegend({required Color color, required String label}) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Container(
          width: 14,
          height: 14,
          decoration: BoxDecoration(
            color: color,
            borderRadius: BorderRadius.circular(4),
          ),
        ),
        const SizedBox(width: 6),
        Text(
          label,
          style: const TextStyle(
            fontSize: 12,
            fontWeight: FontWeight.w500,
            color: AppColors.textSecondary,
          ),
        ),
      ],
    );
  }

  Widget _buildEmptySlots() {
    return Center(
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          Icon(Icons.calendar_today, size: 48, color: Colors.grey.shade400),
          const SizedBox(height: 12),
          const Text(
            'Chưa có khung giờ mẫu từ hệ thống',
            style: TextStyle(color: AppColors.textMuted),
          ),
        ],
      ),
    );
  }
}
