import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/location_service.dart';
import '../../core/utils/currency_formatter.dart';
import '../../providers/auth_provider.dart';
import '../../providers/job_provider.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/job_card.dart';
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
    jobProvider.fetchFeaturedJobs();
    jobProvider.fetchMatchingJobs();
    jobProvider.searchJobs();
  }

  // [Mobile-Only] Lấy vị trí GPS hiện tại từ điện thoại
  void _detectCurrentLocation() async {
    setState(() => _isLocating = true);

    final position = await LocationService().getCurrentPosition();
    if (!mounted) return;

    setState(() => _isLocating = false);

    if (position != null) {
      context.read<JobProvider>().updateUserLocation(
            position.latitude,
            position.longitude,
          );
      context.read<JobProvider>().searchJobs();

      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Đã cập nhật vị trí GPS! Đang lọc việc làm gần bạn.'),
          backgroundColor: AppColors.success,
          duration: Duration(seconds: 2),
        ),
      );
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'Không thể lấy vị trí. Vui lòng bật định vị GPS và cấp quyền cho ứng dụng.',
          ),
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

    return Scaffold(
      appBar: AppBar(
        title: Row(
          children: [
            CircleAvatar(
              radius: 18,
              backgroundColor: AppColors.primaryContainer,
              child: const Icon(Icons.school, color: AppColors.primary, size: 20),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text(
                    'CampusJob',
                    style: TextStyle(
                      fontSize: 16,
                      fontWeight: FontWeight.w800,
                      color: AppColors.primaryDark,
                    ),
                  ),
                  Text(
                    authProvider.currentUser?.fullName ?? 'Sinh viên tìm việc',
                    style: const TextStyle(
                      fontSize: 12,
                      color: AppColors.textSecondary,
                    ),
                    overflow: TextOverflow.ellipsis,
                  ),
                ],
              ),
            ),
          ],
        ),
        actions: [
          IconButton(
            icon: const Icon(Icons.bookmark_border),
            tooltip: 'Việc làm đã lưu',
            onPressed: () {
              Navigator.push(
                context,
                MaterialPageRoute(builder: (_) => const SavedJobsScreen()),
              );
            },
          ),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: () async {
          _loadData();
        },
        child: SingleChildScrollView(
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              // Thanh tìm kiếm + Nút GPS gần tôi + Nút Bộ lọc
              Row(
                children: [
                  Expanded(
                    child: TextField(
                      controller: _searchController,
                      decoration: InputDecoration(
                        hintText: 'Tìm việc, gia sư, phục vụ...',
                        prefixIcon: const Icon(Icons.search, size: 20),
                        suffixIcon: _searchController.text.isNotEmpty
                            ? IconButton(
                                icon: const Icon(Icons.clear, size: 18),
                                onPressed: () {
                                  _searchController.clear();
                                  jobProvider.searchJobs(keyword: '');
                                },
                              )
                            : null,
                        contentPadding: const EdgeInsets.symmetric(
                            horizontal: 14, vertical: 10),
                      ),
                      onSubmitted: (val) {
                        jobProvider.searchJobs(keyword: val);
                      },
                    ),
                  ),
                  const SizedBox(width: 8),

                  // [Mobile-Only] Nút GPS tìm việc gần tôi
                  IconButton.filledTonal(
                    onPressed: _isLocating ? null : _detectCurrentLocation,
                    icon: _isLocating
                        ? const SizedBox(
                            width: 18,
                            height: 18,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Icon(Icons.my_location,
                            color: AppColors.primary),
                    tooltip: 'Tìm việc gần tôi (GPS)',
                  ),
                  const SizedBox(width: 4),

                  // Nút Bộ lọc
                  IconButton.filledTonal(
                    onPressed: () {
                      showModalBottomSheet(
                        context: context,
                        isScrollControlled: true,
                        builder: (_) => const JobFilterSheet(),
                      );
                    },
                    icon: const Icon(Icons.tune, color: AppColors.primary),
                    tooltip: 'Bộ lọc',
                  ),
                ],
              ),
              const SizedBox(height: 16),

              // Banner Việc làm phù hợp (Matching Engine BF-05)
              if (jobProvider.matchingJobs.isNotEmpty) ...[
                Row(
                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                  children: [
                    const Row(
                      children: [
                        Icon(Icons.auto_awesome,
                            color: AppColors.warning, size: 20),
                        SizedBox(width: 6),
                        Text(
                          'Gợi ý phù hợp nhất',
                          style: TextStyle(
                            fontSize: 17,
                            fontWeight: FontWeight.w700,
                            color: AppColors.textPrimary,
                          ),
                        ),
                      ],
                    ),
                    Text(
                      '${jobProvider.matchingJobs.length} việc',
                      style: const TextStyle(
                        fontSize: 12,
                        color: AppColors.textMuted,
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                SizedBox(
                  height: 136,
                  child: ListView.builder(
                    scrollDirection: Axis.horizontal,
                    itemCount: jobProvider.matchingJobs.length,
                    itemBuilder: (context, index) {
                      final item = jobProvider.matchingJobs[index];
                      return Container(
                        width: 250,
                        margin: const EdgeInsets.only(right: 12),
                        padding: const EdgeInsets.all(12),
                        decoration: BoxDecoration(
                          color: Colors.white,
                          borderRadius: BorderRadius.circular(12),
                          border: Border.all(color: AppColors.primaryLight),
                        ),
                        child: InkWell(
                          onTap: () {
                            Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) =>
                                    JobDetailScreen(jobId: item.jobId),
                              ),
                            );
                          },
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Row(
                                children: [
                                  Container(
                                    padding: const EdgeInsets.symmetric(
                                        horizontal: 6, vertical: 2),
                                    decoration: BoxDecoration(
                                      color: AppColors.primaryContainer,
                                      borderRadius: BorderRadius.circular(4),
                                    ),
                                    child: Text(
                                      'Phù hợp ${(item.matchScore * 100).round()}%',
                                      style: const TextStyle(
                                        fontSize: 11,
                                        fontWeight: FontWeight.w700,
                                        color: AppColors.primaryDark,
                                      ),
                                    ),
                                  ),
                                  const Spacer(),
                                  Text(
                                    LocationService.formatDistance(
                                        item.distanceKm),
                                    style: const TextStyle(
                                      fontSize: 11,
                                      color: AppColors.textMuted,
                                    ),
                                  ),
                                ],
                              ),
                              const SizedBox(height: 8),
                              Text(
                                item.title,
                                style: const TextStyle(
                                  fontSize: 14,
                                  fontWeight: FontWeight.w700,
                                ),
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                              ),
                              Text(
                                item.companyName,
                                style: const TextStyle(
                                  fontSize: 12,
                                  color: AppColors.textSecondary,
                                ),
                                maxLines: 1,
                              ),
                              const Spacer(),
                              Text(
                                CurrencyFormatter.formatSalaryDisplay(
                                  salaryDisplay: item.salaryDisplay,
                                  salaryType: item.salaryType,
                                  salary: item.salary,
                                  salaryPerHour: item.salaryPerHour,
                                ),
                                style: const TextStyle(
                                  fontSize: 13,
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.primary,
                                ),
                              ),
                            ],
                          ),
                        ),
                      );
                    },
                  ),
                ),
                const SizedBox(height: 20),
              ],

              // Danh sách tất cả việc làm tìm được
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  const Text(
                    'Tất cả việc làm',
                    style: TextStyle(
                      fontSize: 17,
                      fontWeight: FontWeight.w700,
                      color: AppColors.textPrimary,
                    ),
                  ),
                  Text(
                    '${jobProvider.searchedJobs.length} kết quả',
                    style: const TextStyle(
                      fontSize: 12,
                      color: AppColors.textMuted,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 10),

              if (jobProvider.isLoading)
                const Center(
                  child: Padding(
                    padding: EdgeInsets.all(32),
                    child: CircularProgressIndicator(),
                  ),
                )
              else if (jobProvider.searchedJobs.isEmpty)
                EmptyState(
                  icon: Icons.search_off,
                  title: 'Không tìm thấy việc làm',
                  description:
                      'Thử thay đổi từ khóa tìm kiếm hoặc điều chỉnh bán kính GPS bộ lọc.',
                  buttonText: 'Đặt lại bộ lọc',
                  onButtonPressed: () {
                    _searchController.clear();
                    jobProvider.resetFilters();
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
                      onTap: () {
                        Navigator.push(
                          context,
                          MaterialPageRoute(
                            builder: (_) => JobDetailScreen(jobId: job.id),
                          ),
                        );
                      },
                      onToggleSave: () {
                        jobProvider.toggleSaveJob(job.id);
                      },
                    );
                  },
                ),
            ],
          ),
        ),
      ),
    );
  }
}
