import 'package:flutter/material.dart';
import '../core/constants/app_colors.dart';

class StatusBadge extends StatelessWidget {
  final String status;
  final String? labelOverride;

  const StatusBadge({
    super.key,
    required this.status,
    this.labelOverride,
  });

  @override
  Widget build(BuildContext context) {
    Color bg;
    Color text;
    String label;

    switch (status.trim().toUpperCase()) {
      case 'PENDING':
        bg = AppColors.warningLight;
        text = AppColors.sunDeep;
        label = 'Đang chờ duyệt';
        break;
      case 'OFFERED':
        bg = AppColors.primaryContainer;
        text = AppColors.primary;
        label = 'Đã gửi lời mời';
        break;
      case 'CONFIRMED':
        bg = AppColors.successLight;
        text = AppColors.success;
        label = 'Đã xác nhận ca';
        break;
      case 'DECLINED':
        bg = AppColors.errorLight;
        text = AppColors.error;
        label = 'Đã từ chối';
        break;
      case 'REJECTED':
        bg = AppColors.errorLight;
        text = AppColors.error;
        label = 'Không phù hợp';
        break;
      case 'COMPLETED':
        bg = AppColors.infoLight;
        text = AppColors.info;
        label = 'Đã hoàn thành';
        break;
      case 'WITHDRAWN':
        bg = AppColors.mist;
        text = AppColors.textSecondary;
        label = 'Đã rút đơn';
        break;
      case 'OFFER_EXPIRED':
      case 'OFFEREXPIRED':
        bg = AppColors.urgentLight;
        text = AppColors.urgent;
        label = 'Hết hạn lời mời';
        break;
      case 'CANCELLED_CONFLICT':
      case 'CANCELLEDCONFLICT':
        bg = AppColors.mist;
        text = AppColors.textSecondary;
        label = 'Trùng lịch';
        break;
      case 'NO_SHOW':
      case 'NOSHOW':
        bg = AppColors.errorLight;
        text = AppColors.error;
        label = 'Vắng mặt';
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
