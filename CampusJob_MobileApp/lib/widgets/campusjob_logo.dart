import 'package:flutter/material.dart';
import '../core/constants/app_colors.dart';

class CampusJobLogo extends StatelessWidget {
  final double size;
  final bool showWordmark;
  final bool lightText;
  final String? roleBadge;

  const CampusJobLogo({
    super.key,
    this.size = 38,
    this.showWordmark = true,
    this.lightText = false,
    this.roleBadge,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        ClipRRect(
          borderRadius: BorderRadius.circular(size * 0.28),
          child: Image.asset(
            'assets/images/campusjob_logo.png',
            width: size,
            height: size,
            fit: BoxFit.cover,
            errorBuilder: (_, _, _) => Container(
              width: size,
              height: size,
              decoration: BoxDecoration(
                gradient: const LinearGradient(
                  colors: [AppColors.primary, AppColors.navy],
                  begin: Alignment.topLeft,
                  end: Alignment.bottomRight,
                ),
                borderRadius: BorderRadius.circular(size * 0.28),
              ),
              child: Icon(
                Icons.work_rounded,
                color: Colors.white,
                size: size * 0.54,
              ),
            ),
          ),
        ),
        if (showWordmark) ...[
          SizedBox(width: size * 0.28),
          Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                'CampusJob',
                style: TextStyle(
                  fontSize: size * 0.5,
                  fontWeight: FontWeight.w800,
                  letterSpacing: -0.4,
                  color: lightText ? Colors.white : AppColors.navy,
                ),
              ),
              if (roleBadge != null && roleBadge!.isNotEmpty) ...[
                const SizedBox(height: 2),
                Container(
                  padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 2),
                  decoration: BoxDecoration(
                    color: lightText
                        ? Colors.white.withValues(alpha: 0.16)
                        : AppColors.sky,
                    borderRadius: BorderRadius.circular(6),
                  ),
                  child: Text(
                    roleBadge!,
                    style: TextStyle(
                      fontSize: 10,
                      fontWeight: FontWeight.w700,
                      color: lightText ? AppColors.sun : AppColors.primary,
                    ),
                  ),
                ),
              ],
            ],
          ),
        ],
      ],
    );
  }
}
