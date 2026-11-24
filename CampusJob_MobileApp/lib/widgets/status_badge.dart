import 'package:flutter/material.dart';
import '../core/constants/app_colors.dart';

/// Bảng màu & nhãn chuẩn Website cho trạng thái đơn ứng tuyển (đồng bộ `getApplicationStatusBadge`).
({Color bg, Color fg, Color border, String label}) candidateStatusStyle(
  String status, {
  int? jobType,
}) {
  final isProjOrRecur = jobType == 2 || jobType == 3;
  switch (status.trim().toUpperCase()) {
    case 'PENDING':
      return (
        bg: const Color(0xFFE6F0FF),
        fg: const Color(0xFF1E50DC),
        border: const Color(0xFFBFDBFE),
        label: 'Chờ duyệt',
      );
    case 'OFFERED':
      return (
        bg: const Color(0xFFFFF3C4),
        fg: const Color(0xFF8A6A00),
        border: const Color(0xFFFDE68A),
        label: 'Đã gửi lời mời',
      );
    case 'CONFIRMED':
      return (
        bg: const Color(0xFFDCFCE7),
        fg: const Color(0xFF12793A),
        border: const Color(0xFFBBF7D0),
        label: isProjOrRecur ? 'Đã nhận việc' : 'Đã chốt ca',
      );
    case 'COMPLETED':
      return (
        bg: const Color(0xFFEDE9FE),
        fg: const Color(0xFF5B34C9),
        border: const Color(0xFFDDD6FE),
        label: 'Hoàn thành',
      );
    case 'REJECTED':
      return (
        bg: const Color(0xFFFCE7F3),
        fg: const Color(0xFFB4235A),
        border: const Color(0xFFFBCFE8),
        label: 'Đã từ chối',
      );
    case 'DECLINED':
      return (
        bg: const Color(0xFFFCE7F3),
        fg: const Color(0xFFB4235A),
        border: const Color(0xFFFBCFE8),
        label: 'Từ chối lời mời',
      );
    case 'NO_SHOW':
    case 'NOSHOW':
      return (
        bg: const Color(0xFFFCE7F3),
        fg: const Color(0xFFB4235A),
        border: const Color(0xFFFBCFE8),
        label: jobType == 3 ? 'Không bàn giao' : 'Vắng mặt',
      );
    case 'WITHDRAWN':
      return (
        bg: const Color(0xFFF1F5F9),
        fg: const Color(0xFF475569),
        border: const Color(0xFFCBD5E1),
        label: 'Đã rút đơn',
      );
    case 'OFFER_EXPIRED':
    case 'OFFEREXPIRED':
      return (
        bg: const Color(0xFFF1F5F9),
        fg: const Color(0xFF475569),
        border: const Color(0xFFCBD5E1),
        label: 'Hết hạn lời mời',
      );
    case 'CANCELLED_CONFLICT':
    case 'CANCELLEDCONFLICT':
      return (
        bg: const Color(0xFFF1F5F9),
        fg: const Color(0xFF475569),
        border: const Color(0xFFCBD5E1),
        label: 'Hủy do trùng ca',
      );
    default:
      return (
        bg: AppColors.mist,
        fg: AppColors.textSecondary,
        border: AppColors.rule,
        label: status,
      );
  }
}

class StatusBadge extends StatelessWidget {
  final String status;
  final String? labelOverride;
  final int? jobType;

  const StatusBadge({
    super.key,
    required this.status,
    this.labelOverride,
    this.jobType,
  });

  @override
  Widget build(BuildContext context) {
    Color bg;
    Color text;
    String label;

    switch (status.trim().toUpperCase()) {
      case 'PENDING':
      case 'OFFERED':
      case 'CONFIRMED':
      case 'DECLINED':
      case 'REJECTED':
      case 'COMPLETED':
      case 'WITHDRAWN':
      case 'OFFER_EXPIRED':
      case 'OFFEREXPIRED':
      case 'CANCELLED_CONFLICT':
      case 'CANCELLEDCONFLICT':
      case 'NO_SHOW':
      case 'NOSHOW':
        final st = candidateStatusStyle(status, jobType: jobType);
        bg = st.bg;
        text = st.fg;
        label = st.label;
        break;
      case 'OPEN':
        bg = AppColors.successLight;
        text = AppColors.success;
        label = 'Đang tuyển';
        break;
      case 'DRAFT':
        bg = AppColors.mist;
        text = AppColors.textSecondary;
        label = 'Bản nháp';
        break;
      case 'CLOSED':
        bg = Colors.grey.shade200;
        text = AppColors.textSecondary;
        label = 'Đã đóng';
        break;
      case 'EXPIRED':
        bg = AppColors.urgentLight;
        text = AppColors.urgent;
        label = 'Hết hạn';
        break;
      case 'PAYMENT_PENDING':
        bg = AppColors.warningLight;
        text = AppColors.sunDeep;
        label = 'Chờ thanh toán';
        break;
      case 'PENDING_REVIEW':
        bg = AppColors.warningLight;
        text = AppColors.sunDeep;
        label = 'Đang chờ duyệt';
        break;
      case 'VERIFIED':
        bg = AppColors.successLight;
        text = AppColors.success;
        label = 'Đã xác thực';
        break;
      case 'REVOKED':
        bg = AppColors.errorLight;
        text = AppColors.error;
        label = 'Đã thu hồi';
        break;
      case 'PAID':
        bg = AppColors.successLight;
        text = AppColors.success;
        label = 'Đã thanh toán';
        break;
      case 'CANCELLED':
        bg = Colors.grey.shade200;
        text = AppColors.textSecondary;
        label = 'Đã hủy';
        break;
      case 'FAILED':
        bg = AppColors.errorLight;
        text = AppColors.error;
        label = 'Thất bại';
        break;
      case 'APPROVED':
        bg = AppColors.successLight;
        text = AppColors.success;
        label = 'Đã duyệt';
        break;
      case 'CHANGES_REQUESTED':
      case 'CHANGESREQUESTED':
        bg = AppColors.warningLight;
        text = AppColors.sunDeep;
        label = 'Cần chỉnh sửa';
        break;
      case 'UNVERIFIED':
      case 'NOT_SUBMITTED':
        bg = AppColors.mist;
        text = AppColors.textSecondary;
        label = 'Chưa xác minh';
        break;
      case 'FLAGGED':
        bg = AppColors.warningLight;
        text = AppColors.sunDeep;
        label = 'Cảnh báo AI';
        break;
      default:
        bg = AppColors.mist;
        text = AppColors.textPrimary;
        label = status;
    }

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(20),
      ),
      child: Text(
        labelOverride ?? label,
        style: TextStyle(
          color: text,
          fontSize: 11.5,
          fontWeight: FontWeight.w700,
        ),
      ),
    );
  }
}
