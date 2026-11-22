import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../models/recruiter_model.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/recruiter_ui_kit.dart';
import '../../widgets/status_badge.dart';
import 'recruiter_candidate_detail_screen.dart';

class RecruiterCandidatesScreen extends StatefulWidget {
  final int? initialJobId;
  final String? initialJobTitle;
  final int? initialShiftId;

  const RecruiterCandidatesScreen({
    super.key,
    this.initialJobId,
    this.initialJobTitle,
    this.initialShiftId,
  });

  @override
  State<RecruiterCandidatesScreen> createState() =>
      _RecruiterCandidatesScreenState();
}

class _RecruiterCandidatesScreenState extends State<RecruiterCandidatesScreen> {
  final _searchController = TextEditingController();
  int? _selectedJobId;
  int? _selectedShiftId;
  int? _selectedRecurringShiftId;
  String _selectedStatus = 'ALL';
  String _sortBy = 'NEWEST'; // NEWEST | AI_SCORE | RATING
  final Set<int> _selectedCriterionIds = <int>{};
  String _matchMode = 'AND';
  bool _onlyRequiredMatched = false;
  final Set<String> _expandedGroupKeys = <String>{};
  bool? _showAdvancedFiltersOverride;

  static const List<({String key, String label})> _statusFilters = [
    (key: 'ALL', label: 'Tất cả'),
    (key: 'PENDING', label: 'Chờ duyệt'),
    (key: 'OFFERED', label: 'Đã gửi lời mời'),
    (key: 'CONFIRMED', label: 'Đã xác nhận'),
    (key: 'COMPLETED', label: 'Hoàn thành'),
    (key: 'NO_SHOW', label: 'Vắng mặt'),
    (key: 'REJECTED', label: 'Không phù hợp'),
    (key: 'DECLINED', label: 'Ứng viên từ chối'),
    (key: 'OFFER_EXPIRED', label: 'Hết hạn lời mời'),
    (key: 'WITHDRAWN', label: 'Đã rút đơn'),
    (key: 'CANCELLED_CONFLICT', label: 'Trùng lịch'),
  ];

  static const List<({String key, String label})> _sortOptions = [
    (key: 'NEWEST', label: 'Mới nhất'),
    (key: 'AI_SCORE', label: 'Điểm AI cao nhất'),
    (key: 'RATING', label: 'Đánh giá cao nhất'),
  ];

