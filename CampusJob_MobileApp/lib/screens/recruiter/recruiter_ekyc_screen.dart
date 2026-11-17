import 'dart:io';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/camera_service.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/custom_text_field.dart';

class RecruiterEkycScreen extends StatefulWidget {
  const RecruiterEkycScreen({super.key});

  @override
  State<RecruiterEkycScreen> createState() => _RecruiterEkycScreenState();
}

class _RecruiterEkycScreenState extends State<RecruiterEkycScreen> {
  File? _cardImage;
  File? _selfieImage;
  final _idCtrl = TextEditingController();
  final _nameCtrl = TextEditingController();

  @override
  void dispose() {
    _idCtrl.dispose();
    _nameCtrl.dispose();
    super.dispose();
  }

  void _pickCard() async {
    final f = await CameraService().pickFromGallery();
    if (f != null) setState(() => _cardImage = f);
  }

  void _pickSelfie() async {
    final f = await CameraService().takeSelfiePhoto() ??
        await CameraService().pickFromGallery();
    if (f != null) setState(() => _selfieImage = f);
  }

  void _submit() async {
    if (_cardImage == null || _selfieImage == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Vui lòng chọn đủ ảnh CCCD và ảnh chân dung (Selfie).'),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }
    final rec = context.read<RecruiterProvider>();
    final ok = await rec.verifyRecruiterEkyc(
      cardImage: _cardImage!,
      selfieImage: _selfieImage!,
      declaredIdNumber: _idCtrl.text,
      declaredFullName: _nameCtrl.text,
    );
    if (!mounted) return;
    if (ok) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Xác minh eKYC thành công!'),
          backgroundColor: AppColors.success,
        ),
      );
      Navigator.pop(context);
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(rec.errorMessage ?? 'Xác minh eKYC không thành công.'),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    return Scaffold(
      appBar: AppBar(title: const Text('Xác minh eKYC Nhà tuyển dụng')),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 700,
          child: Card(
            child: Padding(
              padding: const EdgeInsets.all(20),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const Text(
                    'Chính sách bảo mật Zero-Retention',
                    style: TextStyle(fontWeight: FontWeight.w800, fontSize: 15),
                  ),
                  const SizedBox(height: 6),
                  const Text(
                    'Ảnh CCCD và chân dung chỉ được xử lý xác thực trên RAM, không lưu trữ bản sao ảnh gốc trên hệ thống.',
                    style:
                        TextStyle(fontSize: 13, color: AppColors.textSecondary),
                  ),
                  const SizedBox(height: 16),
                  CustomTextField(
                    controller: _nameCtrl,
                    label: 'Họ và tên trên CCCD',
                    hint: 'vd: NGUYEN VAN A',
                  ),
                  const SizedBox(height: 12),
                  CustomTextField(
                    controller: _idCtrl,
                    label: 'Số CCCD 12 số',
                    hint: '001200012345',
                    keyboardType: TextInputType.number,
                  ),
                  const SizedBox(height: 16),
                  Row(
                    children: [
                      Expanded(
                        child: OutlinedButton.icon(
                          onPressed: _pickCard,
                          icon: const Icon(Icons.credit_card_rounded),
                          label: Text(_cardImage == null
                              ? 'Chọn ảnh CCCD'
                              : 'Đã chọn CCCD'),
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: OutlinedButton.icon(
                          onPressed: _pickSelfie,
                          icon: const Icon(Icons.face_retouching_natural),
                          label: Text(_selfieImage == null
                              ? 'Ảnh Selfie'
                              : 'Đã chọn Selfie'),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 22),
                  ElevatedButton(
                    onPressed: rec.isSubmitting ? null : _submit,
                    child: rec.isSubmitting
                        ? const Text('Đang xác thực eKYC...')
                        : const Text('Gửi xác minh eKYC'),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
