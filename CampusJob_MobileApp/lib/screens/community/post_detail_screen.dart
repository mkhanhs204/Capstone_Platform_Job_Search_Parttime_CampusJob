import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/community_model.dart';
import '../../providers/auth_provider.dart';
import '../../providers/community_provider.dart';
import '../../widgets/auth_prompt_dialog.dart';
import '../../widgets/confirm_dialog.dart';
import '../../widgets/report_dialog.dart';
import 'create_post_screen.dart';

class PostDetailScreen extends StatefulWidget {
  final CommunityPost post;

  const PostDetailScreen({super.key, required this.post});

  @override
  State<PostDetailScreen> createState() => _PostDetailScreenState();
}

class _PostDetailScreenState extends State<PostDetailScreen> {
  static const List<String> _quickEmojis = [
    '👍',
    '❤️',
    '😄',
    '🎉',
    '🔥',
    '👏',
    '🥰',
    '🤔',
  ];
  final _commentController = TextEditingController();
  bool _showEmojiPicker = false;
  late CommunityPost _post;

  void _appendEmoji(String emoji) {
    final current = _commentController.text;
    if (current.length + emoji.length > 200) return;
    _commentController.text = '$current$emoji';
    _commentController.selection = TextSelection.fromPosition(
      TextPosition(offset: _commentController.text.length),
    );
  }

