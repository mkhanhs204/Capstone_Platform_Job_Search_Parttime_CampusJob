import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import '../../widgets/recruiter_ui_kit.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/utils/date_formatter.dart';
import '../../core/utils/external_url_opener.dart';
import '../../models/recruiter_model.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/report_dialog.dart';
import '../../widgets/status_badge.dart';

class RecruiterCandidateDetailScreen extends StatefulWidget {
  final int jobId;
  final int applicationId;
  final List<RecruiterCandidateItemDto> siblingApplications;

  const RecruiterCandidateDetailScreen({
    super.key,
    required this.jobId,
    required this.applicationId,
    this.siblingApplications = const [],
  });

  @override
  State<RecruiterCandidateDetailScreen> createState() =>
      _RecruiterCandidateDetailScreenState();
}

class _RecruiterCandidateDetailScreenState
    extends State<RecruiterCandidateDetailScreen> {
  late int _activeApplicationId;
  late List<RecruiterCandidateItemDto> _siblings;
  bool _loadingCv = false;

  @override
  void initState() {
    super.initState();
    _activeApplicationId = widget.applicationId;
    _siblings = List<RecruiterCandidateItemDto>.from(widget.siblingApplications);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadCandidateAndSiblings();
    });
  }

  Future<void> _loadCandidateAndSiblings({bool forceReloadSiblings = false}) async {
    final rec = context.read<RecruiterProvider>();
    await rec.fetchCandidateDetail(widget.jobId, _activeApplicationId);
    if (!mounted) return;
    final detail = rec.selectedCandidate;
    if (detail != null &&
        !detail.isProjectDeadline &&
        (forceReloadSiblings || _siblings.isEmpty)) {
      final loaded = await rec.fetchSiblingApplicationsForCandidate(
        widget.jobId,
        detail.jobSeekerId,
      );
      if (mounted && loaded.isNotEmpty) {
        setState(() => _siblings = loaded);
      }
    }
  }

  Future<void> _refreshSiblingsIfNeeded() async {
    final rec = context.read<RecruiterProvider>();
    final detail = rec.selectedCandidate;
    if (detail == null || detail.isProjectDeadline) return;
    final loaded = await rec.fetchSiblingApplicationsForCandidate(
      widget.jobId,
      detail.jobSeekerId,
    );
    if (mounted && loaded.isNotEmpty) {
      setState(() => _siblings = loaded);
    }
  }

  void _switchApplication(int nextApplicationId) {
    if (nextApplicationId == _activeApplicationId) return;
    setState(() => _activeApplicationId = nextApplicationId);
    context
        .read<RecruiterProvider>()
        .fetchCandidateDetail(widget.jobId, nextApplicationId);
  }

  static String _starRatingLabel(int rating) {
    if (rating >= 5) return 'Xuất sắc';
    if (rating == 4) return 'Tốt';
    if (rating == 3) return 'Đạt yêu cầu';
    if (rating == 2) return 'Cần cải thiện';
    return 'Không hài lòng';
  }

  Future<void> _showHistoricalReviewsSheet(RecruiterCandidateDetailDto c) async {
    final rec = context.read<RecruiterProvider>();
    bool isLoading = true;
    String? errorMsg;
    List<CandidateHistoricalReviewDto> reviews = const [];

    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setSheetState) {
          Future<void> loadReviews() async {
            setSheetState(() {
              isLoading = true;
              errorMsg = null;
            });
            final list = await rec.fetchCandidateHistoricalReviews(
              widget.jobId,
              _activeApplicationId,
            );
            if (!ctx.mounted) return;
            setSheetState(() {
              isLoading = false;
              reviews = list;
              errorMsg = rec.errorMessage;
            });
          }

          if (isLoading && reviews.isEmpty && errorMsg == null) {
            Future.microtask(() async {
              final list = await rec.fetchCandidateHistoricalReviews(
                widget.jobId,
                _activeApplicationId,
              );
              if (!ctx.mounted) return;
              setSheetState(() {
                isLoading = false;
                reviews = list;
                errorMsg = rec.errorMessage;
              });
            });
          }

          return SafeArea(
            child: Padding(
              padding: const EdgeInsets.fromLTRB(16, 4, 16, 16),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    isLoading
                        ? 'Đánh giá từ NTD trước'
                        : 'Đánh giá từ NTD trước (${reviews.length})',
                    style: const TextStyle(
                      fontSize: 16,
                      fontWeight: FontWeight.w800,
                    ),
                  ),
                  const SizedBox(height: 10),
                  if (isLoading)
                    const Padding(
                      padding: EdgeInsets.symmetric(vertical: 28),
                      child: Center(child: CircularProgressIndicator()),
                    )
                  else if (errorMsg != null && reviews.isEmpty)
                    Padding(
                      padding: const EdgeInsets.symmetric(vertical: 16),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            errorMsg!,
                            style: const TextStyle(
                              color: AppColors.error,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                          const SizedBox(height: 8),
                          OutlinedButton.icon(
                            onPressed: loadReviews,
                            icon: const Icon(Icons.refresh_rounded, size: 16),
                            label: const Text('Thử lại'),
                          ),
                        ],
                      ),
                    )
                  else if (reviews.isEmpty)
                    const Padding(
                      padding: EdgeInsets.symmetric(vertical: 16),
                      child: Text(
                          'Chưa có đánh giá chi tiết từ nhà tuyển dụng trước.'),
                    )
                  else
                    ConstrainedBox(
                      constraints: BoxConstraints(
                        maxHeight: MediaQuery.of(ctx).size.height * 0.55,
                      ),
                      child: ListView.separated(
                        shrinkWrap: true,
                        itemCount: reviews.length,
                        separatorBuilder: (_, _) => const Divider(height: 16),
                        itemBuilder: (_, i) {
                          final r = reviews[i];
                          return Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Row(
                                children: [
                                  Expanded(
                                    child: Text(
                                      r.recruiterName,
                                      style: const TextStyle(
                                          fontWeight: FontWeight.w700),
                                    ),
                                  ),
                                  Text(
                                    '${r.rating}/5 ⭐',
                                    style: const TextStyle(
                                      fontWeight: FontWeight.w800,
                                      color: AppColors.navy,
                                    ),
                                  ),
                                ],
                              ),
                              if (r.jobTitle.isNotEmpty)
                                Text(
                                  '${r.jobTitle} • ${DateFormatter.formatDate(r.createdAtUtc)}',
                                  style: const TextStyle(
                                    fontSize: 12,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              if (r.comment != null &&
                                  r.comment!.trim().isNotEmpty)
                                Padding(
                                  padding: const EdgeInsets.only(top: 4),
                                  child: Text(r.comment!),
                                ),
                            ],
                          );
                        },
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

  Future<void> _showRejectDialog() async {
    final reasonController = TextEditingController();
    final submittedReason = await showDialog<String>(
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
          maxLength: 500,
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
            onPressed: () => Navigator.pop(ctx, reasonController.text.trim()),
            child: const Text('Xác nhận từ chối'),
          ),
        ],
      ),
    );
    reasonController.dispose();
    if (submittedReason == null || !mounted) return;
    final ok = await context.read<RecruiterProvider>().rejectCandidate(
          widget.jobId,
          _activeApplicationId,
          submittedReason,
        );
    if (ok) await _refreshSiblingsIfNeeded();
    _showResultSnack(ok, 'Đã từ chối ứng viên.');
  }

  Future<void> _showNoShowDialog() async {
    final reasonController = TextEditingController();
    String? errorText;
    final submittedReason = await showDialog<String>(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) => AlertDialog(
          title: const Text('Báo cáo vắng mặt'),
          content: TextField(
            controller: reasonController,
            decoration: InputDecoration(
              labelText: 'Chi tiết sự cố (tối thiểu 5 ký tự)',
              hintText: 'VD: Ứng viên không đến làm đúng ca đã nhận...',
              errorText: errorText,
            ),
            maxLines: 3,
            maxLength: 500,
            onChanged: (_) {
              if (errorText != null) {
                setDialogState(() => errorText = null);
              }
            },
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(ctx),
              child: const Text('Hủy'),
            ),
            ElevatedButton(
              style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
              onPressed: () {
                final trimmed = reasonController.text.trim();
                if (trimmed.length < 5) {
                  setDialogState(
                    () => errorText =
                        'Vui lòng nhập chi tiết sự cố tối thiểu 5 ký tự.',
                  );
                  return;
                }
                if (trimmed.length > 500) {
                  setDialogState(
                    () => errorText = 'Chi tiết sự cố tối đa 500 ký tự.',
                  );
                  return;
                }
                Navigator.pop(ctx, trimmed);
              },
              child: const Text('Gửi báo cáo'),
            ),
          ],
        ),
      ),
    );
    reasonController.dispose();
    if (submittedReason == null || !mounted) return;
    final ok = await context.read<RecruiterProvider>().reportCandidateNoShow(
          widget.jobId,
          _activeApplicationId,
          submittedReason,
        );
    if (ok) await _refreshSiblingsIfNeeded();
    _showResultSnack(ok, 'Đã ghi nhận báo cáo vắng mặt.');
  }

  Future<void> _showReviewDialog() async {
    int rating = 5;
    final commentController = TextEditingController();
    bool submitting = false;
    String? inlineError;
    final submittedOk = await showDialog<bool>(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) => AlertDialog(
          title: const Text('Đánh giá ứng viên'),
          content: SingleChildScrollView(
            child: Column(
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
                      onPressed: submitting
                          ? null
                          : () => setDialogState(() => rating = star),
                    );
                  }),
                ),
                Text(
                  '$rating/5 sao — ${_starRatingLabel(rating)}',
                  style: const TextStyle(
                    fontSize: 13,
                    fontWeight: FontWeight.w700,
                    color: AppColors.navy,
                  ),
                ),
                const SizedBox(height: 10),
                if (inlineError != null) ...[
                  Container(
                    width: double.infinity,
                    margin: const EdgeInsets.only(bottom: 10),
                    padding: const EdgeInsets.all(10),
                    decoration: BoxDecoration(
                      color: AppColors.errorLight,
                      borderRadius: BorderRadius.circular(10),
                    ),
                    child: Text(
                      inlineError!,
                      style: const TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w600,
                        color: AppColors.error,
                      ),
                    ),
                  ),
                ],
                TextField(
                  controller: commentController,
                  enabled: !submitting,
                  decoration: const InputDecoration(
                    labelText: 'Nhận xét thái độ & hiệu quả làm việc',
                    hintText: 'Tối đa 1000 ký tự (không bắt buộc)...',
                  ),
                  maxLines: 3,
                  maxLength: 1000,
                  onChanged: (_) {
                    if (inlineError != null) {
                      setDialogState(() => inlineError = null);
                    }
                  },
                ),
              ],
            ),
          ),
          actions: [
            TextButton(
              onPressed: submitting ? null : () => Navigator.pop(ctx, false),
              child: const Text('Hủy'),
            ),
            ElevatedButton(
              onPressed: submitting
                  ? null
                  : () async {
                      final trimmed = commentController.text.trim();
                      if (trimmed.length > 1000) {
                        setDialogState(
                          () => inlineError =
                              'Nhận xét không được vượt quá 1000 ký tự.',
                        );
                        return;
                      }
                      setDialogState(() {
                        submitting = true;
                        inlineError = null;
                      });
                      final rec = context.read<RecruiterProvider>();
                      final ok = await rec.submitCandidateReview(
                        jobId: widget.jobId,
                        applicationId: _activeApplicationId,
                        rating: rating,
                        comment: trimmed,
                      );
                      if (!ctx.mounted) return;
                      if (ok) {
                        Navigator.pop(ctx, true);
                      } else {
                        setDialogState(() {
                          submitting = false;
                          inlineError = rec.errorMessage ??
                              'Không thể gửi đánh giá. Vui lòng thử lại.';
                        });
                      }
                    },
              child: Text(submitting ? 'Đang gửi...' : 'Gửi đánh giá'),
            ),
          ],
        ),
      ),
    );
    commentController.dispose();
    if (submittedOk == true && mounted) {
      await _refreshSiblingsIfNeeded();
      _showResultSnack(true, 'Đã gửi đánh giá ứng viên thành công!');
    }
  }

  Future<void> _confirmAndSendOffer(RecruiterCandidateDetailDto c) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xác nhận gửi lời mời?'),
        content: Text(
          c.isProjectDeadline
              ? 'Hệ thống sẽ giữ 1 chỉ tiêu và gửi lời mời nhận dự án cho ${c.fullName}.'
              : c.isRecurringParttime
                  ? 'Hệ thống sẽ tạm giữ 1 vị trí và gửi lời mời tham gia nhóm ca cho ${c.fullName}.'
                  : 'Hệ thống sẽ tạm giữ 1 chỗ trong ca làm và gửi lời mời cho ${c.fullName}.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xác nhận gửi'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    final rec = context.read<RecruiterProvider>();
    final ok = await rec.sendCandidateOffer(widget.jobId, _activeApplicationId);
    if (ok) {
      await _refreshSiblingsIfNeeded();
    }
    _showResultSnack(ok, 'Đã gửi lời mời tới ứng viên!');
  }

  Future<void> _confirmAndComplete(RecruiterCandidateDetailDto c) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(
          c.isProjectDeadline
              ? 'Nghiệm thu & Hoàn thành dự án?'
              : 'Xác nhận hoàn thành công việc?',
        ),
        content: Text(
          c.isProjectDeadline
              ? 'Xác nhận ${c.fullName} đã bàn giao sản phẩm và hoàn thành dự án? Thao tác này không thể hoàn tác.'
              : 'Xác nhận ${c.fullName} đã hoàn thành ca làm việc theo đúng thỏa thuận? Thao tác này không thể hoàn tác.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () => Navigator.pop(ctx, true),
            child: const Text('Xác nhận hoàn thành'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    final rec = context.read<RecruiterProvider>();
    final ok = await rec.confirmCandidateCompletion(
      widget.jobId,
      _activeApplicationId,
    );
    if (ok) {
      await _refreshSiblingsIfNeeded();
    }
    _showResultSnack(
      ok,
      c.isProjectDeadline
          ? 'Đã nghiệm thu & hoàn thành dự án!'
          : 'Đã xác nhận ứng viên hoàn thành!',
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
                                            : 'Minh chứng #${index + 1} (${item.mediaType.toUpperCase() == 'IMAGE' ? 'Hình ảnh' : item.mediaType.toUpperCase() == 'VIDEO' ? 'Video' : 'Liên kết'})',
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

    final guard = c == null
        ? null
        : evaluateWorkActionGuard(
            jobType: c.jobType,
            workStartsAtUtc: c.workStartsAtUtc,
            workEndsAtUtc: c.workEndsAtUtc,
            firstShiftEndsAtUtc: c.firstShiftEndsAtUtc,
            deadline: c.deadline,
          );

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
        title: const Text(
          'Hồ sơ ứng viên',
          style: TextStyle(
            fontSize: 16.5,
            fontWeight: FontWeight.w700,
            color: RecruiterPalette.ink,
          ),
        ),
        actions: [
          if (c != null)
            TextButton.icon(
              onPressed: () => showReportDialog(
                context,
                targetType: 'APPLICATION',
                targetId: _activeApplicationId.toString(),
                targetLabel: '${c.fullName} — ${c.jobTitle}',
              ),
              icon: const Icon(
                CupertinoIcons.flag,
                size: 16,
                color: RecruiterPalette.danger,
              ),
              label: const Text(
                'Báo cáo vi phạm',
                style: TextStyle(
                  fontSize: 13,
                  fontWeight: FontWeight.w600,
                  color: RecruiterPalette.danger,
                ),
              ),
            ),
        ],
      ),
      body: c == null
          ? (rec.isLoadingCandidateDetail
              ? const Center(child: CircularProgressIndicator())
              : Center(
                  child: Padding(
                    padding: const EdgeInsets.all(24),
                    child: Card(
                      child: Padding(
                        padding: const EdgeInsets.all(20),
                        child: Column(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            const Icon(
                              Icons.error_outline_rounded,
                              size: 40,
                              color: AppColors.error,
                            ),
                            const SizedBox(height: 10),
                            Text(
                              rec.candidateDetailError ??
                                  'Không thể tải thông tin hồ sơ ứng viên.',
                              textAlign: TextAlign.center,
                              style: const TextStyle(
                                fontSize: 14,
                                fontWeight: FontWeight.w600,
                              ),
                            ),
                            const SizedBox(height: 14),
                            FilledButton.icon(
                              onPressed: () => _loadCandidateAndSiblings(
                                forceReloadSiblings: true,
                              ),
                              icon: const Icon(Icons.refresh_rounded, size: 18),
                              label: const Text('Thử lại'),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                ))
          : SingleChildScrollView(
              padding: const EdgeInsets.all(16),
              child: ResponsiveContainer(
                maxWidth: 880,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    if (!c.isProjectDeadline && _siblings.length > 1) ...[
                      Container(
                        margin: const EdgeInsets.only(bottom: 12),
                        padding: const EdgeInsets.all(12),
                        decoration: BoxDecoration(
                          color: AppColors.sky.withValues(alpha: 0.45),
                          borderRadius: BorderRadius.circular(14),
                          border: Border.all(color: AppColors.rule),
                        ),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              'Các ca đã nộp (${_siblings.length})',
                              style: const TextStyle(
                                fontSize: 12.5,
                                fontWeight: FontWeight.w700,
                                color: AppColors.primary,
                              ),
                            ),
                            const SizedBox(height: 8),
                            Wrap(
                              spacing: 8,
                              runSpacing: 6,
                              children: _siblings.map((sib) {
                                final selected =
                                    sib.applicationId == _activeApplicationId;
                                return ChoiceChip(
                                  selected: selected,
                                  label: Text(
                                    '${formatShortShiftLabel(
                                      jobType: sib.jobType,
                                      workDate: sib.workDate,
                                      startTime: sib.startTime,
                                      endTime: sib.endTime,
                                      recurringShiftName:
                                          sib.recurringShiftName,
                                      deadline: sib.deadline,
                                    )} · ${shortCandidateStatusLabel(sib.status)}',
                                    style: TextStyle(
                                      fontSize: 12,
                                      fontWeight: selected
                                          ? FontWeight.w700
                                          : FontWeight.w500,
                                    ),
                                  ),
                                  onSelected: (_) =>
                                      _switchApplication(sib.applicationId),
                                );
                              }).toList(),
                            ),
                          ],
                        ),
                      ),
                    ],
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
                                  foregroundImage: (c.avatarUrl != null &&
                                          c.avatarUrl!.isNotEmpty)
                                      ? CachedNetworkImageProvider(
                                          ApiClient.resolveMediaUrl(
                                              c.avatarUrl!),
                                        )
                                      : null,
                                  onForegroundImageError: (c.avatarUrl !=
                                              null &&
                                          c.avatarUrl!.isNotEmpty)
                                      ? (_, _) {}
                                      : null,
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
                            if ((c.email == null || c.email!.isEmpty) &&
                                (c.phoneNumber == null ||
                                    c.phoneNumber!.isEmpty))
                              Builder(
                                builder: (_) {
                                  final isPendingOrOffered =
                                      c.status == 'PENDING' ||
                                          c.status == 'OFFERED';
                                  final lockText = isPendingOrOffered
                                      ? (c.jobType == 3
                                          ? 'Thông tin liên hệ sẽ mở sau khi ứng viên nhận việc'
                                          : 'Thông tin liên hệ sẽ mở sau khi chốt ca')
                                      : 'Thông tin liên hệ không khả dụng ở trạng thái này';
                                  return Container(
                                    margin: const EdgeInsets.only(bottom: 8),
                                    padding: const EdgeInsets.symmetric(
                                        horizontal: 10, vertical: 8),
                                    decoration: BoxDecoration(
                                      color: isPendingOrOffered
                                          ? AppColors.butter
                                              .withValues(alpha: 0.45)
                                          : AppColors.mist,
                                      borderRadius: BorderRadius.circular(10),
                                    ),
                                    child: Row(
                                      children: [
                                        const Icon(Icons.lock_outline_rounded,
                                            size: 16, color: AppColors.navy),
                                        const SizedBox(width: 8),
                                        Expanded(
                                          child: Text(
                                            lockText,
                                            style: const TextStyle(
                                              fontSize: 12.5,
                                              fontWeight: FontWeight.w600,
                                              color: AppColors.navy,
                                            ),
                                          ),
                                        ),
                                      ],
                                    ),
                                  );
                                },
                              ),
                            if (c.email != null && c.email!.isNotEmpty)
                              Text('Email: ${c.email}',
                                  style: const TextStyle(fontSize: 13.5)),
                            if (c.phoneNumber != null &&
                                c.phoneNumber!.isNotEmpty)
                              Text('SĐT: ${c.phoneNumber}',
                                  style: const TextStyle(fontSize: 13.5)),
                            if (formatGenderVi(c.gender) != null)
                              Text('Giới tính: ${formatGenderVi(c.gender)}',
                                  style: const TextStyle(fontSize: 13.5)),
                            if (c.dateOfBirth != null &&
                                c.dateOfBirth!.isNotEmpty)
                              Text(
                                'Ngày sinh: ${DateFormatter.formatDate(c.dateOfBirth)}',
                                style: const TextStyle(fontSize: 13.5),
                              ),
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
                                  label: Text('Vắng mặt: ${c.noShowCount}'),
                                ),
                                if (c.averageRating != null)
                                  ActionChip(
                                    backgroundColor: AppColors.butter,
                                    label: Text(
                                        'Đánh giá: ${c.averageRating!.toStringAsFixed(1)} ⭐ (${c.totalReviewsCount})'),
                                    onPressed: c.totalReviewsCount > 0
                                        ? () => _showHistoricalReviewsSheet(c)
                                        : null,
                                  ),
                              ],
                            ),
                            if (c.status == 'OFFERED' &&
                                c.offerExpiresAtUtc != null &&
                                c.offerExpiresAtUtc!.isNotEmpty) ...[
                              const SizedBox(height: 8),
                              Container(
                                padding: const EdgeInsets.symmetric(
                                    horizontal: 10, vertical: 8),
                                decoration: BoxDecoration(
                                  color: AppColors.sky.withValues(alpha: 0.6),
                                  borderRadius: BorderRadius.circular(10),
                                ),
                                child: Row(
                                  children: [
                                    const Icon(Icons.timer_outlined,
                                        size: 16, color: AppColors.primary),
                                    const SizedBox(width: 8),
                                    Expanded(
                                      child: Text(
                                        'Hạn phản hồi lời mời: ${DateFormatter.formatDateTime(c.offerExpiresAtUtc)}',
                                        style: const TextStyle(
                                          fontSize: 12.5,
                                          fontWeight: FontWeight.w600,
                                          color: AppColors.primary,
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ],
                            if (formatApplicationStatusReasonVi(c.statusReason) !=
                                null) ...[
                              const SizedBox(height: 8),
                              Builder(
                                builder: (_) {
                                  final isPositive = c.status == 'CONFIRMED' ||
                                      c.status == 'COMPLETED';
                                  final isNeutral = c.status == 'PENDING' ||
                                      c.status == 'OFFERED';
                                  final bgColor = isPositive
                                      ? AppColors.successLight
                                      : isNeutral
                                          ? AppColors.sky.withValues(alpha: 0.6)
                                          : AppColors.errorLight;
                                  final fgColor = isPositive
                                      ? AppColors.success
                                      : isNeutral
                                          ? AppColors.primary
                                          : AppColors.error;
                                  final reasonText =
                                      formatApplicationStatusReasonVi(
                                          c.statusReason)!;
                                  return Container(
                                    padding: const EdgeInsets.symmetric(
                                        horizontal: 10, vertical: 8),
                                    decoration: BoxDecoration(
                                      color: bgColor,
                                      borderRadius: BorderRadius.circular(10),
                                    ),
                                    child: Text(
                                      isPositive
                                          ? reasonText
                                          : 'Lý do: $reasonText',
                                      style: TextStyle(
                                        fontSize: 12.5,
                                        fontWeight: FontWeight.w600,
                                        color: fgColor,
                                      ),
                                    ),
                                  );
                                },
                              ),
                            ],
                            if (c.isProjectDeadline ||
                                c.isRecurringParttime ||
                                (c.workDate != null &&
                                    c.workDate!.isNotEmpty)) ...[
                              const SizedBox(height: 8),
                              Text(
                                c.isProjectDeadline
                                    ? 'Dự án / Deadline: ${formatShortShiftLabel(jobType: c.jobType, deadline: c.deadline)}'
                                    : c.isRecurringParttime
                                        ? 'Ca định kỳ: ${formatShortShiftLabel(jobType: c.jobType, recurringShiftName: c.recurringShiftName, startTime: c.startTime, endTime: c.endTime)}'
                                        : 'Ca ứng tuyển: ${DateFormatter.formatDate(c.workDate)} (${DateFormatter.formatShiftDuration(c.startTime, c.endTime)})',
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
                                  onPressed: (!_loadingCv &&
                                          c.cvSnapshotUrl != null &&
                                          c.cvSnapshotUrl!.trim().isNotEmpty)
                                      ? () async {
                                          final messenger =
                                              ScaffoldMessenger.of(context);
                                          setState(() => _loadingCv = true);
                                          try {
                                            final signedUrl = await rec
                                                .fetchCandidateCvAccessUrl(
                                              widget.jobId,
                                              _activeApplicationId,
                                            );
                                            if (!mounted) return;
                                            if (signedUrl != null &&
                                                signedUrl.isNotEmpty) {
                                              await _openExternalUrl(signedUrl);
                                            } else {
                                              messenger.showSnackBar(
                                                SnackBar(
                                                  content: Text(
                                                    rec.errorMessage ??
                                                        'Không thể tạo liên kết bảo mật để xem CV.',
                                                  ),
                                                  backgroundColor:
                                                      AppColors.error,
                                                ),
                                              );
                                            }
                                          } finally {
                                            if (mounted) {
                                              setState(
                                                  () => _loadingCv = false);
                                            }
                                          }
                                        }
                                      : null,
                                  style: FilledButton.styleFrom(
                                    backgroundColor: AppColors.error,
                                    foregroundColor: Colors.white,
                                  ),
                                  icon: _loadingCv
                                      ? const SizedBox(
                                          width: 16,
                                          height: 16,
                                          child: CircularProgressIndicator(
                                            strokeWidth: 2,
                                            color: Colors.white,
                                          ),
                                        )
                                      : const Icon(
                                          Icons.picture_as_pdf_rounded,
                                          size: 18),
                                  label: Text(
                                    _loadingCv
                                        ? 'Đang mở CV...'
                                        : (c.cvSnapshotUrl != null &&
                                                c.cvSnapshotUrl!
                                                    .trim()
                                                    .isNotEmpty)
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
                    if (c.workExperiences.isNotEmpty)
                      Card(
                        margin: const EdgeInsets.only(bottom: 14),
                        child: Padding(
                          padding: const EdgeInsets.all(16),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                'Kinh nghiệm làm việc (${c.workExperiences.length})',
                                style: const TextStyle(
                                    fontSize: 15, fontWeight: FontWeight.w800),
                              ),
                              const SizedBox(height: 10),
                              ...c.workExperiences.map(
                                (w) => Padding(
                                  padding: const EdgeInsets.only(bottom: 10),
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      Text(
                                        '${w.position} • ${w.companyName}',
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w700,
                                          fontSize: 13.5,
                                        ),
                                      ),
                                      if (w.startDate != null &&
                                          w.startDate!.isNotEmpty)
                                        Text(
                                          '${DateFormatter.formatDate(w.startDate)} – ${w.isCurrent ? "Hiện tại" : DateFormatter.formatDate(w.endDate)}',
                                          style: const TextStyle(
                                            fontSize: 12,
                                            color: AppColors.textSecondary,
                                          ),
                                        ),
                                      if (w.description != null &&
                                          w.description!.trim().isNotEmpty)
                                        Padding(
                                          padding:
                                              const EdgeInsets.only(top: 3),
                                          child: Text(w.description!,
                                              style: const TextStyle(
                                                  fontSize: 12.5)),
                                        ),
                                    ],
                                  ),
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                    if (c.statusHistory.isNotEmpty)
                      Card(
                        margin: const EdgeInsets.only(bottom: 14),
                        child: Padding(
                          padding: const EdgeInsets.all(16),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const Text(
                                'Lịch sử trạng thái đơn',
                                style: TextStyle(
                                    fontSize: 15, fontWeight: FontWeight.w800),
                              ),
                              const SizedBox(height: 8),
                              ...c.statusHistory.map(
                                (h) => Padding(
                                  padding: const EdgeInsets.only(bottom: 6),
                                  child: Row(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      const Icon(Icons.circle,
                                          size: 8, color: AppColors.primary),
                                      const SizedBox(width: 8),
                                      Expanded(
                                        child: Text(
                                          '${shortCandidateStatusLabel(h.toStatus)} · ${DateFormatter.formatDateTime(h.changedAtUtc)}'
                                          '${formatApplicationStatusReasonVi(h.reason, reasonCode: h.reasonCode) != null ? '\n${formatApplicationStatusReasonVi(h.reason, reasonCode: h.reasonCode)}' : ''}',
                                          style:
                                              const TextStyle(fontSize: 12.5),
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
                                if (c.criteriaEvaluations.isNotEmpty)
                                  TextButton.icon(
                                    onPressed: rec.isSubmitting
                                        ? null
                                        : () async {
                                            final ok = await rec
                                                .reEvaluateCandidateAi(
                                                    widget.jobId,
                                                    _activeApplicationId);
                                            _showResultSnack(ok,
                                                'Đã chấm lại tiêu chí AI!');
                                          },
                                    icon: const Icon(Icons.auto_awesome,
                                        size: 16),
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
                    if (c.status == 'COMPLETED' && c.hasReview) ...[
                      const SizedBox(height: 14),
                      Card(
                        child: Padding(
                          padding: const EdgeInsets.all(16),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Row(
                                children: [
                                  const Icon(
                                    Icons.star_rounded,
                                    color: AppColors.sunDeep,
                                    size: 20,
                                  ),
                                  const SizedBox(width: 6),
                                  const Expanded(
                                    child: Text(
                                      'Đánh giá bạn đã gửi',
                                      style: TextStyle(
                                        fontSize: 15,
                                        fontWeight: FontWeight.w800,
                                      ),
                                    ),
                                  ),
                                  if (c.review != null)
                                    Text(
                                      '${c.review!.rating}/5 ⭐',
                                      style: const TextStyle(
                                        fontSize: 13.5,
                                        fontWeight: FontWeight.w800,
                                        color: AppColors.navy,
                                      ),
                                    ),
                                ],
                              ),
                              const SizedBox(height: 8),
                              if (c.review != null) ...[
                                if (c.review!.createdAtUtc != null &&
                                    c.review!.createdAtUtc!.isNotEmpty)
                                  Text(
                                    'Gửi lúc ${DateFormatter.formatDateTime(c.review!.createdAtUtc)}',
                                    style: const TextStyle(
                                      fontSize: 12,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                                if (c.review!.comment != null &&
                                    c.review!.comment!.trim().isNotEmpty) ...[
                                  const SizedBox(height: 6),
                                  Text(
                                    c.review!.comment!,
                                    style: const TextStyle(fontSize: 13.5),
                                  ),
                                ],
                              ] else
                                const Text(
                                  'Bạn đã hoàn tất gửi đánh giá cho ứng viên này.',
                                  style: TextStyle(
                                    fontSize: 13,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                            ],
                          ),
                        ),
                      ),
                    ],
                    const SizedBox(height: 16),
                  ],
                ),
              ),
            ),
      bottomNavigationBar: (c != null &&
              (c.status == 'PENDING' ||
                  (c.status == 'CONFIRMED' && guard != null) ||
                  (c.status == 'COMPLETED' && !c.hasReview)))
          ? Container(
              key: const Key('candidate_sticky_action_bar'),
              decoration: BoxDecoration(
                color: Colors.white,
                border: Border(top: BorderSide(color: AppColors.rule)),
                boxShadow: [
                  BoxShadow(
                    color: Colors.black.withValues(alpha: 0.05),
                    blurRadius: 8,
                    offset: const Offset(0, -2),
                  ),
                ],
              ),
              child: SafeArea(
                top: false,
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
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
                                  side:
                                      const BorderSide(color: AppColors.error),
                                ),
                                icon: const Icon(Icons.close, size: 18),
                                label: const Text('Từ chối'),
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              flex: 2,
                              child: ElevatedButton.icon(
                                onPressed: rec.isSubmitting
                                    ? null
                                    : () => _confirmAndSendOffer(c),
                                icon: const Icon(Icons.send_rounded, size: 18),
                                label: const Text('Gửi lời mời nhận việc'),
                              ),
                            ),
                          ],
                        ),
                      if (c.status == 'CONFIRMED' && guard != null) ...[
                        if (!guard.canConfirmComplete &&
                            guard.completeDisabledReason != null)
                          Container(
                            margin: const EdgeInsets.only(bottom: 8),
                            padding: const EdgeInsets.symmetric(
                                horizontal: 10, vertical: 6),
                            decoration: BoxDecoration(
                              color: AppColors.butter.withValues(alpha: 0.45),
                              borderRadius: BorderRadius.circular(8),
                            ),
                            child: Row(
                              children: [
                                const Icon(Icons.schedule_outlined,
                                    size: 15, color: AppColors.navy),
                                const SizedBox(width: 6),
                                Expanded(
                                  child: Text(
                                    guard.completeDisabledReason!,
                                    style: const TextStyle(
                                      fontSize: 12,
                                      fontWeight: FontWeight.w600,
                                      color: AppColors.navy,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        Row(
                          children: [
                            if (!c.isProjectDeadline) ...[
                              Expanded(
                                child: OutlinedButton.icon(
                                  onPressed:
                                      rec.isSubmitting || !guard.canReportNoShow
                                          ? null
                                          : _showNoShowDialog,
                                  style: OutlinedButton.styleFrom(
                                    foregroundColor: AppColors.error,
                                    side: BorderSide(
                                      color: guard.canReportNoShow
                                          ? AppColors.error
                                          : AppColors.rule,
                                    ),
                                  ),
                                  icon: const Icon(Icons.person_off_outlined,
                                      size: 18),
                                  label: const Text('Báo vắng'),
                                ),
                              ),
                              const SizedBox(width: 10),
                            ],
                            Expanded(
                              flex: 2,
                              child: ElevatedButton.icon(
                                onPressed: rec.isSubmitting ||
                                        !guard.canConfirmComplete
                                    ? null
                                    : () => _confirmAndComplete(c),
                                icon: const Icon(Icons.verified_rounded,
                                    size: 18),
                                label: Text(c.isProjectDeadline
                                    ? 'Nghiệm thu & Hoàn thành dự án'
                                    : 'Xác nhận hoàn thành'),
                              ),
                            ),
                          ],
                        ),
                      ],
                      if (c.status == 'COMPLETED' && !c.hasReview)
                        ElevatedButton.icon(
                          onPressed:
                              rec.isSubmitting ? null : _showReviewDialog,
                          icon: const Icon(Icons.star_rate_rounded, size: 18),
                          label: const Text('Đánh giá ứng viên'),
                        ),
                    ],
                  ),
                ),
              ),
            )
          : null,
    );
  }
}
