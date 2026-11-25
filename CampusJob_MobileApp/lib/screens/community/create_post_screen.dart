import 'dart:io';
import 'package:flutter/foundation.dart' show kIsWeb;
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/camera_service.dart';
import '../../providers/community_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/confirm_dialog.dart';

class _TopicOption {
  final String key;
  final String label;
  final String hint;
  final IconData icon;
  final Color color;
  final Color softBg;

  const _TopicOption({
    required this.key,
    required this.label,
    required this.hint,
    required this.icon,
    required this.color,
    required this.softBg,
  });
}

class CreatePostScreen extends StatefulWidget {
  const CreatePostScreen({super.key});

  @override
  State<CreatePostScreen> createState() => _CreatePostScreenState();
}

class _CreatePostScreenState extends State<CreatePostScreen> {
  static const int _maxContentLength = 20000;
  static const int _maxImages = 4;

  final _contentController = TextEditingController();
  String _postType = 'TIP'; // Mặc định Mẹo hữu ích (đồng bộ Web)
  final List<File> _selectedImages = [];
  String? _validationError;

  static const List<_TopicOption> _topics = [
    _TopicOption(
      key: 'EXPERIENCE',
      label: 'Kinh nghiệm',
      hint: 'Chia sẻ trải nghiệm đi làm thực tế',
      icon: Icons.menu_book_outlined,
      color: AppColors.primary,
      softBg: AppColors.sky,
    ),
    _TopicOption(
      key: 'TIP',
      label: 'Mẹo hữu ích',
      hint: 'Gợi ý, mẹo và hướng dẫn hữu ích',
      icon: Icons.lightbulb_outline_rounded,
      color: AppColors.success,
      softBg: AppColors.successLight,
    ),
    _TopicOption(
      key: 'WARNING',
      label: 'Cảnh báo',
      hint: 'Những lưu ý và rủi ro cần tránh',
      icon: Icons.gpp_maybe_outlined,
      color: AppColors.error,
      softBg: AppColors.errorLight,
    ),
  ];

  bool get _supportsCamera {
    if (kIsWeb) return false;
    try {
      return Platform.isAndroid || Platform.isIOS;
    } catch (_) {
      return false;
    }
  }

  _TopicOption get _selectedTopic =>
      _topics.firstWhere((t) => t.key == _postType, orElse: () => _topics[1]);

  @override
  void initState() {
    super.initState();
    _contentController.addListener(_onContentChanged);
  }

  void _onContentChanged() {
    if (_validationError != null &&
        _contentController.text.trim().isNotEmpty &&
        _contentController.text.length <= _maxContentLength) {
      setState(() => _validationError = null);
    } else {
      setState(() {});
    }
  }

  @override
  void dispose() {
    _contentController.removeListener(_onContentChanged);
    _contentController.dispose();
    super.dispose();
  }

  Future<void> _addImage(Future<File?> Function() picker) async {
    if (_selectedImages.length >= _maxImages) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Bạn có thể đính kèm tối đa $_maxImages ảnh.'),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }
    final file = await picker();
    if (file == null || !mounted) return;
    final size = await file.length();
    if (!mounted) return;
    if (size > 5 * 1024 * 1024) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Dung lượng mỗi ảnh tối đa là 5 MB.'),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }
    setState(() => _selectedImages.add(file));
  }

