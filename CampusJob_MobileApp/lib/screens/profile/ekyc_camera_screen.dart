import 'dart:io';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/camera_service.dart';
import '../../providers/profile_provider.dart';

class EkycCameraScreen extends StatefulWidget {
  const EkycCameraScreen({super.key});

  @override
  State<EkycCameraScreen> createState() => _EkycCameraScreenState();
}

class _EkycCameraScreenState extends State<EkycCameraScreen> {
  File? _documentFront;
  File? _selfiePhoto;

  void _captureDocument() async {
    final file = await CameraService().takeDocumentPhoto();
    if (file != null) {
      setState(() => _documentFront = file);
    }
  }

  void _captureSelfie() async {
    final file = await CameraService().takeSelfiePhoto();
    if (file != null) {
      setState(() => _selfiePhoto = file);
    }
  }

  void _submitEkyc() async {
    if (_documentFront == null || _selfiePhoto == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'Vui lòng chụp đủ cả 2 ảnh: Thẻ sinh viên/CCCD và Ảnh chân dung selfie.',
          ),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }

    final profileProvider = context.read<ProfileProvider>();
    final success = await profileProvider.uploadEkyc(
      documentFront: _documentFront!,
      selfiePhoto: _selfiePhoto!,
    );

    if (!mounted) return;

    if (success) {
      showDialog(
        context: context,
        barrierDismissible: false,
        builder: (ctx) => AlertDialog(
          title: const Text('Gửi xác thực thành công!'),
          content: const Text(
            'Hệ thống AI eKYC đang xử lý đối khớp thông tin thẻ sinh viên và khuôn mặt của bạn. Kết quả sẽ được cập nhật sớm.',
          ),
          actions: [
            ElevatedButton(
              onPressed: () {
                Navigator.pop(ctx);
                Navigator.pop(context);
              },
              child: const Text('Đã hiểu'),
            ),
          ],
        ),
      );
    } else if (profileProvider.errorMessage != null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(profileProvider.errorMessage!),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final profileProvider = context.watch<ProfileProvider>();

    return Scaffold(
      appBar: AppBar(
        title: const Text('Xác thực eKYC Sinh viên'),
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            // Banner hướng dẫn
            Container(
              padding: const EdgeInsets.all(14),
              decoration: BoxDecoration(
                color: AppColors.primaryContainer.withValues(alpha: 0.5),
                borderRadius: BorderRadius.circular(12),
              ),
              child: const Row(
                children: [
                  Icon(Icons.verified_user, color: AppColors.primaryDark),
                  SizedBox(width: 10),
                  Expanded(
                    child: Text(
                      'Xác thực danh tính giúp hồ sơ của bạn đạt độ tin cậy cao nhất và tăng 80% tỷ lệ nhận việc từ nhà tuyển dụng.',
                      style: TextStyle(
                        fontSize: 12,
                        color: AppColors.primaryDark,
                        fontWeight: FontWeight.w500,
                      ),
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 20),

            // Bước 1: Chụp ảnh Thẻ sinh viên hoặc CCCD
            const Text(
              '1. Ảnh mặt trước Thẻ sinh viên hoặc CCCD',
              style: TextStyle(fontSize: 15, fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 4),
            const Text(
              'Đặt thẻ nằm gọn trong khung hình, rõ nét, không bị lóa sáng',
              style: TextStyle(fontSize: 12, color: AppColors.textSecondary),
            ),
            const SizedBox(height: 10),
            _buildCameraBox(
              file: _documentFront,
              label: 'Chụp Thẻ SV / CCCD',
              icon: Icons.credit_card,
              onTap: _captureDocument,
            ),
            const SizedBox(height: 24),

            // Bước 2: Chụp ảnh chân dung Selfie
            const Text(
              '2. Ảnh chụp chân dung trực tiếp (Selfie)',
              style: TextStyle(fontSize: 15, fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 4),
            const Text(
              'Giữ khuôn mặt thẳng, không đeo kính râm hay khẩu trang',
              style: TextStyle(fontSize: 12, color: AppColors.textSecondary),
            ),
            const SizedBox(height: 10),
            _buildCameraBox(
              file: _selfiePhoto,
              label: 'Chụp ảnh chân dung',
              icon: Icons.face,
              onTap: _captureSelfie,
            ),
            const SizedBox(height: 32),

            ElevatedButton(
              onPressed:
                  profileProvider.isUploadingEkyc ? null : _submitEkyc,
              child: profileProvider.isUploadingEkyc
                  ? const SizedBox(
                      width: 24,
                      height: 24,
                      child: CircularProgressIndicator(
                        strokeWidth: 2.5,
                        color: Colors.white,
                      ),
                    )
                  : const Text('Gửi xác thực eKYC ngay'),
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildCameraBox({
    required File? file,
    required String label,
    required IconData icon,
    required VoidCallback onTap,
  }) {
    if (file != null) {
      return Stack(
        alignment: Alignment.topRight,
        children: [
          ClipRRect(
            borderRadius: BorderRadius.circular(12),
            child: Image.file(
              file,
              height: 170,
              width: double.infinity,
              fit: BoxFit.cover,
            ),
          ),
          Padding(
            padding: const EdgeInsets.all(8.0),
            child: IconButton.filled(
              style: IconButton.styleFrom(backgroundColor: Colors.black54),
              icon: const Icon(Icons.refresh, color: Colors.white),
              onPressed: onTap,
              tooltip: 'Chụp lại',
            ),
          ),
        ],
      );
    }

    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(12),
      child: Container(
        height: 140,
        decoration: BoxDecoration(
          color: Colors.white,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(
            color: AppColors.primary,
            style: BorderStyle.solid,
            width: 1.5,
          ),
        ),
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Icon(icon, size: 38, color: AppColors.primary),
            const SizedBox(height: 8),
            Text(
              label,
              style: const TextStyle(
                fontWeight: FontWeight.w600,
                color: AppColors.primary,
                fontSize: 14,
              ),
            ),
            const SizedBox(height: 4),
            const Text(
              'Nhấn để mở Camera (Mobile-Only)',
              style: TextStyle(fontSize: 11, color: AppColors.textMuted),
            ),
          ],
        ),
      ),
    );
  }
}
