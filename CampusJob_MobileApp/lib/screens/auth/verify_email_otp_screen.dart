import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../providers/auth_provider.dart';
import '../../widgets/custom_text_field.dart';

class VerifyEmailOtpScreen extends StatefulWidget {
  final String email;
  final int initialCooldownSeconds;

  const VerifyEmailOtpScreen({
    super.key,
    required this.email,
    this.initialCooldownSeconds = 0,
  });

  @override
  State<VerifyEmailOtpScreen> createState() => _VerifyEmailOtpScreenState();
}

class _VerifyEmailOtpScreenState extends State<VerifyEmailOtpScreen> {
  final _formKey = GlobalKey<FormState>();
  late final TextEditingController _emailController;
  final _otpController = TextEditingController();
  Timer? _cooldownTimer;
  int _resendCooldown = 0;

  bool get _hasPresetEmail => widget.email.trim().contains('@');

  @override
  void initState() {
    super.initState();
    _emailController = TextEditingController(text: widget.email.trim());
    if (widget.initialCooldownSeconds > 0) {
      _resendCooldown = widget.initialCooldownSeconds;
      _cooldownTimer = Timer.periodic(const Duration(seconds: 1), (timer) {
        if (!mounted) {
          timer.cancel();
          return;
        }
        if (_resendCooldown <= 1) {
          timer.cancel();
          setState(() => _resendCooldown = 0);
        } else {
          setState(() => _resendCooldown--);
        }
      });
    }
  }

  @override
  void dispose() {
    _cooldownTimer?.cancel();
    _emailController.dispose();
    _otpController.dispose();
    super.dispose();
  }

  void _startCooldown([int seconds = 60]) {
    _cooldownTimer?.cancel();
    setState(() => _resendCooldown = seconds);
    _cooldownTimer = Timer.periodic(const Duration(seconds: 1), (timer) {
      if (!mounted) {
        timer.cancel();
        return;
      }
      if (_resendCooldown <= 1) {
        timer.cancel();
        setState(() => _resendCooldown = 0);
      } else {
        setState(() => _resendCooldown--);
      }
    });
  }

  bool _isValidEmail(String raw) {
    return RegExp(r'^[^\s@]+@[^\s@]+\.[^\s@]+$').hasMatch(raw.trim());
  }

  void _verify() async {
    if (!_formKey.currentState!.validate()) return;
    final targetEmail = _emailController.text.trim();
    final auth = context.read<AuthProvider>();
    final ok = await auth.verifyEmailOtp(
      email: targetEmail,
      otpCode: _otpController.text.trim(),
    );
    if (!mounted) return;
    if (ok) {
      showDialog(
        context: context,
        barrierDismissible: false,
        builder: (ctx) => AlertDialog(
          title: const Text('Kích hoạt tài khoản thành công!'),
          content: const Text(
            'Email đã được xác thực. Bây giờ bạn có thể đăng nhập để sử dụng CampusJob.',
          ),
          actions: [
            ElevatedButton(
              onPressed: () {
                Navigator.pop(ctx);
                if (auth.isGuest) {
                  auth.exitGuestMode();
                }
                Navigator.of(context, rootNavigator: true)
                    .popUntil((route) => route.isFirst);
              },
              child: const Text('Về màn Đăng nhập'),
            ),
          ],
        ),
      );
    } else if (auth.errorMessage != null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(auth.errorMessage!),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  void _resend() async {
    final targetEmail = _emailController.text.trim();
    if (!_isValidEmail(targetEmail)) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Vui lòng nhập địa chỉ email hợp lệ trước khi gửi lại OTP.'),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }
    final auth = context.read<AuthProvider>();
    final ok = await auth.resendEmailOtp(targetEmail);
    if (!mounted) return;
    if (ok) {
      _startCooldown(60);
    }
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? 'Đã gửi lại mã OTP tới $targetEmail.'
              : (auth.errorMessage ?? 'Không thể gửi lại mã OTP.'),
        ),
        backgroundColor: ok ? AppColors.success : AppColors.error,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final auth = context.watch<AuthProvider>();
    return Scaffold(
      backgroundColor: AppColors.snow,
      appBar: AppBar(title: const Text('Xác thực Email OTP')),
      body: Center(
        child: SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 460),
            child: Container(
              padding: const EdgeInsets.all(24),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: BorderRadius.circular(22),
                border: Border.all(color: AppColors.rule),
              ),
              child: Form(
                key: _formKey,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Container(
                      padding: const EdgeInsets.all(14),
                      decoration: BoxDecoration(
                        color: AppColors.sky,
                        borderRadius: BorderRadius.circular(14),
                      ),
                      child: Row(
                        children: [
                          const Icon(Icons.mark_email_read_outlined,
                              color: AppColors.primary, size: 28),
                          const SizedBox(width: 12),
                          Expanded(
                            child: Text(
                              _hasPresetEmail
                                  ? 'Mã xác thực 6 chữ số đã được gửi tới:\n${widget.email.trim()}'
                                  : 'Nhập email đăng ký tài khoản và mã OTP 6 chữ số từ hộp thư của bạn.',
                              style: const TextStyle(
                                fontSize: 13,
                                color: AppColors.textPrimary,
                                fontWeight: FontWeight.w600,
                              ),
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(height: 16),
                    if (!_hasPresetEmail) ...[
                      CustomTextField(
                        controller: _emailController,
                        label: 'Email tài khoản *',
                        hint: 'VD: sinhvien@fpt.edu.vn',
                        prefixIcon: Icons.email_outlined,
                        keyboardType: TextInputType.emailAddress,
                        validator: (v) {
                          if (!_isValidEmail(v ?? '')) {
                            return 'Vui lòng nhập email hợp lệ';
                          }
                          return null;
                        },
                      ),
                      const SizedBox(height: 14),
                    ],
                    CustomTextField(
                      controller: _otpController,
                      label: 'Mã OTP 6 chữ số',
                      hint: 'Nhập mã 6 chữ số từ hộp thư',
                      prefixIcon: Icons.pin_outlined,
                      keyboardType: TextInputType.number,
                      inputFormatters: [
                        FilteringTextInputFormatter.digitsOnly,
                        LengthLimitingTextInputFormatter(6),
                      ],
                      validator: (v) {
                        final clean = v?.trim() ?? '';
                        if (!RegExp(r'^\d{6}$').hasMatch(clean)) {
                          return 'Vui lòng nhập đủ 6 chữ số OTP';
                        }
                        return null;
                      },
                    ),
                    const SizedBox(height: 20),
                    ElevatedButton(
                      onPressed: auth.isLoading ? null : _verify,
                      child: auth.isLoading
                          ? const SizedBox(
                              width: 22,
                              height: 22,
                              child: CircularProgressIndicator(
                                strokeWidth: 2.5,
                                color: Colors.white,
                              ),
                            )
                          : const Text('Xác nhận OTP'),
                    ),
                    const SizedBox(height: 12),
                    TextButton(
                      onPressed: (auth.isLoading || _resendCooldown > 0)
                          ? null
                          : _resend,
                      child: Text(
                        _resendCooldown > 0
                            ? 'Gửi lại mã OTP sau ${_resendCooldown}s'
                            : 'Chưa nhận được mã? Gửi lại OTP',
                      ),
                    ),
                    TextButton(
                      onPressed: auth.isLoading
                          ? null
                          : () => Navigator.maybePop(context),
                      child: const Text('Quay lại'),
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
