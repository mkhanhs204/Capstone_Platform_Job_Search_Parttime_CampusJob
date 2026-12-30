import 'package:flutter/material.dart';

import '../core/constants/app_colors.dart';

/// Ô đồng ý dùng AI trên form nộp đơn. Không đánh dấu sẵn.
class AiScreeningConsentTile extends StatelessWidget {
  const AiScreeningConsentTile({
    super.key,
    required this.value,
    required this.onChanged,
    required this.onOpenPrivacy,
  });

  final bool value;
  final ValueChanged<bool> onChanged;
  final VoidCallback onOpenPrivacy;

  @override
  Widget build(BuildContext context) {
    return Container(
      decoration: BoxDecoration(
        color: const Color(0xFFEFF6FF),
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: const Color(0xFFBFDBFE)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          CheckboxListTile(
            key: const Key('ai_screening_consent'),
            dense: true,
            controlAffinity: ListTileControlAffinity.leading,
            value: value,
            onChanged: (v) => onChanged(v ?? false),
            title: const Text(
              'Cho phép AI hỗ trợ đánh giá hồ sơ',
              style: TextStyle(
                fontSize: 13,
                fontWeight: FontWeight.w700,
                color: AppColors.navy,
              ),
            ),
            subtitle: const Text(
              'CampusJob che họ tên, liên hệ, ngày sinh, giới tính, địa chỉ rồi mới gửi '
              'phần kỹ năng, kinh nghiệm và CV đã che cho dịch vụ AI Gemini của Google '
              '(máy chủ ở nước ngoài). Không chọn thì bạn vẫn nộp đơn bình thường.',
              style: TextStyle(fontSize: 11.5, height: 1.4),
            ),
          ),
          Padding(
            padding: const EdgeInsets.only(left: 8, bottom: 4),
            child: TextButton(
              onPressed: onOpenPrivacy,
              child: const Text(
                'Xem Chính sách bảo mật',
                style: TextStyle(fontSize: 12),
              ),
            ),
          ),
        ],
      ),
    );
  }
}
