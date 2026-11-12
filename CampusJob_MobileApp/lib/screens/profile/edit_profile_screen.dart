import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../providers/profile_provider.dart';
import '../../widgets/custom_text_field.dart';

class EditProfileScreen extends StatefulWidget {
  const EditProfileScreen({super.key});

  @override
  State<EditProfileScreen> createState() => _EditProfileScreenState();
}

class _EditProfileScreenState extends State<EditProfileScreen> {
  final _displayNameController = TextEditingController();
  final _addressController = TextEditingController();
  final _bioController = TextEditingController();

  @override
  void initState() {
    super.initState();
    final profile = context.read<ProfileProvider>().profile;
    if (profile != null) {
      _displayNameController.text = profile.displayName ?? '';
      _addressController.text = profile.address ?? '';
      _bioController.text = profile.selfIntroduction ?? '';
    }
  }

  @override
  void dispose() {
    _displayNameController.dispose();
    _addressController.dispose();
    _bioController.dispose();
    super.dispose();
  }

  void _saveProfile() async {
    final profileProvider = context.read<ProfileProvider>();
    final success = await profileProvider.updateProfile(
      displayName: _displayNameController.text.trim(),
      address: _addressController.text.trim(),
      selfIntroduction: _bioController.text.trim(),
    );

    if (!mounted) return;

    if (success) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Đã cập nhật hồ sơ cá nhân thành công!'),
          backgroundColor: AppColors.success,
        ),
      );
      Navigator.pop(context);
    }
  }

  @override
  Widget build(BuildContext context) {
    final profileProvider = context.watch<ProfileProvider>();

    return Scaffold(
      appBar: AppBar(
        title: const Text('Chỉnh sửa hồ sơ'),
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            CustomTextField(
              controller: _displayNameController,
              label: 'Họ và tên hiển thị',
              hint: 'vd: Nguyễn Văn A',
              prefixIcon: Icons.badge_outlined,
            ),
            const SizedBox(height: 14),
            CustomTextField(
              controller: _addressController,
              label: 'Địa chỉ nơi ở / Ký túc xá',
              hint: 'vd: KTX Khu B ĐHQG, Dĩ An, Bình Dương',
              prefixIcon: Icons.home_outlined,
            ),
            const SizedBox(height: 14),
            CustomTextField(
              controller: _bioController,
              label: 'Giới thiệu bản thân (Bio)',
              hint: 'Sinh viên năm 3 ngành CNTT, chăm chỉ, có phương tiện đi lại...',
              maxLines: 4,
            ),
            const SizedBox(height: 24),
            ElevatedButton(
              onPressed: profileProvider.isLoading ? null : _saveProfile,
              child: profileProvider.isLoading
                  ? const CircularProgressIndicator(color: Colors.white)
                  : const Text('Lưu thông tin'),
            ),
          ],
        ),
      ),
    );
  }
}
