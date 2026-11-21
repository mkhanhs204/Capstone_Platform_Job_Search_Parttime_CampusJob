import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/storage/secure_storage.dart';
import '../../providers/auth_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../auth/register_screen.dart';
import '../community/community_feed_screen.dart';
import 'guest_portal_screen.dart';

/// Màn hình nhắc Khách đăng nhập khi vào các tab cá nhân hóa (Lịch rảnh / Đã lưu)
class GuestGateScreen extends StatelessWidget {
  final String title;
  final String heading;
  final String description;
  final String illustrationAsset;

  const GuestGateScreen({
    super.key,
    required this.title,
    required this.heading,
    required this.description,
    required this.illustrationAsset,
  });

  @override
  Widget build(BuildContext context) {
    final auth = context.read<AuthProvider>();

    return Scaffold(
      appBar: AppBar(title: Text(title)),
      body: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: ResponsiveContainer(
            maxWidth: 460,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Image.asset(
                  illustrationAsset,
                  height: 180,
                  fit: BoxFit.contain,
                ),
                const SizedBox(height: 20),
                Text(
                  heading,
                  textAlign: TextAlign.center,
                  style: const TextStyle(
                    fontSize: 20,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
                const SizedBox(height: 8),
                Text(
                  description,
                  textAlign: TextAlign.center,
                  style: const TextStyle(
                    fontSize: 13.5,
                    color: AppColors.textSecondary,
                    height: 1.5,
                  ),
                ),
                const SizedBox(height: 24),
                SizedBox(
                  width: double.infinity,
                  child: ElevatedButton.icon(
                    onPressed: () => auth.exitGuestMode(),
                    icon: const Icon(Icons.login_rounded, size: 19),
                    label: const Text('Đăng nhập ngay'),
                  ),
                ),
                const SizedBox(height: 10),
                SizedBox(
                  width: double.infinity,
                  child: OutlinedButton.icon(
                    onPressed: () => Navigator.push(
                      context,
                      MaterialPageRoute(
                        builder: (_) => const RegisterScreen(),
                      ),
                    ),
                    icon: const Icon(Icons.person_add_outlined, size: 19),
                    label: const Text('Tạo tài khoản mới'),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// Tab Cá nhân dành cho Khách tham quan
class GuestAccountScreen extends StatelessWidget {
  const GuestAccountScreen({super.key});

  Future<void> _showServerSettingsDialog(BuildContext context) async {
    final storage = SecureStorage();
    final savedUrl = await storage.getBaseUrl();
    final controller = TextEditingController(
      text: savedUrl ?? ApiClient().dio.options.baseUrl,
    );

    if (!context.mounted) return;
    await showDialog<void>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Cấu hình máy chủ API'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text(
              'Nhập địa chỉ API Backend (ví dụ http://10.0.2.2:5042/api hoặc http://localhost:5042/api):',
              style: TextStyle(fontSize: 12.5, color: AppColors.textSecondary),
            ),
            const SizedBox(height: 10),
            TextField(
              controller: controller,
              decoration: const InputDecoration(
                border: OutlineInputBorder(),
                labelText: 'Base URL',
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
              final next = controller.text.trim();
              if (next.isNotEmpty) {
                ApiClient().updateBaseUrl(next);
              }
              Navigator.pop(ctx);
            },
            child: const Text('Lưu'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final auth = context.read<AuthProvider>();

    return Scaffold(
      appBar: AppBar(
        title: const Text('Cá nhân'),
        actions: [
          IconButton(
            icon: const Icon(Icons.settings_outlined),
            tooltip: 'Cấu hình API Server',
            onPressed: () => _showServerSettingsDialog(context),
          ),
        ],
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 720,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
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
                        Container(
                          width: 64,
                          height: 64,
                          decoration: BoxDecoration(
                            shape: BoxShape.circle,
                            color: Colors.white,
                            border: Border.all(color: Colors.white, width: 2),
                          ),
                          child: ClipOval(
                            child: Image.asset(
                              'assets/images/illustrations/avatar_chibi_boy.png',
                              fit: BoxFit.cover,
                            ),
                          ),
                        ),
                        const SizedBox(width: 14),
                        const Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                'Khách tham quan',
                                style: TextStyle(
                                  fontSize: 18,
                                  fontWeight: FontWeight.w800,
                                  color: Colors.white,
                                ),
                              ),
                              SizedBox(height: 4),
                              Text(
                                'Đăng nhập để ứng tuyển, lưu việc làm và nhận gợi ý theo lịch rảnh.',
                                style: TextStyle(
                                  fontSize: 12.5,
                                  color: Colors.white70,
                                  height: 1.4,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 16),
                    Row(
                      children: [
                        Expanded(
                          child: ElevatedButton.icon(
                            style: ElevatedButton.styleFrom(
                              backgroundColor: AppColors.sun,
                              foregroundColor: AppColors.navy,
                            ),
                            onPressed: () => auth.exitGuestMode(),
                            icon: const Icon(Icons.login_rounded, size: 18),
                            label: const Text('Đăng nhập'),
                          ),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: OutlinedButton.icon(
                            style: OutlinedButton.styleFrom(
                              backgroundColor:
                                  Colors.white.withValues(alpha: 0.14),
                              foregroundColor: Colors.white,
                              side: const BorderSide(color: Colors.white70),
                            ),
                            onPressed: () => Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) => const RegisterScreen(),
                              ),
                            ),
                            icon: const Icon(Icons.person_add_outlined, size: 18),
                            label: const Text('Đăng ký'),
                          ),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 16),
              Card(
                child: Column(
                  children: [
                    ListTile(
                      leading: const Icon(
                        Icons.forum_outlined,
                        color: AppColors.primary,
                      ),
                      title: const Text('Cộng đồng sinh viên'),
                      subtitle: const Text(
                        'Xem chia sẻ kinh nghiệm & đánh giá ca làm',
                        style: TextStyle(fontSize: 12),
                      ),
                      trailing: const Icon(Icons.chevron_right),
                      onTap: () => Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => const CommunityFeedScreen(),
                        ),
                      ),
                    ),
                    const Divider(height: 1),
                    ListTile(
                      leading: const Icon(
                        Icons.business_center_outlined,
                        color: AppColors.primary,
                      ),
                      title: const Text('Dành cho Nhà tuyển dụng'),
                      subtitle: const Text(
                        'Giải pháp tuyển sinh viên & bảng giá gói đăng tin',
                        style: TextStyle(fontSize: 12),
                      ),
                      trailing: const Icon(Icons.chevron_right),
                      onTap: () => Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => const GuestPortalScreen(),
                        ),
                      ),
                    ),
                    const Divider(height: 1),
                    ListTile(
                      leading: const Icon(
                        Icons.dns_outlined,
                        color: AppColors.primary,
                      ),
                      title: const Text('Cài đặt máy chủ API'),
                      subtitle: Text(
                        ApiClient().dio.options.baseUrl,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: const TextStyle(fontSize: 12),
                      ),
                      trailing: const Icon(Icons.chevron_right),
                      onTap: () => _showServerSettingsDialog(context),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
