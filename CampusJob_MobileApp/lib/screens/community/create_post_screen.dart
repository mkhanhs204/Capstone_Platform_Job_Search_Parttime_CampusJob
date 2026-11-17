import 'dart:io';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/camera_service.dart';
import '../../providers/community_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/custom_text_field.dart';

class CreatePostScreen extends StatefulWidget {
  const CreatePostScreen({super.key});

  @override
  State<CreatePostScreen> createState() => _CreatePostScreenState();
}

class _CreatePostScreenState extends State<CreatePostScreen> {
  final _titleController = TextEditingController();
  final _contentController = TextEditingController();
  String _postType = 'EXPERIENCE';
  File? _selectedImage;

  static const _types = [
    {'key': 'EXPERIENCE', 'label': 'Kinh nghiệm'},
    {'key': 'TIP', 'label': 'Mẹo làm việc'},
    {'key': 'WARNING', 'label': 'Cảnh báo'},
  ];

  @override
  void dispose() {
    _titleController.dispose();
    _contentController.dispose();
    super.dispose();
  }

  void _pickFromCamera() async {
    final file = await CameraService().takeDocumentPhoto();
    if (file != null) setState(() => _selectedImage = file);
  }

  void _pickFromGallery() async {
    final file = await CameraService().pickFromGallery();
    if (file != null) setState(() => _selectedImage = file);
  }

  void _submitPost() async {
    if (_contentController.text.trim().isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Vui lòng nhập nội dung bài viết.'),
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
      postType: _postType,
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
      appBar: AppBar(title: const Text('Tạo bài viết mới')),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 760,
          child: Card(
            child: Padding(
              padding: const EdgeInsets.all(20),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const Text(
                    'Chủ đề bài viết',
                    style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
                  ),
                  const SizedBox(height: 8),
                  Wrap(
                    spacing: 8,
                    children: _types
                        .map(
                          (t) => ChoiceChip(
                            label: Text(t['label']!),
                            selected: _postType == t['key'],
                            onSelected: (_) =>
                                setState(() => _postType = t['key']!),
                          ),
                        )
                        .toList(),
                  ),
                  const SizedBox(height: 16),
                  CustomTextField(
                    controller: _titleController,
                    label: 'Tiêu đề ngắn (tùy chọn)',
                    hint: 'vd: Kinh nghiệm phỏng vấn part-time cafe cuối tuần',
                  ),
                  const SizedBox(height: 14),
                  CustomTextField(
                    controller: _contentController,
                    label: 'Nội dung chia sẻ',
                    hint: 'Chia sẻ kinh nghiệm, lưu ý ca làm hoặc đánh giá môi trường làm việc...',
                    maxLines: 6,
                  ),
                  const SizedBox(height: 16),
                  Row(
                    children: [
                      OutlinedButton.icon(
                        onPressed: _pickFromGallery,
                        icon: const Icon(Icons.photo_library_outlined, size: 18),
                        label: const Text('Chọn ảnh'),
                      ),
                      const SizedBox(width: 10),
                      OutlinedButton.icon(
                        onPressed: _pickFromCamera,
                        icon: const Icon(Icons.camera_alt_outlined, size: 18),
                        label: const Text('Chụp ảnh'),
                      ),
                    ],
                  ),
                  if (_selectedImage != null) ...[
                    const SizedBox(height: 12),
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
                        IconButton.filled(
                          onPressed: () =>
                              setState(() => _selectedImage = null),
                          icon: const Icon(Icons.close, size: 18),
                        ),
                      ],
                    ),
                  ],
                  const SizedBox(height: 22),
                  ElevatedButton.icon(
                    onPressed: provider.isSubmitting ? null : _submitPost,
                    icon: const Icon(Icons.send_rounded),
                    label: provider.isSubmitting
                        ? const Text('Đang đăng...')
                        : const Text('Đăng bài viết'),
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
