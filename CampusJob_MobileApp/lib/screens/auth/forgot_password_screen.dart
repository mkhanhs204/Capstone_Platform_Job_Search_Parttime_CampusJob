import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../providers/auth_provider.dart';
import '../../widgets/custom_text_field.dart';

class ForgotPasswordScreen extends StatefulWidget {
  const ForgotPasswordScreen({super.key});

  @override
  State<ForgotPasswordScreen> createState() => _ForgotPasswordScreenState();
}

class _ForgotPasswordScreenState extends State<ForgotPasswordScreen> {
  final _formKey = GlobalKey<FormState>();
  final _emailController = TextEditingController();
  final _otpController = TextEditingController();
  final _newPassController = TextEditingController();
  final _confirmPassController = TextEditingController();

  bool _otpSent = false;
  bool _obscure = true;
  bool _obscureConfirm = true;
  int _resendCooldown = 0;
  Timer? _cooldownTimer;

  void _startCooldown() {
    _cooldownTimer?.cancel();
    setState(() => _resendCooldown = 60);
    _cooldownTimer = Timer.periodic(const Duration(seconds: 1), (t) {
      if (!mounted) {
        t.cancel();
        return;
      }
      if (_resendCooldown <= 1) {
        t.cancel();
        setState(() => _resendCooldown = 0);
      } else {
        setState(() => _resendCooldown--);
      }
    });
  }

  @override
  void dispose() {
    _cooldownTimer?.cancel();
    _emailController.dispose();
    _otpController.dispose();
    _newPassController.dispose();
    _confirmPassController.dispose();
    super.dispose();
  }

