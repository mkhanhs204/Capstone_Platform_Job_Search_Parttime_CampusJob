import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/filter_dropdown_bar.dart';
import '../../widgets/status_badge.dart';
import 'recruiter_candidate_detail_screen.dart';

class RecruiterCandidatesScreen extends StatefulWidget {
  final int? initialJobId;
  final String? initialJobTitle;

  const RecruiterCandidatesScreen({
    super.key,
    this.initialJobId,
    this.initialJobTitle,
  });

  @override
  State<RecruiterCandidatesScreen> createState() =>
      _RecruiterCandidatesScreenState();
}

class _RecruiterCandidatesScreenState extends State<RecruiterCandidatesScreen> {
  int? _selectedJobId;
  String _selectedStatus = 'ALL';
  final Set<int> _selectedCriterionIds = <int>{};
  String _matchMode = 'AND';
  bool _onlyRequiredMatched = false;

  static const List<FilterDropdownOption> _statusFilters = [
    FilterDropdownOption('ALL', 'Tất cả'),
    FilterDropdownOption('PENDING', 'Chờ duyệt'),
    FilterDropdownOption('OFFERED', 'Đã gửi Offer'),
    FilterDropdownOption('CONFIRMED', 'Đã xác nhận'),
    FilterDropdownOption('COMPLETED', 'Hoàn thành'),
    FilterDropdownOption('REJECTED', 'Đã từ chối'),
  ];

  @override
  void initState() {
    super.initState();
    _selectedJobId = widget.initialJobId;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadData();
    });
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
          status: _selectedStatus,
          matchedCriterionIds: _selectedCriterionIds.toList(),
          matchMode: _matchMode,
          onlyRequiredCriteriaMatched: _onlyRequiredMatched,
        ),
      ]);
    } else {
      await rec.fetchCandidates(
        jobId: null,
        status: _selectedStatus,
      );
    }
  }

  Future<void> _reloadCandidates() async {
    await context.read<RecruiterProvider>().fetchCandidates(
          jobId: _selectedJobId,
          status: _selectedStatus,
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

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();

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
            FilterDropdownBar(
              leadingText: 'Ứng viên (${rec.candidates.length})',
              selectedKey: _selectedStatus,
              options: _statusFilters,
              dropdownKey: const Key('recruiter_candidate_status_dropdown'),
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 8),
              onChanged: (next) {
                setState(() => _selectedStatus = next);
                _reloadCandidates();
              },
            ),
            _buildAiCriteriaFilterPanel(rec),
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
                            itemCount: rec.candidates.length,
                            itemBuilder: (context, index) {
                              final c = rec.candidates[index];
                              return Card(
                                margin: const EdgeInsets.only(bottom: 12),
                                child: InkWell(
                                  borderRadius: BorderRadius.circular(18),
                                  onTap: () => Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) =>
                                          RecruiterCandidateDetailScreen(
                                        jobId: c.jobId,
                                        applicationId: c.applicationId,
                                      ),
                                    ),
                                  ).then((_) => _loadData()),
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
                                              child: Text(
                                                c.fullName.isNotEmpty
                                                    ? c.fullName[0]
                                                        .toUpperCase()
                                                    : 'U',
                                                style: const TextStyle(
                                                  color: AppColors.primary,
                                                  fontWeight: FontWeight.w800,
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
                                            StatusBadge(status: c.status),
                                          ],
                                        ),
                                        const SizedBox(height: 10),
                                        Wrap(
                                          spacing: 8,
                                          runSpacing: 6,
                                          children: [
                                            if (c.workDate != null &&
                                                c.workDate!.isNotEmpty)
                                              _MetaPill(
                                                icon: Icons.calendar_today,
                                                text:
                                                    '${DateFormatter.formatDate(c.workDate)} ${DateFormatter.formatShiftDuration(c.startTime, c.endTime)}',
                                              ),
                                            if (c.totalCriteriaCount > 0)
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
