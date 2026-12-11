import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/utils/currency_formatter.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/recruiter_model.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/recruiter_ui_kit.dart';
import '../../widgets/status_badge.dart';
import 'recruiter_account_screen.dart';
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

  static const List<({String key, String label})> _filters = [
    (key: 'ALL', label: 'Tất cả'),
    (key: 'OPEN', label: 'Đang tuyển'),
    (key: 'HIDDEN', label: 'Đang ẩn'),
    (key: 'DRAFT', label: 'Bản nháp'),
    (key: 'CLOSED', label: 'Đã đóng'),
    (key: 'EXPIRED', label: 'Hết hạn'),
  ];

  static const List<({String key, String label})> _sortOptions = [
    (key: 'NEWEST', label: 'Mới nhất'),
    (key: 'MOST_CANDIDATES', label: 'Nhiều ứng viên nhất'),
  ];

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<RecruiterProvider>().fetchRecruiterProfile();
      _loadJobs();
    });
  }

  Future<void> _handleOpenCreateJob() async {
    final rec = context.read<RecruiterProvider>();
    final profile = rec.profile;
    if (profile != null && !profile.hasCompletePublishingProfile) {
      final missing = profile.missingPublishingProfileFields;
      final goUpdate = await showDialog<bool>(
        context: context,
        builder: (ctx) => AlertDialog(
          title: const Text('Hoàn thiện hồ sơ nhà tuyển dụng'),
          content: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text(
                'Bạn cần cập nhật đầy đủ các thông tin sau trong Hồ sơ nhà tuyển dụng mới có thể đăng tin:',
              ),
              const SizedBox(height: 10),
              ...missing.map(
                (item) => Padding(
                  padding: const EdgeInsets.only(bottom: 4),
                  child: Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Text(
                        '• ',
                        style: TextStyle(
                          fontWeight: FontWeight.w700,
                          color: Color(0xFFB45309),
                        ),
                      ),
                      Expanded(
                        child: Text(
                          item,
                          style: const TextStyle(fontWeight: FontWeight.w600),
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            ],
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(ctx, false),
              child: const Text('Để sau'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(ctx, true),
              child: const Text('Cập nhật hồ sơ ngay'),
            ),
          ],
        ),
      );
      if (goUpdate == true && mounted) {
        await Navigator.push(
          context,
          MaterialPageRoute(builder: (_) => const RecruiterAccountScreen()),
        );
        if (mounted) {
          await context.read<RecruiterProvider>().fetchRecruiterProfile();
        }
      }
      return;
    }

    await Navigator.push(
      context,
      MaterialPageRoute(builder: (_) => const RecruiterCreateJobScreen()),
    );
    if (mounted) {
      await _loadJobs();
    }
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
    if (mounted) {
      await _loadJobs();
    }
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

  void _confirmDeleteDraft(RecruiterJobSummaryDto job) {
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận xóa bản nháp'),
        content: Text(
          'Bạn có chắc chắn muốn xóa vĩnh viễn bản nháp "${job.title}"? Thao tác này không thể hoàn tác.',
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
                  .deleteDraftJob(job.id);
              if (!mounted) return;
              ScaffoldMessenger.of(context).showSnackBar(
                SnackBar(
                  content: Text(
                    ok
                        ? 'Đã xóa bản nháp thành công.'
                        : (context.read<RecruiterProvider>().errorMessage ??
                            'Không thể xóa bản nháp.'),
                  ),
                  backgroundColor: ok ? AppColors.success : AppColors.error,
                ),
              );
            },
            child: const Text('Xóa nháp'),
          ),
        ],
      ),
    );
  }

  void _confirmCloseJob(RecruiterJobSummaryDto job) {
    final appsWarning = job.totalApplications > 0
        ? '\n\nTin này hiện có ${job.totalApplications} đơn ứng tuyển (${job.totalConfirmed} đã chốt). Các đơn đã xác nhận vẫn tiếp tục được theo dõi và đánh giá bình thường.'
        : '';
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Đóng tin tuyển dụng?'),
        content: Text(
          'Bạn có chắc chắn muốn đóng tin "${job.title}"? Sinh viên sẽ không thể nộp đơn mới. Thao tác này không thể hoàn tác.$appsWarning',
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
      if (_statusFilter == 'HIDDEN' &&
          (!j.isHidden ||
              j.status != 'OPEN' ||
              j.isExpired ||
              j.aiModerationStatus == 'PENDING' ||
              j.aiModerationStatus == 'REJECTED' ||
              j.managerModerationStatus == 'PENDING' ||
              j.managerModerationStatus == 'CHANGES_REQUESTED' ||
              j.managerModerationStatus == 'REJECTED')) {
        return false;
      }
      if (_statusFilter == 'OPEN' &&
          (j.status != 'OPEN' ||
              j.isExpired ||
              j.aiModerationStatus == 'REJECTED' ||
              j.managerModerationStatus == 'REJECTED')) {
        return false;
      }
      if (_statusFilter == 'DRAFT' && j.status != 'DRAFT') return false;
      if (_statusFilter == 'CLOSED' && j.status != 'CLOSED') return false;
      if (_statusFilter == 'EXPIRED' &&
          (!j.isExpired || j.status == 'CLOSED' || j.status == 'DRAFT')) {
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
      backgroundColor: RecruiterPalette.canvas,
      body: ResponsiveContainer(
        maxWidth: 1040,
        child: RefreshIndicator(
          onRefresh: _loadJobs,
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
                title: const Text(
                  'Tin tuyển dụng',
                  style: TextStyle(
                    fontSize: 16.5,
                    fontWeight: FontWeight.w700,
                    color: RecruiterPalette.ink,
                  ),
                ),
                actions: [
                  Padding(
                    padding: const EdgeInsets.only(right: 12),
                    child: FilledButton.icon(
                      style: FilledButton.styleFrom(
                        backgroundColor: RecruiterPalette.brand,
                        foregroundColor: Colors.white,
                        elevation: 0,
                        padding: const EdgeInsets.symmetric(
                            horizontal: 12, vertical: 8),
                        minimumSize: const Size(0, 36),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(10),
                        ),
                      ),
                      onPressed: _handleOpenCreateJob,
                      icon: const Icon(CupertinoIcons.plus, size: 15),
                      label: const Text(
                        'Đăng tin',
                        style: TextStyle(
                            fontSize: 13, fontWeight: FontWeight.w600),
                      ),
                    ),
                  ),
                ],
              ),
              if (rec.profile != null &&
                  !rec.profile!.hasCompletePublishingProfile)
                SliverToBoxAdapter(
                  child: Container(
                    margin: const EdgeInsets.fromLTRB(16, 12, 16, 4),
                    padding: const EdgeInsets.all(14),
                    decoration: BoxDecoration(
                      color: const Color(0xFFFFFBEB),
                      borderRadius: BorderRadius.circular(14),
                      border: Border.all(color: const Color(0xFFFCD34D)),
                    ),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Text(
                          'Bắt buộc cập nhật hồ sơ nhà tuyển dụng trước khi đăng tin',
                          style: TextStyle(
                            fontSize: 13.5,
                            fontWeight: FontWeight.w700,
                            color: Color(0xFF92400E),
                          ),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          'Còn thiếu: ${rec.profile!.missingPublishingProfileFields.join(', ')}.',
                          style: const TextStyle(
                            fontSize: 12.5,
                            color: Color(0xFF78350F),
                          ),
                        ),
                        const SizedBox(height: 10),
                        FilledButton(
                          style: FilledButton.styleFrom(
                            backgroundColor: const Color(0xFFD97706),
                            foregroundColor: Colors.white,
                            padding: const EdgeInsets.symmetric(
                              horizontal: 14,
                              vertical: 8,
                            ),
                            minimumSize: const Size(0, 34),
                          ),
                          onPressed: () async {
                            final recProvider =
                                context.read<RecruiterProvider>();
                            await Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) => const RecruiterAccountScreen(),
                              ),
                            );
                            if (mounted) {
                              await recProvider.fetchRecruiterProfile();
                            }
                          },
                          child: const Text(
                            'Cập nhật hồ sơ ngay',
                            style: TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w700,
                            ),
                          ),
                        ),
                      ],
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
                                  hintText: 'Tìm tin tuyển dụng...',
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
                                            _loadJobs();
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
                                onSubmitted: (_) => _loadJobs(),
                              ),
                            ),
                          ),
                          const SizedBox(width: 8),
                          RecruiterFilterMenuButton(
                            menuKey: const Key('recruiter_job_status_dropdown'),
                            selectedKey: _statusFilter,
                            options: _filters,
                            onChanged: (next) {
                              setState(() => _statusFilter = next);
                              _loadJobs();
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
                      const SizedBox(height: 10),
                      Container(
                        padding: const EdgeInsets.all(3),
                        decoration: BoxDecoration(
                          color: RecruiterPalette.surfaceSubtle,
                          borderRadius: BorderRadius.circular(10),
                          border: Border.all(color: RecruiterPalette.border),
                        ),
                        child: Row(
                          children: [
                            for (final entry in <(int?, String)>[
                              (null, 'Mọi loại'),
                              (1, 'Theo ca'),
                              (2, 'Định kỳ'),
                              (3, 'Dự án'),
                            ])
                              Expanded(
                                child: InkWell(
                                  borderRadius: BorderRadius.circular(8),
                                  onTap: () =>
                                      setState(() => _jobTypeFilter = entry.$1),
                                  child: AnimatedContainer(
                                    duration: const Duration(milliseconds: 140),
                                    padding:
                                        const EdgeInsets.symmetric(vertical: 7),
                                    decoration: BoxDecoration(
                                      color: _jobTypeFilter == entry.$1
                                          ? RecruiterPalette.brand
                                          : Colors.transparent,
                                      borderRadius: BorderRadius.circular(8),
                                    ),
                                    child: Text(
                                      entry.$2,
                                      textAlign: TextAlign.center,
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                      style: TextStyle(
                                        fontSize: 12,
                                        fontWeight: _jobTypeFilter == entry.$1
                                            ? FontWeight.w600
                                            : FontWeight.w500,
                                        color: _jobTypeFilter == entry.$1
                                            ? Colors.white
                                            : RecruiterPalette.inkSecondary,
                                      ),
                                    ),
                                  ),
                                ),
                              ),
                          ],
                        ),
                      ),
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
                          '${visibleJobs.length} tin tuyển dụng • ${_sortBy == 'NEWEST' ? 'Mới nhất' : 'Nhiều ứng viên'}',
                          style: const TextStyle(
                            fontSize: 12.5,
                            fontWeight: FontWeight.w600,
                            color: RecruiterPalette.inkSecondary,
                          ),
                        ),
                      ),
                      if (_searchController.text.isNotEmpty ||
                          _statusFilter != 'ALL' ||
                          _jobTypeFilter != null ||
                          _sortBy != 'NEWEST')
                        InkWell(
                          borderRadius: BorderRadius.circular(6),
                          onTap: () {
                            _searchController.clear();
                            setState(() {
                              _statusFilter = 'ALL';
                              _jobTypeFilter = null;
                              _sortBy = 'NEWEST';
                            });
                            _loadJobs();
                          },
                          child: const Padding(
                            padding: EdgeInsets.symmetric(
                                horizontal: 6, vertical: 2),
                            child: Text(
                              'Đặt lại',
                              style: TextStyle(
                                fontSize: 12.5,
                                fontWeight: FontWeight.w600,
                                color: RecruiterPalette.brand,
                              ),
                            ),
                          ),
                        ),
                    ],
                  ),
                ),
              ),
              if (rec.isLoadingJobs)
                const SliverFillRemaining(
                  hasScrollBody: false,
                  child: Center(child: CircularProgressIndicator()),
                )
              else if (rec.errorMessage != null && rec.myJobs.isEmpty)
                SliverFillRemaining(
                  hasScrollBody: false,
                  child: EmptyState(
                    icon: Icons.error_outline_rounded,
                    title: 'Không thể tải tin tuyển dụng',
                    description: rec.errorMessage!,
                    buttonText: 'Thử lại',
                    onButtonPressed: _loadJobs,
                  ),
                )
              else if (visibleJobs.isEmpty)
                SliverFillRemaining(
                  hasScrollBody: false,
                  child: EmptyState(
                    icon: Icons.post_add_rounded,
                    title: 'Chưa có tin tuyển dụng nào',
                    description:
                        'Tạo tin tuyển dụng mới để AI tự động đề xuất các ứng viên phù hợp nhất.',
                    buttonText: 'Đăng tin ngay',
                    onButtonPressed: _handleOpenCreateJob,
                  ),
                )
              else
                SliverPadding(
                  padding: const EdgeInsets.fromLTRB(16, 4, 16, 20),
                  sliver: SliverList(
                    delegate: SliverChildBuilderDelegate(
                      (context, index) {
                        final job = visibleJobs[index];
                        return _RecruiterJobCard(
                          job: job,
                          onOpenDetail: () => Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) =>
                                  RecruiterJobDetailScreen(jobId: job.id),
                            ),
                          ).then((_) => _loadJobs()),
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
                          onToggleHidden: () => _confirmToggleHidden(job),
                          onCloseJob: () => _confirmCloseJob(job),
                          onDeleteDraft: () => _confirmDeleteDraft(job),
                        );
                      },
                      childCount: visibleJobs.length,
                    ),
                  ),
                ),
              if (!rec.isLoadingJobs && rec.hasMoreMyJobs)
                SliverToBoxAdapter(
                  child: Padding(
                    padding: const EdgeInsets.fromLTRB(16, 0, 16, 24),
                    child: Center(
                      child: OutlinedButton.icon(
                        onPressed: rec.isLoadingMoreJobs
                            ? null
                            : () => rec.loadMoreMyJobs(),
                        icon: rec.isLoadingMoreJobs
                            ? const SizedBox(
                                width: 15,
                                height: 15,
                                child: CircularProgressIndicator(strokeWidth: 2),
                              )
                            : const Icon(Icons.expand_more_rounded, size: 18),
                        label: Text(
                          rec.isLoadingMoreJobs
                              ? 'Đang tải thêm...'
                              : 'Tải thêm tin (${rec.myJobs.length}/${rec.myJobsTotalCount})',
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

class _RecruiterJobCard extends StatelessWidget {
  final RecruiterJobSummaryDto job;
  final VoidCallback onOpenDetail;
  final VoidCallback onViewCandidates;
  final VoidCallback onEditJob;
  final VoidCallback onToggleHidden;
  final VoidCallback onCloseJob;
  final VoidCallback onDeleteDraft;

  const _RecruiterJobCard({
    required this.job,
    required this.onOpenDetail,
    required this.onViewCandidates,
    required this.onEditJob,
    required this.onToggleHidden,
    required this.onCloseJob,
    required this.onDeleteDraft,
  });

  @override
  Widget build(BuildContext context) {
    final isOpen = job.status == 'OPEN';
    final isEditable = job.canEditJob;
    final needsRevision = job.managerModerationStatus == 'CHANGES_REQUESTED';
    final isPendingModeration = job.managerModerationStatus == 'PENDING';
    final isRejectedModeration = job.managerModerationStatus == 'REJECTED' ||
        job.aiModerationStatus == 'REJECTED';
    final isAiFlagged = job.aiModerationStatus == 'FLAGGED' &&
        job.managerModerationStatus != 'APPROVED';

    return RecruiterSurfaceCard(
      margin: const EdgeInsets.only(bottom: 12),
      onTap: onOpenDetail,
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
                    if (job.status == 'DRAFT')
                      const StatusBadge(status: 'DRAFT')
                    else if (job.status == 'CLOSED')
                      const StatusBadge(status: 'CLOSED')
                    else if (job.status == 'EXPIRED' || (job.isExpired && isOpen))
                      const StatusBadge(status: 'EXPIRED')
                    else if (isRejectedModeration)
                      Container(
                        padding: const EdgeInsets.symmetric(
                            horizontal: 8, vertical: 3),
                        decoration: BoxDecoration(
                          color: RecruiterPalette.dangerSoft,
                          borderRadius: BorderRadius.circular(6),
                        ),
                        child: const Text(
                          'Bị từ chối',
                          style: TextStyle(
                            color: RecruiterPalette.danger,
                            fontSize: 11,
                            fontWeight: FontWeight.w700,
                          ),
                        ),
                      )
                    else if (needsRevision)
                      const StatusBadge(status: 'CHANGES_REQUESTED')
                    else if (isPendingModeration || isAiFlagged)
                      const StatusBadge(status: 'PENDING_REVIEW')
                    else if (job.isHidden)
                      Container(
                        padding: const EdgeInsets.symmetric(
                            horizontal: 8, vertical: 3),
                        decoration: BoxDecoration(
                          color: RecruiterPalette.surfaceSubtle,
                          borderRadius: BorderRadius.circular(6),
                        ),
                        child: const Text(
                          'Đang ẩn',
                          style: TextStyle(
                            fontSize: 11,
                            fontWeight: FontWeight.w500,
                            color: RecruiterPalette.inkMuted,
                          ),
                        ),
                      )
                    else
                      StatusBadge(status: job.status),
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 3),
                      decoration: BoxDecoration(
                        color: RecruiterPalette.surfaceSubtle,
                        borderRadius: BorderRadius.circular(6),
                        border: Border.all(color: RecruiterPalette.border),
                      ),
                      child: Text(
                        jobTypeBadgeLabel(job.jobType),
                        style: const TextStyle(
                          color: RecruiterPalette.inkSecondary,
                          fontSize: 11,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                    ),
                    if (job.urgent)
                      Container(
                        padding: const EdgeInsets.symmetric(
                            horizontal: 8, vertical: 3),
                        decoration: BoxDecoration(
                          color: RecruiterPalette.dangerSoft,
                          borderRadius: BorderRadius.circular(6),
                        ),
                        child: const Text(
                          'Tuyển gấp',
                          style: TextStyle(
                            color: RecruiterPalette.danger,
                            fontSize: 11,
                            fontWeight: FontWeight.w600,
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
                  color: RecruiterPalette.inkMuted,
                ),
              ),
              if (isOpen &&
                  !job.isExpired &&
                  job.aiModerationStatus != 'PENDING' &&
                  job.managerModerationStatus != 'PENDING' &&
                  job.managerModerationStatus != 'CHANGES_REQUESTED' &&
                  job.managerModerationStatus != 'REJECTED' &&
                  job.aiModerationStatus != 'REJECTED')
                PopupMenuButton<String>(
                  padding: EdgeInsets.zero,
                  icon: const Icon(
                    CupertinoIcons.ellipsis,
                    size: 18,
                    color: RecruiterPalette.inkSecondary,
                  ),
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
                                ? CupertinoIcons.eye
                                : CupertinoIcons.eye_slash,
                            size: 16,
                            color: RecruiterPalette.ink,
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
                          Icon(CupertinoIcons.lock,
                              size: 16, color: RecruiterPalette.danger),
                          SizedBox(width: 8),
                          Text('Đóng tin',
                              style: TextStyle(color: RecruiterPalette.danger)),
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
              borderRadius: BorderRadius.circular(10),
              child: Image.network(
                ApiClient.resolveMediaUrl(job.coverImageUrl!),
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
              fontSize: 15.5,
              fontWeight: FontWeight.w700,
              color: RecruiterPalette.ink,
              height: 1.3,
            ),
          ),
          const SizedBox(height: 5),
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Padding(
                padding: const EdgeInsets.only(top: 2),
                child: Icon(
                  job.isRemote
                      ? CupertinoIcons.desktopcomputer
                      : CupertinoIcons.location,
                  size: 13.5,
                  color: RecruiterPalette.inkMuted,
                ),
              ),
              const SizedBox(width: 5),
              Expanded(
                child: Text(
                  '${job.categoryName} • ${job.isRemote ? "Làm từ xa" : job.address}',
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(
                    fontSize: 12.5,
                    color: RecruiterPalette.inkSecondary,
                    height: 1.35,
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          Container(
            width: double.infinity,
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
            decoration: BoxDecoration(
              color: RecruiterPalette.brandSoft.withValues(alpha: 0.5),
              borderRadius: BorderRadius.circular(10),
              border: Border.all(
                  color: RecruiterPalette.brandBorder.withValues(alpha: 0.6)),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  CurrencyFormatter.formatSalaryDisplay(
                    salary: job.salary,
                    salaryType: job.salaryType,
                  ),
                  style: const TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w700,
                    color: RecruiterPalette.brandDark,
                  ),
                ),
                const SizedBox(height: 4),
                Wrap(
                  spacing: 12,
                  runSpacing: 4,
                  children: [
                    Text(
                      '${job.totalApplications} đơn ứng tuyển',
                      style: const TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w500,
                        color: RecruiterPalette.inkSecondary,
                      ),
                    ),
                    Text(
                      'Đã nhận ${job.totalConfirmed}/${job.totalVacancies} vị trí',
                      style: const TextStyle(
                        fontSize: 12.5,
                        color: RecruiterPalette.inkSecondary,
                      ),
                    ),
                  ],
                ),
              ],
            ),
          ),
          if (needsRevision) ...[
            const SizedBox(height: 10),
            Container(
              width: double.infinity,
              padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
              decoration: BoxDecoration(
                color: RecruiterPalette.warningSoft,
                borderRadius: BorderRadius.circular(8),
                border: Border.all(color: const Color(0xFFFDE68A)),
              ),
              child: const Row(
                children: [
                  Icon(CupertinoIcons.exclamationmark_circle,
                      size: 15, color: RecruiterPalette.warning),
                  SizedBox(width: 6),
                  Expanded(
                    child: Text(
                      'Quản lý yêu cầu chỉnh sửa lại tin trước khi duyệt tiếp.',
                      style: TextStyle(
                        fontSize: 12,
                        fontWeight: FontWeight.w500,
                        color: RecruiterPalette.ink,
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ],
          const Divider(height: 22, color: RecruiterPalette.borderSubtle),
          Row(
            children: [
              if (job.status == 'DRAFT') ...[
                OutlinedButton.icon(
                  onPressed: onDeleteDraft,
                  style: OutlinedButton.styleFrom(
                    foregroundColor: AppColors.error,
                    side: BorderSide(
                        color: AppColors.error.withValues(alpha: 0.45)),
                    padding: const EdgeInsets.symmetric(
                        horizontal: 12, vertical: 10),
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(10),
                    ),
                  ),
                  icon: const Icon(CupertinoIcons.trash, size: 15),
                  label: const Text(
                    'Xóa nháp',
                    maxLines: 1,
                    softWrap: false,
                    style:
                        TextStyle(fontSize: 13, fontWeight: FontWeight.w600),
                  ),
                ),
                const SizedBox(width: 8),
              ],
              if (job.status != 'DRAFT')
                Expanded(
                  flex: isEditable ? 6 : 1,
                  child: FilledButton.tonalIcon(
                    onPressed: onViewCandidates,
                    style: FilledButton.styleFrom(
                      backgroundColor: RecruiterPalette.brandSoft,
                      foregroundColor: RecruiterPalette.brandDark,
                      padding: const EdgeInsets.symmetric(
                          horizontal: 10, vertical: 10),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(10),
                        side: const BorderSide(
                            color: RecruiterPalette.brandBorder),
                      ),
                    ),
                    icon: const Icon(CupertinoIcons.person_2, size: 16),
                    label: Text(
                      'Xem ứng viên (${job.totalApplications})',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                          fontSize: 13, fontWeight: FontWeight.w600),
                    ),
                  ),
                ),
              if (isEditable) ...[
                if (job.status != 'DRAFT') const SizedBox(width: 8),
                Expanded(
                  flex: job.status == 'DRAFT'
                      ? 1
                      : (needsRevision ? 6 : 4),
                  child: needsRevision
                      ? FilledButton.icon(
                          key: Key('edit_job_button_${job.id}'),
                          onPressed: onEditJob,
                          style: FilledButton.styleFrom(
                            backgroundColor: RecruiterPalette.warning,
                            foregroundColor: Colors.white,
                            padding: const EdgeInsets.symmetric(
                                horizontal: 10, vertical: 10),
                            shape: RoundedRectangleBorder(
                              borderRadius: BorderRadius.circular(10),
                            ),
                          ),
                          icon: const Icon(CupertinoIcons.pencil, size: 15),
                          label: const Text(
                            'Sửa & Gửi duyệt lại',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: TextStyle(
                                fontSize: 12.5, fontWeight: FontWeight.w600),
                          ),
                        )
                      : OutlinedButton.icon(
                          key: Key('edit_job_button_${job.id}'),
                          onPressed: onEditJob,
                          style: OutlinedButton.styleFrom(
                            foregroundColor: RecruiterPalette.ink,
                            side: const BorderSide(
                                color: RecruiterPalette.border),
                            padding: const EdgeInsets.symmetric(
                                horizontal: 10, vertical: 10),
                            shape: RoundedRectangleBorder(
                              borderRadius: BorderRadius.circular(10),
                            ),
                          ),
                          icon: const Icon(CupertinoIcons.pencil, size: 15),
                          label: const Text(
                            'Sửa tin',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: TextStyle(
                                fontSize: 13, fontWeight: FontWeight.w600),
                          ),
                        ),
                ),
              ],
            ],
          ),
        ],
      ),
    );
  }
}
