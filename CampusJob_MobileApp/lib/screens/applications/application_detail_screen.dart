import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../core/utils/external_url_opener.dart';
import '../../models/application_model.dart';
import '../../providers/application_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/recruiter_contact_actions.dart';
import '../../widgets/report_dialog.dart';
import '../../widgets/status_badge.dart';

class ApplicationDetailScreen extends StatefulWidget {
  final int applicationId;

  const ApplicationDetailScreen({super.key, required this.applicationId});

  @override
  State<ApplicationDetailScreen> createState() =>
      _ApplicationDetailScreenState();
}

class _ApplicationDetailScreenState extends State<ApplicationDetailScreen> {
  int? _loadedOfferForAppId;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) async {
      final provider = context.read<ApplicationProvider>();
      await provider.fetchApplicationDetail(widget.applicationId);
      if (!mounted) return;
      final detail = provider.selectedApplication;
      if (detail != null && detail.status.toUpperCase() == 'OFFERED') {
        _loadedOfferForAppId = detail.id;
        await provider.fetchOfferDetail(detail.id);
      }
    });
  }

  void _respondOffer(bool accept, OfferDetailDto? offerDetail) {
    final affected = offerDetail?.affectedApplications ?? const [];
    final title = accept ? 'Đồng ý nhận việc?' : 'Từ chối lời mời?';
    final desc = accept
        ? (affected.isNotEmpty
            ? 'Xác nhận nhận Offer này sẽ tự động rút/hủy ${affected.length} đơn trùng lịch bên dưới. Bạn chắc chắn muốn tiếp tục?'
            : 'Bạn xác nhận sẽ tham gia làm việc? Hệ thống sẽ chốt lịch tự động.')
        : 'Bạn có chắc chắn muốn từ chối Offer này không?';

    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(title),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(desc),
            if (accept && affected.isNotEmpty) ...[
              const SizedBox(height: 10),
              ...affected.take(4).map(
                    (c) => Padding(
                      padding: const EdgeInsets.only(bottom: 4),
                      child: Text(
                        '• ${c.jobTitle} (${DateFormatter.formatDate(c.workDate)})',
                        style: const TextStyle(
                          fontSize: 12.5,
                          color: AppColors.textSecondary,
                        ),
                      ),
                    ),
                  ),
            ],
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Xem lại'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(
              backgroundColor: accept ? AppColors.primary : AppColors.error,
            ),
            onPressed: () async {
              Navigator.pop(ctx);
              final appProvider = context.read<ApplicationProvider>();
              final success = await appProvider.respondToOffer(
                applicationId: widget.applicationId,
                accept: accept,
                impactVersionOverride: offerDetail?.impactVersion,
              );
              if (!mounted) return;
              if (success) {
                ScaffoldMessenger.of(context).showSnackBar(
                  SnackBar(
                    content: Text(accept
                        ? 'Đã đồng ý nhận Offer thành công!'
                        : 'Đã từ chối Offer.'),
                    backgroundColor:
                        accept ? AppColors.success : AppColors.warning,
                  ),
                );
              } else {
                final errorCode = appProvider.lastErrorCode;
                final errorMsg = appProvider.errorMessage;
                if (accept && errorCode == 3030) {
                  await appProvider.fetchOfferDetail(widget.applicationId);
                  if (!mounted) return;
                }
                if (errorMsg != null) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(
                      content: Text(errorMsg),
                      backgroundColor: AppColors.error,
                    ),
                  );
                }
              }
            },
            child: Text(accept ? 'Đồng ý' : 'Từ chối'),
          ),
        ],
      ),
    );
  }

  void _confirmWithdraw() {
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Rút đơn ứng tuyển?'),
        content: const Text(
          'Sau khi rút đơn, nhà tuyển dụng sẽ không thấy hồ sơ ứng tuyển này nữa.',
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
                  .read<ApplicationProvider>()
                  .withdrawApplication(widget.applicationId);
              if (!mounted) return;
              ScaffoldMessenger.of(context).showSnackBar(
                SnackBar(
                  content: Text(
                    ok
                        ? 'Đã rút đơn ứng tuyển thành công.'
                        : (context.read<ApplicationProvider>().errorMessage ??
                            'Không thể rút đơn.'),
                  ),
                  backgroundColor: ok ? AppColors.success : AppColors.error,
                ),
              );
            },
            child: const Text('Rút đơn'),
          ),
        ],
      ),
    );
  }

  Future<void> _openCvSnapshot(bool download) async {
    final provider = context.read<ApplicationProvider>();
    final url = await provider.fetchApplicationCvAccessUrl(
      widget.applicationId,
      download: download,
    );
    if (!mounted) return;
    if (url == null || url.isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            provider.errorMessage ?? 'Không thể mở CV đã đính kèm.',
          ),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }
    await ExternalUrlOpener.open(url);
  }

  @override
  Widget build(BuildContext context) {
    final appProvider = context.watch<ApplicationProvider>();
    final app = appProvider.selectedApplication;

    if (app != null &&
        app.status.toUpperCase() == 'OFFERED' &&
        _loadedOfferForAppId != app.id &&
        !appProvider.isLoadingOfferDetail) {
      _loadedOfferForAppId = app.id;
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) {
          context.read<ApplicationProvider>().fetchOfferDetail(app.id);
        }
      });
    }

    if (appProvider.isLoading || app == null) {
      return Scaffold(
        appBar: AppBar(title: const Text('Chi tiết đơn ứng tuyển')),
        body: const Center(child: CircularProgressIndicator()),
      );
    }

    final isProject = app.jobType == 3;
    final isRecurring = app.jobType == 2;
    final offerDetail = appProvider.selectedOfferDetail;
    final hasBlockingConflict =
        (offerDetail?.blockingConfirmedApplications.isNotEmpty ?? false);
    final canConfirmOffer = offerDetail != null &&
        !appProvider.isLoadingOfferDetail &&
        offerDetail.impactVersion.trim().isNotEmpty &&
        offerDetail.canConfirm &&
        !hasBlockingConflict;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Chi tiết đơn ứng tuyển'),
        actions: [
          IconButton(
            tooltip: 'Báo cáo tin tuyển dụng',
            icon: const Icon(Icons.flag_outlined),
            onPressed: () => showReportDialog(
              context,
              targetType: 'JOB',
              targetId: '${app.jobId}',
              targetLabel: app.jobTitle,
            ),
          ),
        ],
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 880,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              // Thông tin chính
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(18),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          Expanded(
                            child: Text(
                              app.jobTitle,
                              style: const TextStyle(
                                fontSize: 18,
                                fontWeight: FontWeight.w800,
                                color: AppColors.navy,
                              ),
                            ),
                          ),
                          const SizedBox(width: 8),
                          StatusBadge(
                            status: app.status,
                            jobType: app.jobType,
                          ),
                        ],
                      ),
                      const SizedBox(height: 6),
                      Text(
                        app.companyName,
                        style: const TextStyle(
                          fontSize: 14.5,
                          fontWeight: FontWeight.w600,
                          color: AppColors.textSecondary,
                        ),
                      ),
                      if (app.recruiterContact != null) ...[
                        const SizedBox(height: 12),
                        RecruiterContactActions(contact: app.recruiterContact!),
                      ],
                      const Divider(height: 24),
                      if (isProject) ...[
                        Row(
                          children: [
                            const Icon(Icons.flag_outlined,
                                size: 16, color: AppColors.primary),
                            const SizedBox(width: 8),
                            Text(
                              'Hạn bàn giao dự án: ${DateFormatter.formatDate(app.deadline)}',
                              style: const TextStyle(
                                  fontSize: 13.5, fontWeight: FontWeight.w600),
                            ),
                          ],
                        ),
                      ] else ...[
                        Row(
                          children: [
                            const Icon(Icons.calendar_today,
                                size: 16, color: AppColors.primary),
                            const SizedBox(width: 8),
                            Expanded(
                              child: Text(
                                isRecurring
                                    ? 'Nhóm định kỳ: ${app.recurringShiftName ?? "Lịch tuần"}'
                                    : 'Ngày làm: ${DateFormatter.formatDate(app.workDate)}',
                                style: const TextStyle(
                                    fontSize: 13.5, fontWeight: FontWeight.w600),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 8),
                        Row(
                          children: [
                            const Icon(Icons.access_time,
                                size: 16, color: AppColors.primary),
                            const SizedBox(width: 8),
                            Text(
                              'Ca làm: ${DateFormatter.formatShiftDuration(app.startTime, app.endTime)}',
                              style: const TextStyle(
                                  fontSize: 13.5, fontWeight: FontWeight.w600),
                            ),
                          ],
                        ),
                      ],
                      const SizedBox(height: 8),
                      Row(
                        children: [
                          Icon(
                            app.isRemote
                                ? Icons.laptop_mac_rounded
                                : Icons.location_on_outlined,
                            size: 16,
                            color: AppColors.textMuted,
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: Text(
                              app.isRemote
                                  ? 'Làm việc từ xa (Online)'
                                  : app.address,
                              style: const TextStyle(
                                  fontSize: 13.5,
                                  color: AppColors.textSecondary),
                            ),
                          ),
                        ],
                      ),
                      if (app.hasCvSnapshot) ...[
                        const SizedBox(height: 12),
                        OutlinedButton.icon(
                          onPressed: () => _openCvSnapshot(false),
                          icon: const Icon(Icons.picture_as_pdf_outlined,
                              size: 18),
                          label: const Text('Xem CV đã nộp theo đơn này'),
                        ),
                      ],
                      if (app.rejectionReason != null &&
                          app.rejectionReason!.trim().isNotEmpty) ...[
                        const SizedBox(height: 12),
                        Container(
                          padding: const EdgeInsets.all(12),
                          decoration: BoxDecoration(
                            color: AppColors.errorLight,
                            borderRadius: BorderRadius.circular(12),
                          ),
                          child: Text(
                            'Lý do / Ghi chú: ${app.rejectionReason}',
                            style: const TextStyle(
                              fontSize: 13,
                              color: AppColors.error,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                        ),
                      ],
                    ],
                  ),
                ),
              ),
              const SizedBox(height: 14),
              if (app.status.toUpperCase() == 'PENDING')
                OutlinedButton.icon(
                  onPressed:
                      appProvider.isSubmitting ? null : _confirmWithdraw,
                  style: OutlinedButton.styleFrom(
                    foregroundColor: AppColors.error,
                    side: const BorderSide(color: AppColors.error),
                  ),
                  icon: const Icon(Icons.undo_rounded),
                  label: const Text('Rút đơn ứng tuyển'),
                ),
              if (app.status.toUpperCase() == 'OFFERED') ...[
                Card(
                  color: AppColors.sky,
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(18),
                    side: const BorderSide(color: AppColors.primary),
                  ),
                  child: Padding(
                    padding: const EdgeInsets.all(18),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Row(
                          children: [
                            Icon(Icons.celebration, color: AppColors.primary),
                            SizedBox(width: 8),
                            Expanded(
                              child: Text(
                                'Bạn nhận được lời mời làm việc!',
                                style: TextStyle(
                                  fontSize: 15.5,
                                  fontWeight: FontWeight.w800,
                                  color: AppColors.navy,
                                ),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 8),
                        Text(
                          offerDetail?.effectiveDeadlineUtc != null
                              ? 'Hạn phản hồi: ${DateFormatter.formatDateTime(offerDetail!.effectiveDeadlineUtc)}'
                              : 'Nhà tuyển dụng đã chấp thuận đơn của bạn. Vui lòng phản hồi trước khi Offer hết hạn.',
                          style: const TextStyle(color: AppColors.textSecondary),
                        ),
                        if (hasBlockingConflict) ...[
                          const SizedBox(height: 12),
                          Container(
                            padding: const EdgeInsets.all(12),
                            decoration: BoxDecoration(
                              color: AppColors.errorLight,
                              borderRadius: BorderRadius.circular(12),
                            ),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                const Text(
                                  'Không thể nhận do trùng với ca đã chốt:',
                                  style: TextStyle(
                                    fontSize: 13,
                                    fontWeight: FontWeight.w700,
                                    color: AppColors.error,
                                  ),
                                ),
                                const SizedBox(height: 4),
                                ...offerDetail!.blockingConfirmedApplications
                                    .map(
                                  (b) => Text(
                                    '• ${b.jobTitle} (${DateFormatter.formatDate(b.workDate)})',
                                    style: const TextStyle(
                                      fontSize: 12.5,
                                      color: AppColors.error,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ] else if (offerDetail != null &&
                            offerDetail.affectedApplications.isNotEmpty) ...[
                          const SizedBox(height: 12),
                          Container(
                            padding: const EdgeInsets.all(12),
                            decoration: BoxDecoration(
                              color: AppColors.butter,
                              borderRadius: BorderRadius.circular(12),
                            ),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  'Lưu ý: Khi xác nhận nhận Offer, ${offerDetail.affectedApplications.length} đơn trùng lịch dưới đây sẽ tự động được rút/hủy:',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppColors.navy,
                                  ),
                                ),
                                const SizedBox(height: 4),
                                ...offerDetail.affectedApplications.map(
                                  (a) => Text(
                                    '• ${a.jobTitle} (${DateFormatter.formatDate(a.workDate)})',
                                    style: const TextStyle(
                                      fontSize: 12,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ],
                        const SizedBox(height: 16),
                        Row(
                          children: [
                            Expanded(
                              child: OutlinedButton(
                                style: OutlinedButton.styleFrom(
                                  foregroundColor: AppColors.error,
                                  side: const BorderSide(color: AppColors.error),
                                ),
                                onPressed: appProvider.isSubmitting
                                    ? null
                                    : () => _respondOffer(false, offerDetail),
                                child: const Text('Từ chối'),
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: ElevatedButton(
                                onPressed: (!canConfirmOffer ||
                                        appProvider.isSubmitting)
                                    ? null
                                    : () => _respondOffer(true, offerDetail),
                                child: const Text('Đồng ý nhận ca'),
                              ),
                            ),
                          ],
                        ),
                      ],
                    ),
                  ),
                ),
                const SizedBox(height: 14),
              ],
              if (app.jobDescription.isNotEmpty)
                Card(
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Text(
                          'Mô tả công việc',
                          style: TextStyle(
                              fontSize: 15, fontWeight: FontWeight.w700),
                        ),
                        const SizedBox(height: 8),
                        Text(
                          app.jobDescription,
                          style: const TextStyle(height: 1.5),
                        ),
                      ],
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
