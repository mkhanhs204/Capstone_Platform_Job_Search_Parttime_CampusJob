import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../models/recruiter_model.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/filter_dropdown_bar.dart';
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
  String _selectedStatus = 'ALL';
  String _sortBy = 'NEWEST'; // NEWEST | AI_SCORE | RATING
  final Set<int> _selectedCriterionIds = <int>{};
  String _matchMode = 'AND';
  bool _onlyRequiredMatched = false;
  final Set<String> _expandedGroupKeys = <String>{};
  bool? _showAdvancedFiltersOverride;

  static const List<FilterDropdownOption> _statusFilters = [
    FilterDropdownOption('ALL', 'Tất cả'),
    FilterDropdownOption('PENDING', 'Chờ duyệt'),
    FilterDropdownOption('OFFERED', 'Đã gửi lời mời'),
    FilterDropdownOption('CONFIRMED', 'Đã xác nhận'),
    FilterDropdownOption('COMPLETED', 'Hoàn thành'),
    FilterDropdownOption('NO_SHOW', 'Vắng mặt'),
    FilterDropdownOption('REJECTED', 'Không phù hợp'),
    FilterDropdownOption('DECLINED', 'Ứng viên từ chối'),
    FilterDropdownOption('OFFER_EXPIRED', 'Hết hạn lời mời'),
    FilterDropdownOption('WITHDRAWN', 'Đã rút đơn'),
    FilterDropdownOption('CANCELLED_CONFLICT', 'Trùng lịch'),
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
    if (rec.myJobs.isEmpty) {
      await rec.fetchMyJobs();
    }
    if (_selectedJobId != null) {
      await Future.wait([
        rec.fetchJobManageDetail(_selectedJobId!),
        rec.fetchCandidates(
          jobId: _selectedJobId,
          shiftId: _selectedShiftId,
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

    return Scaffold(
      appBar: AppBar(
        title: Text(widget.initialJobTitle != null
            ? 'Ứng viên: ${widget.initialJobTitle}'
            : 'Quản lý Ứng viên'),
      ),
      body: ResponsiveContainer(
        maxWidth: 1040,
        child: Column(
          children: [
            if (widget.initialJobId == null && rec.myJobs.isNotEmpty)
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 12, 16, 4),
                child: DropdownButtonFormField<int?>(
                  initialValue: _selectedJobId,
                  dropdownColor: Colors.white,
                  borderRadius: BorderRadius.circular(14),
                  decoration: const InputDecoration(
                    labelText: 'Lọc theo tin tuyển dụng',
                    prefixIcon: Icon(Icons.work_outline_rounded),
                  ),
                  items: [
                    const DropdownMenuItem<int?>(
                      value: null,
                      child: Text('Tất cả tin có ứng viên'),
                    ),
                    ...rec.myJobs.map(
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
              ),
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 4),
              child: TextField(
                controller: _searchController,
                decoration: InputDecoration(
                  hintText: 'Tìm ứng viên theo tên hoặc email...',
                  prefixIcon: const Icon(Icons.search_rounded),
                  isDense: true,
                  suffixIcon: _searchController.text.isNotEmpty
                      ? IconButton(
                          icon: const Icon(Icons.clear, size: 18),
                          onPressed: () {
                            _searchController.clear();
                            setState(() {});
                            _reloadCandidates();
                          },
                        )
                      : null,
                ),
                onChanged: (_) => setState(() {}),
                onSubmitted: (_) => _reloadCandidates(),
              ),
            ),
            FilterDropdownBar(
              leadingText: 'Ứng viên (${groups.length})',
              selectedKey: _selectedStatus,
              options: _statusFilters,
              dropdownKey: const Key('recruiter_candidate_status_dropdown'),
              padding: const EdgeInsets.fromLTRB(16, 4, 16, 4),
              onChanged: (next) {
                setState(() => _selectedStatus = next);
                _reloadCandidates();
              },
            ),
            Builder(
              builder: (ctx) {
                final isCompact = MediaQuery.sizeOf(ctx).width < 600;
                final activeFilterCount = _selectedCriterionIds.length +
                    (_onlyRequiredMatched ? 1 : 0) +
                    (_selectedShiftId != null ? 1 : 0);
                final showAdvanced = _showAdvancedFiltersOverride ??
                    (!isCompact || activeFilterCount > 0);
                return Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    if (isCompact)
                      Padding(
                        padding: const EdgeInsets.fromLTRB(16, 0, 16, 6),
                        child: InkWell(
                          key: const Key('toggle_advanced_candidate_filters'),
                          borderRadius: BorderRadius.circular(10),
                          onTap: () => setState(() {
                            _showAdvancedFiltersOverride = !showAdvanced;
                          }),
                          child: Container(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 12, vertical: 7),
                            decoration: BoxDecoration(
                              color: AppColors.snow,
                              borderRadius: BorderRadius.circular(10),
                              border: Border.all(color: AppColors.rule),
                            ),
                            child: Row(
                              children: [
                                const Icon(Icons.tune_rounded,
                                    size: 16, color: AppColors.primary),
                                const SizedBox(width: 8),
                                Expanded(
                                  child: Text(
                                    activeFilterCount > 0
                                        ? 'Lọc nâng cao: AI & Ca ($activeFilterCount đang bật)'
                                        : 'Lọc nâng cao (Theo ca & Tiêu chí AI)',
                                    style: const TextStyle(
                                      fontSize: 12.5,
                                      fontWeight: FontWeight.w600,
                                      color: AppColors.textPrimary,
                                    ),
                                  ),
                                ),
                                Icon(
                                  showAdvanced
                                      ? Icons.expand_less_rounded
                                      : Icons.expand_more_rounded,
                                  size: 18,
                                  color: AppColors.textSecondary,
                                ),
                              ],
                            ),
                          ),
                        ),
                      ),
                    if (showAdvanced) ...[
                      if (selectedJobShifts.isNotEmpty)
                        SingleChildScrollView(
                          scrollDirection: Axis.horizontal,
                          padding: const EdgeInsets.fromLTRB(16, 2, 16, 6),
                          child: Row(
                            children: [
                              Padding(
                                padding: const EdgeInsets.only(right: 6),
                                child: ChoiceChip(
                                  label: const Text('Mọi ca',
                                      style: TextStyle(fontSize: 12)),
                                  selected: _selectedShiftId == null,
                                  onSelected: (_) {
                                    setState(() => _selectedShiftId = null);
                                    _reloadCandidates();
                                  },
                                ),
                              ),
                              ...selectedJobShifts.map(
                                (s) => Padding(
                                  padding: const EdgeInsets.only(right: 6),
                                  child: ChoiceChip(
                                    label: Text(
                                      formatShortShiftLabel(
                                        jobType: 1,
                                        workDate: s.workDate,
                                        startTime: s.startTime,
                                        endTime: s.endTime,
                                      ),
                                      style: const TextStyle(fontSize: 12),
                                    ),
                                    selected: _selectedShiftId == s.id,
                                    onSelected: (_) {
                                      setState(() => _selectedShiftId = s.id);
                                      _reloadCandidates();
                                    },
                                  ),
                                ),
                              ),
                              ActionChip(
                                avatar:
                                    const Icon(Icons.sort_rounded, size: 15),
                                label: Text(
                                  _sortBy == 'NEWEST'
                                      ? 'Mới nhất'
                                      : _sortBy == 'AI_SCORE'
                                          ? 'Điểm AI'
                                          : 'Đánh giá',
                                  style: const TextStyle(fontSize: 12),
                                ),
                                onPressed: () {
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

                              return Card(
                                margin: const EdgeInsets.only(bottom: 12),
                                child: InkWell(
                                  borderRadius: BorderRadius.circular(18),
                                  onTap: () => _openCandidateDetail(
                                      c, group.applications),
                                  child: Padding(
                                    padding: const EdgeInsets.all(15),
                                    child: Column(
                                      crossAxisAlignment:
                                          CrossAxisAlignment.start,
                                      children: [
                                        Row(
                                          children: [
                                            CircleAvatar(
                                              radius: 22,
                                              backgroundColor: AppColors.sky,
                                              backgroundImage: (c.avatarUrl !=
                                                          null &&
                                                      c.avatarUrl!.isNotEmpty)
                                                  ? CachedNetworkImageProvider(
                                                      ApiClient.resolveMediaUrl(
                                                          c.avatarUrl!),
                                                    )
                                                  : null,
                                              child: (c.avatarUrl == null ||
                                                      c.avatarUrl!.isEmpty)
                                                  ? Text(
                                                      c.fullName.isNotEmpty
                                                          ? c.fullName[0]
                                                              .toUpperCase()
                                                          : 'U',
                                                      style: const TextStyle(
                                                        color:
                                                            AppColors.primary,
                                                        fontWeight:
                                                            FontWeight.w800,
                                                      ),
                                                    )
                                                  : null,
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
                                                      fontSize: 15.5,
                                                      fontWeight:
                                                          FontWeight.w700,
                                                      color:
                                                          AppColors.textPrimary,
                                                    ),
                                                  ),
                                                  if (c.jobTitle.isNotEmpty)
                                                    Text(
                                                      c.jobTitle,
                                                      maxLines: 1,
                                                      overflow:
                                                          TextOverflow.ellipsis,
                                                      style: const TextStyle(
                                                        fontSize: 12.5,
                                                        color: AppColors
                                                            .textSecondary,
                                                      ),
                                                    ),
                                                ],
                                              ),
                                            ),
                                            if (group.isMultiShift) ...[
                                              Container(
                                                margin: const EdgeInsets.only(
                                                    right: 6),
                                                padding:
                                                    const EdgeInsets.symmetric(
                                                        horizontal: 8,
                                                        vertical: 4),
                                                decoration: BoxDecoration(
                                                  color: AppColors.sky,
                                                  borderRadius:
                                                      BorderRadius.circular(8),
                                                ),
                                                child: Text(
                                                  '${group.applications.length} ca',
                                                  style: const TextStyle(
                                                    fontSize: 11.5,
                                                    fontWeight: FontWeight.w700,
                                                    color: AppColors.primary,
                                                  ),
                                                ),
                                              ),
                                            ],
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
                                                        c.workDate!
                                                            .isNotEmpty)))
                                              _MetaPill(
                                                icon: c.isProjectDeadline
                                                    ? Icons.event_note_outlined
                                                    : Icons.calendar_today,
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
                                                icon: Icons.auto_awesome,
                                                text:
                                                    'AI đạt ${c.matchedCriteriaCount}/${c.totalCriteriaCount}',
                                                bg: AppColors.sky,
                                                fg: AppColors.primary,
                                              ),
                                            if (c.averageRating != null)
                                              _MetaPill(
                                                icon: Icons.star_rounded,
                                                text:
                                                    '${c.averageRating!.toStringAsFixed(1)} (${c.totalReviewsCount})',
                                                bg: AppColors.butter,
                                                fg: AppColors.navy,
                                              ),
                                          ],
                                        ),
                                        if (group.isMultiShift) ...[
                                          const SizedBox(height: 10),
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
