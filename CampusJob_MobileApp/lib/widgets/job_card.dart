import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import '../core/constants/app_colors.dart';
import '../core/network/api_client.dart';
import '../core/services/location_service.dart';
import '../core/utils/currency_formatter.dart';
import '../core/utils/date_formatter.dart';
import '../models/job_model.dart';
import '../screens/map/open_job_route.dart';

class JobCard extends StatelessWidget {
  final JobSummaryDto job;
  final VoidCallback onTap;
  final VoidCallback onToggleSave;

  const JobCard({
    super.key,
    required this.job,
    required this.onTap,
    required this.onToggleSave,
  });

  @override
  Widget build(BuildContext context) {
    final rawLogoUrl = job.companyAvatarUrl;
    final logoUrl = (rawLogoUrl != null && rawLogoUrl.isNotEmpty)
        ? ApiClient.resolveMediaUrl(rawLogoUrl)
        : null;
    final rawShiftLabel = DateFormatter.formatShiftDuration(
      job.nextStartTime,
      job.nextEndTime,
    );
    final shiftLabel = job.jobType == 3
        ? (job.deadline != null && job.deadline!.isNotEmpty
            ? 'Hạn: ${DateFormatter.formatDate(job.deadline)}'
            : 'Giờ linh hoạt')
        : rawShiftLabel;
    final isUnavailable = job.isUnavailableSavedJob;

    return Card(
      elevation: 0,
      margin: const EdgeInsets.only(bottom: 12),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: BorderSide(
          color: job.urgent
              ? AppColors.urgent.withValues(alpha: 0.45)
              : AppColors.border,
          width: job.urgent ? 1.5 : 1,
        ),
      ),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(18),
        child: Padding(
          padding: const EdgeInsets.all(15),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  ClipRRect(
                    borderRadius: BorderRadius.circular(12),
                    child: logoUrl != null && logoUrl.isNotEmpty
                        ? CachedNetworkImage(
                            imageUrl: logoUrl,
                            width: 48,
                            height: 48,
                            fit: BoxFit.cover,
                            errorWidget: (context, url, error) =>
                                _buildPlaceholderLogo(),
                          )
                        : _buildPlaceholderLogo(),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          job.title,
                          style: const TextStyle(
                            fontSize: 15.5,
                            fontWeight: FontWeight.w700,
                            color: AppColors.textPrimary,
                            height: 1.25,
                          ),
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                        ),
                        const SizedBox(height: 4),
                        Row(
                          children: [
                            Flexible(
                              child: Text(
                                job.companyName,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontSize: 13,
                                  color: AppColors.textSecondary,
                                  fontWeight: FontWeight.w500,
                                ),
                              ),
                            ),
                            if (job.isCompanyVerified) ...[
                              const SizedBox(width: 4),
                              Tooltip(
                                message: job.verificationBadgeLabel ?? 'Đã xác minh',
                                child: const Icon(
                                  Icons.verified_rounded,
                                  size: 15,
                                  color: AppColors.primary,
                                ),
                              ),
                            ],
                          ],
                        ),
                      ],
                    ),
                  ),
                  IconButton(
                    icon: Icon(
                      job.isSaved
                          ? Icons.bookmark_rounded
                          : Icons.bookmark_border_rounded,
                      color: job.isSaved
                          ? AppColors.primary
                          : AppColors.textMuted,
                    ),
                    onPressed: onToggleSave,
                    padding: EdgeInsets.zero,
                    constraints: const BoxConstraints(),
                  ),
                ],
              ),
              const SizedBox(height: 11),
              Wrap(
                spacing: 6,
                runSpacing: 6,
                children: [
                  if (job.urgent)
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 3.5),
                      decoration: BoxDecoration(
                        color: AppColors.urgentLight,
                        borderRadius: BorderRadius.circular(8),
                      ),
                      child: const Row(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          Icon(Icons.bolt_rounded,
                              size: 13.5, color: AppColors.urgent),
                          SizedBox(width: 2),
                          Text(
                            'Tuyển gấp',
                            style: TextStyle(
                              color: AppColors.urgent,
                              fontSize: 11,
                              fontWeight: FontWeight.w700,
                            ),
                          ),
                        ],
                      ),
                    ),
                  Container(
                    padding: const EdgeInsets.symmetric(
                        horizontal: 8, vertical: 3.5),
                    decoration: BoxDecoration(
                      color: AppColors.mist,
                      borderRadius: BorderRadius.circular(8),
                    ),
                    child: Text(
                      job.categoryName,
                      style: const TextStyle(
                        color: AppColors.textSecondary,
                        fontSize: 11,
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                  ),
                  if (job.isRemote)
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 3.5),
                      decoration: BoxDecoration(
                        color: AppColors.successLight,
                        borderRadius: BorderRadius.circular(8),
                      ),
                      child: const Text(
                        'Làm từ xa',
                        style: TextStyle(
                          color: AppColors.success,
                          fontSize: 11,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  if (job.jobType == 2 || job.jobType == 3)
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 3.5),
                      decoration: BoxDecoration(
                        color: AppColors.sky,
                        borderRadius: BorderRadius.circular(8),
                      ),
                      child: Text(
                        job.jobType == 2
                            ? 'Part-time định kỳ'
                            : 'Dự án / Freelance',
                        style: const TextStyle(
                          color: AppColors.primaryDark,
                          fontSize: 11,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  if (job.matchScore != null && job.matchScore! > 0)
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 3.5),
                      decoration: BoxDecoration(
                        color: AppColors.primaryContainer,
                        borderRadius: BorderRadius.circular(8),
                      ),
                      child: Text(
                        'Phù hợp ${job.matchScore!.round().clamp(0, 100)}%',
                        style: const TextStyle(
                          color: AppColors.primary,
                          fontSize: 11,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  if (isUnavailable)
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 3.5),
                      decoration: BoxDecoration(
                        color: AppColors.errorLight,
                        borderRadius: BorderRadius.circular(8),
                      ),
                      child: Text(
                        job.unavailableSavedJobLabel,
                        style: const TextStyle(
                          color: AppColors.error,
                          fontSize: 11,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  if (shiftLabel.isNotEmpty)
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 3.5),
                      decoration: BoxDecoration(
                        color: AppColors.snow,
                        borderRadius: BorderRadius.circular(8),
                        border: Border.all(color: AppColors.divider),
                      ),
                      child: Text(
                        shiftLabel,
                        style: const TextStyle(
                          color: AppColors.textSecondary,
                          fontSize: 11,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                    ),
                  if (job.scoreExplanation != null &&
                      job.scoreExplanation!.isScheduleApplicable &&
                      job.jobType != 3 &&
                      job.scoreExplanation!.scheduleScore < 1.0)
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 3.5),
                      decoration: BoxDecoration(
                        color: AppColors.warningLight,
                        borderRadius: BorderRadius.circular(8),
                      ),
                      child: const Text(
                        'Một phần ca trùng lịch',
                        style: TextStyle(
                          color: AppColors.sunDeep,
                          fontSize: 11,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                ],
              ),
              if (job.scoreExplanation != null) ...[
                const SizedBox(height: 6),
                Builder(
                  builder: (_) {
                    final exp = job.scoreExplanation!;
                    final isDistApplicable =
                        exp.isDistanceApplicable && !job.isRemote;
                    final isSchedApplicable =
                        exp.isScheduleApplicable && job.jobType != 3;
                    final isSalApplicable = exp.isSalaryApplicable;
                    final isCatApplicable = exp.isCategoryApplicable;
                    final items = <(String, bool)>[
                      (
                        isDistApplicable
                            ? '📍 Khoảng cách ${(exp.distanceScore * 100).round()}%'
                            : (job.isRemote ? '📍 Online' : '📍 Khoảng cách —'),
                        isDistApplicable,
                      ),
                      (
                        isSalApplicable
                            ? '💰 Lương ${(exp.salaryScore * 100).round()}%'
                            : '💰 Lương linh hoạt',
                        isSalApplicable,
                      ),
                      (
                        isCatApplicable
                            ? '🏷️ Ngành ${(exp.categoryScore * 100).round()}%'
                            : '🏷️ Mọi ngành',
                        isCatApplicable,
                      ),
                      (
                        isSchedApplicable
                            ? '⏰ Lịch ${(exp.scheduleScore * 100).round()}%'
                            : (exp.isSeekerScheduleMissing && job.jobType != 3
                                ? '⏰ Chưa đặt lịch'
                                : '⏰ Linh hoạt'),
                        isSchedApplicable,
                      ),
                    ];
                    return Wrap(
                      spacing: 6,
                      runSpacing: 4,
                      children: [
                        for (final item in items)
                          Container(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 6, vertical: 2),
                            decoration: BoxDecoration(
                              color: item.$2
                                  ? AppColors.snow
                                  : const Color(0xFFF8FAFC),
                              borderRadius: BorderRadius.circular(6),
                              border: Border.all(
                                color: item.$2
                                    ? AppColors.divider
                                    : const Color(0xFFE2E8F0),
                              ),
                            ),
                            child: Text(
                              item.$1,
                              style: TextStyle(
                                fontSize: 10,
                                fontWeight: item.$2
                                    ? FontWeight.w600
                                    : FontWeight.w500,
                                color: item.$2
                                    ? AppColors.textSecondary
                                    : AppColors.textMuted,
                              ),
                            ),
                          ),
                      ],
                    );
                  },
                ),
              ],
              if (job.matchHighlights.isNotEmpty) ...[
                const SizedBox(height: 8),
                Wrap(
                  spacing: 6,
                  runSpacing: 4,
                  children: [
                    for (final h in job.matchHighlights.take(3))
                      Container(
                        padding: const EdgeInsets.symmetric(
                            horizontal: 7, vertical: 2.5),
                        decoration: BoxDecoration(
                          color: AppColors.mint,
                          borderRadius: BorderRadius.circular(6),
                        ),
                        child: Text(
                          '✦ $h',
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: const TextStyle(
                            fontSize: 10.5,
                            fontWeight: FontWeight.w600,
                            color: AppColors.success,
                          ),
                        ),
                      ),
                  ],
                ),
              ],
              const SizedBox(height: 11),
              const Divider(height: 1, color: AppColors.divider),
              const SizedBox(height: 10),
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  Flexible(
                    child: Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        const Icon(Icons.payments_outlined,
                            size: 16, color: AppColors.primary),
                        const SizedBox(width: 5),
                        Flexible(
                          child: Text(
                            CurrencyFormatter.formatSalaryDisplay(
                              salaryDisplay: job.salaryDisplay,
                              salaryType: job.salaryType,
                              salary: job.salary,
                              salaryPerHour: job.salaryPerHour,
                            ),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 14,
                              fontWeight: FontWeight.w800,
                              color: AppColors.primary,
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Row(
                      mainAxisAlignment: MainAxisAlignment.end,
                      children: [
                        Icon(
                            job.isRemote
                                ? Icons.laptop_mac_rounded
                                : Icons.location_on_outlined,
                            size: 15,
                            color: job.isRemote
                                ? AppColors.success
                                : AppColors.textMuted),
                        const SizedBox(width: 2),
                        Flexible(
                          child: Text(
                            job.isRemote
                                ? 'Online / Từ xa'
                                : (job.distanceKm != null &&
                                        (job.scoreExplanation
                                                ?.isDistanceApplicable ??
                                            true))
                                    ? LocationService.formatDistance(
                                        job.distanceKm)
                                    : job.address.isNotEmpty
                                        ? job.address
                                        : 'Chưa rõ khoảng cách',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: TextStyle(
                              fontSize: 12,
                              color: job.isRemote
                                  ? AppColors.success
                                  : AppColors.textMuted,
                              fontWeight: job.isRemote
                                  ? FontWeight.w600
                                  : FontWeight.w500,
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
              if (!isUnavailable &&
                  canShowJobRoute(context,
                      isRemote: job.isRemote, jobType: job.jobType))
                Align(
                  alignment: Alignment.centerRight,
                  child: TextButton.icon(
                    key: Key('job-card-route-${job.id}'),
                    onPressed: () => openJobRoute(context, job.id),
                    icon: const Icon(Icons.alt_route_rounded, size: 16),
                    label: const Text(
                      'Xem đường đi',
                      style: TextStyle(
                          fontSize: 12, fontWeight: FontWeight.w800),
                    ),
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _buildPlaceholderLogo() {
    return Container(
      width: 48,
      height: 48,
      color: AppColors.sky,
      child: const Center(
        child: Icon(Icons.business_rounded, color: AppColors.primary, size: 22),
      ),
    );
  }
}
