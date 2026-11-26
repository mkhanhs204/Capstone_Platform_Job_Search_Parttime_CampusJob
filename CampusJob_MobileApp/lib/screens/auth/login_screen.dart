import 'dart:math' as math;
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/storage/secure_storage.dart';
import '../../providers/auth_provider.dart';
import '../../widgets/campusjob_logo.dart';
import '../../widgets/custom_text_field.dart';
import 'forgot_password_screen.dart';
import 'register_screen.dart';
import 'verify_email_otp_screen.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _formKey = GlobalKey<FormState>();
  final _usernameController = TextEditingController();
  final _passwordController = TextEditingController();
  bool _obscurePassword = true;

  @override
  void dispose() {
    _usernameController.dispose();
    _passwordController.dispose();
    super.dispose();
  }

  void _submitLogin() async {
    if (!_formKey.currentState!.validate()) return;
    ScaffoldMessenger.of(context).hideCurrentSnackBar();

    final authProvider = context.read<AuthProvider>();
    await authProvider.login(
      usernameOrEmail: _usernameController.text,
      password: _passwordController.text,
    );
  }

  String _resolveWebOrigin() {
    final apiUri = Uri.tryParse(ApiClient().dio.options.baseUrl);
    final host = (apiUri != null && apiUri.host.isNotEmpty)
        ? apiUri.host
        : 'localhost';
    return 'http://$host:8443';
  }

  Future<void> _submitGoogleLogin() async {
    final authProvider = context.read<AuthProvider>();
    ScaffoldMessenger.of(context).hideCurrentSnackBar();
    authProvider.clearError();

    if (authProvider.supportsNativeGoogleSignIn) {
      await _submitNativeFirebaseGoogleLogin();
      return;
    }

    await _submitBrowserGoogleLogin();
  }

  Future<void> _submitNativeFirebaseGoogleLogin() async {
    final authProvider = context.read<AuthProvider>();
    final result = await authProvider.signInWithGoogleNativeFirebase();
    if (!mounted) return;

    switch (result.status) {
      case 'AUTHENTICATED':
      case 'CANCELLED':
        return;
      case 'REGISTER_REQUIRED':
        if (result.ticket == null || result.ticket!.isEmpty) {
          _showErrorSnackBar('Phiên đăng ký Google không hợp lệ. Vui lòng thử lại.');
          return;
        }
        await _showGoogleRegisterDialog(
          ticket: result.ticket!,
          bindingToken: result.bindingToken,
          email: result.email ?? '',
          initialFullName: result.fullName ?? '',
        );
        return;
      case 'LINK_REQUIRED':
        if (result.ticket == null || result.ticket!.isEmpty) {
          _showErrorSnackBar('Phiên liên kết tài khoản Google không hợp lệ. Vui lòng thử lại.');
          return;
        }
        await _showGoogleLinkAccountDialog(
          ticket: result.ticket!,
          bindingToken: result.bindingToken,
          email: result.email ?? '',
        );
        return;
      case 'VERIFY_EMAIL':
        Navigator.push(
          context,
          MaterialPageRoute(
            builder: (_) => VerifyEmailOtpScreen(
              email: result.email ?? '',
              initialCooldownSeconds: 60,
            ),
          ),
        );
        return;
      default:
        if (result.message != null && result.message!.isNotEmpty) {
          _showErrorSnackBar(result.message!);
        }
    }
  }

  void _showErrorSnackBar(String message) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(message),
        backgroundColor: AppColors.error,
        behavior: SnackBarBehavior.floating,
      ),
    );
  }

  Future<void> _showGoogleRegisterDialog({
    required String ticket,
    String? bindingToken,
    required String email,
    required String initialFullName,
  }) async {
    final outcome = await showDialog<({String status, String? email})>(
      context: context,
      barrierDismissible: false,
      builder: (_) => _GoogleRegisterDialog(
        ticket: ticket,
        bindingToken: bindingToken,
        email: email,
        initialFullName: initialFullName,
      ),
    );

    if (mounted && outcome != null && outcome.status == 'VERIFY_EMAIL') {
      Navigator.push(
        context,
        MaterialPageRoute(
          builder: (_) => VerifyEmailOtpScreen(
            email: outcome.email ?? email,
            initialCooldownSeconds: 60,
          ),
        ),
      );
    }
  }

  Future<void> _showGoogleLinkAccountDialog({
    required String ticket,
    String? bindingToken,
    required String email,
  }) async {
    await showDialog<void>(
      context: context,
      barrierDismissible: false,
      builder: (_) => _GoogleLinkAccountDialog(
        ticket: ticket,
        bindingToken: bindingToken,
        email: email,
      ),
    );
  }

  Future<void> _submitBrowserGoogleLogin() async {
    final authProvider = context.read<AuthProvider>();
    final rootNav = Navigator.of(context, rootNavigator: true);
    bool waitingDialogOpen = true;

    showDialog(
      context: context,
      barrierDismissible: false,
      builder: (ctx) => AlertDialog(
        title: const Text('Đăng nhập bằng Google'),
        content: const Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            SizedBox(height: 6),
            CircularProgressIndicator(color: AppColors.primary),
            SizedBox(height: 16),
            Text(
              'Trình duyệt đang mở trang xác thực Google CampusJob. Hãy chọn tài khoản Google để hoàn tất đăng nhập.',
              style: TextStyle(fontSize: 13.5, color: AppColors.textSecondary),
              textAlign: TextAlign.center,
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () {
              final url = authProvider.pendingGoogleAuthUrl;
              if (url != null) {
                authProvider.launchExternalUrl(url);
              }
            },
            child: const Text('Mở lại trình duyệt'),
          ),
          OutlinedButton(
            onPressed: () async {
              waitingDialogOpen = false;
              Navigator.pop(ctx);
              await authProvider.cancelGoogleSignIn();
            },
            child: const Text('Hủy'),
          ),
        ],
      ),
    ).then((_) {
      waitingDialogOpen = false;
    });

    final result = await authProvider.signInWithGoogleViaBrowser(
      webOrigin: _resolveWebOrigin(),
    );

    // Đóng dialog bằng rootNav đã capture trước khi kiểm tra mounted,
    // vì khi đăng nhập thành công AuthProvider đổi root sang MainNavScreen khiến LoginScreen unmount!
    if (waitingDialogOpen) {
      waitingDialogOpen = false;
      if (rootNav.mounted && rootNav.canPop()) {
        rootNav.pop();
      }
    }

    if (!mounted) return;

    if (!result.authenticated &&
        !result.cancelled &&
        result.message != null &&
        result.message!.isNotEmpty) {
      _showErrorSnackBar(result.message!);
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
              final next = urlController.text.trim();
              if (next.isNotEmpty) {
                ApiClient().updateBaseUrl(next);
              }
              Navigator.pop(ctx);
            },
            child: const Text('Áp dụng'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final authProvider = context.watch<AuthProvider>();
    final isWide = MediaQuery.sizeOf(context).width >= 820;

    return Scaffold(
      body: Container(
        decoration: const BoxDecoration(
          gradient: LinearGradient(
            begin: Alignment.topLeft,
            end: Alignment.bottomRight,
            colors: [
              Color(0xFFEDF3FF),
              AppColors.snow,
              Color(0xFFF9FBFF),
            ],
          ),
        ),
        child: SafeArea(
          child: Column(
            children: [
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 8, 16, 0),
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.end,
                  children: [
                    IconButton(
                      tooltip: 'Cấu hình địa chỉ Backend',
                      onPressed: _showServerSettingsDialog,
                      icon: const Icon(
                        Icons.settings_outlined,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ],
                ),
              ),
              Expanded(
                child: Center(
                  child: SingleChildScrollView(
                    padding: const EdgeInsets.fromLTRB(24, 4, 24, 28),
                    child: ConstrainedBox(
                      constraints: BoxConstraints(
                        maxWidth: isWide ? 480 : 440,
                      ),
                      child: Container(
                      padding: EdgeInsets.all(isWide ? 32 : 24),
                      decoration: BoxDecoration(
                        color: Colors.white,
                        borderRadius: BorderRadius.circular(24),
                        border: Border.all(color: AppColors.rule),
                        boxShadow: [
                          BoxShadow(
                            color: AppColors.navy.withValues(alpha: 0.06),
                            blurRadius: 28,
                            offset: const Offset(0, 12),
                          ),
                        ],
                      ),
                      child: Form(
                        key: _formKey,
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.stretch,
                          children: [
                            Center(
                              child: CampusJobLogo(size: 52),
                            ),
                            const SizedBox(height: 16),
                            const Text(
                              'Dành cho Người tìm kiếm việc làm & Nhà tuyển dụng',
                              textAlign: TextAlign.center,
                              style: TextStyle(
                                fontSize: 13.5,
                                fontWeight: FontWeight.w600,
                                color: AppColors.textSecondary,
                              ),
                            ),
                            const SizedBox(height: 14),
                            Wrap(
                              alignment: WrapAlignment.center,
                              spacing: 8,
                              runSpacing: 6,
                              children: const [
                                _RoleBadgeChip(
                                  icon: Icons.school_rounded,
                                  label: 'Sinh viên tìm việc',
                                  bg: AppColors.sky,
                                  fg: AppColors.primary,
                                ),
                                _RoleBadgeChip(
                                  icon: Icons.business_center_rounded,
                                  label: 'Nhà tuyển dụng',
                                  bg: AppColors.butter,
                                  fg: AppColors.navy,
                                ),
                              ],
                            ),
                            const SizedBox(height: 24),
                            if (authProvider.errorMessage != null) ...[
                              _buildErrorBanner(context, authProvider),
                            ],
                            CustomTextField(
                              controller: _usernameController,
                              label: 'Tên đăng nhập hoặc Email',
                              hint: 'Nhập tên đăng nhập hoặc email',
                              prefixIcon: Icons.person_outline_rounded,
                              keyboardType: TextInputType.emailAddress,
                              onChanged: (_) => authProvider.clearError(),
                              validator: (val) {
                                final v = val?.trim() ?? '';
                                if (v.isEmpty) {
                                  return 'Vui lòng nhập tên đăng nhập hoặc email';
                                }
                                if (v.contains('@') &&
                                    !RegExp(r'^[^\s@]+@[^\s@]+\.[^\s@]+$')
                                        .hasMatch(v)) {
                                  return 'Email không đúng định dạng';
                                }
                                return null;
                              },
                            ),
                            const SizedBox(height: 16),
                            CustomTextField(
                              controller: _passwordController,
                              label: 'Mật khẩu',
                              hint: 'Nhập mật khẩu của bạn',
                              prefixIcon: Icons.lock_outline_rounded,
                              obscureText: _obscurePassword,
                              onChanged: (_) => authProvider.clearError(),
                              suffixIcon: IconButton(
                                icon: Icon(
                                  _obscurePassword
                                      ? Icons.visibility_off_outlined
                                      : Icons.visibility_outlined,
                                  color: AppColors.textMuted,
                                ),
                                onPressed: () {
                                  setState(() {
                                    _obscurePassword = !_obscurePassword;
                                  });
                                },
                              ),
                              validator: (val) {
                                if (val == null || val.isEmpty) {
                                  return 'Vui lòng nhập mật khẩu của bạn';
                                }
                                return null;
                              },
                            ),
                            const SizedBox(height: 8),
                            Align(
                              alignment: Alignment.centerRight,
                              child: TextButton(
                                onPressed: () {
                                  Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) =>
                                          const ForgotPasswordScreen(),
                                    ),
                                  );
                                },
                                child: const Text('Quên mật khẩu?'),
                              ),
                            ),
                            const SizedBox(height: 10),
                            ElevatedButton(
                              onPressed:
                                  authProvider.isLoading ? null : _submitLogin,
                              child: authProvider.isLoading
                                  ? const SizedBox(
                                      width: 22,
                                      height: 22,
                                      child: CircularProgressIndicator(
                                        strokeWidth: 2.5,
                                        valueColor: AlwaysStoppedAnimation<Color>(
                                          Colors.white,
                                        ),
                                      ),
                                    )
                                  : const Text('Đăng nhập'),
                            ),
                            const SizedBox(height: 18),
                            Row(
                              children: const [
                                Expanded(child: Divider(color: AppColors.rule)),
                                Padding(
                                  padding: EdgeInsets.symmetric(horizontal: 12),
                                  child: Text(
                                    'HOẶC',
                                    style: TextStyle(
                                      fontSize: 11,
                                      fontWeight: FontWeight.w700,
                                      letterSpacing: 1.0,
                                      color: AppColors.textMuted,
                                    ),
                                  ),
                                ),
                                Expanded(child: Divider(color: AppColors.rule)),
                              ],
                            ),
                            const SizedBox(height: 16),
                            Container(
                              decoration: BoxDecoration(
                                borderRadius: BorderRadius.circular(14),
                                boxShadow: [
                                  BoxShadow(
                                    color: AppColors.navy.withValues(alpha: 0.04),
                                    blurRadius: 10,
                                    offset: const Offset(0, 3),
                                  ),
                                ],
                              ),
                              child: OutlinedButton(
                                key: const Key('google_signin_button'),
                                onPressed: authProvider.isLoading
                                    ? null
                                    : _submitGoogleLogin,
                                style: OutlinedButton.styleFrom(
                                  minimumSize: const Size.fromHeight(48),
                                  padding: const EdgeInsets.symmetric(
                                    horizontal: 18,
                                    vertical: 12,
                                  ),
                                  side: const BorderSide(
                                    color: Color(0xFFDADCE0),
                                    width: 1.2,
                                  ),
                                  backgroundColor: Colors.white,
                                  foregroundColor: AppColors.navy,
                                  shape: RoundedRectangleBorder(
                                    borderRadius: BorderRadius.circular(14),
                                  ),
                                ),
                                child: const Row(
                                  mainAxisAlignment: MainAxisAlignment.center,
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    _GoogleGLogo(size: 20),
                                    SizedBox(width: 11),
                                    Text(
                                      'Đăng nhập bằng Google',
                                      style: TextStyle(
                                        fontSize: 14,
                                        fontWeight: FontWeight.w700,
                                        color: AppColors.navy,
                                        letterSpacing: 0.1,
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                            const SizedBox(height: 20),
                            Wrap(
                              alignment: WrapAlignment.center,
                              crossAxisAlignment: WrapCrossAlignment.center,
                              spacing: 4,
                              runSpacing: 4,
                              children: [
                                const Text(
                                  'Chưa có tài khoản?',
                                  style: TextStyle(
                                    fontSize: 13.5,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                                TextButton(
                                  style: TextButton.styleFrom(
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 6,
                                      vertical: 2,
                                    ),
                                    minimumSize: Size.zero,
                                    tapTargetSize:
                                        MaterialTapTargetSize.shrinkWrap,
                                  ),
                                  onPressed: () {
                                    Navigator.push(
                                      context,
                                      MaterialPageRoute(
                                        builder: (_) => const RegisterScreen(),
                                      ),
                                    );
                                  },
                                  child: const Text(
                                    'Đăng ký ngay',
                                    style: TextStyle(
                                      fontSize: 13.5,
                                      fontWeight: FontWeight.w700,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                            const SizedBox(height: 12),
                            OutlinedButton.icon(
                              key: const Key('guest_browse_button'),
                              onPressed: authProvider.isLoading
                                  ? null
                                  : () => context
                                      .read<AuthProvider>()
                                      .enterGuestMode(),
                              style: OutlinedButton.styleFrom(
                                foregroundColor: AppColors.primary,
                                side: const BorderSide(color: AppColors.rule),
                                minimumSize: const Size.fromHeight(44),
                              ),
                              icon: const Icon(Icons.explore_outlined, size: 18),
                              label: const Text(
                                'Khám phá việc làm (Chế độ Khách)',
                                style: TextStyle(
                                  fontSize: 13.5,
                                  fontWeight: FontWeight.w700,
                                ),
                              ),
                            ),
                            const SizedBox(height: 10),
                            const Text(
                              'Manager & System Admin vui lòng đăng nhập trên Web App.',
                              textAlign: TextAlign.center,
                              style: TextStyle(
                                fontSize: 11.5,
                                color: AppColors.textMuted,
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                ),
              ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _buildErrorBanner(BuildContext context, AuthProvider authProvider) {
    final msg = authProvider.errorMessage ?? '';
    final lowerMsg = msg.toLowerCase();
    final isNotActivated = lowerMsg.contains('chưa được kích hoạt') ||
        lowerMsg.contains('not activated');
    final typedEmail = _usernameController.text.trim();
    final prefilledEmail = typedEmail.contains('@') ? typedEmail : '';

    return Container(
      padding: const EdgeInsets.all(12),
      margin: const EdgeInsets.only(bottom: 16),
      decoration: BoxDecoration(
        color: AppColors.errorLight,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(
          color: AppColors.error.withValues(alpha: 0.35),
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Icon(
                Icons.error_outline_rounded,
                color: AppColors.error,
                size: 20,
              ),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  msg,
                  style: const TextStyle(
                    color: AppColors.error,
                    fontSize: 13,
                    fontWeight: FontWeight.w600,
                  ),
                ),
              ),
            ],
          ),
          if (isNotActivated) ...[
            const SizedBox(height: 8),
            Align(
              alignment: Alignment.centerRight,
              child: TextButton.icon(
                style: TextButton.styleFrom(
                  foregroundColor: AppColors.primary,
                  padding: const EdgeInsets.symmetric(
                    horizontal: 10,
                    vertical: 4,
                  ),
                  minimumSize: Size.zero,
                  tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                ),
                onPressed: authProvider.isLoading
                    ? null
                    : () {
                        authProvider.clearError();
                        Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) =>
                                VerifyEmailOtpScreen(email: prefilledEmail),
                          ),
                        );
                      },
                icon: const Icon(Icons.mark_email_read_outlined, size: 16),
                label: const Text(
                  'Kích hoạt tài khoản bằng OTP',
                  style: TextStyle(fontWeight: FontWeight.w700, fontSize: 12.5),
                ),
              ),
            ),
          ],
        ],
      ),
    );
  }
}

class _RoleBadgeChip extends StatelessWidget {
  final IconData icon;
  final String label;
  final Color bg;
  final Color fg;

  const _RoleBadgeChip({
    required this.icon,
    required this.label,
    required this.bg,
    required this.fg,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(20),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 14, color: fg),
          const SizedBox(width: 5),
          Text(
            label,
            style: TextStyle(
              fontSize: 12,
              fontWeight: FontWeight.w700,
              color: fg,
            ),
          ),
        ],
      ),
    );
  }
}

class _GoogleGLogo extends StatelessWidget {
  final double size;

  const _GoogleGLogo({this.size = 20});

  @override
  Widget build(BuildContext context) {
    return CustomPaint(
      size: Size.square(size),
      painter: _GoogleGPainter(),
    );
  }
}

class _GoogleGPainter extends CustomPainter {
  @override
  void paint(Canvas canvas, Size size) {
    final w = size.width;
    final h = size.height;
    final stroke = w * 0.21;
    final radius = (math.min(w, h) - stroke) / 2;
    final center = Offset(w / 2, h / 2);
    final rect = Rect.fromCircle(center: center, radius: radius);

    final paint = Paint()
      ..style = PaintingStyle.stroke
      ..strokeWidth = stroke
      ..strokeCap = StrokeCap.butt;

    // Red top-right/top-left arc
    paint.color = const Color(0xFFEA4335);
    canvas.drawArc(rect, -math.pi * 0.85, math.pi * 0.63, false, paint);

    // Yellow left arc
    paint.color = const Color(0xFFFBBC05);
    canvas.drawArc(rect, math.pi * 0.72, math.pi * 0.43, false, paint);

    // Green bottom arc
    paint.color = const Color(0xFF34A853);
    canvas.drawArc(rect, math.pi * 0.14, math.pi * 0.58, false, paint);

    // Blue right arc
    paint.color = const Color(0xFF4285F4);
    canvas.drawArc(rect, -0.05, math.pi * 0.30, false, paint);

    // Blue horizontal bar inside G
    final barPaint = Paint()
      ..color = const Color(0xFF4285F4)
      ..style = PaintingStyle.fill;
    final barTop = h / 2 - stroke * 0.45;
    final barHeight = stroke * 0.92;
    canvas.drawRRect(
      RRect.fromRectAndRadius(
        Rect.fromLTWH(w * 0.5, barTop, w * 0.48, barHeight),
        Radius.circular(barHeight * 0.25),
      ),
      barPaint,
    );
  }

  @override
  bool shouldRepaint(covariant CustomPainter oldDelegate) => false;
}

class _GoogleRegisterDialog extends StatefulWidget {
  final String ticket;
  final String? bindingToken;
  final String email;
  final String initialFullName;

  const _GoogleRegisterDialog({
    required this.ticket,
    this.bindingToken,
    required this.email,
    required this.initialFullName,
  });

  @override
  State<_GoogleRegisterDialog> createState() => _GoogleRegisterDialogState();
}

class _GoogleRegisterDialogState extends State<_GoogleRegisterDialog> {
  late final TextEditingController _nameController;
  bool _agreeTerms = true;
  bool _submitting = false;
  String? _localError;

  @override
  void initState() {
    super.initState();
    _nameController = TextEditingController(text: widget.initialFullName);
  }

  @override
  void dispose() {
    _nameController.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    final trimmedName = _nameController.text.trim();
    if (trimmedName.isEmpty) {
      setState(() => _localError = 'Vui lòng nhập họ và tên.');
      return;
    }
    if (!_agreeTerms) {
      setState(
        () => _localError = 'Bạn cần đồng ý với điều khoản dịch vụ để tiếp tục.',
      );
      return;
    }

    setState(() {
      _submitting = true;
      _localError = null;
    });

    final res = await context.read<AuthProvider>().completeGoogleSignInWithResult(
          ticket: widget.ticket,
          bindingToken: widget.bindingToken,
          fullName: trimmedName,
          agreeTerms: _agreeTerms,
        );
    if (!mounted) return;

    if (res.status == 'AUTHENTICATED' || res.status == 'VERIFY_EMAIL') {
      Navigator.pop(
        context,
        (status: res.status, email: res.email ?? widget.email),
      );
    } else {
      setState(() {
        _submitting = false;
        _localError = res.message ?? 'Không thể hoàn tất đăng ký Google.';
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(22)),
      title: const Text(
        'Hoàn tất đăng ký CampusJob',
        style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800),
      ),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            const Text(
              'Tài khoản Google này chưa đăng ký trên CampusJob. Xác nhận thông tin để tạo tài khoản Sinh viên tìm việc.',
              style: TextStyle(fontSize: 13, color: AppColors.textSecondary),
            ),
            if (widget.email.isNotEmpty) ...[
              const SizedBox(height: 12),
              Container(
                padding: const EdgeInsets.symmetric(
                  horizontal: 12,
                  vertical: 9,
                ),
                decoration: BoxDecoration(
                  color: AppColors.sky,
                  borderRadius: BorderRadius.circular(12),
                ),
                child: Row(
                  children: [
                    const Icon(
                      Icons.mail_outline_rounded,
                      size: 16,
                      color: AppColors.primary,
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Text(
                        widget.email,
                        style: const TextStyle(
                          fontSize: 13,
                          fontWeight: FontWeight.w700,
                          color: AppColors.navy,
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ],
            const SizedBox(height: 14),
            TextField(
              controller: _nameController,
              enabled: !_submitting,
              decoration: const InputDecoration(
                labelText: 'Họ và tên *',
                hintText: 'Nhập họ và tên của bạn',
                prefixIcon: Icon(Icons.badge_outlined),
              ),
            ),
            const SizedBox(height: 10),
            CheckboxListTile(
              contentPadding: EdgeInsets.zero,
              controlAffinity: ListTileControlAffinity.leading,
              value: _agreeTerms,
              onChanged: _submitting
                  ? null
                  : (val) => setState(() {
                        _agreeTerms = val ?? false;
                        _localError = null;
                      }),
              title: const Text(
                'Tôi đồng ý với Điều khoản dịch vụ và Chính sách bảo mật của CampusJob.',
                style: TextStyle(fontSize: 12.5),
              ),
            ),
            if (_localError != null) ...[
              const SizedBox(height: 6),
              Text(
                _localError!,
                style: const TextStyle(
                  fontSize: 12.5,
                  color: AppColors.error,
                  fontWeight: FontWeight.w600,
                ),
              ),
            ],
          ],
        ),
      ),
      actions: [
        TextButton(
          onPressed: _submitting ? null : () => Navigator.pop(context),
          child: const Text('Hủy'),
        ),
        ElevatedButton(
          onPressed: _submitting ? null : _submit,
          child: _submitting
              ? const SizedBox(
                  width: 18,
                  height: 18,
                  child: CircularProgressIndicator(
                    strokeWidth: 2,
                    color: Colors.white,
                  ),
                )
              : const Text('Hoàn tất đăng ký'),
        ),
      ],
    );
  }
}

class _GoogleLinkAccountDialog extends StatefulWidget {
  final String ticket;
  final String? bindingToken;
  final String email;

  const _GoogleLinkAccountDialog({
    required this.ticket,
    this.bindingToken,
    required this.email,
  });

  @override
  State<_GoogleLinkAccountDialog> createState() =>
      _GoogleLinkAccountDialogState();
}

class _GoogleLinkAccountDialogState extends State<_GoogleLinkAccountDialog> {
  final _passwordController = TextEditingController();
  bool _obscure = true;
  bool _submitting = false;
  String? _localError;

  @override
  void dispose() {
    _passwordController.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    final pwd = _passwordController.text;
    if (pwd.isEmpty) {
      setState(() => _localError = 'Vui lòng nhập mật khẩu CampusJob.');
      return;
    }

    setState(() {
      _submitting = true;
      _localError = null;
    });

    final res = await context.read<AuthProvider>().completeGoogleSignInWithResult(
          ticket: widget.ticket,
          bindingToken: widget.bindingToken,
          password: pwd,
          agreeTerms: true,
        );
    if (!mounted) return;

    if (res.status == 'AUTHENTICATED') {
      Navigator.pop(context);
    } else {
      setState(() {
        _submitting = false;
        _localError =
            res.message ?? 'Mật khẩu không đúng hoặc không thể liên kết.';
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(22)),
      title: const Text(
        'Liên kết tài khoản Google',
        style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800),
      ),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(
              'Email ${widget.email} đã tồn tại trên CampusJob. Nhập mật khẩu CampusJob hiện tại một lần để liên kết với Google.',
              style: const TextStyle(
                fontSize: 13,
                color: AppColors.textSecondary,
              ),
            ),
            const SizedBox(height: 14),
            TextField(
              controller: _passwordController,
              enabled: !_submitting,
              obscureText: _obscure,
              decoration: InputDecoration(
                labelText: 'Mật khẩu CampusJob *',
                hintText: 'Nhập mật khẩu hiện tại',
                prefixIcon: const Icon(Icons.lock_outline_rounded),
                suffixIcon: IconButton(
                  icon: Icon(
                    _obscure
                        ? Icons.visibility_off_outlined
                        : Icons.visibility_outlined,
                  ),
                  onPressed: () => setState(() => _obscure = !_obscure),
                ),
              ),
            ),
            if (_localError != null) ...[
              const SizedBox(height: 8),
              Text(
                _localError!,
                style: const TextStyle(
                  fontSize: 12.5,
                  color: AppColors.error,
                  fontWeight: FontWeight.w600,
                ),
              ),
            ],
          ],
        ),
      ),
      actions: [
        TextButton(
          onPressed: _submitting ? null : () => Navigator.pop(context),
          child: const Text('Hủy'),
        ),
        ElevatedButton(
          onPressed: _submitting ? null : _submit,
          child: _submitting
              ? const SizedBox(
                  width: 18,
                  height: 18,
                  child: CircularProgressIndicator(
                    strokeWidth: 2,
                    color: Colors.white,
                  ),
                )
              : const Text('Xác nhận liên kết'),
        ),
      ],
    );
  }
}
