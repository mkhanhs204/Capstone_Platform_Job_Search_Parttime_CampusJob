import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/recruiter_model.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/filter_dropdown_bar.dart';
import '../../widgets/status_badge.dart';
import 'recruiter_candidates_screen.dart';
import 'recruiter_create_job_screen.dart';
import 'recruiter_job_detail_screen.dart';

class RecruiterJobsScreen extends StatefulWidget {
  const RecruiterJobsScreen({super.key});

  @override
  State<RecruiterJobsScreen> createState() => _RecruiterJobsScreenState();
}

class _RecruiterJobsScreenState extends State<RecruiterJobsScreen> {
  final _searchController = TextEditingController();
  String _statusFilter = 'ALL';
  int? _jobTypeFilter; // null = Tất cả, 1, 2, 3
  String _sortBy = 'NEWEST'; // NEWEST | MOST_CANDIDATES

  static const List<FilterDropdownOption> _filters = [
    FilterDropdownOption('ALL', 'Tất cả'),
    FilterDropdownOption('OPEN', 'Đang tuyển'),
    FilterDropdownOption('HIDDEN', 'Đang ẩn'),
    FilterDropdownOption('DRAFT', 'Bản nháp'),
    FilterDropdownOption('CLOSED', 'Đã đóng'),
    FilterDropdownOption('EXPIRED', 'Hết hạn'),
  ];

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadJobs();
    });
  }

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  Future<void> _loadJobs() async {
    final isHiddenFilter = _statusFilter == 'HIDDEN';
    await context.read<RecruiterProvider>().fetchMyJobs(
          keyword: _searchController.text,
          status: isHiddenFilter ? 'ALL' : _statusFilter,
          isHidden: isHiddenFilter ? true : null,
        );
  }

  Future<void> _editJob(RecruiterJobSummaryDto job) async {
    final rec = context.read<RecruiterProvider>();
    final detail = await rec.fetchJobManageDetail(job.id);
    if (!mounted) return;
    if (detail == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            rec.errorMessage ?? 'Không thể tải thông tin chi tiết để sửa tin.',
          ),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }
    await Navigator.push(
      context,
      MaterialPageRoute(
        builder: (_) => RecruiterCreateJobScreen(editingJob: detail),
      ),
    );
  }

  Future<void> _confirmToggleHidden(RecruiterJobSummaryDto job) async {
    final nextHidden = !job.isHidden;
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(nextHidden ? 'Ẩn tin tuyển dụng?' : 'Hiện lại tin tuyển dụng?'),
        content: Text(
          nextHidden
              ? 'Tin "${job.title}" sẽ tạm ẩn khỏi kết quả tìm kiếm của sinh viên.'
              : 'Tin "${job.title}" sẽ hiển thị trở lại với sinh viên.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () => Navigator.pop(ctx, true),
            child: Text(nextHidden ? 'Ẩn tin' : 'Hiện tin'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    final rec = context.read<RecruiterProvider>();
    final ok = await rec.toggleJobVisibility(job.id, nextHidden);
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? (nextHidden ? 'Đã ẩn tin tuyển dụng.' : 'Đã hiện lại tin tuyển dụng.')
              : (rec.errorMessage ?? 'Không thể cập nhật trạng thái hiển thị.'),
        ),
        backgroundColor: ok ? AppColors.success : AppColors.error,
      ),
    );
  }

  void _confirmCloseJob(RecruiterJobSummaryDto job) {
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Đóng tin tuyển dụng?'),
        content: Text(
          'Bạn có chắc chắn muốn đóng tin "${job.title}"? Sinh viên sẽ không thể nộp đơn mới.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
            onPressed: () async {
              Navigator.pop(ctx);
              final ok = await context
                  .read<RecruiterProvider>()
                  .closeJobPosting(job.id);
              if (!mounted) return;
              ScaffoldMessenger.of(context).showSnackBar(
                SnackBar(
                  content: Text(
                    ok
                        ? 'Đã đóng tin tuyển dụng.'
                        : (context.read<RecruiterProvider>().errorMessage ??
                            'Không thể đóng tin.'),
                  ),
                  backgroundColor: ok ? AppColors.success : AppColors.error,
                ),
              );
            },
            child: const Text('Đóng tin'),
          ),
        ],
      ),
    );
  }

  List<RecruiterJobSummaryDto> _filteredJobs(List<RecruiterJobSummaryDto> all) {
    final list = all.where((j) {
      if (_statusFilter == 'HIDDEN' && !j.isHidden) return false;
      if (_statusFilter == 'OPEN' && (j.status != 'OPEN' || j.isExpired)) {
        return false;
      }
      if (_statusFilter == 'DRAFT' && j.status != 'DRAFT') return false;
      if (_statusFilter == 'CLOSED' && j.status != 'CLOSED') return false;
      if (_statusFilter == 'EXPIRED' && (!j.isExpired || j.status == 'CLOSED')) {
        return false;
      }
      if (_jobTypeFilter != null && j.jobType != _jobTypeFilter) return false;
      return true;
    }).toList();

    if (_sortBy == 'MOST_CANDIDATES') {
      list.sort((a, b) => b.totalApplications.compareTo(a.totalApplications));
    } else {
      list.sort((a, b) => b.createdAtUtc.compareTo(a.createdAtUtc));
    }
    return list;
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final visibleJobs = _filteredJobs(rec.myJobs);

    return Scaffold(
      appBar: AppBar(
        title: const Text('Quản lý Tin tuyển dụng'),
        actions: [
          Padding(
            padding: const EdgeInsets.only(right: 12),
            child: FilledButton.icon(
              onPressed: () => Navigator.push(
                context,
                MaterialPageRoute(
                  builder: (_) => const RecruiterCreateJobScreen(),
                ),
              ),
              icon: const Icon(Icons.add_rounded, size: 18),
              label: const Text('Đăng tin'),
            ),
          ),
        ],
      ),
      body: ResponsiveContainer(
        maxWidth: 1040,
        child: Column(
          children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 12, 16, 6),
              child: TextField(
                controller: _searchController,
                decoration: InputDecoration(
                  hintText: 'Tìm theo tiêu đề công việc...',
                  prefixIcon: const Icon(Icons.search_rounded),
                  suffixIcon: _searchController.text.isNotEmpty
                      ? IconButton(
                          icon: const Icon(Icons.clear),
                          onPressed: () {
                            _searchController.clear();
                            setState(() {});
                            _loadJobs();
                          },
                        )
                      : null,
                ),
                onChanged: (_) => setState(() {}),
                onSubmitted: (_) => _loadJobs(),
              ),
            ),
            FilterDropdownBar(
              leadingText: 'Danh sách tin (${visibleJobs.length})',
              selectedKey: _statusFilter,
              options: _filters,
              dropdownKey: const Key('recruiter_job_status_dropdown'),
              padding: const EdgeInsets.fromLTRB(16, 4, 16, 4),
              onChanged: (next) {
                setState(() => _statusFilter = next);
                _loadJobs();
              },
            ),
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 2, 16, 8),
              child: Wrap(
                spacing: 6,
                runSpacing: 6,
                children: [
                  for (final entry in <(int?, String)>[
                    (null, 'Mọi loại tin'),
                    (1, 'Ca lẻ'),
                    (2, 'Ca định kỳ'),
                    (3, 'Dự án'),
                  ])
                    ChoiceChip(
                      label: Text(entry.$2, style: const TextStyle(fontSize: 12)),
                      selected: _jobTypeFilter == entry.$1,
                      onSelected: (_) =>
                          setState(() => _jobTypeFilter = entry.$1),
                    ),
                  ActionChip(
                    avatar: const Icon(Icons.sort_rounded, size: 16),
                    label: Text(
                      _sortBy == 'NEWEST' ? 'Mới nhất' : 'Nhiều ứng viên',
                      style: const TextStyle(fontSize: 12),
                    ),
                    onPressed: () => setState(() {
                      _sortBy = _sortBy == 'NEWEST'
                          ? 'MOST_CANDIDATES'
                          : 'NEWEST';
                    }),
                  ),
                ],
              ),
            ),
            Expanded(
              child: RefreshIndicator(
                onRefresh: _loadJobs,
                child: rec.isLoadingJobs
                    ? const Center(child: CircularProgressIndicator())
                    : (rec.errorMessage != null && rec.myJobs.isEmpty)
                        ? EmptyState(
                            icon: Icons.error_outline_rounded,
                            title: 'Không thể tải tin tuyển dụng',
                            description: rec.errorMessage!,
                            buttonText: 'Thử lại',
                            onButtonPressed: _loadJobs,
                          )
                        : visibleJobs.isEmpty
                            ? EmptyState(
                                icon: Icons.post_add_rounded,
                                title: 'Chưa có tin tuyển dụng nào',
                                description:
                                    'Tạo tin tuyển dụng mới để AI tự động đề xuất các ứng viên phù hợp nhất.',
                                buttonText: 'Đăng tin ngay',
                                onButtonPressed: () => Navigator.push(
                                  context,
                                  MaterialPageRoute(
                                    builder: (_) =>
                                        const RecruiterCreateJobScreen(),
                                  ),
                                ),
                              )
                            : ListView.builder(
                                padding: const EdgeInsets.all(16),
                                itemCount: visibleJobs.length,
                                itemBuilder: (context, index) {
                                  final job = visibleJobs[index];
                                  return _RecruiterJobCard(
                                    job: job,
                                    onOpenDetail: () => Navigator.push(
                                      context,
                                      MaterialPageRoute(
                                        builder: (_) =>
                                            RecruiterJobDetailScreen(
                                                jobId: job.id),
                                      ),
                                    ).then((_) => _loadJobs()),
                                    onViewCandidates: () => Navigator.push(
                                      context,
                                      MaterialPageRoute(
                                        builder: (_) =>
                                            RecruiterCandidatesScreen(
                                          initialJobId: job.id,
                                          initialJobTitle: job.title,
                                        ),
                                      ),
                                    ),
                                    onEditJob: () => _editJob(job),
                                    onToggleHidden: () =>
                                        _confirmToggleHidden(job),
                                    onCloseJob: () => _confirmCloseJob(job),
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

class _RecruiterJobCard extends StatelessWidget {
  final RecruiterJobSummaryDto job;
  final VoidCallback onOpenDetail;
  final VoidCallback onViewCandidates;
  final VoidCallback onEditJob;
  final VoidCallback onToggleHidden;
  final VoidCallback onCloseJob;

  const _RecruiterJobCard({
    required this.job,
    required this.onOpenDetail,
    required this.onViewCandidates,
    required this.onEditJob,
    required this.onToggleHidden,
    required this.onCloseJob,
  });

  @override
  Widget build(BuildContext context) {
    final isOpen = job.status == 'OPEN';
    final isEditable = job.canEditJob;
    final needsRevision = job.managerModerationStatus == 'CHANGES_REQUESTED';
    final isPendingModeration = job.managerModerationStatus == 'PENDING';
    final isRejectedModeration = job.managerModerationStatus == 'REJECTED';
    final isAiFlagged = job.aiModerationStatus == 'FLAGGED';

    return Card(
      margin: const EdgeInsets.only(bottom: 12),
      child: InkWell(
        borderRadius: BorderRadius.circular(18),
        onTap: onOpenDetail,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Wrap(
                      spacing: 6,
                      runSpacing: 6,
                      crossAxisAlignment: WrapCrossAlignment.center,
                      children: [
                        StatusBadge(
                          status: job.isExpired && isOpen
                              ? 'EXPIRED'
                              : job.status,
                        ),
                        Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 8, vertical: 3),
                          decoration: BoxDecoration(
                            color: AppColors.sky,
                            borderRadius: BorderRadius.circular(12),
                          ),
                          child: Text(
                            jobTypeBadgeLabel(job.jobType),
                            style: const TextStyle(
                              color: AppColors.primary,
                              fontSize: 11,
                              fontWeight: FontWeight.w700,
                            ),
                          ),
                        ),
                        if (job.urgent)
                          Container(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 8, vertical: 3),
                            decoration: BoxDecoration(
                              color: AppColors.urgentLight,
                              borderRadius: BorderRadius.circular(12),
                            ),
                            child: const Text(
                              'Tuyển gấp',
                              style: TextStyle(
                                color: AppColors.urgent,
                                fontSize: 11,
                                fontWeight: FontWeight.w700,
                              ),
                            ),
                          ),
                        if (job.isHidden)
                          Container(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 8, vertical: 3),
                            decoration: BoxDecoration(
                              color: AppColors.mist,
                              borderRadius: BorderRadius.circular(12),
                            ),
                            child: const Text(
                              'Đang ẩn',
                              style: TextStyle(
                                fontSize: 11,
                                fontWeight: FontWeight.w600,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                        if (isPendingModeration)
                          const StatusBadge(status: 'PENDING_REVIEW'),
                        if (isRejectedModeration)
                          const StatusBadge(status: 'REJECTED'),
                        if (isAiFlagged)
                          Container(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 8, vertical: 3),
                            decoration: BoxDecoration(
                              color: AppColors.warningLight,
                              borderRadius: BorderRadius.circular(12),
                            ),
                            child: const Text(
                              'AI cảnh báo',
                              style: TextStyle(
                                color: AppColors.sunDeep,
                                fontSize: 11,
                                fontWeight: FontWeight.w700,
                              ),
                            ),
                          ),
                      ],
                    ),
                  ),
                  const SizedBox(width: 4),
                  Text(
                    DateFormatter.formatDate(job.createdAtUtc),
                    style: const TextStyle(
                      fontSize: 11.5,
                      color: AppColors.textMuted,
                    ),
                  ),
                  if (isOpen &&
                      !job.isExpired &&
                      job.managerModerationStatus != 'PENDING' &&
                      job.managerModerationStatus != 'CHANGES_REQUESTED' &&
                      job.managerModerationStatus != 'REJECTED' &&
                      job.aiModerationStatus != 'REJECTED')
                    PopupMenuButton<String>(
                      padding: EdgeInsets.zero,
                      iconSize: 20,
                      tooltip: 'Tùy chọn',
                      onSelected: (v) {
                        if (v == 'toggle_hide') onToggleHidden();
                        if (v == 'close') onCloseJob();
                      },
                      itemBuilder: (_) => [
                        PopupMenuItem(
                          value: 'toggle_hide',
                          child: Row(
                            children: [
                              Icon(
                                job.isHidden
                                    ? Icons.visibility_rounded
                                    : Icons.visibility_off_rounded,
                                size: 17,
                              ),
                              const SizedBox(width: 8),
                              Text(job.isHidden ? 'Hiện tin' : 'Ẩn tin'),
                            ],
                          ),
                        ),
                        const PopupMenuItem(
                          value: 'close',
                          child: Row(
                            children: [
                              Icon(Icons.lock_outline,
                                  size: 17, color: AppColors.error),
                              SizedBox(width: 8),
                              Text('Đóng tin',
                                  style: TextStyle(color: AppColors.error)),
                            ],
                          ),
                        ),
                      ],
                    ),
                ],
              ),
              if (job.coverImageUrl?.isNotEmpty == true) ...[
                const SizedBox(height: 10),
                ClipRRect(
                  borderRadius: BorderRadius.circular(8),
                  child: Image.network(
                    job.coverImageUrl!,
                    height: 120,
                    width: double.infinity,
                    fit: BoxFit.cover,
                    errorBuilder: (context, error, stackTrace) =>
                        const SizedBox.shrink(),
                  ),
                ),
              ],
              const SizedBox(height: 10),
              Text(
                job.title,
                style: const TextStyle(
                  fontSize: 16,
                  fontWeight: FontWeight.w800,
                  color: AppColors.textPrimary,
                ),
              ),
              const SizedBox(height: 4),
              Text(
                '${job.categoryName} • ${job.isRemote ? "Làm từ xa" : job.address}',
                style: const TextStyle(
                  fontSize: 12.5,
                  color: AppColors.textSecondary,
                ),
              ),
              const SizedBox(height: 10),
              Wrap(
                spacing: 14,
                runSpacing: 6,
                children: [
                  Text(
                    CurrencyFormatter.formatSalaryDisplay(
                      salary: job.salary,
                      salaryType: job.salaryType,
                    ),
                    style: const TextStyle(
                      fontWeight: FontWeight.w800,
                      color: AppColors.primary,
                    ),
                  ),
                  Text(
                    '${job.totalApplications} đơn ứng tuyển',
                    style: const TextStyle(
                      fontSize: 13,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                  Text(
                    'Đã nhận ${job.totalConfirmed}/${job.totalVacancies} vị trí',
                    style: const TextStyle(
                      fontSize: 13,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ),
              if (needsRevision) ...[
                const SizedBox(height: 10),
                Container(
                  width: double.infinity,
                  padding:
                      const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
                  decoration: BoxDecoration(
                    color: AppColors.warningLight,
                    borderRadius: BorderRadius.circular(10),
                  ),
                  child: const Row(
                    children: [
                      Icon(Icons.edit_notifications_outlined,
                          size: 16, color: AppColors.warning),
                      SizedBox(width: 6),
                      Expanded(
                        child: Text(
                          'Quản lý yêu cầu chỉnh sửa lại tin trước khi duyệt tiếp.',
                          style: TextStyle(
                            fontSize: 12,
                            fontWeight: FontWeight.w600,
                            color: AppColors.navy,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ],
              const Divider(height: 22),
              Row(
                children: [
                  Expanded(
                    flex: isEditable ? 6 : 1,
                    child: FilledButton.tonalIcon(
                      onPressed: onViewCandidates,
                      style: isEditable
                          ? FilledButton.styleFrom(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 10, vertical: 10),
                            )
                          : null,
                      icon: const Icon(Icons.people_outline_rounded, size: 17),
                      label: Text(
                        'Xem ứng viên (${job.totalApplications})',
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                    ),
                  ),
                  if (isEditable) ...[
                    const SizedBox(width: 8),
                    Expanded(
                      flex: needsRevision ? 6 : 4,
                      child: needsRevision
                          ? FilledButton.icon(
                              key: Key('edit_job_button_${job.id}'),
                              onPressed: onEditJob,
                              style: FilledButton.styleFrom(
                                backgroundColor: AppColors.warning,
                                foregroundColor: Colors.white,
                                padding: const EdgeInsets.symmetric(
                                    horizontal: 10, vertical: 10),
                              ),
                              icon: const Icon(Icons.edit_rounded, size: 17),
                              label: const Text(
                                'Sửa & Gửi duyệt lại',
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                              ),
                            )
                          : OutlinedButton.icon(
                              key: Key('edit_job_button_${job.id}'),
                              onPressed: onEditJob,
                              style: OutlinedButton.styleFrom(
                                padding: const EdgeInsets.symmetric(
                                    horizontal: 10, vertical: 10),
                              ),
                              icon: const Icon(Icons.edit_outlined, size: 17),
                              label: const Text(
                                'Sửa tin',
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                              ),
                            ),
                    ),
                  ],
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}
