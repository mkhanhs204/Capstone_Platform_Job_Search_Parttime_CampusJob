import 'dart:typed_data';
import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';
import 'package:provider/provider.dart';
import '../core/constants/app_colors.dart';
import '../providers/application_provider.dart';

class _PickedEvidenceImage {
  _PickedEvidenceImage({
    required this.bytes,
    required this.fileName,
  });

  final Uint8List bytes;
  final String fileName;
  String? uploadedUrl;
}

/// Hiển thị BottomSheet báo cáo vi phạm gọn gàng (Người dùng / Tin tuyển dụng / Đơn ứng tuyển / Bài viết / Bình luận)
Future<void> showReportDialog(
  BuildContext context, {
  required String targetType, // 'USER' | 'JOB' | 'APPLICATION' | 'REVIEW' | 'POST' | 'COMMENT'
  required String targetId,
  required String targetLabel,
  bool isCandidateHired = false,
}) async {
  final normalizedType = targetType.trim().toUpperCase();
  final presets = switch (normalizedType) {
    'JOB' => const [
        'Thông tin lương / ca làm không trung thực',
        'Có dấu hiệu lừa đảo hoặc thu phí ứng viên',
        'Nội dung không phù hợp / vi phạm quy định',
      ],
    'APPLICATION' => isCandidateHired
        ? const [
            'Bùng ca / Không đến làm việc',
            'Thông tin hồ sơ không trung thực',
            'Thái độ không phù hợp / Quấy rối',
            'Vi phạm nội quy / Gây thiệt hại',
          ]
        : const [
            'Thông tin hồ sơ / CV giả mạo',
            'Spam đơn ứng tuyển / Tài khoản ảo',
            'Nội dung CV / Lời nhắn không phù hợp',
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
  final detailsCtrl = TextEditingController();
  final picker = ImagePicker();
  final pickedImages = <_PickedEvidenceImage>[];
  const maxImages = 1;
  const maxImageBytes = 5 * 1024 * 1024;
  bool useCustom = false;
  bool submitting = false;
  String? inlineError;

  final submitted = await showModalBottomSheet<bool>(
    context: context,
    isScrollControlled: true,
    showDragHandle: true,
    backgroundColor: Colors.white,
    shape: const RoundedRectangleBorder(
      borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
    ),
    builder: (ctx) => StatefulBuilder(
      builder: (ctx, setModalState) {
        final bottomInset = MediaQuery.viewInsetsOf(ctx).bottom;
        final maxSheetHeight = MediaQuery.sizeOf(ctx).height * 0.72;

        Widget buildReasonTile({
          required String label,
          required bool selected,
          required VoidCallback onTap,
        }) {
          return Padding(
            padding: const EdgeInsets.only(bottom: 7),
            child: InkWell(
              onTap: submitting ? null : onTap,
              borderRadius: BorderRadius.circular(12),
              child: Container(
                width: double.infinity,
                padding:
                    const EdgeInsets.symmetric(horizontal: 11, vertical: 9),
                decoration: BoxDecoration(
                  color: selected
                      ? AppColors.errorLight.withValues(alpha: 0.65)
                      : AppColors.snow,
                  borderRadius: BorderRadius.circular(12),
                  border: Border.all(
                    color: selected ? AppColors.error : AppColors.rule,
                    width: selected ? 1.4 : 1,
                  ),
                ),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Icon(
                      selected
                          ? Icons.radio_button_checked_rounded
                          : Icons.radio_button_off_rounded,
                      size: 18,
                      color:
                          selected ? AppColors.error : AppColors.textSecondary,
                    ),
                    const SizedBox(width: 9),
                    Expanded(
                      child: Text(
                        label,
                        style: TextStyle(
                          fontSize: 12.8,
                          height: 1.3,
                          fontWeight:
                              selected ? FontWeight.w700 : FontWeight.w500,
                          color: selected
                              ? AppColors.navy
                              : AppColors.textPrimary,
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ),
          );
        }

        return SafeArea(
          top: false,
          child: Padding(
            padding: EdgeInsets.only(bottom: bottomInset),
            child: ConstrainedBox(
              constraints: BoxConstraints(maxHeight: maxSheetHeight),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  // Header gọn
                  Padding(
                    padding: const EdgeInsets.fromLTRB(16, 0, 10, 8),
                    child: Row(
                      children: [
                        Container(
                          width: 34,
                          height: 34,
                          decoration: BoxDecoration(
                            color: AppColors.errorLight,
                            borderRadius: BorderRadius.circular(10),
                          ),
                          child: const Icon(Icons.flag_outlined,
                              color: AppColors.error, size: 19),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const Text(
                                'Báo cáo vi phạm',
                                style: TextStyle(
                                  fontSize: 16,
                                  fontWeight: FontWeight.w800,
                                  color: AppColors.navy,
                                ),
                              ),
                              Text(
                                targetLabel,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontSize: 12,
                                  color: AppColors.textSecondary,
                                  fontWeight: FontWeight.w500,
                                ),
                              ),
                            ],
                          ),
                        ),
                        IconButton(
                          tooltip: 'Đóng',
                          onPressed: submitting
                              ? null
                              : () => Navigator.pop(ctx, false),
                          icon: const Icon(Icons.close_rounded, size: 20),
                        ),
                      ],
                    ),
                  ),
                  const Divider(height: 1, color: AppColors.rule),
                  // Nội dung cuộn gọn
                  Flexible(
                    child: SingleChildScrollView(
                      padding: const EdgeInsets.fromLTRB(16, 12, 16, 10),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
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
                          const Text(
                            'Chọn lý do báo cáo',
                            style: TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w700,
                              color: AppColors.textSecondary,
                            ),
                          ),
                          const SizedBox(height: 8),
                          ...presets.map(
                            (p) => buildReasonTile(
                              label: p,
                              selected: !useCustom && selectedReason == p,
                              onTap: () => setModalState(() {
                                inlineError = null;
                                useCustom = false;
                                selectedReason = p;
                              }),
                            ),
                          ),
                          buildReasonTile(
                            label: 'Lý do khác...',
                            selected: useCustom,
                            onTap: () => setModalState(() {
                              inlineError = null;
                              useCustom = true;
                            }),
                          ),
                          if (useCustom) ...[
                            const SizedBox(height: 4),
                            TextField(
                              controller: customCtrl,
                              enabled: !submitting,
                              maxLines: 2,
                              maxLength: 200,
                              style: const TextStyle(fontSize: 13),
                              onChanged: (_) {
                                if (inlineError != null) {
                                  setModalState(() => inlineError = null);
                                }
                              },
                              decoration: InputDecoration(
                                labelText: 'Tiêu đề lý do khác',
                                hintText: 'Tóm tắt ngắn gọn lý do báo cáo...',
                                isDense: true,
                                filled: true,
                                fillColor: AppColors.snow,
                                border: OutlineInputBorder(
                                  borderRadius: BorderRadius.circular(12),
                                ),
                              ),
                            ),
                          ],
                          const SizedBox(height: 6),
                          TextField(
                            controller: detailsCtrl,
                            enabled: !submitting,
                            maxLines: 3,
                            minLines: 2,
                            maxLength: 1000,
                            style: const TextStyle(fontSize: 13),
                            onChanged: (_) {
                              if (inlineError != null) {
                                setModalState(() => inlineError = null);
                              }
                            },
                            decoration: InputDecoration(
                              labelText: useCustom
                                  ? 'Mô tả chi tiết (bắt buộc)'
                                  : 'Mô tả bổ sung (không bắt buộc)',
                              hintText:
                                  'Cung cấp thêm thời gian, sự việc cụ thể để BQT xử lý nhanh hơn...',
                              alignLabelWithHint: true,
                              isDense: true,
                              filled: true,
                              fillColor: AppColors.snow,
                              border: OutlineInputBorder(
                                borderRadius: BorderRadius.circular(12),
                              ),
                            ),
                          ),
                          const SizedBox(height: 10),
                          const Text(
                            'Ảnh làm bằng chứng *',
                            style: TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w700,
                              color: AppColors.navy,
                            ),
                          ),
                          const SizedBox(height: 6),
                          if (pickedImages.length < maxImages)
                            Row(
                              children: [
                                Expanded(
                                  child: OutlinedButton.icon(
                                    onPressed: submitting
                                        ? null
                                        : () async {
                                            final file = await picker.pickImage(
                                              source: ImageSource.gallery,
                                              imageQuality: 85,
                                            );
                                            if (file == null) return;
                                            final bytes =
                                                await file.readAsBytes();
                                            if (bytes.length > maxImageBytes) {
                                              setModalState(() {
                                                inlineError =
                                                    'Ảnh bằng chứng không được vượt quá 5 MB.';
                                              });
                                              return;
                                            }
                                            setModalState(() {
                                              inlineError = null;
                                              pickedImages
                                                ..clear()
                                                ..add(
                                                  _PickedEvidenceImage(
                                                    bytes: bytes,
                                                    fileName: file.name.isNotEmpty
                                                        ? file.name
                                                        : 'evidence_${DateTime.now().millisecondsSinceEpoch}.jpg',
                                                  ),
                                                );
                                            });
                                          },
                                    icon: const Icon(
                                      Icons.photo_library_outlined,
                                      size: 16,
                                    ),
                                    label: const Text(
                                      'Chọn từ thư viện',
                                      style: TextStyle(fontSize: 12.5),
                                    ),
                                    style: OutlinedButton.styleFrom(
                                      padding: const EdgeInsets.symmetric(
                                        vertical: 10,
                                      ),
                                    ),
                                  ),
                                ),
                                const SizedBox(width: 8),
                                OutlinedButton.icon(
                                  onPressed: submitting
                                      ? null
                                      : () async {
                                          final file = await picker.pickImage(
                                            source: ImageSource.camera,
                                            imageQuality: 85,
                                          );
                                          if (file == null) return;
                                          final bytes =
                                              await file.readAsBytes();
                                          if (bytes.length > maxImageBytes) {
                                            setModalState(() {
                                              inlineError =
                                                  'Mỗi ảnh bằng chứng không được vượt quá 5 MB.';
                                            });
                                            return;
                                          }
                                          setModalState(() {
                                            inlineError = null;
                                            pickedImages.add(
                                              _PickedEvidenceImage(
                                                bytes: bytes,
                                                fileName: file.name.isNotEmpty
                                                    ? file.name
                                                    : 'evidence_${DateTime.now().millisecondsSinceEpoch}.jpg',
                                              ),
                                            );
                                          });
                                        },
                                  icon: const Icon(
                                    Icons.camera_alt_outlined,
                                    size: 16,
                                  ),
                                  label: const Text(
                                    'Chụp ảnh',
                                    style: TextStyle(fontSize: 12.5),
                                  ),
                                  style: OutlinedButton.styleFrom(
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 12,
                                      vertical: 10,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          if (pickedImages.isEmpty) ...[
                            const SizedBox(height: 5),
                            const Text(
                              'Bắt buộc đính kèm 1 ảnh chụp màn hình hoặc bằng chứng liên quan.',
                              style: TextStyle(
                                fontSize: 11.5,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ] else ...[
                            const SizedBox(height: 8),
                            SizedBox(
                              height: 76,
                              child: ListView.separated(
                                scrollDirection: Axis.horizontal,
                                itemCount: pickedImages.length,
                                separatorBuilder: (_, _) =>
                                    const SizedBox(width: 8),
                                itemBuilder: (_, index) {
                                  final item = pickedImages[index];
                                  return Stack(
                                    children: [
                                      ClipRRect(
                                        borderRadius: BorderRadius.circular(10),
                                        child: Image.memory(
                                          item.bytes,
                                          width: 76,
                                          height: 76,
                                          fit: BoxFit.cover,
                                        ),
                                      ),
                                      if (!submitting)
                                        Positioned(
                                          top: 3,
                                          right: 3,
                                          child: GestureDetector(
                                            onTap: () => setModalState(() {
                                              pickedImages.removeAt(index);
                                            }),
                                            child: Container(
                                              width: 20,
                                              height: 20,
                                              decoration: const BoxDecoration(
                                                color: Colors.black87,
                                                shape: BoxShape.circle,
                                              ),
                                              child: const Icon(
                                                Icons.close_rounded,
                                                size: 13,
                                                color: Colors.white,
                                              ),
                                            ),
                                          ),
                                        ),
                                    ],
                                  );
                                },
                              ),
                            ),
                          ],
                        ],
                      ),
                    ),
                  ),
                  // Footer cố định ở đáy
                  Container(
                    padding: const EdgeInsets.fromLTRB(16, 10, 16, 12),
                    decoration: const BoxDecoration(
                      color: Colors.white,
                      border: Border(top: BorderSide(color: AppColors.rule)),
                    ),
                    child: Row(
                      children: [
                        OutlinedButton(
                          onPressed: submitting
                              ? null
                              : () => Navigator.pop(ctx, false),
                          style: OutlinedButton.styleFrom(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 18, vertical: 12),
                          ),
                          child: const Text(
                            'Hủy',
                            maxLines: 1,
                            softWrap: false,
                          ),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: FilledButton.icon(
                            style: FilledButton.styleFrom(
                              backgroundColor: AppColors.error,
                              padding: const EdgeInsets.symmetric(vertical: 12),
                            ),
                            onPressed: submitting
                                ? null
                                : () async {
                                    final category = useCustom
                                        ? customCtrl.text.trim()
                                        : selectedReason;
                                    final details = detailsCtrl.text.trim();
                                    final combinedReason = useCustom
                                        ? (category.isNotEmpty &&
                                                details.isNotEmpty
                                            ? '[$category]: $details'
                                            : (category.isNotEmpty
                                                ? category
                                                : details))
                                        : (details.isNotEmpty
                                            ? '[$category]: $details'
                                            : category);

                                    if (combinedReason.length < 5) {
                                      setModalState(
                                        () => inlineError =
                                            'Vui lòng nhập lý do báo cáo tối thiểu 5 ký tự.',
                                      );
                                      return;
                                    }
                                    if (combinedReason.length > 1000) {
                                      setModalState(
                                        () => inlineError =
                                            'Nội dung báo cáo không được vượt quá 1000 ký tự.',
                                      );
                                      return;
                                    }
                                    if (pickedImages.isEmpty) {
                                      setModalState(
                                        () => inlineError =
                                            'Vui lòng tải lên 1 ảnh làm bằng chứng vi phạm.',
                                      );
                                      return;
                                    }

                                    setModalState(() {
                                      submitting = true;
                                      inlineError = null;
                                    });
                                    final appProvider =
                                        context.read<ApplicationProvider>();
                                    final uploadedUrls = <String>[];
                                    for (final item in pickedImages) {
                                      if (item.uploadedUrl != null &&
                                          item.uploadedUrl!.isNotEmpty) {
                                        uploadedUrls.add(item.uploadedUrl!);
                                        continue;
                                      }
                                      final url = await appProvider
                                          .uploadReportEvidenceImage(
                                        bytes: item.bytes,
                                        fileName: item.fileName,
                                      );
                                      if (url == null || url.isEmpty) {
                                        if (!ctx.mounted) return;
                                        setModalState(() {
                                          submitting = false;
                                          inlineError = appProvider
                                                  .errorMessage ??
                                              'Không thể tải ảnh bằng chứng lên. Vui lòng thử lại.';
                                        });
                                        return;
                                      }
                                      item.uploadedUrl = url;
                                      uploadedUrls.add(url);
                                    }
                                    final ok = await appProvider.submitReport(
                                      targetType: normalizedType,
                                      targetId: targetId,
                                      reason: combinedReason,
                                      evidenceImageUrls: uploadedUrls,
                                    );
                                    if (!ctx.mounted) return;
                                    if (ok) {
                                      Navigator.pop(ctx, true);
                                    } else {
                                      setModalState(() {
                                        submitting = false;
                                        inlineError = appProvider
                                                .errorMessage ??
                                            'Không thể gửi báo cáo. Vui lòng thử lại.';
                                      });
                                    }
                                  },
                            icon: submitting
                                ? const SizedBox(
                                    width: 15,
                                    height: 15,
                                    child: CircularProgressIndicator(
                                      strokeWidth: 2,
                                      color: Colors.white,
                                    ),
                                  )
                                : const Icon(Icons.send_rounded, size: 16),
                            label: Text(
                              submitting ? 'Đang gửi...' : 'Gửi báo cáo',
                              maxLines: 1,
                              softWrap: false,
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
        );
      },
    ),
  );

  customCtrl.dispose();
  detailsCtrl.dispose();

  if (submitted == true && context.mounted) {
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(
        content: Text(
          'Đã gửi báo cáo vi phạm thành công. Ban quản trị sẽ xem xét!',
        ),
        backgroundColor: AppColors.success,
      ),
    );
  }
}
