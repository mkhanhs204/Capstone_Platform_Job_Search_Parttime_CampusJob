import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/services/camera_service.dart';
import '../../core/storage/secure_storage.dart';
import '../../providers/application_provider.dart';
import '../../providers/auth_provider.dart';
import '../../providers/community_provider.dart';
import '../../providers/job_provider.dart';
import '../../providers/notification_provider.dart';
import '../../providers/profile_provider.dart';
import '../../providers/recruiter_provider.dart';
import '../../providers/schedule_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../applications/my_applications_screen.dart';
import '../community/community_feed_screen.dart';
import '../jobs/saved_jobs_screen.dart';
import '../notifications/notifications_screen.dart';
import '../schedule/preferences_screen.dart';
import 'change_password_screen.dart';
import 'edit_account_screen.dart';
import 'profile_workspace_screen.dart';

class ProfileScreen extends StatefulWidget {
  const ProfileScreen({super.key});

  @override
  State<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends State<ProfileScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final user = context.read<AuthProvider>().currentUser;
      if (user != null && user.isJobSeeker) {
        context.read<ProfileProvider>().fetchProfile();
      }
      context.read<NotificationProvider>().fetchNotifications();
    });
  }

  void _pickAvatar() async {
    final file = await CameraService().pickFromGallery();
    if (file != null && mounted) {
      final ok = await context.read<ProfileProvider>().uploadAvatar(file);
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text(
              ok
                  ? 'Đã cập nhật ảnh đại diện thành công!'
                  : (context.read<ProfileProvider>().errorMessage ??
                      'Không thể tải lên ảnh đại diện.'),
            ),
            backgroundColor: ok ? AppColors.success : AppColors.error,
          ),
        );
      }
    }
  }

  void _showServerSettingsDialog() async {
    final storage = SecureStorage();
    final savedUrl = await storage.getBaseUrl();
    final urlController = TextEditingController(
      text: savedUrl ?? ApiClient().dio.options.baseUrl,
    );

    if (!mounted) return;
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Cấu hình máy chủ API'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Mặc định Windows: http://localhost:5042/api\n'
              'Mặc định Android Emulator: http://10.0.2.2:5042/api',
              style: TextStyle(fontSize: 12, color: AppColors.textSecondary),
            ),
            const SizedBox(height: 12),
            TextField(
              controller: urlController,
              decoration: const InputDecoration(
                labelText: 'Base URL',
                hintText: 'http://localhost:5042/api',
              ),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () {
              final url = urlController.text.trim();
              if (url.isNotEmpty) {
                ApiClient().updateBaseUrl(url);
                Navigator.pop(ctx);
                ScaffoldMessenger.of(context).showSnackBar(
                  SnackBar(
                    content: Text('Đã cập nhật API URL: $url'),
                    backgroundColor: AppColors.success,
                  ),
                );
              }
            },
            child: const Text('Áp dụng'),
          ),
        ],
      ),
    );
  }

  void _logout() {
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Đăng xuất tài khoản'),
        content:
            const Text('Bạn có chắc chắn muốn đăng xuất khỏi CampusJob?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
            onPressed: () async {
              Navigator.pop(ctx);
              context.read<JobProvider>().clearState();
              context.read<ApplicationProvider>().clearState();
              context.read<ScheduleProvider>().clearState();
              context.read<ProfileProvider>().clearState();
              context.read<RecruiterProvider>().clearState();
              context.read<CommunityProvider>().clearState();
              context.read<NotificationProvider>().clearState();
              await context.read<AuthProvider>().logout();
            },
            child: const Text('Đăng xuất'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final auth = context.watch<AuthProvider>();
    final profileProvider = context.watch<ProfileProvider>();
    final notifProvider = context.watch<NotificationProvider>();

    final user = auth.currentUser;
    final profile = profileProvider.profile;
    final displayName = (profile?.displayName?.isNotEmpty == true)
        ? profile!.displayName!
        : (user?.fullName?.isNotEmpty == true ? user!.fullName! : 'Sinh viên');
    final avatarUrl = profile?.avatarUrl ?? user?.avatarUrl;
    final isPublic = profile?.profileVisibility.toUpperCase() == 'PUBLIC';

    return Scaffold(
      appBar: AppBar(
        title: const Text('Hồ sơ & Tài khoản Sinh viên'),
        actions: [
          IconButton(
            icon: const Icon(Icons.settings_outlined),
            tooltip: 'Cấu hình API Server',
            onPressed: _showServerSettingsDialog,
          ),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: () async {
          if (user?.isJobSeeker ?? false) {
            await profileProvider.fetchProfile();
          }
          await notifProvider.fetchNotifications();
        },
        child: SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(16),
          child: ResponsiveContainer(
            maxWidth: 860,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                // Header card
                Container(
                  padding: const EdgeInsets.all(20),
                  decoration: BoxDecoration(
                    gradient: const LinearGradient(
                      colors: [AppColors.navy, AppColors.primary],
                      begin: Alignment.topLeft,
                      end: Alignment.bottomRight,
                    ),
                    borderRadius: BorderRadius.circular(22),
                  ),
                  child: Column(
                    children: [
                      Row(
                        children: [
                          GestureDetector(
                            onTap: _pickAvatar,
                            child: Stack(
                              alignment: Alignment.bottomRight,
                              children: [
                                CircleAvatar(
                                  radius: 38,
                                  backgroundColor: Colors.white,
                                  child: avatarUrl != null &&
                                          avatarUrl.isNotEmpty
                                      ? ClipOval(
                                          child: CachedNetworkImage(
                                            imageUrl: avatarUrl,
                                            width: 72,
                                            height: 72,
                                            fit: BoxFit.cover,
                                          ),
                                        )
                                      : Text(
                                          displayName.isNotEmpty
                                              ? displayName[0].toUpperCase()
                                              : 'S',
                                          style: const TextStyle(
                                            fontSize: 28,
                                            fontWeight: FontWeight.w800,
                                            color: AppColors.primary,
                                          ),
                                        ),
                                ),
                                Container(
                                  padding: const EdgeInsets.all(5),
                                  decoration: const BoxDecoration(
                                    color: AppColors.sun,
                                    shape: BoxShape.circle,
                                  ),
                                  child: const Icon(Icons.camera_alt_rounded,
                                      size: 14, color: AppColors.navy),
                                ),
                              ],
                            ),
                          ),
                          const SizedBox(width: 16),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Container(
                                  padding: const EdgeInsets.symmetric(
                                      horizontal: 8, vertical: 3),
                                  decoration: BoxDecoration(
                                    color: Colors.white.withValues(alpha: 0.16),
                                    borderRadius: BorderRadius.circular(8),
                                  ),
                                  child: const Text(
                                    'SINH VIÊN TÌM VIỆC',
                                    style: TextStyle(
                                      fontSize: 10,
                                      fontWeight: FontWeight.w800,
                                      color: AppColors.sun,
                                    ),
                                  ),
                                ),
                                const SizedBox(height: 6),
                                Text(
                                  displayName,
                                  style: const TextStyle(
                                    fontSize: 19,
                                    fontWeight: FontWeight.w800,
                                    color: Colors.white,
                                  ),
                                ),
                                const SizedBox(height: 3),
                                Text(
                                  user?.email ?? '',
                                  style: const TextStyle(
                                      color: Colors.white70, fontSize: 13),
                                ),
                                if (profile?.address != null &&
                                    profile!.address!.isNotEmpty) ...[
                                  const SizedBox(height: 4),
                                  Row(
                                    children: [
                                      const Icon(Icons.location_on_outlined,
                                          size: 14, color: Colors.white70),
                                      const SizedBox(width: 4),
                                      Expanded(
                                        child: Text(
                                          profile.address!,
                                          maxLines: 1,
                                          overflow: TextOverflow.ellipsis,
                                          style: const TextStyle(
                                            color: Colors.white70,
                                            fontSize: 12,
                                          ),
                                        ),
                                      ),
                                    ],
                                  ),
                                ],
                              ],
                            ),
                          ),
                        ],
                      ),
                    ],
                  ),
                ),

                const SizedBox(height: 16),

                // Visibility switch
                if (profile != null)
                  Card(
                    child: SwitchListTile(
                      secondary: Icon(
                        isPublic
                            ? Icons.visibility_rounded
                            : Icons.visibility_off_rounded,
                        color: isPublic ? AppColors.success : AppColors.textMuted,
                      ),
                      title: const Text(
                        'Công khai hồ sơ cho Nhà tuyển dụng',
                        style: TextStyle(fontWeight: FontWeight.w700),
                      ),
                      subtitle: Text(
                        isPublic
                            ? 'Nhà tuyển dụng có thể tìm và xem hồ sơ năng lực của bạn'
                            : 'Hồ sơ đang ẩn, chỉ hiện khi bạn chủ động ứng tuyển',
                        style: const TextStyle(fontSize: 12.5),
                      ),
                      value: isPublic,
                      onChanged: profileProvider.isLoading
                          ? null
                          : (val) =>
                              profileProvider.toggleProfileVisibility(val),
                    ),
                  ),

                if (profile != null &&
                    (profile.skills.isNotEmpty ||
                        (profile.selfIntroduction?.isNotEmpty ?? false))) ...[
                  const SizedBox(height: 12),
                  Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'Giới thiệu & Kỹ năng',
                            style: TextStyle(
                              fontSize: 15,
                              fontWeight: FontWeight.w800,
                            ),
                          ),
                          if (profile.selfIntroduction != null &&
                              profile.selfIntroduction!.isNotEmpty) ...[
                            const SizedBox(height: 8),
                            Text(
                              profile.selfIntroduction!,
                              style: const TextStyle(
                                  fontSize: 13.5, height: 1.45),
                            ),
                          ],
                          if (profile.skills.isNotEmpty) ...[
                            const SizedBox(height: 10),
                            Wrap(
                              spacing: 6,
                              runSpacing: 6,
                              children: profile.skills
                                  .map(
                                    (s) => Chip(
                                      backgroundColor: AppColors.sky,
                                      label: Text(
                                        s.name,
                                        style: const TextStyle(
                                          fontSize: 12,
                                          fontWeight: FontWeight.w600,
                                          color: AppColors.primaryDark,
                                        ),
                                      ),
                                    ),
                                  )
                                  .toList(),
                            ),
                          ],
                        ],
                      ),
                    ),
                  ),
                ],

                const SizedBox(height: 16),

                Card(
                  child: Column(
                    children: [
                      ListTile(
                        leading: const Icon(Icons.work_history_outlined,
                            color: AppColors.primary),
                        title: const Text('Ca làm & Đơn ứng tuyển'),
                        subtitle: const Text(
                          'Theo dõi ứng tuyển, Offer & check-in QR',
                          style: TextStyle(fontSize: 12),
                        ),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const MyApplicationsScreen()),
                        ),
                      ),
                      const Divider(height: 1),
                      ListTile(
                        leading: const Icon(Icons.forum_outlined,
                            color: AppColors.primary),
                        title: const Text('Cộng đồng sinh viên'),
                        subtitle: const Text(
                          'Chia sẻ kinh nghiệm & đánh giá ca làm',
                          style: TextStyle(fontSize: 12),
                        ),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const CommunityFeedScreen()),
                        ),
                      ),
                      const Divider(height: 1),
                      ListTile(
                        leading: const Icon(Icons.badge_outlined,
                            color: AppColors.primary),
                        title: const Text('Hồ sơ năng lực (CV, Kỹ năng, Kinh nghiệm)'),
                        subtitle: Text(
                          profile == null
                              ? 'Quản lý CV PDF, kỹ năng & kinh nghiệm'
                              : '${profile.skills.length} kỹ năng · ${profile.workExperiences.length} kinh nghiệm · ${profile.currentCv != null ? "Đã có CV" : "Chưa có CV"}',
                          style: const TextStyle(fontSize: 12),
                        ),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const ProfileWorkspaceScreen()),
                        ),
                      ),
                      const Divider(height: 1),
                      ListTile(
                        leading: const Icon(Icons.edit_note_rounded,
                            color: AppColors.primary),
                        title: const Text('Thông tin cá nhân & Địa chỉ GPS'),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const EditAccountScreen()),
                        ),
                      ),
                      const Divider(height: 1),
                      ListTile(
                        leading: const Icon(Icons.tune_rounded,
                            color: AppColors.primary),
                        title: const Text('Tiêu chí tìm việc & Trọng số AI'),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const PreferencesScreen()),
                        ),
                      ),
                      const Divider(height: 1),
                      ListTile(
                        leading: const Icon(Icons.bookmark_outline_rounded,
                            color: AppColors.primary),
                        title: const Text('Việc làm đã lưu'),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const SavedJobsScreen()),
                        ),
                      ),
                      const Divider(height: 1),
                      ListTile(
                        leading: const Icon(Icons.notifications_outlined,
                            color: AppColors.primary),
                        title: const Text('Thông báo hệ thống'),
                        trailing: notifProvider.unreadCount > 0
                            ? CircleAvatar(
                                radius: 11,
                                backgroundColor: AppColors.error,
                                child: Text(
                                  '${notifProvider.unreadCount}',
                                  style: const TextStyle(
                                      fontSize: 11, color: Colors.white),
                                ),
                              )
                            : const Icon(Icons.chevron_right),
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const NotificationsScreen()),
                        ),
                      ),
                      const Divider(height: 1),
                      ListTile(
                        leading: const Icon(Icons.lock_reset_rounded,
                            color: AppColors.primary),
                        title: const Text('Đổi mật khẩu'),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const ChangePasswordScreen()),
                        ),
                      ),
                    ],
                  ),
                ),

                const SizedBox(height: 20),
                OutlinedButton.icon(
                  onPressed: _logout,
                  style: OutlinedButton.styleFrom(
                    foregroundColor: AppColors.error,
                    side: const BorderSide(color: AppColors.error),
                    padding: const EdgeInsets.symmetric(vertical: 14),
                  ),
                  icon: const Icon(Icons.logout_rounded),
                  label: const Text('Đăng xuất'),
                ),
                const SizedBox(height: 20),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
