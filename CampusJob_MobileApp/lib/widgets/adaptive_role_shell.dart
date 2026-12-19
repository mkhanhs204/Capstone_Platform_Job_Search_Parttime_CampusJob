import 'package:flutter/material.dart';
import '../core/constants/app_colors.dart';
import '../models/user_model.dart';
import 'campusjob_logo.dart';

class RoleNavItem {
  final String label;
  final IconData icon;
  final IconData selectedIcon;
  final int badgeCount;

  const RoleNavItem({
    required this.label,
    required this.icon,
    required this.selectedIcon,
    this.badgeCount = 0,
  });
}

/// Shell điều hướng responsive theo Role (Mobile: NavigationBar đáy, Desktop/Tablet: Sidebar rail trái)
class AdaptiveRoleShell extends StatelessWidget {
  final UserAuthDto? user;
  final int currentIndex;
  final ValueChanged<int> onDestinationSelected;
  final List<RoleNavItem> items;
  final List<Widget> screens;
  final VoidCallback? onOpenNotifications;
  final int notificationUnreadCount;
  final VoidCallback? onGuestLogin;

  const AdaptiveRoleShell({
    super.key,
    required this.user,
    required this.currentIndex,
    required this.onDestinationSelected,
    required this.items,
    required this.screens,
    this.onOpenNotifications,
    this.notificationUnreadCount = 0,
    this.onGuestLogin,
  });

