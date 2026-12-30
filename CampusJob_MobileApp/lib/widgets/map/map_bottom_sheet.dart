import 'dart:ui' show PointerDeviceKind;
import 'package:flutter/gestures.dart' show DragStartBehavior;
import 'package:flutter/material.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../models/job_model.dart';
import '../../models/journey_models.dart';
import '../../providers/job_map_discovery_provider.dart';

typedef ShowRoute = void Function(JourneyOccurrenceEvaluationDto? occurrence);

/// Thẻ xem nhanh nổi gọn khi bấm ghim đơn (1 việc làm) trên bản đồ toàn màn hình.
class MapSinglePinPreviewCard extends StatelessWidget {
  final JobSummaryDto job;
  final JourneyJobEvaluationDto? journeyEval;
  final String travelMode;
  final VoidCallback onClose;
  final VoidCallback onCheckJourney;
  final VoidCallback onOpenDetail;

  /// Null là chưa biết ca: tính rồi chọn.
  final ShowRoute? onShowRoute;

  const MapSinglePinPreviewCard({
    super.key,
    required this.job,
    this.journeyEval,
    this.travelMode = 'moto',
    required this.onClose,
    required this.onCheckJourney,
    required this.onOpenDetail,
    this.onShowRoute,
  });

  @override
  Widget build(BuildContext context) {
    final salary = CurrencyFormatter.formatSalaryDisplay(
      salaryDisplay: job.salaryDisplay,
      salaryType: job.salaryType,
      salary: job.salary,
      salaryPerHour: job.salaryPerHour,
    );

    return Material(
      color: Colors.white,
      borderRadius: BorderRadius.circular(18),
      elevation: 10,
      shadowColor: const Color(0xFF0F172A).withValues(alpha: 0.25),
      child: Container(
        padding: const EdgeInsets.all(13),
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(18),
          border: Border.all(color: const Color(0xFFE2E8F0)),
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        '${job.address}${job.distanceKm != null ? ' · ${job.distanceKm!.toStringAsFixed(1)} km' : ''}',
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: const TextStyle(
                          fontSize: 11,
                          fontWeight: FontWeight.w500,
                          color: Color(0xFF64748B),
                        ),
                      ),
                      const SizedBox(height: 2),
                      Text(
                        job.title,
                        maxLines: 2,
                        overflow: TextOverflow.ellipsis,
                        style: const TextStyle(
                          fontSize: 14,
                          fontWeight: FontWeight.w800,
                          color: Color(0xFF0F172A),
                        ),
                      ),
                      const SizedBox(height: 4),
                      Wrap(
                        spacing: 6,
                        crossAxisAlignment: WrapCrossAlignment.center,
                        children: [
                          Text(
                            salary,
                            style: const TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w800,
                              color: Color(0xFF047857),
                            ),
                          ),
                          const Text('·',
                              style: TextStyle(color: Color(0xFF94A3B8))),
                          Text(
                            job.companyName,
                            style: const TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w600,
                              color: Color(0xFF475569),
                            ),
                          ),
                          if (job.isCompanyVerified)
                            const Icon(
                              Icons.verified_rounded,
                              size: 14,
                              color: AppColors.primary,
                            ),
                        ],
                      ),
                    ],
                  ),
                ),
                const SizedBox(width: 6),
                InkWell(
                  onTap: onClose,
                  borderRadius: BorderRadius.circular(999),
                  child: Container(
                    width: 28,
                    height: 28,
                    decoration: BoxDecoration(
                      shape: BoxShape.circle,
                      border: Border.all(color: const Color(0xFFE2E8F0)),
                    ),
                    alignment: Alignment.center,
                    child: const Icon(
                      Icons.close_rounded,
                      size: 16,
                      color: Color(0xFF64748B),
                    ),
                  ),
                ),
              ],
            ),
            if (journeyEval != null) ...[
              const SizedBox(height: 8),
              _JourneyInlineBadge(
                evaluation: journeyEval!,
                travelMode: travelMode,
              ),
            ],
            if (onShowRoute != null)
              _ShowRouteButtons(
                jobId: job.id,
                occurrences: journeyEval?.occurrences ?? const [],
                onShowRoute: onShowRoute!,
              ),
            const SizedBox(height: 10),
            Row(
              children: [
                Expanded(
                  child: OutlinedButton(
                    onPressed: onCheckJourney,
                    style: OutlinedButton.styleFrom(
                      backgroundColor: const Color(0xFFEEF4FF),
                      foregroundColor: AppColors.primary,
                      side: BorderSide(
                        color: AppColors.primary.withValues(alpha: 0.35),
                      ),
                      padding: const EdgeInsets.symmetric(vertical: 9),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(11),
                      ),
                    ),
                    child: const Text(
                      '⏱ Đi có kịp không?',
                      style:
                          TextStyle(fontSize: 12, fontWeight: FontWeight.w800),
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  flex: 2,
                  child: ElevatedButton(
                    onPressed: onOpenDetail,
                    style: ElevatedButton.styleFrom(
                      backgroundColor: AppColors.primary,
                      foregroundColor: Colors.white,
                      padding: const EdgeInsets.symmetric(vertical: 9),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(11),
                      ),
                    ),
                    child: const Text(
                      'Xem chi tiết →',
                      style:
                          TextStyle(fontSize: 12.5, fontWeight: FontWeight.w800),
                    ),
                  ),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

/// Bottom Sheet hợp nhất 3 nấc kéo (`DraggableScrollableSheet`) cho danh sách việc làm
/// và cả danh sách cụm đa việc khi chạm vào ghim có nhiều công việc cùng địa điểm.
class MapJobsBottomSheet extends StatelessWidget {
  final DraggableScrollableController controller;
  final JobMapDiscoveryProvider provider;
  final ValueChanged<JobSummaryDto> onOpenJob;
  final ValueChanged<int> onCheckJourneyForJob;
  final void Function(int jobId, JourneyOccurrenceEvaluationDto? occurrence)?
      onShowRouteForJob;

  const MapJobsBottomSheet({
    super.key,
    required this.controller,
    required this.provider,
    required this.onOpenJob,
    required this.onCheckJourneyForJob,
    this.onShowRouteForJob,
  });

  static const double _midSnapSize = 0.42;
  static const double _maxSnapSize = 0.84;

  void _animateTo(double target) {
    if (!controller.isAttached) return;
    controller.animateTo(
      target,
      duration: const Duration(milliseconds: 220),
      curve: Curves.easeOutCubic,
    );
  }

  void _handleHeaderTap(double minSize) {
    if (!controller.isAttached) return;
    final current = controller.size;
    if (current < _midSnapSize - 0.06) {
      _animateTo(_midSnapSize);
    } else if (current < _maxSnapSize - 0.08) {
      _animateTo(_maxSnapSize);
    } else {
      _animateTo(minSize);
    }
  }

  void _handleHeaderDragUpdate(
    DragUpdateDetails details,
    double maxHeight,
    double minSize,
  ) {
    if (!controller.isAttached || maxHeight <= 0) return;
    final next =
        (controller.size - details.delta.dy / maxHeight).clamp(minSize, _maxSnapSize);
    controller.jumpTo(next);
  }

  void _handleHeaderDragEnd(DragEndDetails details, double minSize) {
    if (!controller.isAttached) return;
    final velocity = details.primaryVelocity ?? 0;
    final current = controller.size;

    if (velocity < -260) {
      _animateTo(current < _midSnapSize - 0.04 ? _midSnapSize : _maxSnapSize);
      return;
    }
    if (velocity > 260) {
      _animateTo(current > _midSnapSize + 0.04 ? _midSnapSize : minSize);
      return;
    }

    final stops = [minSize, _midSnapSize, _maxSnapSize];
    double nearest = stops.first;
    double bestDist = (current - nearest).abs();
    for (final stop in stops.skip(1)) {
      final d = (current - stop).abs();
      if (d < bestDist) {
        bestDist = d;
        nearest = stop;
      }
    }
    _animateTo(nearest);
  }

  @override
  Widget build(BuildContext context) {
    final multiPin = provider.hasMultiJobPinSelected
        ? provider.selectedPinDetail
        : null;
    final items = provider.displayedSheetItems;
    final evalMap = provider.journeyEvaluationMap;

    return LayoutBuilder(
      builder: (context, constraints) {
        final maxHeight = constraints.maxHeight > 0 ? constraints.maxHeight : 640.0;
        final minSize = (74.0 / maxHeight).clamp(0.10, 0.24);

        return DraggableScrollableSheet(
          controller: controller,
          initialChildSize: minSize,
          minChildSize: minSize,
          maxChildSize: _maxSnapSize,
          snap: true,
          snapSizes: [minSize, _midSnapSize, _maxSnapSize],
          builder: (context, scrollController) {
            return Container(
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius:
                    const BorderRadius.vertical(top: Radius.circular(22)),
                border: const Border(
                  top: BorderSide(color: Color(0xFFE2E8F0)),
                ),
                boxShadow: [
                  BoxShadow(
                    color: const Color(0xFF0F172A).withValues(alpha: 0.18),
                    blurRadius: 24,
                    offset: const Offset(0, -6),
                  ),
                ],
              ),
              child: Column(
                children: [
                  // Tay nắm kéo trực tiếp (hỗ trợ cả chuột Desktop/Web lẫn chạm Mobile) + chạm để mở/thu gọn
                  MouseRegion(
                    cursor: SystemMouseCursors.grab,
                    child: GestureDetector(
                      key: const ValueKey('map-bottom-sheet-handle'),
                      behavior: HitTestBehavior.opaque,
                      dragStartBehavior: DragStartBehavior.down,
                      onTap: () => _handleHeaderTap(minSize),
                      onVerticalDragUpdate: (details) =>
                          _handleHeaderDragUpdate(details, maxHeight, minSize),
                      onVerticalDragEnd: (details) =>
                          _handleHeaderDragEnd(details, minSize),
                      child: SizedBox(
                        width: double.infinity,
                        child: Column(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            const SizedBox(height: 9),
                            Container(
                              width: 40,
                              height: 4,
                              decoration: BoxDecoration(
                                color: const Color(0xFFCBD5E1),
                                borderRadius: BorderRadius.circular(999),
                              ),
                            ),
                            Padding(
                              padding:
                                  const EdgeInsets.fromLTRB(16, 10, 16, 12),
                              child: multiPin != null
                                  ? Row(
                                      mainAxisAlignment:
                                          MainAxisAlignment.center,
                                      children: [
                                        Flexible(
                                          child: Text(
                                            '📍 ${multiPin.jobCount} việc tại ${multiPin.items.isNotEmpty ? multiPin.items.first.address.split(',').first : 'địa điểm này'}',
                                            maxLines: 1,
                                            overflow: TextOverflow.ellipsis,
                                            style: const TextStyle(
                                              fontSize: 13.5,
                                              fontWeight: FontWeight.w800,
                                              color: Color(0xFF0F172A),
                                            ),
                                          ),
                                        ),
                                        const SizedBox(width: 8),
                                        InkWell(
                                          onTap: provider.closeSelectedPin,
                                          borderRadius:
                                              BorderRadius.circular(999),
                                          child: Container(
                                            padding: const EdgeInsets.symmetric(
                                              horizontal: 10,
                                              vertical: 4,
                                            ),
                                            decoration: BoxDecoration(
                                              color: const Color(0xFFEEF4FF),
                                              borderRadius:
                                                  BorderRadius.circular(999),
                                              border: Border.all(
                                                color: AppColors.primary
                                                    .withValues(alpha: 0.3),
                                              ),
                                            ),
                                            child: Text(
                                              '← Tất cả (${provider.totals.jobCount})',
                                              style: const TextStyle(
                                                fontSize: 11,
                                                fontWeight: FontWeight.w800,
                                                color: AppColors.primary,
                                              ),
                                            ),
                                          ),
                                        ),
                                      ],
                                    )
                                  : ListenableBuilder(
                                      listenable: controller,
                                      builder: (context, _) {
                                        final isExpanded =
                                            controller.isAttached &&
                                                controller.size > minSize + 0.08;
                                        return Row(
                                          mainAxisAlignment:
                                              MainAxisAlignment.center,
                                          children: [
                                            Flexible(
                                              child: Text(
                                                provider.searching
                                                    ? 'Đang tải việc làm…'
                                                    : '${provider.totals.jobCount} việc làm trong khu vực này',
                                                textAlign: TextAlign.center,
                                                maxLines: 1,
                                                overflow: TextOverflow.ellipsis,
                                                style: const TextStyle(
                                                  fontSize: 14,
                                                  fontWeight: FontWeight.w800,
                                                  color: Color(0xFF0F172A),
                                                ),
                                              ),
                                            ),
                                            if (provider
                                                    .totals.remoteJobCount >
                                                0) ...[
                                              const SizedBox(width: 6),
                                              Container(
                                                padding:
                                                    const EdgeInsets.symmetric(
                                                  horizontal: 7,
                                                  vertical: 2,
                                                ),
                                                decoration: BoxDecoration(
                                                  color:
                                                      const Color(0xFFECFDF5),
                                                  borderRadius:
                                                      BorderRadius.circular(
                                                          999),
                                                ),
                                                child: Text(
                                                  '+${provider.totals.remoteJobCount} Online',
                                                  style: const TextStyle(
                                                    fontSize: 10,
                                                    fontWeight: FontWeight.w700,
                                                    color: Color(0xFF047857),
                                                  ),
                                                ),
                                              ),
                                            ],
                                            const SizedBox(width: 4),
                                            Icon(
                                              isExpanded
                                                  ? Icons
                                                      .keyboard_arrow_down_rounded
                                                  : Icons
                                                      .keyboard_arrow_up_rounded,
                                              size: 20,
                                              color: const Color(0xFF64748B),
                                            ),
                                          ],
                                        );
                                      },
                                    ),
                            ),
                            const Divider(height: 1, color: Color(0xFFF1F5F9)),
                          ],
                        ),
                      ),
                    ),
                  ),

                  // Nội dung danh sách bên trong (kéo được cả chuột lẫn cảm ứng kể cả khi danh sách ngắn)
                  Expanded(
                    child: ScrollConfiguration(
                      behavior: ScrollConfiguration.of(context).copyWith(
                        dragDevices: const {
                          PointerDeviceKind.touch,
                          PointerDeviceKind.mouse,
                          PointerDeviceKind.stylus,
                          PointerDeviceKind.invertedStylus,
                          PointerDeviceKind.trackpad,
                        },
                      ),
                      child: CustomScrollView(
                        controller: scrollController,
                        physics: const AlwaysScrollableScrollPhysics(),
                        slivers: [
                          // Thanh sắp xếp & lọc đạt mốc bắt buộc
                          SliverToBoxAdapter(
                            child: Padding(
                              padding: const EdgeInsets.fromLTRB(16, 8, 16, 6),
                              child: Row(
                                children: [
                                  if (provider.isJourneyActive &&
                                      provider.journeyResult?.afterShift !=
                                          null)
                                    Expanded(
                                      child: InkWell(
                                        onTap: () =>
                                            provider.setOnlyRequiredJourney(
                                          !provider.onlyRequiredJourney,
                                        ),
                                        child: Row(
                                          mainAxisSize: MainAxisSize.min,
                                          children: [
                                            SizedBox(
                                              width: 20,
                                              height: 20,
                                              child: Checkbox(
                                                value: provider
                                                    .onlyRequiredJourney,
                                                onChanged: (v) => provider
                                                    .setOnlyRequiredJourney(
                                                  v == true,
                                                ),
                                                materialTapTargetSize:
                                                    MaterialTapTargetSize
                                                        .shrinkWrap,
                                              ),
                                            ),
                                            const SizedBox(width: 6),
                                            const Flexible(
                                              child: Text(
                                                'Chỉ hiện ca kịp mốc bắt buộc',
                                                style: TextStyle(
                                                  fontSize: 11.5,
                                                  fontWeight: FontWeight.w600,
                                                ),
                                              ),
                                            ),
                                          ],
                                        ),
                                      ),
                                    )
                                  else
                                    const Spacer(),
                                  if (multiPin == null) ...[
                                    const Text(
                                      'Sắp xếp: ',
                                      style: TextStyle(
                                        fontSize: 11.5,
                                        color: Color(0xFF64748B),
                                      ),
                                    ),
                                    DropdownButton<String>(
                                      value: provider.sortBy,
                                      isDense: true,
                                      underline: const SizedBox.shrink(),
                                      style: const TextStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w700,
                                        color: Color(0xFF0F172A),
                                      ),
                                      items: const [
                                        DropdownMenuItem(
                                          value: 'createdAt',
                                          child: Text('Mới nhất'),
                                        ),
                                        DropdownMenuItem(
                                          value: 'salary',
                                          child: Text('Lương cao nhất'),
                                        ),
                                      ],
                                      onChanged: (val) {
                                        if (val != null) {
                                          provider.setSortBy(val);
                                        }
                                      },
                                    ),
                                  ],
                                ],
                              ),
                            ),
                          ),

                          if (items.isEmpty)
                            const SliverToBoxAdapter(
                              child: Padding(
                                padding: EdgeInsets.symmetric(
                                    horizontal: 20, vertical: 28),
                                child: Text(
                                  'Chưa có việc làm còn chỗ khớp với điều kiện đang chọn trong vùng này.',
                                  textAlign: TextAlign.center,
                                  style: TextStyle(
                                      fontSize: 13, color: Color(0xFF64748B)),
                                ),
                              ),
                            )
                          else
                            SliverPadding(
                              padding:
                                  const EdgeInsets.fromLTRB(14, 4, 14, 12),
                              sliver: SliverList.separated(
                                itemCount: items.length,
                                separatorBuilder: (_, _) =>
                                    const SizedBox(height: 10),
                                itemBuilder: (context, index) {
                                  final job = items[index];
                                  return _MapSheetJobCard(
                                    job: job,
                                    journeyEval: evalMap[job.id],
                                    travelMode: provider.journeyTravelMode,
                                    onTap: () => onOpenJob(job),
                                    onCheckJourney: () =>
                                        onCheckJourneyForJob(job.id),
                                    onShowRoute: onShowRouteForJob == null
                                        ? null
                                        : (occurrence) => onShowRouteForJob!(
                                            job.id, occurrence),
                                  );
                                },
                              ),
                            ),

                          // Phân trang khi có nhiều trang và không đang xem cụm đa việc
                          if (multiPin == null && provider.totalPages > 1)
                            SliverToBoxAdapter(
                              child: Padding(
                                padding:
                                    const EdgeInsets.fromLTRB(16, 4, 16, 20),
                                child: Row(
                                  mainAxisAlignment:
                                      MainAxisAlignment.spaceBetween,
                                  children: [
                                    OutlinedButton(
                                      onPressed: provider.page > 1
                                          ? () => provider
                                              .goToPage(provider.page - 1)
                                          : null,
                                      child: const Text('← Trang trước',
                                          style: TextStyle(fontSize: 12)),
                                    ),
                                    Text(
                                      'Trang ${provider.page} / ${provider.totalPages}',
                                      style: const TextStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w700,
                                        color: Color(0xFF475569),
                                      ),
                                    ),
                                    OutlinedButton(
                                      onPressed: provider.page <
                                              provider.totalPages
                                          ? () => provider
                                              .goToPage(provider.page + 1)
                                          : null,
                                      child: const Text('Trang sau →',
                                          style: TextStyle(fontSize: 12)),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                        ],
                      ),
                    ),
                  ),
                ],
              ),
            );
          },
        );
      },
    );
  }
}

class _MapSheetJobCard extends StatelessWidget {
  final JobSummaryDto job;
  final JourneyJobEvaluationDto? journeyEval;
  final String travelMode;
  final VoidCallback onTap;
  final VoidCallback onCheckJourney;
  final ShowRoute? onShowRoute;

  const _MapSheetJobCard({
    required this.job,
    this.journeyEval,
    required this.travelMode,
    required this.onTap,
    required this.onCheckJourney,
    this.onShowRoute,
  });

  @override
  Widget build(BuildContext context) {
    final salary = CurrencyFormatter.formatSalaryDisplay(
      salaryDisplay: job.salaryDisplay,
      salaryType: job.salaryType,
      salary: job.salary,
      salaryPerHour: job.salaryPerHour,
    );
    final typeLabel = job.jobType == 2
        ? 'Lịch cố định tuần'
        : job.jobType == 3
            ? 'Theo dự án'
            : 'Ca lẻ linh hoạt';

    return Material(
      color: Colors.white,
      borderRadius: BorderRadius.circular(16),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(16),
        child: Container(
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(16),
            border: Border.all(color: const Color(0xFFE2E8F0)),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Wrap(
                          spacing: 6,
                          runSpacing: 4,
                          children: [
                            if (job.urgent)
                              Container(
                                padding: const EdgeInsets.symmetric(
                                  horizontal: 6,
                                  vertical: 2,
                                ),
                                decoration: BoxDecoration(
                                  color: const Color(0xFFFEE2E2),
                                  borderRadius: BorderRadius.circular(6),
                                ),
                                child: const Text(
                                  'GẤP',
                                  style: TextStyle(
                                    fontSize: 9.5,
                                    fontWeight: FontWeight.w800,
                                    color: Color(0xFFB91C1C),
                                  ),
                                ),
                              ),
                            Container(
                              padding: const EdgeInsets.symmetric(
                                horizontal: 6,
                                vertical: 2,
                              ),
                              decoration: BoxDecoration(
                                color: const Color(0xFFEEF4FF),
                                borderRadius: BorderRadius.circular(6),
                              ),
                              child: Text(
                                typeLabel,
                                style: const TextStyle(
                                  fontSize: 9.5,
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.primary,
                                ),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 5),
                        Text(
                          job.title,
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                          style: const TextStyle(
                            fontSize: 13.5,
                            fontWeight: FontWeight.w800,
                            color: Color(0xFF0F172A),
                          ),
                        ),
                        const SizedBox(height: 3),
                        Row(
                          children: [
                            Flexible(
                              child: Text(
                                job.companyName,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontSize: 12,
                                  fontWeight: FontWeight.w600,
                                  color: Color(0xFF475569),
                                ),
                              ),
                            ),
                            if (job.isCompanyVerified) ...[
                              const SizedBox(width: 4),
                              const Icon(
                                Icons.verified_rounded,
                                size: 13,
                                color: AppColors.primary,
                              ),
                            ],
                          ],
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(width: 10),
                  Column(
                    crossAxisAlignment: CrossAxisAlignment.end,
                    children: [
                      Text(
                        salary,
                        style: const TextStyle(
                          fontSize: 13,
                          fontWeight: FontWeight.w800,
                          color: Color(0xFF047857),
                        ),
                      ),
                      if (job.distanceKm != null) ...[
                        const SizedBox(height: 3),
                        Text(
                          'Cách ${job.distanceKm!.toStringAsFixed(1)} km',
                          style: const TextStyle(
                            fontSize: 11,
                            fontWeight: FontWeight.w600,
                            color: Color(0xFF64748B),
                          ),
                        ),
                      ],
                    ],
                  ),
                ],
              ),
              const SizedBox(height: 5),
              Text(
                job.address,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(
                  fontSize: 11.5,
                  color: Color(0xFF64748B),
                ),
              ),
              if (journeyEval != null) ...[
                const SizedBox(height: 8),
                _JourneyInlineBadge(
                  evaluation: journeyEval!,
                  travelMode: travelMode,
                ),
                if (onShowRoute != null)
                  _ShowRouteButtons(
                    jobId: job.id,
                    occurrences: journeyEval!.occurrences,
                    onShowRoute: onShowRoute!,
                  ),
              ] else ...[
                const SizedBox(height: 8),
                Align(
                  alignment: Alignment.centerRight,
                  child: Wrap(
                    spacing: 8,
                    crossAxisAlignment: WrapCrossAlignment.center,
                    children: [
                    if (onShowRoute != null)
                      _ShowRouteButtons(
                        jobId: job.id,
                        occurrences: const [],
                        onShowRoute: onShowRoute!,
                      ),
                    InkWell(
                    onTap: onCheckJourney,
                    borderRadius: BorderRadius.circular(8),
                    child: Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 9,
                        vertical: 4,
                      ),
                      decoration: BoxDecoration(
                        color: const Color(0xFFEEF4FF),
                        borderRadius: BorderRadius.circular(8),
                      ),
                      child: const Text(
                        '⏱ Kiểm tra kịp ca?',
                        style: TextStyle(
                          fontSize: 11,
                          fontWeight: FontWeight.w700,
                          color: AppColors.primary,
                        ),
                      ),
                    ),
                  ),
                    ],
                  ),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

/// "Xem đường đi" cho từng ca đã tính; chưa tính thì một nút chung.
class _ShowRouteButtons extends StatelessWidget {
  const _ShowRouteButtons({
    required this.jobId,
    required this.occurrences,
    required this.onShowRoute,
  });

  final int jobId;
  final List<JourneyOccurrenceEvaluationDto> occurrences;
  final ShowRoute onShowRoute;

  Widget _button(String keySuffix, String label,
          JourneyOccurrenceEvaluationDto? occurrence) =>
      TextButton.icon(
        key: Key('show-route-$jobId$keySuffix'),
        onPressed: () => onShowRoute(occurrence),
        icon: const Icon(Icons.alt_route_rounded, size: 15),
        label: Text(
          label,
          style: const TextStyle(fontSize: 11.5, fontWeight: FontWeight.w800),
        ),
        style: TextButton.styleFrom(
          foregroundColor: AppColors.primary,
          padding: const EdgeInsets.symmetric(horizontal: 6),
        ),
      );

  @override
  Widget build(BuildContext context) {
    if (occurrences.length <= 1) {
      return _button('', 'Xem đường đi', occurrences.firstOrNull);
    }
    return Wrap(
      spacing: 4,
      children: [
        for (final item in occurrences)
          _button(
            '-${item.shiftRef}-${item.workDate}',
            'Xem đường đi · ${formatShiftSpanHHmm(item.startTime, item.endTime)}',
            item,
          ),
      ],
    );
  }
}

class _JourneyInlineBadge extends StatelessWidget {
  final JourneyJobEvaluationDto evaluation;
  final String travelMode;

  const _JourneyInlineBadge({
    required this.evaluation,
    required this.travelMode,
  });

  @override
  Widget build(BuildContext context) {
    final meta = getJourneyVerdictMeta(
      evaluation.summaryVerdict,
      basis: evaluation.outboundLeg?.basis ?? 'Baseline',
      lateMinutes: evaluation.occurrences.isNotEmpty
          ? evaluation.occurrences.first.lateMinutes
          : null,
    );
    final travelText =
        formatLegTravelSummary(evaluation.outboundLeg, travelMode: travelMode);
    final occ = evaluation.occurrences.isNotEmpty
        ? evaluation.occurrences.first
        : null;

    return Container(
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
      decoration: BoxDecoration(
        color: meta.bgColor.withValues(alpha: 0.65),
        borderRadius: BorderRadius.circular(10),
        border: Border.all(color: meta.borderColor),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Text(
                '${meta.icon} ${meta.label}',
                style: TextStyle(
                  fontSize: 11.5,
                  fontWeight: FontWeight.w800,
                  color: meta.textColor,
                ),
              ),
              const Spacer(),
              Text(
                travelText,
                style: TextStyle(
                  fontSize: 11,
                  fontWeight: FontWeight.w600,
                  color: meta.textColor,
                ),
              ),
            ],
          ),
          if (occ != null && occ.reasonText.isNotEmpty) ...[
            const SizedBox(height: 2),
            Text(
              'Ca ${formatShiftSpanHHmm(occ.startTime, occ.endTime)}: ${occ.reasonText}',
              maxLines: 2,
              overflow: TextOverflow.ellipsis,
              style: TextStyle(
                fontSize: 11,
                color: meta.textColor.withValues(alpha: 0.9),
              ),
            ),
          ],
        ],
      ),
    );
  }
}
