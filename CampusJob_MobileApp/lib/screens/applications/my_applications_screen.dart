import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../core/utils/date_formatter.dart';
import '../../providers/application_provider.dart';
import '../../providers/job_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/recruiter_contact_actions.dart';
import '../../widgets/status_badge.dart';
import '../jobs/saved_jobs_screen.dart';
import 'application_detail_screen.dart';
import 'offer_notice.dart';

class MyApplicationsScreen extends StatefulWidget {
  final int initialTabIndex;
  final VoidCallback? onExploreJobs;

  const MyApplicationsScreen({
    super.key,
    this.initialTabIndex = 0,
    this.onExploreJobs,
  });

  @override
  State<MyApplicationsScreen> createState() => _MyApplicationsScreenState();
}

class _MyApplicationsScreenState extends State<MyApplicationsScreen>
    with SingleTickerProviderStateMixin {
  late final TabController _tabController;
  String _selectedStatus = 'ALL';

  final List<Map<String, String>> _statusFilters = const [
    {'key': 'ALL', 'label': 'Tất cả'},
    {'key': 'OFFERED', 'label': 'Nhận Offer'},
    {'key': 'CONFIRMED', 'label': 'Đã xác nhận'},
    {'key': 'PENDING', 'label': 'Chờ duyệt'},
    {'key': 'COMPLETED', 'label': 'Hoàn thành'},
    {'key': 'REJECTED', 'label': 'Từ chối'},
  ];

  @override
  void initState() {
    super.initState();
    _tabController = TabController(
      length: 3,
      vsync: this,
      initialIndex: widget.initialTabIndex.clamp(0, 2),
    );
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) _loadAll();
    });
  }

  @override
  void didUpdateWidget(covariant MyApplicationsScreen oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.initialTabIndex != widget.initialTabIndex) {
      final target = widget.initialTabIndex.clamp(0, 2);
      if (_tabController.index != target) {
        _tabController.animateTo(target);
      }
    }
  }

  @override
  void dispose() {
    _tabController.dispose();
    super.dispose();
  }

  JobProvider? _maybeJobProvider(BuildContext context, {bool listen = true}) {
    try {
      return Provider.of<JobProvider>(context, listen: listen);
    } on ProviderNotFoundException {
      return null;
    }
  }

  Future<void> _loadAll() async {
    final jobs = _maybeJobProvider(context, listen: false);
    await Future.wait([
      _loadApplications(),
      context.read<ApplicationProvider>().fetchMyOffers(),
      if (jobs != null) jobs.fetchSavedJobs(),
    ]);
  }

  Widget _loadError(String title, String message, VoidCallback retry) {
    return Center(child: SingleChildScrollView(child: EmptyState(
      icon: Icons.cloud_off_outlined,
      title: title,
      description: message,
      buttonText: 'Thử lại',
      onButtonPressed: retry,
    )));
  }

  Future<void> _loadApplications() =>
      context.read<ApplicationProvider>().fetchMyApplications(
        statusFilter: _selectedStatus == 'ALL' ? null : _selectedStatus,
      );

  @override
  Widget build(BuildContext context) {
    final appProvider = context.watch<ApplicationProvider>();
    final jobProvider = _maybeJobProvider(context);
    final activeOfferCount = appProvider.offers
        .where((o) => o.canAcceptNow || o.canDeclineNow)
        .length;
    final savedCount = jobProvider?.savedJobs.length ?? 0;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Việc của tôi'),
        bottom: TabBar(
          controller: _tabController,
          isScrollable: true,
          tabAlignment: TabAlignment.start,
          labelColor: AppColors.primary,
          unselectedLabelColor: AppColors.textSecondary,
          indicatorColor: AppColors.primary,
          tabs: [
            const Tab(text: 'Đã ứng tuyển'),
            Tab(
              text: activeOfferCount > 0
                  ? 'Lời mời nhận ca ($activeOfferCount)'
                  : 'Lời mời nhận ca',
            ),
            Tab(
              text: savedCount > 0 ? 'Đã lưu ($savedCount)' : 'Đã lưu',
            ),
          ],
        ),
      ),
      body: ResponsiveContainer(
        maxWidth: 980,
        child: TabBarView(
          controller: _tabController,
          children: [
              // Tab 1: Danh sách đơn ứng tuyển
              Column(
                children: [
                  SizedBox(
                    height: 54,
                    child: ListView.builder(
                      scrollDirection: Axis.horizontal,
                      padding: const EdgeInsets.symmetric(
                          horizontal: 16, vertical: 8),
                      itemCount: _statusFilters.length,
                      itemBuilder: (context, index) {
                        final filter = _statusFilters[index];
                        final isSelected = filter['key'] == _selectedStatus;

                        return Padding(
                          padding: const EdgeInsets.only(right: 8),
                          child: ChoiceChip(
                            selected: isSelected,
                            selectedColor: AppColors.primary,
                            backgroundColor: Colors.white,
                            label: Text(
                              filter['label']!,
                              style: TextStyle(
                                color: isSelected
                                    ? Colors.white
                                    : AppColors.textPrimary,
                                fontSize: 12.5,
                                fontWeight: isSelected
                                    ? FontWeight.w700
                                    : FontWeight.w500,
                              ),
                            ),
                            onSelected: (_) {
                              setState(() => _selectedStatus = filter['key']!);
                              _loadApplications();
                            },
                          ),
                        );
                      },
                    ),
                  ),
                  Expanded(
                    child: RefreshIndicator(
                      onRefresh: _loadAll,
                      child: appProvider.isLoading
                          ? const Center(child: CircularProgressIndicator())
                          : appProvider.applicationsError != null
                              ? _loadError('Chưa tải được danh sách đơn',
                                  appProvider.applicationsError!, _loadApplications)
                          : appProvider.applications.isEmpty
                              ? EmptyState(
                                  icon: Icons.assignment_outlined,
                                  title: 'Chưa có đơn ứng tuyển',
                                  description:
                                      'Hãy tìm một ca làm việc phù hợp ở mục Khám phá và ứng tuyển ngay!',
                                  buttonText: 'Tải lại',
                                  onButtonPressed: _loadApplications,
                                )
                              : ListView.builder(
                                  padding:
                                      const EdgeInsets.fromLTRB(16, 4, 16, 20),
                                  itemCount: appProvider.applications.length,
                                  itemBuilder: (context, index) {
                                    final app = appProvider.applications[index];
                                    return Card(
                                      margin: const EdgeInsets.only(bottom: 12),
                                      child: InkWell(
                                        onTap: () => Navigator.push(
                                          context,
                                          MaterialPageRoute(
                                            builder: (_) =>
                                                ApplicationDetailScreen(
                                              applicationId: app.id,
                                            ),
                                          ),
                                        ),
                                        borderRadius: BorderRadius.circular(18),
                                        child: Padding(
                                          padding: const EdgeInsets.all(16),
                                          child: Column(
                                            crossAxisAlignment:
                                                CrossAxisAlignment.start,
                                            children: [
                                              Row(
                                                mainAxisAlignment:
                                                    MainAxisAlignment
                                                        .spaceBetween,
                                                children: [
                                                  Expanded(
                                                    child: Text(
                                                      app.jobTitle,
                                                      style: const TextStyle(
                                                        fontWeight:
                                                            FontWeight.w700,
                                                        fontSize: 15.5,
                                                        color:
                                                            AppColors.navy,
                                                      ),
                                                    ),
                                                  ),
                                                  const SizedBox(width: 8),
                                                  StatusBadge(
                                                      status: app.status,
                                                      jobType: app.jobType),
                                                ],
                                              ),
                                              const SizedBox(height: 6),
                                              Text(
                                                app.companyName,
                                                style: const TextStyle(
                                                  fontSize: 13.5,
                                                  fontWeight: FontWeight.w500,
                                                  color:
                                                      AppColors.textSecondary,
                                                ),
                                              ),
                                              const SizedBox(height: 10),
                                              Row(
                                                children: [
                                                  const Icon(
                                                    Icons.calendar_today,
                                                    size: 14,
                                                    color: AppColors.textMuted,
                                                  ),
                                                  const SizedBox(width: 6),
                                                  Expanded(
                                                    child: Text(
                                                      app.jobType == 3
                                                          ? 'Hạn dự án: ${DateFormatter.formatDate(app.deadline)}'
                                                          : '${DateFormatter.formatDate(app.workDate)} (${DateFormatter.formatShiftDuration(app.startTime, app.endTime)})',
                                                      style: const TextStyle(
                                                        fontSize: 12.5,
                                                        color: AppColors
                                                            .textSecondary,
                                                      ),
                                                    ),
                                                  ),
                                                  if (app.salary != null)
                                                    Text(
                                                      CurrencyFormatter
                                                          .formatSalaryDisplay(
                                                        salaryType:
                                                            app.salaryType,
                                                        salary: app.salary,
                                                      ),
                                                      style: const TextStyle(
                                                        fontWeight:
                                                            FontWeight.w700,
                                                        color:
                                                            AppColors.primary,
                                                        fontSize: 13,
                                                      ),
                                                    ),
                                                ],
                                              ),
                                              if (app.recruiterContact != null) ...[
                                                const SizedBox(height: 12),
                                                RecruiterContactActions(
                                                  contact: app.recruiterContact!,
                                                ),
                                              ],
                                            ],
                                          ),
                                        ),
                                      ),
                                    );
                                  },
                                ),
                    ),
                  ),
                ],
              ),

              // Tab 2: Hộp thư Offer Inbox (/api/offers/my-offers)
              RefreshIndicator(
                onRefresh: () async =>
                    context.read<ApplicationProvider>().fetchMyOffers(),
                child: appProvider.isLoadingOffers
                    ? const Center(child: CircularProgressIndicator())
                    : appProvider.offersError != null
                        ? _loadError('Chưa tải được lời mời',
                            appProvider.offersError!, () => appProvider.fetchMyOffers())
                    : appProvider.offers.isEmpty
                        ? EmptyState(
                            icon: Icons.mark_email_unread_outlined,
                            title: 'Chưa có lời mời làm việc (Offer)',
                            description:
                                'Khi Nhà tuyển dụng duyệt hồ sơ và gửi lời mời, Offer sẽ xuất hiện tại đây kèm thời hạn xác nhận.',
                            buttonText: 'Tải lại',
                            onButtonPressed: () => context
                                .read<ApplicationProvider>()
                                .fetchMyOffers(),
                          )
                        : ListView.builder(
                            padding: const EdgeInsets.all(16),
                            itemCount: appProvider.offers.length,
                            itemBuilder: (context, index) {
                              final offer = appProvider.offers[index];
                              final isActiveOffer = offer.canAcceptNow || offer.canDeclineNow;
                              final notice = offerNotice(offer);
                              return Card(
                                margin: const EdgeInsets.only(bottom: 12),
                                shape: RoundedRectangleBorder(
                                  borderRadius: BorderRadius.circular(18),
                                  side: BorderSide(
                                    color: isActiveOffer
                                        ? AppColors.primary
                                        : AppColors.rule,
                                    width: isActiveOffer ? 1.5 : 1,
                                  ),
                                ),
                                child: InkWell(
                                  borderRadius: BorderRadius.circular(18),
                                  onTap: () => Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) => ApplicationDetailScreen(
                                        applicationId: offer.applicationId,
                                      ),
                                    ),
                                  ),
                                  child: Padding(
                                    padding: const EdgeInsets.all(16),
                                    child: Column(
                                      crossAxisAlignment:
                                          CrossAxisAlignment.start,
                                      children: [
                                        Row(
                                          children: [
                                            Expanded(
                                              child: Text(
                                                offer.jobTitle,
                                                style: const TextStyle(
                                                  fontWeight: FontWeight.w800,
                                                  fontSize: 15.5,
                                                  color: AppColors.navy,
                                                ),
                                              ),
                                            ),
                                            const SizedBox(width: 8),
                                            StatusBadge(status: offer.status),
                                          ],
                                        ),
                                        const SizedBox(height: 4),
                                        Text(
                                          offer.companyName,
                                          style: const TextStyle(
                                            fontSize: 13.5,
                                            color: AppColors.textSecondary,
                                          ),
                                        ),
                                        const SizedBox(height: 10),
                                        Row(
                                          children: [
                                            const Icon(
                                              Icons.schedule_rounded,
                                              size: 14,
                                              color: AppColors.textMuted,
                                            ),
                                            const SizedBox(width: 6),
                                            Expanded(
                                              child: Text(
                                                offer.jobType == 3
                                                    ? 'Hạn dự án: ${DateFormatter.formatDate(offer.deadline)}'
                                                    : '${DateFormatter.formatDate(offer.workDate)} (${DateFormatter.formatShiftDuration(offer.startTime, offer.endTime)})',
                                                style: const TextStyle(
                                                  fontSize: 12.5,
                                                  color:
                                                      AppColors.textSecondary,
                                                ),
                                              ),
                                            ),
                                            if (offer.effectiveDeadlineUtc != null &&
                                                (notice == null || offer.canAcceptNow))
                                              Text(
                                                'Hạn: ${offerTime(offer.effectiveDeadlineUtc)}',
                                                style: TextStyle(
                                                  fontSize: 12,
                                                  fontWeight: FontWeight.w700,
                                                  color: offer.isExpired
                                                      ? AppColors.error
                                                      : AppColors.warning,
                                                ),
                                              ),
                                          ],
                                        ),
                                        if (notice != null)
                                          Padding(
                                            padding: const EdgeInsets.only(top: 8),
                                            child: Text(notice, style: const TextStyle(
                                              color: AppColors.navy, fontWeight: FontWeight.w600,
                                            )),
                                          ),
                                        if (offer.hasConfirmedShiftConflict && offer.canDeclineNow &&
                                            offer.confirmBlockedReason == null)
                                          Padding(
                                            padding:
                                                const EdgeInsets.only(top: 8),
                                            child: Container(
                                              padding:
                                                  const EdgeInsets.symmetric(
                                                horizontal: 10,
                                                vertical: 6,
                                              ),
                                              decoration: BoxDecoration(
                                                color: AppColors.errorLight,
                                                borderRadius:
                                                    BorderRadius.circular(10),
                                              ),
                                              child: const Text(
                                                'Trùng lịch với một ca đã chốt của bạn',
                                                style: TextStyle(
                                                  fontSize: 12,
                                                  color: AppColors.error,
                                                  fontWeight: FontWeight.w600,
                                                ),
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
              // Tab 3: Đã lưu (đồng bộ tab Đã lưu trong Việc của tôi trên Web)
              if (jobProvider != null)
                SavedJobsBody(onExploreJobs: widget.onExploreJobs)
              else
                const EmptyState(
                  icon: Icons.bookmark_border,
                  title: 'Chưa có tin nào được lưu',
                  description:
                      'Nhấn vào biểu tượng bookmark trên thẻ việc làm để lưu lại và xem lại sau.',
                ),
            ],
          ),
        ),
      );
  }
}
