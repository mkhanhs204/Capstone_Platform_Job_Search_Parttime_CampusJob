import 'dart:async';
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
  final int? initialRecurringShiftId;

  const RecruiterCandidatesScreen({
    super.key,
    this.initialJobId,
    this.initialJobTitle,
    this.initialShiftId,
    this.initialRecurringShiftId,
  });

  @override
  State<RecruiterCandidatesScreen> createState() =>
      _RecruiterCandidatesScreenState();
}

class _RecruiterCandidatesScreenState extends State<RecruiterCandidatesScreen> {
  final _searchController = TextEditingController();
  Timer? _searchDebounce;
  int? _selectedJobId;
  int? _selectedShiftId;
  int? _selectedRecurringShiftId;
  String _selectedStatus = 'ALL';
  String _sortBy = 'AI_SCORE';
  final Set<int> _selectedCriterionIds = <int>{};
  String _matchMode = 'AND';
  bool _onlyRequiredMatched = false;
  final Set<String> _expandedGroupKeys = <String>{};

  // State cục bộ khi mở từ 1 tin/ca cụ thể (không ghi đè tab Ứng viên chính)
  bool get _isScoped => widget.initialJobId != null;
  List<RecruiterCandidateItemDto> _scopedCandidates = const [];
  RecruiterJobDetailDto? _scopedJobDetail;
  bool _scopedLoading = false;
  bool _scopedLoadingMore = false;
  String? _scopedError;
  int _scopedTotalCount = 0;
  int _scopedPage = 1;
  int _scopedRequestVersion = 0;

  bool get _scopedHasMore => _scopedCandidates.length < _scopedTotalCount;

  RecruiterJobDetailDto? _effectiveSelectedJob(RecruiterProvider rec) {
    if (_selectedJobId == null) return null;
    if (_isScoped) {
      return _scopedJobDetail?.id == _selectedJobId ? _scopedJobDetail : null;
    }
    return rec.selectedJobDetail?.id == _selectedJobId
        ? rec.selectedJobDetail
        : null;
  }

  static const List<({String key, String label})> _statusFilters = [
    (key: 'ALL', label: 'Tất cả'),
    (key: 'PENDING', label: 'Chờ duyệt'),
    (key: 'OFFERED', label: 'Đã gửi lời mời'),
    (key: 'CONFIRMED', label: 'Đã chốt ca / nhận việc'),
    (key: 'COMPLETED', label: 'Hoàn thành'),
    (key: 'NO_SHOW', label: 'Vắng mặt / Không bàn giao'),
    (key: 'REJECTED', label: 'Đã từ chối'),
    (key: 'DECLINED', label: 'Từ chối lời mời'),
    (key: 'OFFER_EXPIRED', label: 'Hết hạn lời mời'),
    (key: 'WITHDRAWN', label: 'Đã rút đơn'),
    (key: 'CANCELLED_CONFLICT', label: 'Hủy do trùng ca'),
  ];

  static const List<({String key, String label})> _sortOptions = [
    (key: 'AI_SCORE', label: 'Điểm AI cao nhất'),
    (key: 'NEWEST', label: 'Mới nhất'),
    (key: 'RATING', label: 'Đánh giá cao nhất'),
  ];

