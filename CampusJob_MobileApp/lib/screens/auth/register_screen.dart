import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../providers/auth_provider.dart';
import '../../widgets/custom_text_field.dart';
import 'verify_email_otp_screen.dart';

class RegisterScreen extends StatefulWidget {
  const RegisterScreen({super.key});

  @override
  State<RegisterScreen> createState() => _RegisterScreenState();
}

class _RegisterScreenState extends State<RegisterScreen> {
  final _formKey = GlobalKey<FormState>();
  final _fullNameController = TextEditingController();
  final _companyNameController = TextEditingController();
  final _usernameController = TextEditingController();
  final _emailController = TextEditingController();
  final _phoneController = TextEditingController();
  final _passwordController = TextEditingController();
  final _confirmPasswordController = TextEditingController();

  String _accountType = 'JOBSEEKER';
  bool _obscurePassword = true;
  bool _obscureConfirmPassword = true;
  bool _agreeTerms = false;
  late final TapGestureRecognizer _termsTapRecognizer;
  late final TapGestureRecognizer _privacyTapRecognizer;

  @override
  void initState() {
    super.initState();
    _termsTapRecognizer = TapGestureRecognizer()
      ..onTap = () => _openPolicyUrl('terms');
    _privacyTapRecognizer = TapGestureRecognizer()
      ..onTap = () => _openPolicyUrl('privacy');
  }

  void _openPolicyUrl(String slug) {
    final apiUri = Uri.tryParse(ApiClient().dio.options.baseUrl);
    final host =
        (apiUri != null && apiUri.host.isNotEmpty) ? apiUri.host : 'localhost';
    final url = 'http://$host:8443/#/info/$slug';
    context.read<AuthProvider>().launchExternalUrl(url);
  }

  @override
  void dispose() {
    _termsTapRecognizer.dispose();
    _privacyTapRecognizer.dispose();
    _fullNameController.dispose();
    _companyNameController.dispose();
    _usernameController.dispose();
    _emailController.dispose();
    _phoneController.dispose();
    _passwordController.dispose();
    _confirmPasswordController.dispose();
    super.dispose();
  }

