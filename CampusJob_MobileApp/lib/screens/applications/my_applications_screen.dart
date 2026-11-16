import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../core/utils/date_formatter.dart';
import '../../providers/application_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/status_badge.dart';
import 'application_detail_screen.dart';

class MyApplicationsScreen extends StatefulWidget {
  const MyApplicationsScreen({super.key});

  @override
  State<MyApplicationsScreen> createState() => _MyApplicationsScreenState();
}

class _MyApplicationsScreenState extends State<MyApplicationsScreen> {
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
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadApplications();
    });
  }

  void _loadApplications() {
    context.read<ApplicationProvider>().fetchMyApplications(
          statusFilter: _selectedStatus == 'ALL' ? null : _selectedStatus,
        );
  }

  @override
  Widget build(BuildContext context) {
    final appProvider = context.watch<ApplicationProvider>();

    return Scaffold(
      appBar: AppBar(
        title: const Text('Ca làm & Ứng tuyển'),
      ),
      body: ResponsiveContainer(
        maxWidth: 980,
        child: Column(
          children: [
            SizedBox(
              height: 54,
              child: ListView.builder(
                scrollDirection: Axis.horizontal,
                padding:
                    const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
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
                          color:
                              isSelected ? Colors.white : AppColors.textPrimary,
                          fontSize: 12.5,
                          fontWeight:
                              isSelected ? FontWeight.w700 : FontWeight.w500,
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
                onRefresh: () async => _loadApplications(),
                child: appProvider.isLoading
                    ? const Center(child: CircularProgressIndicator())
                    : appProvider.applications.isEmpty
                        ? EmptyState(
                            icon: Icons.assignment_outlined,
                            title: 'Chưa có đơn ứng tuyển nào',
                            description:
                                'Tìm việc phù hợp ở mục Khám phá và đăng ký ca làm ngay.',
                            buttonText: 'Làm mới',
                            onButtonPressed: _loadApplications,
                          )
                        : ListView.builder(
                            padding: const EdgeInsets.all(16),
                            itemCount: appProvider.applications.length,
                            itemBuilder: (context, index) {
                              final app = appProvider.applications[index];
                              return Card(
                                margin: const EdgeInsets.only(bottom: 12),
                                child: InkWell(
                                  borderRadius: BorderRadius.circular(18),
                                  onTap: () => Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) => ApplicationDetailScreen(
                                        applicationId: app.id,
                                      ),
                                    ),
                                  ),
                                  child: Padding(
                                    padding: const EdgeInsets.all(15),
                                    child: Column(
                                      crossAxisAlignment:
                                          CrossAxisAlignment.start,
                                      children: [
                                        Row(
                                          mainAxisAlignment:
                                              MainAxisAlignment.spaceBetween,
                                          children: [
                                            StatusBadge(status: app.status),
                                            Text(
                                              CurrencyFormatter.formatSalaryDisplay(
                                                salary: app.salary,
                                                salaryType: app.salaryType,
                                              ),
                                              style: const TextStyle(
                                                fontWeight: FontWeight.w800,
                                                color: AppColors.primary,
                                              ),
                                            ),
                                          ],
                                        ),
                                        const SizedBox(height: 10),
                                        Text(
                                          app.jobTitle,
                                          style: const TextStyle(
                                            fontSize: 15.5,
                                            fontWeight: FontWeight.w700,
                                            color: AppColors.textPrimary,
                                          ),
                                        ),
                                        const SizedBox(height: 3),
                                        Text(
                                          app.companyName,
                                          style: const TextStyle(
                                            fontSize: 13,
                                            color: AppColors.textSecondary,
                                          ),
                                        ),
                                        const SizedBox(height: 10),
                                        const Divider(),
                                        const SizedBox(height: 8),
                                        Row(
                                          children: [
                                            const Icon(
                                                Icons.calendar_today_outlined,
                                                size: 15,
                                                color: AppColors.primary),
                                            const SizedBox(width: 6),
                                            Expanded(
                                              child: Text(
                                                app.jobType == 3
                                                    ? 'Dự án • Hạn: ${DateFormatter.formatDate(app.deadline)}'
                                                    : '${DateFormatter.formatDate(app.workDate)} • ${DateFormatter.formatShiftDuration(app.startTime, app.endTime)}',
                                                style: const TextStyle(
                                                  fontSize: 12.5,
                                                  fontWeight: FontWeight.w600,
                                                ),
                                              ),
                                            ),
                                            const Icon(
                                              Icons.chevron_right_rounded,
                                              color: AppColors.textMuted,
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
            ),
          ],
        ),
      ),
    );
  }
}
