import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/location_service.dart';
import '../../core/utils/currency_formatter.dart';
import '../../providers/auth_provider.dart';
import '../../providers/job_provider.dart';
import '../../providers/notification_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/auth_prompt_dialog.dart';
import '../../widgets/campusjob_logo.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/job_card.dart';
import '../notifications/notifications_screen.dart';
import 'job_detail_screen.dart';
import 'job_filter_sheet.dart';
import 'saved_jobs_screen.dart';

class JobDiscoveryScreen extends StatefulWidget {
  const JobDiscoveryScreen({super.key});

  @override
  State<JobDiscoveryScreen> createState() => _JobDiscoveryScreenState();
}

class _JobDiscoveryScreenState extends State<JobDiscoveryScreen> {
  final _searchController = TextEditingController();
  bool _isLocating = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadData();
    });
  }

  void _loadData() {
    final jobProvider = context.read<JobProvider>();
    final authProvider = context.read<AuthProvider>();
    jobProvider.fetchCategories();
    jobProvider.fetchFeaturedJobs();
    if (authProvider.isAuthenticated &&
        (authProvider.currentUser?.isJobSeeker ?? false)) {
      jobProvider.fetchMatchingJobs();
      context.read<NotificationProvider>().fetchNotifications();
    }
    jobProvider.searchJobs();
  }

  void _detectCurrentLocation() async {
    setState(() => _isLocating = true);
    final position = await LocationService().getCurrentPosition();
    if (!mounted) return;
    setState(() => _isLocating = false);

    if (position != null) {
      final jobProvider = context.read<JobProvider>();
      jobProvider.updateUserLocation(position.latitude, position.longitude);
      jobProvider.searchJobs();
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Đã cập nhật vị trí GPS! Đang lọc việc làm gần bạn.'),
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
    final displayName = isGuest
        ? 'Bạn'
        : ((authProvider.currentUser?.fullName?.isNotEmpty ?? false)
            ? authProvider.currentUser!.fullName!
            : 'Sinh viên CampusJob');

    return Scaffold(
      appBar: AppBar(
        title: isWide
            ? Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text('Khám phá việc làm Part-time'),
                  Text(
                    isGuest
                        ? 'Chế độ Khách tham quan'
                        : 'Xin chào, $displayName',
                    style: const TextStyle(
                      fontSize: 12,
                      color: AppColors.textSecondary,
                      fontWeight: FontWeight.w500,
                    ),
                  ),
                ],
              )
            : CampusJobLogo(
                size: 32,
                roleBadge: isGuest ? 'Khách' : 'Sinh viên',
              ),
        actions: [
          if (isGuest) ...[
            TextButton.icon(
              onPressed: () => authProvider.exitGuestMode(),
              icon: const Icon(Icons.login_rounded, size: 18),
              label: const Text(
                'Đăng nhập',
                style: TextStyle(fontWeight: FontWeight.w700),
              ),
            ),
          ] else ...[
            IconButton(
              icon: const Icon(Icons.bookmark_outline_rounded),
              tooltip: 'Việc làm đã lưu',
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
          const SizedBox(width: 6),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: () async => _loadData(),
        child: SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(16),
          child: ResponsiveContainer(
            maxWidth: 1120,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                // Hero banner
                Container(
                  padding: const EdgeInsets.all(20),
                  decoration: BoxDecoration(
                    gradient: const LinearGradient(
                      colors: [AppColors.navy, AppColors.primary],
                      begin: Alignment.topLeft,
                      end: Alignment.bottomRight,
                    ),
                    borderRadius: BorderRadius.circular(22),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        children: [
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 10,
                              vertical: 4,
                            ),
                            decoration: BoxDecoration(
                              color: AppColors.sun,
                              borderRadius: BorderRadius.circular(20),
                            ),
                            child: const Text(
                              'SMART MATCHING CAMPUSJOB',
                              style: TextStyle(
                                fontSize: 10.5,
                                fontWeight: FontWeight.w800,
                                color: AppColors.navy,
                              ),
                            ),
                          ),
                          const Spacer(),
                          Text(
                            '${jobProvider.searchedJobs.length} tin đang tuyển',
                            style: const TextStyle(
                              color: Colors.white70,
                              fontSize: 12,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 10),
                      Text(
                        'Tìm ca làm linh hoạt đúng lịch rảnh của $displayName',
                        style: const TextStyle(
                          fontSize: 18,
                          fontWeight: FontWeight.w800,
                          color: Colors.white,
                          height: 1.3,
                        ),
                      ),
                      const SizedBox(height: 14),
                      // Search row
                      Row(
                        children: [
                          Expanded(
                            child: TextField(
                              controller: _searchController,
                              decoration: InputDecoration(
                                hintText:
                                    'Tìm quán cafe, gia sư, sự kiện, lập trình...',
                                fillColor: Colors.white,
                                filled: true,
                                prefixIcon: const Icon(Icons.search_rounded,
                                    size: 20, color: AppColors.primary),
                                suffixIcon: _searchController.text.isNotEmpty
                                    ? IconButton(
                                        icon: const Icon(Icons.clear, size: 18),
                                        onPressed: () {
                                          _searchController.clear();
                                          jobProvider.searchJobs(keyword: '');
                                        },
                                      )
                                    : null,
                                border: OutlineInputBorder(
                                  borderRadius: BorderRadius.circular(14),
                                  borderSide: BorderSide.none,
                                ),
                                enabledBorder: OutlineInputBorder(
                                  borderRadius: BorderRadius.circular(14),
                                  borderSide: BorderSide.none,
                                ),
                                contentPadding: const EdgeInsets.symmetric(
                                    horizontal: 14, vertical: 12),
                              ),
                              onSubmitted: (val) =>
                                  jobProvider.searchJobs(keyword: val),
                            ),
                          ),
                          const SizedBox(width: 8),
                          Material(
                            color: Colors.white,
                            borderRadius: BorderRadius.circular(14),
                            child: IconButton(
                              onPressed:
                                  _isLocating ? null : _detectCurrentLocation,
                              tooltip: 'Tìm việc gần tôi (GPS)',
                              icon: _isLocating
                                  ? const SizedBox(
                                      width: 18,
                                      height: 18,
                                      child: CircularProgressIndicator(
                                          strokeWidth: 2),
                                    )
                                  : const Icon(Icons.my_location_rounded,
                                      color: AppColors.primary),
                            ),
                          ),
                          const SizedBox(width: 6),
                          Material(
                            color: AppColors.sun,
                            borderRadius: BorderRadius.circular(14),
                            child: IconButton(
                              tooltip: 'Bộ lọc nâng cao',
                              onPressed: () {
                                showModalBottomSheet(
                                  context: context,
                                  isScrollControlled: true,
                                  builder: (_) => const JobFilterSheet(),
                                );
                              },
                              icon: const Icon(Icons.tune_rounded,
                                  color: AppColors.navy),
                            ),
                          ),
                        ],
                      ),
                    ],
                  ),
                ),

                // Category filter chips
                if (jobProvider.categories.isNotEmpty) ...[
                  const SizedBox(height: 16),
                  SizedBox(
                    height: 38,
                    child: ListView(
                      scrollDirection: Axis.horizontal,
                      children: [
                        Padding(
                          padding: const EdgeInsets.only(right: 8),
                          child: ChoiceChip(
                            label: const Text('Tất cả ngành'),
                            selected: jobProvider.selectedCategoryId == null,
                            onSelected: (_) =>
                                jobProvider.searchJobs(categoryId: 0),
                          ),
                        ),
                        ...jobProvider.categories.map(
                          (cat) => Padding(
                            padding: const EdgeInsets.only(right: 8),
                            child: ChoiceChip(
                              label: Text(cat.name),
                              selected:
                                  jobProvider.selectedCategoryId == cat.categoryId,
                              onSelected: (_) => jobProvider.searchJobs(
                                  categoryId: cat.categoryId),
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ],

                // Matching jobs carousel
                if (jobProvider.matchingJobs.isNotEmpty) ...[
                  const SizedBox(height: 20),
                  Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      const Row(
                        children: [
                          Icon(Icons.auto_awesome_rounded,
                              color: AppColors.sunDeep, size: 20),
                          SizedBox(width: 6),
                          Text(
                            'Gợi ý phù hợp với lịch của bạn',
                            style: TextStyle(
                              fontSize: 16.5,
                              fontWeight: FontWeight.w800,
                              color: AppColors.textPrimary,
                            ),
                          ),
                        ],
                      ),
                      Container(
                        padding: const EdgeInsets.symmetric(
                            horizontal: 8, vertical: 3),
                        decoration: BoxDecoration(
                          color: AppColors.sky,
                          borderRadius: BorderRadius.circular(12),
                        ),
                        child: Text(
                          '${jobProvider.matchingJobs.length} gợi ý',
                          style: const TextStyle(
                            fontSize: 11.5,
                            color: AppColors.primary,
                            fontWeight: FontWeight.w700,
                          ),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  SizedBox(
                    height: 148,
                    child: ListView.builder(
                      scrollDirection: Axis.horizontal,
                      itemCount: jobProvider.matchingJobs.length,
                      itemBuilder: (context, index) {
                        final item = jobProvider.matchingJobs[index];
                        return Container(
                          width: 268,
                          margin: const EdgeInsets.only(right: 12),
                          decoration: BoxDecoration(
                            color: Colors.white,
                            borderRadius: BorderRadius.circular(18),
                            border: Border.all(
                              color: AppColors.primary.withValues(alpha: 0.25),
                            ),
                          ),
                          child: InkWell(
                            borderRadius: BorderRadius.circular(18),
                            onTap: () => Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) =>
                                    JobDetailScreen(jobId: item.jobId),
                              ),
                            ),
                            child: Padding(
                              padding: const EdgeInsets.all(14),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Row(
                                    children: [
                                      Container(
                                        padding: const EdgeInsets.symmetric(
                                            horizontal: 8, vertical: 3),
                                        decoration: BoxDecoration(
                                          color: AppColors.primary,
                                          borderRadius:
                                              BorderRadius.circular(8),
                                        ),
                                        child: Text(
                                          '${(item.matchScore * 100).round()}% hợp',
                                          style: const TextStyle(
                                            color: Colors.white,
                                            fontSize: 11,
                                            fontWeight: FontWeight.w800,
                                          ),
                                        ),
                                      ),
                                      const SizedBox(width: 6),
                                      Expanded(
                                        child: Text(
                                          item.category,
                                          maxLines: 1,
                                          overflow: TextOverflow.ellipsis,
                                          style: const TextStyle(
                                            fontSize: 11.5,
                                            color: AppColors.textSecondary,
                                            fontWeight: FontWeight.w600,
                                          ),
                                        ),
                                      ),
                                    ],
                                  ),
                                  const SizedBox(height: 8),
                                  Text(
                                    item.title,
                                    maxLines: 2,
                                    overflow: TextOverflow.ellipsis,
                                    style: const TextStyle(
                                      fontSize: 14.5,
                                      fontWeight: FontWeight.w700,
                                      color: AppColors.textPrimary,
                                    ),
                                  ),
                                  const Spacer(),
                                  Row(
                                    mainAxisAlignment:
                                        MainAxisAlignment.spaceBetween,
                                    children: [
                                      Expanded(
                                        child: Text(
                                          item.companyName,
                                          maxLines: 1,
                                          overflow: TextOverflow.ellipsis,
                                          style: const TextStyle(
                                            fontSize: 12,
                                            color: AppColors.textSecondary,
                                          ),
                                        ),
                                      ),
                                      Text(
                                        CurrencyFormatter.formatSalaryDisplay(
                                          salaryDisplay: item.salaryDisplay,
                                          salaryType: item.salaryType,
                                          salary: item.salary,
                                          salaryPerHour: item.salaryPerHour,
                                        ),
                                        style: const TextStyle(
                                          fontSize: 13,
                                          fontWeight: FontWeight.w800,
                                          color: AppColors.primary,
                                        ),
                                      ),
                                    ],
                                  ),
                                ],
                              ),
                            ),
                          ),
                        );
                      },
                    ),
                  ),
                ],

                const SizedBox(height: 22),
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    const Text(
                      'Tất cả việc làm đang tuyển',
                      style: TextStyle(
                        fontSize: 17,
                        fontWeight: FontWeight.w800,
                        color: AppColors.textPrimary,
                      ),
                    ),
                    if (jobProvider.selectedCategoryId != null ||
                        jobProvider.filterUrgentOnly ||
                        (jobProvider.filterMinSalary ?? 0) > 0 ||
                        jobProvider.searchKeyword.isNotEmpty)
                      TextButton(
                        onPressed: () {
                          _searchController.clear();
                          jobProvider.resetFilters();
                        },
                        child: const Text('Xóa lọc'),
                      ),
                  ],
                ),
                const SizedBox(height: 10),

                if (jobProvider.isLoading)
                  const Padding(
                    padding: EdgeInsets.symmetric(vertical: 48),
                    child: Center(child: CircularProgressIndicator()),
                  )
                else if (jobProvider.searchedJobs.isEmpty)
                  EmptyState(
                    icon: Icons.work_off_outlined,
                    title: 'Không tìm thấy công việc phù hợp',
                    description:
                        'Thử xóa bớt bộ lọc hoặc thay đổi từ khóa tìm kiếm.',
                    buttonText: 'Xem tất cả',
                    onButtonPressed: () {
                      _searchController.clear();
                      jobProvider.resetFilters();
                    },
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
                      mainAxisExtent: 192,
                    ),
                    itemCount: jobProvider.searchedJobs.length,
                    itemBuilder: (context, index) {
                      final job = jobProvider.searchedJobs[index];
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
                    itemCount: jobProvider.searchedJobs.length,
                    itemBuilder: (context, index) {
                      final job = jobProvider.searchedJobs[index];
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
              ],
            ),
          ),
        ),
      ),
    );
  }
}