  void _submitRegister() async {
    if (!_formKey.currentState!.validate()) return;
    if (!_agreeTerms) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Vui lòng đồng ý với điều khoản sử dụng CampusJob.'),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }

    final authProvider = context.read<AuthProvider>();
    final email = _emailController.text.trim();
    final cleanedPhone =
        _phoneController.text.trim().replaceAll(RegExp(r'[\s\-]'), '');
    final success = await authProvider.registerAccount(
      fullName: _fullNameController.text,
      username: _usernameController.text,
      email: email,
      phoneNumber: cleanedPhone,
      accountType: _accountType,
      companyName:
          _accountType == 'RECRUITER' ? _companyNameController.text : null,
      password: _passwordController.text,
      confirmPassword: _confirmPasswordController.text,
      agreeTerms: _agreeTerms,
    );

    if (!mounted) return;

    if (success) {
      Navigator.push(
        context,
        MaterialPageRoute(
          builder: (_) => VerifyEmailOtpScreen(
            email: email,
            initialCooldownSeconds: 60,
          ),
        ),
      );
    } else if (authProvider.errorMessage != null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(authProvider.errorMessage!),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final authProvider = context.watch<AuthProvider>();
    final isRecruiter = _accountType == 'RECRUITER';

    return Scaffold(
      backgroundColor: AppColors.snow,
      appBar: AppBar(
        title: const Text('Tạo tài khoản CampusJob'),
      ),
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 20),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 520),
              child: Container(
                padding: const EdgeInsets.all(24),
                decoration: BoxDecoration(
                  color: Colors.white,
                  borderRadius: BorderRadius.circular(22),
                  border: Border.all(color: AppColors.rule),
                ),
                child: Form(
                  key: _formKey,
                  autovalidateMode: AutovalidateMode.onUserInteraction,
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      const Text(
                        'Chọn loại tài khoản',
                        style: TextStyle(
                          fontSize: 15,
                          fontWeight: FontWeight.w700,
                          color: AppColors.textPrimary,
                        ),
                      ),
                      const SizedBox(height: 10),
                      IntrinsicHeight(
                        child: Row(
                          crossAxisAlignment: CrossAxisAlignment.stretch,
                          children: [
                            Expanded(
                              child: _RoleOptionCard(
                                title: 'Sinh viên',
                                subtitle: 'Tìm việc & lịch rảnh',
                                icon: Icons.school_rounded,
                                selected: !isRecruiter,
                                onTap: () =>
                                    setState(() => _accountType = 'JOBSEEKER'),
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: _RoleOptionCard(
                                title: 'Nhà tuyển dụng',
                                subtitle: 'Đăng tin & tuyển dụng',
                                icon: Icons.business_center_rounded,
                                selected: isRecruiter,
                                onTap: () =>
                                    setState(() => _accountType = 'RECRUITER'),
                              ),
                            ),
                          ],
                        ),
                      ),
                      const SizedBox(height: 20),
                      if (isRecruiter) ...[
                        CustomTextField(
                          controller: _companyNameController,
                          label: 'Tên doanh nghiệp / Cửa hàng',
                          hint: 'Nhập tên doanh nghiệp / cửa hàng',
                          prefixIcon: Icons.storefront_outlined,
                          validator: (v) {
                            if (_accountType == 'RECRUITER' &&
                                (v == null || v.trim().isEmpty)) {
                              return 'Vui lòng nhập tên công ty hoặc cửa hàng.';
                            }
                            return null;
                          },
                        ),
                        const SizedBox(height: 14),
                      ],
                      CustomTextField(
                        controller: _fullNameController,
                        label: isRecruiter ? 'Họ tên người đại diện' : 'Họ và tên',
                        hint: isRecruiter
                            ? 'Nhập họ tên người đại diện'
                            : 'Nhập họ và tên của bạn',
                        prefixIcon: Icons.badge_outlined,
                        validator: (v) {
                          final trimmed = v?.trim() ?? '';
                          if (trimmed.isEmpty) {
                            return 'Vui lòng nhập họ và tên.';
                          }
                          if (trimmed.length > 100) {
                            return 'Họ và tên không vượt quá 100 ký tự.';
                          }
                          return null;
                        },
                      ),
                      const SizedBox(height: 14),
                      CustomTextField(
                        controller: _usernameController,
                        label: 'Tên tài khoản',
                        hint: 'Nhập tên tài khoản của bạn',
                        prefixIcon: Icons.account_circle_outlined,
                        validator: (v) {
                          final trimmed = v?.trim() ?? '';
                          if (trimmed.isEmpty) {
                            return 'Vui lòng nhập tên đăng nhập.';
                          }
                          if (trimmed.length < 4 || trimmed.length > 30) {
                            return 'Tên đăng nhập phải từ 4–30 ký tự.';
                          }
                          if (!RegExp(r'^[a-zA-Z0-9_]+$').hasMatch(trimmed)) {
                            return 'Tên đăng nhập chỉ chứa chữ cái, số và dấu gạch dưới (_).';
                          }
                          return null;
                        },
                      ),
                      const SizedBox(height: 14),
                      CustomTextField(
                        controller: _emailController,
                        label: 'Email',
                        hint: 'Nhập email của bạn',
                        prefixIcon: Icons.email_outlined,
                        keyboardType: TextInputType.emailAddress,
                        validator: (v) {
                          final trimmed = v?.trim() ?? '';
                          if (trimmed.isEmpty) {
                            return 'Vui lòng nhập địa chỉ email.';
                          }
                          if (trimmed.length > 100) {
                            return 'Email không vượt quá 100 ký tự.';
                          }
                          if (!RegExp(r'^[^@\s]+@[^@\s]+\.[^@\s]+$')
                              .hasMatch(trimmed)) {
                            return 'Email không đúng định dạng.';
                          }
                          return null;
                        },
                      ),
                      const SizedBox(height: 14),
                      CustomTextField(
                        controller: _phoneController,
                        label: _accountType == 'RECRUITER'
                            ? 'Số điện thoại liên hệ *'
                            : 'Số điện thoại',
                        hint: 'VD: 0912345678',
                        prefixIcon: Icons.phone_outlined,
                        keyboardType: TextInputType.phone,
                        validator: (v) {
                          final cleaned = (v ?? '')
                              .trim()
                              .replaceAll(RegExp(r'[\s\-]'), '');
                          if (_accountType == 'RECRUITER' && cleaned.isEmpty) {
                            return 'Nhà tuyển dụng cần nhập số điện thoại liên hệ.';
                          }
                          if (cleaned.isNotEmpty &&
                              !RegExp(r'^(0|\+84)\d{9}$').hasMatch(cleaned)) {
                            return 'Số điện thoại không hợp lệ (10 chữ số, đầu 0 hoặc +84).';
                          }
                          return null;
                        },
                      ),
                      const SizedBox(height: 14),
                      CustomTextField(
                        controller: _passwordController,
                        label: 'Mật khẩu',
                        hint: 'Nhập mật khẩu của bạn',
                        prefixIcon: Icons.lock_outline,
                        obscureText: _obscurePassword,
                        suffixIcon: IconButton(
                          icon: Icon(
                            _obscurePassword
                                ? Icons.visibility_off_outlined
                                : Icons.visibility_outlined,
                          ),
                          onPressed: () {
                            setState(() {
                              _obscurePassword = !_obscurePassword;
                            });
                          },
                        ),
                        validator: (v) {
                          if (v == null || v.isEmpty) {
                            return 'Vui lòng nhập mật khẩu.';
                          }
                          if (v.length < 8 ||
                              !RegExp(r'\d').hasMatch(v) ||
                              !RegExp(r'[^A-Za-z0-9]').hasMatch(v)) {
                            return 'Mật khẩu cần >=8 ký tự, gồm chữ số và ký tự đặc biệt.';
                          }
                          return null;
                        },
                      ),
                      const SizedBox(height: 14),
                      CustomTextField(
                        controller: _confirmPasswordController,
                        label: 'Nhập lại mật khẩu',
                        hint: 'Nhập lại mật khẩu của bạn',
                        prefixIcon: Icons.lock_clock_outlined,
                        obscureText: _obscureConfirmPassword,
                        suffixIcon: IconButton(
                          icon: Icon(
                            _obscureConfirmPassword
                                ? Icons.visibility_off_outlined
                                : Icons.visibility_outlined,
                          ),
                          onPressed: () {
                            setState(() {
                              _obscureConfirmPassword =
                                  !_obscureConfirmPassword;
                            });
                          },
                        ),
                        validator: (v) {
                          if (v == null || v.isEmpty) {
                            return 'Vui lòng xác nhận mật khẩu.';
                          }
                          if (v != _passwordController.text) {
                            return 'Mật khẩu xác nhận chưa khớp.';
                          }
                          return null;
                        },
                      ),
                      const SizedBox(height: 12),
                      Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Checkbox(
                            value: _agreeTerms,
                            onChanged: (v) =>
                                setState(() => _agreeTerms = v ?? false),
                          ),
                          Expanded(
                            child: Padding(
                              padding: const EdgeInsets.only(top: 10),
                              child: RichText(
                                text: TextSpan(
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    height: 1.45,
                                    color: AppColors.textPrimary,
                                  ),
                                  children: [
                                    const TextSpan(text: 'Tôi đồng ý với '),
                                    TextSpan(
                                      text: 'Điều khoản sử dụng',
                                      recognizer: _termsTapRecognizer,
                                      style: const TextStyle(
                                        color: AppColors.primary,
                                        fontWeight: FontWeight.w700,
                                        decoration: TextDecoration.underline,
                                      ),
                                    ),
                                    const TextSpan(text: ' và '),
                                    TextSpan(
                                      text: 'Chính sách bảo mật',
                                      recognizer: _privacyTapRecognizer,
                                      style: const TextStyle(
                                        color: AppColors.primary,
                                        fontWeight: FontWeight.w700,
                                        decoration: TextDecoration.underline,
                                      ),
                                    ),
                                    const TextSpan(text: ' của CampusJob.'),
                                  ],
                                ),
                              ),
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 14),
                      ElevatedButton(
                        onPressed:
                            authProvider.isLoading ? null : _submitRegister,
                        child: authProvider.isLoading
                            ? const SizedBox(
                                width: 22,
                                height: 22,
                                child: CircularProgressIndicator(
                                  strokeWidth: 2.5,
                                  valueColor:
                                      AlwaysStoppedAnimation<Color>(Colors.white),
                                ),
                              )
                            : Text(
                                isRecruiter
                                    ? 'Đăng ký Nhà tuyển dụng'
                                    : 'Đăng ký Sinh viên',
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
    );
  }
}

class _RoleOptionCard extends StatelessWidget {
  final String title;
  final String subtitle;
  final IconData icon;
  final bool selected;
  final VoidCallback onTap;

  const _RoleOptionCard({
    required this.title,
    required this.subtitle,
    required this.icon,
    required this.selected,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(14),
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 160),
        padding: const EdgeInsets.all(14),
        decoration: BoxDecoration(
          color: selected ? AppColors.sky : AppColors.snow,
          borderRadius: BorderRadius.circular(14),
          border: Border.all(
            color: selected ? AppColors.primary : AppColors.rule,
            width: selected ? 1.8 : 1.1,
          ),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          mainAxisAlignment: MainAxisAlignment.spaceBetween,
          children: [
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Container(
                  padding: const EdgeInsets.all(7),
                  decoration: BoxDecoration(
                    color: selected
                        ? AppColors.primary.withValues(alpha: 0.14)
                        : Colors.white,
                    borderRadius: BorderRadius.circular(9),
                  ),
                  child: Icon(
                    icon,
                    size: 20,
                    color: selected ? AppColors.primary : AppColors.textSecondary,
                  ),
                ),
                if (selected)
                  const Icon(
                    Icons.check_circle_rounded,
                    size: 18,
                    color: AppColors.primary,
                  ),
              ],
            ),
            const SizedBox(height: 10),
            Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  title,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w800,
                    color: selected
                        ? AppColors.primaryDark
                        : AppColors.textPrimary,
                  ),
                ),
                const SizedBox(height: 3),
                Text(
                  subtitle,
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(
                    fontSize: 11.5,
                    height: 1.3,
                    color: AppColors.textSecondary,
                  ),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}
