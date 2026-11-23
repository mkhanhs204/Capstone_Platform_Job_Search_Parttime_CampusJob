import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../core/constants/app_colors.dart';
import '../providers/auth_provider.dart';
import '../screens/auth/register_screen.dart';

/// Hiện hộp thoại nhắc Khách (Guest) đăng nhập hoặc đăng ký để dùng tính năng tương tác
Future<void> showGuestAuthPrompt(
  BuildContext context, {
  String actionLabel = 'thực hiện thao tác này',
}) async {
  await showDialog<void>(
    context: context,
    builder: (ctx) => AlertDialog(
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(20)),
      title: const Row(
        children: [
          Icon(Icons.lock_open_rounded, color: AppColors.primary),
          SizedBox(width: 8),
          Expanded(
            child: Text(
              'Yêu cầu đăng nhập',
              style: TextStyle(fontSize: 17, fontWeight: FontWeight.w800),
            ),
          ),
        ],
      ),
      content: Text(
        'Bạn đang xem ở chế độ Khách. Vui lòng đăng nhập hoặc tạo tài khoản CampusJob để $actionLabel.',
        style: const TextStyle(
          fontSize: 14,
          color: AppColors.textSecondary,
          height: 1.45,
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.pop(ctx),
          child: const Text('Để sau'),
        ),
        OutlinedButton(
          onPressed: () {
            Navigator.pop(ctx);
            Navigator.push(
              context,
              MaterialPageRoute(builder: (_) => const RegisterScreen()),
            );
          },
          child: const Text('Đăng ký'),
        ),
        ElevatedButton(
          onPressed: () {
            Navigator.pop(ctx);
            context.read<AuthProvider>().exitGuestMode();
            Navigator.of(context, rootNavigator: true)
                .popUntil((route) => route.isFirst);
          },
          child: const Text('Đăng nhập'),
        ),
      ],
    ),
  );
}
