import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/services/location_service.dart';
import '../../core/utils/currency_formatter.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/job_model.dart';
import '../../models/preference_model.dart';
import '../../providers/auth_provider.dart';
import '../../providers/job_provider.dart';
import '../../providers/notification_provider.dart';
import '../../providers/profile_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/auth_prompt_dialog.dart';
import '../../widgets/campusjob_logo.dart';
import '../jobs/job_detail_screen.dart';
import '../map/open_job_route.dart';
import '../jobs/job_discovery_screen.dart';
import '../jobs/job_filter_sheet.dart';
import '../map/job_map_explorer_screen.dart';
import '../notifications/notifications_screen.dart';
import '../profile/profile_workspace_screen.dart';

class HomeScreen extends StatefulWidget {
  final VoidCallback onOpenSearch;
  final VoidCallback onOpenSchedule;
  final VoidCallback onOpenSaved;
  final VoidCallback onOpenProfile;

  const HomeScreen({
    super.key,
    required this.onOpenSearch,
    required this.onOpenSchedule,
    required this.onOpenSaved,
    required this.onOpenProfile,
  });

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  final _searchController = TextEditingController();
  final _bannerController = PageController();
  int _bannerIndex = 0;
  final bool _isLocating = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadData();
    });
  }

  Future<void> _loadData() async {
    final jobProvider = context.read<JobProvider>();
    final authProvider = context.read<AuthProvider>();
    final isSeeker = authProvider.isAuthenticated &&
        (authProvider.currentUser?.isJobSeeker ?? false);
    if (isSeeker) {
      final profileProvider = context.read<ProfileProvider>();
      if (profileProvider.profile == null) {
        await profileProvider.fetchProfile();
      }
      if (!mounted) return;
      final prof = profileProvider.profile;
      if (prof != null) {
        jobProvider.syncProfileLocation(prof.latitude, prof.longitude);
      }
    }
    await Future.wait([
      jobProvider.fetchCategories(),
      jobProvider.fetchUrgentJobs(),
      jobProvider.fetchFeaturedJobs(),
      jobProvider.searchJobs(),
      if (isSeeker) ...[
        jobProvider.fetchMatchingJobs(),
        jobProvider.fetchSavedJobs(),
        context.read<NotificationProvider>().fetchNotifications(),
      ],
    ]);
  }

  void _openFullScreenMap({bool autoTriggerGps = false}) {
    final kw = _searchController.text.trim();
    Navigator.push(
      context,
      MaterialPageRoute(
        builder: (_) => JobMapExplorerScreen(
          initialKeyword: kw.isNotEmpty ? kw : null,
          autoTriggerGps: autoTriggerGps,
        ),
      ),
    );
  }

  Future<void> _handleNearMe() async {
    _openFullScreenMap(autoTriggerGps: true);
  }

  Future<void> _handleUrgentJobs() async {
    await context.read<JobProvider>().searchJobs(urgentOnly: true);
    if (mounted) widget.onOpenSearch();
  }

  Future<void> _handleFeaturedJobs() async {
    await context
        .read<JobProvider>()
        .searchJobs(urgentOnly: false, sortBy: 'salary');
    if (mounted) widget.onOpenSearch();
  }

  void _handleSearchSubmit(String query) {
    context.read<JobProvider>().searchJobs(keyword: query.trim());
    widget.onOpenSearch();
  }

  void _handleCategoryTap(int? categoryId) {
    context.read<JobProvider>().searchJobs(categoryId: categoryId ?? 0);
    widget.onOpenSearch();
  }

  List<JobSummaryDto> _pickUrgentJobs(JobProvider jobProvider) {
    final source = jobProvider.urgentJobs.isNotEmpty
        ? jobProvider.urgentJobs
        : jobProvider.searchedJobs.where((j) => j.urgent).toList();
    return source.take(4).toList();
  }

  List<JobSummaryDto> _pickFeaturedJobs(JobProvider jobProvider) {
    final source = jobProvider.featuredJobs.isNotEmpty
        ? jobProvider.featuredJobs
        : jobProvider.searchedJobs;
    return source.take(4).toList();
  }

  List<JobSummaryDto> _pickRecommendedJobs(JobProvider jobProvider) {
    return jobProvider.matchingJobs
        .map((m) => m.toJobSummary(isSaved: jobProvider.isJobSaved(m.jobId)))
        .take(4)
        .toList();
  }

  @override
  void dispose() {
    _searchController.dispose();
    _bannerController.dispose();
    super.dispose();
  }

  Widget _buildJobsList({
    required BuildContext context,
    required List<JobSummaryDto> jobs,
    required bool isLoading,
    required bool isGuest,
    required JobProvider jobProvider,
    required Widget emptyWidget,
  }) {
    if (isLoading && jobs.isEmpty) {
      return const Padding(
        padding: EdgeInsets.symmetric(vertical: 24),
        child: Center(child: CircularProgressIndicator()),
      );
    }
    if (jobs.isEmpty) {
      return emptyWidget;
    }
    return Column(
      children: jobs
          .map(
            (job) => _HomeJobCard(
              job: job,
              onTap: () => Navigator.push(
                context,
                MaterialPageRoute(
                  builder: (_) => JobDetailScreen(jobId: job.id),
                ),
              ),
              onToggleSave: () {
                if (isGuest) {
                  showGuestAuthPrompt(
                    context,
                    actionLabel: 'lưu công việc này',
                  );
                  return;
                }
                jobProvider.toggleSaveJob(job.id);
              },
            ),
          )
          .toList(),
    );
  }

  @override
  Widget build(BuildContext context) {
    final authProvider = context.watch<AuthProvider>();
    final jobProvider = context.watch<JobProvider>();
    final notifProvider = context.watch<NotificationProvider>();
    final isGuest = !authProvider.isAuthenticated;
    final user = authProvider.currentUser;
    final isLoggedInSeeker = !isGuest && (user?.isJobSeeker ?? false);
    final urgentJobs = _pickUrgentJobs(jobProvider);
    final featuredJobs = _pickFeaturedJobs(jobProvider);
    final recommendedJobs =
        isLoggedInSeeker ? _pickRecommendedJobs(jobProvider) : const <JobSummaryDto>[];
    final categoryCards = _resolveCategoryCards(jobProvider.categories);

    return Scaffold(
      backgroundColor: AppColors.snow,
      body: SafeArea(
        child: RefreshIndicator(
          onRefresh: _loadData,
          child: SingleChildScrollView(
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.fromLTRB(16, 10, 16, 20),
            child: ResponsiveContainer(
              maxWidth: 1120,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  _HomeHeader(
                    avatarUrl: user?.avatarUrl,
                    unreadCount: isGuest ? 0 : notifProvider.unreadCount,
                    onTapNotifications: () {
                      if (isGuest) {
                        showGuestAuthPrompt(
                          context,
                          actionLabel: 'xem thông báo',
                        );
                        return;
                      }
                      Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => const NotificationsScreen(),
                        ),
                      );
                    },
                    onTapAvatar: widget.onOpenProfile,
                  ),
                  const SizedBox(height: 12),
                  _SearchFilterRow(
                    controller: _searchController,
                    onSubmitted: _handleSearchSubmit,
                    onOpenMap: () => _openFullScreenMap(),
                    onOpenFilters: () async {
                      final applied = await showModalBottomSheet<bool>(
                        context: context,
                        isScrollControlled: true,
                        builder: (_) => const JobFilterSheet(),
                      );
                      if (applied == true && mounted) {
                        widget.onOpenSearch();
                      }
                    },
                  ),
                  const SizedBox(height: 14),
                  _HeroBannerCarousel(
                    controller: _bannerController,
                    currentIndex: _bannerIndex,
                    onPageChanged: (idx) => setState(() => _bannerIndex = idx),
                    onTapSlide: widget.onOpenSearch,
                  ),
                  const SizedBox(height: 14),
                  _QuickActionsRow(
                    isLocating: _isLocating,
                    onTapSchedule: widget.onOpenSchedule,
                    onTapNearMe: _handleNearMe,
                    onTapUrgent: _handleUrgentJobs,
                    onTapSaved: widget.onOpenSaved,
                  ),
                  const SizedBox(height: 20),
                  _SectionHeading(
                    title: 'Khám phá theo ngành nghề',
                    onSeeAll: widget.onOpenSearch,
                  ),
                  const SizedBox(height: 12),
                  SizedBox(
                    height: 148,
                    child: ListView.separated(
                      scrollDirection: Axis.horizontal,
                      itemCount: categoryCards.length,
                      separatorBuilder: (_, _) => const SizedBox(width: 10),
                      itemBuilder: (context, idx) {
                        final card = categoryCards[idx];
                        return _CategoryCard(
                          item: card,
                          onTap: () => _handleCategoryTap(card.categoryId),
                        );
                      },
                    ),
                  ),
                  const SizedBox(height: 20),
                  // 1. Việc làm tuyển gấp
                  _SectionHeading(
                    title: 'Việc làm tuyển gấp',
                    badgeText: 'Tuyển gấp',
                    accentColor: AppColors.urgent,
                    badgeBgColor: AppColors.urgentLight,
                    badgeIcon: Icons.bolt_rounded,
                    onSeeAll: _handleUrgentJobs,
                  ),
                  const SizedBox(height: 12),
                  _buildJobsList(
                    context: context,
                    jobs: urgentJobs,
                    isLoading: jobProvider.isLoadingSearch,
                    isGuest: isGuest,
                    jobProvider: jobProvider,
                    emptyWidget: _EmptyJobsPlaceholder(
                      message: 'Hiện chưa có việc làm tuyển gấp nào.',
                      onRetry: _loadData,
                    ),
                  ),
                  const SizedBox(height: 16),
                  // 2. Việc làm nổi bật
                  _SectionHeading(
                    title: 'Việc làm nổi bật',
                    badgeText: 'Nổi bật',
                    accentColor: const Color(0xFFD97706),
                    badgeBgColor: const Color(0xFFFEF3C7),
                    badgeIcon: Icons.local_fire_department_rounded,
                    onSeeAll: _handleFeaturedJobs,
                  ),
                  const SizedBox(height: 12),
                  _buildJobsList(
                    context: context,
                    jobs: featuredJobs,
                    isLoading: jobProvider.isLoadingFeatured,
                    isGuest: isGuest,
                    jobProvider: jobProvider,
                    emptyWidget: _EmptyJobsPlaceholder(onRetry: _loadData),
                  ),
                  // 3. Việc làm gợi ý (chỉ hiển thị khi đã đăng nhập)
                  if (isLoggedInSeeker) ...[
                    const SizedBox(height: 16),
                    _SectionHeading(
                      title: 'Việc làm gợi ý cho bạn',
                      badgeText: 'Được gợi ý cho bạn',
                      onSeeAll: () => Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => const JobDiscoveryScreen(
                            initialShowMatching: true,
                          ),
                        ),
                      ),
                    ),
                    const SizedBox(height: 12),
                    _buildJobsList(
                      context: context,
                      jobs: recommendedJobs,
                      isLoading: jobProvider.isLoadingMatching,
                      isGuest: isGuest,
                      jobProvider: jobProvider,
                      emptyWidget: jobProvider.matchingError != null
                          ? _EmptyJobsPlaceholder(
                              message: jobProvider.matchingError!,
                              actionLabel: 'Thử lại',
                              onRetry: () => jobProvider.fetchMatchingJobs(),
                            )
                          : _EmptyJobsPlaceholder(
                              message:
                                  'Chưa có gợi ý khớp với lịch cá nhân hiện tại. Hãy cập nhật lịch cá nhân của bạn!',
                              actionLabel: 'Cập nhật lịch cá nhân',
                              onRetry: widget.onOpenSchedule,
                            ),
                    ),
                  ],
                  const SizedBox(height: 8),
                  _ProfileCompletionBanner(
                    isGuest: isGuest,
                    onTap: () {
                      if (isGuest) {
                        showGuestAuthPrompt(
                          context,
                          actionLabel: 'cập nhật hồ sơ sinh viên',
                        );
                        return;
                      }
                      Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => const ProfileWorkspaceScreen(),
                        ),
                      );
                    },
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _HomeHeader extends StatelessWidget {
  final String? avatarUrl;
  final int unreadCount;
  final VoidCallback onTapNotifications;
  final VoidCallback onTapAvatar;

  const _HomeHeader({
    required this.avatarUrl,
    required this.unreadCount,
    required this.onTapNotifications,
    required this.onTapAvatar,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        const CampusJobLogo(size: 32, showWordmark: true),
        const Spacer(),
        IconButton(
          onPressed: onTapNotifications,
          tooltip: 'Thông báo',
          icon: Stack(
            clipBehavior: Clip.none,
            children: [
              const Icon(
                Icons.notifications_none_rounded,
                size: 26,
                color: AppColors.navy,
              ),
              if (unreadCount > 0)
                Positioned(
                  right: 1,
                  top: 1,
                  child: Container(
                    width: 9,
                    height: 9,
                    decoration: BoxDecoration(
                      color: AppColors.error,
                      shape: BoxShape.circle,
                      border: Border.all(color: Colors.white, width: 1.4),
                    ),
                  ),
                ),
            ],
          ),
        ),
        const SizedBox(width: 4),
        GestureDetector(
          onTap: onTapAvatar,
          child: Container(
            width: 38,
            height: 38,
            decoration: BoxDecoration(
              shape: BoxShape.circle,
              color: AppColors.sky,
              border: Border.all(color: AppColors.rule, width: 1.5),
            ),
            child: ClipOval(
              child: avatarUrl != null && avatarUrl!.isNotEmpty
                  ? CachedNetworkImage(
                      imageUrl: ApiClient.resolveMediaUrl(avatarUrl!),
                      fit: BoxFit.cover,
                      errorWidget: (_, _, _) => Image.asset(
                        'assets/images/illustrations/avatar_chibi_boy.png',
                        fit: BoxFit.cover,
                      ),
                    )
                  : Image.asset(
                      'assets/images/illustrations/avatar_chibi_boy.png',
                      fit: BoxFit.cover,
                    ),
            ),
          ),
        ),
      ],
    );
  }
}

