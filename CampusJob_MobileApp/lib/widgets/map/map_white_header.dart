import 'package:flutter/material.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/map_zoom_clusterer.dart';
import '../../models/job_discovery_models.dart';
import '../../models/preference_model.dart';
import '../../providers/job_map_discovery_provider.dart';

/// Header nền trắng 2 hàng gọn gàng trên đầu bản đồ toàn màn hình:
/// - Hàng 1: Nút quay lại ← + Thanh tìm kiếm hợp nhất lớn (nền xám mềm) + Nút Lọc 🎛️
/// - Hàng 2: Dải chip cuộn ngang (Quanh trường, Kịp giờ làm?, Tuyển gấp, Ca tối, Mức lương & tất cả nhóm ngành)
class MapWhiteHeader extends StatelessWidget {
  final JobMapDiscoveryProvider provider;
  final List<CategoryOptionDto> categories;
  final VoidCallback onBack;
  final VoidCallback onOpenSearch;
  final VoidCallback onOpenAdvancedFilters;
  final VoidCallback onOpenCampusSheet;
  final VoidCallback onOpenJourneySheet;
  final VoidCallback onOpenSalarySheet;

  const MapWhiteHeader({
    super.key,
    required this.provider,
    required this.categories,
    required this.onBack,
    required this.onOpenSearch,
    required this.onOpenAdvancedFilters,
    required this.onOpenCampusSheet,
    required this.onOpenJourneySheet,
    required this.onOpenSalarySheet,
  });

  String _payChipLabel(String pay) {
    switch (pay) {
      case 'low':
        return '💰 Dưới 25K/h';
      case 'mid':
        return '💰 25K – 40K/h';
      case 'high':
        return '💰 Trên 40K/h';
      default:
        return '💰 Mọi mức lương';
    }
  }