  @override
  Widget build(BuildContext context) {
    final isWide = MediaQuery.sizeOf(context).width >= 820;
    final isGuest = user == null;
    final isRecruiter = user?.isRecruiter ?? false;
    final roleLabel =
        isGuest ? 'Khách' : (isRecruiter ? 'Nhà tuyển dụng' : 'Sinh viên');
    final accentColor = isRecruiter ? const Color(0xFF2563EB) : AppColors.primary;

    if (!isWide) {
      return Scaffold(
        body: IndexedStack(
          index: currentIndex,
          children: screens,
        ),
        bottomNavigationBar: Container(
          decoration: BoxDecoration(
            color: Colors.white,
            border: Border(
              top: BorderSide(
                color: isRecruiter ? const Color(0xFFE5E7EB) : AppColors.rule,
              ),
            ),
          ),
          child: SafeArea(
            top: false,
            child: SizedBox(
              height: 64,
              child: Row(
                children: List.generate(items.length, (idx) {
                  final item = items[idx];
                  final selected = idx == currentIndex;
                  final inactiveColor = isRecruiter
                      ? const Color(0xFF64748B)
                      : AppColors.textSecondary;
                  final indicatorBg = isRecruiter
                      ? const Color(0xFFEFF6FF)
                      : AppColors.sky;

                  return Expanded(
                    child: InkWell(
                      onTap: () => onDestinationSelected(idx),
                      child: Padding(
                        padding: const EdgeInsets.symmetric(
                          horizontal: 2,
                          vertical: 6,
                        ),
                        child: Column(
                          mainAxisAlignment: MainAxisAlignment.center,
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            AnimatedContainer(
                              duration: const Duration(milliseconds: 180),
                              padding: const EdgeInsets.symmetric(
                                horizontal: 14,
                                vertical: 4,
                              ),
                              decoration: BoxDecoration(
                                color: selected
                                    ? indicatorBg
                                    : Colors.transparent,
                                borderRadius: BorderRadius.circular(12),
                              ),
                              child: _NavBadgeIcon(
                                icon: selected ? item.selectedIcon : item.icon,
                                count: item.badgeCount,
                                isSelected: selected,
                                accentColor: accentColor,
                              ),
                            ),
                            const SizedBox(height: 3),
                            SizedBox(
                              height: 15,
                              child: FittedBox(
                                fit: BoxFit.scaleDown,
                                child: Text(
                                  item.label,
                                  maxLines: 1,
                                  softWrap: false,
                                  textAlign: TextAlign.center,
                                  style: TextStyle(
                                    fontSize: 11,
                                    height: 1.15,
                                    fontWeight: selected
                                        ? FontWeight.w600
                                        : FontWeight.w500,
                                    color:
                                        selected ? accentColor : inactiveColor,
                                  ),
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  );
                }),
              ),
            ),
          ),
        ),
      );
    }

    // Desktop / Wide layout (Windows)
    final displayName = isGuest
        ? 'Khách tham quan'
        : ((user?.fullName?.isNotEmpty ?? false)
            ? user!.fullName!
            : (user?.username ?? 'CampusJob'));

    return Scaffold(
      backgroundColor: AppColors.snow,
      body: Row(
        children: [
          Container(
            width: 248,
            decoration: const BoxDecoration(
              color: Colors.white,
              border: Border(right: BorderSide(color: AppColors.rule)),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Padding(
                  padding: const EdgeInsets.fromLTRB(20, 22, 16, 16),
                  child: CampusJobLogo(
                    size: 36,
                    roleBadge: roleLabel,
                  ),
                ),
                const Divider(height: 1),
                const SizedBox(height: 10),
                Expanded(
                  child: ListView.separated(
                    padding: const EdgeInsets.symmetric(horizontal: 12),
                    itemCount: items.length,
                    separatorBuilder: (_, _) => const SizedBox(height: 4),
                    itemBuilder: (context, idx) {
                      final item = items[idx];
                      final isSelected = idx == currentIndex;
                      return Material(
                        color: isSelected ? accentColor : Colors.transparent,
                        borderRadius: BorderRadius.circular(14),
                        child: InkWell(
                          onTap: () => onDestinationSelected(idx),
                          borderRadius: BorderRadius.circular(14),
                          child: Padding(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 14,
                              vertical: 12,
                            ),
                            child: Row(
                              children: [
                                Icon(
                                  isSelected ? item.selectedIcon : item.icon,
                                  size: 20,
                                  color: isSelected
                                      ? Colors.white
                                      : AppColors.textSecondary,
                                ),
                                const SizedBox(width: 12),
                                Expanded(
                                  child: Text(
                                    item.label,
                                    style: TextStyle(
                                      fontSize: 13.5,
                                      fontWeight: isSelected
                                          ? FontWeight.w700
                                          : FontWeight.w600,
                                      color: isSelected
                                          ? Colors.white
                                          : AppColors.textPrimary,
                                    ),
                                  ),
                                ),
                                if (item.badgeCount > 0)
                                  Container(
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 7,
                                      vertical: 2,
                                    ),
                                    decoration: BoxDecoration(
                                      color: isSelected
                                          ? AppColors.sun
                                          : AppColors.error,
                                      borderRadius: BorderRadius.circular(10),
                                    ),
                                    child: Text(
                                      item.badgeCount > 99
                                          ? '99+'
                                          : '${item.badgeCount}',
                                      style: TextStyle(
                                        fontSize: 10.5,
                                        fontWeight: FontWeight.w800,
                                        color: isSelected
                                            ? AppColors.navy
                                            : Colors.white,
                                      ),
                                    ),
                                  ),
                              ],
                            ),
                          ),
                        ),
                      );
                    },
                  ),
                ),
                if (isGuest && onGuestLogin != null)
                  Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 12),
                    child: ElevatedButton.icon(
                      onPressed: onGuestLogin,
                      icon: const Icon(Icons.login_rounded, size: 18),
                      label: const Text('Đăng nhập'),
                    ),
                  )
                else if (onOpenNotifications != null)
                  Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 12),
                    child: OutlinedButton.icon(
                      onPressed: onOpenNotifications,
                      icon: const Icon(Icons.notifications_none_rounded, size: 18),
                      label: Row(
                        children: [
                          const Expanded(child: Text('Thông báo')),
                          if (notificationUnreadCount > 0)
                            Container(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 7, vertical: 2),
                              decoration: BoxDecoration(
                                color: AppColors.error,
                                borderRadius: BorderRadius.circular(10),
                              ),
                              child: Text(
                                '$notificationUnreadCount',
                                style: const TextStyle(
                                  color: Colors.white,
                                  fontSize: 10.5,
                                  fontWeight: FontWeight.w700,
                                ),
                              ),
                            ),
                        ],
                      ),
                    ),
                  ),
                const SizedBox(height: 10),
                const Divider(height: 1),
                Padding(
                  padding: const EdgeInsets.all(14),
                  child: Row(
                    children: [
                      CircleAvatar(
                        radius: 18,
                        backgroundColor: isRecruiter
                            ? AppColors.butter
                            : AppColors.primaryContainer,
                        child: Text(
                          displayName.characters.first.toUpperCase(),
                          style: TextStyle(
                            color: isRecruiter ? AppColors.navy : AppColors.primary,
                            fontWeight: FontWeight.w800,
                          ),
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Text(
                              displayName,
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(
                                fontSize: 13,
                                fontWeight: FontWeight.w700,
                                color: AppColors.textPrimary,
                              ),
                            ),
                            Text(
                              user?.email ?? '',
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(
                                fontSize: 11,
                                color: AppColors.textMuted,
                              ),
                            ),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
          Expanded(
            child: IndexedStack(
              index: currentIndex,
              children: screens,
            ),
          ),
        ],
      ),
    );
  }
}

class _NavBadgeIcon extends StatelessWidget {
  final IconData icon;
  final int count;
  final bool isSelected;
  final Color accentColor;

  const _NavBadgeIcon({
    required this.icon,
    required this.count,
    required this.isSelected,
    required this.accentColor,
  });

  @override
  Widget build(BuildContext context) {
    final baseIcon = Icon(
      icon,
      color: isSelected ? accentColor : AppColors.textSecondary,
    );
    if (count <= 0) return baseIcon;
    return Badge(
      label: Text(count > 99 ? '99+' : '$count'),
      backgroundColor: AppColors.error,
      textColor: Colors.white,
      child: baseIcon,
    );
  }
}

/// Khung giới hạn chiều rộng tối đa cho nội dung trên màn hình rộng Desktop
class ResponsiveContainer extends StatelessWidget {
  final Widget child;
  final double maxWidth;
  final EdgeInsetsGeometry? padding;

  const ResponsiveContainer({
    super.key,
    required this.child,
    this.maxWidth = 1040,
    this.padding,
  });

  @override
  Widget build(BuildContext context) {
    return Align(
      alignment: Alignment.topCenter,
      child: ConstrainedBox(
        constraints: BoxConstraints(maxWidth: maxWidth),
        child: padding != null ? Padding(padding: padding!, child: child) : child,
      ),
    );
  }
}
