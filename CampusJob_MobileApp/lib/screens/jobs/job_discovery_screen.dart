import 'dart:async';
import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/services/administrative_service.dart';
import '../../core/services/location_service.dart';
import '../../core/utils/currency_formatter.dart';
import '../../models/job_model.dart';
import '../../providers/auth_provider.dart';
import '../../providers/job_provider.dart';
import '../../providers/notification_provider.dart';
import '../../providers/profile_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/auth_prompt_dialog.dart';
import '../../widgets/campusjob_logo.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/job_card.dart';
import '../../widgets/jobs_map_view.dart';
import '../map/job_map_explorer_screen.dart';
import '../notifications/notifications_screen.dart';
import '../profile/edit_account_screen.dart';
import '../schedule/preferences_screen.dart';
import '../schedule/weekly_schedule_screen.dart';
import 'job_detail_screen.dart';
import 'job_filter_sheet.dart';
import 'saved_jobs_screen.dart';

enum _JobsTab { all, urgent, featured, matching, saved }

class JobDiscoveryScreen extends StatefulWidget {
  const JobDiscoveryScreen({
    super.key,
    this.initialMatchingMinScore,
    this.initialAlertJobIds,
    this.initialShowMatching = false,
  });

  final double? initialMatchingMinScore;
  final List<int>? initialAlertJobIds;
  final bool initialShowMatching;

  @override
  State<JobDiscoveryScreen> createState() => _JobDiscoveryScreenState();
}

class _JobDiscoveryScreenState extends State<JobDiscoveryScreen> {
  static const _quickTags = <String>[
    'Phục vụ',
    'Bán hàng',
    'Gia sư',
    'Nhập liệu',
    'Sự kiện',
  ];

  final _searchController = TextEditingController();
  _JobsTab _activeTab = _JobsTab.all;
  double? _matchingMinScore;
  Set<int> _alertJobIds = <int>{};
  bool _isLocating = false;
  bool _showMapView = false;