  @override
  void initState() {
    super.initState();
    _selectedJobId = widget.initialJobId;
    _selectedShiftId = widget.initialShiftId;
    _selectedRecurringShiftId = widget.initialRecurringShiftId;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadData();
    });
  }

  @override
  void dispose() {
    _searchDebounce?.cancel();
    _searchController.dispose();
    super.dispose();
  }

  Future<void> _loadData() async {
    final rec = context.read<RecruiterProvider>();
    if (_isScoped && _selectedJobId != null) {
      final jobDetailRequest = rec.fetchJobManageDetailScoped(_selectedJobId!);
      await _reloadCandidates();
      final jobDetail = await jobDetailRequest;
      if (mounted && jobDetail != null) {
        setState(() => _scopedJobDetail = jobDetail);
      }
      return;
    }

    if (rec.myJobs.isEmpty) {
      await rec.fetchMyJobs();
    }
    if (!mounted) return;
    if (_selectedJobId != null) {
      await Future.wait([
        rec.fetchJobManageDetail(_selectedJobId!),
        rec.fetchCandidates(
          jobId: _selectedJobId,
          shiftId: _selectedShiftId,
          recurringShiftId: _selectedRecurringShiftId,
          status: _selectedStatus,
          keyword: _searchController.text,
          sortBy: _sortBy,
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
        sortBy: _sortBy,
      );
    }
  }

  Future<void> _reloadCandidates() async {
    final rec = context.read<RecruiterProvider>();
    if (_isScoped && _selectedJobId != null) {
      final requestVersion = ++_scopedRequestVersion;
      setState(() {
        _scopedLoading = true;
        _scopedLoadingMore = false;
        _scopedError = null;
        _scopedPage = 1;
      });
      final candRes = await rec.fetchCandidatesScoped(
        jobId: _selectedJobId!,
        shiftId: _selectedShiftId,
        recurringShiftId: _selectedRecurringShiftId,
        status: _selectedStatus,
        keyword: _searchController.text,
        sortBy: _sortBy,
        matchedCriterionIds: _selectedCriterionIds.toList(),
        matchMode: _matchMode,
        onlyRequiredCriteriaMatched: _onlyRequiredMatched,
        pageNumber: 1,
        fallbackJobTitle: widget.initialJobTitle ?? '',
      );
      if (!mounted || requestVersion != _scopedRequestVersion) return;
      setState(() {
        _scopedLoading = false;
        _scopedCandidates = candRes.items;
        _scopedTotalCount = candRes.totalCount;
        _scopedError = candRes.error;
      });
      return;
    }

    await rec.fetchCandidates(
      jobId: _selectedJobId,
      shiftId: _selectedShiftId,
      recurringShiftId: _selectedRecurringShiftId,
      status: _selectedStatus,
      keyword: _searchController.text,
      sortBy: _sortBy,
      matchedCriterionIds: _selectedCriterionIds.toList(),
      matchMode: _matchMode,
      onlyRequiredCriteriaMatched: _onlyRequiredMatched,
    );
  }

  Future<void> _loadMoreScopedCandidates() async {
    if (!_isScoped ||
        _selectedJobId == null ||
        _scopedLoadingMore ||
        _scopedLoading ||
        !_scopedHasMore) {
      return;
    }
    final requestVersion = _scopedRequestVersion;
    setState(() => _scopedLoadingMore = true);
    final nextPage = _scopedPage + 1;
    final res = await context.read<RecruiterProvider>().fetchCandidatesScoped(
          jobId: _selectedJobId!,
          shiftId: _selectedShiftId,
          recurringShiftId: _selectedRecurringShiftId,
          status: _selectedStatus,
          keyword: _searchController.text,
          sortBy: _sortBy,
          matchedCriterionIds: _selectedCriterionIds.toList(),
          matchMode: _matchMode,
          onlyRequiredCriteriaMatched: _onlyRequiredMatched,
          pageNumber: nextPage,
          fallbackJobTitle: widget.initialJobTitle ?? '',
        );
    if (!mounted || requestVersion != _scopedRequestVersion) return;
    setState(() {
      _scopedLoadingMore = false;
      if (res.error == null) {
        final seen = _scopedCandidates.map((c) => c.applicationId).toSet();
        _scopedCandidates = [
          ..._scopedCandidates,
          ...res.items.where((c) => !seen.contains(c.applicationId)),
        ];
        _scopedTotalCount = res.totalCount;
        _scopedPage = nextPage;
      }
    });
  }

  Widget _buildAiCriteriaFilterPanel(RecruiterProvider rec) {
    final selectedJob = _effectiveSelectedJob(rec);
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
          Builder(builder: (_) {
            final requiredIds = criteria
                .where((c) => c.isRequired)
                .map((c) => c.id)
                .toSet();
            final optionalSelectedCount = _selectedCriterionIds
                .where((id) => !requiredIds.contains(id))
                .length;
            return Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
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
                            if (crit.isRequired && _onlyRequiredMatched) {
                              _onlyRequiredMatched = false;
                            }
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
                            label: _onlyRequiredMatched &&
                                    optionalSelectedCount >= 2
                                ? 'Tùy chọn: Đạt tất cả'
                                : 'Đạt tất cả',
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
                            label: _onlyRequiredMatched &&
                                    optionalSelectedCount >= 2
                                ? 'Tùy chọn: Đạt ít nhất 1'
                                : 'Đạt ít nhất 1',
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
                    if (requiredIds.isNotEmpty)
                      FilterChip(
                        key: const Key('only_required_criteria_toggle'),
                        selected: _onlyRequiredMatched,
                        label: const Text(
                          'Đạt đủ tiêu chí bắt buộc (*)',
                          style: TextStyle(fontSize: 12),
                        ),
                        onSelected: (v) {
                          setState(() {
                            _onlyRequiredMatched = v;
                            if (v) {
                              _selectedCriterionIds.addAll(requiredIds);
                            } else {
                              _selectedCriterionIds.removeAll(requiredIds);
                            }
                          });
                          _reloadCandidates();
                        },
                      ),
                    if (_onlyRequiredMatched && optionalSelectedCount == 1)
                      const Text(
                        'Lọc: Đủ bắt buộc (*) VÀ tiêu chí tùy chọn đã chọn',
                        style: TextStyle(
                          fontSize: 11.5,
                          fontWeight: FontWeight.w600,
                          color: RecruiterPalette.brandDark,
                        ),
                      ),
                  ],
                ),
              ],
            );
          }),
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

  Future<void> _showAdvancedFiltersSheet(RecruiterProvider rec) async {
    final selectedJob = _effectiveSelectedJob(rec);
    final shifts = selectedJob?.shifts ?? const <RecruiterJobShiftDetailDto>[];
    final recurringShifts = selectedJob?.recurringShifts ?? const [];
    final criteria = selectedJob?.candidateCriteria ?? const [];

    int? draftShiftId = _selectedShiftId;
    int? draftRecurringId = _selectedRecurringShiftId;
    final draftCriterionIds = Set<int>.from(_selectedCriterionIds);
    String draftMatchMode = _matchMode;
    bool draftOnlyRequired = _onlyRequiredMatched;

    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      backgroundColor: RecruiterPalette.surface,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
      ),
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setSheetState) {
          final hasAnyDraft = draftShiftId != null ||
              draftRecurringId != null ||
              draftCriterionIds.isNotEmpty ||
              draftOnlyRequired;

          return SafeArea(
            child: ConstrainedBox(
              constraints: BoxConstraints(
                maxHeight: MediaQuery.sizeOf(ctx).height * 0.78,
              ),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Padding(
                    padding: const EdgeInsets.fromLTRB(16, 0, 12, 8),
                    child: Row(
                      children: [
                        const Icon(
                          CupertinoIcons.slider_horizontal_3,
                          size: 18,
                          color: RecruiterPalette.brand,
                        ),
                        const SizedBox(width: 8),
                        const Expanded(
                          child: Text(
                            'Bộ lọc ca làm & tiêu chí AI',
                            style: TextStyle(
                              fontSize: 16,
                              fontWeight: FontWeight.w800,
                              color: RecruiterPalette.ink,
                            ),
                          ),
                        ),
                        if (hasAnyDraft)
                          TextButton(
                            onPressed: () {
                              setSheetState(() {
                                draftShiftId = null;
                                draftRecurringId = null;
                                draftCriterionIds.clear();
                                draftMatchMode = 'AND';
                                draftOnlyRequired = false;
                              });
                            },
                            child: const Text(
                              'Đặt lại',
                              style: TextStyle(
                                color: AppColors.error,
                                fontWeight: FontWeight.w700,
                              ),
                            ),
                          ),
                      ],
                    ),
                  ),
                  const Divider(height: 1, color: RecruiterPalette.border),
                  Flexible(
                    child: SingleChildScrollView(
                      padding: const EdgeInsets.fromLTRB(16, 14, 16, 16),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          if (_selectedJobId == null)
                            Container(
                              padding: const EdgeInsets.all(12),
                              decoration: BoxDecoration(
                                color: AppColors.sky.withValues(alpha: 0.45),
                                borderRadius: BorderRadius.circular(12),
                                border: Border.all(color: AppColors.rule),
                              ),
                              child: const Row(
                                children: [
                                  Icon(Icons.auto_awesome_outlined,
                                      size: 18, color: AppColors.primary),
                                  SizedBox(width: 10),
                                  Expanded(
                                    child: Text(
                                      'Chọn một tin tuyển dụng cụ thể để lọc ứng viên theo ca làm và tiêu chí AI.',
                                      style: TextStyle(
                                        fontSize: 13,
                                        color: AppColors.textSecondary,
                                        fontWeight: FontWeight.w500,
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          if (recurringShifts.isNotEmpty) ...[
                            const Text(
                              'Nhóm ca định kỳ',
                              style: TextStyle(
                                fontSize: 13.5,
                                fontWeight: FontWeight.w700,
                                color: RecruiterPalette.ink,
                              ),
                            ),
                            const SizedBox(height: 8),
                            Wrap(
                              spacing: 8,
                              runSpacing: 8,
                              children: [
                                RecruiterFilterPill(
                                  label: 'Mọi nhóm ca',
                                  selected: draftRecurringId == null,
                                  onTap: () => setSheetState(
                                      () => draftRecurringId = null),
                                ),
                                ...recurringShifts.map(
                                  (rs) => RecruiterFilterPill(
                                    label: rs.shiftName.isNotEmpty
                                        ? rs.shiftName
                                        : 'Nhóm ca #${rs.id}',
                                    selected: draftRecurringId == rs.id,
                                    onTap: () => setSheetState(
                                        () => draftRecurringId = rs.id),
                                  ),
                                ),
                              ],
                            ),
                            const SizedBox(height: 16),
                          ],
                          if (shifts.isNotEmpty) ...[
                            const Text(
                              'Ca làm việc',
                              style: TextStyle(
                                fontSize: 13.5,
                                fontWeight: FontWeight.w700,
                                color: RecruiterPalette.ink,
                              ),
                            ),
                            const SizedBox(height: 8),
                            Wrap(
                              spacing: 8,
                              runSpacing: 8,
                              children: [
                                RecruiterFilterPill(
                                  label: 'Mọi ca',
                                  selected: draftShiftId == null,
                                  onTap: () => setSheetState(
                                      () => draftShiftId = null),
                                ),
                                ...shifts.map(
                                  (s) => RecruiterFilterPill(
                                    label: formatShortShiftLabel(
                                      jobType: 1,
                                      workDate: s.workDate,
                                      startTime: s.startTime,
                                      endTime: s.endTime,
                                    ),
                                    selected: draftShiftId == s.id,
                                    onTap: () =>
                                        setSheetState(() => draftShiftId = s.id),
                                  ),
                                ),
                              ],
                            ),
                            const SizedBox(height: 16),
                          ],
                          if (criteria.isNotEmpty) ...[
                            Builder(builder: (_) {
                              final requiredIds = criteria
                                  .where((c) => c.isRequired)
                                  .map((c) => c.id)
                                  .toSet();
                              final draftOptionalCount = draftCriterionIds
                                  .where((id) => !requiredIds.contains(id))
                                  .length;
                              final showMatchMode = draftOnlyRequired
                                  ? draftOptionalCount >= 2
                                  : draftCriterionIds.length >= 2;
                              return Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  const Row(
                                    children: [
                                      Icon(Icons.auto_awesome,
                                          size: 16, color: AppColors.primary),
                                      SizedBox(width: 6),
                                      Text(
                                        'Lọc theo tiêu chí AI',
                                        style: TextStyle(
                                          fontSize: 13.5,
                                          fontWeight: FontWeight.w700,
                                          color: RecruiterPalette.ink,
                                        ),
                                      ),
                                    ],
                                  ),
                                  const SizedBox(height: 8),
                                  Wrap(
                                    spacing: 8,
                                    runSpacing: 6,
                                    children: criteria.map((crit) {
                                      final active =
                                          draftCriterionIds.contains(crit.id);
                                      return FilterChip(
                                        selected: active,
                                        label: Text(
                                          '${crit.criterionName}${crit.isRequired ? " *" : ""}',
                                        ),
                                        tooltip: crit.criterionValue.isNotEmpty
                                            ? '${crit.criterionName}: ${crit.criterionValue}'
                                            : null,
                                        onSelected: (checked) {
                                          setSheetState(() {
                                            if (checked) {
                                              draftCriterionIds.add(crit.id);
                                            } else {
                                              draftCriterionIds.remove(crit.id);
                                              if (crit.isRequired &&
                                                  draftOnlyRequired) {
                                                draftOnlyRequired = false;
                                              }
                                            }
                                          });
                                        },
                                      );
                                    }).toList(),
                                  ),
                                  const SizedBox(height: 12),
                                  Wrap(
                                    spacing: 8,
                                    runSpacing: 8,
                                    crossAxisAlignment:
                                        WrapCrossAlignment.center,
                                    children: [
                                      if (requiredIds.isNotEmpty)
                                        FilterChip(
                                          selected: draftOnlyRequired,
                                          label: const Text(
                                            'Đạt đủ tiêu chí bắt buộc (*)',
                                            style: TextStyle(fontSize: 12),
                                          ),
                                          onSelected: (v) {
                                            setSheetState(() {
                                              draftOnlyRequired = v;
                                              if (v) {
                                                draftCriterionIds
                                                    .addAll(requiredIds);
                                              } else {
                                                draftCriterionIds
                                                    .removeAll(requiredIds);
                                              }
                                            });
                                          },
                                        ),
                                      if (showMatchMode)
                                        Container(
                                          padding: const EdgeInsets.all(3),
                                          decoration: BoxDecoration(
                                            color: AppColors.snow,
                                            borderRadius:
                                                BorderRadius.circular(10),
                                            border: Border.all(
                                                color: AppColors.rule),
                                          ),
                                          child: Row(
                                            mainAxisSize: MainAxisSize.min,
                                            children: [
                                              _MatchModePill(
                                                label: draftOnlyRequired
                                                    ? 'Tùy chọn: Đạt tất cả'
                                                    : 'Đạt tất cả',
                                                selected:
                                                    draftMatchMode == 'AND',
                                                onTap: () => setSheetState(() =>
                                                    draftMatchMode = 'AND'),
                                              ),
                                              const SizedBox(width: 4),
                                              _MatchModePill(
                                                label: draftOnlyRequired
                                                    ? 'Tùy chọn: Đạt ít nhất 1'
                                                    : 'Đạt ít nhất 1',
                                                selected:
                                                    draftMatchMode == 'OR',
                                                onTap: () => setSheetState(() =>
                                                    draftMatchMode = 'OR'),
                                              ),
                                            ],
                                          ),
                                        ),
                                    ],
                                  ),
                                  if (draftOnlyRequired &&
                                      draftOptionalCount == 1) ...[
                                    const SizedBox(height: 8),
                                    Container(
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 10, vertical: 6),
                                      decoration: BoxDecoration(
                                        color: RecruiterPalette.brandSoft,
                                        borderRadius: BorderRadius.circular(8),
                                      ),
                                      child: const Text(
                                        'Đang lọc: Đạt đủ tiêu chí bắt buộc (*) VÀ tiêu chí tùy chọn đã chọn.',
                                        style: TextStyle(
                                          fontSize: 11.5,
                                          fontWeight: FontWeight.w600,
                                          color: RecruiterPalette.brandDark,
                                        ),
                                      ),
                                    ),
                                  ],
                                ],
                              );
                            }),
                          ] else if (_selectedJobId != null &&
                              shifts.isEmpty &&
                              recurringShifts.isEmpty)
                            const Padding(
                              padding: EdgeInsets.symmetric(vertical: 12),
                              child: Text(
                                'Tin tuyển dụng này chưa thiết lập ca làm hoặc tiêu chí AI.',
                                style: TextStyle(
                                  fontSize: 13,
                                  color: AppColors.textSecondary,
                                ),
                              ),
                            ),
                        ],
                      ),
                    ),
                  ),
                  const Divider(height: 1, color: RecruiterPalette.border),
                  Padding(
                    padding: const EdgeInsets.fromLTRB(16, 10, 16, 12),
                    child: Row(
                      children: [
                        Expanded(
                          child: OutlinedButton(
                            onPressed: () => Navigator.pop(ctx),
                            child: const Text('Đóng'),
                          ),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          flex: 2,
                          child: FilledButton(
                            style: FilledButton.styleFrom(
                              backgroundColor: RecruiterPalette.brand,
                            ),
                            onPressed: () {
                              setState(() {
                                _selectedShiftId = draftShiftId;
                                _selectedRecurringShiftId = draftRecurringId;
                                _selectedCriterionIds
                                  ..clear()
                                  ..addAll(draftCriterionIds);
                                _matchMode = draftMatchMode;
                                _onlyRequiredMatched = draftOnlyRequired;
                              });
                              Navigator.pop(ctx);
                              _reloadCandidates();
                            },
                            child: const Text('Áp dụng bộ lọc'),
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          );
        },
      ),
    );
  }

  Widget _buildActiveFilterChips(RecruiterProvider rec) {
    final selectedJob = _effectiveSelectedJob(rec);
    final chips = <Widget>[];

    if (_selectedRecurringShiftId != null && selectedJob != null) {
      final rs = selectedJob.recurringShifts
          .where((r) => r.id == _selectedRecurringShiftId)
          .firstOrNull;
      final label = (rs != null && rs.shiftName.isNotEmpty)
          ? rs.shiftName
          : 'Nhóm ca #$_selectedRecurringShiftId';
      chips.add(_RemovableFilterChip(
        label: label,
        onRemove: () {
          setState(() => _selectedRecurringShiftId = null);
          _reloadCandidates();
        },
      ));
    }

    if (_selectedShiftId != null && selectedJob != null) {
      final s = selectedJob.shifts
          .where((e) => e.id == _selectedShiftId)
          .firstOrNull;
      final label = s != null
          ? formatShortShiftLabel(
              jobType: 1,
              workDate: s.workDate,
              startTime: s.startTime,
              endTime: s.endTime,
            )
          : 'Ca #$_selectedShiftId';
      chips.add(_RemovableFilterChip(
        label: label,
        onRemove: () {
          setState(() => _selectedShiftId = null);
          _reloadCandidates();
        },
      ));
    }

    final requiredIds = selectedJob?.candidateCriteria
            .where((c) => c.isRequired)
            .map((c) => c.id)
            .toSet() ??
        const <int>{};

    if (_onlyRequiredMatched) {
      chips.add(_RemovableFilterChip(
        label: 'Đủ tiêu chí bắt buộc (*)',
        onRemove: () {
          setState(() {
            _onlyRequiredMatched = false;
            _selectedCriterionIds.removeAll(requiredIds);
          });
          _reloadCandidates();
        },
      ));
    }

    if (_selectedCriterionIds.isNotEmpty && selectedJob != null) {
      for (final cid in _selectedCriterionIds) {
        if (_onlyRequiredMatched && requiredIds.contains(cid)) continue;
        final crit = selectedJob.candidateCriteria
            .where((c) => c.id == cid)
            .firstOrNull;
        if (crit != null) {
          chips.add(_RemovableFilterChip(
            label: 'AI: ${crit.criterionName}',
            onRemove: () {
              setState(() => _selectedCriterionIds.remove(cid));
              _reloadCandidates();
            },
          ));
        }
      }
    }

    if (chips.isEmpty) return const SizedBox.shrink();

    return SizedBox(
      height: 36,
      child: ListView.separated(
        scrollDirection: Axis.horizontal,
        padding: const EdgeInsets.fromLTRB(16, 0, 16, 4),
        itemCount: chips.length,
        separatorBuilder: (_, _) => const SizedBox(width: 6),
        itemBuilder: (_, i) => chips[i],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final isCompact = MediaQuery.sizeOf(context).width < 600;
    final activeCandidates = _isScoped ? _scopedCandidates : rec.candidates;
    final isLoading = _isScoped ? _scopedLoading : rec.isLoadingCandidates;
    final candidatesError = _isScoped ? _scopedError : rec.candidatesError;
    final hasMore = _isScoped ? _scopedHasMore : rec.hasMoreCandidates;
    final isLoadingMore =
        _isScoped ? _scopedLoadingMore : rec.isLoadingMoreCandidates;
    final totalCount =
        _isScoped ? _scopedTotalCount : rec.candidatesTotalCount;
    final groups = groupCandidateApplications(activeCandidates);
    if (_sortBy == 'AI_SCORE') {
      groups.sort((a, b) {
        final scoreComparison = (b.aiMatchPercentage ?? -1)
            .compareTo(a.aiMatchPercentage ?? -1);
        if (scoreComparison != 0) return scoreComparison;
        final timeComparison = b.maxAppliedAtUtc.compareTo(a.maxAppliedAtUtc);
        if (timeComparison != 0) return timeComparison;
        return b.primary.applicationId.compareTo(a.primary.applicationId);
      });
    } else if (_sortBy == 'RATING') {
      groups.sort((a, b) => (b.primary.averageRating ?? 0)
          .compareTo(a.primary.averageRating ?? 0));
    }
    final activeSelectedJob = _effectiveSelectedJob(rec);
    final selectedJobShifts =
        activeSelectedJob?.shifts ?? const <RecruiterJobShiftDetailDto>[];
    final selectedJobRecurringShifts =
        activeSelectedJob?.recurringShifts ?? const [];
    final selectedJobCriteria =
        activeSelectedJob?.candidateCriteria ?? const [];
    final nonDraftJobs =
        rec.myJobs.where((j) => j.status.toUpperCase() != 'DRAFT').toList();

    final requiredCritIds = selectedJobCriteria
        .where((c) => c.isRequired)
        .map((c) => c.id)
        .toSet();
    final effectiveCriteriaFilterCount = _onlyRequiredMatched
        ? 1 +
            _selectedCriterionIds
                .where((id) => !requiredCritIds.contains(id))
                .length
        : _selectedCriterionIds.length;
    final activeFilterCount = effectiveCriteriaFilterCount +
        (_selectedShiftId != null ? 1 : 0) +
        (_selectedRecurringShiftId != null ? 1 : 0);
    final hasAdvancedOptions = _selectedJobId != null &&
        (selectedJobShifts.isNotEmpty ||
            selectedJobRecurringShifts.isNotEmpty ||
            selectedJobCriteria.isNotEmpty);

    return Scaffold(
      backgroundColor: RecruiterPalette.canvas,
      body: ResponsiveContainer(
        maxWidth: 1040,
        child: RefreshIndicator(
          onRefresh: _loadData,
          child: CustomScrollView(
            physics: const AlwaysScrollableScrollPhysics(),
            slivers: [
              SliverAppBar(
                floating: true,
                snap: true,
                pinned: false,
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
              SliverToBoxAdapter(
                child: Container(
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
                                  hintText: 'Tìm theo tên, email, tin...',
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
                                onChanged: (_) {
                                  setState(() {});
                                  _searchDebounce?.cancel();
                                  _searchDebounce = Timer(
                                    const Duration(milliseconds: 350),
                                    () {
                                      if (mounted) _reloadCandidates();
                                    },
                                  );
                                },
                                onSubmitted: (_) {
                                  _searchDebounce?.cancel();
                                  _reloadCandidates();
                                },
                              ),
                            ),
                          ),
                          const SizedBox(width: 8),
                          RecruiterFilterMenuButton(
                            menuKey: const Key(
                                'recruiter_candidate_status_dropdown'),
                            selectedKey: _selectedStatus,
                            options: _statusFilters,
                            onChanged: (next) {
                              setState(() => _selectedStatus = next);
                              _reloadCandidates();
                            },
                          ),
                          const SizedBox(width: 6),
                          RecruiterSortIconButton(
                            defaultKey: 'AI_SCORE',
                            selectedKey: _sortBy,
                            options: _sortOptions,
                            onChanged: (next) {
                              setState(() => _sortBy = next);
                              _reloadCandidates();
                            },
                          ),
                        ],
                      ),
                      if (widget.initialJobId == null &&
                          rec.myJobs.isNotEmpty) ...[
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
                          items: [
                            const DropdownMenuItem<int?>(
                              value: null,
                              child: Text(
                                'Tất cả tin tuyển dụng',
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                              ),
                            ),
                            if (_selectedJobId != null &&
                                !nonDraftJobs.any((j) => j.id == _selectedJobId))
                              DropdownMenuItem<int?>(
                                value: _selectedJobId,
                                child: Text(
                                  activeSelectedJob?.title.isNotEmpty == true
                                      ? activeSelectedJob!.title
                                      : 'Tin tuyển dụng #$_selectedJobId',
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
              ),
              SliverToBoxAdapter(
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(16, 10, 16, 6),
                  child: Row(
                    children: [
                      Expanded(
                        child: Text(
                          '${groups.length} ứng viên • ${_sortBy == 'NEWEST' ? 'Mới nhất' : _sortBy == 'AI_SCORE' ? 'Điểm AI (%)' : 'Đánh giá'}',
                          style: const TextStyle(
                            fontSize: 12.5,
                            fontWeight: FontWeight.w600,
                            color: RecruiterPalette.inkSecondary,
                          ),
                        ),
                      ),
                      if (isCompact &&
                          (hasAdvancedOptions || activeFilterCount > 0))
                        InkWell(
                          key: const Key('toggle_advanced_candidate_filters'),
                          borderRadius: BorderRadius.circular(10),
                          onTap: () => _showAdvancedFiltersSheet(rec),
                          child: Container(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 11, vertical: 6),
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
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Icon(
                                  CupertinoIcons.slider_horizontal_3,
                                  size: 14,
                                  color: activeFilterCount > 0
                                      ? RecruiterPalette.brand
                                      : RecruiterPalette.inkSecondary,
                                ),
                                const SizedBox(width: 5),
                                Text(
                                  activeFilterCount > 0
                                      ? 'Lọc ca & AI ($activeFilterCount)'
                                      : 'Lọc ca & AI',
                                  style: TextStyle(
                                    fontSize: 12,
                                    fontWeight: FontWeight.w700,
                                    color: activeFilterCount > 0
                                        ? RecruiterPalette.brandDark
                                        : RecruiterPalette.ink,
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ),
                    ],
                  ),
                ),
              ),
              if (isCompact && activeFilterCount > 0)
                SliverToBoxAdapter(child: _buildActiveFilterChips(rec)),
              if (!isCompact)
                SliverToBoxAdapter(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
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
                            ],
                          ),
                        ),
                      _buildAiCriteriaFilterPanel(rec),
                    ],
                  ),
                ),
              if (isLoading)
                const SliverFillRemaining(
                  hasScrollBody: false,
                  child: Center(child: CircularProgressIndicator()),
                )
              else if (candidatesError != null && activeCandidates.isEmpty)
                SliverFillRemaining(
                  hasScrollBody: false,
                  child: EmptyState(
                    icon: Icons.error_outline_rounded,
                    title: 'Không thể tải danh sách ứng viên',
                    description: candidatesError,
                    buttonText: 'Thử lại',
                    onButtonPressed: _loadData,
                  ),
                )
              else if (activeCandidates.isEmpty)
                SliverFillRemaining(
                  hasScrollBody: false,
                  child: EmptyState(
                    icon: Icons.people_outline_rounded,
                    title: 'Chưa có ứng viên phù hợp bộ lọc',
                    description:
                        'Khi sinh viên nộp đơn vào tin tuyển dụng của bạn, danh sách sẽ hiển thị tại đây.',
                    buttonText: 'Làm mới',
                    onButtonPressed: _loadData,
                  ),
                )
              else
                SliverPadding(
                  padding: const EdgeInsets.fromLTRB(16, 4, 16, 20),
                  sliver: SliverList(
                    delegate: SliverChildBuilderDelegate(
                      (context, index) {
                        final group = groups[index];
                        final c = group.primary;
                        final scored = group.bestAiApplication;
                        final notSuitable = group.applications.every((app) =>
                            app.aiScreeningRecommendation == aiRequiredCriteriaNotMet);
                        final score = scored?.aiScreeningRecommendation == aiRequiredCriteriaNotMet
                            ? null
                            : scored?.aiMatchPercentage;
                        final needsVerification =
                            scored?.aiScreeningRecommendation == aiNeedsVerification ||
                            (score == null && group.applications.any((app) =>
                                app.aiScreeningRecommendation == aiNeedsVerification));
                        final isExpanded =
                            _expandedGroupKeys.contains(group.groupKey);
                        final visibleApps = isExpanded
                            ? group.applications
                            : group.applications.take(3).toList();
                        final hiddenCount =
                            group.applications.length - visibleApps.length;

                        return RecruiterSurfaceCard(
                          margin: const EdgeInsets.only(bottom: 10),
                          onTap: () =>
                              _openCandidateDetail(c, group.applications),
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
                                    foregroundImage: (c.avatarUrl != null &&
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
                                            overflow: TextOverflow.ellipsis,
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
                                  StatusBadge(
                                    status: c.status,
                                    jobType: c.jobType,
                                  ),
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
                                  if (notSuitable || needsVerification || score != null || c.totalCriteriaCount > 0)
                                    _MetaPill(
                                      icon: CupertinoIcons.sparkles,
                                      text: notSuitable
                                          ? 'Không phù hợp'
                                          : needsVerification
                                          ? 'Cần xác minh'
                                          : score == null
                                          ? 'AI chưa có điểm'
                                          : 'AI phù hợp ${formatAiMatchPercentage(score)}',
                                      bg: notSuitable
                                          ? RecruiterPalette.dangerSoft
                                          : needsVerification
                                          ? RecruiterPalette.warningSoft
                                          : RecruiterPalette.brandSoft,
                                      fg: notSuitable
                                          ? RecruiterPalette.danger
                                          : needsVerification
                                          ? RecruiterPalette.warning
                                          : RecruiterPalette.brand,
                                    ),
                                  if (c.isReviewEligible) ...[
                                    if (c.averageRating != null)
                                      _MetaPill(
                                        icon: CupertinoIcons.star_fill,
                                        text:
                                            '${c.averageRating!.toStringAsFixed(1)} (${c.totalReviewsCount})',
                                        bg: RecruiterPalette.warningSoft,
                                        fg: RecruiterPalette.ink,
                                      ),
                                    _MetaPill(
                                      icon: CupertinoIcons.checkmark_seal_fill,
                                      text: '${c.completedShiftsCount} hoàn thành',
                                      bg: const Color(0xFFECFDF5),
                                      fg: const Color(0xFF047857),
                                    ),
                                    if (c.noShowCount > 0)
                                      _MetaPill(
                                        icon: CupertinoIcons.exclamationmark_triangle_fill,
                                        text: '${c.noShowCount} vắng (12t)',
                                        bg: RecruiterPalette.dangerSoft,
                                        fg: RecruiterPalette.danger,
                                      ),
                                  ] else ...[
                                    _MetaPill(
                                      icon: CupertinoIcons.checkmark_seal_fill,
                                      text: '${c.completedShiftsCount} hoàn thành',
                                      bg: const Color(0xFFECFDF5),
                                      fg: const Color(0xFF047857),
                                    ),
                                    _MetaPill(
                                      icon: CupertinoIcons.clock,
                                      text: '${c.noShowCount} vắng (12t)',
                                      bg: c.noShowCount > 0
                                          ? RecruiterPalette.dangerSoft
                                          : AppColors.snow,
                                      fg: c.noShowCount > 0
                                          ? RecruiterPalette.danger
                                          : AppColors.textSecondary,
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
                                      (app) {
                                        final st = candidateStatusStyle(
                                          app.status,
                                          jobType: app.jobType,
                                        );
                                        return InkWell(
                                          borderRadius:
                                              BorderRadius.circular(10),
                                          onTap: () => _openCandidateDetail(
                                              app, group.applications),
                                          child: Container(
                                            padding: const EdgeInsets.fromLTRB(
                                                9, 5, 6, 5),
                                            decoration: BoxDecoration(
                                              color: AppColors.surface,
                                              borderRadius:
                                                  BorderRadius.circular(10),
                                              border:
                                                  Border.all(color: st.border),
                                            ),
                                            child: Row(
                                              mainAxisSize: MainAxisSize.min,
                                              children: [
                                                Icon(
                                                  Icons.schedule_rounded,
                                                  size: 13,
                                                  color: st.fg,
                                                ),
                                                const SizedBox(width: 5),
                                                Text(
                                                  formatShortShiftLabel(
                                                    jobType: app.jobType,
                                                    workDate: app.workDate,
                                                    startTime: app.startTime,
                                                    endTime: app.endTime,
                                                    recurringShiftName:
                                                        app.recurringShiftName,
                                                    deadline: app.deadline,
                                                  ),
                                                  style: const TextStyle(
                                                    fontSize: 12,
                                                    fontWeight: FontWeight.w600,
                                                    color:
                                                        AppColors.textPrimary,
                                                  ),
                                                ),
                                                const SizedBox(width: 6),
                                                Container(
                                                  padding: const EdgeInsets
                                                      .symmetric(
                                                      horizontal: 7,
                                                      vertical: 2),
                                                  decoration: BoxDecoration(
                                                    color: st.bg,
                                                    borderRadius:
                                                        BorderRadius.circular(
                                                            999),
                                                  ),
                                                  child: Text(
                                                    shortCandidateStatusLabel(
                                                        app.status),
                                                    style: TextStyle(
                                                      fontSize: 11,
                                                      fontWeight:
                                                          FontWeight.w700,
                                                      color: st.fg,
                                                    ),
                                                  ),
                                                ),
                                              ],
                                            ),
                                          ),
                                        );
                                      },
                                    ),
                                    if (group.applications.length > 3)
                                      InkWell(
                                        borderRadius:
                                            BorderRadius.circular(10),
                                        onTap: () {
                                          setState(() {
                                            if (isExpanded) {
                                              _expandedGroupKeys
                                                  .remove(group.groupKey);
                                            } else {
                                              _expandedGroupKeys
                                                  .add(group.groupKey);
                                            }
                                          });
                                        },
                                        child: Container(
                                          padding: const EdgeInsets.symmetric(
                                            horizontal: 10,
                                            vertical: 6,
                                          ),
                                          decoration: BoxDecoration(
                                            color: AppColors.sky
                                                .withValues(alpha: 0.6),
                                            borderRadius:
                                                BorderRadius.circular(10),
                                          ),
                                          child: Text(
                                            isExpanded
                                                ? 'Thu gọn ▴'
                                                : '+ $hiddenCount ca khác ▾',
                                            style: const TextStyle(
                                              fontSize: 12,
                                              fontWeight: FontWeight.w700,
                                              color: AppColors.primary,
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
                      childCount: groups.length,
                    ),
                  ),
                ),
              if (!isLoading && hasMore)
                SliverToBoxAdapter(
                  child: Padding(
                    padding: const EdgeInsets.fromLTRB(16, 0, 16, 24),
                    child: Center(
                      child: OutlinedButton.icon(
                        onPressed: isLoadingMore
                            ? null
                            : () => _isScoped
                                ? _loadMoreScopedCandidates()
                                : rec.loadMoreCandidates(),
                        icon: isLoadingMore
                            ? const SizedBox(
                                width: 15,
                                height: 15,
                                child: CircularProgressIndicator(strokeWidth: 2),
                              )
                            : const Icon(Icons.expand_more_rounded, size: 18),
                        label: Text(
                          isLoadingMore
                              ? 'Đang tải thêm...'
                              : 'Tải thêm ứng viên (${activeCandidates.length}/$totalCount)',
                        ),
                      ),
                    ),
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }
}

class _RemovableFilterChip extends StatelessWidget {
  final String label;
  final VoidCallback onRemove;

  const _RemovableFilterChip({
    required this.label,
    required this.onRemove,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.only(left: 10, right: 4, top: 4, bottom: 4),
      decoration: BoxDecoration(
        color: RecruiterPalette.brandSoft,
        borderRadius: BorderRadius.circular(999),
        border: Border.all(color: RecruiterPalette.brandBorder),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Text(
            label,
            style: const TextStyle(
              fontSize: 11.5,
              fontWeight: FontWeight.w600,
              color: RecruiterPalette.brandDark,
            ),
          ),
          const SizedBox(width: 2),
          InkWell(
            borderRadius: BorderRadius.circular(999),
            onTap: onRemove,
            child: const Padding(
              padding: EdgeInsets.all(2),
              child: Icon(
                CupertinoIcons.xmark,
                size: 13,
                color: RecruiterPalette.brandDark,
              ),
            ),
          ),
        ],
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