  @override
  void initState() {
    super.initState();
    _selectedJobId = widget.initialJobId;
    _selectedShiftId = widget.initialShiftId;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadData();
    });
  }

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  Future<void> _loadData() async {
    final rec = context.read<RecruiterProvider>();
    await rec.fetchMyJobs();
    if (_selectedJobId != null) {
      await Future.wait([
        rec.fetchJobManageDetail(_selectedJobId!),
        rec.fetchCandidates(
          jobId: _selectedJobId,
          shiftId: _selectedShiftId,
          recurringShiftId: _selectedRecurringShiftId,
          status: _selectedStatus,
          keyword: _searchController.text,
          matchedCriterionIds: _selectedCriterionIds.toList(),
          matchMode: _matchMode,
          onlyRequiredCriteriaMatched: _onlyRequiredMatched,
        ),
      ]);
    } else {
      await rec.fetchCandidates(
        jobId: null,
        status: _selectedStatus,
        keyword: _searchController.text,
      );
    }
  }

  Future<void> _reloadCandidates() async {
    await context.read<RecruiterProvider>().fetchCandidates(
          jobId: _selectedJobId,
          shiftId: _selectedShiftId,
          recurringShiftId: _selectedRecurringShiftId,
          status: _selectedStatus,
          keyword: _searchController.text,
          matchedCriterionIds: _selectedCriterionIds.toList(),
          matchMode: _matchMode,
          onlyRequiredCriteriaMatched: _onlyRequiredMatched,
        );
  }

  Widget _buildAiCriteriaFilterPanel(RecruiterProvider rec) {
    final selectedJob = (_selectedJobId != null &&
            rec.selectedJobDetail?.id == _selectedJobId)
        ? rec.selectedJobDetail
        : null;
    final criteria = selectedJob?.candidateCriteria ?? const [];

    if (_selectedJobId == null) {
      if (rec.myJobs.isEmpty) return const SizedBox.shrink();
      return Container(
        margin: const EdgeInsets.fromLTRB(16, 0, 16, 8),
        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
        decoration: BoxDecoration(
          color: AppColors.sky.withValues(alpha: 0.45),
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: AppColors.rule),
        ),
        child: const Row(
          children: [
            Icon(Icons.auto_awesome_outlined,
                size: 16, color: AppColors.primary),
            SizedBox(width: 8),
            Expanded(
              child: Text(
                'Chọn một tin tuyển dụng ở trên để lọc ứng viên theo tiêu chí đánh giá của AI.',
                style: TextStyle(
                  fontSize: 12,
                  color: AppColors.textSecondary,
                  fontWeight: FontWeight.w500,
                ),
              ),
            ),
          ],
        ),
      );
    }

    if (criteria.isEmpty) return const SizedBox.shrink();

    final hasActiveFilter =
        _selectedCriterionIds.isNotEmpty || _onlyRequiredMatched;

    return Container(
      margin: const EdgeInsets.fromLTRB(16, 0, 16, 8),
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: AppColors.rule),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Icon(Icons.auto_awesome,
                  size: 16, color: AppColors.primary),
              const SizedBox(width: 6),
              const Expanded(
                child: Text(
                  'Lọc theo tiêu chí AI',
                  style: TextStyle(
                    fontSize: 13,
                    fontWeight: FontWeight.w700,
                    color: AppColors.textPrimary,
                  ),
                ),
              ),
              if (hasActiveFilter)
                TextButton(
                  style: TextButton.styleFrom(
                    foregroundColor: AppColors.error,
                    padding:
                        const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
                    minimumSize: Size.zero,
                    tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                  ),
                  onPressed: () {
                    setState(() {
                      _selectedCriterionIds.clear();
                      _matchMode = 'AND';
                      _onlyRequiredMatched = false;
                    });
                    _reloadCandidates();
                  },
                  child: const Text(
                    'Xóa bộ lọc',
                    style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
                  ),
                ),
            ],
          ),
          const SizedBox(height: 8),
          Wrap(
            spacing: 8,
            runSpacing: 6,
            children: criteria.map((crit) {
              final active = _selectedCriterionIds.contains(crit.id);
              return FilterChip(
                key: Key('criterion_chip_${crit.id}'),
                selected: active,
                label: Text(
                  '${crit.criterionName}${crit.isRequired ? " *" : ""}',
                ),
                tooltip: crit.criterionValue.isNotEmpty
                    ? '${crit.criterionName}: ${crit.criterionValue}'
                    : null,
                onSelected: (checked) {
                  setState(() {
                    if (checked) {
                      _selectedCriterionIds.add(crit.id);
                    } else {
                      _selectedCriterionIds.remove(crit.id);
                    }
                  });
                  _reloadCandidates();
                },
              );
            }).toList(),
          ),
          const SizedBox(height: 10),
          Wrap(
            spacing: 8,
            runSpacing: 8,
            crossAxisAlignment: WrapCrossAlignment.center,
            children: [
              Container(
                padding: const EdgeInsets.all(3),
                decoration: BoxDecoration(
                  color: AppColors.snow,
                  borderRadius: BorderRadius.circular(10),
                  border: Border.all(color: AppColors.rule),
                ),
                child: Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    _MatchModePill(
                      key: const Key('criteria_mode_and'),
                      label: 'Đạt tất cả',
                      selected: _matchMode == 'AND',
                      onTap: () {
                        if (_matchMode == 'AND') return;
                        setState(() => _matchMode = 'AND');
                        if (_selectedCriterionIds.isNotEmpty) {
                          _reloadCandidates();
                        }
                      },
                    ),
                    const SizedBox(width: 4),
                    _MatchModePill(
                      key: const Key('criteria_mode_or'),
                      label: 'Đạt ít nhất 1',
                      selected: _matchMode == 'OR',
                      onTap: () {
                        if (_matchMode == 'OR') return;
                        setState(() => _matchMode = 'OR');
                        if (_selectedCriterionIds.isNotEmpty) {
                          _reloadCandidates();
                        }
                      },
                    ),
                  ],
                ),
              ),
              FilterChip(
                key: const Key('only_required_criteria_toggle'),
                selected: _onlyRequiredMatched,
                label: const Text(
                  'Đạt đủ tiêu chí bắt buộc (*)',
                  style: TextStyle(fontSize: 12),
                ),
                onSelected: (v) {
                  setState(() => _onlyRequiredMatched = v);
                  _reloadCandidates();
                },
              ),
            ],
          ),
        ],
      ),
    );
  }

  void _openCandidateDetail(
    RecruiterCandidateItemDto target,
    List<RecruiterCandidateItemDto> groupApps,
  ) {
    Navigator.push(
      context,
      MaterialPageRoute(
        builder: (_) => RecruiterCandidateDetailScreen(
          jobId: target.jobId,
          applicationId: target.applicationId,
          siblingApplications: groupApps,
        ),
      ),
    ).then((_) => _loadData());
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final groups = groupCandidateApplications(rec.candidates);
    if (_sortBy == 'AI_SCORE') {
      groups.sort((a, b) => b.primary.matchedCriteriaCount
          .compareTo(a.primary.matchedCriteriaCount));
    } else if (_sortBy == 'RATING') {
      groups.sort((a, b) => (b.primary.averageRating ?? 0)
          .compareTo(a.primary.averageRating ?? 0));
    }
    final selectedJobShifts = (_selectedJobId != null &&
            rec.selectedJobDetail?.id == _selectedJobId)
        ? (rec.selectedJobDetail?.shifts ?? const <RecruiterJobShiftDetailDto>[])
        : const <RecruiterJobShiftDetailDto>[];
    final selectedJobRecurringShifts = (_selectedJobId != null &&
            rec.selectedJobDetail?.id == _selectedJobId)
        ? (rec.selectedJobDetail?.recurringShifts ?? const [])
        : const [];
    final nonDraftJobs =
        rec.myJobs.where((j) => j.status.toUpperCase() != 'DRAFT').toList();

    return Scaffold(
      backgroundColor: RecruiterPalette.canvas,
      appBar: AppBar(
        backgroundColor: RecruiterPalette.surface,
        surfaceTintColor: Colors.transparent,
        elevation: 0,
        bottom: const PreferredSize(
          preferredSize: Size.fromHeight(1),
          child: Divider(height: 1, color: RecruiterPalette.border),
        ),
        title: Text(
          widget.initialJobTitle != null
              ? 'Ứng viên: ${widget.initialJobTitle}'
              : 'Quản lý ứng viên',
          style: const TextStyle(
            fontSize: 16.5,
            fontWeight: FontWeight.w700,
            color: RecruiterPalette.ink,
          ),
        ),
      ),
      body: ResponsiveContainer(
        maxWidth: 1040,
        child: Column(
          children: [
            Container(
              decoration: const BoxDecoration(
                color: RecruiterPalette.surface,
                border: Border(
                  bottom: BorderSide(color: RecruiterPalette.border),
                ),
              ),
              padding: const EdgeInsets.fromLTRB(16, 10, 16, 12),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Row(
                    children: [
                      Expanded(
                        child: SizedBox(
                          height: 42,
                          child: TextField(
                            controller: _searchController,
                            style: const TextStyle(fontSize: 13.5),
                            decoration: InputDecoration(
                              hintText: 'Tìm ứng viên theo tên...',
                              hintStyle: const TextStyle(
                                fontSize: 13.5,
                                color: RecruiterPalette.inkMuted,
                              ),
                              filled: true,
                              fillColor: RecruiterPalette.surfaceSubtle,
                              contentPadding: const EdgeInsets.symmetric(
                                  horizontal: 12, vertical: 0),
                              prefixIcon: const Icon(
                                CupertinoIcons.search,
                                size: 17,
                                color: RecruiterPalette.inkMuted,
                              ),
                              prefixIconConstraints: const BoxConstraints(
                                minWidth: 38,
                                minHeight: 42,
                              ),
                              suffixIcon: _searchController.text.isNotEmpty
                                  ? IconButton(
                                      padding: EdgeInsets.zero,
                                      icon: const Icon(
                                        CupertinoIcons.xmark_circle_fill,
                                        size: 16,
                                        color: RecruiterPalette.inkMuted,
                                      ),
                                      onPressed: () {
                                        _searchController.clear();
                                        setState(() {});
                                        _reloadCandidates();
                                      },
                                    )
                                  : null,
                              enabledBorder: OutlineInputBorder(
                                borderRadius: BorderRadius.circular(11),
                                borderSide: const BorderSide(
                                    color: RecruiterPalette.border),
                              ),
                              focusedBorder: OutlineInputBorder(
                                borderRadius: BorderRadius.circular(11),
                                borderSide: const BorderSide(
                                  color: RecruiterPalette.brand,
                                  width: 1.4,
                                ),
                              ),
                            ),
                            onChanged: (_) => setState(() {}),
                            onSubmitted: (_) => _reloadCandidates(),
                          ),
                        ),
                      ),
                      const SizedBox(width: 8),
                      RecruiterFilterMenuButton(
                        menuKey:
                            const Key('recruiter_candidate_status_dropdown'),
                        selectedKey: _selectedStatus,
                        options: _statusFilters,
                        onChanged: (next) {
                          setState(() => _selectedStatus = next);
                          _reloadCandidates();
                        },
                      ),
                      const SizedBox(width: 6),
                      RecruiterSortIconButton(
                        selectedKey: _sortBy,
                        options: _sortOptions,
                        onChanged: (next) => setState(() => _sortBy = next),
                      ),
                    ],
                  ),
                  if (widget.initialJobId == null && rec.myJobs.isNotEmpty) ...[
                    const SizedBox(height: 10),
                    DropdownButtonFormField<int?>(
                      initialValue: _selectedJobId,
                      isExpanded: true,
                      dropdownColor: Colors.white,
                      borderRadius: BorderRadius.circular(12),
                      style: const TextStyle(
                        fontSize: 13,
                        fontWeight: FontWeight.w500,
                        color: RecruiterPalette.ink,
                      ),
                      decoration: InputDecoration(
                        filled: true,
                        fillColor: RecruiterPalette.surfaceSubtle,
                        contentPadding: const EdgeInsets.symmetric(
                            horizontal: 12, vertical: 10),
                        prefixIcon: const Icon(
                          CupertinoIcons.briefcase,
                          size: 16,
                          color: RecruiterPalette.inkMuted,
                        ),
                        prefixIconConstraints: const BoxConstraints(
                          minWidth: 38,
                          minHeight: 40,
                        ),
                        isDense: true,
                        enabledBorder: OutlineInputBorder(
                          borderRadius: BorderRadius.circular(11),
                          borderSide:
                              const BorderSide(color: RecruiterPalette.border),
                        ),
                        focusedBorder: OutlineInputBorder(
                          borderRadius: BorderRadius.circular(11),
                          borderSide: const BorderSide(
                            color: RecruiterPalette.brand,
                            width: 1.4,
                          ),
                        ),
                      ),
                      items: [
                        const DropdownMenuItem<int?>(
                          value: null,
                          child: Text(
                            'Tất cả tin tuyển dụng',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                          ),
                        ),
                        ...nonDraftJobs.map(
                          (j) => DropdownMenuItem<int?>(
                            value: j.id,
                            child: Text(
                              '${j.title} (${j.totalApplications})',
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                        ),
                      ],
                      onChanged: (val) async {
                        setState(() {
                          _selectedJobId = val;
                          _selectedShiftId = null;
                          _selectedRecurringShiftId = null;
                          _selectedCriterionIds.clear();
                          _matchMode = 'AND';
                          _onlyRequiredMatched = false;
                        });
                        if (val != null) {
                          await rec.fetchJobManageDetail(val);
                        }
                        await _reloadCandidates();
                      },
                    ),
                  ],
                ],
              ),
            ),
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 10, 16, 2),
              child: Row(
                children: [
                  Expanded(
                    child: Text(
                      '${groups.length} ứng viên • ${_sortBy == 'NEWEST' ? 'Mới nhất' : _sortBy == 'AI_SCORE' ? 'Điểm AI' : 'Đánh giá'}',
                      style: const TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w600,
                        color: RecruiterPalette.inkSecondary,
                      ),
                    ),
                  ),
                ],
              ),
            ),
            Builder(
              builder: (ctx) {
                final isCompact = MediaQuery.sizeOf(ctx).width < 600;
                final activeFilterCount = _selectedCriterionIds.length +
                    (_onlyRequiredMatched ? 1 : 0) +
                    (_selectedShiftId != null ? 1 : 0) +
                    (_selectedRecurringShiftId != null ? 1 : 0);
                final showAdvanced = _showAdvancedFiltersOverride ??
                    (!isCompact || activeFilterCount > 0);
                return Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    if (isCompact)
                      Padding(
                        padding: const EdgeInsets.fromLTRB(16, 6, 16, 4),
                        child: InkWell(
                          key: const Key('toggle_advanced_candidate_filters'),
                          borderRadius: BorderRadius.circular(10),
                          onTap: () => setState(() {
                            _showAdvancedFiltersOverride = !showAdvanced;
                          }),
                          child: Container(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 12, vertical: 8),
                            decoration: BoxDecoration(
                              color: activeFilterCount > 0
                                  ? RecruiterPalette.brandSoft
                                  : RecruiterPalette.surface,
                              borderRadius: BorderRadius.circular(10),
                              border: Border.all(
                                color: activeFilterCount > 0
                                    ? RecruiterPalette.brandBorder
                                    : RecruiterPalette.border,
                              ),
                            ),
                            child: Row(
                              children: [
                                Icon(
                                  CupertinoIcons.slider_horizontal_3,
                                  size: 15,
                                  color: activeFilterCount > 0
                                      ? RecruiterPalette.brand
                                      : RecruiterPalette.inkSecondary,
                                ),
                                const SizedBox(width: 7),
                                Expanded(
                                  child: Text(
                                    activeFilterCount > 0
                                        ? 'Lọc nâng cao theo ca & AI ($activeFilterCount đang bật)'
                                        : 'Lọc nâng cao theo ca & tiêu chí AI',
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: TextStyle(
                                      fontSize: 12.5,
                                      fontWeight: FontWeight.w600,
                                      color: activeFilterCount > 0
                                          ? RecruiterPalette.brandDark
                                          : RecruiterPalette.ink,
                                    ),
                                  ),
                                ),
                                Icon(
                                  showAdvanced
                                      ? CupertinoIcons.chevron_up
                                      : CupertinoIcons.chevron_down,
                                  size: 14,
                                  color: RecruiterPalette.inkMuted,
                                ),
                              ],
                            ),
                          ),
                        ),
                      ),
                    if (showAdvanced) ...[
                      if (selectedJobRecurringShifts.isNotEmpty)
                        Padding(
                          padding: const EdgeInsets.fromLTRB(16, 4, 16, 6),
                          child: Wrap(
                            spacing: 6,
                            runSpacing: 6,
                            children: [
                              RecruiterFilterPill(
                                label: 'Mọi nhóm ca',
                                selected: _selectedRecurringShiftId == null,
                                onTap: () {
                                  setState(
                                      () => _selectedRecurringShiftId = null);
                                  _reloadCandidates();
                                },
                              ),
                              ...selectedJobRecurringShifts.map(
                                (rs) => RecruiterFilterPill(
                                  label: rs.shiftName.isNotEmpty
                                      ? rs.shiftName
                                      : 'Nhóm ca #${rs.id}',
                                  selected: _selectedRecurringShiftId == rs.id,
                                  onTap: () {
                                    setState(
                                        () => _selectedRecurringShiftId = rs.id);
                                    _reloadCandidates();
                                  },
                                ),
                              ),
                            ],
                          ),
                        ),
                      if (selectedJobShifts.isNotEmpty)
                        Padding(
                          padding: const EdgeInsets.fromLTRB(16, 4, 16, 6),
                          child: Wrap(
                            spacing: 6,
                            runSpacing: 6,
                            children: [
                              RecruiterFilterPill(
                                label: 'Mọi ca',
                                selected: _selectedShiftId == null,
                                onTap: () {
                                  setState(() => _selectedShiftId = null);
                                  _reloadCandidates();
                                },
                              ),
                              ...selectedJobShifts.map(
                                (s) => RecruiterFilterPill(
                                  label: formatShortShiftLabel(
                                    jobType: 1,
                                    workDate: s.workDate,
                                    startTime: s.startTime,
                                    endTime: s.endTime,
                                  ),
                                  selected: _selectedShiftId == s.id,
                                  onTap: () {
                                    setState(() => _selectedShiftId = s.id);
                                    _reloadCandidates();
                                  },
                                ),
                              ),
                              if (!isCompact)
                                RecruiterFilterPill(
                                  icon: CupertinoIcons.arrow_up_arrow_down,
                                  label: _sortBy == 'NEWEST'
                                      ? 'Mới nhất'
                                      : _sortBy == 'AI_SCORE'
                                          ? 'Điểm AI'
                                          : 'Đánh giá',
                                  selected: _sortBy != 'NEWEST',
                                  onTap: () {
                                    setState(() {
                                      _sortBy = _sortBy == 'NEWEST'
                                          ? 'AI_SCORE'
                                          : _sortBy == 'AI_SCORE'
                                              ? 'RATING'
                                              : 'NEWEST';
                                    });
                                  },
                                ),
                            ],
                          ),
                        ),
                      _buildAiCriteriaFilterPanel(rec),
                    ],
                  ],
                );
              },
            ),
            Expanded(
              child: RefreshIndicator(
                onRefresh: _loadData,
                child: rec.isLoadingCandidates
                    ? const Center(child: CircularProgressIndicator())
                    : rec.candidatesError != null && rec.candidates.isEmpty
                        ? EmptyState(
                            icon: Icons.error_outline_rounded,
                            title: 'Không thể tải danh sách ứng viên',
                            description: rec.candidatesError!,
                            buttonText: 'Thử lại',
                            onButtonPressed: _loadData,
                          )
                    : rec.candidates.isEmpty
                        ? EmptyState(
                            icon: Icons.people_outline_rounded,
                            title: 'Chưa có ứng viên phù hợp bộ lọc',
                            description:
                                'Khi sinh viên nộp đơn vào tin tuyển dụng của bạn, danh sách sẽ hiển thị tại đây.',
                            buttonText: 'Làm mới',
                            onButtonPressed: _loadData,
                          )
                        : ListView.builder(
                            padding: const EdgeInsets.all(16),
                            itemCount: groups.length,
                            itemBuilder: (context, index) {
                              final group = groups[index];
                              final c = group.primary;
                              final isExpanded =
                                  _expandedGroupKeys.contains(group.groupKey);
                              final visibleApps = isExpanded
                                  ? group.applications
                                  : group.applications.take(3).toList();
                              final hiddenCount = group.applications.length -
                                  visibleApps.length;

                              return RecruiterSurfaceCard(
                                margin: const EdgeInsets.only(bottom: 10),
                                onTap: () => _openCandidateDetail(
                                    c, group.applications),
                                padding: const EdgeInsets.all(15),
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Row(
                                      children: [
                                        CircleAvatar(
                                          radius: 21,
                                          backgroundColor:
                                              RecruiterPalette.surfaceSubtle,
                                          foregroundImage: (c.avatarUrl !=
                                                      null &&
                                                  c.avatarUrl!.isNotEmpty)
                                              ? CachedNetworkImageProvider(
                                                  ApiClient.resolveMediaUrl(
                                                      c.avatarUrl!),
                                                )
                                              : null,
                                          onForegroundImageError:
                                              (c.avatarUrl != null &&
                                                      c.avatarUrl!.isNotEmpty)
                                                  ? (_, _) {}
                                                  : null,
                                          child: Text(
                                            c.fullName.isNotEmpty
                                                ? c.fullName[0].toUpperCase()
                                                : 'U',
                                            style: const TextStyle(
                                              color: RecruiterPalette.ink,
                                              fontWeight: FontWeight.w700,
                                            ),
                                          ),
                                        ),
                                        const SizedBox(width: 12),
                                        Expanded(
                                          child: Column(
                                            crossAxisAlignment:
                                                CrossAxisAlignment.start,
                                            children: [
                                              Text(
                                                c.fullName,
                                                style: const TextStyle(
                                                  fontSize: 15,
                                                  fontWeight: FontWeight.w600,
                                                  color: RecruiterPalette.ink,
                                                ),
                                              ),
                                              if (c.jobTitle.isNotEmpty)
                                                Text(
                                                  c.jobTitle,
                                                  maxLines: 2,
                                                  overflow:
                                                      TextOverflow.ellipsis,
                                                  style: const TextStyle(
                                                    fontSize: 12.5,
                                                    color: RecruiterPalette
                                                        .inkSecondary,
                                                  ),
                                                ),
                                            ],
                                          ),
                                        ),
                                        const SizedBox(width: 8),
                                        StatusBadge(status: c.status),
                                      ],
                                    ),
                                    const SizedBox(height: 10),
                                    Wrap(
                                      spacing: 8,
                                      runSpacing: 6,
                                      children: [
                                        if (!group.isMultiShift &&
                                            (c.isProjectDeadline ||
                                                c.isRecurringParttime ||
                                                (c.workDate != null &&
                                                    c.workDate!.isNotEmpty)))
                                          _MetaPill(
                                            icon: c.isProjectDeadline
                                                ? CupertinoIcons.doc_text
                                                : CupertinoIcons.calendar,
                                            text: formatShortShiftLabel(
                                              jobType: c.jobType,
                                              workDate: c.workDate,
                                              startTime: c.startTime,
                                              endTime: c.endTime,
                                              recurringShiftName:
                                                  c.recurringShiftName,
                                              deadline: c.deadline,
                                            ),
                                          ),
                                        if (!group.isMultiShift &&
                                            c.totalCriteriaCount > 0)
                                          _MetaPill(
                                            icon: CupertinoIcons.sparkles,
                                            text:
                                                'AI đạt ${c.matchedCriteriaCount}/${c.totalCriteriaCount}',
                                            bg: RecruiterPalette.brandSoft,
                                            fg: RecruiterPalette.brand,
                                          ),
                                        if (c.averageRating != null)
                                          _MetaPill(
                                            icon: CupertinoIcons.star_fill,
                                            text:
                                                '${c.averageRating!.toStringAsFixed(1)} (${c.totalReviewsCount})',
                                            bg: RecruiterPalette.warningSoft,
                                            fg: RecruiterPalette.ink,
                                          ),
                                      ],
                                    ),
                                        if (group.isMultiShift) ...[
                                          const SizedBox(height: 8),
                                          Text(
                                            'Đã nộp ${group.applications.length} ca:',
                                            style: const TextStyle(
                                              fontSize: 11.5,
                                              fontWeight: FontWeight.w700,
                                              color: AppColors.primary,
                                            ),
                                          ),
                                          const SizedBox(height: 6),
                                          Wrap(
                                            spacing: 6,
                                            runSpacing: 6,
                                            children: [
                                              ...visibleApps.map(
                                                (app) => InkWell(
                                                  borderRadius:
                                                      BorderRadius.circular(10),
                                                  onTap: () =>
                                                      _openCandidateDetail(
                                                          app,
                                                          group.applications),
                                                  child: Container(
                                                    padding: const EdgeInsets
                                                        .symmetric(
                                                      horizontal: 10,
                                                      vertical: 6,
                                                    ),
                                                    decoration: BoxDecoration(
                                                      color: AppColors.surface,
                                                      borderRadius:
                                                          BorderRadius.circular(
                                                              10),
                                                      border: Border.all(
                                                          color:
                                                              AppColors.rule),
                                                    ),
                                                    child: Row(
                                                      mainAxisSize:
                                                          MainAxisSize.min,
                                                      children: [
                                                        const Icon(
                                                          Icons.schedule_rounded,
                                                          size: 13,
                                                          color:
                                                              AppColors.primary,
                                                        ),
                                                        const SizedBox(
                                                            width: 5),
                                                        Text(
                                                          '${formatShortShiftLabel(
                                                            jobType:
                                                                app.jobType,
                                                            workDate:
                                                                app.workDate,
                                                            startTime:
                                                                app.startTime,
                                                            endTime:
                                                                app.endTime,
                                                            recurringShiftName:
                                                                app.recurringShiftName,
                                                            deadline:
                                                                app.deadline,
                                                          )} · ${shortCandidateStatusLabel(app.status)}',
                                                          style:
                                                              const TextStyle(
                                                            fontSize: 12,
                                                            fontWeight:
                                                                FontWeight.w600,
                                                            color: AppColors
                                                                .textPrimary,
                                                          ),
                                                        ),
                                                      ],
                                                    ),
                                                  ),
                                                ),
                                              ),
                                              if (group.applications.length > 3)
                                                InkWell(
                                                  borderRadius:
                                                      BorderRadius.circular(10),
                                                  onTap: () {
                                                    setState(() {
                                                      if (isExpanded) {
                                                        _expandedGroupKeys
                                                            .remove(
                                                                group.groupKey);
                                                      } else {
                                                        _expandedGroupKeys.add(
                                                            group.groupKey);
                                                      }
                                                    });
                                                  },
                                                  child: Container(
                                                    padding: const EdgeInsets
                                                        .symmetric(
                                                      horizontal: 10,
                                                      vertical: 6,
                                                    ),
                                                    decoration: BoxDecoration(
                                                      color: AppColors.sky
                                                          .withValues(
                                                              alpha: 0.6),
                                                      borderRadius:
                                                          BorderRadius.circular(
                                                              10),
                                                    ),
                                                    child: Text(
                                                      isExpanded
                                                          ? 'Thu gọn ▴'
                                                          : '+ $hiddenCount ca khác ▾',
                                                      style: const TextStyle(
                                                        fontSize: 12,
                                                        fontWeight:
                                                            FontWeight.w700,
                                                        color:
                                                            AppColors.primary,
                                                      ),
                                                    ),
                                                  ),
                                                ),
                                            ],
                                          ),
                                        ],
                                      ],
                                    ),
                              );
                            },
                          ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _MatchModePill extends StatelessWidget {
  final String label;
  final bool selected;
  final VoidCallback onTap;

  const _MatchModePill({
    super.key,
    required this.label,
    required this.selected,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(8),
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
        decoration: BoxDecoration(
          color: selected ? AppColors.primary : Colors.transparent,
          borderRadius: BorderRadius.circular(8),
        ),
        child: Text(
          label,
          style: TextStyle(
            fontSize: 12,
            fontWeight: FontWeight.w700,
            color: selected ? Colors.white : AppColors.textSecondary,
          ),
        ),
      ),
    );
  }
}

class _MetaPill extends StatelessWidget {
  final IconData icon;
  final String text;
  final Color bg;
  final Color fg;

  const _MetaPill({
    required this.icon,
    required this.text,
    this.bg = AppColors.mist,
    this.fg = AppColors.textSecondary,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(8),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 13, color: fg),
          const SizedBox(width: 4),
          Text(
            text,
            style: TextStyle(
              fontSize: 11.5,
              fontWeight: FontWeight.w600,
              color: fg,
            ),
          ),
        ],
      ),
    );
  }
}
