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

class RecruiterJobsScreen extends StatefulWidget {
  const RecruiterJobsScreen({super.key});

  @override
  State<RecruiterJobsScreen> createState() => _RecruiterJobsScreenState();
}

class _RecruiterJobsScreenState extends State<RecruiterJobsScreen> {
  final _searchController = TextEditingController();
  String _statusFilter = 'ALL';

  static const List<FilterDropdownOption> _filters = [
    FilterDropdownOption('ALL', 'Tất cả'),
    FilterDropdownOption('OPEN', 'Đang tuyển'),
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
    await context.read<RecruiterProvider>().fetchMyJobs(
          keyword: _searchController.text,
          status: _statusFilter,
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

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();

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
              leadingText: 'Danh sách tin (${rec.myJobs.length})',
              selectedKey: _statusFilter,
              options: _filters,
              dropdownKey: const Key('recruiter_job_status_dropdown'),
              padding: const EdgeInsets.fromLTRB(16, 4, 16, 8),
              onChanged: (next) {
                setState(() => _statusFilter = next);
                _loadJobs();
              },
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
                        : rec.myJobs.isEmpty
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
                            itemCount: rec.myJobs.length,
                            itemBuilder: (context, index) {
                              final job = rec.myJobs[index];
                              return _RecruiterJobCard(
                                job: job,
                                onViewCandidates: () => Navigator.push(
                                  context,
                                  MaterialPageRoute(
                                    builder: (_) => RecruiterCandidatesScreen(
                                      initialJobId: job.id,
                                      initialJobTitle: job.title,
                                    ),
                                  ),
                                ),
                                onEditJob: () => _editJob(job),
                                onToggleHidden: () =>
                                    rec.toggleJobVisibility(
                                        job.id, !job.isHidden),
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
  final VoidCallback onViewCandidates;
  final VoidCallback onEditJob;
  final VoidCallback onToggleHidden;
  final VoidCallback onCloseJob;

  const _RecruiterJobCard({
    required this.job,
    required this.onViewCandidates,
    required this.onEditJob,
    required this.onToggleHidden,
    required this.onCloseJob,
  });

  @override
  Widget build(BuildContext context) {
    final isOpen = job.status == 'OPEN';
    final isEditable = isOpen || job.status == 'DRAFT';
    final needsRevision = job.managerModerationStatus == 'CHANGES_REQUESTED';
    return Card(
      margin: const EdgeInsets.only(bottom: 12),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                StatusBadge(status: job.status),
                const SizedBox(width: 8),
                if (job.urgent)
                  Container(
                    padding:
                        const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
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
                  Padding(
                    padding: const EdgeInsets.only(left: 6),
                    child: Chip(
                      label: const Text('Đang ẩn', style: TextStyle(fontSize: 11)),
                      backgroundColor: AppColors.mist,
                    ),
                  ),
                const Spacer(),
                Text(
                  DateFormatter.formatDate(job.createdAtUtc),
                  style: const TextStyle(
                    fontSize: 11.5,
                    color: AppColors.textMuted,
                  ),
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
                  errorBuilder: (context, error, stackTrace) => const SizedBox.shrink(),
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
            Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [
                FilledButton.tonalIcon(
                  onPressed: onViewCandidates,
                  icon: const Icon(Icons.people_outline_rounded, size: 17),
                  label: Text('Xem ứng viên (${job.totalApplications})'),
                ),
                if (isEditable)
                  needsRevision
                      ? FilledButton.icon(
                          key: Key('edit_job_button_${job.id}'),
                          onPressed: onEditJob,
                          style: FilledButton.styleFrom(
                            backgroundColor: AppColors.warning,
                            foregroundColor: Colors.white,
                          ),
                          icon: const Icon(Icons.edit_rounded, size: 17),
                          label: const Text('Sửa & Gửi duyệt lại'),
                        )
                      : OutlinedButton.icon(
                          key: Key('edit_job_button_${job.id}'),
                          onPressed: onEditJob,
                          icon: const Icon(Icons.edit_outlined, size: 17),
                          label: const Text('Sửa tin'),
                        ),
                if (isOpen)
                  OutlinedButton.icon(
                    onPressed: onToggleHidden,
                    icon: Icon(
                      job.isHidden
                          ? Icons.visibility_rounded
                          : Icons.visibility_off_rounded,
                      size: 17,
                    ),
                    label: Text(job.isHidden ? 'Hiện tin' : 'Ẩn tin'),
                  ),
                if (isOpen)
                  OutlinedButton.icon(
                    onPressed: onCloseJob,
                    style: OutlinedButton.styleFrom(
                      foregroundColor: AppColors.error,
                      side: const BorderSide(color: AppColors.error),
                    ),
                    icon: const Icon(Icons.lock_outline, size: 17),
                    label: const Text('Đóng tin'),
                  ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}
