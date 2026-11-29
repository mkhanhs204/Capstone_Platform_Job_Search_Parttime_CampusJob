import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/services/camera_service.dart';
import '../../providers/application_provider.dart';
import '../../providers/auth_provider.dart';
import '../../providers/community_provider.dart';
import '../../providers/job_provider.dart';
import '../../providers/notification_provider.dart';
import '../../providers/profile_provider.dart';
import '../../providers/recruiter_provider.dart';
import '../../providers/schedule_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/logout_confirm_dialog.dart';
import '../../widgets/recruiter_ui_kit.dart';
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

  InputDecoration _sheetInputDecoration({required String hintText}) {
    return InputDecoration(
      hintText: hintText,
      hintStyle: const TextStyle(
        fontSize: 13.5,
        color: RecruiterPalette.inkMuted,
      ),
      filled: true,
      fillColor: RecruiterPalette.surfaceSubtle,
      contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
      enabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(color: RecruiterPalette.border),
      ),
      focusedBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(
          color: RecruiterPalette.brand,
          width: 1.5,
        ),
      ),
      errorBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(color: RecruiterPalette.danger),
      ),
      focusedErrorBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(
          color: RecruiterPalette.danger,
          width: 1.5,
        ),
      ),
    );
  }

  Widget _fieldLabel(String text) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 6),
      child: Text(
        text,
        style: const TextStyle(
          fontSize: 13,
          fontWeight: FontWeight.w600,
          color: RecruiterPalette.ink,
        ),
      ),
    );
  }

  void _showEditCompanyDialog() async {
    final rec = context.read<RecruiterProvider>();
    final profile = rec.profile;
    final nameCtrl = TextEditingController(text: profile?.companyName ?? '');
    final addrCtrl = TextEditingController(text: profile?.companyAddress ?? '');
    final webCtrl = TextEditingController(text: profile?.websiteUrl ?? '');
    final phoneCtrl = TextEditingController(text: profile?.contactPhone ?? '');
    final emailCtrl = TextEditingController(text: profile?.contactEmail ?? '');
    final descCtrl = TextEditingController(text: profile?.description ?? '');
    final rawType = (profile?.employerType ??
            profile?.verifiedEmployerType ??
            'HOUSEHOLD_STORE')
        .trim()
        .toUpperCase();
    String selectedType =
        _validEmployerTypes.contains(rawType) ? rawType : 'HOUSEHOLD_STORE';
    final activeStatus = rec.verificationSummary?.latestRequest?.status ??
        rec.verificationSummary?.verificationStatus ??
        profile?.verificationStatus;
    final isPendingReview = activeStatus == 'PENDING_REVIEW';
    final formKey = GlobalKey<FormState>();

    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) {
          final (
            nameLabel,
            nameHint,
            nameError,
            addrLabel,
            addrHint,
            webLabel,
            webHint,
            descLabel,
            descHint,
          ) = switch (selectedType) {
            'INDIVIDUAL' => (
                'Tên người đại diện / Hộ gia đình *',
                'Ví dụ: Gia đình chị Mai, Anh Tuấn...',
                'Vui lòng nhập tên người đại diện',
                'Địa chỉ làm việc *',
                'Số nhà, ngõ/đường, phường/xã, quận/huyện',
                'Trang cá nhân / Mạng xã hội',
                'https://facebook.com/...',
                'Giới thiệu ngắn',
                'Mô tả ngắn gọn nhu cầu công việc và khung giờ cần hỗ trợ...',
              ),
            'HOUSEHOLD_STORE' => (
                'Tên cửa hàng / Hộ kinh doanh *',
                'Ví dụ: Tiệm Cà Phê Mộc - Cầu Giấy...',
                'Vui lòng nhập tên cửa hàng hoặc hộ kinh doanh',
                'Địa chỉ cửa hàng / Cơ sở *',
                'Số nhà, đường, phường/xã, quận/huyện, tỉnh/thành phố',
                'Website / Fanpage / Google Maps',
                'https://facebook.com/... hoặc link Google Maps',
                'Giới thiệu cửa hàng',
                'Mô tả quy mô quán, môi trường làm việc, phụ cấp cho sinh viên...',
              ),
            _ => (
                'Tên doanh nghiệp / Tổ chức *',
                'Ví dụ: Trung tâm Anh ngữ Edu, Công ty ABC...',
                'Vui lòng nhập tên doanh nghiệp hoặc tổ chức',
                'Địa chỉ văn phòng / Nơi làm việc *',
                'Số nhà, tòa nhà, đường, phường/xã, quận/huyện',
                'Website / Mạng xã hội',
                'https://example.vn',
                'Giới thiệu đơn vị',
                'Mô tả môi trường làm việc, văn hóa và chế độ đãi ngộ...',
              ),
          };

          final bottomInset = MediaQuery.viewInsetsOf(ctx).bottom;

          return Center(
            heightFactor: 1,
            child: ConstrainedBox(
              constraints: BoxConstraints(
                maxWidth: 560,
                maxHeight: MediaQuery.sizeOf(ctx).height * 0.9,
              ),
              child: Container(
                decoration: const BoxDecoration(
                  color: Colors.white,
                  borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
                ),
                padding: EdgeInsets.only(bottom: bottomInset),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    const SizedBox(height: 10),
                    Container(
                      width: 38,
                      height: 4,
                      decoration: BoxDecoration(
                        color: RecruiterPalette.border,
                        borderRadius: BorderRadius.circular(999),
                      ),
                    ),
                    Padding(
                      padding: const EdgeInsets.fromLTRB(20, 12, 12, 12),
                      child: Row(
                        children: [
                          const Expanded(
                            child: Text(
                              'Cập nhật hồ sơ nhà tuyển dụng',
                              style: TextStyle(
                                fontSize: 16.5,
                                fontWeight: FontWeight.w700,
                                color: RecruiterPalette.ink,
                              ),
                            ),
                          ),
                          IconButton(
                            onPressed: () => Navigator.pop(ctx),
                            icon: const Icon(
                              CupertinoIcons.xmark,
                              size: 18,
                              color: RecruiterPalette.inkSecondary,
                            ),
                          ),
                        ],
                      ),
                    ),
                    const Divider(height: 1, color: RecruiterPalette.border),
                    Flexible(
                      child: SingleChildScrollView(
                        padding: const EdgeInsets.fromLTRB(20, 16, 20, 16),
                        child: Form(
                          key: formKey,
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.stretch,
                            children: [
                              _fieldLabel(
                                isPendingReview
                                    ? 'Loại hình nhà tuyển dụng (tạm khóa khi chờ duyệt)'
                                    : 'Loại hình nhà tuyển dụng',
                              ),
                              Container(
                                padding: const EdgeInsets.all(3),
                                decoration: BoxDecoration(
                                  color: RecruiterPalette.surfaceSubtle,
                                  borderRadius: BorderRadius.circular(11),
                                  border: Border.all(
                                      color: RecruiterPalette.border),
                                ),
                                child: Row(
                                  children: [
                                    for (final item in const <(String, String)>[
                                      ('INDIVIDUAL', 'Cá nhân'),
                                      ('HOUSEHOLD_STORE', 'Cửa hàng / HKD'),
                                      ('ENTERPRISE', 'Doanh nghiệp'),
                                    ])
                                      Expanded(
                                        child: InkWell(
                                          borderRadius:
                                              BorderRadius.circular(8),
                                          onTap: isPendingReview
                                              ? null
                                              : () => setDialogState(
                                                  () => selectedType = item.$1),
                                          child: AnimatedContainer(
                                            duration: const Duration(
                                                milliseconds: 140),
                                            padding: const EdgeInsets.symmetric(
                                                vertical: 9, horizontal: 4),
                                            decoration: BoxDecoration(
                                              color: selectedType == item.$1
                                                  ? RecruiterPalette.brand
                                                  : Colors.transparent,
                                              borderRadius:
                                                  BorderRadius.circular(8),
                                            ),
                                            child: Text(
                                              item.$2,
                                              textAlign: TextAlign.center,
                                              maxLines: 1,
                                              overflow: TextOverflow.ellipsis,
                                              style: TextStyle(
                                                fontSize: 12,
                                                fontWeight:
                                                    selectedType == item.$1
                                                        ? FontWeight.w600
                                                        : FontWeight.w500,
                                                color: selectedType == item.$1
                                                    ? Colors.white
                                                    : (isPendingReview
                                                        ? RecruiterPalette
                                                            .inkMuted
                                                        : RecruiterPalette
                                                            .inkSecondary),
                                              ),
                                            ),
                                          ),
                                        ),
                                      ),
                                  ],
                                ),
                              ),
                              const SizedBox(height: 16),
                              _fieldLabel(nameLabel),
                              TextFormField(
                                controller: nameCtrl,
                                style: const TextStyle(
                                  fontSize: 14,
                                  color: RecruiterPalette.ink,
                                ),
                                decoration:
                                    _sheetInputDecoration(hintText: nameHint),
                                validator: (v) {
                                  final t = v?.trim() ?? '';
                                  if (t.isEmpty) return nameError;
                                  if (t.length > 255) return 'Tối đa 255 ký tự';
                                  return null;
                                },
                              ),
                              const SizedBox(height: 14),
                              _fieldLabel(addrLabel),
                              TextFormField(
                                controller: addrCtrl,
                                style: const TextStyle(
                                  fontSize: 14,
                                  color: RecruiterPalette.ink,
                                ),
                                decoration:
                                    _sheetInputDecoration(hintText: addrHint),
                                validator: (v) {
                                  final t = v?.trim() ?? '';
                                  if (t.isEmpty) return 'Vui lòng nhập địa chỉ';
                                  if (t.length > 255) return 'Tối đa 255 ký tự';
                                  return null;
                                },
                              ),
                              const SizedBox(height: 14),
                              _fieldLabel(webLabel),
                              TextFormField(
                                controller: webCtrl,
                                keyboardType: TextInputType.url,
                                style: const TextStyle(
                                  fontSize: 14,
                                  color: RecruiterPalette.ink,
                                ),
                                decoration:
                                    _sheetInputDecoration(hintText: webHint),
                                validator: (v) {
                                  final raw = v?.trim() ?? '';
                                  if (raw.isEmpty) return null;
                                  if (raw.length > 500) {
                                    return 'Tối đa 500 ký tự';
                                  }
                                  final uri = Uri.tryParse(raw);
                                  if (uri == null ||
                                      (uri.scheme != 'http' &&
                                          uri.scheme != 'https') ||
                                      uri.host.isEmpty) {
                                    return 'Nhập URL bắt đầu bằng http:// hoặc https://';
                                  }
                                  return null;
                                },
                              ),
                              const SizedBox(height: 14),
                              _fieldLabel('Phương thức liên lạc'),
                              const Text(
                                'Thêm số điện thoại hoặc email để đăng tin. Ứng viên thấy thông tin này sau khi chốt ca.',
                                style: TextStyle(color: AppColors.textSecondary),
                              ),
                              const SizedBox(height: 8),
                              TextFormField(
                                controller: phoneCtrl,
                                keyboardType: TextInputType.phone,
                                decoration: _sheetInputDecoration(
                                  hintText: 'Số điện thoại liên lạc',
                                ),
                                validator: (value) {
                                  final phone = value?.trim() ?? '';
                                  final digits = phone.replaceAll(RegExp(r'[\s.()\-]+'), '');
                                  if (phone.isNotEmpty &&
                                      !RegExp(r'^(\+84|84|0)\d{8,10}$').hasMatch(digits)) {
                                    return 'Nhập số điện thoại theo định dạng Việt Nam.';
                                  }
                                  return null;
                                },
                              ),
                              const SizedBox(height: 8),
                              TextFormField(
                                controller: emailCtrl,
                                keyboardType: TextInputType.emailAddress,
                                decoration: _sheetInputDecoration(
                                  hintText: 'Email liên lạc',
                                ),
                                validator: (value) {
                                  final email = value?.trim() ?? '';
                                  if (email.isNotEmpty &&
                                      (email.length > 150 ||
                                          !RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$').hasMatch(email))) {
                                    return 'Nhập email liên lạc hợp lệ.';
                                  }
                                  return null;
                                },
                              ),
                              const SizedBox(height: 14),
                              _fieldLabel(descLabel),
                              TextFormField(
                                controller: descCtrl,
                                minLines: 3,
                                maxLines: 5,
                                style: const TextStyle(
                                  fontSize: 14,
                                  color: RecruiterPalette.ink,
                                  height: 1.4,
                                ),
                                decoration:
                                    _sheetInputDecoration(hintText: descHint),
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
                    ),
                    const Divider(height: 1, color: RecruiterPalette.border),
                    Padding(
                      padding: const EdgeInsets.fromLTRB(20, 12, 20, 16),
                      child: Row(
                        children: [
                          Expanded(
                            child: OutlinedButton(
                              style: OutlinedButton.styleFrom(
                                foregroundColor: RecruiterPalette.ink,
                                side: const BorderSide(
                                    color: RecruiterPalette.border),
                                padding:
                                    const EdgeInsets.symmetric(vertical: 12),
                                shape: RoundedRectangleBorder(
                                  borderRadius: BorderRadius.circular(11),
                                ),
                              ),
                              onPressed: () => Navigator.pop(ctx),
                              child: const Text(
                                'Hủy',
                                style: TextStyle(fontWeight: FontWeight.w600),
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            flex: 2,
                            child: FilledButton(
                              style: FilledButton.styleFrom(
                                backgroundColor: RecruiterPalette.brand,
                                foregroundColor: Colors.white,
                                elevation: 0,
                                padding:
                                    const EdgeInsets.symmetric(vertical: 12),
                                shape: RoundedRectangleBorder(
                                  borderRadius: BorderRadius.circular(11),
                                ),
                              ),
                              onPressed: () async {
                                if (!formKey.currentState!.validate()) return;
                                Navigator.pop(ctx);
                                final ok = await rec.updateRecruiterProfile(
                                  companyName: nameCtrl.text,
                                  companyAddress: addrCtrl.text,
                                  websiteUrl: webCtrl.text,
                                  contactPhone: phoneCtrl.text,
                                  contactEmail: emailCtrl.text,
                                  description: descCtrl.text,
                                  employerType: selectedType,
                                );
                                if (!mounted) return;
                                ScaffoldMessenger.of(context).showSnackBar(
                                  SnackBar(
                                    content: Text(
                                      ok
                                          ? 'Đã cập nhật hồ sơ nhà tuyển dụng!'
                                          : (rec.errorMessage ??
                                              'Cập nhật thất bại.'),
                                    ),
                                    backgroundColor: ok
                                        ? AppColors.success
                                        : AppColors.error,
                                  ),
                                );
                              },
                              child: const Text(
                                'Lưu thay đổi',
                                style: TextStyle(fontWeight: FontWeight.w600),
                              ),
                            ),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
              ),
            ),
          );
        },
      ),
    );

    nameCtrl.dispose();
    addrCtrl.dispose();
    webCtrl.dispose();
    phoneCtrl.dispose();
    emailCtrl.dispose();
    descCtrl.dispose();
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

  Future<void> _logout() async {
    final allDevices = await showLogoutConfirmDialog(context);
    if (!mounted || allDevices == null) return;
    _performLogout(allDevices: allDevices);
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

    final employerTypeText = switch (
        (profile?.employerType ?? '').trim().toUpperCase()) {
      'INDIVIDUAL' => 'Cá nhân / Hộ gia đình',
      'HOUSEHOLD_STORE' => 'Cửa hàng / Hộ kinh doanh',
      'ENTERPRISE' => 'Doanh nghiệp / Tổ chức',
      _ => null,
    };

    return Scaffold(
      backgroundColor: RecruiterPalette.canvas,
      appBar: AppBar(
        backgroundColor: RecruiterPalette.surface,
        surfaceTintColor: Colors.transparent,
        elevation: 0,
        bottom: const PreferredSize(
          preferredSize: Size.fromHeight(1),
          child: Divider(height: 1, color: RecruiterPalette.border),
        ),
        title: const Text(
          'Tài khoản nhà tuyển dụng',
          style: TextStyle(
            fontSize: 16.5,
            fontWeight: FontWeight.w700,
            color: RecruiterPalette.ink,
          ),
        ),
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
          padding: const EdgeInsets.fromLTRB(16, 16, 16, 28),
          child: ResponsiveContainer(
            maxWidth: 880,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                // Clean Profile Identity Card with soft brand wash
                Container(
                  padding: const EdgeInsets.all(18),
                  decoration: BoxDecoration(
                    gradient: const LinearGradient(
                      colors: [Color(0xFFF5F9FF), Colors.white],
                      begin: Alignment.topCenter,
                      end: Alignment.bottomCenter,
                    ),
                    borderRadius: BorderRadius.circular(16),
                    border: Border.all(color: RecruiterPalette.brandBorder),
                  ),
                  child: Row(
                    children: [
                      GestureDetector(
                        onTap: _pickAvatar,
                        child: Stack(
                          alignment: Alignment.bottomRight,
                          children: [
                            Container(
                              padding: const EdgeInsets.all(2),
                              decoration: BoxDecoration(
                                shape: BoxShape.circle,
                                border: Border.all(
                                  color: RecruiterPalette.brandBorder,
                                  width: 1.8,
                                ),
                              ),
                              child: CircleAvatar(
                                radius: 30,
                                backgroundColor: RecruiterPalette.brandSoft,
                                child: avatarUrl != null && avatarUrl.isNotEmpty
                                    ? ClipOval(
                                        child: CachedNetworkImage(
                                          imageUrl: avatarUrl,
                                          width: 60,
                                          height: 60,
                                          fit: BoxFit.cover,
                                        ),
                                      )
                                    : Text(
                                        companyName.isNotEmpty
                                            ? companyName[0].toUpperCase()
                                            : 'N',
                                        style: const TextStyle(
                                          fontSize: 22,
                                          fontWeight: FontWeight.w700,
                                          color: RecruiterPalette.brandDark,
                                        ),
                                      ),
                              ),
                            ),
                            Container(
                              padding: const EdgeInsets.all(5),
                              decoration: BoxDecoration(
                                color: RecruiterPalette.brand,
                                shape: BoxShape.circle,
                                border:
                                    Border.all(color: Colors.white, width: 1.8),
                              ),
                              child: const Icon(
                                CupertinoIcons.camera_fill,
                                size: 11,
                                color: Colors.white,
                              ),
                            ),
                          ],
                        ),
                      ),
                      const SizedBox(width: 14),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              companyName,
                              maxLines: 2,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(
                                fontSize: 17,
                                fontWeight: FontWeight.w700,
                                color: RecruiterPalette.ink,
                                letterSpacing: -0.2,
                                height: 1.2,
                              ),
                            ),
                            const SizedBox(height: 3),
                            Text(
                              user?.email ?? '',
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(
                                fontSize: 13,
                                color: RecruiterPalette.inkSecondary,
                              ),
                            ),
                            const SizedBox(height: 8),
                            Wrap(
                              spacing: 6,
                              runSpacing: 4,
                              children: [
                                Container(
                                  padding: const EdgeInsets.symmetric(
                                      horizontal: 8, vertical: 3),
                                  decoration: BoxDecoration(
                                    color: RecruiterPalette.brandSoft,
                                    borderRadius: BorderRadius.circular(6),
                                    border: Border.all(
                                        color: RecruiterPalette.brandBorder),
                                  ),
                                  child: Text(
                                    employerTypeText != null
                                        ? 'Nhà tuyển dụng • $employerTypeText'
                                        : 'Nhà tuyển dụng',
                                    style: const TextStyle(
                                      fontSize: 11,
                                      fontWeight: FontWeight.w600,
                                      color: RecruiterPalette.brandDark,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),

                const SizedBox(height: 12),

                // Verification Status Strip
                Builder(builder: (context) {
                  final summary = rec.verificationSummary;
                  final dbStatus = (summary?.verificationStatus ??
                          profile?.verificationStatus ??
                          'UNVERIFIED')
                      .trim()
                      .toUpperCase();
                  final isVerified = (summary != null
                          ? summary.isVerified
                          : (profile?.isVerified ?? false)) &&
                      (dbStatus == 'VERIFIED' ||
                          (dbStatus == 'PENDING_REVIEW' &&
                              (summary?.verifiedAtUtc?.isNotEmpty == true ||
                                  profile?.verifiedAtUtc?.isNotEmpty == true)));
                  final activeStatus = summary?.latestRequest?.status ?? dbStatus;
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

                  final Color accentColor = isPending
                      ? RecruiterPalette.brand
                      : (isRejected || isRevoked)
                          ? RecruiterPalette.danger
                          : (isVerified && !isChanges)
                              ? RecruiterPalette.success
                              : RecruiterPalette.warning;

                  final String titleText = isPending
                      ? (isVerified
                          ? '$badgeLabel (chờ duyệt cập nhật)'
                          : 'Hồ sơ xác minh đang chờ duyệt')
                      : isChanges
                          ? 'Cần bổ sung hồ sơ xác minh'
                          : isRevoked
                              ? 'Huy hiệu xác minh đã bị thu hồi'
                              : isRejected
                                  ? 'Hồ sơ xác minh chưa được duyệt'
                                  : isVerified
                                      ? badgeLabel
                                      : 'Chưa xác minh nhà tuyển dụng';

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
                              : 'Gửi hồ sơ xác minh (Cá nhân / Cửa hàng / Doanh nghiệp) để xét duyệt.';

                  return RecruiterVerificationStrip(
                    accentColor: accentColor,
                    icon: isPending
                        ? CupertinoIcons.clock
                        : isVerified && !isChanges && !isRejected && !isRevoked
                            ? CupertinoIcons.checkmark_seal
                            : CupertinoIcons.checkmark_shield,
                    title: titleText,
                    subtitle: subtitleText,
                    ctaLabel: isPending
                        ? 'Xem'
                        : isChanges
                            ? 'Bổ sung'
                            : isVerified && !isRejected && !isRevoked
                                ? 'Chi tiết'
                                : 'Xác minh',
                    onAction: () async {
                      await Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => const RecruiterEkycScreen(),
                        ),
                      );
                      if (context.mounted) {
                        context
                            .read<RecruiterProvider>()
                            .fetchRecruiterProfile();
                        context.read<RecruiterProvider>().fetchMyVerification();
                      }
                    },
                  );
                }),

                const SizedBox(height: 12),

                // Clean Quota Card
                RecruiterSurfaceCard(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Row(
                        children: [
                          Icon(
                            CupertinoIcons.ticket,
                            size: 18,
                            color: RecruiterPalette.inkSecondary,
                          ),
                          SizedBox(width: 8),
                          Expanded(
                            child: Text(
                              'Hạn mức tin tuyển dụng',
                              style: TextStyle(
                                fontWeight: FontWeight.w600,
                                fontSize: 14,
                                color: RecruiterPalette.ink,
                              ),
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 12),
                      Container(
                        padding: const EdgeInsets.symmetric(
                            horizontal: 14, vertical: 12),
                        decoration: BoxDecoration(
                          color: RecruiterPalette.surfaceSubtle,
                          borderRadius: BorderRadius.circular(11),
                          border:
                              Border.all(color: RecruiterPalette.borderSubtle),
                        ),
                        child: IntrinsicHeight(
                          child: Row(
                            children: [
                              Expanded(
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    const Text(
                                      'Tin thường',
                                      style: TextStyle(
                                        fontSize: 12,
                                        color: RecruiterPalette.inkSecondary,
                                      ),
                                    ),
                                    const SizedBox(height: 2),
                                    Text(
                                      '${quota?.normalPostsRemaining ?? 0} lượt',
                                      style: const TextStyle(
                                        fontSize: 16,
                                        fontWeight: FontWeight.w700,
                                        color: RecruiterPalette.brand,
                                        fontFeatures: [
                                          FontFeature.tabularFigures()
                                        ],
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                              const VerticalDivider(
                                width: 24,
                                thickness: 1,
                                color: RecruiterPalette.border,
                              ),
                              Expanded(
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    const Text(
                                      'Tin tuyển gấp',
                                      style: TextStyle(
                                        fontSize: 12,
                                        color: RecruiterPalette.inkSecondary,
                                      ),
                                    ),
                                    const SizedBox(height: 2),
                                    Text(
                                      '${quota?.urgentPostsRemaining ?? 0} lượt',
                                      style: const TextStyle(
                                        fontSize: 16,
                                        fontWeight: FontWeight.w700,
                                        color: RecruiterPalette.orange,
                                        fontFeatures: [
                                          FontFeature.tabularFigures()
                                        ],
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                    ],
                  ),
                ),

                const SizedBox(height: 14),

                // Clean Grouped Settings Card (Crisp tinted thin-stroke icons)
                RecruiterSurfaceCard(
                  child: Column(
                    children: [
                      _AccountMenuTile(
                        icon: CupertinoIcons.person,
                        iconColor: RecruiterPalette.brand,
                        title: 'Thông tin cá nhân',
                        subtitle:
                            'Họ tên, số điện thoại, ngày sinh và giới tính',
                        onTap: _openEditPersonalProfile,
                      ),
                      const Divider(
                        height: 1,
                        indent: 48,
                        color: RecruiterPalette.borderSubtle,
                      ),
                      _AccountMenuTile(
                        icon: CupertinoIcons.building_2_fill,
                        iconColor: RecruiterPalette.indigo,
                        title: 'Hồ sơ nhà tuyển dụng',
                        subtitle: (profile?.companyAddress?.trim().isNotEmpty ??
                                false)
                            ? profile!.companyAddress!.trim()
                            : 'Cập nhật loại hình, tên đơn vị, địa chỉ và giới thiệu',
                        onTap: _showEditCompanyDialog,
                      ),
                      const Divider(
                        height: 1,
                        indent: 48,
                        color: RecruiterPalette.borderSubtle,
                      ),
                      _AccountMenuTile(
                        icon: CupertinoIcons.creditcard,
                        iconColor: RecruiterPalette.teal,
                        title: 'Gói dịch vụ & Thanh toán',
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const RecruiterPackagesScreen()),
                        ),
                      ),
                      const Divider(
                        height: 1,
                        indent: 48,
                        color: RecruiterPalette.borderSubtle,
                      ),
                      _AccountMenuTile(
                        icon: CupertinoIcons.bell,
                        iconColor: RecruiterPalette.warning,
                        title: 'Thông báo',
                        badgeCount: notif.unreadCount,
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const NotificationsScreen()),
                        ),
                      ),
                      const Divider(
                        height: 1,
                        indent: 48,
                        color: RecruiterPalette.borderSubtle,
                      ),
                      _AccountMenuTile(
                        icon: CupertinoIcons.lock,
                        iconColor: RecruiterPalette.inkSecondary,
                        title: 'Đổi mật khẩu',
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                              builder: (_) => const ChangePasswordScreen()),
                        ),
                      ),
                    ],
                  ),
                ),

                const SizedBox(height: 18),
                OutlinedButton.icon(
                  onPressed: _logout,
                  style: OutlinedButton.styleFrom(
                    foregroundColor: RecruiterPalette.danger,
                    backgroundColor: RecruiterPalette.dangerSoft,
                    side: const BorderSide(color: Color(0xFFFECACA)),
                    padding: const EdgeInsets.symmetric(vertical: 13),
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(12),
                    ),
                  ),
                  icon: const Icon(CupertinoIcons.square_arrow_right, size: 18),
                  label: const Text(
                    'Đăng xuất',
                    style: TextStyle(fontWeight: FontWeight.w600, fontSize: 14),
                  ),
                ),
                const SizedBox(height: 16),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _AccountMenuTile extends StatelessWidget {
  final IconData icon;
  final Color iconColor;
  final String title;
  final String? subtitle;
  final int badgeCount;
  final VoidCallback onTap;

  const _AccountMenuTile({
    required this.icon,
    this.iconColor = RecruiterPalette.brand,
    required this.title,
    this.subtitle,
    this.badgeCount = 0,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return ListTile(
      contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 3),
      minLeadingWidth: 24,
      leading: Icon(
        icon,
        color: iconColor,
        size: 20,
      ),
      title: Text(
        title,
        style: const TextStyle(
          fontSize: 14.5,
          fontWeight: FontWeight.w500,
          color: RecruiterPalette.ink,
        ),
      ),
      subtitle: subtitle != null
          ? Text(
              subtitle!,
              maxLines: 2,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(
                fontSize: 12,
                color: RecruiterPalette.inkSecondary,
              ),
            )
          : null,
      trailing: badgeCount > 0
          ? Container(
              padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 2),
              decoration: BoxDecoration(
                color: RecruiterPalette.danger,
                borderRadius: BorderRadius.circular(999),
              ),
              child: Text(
                '$badgeCount',
                style: const TextStyle(
                  fontSize: 11,
                  color: Colors.white,
                  fontWeight: FontWeight.w600,
                ),
              ),
            )
          : const Icon(
              CupertinoIcons.chevron_right,
              size: 16,
              color: RecruiterPalette.inkMuted,
            ),
      onTap: onTap,
    );
  }
}
