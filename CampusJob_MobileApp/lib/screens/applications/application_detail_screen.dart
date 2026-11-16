import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../providers/application_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/status_badge.dart';
import 'qr_checkin_screen.dart';
import 'qr_scanner_screen.dart';

class ApplicationDetailScreen extends StatefulWidget {
  final int applicationId;

  const ApplicationDetailScreen({super.key, required this.applicationId});

  @override
  State<ApplicationDetailScreen> createState() =>
      _ApplicationDetailScreenState();
}

class _ApplicationDetailScreenState extends State<ApplicationDetailScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context
          .read<ApplicationProvider>()
          .fetchApplicationDetail(widget.applicationId);
    });
  }

  void _respondOffer(bool accept) {
    final title = accept ? 'Đồng ý nhận việc?' : 'Từ chối lời mời?';
    final desc = accept
        ? 'Bạn xác nhận sẽ tham gia làm việc? Hệ thống sẽ chốt lịch tự động.'
        : 'Bạn có chắc chắn muốn từ chối Offer này không?';

    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text(title),
        content: Text(desc),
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
              } else if (appProvider.errorMessage != null) {
                ScaffoldMessenger.of(context).showSnackBar(
                  SnackBar(
                    content: Text(appProvider.errorMessage!),
                    backgroundColor: AppColors.error,
                  ),
                );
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

  @override
  Widget build(BuildContext context) {
    final appProvider = context.watch<ApplicationProvider>();
    final app = appProvider.selectedApplication;

    if (appProvider.isLoading || app == null) {
      return Scaffold(
        appBar: AppBar(title: const Text('Chi tiết đơn ứng tuyển')),
        body: const Center(child: CircularProgressIndicator()),
      );
    }

    return Scaffold(
      appBar: AppBar(title: const Text('Chi tiết đơn ứng tuyển')),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 860,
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
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          StatusBadge(status: app.status),
                          Text(
                            'Nộp ngày ${DateFormatter.formatDate(app.appliedAtUtc)}',
                            style: const TextStyle(
                              fontSize: 12,
                              color: AppColors.textMuted,
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 12),
                      Text(
                        app.jobTitle,
                        style: const TextStyle(
                          fontSize: 19,
                          fontWeight: FontWeight.w800,
                          color: AppColors.textPrimary,
                        ),
                      ),
                      const SizedBox(height: 4),
                      Text(
                        app.companyName,
                        style: const TextStyle(
                          fontSize: 14,
                          fontWeight: FontWeight.w600,
                          color: AppColors.textSecondary,
                        ),
                      ),
                      const Divider(height: 24),
                      Row(
                        children: [
                          const Icon(Icons.calendar_month,
                              size: 16, color: AppColors.primary),
                          const SizedBox(width: 8),
                          Text(
                            app.deadline != null
                                ? 'Hạn dự án: ${DateFormatter.formatDate(app.deadline)}'
                                : 'Ngày làm: ${DateFormatter.formatDate(app.workDate)}',
                            style: const TextStyle(
                                fontSize: 13.5, fontWeight: FontWeight.w600),
                          ),
                        ],
                      ),
                      if (app.startTime.isNotEmpty) ...[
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
                          const Icon(Icons.location_on_outlined,
                              size: 16, color: AppColors.textMuted),
                          const SizedBox(width: 8),
                          Expanded(
                            child: Text(
                              app.address,
                              style: const TextStyle(
                                  fontSize: 13.5,
                                  color: AppColors.textSecondary),
                            ),
                          ),
                        ],
                      ),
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
                            Text(
                              'Bạn nhận được lời mời làm việc!',
                              style: TextStyle(
                                fontSize: 15.5,
                                fontWeight: FontWeight.w800,
                                color: AppColors.navy,
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 8),
                        const Text(
                          'Nhà tuyển dụng đã chấp thuận đơn của bạn. Vui lòng phản hồi trước khi Offer hết hạn.',
                          style: TextStyle(color: AppColors.textSecondary),
                        ),
                        const SizedBox(height: 16),
                        Row(
                          children: [
                            Expanded(
                              child: OutlinedButton(
                                style: OutlinedButton.styleFrom(
                                  foregroundColor: AppColors.error,
                                  side: const BorderSide(color: AppColors.error),
                                ),
                                onPressed: () => _respondOffer(false),
                                child: const Text('Từ chối'),
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: ElevatedButton(
                                onPressed: () => _respondOffer(true),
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
              if (app.status.toUpperCase() == 'CONFIRMED') ...[
                Card(
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        const Text(
                          'Thao tác ca làm đã xác nhận',
                          style: TextStyle(
                              fontSize: 15, fontWeight: FontWeight.w700),
                        ),
                        const SizedBox(height: 12),
                        Row(
                          children: [
                            Expanded(
                              child: ElevatedButton.icon(
                                onPressed: () => Navigator.push(
                                  context,
                                  MaterialPageRoute(
                                    builder: (_) =>
                                        QrScannerScreen(applicationId: app.id),
                                  ),
                                ),
                                icon: const Icon(Icons.qr_code_scanner),
                                label: const Text('Quét QR Check-in'),
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: OutlinedButton.icon(
                                onPressed: () => Navigator.push(
                                  context,
                                  MaterialPageRoute(
                                    builder: (_) =>
                                        QrCheckInScreen(application: app),
                                  ),
                                ),
                                icon: const Icon(Icons.qr_code_2),
                                label: const Text('Mã QR của tôi'),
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
