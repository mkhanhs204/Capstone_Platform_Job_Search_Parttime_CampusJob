import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/utils/date_formatter.dart';
import '../../core/utils/external_url_opener.dart';
import '../../models/recruiter_model.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/status_badge.dart';

class RecruiterCandidateDetailScreen extends StatefulWidget {
  final int jobId;
  final int applicationId;

  const RecruiterCandidateDetailScreen({
    super.key,
    required this.jobId,
    required this.applicationId,
  });

  @override
  State<RecruiterCandidateDetailScreen> createState() =>
      _RecruiterCandidateDetailScreenState();
}

class _RecruiterCandidateDetailScreenState
    extends State<RecruiterCandidateDetailScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context
          .read<RecruiterProvider>()
          .fetchCandidateDetail(widget.jobId, widget.applicationId);
    });
  }

  void _showRejectDialog() {
    final reasonController = TextEditingController();
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Từ chối ứng viên'),
        content: TextField(
          controller: reasonController,
          decoration: const InputDecoration(
            labelText: 'Lý do từ chối (không bắt buộc)',
            hintText: 'vd: Đã đủ nhân sự cho ca làm này',
          ),
          maxLines: 3,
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
              final ok = await context.read<RecruiterProvider>().rejectCandidate(
                    widget.jobId,
                    widget.applicationId,
                    reasonController.text,
                  );
              _showResultSnack(ok, 'Đã từ chối ứng viên.');
            },
            child: const Text('Xác nhận từ chối'),
          ),
        ],
      ),
    );
  }

  void _showNoShowDialog() {
    final reasonController =
        TextEditingController(text: 'Ứng viên không đến làm đúng ca đã nhận');
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Báo cáo vắng mặt (No-Show)'),
        content: TextField(
          controller: reasonController,
          decoration: const InputDecoration(labelText: 'Chi tiết sự cố'),
          maxLines: 3,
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
              final ok =
                  await context.read<RecruiterProvider>().reportCandidateNoShow(
                        widget.jobId,
                        widget.applicationId,
                        reasonController.text,
                      );
              _showResultSnack(ok, 'Đã ghi nhận báo cáo vắng mặt.');
            },
            child: const Text('Gửi báo cáo'),
          ),
        ],
      ),
    );
  }

  void _showReviewDialog() {
    int rating = 5;
    final commentController = TextEditingController();
    showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) => AlertDialog(
          title: const Text('Đánh giá ứng viên'),
          content: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: List.generate(5, (i) {
                  final star = i + 1;
                  return IconButton(
                    icon: Icon(
                      star <= rating
                          ? Icons.star_rounded
                          : Icons.star_border_rounded,
                      color: AppColors.sunDeep,
                      size: 32,
                    ),
                    onPressed: () => setDialogState(() => rating = star),
                  );
                }),
              ),
              TextField(
                controller: commentController,
                decoration: const InputDecoration(
                  labelText: 'Nhận xét thái độ & hiệu quả làm việc',
                ),
                maxLines: 3,
              ),
            ],
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(ctx),
              child: const Text('Hủy'),
            ),
            ElevatedButton(
              onPressed: () async {
                Navigator.pop(ctx);
                final ok = await context
                    .read<RecruiterProvider>()
                    .submitCandidateReview(
                      jobId: widget.jobId,
                      applicationId: widget.applicationId,
                      rating: rating,
                      comment: commentController.text,
                    );
                _showResultSnack(ok, 'Đã gửi đánh giá ứng viên thành công!');
              },
              child: const Text('Gửi đánh giá'),
            ),
          ],
        ),
      ),
    );
  }

  void _showResultSnack(bool ok, String successMsg) {
    if (!mounted) return;
    final err = context.read<RecruiterProvider>().errorMessage;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(ok ? successMsg : (err ?? 'Thao tác thất bại.')),
        backgroundColor: ok ? AppColors.success : AppColors.error,
      ),
    );
  }

  String _resolvePublicUrl(String rawUrl) {
    final trimmed = rawUrl.trim();
    if (trimmed.startsWith('http://') || trimmed.startsWith('https://')) {
      return trimmed;
    }
    final baseUri = Uri.tryParse(ApiClient().dio.options.baseUrl);
    if (baseUri != null && baseUri.hasAuthority) {
      final path = trimmed.startsWith('/') ? trimmed : '/$trimmed';
      return '${baseUri.scheme}://${baseUri.authority}$path';
    }
    return trimmed;
  }

  Future<void> _openExternalUrl(String rawUrl) async {
    final resolved = _resolvePublicUrl(rawUrl);
    final uri = Uri.tryParse(resolved);
    if (uri == null || !(uri.scheme == 'http' || uri.scheme == 'https')) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Đường dẫn tệp không hợp lệ.'),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }

    final launched = await ExternalUrlOpener.open(resolved);
    if (!launched && mounted) {
      await Clipboard.setData(ClipboardData(text: resolved));
      if (!mounted) return;
      showDialog(
        context: context,
        builder: (ctx) => AlertDialog(
          title: const Text('Đường dẫn tài liệu'),
          content: SelectableText(
            resolved,
            style: const TextStyle(fontSize: 13),
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(ctx),
              child: const Text('Đóng'),
            ),
          ],
        ),
      );
    }
  }

  void _showPortfolioSheet(List<CandidatePortfolioItemDto> items) {
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.white,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
      ),
      builder: (ctx) => SafeArea(
        child: DraggableScrollableSheet(
          expand: false,
          initialChildSize: 0.72,
          maxChildSize: 0.92,
          minChildSize: 0.4,
          builder: (_, scrollController) => Padding(
            padding: const EdgeInsets.fromLTRB(18, 12, 18, 18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Center(
                  child: Container(
                    width: 40,
                    height: 4,
                    decoration: BoxDecoration(
                      color: AppColors.rule,
                      borderRadius: BorderRadius.circular(2),
                    ),
                  ),
                ),
                const SizedBox(height: 12),
                Row(
                  children: [
                    const Icon(Icons.collections_bookmark_outlined,
                        color: AppColors.primary),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Text(
                        'Portfolio & Minh chứng (${items.length})',
                        style: const TextStyle(
                          fontSize: 16.5,
                          fontWeight: FontWeight.w800,
                          color: AppColors.textPrimary,
                        ),
                      ),
                    ),
                    IconButton(
                      onPressed: () => Navigator.pop(ctx),
                      icon: const Icon(Icons.close_rounded),
                    ),
                  ],
                ),
                const Divider(height: 16),
                Expanded(
                  child: ListView.separated(
                    controller: scrollController,
                    itemCount: items.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 12),
                    itemBuilder: (_, index) {
                      final item = items[index];
                      final resolvedUrl = _resolvePublicUrl(item.mediaUrl);
                      final hostLabel =
                          Uri.tryParse(resolvedUrl)?.host.replaceFirst('www.', '') ??
                              'Liên kết ngoài';
                      return InkWell(
                        onTap: () => _openExternalUrl(item.mediaUrl),
                        borderRadius: BorderRadius.circular(14),
                        child: Container(
                          decoration: BoxDecoration(
                            color: AppColors.snow,
                            borderRadius: BorderRadius.circular(14),
                            border: Border.all(color: AppColors.rule),
                          ),
                          clipBehavior: Clip.antiAlias,
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              if (item.mediaType == 'IMAGE')
                                CachedNetworkImage(
                                  imageUrl: resolvedUrl,
                                  height: 180,
                                  width: double.infinity,
                                  fit: BoxFit.cover,
                                  errorWidget: (_, _, _) => Container(
                                    height: 90,
                                    color: AppColors.mist,
                                    child: const Center(
                                      child: Icon(Icons.broken_image_outlined,
                                          color: AppColors.textMuted),
                                    ),
                                  ),
                                )
                              else
                                Container(
                                  height: 90,
                                  width: double.infinity,
                                  color: item.mediaType == 'VIDEO'
                                      ? AppColors.navy
                                      : AppColors.sky,
                                  child: Row(
                                    mainAxisAlignment: MainAxisAlignment.center,
                                    children: [
                                      Icon(
                                        item.mediaType == 'VIDEO'
                                            ? Icons.play_circle_fill_rounded
                                            : Icons.open_in_new_rounded,
                                        color: item.mediaType == 'VIDEO'
                                            ? Colors.white
                                            : AppColors.primary,
                                        size: 32,
                                      ),
                                      const SizedBox(width: 10),
                                      Text(
                                        item.mediaType == 'VIDEO'
                                            ? 'Mở video minh chứng'
                                            : hostLabel,
                                        style: TextStyle(
                                          fontWeight: FontWeight.w700,
                                          color: item.mediaType == 'VIDEO'
                                              ? Colors.white
                                              : AppColors.primary,
                                        ),
                                      ),
                                    ],
                                  ),
                                ),
                              Padding(
                                padding: const EdgeInsets.all(12),
                                child: Row(
                                  children: [
                                    Expanded(
                                      child: Text(
                                        (item.caption?.trim().isNotEmpty ??
                                                false)
                                            ? item.caption!
                                            : 'Minh chứng #${index + 1} (${item.mediaType})',
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w600,
                                          color: AppColors.textPrimary,
                                        ),
                                      ),
                                    ),
                                    const SizedBox(width: 8),
                                    const Icon(Icons.open_in_new_rounded,
                                        size: 16, color: AppColors.primary),
                                  ],
                                ),
                              ),
                            ],
                          ),
                        ),
                      );
                    },
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final c = rec.selectedCandidate;

    return Scaffold(
      appBar: AppBar(title: const Text('Hồ sơ Ứng viên')),
      body: c == null
          ? const Center(child: CircularProgressIndicator())
          : SingleChildScrollView(
              padding: const EdgeInsets.all(16),
              child: ResponsiveContainer(
                maxWidth: 880,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Card(
                      child: Padding(
                        padding: const EdgeInsets.all(18),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              children: [
                                CircleAvatar(
                                  radius: 28,
                                  backgroundColor: AppColors.sky,
                                  child: Text(
                                    c.fullName.isNotEmpty
                                        ? c.fullName[0].toUpperCase()
                                        : 'U',
                                    style: const TextStyle(
                                      fontSize: 22,
                                      fontWeight: FontWeight.w800,
                                      color: AppColors.primary,
                                    ),
                                  ),
                                ),
                                const SizedBox(width: 14),
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      Text(
                                        c.fullName,
                                        style: const TextStyle(
                                          fontSize: 18,
                                          fontWeight: FontWeight.w800,
                                        ),
                                      ),
                                      const SizedBox(height: 2),
                                      Text(
                                        c.jobTitle,
                                        style: const TextStyle(
                                          fontSize: 13,
                                          color: AppColors.textSecondary,
                                        ),
                                      ),
                                    ],
                                  ),
                                ),
                                StatusBadge(status: c.status),
                              ],
                            ),
                            const Divider(height: 24),
                            if (c.email != null)
                              Text('Email: ${c.email}',
                                  style: const TextStyle(fontSize: 13.5)),
                            if (c.phoneNumber != null)
                              Text('SĐT: ${c.phoneNumber}',
                                  style: const TextStyle(fontSize: 13.5)),
                            if (c.address != null && c.address!.isNotEmpty)
                              Text('Địa chỉ: ${c.address}',
                                  style: const TextStyle(fontSize: 13.5)),
                            const SizedBox(height: 8),
                            Wrap(
                              spacing: 10,
                              children: [
                                Chip(
                                  label: Text(
                                      'Hoàn thành: ${c.completedShiftsCount} ca'),
                                ),
                                Chip(
                                  label: Text('No-show: ${c.noShowCount}'),
                                ),
                                if (c.averageRating != null)
                                  Chip(
                                    backgroundColor: AppColors.butter,
                                    label: Text(
                                        'Đánh giá: ${c.averageRating!.toStringAsFixed(1)} ⭐'),
                                  ),
                              ],
                            ),
                            if (c.workDate != null &&
                                c.workDate!.isNotEmpty) ...[
                              const SizedBox(height: 8),
                              Text(
                                'Ca ứng tuyển: ${DateFormatter.formatDate(c.workDate)} (${DateFormatter.formatShiftDuration(c.startTime, c.endTime)})',
                                style: const TextStyle(
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.primary,
                                ),
                              ),
                            ],
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(height: 14),
                    Card(
                      margin: const EdgeInsets.only(bottom: 14),
                      child: Padding(
                        padding: const EdgeInsets.all(16),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            const Text(
                              'Hồ sơ đính kèm (CV & Portfolio)',
                              style: TextStyle(
                                fontSize: 15,
                                fontWeight: FontWeight.w800,
                              ),
                            ),
                            const SizedBox(height: 10),
                            Wrap(
                              spacing: 10,
                              runSpacing: 10,
                              children: [
                                FilledButton.icon(
                                  key: const Key('view_cv_pdf_button'),
                                  onPressed: (c.cvSnapshotUrl != null &&
                                          c.cvSnapshotUrl!.trim().isNotEmpty)
                                      ? () =>
                                          _openExternalUrl(c.cvSnapshotUrl!)
                                      : null,
                                  style: FilledButton.styleFrom(
                                    backgroundColor: AppColors.error,
                                    foregroundColor: Colors.white,
                                  ),
                                  icon: const Icon(
                                      Icons.picture_as_pdf_rounded,
                                      size: 18),
                                  label: Text(
                                    (c.cvSnapshotUrl != null &&
                                            c.cvSnapshotUrl!.trim().isNotEmpty)
                                        ? 'Xem CV (PDF)'
                                        : 'Không kèm CV (PDF)',
                                  ),
                                ),
                                OutlinedButton.icon(
                                  key: const Key('view_portfolio_button'),
                                  onPressed: c.portfolioMedia.isNotEmpty
                                      ? () =>
                                          _showPortfolioSheet(c.portfolioMedia)
                                      : null,
                                  icon: const Icon(
                                      Icons.collections_bookmark_outlined,
                                      size: 18),
                                  label: Text(
                                    c.portfolioMedia.isNotEmpty
                                        ? 'Xem Portfolio (${c.portfolioMedia.length})'
                                        : 'Chưa có Portfolio',
                                  ),
                                ),
                              ],
                            ),
                            if (c.skills.isNotEmpty) ...[
                              const SizedBox(height: 12),
                              Wrap(
                                spacing: 6,
                                runSpacing: 6,
                                children: c.skills
                                    .map(
                                      (s) => Chip(
                                        label: Text(
                                          s,
                                          style: const TextStyle(fontSize: 12),
                                        ),
                                        backgroundColor: AppColors.snow,
                                      ),
                                    )
                                    .toList(),
                              ),
                            ],
                          ],
                        ),
                      ),
                    ),
                    if (c.selfIntroduction != null &&
                        c.selfIntroduction!.isNotEmpty)
                      Card(
                        margin: const EdgeInsets.only(bottom: 14),
                        child: Padding(
                          padding: const EdgeInsets.all(16),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const Text(
                                'Giới thiệu bản thân',
                                style: TextStyle(
                                    fontSize: 15, fontWeight: FontWeight.w800),
                              ),
                              const SizedBox(height: 8),
                              Text(c.selfIntroduction!),
                            ],
                          ),
                        ),
                      ),
                    if (c.coverLetter != null && c.coverLetter!.isNotEmpty)
                      Card(
                        margin: const EdgeInsets.only(bottom: 14),
                        child: Padding(
                          padding: const EdgeInsets.all(16),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const Text(
                                'Lời nhắn ứng tuyển',
                                style: TextStyle(
                                    fontSize: 15, fontWeight: FontWeight.w800),
                              ),
                              const SizedBox(height: 8),
                              Text(c.coverLetter!),
                            ],
                          ),
                        ),
                      ),
                    Card(
                      child: Padding(
                        padding: const EdgeInsets.all(16),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              mainAxisAlignment: MainAxisAlignment.spaceBetween,
                              children: [
                                const Text(
                                  'AI Sàng lọc tiêu chí',
                                  style: TextStyle(
                                      fontSize: 15,
                                      fontWeight: FontWeight.w800),
                                ),
                                TextButton.icon(
                                  onPressed: rec.isSubmitting
                                      ? null
                                      : () async {
                                          final ok = await rec
                                              .reEvaluateCandidateAi(
                                                  widget.jobId,
                                                  widget.applicationId);
                                          _showResultSnack(ok,
                                              'Đã chấm lại tiêu chí AI!');
                                        },
                                  icon: const Icon(Icons.auto_awesome, size: 16),
                                  label: const Text('Chấm lại AI'),
                                ),
                              ],
                            ),
                            if (c.criteriaEvaluations.isEmpty)
                              const Text(
                                'Tin này không có tiêu chí AI ràng buộc.',
                                style: TextStyle(color: AppColors.textSecondary),
                              )
                            else
                              ...c.criteriaEvaluations.map(
                                (ev) => ListTile(
                                  contentPadding: EdgeInsets.zero,
                                  leading: Icon(
                                    ev.matchStatus == 'MATCH'
                                        ? Icons.check_circle_rounded
                                        : ev.matchStatus == 'NO_MATCH'
                                            ? Icons.cancel_rounded
                                            : Icons.help_outline_rounded,
                                    color: ev.matchStatus == 'MATCH'
                                        ? AppColors.success
                                        : ev.matchStatus == 'NO_MATCH'
                                            ? AppColors.error
                                            : AppColors.warning,
                                  ),
                                  title: Text(
                                    '${ev.criterionName}${ev.isRequired ? " (Bắt buộc)" : ""}',
                                    style: const TextStyle(
                                        fontWeight: FontWeight.w600),
                                  ),
                                  subtitle: ev.aiReason != null
                                      ? Text(ev.aiReason!)
                                      : null,
                                ),
                              ),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(height: 18),
                    if (c.status == 'PENDING')
                      Row(
                        children: [
                          Expanded(
                            child: OutlinedButton.icon(
                              onPressed: rec.isSubmitting
                                  ? null
                                  : _showRejectDialog,
                              style: OutlinedButton.styleFrom(
                                foregroundColor: AppColors.error,
                                side: const BorderSide(color: AppColors.error),
                              ),
                              icon: const Icon(Icons.close),
                              label: const Text('Từ chối'),
                            ),
                          ),
                          const SizedBox(width: 12),
                          Expanded(
                            child: ElevatedButton.icon(
                              onPressed: rec.isSubmitting
                                  ? null
                                  : () async {
                                      final ok = await rec.sendCandidateOffer(
                                          widget.jobId, widget.applicationId);
                                      _showResultSnack(
                                          ok, 'Đã gửi Offer tới ứng viên!');
                                    },
                              icon: const Icon(Icons.send_rounded),
                              label: const Text('Gửi Offer nhận việc'),
                            ),
                          ),
                        ],
                      ),
                    if (c.status == 'CONFIRMED')
                      Row(
                        children: [
                          Expanded(
                            child: OutlinedButton.icon(
                              onPressed: rec.isSubmitting
                                  ? null
                                  : _showNoShowDialog,
                              style: OutlinedButton.styleFrom(
                                foregroundColor: AppColors.error,
                                side: const BorderSide(color: AppColors.error),
                              ),
                              icon: const Icon(Icons.person_off_outlined),
                              label: const Text('Báo vắng (No-Show)'),
                            ),
                          ),
                          const SizedBox(width: 12),
                          Expanded(
                            child: ElevatedButton.icon(
                              onPressed: rec.isSubmitting
                                  ? null
                                  : () async {
                                      final ok = await rec
                                          .confirmCandidateCompletion(
                                              widget.jobId,
                                              widget.applicationId);
                                      _showResultSnack(ok,
                                          'Đã xác nhận ứng viên hoàn thành!');
                                    },
                              icon: const Icon(Icons.verified_rounded),
                              label: const Text('Xác nhận hoàn thành'),
                            ),
                          ),
                        ],
                      ),
                    if (c.status == 'COMPLETED' && !c.hasReview)
                      ElevatedButton.icon(
                        onPressed:
                            rec.isSubmitting ? null : _showReviewDialog,
                        icon: const Icon(Icons.star_rate_rounded),
                        label: const Text('Đánh giá ứng viên'),
                      ),
                  ],
                ),
              ),
            ),
    );
  }
}