  @override
  void initState() {
    super.initState();
    if (widget.initialMatchingMinScore != null || widget.initialShowMatching) {
      _activeTab = _JobsTab.matching;
      _matchingMinScore = widget.initialMatchingMinScore;
    }
    if (widget.initialAlertJobIds != null &&
        widget.initialAlertJobIds!.isNotEmpty) {
      _activeTab = _JobsTab.matching;
      _alertJobIds = widget.initialAlertJobIds!.toSet();
    }
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadData();
    });
  }

  Future<void> _loadData() async {
    final jobProvider = context.read<JobProvider>();
    final authProvider = context.read<AuthProvider>();
    final isSeeker = authProvider.isAuthenticated &&
        (authProvider.currentUser?.isJobSeeker ?? false);
    if (jobProvider.filterUrgentOnly && _activeTab == _JobsTab.all) {
      setState(() => _activeTab = _JobsTab.urgent);
    }
    if (isSeeker) {
      final profileProvider = context.read<ProfileProvider>();
      await profileProvider.fetchProfile();
      if (!mounted) return;
      final prof = profileProvider.profile;
      if (prof != null) {
        jobProvider.syncProfileLocation(prof.latitude, prof.longitude);
      }
    }
    await Future.wait([
      AdministrativeService.instance.loadProvinces(),
      if (jobProvider.categories.isEmpty) jobProvider.fetchCategories(),
      jobProvider.fetchFeaturedJobs(),
      jobProvider.fetchUrgentJobs(),
      jobProvider.searchJobs(),
      if (isSeeker) ...[
        jobProvider.fetchMatchingJobs(),
        jobProvider.fetchSavedJobs(),
        context.read<NotificationProvider>().fetchNotifications(),
      ],
    ]);
  }

  Future<void> _detectCurrentLocation() async {
    setState(() => _isLocating = true);
    final position = await LocationService().getCurrentPosition();
    if (!mounted) return;
    setState(() => _isLocating = false);

    if (position != null) {
      final jobProvider = context.read<JobProvider>();
      jobProvider.updateUserLocation(
        position.latitude,
        position.longitude,
        source: 'gps',
      );
      await jobProvider.searchJobs();
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            'Đã cập nhật GPS (${position.latitude.toStringAsFixed(4)}, ${position.longitude.toStringAsFixed(4)})! Đang lọc việc làm gần bạn.',
          ),
          backgroundColor: AppColors.success,
        ),
      );
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Không thể lấy vị trí. Vui lòng bật định vị thiết bị.'),
          backgroundColor: AppColors.warning,
        ),
      );
    }
  }

  Future<void> _switchTab(_JobsTab nextTab) async {
    setState(() {
      _activeTab = nextTab;
      if (nextTab == _JobsTab.matching || nextTab == _JobsTab.saved) {
        _showMapView = false;
      }
    });
    final jobProvider = context.read<JobProvider>();
    final authProvider = context.read<AuthProvider>();

    if (nextTab == _JobsTab.urgent) {
      await jobProvider.searchJobs(urgentOnly: true, sortBy: 'createdAt');
    } else if (nextTab == _JobsTab.featured) {
      await jobProvider.searchJobs(urgentOnly: false, sortBy: 'salary');
    } else if (nextTab == _JobsTab.matching) {
      if (authProvider.isAuthenticated &&
          (authProvider.currentUser?.isJobSeeker ?? false)) {
        await jobProvider.fetchMatchingJobs();
      }
    } else if (nextTab == _JobsTab.saved) {
      if (authProvider.isAuthenticated &&
          (authProvider.currentUser?.isJobSeeker ?? false)) {
        await jobProvider.fetchSavedJobs();
      }
    } else {
      await jobProvider.searchJobs(urgentOnly: false, sortBy: 'createdAt');
    }
  }

  void _applyQuickTag(String tag) {
    _searchController.text = tag;
    context.read<JobProvider>().searchJobs(keyword: tag);
  }

  void _clearAllFilters() {
    _searchController.clear();
    if (_activeTab == _JobsTab.urgent) {
      setState(() => _activeTab = _JobsTab.all);
    }
    context.read<JobProvider>().resetFilters();
  }

  List<JobSummaryDto> _applyClientFilters(
    List<JobSummaryDto> items,
    JobProvider jp,
  ) {
    final kw = AdministrativeService.foldVi(jp.searchKeyword);
    final selectedIds = jp.selectedCategoryIds;
    final selectedNames = selectedIds.isNotEmpty
        ? jp.categories
            .where((c) => selectedIds.contains(c.categoryId))
            .map((c) => AdministrativeService.foldVi(c.name))
            .toList()
        : const <String>[];

    return items.where((j) {
      if (kw.isNotEmpty) {
        final hay = AdministrativeService.foldVi(
            '${j.title} ${j.companyName} ${j.categoryName} ${j.address}');
        final words = kw.split(' ').where((w) => w.isNotEmpty);
        if (!words.every((w) => hay.contains(w))) return false;
      }
      if (selectedIds.isNotEmpty) {
        final idMatch = selectedIds.contains(j.categoryId);
        final jobCat = AdministrativeService.foldVi(j.categoryName);
        final nameMatch = selectedNames.isNotEmpty &&
            jobCat.isNotEmpty &&
            selectedNames.any(
                (sn) => jobCat.contains(sn) || sn.contains(jobCat));
        if (!idMatch && !nameMatch) return false;
      }
      if (!AdministrativeService.matchesLocationFilter(
        address: j.address,
        provinceName: jp.provinceName,
        districtName: jp.districtName,
      )) {
        return false;
      }
      if (jp.filterUrgentOnly && !j.urgent) return false;
      if (jp.filterRemoteOnly && !j.isRemote) return false;
      if (jp.filterJobType != null &&
          jp.filterJobType! > 0 &&
          j.jobType != jp.filterJobType) {
        return false;
      }
      final sal = (j.salaryPerHour ?? j.salary ?? 0).toDouble();
      if ((jp.filterMinSalary ?? 0) > 0 && sal < jp.filterMinSalary!) {
        return false;
      }
      if ((jp.filterMaxSalary ?? 0) > 0 && sal > jp.filterMaxSalary!) {
        return false;
      }
      return true;
    }).toList();
  }

  List<JobSummaryDto> _enrichWithMatching(
    List<JobSummaryDto> items,
    JobProvider jp,
  ) {
    if (jp.matchingJobs.isEmpty) return items;
    final matchById = {for (final m in jp.matchingJobs) m.jobId: m};
    return items.map((j) {
      final m = matchById[j.id];
      if (m == null) return j;
      return j.copyWith(
        matchScore: j.matchScore ?? m.matchScore,
        matchHighlights:
            j.matchHighlights.isNotEmpty ? j.matchHighlights : m.highlights,
        scoreExplanation: j.scoreExplanation ?? m.explanation,
        isSaved: jp.isJobSaved(j.id) || j.isSaved,
      );
    }).toList();
  }

  List<JobSummaryDto> _resolveVisibleJobs(JobProvider jobProvider) {
    if (_activeTab == _JobsTab.saved) {
      return _applyClientFilters(
        _enrichWithMatching(jobProvider.savedJobs, jobProvider),
        jobProvider,
      );
    }
    if (_activeTab == _JobsTab.matching) {
      final matchingSource = _matchingMinScore != null
          ? jobProvider.matchingJobs
              .where((m) => m.matchScore > _matchingMinScore!)
              .toList()
          : jobProvider.matchingJobs.toList();

      if (_alertJobIds.isNotEmpty) {
        matchingSource.sort((a, b) {
          final aAlert = _alertJobIds.contains(a.jobId) ? 1 : 0;
          final bAlert = _alertJobIds.contains(b.jobId) ? 1 : 0;
          if (aAlert != bAlert) return bAlert.compareTo(aAlert);
          return b.matchScore.compareTo(a.matchScore);
        });
      }

      final mapped = matchingSource
          .map((m) => m.toJobSummary(isSaved: jobProvider.isJobSaved(m.jobId)))
          .toList();
      return _applyClientFilters(mapped, jobProvider);
    }
    if (_activeTab == _JobsTab.featured &&
        jobProvider.activeFilterCount == 0 &&
        jobProvider.searchedJobs.isEmpty &&
        jobProvider.featuredJobs.isNotEmpty) {
      return _enrichWithMatching(jobProvider.featuredJobs, jobProvider);
    }
    return _enrichWithMatching(jobProvider.searchedJobs, jobProvider);
  }

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final jobProvider = context.watch<JobProvider>();
    final authProvider = context.watch<AuthProvider>();
    final notifProvider = context.watch<NotificationProvider>();
    final isWide = MediaQuery.sizeOf(context).width >= 820;
    final isGuest = !authProvider.isAuthenticated;

    // Sync search text field if keyword changed externally (e.g. from HomeScreen)
    if (jobProvider.searchKeyword != _searchController.text &&
        !FocusScope.of(context).hasFocus) {
      _searchController.text = jobProvider.searchKeyword;
    }

    final visibleJobs = _resolveVisibleJobs(jobProvider);
    final urgentList = jobProvider.urgentJobs.isNotEmpty
        ? jobProvider.urgentJobs
        : jobProvider.searchedJobs.where((j) => j.urgent).toList();
    final featuredPreview = (jobProvider.featuredJobs.isNotEmpty
            ? jobProvider.featuredJobs
            : jobProvider.searchedJobs)
        .take(3)
        .toList();

    final tabTitle = switch (_activeTab) {
      _JobsTab.all => 'Tất cả việc làm đang tuyển',
      _JobsTab.urgent => 'Việc làm tuyển gấp',
      _JobsTab.featured => 'Việc làm nổi bật & lương cao',
      _JobsTab.matching => 'Gợi ý phù hợp với bạn',
      _JobsTab.saved => 'Việc làm đang theo dõi',
    };

    return Scaffold(
      backgroundColor: AppColors.snow,
      appBar: AppBar(
        title: const Row(
          children: [
            CampusJobLogo(size: 28, showWordmark: false),
            SizedBox(width: 10),
            Expanded(
              child: Text(
                'Tìm việc làm',
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: TextStyle(
                  fontSize: 18,
                  fontWeight: FontWeight.w800,
                  color: AppColors.navy,
                ),
              ),
            ),
          ],
        ),
        actions: [
          if (isGuest)
            TextButton.icon(
              onPressed: () => authProvider.exitGuestMode(),
              icon: const Icon(Icons.login_rounded, size: 18),
              label: const Text(
                'Đăng nhập',
                style: TextStyle(fontWeight: FontWeight.w700),
              ),
            )
          else ...[
            IconButton(
              icon: const Icon(Icons.bookmark_outline_rounded),
              tooltip: 'Đã lưu',
              onPressed: () => Navigator.push(
                context,
                MaterialPageRoute(builder: (_) => const SavedJobsScreen()),
              ),
            ),
            IconButton(
              tooltip: 'Thông báo',
              onPressed: () => Navigator.push(
                context,
                MaterialPageRoute(builder: (_) => const NotificationsScreen()),
              ),
              icon: notifProvider.unreadCount > 0
                  ? Badge(
                      label: Text('${notifProvider.unreadCount}'),
                      child: const Icon(Icons.notifications_none_rounded),
                    )
                  : const Icon(Icons.notifications_none_rounded),
            ),
          ],
          const SizedBox(width: 4),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: _loadData,
        child: SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.fromLTRB(16, 12, 16, 24),
          child: ResponsiveContainer(
            maxWidth: 1120,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                // 1. HERO SEARCH BANNER (đồng bộ Jobs.tsx trên Web)
                _JobsHeroSearchCard(
                  controller: _searchController,
                  isLocating: _isLocating,
                  activeFilterCount: jobProvider.activeFilterCount,
                  quickTags: _quickTags,
                  activeKeyword: jobProvider.searchKeyword,
                  onSubmitted: (val) =>
                      jobProvider.searchJobs(keyword: val.trim()),
                  onClearKeyword: () {
                    _searchController.clear();
                    jobProvider.searchJobs(keyword: '');
                  },
                  onDetectGps: _detectCurrentLocation,
                  onOpenFilterSheet: () async {
                    final jp = context.read<JobProvider>();
                    final applied = await showModalBottomSheet<bool>(
                      context: context,
                      isScrollControlled: true,
                      builder: (_) => const JobFilterSheet(),
                    );
                    if (applied == true && mounted) {
                      setState(() {
                        if (jp.filterUrgentOnly &&
                            _activeTab != _JobsTab.matching &&
                            _activeTab != _JobsTab.saved) {
                          _activeTab = _JobsTab.urgent;
                        } else if (!jp.filterUrgentOnly &&
                            _activeTab == _JobsTab.urgent) {
                          _activeTab = _JobsTab.all;
                        }
                      });
                    }
                  },
                  onTapQuickTag: _applyQuickTag,
                ),

                const SizedBox(height: 14),

                // 2. THANH 5 TAB PHÂN LOẠI CÔNG VIỆC (đồng bộ Web Jobs.tsx)
                SingleChildScrollView(
                  scrollDirection: Axis.horizontal,
                  child: Row(
                    children: [
                      _JobsTabPill(
                        label: 'Tất cả việc làm',
                        icon: Icons.work_outline_rounded,
                        active: _activeTab == _JobsTab.all,
                        activeColor: const Color(0xFF1877F2),
                        onTap: () => _switchTab(_JobsTab.all),
                      ),
                      const SizedBox(width: 8),
                      _JobsTabPill(
                        label: 'Tuyển gấp',
                        icon: Icons.bolt_rounded,
                        active: _activeTab == _JobsTab.urgent,
                        activeColor: const Color(0xFFDC2626),
                        badgeCount: urgentList.length,
                        onTap: () => _switchTab(_JobsTab.urgent),
                      ),
                      const SizedBox(width: 8),
                      _JobsTabPill(
                        label: 'Nổi bật',
                        icon: Icons.local_fire_department_rounded,
                        active: _activeTab == _JobsTab.featured,
                        activeColor: const Color(0xFFD97706),
                        onTap: () => _switchTab(_JobsTab.featured),
                      ),
                      const SizedBox(width: 8),
                      _JobsTabPill(
                        label: 'Gợi ý cho bạn',
                        icon: Icons.trending_up_rounded,
                        active: _activeTab == _JobsTab.matching,
                        activeColor: const Color(0xFF9333EA),
                        badgeCount: jobProvider.matchingJobs.length,
                        onTap: () => _switchTab(_JobsTab.matching),
                      ),
                      const SizedBox(width: 8),
                      _JobsTabPill(
                        label: 'Theo dõi',
                        icon: Icons.favorite_rounded,
                        active: _activeTab == _JobsTab.saved,
                        activeColor: const Color(0xFFE11D48),
                        badgeCount: jobProvider.savedJobs.length,
                        onTap: () => _switchTab(_JobsTab.saved),
                      ),
                    ],
                  ),
                ),

                // 3. CHIPS BỘ LỌC ĐANG ÁP DỤNG (nếu có)
                if (jobProvider.activeFilterCount > 0) ...[
                  const SizedBox(height: 12),
                  _ActiveFilterChipsBar(
                    jobProvider: jobProvider,
                    onClearAll: _clearAllFilters,
                    onClearKeyword: () {
                      _searchController.clear();
                      jobProvider.searchJobs(keyword: '');
                    },
                    onClearUrgent: () {
                      if (_activeTab == _JobsTab.urgent) {
                        setState(() => _activeTab = _JobsTab.all);
                      }
                      jobProvider.searchJobs(urgentOnly: false);
                    },
                  ),
                ],

                // 4. DANH MỤC NGÀNH NGHỀ NHANH (Chọn nhiều giống Web)
                if (jobProvider.categories.isNotEmpty &&
                    _activeTab != _JobsTab.saved) ...[
                  const SizedBox(height: 14),
                  SizedBox(
                    height: 36,
                    child: ListView(
                      scrollDirection: Axis.horizontal,
                      children: [
                        Padding(
                          padding: const EdgeInsets.only(right: 8),
                          child: ChoiceChip(
                            label: const Text('Tất cả ngành'),
                            selected: jobProvider.selectedCategoryIds.isEmpty,
                            onSelected: (_) =>
                                jobProvider.searchJobs(categoryIds: const []),
                          ),
                        ),
                        ...jobProvider.categories.map(
                          (cat) => Padding(
                            padding: const EdgeInsets.only(right: 8),
                            child: ChoiceChip(
                              label: Text(cat.name),
                              selected: jobProvider.selectedCategoryIds
                                  .contains(cat.categoryId),
                              onSelected: (_) => jobProvider
                                  .toggleCategoryFilter(cat.categoryId),
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ],

                // 5. BANNER / SHOWCASE THEO TAB (đồng bộ Web Jobs.tsx)
                if (_activeTab == _JobsTab.all &&
                    jobProvider.activeFilterCount == 0) ...[
                  if (urgentList.isNotEmpty) ...[
                    const SizedBox(height: 18),
                    _UrgentShowcaseCard(
                      jobs: urgentList,
                      onShuffle: jobProvider.shuffleUrgentJobs,
                      onSeeAll: () => _switchTab(_JobsTab.urgent),
                      onTapJob: (job) => Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => JobDetailScreen(jobId: job.id),
                        ),
                      ),
                    ),
                  ],
                  if (featuredPreview.isNotEmpty) ...[
                    const SizedBox(height: 14),
                    _FeaturedCompactCard(
                      jobs: featuredPreview,
                      onSeeAll: () => _switchTab(_JobsTab.featured),
                      onTapJob: (job) => Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => JobDetailScreen(jobId: job.id),
                        ),
                      ),
                    ),
                  ],
                ] else if (_activeTab == _JobsTab.urgent) ...[
                  const SizedBox(height: 14),
                  const _TabBannerCard(
                    bgColor: Color(0xFFFFF5F5),
                    borderColor: Color(0xFFFECACA),
                    titleColor: Color(0xFF991B1B),
                    textColor: Color(0xFFB91C1C),
                    title: 'Việc làm tuyển gấp trong ngày',
                    subtitle:
                        'Các vị trí cần nhân sự đi làm ngay hoặc ca gần nhất. Ưu tiên duyệt nhanh.',
                    pillText: 'Tuyển dụng gấp',
                  ),
                ] else if (_activeTab == _JobsTab.featured) ...[
                  const SizedBox(height: 14),
                  const _TabBannerCard(
                    bgColor: Color(0xFFFFFBEB),
                    borderColor: Color(0xFFFDE68A),
                    titleColor: Color(0xFF92400E),
                    textColor: Color(0xFFB45309),
                    title: 'Việc làm nổi bật & lương cao',
                    subtitle:
                        'Các vị trí được quan tâm nhiều nhất, thu nhập tốt và môi trường minh bạch.',
                    pillText: 'Lương thưởng hấp dẫn',
                  ),
                ] else if (_activeTab == _JobsTab.matching) ...[
                  if (_matchingMinScore != null) ...[
                    const SizedBox(height: 14),
                    _TabBannerCard(
                      bgColor: const Color(0xFFFFF7ED),
                      borderColor: const Color(0xFFFED7AA),
                      titleColor: const Color(0xFF9A3412),
                      textColor: const Color(0xFFC2410C),
                      title:
                          'Đang lọc: Việc làm phù hợp > ${_matchingMinScore!.round()}%',
                      subtitle: _alertJobIds.isNotEmpty
                          ? 'Hiển thị ${visibleJobs.length} việc làm vượt ngưỡng (ưu tiên các việc mới từ thông báo lên đầu).'
                          : 'Hiển thị ${visibleJobs.length} việc làm đạt điểm Match Score > ${_matchingMinScore!.round()}%.',
                      actions: [
                        OutlinedButton(
                          onPressed: () => Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => const PreferencesScreen(),
                            ),
                          ),
                          child: const Text('Chỉnh ngưỡng',
                              style: TextStyle(fontSize: 12)),
                        ),
                        ElevatedButton(
                          style: ElevatedButton.styleFrom(
                            backgroundColor: const Color(0xFFEA580C),
                            padding: const EdgeInsets.symmetric(
                                horizontal: 12, vertical: 8),
                          ),
                          onPressed: () => setState(() {
                            _matchingMinScore = null;
                            _alertJobIds = <int>{};
                          }),
                          child: const Text('Xem tất cả',
                              style: TextStyle(fontSize: 12)),
                        ),
                      ],
                    ),
                  ],
                  const SizedBox(height: 14),
                  _TabBannerCard(
                    bgColor: const Color(0xFFFAF5FF),
                    borderColor: const Color(0xFFE9D5FF),
                    titleColor: const Color(0xFF581C87),
                    textColor: const Color(0xFF7E22CE),
                    title: 'Gợi ý việc làm phù hợp theo hồ sơ của bạn',
                    subtitle:
                        'Thuật toán phân tích lịch rảnh, khoảng cách di chuyển và ngành nghề quan tâm.',
                    actions: isGuest
                        ? null
                        : [
                            ElevatedButton(
                              style: ElevatedButton.styleFrom(
                                backgroundColor: const Color(0xFF059669),
                                padding: const EdgeInsets.symmetric(
                                    horizontal: 12, vertical: 8),
                              ),
                              onPressed: () => Navigator.push(
                                context,
                                MaterialPageRoute(
                                    builder: (_) =>
                                        const WeeklyScheduleScreen()),
                              ),
                              child: const Text('Lịch cá nhân',
                                  style: TextStyle(fontSize: 12)),
                            ),
                            OutlinedButton(
                              onPressed: () => Navigator.push(
                                context,
                                MaterialPageRoute(
                                    builder: (_) => const PreferencesScreen()),
                              ),
                              child: const Text('Trọng số gợi ý',
                                  style: TextStyle(fontSize: 12)),
                            ),
                          ],
                  ),
                ] else if (_activeTab == _JobsTab.saved) ...[
                  const SizedBox(height: 14),
                  _TabBannerCard(
                    bgColor: const Color(0xFFFFF1F2),
                    borderColor: const Color(0xFFFECDD3),
                    titleColor: const Color(0xFF881337),
                    textColor: const Color(0xFFBE123C),
                    title: 'Việc làm đã lưu & đang theo dõi',
                    subtitle:
                        'Danh sách công việc bạn đã thả tim để theo dõi hoặc ứng tuyển sau.',
                    pillText: '${jobProvider.savedJobs.length} đã lưu',
                  ),
                ],

                const SizedBox(height: 18),

                // 6. TIÊU ĐỀ KẾT QUẢ + SẮP XẾP + CHUYỂN BẢN ĐỒ
                Row(
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            tabTitle,
                            style: const TextStyle(
                              fontSize: 16.5,
                              fontWeight: FontWeight.w800,
                              color: AppColors.navy,
                            ),
                          ),
                          Text(
                            'Tìm thấy ${(_activeTab == _JobsTab.matching || _activeTab == _JobsTab.saved) ? visibleJobs.length : jobProvider.totalCount} việc làm phù hợp',
                            style: const TextStyle(
                              fontSize: 12,
                              color: AppColors.textSecondary,
                            ),
                          ),
                        ],
                      ),
                    ),
                    if (_activeTab != _JobsTab.saved &&
                        _activeTab != _JobsTab.matching)
                      PopupMenuButton<String>(
                        tooltip: 'Sắp xếp',
                        initialValue: jobProvider.sortBy,
                        onSelected: (val) =>
                            jobProvider.searchJobs(sortBy: val),
                        itemBuilder: (_) => [
                          const PopupMenuItem(
                              value: 'createdAt', child: Text('Mới nhất')),
                          const PopupMenuItem(
                              value: 'salary', child: Text('Lương cao nhất')),
                          if (jobProvider.userLatitude != null &&
                              jobProvider.userLongitude != null)
                            const PopupMenuItem(
                                value: 'distance', child: Text('Gần bạn nhất')),
                        ],
                        child: Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 10, vertical: 6),
                          decoration: BoxDecoration(
                            color: Colors.white,
                            borderRadius: BorderRadius.circular(12),
                            border: Border.all(color: AppColors.rule),
                          ),
                          child: Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              const Icon(Icons.sort_rounded,
                                  size: 15, color: AppColors.navy),
                              const SizedBox(width: 4),
                              Text(
                                jobProvider.sortBy == 'salary'
                                    ? 'Lương cao'
                                    : jobProvider.sortBy == 'distance'
                                        ? 'Gần nhất'
                                        : 'Mới nhất',
                                style: const TextStyle(
                                  fontSize: 11.5,
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.navy,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                    if (_activeTab != _JobsTab.saved &&
                        _activeTab != _JobsTab.matching) ...[
                      const SizedBox(width: 6),
                      OutlinedButton.icon(
                        style: OutlinedButton.styleFrom(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 10, vertical: 6),
                          visualDensity: VisualDensity.compact,
                          backgroundColor:
                              _showMapView ? AppColors.sky : Colors.white,
                        ),
                        onPressed: () {
                          final jp = context.read<JobProvider>();
                          Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => JobMapExplorerScreen(
                                initialKeyword: jp.searchKeyword.trim().isNotEmpty
                                    ? jp.searchKeyword.trim()
                                    : null,
                                initialCategoryId: jp.selectedCategoryIds.isNotEmpty
                                    ? jp.selectedCategoryIds.first
                                    : null,
                                initialUrgentOnly: jp.filterUrgentOnly ||
                                    _activeTab == _JobsTab.urgent,
                                initialProvinceCode: jp.provinceCode.isNotEmpty
                                    ? jp.provinceCode
                                    : null,
                              ),
                            ),
                          );
                        },
                        icon: Icon(
                          _showMapView
                              ? Icons.list_alt_rounded
                              : Icons.map_outlined,
                          size: 16,
                        ),
                        label: Text(
                          _showMapView ? 'Danh sách' : 'Bản đồ',
                          style: const TextStyle(fontSize: 12),
                        ),
                      ),
                    ],
                  ],
                ),

                const SizedBox(height: 12),

                if (!isGuest &&
                    _activeTab == _JobsTab.matching &&
                    !jobProvider.isLoadingMatching &&
                    jobProvider.matchingJobs.any((m) =>
                        (m.explanation?.isSeekerLocationMissing ?? false) ||
                        (m.explanation?.isSeekerScheduleMissing ?? false)))
                  Builder(builder: (context) {
                    final missingLoc = jobProvider.matchingJobs.any(
                        (m) => m.explanation?.isSeekerLocationMissing ?? false);
                    final missingSched = jobProvider.matchingJobs.any(
                        (m) => m.explanation?.isSeekerScheduleMissing ?? false);
                    final title = missingLoc && missingSched
                        ? 'Chưa thiết lập vị trí và lịch mong muốn nhận việc'
                        : missingLoc
                            ? 'Chưa thiết lập địa chỉ & tọa độ nơi ở'
                            : 'Chưa thiết lập lịch mong muốn nhận việc';
                    final desc = missingLoc && missingSched
                        ? 'Hệ thống đang tạm bỏ qua tiêu chí khoảng cách và lịch nhận việc để không chấm lệch điểm. Hoàn thiện để gợi ý sát nhu cầu hơn.'
                        : missingLoc
                            ? 'Hệ thống đang tạm bỏ qua tiêu chí khoảng cách để không loại nhầm việc quanh bạn. Cập nhật vị trí để gợi ý chính xác hơn.'
                            : 'Hệ thống đang tạm bỏ qua tiêu chí lịch nhận việc để không bơm điểm ảo. Chọn khung giờ mong muốn nhận việc để gợi ý ca làm khớp nhất.';
                    return Container(
                      margin: const EdgeInsets.only(bottom: 12),
                      padding: const EdgeInsets.all(12),
                      decoration: BoxDecoration(
                        color: const Color(0xFFFFFBEB),
                        borderRadius: BorderRadius.circular(14),
                        border: Border.all(color: const Color(0xFFFDE68A)),
                      ),
                      child: Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Icon(
                            missingLoc
                                ? Icons.location_off_outlined
                                : Icons.schedule_outlined,
                            color: const Color(0xFFB45309),
                            size: 20,
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  title,
                                  style: const TextStyle(
                                    fontSize: 13,
                                    fontWeight: FontWeight.w700,
                                    color: Color(0xFF78350F),
                                  ),
                                ),
                                const SizedBox(height: 3),
                                Text(
                                  desc,
                                  style: const TextStyle(
                                    fontSize: 12,
                                    height: 1.35,
                                    color: Color(0xFF92400E),
                                  ),
                                ),
                                const SizedBox(height: 8),
                                Wrap(
                                  spacing: 8,
                                  runSpacing: 6,
                                  children: [
                                    if (missingLoc)
                                      SizedBox(
                                        height: 32,
                                        child: ElevatedButton(
                                          onPressed: () async {
                                            await Navigator.of(context).push(
                                              MaterialPageRoute(
                                                builder: (_) =>
                                                    const EditAccountScreen(),
                                              ),
                                            );
                                            if (mounted) {
                                              jobProvider.fetchMatchingJobs();
                                            }
                                          },
                                          style: ElevatedButton.styleFrom(
                                            backgroundColor:
                                                const Color(0xFFD97706),
                                            foregroundColor: Colors.white,
                                            elevation: 0,
                                            padding: const EdgeInsets.symmetric(
                                                horizontal: 12),
                                            shape: RoundedRectangleBorder(
                                              borderRadius:
                                                  BorderRadius.circular(20),
                                            ),
                                          ),
                                          child: const Text(
                                            'Cập nhật vị trí',
                                            style: TextStyle(
                                              fontSize: 12,
                                              fontWeight: FontWeight.w700,
                                            ),
                                          ),
                                        ),
                                      ),
                                    if (missingSched)
                                      SizedBox(
                                        height: 32,
                                        child: OutlinedButton(
                                          onPressed: () async {
                                            await Navigator.of(context).push(
                                              MaterialPageRoute(
                                                builder: (_) =>
                                                    const WeeklyScheduleScreen(),
                                              ),
                                            );
                                            if (mounted) {
                                              jobProvider.fetchMatchingJobs();
                                            }
                                          },
                                          style: OutlinedButton.styleFrom(
                                            backgroundColor: Colors.white,
                                            foregroundColor:
                                                const Color(0xFF78350F),
                                            side: const BorderSide(
                                                color: Color(0xFFF59E0B)),
                                            padding: const EdgeInsets.symmetric(
                                                horizontal: 12),
                                            shape: RoundedRectangleBorder(
                                              borderRadius:
                                                  BorderRadius.circular(20),
                                            ),
                                          ),
                                          child: const Text(
                                            'Cập nhật lịch nhận việc',
                                            style: TextStyle(
                                              fontSize: 12,
                                              fontWeight: FontWeight.w700,
                                            ),
                                          ),
                                        ),
                                      ),
                                  ],
                                ),
                              ],
                            ),
                          ),
                        ],
                      ),
                    );
                  }),

                // 7. NỘI DUNG DANH SÁCH / BẢN ĐỒ / TRẠNG THÁI ĐẶC BIỆT
                if (isGuest &&
                    (_activeTab == _JobsTab.matching ||
                        _activeTab == _JobsTab.saved))
                  _GuestRequiredCard(
                    title: _activeTab == _JobsTab.matching
                        ? 'Đăng nhập để xem gợi ý việc làm phù hợp'
                        : 'Đăng nhập để xem việc làm đã lưu',
                    description: _activeTab == _JobsTab.matching
                        ? 'Hệ thống cần lịch rảnh học tập và tiêu chí cá nhân để gợi ý việc phù hợp nhất.'
                        : 'Đăng nhập giúp đồng bộ các tin tuyển dụng bạn đã lưu trên mọi thiết bị.',
                    accentColor: _activeTab == _JobsTab.matching
                        ? const Color(0xFF9333EA)
                        : const Color(0xFFE11D48),
                    onLogin: () => authProvider.exitGuestMode(),
                  )
                else if ((_activeTab == _JobsTab.saved &&
                        jobProvider.isLoadingSaved) ||
                    (_activeTab == _JobsTab.matching &&
                        jobProvider.isLoadingMatching) ||
                    (_activeTab != _JobsTab.saved &&
                        _activeTab != _JobsTab.matching &&
                        jobProvider.isLoadingSearch))
                  const Padding(
                    padding: EdgeInsets.symmetric(vertical: 48),
                    child: Center(child: CircularProgressIndicator()),
                  )
                else if ((_activeTab == _JobsTab.matching &&
                        jobProvider.matchingError != null &&
                        visibleJobs.isEmpty) ||
                    (_activeTab == _JobsTab.saved &&
                        jobProvider.savedError != null &&
                        visibleJobs.isEmpty) ||
                    (_activeTab != _JobsTab.matching &&
                        _activeTab != _JobsTab.saved &&
                        jobProvider.errorMessage != null &&
                        visibleJobs.isEmpty))
                  EmptyState(
                    icon: Icons.error_outline_rounded,
                    title: 'Không thể tải danh sách việc làm',
                    description: _activeTab == _JobsTab.matching
                        ? (jobProvider.matchingError ??
                            'Đã xảy ra lỗi khi tải gợi ý việc làm.')
                        : _activeTab == _JobsTab.saved
                            ? (jobProvider.savedError ??
                                'Đã xảy ra lỗi khi tải việc làm đã lưu.')
                            : (jobProvider.errorMessage ??
                                'Vui lòng kiểm tra kết nối mạng và thử lại.'),
                    buttonText: 'Thử lại',
                    onButtonPressed: () {
                      if (_activeTab == _JobsTab.matching) {
                        jobProvider.fetchMatchingJobs();
                      } else if (_activeTab == _JobsTab.saved) {
                        jobProvider.fetchSavedJobs();
                      } else {
                        jobProvider.searchJobs();
                      }
                    },
                  )
                else if (visibleJobs.isEmpty)
                  EmptyState(
                    icon: Icons.work_off_outlined,
                    title: _activeTab == _JobsTab.saved
                        ? 'Bạn chưa lưu công việc nào'
                        : 'Không tìm thấy công việc phù hợp',
                    description: _activeTab == _JobsTab.saved
                        ? 'Nhấn biểu tượng lưu trên thẻ việc làm để theo dõi tại đây.'
                        : _activeTab == _JobsTab.matching
                            ? 'Thử tải lại gợi ý hoặc điều chỉnh lịch nhận việc / tiêu chí tìm việc.'
                            : 'Thử xóa bớt bộ lọc hoặc thay đổi từ khóa tìm kiếm.',
                    buttonText: _activeTab == _JobsTab.saved
                        ? 'Khám phá việc làm'
                        : _activeTab == _JobsTab.matching
                            ? 'Tải lại gợi ý'
                            : 'Đặt lại bộ lọc',
                    onButtonPressed: () {
                      if (_activeTab == _JobsTab.saved) {
                        _switchTab(_JobsTab.all);
                      } else if (_activeTab == _JobsTab.matching) {
                        setState(() {
                          _matchingMinScore = null;
                          _alertJobIds = <int>{};
                        });
                        jobProvider.fetchMatchingJobs();
                      } else {
                        _clearAllFilters();
                      }
                    },
                  )
                else if (_showMapView)
                  JobsMapView(
                    jobs: visibleJobs,
                    userLatitude: jobProvider.userLatitude,
                    userLongitude: jobProvider.userLongitude,
                    onOpenJob: (job) => Navigator.push(
                      context,
                      MaterialPageRoute(
                        builder: (_) => JobDetailScreen(jobId: job.id),
                      ),
                    ),
                  )
                else if (isWide)
                  GridView.builder(
                    shrinkWrap: true,
                    physics: const NeverScrollableScrollPhysics(),
                    gridDelegate:
                        const SliverGridDelegateWithFixedCrossAxisCount(
                      crossAxisCount: 2,
                      crossAxisSpacing: 14,
                      mainAxisSpacing: 12,
                      mainAxisExtent: 248,
                    ),
                    itemCount: visibleJobs.length,
                    itemBuilder: (context, index) {
                      final job = visibleJobs[index];
                      return JobCard(
                        job: job,
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) => JobDetailScreen(jobId: job.id),
                          ),
                        ),
                        onToggleSave: () {
                          if (isGuest) {
                            showGuestAuthPrompt(context,
                                actionLabel: 'lưu công việc này');
                            return;
                          }
                          jobProvider.toggleSaveJob(job.id);
                        },
                      );
                    },
                  )
                else
                  ListView.builder(
                    shrinkWrap: true,
                    physics: const NeverScrollableScrollPhysics(),
                    itemCount: visibleJobs.length,
                    itemBuilder: (context, index) {
                      final job = visibleJobs[index];
                      return JobCard(
                        job: job,
                        onTap: () => Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) => JobDetailScreen(jobId: job.id),
                          ),
                        ),
                        onToggleSave: () {
                          if (isGuest) {
                            showGuestAuthPrompt(context,
                                actionLabel: 'lưu công việc này');
                            return;
                          }
                          jobProvider.toggleSaveJob(job.id);
                        },
                      );
                    },
                  ),
                if (!_showMapView &&
                    _activeTab != _JobsTab.saved &&
                    _activeTab != _JobsTab.matching &&
                    jobProvider.hasNextPage)
                  Padding(
                    padding: const EdgeInsets.only(top: 10, bottom: 8),
                    child: Center(
                      child: OutlinedButton.icon(
                        onPressed: jobProvider.isLoadingMore
                            ? null
                            : () => jobProvider.loadMoreJobs(),
                        icon: jobProvider.isLoadingMore
                            ? const SizedBox(
                                width: 16,
                                height: 16,
                                child: CircularProgressIndicator(strokeWidth: 2),
                              )
                            : const Icon(Icons.expand_more_rounded),
                        label: Text(
                          jobProvider.isLoadingMore
                              ? 'Đang tải thêm...'
                              : 'Tải thêm việc làm (${visibleJobs.length}/${jobProvider.totalCount})',
                        ),
                      ),
                    ),
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _JobsHeroSearchCard extends StatelessWidget {
  final TextEditingController controller;
  final bool isLocating;
  final int activeFilterCount;
  final List<String> quickTags;
  final String activeKeyword;
  final ValueChanged<String> onSubmitted;
  final VoidCallback onClearKeyword;
  final VoidCallback onDetectGps;
  final VoidCallback onOpenFilterSheet;
  final ValueChanged<String> onTapQuickTag;

  const _JobsHeroSearchCard({
    required this.controller,
    required this.isLocating,
    required this.activeFilterCount,
    required this.quickTags,
    required this.activeKeyword,
    required this.onSubmitted,
    required this.onClearKeyword,
    required this.onDetectGps,
    required this.onOpenFilterSheet,
    required this.onTapQuickTag,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(22),
        gradient: const LinearGradient(
          colors: [Color(0xFFEEF4FF), Color(0xFFF6F9FF)],
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
        ),
        border: Border.all(color: const Color(0xFFD9E3F7)),
      ),
      clipBehavior: Clip.antiAlias,
      child: Stack(
        children: [
          Positioned(
            right: -12,
            top: 0,
            bottom: 0,
            width: 150,
            child: Opacity(
              opacity: 0.35,
              child: Image.asset(
                'assets/images/home/banner_student.jpg',
                fit: BoxFit.cover,
                alignment: Alignment.topRight,
              ),
            ),
          ),
          Positioned.fill(
            child: DecoratedBox(
              decoration: BoxDecoration(
                gradient: LinearGradient(
                  colors: [
                    const Color(0xFFEEF4FF),
                    const Color(0xFFEEF4FF).withValues(alpha: 0.92),
                    const Color(0xFFEEF4FF).withValues(alpha: 0.0),
                  ],
                  stops: const [0.0, 0.55, 1.0],
                  begin: Alignment.centerLeft,
                  end: Alignment.centerRight,
                ),
              ),
            ),
          ),
          Padding(
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  'Tìm việc làm part-time phù hợp với sinh viên',
                  style: TextStyle(
                    fontSize: 17,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                    height: 1.25,
                  ),
                ),
                const SizedBox(height: 4),
                const Text(
                  'Hàng ngàn công việc linh hoạt, gần trường, phù hợp lịch học của bạn.',
                  style: TextStyle(
                    fontSize: 12.5,
                    color: AppColors.textSecondary,
                  ),
                ),
                const SizedBox(height: 12),
                Row(
                  children: [
                    Expanded(
                      child: Container(
                        height: 46,
                        decoration: BoxDecoration(
                          color: Colors.white,
                          borderRadius: BorderRadius.circular(14),
                          border: Border.all(color: AppColors.rule),
                        ),
                        child: ValueListenableBuilder<TextEditingValue>(
                          valueListenable: controller,
                          builder: (context, value, _) => TextField(
                            controller: controller,
                            textInputAction: TextInputAction.search,
                            onSubmitted: onSubmitted,
                            decoration: InputDecoration(
                              filled: false,
                              hintText: 'Nhập tên công việc, công ty...',
                              hintStyle: const TextStyle(
                                fontSize: 13,
                                color: AppColors.textMuted,
                              ),
                              prefixIcon: const Icon(
                                Icons.search_rounded,
                                size: 20,
                                color: AppColors.primary,
                              ),
                              suffixIcon: value.text.isNotEmpty
                                  ? IconButton(
                                      icon: const Icon(Icons.clear, size: 17),
                                      onPressed: onClearKeyword,
                                    )
                                  : null,
                              border: InputBorder.none,
                              enabledBorder: InputBorder.none,
                              focusedBorder: InputBorder.none,
                              contentPadding:
                                  const EdgeInsets.symmetric(vertical: 12),
                            ),
                          ),
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Material(
                      color: Colors.white,
                      borderRadius: BorderRadius.circular(14),
                      child: InkWell(
                        onTap: isLocating ? null : onDetectGps,
                        borderRadius: BorderRadius.circular(14),
                        child: Container(
                          width: 46,
                          height: 46,
                          decoration: BoxDecoration(
                            borderRadius: BorderRadius.circular(14),
                            border: Border.all(color: AppColors.rule),
                          ),
                          child: isLocating
                              ? const Padding(
                                  padding: EdgeInsets.all(13),
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2,
                                  ),
                                )
                              : const Icon(
                                  Icons.my_location_rounded,
                                  color: AppColors.primary,
                                  size: 20,
                                ),
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Stack(
                      clipBehavior: Clip.none,
                      children: [
                        Material(
                          color: AppColors.primary,
                          borderRadius: BorderRadius.circular(14),
                          child: InkWell(
                            onTap: onOpenFilterSheet,
                            borderRadius: BorderRadius.circular(14),
                            child: const SizedBox(
                              width: 46,
                              height: 46,
                              child: Icon(
                                Icons.tune_rounded,
                                color: Colors.white,
                                size: 20,
                              ),
                            ),
                          ),
                        ),
                        if (activeFilterCount > 0)
                          Positioned(
                            right: -4,
                            top: -4,
                            child: Container(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 5, vertical: 1),
                              decoration: BoxDecoration(
                                color: AppColors.sun,
                                borderRadius: BorderRadius.circular(10),
                                border: Border.all(color: Colors.white),
                              ),
                              child: Text(
                                '$activeFilterCount',
                                style: const TextStyle(
                                  fontSize: 10,
                                  fontWeight: FontWeight.w800,
                                  color: AppColors.navy,
                                ),
                              ),
                            ),
                          ),
                      ],
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                Wrap(
                  spacing: 6,
                  runSpacing: 6,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: [
                    const Text(
                      'Gợi ý:',
                      style: TextStyle(
                        fontSize: 11.5,
                        fontWeight: FontWeight.w600,
                        color: AppColors.textSecondary,
                      ),
                    ),
                    ...quickTags.map((tag) {
                      final isSelected = activeKeyword.toLowerCase() ==
                          tag.toLowerCase();
                      return InkWell(
                        onTap: () => onTapQuickTag(tag),
                        borderRadius: BorderRadius.circular(16),
                        child: Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 10, vertical: 4),
                          decoration: BoxDecoration(
                            color: isSelected
                                ? AppColors.primary
                                : Colors.white.withValues(alpha: 0.92),
                            borderRadius: BorderRadius.circular(16),
                            border: Border.all(
                              color: isSelected
                                  ? AppColors.primary
                                  : AppColors.rule,
                            ),
                          ),
                          child: Text(
                            tag,
                            style: TextStyle(
                              fontSize: 11.5,
                              fontWeight: FontWeight.w600,
                              color:
                                  isSelected ? Colors.white : AppColors.navy,
                            ),
                          ),
                        ),
                      );
                    }),
                  ],
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _JobsTabPill extends StatelessWidget {
  final String label;
  final IconData icon;
  final bool active;
  final Color activeColor;
  final int badgeCount;
  final VoidCallback onTap;

  const _JobsTabPill({
    required this.label,
    required this.icon,
    required this.active,
    required this.activeColor,
    this.badgeCount = 0,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return Material(
      color: active ? activeColor : Colors.white,
      borderRadius: BorderRadius.circular(24),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(24),
        child: Container(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(24),
            border: Border.all(
              color: active ? activeColor : AppColors.rule,
            ),
          ),
          child: Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(
                icon,
                size: 15,
                color: active ? Colors.white : activeColor,
              ),
              const SizedBox(width: 5),
              Text(
                label,
                style: TextStyle(
                  fontSize: 12.5,
                  fontWeight: FontWeight.w700,
                  color: active ? Colors.white : AppColors.navy,
                ),
              ),
              if (badgeCount > 0) ...[
                const SizedBox(width: 5),
                Container(
                  padding:
                      const EdgeInsets.symmetric(horizontal: 6, vertical: 1),
                  decoration: BoxDecoration(
                    color: active
                        ? Colors.white
                        : activeColor.withValues(alpha: 0.14),
                    borderRadius: BorderRadius.circular(12),
                  ),
                  child: Text(
                    '$badgeCount',
                    style: TextStyle(
                      fontSize: 10,
                      fontWeight: FontWeight.w800,
                      color: activeColor,
                    ),
                  ),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}

class _ActiveFilterChipsBar extends StatelessWidget {
  final JobProvider jobProvider;
  final VoidCallback onClearAll;
  final VoidCallback onClearKeyword;
  final VoidCallback onClearUrgent;

  const _ActiveFilterChipsBar({
    required this.jobProvider,
    required this.onClearAll,
    required this.onClearKeyword,
    required this.onClearUrgent,
  });

  String _salaryChipLabel() {
    final minS = jobProvider.filterMinSalary;
    final maxS = jobProvider.filterMaxSalary;
    if (minS == null && maxS == 25000) return 'Dưới 25.000 VNĐ/giờ';
    if (minS == 25000 && maxS == 40000) return '25.000 – 40.000 VNĐ/giờ';
    if (minS == 40000 && maxS == null) return 'Trên 40.000 VNĐ/giờ';
    return 'Mức lương đã lọc';
  }

  @override
  Widget build(BuildContext context) {
    final chips = <(String, VoidCallback)>[];

    if (jobProvider.filterUrgentOnly) {
      chips.add(('Chỉ tin tuyển gấp', onClearUrgent));
    }
    if (jobProvider.searchKeyword.isNotEmpty) {
      chips.add(('Từ khóa: "${jobProvider.searchKeyword}"', onClearKeyword));
    }
    if (jobProvider.districtCode.isNotEmpty) {
      final dist = AdministrativeService.instance.getDistrictByCode(
        jobProvider.provinceCode,
        jobProvider.districtCode,
      );
      chips.add((
        'Khu vực: ${dist?.name ?? jobProvider.districtName}',
        () => jobProvider.searchJobs(districtCode: '', districtName: ''),
      ));
    } else if (jobProvider.provinceCode.isNotEmpty) {
      final prov = AdministrativeService.instance
          .getProvinceByCode(jobProvider.provinceCode);
      chips.add((
        'Tỉnh/Thành: ${prov?.name ?? jobProvider.provinceName}',
        () => jobProvider.searchJobs(
          provinceCode: '',
          districtCode: '',
          provinceName: '',
          districtName: '',
        ),
      ));
    }
    for (final cid in jobProvider.selectedCategoryIds) {
      final catName = jobProvider.categories
          .where((c) => c.categoryId == cid)
          .map((c) => c.name)
          .firstOrNull;
      chips.add((
        'Ngành: ${catName ?? '#$cid'}',
        () => jobProvider.toggleCategoryFilter(cid),
      ));
    }
    if (jobProvider.filterJobType != null) {
      final label = switch (jobProvider.filterJobType) {
        1 => 'Loại hình: Theo ca cụ thể',
        2 => 'Loại hình: Part-time định kỳ theo tuần',
        3 => 'Loại hình: Dự án / Freelance',
        _ => 'Loại hình',
      };
      chips.add((label, () => jobProvider.searchJobs(jobType: 0)));
    }
    if (jobProvider.filterRemoteOnly) {
      chips.add((
        '🌐 Làm việc online từ xa',
        () => jobProvider.searchJobs(remoteOnly: false),
      ));
    }
    if ((jobProvider.filterMinSalary ?? 0) > 0 ||
        (jobProvider.filterMaxSalary ?? 0) > 0) {
      chips.add((
        _salaryChipLabel(),
        () => jobProvider.searchJobs(minSalary: 0, maxSalary: 0),
      ));
    }
    if ((jobProvider.filterRadiusKm ?? 0) > 0) {
      chips.add((
        'Bán kính ${jobProvider.filterRadiusKm!.round()} km',
        () => jobProvider.searchJobs(radiusKm: 0),
      ));
    }

    if (chips.isEmpty) return const SizedBox.shrink();

    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(10),
      decoration: BoxDecoration(
        color: const Color(0xFFEFF6FF),
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: const Color(0xFFDBEAFE)),
      ),
      child: Wrap(
        spacing: 6,
        runSpacing: 6,
        crossAxisAlignment: WrapCrossAlignment.center,
        children: [
          const Text(
            'Đang lọc theo:',
            style: TextStyle(
              fontSize: 11.5,
              fontWeight: FontWeight.w700,
              color: AppColors.textSecondary,
            ),
          ),
          ...chips.map(
            (item) => InkWell(
              onTap: item.$2,
              borderRadius: BorderRadius.circular(16),
              child: Container(
                padding:
                    const EdgeInsets.symmetric(horizontal: 9, vertical: 4),
                decoration: BoxDecoration(
                  color: Colors.white,
                  borderRadius: BorderRadius.circular(16),
                  border: Border.all(color: const Color(0xFFBFDBFE)),
                ),
                child: Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Text(
                      item.$1,
                      style: const TextStyle(
                        fontSize: 11.5,
                        fontWeight: FontWeight.w700,
                        color: AppColors.primary,
                      ),
                    ),
                    const SizedBox(width: 4),
                    const Icon(Icons.close_rounded,
                        size: 13, color: AppColors.textMuted),
                  ],
                ),
              ),
            ),
          ),
          TextButton(
            style: TextButton.styleFrom(
              padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
              minimumSize: Size.zero,
              tapTargetSize: MaterialTapTargetSize.shrinkWrap,
            ),
            onPressed: onClearAll,
            child: const Text(
              'Xóa tất cả',
              style: TextStyle(fontSize: 11.5, fontWeight: FontWeight.w800),
            ),
          ),
        ],
      ),
    );
  }
}

class _UrgentShowcaseCard extends StatefulWidget {
  final List<JobSummaryDto> jobs;
  final VoidCallback onShuffle;
  final VoidCallback onSeeAll;
  final ValueChanged<JobSummaryDto> onTapJob;

  const _UrgentShowcaseCard({
    required this.jobs,
    required this.onShuffle,
    required this.onSeeAll,
    required this.onTapJob,
  });

  @override
  State<_UrgentShowcaseCard> createState() => _UrgentShowcaseCardState();
}

class _UrgentShowcaseCardState extends State<_UrgentShowcaseCard> {
  static const double _cardWidth = 286.0;
  static const double _cardGap = 12.0;
  static const double _stepPx = 0.85;

  final ScrollController _scrollController = ScrollController();
  Timer? _marqueeTimer;
  Timer? _resumeTimer;
  bool _isPaused = false;

  bool get _shouldAutoScroll =>
      !WidgetsBinding.instance.runtimeType.toString().contains('Test');

  List<JobSummaryDto> get _cycleJobs => widget.jobs;

  int get _repeatMultiplier {
    if (_cycleJobs.isEmpty) return 1;
    const minNeeded = 8;
    return (_cycleJobs.length >= minNeeded)
        ? 1
        : (minNeeded / _cycleJobs.length).ceil();
  }

  double get _singleHalfExtent {
    if (_cycleJobs.isEmpty) return 0;
    return _cycleJobs.length * _repeatMultiplier * (_cardWidth + _cardGap);
  }

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted && _shouldAutoScroll) {
        _startMarquee();
      }
    });
  }

  @override
  void didUpdateWidget(covariant _UrgentShowcaseCard oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.jobs != widget.jobs && _scrollController.hasClients) {
      _scrollController.jumpTo(0);
    }
  }

  void _startMarquee() {
    _marqueeTimer?.cancel();
    _marqueeTimer = Timer.periodic(const Duration(milliseconds: 24), (_) {
      if (!mounted || _isPaused || !_scrollController.hasClients) return;
      final half = _singleHalfExtent;
      if (half <= 0) return;
      final maxExtent = _scrollController.position.maxScrollExtent;
      if (maxExtent <= 0) return;

      var nextOffset = _scrollController.offset + _stepPx;
      if (nextOffset >= half) {
        nextOffset -= half;
      }
      _scrollController.jumpTo(nextOffset.clamp(0.0, maxExtent));
    });
  }

  void _pauseMarquee() {
    _resumeTimer?.cancel();
    if (!_isPaused && mounted) {
      setState(() => _isPaused = true);
    }
  }

  void _scheduleResume({Duration delay = const Duration(milliseconds: 1200)}) {
    _resumeTimer?.cancel();
    _resumeTimer = Timer(delay, () {
      if (mounted) {
        setState(() => _isPaused = false);
      }
    });
  }

  @override
  void dispose() {
    _marqueeTimer?.cancel();
    _resumeTimer?.cancel();
    _scrollController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final baseJobs = _cycleJobs;
    final repeatHalf = _repeatMultiplier;
    final totalRepeatCount = repeatHalf * 2;
    final marqueeItems = <JobSummaryDto>[];
    for (int r = 0; r < totalRepeatCount; r++) {
      marqueeItems.addAll(baseJobs);
    }

    return Container(
      padding: const EdgeInsets.fromLTRB(14, 14, 14, 16),
      decoration: BoxDecoration(
        color: const Color(0xFFFFF5F5),
        borderRadius: BorderRadius.circular(22),
        border: Border.all(color: const Color(0xFFFECACA)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Icon(Icons.bolt_rounded,
                  color: Color(0xFFDC2626), size: 20),
              const SizedBox(width: 4),
              Expanded(
                child: Wrap(
                  spacing: 6,
                  runSpacing: 4,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: [
                    const Text(
                      'Công việc tuyển gấp',
                      style: TextStyle(
                        fontSize: 15.5,
                        fontWeight: FontWeight.w800,
                        color: AppColors.navy,
                      ),
                    ),
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 8, vertical: 2),
                      decoration: BoxDecoration(
                        color: const Color(0xFFFEE2E2),
                        borderRadius: BorderRadius.circular(12),
                      ),
                      child: Text(
                        _isPaused ? 'Tạm dừng' : 'Chạy tự động',
                        style: const TextStyle(
                          fontSize: 10,
                          fontWeight: FontWeight.w700,
                          color: Color(0xFFB91C1C),
                        ),
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 6),
              Material(
                color: Colors.white.withValues(alpha: 0.92),
                borderRadius: BorderRadius.circular(16),
                child: InkWell(
                  onTap: widget.onShuffle,
                  borderRadius: BorderRadius.circular(16),
                  child: Container(
                    padding: const EdgeInsets.symmetric(
                        horizontal: 9, vertical: 5),
                    decoration: BoxDecoration(
                      borderRadius: BorderRadius.circular(16),
                      border: Border.all(color: const Color(0xFFFECACA)),
                    ),
                    child: const Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Icon(Icons.shuffle_rounded,
                            size: 13, color: Color(0xFFDC2626)),
                        SizedBox(width: 4),
                        Text(
                          'Trộn',
                          style: TextStyle(
                            fontSize: 11,
                            fontWeight: FontWeight.w700,
                            color: Color(0xFFDC2626),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
              const SizedBox(width: 8),
              InkWell(
                onTap: widget.onSeeAll,
                child: const Text(
                  'Xem tất cả →',
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                    color: Color(0xFFDC2626),
                  ),
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),
          SizedBox(
            height: 146,
            child: Stack(
              children: [
                MouseRegion(
                  onEnter: (_) => _pauseMarquee(),
                  onExit: (_) =>
                      _scheduleResume(delay: const Duration(milliseconds: 250)),
                  child: Listener(
                    onPointerDown: (_) => _pauseMarquee(),
                    onPointerUp: (_) => _scheduleResume(),
                    onPointerCancel: (_) => _scheduleResume(),
                    child: ListView.builder(
                      controller: _scrollController,
                      scrollDirection: Axis.horizontal,
                      physics: const BouncingScrollPhysics(),
                      itemCount: marqueeItems.length,
                      itemBuilder: (context, idx) {
                        final job = marqueeItems[idx];
                        return Padding(
                          padding: const EdgeInsets.only(right: _cardGap),
                          child: SizedBox(
                            width: _cardWidth,
                            child: _UrgentMarqueeJobCard(
                              job: job,
                              onTap: () => widget.onTapJob(job),
                            ),
                          ),
                        );
                      },
                    ),
                  ),
                ),
                // Lớp mờ gradient hai bên mép giống Website Jobs.tsx
                Positioned(
                  left: 0,
                  top: 0,
                  bottom: 0,
                  width: 14,
                  child: IgnorePointer(
                    child: DecoratedBox(
                      decoration: BoxDecoration(
                        gradient: LinearGradient(
                          colors: [
                            const Color(0xFFFFF5F5),
                            const Color(0xFFFFF5F5).withValues(alpha: 0.0),
                          ],
                          begin: Alignment.centerLeft,
                          end: Alignment.centerRight,
                        ),
                      ),
                    ),
                  ),
                ),
                Positioned(
                  right: 0,
                  top: 0,
                  bottom: 0,
                  width: 18,
                  child: IgnorePointer(
                    child: DecoratedBox(
                      decoration: BoxDecoration(
                        gradient: LinearGradient(
                          colors: [
                            const Color(0xFFFFF5F5).withValues(alpha: 0.0),
                            const Color(0xFFFFF5F5),
                          ],
                          begin: Alignment.centerLeft,
                          end: Alignment.centerRight,
                        ),
                      ),
                    ),
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

String _shortLocation(String address) {
  if (address.trim().isEmpty) return 'Hà Nội';
  final parts = address
      .split(',')
      .map((s) => s.trim())
      .where((s) => s.isNotEmpty)
      .toList();
  if (parts.length >= 2) {
    return '${parts[parts.length - 2]}, ${parts[parts.length - 1]}';
  }
  return parts.first;
}

class _UrgentMarqueeJobCard extends StatelessWidget {
  final JobSummaryDto job;
  final VoidCallback onTap;

  const _UrgentMarqueeJobCard({
    required this.job,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    final salary = CurrencyFormatter.formatSalaryDisplay(
      salaryDisplay: job.salaryDisplay,
      salaryType: job.salaryType,
      salary: job.salary,
      salaryPerHour: job.salaryPerHour,
    );
    final rawLogoUrl = job.companyAvatarUrl;
    final logoUrl = (rawLogoUrl != null && rawLogoUrl.isNotEmpty)
        ? ApiClient.resolveMediaUrl(rawLogoUrl)
        : null;
    final initial = job.companyName.trim().isNotEmpty
        ? job.companyName.trim()[0].toUpperCase()
        : 'C';

    const tintColors = [
      (Color(0xFFFFE4EC), Color(0xFFE0457B)),
      (Color(0xFFFFF1E6), Color(0xFFEE6C1F)),
      (Color(0xFFE6F0FF), Color(0xFF2F6BFF)),
      (Color(0xFFE6F8EC), Color(0xFF1F9D55)),
      (Color(0xFFEFE8FF), Color(0xFF7A55E6)),
    ];
    final tint = tintColors[job.id.abs() % tintColors.length];

    return Material(
      color: Colors.white,
      borderRadius: BorderRadius.circular(18),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(18),
        child: Container(
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(18),
            border: Border.all(color: const Color(0xFFFECDD3)),
            boxShadow: [
              BoxShadow(
                color: const Color(0xFF0F172A).withValues(alpha: 0.04),
                blurRadius: 10,
                offset: const Offset(0, 4),
              ),
            ],
          ),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              ClipRRect(
                borderRadius: BorderRadius.circular(12),
                child: logoUrl != null
                    ? CachedNetworkImage(
                        imageUrl: logoUrl,
                        width: 44,
                        height: 44,
                        fit: BoxFit.cover,
                        errorWidget: (_, _, _) => Container(
                          width: 44,
                          height: 44,
                          color: tint.$1,
                          alignment: Alignment.center,
                          child: Text(
                            initial,
                            style: TextStyle(
                              fontWeight: FontWeight.w800,
                              fontSize: 16,
                              color: tint.$2,
                            ),
                          ),
                        ),
                      )
                    : Container(
                        width: 44,
                        height: 44,
                        color: tint.$1,
                        alignment: Alignment.center,
                        child: Text(
                          initial,
                          style: TextStyle(
                            fontWeight: FontWeight.w800,
                            fontSize: 16,
                            color: tint.$2,
                          ),
                        ),
                      ),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Expanded(
                          child: Text(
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
                        ),
                        const SizedBox(width: 4),
                        Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 6, vertical: 2),
                          decoration: BoxDecoration(
                            color: const Color(0xFFFFF0F0),
                            borderRadius: BorderRadius.circular(10),
                          ),
                          child: const Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              Icon(Icons.bolt_rounded,
                                  size: 11, color: Color(0xFFE5484D)),
                              Text(
                                'Tuyển gấp',
                                style: TextStyle(
                                  fontSize: 9.5,
                                  fontWeight: FontWeight.w800,
                                  color: Color(0xFFE5484D),
                                ),
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 3),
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
                          const Icon(
                            Icons.verified_rounded,
                            size: 13,
                            color: Color(0xFF1D7BF2),
                          ),
                        ],
                      ],
                    ),
                    const Spacer(),
                    Text(
                      salary,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 13.5,
                        fontWeight: FontWeight.w800,
                        color: AppColors.primary,
                      ),
                    ),
                    const SizedBox(height: 3),
                    Row(
                      children: [
                        const Icon(Icons.location_on_outlined,
                            size: 12, color: AppColors.textMuted),
                        const SizedBox(width: 3),
                        Expanded(
                          child: Text(
                            _shortLocation(job.address),
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: const TextStyle(
                              fontSize: 11,
                              color: AppColors.textMuted,
                            ),
                          ),
                        ),
                        const SizedBox(width: 6),
                        Text(
                          '${job.availableShiftsCount > 0 ? job.availableShiftsCount : 1} ca',
                          style: const TextStyle(
                            fontSize: 10.5,
                            fontWeight: FontWeight.w600,
                            color: AppColors.textSecondary,
                          ),
                        ),
                      ],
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

class _FeaturedCompactCard extends StatelessWidget {
  final List<JobSummaryDto> jobs;
  final VoidCallback onSeeAll;
  final ValueChanged<JobSummaryDto> onTapJob;

  const _FeaturedCompactCard({
    required this.jobs,
    required this.onSeeAll,
    required this.onTapJob,
  });

  @override
  Widget build(BuildContext context) {
    return Card(
      elevation: 0,
      margin: EdgeInsets.zero,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(20),
        side: const BorderSide(color: AppColors.rule),
      ),
      child: Padding(
        padding: const EdgeInsets.fromLTRB(14, 14, 14, 6),
        child: Column(
          children: [
            Row(
              children: [
                const Icon(Icons.local_fire_department_rounded,
                    color: Color(0xFFD97706), size: 20),
                const SizedBox(width: 6),
                const Expanded(
                  child: Text(
                    'Công việc nổi bật',
                    style: TextStyle(
                      fontSize: 15.5,
                      fontWeight: FontWeight.w800,
                      color: AppColors.navy,
                    ),
                  ),
                ),
                InkWell(
                  onTap: onSeeAll,
                  child: const Text(
                    'Xem tất cả →',
                    style: TextStyle(
                      fontSize: 12,
                      fontWeight: FontWeight.w700,
                      color: AppColors.primary,
                    ),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 6),
            const Divider(height: 1, color: AppColors.divider),
            ...jobs.asMap().entries.map((entry) {
              final index = entry.key;
              final job = entry.value;
              final salary = CurrencyFormatter.formatSalaryDisplay(
                salaryDisplay: job.salaryDisplay,
                salaryType: job.salaryType,
                salary: job.salary,
                salaryPerHour: job.salaryPerHour,
              );
              final rawLogoUrl = job.companyAvatarUrl;
              final logoUrl = (rawLogoUrl != null && rawLogoUrl.isNotEmpty)
                  ? ApiClient.resolveMediaUrl(rawLogoUrl)
                  : null;
              final initial = job.companyName.trim().isNotEmpty
                  ? job.companyName.trim()[0].toUpperCase()
                  : 'C';
              final shortAddress = _shortLocation(job.address);
              return Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  if (index > 0)
                    const Divider(height: 1, color: AppColors.divider),
                  InkWell(
                    onTap: () => onTapJob(job),
                    borderRadius: BorderRadius.circular(12),
                    child: Padding(
                      padding: const EdgeInsets.symmetric(vertical: 10),
                      child: Row(
                        children: [
                          Container(
                            width: 40,
                            height: 40,
                            clipBehavior: Clip.antiAlias,
                            decoration: BoxDecoration(
                              color: AppColors.sky,
                              borderRadius: BorderRadius.circular(12),
                            ),
                            child: logoUrl != null
                                ? Image.network(
                                    logoUrl,
                                    fit: BoxFit.cover,
                                    errorBuilder: (_, _, _) => Center(
                                      child: Text(
                                        initial,
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w800,
                                          color: AppColors.primary,
                                        ),
                                      ),
                                    ),
                                  )
                                : Center(
                                    child: Text(
                                      initial,
                                      style: const TextStyle(
                                        fontWeight: FontWeight.w800,
                                        color: AppColors.primary,
                                      ),
                                    ),
                                  ),
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  job.title,
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  style: const TextStyle(
                                    fontSize: 13.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppColors.navy,
                                  ),
                                ),
                                const SizedBox(height: 2),
                                Text(
                                  job.companyName,
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  style: const TextStyle(
                                    fontSize: 11.5,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              ],
                            ),
                          ),
                          const SizedBox(width: 10),
                          ConstrainedBox(
                            constraints: const BoxConstraints(maxWidth: 130),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.end,
                              children: [
                                Text(
                                  salary,
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  textAlign: TextAlign.right,
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w800,
                                    color: Color(0xFF059669),
                                  ),
                                ),
                                const SizedBox(height: 2),
                                Row(
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    const Icon(
                                      Icons.location_on_outlined,
                                      size: 11,
                                      color: AppColors.textMuted,
                                    ),
                                    const SizedBox(width: 2),
                                    Flexible(
                                      child: Text(
                                        shortAddress,
                                        maxLines: 1,
                                        overflow: TextOverflow.ellipsis,
                                        textAlign: TextAlign.right,
                                        style: const TextStyle(
                                          fontSize: 10.5,
                                          color: AppColors.textMuted,
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                              ],
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ],
              );
            }),
          ],
        ),
      ),
    );
  }
}

class _TabBannerCard extends StatelessWidget {
  final Color bgColor;
  final Color borderColor;
  final Color titleColor;
  final Color textColor;
  final String title;
  final String subtitle;
  final String? pillText;
  final List<Widget>? actions;

  const _TabBannerCard({
    required this.bgColor,
    required this.borderColor,
    required this.titleColor,
    required this.textColor,
    required this.title,
    required this.subtitle,
    this.pillText,
    this.actions,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: bgColor,
        borderRadius: BorderRadius.circular(18),
        border: Border.all(color: borderColor),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(
                child: Text(
                  title,
                  style: TextStyle(
                    fontSize: 14,
                    fontWeight: FontWeight.w800,
                    color: titleColor,
                  ),
                ),
              ),
              if (pillText != null)
                Container(
                  padding:
                      const EdgeInsets.symmetric(horizontal: 9, vertical: 3),
                  decoration: BoxDecoration(
                    color: borderColor.withValues(alpha: 0.45),
                    borderRadius: BorderRadius.circular(16),
                  ),
                  child: Text(
                    pillText!,
                    style: TextStyle(
                      fontSize: 10.5,
                      fontWeight: FontWeight.w800,
                      color: titleColor,
                    ),
                  ),
                ),
            ],
          ),
          const SizedBox(height: 4),
          Text(
            subtitle,
            style: TextStyle(
              fontSize: 12,
              color: textColor,
              height: 1.4,
            ),
          ),
          if (actions != null && actions!.isNotEmpty) ...[
            const SizedBox(height: 10),
            Wrap(spacing: 8, runSpacing: 8, children: actions!),
          ],
        ],
      ),
    );
  }
}

class _GuestRequiredCard extends StatelessWidget {
  final String title;
  final String description;
  final Color accentColor;
  final VoidCallback onLogin;

  const _GuestRequiredCard({
    required this.title,
    required this.description,
    required this.accentColor,
    required this.onLogin,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(24),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: accentColor.withValues(alpha: 0.3)),
      ),
      child: Column(
        children: [
          CircleAvatar(
            radius: 26,
            backgroundColor: accentColor.withValues(alpha: 0.12),
            child: Icon(Icons.lock_open_rounded, color: accentColor, size: 26),
          ),
          const SizedBox(height: 12),
          Text(
            title,
            textAlign: TextAlign.center,
            style: const TextStyle(
              fontSize: 16,
              fontWeight: FontWeight.w800,
              color: AppColors.navy,
            ),
          ),
          const SizedBox(height: 6),
          Text(
            description,
            textAlign: TextAlign.center,
            style: const TextStyle(
              fontSize: 13,
              color: AppColors.textSecondary,
              height: 1.4,
            ),
          ),
          const SizedBox(height: 16),
          ElevatedButton.icon(
            style: ElevatedButton.styleFrom(backgroundColor: accentColor),
            onPressed: onLogin,
            icon: const Icon(Icons.login_rounded, size: 18),
            label: const Text('Đăng nhập ngay'),
          ),
        ],
      ),
    );
  }
}