  Future<void> _submitPost() async {
    final content = _contentController.text.trim();
    if (content.isEmpty) {
      setState(() => _validationError = 'Vui lòng nhập nội dung bài viết.');
      return;
    }
    if (content.length > _maxContentLength) {
      setState(
        () => _validationError =
            'Nội dung bài viết tối đa $_maxContentLength ký tự.',
      );
      return;
    }

    setState(() => _validationError = null);
    final provider = context.read<CommunityProvider>();
    final success = await provider.createPost(
      content: content,
      postType: _postType,
      imageFiles: List<File>.from(_selectedImages),
    );

    if (!mounted) return;
    if (success) {
      final status = provider.lastModerationStatus ?? '';
      final isPending = status == 'PENDING_REVIEW' || status == 'FLAGGED';
      final msg = (provider.lastCreateMessage?.isNotEmpty ?? false)
          ? provider.lastCreateMessage!
          : (isPending
              ? 'Bài viết đã gửi và đang chờ kiểm duyệt.'
              : 'Đăng bài viết thành công!');
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(msg),
          backgroundColor: isPending ? AppColors.warning : AppColors.success,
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
    final busy = provider.isSubmitting;
    final selectedTopic = _selectedTopic;
    final currentLen = _contentController.text.length;

    final hasDraft = !busy &&
        (_contentController.text.trim().isNotEmpty ||
            _selectedImages.isNotEmpty);

    return PopScope(
      canPop: !hasDraft,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        final discard = await showConfirmDialog(
          context,
          title: 'Hủy bài viết đang soạn?',
          message:
              'Nội dung và hình ảnh bạn vừa chọn chưa được đăng sẽ bị mất nếu rời trang lúc này.',
          confirmLabel: 'Hủy bài viết',
          cancelLabel: 'Tiếp tục viết',
          isDanger: true,
        );
        if (discard && context.mounted) {
          Navigator.of(context).pop();
        }
      },
      child: Scaffold(
      appBar: AppBar(title: const Text('Tạo bài viết mới')),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 720,
          child: Card(
            child: Padding(
              padding: const EdgeInsets.all(20),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const Text(
                    'Chủ đề bài viết',
                    style: TextStyle(
                      fontWeight: FontWeight.w700,
                      fontSize: 14,
                      color: AppColors.textPrimary,
                    ),
                  ),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      for (int i = 0; i < _topics.length; i++) ...[
                        if (i > 0) const SizedBox(width: 8),
                        Expanded(
                          child: _TopicTile(
                            option: _topics[i],
                            selected: _postType == _topics[i].key,
                            enabled: !busy,
                            onTap: () =>
                                setState(() => _postType = _topics[i].key),
                          ),
                        ),
                      ],
                    ],
                  ),
                  const SizedBox(height: 8),
                  Row(
                    children: [
                      Icon(
                        selectedTopic.icon,
                        size: 15,
                        color: selectedTopic.color,
                      ),
                      const SizedBox(width: 6),
                      Expanded(
                        child: Text(
                          selectedTopic.hint,
                          style: const TextStyle(
                            fontSize: 12.5,
                            color: AppColors.textSecondary,
                          ),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 18),
                  Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      const Text(
                        'Nội dung bài viết *',
                        style: TextStyle(
                          fontWeight: FontWeight.w700,
                          fontSize: 14,
                          color: AppColors.textPrimary,
                        ),
                      ),
                      Text(
                        '$currentLen / $_maxContentLength',
                        style: TextStyle(
                          fontSize: 12,
                          color: currentLen > _maxContentLength
                              ? AppColors.error
                              : AppColors.textMuted,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 8),
                  TextField(
                    controller: _contentController,
                    enabled: !busy,
                    maxLines: 7,
                    minLines: 6,
                    textInputAction: TextInputAction.newline,
                    decoration: InputDecoration(
                      hintText:
                          'Hãy nhập suy nghĩ, kinh nghiệm hoặc cảnh báo của bạn...',
                      errorText: _validationError,
                      alignLabelWithHint: true,
                    ),
                  ),
                  const SizedBox(height: 16),
                  Row(
                    children: [
                      OutlinedButton.icon(
                        onPressed: busy
                            ? null
                            : () => _addImage(CameraService().pickFromGallery),
                        icon:
                            const Icon(Icons.photo_library_outlined, size: 18),
                        label: Text(
                          _selectedImages.isEmpty
                              ? 'Thêm ảnh'
                              : 'Thêm ảnh (${_selectedImages.length}/$_maxImages)',
                        ),
                      ),
                      if (_supportsCamera) ...[
                        const SizedBox(width: 10),
                        OutlinedButton.icon(
                          onPressed: busy
                              ? null
                              : () =>
                                  _addImage(CameraService().takeDocumentPhoto),
                          icon: const Icon(Icons.camera_alt_outlined, size: 18),
                          label: const Text('Chụp ảnh'),
                        ),
                      ],
                    ],
                  ),
                  const SizedBox(height: 6),
                  const Text(
                    'Hỗ trợ JPEG, PNG, WEBP, GIF — tối đa 5 MB/ảnh.',
                    style: TextStyle(fontSize: 11.5, color: AppColors.textMuted),
                  ),
                  if (_selectedImages.isNotEmpty) ...[
                    const SizedBox(height: 12),
                    Wrap(
                      spacing: 10,
                      runSpacing: 10,
                      children: [
                        for (int i = 0; i < _selectedImages.length; i++)
                          Stack(
                            alignment: Alignment.topRight,
                            children: [
                              ClipRRect(
                                borderRadius: BorderRadius.circular(12),
                                child: Image.file(
                                  _selectedImages[i],
                                  width: 112,
                                  height: 112,
                                  fit: BoxFit.cover,
                                ),
                              ),
                              Positioned(
                                top: 4,
                                right: 4,
                                child: Material(
                                  color: Colors.black.withValues(alpha: 0.65),
                                  shape: const CircleBorder(),
                                  child: InkWell(
                                    customBorder: const CircleBorder(),
                                    onTap: busy
                                        ? null
                                        : () => setState(
                                              () => _selectedImages.removeAt(i),
                                            ),
                                    child: const Padding(
                                      padding: EdgeInsets.all(4),
                                      child: Icon(
                                        Icons.close,
                                        size: 16,
                                        color: Colors.white,
                                      ),
                                    ),
                                  ),
                                ),
                              ),
                            ],
                          ),
                      ],
                    ),
                  ],
                  const SizedBox(height: 22),
                  Row(
                    children: [
                      Expanded(
                        child: OutlinedButton(
                          onPressed: busy ? null : () => Navigator.pop(context),
                          child: const Text('Hủy'),
                        ),
                      ),
                      const SizedBox(width: 12),
                      Expanded(
                        flex: 2,
                        child: ElevatedButton.icon(
                          onPressed: busy ? null : _submitPost,
                          icon: busy
                              ? const SizedBox(
                                  width: 16,
                                  height: 16,
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2,
                                    color: Colors.white,
                                  ),
                                )
                              : const Icon(Icons.send_rounded, size: 18),
                          label: Text(busy ? 'Đang đăng...' : 'Đăng bài'),
                        ),
                      ),
                    ],
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
      ),
    );
  }
}

class _TopicTile extends StatelessWidget {
  final _TopicOption option;
  final bool selected;
  final bool enabled;
  final VoidCallback onTap;

  const _TopicTile({
    required this.option,
    required this.selected,
    required this.enabled,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return InkWell(
      onTap: enabled ? onTap : null,
      borderRadius: BorderRadius.circular(14),
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 160),
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 10),
        decoration: BoxDecoration(
          color: selected ? option.softBg : AppColors.snow,
          borderRadius: BorderRadius.circular(14),
          border: Border.all(
            color: selected ? option.color : AppColors.rule,
            width: selected ? 1.6 : 1,
          ),
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(
              option.icon,
              size: 20,
              color: selected ? option.color : AppColors.textSecondary,
            ),
            const SizedBox(height: 4),
            Text(
              option.label,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              textAlign: TextAlign.center,
              style: TextStyle(
                fontSize: 12.5,
                fontWeight: selected ? FontWeight.w700 : FontWeight.w600,
                color: selected ? option.color : AppColors.textPrimary,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