  void _sendOtp() async {
    if (!_otpSent && !_formKey.currentState!.validate()) return;
    final auth = context.read<AuthProvider>();
    final ok = await auth.forgotPassword(_emailController.text);
    if (!mounted) return;
    if (ok) {
      setState(() => _otpSent = true);
      _startCooldown();
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            'Nếu email ${_emailController.text.trim()} tồn tại và đã kích hoạt, mã OTP khôi phục đã được gửi tới hộp thư.',
          ),
          backgroundColor: AppColors.success,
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

  void _resetPassword() async {
    if (!_formKey.currentState!.validate()) return;
    final auth = context.read<AuthProvider>();
    final ok = await auth.resetPassword(
      email: _emailController.text,
      otpCode: _otpController.text,
      newPassword: _newPassController.text,
      confirmNewPassword: _confirmPassController.text,
    );
    if (!mounted) return;
    if (ok) {
      showDialog(
        context: context,
        barrierDismissible: false,
        builder: (ctx) => AlertDialog(
          title: const Text('Đặt lại mật khẩu thành công'),
          content: const Text(
              'Bạn có thể đăng nhập bằng mật khẩu mới ngay bây giờ.'),
          actions: [
            ElevatedButton(
              onPressed: () {
                Navigator.pop(ctx);
                Navigator.pop(context);
              },
              child: const Text('Quay lại đăng nhập'),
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

  @override
  Widget build(BuildContext context) {
    final auth = context.watch<AuthProvider>();

    return Scaffold(
      backgroundColor: AppColors.snow,
      appBar: AppBar(title: const Text('Khôi phục mật khẩu')),
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 480),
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
                      Text(
                        _otpSent ? 'Đặt lại mật khẩu mới' : 'Quên mật khẩu?',
                        style: const TextStyle(
                          fontSize: 20,
                          fontWeight: FontWeight.w700,
                          color: AppColors.textPrimary,
                        ),
                      ),
                      const SizedBox(height: 6),
                      Text(
                        _otpSent
                            ? 'Nhập mã OTP đã gửi về email và đặt mật khẩu mới cho tài khoản.'
                            : 'Nhập địa chỉ email đăng ký CampusJob để nhận mã OTP đặt lại mật khẩu.',
                        style: const TextStyle(
                          color: AppColors.textSecondary,
                          fontSize: 13.5,
                        ),
                      ),
                      const SizedBox(height: 20),
                      CustomTextField(
                        controller: _emailController,
                        label: 'Email',
                        hint: 'vd: account@campus.edu.vn',
                        prefixIcon: Icons.email_outlined,
                        keyboardType: TextInputType.emailAddress,
                        enabled: !_otpSent,
                        validator: (v) {
                          final trimmed = v?.trim() ?? '';
                          if (trimmed.isEmpty) {
                            return 'Vui lòng nhập email';
                          }
                          if (trimmed.length > 100) {
                            return 'Email không vượt quá 100 ký tự';
                          }
                          if (!RegExp(r'^[^\s@]+@[^\s@]+\.[^\s@]+$')
                              .hasMatch(trimmed)) {
                            return 'Email không đúng định dạng';
                          }
                          return null;
                        },
                      ),
                      if (_otpSent) ...[
                        const SizedBox(height: 14),
                        CustomTextField(
                          controller: _otpController,
                          label: 'Mã OTP (6 chữ số)',
                          hint: 'Nhập mã 6 chữ số',
                          prefixIcon: Icons.pin_outlined,
                          keyboardType: TextInputType.number,
                          inputFormatters: [
                            FilteringTextInputFormatter.digitsOnly,
                            LengthLimitingTextInputFormatter(6),
                          ],
                          validator: (v) {
                            final clean = v?.trim() ?? '';
                            if (!RegExp(r'^\d{6}$').hasMatch(clean)) {
                              return 'Mã OTP phải gồm đúng 6 chữ số';
                            }
                            return null;
                          },
                        ),
                        const SizedBox(height: 14),
                        CustomTextField(
                          controller: _newPassController,
                          label: 'Mật khẩu mới',
                          hint: 'Tối thiểu 8 ký tự, gồm số và ký tự đặc biệt',
                          prefixIcon: Icons.lock_outline,
                          obscureText: _obscure,
                          onChanged: (_) => setState(() {}),
                          suffixIcon: IconButton(
                            icon: Icon(
                              _obscure
                                  ? Icons.visibility_off_outlined
                                  : Icons.visibility_outlined,
                            ),
                            onPressed: () =>
                                setState(() => _obscure = !_obscure),
                          ),
                          validator: (v) {
                            if (v == null ||
                                v.length < 8 ||
                                v.length > 128 ||
                                !RegExp(r'\d').hasMatch(v) ||
                                !RegExp(r'[^\p{L}\p{N}]', unicode: true)
                                    .hasMatch(v)) {
                              return 'Mật khẩu cần >=8 ký tự, gồm chữ số và ký tự đặc biệt';
                            }
                            return null;
                          },
                        ),
                        const SizedBox(height: 8),
                        Builder(builder: (context) {
                          final pw = _newPassController.text;
                          final hasLen = pw.length >= 8;
                          final hasDigit = RegExp(r'\d').hasMatch(pw);
                          final hasSpecial =
                              RegExp(r'[^\p{L}\p{N}]', unicode: true)
                                  .hasMatch(pw);
                          final score = (hasLen ? 1 : 0) +
                              (hasDigit ? 1 : 0) +
                              (hasSpecial ? 1 : 0);
                          final strengthLabel = score == 3
                              ? 'Mạnh'
                              : score == 2
                                  ? 'Trung bình'
                                  : 'Yếu';
                          final strengthColor = score == 3
                              ? AppColors.success
                              : score == 2
                                  ? AppColors.warning
                                  : AppColors.error;
                          return Container(
                            padding: const EdgeInsets.all(10),
                            decoration: BoxDecoration(
                              color: AppColors.snow,
                              borderRadius: BorderRadius.circular(10),
                              border: Border.all(color: AppColors.divider),
                            ),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Row(
                                  mainAxisAlignment:
                                      MainAxisAlignment.spaceBetween,
                                  children: [
                                    const Text(
                                      'Độ mạnh mật khẩu:',
                                      style: TextStyle(
                                          fontSize: 11.5,
                                          fontWeight: FontWeight.w600),
                                    ),
                                    Text(
                                      strengthLabel,
                                      style: TextStyle(
                                        fontSize: 11.5,
                                        fontWeight: FontWeight.w800,
                                        color: strengthColor,
                                      ),
                                    ),
                                  ],
                                ),
                                const SizedBox(height: 6),
                                Row(
                                  children: [
                                    for (int i = 0; i < 3; i++)
                                      Expanded(
                                        child: Container(
                                          height: 4,
                                          margin: EdgeInsets.only(
                                              right: i < 2 ? 4 : 0),
                                          decoration: BoxDecoration(
                                            color: i < score
                                                ? strengthColor
                                                : AppColors.divider,
                                            borderRadius:
                                                BorderRadius.circular(4),
                                          ),
                                        ),
                                      ),
                                  ],
                                ),
                                const SizedBox(height: 8),
                                for (final rule in [
                                  (hasLen, 'Ít nhất 8 ký tự'),
                                  (hasDigit, 'Có ít nhất 1 chữ số'),
                                  (
                                    hasSpecial,
                                    'Có ít nhất 1 ký tự đặc biệt (@, #, \$, !...)'
                                  ),
                                ])
                                  Row(
                                    children: [
                                      Icon(
                                        rule.$1
                                            ? Icons.check_circle_rounded
                                            : Icons.radio_button_unchecked,
                                        size: 14,
                                        color: rule.$1
                                            ? AppColors.success
                                            : AppColors.textMuted,
                                      ),
                                      const SizedBox(width: 6),
                                      Text(
                                        rule.$2,
                                        style: TextStyle(
                                          fontSize: 11.5,
                                          color: rule.$1
                                              ? AppColors.success
                                              : AppColors.textSecondary,
                                        ),
                                      ),
                                    ],
                                  ),
                              ],
                            ),
                          );
                        }),
                        const SizedBox(height: 14),
                        CustomTextField(
                          controller: _confirmPassController,
                          label: 'Xác nhận mật khẩu mới',
                          hint: 'Nhập lại mật khẩu mới',
                          prefixIcon: Icons.lock_clock_outlined,
                          obscureText: _obscureConfirm,
                          suffixIcon: IconButton(
                            icon: Icon(
                              _obscureConfirm
                                  ? Icons.visibility_off_outlined
                                  : Icons.visibility_outlined,
                            ),
                            onPressed: () => setState(
                                () => _obscureConfirm = !_obscureConfirm),
                          ),
                          validator: (v) {
                            if (v != _newPassController.text) {
                              return 'Mật khẩu xác nhận không khớp';
                            }
                            return null;
                          },
                        ),
                      ],
                      const SizedBox(height: 22),
                      ElevatedButton(
                        onPressed: auth.isLoading
                            ? null
                            : (_otpSent ? _resetPassword : _sendOtp),
                        child: auth.isLoading
                            ? const SizedBox(
                                width: 22,
                                height: 22,
                                child: CircularProgressIndicator(
                                  strokeWidth: 2.5,
                                  color: Colors.white,
                                ),
                              )
                            : Text(
                                _otpSent
                                    ? 'Xác nhận đổi mật khẩu'
                                    : 'Gửi mã OTP khôi phục',
                              ),
                      ),
                      if (_otpSent) ...[
                        const SizedBox(height: 8),
                        TextButton(
                          onPressed: (auth.isLoading || _resendCooldown > 0)
                              ? null
                              : _sendOtp,
                          child: Text(
                            _resendCooldown > 0
                                ? 'Gửi lại mã OTP (${_resendCooldown}s)'
                                : 'Gửi lại mã OTP',
                          ),
                        ),
                        TextButton(
                          onPressed: auth.isLoading
                              ? null
                              : () {
                                  _cooldownTimer?.cancel();
                                  setState(() {
                                    _otpSent = false;
                                    _resendCooldown = 0;
                                    _otpController.clear();
                                  });
                                },
                          child: const Text('Đổi email khác'),
                        ),
                      ],
                    ],
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
