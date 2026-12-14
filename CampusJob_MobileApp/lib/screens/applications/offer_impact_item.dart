import 'package:flutter/material.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/application_model.dart';
import '../../models/recruiter_model.dart' show formatDaysOfWeekVi;
import '../../widgets/status_badge.dart';

/// Shared by the application preview and the confirmation dialog.
class OfferImpactItem extends StatelessWidget {
  const OfferImpactItem(this.item, {super.key});

  final OfferConflictItemDto item;

  String get _schedule {
    final days = formatDaysOfWeekVi(item.recurringDaysOfWeek);
    final dates =
        days.isNotEmpty &&
            item.recurringStartDate != null &&
            item.recurringEndDate != null
        ? '$days · ${DateFormatter.formatDate(item.recurringStartDate)} – ${DateFormatter.formatDate(item.recurringEndDate)}'
        : DateFormatter.formatDate(item.workDate);
    final hours = DateFormatter.formatShiftDuration(
      item.startTime,
      item.endTime,
    );
    final overnight =
        item.startTime.isNotEmpty &&
        item.endTime.isNotEmpty &&
        item.endTime.compareTo(item.startTime) < 0;
    return [
      dates,
      if (hours.isNotEmpty) overnight ? '$hours (hôm sau)' : hours,
    ].join(' · ');
  }

  @override
  Widget build(BuildContext context) {
    final before = item.status == 'OFFERED'
        ? 'Chờ phản hồi'
        : candidateStatusStyle(item.status).label;
    final after = item.resultingStatus;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 8),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            '#${item.applicationId} · ${item.jobTitle}',
            style: const TextStyle(
              fontWeight: FontWeight.w700,
              color: AppColors.navy,
            ),
          ),
          if (item.companyName.trim().isNotEmpty) Text(item.companyName),
          Text(_schedule, style: const TextStyle(fontSize: 13)),
          Text(
            after == null
                ? before
                : '$before → ${candidateStatusStyle(after).label}',
            style: const TextStyle(
              color: AppColors.error,
              fontWeight: FontWeight.w600,
            ),
          ),
        ],
      ),
    );
  }
}
