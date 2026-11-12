import 'dart:io';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/camera_service.dart';
import '../../providers/community_provider.dart';
import '../../widgets/custom_text_field.dart';

class CreatePostScreen extends StatefulWidget {
  const CreatePostScreen({super.key});

  @override
  State<CreatePostScreen> createState() => _CreatePostScreenState();
}

class _CreatePostScreenState extends State<CreatePostScreen> {
  final _titleController = TextEditingController();
  final _contentController = TextEditingController();
  File? _selectedImage;

  @override
  void dispose() {
    _titleController.dispose();
    _contentController.dispose();
    super.dispose();
  }

  void _pickFromCamera() async {
    final file = await CameraService().takeDocumentPhoto();
    if (file != null) {
      setState(() => _selectedImage = file);
    }
  }

  void _pickFromGallery() async {
    final file = await CameraService().pickFromGallery();
    if (file != null) {
      setState(() => _selectedImage = file);
    }
  }

  void _submitPost() async {
    if (_contentController.text.trim().isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Vui lòng nhập nội dung bài viết'),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }

    final provider = context.read<CommunityProvider>();
    final success = await provider.createPost(
      title: _titleController.text.trim().isNotEmpty
          ? _titleController.text.trim()
          : null,
      content: _contentController.text.trim(),
      imageFile: _selectedImage,
    );

    if (!mounted) return;

    if (success) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Đăng bài viết chia sẻ thành công!'),
          backgroundColor: AppColors.success,
        ),
      );
      Navigator.pop(context);
    } else if (provider.errorMessage != null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(provider.errorMessage!),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final provider = context.watch<CommunityProvider>();

    return Scaffold(
      appBar: AppBar(
        title: const Text('Tạo bài viết mới'),
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            CustomTextField(
              controller: _titleController,
              label: 'Tiêu đề bài viết (tùy chọn)',
              hint: 'vd: Kinh nghiệm làm thêm ca tối tại cửa hàng tiện lợi',
            ),
            const SizedBox(height: 14),
            CustomTextField(
              controller: _contentController,
              label: 'Nội dung chia sẻ',
              hint: 'Chia sẻ kinh nghiệm làm việc, môi trường làm thêm...',
              maxLines: 6,
            ),
            const SizedBox(height: 16),

            // Ảnh đính kèm
            if (_selectedImage != null) ...[
              Stack(
                alignment: Alignment.topRight,
                children: [
                  ClipRRect(
                    borderRadius: BorderRadius.circular(12),
                    child: Image.file(
                      _selectedImage!,
                      height: 180,
                      width: double.infinity,
                      fit: BoxFit.cover,
                    ),
                  ),
                  IconButton(
                    icon: const CircleAvatar(
                      backgroundColor: Colors.black54,
                      radius: 14,
                      child: Icon(Icons.close, color: Colors.white, size: 16),
                    ),
                    onPressed: () {
                      setState(() => _selectedImage = null);
                    },
                  ),
                ],
              ),
              const SizedBox(height: 16),
            ],

            // Các nút chọn ảnh
            Row(
              children: [
                Expanded(
                  child: OutlinedButton.icon(
                    onPressed: _pickFromCamera,
                    icon: const Icon(Icons.camera_alt),
                    label: const Text('Chụp ảnh'),
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: OutlinedButton.icon(
                    onPressed: _pickFromGallery,
                    icon: const Icon(Icons.photo_library),
                    label: const Text('Thư viện'),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 24),

            ElevatedButton(
              onPressed: provider.isSubmitting ? null : _submitPost,
              child: provider.isSubmitting
                  ? const CircularProgressIndicator(color: Colors.white)
                  : const Text('Đăng bài'),
            ),
          ],
        ),
      ),
    );
  }
}
