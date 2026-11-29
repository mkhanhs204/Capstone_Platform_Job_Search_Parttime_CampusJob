import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';

import '../core/constants/app_colors.dart';
import '../models/application_model.dart';

class RecruiterContactActions extends StatelessWidget {
  final RecruiterApplicationContact contact;

  const RecruiterContactActions({super.key, required this.contact});

  Future<void> _open(BuildContext context, Uri uri) async {
    try {
      if (await launchUrl(uri, mode: LaunchMode.externalApplication)) return;
    } catch (_) {
      // The device may lack a supported phone or email handler.
    }
    if (!context.mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(content: Text('Không mở được ứng dụng liên lạc.')),
    );
  }

  @override
  Widget build(BuildContext context) {
    final phone = contact.phoneNumber ?? '';
    final email = contact.email ?? '';
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(
        color: AppColors.primary.withValues(alpha: 0.06),
        borderRadius: BorderRadius.circular(12),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text(
            'Liên hệ nhà tuyển dụng',
            style: TextStyle(fontWeight: FontWeight.w700, color: AppColors.navy),
          ),
          Wrap(
            spacing: 8,
            children: [
              if (phone.isNotEmpty)
                TextButton.icon(
                  onPressed: () => _open(context, Uri(scheme: 'tel', path: phone)),
                  icon: const Icon(Icons.phone_outlined, size: 16),
                  label: Text(phone),
                ),
              if (email.isNotEmpty)
                TextButton.icon(
                  onPressed: () => _open(context, Uri(scheme: 'mailto', path: email)),
                  icon: const Icon(Icons.email_outlined, size: 16),
                  label: Text(email, maxLines: 2, overflow: TextOverflow.ellipsis),
                ),
            ],
          ),
        ],
      ),
    );
  }
}
