import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../models/job_model.dart';
import '../../providers/job_provider.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/job_card.dart';
import 'job_detail_screen.dart';

class SavedJobsScreen extends StatelessWidget {
  final VoidCallback? onExploreJobs;

  const SavedJobsScreen({super.key, this.onExploreJobs});

  @override
  Widget build(BuildContext context) {
    final savedCount = context.watch<JobProvider>().savedJobs.length;
    return Scaffold(
      appBar: AppBar(
        title: Text('Đã lưu ($savedCount)'),
      ),
      body: SavedJobsBody(onExploreJobs: onExploreJobs),
    );
  }
}

class SavedJobsBody extends StatefulWidget {
  final VoidCallback? onExploreJobs;

  const SavedJobsBody({super.key, this.onExploreJobs});

  @override
  State<SavedJobsBody> createState() => _SavedJobsBodyState();
}

class _SavedJobsBodyState extends State<SavedJobsBody> {
  final _searchCtrl = TextEditingController();
  String _searchQuery = '';
  String _selectedCategory = 'ALL';
  String _sortBy = 'newest';

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<JobProvider>().fetchSavedJobs();
    });
  }

  @override
  void dispose() {
    _searchCtrl.dispose();
    super.dispose();
  }

  List<JobSummaryDto> _filteredJobs(List<JobSummaryDto> raw) {
    final q = _searchQuery.trim().toLowerCase();
    final filtered = raw.where((j) {
      if (q.isNotEmpty) {
        final matchTitle = j.title.toLowerCase().contains(q);
        final matchCompany = j.companyName.toLowerCase().contains(q);
        final matchAddr = j.address.toLowerCase().contains(q);
        if (!matchTitle && !matchCompany && !matchAddr) return false;
      }
      if (_selectedCategory != 'ALL' && j.categoryName != _selectedCategory) {
        return false;
      }
      return true;
    }).toList();

    switch (_sortBy) {
      case 'salary-desc':
        filtered.sort((a, b) => (b.salary ?? b.salaryPerHour ?? 0)
            .compareTo(a.salary ?? a.salaryPerHour ?? 0));
        break;
      case 'salary-asc':
        filtered.sort((a, b) => (a.salary ?? a.salaryPerHour ?? 0)
            .compareTo(b.salary ?? b.salaryPerHour ?? 0));
        break;
      case 'title':
        filtered.sort((a, b) => a.title.compareTo(b.title));
        break;
      case 'newest':
      default:
        break;
    }
    return filtered;
  }

  @override
  Widget build(BuildContext context) {
    final jobProvider = context.watch<JobProvider>();
    final allSaved = jobProvider.savedJobs;
    final categories = <String>{
      for (final j in allSaved)
        if (j.categoryName.trim().isNotEmpty) j.categoryName,
    }.toList()
      ..sort();
    final visible = _filteredJobs(allSaved);
    final hasFilter = _searchQuery.trim().isNotEmpty || _selectedCategory != 'ALL';

    return RefreshIndicator(
      onRefresh: () => jobProvider.fetchSavedJobs(),
      child: jobProvider.isLoadingSaved && allSaved.isEmpty
          ? const Center(child: CircularProgressIndicator())
          : jobProvider.savedError != null
              ? ListView(children: [
                  EmptyState(
                    icon: Icons.cloud_off_outlined,
                    title: 'Chưa tải được tin đã lưu',
                    description: jobProvider.savedError!,
                    buttonText: 'Thử lại',
                    onButtonPressed: jobProvider.fetchSavedJobs,
                  ),
                ])
          : allSaved.isEmpty
              ? ListView(
                  physics: const AlwaysScrollableScrollPhysics(),
                  padding: const EdgeInsets.symmetric(vertical: 48),
                  children: [
                    EmptyState(
                      icon: Icons.bookmark_border,
                      title: 'Chưa có tin nào được lưu',
                      description:
                          'Nhấn vào biểu tượng bookmark trên thẻ việc làm để lưu lại và xem lại sau.',
                      buttonText: 'Khám phá ngay',
                      onButtonPressed: () {
                        if (widget.onExploreJobs != null) {
                          widget.onExploreJobs!();
                        } else if (Navigator.canPop(context)) {
                          Navigator.pop(context);
                        }
                      },
                    ),
                  ],
                )
              : Column(
                    children: [
                      // Search & Filter Bar (đồng bộ Web Saved Tab)
                      Padding(
                        padding: const EdgeInsets.fromLTRB(16, 10, 16, 6),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              children: [
                                Expanded(
                                  child: TextField(
                                    controller: _searchCtrl,
                                    onChanged: (v) =>
                                        setState(() => _searchQuery = v),
                                    decoration: InputDecoration(
                                      hintText: 'Tìm theo tên việc, công ty...',
                                      prefixIcon:
                                          const Icon(Icons.search, size: 20),
                                      suffixIcon: _searchQuery.isNotEmpty
                                          ? IconButton(
                                              icon: const Icon(Icons.close,
                                                  size: 18),
                                              onPressed: () {
                                                _searchCtrl.clear();
                                                setState(
                                                    () => _searchQuery = '');
                                              },
                                            )
                                          : null,
                                      isDense: true,
                                      contentPadding:
                                          const EdgeInsets.symmetric(
                                              horizontal: 12, vertical: 10),
                                    ),
                                  ),
                                ),
                                const SizedBox(width: 8),
                                PopupMenuButton<String>(
                                  initialValue: _sortBy,
                                  onSelected: (v) =>
                                      setState(() => _sortBy = v),
                                  itemBuilder: (_) => const [
                                    PopupMenuItem(
                                        value: 'newest',
                                        child: Text('Mới lưu')),
                                    PopupMenuItem(
                                        value: 'salary-desc',
                                        child: Text('Lương cao → thấp')),
                                    PopupMenuItem(
                                        value: 'salary-asc',
                                        child: Text('Lương thấp → cao')),
                                    PopupMenuItem(
                                        value: 'title',
                                        child: Text('Tên công việc A–Z')),
                                  ],
                                  child: Container(
                                    padding: const EdgeInsets.symmetric(
                                        horizontal: 10, vertical: 9),
                                    decoration: BoxDecoration(
                                      color: AppColors.snow,
                                      borderRadius: BorderRadius.circular(10),
                                      border:
                                          Border.all(color: AppColors.divider),
                                    ),
                                    child: const Row(
                                      mainAxisSize: MainAxisSize.min,
                                      children: [
                                        Icon(Icons.sort_rounded, size: 18),
                                        SizedBox(width: 4),
                                        Text('Sắp xếp',
                                            style: TextStyle(
                                                fontSize: 12.5,
                                                fontWeight: FontWeight.w600)),
                                      ],
                                    ),
                                  ),
                                ),
                              ],
                            ),
                            if (categories.isNotEmpty) ...[
                              const SizedBox(height: 8),
                              SingleChildScrollView(
                                scrollDirection: Axis.horizontal,
                                child: Row(
                                  children: [
                                    Padding(
                                      padding: const EdgeInsets.only(right: 6),
                                      child: ChoiceChip(
                                        label: const Text('Tất cả'),
                                        selected: _selectedCategory == 'ALL',
                                        onSelected: (_) => setState(
                                            () => _selectedCategory = 'ALL'),
                                      ),
                                    ),
                                    for (final cat in categories)
                                      Padding(
                                        padding:
                                            const EdgeInsets.only(right: 6),
                                        child: ChoiceChip(
                                          label: Text(cat),
                                          selected: _selectedCategory == cat,
                                          onSelected: (_) => setState(
                                              () => _selectedCategory = cat),
                                        ),
                                      ),
                                  ],
                                ),
                              ),
                            ],
                            if (hasFilter)
                              Padding(
                                padding: const EdgeInsets.only(top: 6),
                                child: Row(
                                  mainAxisAlignment:
                                      MainAxisAlignment.spaceBetween,
                                  children: [
                                    Text(
                                      'Hiển thị ${visible.length}/${allSaved.length} việc làm',
                                      style: const TextStyle(
                                          fontSize: 12,
                                          color: AppColors.textSecondary),
                                    ),
                                    TextButton(
                                      onPressed: () {
                                        _searchCtrl.clear();
                                        setState(() {
                                          _searchQuery = '';
                                          _selectedCategory = 'ALL';
                                        });
                                      },
                                      child: const Text('Đặt lại bộ lọc'),
                                    ),
                                  ],
                                ),
                              ),
                          ],
                        ),
                      ),
                      Expanded(
                        child: visible.isEmpty
                            ? EmptyState(
                                icon: Icons.search_off_rounded,
                                title: 'Không tìm thấy việc đã lưu khớp bộ lọc',
                                description:
                                    'Thử đổi từ khóa hoặc chọn danh mục khác.',
                                buttonText: 'Đặt lại bộ lọc',
                                onButtonPressed: () {
                                  _searchCtrl.clear();
                                  setState(() {
                                    _searchQuery = '';
                                    _selectedCategory = 'ALL';
                                  });
                                },
                              )
                            : ListView.builder(
                                padding: const EdgeInsets.symmetric(
                                    horizontal: 16, vertical: 8),
                                itemCount: visible.length,
                                itemBuilder: (context, index) {
                                  final job = visible[index];
                                  return JobCard(
                                    job: job,
                                    onTap: () {
                                      if (job.isUnavailableSavedJob) {
                                        ScaffoldMessenger.of(context)
                                          ..hideCurrentSnackBar()
                                          ..showSnackBar(
                                            SnackBar(
                                              content: Text(
                                                'Tin này hiện "${job.unavailableSavedJobLabel}" và không còn nhận hồ sơ. Bạn có thể nhấn biểu tượng bookmark để bỏ lưu.',
                                              ),
                                            ),
                                          );
                                        return;
                                      }
                                      Navigator.push(
                                        context,
                                        MaterialPageRoute(
                                          builder: (_) =>
                                              JobDetailScreen(jobId: job.id),
                                        ),
                                      );
                                    },
                                    onToggleSave: () {
                                      jobProvider.toggleSaveJob(job.id);
                                    },
                                  );
                                },
                              ),
                      ),
                    ],
                  ),
    );
  }
}
