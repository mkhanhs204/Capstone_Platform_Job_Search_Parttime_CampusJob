import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import '../../widgets/recruiter_ui_kit.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/utils/currency_formatter.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/recruiter_model.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/confirm_dialog.dart';
import '../../widgets/status_badge.dart';
import 'recruiter_candidates_screen.dart';
import 'recruiter_create_job_screen.dart';

class RecruiterJobDetailScreen extends StatefulWidget {
  final int jobId;

  const RecruiterJobDetailScreen({super.key, required this.jobId});

  @override
  State<RecruiterJobDetailScreen> createState() =>
      _RecruiterJobDetailScreenState();
}

class _RecruiterJobDetailScreenState extends State<RecruiterJobDetailScreen> {
  bool _expandDescription = false;
  Map<String, dynamic>? _criteriaMeta;

  static String _formatDaysOfWeekVi(String raw) {
    const names = <int, String>{
      1: 'T2',
      2: 'T3',
      3: 'T4',
      4: 'T5',
      5: 'T6',
      6: 'T7',
      7: 'CN',
      0: 'CN',
    };
    final nums = raw
        .replaceAll('[', '')
        .replaceAll(']', '')
        .split(',')
        .map((e) => int.tryParse(e.trim()))
        .whereType<int>()
        .map((d) => d == 0 ? 7 : d)
        .where((d) => d >= 1 && d <= 7)
        .toSet()
        .toList()
      ..sort();
    if (nums.isEmpty) return '';
    return nums.map((n) => names[n] ?? 'T$n').join(', ');
  }

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _reload();
    });
  }

  Future<void> _reload() async {
    final rec = context.read<RecruiterProvider>();
    await rec.fetchJobManageDetail(widget.jobId);
    final meta = await rec.fetchJobCriteriaManagement(widget.jobId);
    if (mounted) {
      setState(() => _criteriaMeta = meta);
    }
  }

  bool _isExpired(RecruiterJobDetailDto job) {
    if (job.status == 'EXPIRED') return true;
    if (job.expiredAtUtc == null || job.expiredAtUtc!.isEmpty) return false;
    final dt = DateFormatter.tryParseUtc(job.expiredAtUtc);
    return dt != null && dt.isBefore(DateTime.now().toUtc());
  }

  bool _isRejected(RecruiterJobDetailDto job) =>
      job.managerModerationStatus == 'REJECTED' ||
      job.aiModerationStatus == 'REJECTED';

  bool _canManageOpenActions(RecruiterJobDetailDto job) =>
      job.status == 'OPEN' &&
      !_isExpired(job) &&
      !_isRejected(job) &&
      job.aiModerationStatus != 'PENDING' &&
      job.managerModerationStatus != 'PENDING' &&
      job.managerModerationStatus != 'CHANGES_REQUESTED';

  bool _canEdit(RecruiterJobDetailDto job) {
    if (_isRejected(job)) return false;
    if (job.status == 'DRAFT') return true;
    if (job.status != 'OPEN' || _isExpired(job)) return false;
    if (job.managerModerationStatus == 'CHANGES_REQUESTED') return true;
    return job.totalApplications == 0;
  }

  Future<void> _confirmToggleHidden(RecruiterJobDetailDto job) async {
    final nextHidden = !job.isHidden;
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(nextHidden ? 'Ẩn tin tuyển dụng?' : 'Hiện lại tin tuyển dụng?'),
        content: Text(
          nextHidden
              ? 'Tin sẽ tạm ẩn khỏi kết quả tìm kiếm của sinh viên cho đến khi bạn mở hiện lại.'
              : 'Tin sẽ hiển thị trở lại với sinh viên đang tìm việc.',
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
    if (ok) await _reload();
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

  Future<void> _confirmCloseJob(RecruiterJobDetailDto job) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Đóng tin tuyển dụng?'),
        content: Text(
          'Bạn có chắc chắn muốn đóng tin "${job.title}"? Tin sẽ ngừng nhận hồ sơ mới và không thể gửi thêm lời mời nhận việc mới. Toàn bộ ứng viên đã xác nhận vẫn tiếp tục được theo dõi và đánh giá. Thao tác này không thể hoàn tác.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Đóng tin'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    final rec = context.read<RecruiterProvider>();
    final ok = await rec.closeJobPosting(job.id);
    if (!mounted) return;
    if (ok) await _reload();
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? 'Đã đóng tin tuyển dụng.'
              : (rec.errorMessage ?? 'Không thể đóng tin.'),
        ),
        backgroundColor: ok ? AppColors.success : AppColors.error,
      ),
    );
  }

  Future<void> _confirmDeleteDraft(RecruiterJobDetailDto job) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận xóa bản nháp'),
        content: Text(
          'Bạn có chắc chắn muốn xóa vĩnh viễn bản nháp "${job.title}"? Thao tác này không thể hoàn tác.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xóa nháp'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    final rec = context.read<RecruiterProvider>();
    final ok = await rec.deleteDraftJob(job.id);
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? 'Đã xóa bản nháp thành công.'
              : (rec.errorMessage ?? 'Không thể xóa bản nháp.'),
        ),
        backgroundColor: ok ? AppColors.success : AppColors.error,
      ),
    );
    if (ok) {
      Navigator.pop(context, true);
    }
  }

  Future<void> _showEditCriteriaDialog(RecruiterJobDetailDto job) async {
    final items = job.candidateCriteria
        .map((c) => <String, dynamic>{
              if (c.id > 0) 'id': c.id,
              'criterionName': c.criterionName,
              'criterionValue': c.criterionValue,
              'isRequired': c.isRequired,
            })
        .toList();
    final nameCtrl = TextEditingController();
    final valCtrl = TextEditingController();
    bool isRequired = true;
    bool isSubmitting = false;
    String? modalError;

    await showDialog<void>(
      context: context,
      barrierDismissible: false,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setModalState) => AlertDialog(
          title: const Text('Quản lý tiêu chí sàng lọc AI'),
          content: SizedBox(
            width: 420,
            child: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  if (modalError != null) ...[
                    Container(
                      width: double.infinity,
                      margin: const EdgeInsets.only(bottom: 10),
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(
                        color: AppColors.errorLight,
                        borderRadius: BorderRadius.circular(8),
                        border: Border.all(
                            color: AppColors.error.withValues(alpha: 0.4)),
                      ),
                      child: Text(
                        modalError!,
                        style: const TextStyle(
                          fontSize: 12.5,
                          color: AppColors.error,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                    ),
                  ],
                  if (items.isEmpty)
                    const Text(
                      'Chưa có tiêu chí nào. Bạn có thể thêm tối đa 5 tiêu chí.',
                      style: TextStyle(
                        fontSize: 12.5,
                        color: AppColors.textSecondary,
                      ),
                    )
                  else
                    ...items.asMap().entries.map((e) {
                      final c = e.value;
                      return ListTile(
                        dense: true,
                        contentPadding: EdgeInsets.zero,
                        title: Text(
                          '${c['criterionName']}: ${c['criterionValue']}',
                          style: const TextStyle(
                              fontSize: 13, fontWeight: FontWeight.w600),
                        ),
                        subtitle: Text(
                          c['isRequired'] == true ? 'Bắt buộc' : 'Ưu tiên',
                          style: const TextStyle(fontSize: 11.5),
                        ),
                        trailing: IconButton(
                          icon: const Icon(Icons.delete_outline,
                              size: 18, color: AppColors.error),
                          onPressed: isSubmitting
                              ? null
                              : () => setModalState(() {
                                    modalError = null;
                                    items.removeAt(e.key);
                                  }),
                        ),
                      );
                    }),
                  const Divider(height: 20),
                  TextField(
                    controller: nameCtrl,
                    enabled: !isSubmitting,
                    decoration: const InputDecoration(
                      labelText: 'Tên tiêu chí (VD: Tiếng Anh)',
                      isDense: true,
                    ),
                  ),
                  const SizedBox(height: 8),
                  TextField(
                    controller: valCtrl,
                    enabled: !isSubmitting,
                    decoration: const InputDecoration(
                      labelText: 'Mức yêu cầu (VD: Giao tiếp cơ bản)',
                      isDense: true,
                    ),
                  ),
                  CheckboxListTile(
                    dense: true,
                    contentPadding: EdgeInsets.zero,
                    value: isRequired,
                    title: const Text('Tiêu chí bắt buộc (*)',
                        style: TextStyle(fontSize: 13)),
                    onChanged: isSubmitting
                        ? null
                        : (v) => setModalState(() => isRequired = v ?? true),
                  ),
                  Align(
                    alignment: Alignment.centerRight,
                    child: OutlinedButton.icon(
                      onPressed: (isSubmitting || items.length >= 5)
                          ? null
                          : () {
                              final n = nameCtrl.text.trim();
                              final v = valCtrl.text.trim();
                              if (n.length < 2 || n.length > 150) {
                                setModalState(() => modalError =
                                    'Tên tiêu chí phải từ 2 đến 150 ký tự.');
                                return;
                              }
                              if (v.length < 2 || v.length > 500) {
                                setModalState(() => modalError =
                                    'Mô tả tiêu chí phải từ 2 đến 500 ký tự.');
                                return;
                              }
                              final isDup = items.any((it) =>
                                  it['criterionName']
                                      .toString()
                                      .trim()
                                      .toLowerCase() ==
                                  n.toLowerCase());
                              if (isDup) {
                                setModalState(() => modalError =
                                    'Tiêu chí "$n" đã tồn tại.');
                                return;
                              }
                              setModalState(() {
                                modalError = null;
                                items.add({
                                  'criterionName': n,
                                  'criterionValue': v,
                                  'isRequired': isRequired,
                                });
                                nameCtrl.clear();
                                valCtrl.clear();
                              });
                            },
                      icon: const Icon(Icons.add, size: 16),
                      label: const Text('Thêm tiêu chí'),
                    ),
                  ),
                ],
              ),
            ),
          ),
          actions: [
            TextButton(
              onPressed: isSubmitting ? null : () => Navigator.pop(ctx),
              child: const Text('Hủy'),
            ),
            ElevatedButton(
              onPressed: isSubmitting
                  ? null
                  : () async {
                      final rec = context.read<RecruiterProvider>();
                      final requiredCount =
                          items.where((e) => e['isRequired'] == true).length;
                      final confirmed = await showConfirmDialog(
                        ctx,
                        title: 'Xác nhận lưu tiêu chí AI?',
                        message:
                            'Bạn sắp cập nhật bộ tiêu chí sàng lọc AI gồm ${items.length} tiêu chí cho tin "${job.title}".',
                        bullets: [
                          'Số tiêu chí bắt buộc: $requiredCount.',
                          'Quy tắc công bằng (BR-29): Ngay khi có ứng viên đầu tiên nộp đơn, bộ tiêu chí này sẽ bị khóa cứng và không thể chỉnh sửa nữa.',
                        ],
                        confirmLabel: 'Xác nhận lưu',
                        cancelLabel: 'Xem lại',
                      );
                      if (!confirmed || !ctx.mounted) return;
                      setModalState(() {
                        isSubmitting = true;
                        modalError = null;
                      });
                      final ok = await rec.updateJobCriteria(job.id, items);
                      if (!ctx.mounted) return;
                      if (ok) {
                        Navigator.pop(ctx);
                        if (!mounted) return;
                        final meta = await rec.fetchJobCriteriaManagement(job.id);
                        if (mounted) {
                          setState(() => _criteriaMeta = meta);
                          ScaffoldMessenger.of(context).showSnackBar(
                            const SnackBar(
                              content:
                                  Text('Đã cập nhật tiêu chí sàng lọc AI.'),
                              backgroundColor: AppColors.success,
                            ),
                          );
                        }
                      } else {
                        setModalState(() {
                          isSubmitting = false;
                          modalError = rec.errorMessage ??
                              'Không thể cập nhật tiêu chí. Vui lòng thử lại.';
                        });
                      }
                    },
              child: isSubmitting
                  ? const SizedBox(
                      width: 16,
                      height: 16,
                      child: CircularProgressIndicator(
                        strokeWidth: 2,
                        color: Colors.white,
                      ),
                    )
                  : const Text('Lưu thay đổi'),
            ),
          ],
        ),
      ),
    );
    nameCtrl.dispose();
    valCtrl.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final job = rec.selectedJobDetail?.id == widget.jobId
        ? rec.selectedJobDetail
        : null;

    return Scaffold(
      backgroundColor: RecruiterPalette.canvas,
      body: ResponsiveContainer(
        maxWidth: 920,
        child: RefreshIndicator(
          onRefresh: _reload,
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
                  'Chi tiết tin tuyển dụng',
                  style: TextStyle(
                    fontSize: 16.5,
                    fontWeight: FontWeight.w700,
                    color: RecruiterPalette.ink,
                  ),
                ),
                actions: [
                  if (job != null && _canEdit(job))
                    IconButton(
                      tooltip: 'Chỉnh sửa tin',
                      icon: const Icon(
                        CupertinoIcons.pencil,
                        size: 20,
                        color: RecruiterPalette.ink,
                      ),
                      onPressed: () async {
                        await Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) =>
                                RecruiterCreateJobScreen(editingJob: job),
                          ),
                        );
                        if (mounted) _reload();
                      },
                    ),
                  if (job != null && _canManageOpenActions(job))
                    PopupMenuButton<String>(
                      tooltip: 'Tùy chọn tin',
                      onSelected: (value) {
                        if (value == 'toggle_hide') _confirmToggleHidden(job);
                        if (value == 'close') _confirmCloseJob(job);
                      },
                      itemBuilder: (_) => [
                        PopupMenuItem(
                          value: 'toggle_hide',
                          child: Row(
                            children: [
                              Icon(
                                job.isHidden
                                    ? Icons.visibility_outlined
                                    : Icons.visibility_off_outlined,
                                size: 18,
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
                              Icon(Icons.lock_outline_rounded,
                                  size: 18, color: AppColors.error),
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
              if (job == null)
                SliverFillRemaining(
                  hasScrollBody: false,
                  child: (rec.isLoadingJobDetail || rec.jobDetailError == null)
                      ? const Center(child: CircularProgressIndicator())
                      : Center(
                          child: Padding(
                            padding: const EdgeInsets.all(24),
                            child: Column(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                const Icon(Icons.error_outline_rounded,
                                    size: 42, color: AppColors.error),
                                const SizedBox(height: 12),
                                Text(
                                  rec.jobDetailError!,
                                  textAlign: TextAlign.center,
                                  style: const TextStyle(
                                      color: AppColors.textSecondary),
                                ),
                                const SizedBox(height: 16),
                                ElevatedButton.icon(
                                  onPressed: _reload,
                                  icon: const Icon(Icons.refresh_rounded,
                                      size: 18),
                                  label: const Text('Thử lại'),
                                ),
                              ],
                            ),
                          ),
                        ),
                )
              else
                SliverPadding(
                  padding: const EdgeInsets.all(16),
                  sliver: SliverToBoxAdapter(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                      if (job.coverImageUrl != null &&
                          job.coverImageUrl!.isNotEmpty) ...[
                        ClipRRect(
                          borderRadius: BorderRadius.circular(16),
                          child: AspectRatio(
                            aspectRatio: 16 / 7,
                            child: CachedNetworkImage(
                              imageUrl:
                                  ApiClient.resolveMediaUrl(job.coverImageUrl!),
                              fit: BoxFit.cover,
                              errorWidget: (_, _, _) => Container(
                                color: AppColors.sky,
                                alignment: Alignment.center,
                                child: const Icon(Icons.image_not_supported,
                                    color: AppColors.primary),
                              ),
                            ),
                          ),
                        ),
                        const SizedBox(height: 14),
                      ],
                      Card(
                        child: Padding(
                          padding: const EdgeInsets.all(16),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Wrap(
                                spacing: 8,
                                runSpacing: 6,
                                crossAxisAlignment: WrapCrossAlignment.center,
                                children: [
                                  if (job.status == 'DRAFT')
                                    const StatusBadge(status: 'DRAFT')
                                  else if (job.status == 'CLOSED')
                                    const StatusBadge(status: 'CLOSED')
                                  else if (job.status == 'EXPIRED' ||
                                      _isExpired(job))
                                    const StatusBadge(status: 'EXPIRED')
                                  else if (job.managerModerationStatus ==
                                          'REJECTED' ||
                                      job.aiModerationStatus == 'REJECTED')
                                    const _SmallTag(
                                      label: 'Bị từ chối',
                                      bg: AppColors.errorLight,
                                      fg: AppColors.error,
                                    )
                                  else if (job.managerModerationStatus ==
                                      'CHANGES_REQUESTED')
                                    const StatusBadge(
                                        status: 'CHANGES_REQUESTED')
                                  else if (job.managerModerationStatus ==
                                          'PENDING' ||
                                      (job.aiModerationStatus == 'FLAGGED' &&
                                          job.managerModerationStatus !=
                                              'APPROVED'))
                                    const StatusBadge(status: 'PENDING_REVIEW')
                                  else if (job.isHidden)
                                    const _SmallTag(
                                      label: 'Đang ẩn',
                                      bg: AppColors.mist,
                                      fg: AppColors.textSecondary,
                                    )
                                  else
                                    StatusBadge(status: job.status),
                                  _SmallTag(
                                    label: jobTypeBadgeLabel(job.jobType),
                                    bg: AppColors.sky,
                                    fg: AppColors.primary,
                                  ),
                                  if (job.urgent)
                                    const _SmallTag(
                                      label: 'Tuyển gấp',
                                      bg: AppColors.urgentLight,
                                      fg: AppColors.urgent,
                                    ),
                                ],
                              ),
                              const SizedBox(height: 10),
                              Text(
                                job.title,
                                style: const TextStyle(
                                  fontSize: 18,
                                  fontWeight: FontWeight.w800,
                                ),
                              ),
                              const SizedBox(height: 6),
                              Text(
                                '${job.categoryName} • ${job.isRemote ? "Làm việc từ xa" : job.address}',
                                style: const TextStyle(
                                  fontSize: 13,
                                  color: AppColors.textSecondary,
                                ),
                              ),
                              const SizedBox(height: 10),
                              Wrap(
                                spacing: 14,
                                runSpacing: 8,
                                children: [
                                  Text(
                                    CurrencyFormatter.formatSalaryDisplay(
                                      salary: job.salary,
                                      salaryType: job.salaryType,
                                    ),
                                    style: const TextStyle(
                                      fontSize: 15,
                                      fontWeight: FontWeight.w800,
                                      color: AppColors.primary,
                                    ),
                                  ),
                                  Text(
                                    '${job.totalApplications} đơn ứng tuyển',
                                    style: const TextStyle(
                                      fontSize: 13,
                                      fontWeight: FontWeight.w700,
                                    ),
                                  ),
                                  Text(
                                    'Đã chốt ${job.totalConfirmed}/${job.totalVacancies}',
                                    style: const TextStyle(
                                      fontSize: 13,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                                ],
                              ),
                              if (job.expiredAtUtc != null &&
                                  job.expiredAtUtc!.isNotEmpty) ...[
                                const SizedBox(height: 8),
                                Text(
                                  'Hạn nhận hồ sơ: ${DateFormatter.formatDateTime(job.expiredAtUtc)}',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              ],
                              if (job.jobType == 3 &&
                                  job.deadline != null &&
                                  job.deadline!.isNotEmpty) ...[
                                const SizedBox(height: 4),
                                Text(
                                  'Hạn bàn giao dự án: ${DateFormatter.formatDateTime(job.deadline)}',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppColors.primary,
                                  ),
                                ),
                              ],
                              if (job.managerModerationStatus ==
                                  'CHANGES_REQUESTED') ...[
                                const SizedBox(height: 12),
                                Container(
                                  padding: const EdgeInsets.all(12),
                                  decoration: BoxDecoration(
                                    color: AppColors.warningLight,
                                    borderRadius: BorderRadius.circular(10),
                                    border: Border.all(
                                      color: AppColors.warning
                                          .withValues(alpha: 0.45),
                                    ),
                                  ),
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      const Row(
                                        children: [
                                          Icon(Icons.warning_amber_rounded,
                                              size: 18,
                                              color: AppColors.warning),
                                          SizedBox(width: 6),
                                          Expanded(
                                            child: Text(
                                              'Quản lý yêu cầu chỉnh sửa tin tuyển dụng',
                                              style: TextStyle(
                                                fontSize: 13,
                                                fontWeight: FontWeight.w700,
                                                color: AppColors.navy,
                                              ),
                                            ),
                                          ),
                                        ],
                                      ),
                                      const SizedBox(height: 6),
                                      const Text(
                                        'Lượt đăng tin (quota) của bạn vẫn được giữ nguyên. Hãy chỉnh sửa theo ghi chú và lưu lại để gửi Quản lý duyệt tiếp mà không tốn thêm quota.',
                                        style: TextStyle(
                                          fontSize: 12,
                                          color: AppColors.navy,
                                          height: 1.4,
                                        ),
                                      ),
                                      if (job.moderationReason != null &&
                                          job.moderationReason!
                                              .trim()
                                              .isNotEmpty) ...[
                                        const SizedBox(height: 8),
                                        Container(
                                          width: double.infinity,
                                          padding: const EdgeInsets.all(8),
                                          decoration: BoxDecoration(
                                            color: Colors.white
                                                .withValues(alpha: 0.9),
                                            borderRadius:
                                                BorderRadius.circular(8),
                                          ),
                                          child: Text(
                                            'Ghi chú từ Quản lý: ${job.moderationReason}',
                                            style: const TextStyle(
                                              fontSize: 12.5,
                                              fontWeight: FontWeight.w600,
                                              color: AppColors.navy,
                                            ),
                                          ),
                                        ),
                                      ],
                                    ],
                                  ),
                                ),
                              ] else if (job.managerModerationStatus ==
                                      'REJECTED' ||
                                  job.aiModerationStatus == 'REJECTED') ...[
                                const SizedBox(height: 12),
                                Container(
                                  padding: const EdgeInsets.all(12),
                                  decoration: BoxDecoration(
                                    color: AppColors.errorLight,
                                    borderRadius: BorderRadius.circular(10),
                                    border: Border.all(
                                      color: AppColors.error
                                          .withValues(alpha: 0.35),
                                    ),
                                  ),
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      const Row(
                                        children: [
                                          Icon(Icons.block_rounded,
                                              size: 18, color: AppColors.error),
                                          SizedBox(width: 6),
                                          Expanded(
                                            child: Text(
                                              'Tin tuyển dụng đã bị từ chối kiểm duyệt',
                                              style: TextStyle(
                                                fontSize: 13,
                                                fontWeight: FontWeight.w700,
                                                color: AppColors.error,
                                              ),
                                            ),
                                          ),
                                        ],
                                      ),
                                      if (job.moderationReason != null &&
                                          job.moderationReason!
                                              .trim()
                                              .isNotEmpty) ...[
                                        const SizedBox(height: 8),
                                        Container(
                                          width: double.infinity,
                                          padding: const EdgeInsets.all(8),
                                          decoration: BoxDecoration(
                                            color: Colors.white
                                                .withValues(alpha: 0.9),
                                            borderRadius:
                                                BorderRadius.circular(8),
                                          ),
                                          child: Text(
                                            'Lý do từ chối: ${job.moderationReason}',
                                            style: const TextStyle(
                                              fontSize: 12.5,
                                              fontWeight: FontWeight.w600,
                                              color: AppColors.navy,
                                            ),
                                          ),
                                        ),
                                      ],
                                      const SizedBox(height: 6),
                                      const Text(
                                        'Tin tuyển dụng này đã bị từ chối thẳng và ẩn khỏi hệ thống. Lượt đăng tin đã được hoàn lại vào số dư của bạn (nếu bị từ chối khi đang chờ duyệt) và hệ thống đã ghi nhận cảnh cáo vi phạm (đủ 5 lần tài khoản sẽ tự động bị khóa).',
                                        style: TextStyle(
                                          fontSize: 12,
                                          color: AppColors.navy,
                                          height: 1.4,
                                        ),
                                      ),
                                    ],
                                  ),
                                ),
                              ] else if (job.moderationReason != null &&
                                  job.moderationReason!.trim().isNotEmpty) ...[
                                const SizedBox(height: 12),
                                Container(
                                  padding: const EdgeInsets.all(10),
                                  decoration: BoxDecoration(
                                    color: job.isResubmittedAfterChangesRequested
                                        ? AppColors.infoLight
                                        : AppColors.warningLight,
                                    borderRadius: BorderRadius.circular(10),
                                  ),
                                  child: Row(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      Icon(
                                        Icons.info_outline,
                                        size: 18,
                                        color: job.isResubmittedAfterChangesRequested
                                            ? AppColors.primary
                                            : AppColors.warning,
                                      ),
                                      const SizedBox(width: 8),
                                      Expanded(
                                        child: Text(
                                          job.isResubmittedAfterChangesRequested
                                              ? 'Yêu cầu chỉnh sửa trước đó từ Quản lý: ${job.managerModerationNote ?? job.moderationReason}'
                                              : (job.moderationReasonSource?.toUpperCase() == 'AI'
                                                  ? 'Ghi chú kiểm duyệt AI: ${job.aiModerationReason ?? job.moderationReason}'
                                                  : 'Ghi chú kiểm duyệt: ${job.moderationReason}'),
                                          style: const TextStyle(
                                            fontSize: 12.5,
                                            fontWeight: FontWeight.w600,
                                            color: AppColors.navy,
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
                      const SizedBox(height: 14),
                      if (job.shifts.isNotEmpty ||
                          job.recurringShifts.isNotEmpty) ...[
                        Card(
                          child: Padding(
                            padding: const EdgeInsets.all(16),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  job.jobType == 2
                                      ? 'Các nhóm ca định kỳ (${job.recurringShifts.length})'
                                      : 'Sức chứa từng ca làm (${job.shifts.length})',
                                  style: const TextStyle(
                                    fontSize: 15,
                                    fontWeight: FontWeight.w800,
                                  ),
                                ),
                                const SizedBox(height: 10),
                                ...job.shifts.map((s) {
                                  final ratio = s.vacancies > 0
                                      ? (s.confirmedCount / s.vacancies)
                                          .clamp(0.0, 1.0)
                                      : 0.0;
                                  return Container(
                                    margin: const EdgeInsets.only(bottom: 10),
                                    padding: const EdgeInsets.all(12),
                                    decoration: BoxDecoration(
                                      color: AppColors.snow,
                                      borderRadius: BorderRadius.circular(12),
                                      border: Border.all(color: AppColors.rule),
                                    ),
                                    child: Column(
                                      crossAxisAlignment:
                                          CrossAxisAlignment.start,
                                      children: [
                                        Row(
                                          children: [
                                            Expanded(
                                              child: Text(
                                                '${DateFormatter.formatDate(s.workDate)} · ${DateFormatter.formatShiftDuration(s.startTime, s.endTime)}',
                                                style: const TextStyle(
                                                  fontWeight: FontWeight.w700,
                                                ),
                                              ),
                                            ),
                                            TextButton(
                                              onPressed: () => Navigator.push(
                                                context,
                                                MaterialPageRoute(
                                                  builder: (_) =>
                                                      RecruiterCandidatesScreen(
                                                    initialJobId: job.id,
                                                    initialJobTitle: job.title,
                                                    initialShiftId: s.id,
                                                  ),
                                                ),
                                              ).then((_) {
                                                if (mounted) _reload();
                                              }),
                                              child: Text(
                                                  '${s.totalApplications} đơn →'),
                                            ),
                                          ],
                                        ),
                                        const SizedBox(height: 4),
                                        LinearProgressIndicator(
                                          value: ratio,
                                          minHeight: 6,
                                          borderRadius:
                                              BorderRadius.circular(4),
                                        ),
                                        const SizedBox(height: 6),
                                        Text(
                                          'Đã chốt: ${s.confirmedCount}/${s.vacancies} • Đang mời: ${s.activeOfferedCount} • Còn trống: ${(s.vacancies - s.confirmedCount - s.activeOfferedCount).clamp(0, s.vacancies)}',
                                          style: const TextStyle(
                                            fontSize: 12,
                                            color: AppColors.textSecondary,
                                          ),
                                        ),
                                      ],
                                    ),
                                  );
                                }),
                                ...job.recurringShifts.map((r) {
                                  final daysLabel =
                                      _formatDaysOfWeekVi(r.daysOfWeek);
                                  final ratio = r.vacancies > 0
                                      ? (r.confirmedCount / r.vacancies)
                                          .clamp(0.0, 1.0)
                                      : 0.0;
                                  final avail = (r.vacancies -
                                          r.confirmedCount -
                                          r.activeOfferedCount)
                                      .clamp(0, r.vacancies);
                                  return Container(
                                    margin: const EdgeInsets.only(bottom: 10),
                                    padding: const EdgeInsets.all(12),
                                    decoration: BoxDecoration(
                                      color: AppColors.snow,
                                      borderRadius: BorderRadius.circular(12),
                                      border: Border.all(color: AppColors.rule),
                                    ),
                                    child: Column(
                                      crossAxisAlignment:
                                          CrossAxisAlignment.start,
                                      children: [
                                        Row(
                                          children: [
                                            Expanded(
                                              child: Column(
                                                crossAxisAlignment:
                                                    CrossAxisAlignment.start,
                                                children: [
                                                  Text(
                                                    formatRecurringShiftTitle(
                                                      r.shiftName,
                                                      r.startTime,
                                                      r.endTime,
                                                    ),
                                                    style: const TextStyle(
                                                      fontWeight:
                                                          FontWeight.w700,
                                                    ),
                                                  ),
                                                  const SizedBox(height: 3),
                                                  Text(
                                                    '${daysLabel.isNotEmpty ? '$daysLabel · ' : ''}${DateFormatter.formatDate(r.startDate)} – ${DateFormatter.formatDate(r.endDate)}',
                                                    style: const TextStyle(
                                                      fontSize: 12,
                                                      color: AppColors
                                                          .textSecondary,
                                                    ),
                                                  ),
                                                ],
                                              ),
                                            ),
                                            TextButton(
                                              onPressed: () => Navigator.push(
                                                context,
                                                MaterialPageRoute(
                                                  builder: (_) =>
                                                      RecruiterCandidatesScreen(
                                                    initialJobId: job.id,
                                                    initialJobTitle: job.title,
                                                    initialRecurringShiftId:
                                                        r.id,
                                                  ),
                                                ),
                                              ).then((_) {
                                                if (mounted) _reload();
                                              }),
                                              child: Text(r.totalApplications > 0
                                                  ? '${r.totalApplications} đơn →'
                                                  : 'Ứng viên →'),
                                            ),
                                          ],
                                        ),
                                        const SizedBox(height: 6),
                                        LinearProgressIndicator(
                                          value: ratio,
                                          minHeight: 6,
                                          borderRadius:
                                              BorderRadius.circular(4),
                                        ),
                                        const SizedBox(height: 6),
                                        Text(
                                          'Đã chốt: ${r.confirmedCount}/${r.vacancies} • Đang mời: ${r.activeOfferedCount} • Còn trống: $avail',
                                          style: const TextStyle(
                                            fontSize: 12,
                                            color: AppColors.textSecondary,
                                          ),
                                        ),
                                      ],
                                    ),
                                  );
                                }),
                              ],
                            ),
                          ),
                        ),
                        const SizedBox(height: 14),
                      ],
                      Card(
                        child: Padding(
                          padding: const EdgeInsets.all(16),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Row(
                                children: [
                                  const Expanded(
                                    child: Text(
                                      'Tiêu chí sàng lọc AI',
                                      style: TextStyle(
                                        fontSize: 15,
                                        fontWeight: FontWeight.w800,
                                      ),
                                    ),
                                  ),
                                  if (job.totalApplications == 0 &&
                                      (job.status == 'DRAFT' ||
                                          (job.status == 'OPEN' &&
                                              !_isExpired(job) &&
                                              !_isRejected(job))))
                                    TextButton.icon(
                                      key: const Key('edit_job_criteria_button'),
                                      onPressed: () =>
                                          _showEditCriteriaDialog(job),
                                      icon: const Icon(Icons.edit_outlined,
                                          size: 16),
                                      label: const Text('Chỉnh sửa'),
                                    ),
                                ],
                              ),
                              const SizedBox(height: 8),
                              if (_criteriaMeta?['isLocked'] == true &&
                                  (_criteriaMeta?['lockReason']
                                          ?.toString()
                                          .isNotEmpty ??
                                      false)) ...[
                                Container(
                                  width: double.infinity,
                                  margin: const EdgeInsets.only(bottom: 10),
                                  padding: const EdgeInsets.all(10),
                                  decoration: BoxDecoration(
                                    color: AppColors.warningLight,
                                    borderRadius: BorderRadius.circular(8),
                                  ),
                                  child: Row(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      const Icon(Icons.lock_outline_rounded,
                                          size: 16, color: AppColors.sunDeep),
                                      const SizedBox(width: 6),
                                      Expanded(
                                        child: Text(
                                          _criteriaMeta!['lockReason']
                                              .toString(),
                                          style: const TextStyle(
                                            fontSize: 12,
                                            color: AppColors.sunDeep,
                                            fontWeight: FontWeight.w600,
                                          ),
                                        ),
                                      ),
                                    ],
                                  ),
                                ),
                              ],
                              if (job.candidateCriteria.isEmpty)
                                const Text(
                                  'Chưa thiết lập tiêu chí sàng lọc AI cho tin này.',
                                  style: TextStyle(
                                    fontSize: 13,
                                    color: AppColors.textSecondary,
                                  ),
                                )
                              else
                                Column(
                                  crossAxisAlignment:
                                      CrossAxisAlignment.stretch,
                                  children: job.candidateCriteria.map((c) {
                                    Map<String, dynamic>? stat;
                                    final rawList = _criteriaMeta?['criteria'];
                                    if (rawList is List) {
                                      for (final item in rawList) {
                                        if (item is Map<String, dynamic> &&
                                            item['id'] == c.id) {
                                          stat = item;
                                          break;
                                        }
                                      }
                                    }
                                    final matched =
                                        (stat?['matchedCount'] as num?)
                                                ?.toInt() ??
                                            0;
                                    final noMatch =
                                        (stat?['noMatchCount'] as num?)
                                                ?.toInt() ??
                                            0;
                                    final unknown =
                                        (stat?['unknownCount'] as num?)
                                                ?.toInt() ??
                                            0;
                                    final hasStats =
                                        matched + noMatch + unknown > 0;
                                    return Container(
                                      margin: const EdgeInsets.only(bottom: 8),
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 12, vertical: 10),
                                      decoration: BoxDecoration(
                                        color: AppColors.sky,
                                        borderRadius: BorderRadius.circular(12),
                                        border: Border.all(
                                          color: const Color(0xFFD6E4FF),
                                        ),
                                      ),
                                      child: Column(
                                        crossAxisAlignment:
                                            CrossAxisAlignment.start,
                                        children: [
                                          Row(
                                            crossAxisAlignment:
                                                CrossAxisAlignment.start,
                                            children: [
                                              Expanded(
                                                child: Text(
                                                  c.criterionName,
                                                  style: const TextStyle(
                                                    fontSize: 13,
                                                    fontWeight: FontWeight.w700,
                                                    color: AppColors.navy,
                                                  ),
                                                ),
                                              ),
                                              const SizedBox(width: 8),
                                              Container(
                                                padding:
                                                    const EdgeInsets.symmetric(
                                                        horizontal: 7,
                                                        vertical: 2),
                                                decoration: BoxDecoration(
                                                  color: c.isRequired
                                                      ? const Color(0xFFFEE2E2)
                                                      : Colors.white,
                                                  borderRadius:
                                                      BorderRadius.circular(
                                                          999),
                                                ),
                                                child: Text(
                                                  c.isRequired
                                                      ? 'Bắt buộc'
                                                      : 'Ưu tiên',
                                                  style: TextStyle(
                                                    fontSize: 10.5,
                                                    fontWeight: FontWeight.w700,
                                                    color: c.isRequired
                                                        ? const Color(
                                                            0xFFB91C1C)
                                                        : AppColors
                                                            .textSecondary,
                                                  ),
                                                ),
                                              ),
                                            ],
                                          ),
                                          if (c.criterionValue
                                              .trim()
                                              .isNotEmpty) ...[
                                            const SizedBox(height: 4),
                                            Text(
                                              c.criterionValue.trim(),
                                              softWrap: true,
                                              style: const TextStyle(
                                                fontSize: 12.2,
                                                height: 1.35,
                                                color: AppColors.textSecondary,
                                              ),
                                            ),
                                          ],
                                          if (hasStats) ...[
                                            const SizedBox(height: 6),
                                            Text(
                                              '✓ $matched đạt · ✗ $noMatch chưa đạt · ? $unknown chưa rõ',
                                              style: const TextStyle(
                                                fontSize: 11.2,
                                                fontWeight: FontWeight.w600,
                                                color: RecruiterPalette.brand,
                                              ),
                                            ),
                                          ],
                                        ],
                                      ),
                                    );
                                  }).toList(),
                                ),
                            ],
                          ),
                        ),
                      ),
                      const SizedBox(height: 14),
                      Builder(builder: (_) {
                        final fullLength = job.description.length +
                            (job.requirements?.length ?? 0);
                        final isLong = fullLength > 240 ||
                            '\n'.allMatches(job.description).length >= 4;
                        return Card(
                          child: Padding(
                            padding: const EdgeInsets.all(16),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                const Text(
                                  'Mô tả công việc',
                                  style: TextStyle(
                                    fontSize: 15,
                                    fontWeight: FontWeight.w800,
                                  ),
                                ),
                                const SizedBox(height: 8),
                                Text(
                                  job.description,
                                  maxLines:
                                      (isLong && !_expandDescription) ? 5 : null,
                                  overflow: (isLong && !_expandDescription)
                                      ? TextOverflow.ellipsis
                                      : TextOverflow.visible,
                                  style: const TextStyle(height: 1.45),
                                ),
                                if (job.requirements != null &&
                                    job.requirements!.trim().isNotEmpty &&
                                    (!isLong || _expandDescription)) ...[
                                  const Divider(height: 24),
                                  const Text(
                                    'Yêu cầu ứng viên',
                                    style: TextStyle(
                                      fontSize: 15,
                                      fontWeight: FontWeight.w800,
                                    ),
                                  ),
                                  const SizedBox(height: 8),
                                  Text(job.requirements!,
                                      style: const TextStyle(height: 1.45)),
                                ],
                                if (isLong) ...[
                                  const SizedBox(height: 6),
                                  Align(
                                    alignment: Alignment.centerLeft,
                                    child: TextButton(
                                      style: TextButton.styleFrom(
                                        padding: const EdgeInsets.symmetric(
                                            horizontal: 4, vertical: 2),
                                        minimumSize: Size.zero,
                                        tapTargetSize:
                                            MaterialTapTargetSize.shrinkWrap,
                                      ),
                                      onPressed: () => setState(() =>
                                          _expandDescription =
                                              !_expandDescription),
                                      child: Text(
                                        _expandDescription
                                            ? 'Thu gọn ▴'
                                            : 'Xem thêm mô tả & yêu cầu ▾',
                                        style: const TextStyle(
                                          fontSize: 12.5,
                                          fontWeight: FontWeight.w700,
                                        ),
                                      ),
                                    ),
                                  ),
                                ],
                              ],
                            ),
                          ),
                        );
                      }),
                      const SizedBox(height: 16),
                    ],
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
      bottomNavigationBar: job != null
          ? Container(
              decoration: BoxDecoration(
                color: Colors.white,
                border: Border(top: BorderSide(color: AppColors.rule)),
              ),
              child: SafeArea(
                top: false,
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
                  child: job.status == 'DRAFT'
                      ? Row(
                          children: [
                            OutlinedButton.icon(
                              onPressed: rec.isSubmitting
                                  ? null
                                  : () => _confirmDeleteDraft(job),
                              style: OutlinedButton.styleFrom(
                                foregroundColor: AppColors.error,
                                side: BorderSide(
                                  color:
                                      AppColors.error.withValues(alpha: 0.5),
                                ),
                                padding: const EdgeInsets.symmetric(
                                    horizontal: 14, vertical: 12),
                              ),
                              icon: const Icon(Icons.delete_outline, size: 18),
                              label: const Text(
                                'Xóa nháp',
                                maxLines: 1,
                                softWrap: false,
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: FilledButton.icon(
                                onPressed: () async {
                                  await Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) => RecruiterCreateJobScreen(
                                          editingJob: job),
                                    ),
                                  );
                                  if (mounted) _reload();
                                },
                                icon: const Icon(Icons.edit_outlined),
                                label: const Text(
                                  'Tiếp tục soạn',
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                            ),
                          ],
                        )
                      : FilledButton.icon(
                          onPressed: () => Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => RecruiterCandidatesScreen(
                                initialJobId: job.id,
                                initialJobTitle: job.title,
                              ),
                            ),
                          ).then((_) {
                            if (mounted) _reload();
                          }),
                          icon: const Icon(Icons.people_outline_rounded),
                          label:
                              Text('Xem ứng viên (${job.totalApplications})'),
                        ),
                ),
              ),
            )
          : null,
    );
  }
}

class _SmallTag extends StatelessWidget {
  final String label;
  final Color bg;
  final Color fg;

  const _SmallTag({required this.label, required this.bg, required this.fg});

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(12),
      ),
      child: Text(
        label,
        style: TextStyle(
          color: fg,
          fontSize: 11,
          fontWeight: FontWeight.w700,
        ),
      ),
    );
  }
}