  @override
  void initState() {
    super.initState();
    _post = widget.post;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<CommunityProvider>().fetchComments(_post.id);
    });
  }

  @override
  void dispose() {
    _commentController.dispose();
    super.dispose();
  }

  void _sendComment() async {
    AuthProvider? authProvider;
    try {
      authProvider = context.read<AuthProvider>();
    } catch (_) {
      authProvider = null;
    }
    if (authProvider != null && !authProvider.isAuthenticated) {
      showGuestAuthPrompt(context, actionLabel: 'gửi bình luận');
      return;
    }
    final text = _commentController.text.trim();
    if (text.isEmpty) return;

    final provider = context.read<CommunityProvider>();
    _commentController.clear();
    await provider.addComment(
      postId: widget.post.id,
      content: text,
    );
  }

  Future<void> _editComment(CommunityComment comment) async {
    final updatedText = await showDialog<String>(
      context: context,
      builder: (_) => _EditCommentDialog(initialText: comment.content),
    );

    if (updatedText == null || updatedText == comment.content.trim() || !mounted) {
      return;
    }

    final provider = context.read<CommunityProvider>();
    final ok = await provider.updateComment(
      postId: widget.post.id,
      commentId: comment.id,
      content: updatedText,
    );
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? 'Đã cập nhật bình luận.'
              : (provider.errorMessage ?? 'Không thể cập nhật bình luận.'),
        ),
        backgroundColor: ok ? AppColors.success : AppColors.error,
      ),
    );
  }

  Future<void> _deleteComment(CommunityComment comment) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Xóa bình luận?'),
        content: const Text('Bạn có chắc chắn muốn xóa bình luận này?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('Hủy'),
          ),
          TextButton(
            onPressed: () => Navigator.pop(ctx, true),
            style: TextButton.styleFrom(foregroundColor: AppColors.error),
            child: const Text('Xóa'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;

    final provider = context.read<CommunityProvider>();
    final ok = await provider.deleteComment(
      postId: widget.post.id,
      commentId: comment.id,
    );
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? 'Đã xóa bình luận.'
              : (provider.errorMessage ?? 'Không thể xóa bình luận.'),
        ),
        backgroundColor: ok ? AppColors.success : AppColors.error,
      ),
    );
  }

  CommunityPost _resolveCurrentPost(CommunityProvider provider) {
    for (final p in provider.posts) {
      if (p.id == _post.id) {
        _post = p;
        return p;
      }
    }
    final lastUpdated = provider.lastUpdatedPost;
    if (lastUpdated != null && lastUpdated.id == _post.id) {
      _post = lastUpdated;
      return lastUpdated;
    }
    return _post;
  }

  Future<void> _editPost(CommunityPost post) async {
    final updated = await Navigator.push<bool>(
      context,
      MaterialPageRoute(
        builder: (_) => CreatePostScreen(initialPost: post),
      ),
    );
    if (updated == true && mounted) {
      final provider = context.read<CommunityProvider>();
      setState(() {
        _post = _resolveCurrentPost(provider);
      });
    }
  }

  Future<void> _deletePost(CommunityPost post) async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Xóa bài viết?',
      message:
          'Bạn có chắc chắn muốn xóa bài viết này? Hành động này không thể hoàn tác.',
      confirmLabel: 'Xóa bài viết',
      cancelLabel: 'Hủy',
      isDanger: true,
    );
    if (!confirmed || !mounted) return;

    final provider = context.read<CommunityProvider>();
    final ok = await provider.deletePost(post.id);
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? 'Đã xóa bài viết.'
              : (provider.errorMessage ?? 'Không thể xóa bài viết.'),
        ),
        backgroundColor: ok ? AppColors.success : AppColors.error,
      ),
    );
    if (ok) {
      Navigator.pop(context, true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final provider = context.watch<CommunityProvider>();
    final post = _resolveCurrentPost(provider);
    AuthProvider? authProvider;
    try {
      authProvider = context.watch<AuthProvider>();
    } catch (_) {
      authProvider = null;
    }
    final currentUserId = authProvider?.currentUser?.id;

    final isOwnPost = currentUserId != null &&
        post.authorId.isNotEmpty &&
        currentUserId.toLowerCase() == post.authorId.toLowerCase();

    void handleReport({
      required String targetType,
      required String targetId,
      required String targetLabel,
      required String actionLabel,
    }) {
      if (authProvider != null && !authProvider.isAuthenticated) {
        showGuestAuthPrompt(context, actionLabel: actionLabel);
        return;
      }
      showReportDialog(
        context,
        targetType: targetType,
        targetId: targetId,
        targetLabel: targetLabel,
      );
    }

    return Scaffold(
      appBar: AppBar(
        title: const Text('Chi tiết bài viết'),
        actions: [
          if (isOwnPost)
            PopupMenuButton<String>(
              key: const Key('post_detail_owner_menu'),
              tooltip: 'Tùy chọn bài viết',
              onSelected: (value) {
                if (value == 'edit') {
                  _editPost(post);
                } else if (value == 'delete') {
                  _deletePost(post);
                }
              },
              itemBuilder: (_) => const [
                PopupMenuItem<String>(
                  key: Key('post_detail_edit_action'),
                  value: 'edit',
                  child: Row(
                    children: [
                      Icon(Icons.edit_outlined,
                          size: 18, color: AppColors.primary),
                      SizedBox(width: 8),
                      Flexible(
                        child: Text(
                          'Chỉnh sửa bài viết',
                          overflow: TextOverflow.ellipsis,
                        ),
                      ),
                    ],
                  ),
                ),
                PopupMenuItem<String>(
                  key: Key('post_detail_delete_action'),
                  value: 'delete',
                  child: Row(
                    children: [
                      Icon(Icons.delete_outline_rounded,
                          size: 18, color: AppColors.error),
                      SizedBox(width: 8),
                      Flexible(
                        child: Text(
                          'Xóa bài viết',
                          overflow: TextOverflow.ellipsis,
                          style: TextStyle(color: AppColors.error),
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            )
          else
            TextButton.icon(
              onPressed: () => handleReport(
                targetType: 'POST',
                targetId: '${post.id}',
                targetLabel:
                    post.displayTitle ?? 'Bài viết cộng đồng #${post.id}',
                actionLabel: 'báo cáo bài đăng',
              ),
              icon: const Icon(
                CupertinoIcons.flag,
                size: 16,
                color: AppColors.error,
              ),
              label: const Text(
                'Báo cáo bài đăng',
                style: TextStyle(
                  fontSize: 13,
                  fontWeight: FontWeight.w600,
                  color: AppColors.error,
                ),
              ),
            ),
        ],
      ),
      body: Column(
        children: [
          Expanded(
            child: SingleChildScrollView(
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  // Tác giả
                  Row(
                    children: [
                      CircleAvatar(
                        radius: 20,
                        backgroundColor: AppColors.primaryContainer,
                        child: Text(
                          post.authorName.isNotEmpty
                              ? post.authorName[0].toUpperCase()
                              : 'S',
                          style: const TextStyle(
                            fontWeight: FontWeight.w700,
                            color: AppColors.primaryDark,
                          ),
                        ),
                      ),
                      const SizedBox(width: 12),
                      Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            post.authorName,
                            style: const TextStyle(
                              fontSize: 15,
                              fontWeight: FontWeight.w700,
                              color: AppColors.textPrimary,
                            ),
                          ),
                          Text(
                            DateFormatter.formatDate(post.createdAtUtc),
                            style: const TextStyle(
                              fontSize: 12,
                              color: AppColors.textMuted,
                            ),
                          ),
                        ],
                      ),
                    ],
                  ),
                  const SizedBox(height: 12),

                  if (post.displayTitle != null &&
                      post.displayTitle!.isNotEmpty) ...[
                    Text(
                      post.displayTitle!,
                      style: const TextStyle(
                        fontSize: 17,
                        fontWeight: FontWeight.w800,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    const SizedBox(height: 6),
                  ],

                  if (post.displayContent.isNotEmpty)
                    Text(
                      post.displayContent,
                      style: const TextStyle(
                        fontSize: 15,
                        color: AppColors.textSecondary,
                        height: 1.5,
                      ),
                    ),

                  for (final imgUrl in post.displayImages) ...[
                    const SizedBox(height: 14),
                    ClipRRect(
                      borderRadius: BorderRadius.circular(12),
                      child: CachedNetworkImage(
                        imageUrl: imgUrl,
                        fit: BoxFit.cover,
                        errorWidget: (_, _, _) => const SizedBox.shrink(),
                      ),
                    ),
                  ],
                  const SizedBox(height: 16),
                  const Divider(),

                  // Bình luận
                  Text(
                    'Bình luận (${provider.comments.length})',
                    style: const TextStyle(
                      fontSize: 16,
                      fontWeight: FontWeight.w700,
                      color: AppColors.textPrimary,
                    ),
                  ),
                  const SizedBox(height: 12),

                  if (provider.isLoadingComments)
                    const Center(child: CircularProgressIndicator())
                  else if (provider.comments.isEmpty)
                    const Padding(
                      padding: EdgeInsets.symmetric(vertical: 24),
                      child: Center(
                        child: Text(
                          'Chưa có bình luận nào. Hãy là người đầu tiên bình luận!',
                          style: TextStyle(color: AppColors.textMuted),
                        ),
                      ),
                    )
                  else
                    ListView.builder(
                      shrinkWrap: true,
                      physics: const NeverScrollableScrollPhysics(),
                      itemCount: provider.comments.length,
                      itemBuilder: (context, index) {
                        final c = provider.comments[index];
                        final isOwnComment = currentUserId != null &&
                            c.authorId.isNotEmpty &&
                            currentUserId.toLowerCase() ==
                                c.authorId.toLowerCase();
                        return Padding(
                          padding: const EdgeInsets.only(bottom: 12),
                          child: Row(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              CircleAvatar(
                                radius: 14,
                                backgroundColor: AppColors.secondaryContainer,
                                child: Text(
                                  c.authorName.isNotEmpty
                                      ? c.authorName[0].toUpperCase()
                                      : 'S',
                                  style: const TextStyle(
                                    fontSize: 11,
                                    fontWeight: FontWeight.w700,
                                    color: AppColors.secondary,
                                  ),
                                ),
                              ),
                              const SizedBox(width: 8),
                              Expanded(
                                child: Container(
                                  padding: const EdgeInsets.all(10),
                                  decoration: BoxDecoration(
                                    color: Colors.grey.shade100,
                                    borderRadius: BorderRadius.circular(10),
                                  ),
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      Text(
                                        c.authorName,
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w700,
                                          fontSize: 12,
                                        ),
                                      ),
                                      const SizedBox(height: 2),
                                      if (c.displayContent.isNotEmpty)
                                        Text(
                                          c.displayContent,
                                          style: const TextStyle(
                                              fontSize: 13, height: 1.3),
                                        ),
                                      for (final cImg in c.displayImages) ...[
                                        const SizedBox(height: 8),
                                        ClipRRect(
                                          borderRadius:
                                              BorderRadius.circular(8),
                                          child: CachedNetworkImage(
                                            imageUrl: cImg,
                                            height: 140,
                                            fit: BoxFit.cover,
                                            errorWidget: (_, _, _) =>
                                                const SizedBox.shrink(),
                                          ),
                                        ),
                                      ],
                                      if (isOwnComment) ...[
                                        const SizedBox(height: 6),
                                        Row(
                                          mainAxisSize: MainAxisSize.min,
                                          children: [
                                            InkWell(
                                              key: Key('edit_comment_${c.id}'),
                                              onTap: () => _editComment(c),
                                              child: const Padding(
                                                padding: EdgeInsets.symmetric(
                                                    vertical: 2, horizontal: 2),
                                                child: Row(
                                                  mainAxisSize:
                                                      MainAxisSize.min,
                                                  children: [
                                                    Icon(
                                                      Icons.edit_outlined,
                                                      size: 13.5,
                                                      color: AppColors.primary,
                                                    ),
                                                    SizedBox(width: 4),
                                                    Text(
                                                      'Chỉnh sửa',
                                                      style: TextStyle(
                                                        fontSize: 12,
                                                        fontWeight:
                                                            FontWeight.w600,
                                                        color:
                                                            AppColors.primary,
                                                      ),
                                                    ),
                                                  ],
                                                ),
                                              ),
                                            ),
                                            const SizedBox(width: 14),
                                            InkWell(
                                              key: Key('delete_comment_${c.id}'),
                                              onTap: () => _deleteComment(c),
                                              child: const Padding(
                                                padding: EdgeInsets.symmetric(
                                                    vertical: 2, horizontal: 2),
                                                child: Row(
                                                  mainAxisSize:
                                                      MainAxisSize.min,
                                                  children: [
                                                    Icon(
                                                      Icons
                                                          .delete_outline_rounded,
                                                      size: 14,
                                                      color: AppColors.error,
                                                    ),
                                                    SizedBox(width: 3),
                                                    Text(
                                                      'Xóa',
                                                      style: TextStyle(
                                                        fontSize: 12,
                                                        fontWeight:
                                                            FontWeight.w600,
                                                        color: AppColors.error,
                                                      ),
                                                    ),
                                                  ],
                                                ),
                                              ),
                                            ),
                                          ],
                                        ),
                                      ] else ...[
                                        const SizedBox(height: 6),
                                        InkWell(
                                          onTap: () => handleReport(
                                            targetType: 'COMMENT',
                                            targetId: '${c.id}',
                                            targetLabel:
                                                'Bình luận của ${c.authorName}',
                                            actionLabel: 'báo cáo bình luận',
                                          ),
                                          child: const Padding(
                                            padding: EdgeInsets.symmetric(
                                                horizontal: 4, vertical: 2),
                                            child: Row(
                                              mainAxisSize: MainAxisSize.min,
                                              children: [
                                                Icon(
                                                  CupertinoIcons.flag,
                                                  size: 12,
                                                  color: AppColors.textMuted,
                                                ),
                                                SizedBox(width: 4),
                                                Text(
                                                  'Báo cáo bình luận',
                                                  style: TextStyle(
                                                    fontSize: 11.5,
                                                    fontWeight: FontWeight.w600,
                                                    color: AppColors.textMuted,
                                                  ),
                                                ),
                                              ],
                                            ),
                                          ),
                                        ),
                                      ],
                                    ],
                                  ),
                                ),
                              ),
                            ],
                          ),
                        );
                      },
                    ),
                ],
              ),
            ),
          ),

          // Ô nhập bình luận
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
            decoration: const BoxDecoration(
              color: Colors.white,
              border: Border(top: BorderSide(color: AppColors.border)),
            ),
            child: SafeArea(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  if (_showEmojiPicker)
                    Container(
                      margin: const EdgeInsets.only(bottom: 8),
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 4),
                      decoration: BoxDecoration(
                        color: AppColors.snow,
                        borderRadius: BorderRadius.circular(12),
                        border: Border.all(color: AppColors.rule),
                      ),
                      child: SingleChildScrollView(
                        scrollDirection: Axis.horizontal,
                        child: Row(
                          children: _quickEmojis
                              .map(
                                (em) => InkWell(
                                  borderRadius: BorderRadius.circular(8),
                                  onTap: () => _appendEmoji(em),
                                  child: Padding(
                                    padding: const EdgeInsets.symmetric(
                                        horizontal: 8, vertical: 4),
                                    child: Text(
                                      em,
                                      style: const TextStyle(fontSize: 18),
                                    ),
                                  ),
                                ),
                              )
                              .toList(),
                        ),
                      ),
                    ),
                  Row(
                    children: [
                      Expanded(
                        child: TextField(
                          controller: _commentController,
                          decoration: InputDecoration(
                            hintText: 'Viết bình luận...',
                            contentPadding: const EdgeInsets.symmetric(
                                horizontal: 14, vertical: 10),
                            suffixIcon: IconButton(
                              tooltip: 'Chèn biểu tượng cảm xúc',
                              icon: Icon(
                                _showEmojiPicker
                                    ? Icons.keyboard_alt_outlined
                                    : Icons.sentiment_satisfied_alt_outlined,
                                color: _showEmojiPicker
                                    ? AppColors.primary
                                    : AppColors.textSecondary,
                              ),
                              onPressed: () => setState(
                                () => _showEmojiPicker = !_showEmojiPicker,
                              ),
                            ),
                          ),
                          onSubmitted: (_) => _sendComment(),
                        ),
                      ),
                      const SizedBox(width: 8),
                      IconButton(
                        tooltip: 'Gửi bình luận',
                        onPressed: () {
                          if (_showEmojiPicker) {
                            setState(() => _showEmojiPicker = false);
                          }
                          _sendComment();
                        },
                        icon: const Icon(Icons.send_rounded,
                            color: AppColors.primary),
                      ),
                    ],
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _EditCommentDialog extends StatefulWidget {
  final String initialText;

  const _EditCommentDialog({required this.initialText});

  @override
  State<_EditCommentDialog> createState() => _EditCommentDialogState();
}

class _EditCommentDialogState extends State<_EditCommentDialog> {
  late final TextEditingController _controller;

  @override
  void initState() {
    super.initState();
    _controller = TextEditingController(text: widget.initialText);
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: const Text('Chỉnh sửa bình luận'),
      content: TextField(
        controller: _controller,
        autofocus: true,
        maxLength: 200,
        maxLines: 3,
        decoration: const InputDecoration(
          hintText: 'Nhập nội dung bình luận...',
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.pop(context),
          child: const Text('Hủy'),
        ),
        ElevatedButton(
          onPressed: () {
            final text = _controller.text.trim();
            if (text.isEmpty) return;
            Navigator.pop(context, text);
          },
          child: const Text('Lưu'),
        ),
      ],
    );
  }
}
