import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/community_model.dart';
import '../../models/user_model.dart';
import '../../providers/auth_provider.dart';
import '../../providers/community_provider.dart';
import '../../providers/profile_provider.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/auth_prompt_dialog.dart';
import '../../widgets/confirm_dialog.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/filter_dropdown_bar.dart';
import 'create_post_screen.dart';
import 'post_detail_screen.dart';

class CommunityFeedScreen extends StatefulWidget {
  const CommunityFeedScreen({super.key});

  @override
  State<CommunityFeedScreen> createState() => _CommunityFeedScreenState();
}

class _CommunityFeedScreenState extends State<CommunityFeedScreen> {
  String _selectedType = 'ALL';
  bool _mineOnly = false;

  static const List<FilterDropdownOption> _types = [
    FilterDropdownOption('ALL', 'Tất cả'),
    FilterDropdownOption('EXPERIENCE', 'Kinh nghiệm'),
    FilterDropdownOption('TIP', 'Mẹo làm việc'),
    FilterDropdownOption('WARNING', 'Cảnh báo'),
  ];

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadPosts();
    });
  }

  void _loadPosts() {
    context.read<CommunityProvider>().fetchPosts(
          typeFilter: _selectedType,
          mineOnly: _mineOnly,
        );
  }

  String _typeLabel(String? type) {
    switch (type?.toUpperCase()) {
      case 'TIP':
        return 'Mẹo hay';
      case 'WARNING':
        return 'Cảnh báo';
      case 'EXPERIENCE':
        return 'Kinh nghiệm';
      default:
        return 'Chia sẻ';
    }
  }

  Color _typeBg(String? type) {
    switch (type?.toUpperCase()) {
      case 'WARNING':
        return AppColors.urgentLight;
      case 'TIP':
        return AppColors.successLight;
      default:
        return AppColors.sky;
    }
  }

  Color _typeFg(String? type) {
    switch (type?.toUpperCase()) {
      case 'WARNING':
        return AppColors.urgent;
      case 'TIP':
        return AppColors.success;
      default:
        return AppColors.primary;
    }
  }

  void _openCreatePost() {
    AuthProvider? authProvider;
    try {
      authProvider = context.read<AuthProvider>();
    } catch (_) {
      authProvider = null;
    }
    if (authProvider != null && !authProvider.isAuthenticated) {
      showGuestAuthPrompt(context, actionLabel: 'đăng bài viết cộng đồng');
      return;
    }
    Navigator.push(
      context,
      MaterialPageRoute(builder: (_) => const CreatePostScreen()),
    );
  }

  void _openEditPost(CommunityPost post) {
    Navigator.push(
      context,
      MaterialPageRoute(
        builder: (_) => CreatePostScreen(initialPost: post),
      ),
    );
  }

  Future<void> _confirmDeletePost(CommunityPost post) async {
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
  }

  Widget _buildComposerCard(UserAuthDto? currentUser, String? avatarFallbackUrl) {
    final directAvatar = currentUser?.avatarUrl?.trim();
    final avatarUrl = (directAvatar != null && directAvatar.isNotEmpty)
        ? directAvatar
        : avatarFallbackUrl?.trim();
    final rawName = (currentUser?.fullName?.trim().isNotEmpty ?? false)
        ? currentUser!.fullName!.trim()
        : (currentUser?.username.trim().isNotEmpty ?? false)
            ? currentUser!.username.trim()
            : 'B';
    final initial = rawName[0].toUpperCase();

    return Container(
      margin: const EdgeInsets.fromLTRB(16, 12, 16, 8),
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(18),
        border: Border.all(color: AppColors.rule),
        boxShadow: [
          BoxShadow(
            color: AppColors.navy.withValues(alpha: 0.04),
            blurRadius: 12,
            offset: const Offset(0, 4),
          ),
        ],
      ),
      child: Row(
        children: [
          CircleAvatar(
            radius: 20,
            backgroundColor: AppColors.sky,
            child: (avatarUrl != null && avatarUrl.isNotEmpty)
                ? ClipOval(
                    child: CachedNetworkImage(
                      imageUrl: avatarUrl,
                      width: 40,
                      height: 40,
                      fit: BoxFit.cover,
                      errorWidget: (_, _, _) => Text(
                        initial,
                        style: const TextStyle(
                          fontWeight: FontWeight.w800,
                          color: AppColors.primary,
                        ),
                      ),
                    ),
                  )
                : Text(
                    initial,
                    style: const TextStyle(
                      fontWeight: FontWeight.w800,
                      color: AppColors.primary,
                    ),
                  ),
          ),
          const SizedBox(width: 12),
          Expanded(
            child: InkWell(
              key: const Key('community_composer_box'),
              onTap: _openCreatePost,
              borderRadius: BorderRadius.circular(24),
              child: Container(
                padding: const EdgeInsets.symmetric(
                  horizontal: 16,
                  vertical: 11,
                ),
                decoration: BoxDecoration(
                  color: AppColors.snow,
                  borderRadius: BorderRadius.circular(24),
                  border: Border.all(color: AppColors.border),
                ),
                child: const Text(
                  'Bạn đang nghĩ gì?',
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    fontSize: 14,
                    color: AppColors.textSecondary,
                    fontWeight: FontWeight.w500,
                  ),
                ),
              ),
            ),
          ),
          const SizedBox(width: 8),
          IconButton(
            tooltip: 'Đăng bài kèm ảnh',
            onPressed: _openCreatePost,
            icon: const Icon(
              Icons.add_photo_alternate_outlined,
              color: AppColors.primary,
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildScopeTabs() {
    Widget tabBtn({
      required Key key,
      required String label,
      required IconData icon,
      required bool active,
      required VoidCallback onTap,
    }) {
      return Expanded(
        child: InkWell(
          key: key,
          borderRadius: BorderRadius.circular(12),
          onTap: onTap,
          child: AnimatedContainer(
            duration: const Duration(milliseconds: 160),
            padding: const EdgeInsets.symmetric(vertical: 9, horizontal: 10),
            decoration: BoxDecoration(
              color: active ? AppColors.primary : Colors.transparent,
              borderRadius: BorderRadius.circular(12),
            ),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Icon(
                  icon,
                  size: 16,
                  color: active ? Colors.white : AppColors.textSecondary,
                ),
                const SizedBox(width: 6),
                Flexible(
                  child: Text(
                    label,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyle(
                      fontSize: 13,
                      fontWeight: FontWeight.w700,
                      color: active ? Colors.white : AppColors.textSecondary,
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      );
    }

    return Container(
      margin: const EdgeInsets.fromLTRB(16, 4, 16, 8),
      padding: const EdgeInsets.all(4),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(15),
        border: Border.all(color: AppColors.rule),
      ),
      child: Row(
        children: [
          tabBtn(
            key: const Key('community_tab_all'),
            label: 'Bảng tin',
            icon: Icons.public_rounded,
            active: !_mineOnly,
            onTap: () {
              if (!_mineOnly) return;
              setState(() => _mineOnly = false);
              _loadPosts();
            },
          ),
          const SizedBox(width: 4),
          tabBtn(
            key: const Key('community_tab_mine'),
            label: 'Bài của tôi',
            icon: Icons.person_outline_rounded,
            active: _mineOnly,
            onTap: () {
              if (_mineOnly) return;
              setState(() => _mineOnly = true);
              _loadPosts();
            },
          ),
        ],
      ),
    );
  }

  Widget _buildFilterBar(CommunityProvider communityProvider) {
    return FilterDropdownBar(
      leadingText:
          '${_mineOnly ? 'Bài viết của tôi' : 'Bảng tin'} (${communityProvider.posts.length})',
      selectedKey: _selectedType,
      options: _types,
      dropdownKey: const Key('community_type_dropdown'),
      padding: const EdgeInsets.fromLTRB(16, 2, 16, 8),
      onChanged: (next) {
        setState(() => _selectedType = next);
        _loadPosts();
      },
    );
  }

  @override
  Widget build(BuildContext context) {
    final communityProvider = context.watch<CommunityProvider>();
    AuthProvider? authProvider;
    ProfileProvider? profileProvider;
    RecruiterProvider? recruiterProvider;
    try {
      authProvider = context.watch<AuthProvider>();
    } catch (_) {
      authProvider = null;
    }
    try {
      profileProvider = context.watch<ProfileProvider>();
    } catch (_) {
      profileProvider = null;
    }
    try {
      recruiterProvider = context.watch<RecruiterProvider>();
    } catch (_) {
      recruiterProvider = null;
    }

    final user = authProvider?.currentUser;
    final avatarFallback = (user?.isRecruiter ?? false)
        ? recruiterProvider?.profile?.logoUrl
        : profileProvider?.profile?.avatarUrl;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Cộng đồng CampusJob'),
      ),
      body: ResponsiveContainer(
        maxWidth: 880,
        child: Column(
          children: [
            _buildComposerCard(user, avatarFallback),
            if (user != null) _buildScopeTabs(),
            _buildFilterBar(communityProvider),
            Expanded(
              child: RefreshIndicator(
                onRefresh: () async => _loadPosts(),
                child: communityProvider.isLoading
                    ? const Center(child: CircularProgressIndicator())
                    : communityProvider.posts.isEmpty
                        ? EmptyState(
                            icon: Icons.forum_outlined,
                            title: _mineOnly
                                ? 'Bạn chưa có bài viết nào'
                                : 'Chưa có bài viết nào',
                            description: _mineOnly
                                ? 'Các bài viết bạn đăng (kể cả đang chờ duyệt) sẽ hiển thị tại đây.'
                                : 'Hãy là người đầu tiên chia sẻ kinh nghiệm làm việc hoặc tuyển dụng cùng CampusJob!',
                            buttonText: 'Viết bài ngay',
                            onButtonPressed: _openCreatePost,
                          )
                        : ListView.builder(
                            padding: const EdgeInsets.fromLTRB(16, 4, 16, 24),
                            itemCount: communityProvider.posts.length,
                            itemBuilder: (context, index) {
                              final post = communityProvider.posts[index];
                              return _buildPostCard(
                                context,
                                post,
                                communityProvider,
                                user?.id,
                              );
                            },
                          ),
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildPostCard(
    BuildContext context,
    CommunityPost post,
    CommunityProvider provider,
    String? currentUserId,
  ) {
    final roleUpper = post.authorRole?.toUpperCase() ?? '';
    final isRecruiter = roleUpper == 'RECRUITER';
    final isStaff = roleUpper == 'MANAGER' || roleUpper == 'ADMIN';
    final isOwnPost = currentUserId != null &&
        post.authorId.isNotEmpty &&
        currentUserId.toLowerCase() == post.authorId.toLowerCase();
    final displayTitle = post.displayTitle;
    final displayContent = post.displayContent;
    final images = post.displayImages;

    return Card(
      margin: const EdgeInsets.only(bottom: 14),
      child: InkWell(
        onTap: () => Navigator.push(
          context,
          MaterialPageRoute(
            builder: (_) => PostDetailScreen(post: post),
          ),
        ),
        borderRadius: BorderRadius.circular(18),
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  CircleAvatar(
                    radius: 20,
                    backgroundColor:
                        isRecruiter ? AppColors.butter : AppColors.sky,
                    child: Text(
                      post.authorName.isNotEmpty
                          ? post.authorName[0].toUpperCase()
                          : 'C',
                      style: TextStyle(
                        fontWeight: FontWeight.w800,
                        color: isRecruiter ? AppColors.navy : AppColors.primary,
                      ),
                    ),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          children: [
                            Flexible(
                              child: Text(
                                post.authorName,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontWeight: FontWeight.w700,
                                  fontSize: 14.5,
                                  color: AppColors.textPrimary,
                                ),
                              ),
                            ),
                            if (isRecruiter || isStaff) ...[
                              const SizedBox(width: 6),
                              Container(
                                padding: const EdgeInsets.symmetric(
                                    horizontal: 6, vertical: 2),
                                decoration: BoxDecoration(
                                  color: isRecruiter
                                      ? AppColors.navy
                                      : AppColors.sky,
                                  borderRadius: BorderRadius.circular(6),
                                ),
                                child: Text(
                                  isRecruiter ? 'NTD' : 'Quản lý',
                                  style: TextStyle(
                                    color: isRecruiter
                                        ? AppColors.sun
                                        : AppColors.primary,
                                    fontSize: 10,
                                    fontWeight: FontWeight.w800,
                                  ),
                                ),
                              ),
                            ],
                          ],
                        ),
                        Text(
                          DateFormatter.formatDate(post.createdAtUtc),
                          style: const TextStyle(
                            fontSize: 11.5,
                            color: AppColors.textMuted,
                          ),
                        ),
                        if (_mineOnly &&
                            (post.isHidden ||
                                post.moderationStatus == 'PENDING_REVIEW' ||
                                post.moderationStatus == 'FLAGGED' ||
                                post.moderationStatus == 'HIDDEN')) ...[
                          const SizedBox(height: 3),
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 7,
                              vertical: 2,
                            ),
                            decoration: BoxDecoration(
                              color: post.isHidden ||
                                      post.moderationStatus == 'HIDDEN'
                                  ? AppColors.errorLight
                                  : AppColors.butter,
                              borderRadius: BorderRadius.circular(6),
                            ),
                            child: Text(
                              post.isHidden ||
                                      post.moderationStatus == 'HIDDEN'
                                  ? 'Đang ẩn'
                                  : 'Đang chờ duyệt',
                              style: TextStyle(
                                fontSize: 10.5,
                                fontWeight: FontWeight.w700,
                                color: post.isHidden ||
                                        post.moderationStatus == 'HIDDEN'
                                    ? AppColors.error
                                    : AppColors.navy,
                              ),
                            ),
                          ),
                        ],
                      ],
                    ),
                  ),
                  Container(
                    padding:
                        const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
                    decoration: BoxDecoration(
                      color: _typeBg(post.type),
                      borderRadius: BorderRadius.circular(8),
                    ),
                    child: Text(
                      _typeLabel(post.type),
                      style: TextStyle(
                        fontSize: 11,
                        fontWeight: FontWeight.w700,
                        color: _typeFg(post.type),
                      ),
                    ),
                  ),
                  if (isOwnPost) ...[
                    const SizedBox(width: 2),
                    PopupMenuButton<String>(
                      key: Key('post_card_menu_${post.id}'),
                      tooltip: 'Tùy chọn bài viết',
                      padding: EdgeInsets.zero,
                      constraints:
                          const BoxConstraints(minWidth: 32, minHeight: 32),
                      icon: const Icon(
                        Icons.more_vert_rounded,
                        size: 20,
                        color: AppColors.textSecondary,
                      ),
                      onSelected: (value) {
                        if (value == 'edit') {
                          _openEditPost(post);
                        } else if (value == 'delete') {
                          _confirmDeletePost(post);
                        }
                      },
                      itemBuilder: (_) => [
                        PopupMenuItem<String>(
                          key: Key('post_card_edit_${post.id}'),
                          value: 'edit',
                          child: const Row(
                            children: [
                              Icon(Icons.edit_outlined,
                                  size: 18, color: AppColors.primary),
                              SizedBox(width: 8),
                              Flexible(
                                child: Text(
                                  'Chỉnh sửa',
                                  overflow: TextOverflow.ellipsis,
                                ),
                              ),
                            ],
                          ),
                        ),
                        PopupMenuItem<String>(
                          key: Key('post_card_delete_${post.id}'),
                          value: 'delete',
                          child: const Row(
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
                    ),
                  ],
                ],
              ),
              const SizedBox(height: 12),
              if (displayTitle != null && displayTitle.isNotEmpty) ...[
                Text(
                  displayTitle,
                  style: const TextStyle(
                    fontSize: 15.5,
                    fontWeight: FontWeight.w800,
                    color: AppColors.textPrimary,
                  ),
                ),
                const SizedBox(height: 6),
              ],
              if (displayContent.isNotEmpty)
                Text(
                  displayContent,
                  style: const TextStyle(
                    fontSize: 14,
                    height: 1.48,
                    color: AppColors.textPrimary,
                  ),
                ),
              if (images.isNotEmpty) ...[
                const SizedBox(height: 12),
                ClipRRect(
                  borderRadius: BorderRadius.circular(12),
                  child: CachedNetworkImage(
                    imageUrl: images.first,
                    height: 200,
                    width: double.infinity,
                    fit: BoxFit.cover,
                    errorWidget: (_, _, _) => const SizedBox.shrink(),
                  ),
                ),
              ],
              const Divider(height: 22),
              Row(
                children: [
                  InkWell(
                    onTap: () {
                      AuthProvider? authProvider;
                      try {
                        authProvider = context.read<AuthProvider>();
                      } catch (_) {
                        authProvider = null;
                      }
                      if (authProvider != null &&
                          !authProvider.isAuthenticated) {
                        showGuestAuthPrompt(context,
                            actionLabel: 'thích bài viết này');
                        return;
                      }
                      provider.toggleLikePost(post);
                    },
                    borderRadius: BorderRadius.circular(8),
                    child: Padding(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 4),
                      child: Row(
                        children: [
                          Icon(
                            post.isLiked
                                ? Icons.favorite_rounded
                                : Icons.favorite_border_rounded,
                            size: 19,
                            color: post.isLiked
                                ? AppColors.error
                                : AppColors.textSecondary,
                          ),
                          const SizedBox(width: 6),
                          Text(
                            '${post.likesCount} Thích',
                            style: TextStyle(
                              fontSize: 13,
                              fontWeight: FontWeight.w600,
                              color: post.isLiked
                                  ? AppColors.error
                                  : AppColors.textSecondary,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                  const SizedBox(width: 16),
                  Row(
                    children: [
                      const Icon(Icons.chat_bubble_outline_rounded,
                          size: 18, color: AppColors.textSecondary),
                      const SizedBox(width: 6),
                      Text(
                        '${post.commentsCount} Bình luận',
                        style: const TextStyle(
                          fontSize: 13,
                          fontWeight: FontWeight.w600,
                          color: AppColors.textSecondary,
                        ),
                      ),
                    ],
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}
