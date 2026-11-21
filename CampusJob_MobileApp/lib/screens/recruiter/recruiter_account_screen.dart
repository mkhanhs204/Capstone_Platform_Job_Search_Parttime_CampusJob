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
import '../notifications/notifications_screen.dart';
import '../profile/change_password_screen.dart';
import '../profile/edit_account_screen.dart';
import 'recruiter_ekyc_screen.dart';
import 'recruiter_packages_screen.dart';

class RecruiterAccountScreen extends StatefulWidget {
  const RecruiterAccountScreen({super.key});

  @override
  State<RecruiterAccountScreen> createState() => _RecruiterAccountScreenState();
}

class _RecruiterAccountScreenState extends State<RecruiterAccountScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<RecruiterProvider>().fetchRecruiterProfile();
      context.read<RecruiterProvider>().fetchMyVerification();
      context.read<NotificationProvider>().fetchNotifications();
    });
  }

  void _pickAvatar() async {
    final file = await CameraService().pickFromGallery();
    if (file != null && mounted) {
      final ok = await context.read<AuthProvider>().uploadAccountAvatar(file);
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text(
              ok
                  ? 'Đã cập nhật ảnh đại diện!'
                  : (context.read<AuthProvider>().errorMessage ??
                      'Không thể cập nhật ảnh.'),
            ),
            backgroundColor: ok ? AppColors.success : AppColors.error,
          ),
        );
      }
    }
  }

  void _openEditPersonalProfile() {
    Navigator.push(
      context,
      MaterialPageRoute(builder: (_) => const EditAccountScreen()),
    );
  }

  static const _validEmployerTypes = {
    'INDIVIDUAL',
    'HOUSEHOLD_STORE',
    'ENTERPRISE',
  };

  void _showEditCompanyDialog() async {
    final rec = context.read<RecruiterProvider>();
    final profile = rec.profile;
    final nameCtrl = TextEditingController(text: profile?.companyName ?? '');
    final addrCtrl = TextEditingController(text: profile?.companyAddress ?? '');
    final webCtrl = TextEditingController(text: profile?.websiteUrl ?? '');
    final descCtrl = TextEditingController(text: profile?.description ?? '');
    final rawType = (profile?.employerType ??
            profile?.verifiedEmployerType ??
            'INDIVIDUAL')
        .trim()
        .toUpperCase();
    String selectedType =
        _validEmployerTypes.contains(rawType) ? rawType : 'INDIVIDUAL';
    final activeStatus = rec.verificationSummary?.latestRequest?.status ??
        rec.verificationSummary?.verificationStatus ??
        profile?.verificationStatus;
    final isPendingReview = activeStatus == 'PENDING_REVIEW';
    final formKey = GlobalKey<FormState>();

    await showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) => AlertDialog(
          title: const Text('Cập nhật hồ sơ Nhà tuyển dụng'),
          content: SingleChildScrollView(
            child: Form(
              key: formKey,
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  DropdownButtonFormField<String>(
                    initialValue: selectedType,
                    decoration: InputDecoration(
                      labelText: isPendingReview
                          ? 'Loại hình (khóa khi đang chờ duyệt)'
                          : 'Loại hình nhà tuyển dụng',
                    ),
                    items: const [
                      DropdownMenuItem(
                        value: 'INDIVIDUAL',
                        child: Text('Cá nhân / Hộ gia đình'),
                      ),
                      DropdownMenuItem(
                        value: 'HOUSEHOLD_STORE',
                        child: Text('Cửa hàng / Hộ kinh doanh'),
                      ),
                      DropdownMenuItem(
                        value: 'ENTERPRISE',
                        child: Text('Doanh nghiệp / Công ty'),
                      ),
                    ],
                    onChanged: isPendingReview
                        ? null
                        : (val) {
                            if (val != null) {
                              setDialogState(() => selectedType = val);
                            }
                          },
                  ),
                  const SizedBox(height: 10),
                  TextFormField(
                    controller: nameCtrl,
                    decoration: const InputDecoration(
                        labelText: 'Tên đơn vị / Người đại diện *'),
                    validator: (v) {
                      final t = v?.trim() ?? '';
                      if (t.isEmpty) return 'Vui lòng nhập tên đơn vị';
                      if (t.length > 255) return 'Tối đa 255 ký tự';
                      return null;
                    },
                  ),
                  const SizedBox(height: 10),
                  TextFormField(
                    controller: addrCtrl,
                    decoration: const InputDecoration(labelText: 'Địa chỉ *'),
                    validator: (v) {
                      final t = v?.trim() ?? '';
                      if (t.isEmpty) return 'Vui lòng nhập địa chỉ';
                      if (t.length > 255) return 'Tối đa 255 ký tự';
                      return null;
                    },
                  ),
                  const SizedBox(height: 10),
                  TextFormField(
                    controller: webCtrl,
                    decoration: const InputDecoration(
                        labelText: 'Website / Mạng xã hội'),
                    validator: (v) {
                      final raw = v?.trim() ?? '';
                      if (raw.isEmpty) return null;
                      if (raw.length > 500) return 'Tối đa 500 ký tự';
                      final uri = Uri.tryParse(raw);
                      if (uri == null ||
                          (uri.scheme != 'http' && uri.scheme != 'https') ||
                          uri.host.isEmpty) {
                        return 'Nhập URL bắt đầu bằng http:// hoặc https://';
                      }
                      return null;
                    },
                  ),
                  const SizedBox(height: 10),
                  TextFormField(
                    controller: descCtrl,
                    decoration: const InputDecoration(labelText: 'Giới thiệu'),
                    maxLines: 3,
                    validator: (v) {
                      if ((v?.trim().length ?? 0) > 5000) {
                        return 'Giới thiệu tối đa 5000 ký tự';
                      }
                      return null;
                    },
                  ),
                ],
              ),
            ),
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(ctx),
              child: const Text('Hủy'),
            ),
            ElevatedButton(
              onPressed: () async {
                if (!formKey.currentState!.validate()) return;
                Navigator.pop(ctx);
                final ok = await rec.updateRecruiterProfile(
                  companyName: nameCtrl.text,
                  companyAddress: addrCtrl.text,
                  websiteUrl: webCtrl.text,
                  description: descCtrl.text,
                  employerType: selectedType,
                );
                if (!mounted) return;
                ScaffoldMessenger.of(context).showSnackBar(
                  SnackBar(
                    content: Text(
                      ok
                          ? 'Đã lưu hồ sơ công khai nhà tuyển dụng!'
                          : (rec.errorMessage ?? 'Cập nhật thất bại.'),
                    ),
                    backgroundColor: ok ? AppColors.success : AppColors.error,
                  ),
                );
              },
              child: const Text('Lưu'),
            ),
          ],
        ),
      ),
    );

    nameCtrl.dispose();
    addrCtrl.dispose();
    webCtrl.dispose();
    descCtrl.dispose();
  }

  void _showServerSettingsDialog() async {
    final storage = SecureStorage();
    final savedUrl = await storage.getBaseUrl();
    final ctrl = TextEditingController(
      text: savedUrl ?? ApiClient().dio.options.baseUrl,
    );
    if (!mounted) return;
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Cấu hình máy chủ API'),
        content: TextField(
          controller: ctrl,
          decoration: const InputDecoration(
            labelText: 'Base URL',
            hintText: 'http://localhost:5042/api',
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            onPressed: () {
              if (ctrl.text.trim().isNotEmpty) {
                ApiClient().updateBaseUrl(ctrl.text.trim());
              }
              Navigator.pop(ctx);
            },
            child: const Text('Áp dụng'),
          ),
        ],
      ),
    );
  }

  void _performLogout({bool allDevices = false}) async {
    context.read<JobProvider>().clearState();
    context.read<ApplicationProvider>().clearState();
    context.read<ScheduleProvider>().clearState();
    context.read<ProfileProvider>().clearState();
    context.read<RecruiterProvider>().clearState();
    context.read<CommunityProvider>().clearState();
    context.read<NotificationProvider>().clearState();
    await context.read<AuthProvider>().logout(allDevices: allDevices);
  }

  void _logout() {
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Đăng xuất tài khoản'),
        content: const Text(
          'Chọn đăng xuất chỉ trên thiết bị này hoặc đăng xuất khỏi toàn bộ thiết bị đang đăng nhập.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          OutlinedButton(
            style: OutlinedButton.styleFrom(
              foregroundColor: AppColors.error,
              side: const BorderSide(color: AppColors.error),
            ),
            onPressed: () {
              Navigator.pop(ctx);
              _performLogout(allDevices: true);
            },
            child: const Text('Tất cả thiết bị'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
            onPressed: () {
              Navigator.pop(ctx);
              _performLogout(allDevices: false);
            },
            child: const Text('Thiết bị này'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final auth = context.watch<AuthProvider>();
    final rec = context.watch<RecruiterProvider>();
    final notif = context.watch<NotificationProvider>();

    final user = auth.currentUser;
    final profile = rec.profile;
    final quota = rec.quota;
    final companyName = (profile?.companyName.isNotEmpty ?? false)
        ? profile!.companyName
        : (user?.fullName ?? 'Nhà tuyển dụng');
    final rawAvatar = (user?.avatarUrl != null && user!.avatarUrl!.isNotEmpty)
        ? user.avatarUrl
        : profile?.logoUrl;
    final avatarUrl = (rawAvatar != null && rawAvatar.isNotEmpty)
        ? ApiClient.resolveMediaUrl(rawAvatar)
        : null;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Công ty & Tài khoản NTD'),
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
          await Future.wait([
            rec.fetchRecruiterProfile(),
            rec.fetchMyVerification(),
            notif.fetchNotifications(),
          ]);
        },
        child: SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(16),
          child: ResponsiveContainer(
            maxWidth: 880,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                // Company Banner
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
                  child: Row(
                    children: [
                      GestureDetector(
                        onTap: _pickAvatar,
                        child: Stack(
                          alignment: Alignment.bottomRight,
                          children: [
                            CircleAvatar(
                              radius: 38,
                              backgroundColor: Colors.white,
                              child: avatarUrl != null && avatarUrl.isNotEmpty
                                  ? ClipOval(
                                      child: CachedNetworkImage(
                                        imageUrl: avatarUrl,
                                        width: 72,
                                        height: 72,
                                        fit: BoxFit.cover,
                                      ),
                                    )
                                  : Text(
                                      companyName.isNotEmpty
                                          ? companyName[0].toUpperCase()
                                          : 'N',
                                      style: const TextStyle(
                                        fontSize: 28,
                                        fontWeight: FontWeight.w800,
                                        color: AppColors.navy,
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
                                'NHÀ TUYỂN DỤNG',
                                style: TextStyle(
                                  color: AppColors.sun,
                                  fontSize: 10,
                                  fontWeight: FontWeight.w800,
                                ),
                              ),
                            ),
                            const SizedBox(height: 6),
                            Text(
                              companyName,
                              style: const TextStyle(
                                color: Colors.white,
                                fontSize: 18.5,
                                fontWeight: FontWeight.w800,
                              ),
                            ),
                            Text(
                              user?.email ?? '',
                              style: const TextStyle(
                                  color: Colors.white70, fontSize: 13),
                            ),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),

                const SizedBox(height: 16),

                // Verification Status Card (Unified 3-type Quản lý Review)
                Builder(builder: (context) {
                  final summary = rec.verificationSummary;
                  final isVerified = summary?.isVerified == true ||
                      (profile?.isVerified == true);
                  final activeStatus = summary?.latestRequest?.status ??
                      summary?.verificationStatus ??
                      profile?.verificationStatus ??
                      (isVerified ? 'VERIFIED' : 'UNVERIFIED');
                  final isPending = activeStatus == 'PENDING_REVIEW';
                  final isChanges = activeStatus == 'CHANGES_REQUESTED';
                  final isRevoked = activeStatus == 'REVOKED';
                  final isRejected = activeStatus == 'REJECTED';

                  final badgeLabel = summary?.verifiedBadgeLabel ??
                      profile?.verifiedBadgeLabel ??
                      'Nhà tuyển dụng đã xác minh';
                  final taxCode =
                      summary?.verifiedTaxCode ?? profile?.verifiedTaxCode;
                  final feedback = summary?.latestRequest?.rejectionReason ??
                      summary?.latestRequest?.reviewNotes;

                  final Color cardBg = isPending
                      ? AppColors.sky
                      : isChanges
                          ? AppColors.warningLight
                          : (isRejected || isRevoked)
                              ? AppColors.errorLight
                              : (isVerified
                                  ? AppColors.successLight
                                  : AppColors.warningLight);
                  final Color iconColor = isPending
                      ? AppColors.primary
                      : isChanges
                          ? AppColors.sunDeep
                          : (isRejected || isRevoked)
                              ? AppColors.error
                              : (isVerified
                                  ? AppColors.success
                                  : AppColors.sunDeep);

                  final String titleText = isPending
                      ? (isVerified
                          ? '$badgeLabel (đang chờ duyệt cập nhật)'
                          : 'Hồ sơ xác minh đang chờ Quản lý duyệt')
                      : isChanges
                          ? 'Quản lý yêu cầu bổ sung hồ sơ'
                          : isRevoked
                              ? 'Huy hiệu xác minh đã bị thu hồi'
                              : isRejected
                                  ? 'Hồ sơ xác minh chưa được duyệt'
                                  : isVerified
                                      ? badgeLabel
                                      : 'Chưa xác minh uy tín Nhà tuyển dụng';

                  final String subtitleText = isPending
                      ? 'Hồ sơ đã gửi và đang được Quản lý đối soát thông tin.'
                      : (isChanges || isRejected || isRevoked) &&
                              feedback != null &&
                              feedback.isNotEmpty
                          ? feedback
                          : isVerified
                              ? (taxCode != null && taxCode.isNotEmpty
                                  ? 'MST đã xác thực: $taxCode'
                                  : 'Đang hiển thị huy hiệu xác minh công khai cho ứng viên')
                              : 'Gửi hồ sơ xác minh (Cá nhân / Cửa hàng / Doanh nghiệp) để Quản lý duyệt.';

                  return Card(
                    color: cardBg,
                    child: ListTile(
                      leading: Icon(
                        isPending
                            ? Icons.hourglass_top_rounded
                            : isVerified && !isChanges && !isRejected && !isRevoked
                                ? Icons.verified_user_rounded
                                : Icons.shield_outlined,
                        color: iconColor,
                      ),
                      title: Text(
                        titleText,
                        style: const TextStyle(fontWeight: FontWeight.w700),
                      ),
                      subtitle: Text(subtitleText),
                      trailing: ElevatedButton(
                        onPressed: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) => const RecruiterEkycScreen(),
                          ),
                        ),
                        child: Text(
                          isPending
                              ? 'Xem hồ sơ'
                              : isChanges
                                  ? 'Bổ sung'
                                  : isVerified && !isRejected && !isRevoked
                                      ? 'Chi tiết'
                                      : 'Xác minh',
                        ),
                      ),
                    ),
                  );
                }),

                const SizedBox(height: 12),

                // Quota Card
                Card(
                  child: ListTile(
                    leading: const CircleAvatar(
                      backgroundColor: AppColors.sky,
                      child: Icon(Icons.confirmation_number_outlined,
                          color: AppColors.primary),
                    ),
                    title: const Text(
                      'Hạn mức tin tuyển dụng',
                      style: TextStyle(fontWeight: FontWeight.w700),
                    ),
                    subtitle: Text(
                      'Tin thường: ${quota?.normalPostsRemaining ?? 0} • Tin gấp: ${quota?.urgentPostsRemaining ?? 0}',
                    ),
                    trailing: FilledButton(
                      onPressed: () => Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => const RecruiterPackagesScreen(),
                        ),
                      ),
                      child: const Text('Mua gói'),
                    ),
                  ),
                ),

                const SizedBox(height: 14),

                Card(
                  child: Column(
                    children: [
                      ListTile(
                        leading: const Icon(Icons.person_outline_rounded,
                            color: AppColors.primary),
                        title: const Text('Thông tin cá nhân tài khoản'),
                        subtitle: const Text(
                            'Cập nhật họ tên, SĐT, ngày sinh và giới tính'),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: _openEditPersonalProfile,
                      ),
                      const Divider(height: 1),
                      ListTile(
                        leading: const Icon(Icons.storefront_outlined,
                            color: AppColors.primary),
                        title: const Text('Chỉnh sửa thông tin Công ty'),
                        subtitle: Text(profile?.companyAddress ??
                            'Cập nhật địa chỉ, mô tả, website'),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: _showEditCompanyDialog,
                      ),
                      const Divider(height: 1),
                      ListTile(
                        leading: const Icon(Icons.workspace_premium_outlined,
                            color: AppColors.primary),
                        title: const Text('Gói dịch vụ & Lịch sử thanh toán'),
                        trailing: const Icon(Icons.chevron_right),
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const RecruiterPackagesScreen()),
                        ),
                      ),
                      const Divider(height: 1),
                      ListTile(
                        leading: const Icon(Icons.notifications_outlined,
                            color: AppColors.primary),
                        title: const Text('Thông báo'),
                        trailing: notif.unreadCount > 0
                            ? CircleAvatar(
                                radius: 11,
                                backgroundColor: AppColors.error,
                                child: Text(
                                  '${notif.unreadCount}',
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