class _SearchFilterRow extends StatelessWidget {
  final TextEditingController controller;
  final ValueChanged<String> onSubmitted;
  final VoidCallback onOpenMap;
  final VoidCallback onOpenFilters;

  const _SearchFilterRow({
    required this.controller,
    required this.onSubmitted,
    required this.onOpenMap,
    required this.onOpenFilters,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(
          child: Container(
            height: 48,
            decoration: BoxDecoration(
              color: Colors.white,
              borderRadius: BorderRadius.circular(16),
              border: Border.all(color: AppColors.rule),
              boxShadow: [
                BoxShadow(
                  color: AppColors.navy.withValues(alpha: 0.04),
                  blurRadius: 10,
                  offset: const Offset(0, 3),
                ),
              ],
            ),
            child: TextField(
              controller: controller,
              textInputAction: TextInputAction.search,
              onSubmitted: onSubmitted,
              decoration: const InputDecoration(
                filled: false,
                hintText: 'Tìm công việc, công ty, địa điểm...',
                hintStyle: TextStyle(
                  fontSize: 13.5,
                  color: AppColors.textMuted,
                ),
                prefixIcon: Icon(
                  Icons.search_rounded,
                  color: AppColors.navy,
                  size: 21,
                ),
                border: InputBorder.none,
                enabledBorder: InputBorder.none,
                focusedBorder: InputBorder.none,
                contentPadding: EdgeInsets.symmetric(vertical: 13),
              ),
            ),
          ),
        ),
        const SizedBox(width: 8),
        Tooltip(
          message: 'Xem việc làm trên bản đồ',
          child: Material(
            color: AppColors.primary,
            borderRadius: BorderRadius.circular(16),
            child: InkWell(
              onTap: onOpenMap,
              borderRadius: BorderRadius.circular(16),
              child: Container(
                height: 48,
                padding: const EdgeInsets.symmetric(horizontal: 12),
                decoration: BoxDecoration(
                  borderRadius: BorderRadius.circular(16),
                  boxShadow: [
                    BoxShadow(
                      color: AppColors.primary.withValues(alpha: 0.25),
                      blurRadius: 10,
                      offset: const Offset(0, 3),
                    ),
                  ],
                ),
                child: const Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Icon(
                      Icons.map_outlined,
                      color: Colors.white,
                      size: 20,
                    ),
                    SizedBox(width: 4),
                    Text(
                      'Bản đồ',
                      style: TextStyle(
                        color: Colors.white,
                        fontSize: 12.5,
                        fontWeight: FontWeight.w800,
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ),
        const SizedBox(width: 8),
        Material(
          color: Colors.white,
          borderRadius: BorderRadius.circular(16),
          child: InkWell(
            onTap: onOpenFilters,
            borderRadius: BorderRadius.circular(16),
            child: Container(
              width: 48,
              height: 48,
              decoration: BoxDecoration(
                borderRadius: BorderRadius.circular(16),
                border: Border.all(color: AppColors.rule),
                boxShadow: [
                  BoxShadow(
                    color: AppColors.navy.withValues(alpha: 0.04),
                    blurRadius: 10,
                    offset: const Offset(0, 3),
                  ),
                ],
              ),
              child: const Icon(
                Icons.tune_rounded,
                color: AppColors.navy,
                size: 21,
              ),
            ),
          ),
        ),
      ],
    );
  }
}

class _HeroSlideData {
  final String prefixTitle;
  final String highlightWord;
  final List<String> bullets;
  final String imageAsset;
  final bool isIllustration;

  const _HeroSlideData({
    required this.prefixTitle,
    required this.highlightWord,
    required this.bullets,
    required this.imageAsset,
    this.isIllustration = false,
  });
}

class _HeroBannerCarousel extends StatelessWidget {
  final PageController controller;
  final int currentIndex;
  final ValueChanged<int> onPageChanged;
  final VoidCallback onTapSlide;

  const _HeroBannerCarousel({
    required this.controller,
    required this.currentIndex,
    required this.onPageChanged,
    required this.onTapSlide,
  });

  static const _slides = <_HeroSlideData>[
    _HeroSlideData(
      prefixTitle: 'Việc làm part-time\nphù hợp với ',
      highlightWord: 'sinh viên',
      bullets: [
        'Linh hoạt thời gian',
        'Gần trường, gần nhà',
        'Đa dạng ngành nghề',
      ],
      imageAsset: 'assets/images/home/hero_students.jpg',
    ),
    _HeroSlideData(
      prefixTitle: 'Gợi ý ca làm\nchuẩn theo ',
      highlightWord: 'lịch rảnh',
      bullets: [
        'Khớp thời khóa biểu',
        'Việc làm quanh trường',
        'Ứng tuyển chỉ 1 chạm',
      ],
      imageAsset: 'assets/images/home/banner_student.jpg',
    ),
    _HeroSlideData(
      prefixTitle: 'Kết nối nhanh\ncông việc ',
      highlightWord: 'uy tín',
      bullets: [
        'Nhà tuyển dụng xác thực',
        'Lương rõ ràng theo giờ',
        'Check-in ca làm bằng QR',
      ],
      imageAsset: 'assets/images/illustrations/jobs_radar.png',
      isIllustration: true,
    ),
  ];

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        SizedBox(
          height: 174,
          child: PageView.builder(
            controller: controller,
            onPageChanged: onPageChanged,
            itemCount: _slides.length,
            itemBuilder: (context, idx) {
              final slide = _slides[idx];
              return GestureDetector(
                onTap: onTapSlide,
                child: Container(
                  decoration: BoxDecoration(
                    borderRadius: BorderRadius.circular(20),
                    gradient: const LinearGradient(
                      colors: [Color(0xFFEAF3FF), Color(0xFFDCEBFF)],
                      begin: Alignment.topLeft,
                      end: Alignment.bottomRight,
                    ),
                    border: Border.all(color: const Color(0xFFD6E5FF)),
                  ),
                  clipBehavior: Clip.antiAlias,
                  child: Stack(
                    children: [
                      if (slide.isIllustration)
                        Positioned(
                          right: 6,
                          top: 10,
                          bottom: 10,
                          width: 158,
                          child: Image.asset(
                            slide.imageAsset,
                            fit: BoxFit.contain,
                          ),
                        )
                      else
                        Positioned.fill(
                          child: Image.asset(
                            slide.imageAsset,
                            fit: BoxFit.cover,
                            alignment: Alignment.centerRight,
                          ),
                        ),
                      Positioned.fill(
                        child: DecoratedBox(
                          decoration: BoxDecoration(
                            gradient: LinearGradient(
                              colors: [
                                const Color(0xFFEAF3FF),
                                const Color(0xFFEAF3FF).withValues(alpha: 0.92),
                                const Color(0xFFEAF3FF).withValues(alpha: 0.0),
                              ],
                              stops: const [0.0, 0.36, 0.64],
                              begin: Alignment.centerLeft,
                              end: Alignment.centerRight,
                            ),
                          ),
                        ),
                      ),
                      Padding(
                        padding: const EdgeInsets.fromLTRB(16, 16, 130, 14),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          mainAxisAlignment: MainAxisAlignment.center,
                          children: [
                            RichText(
                              maxLines: 2,
                              overflow: TextOverflow.ellipsis,
                              text: TextSpan(
                                style: const TextStyle(
                                  fontSize: 17.5,
                                  fontWeight: FontWeight.w800,
                                  color: AppColors.navy,
                                  height: 1.24,
                                ),
                                children: [
                                  TextSpan(text: slide.prefixTitle),
                                  TextSpan(
                                    text: slide.highlightWord,
                                    style: const TextStyle(
                                      color: AppColors.primary,
                                    ),
                                  ),
                                ],
                              ),
                            ),
                            const SizedBox(height: 10),
                            ...slide.bullets.map(
                              (text) => Padding(
                                padding: const EdgeInsets.only(bottom: 4),
                                child: Row(
                                  children: [
                                    const Icon(
                                      Icons.check_circle_rounded,
                                      size: 14,
                                      color: AppColors.primary,
                                    ),
                                    const SizedBox(width: 6),
                                    Expanded(
                                      child: Text(
                                        text,
                                        maxLines: 1,
                                        overflow: TextOverflow.ellipsis,
                                        style: const TextStyle(
                                          fontSize: 12,
                                          fontWeight: FontWeight.w600,
                                          color: AppColors.navy,
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
              );
            },
          ),
        ),
        const SizedBox(height: 8),
        Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: List.generate(
            _slides.length,
            (i) => AnimatedContainer(
              duration: const Duration(milliseconds: 220),
              margin: const EdgeInsets.symmetric(horizontal: 3),
              width: i == currentIndex ? 16 : 6,
              height: 6,
              decoration: BoxDecoration(
                color: i == currentIndex
                    ? AppColors.primary
                    : const Color(0xFFCBD5E1),
                borderRadius: BorderRadius.circular(4),
              ),
            ),
          ),
        ),
      ],
    );
  }
}

class _QuickActionsRow extends StatelessWidget {
  final bool isLocating;
  final VoidCallback onTapSchedule;
  final VoidCallback onTapNearMe;
  final VoidCallback onTapUrgent;
  final VoidCallback onTapSaved;

  const _QuickActionsRow({
    required this.isLocating,
    required this.onTapSchedule,
    required this.onTapNearMe,
    required this.onTapUrgent,
    required this.onTapSaved,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(
          child: _QuickActionItem(
            label: 'Lịch cá nhân',
            bgColor: const Color(0xFFF0F6FF),
            iconBgColor: const Color(0xFFDBEAFE),
            iconColor: const Color(0xFF2563EB),
            icon: Icons.calendar_month_outlined,
            onTap: onTapSchedule,
          ),
        ),
        const SizedBox(width: 8),
        Expanded(
          child: _QuickActionItem(
            label: 'Gần bạn',
            bgColor: const Color(0xFFF6F2FF),
            iconBgColor: const Color(0xFFEDE9FE),
            iconColor: const Color(0xFF7C3AED),
            icon: Icons.location_on_outlined,
            isLoading: isLocating,
            onTap: onTapNearMe,
          ),
        ),
        const SizedBox(width: 8),
        Expanded(
          child: _QuickActionItem(
            label: 'Tuyển gấp',
            bgColor: const Color(0xFFFFF2F4),
            iconBgColor: const Color(0xFFFFE4E6),
            iconColor: const Color(0xFFE11D48),
            icon: Icons.bolt_rounded,
            onTap: onTapUrgent,
          ),
        ),
        const SizedBox(width: 8),
        Expanded(
          child: _QuickActionItem(
            label: 'Việc của tôi',
            bgColor: const Color(0xFFEEFBF3),
            iconBgColor: const Color(0xFFD1FAE5),
            iconColor: const Color(0xFF16A34A),
            icon: Icons.bookmark_border_rounded,
            onTap: onTapSaved,
          ),
        ),
      ],
    );
  }
}

class _QuickActionItem extends StatelessWidget {
  final String label;
  final Color bgColor;
  final Color iconBgColor;
  final Color iconColor;
  final IconData icon;
  final bool isLoading;
  final VoidCallback onTap;

  const _QuickActionItem({
    required this.label,
    required this.bgColor,
    required this.iconBgColor,
    required this.iconColor,
    required this.icon,
    this.isLoading = false,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return Material(
      color: bgColor,
      borderRadius: BorderRadius.circular(16),
      child: InkWell(
        onTap: isLoading ? null : onTap,
        borderRadius: BorderRadius.circular(16),
        child: Container(
          padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 6),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(16),
            border: Border.all(color: Colors.white, width: 1.5),
            boxShadow: [
              BoxShadow(
                color: AppColors.navy.withValues(alpha: 0.04),
                blurRadius: 8,
                offset: const Offset(0, 3),
              ),
            ],
          ),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Container(
                width: 38,
                height: 38,
                decoration: BoxDecoration(
                  color: iconBgColor,
                  borderRadius: BorderRadius.circular(12),
                ),
                child: isLoading
                    ? Padding(
                        padding: const EdgeInsets.all(10),
                        child: CircularProgressIndicator(
                          strokeWidth: 2,
                          color: iconColor,
                        ),
                      )
                    : Icon(icon, color: iconColor, size: 22),
              ),
              const SizedBox(height: 8),
              Text(
                label,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: const TextStyle(
                  fontSize: 12,
                  fontWeight: FontWeight.w700,
                  color: AppColors.navy,
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _SectionHeading extends StatelessWidget {
  final String title;
  final String? badgeText;
  final Color accentColor;
  final Color badgeBgColor;
  final IconData badgeIcon;
  final VoidCallback onSeeAll;

  const _SectionHeading({
    required this.title,
    this.badgeText,
    this.accentColor = AppColors.primary,
    this.badgeBgColor = const Color(0xFFE0EDFF),
    this.badgeIcon = Icons.auto_awesome_rounded,
    required this.onSeeAll,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.center,
      children: [
        Container(
          width: 4,
          height: 18,
          decoration: BoxDecoration(
            color: accentColor,
            borderRadius: BorderRadius.circular(4),
          ),
        ),
        const SizedBox(width: 8),
        Expanded(
          child: Wrap(
            spacing: 6,
            runSpacing: 4,
            crossAxisAlignment: WrapCrossAlignment.center,
            children: [
              Text(
                title,
                style: const TextStyle(
                  fontSize: 15.5,
                  fontWeight: FontWeight.w800,
                  color: AppColors.navy,
                ),
              ),
              if (badgeText != null)
                Container(
                  padding:
                      const EdgeInsets.symmetric(horizontal: 7, vertical: 2.5),
                  decoration: BoxDecoration(
                    color: badgeBgColor,
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Icon(
                        badgeIcon,
                        size: 11,
                        color: accentColor,
                      ),
                      const SizedBox(width: 3),
                      Flexible(
                        child: Text(
                          badgeText!,
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: TextStyle(
                            fontSize: 10,
                            fontWeight: FontWeight.w700,
                            color: accentColor,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
            ],
          ),
        ),
        const SizedBox(width: 6),
        InkWell(
          onTap: onSeeAll,
          borderRadius: BorderRadius.circular(8),
          child: const Padding(
            padding: EdgeInsets.symmetric(horizontal: 4, vertical: 2),
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(
                  'Xem tất cả',
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                    color: AppColors.primary,
                  ),
                ),
                SizedBox(width: 2),
                Icon(
                  Icons.arrow_forward_rounded,
                  size: 14,
                  color: AppColors.primary,
                ),
              ],
            ),
          ),
        ),
      ],
    );
  }
}

class _CategoryVisual {
  final int? categoryId;
  final String title;
  final String subtitle;
  final Color bgColor;
  final Color titleColor;
  final String assetPath;

  const _CategoryVisual({
    this.categoryId,
    required this.title,
    required this.subtitle,
    required this.bgColor,
    required this.titleColor,
    required this.assetPath,
  });
}

class _CategoryPreset {
  final List<String> matches;
  final String shortTitle;
  final String defaultSubtitle;
  final Color bgColor;
  final Color titleColor;
  final String assetPath;

  const _CategoryPreset({
    required this.matches,
    required this.shortTitle,
    required this.defaultSubtitle,
    required this.bgColor,
    required this.titleColor,
    required this.assetPath,
  });
}

const _categoryPresets = <_CategoryPreset>[
  _CategoryPreset(
    matches: ['f&b', 'nhà hàng', 'cà phê', 'phục vụ', 'barista'],
    shortTitle: 'F&B',
    defaultSubtitle: 'Nhà hàng,\nquán cà phê',
    bgColor: Color(0xFFFFE8EE),
    titleColor: Color(0xFFB4235A),
    assetPath: 'assets/images/categories/fnb.png',
  ),
  _CategoryPreset(
    matches: ['gia sư', 'dạy kèm', 'trợ giảng'],
    shortTitle: 'Gia sư',
    defaultSubtitle: 'Dạy kèm',
    bgColor: Color(0xFFECE4FF),
    titleColor: Color(0xFF5B34C9),
    assetPath: 'assets/images/categories/tutor.png',
  ),
  _CategoryPreset(
    matches: ['bán hàng', 'thu ngân', 'cửa hàng'],
    shortTitle: 'Bán hàng',
    defaultSubtitle: 'Thu ngân',
    bgColor: Color(0xFFFFF4D2),
    titleColor: Color(0xFF8A6A00),
    assetPath: 'assets/images/categories/retail.png',
  ),
  _CategoryPreset(
    matches: ['lễ tân', 'sự kiện', 'pg', 'pb'],
    shortTitle: 'Lễ tân',
    defaultSubtitle: 'Sự kiện',
    bgColor: Color(0xFFDCF7E3),
    titleColor: Color(0xFF12793A),
    assetPath: 'assets/images/categories/event.png',
  ),
  _CategoryPreset(
    matches: ['văn phòng', 'nhập liệu', 'hành chính', 'trợ lý'],
    shortTitle: 'Văn phòng',
    defaultSubtitle: 'Nhập liệu',
    bgColor: Color(0xFFDCECFF),
    titleColor: Color(0xFF1D4ED8),
    assetPath: 'assets/images/categories/office.png',
  ),
  _CategoryPreset(
    matches: ['giao hàng', 'logistics', 'vận hành', 'kho'],
    shortTitle: 'Giao hàng',
    defaultSubtitle: 'Logistics',
    bgColor: Color(0xFFFFE6D2),
    titleColor: Color(0xFFB4531A),
    assetPath: 'assets/images/categories/delivery.png',
  ),
  _CategoryPreset(
    matches: ['marketing', 'sáng tạo', 'nội dung', 'content', 'truyền thông'],
    shortTitle: 'Marketing',
    defaultSubtitle: 'Sáng tạo nội dung',
    bgColor: Color(0xFFECE4FF),
    titleColor: Color(0xFF5B34C9),
    assetPath: 'assets/images/categories/marketing.png',
  ),
  _CategoryPreset(
    matches: ['thiết kế', 'đồ họa', 'media', 'quay dựng', 'design'],
    shortTitle: 'Thiết kế',
    defaultSubtitle: 'Đồ họa & Media',
    bgColor: Color(0xFFDCECFF),
    titleColor: Color(0xFF1D4ED8),
    assetPath: 'assets/images/categories/design.png',
  ),
];

List<_CategoryVisual> _resolveCategoryCards(
    List<CategoryOptionDto> apiCategories) {
  if (apiCategories.isEmpty) {
    return _categoryPresets
        .map(
          (p) => _CategoryVisual(
            title: p.shortTitle,
            subtitle: p.defaultSubtitle,
            bgColor: p.bgColor,
            titleColor: p.titleColor,
            assetPath: p.assetPath,
          ),
        )
        .toList();
  }

  return apiCategories.map((cat) {
    final lower = cat.name.toLowerCase();
    final preset = _categoryPresets.firstWhere(
      (p) => p.matches.any(lower.contains),
      orElse: () => _categoryPresets[cat.categoryId % _categoryPresets.length],
    );

    final parts = cat.name.split(RegExp(r'\s+[-–]\s+|\s+&\s+'));
    final shortTitle = parts.first.trim().isNotEmpty
        ? parts.first.trim()
        : preset.shortTitle;
    final subtitle = parts.length > 1
        ? parts.sublist(1).join(' & ').trim()
        : preset.defaultSubtitle;

    return _CategoryVisual(
      categoryId: cat.categoryId,
      title: shortTitle,
      subtitle: subtitle,
      bgColor: preset.bgColor,
      titleColor: preset.titleColor,
      assetPath: preset.assetPath,
    );
  }).toList();
}

class _CategoryCard extends StatelessWidget {
  final _CategoryVisual item;
  final VoidCallback onTap;

  const _CategoryCard({
    required this.item,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return Material(
      color: item.bgColor,
      borderRadius: BorderRadius.circular(18),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: SizedBox(
          width: 112,
          child: Stack(
            children: [
              Positioned(
                left: 6,
                right: 6,
                bottom: -2,
                height: 84,
                child: Image.asset(
                  item.assetPath,
                  fit: BoxFit.contain,
                  alignment: Alignment.bottomCenter,
                ),
              ),
              Padding(
                padding: const EdgeInsets.fromLTRB(10, 10, 10, 0),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      item.title,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontSize: 13.5,
                        fontWeight: FontWeight.w800,
                        color: item.titleColor,
                      ),
                    ),
                    const SizedBox(height: 1),
                    Text(
                      item.subtitle,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 11,
                        fontWeight: FontWeight.w600,
                        color: AppColors.navy,
                        height: 1.2,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _HomeJobCard extends StatelessWidget {
  final JobSummaryDto job;
  final VoidCallback onTap;
  final VoidCallback onToggleSave;

  const _HomeJobCard({
    required this.job,
    required this.onTap,
    required this.onToggleSave,
  });

  String _formatShiftTime(JobSummaryDto job) {
    if (job.jobType == 3) {
      return job.deadline != null && job.deadline!.isNotEmpty
          ? 'Hạn: ${DateFormatter.formatDate(job.deadline)}'
          : 'Dự án / Freelance';
    }
    if (job.jobType == 2) {
      return 'Part-time định kỳ';
    }
    final shift = DateFormatter.formatShiftDuration(
      job.nextStartTime,
      job.nextEndTime,
    );
    if (shift.isNotEmpty) {
      return 'Ca làm ($shift)';
    }
    if (job.availableShiftsCount > 0) {
      return '${job.availableShiftsCount} ca đang mở';
    }
    return 'Ca linh hoạt';
  }

  @override
  Widget build(BuildContext context) {
    final rawLogoUrl = job.companyAvatarUrl;
    final logoUrl = (rawLogoUrl != null && rawLogoUrl.isNotEmpty)
        ? ApiClient.resolveMediaUrl(rawLogoUrl)
        : null;

    return Card(
      elevation: 0,
      color: Colors.white,
      margin: const EdgeInsets.only(bottom: 10),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: const BorderSide(color: AppColors.rule),
      ),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(18),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 12),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.center,
            children: [
              ClipRRect(
                borderRadius: BorderRadius.circular(14),
                child: logoUrl != null && logoUrl.isNotEmpty
                    ? CachedNetworkImage(
                        imageUrl: logoUrl,
                        width: 52,
                        height: 52,
                        fit: BoxFit.cover,
                        errorWidget: (_, _, _) => _fallbackLogo(),
                      )
                    : _fallbackLogo(),
              ),
              const SizedBox(width: 10),
              Expanded(
                flex: 6,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      job.title,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 13.5,
                        fontWeight: FontWeight.w800,
                        color: AppColors.navy,
                        height: 1.25,
                      ),
                    ),
                    const SizedBox(height: 2),
                    Row(
                      children: [
                        Flexible(
                          child: Text(
                            job.companyName,
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 11.5,
                              color: AppColors.textSecondary,
                            ),
                          ),
                        ),
                        if (job.isCompanyVerified) ...[
                          const SizedBox(width: 4),
                          Tooltip(
                            message:
                                job.verificationBadgeLabel ?? 'Đã xác minh',
                            child: const Icon(
                              Icons.verified_rounded,
                              size: 13.5,
                              color: AppColors.primary,
                            ),
                          ),
                        ],
                      ],
                    ),
                    const SizedBox(height: 6),
                    Wrap(
                      spacing: 5,
                      runSpacing: 4,
                      children: [
                        if (canShowJobRoute(context,
                            isRemote: job.isRemote, jobType: job.jobType))
                          InkWell(
                            key: Key('job-card-route-${job.id}'),
                            onTap: () => openJobRoute(context, job.id),
                            borderRadius: BorderRadius.circular(8),
                            child: Container(
                              padding: const EdgeInsets.symmetric(
                                horizontal: 7,
                                vertical: 2.5,
                              ),
                              decoration: BoxDecoration(
                                color: AppColors.sky,
                                borderRadius: BorderRadius.circular(8),
                              ),
                              child: const Text(
                                'Xem đường đi',
                                style: TextStyle(
                                  fontSize: 10.5,
                                  fontWeight: FontWeight.w800,
                                  color: AppColors.primary,
                                ),
                              ),
                            ),
                          ),
                        if (job.urgent)
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 7,
                              vertical: 2.5,
                            ),
                            decoration: BoxDecoration(
                              color: const Color(0xFFFFE8EB),
                              borderRadius: BorderRadius.circular(8),
                            ),
                            child: const Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Icon(
                                  Icons.bolt_rounded,
                                  size: 12,
                                  color: Color(0xFFE11D48),
                                ),
                                SizedBox(width: 2),
                                Text(
                                  'Tuyển gấp',
                                  style: TextStyle(
                                    fontSize: 10,
                                    fontWeight: FontWeight.w700,
                                    color: Color(0xFFE11D48),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        if (job.matchScore != null && job.matchScore! > 0)
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 7,
                              vertical: 2.5,
                            ),
                            decoration: BoxDecoration(
                              color: AppColors.primaryContainer,
                              borderRadius: BorderRadius.circular(8),
                            ),
                            child: Text(
                              'Phù hợp ${job.matchScore!.round().clamp(0, 100)}%',
                              style: const TextStyle(
                                fontSize: 10,
                                fontWeight: FontWeight.w700,
                                color: AppColors.primary,
                              ),
                            ),
                          ),
                        if (job.isRemote)
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 7,
                              vertical: 2.5,
                            ),
                            decoration: BoxDecoration(
                              color: AppColors.mint,
                              borderRadius: BorderRadius.circular(8),
                            ),
                            child: const Text(
                              'Từ xa',
                              style: TextStyle(
                                fontSize: 10,
                                fontWeight: FontWeight.w700,
                                color: AppColors.success,
                              ),
                            ),
                          ),
                        Container(
                          padding: const EdgeInsets.symmetric(
                            horizontal: 7,
                            vertical: 2.5,
                          ),
                          decoration: BoxDecoration(
                            color: AppColors.sky,
                            borderRadius: BorderRadius.circular(8),
                          ),
                          child: Text(
                            job.categoryName,
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 10,
                              fontWeight: FontWeight.w700,
                              color: AppColors.primary,
                            ),
                          ),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 8),
              Expanded(
                flex: 5,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      CurrencyFormatter.formatSalaryDisplay(
                        salaryDisplay: job.salaryDisplay,
                        salaryType: job.salaryType,
                        salary: job.salary,
                        salaryPerHour: job.salaryPerHour,
                      ),
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 13.5,
                        fontWeight: FontWeight.w800,
                        color: AppColors.primary,
                      ),
                    ),
                    const SizedBox(height: 4),
                    Row(
                      children: [
                        Icon(
                          job.isRemote
                              ? Icons.laptop_mac_rounded
                              : Icons.location_on_outlined,
                          size: 12.5,
                          color: job.isRemote
                              ? AppColors.success
                              : AppColors.textMuted,
                        ),
                        const SizedBox(width: 3),
                        Expanded(
                          child: Text(
                            job.isRemote
                                ? 'Online / Từ xa'
                                : (job.distanceKm != null &&
                                        (job.scoreExplanation
                                                ?.isDistanceApplicable ??
                                            true))
                                    ? LocationService.formatDistance(
                                        job.distanceKm)
                                    : (job.address.isNotEmpty
                                        ? job.address
                                        : 'Linh hoạt'),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: TextStyle(
                              fontSize: 11,
                              color: job.isRemote
                                  ? AppColors.success
                                  : AppColors.textSecondary,
                              fontWeight: job.isRemote
                                  ? FontWeight.w600
                                  : FontWeight.normal,
                            ),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 3),
                    Row(
                      children: [
                        const Icon(
                          Icons.calendar_today_outlined,
                          size: 11.5,
                          color: AppColors.textMuted,
                        ),
                        const SizedBox(width: 3),
                        Expanded(
                          child: Text(
                            _formatShiftTime(job),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 10.5,
                              color: AppColors.textSecondary,
                            ),
                          ),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 4),
              InkWell(
                onTap: onToggleSave,
                borderRadius: BorderRadius.circular(20),
                child: Container(
                  width: 34,
                  height: 34,
                  decoration: BoxDecoration(
                    color: job.isSaved ? const Color(0xFFFFEEF0) : AppColors.snow,
                    shape: BoxShape.circle,
                    border: Border.all(
                      color: job.isSaved
                          ? const Color(0xFFFDA4AF)
                          : AppColors.rule,
                    ),
                  ),
                  child: Icon(
                    job.isSaved
                        ? Icons.favorite_rounded
                        : Icons.favorite_border_rounded,
                    size: 17,
                    color: job.isSaved
                        ? const Color(0xFFE11D48)
                        : AppColors.textSecondary,
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  Widget _fallbackLogo() {
    return Container(
      width: 52,
      height: 52,
      decoration: BoxDecoration(
        color: AppColors.sky,
        borderRadius: BorderRadius.circular(14),
      ),
      child: const Icon(
        Icons.storefront_rounded,
        color: AppColors.primary,
        size: 26,
      ),
    );
  }
}

class _EmptyJobsPlaceholder extends StatelessWidget {
  final String message;
  final String actionLabel;
  final VoidCallback onRetry;

  const _EmptyJobsPlaceholder({
    this.message = 'Chưa có tin tuyển dụng nào để hiển thị.',
    this.actionLabel = 'Tải lại',
    required this.onRetry,
  });

  @override
  Widget build(BuildContext context) {
    return Card(
      elevation: 0,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(18),
        side: const BorderSide(color: AppColors.rule),
      ),
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: Column(
          children: [
            Text(
              message,
              textAlign: TextAlign.center,
              style: const TextStyle(
                fontWeight: FontWeight.w700,
                color: AppColors.navy,
              ),
            ),
            const SizedBox(height: 8),
            OutlinedButton.icon(
              onPressed: onRetry,
              icon: const Icon(Icons.refresh_rounded, size: 18),
              label: Text(actionLabel),
            ),
          ],
        ),
      ),
    );
  }
}

class _ProfileCompletionBanner extends StatelessWidget {
  final bool isGuest;
  final VoidCallback onTap;

  const _ProfileCompletionBanner({
    required this.isGuest,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 14),
      decoration: BoxDecoration(
        gradient: const LinearGradient(
          colors: [Color(0xFFEAF2FF), Color(0xFFDCEAFF)],
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
        ),
        borderRadius: BorderRadius.circular(18),
        border: Border.all(color: const Color(0xFFD2E2FF)),
      ),
      child: Row(
        children: [
          Image.asset(
            'assets/images/illustrations/ai_assistant.png',
            width: 54,
            height: 54,
            fit: BoxFit.contain,
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  isGuest
                      ? 'Đăng nhập & tạo hồ sơ sinh viên'
                      : 'Hoàn thiện hồ sơ của bạn',
                  style: const TextStyle(
                    fontSize: 13.5,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
                const SizedBox(height: 2),
                const Text(
                  'Để nhận gợi ý việc làm phù hợp hơn!',
                  style: TextStyle(
                    fontSize: 11.5,
                    color: AppColors.textSecondary,
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(width: 8),
          ElevatedButton(
            style: ElevatedButton.styleFrom(
              backgroundColor: AppColors.primary,
              foregroundColor: Colors.white,
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
              shape: RoundedRectangleBorder(
                borderRadius: BorderRadius.circular(24),
              ),
              elevation: 0,
            ),
            onPressed: onTap,
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                const Text(
                  'Cập nhật ngay',
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                  ),
                ),
                const SizedBox(width: 4),
                const Icon(Icons.arrow_forward_rounded, size: 14),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
