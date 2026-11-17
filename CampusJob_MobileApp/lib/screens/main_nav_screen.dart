import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../providers/application_provider.dart';
import '../providers/auth_provider.dart';
import '../providers/notification_provider.dart';
import '../providers/recruiter_provider.dart';
import '../widgets/adaptive_role_shell.dart';
import 'applications/my_applications_screen.dart';
import 'community/community_feed_screen.dart';
import 'guest/guest_portal_screen.dart';
import 'jobs/job_discovery_screen.dart';
import 'notifications/notifications_screen.dart';
import 'profile/profile_screen.dart';
import 'recruiter/recruiter_account_screen.dart';
import 'recruiter/recruiter_candidates_screen.dart';
import 'recruiter/recruiter_dashboard_screen.dart';
import 'recruiter/recruiter_jobs_screen.dart';
import 'schedule/weekly_schedule_screen.dart';

class MainNavScreen extends StatefulWidget {
  const MainNavScreen({super.key});

  @override
  State<MainNavScreen> createState() => _MainNavScreenState();
}

class _MainNavScreenState extends State<MainNavScreen> {
  int _currentIndex = 0;
  String? _lastRole;

  @override
  Widget build(BuildContext context) {
    final authProvider = context.watch<AuthProvider>();
    final user = authProvider.currentUser;
    final unreadNotif = context.watch<NotificationProvider>().unreadCount;
    final isGuest = user == null;
    final isRecruiter = user?.isRecruiter ?? false;
    final roleKey = isGuest
        ? 'GUEST'
        : (isRecruiter ? 'RECRUITER' : 'JOBSEEKER');

    if (_lastRole != null && _lastRole != roleKey && _currentIndex != 0) {
      _currentIndex = 0;
    }
    _lastRole = roleKey;

    late final List<RoleNavItem> navItems;
    late final List<Widget> screens;

    if (isGuest) {
      navItems = const [
        RoleNavItem(
          label: 'Khám phá',
          icon: Icons.explore_outlined,
          selectedIcon: Icons.explore_rounded,
        ),
        RoleNavItem(
          label: 'Cộng đồng',
          icon: Icons.forum_outlined,
          selectedIcon: Icons.forum_rounded,
        ),
        RoleNavItem(
          label: 'Tuyển dụng',
          icon: Icons.business_center_outlined,
          selectedIcon: Icons.business_center_rounded,
        ),
      ];
      screens = const [
        JobDiscoveryScreen(),
        CommunityFeedScreen(),
        GuestPortalScreen(),
      ];
    } else if (isRecruiter) {
      final pendingCount =
          context.watch<RecruiterProvider>().dashboard?.pendingApplicationsCount ??
              0;
      navItems = [
        const RoleNavItem(
          label: 'Tổng quan',
          icon: Icons.dashboard_outlined,
          selectedIcon: Icons.dashboard_rounded,
        ),
        const RoleNavItem(
          label: 'Tin tuyển',
          icon: Icons.work_outline_rounded,
          selectedIcon: Icons.work_rounded,
        ),
        RoleNavItem(
          label: 'Ứng viên',
          icon: Icons.people_outline_rounded,
          selectedIcon: Icons.people_rounded,
          badgeCount: pendingCount,
        ),
        const RoleNavItem(
          label: 'Cộng đồng',
          icon: Icons.forum_outlined,
          selectedIcon: Icons.forum_rounded,
        ),
        const RoleNavItem(
          label: 'Công ty',
          icon: Icons.business_outlined,
          selectedIcon: Icons.business_rounded,
        ),
      ];
      screens = [
        RecruiterDashboardScreen(
          onGoToJobs: () => setState(() => _currentIndex = 1),
          onGoToCandidates: () => setState(() => _currentIndex = 2),
        ),
        const RecruiterJobsScreen(),
        const RecruiterCandidatesScreen(),
        const CommunityFeedScreen(),
        const RecruiterAccountScreen(),
      ];
    } else {
      final offerCount = context
          .watch<ApplicationProvider>()
          .applications
          .where((a) => a.isOffered)
          .length;
      navItems = [
        const RoleNavItem(
          label: 'Khám phá',
          icon: Icons.explore_outlined,
          selectedIcon: Icons.explore_rounded,
        ),
        const RoleNavItem(
          label: 'Lịch rảnh',
          icon: Icons.calendar_month_outlined,
          selectedIcon: Icons.calendar_month_rounded,
        ),
        RoleNavItem(
          label: 'Ca làm',
          icon: Icons.work_history_outlined,
          selectedIcon: Icons.work_history_rounded,
          badgeCount: offerCount,
        ),
        const RoleNavItem(
          label: 'Cộng đồng',
          icon: Icons.forum_outlined,
          selectedIcon: Icons.forum_rounded,
        ),
        const RoleNavItem(
          label: 'Tài khoản',
          icon: Icons.person_outline_rounded,
          selectedIcon: Icons.person_rounded,
        ),
      ];
      screens = const [
        JobDiscoveryScreen(),
        WeeklyScheduleScreen(),
        MyApplicationsScreen(),
        CommunityFeedScreen(),
        ProfileScreen(),
      ];
    }

    final safeIndex = _currentIndex.clamp(0, screens.length - 1);

    return AdaptiveRoleShell(
      user: user,
      currentIndex: safeIndex,
      onDestinationSelected: (idx) => setState(() => _currentIndex = idx),
      items: navItems,
      screens: screens,
      notificationUnreadCount: isGuest ? 0 : unreadNotif,
      onGuestLogin: isGuest ? () => authProvider.exitGuestMode() : null,
      onOpenNotifications: isGuest
          ? null
          : () => Navigator.push(
                context,
                MaterialPageRoute(builder: (_) => const NotificationsScreen()),
              ),
    );
  }
}