  @override
  Widget build(BuildContext context) {
    final isRadiusCampusOrHome =
        provider.geoMode == JobDiscoveryGeoMode.radius &&
            (provider.originKind == 'campus' || provider.originKind == 'home');
    final journeyCounts = provider.journeyVerdictCounts;
    final journeyActive = provider.isJourneyActive;
    final filterCount = provider.activeFilterCount;

    final searchHint = provider.keyword.trim().isNotEmpty
        ? provider.keyword.trim()
        : (provider.hasCustomScope
            ? provider.appliedScope.scopeLabel
            : 'Tìm việc làm, Quận cũ / Phường mới, Trường ĐH…');

    return Container(
      decoration: BoxDecoration(
        color: Colors.white,
        border: Border(
          bottom: BorderSide(
            color: const Color(0xFFE2E8F0).withValues(alpha: 0.9),
          ),
        ),
        boxShadow: [
          BoxShadow(
            color: const Color(0xFF0F172A).withValues(alpha: 0.06),
            blurRadius: 10,
            offset: const Offset(0, 3),
          ),
        ],
      ),
      child: SafeArea(
        bottom: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(10, 8, 12, 9),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              // HÀNG 1: ← + THANH TÌM KIẾM HỢP NHẤT LỚN + NÚT LỌC
              Row(
                children: [
                  SizedBox(
                    width: 40,
                    height: 44,
                    child: IconButton(
                      onPressed: onBack,
                      tooltip: 'Quay lại',
                      padding: EdgeInsets.zero,
                      icon: const Icon(
                        Icons.arrow_back_rounded,
                        color: Color(0xFF1E293B),
                        size: 22,
                      ),
                    ),
                  ),
                  const SizedBox(width: 4),
                  Expanded(
                    child: GestureDetector(
                      onTap: onOpenSearch,
                      child: Container(
                        height: 46,
                        padding: const EdgeInsets.symmetric(horizontal: 13),
                        decoration: BoxDecoration(
                          color: const Color(0xFFF4F5F7),
                          borderRadius: BorderRadius.circular(15),
                          border: Border.all(
                            color: const Color(0xFFE2E8F0),
                          ),
                        ),
                        child: Row(
                          children: [
                            const Icon(
                              Icons.search_rounded,
                              size: 20,
                              color: Color(0xFF64748B),
                            ),
                            const SizedBox(width: 8),
                            Expanded(
                              child: Text(
                                searchHint,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: TextStyle(
                                  fontSize: 13.5,
                                  fontWeight: provider.keyword.trim().isNotEmpty ||
                                          provider.hasCustomScope
                                      ? FontWeight.w600
                                      : FontWeight.w500,
                                  color: provider.keyword.trim().isNotEmpty ||
                                          provider.hasCustomScope
                                      ? const Color(0xFF0F172A)
                                      : const Color(0xFF64748B),
                                ),
                              ),
                            ),
                            if (provider.keyword.trim().isNotEmpty)
                              GestureDetector(
                                onTap: () => provider.updateKeyword(''),
                                child: const Padding(
                                  padding: EdgeInsets.only(left: 4),
                                  child: Icon(
                                    Icons.close_rounded,
                                    size: 18,
                                    color: Color(0xFF64748B),
                                  ),
                                ),
                              ),
                          ],
                        ),
                      ),
                    ),
                  ),
                  const SizedBox(width: 8),
                  InkWell(
                    onTap: onOpenAdvancedFilters,
                    borderRadius: BorderRadius.circular(14),
                    child: Container(
                      height: 46,
                      padding: const EdgeInsets.symmetric(horizontal: 11),
                      decoration: BoxDecoration(
                        color: filterCount > 0
                            ? const Color(0xFFEEF4FF)
                            : Colors.white,
                        borderRadius: BorderRadius.circular(14),
                        border: Border.all(
                          color: filterCount > 0
                              ? AppColors.primary
                              : const Color(0xFFE2E8F0),
                        ),
                      ),
                      child: Row(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          Icon(
                            Icons.tune_rounded,
                            size: 18,
                            color: filterCount > 0
                                ? AppColors.primary
                                : const Color(0xFF334155),
                          ),
                          const SizedBox(width: 4),
                          Text(
                            'Lọc',
                            style: TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w700,
                              color: filterCount > 0
                                  ? AppColors.primary
                                  : const Color(0xFF334155),
                            ),
                          ),
                          if (filterCount > 0) ...[
                            const SizedBox(width: 4),
                            Container(
                              constraints: const BoxConstraints(
                                minWidth: 18,
                                minHeight: 18,
                              ),
                              padding:
                                  const EdgeInsets.symmetric(horizontal: 4),
                              decoration: const BoxDecoration(
                                color: AppColors.primary,
                                shape: BoxShape.circle,
                              ),
                              alignment: Alignment.center,
                              child: Text(
                                '$filterCount',
                                style: const TextStyle(
                                  color: Colors.white,
                                  fontSize: 10,
                                  fontWeight: FontWeight.w800,
                                ),
                              ),
                            ),
                          ],
                        ],
                      ),
                    ),
                  ),
                ],
              ),

              const SizedBox(height: 9),

              // HÀNG 2: DẢI CHIP LỌC NHANH + TẤT CẢ NHÓM NGÀNH TRÊN NỀN TRẮNG
              SizedBox(
                height: 34,
                child: ListView(
                  scrollDirection: Axis.horizontal,
                  padding: const EdgeInsets.only(left: 4, right: 4),
                  children: [
                    _MapFilterChip(
                      label: '🏫 Quanh trường ▾',
                      active: isRadiusCampusOrHome,
                      onTap: onOpenCampusSheet,
                    ),
                    const SizedBox(width: 7),
                    _MapFilterChip(
                      label: journeyActive
                          ? '⏱ ${journeyCounts.onTime} kịp giờ${journeyCounts.shortBuffer > 0 ? ' · ${journeyCounts.shortBuffer} sát' : ''}'
                          : '⏱ Kịp giờ làm?',
                      active: journeyActive,
                      tintBlue: !journeyActive,
                      onTap: onOpenJourneySheet,
                    ),
                    const SizedBox(width: 7),
                    _MapFilterChip(
                      label: '⚡ Tuyển gấp',
                      active: provider.onlyUrgent,
                      activeColor: const Color(0xFFDC2626),
                      onTap: () => provider.toggleUrgent(),
                    ),
                    const SizedBox(width: 7),
                    _MapFilterChip(
                      label: '🌙 Ca tối',
                      active: provider.onlyEvening,
                      activeColor: const Color(0xFF4F46E5),
                      onTap: () => provider.toggleEvening(),
                    ),
                    const SizedBox(width: 7),
                    _MapFilterChip(
                      label: '${_payChipLabel(provider.pay)} ▾',
                      active: provider.pay.isNotEmpty,
                      onTap: onOpenSalarySheet,
                    ),
                    for (final cat in categories) ...[
                      const SizedBox(width: 7),
                      _MapFilterChip(
                        label:
                            '${categoryEmoji(cat.name)} ${cat.name.split(' - ').first}',
                        active: provider.categoryId == cat.categoryId,
                        onTap: () => provider.setCategory(cat.categoryId),
                      ),
                    ],
                    if (filterCount > 0) ...[
                      const SizedBox(width: 7),
                      _MapFilterChip(
                        label: '× Xóa lọc',
                        active: false,
                        muted: true,
                        onTap: () => provider.resetAllFilters(),
                      ),
                    ],
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _MapFilterChip extends StatelessWidget {
  final String label;
  final bool active;
  final bool tintBlue;
  final bool muted;
  final Color activeColor;
  final VoidCallback onTap;

  const _MapFilterChip({
    required this.label,
    required this.active,
    this.tintBlue = false,
    this.muted = false,
    this.activeColor = AppColors.primary,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    final bg = active
        ? activeColor
        : tintBlue
            ? const Color(0xFFEEF4FF)
            : muted
                ? const Color(0xFFF8FAFC)
                : Colors.white;
    final border = active
        ? activeColor
        : tintBlue
            ? AppColors.primary.withValues(alpha: 0.32)
            : const Color(0xFFE2E8F0);
    final fg = active
        ? Colors.white
        : tintBlue
            ? AppColors.primary
            : muted
                ? const Color(0xFF475569)
                : const Color(0xFF334155);

    return Material(
      color: bg,
      borderRadius: BorderRadius.circular(999),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(999),
        child: Container(
          padding: const EdgeInsets.symmetric(horizontal: 12),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(999),
            border: Border.all(color: border),
          ),
          alignment: Alignment.center,
          child: Text(
            label,
            style: TextStyle(
              fontSize: 12,
              fontWeight: FontWeight.w700,
              color: fg,
            ),
          ),
        ),
      ),
    );
  }
}
