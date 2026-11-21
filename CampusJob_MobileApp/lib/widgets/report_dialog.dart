import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../core/constants/app_colors.dart';
import '../providers/application_provider.dart';

/// Hiển thị hộp thoại báo cáo vi phạm (Người dùng / Tin tuyển dụng / Đơn ứng tuyển / Bài viết / Bình luận)
Future<void> showReportDialog(
  BuildContext context, {
  required String targetType, // 'USER' | 'JOB' | 'APPLICATION' | 'REVIEW' | 'POST' | 'COMMENT'
  required String targetId,
  required String targetLabel,
}) async {
  final normalizedType = targetType.trim().toUpperCase();
  final presets = switch (normalizedType) {
    'JOB' => const [
        'Thông tin lương / ca làm không trung thực',
        'Có dấu hiệu lừa đảo hoặc thu phí ứng viên',
        'Nội dung không phù hợp / vi phạm quy định',
      ],
    'APPLICATION' => const [
        'Ứng viên không đến làm / vi phạm giờ làm',
        'Hành vi thiếu chuyên nghiệp / vi phạm nội quy',
        'Thông tin hồ sơ / CV có dấu hiệu giả mạo',
      ],
    'USER' => const [
        'Tài khoản giả mạo / có dấu hiệu lừa đảo',
        'Quấy rối / ngôn từ xúc phạm người khác',
        'Hành vi spam hoặc vi phạm quy định cộng đồng',
      ],
    _ => const [
        'Spam / Quảng cáo trái phép',
        'Ngôn từ xúc phạm / Quấy rối',
        'Thông tin sai lệch / Lừa đảo',
      ],
  };

  String selectedReason = presets.first;
  final customCtrl = TextEditingController();
  bool useCustom = false;

  await showDialog<void>(
    context: context,
    builder: (ctx) => StatefulBuilder(
      builder: (ctx, setModalState) => AlertDialog(
        title: const Row(
          children: [
            Icon(Icons.flag_outlined, color: AppColors.error),
            SizedBox(width: 8),
            Expanded(
              child: Text(
                'Báo cáo vi phạm',
                style: TextStyle(fontSize: 17, fontWeight: FontWeight.w800),
              ),
            ),
          ],
        ),
        content: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                'Đối tượng: $targetLabel',
                style: const TextStyle(
                  fontSize: 13,
                  fontWeight: FontWeight.w600,
                  color: AppColors.textSecondary,
                ),
              ),
              const SizedBox(height: 12),
              RadioGroup<String>(
                groupValue: useCustom ? 'CUSTOM' : selectedReason,
                onChanged: (v) {
                  if (v == null) return;
                  setModalState(() {
                    if (v == 'CUSTOM') {
                      useCustom = true;
                    } else {
                      useCustom = false;
                      selectedReason = v;
                    }
                  });
                },
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    ...presets.map(
                      (p) => RadioListTile<String>(
                        dense: true,
                        contentPadding: EdgeInsets.zero,
                        title: Text(p, style: const TextStyle(fontSize: 13.5)),
                        value: p,
                      ),
                    ),
                    const RadioListTile<String>(
                      dense: true,
                      contentPadding: EdgeInsets.zero,
                      title: Text('Lý do khác...', style: TextStyle(fontSize: 13.5)),
                      value: 'CUSTOM',
                    ),
                  ],
                ),
              ),
              if (useCustom) ...[
                const SizedBox(height: 6),
                TextField(
                  controller: customCtrl,
                  maxLines: 3,
                  maxLength: 500,
                  decoration: const InputDecoration(
                    hintText: 'Mô tả chi tiết lý do báo cáo...',
                  ),
                ),
              ],
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          Consumer<ApplicationProvider>(
            builder: (context, appProvider, _) => ElevatedButton(
              style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
              onPressed: appProvider.isSubmitting
                  ? null
                  : () async {
                      final reason =
                          useCustom ? customCtrl.text.trim() : selectedReason;
                      if (reason.isEmpty) {
                        ScaffoldMessenger.of(context).showSnackBar(
                          const SnackBar(
                            content: Text('Vui lòng nhập lý do báo cáo.'),
                            backgroundColor: AppColors.warning,
                          ),
                        );
                        return;
                      }
                      final ok = await appProvider.submitReport(
                        targetType: targetType,
                        targetId: targetId,
                        reason: reason,
                      );
                      if (!ctx.mounted) return;
                      Navigator.pop(ctx);
                      if (!context.mounted) return;
                      ScaffoldMessenger.of(context).showSnackBar(
                        SnackBar(
                          content: Text(
                            ok
                                ? 'Đã gửi báo cáo vi phạm. Quản lý sẽ xem xét trong thời gian sớm nhất.'
                                : (appProvider.errorMessage ??
                                    'Không thể gửi báo cáo.'),
                          ),
                          backgroundColor:
                              ok ? AppColors.success : AppColors.error,
                        ),
                      );
                    },
              child: const Text('Gửi báo cáo'),
            ),
          ),
        ],
      ),
    ),
  );
  customCtrl.dispose();
}
