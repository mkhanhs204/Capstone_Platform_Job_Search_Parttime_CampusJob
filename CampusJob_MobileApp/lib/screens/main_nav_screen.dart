import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../providers/application_provider.dart';
import '../providers/auth_provider.dart';
import '../providers/job_provider.dart';
import '../providers/notification_provider.dart';
import '../providers/recruiter_provider.dart';
import '../widgets/adaptive_role_shell.dart';
import 'applications/my_applications_screen.dart';
import 'community/community_feed_screen.dart';
import 'guest/guest_account_screen.dart';
import 'home/home_screen.dart';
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
  int _myJobsTabIndex = 0;
  String? _lastRole;

  void _selectTab(
    int idx, {
    required bool isGuest,
    required bool isRecruiter,
    int? myJobsTabIndex,
  }) {
    setState(() {
      _currentIndex = idx;
      if (myJobsTabIndex != null) {
        _myJobsTabIndex = myJobsTabIndex;
      }
    });
    if (!isGuest && !isRecruiter && idx == 3) {
      context.read<JobProvider>().fetchSavedJobs();
      final appProvider = context.read<ApplicationProvider>();
      appProvider.fetchMyApplications();
      appProvider.fetchMyOffers();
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
          label: 'Lịch cá nhân',
          icon: Icons.calendar_month_outlined,
          selectedIcon: Icons.calendar_month_rounded,
        ),
        RoleNavItem(
          label: 'Việc của tôi',
          icon: Icons.bookmark_border_rounded,
          selectedIcon: Icons.bookmark_rounded,
          badgeCount: offerCount,
        ),
        const RoleNavItem(
          label: 'Cá nhân',
          icon: Icons.person_outline_rounded,
          selectedIcon: Icons.person_rounded,
        ),
      ];

      screens = [
        HomeScreen(
          onOpenSearch: () => _selectTab(1, isGuest: isGuest, isRecruiter: false),
          onOpenSchedule: () =>
              _selectTab(2, isGuest: isGuest, isRecruiter: false),
          onOpenSaved: () => _selectTab(
            3,
            isGuest: isGuest,
            isRecruiter: false,
            myJobsTabIndex: 0,
          ),
          onOpenProfile: () =>
              _selectTab(4, isGuest: isGuest, isRecruiter: false),
        ),
        const JobDiscoveryScreen(),
        if (isGuest)
          const GuestGateScreen(
            title: 'Lịch cá nhân',
            heading: 'Quản lý lịch cá nhân thông minh',
            description:
                'Đăng nhập tài khoản sinh viên để đăng ký khung giờ sẵn sàng đi làm trong tuần và theo dõi các ca làm đã chốt.',
            illustrationAsset: 'assets/images/illustrations/empty_schedule.png',
          )
        else
          const WeeklyScheduleScreen(),
        if (isGuest)
          const GuestGateScreen(
            title: 'Việc của tôi',
            heading: 'Theo dõi việc làm của bạn',
            description:
                'Đăng nhập để theo dõi trạng thái đơn ứng tuyển, phản hồi lời mời nhận ca và quản lý các tin đã lưu.',
            illustrationAsset: 'assets/images/illustrations/jobs_radar.png',
          )
        else
          MyApplicationsScreen(
            initialTabIndex: _myJobsTabIndex,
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
