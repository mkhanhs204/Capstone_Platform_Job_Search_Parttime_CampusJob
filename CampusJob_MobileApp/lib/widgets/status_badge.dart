import 'package:flutter/material.dart';
import '../core/constants/app_colors.dart';

class StatusBadge extends StatelessWidget {
  final String status;

  const StatusBadge({super.key, required this.status});

  @override
  Widget build(BuildContext context) {
    Color bg;
    Color text;
    String label;

    switch (status.toUpperCase()) {
      case 'PENDING':
        bg = AppColors.warningLight;
        text = AppColors.warning;
        label = 'Đang chờ duyệt';
        break;
      case 'OFFERED':
        bg = AppColors.primaryContainer;
        text = AppColors.primaryDark;
        label = 'Đã nhận Offer';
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
        bg = Colors.grey.shade200;
        text = Colors.grey.shade700;
        label = 'Đã rút đơn';
        break;
      default:
        bg = Colors.grey.shade100;
        text = Colors.grey.shade800;
        label = status;
    }

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(20),
      ),
      child: Text(
        label,
        style: TextStyle(
          color: text,
          fontSize: 12,
          fontWeight: FontWeight.w600,
        ),
      ),
    );
  }
}
