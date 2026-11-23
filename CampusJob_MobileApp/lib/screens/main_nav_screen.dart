import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../providers/application_provider.dart';
import '../providers/auth_provider.dart';
import '../providers/job_provider.dart';
import '../providers/notification_provider.dart';
import '../providers/recruiter_provider.dart';
import '../widgets/adaptive_role_shell.dart';
import 'community/community_feed_screen.dart';
import 'guest/guest_account_screen.dart';
import 'home/home_screen.dart';
import 'jobs/job_discovery_screen.dart';
import 'jobs/saved_jobs_screen.dart';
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

  void _selectTab(int idx, {required bool isGuest, required bool isRecruiter}) {
    setState(() => _currentIndex = idx);
    if (!isGuest && !isRecruiter && idx == 3) {
      context.read<JobProvider>().fetchSavedJobs();
    } else if (!isGuest && isRecruiter) {
      final rec = context.read<RecruiterProvider>();
      if (idx == 1 && !rec.isLoadingJobs) {
        rec.fetchMyJobs(preserveLastFilter: true);
      } else if (idx == 2 && !rec.isLoadingCandidates) {
        rec.refreshCandidatesWithLastFilter();
      }
    }
  }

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

    if (isRecruiter) {
      final pendingCount =
          context.watch<RecruiterProvider>().dashboard?.pendingApplicationsCount ??
              0;
      navItems = [
        const RoleNavItem(
          label: 'Tổng quan',
          icon: CupertinoIcons.square_grid_2x2,
          selectedIcon: CupertinoIcons.square_grid_2x2_fill,
        ),
        const RoleNavItem(
          label: 'Tin tuyển',
          icon: CupertinoIcons.briefcase,
          selectedIcon: CupertinoIcons.briefcase_fill,
        ),
        RoleNavItem(
          label: 'Ứng viên',
          icon: CupertinoIcons.person_2,
          selectedIcon: CupertinoIcons.person_2_fill,
          badgeCount: pendingCount,
        ),
        const RoleNavItem(
          label: 'Cộng đồng',
          icon: CupertinoIcons.chat_bubble_2,
          selectedIcon: CupertinoIcons.chat_bubble_2_fill,
        ),
        const RoleNavItem(
          label: 'Tài khoản',
          icon: CupertinoIcons.person_crop_circle,
          selectedIcon: CupertinoIcons.person_crop_circle_fill,
        ),
      ];
      screens = [
        RecruiterDashboardScreen(
          onGoToJobs: () => _selectTab(1, isGuest: false, isRecruiter: true),
          onGoToCandidates: () =>
              _selectTab(2, isGuest: false, isRecruiter: true),
        ),
        const RecruiterJobsScreen(),
        const RecruiterCandidatesScreen(),
        const CommunityFeedScreen(),
        const RecruiterAccountScreen(),
      ];
    } else {
      final offerCount = isGuest
          ? 0
          : context
              .watch<ApplicationProvider>()
              .applications
              .where((a) => a.isOffered)
              .length;

      navItems = [
        const RoleNavItem(
          label: 'Trang chủ',
          icon: Icons.home_outlined,
          selectedIcon: Icons.home_rounded,
        ),
        const RoleNavItem(
          label: 'Tìm việc',
          icon: Icons.search_rounded,
          selectedIcon: Icons.search_rounded,
        ),
        const RoleNavItem(
          label: 'Lịch rảnh',
          icon: Icons.calendar_month_outlined,
          selectedIcon: Icons.calendar_month_rounded,
        ),
        const RoleNavItem(
          label: 'Đã lưu',
          icon: Icons.bookmark_border_rounded,
          selectedIcon: Icons.bookmark_rounded,
        ),
        RoleNavItem(
          label: 'Cá nhân',
          icon: Icons.person_outline_rounded,
          selectedIcon: Icons.person_rounded,
          badgeCount: offerCount,
        ),
      ];

      screens = [
        HomeScreen(
          onOpenSearch: () => _selectTab(1, isGuest: isGuest, isRecruiter: false),
          onOpenSchedule: () =>
              _selectTab(2, isGuest: isGuest, isRecruiter: false),
          onOpenSaved: () => _selectTab(3, isGuest: isGuest, isRecruiter: false),
          onOpenProfile: () =>
              _selectTab(4, isGuest: isGuest, isRecruiter: false),
        ),
        const JobDiscoveryScreen(),
        if (isGuest)
          const GuestGateScreen(
            title: 'Lịch rảnh',
            heading: 'Quản lý lịch rảnh thông minh',
            description:
                'Đăng nhập tài khoản sinh viên để đánh dấu khung giờ rảnh hàng tuần và nhận gợi ý ca làm khớp lịch học.',
            illustrationAsset: 'assets/images/illustrations/empty_schedule.png',
          )
        else
          const WeeklyScheduleScreen(),
        if (isGuest)
          const GuestGateScreen(
            title: 'Việc đã lưu',
            heading: 'Lưu giữ công việc yêu thích',
            description:
                'Đăng nhập để lưu lại các tin tuyển dụng phù hợp và dễ dàng ứng tuyển bất cứ lúc nào.',
            illustrationAsset: 'assets/images/illustrations/jobs_radar.png',
          )
        else
          SavedJobsScreen(
            onExploreJobs: () =>
                _selectTab(1, isGuest: false, isRecruiter: false),
          ),
        if (isGuest) const GuestAccountScreen() else const ProfileScreen(),
      ];
    }

    final safeIndex = _currentIndex.clamp(0, screens.length - 1);

    return AdaptiveRoleShell(
      user: user,
      currentIndex: safeIndex,
      onDestinationSelected: (idx) =>
          _selectTab(idx, isGuest: isGuest, isRecruiter: isRecruiter),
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
