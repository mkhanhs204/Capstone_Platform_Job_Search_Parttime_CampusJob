import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/job_model.dart';
import '../../models/shift_model.dart';
import '../../providers/application_provider.dart';
import '../../providers/auth_provider.dart';
import '../../providers/job_provider.dart';
import '../../providers/profile_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/auth_prompt_dialog.dart';
import '../../widgets/report_dialog.dart';
import '../../widgets/shift_card.dart';

class JobDetailScreen extends StatefulWidget {
  final int jobId;

  const JobDetailScreen({super.key, required this.jobId});

  @override
  State<JobDetailScreen> createState() => _JobDetailScreenState();
}

class _JobDetailScreenState extends State<JobDetailScreen> {
  JobShiftDetailDto? _selectedShift;
  JobRecurringShiftDto? _selectedRecurring;
  final _coverLetterController = TextEditingController();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<JobProvider>().fetchJobDetail(widget.jobId);
      final auth = context.read<AuthProvider>();
      if (auth.isAuthenticated && (auth.currentUser?.isJobSeeker ?? false)) {
        final profileProvider = context.read<ProfileProvider>();
        if (profileProvider.profile == null) {
          profileProvider.fetchProfile();
        }
      }
    });
  }

  @override
  void dispose() {
    _coverLetterController.dispose();
    super.dispose();
  }

  void _showApplyDialog(JobDetailDto job) {
    final auth = context.read<AuthProvider>();
    if (!auth.isAuthenticated) {
      showGuestAuthPrompt(context, actionLabel: 'nộp đơn ứng tuyển việc làm');
      return;
    }

    final isProject = job.jobType == 3;
    final isRecurring = job.jobType == 2;

    if (!isProject && !isRecurring && _selectedShift == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Vui lòng chọn một ca làm việc để ứng tuyển.'),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }
    if (isRecurring && _selectedRecurring == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Vui lòng chọn một nhóm ca cố định để ứng tuyển.'),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }

    final currentCv = context.read<ProfileProvider>().profile?.currentCv;
    bool attachCurrentCv = currentCv != null;

    final targetSummary = isProject
        ? 'Ứng tuyển công việc theo dự án (Hạn: ${DateFormatter.formatDate(job.deadline)})'
        : isRecurring
            ? 'Nhóm ca: ${_selectedRecurring!.shiftName} (${DateFormatter.formatShiftDuration(_selectedRecurring!.startTime, _selectedRecurring!.endTime)})'
            : 'Ca làm: ${DateFormatter.formatDate(_selectedShift!.workDate)} (${DateFormatter.formatShiftDuration(_selectedShift!.startTime, _selectedShift!.endTime)})';

    showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) => AlertDialog(
          title: const Text('Xác nhận ứng tuyển'),
          content: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(
                    color: AppColors.sky,
                    borderRadius: BorderRadius.circular(10),
                  ),
                  child: Text(
                    targetSummary,
                    style: const TextStyle(
                      fontWeight: FontWeight.w700,
                      fontSize: 13,
                      color: AppColors.primaryDark,
                    ),
                  ),
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: _coverLetterController,
                  decoration: const InputDecoration(
                    labelText: 'Lời nhắn gửi nhà tuyển dụng (tùy chọn)',
                    hintText:
                        'Giới thiệu ngắn gọn kinh nghiệm / lịch rảnh của bạn...',
                  ),
                  maxLines: 3,
                ),
                const SizedBox(height: 10),
                CheckboxListTile(
                  dense: true,
                  contentPadding: EdgeInsets.zero,
                  value: attachCurrentCv,
                  onChanged: currentCv == null
                      ? null
                      : (v) => setDialogState(() => attachCurrentCv = v ?? false),
                  title: const Text(
                    'Đính kèm CV PDF mặc định',
                    style: TextStyle(fontSize: 13, fontWeight: FontWeight.w600),
                  ),
                  subtitle: Text(
                    currentCv != null
                        ? (currentCv.originalFileName ?? 'CV hiện tại.pdf')
                        : 'Chưa có CV trong Hồ sơ (có thể bổ sung ở tab Tài khoản)',
                    style: const TextStyle(fontSize: 11.5),
                  ),
                ),
              ],
            ),
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(ctx),
              child: const Text('Hủy'),
            ),
            ElevatedButton(
              onPressed: () async {
                Navigator.pop(ctx);
                final appProvider = context.read<ApplicationProvider>();
                final success = await appProvider.applyForShift(
                  jobId: widget.jobId,
                  jobTimeSlotId:
                      (!isProject && !isRecurring) ? _selectedShift!.id : null,
                  jobRecurringShiftId:
                      isRecurring ? _selectedRecurring!.id : null,
                  coverLetter: _coverLetterController.text,
                  attachCurrentCv: attachCurrentCv,
                );

                if (!mounted) return;
                if (success) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    const SnackBar(
                      content: Text('Nộp đơn ứng tuyển thành công!'),
                      backgroundColor: AppColors.success,
                    ),
                  );
                  context.read<JobProvider>().fetchJobDetail(widget.jobId);
                } else if (appProvider.errorMessage != null) {
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(
                      content: Text(appProvider.errorMessage!),
                      backgroundColor: AppColors.error,
                    ),
                  );
                }
              },
              child: const Text('Gửi đơn'),
            ),
          ],
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final jobProvider = context.watch<JobProvider>();
    final job = jobProvider.selectedJobDetail;

    if (jobProvider.isLoadingDetail || job == null) {
      return Scaffold(
        appBar: AppBar(title: const Text('Chi tiết việc làm')),
        body: const Center(child: CircularProgressIndicator()),
      );
    }

    final salaryText = CurrencyFormatter.formatSalaryDisplay(
      salaryDisplay: job.salaryDisplay,
      salaryType: job.salaryType,
      salary: job.salary,
      salaryPerHour: job.salaryPerHour,
    );

    return Scaffold(
      appBar: AppBar(
        title: const Text('Chi tiết công việc'),
        actions: [
          IconButton(
            tooltip: 'Báo cáo tin tuyển dụng',
            icon: const Icon(Icons.flag_outlined),
            onPressed: () {
              final auth = context.read<AuthProvider>();
              if (!auth.isAuthenticated) {
                showGuestAuthPrompt(context, actionLabel: 'báo cáo vi phạm');
                return;
              }
              showReportDialog(
                context,
                targetType: 'JOB',
                targetId: '${job.id}',
                targetLabel: job.title,
              );
            },
          ),
          IconButton(
            tooltip: 'Lưu công việc',
            icon: Icon(
              job.isSaved
                  ? Icons.bookmark_rounded
                  : Icons.bookmark_border_rounded,
              color: job.isSaved ? AppColors.primary : AppColors.textPrimary,
            ),
            onPressed: () {
              final auth = context.read<AuthProvider>();
              if (!auth.isAuthenticated) {
                showGuestAuthPrompt(context, actionLabel: 'lưu công việc này');
                return;
              }
              jobProvider.toggleSaveJob(job.id);
            },
          ),
        ],
      ),
      bottomNavigationBar: SafeArea(
        child: Container(
          padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 12),
          decoration: const BoxDecoration(
            color: Colors.white,
            border: Border(top: BorderSide(color: AppColors.rule)),
          ),
          child: ResponsiveContainer(
            maxWidth: 960,
            child: Row(
              children: [
                Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text(
                      'Mức lương',
                      style: TextStyle(fontSize: 11.5, color: AppColors.textMuted),
                    ),
                    Text(
                      salaryText,
                      style: const TextStyle(
                        fontSize: 16,
                        fontWeight: FontWeight.w800,
                        color: AppColors.primary,
                      ),
                    ),
                  ],
                ),
                const SizedBox(width: 20),
                Expanded(
                  child: ElevatedButton.icon(
                    onPressed:
                        job.hasApplied ? null : () => _showApplyDialog(job),
                    icon: Icon(
                      job.hasApplied
                          ? Icons.check_circle_outline
                          : Icons.send_rounded,
                    ),
                    label: Text(
                      job.hasApplied ? 'Đã ứng tuyển' : 'Ứng tuyển ngay',
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 960,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              if (job.coverImageUrl != null && job.coverImageUrl!.isNotEmpty)
                Padding(
                  padding: const EdgeInsets.only(bottom: 14),
                  child: ClipRRect(
                    borderRadius: BorderRadius.circular(18),
                    child: CachedNetworkImage(
                      imageUrl: job.coverImageUrl!,
                      height: 190,
                      width: double.infinity,
                      fit: BoxFit.cover,
                      errorWidget: (_, _, _) => const SizedBox.shrink(),
                    ),
                  ),
                ),
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(18),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Wrap(
                        spacing: 8,
                        runSpacing: 6,
                        children: [
                          if (job.urgent)
                            Container(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 9, vertical: 4),
                              decoration: BoxDecoration(
                                color: AppColors.urgentLight,
                                borderRadius: BorderRadius.circular(8),
                              ),
                              child: const Text(
                                'Tuyển gấp',
                                style: TextStyle(
                                  color: AppColors.urgent,
                                  fontWeight: FontWeight.w700,
                                  fontSize: 11.5,
                                ),
                              ),
                            ),
                          Container(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 9, vertical: 4),
                            decoration: BoxDecoration(
                              color: AppColors.sky,
                              borderRadius: BorderRadius.circular(8),
                            ),
                            child: Text(
                              job.categoryName,
                              style: const TextStyle(
                                color: AppColors.primary,
                                fontWeight: FontWeight.w700,
                                fontSize: 11.5,
                              ),
                            ),
                          ),
                          if (job.isRemote)
                            Container(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 9, vertical: 4),
                              decoration: BoxDecoration(
                                color: AppColors.successLight,
                                borderRadius: BorderRadius.circular(8),
                              ),
                              child: const Text(
                                'Làm từ xa',
                                style: TextStyle(
                                  color: AppColors.success,
                                  fontWeight: FontWeight.w700,
                                  fontSize: 11.5,
                                ),
                              ),
                            ),
                        ],
                      ),
                      const SizedBox(height: 12),
                      Text(
                        job.title,
                        style: const TextStyle(
                          fontSize: 20,
                          fontWeight: FontWeight.w800,
                          color: AppColors.textPrimary,
                        ),
                      ),
                      const SizedBox(height: 8),
                      Row(
                        children: [
                          const Icon(Icons.business_rounded,
                              size: 18, color: AppColors.primary),
                          const SizedBox(width: 6),
                          Expanded(
                            child: Text(
                              job.recruiter.companyName,
                              style: const TextStyle(
                                fontSize: 14.5,
                                fontWeight: FontWeight.w700,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                          if (job.recruiter.isVerified)
                            const Chip(
                              avatar: Icon(Icons.verified_rounded,
                                  size: 16, color: AppColors.primary),
                              label: Text('Đã xác minh',
                                  style: TextStyle(fontSize: 11)),
                            ),
                        ],
                      ),
                      const SizedBox(height: 8),
                      Row(
                        children: [
                          const Icon(Icons.location_on_outlined,
                              size: 18, color: AppColors.textMuted),
                          const SizedBox(width: 6),
                          Expanded(
                            child: Text(
                              job.address,
                              style: const TextStyle(
                                  fontSize: 13.5,
                                  color: AppColors.textSecondary),
                            ),
                          ),
                        ],
                      ),
                    ],
                  ),
                ),
              ),
              const SizedBox(height: 16),
              if (job.jobType == 3) ...[
                Card(
                  child: ListTile(
                    leading: const Icon(Icons.assignment_outlined,
                        color: AppColors.primary),
                    title: const Text('Hình thức: Việc theo dự án / Deadline',
                        style: TextStyle(fontWeight: FontWeight.w700)),
                    subtitle: Text(
                        'Hạn hoàn thành: ${DateFormatter.formatDate(job.deadline)} • Cần tuyển ${job.vacancies} bạn'),
                  ),
                ),
              ] else if (job.jobType == 2 &&
                  job.recurringShifts.isNotEmpty) ...[
                const Text(
                  'Chọn nhóm ca làm cố định hàng tuần',
                  style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800),
                ),
                const SizedBox(height: 10),
                ...job.recurringShifts.map((rs) {
                  final selected = _selectedRecurring?.id == rs.id;
                  return Card(
                    margin: const EdgeInsets.only(bottom: 10),
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(14),
                      side: BorderSide(
                        color: selected ? AppColors.primary : AppColors.rule,
                        width: selected ? 2 : 1,
                      ),
                    ),
                    child: ListTile(
                      onTap: rs.availableVacancies > 0
                          ? () => setState(() => _selectedRecurring = rs)
                          : null,
                      leading: Icon(
                        Icons.repeat_rounded,
                        color: selected ? AppColors.primary : AppColors.navy,
                      ),
                      title: Text(
                        rs.shiftName,
                        style: const TextStyle(fontWeight: FontWeight.w700),
                      ),
                      subtitle: Text(
                        '${DateFormatter.formatShiftDuration(rs.startTime, rs.endTime)} • ${DateFormatter.formatDate(rs.startDate)} - ${DateFormatter.formatDate(rs.endDate)}',
                      ),
                      trailing: Text(
                        'Còn ${rs.availableVacancies}/${rs.vacancies}',
                        style: TextStyle(
                          fontWeight: FontWeight.w700,
                          color: rs.availableVacancies > 0
                              ? AppColors.success
                              : AppColors.error,
                        ),
                      ),
                    ),
                  );
                }),
              ] else ...[
                const Text(
                  'Chọn ca làm việc phù hợp',
                  style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800),
                ),
                const SizedBox(height: 10),
                if (job.shifts.isEmpty)
                  const Card(
                    child: Padding(
                      padding: EdgeInsets.all(14),
                      child: Text('Hiện chưa có ca làm mở.'),
                    ),
                  )
                else
                  ...job.shifts.map(
                    (s) => ShiftCard(
                      shift: s,
                      isSelected: _selectedShift?.id == s.id,
                      onSelect: () => setState(() => _selectedShift = s),
                    ),
                  ),
              ],
              const SizedBox(height: 16),
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(18),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Text(
                        'Mô tả công việc',
                        style: TextStyle(
                            fontSize: 16, fontWeight: FontWeight.w800),
                      ),
                      const SizedBox(height: 8),
                      Text(
                        job.description,
                        style: const TextStyle(height: 1.5),
                      ),
                      if (job.requirements != null &&
                          job.requirements!.isNotEmpty) ...[
                        const Divider(height: 24),
                        const Text(
                          'Yêu cầu ứng viên',
                          style: TextStyle(
                              fontSize: 16, fontWeight: FontWeight.w800),
                        ),
                        const SizedBox(height: 8),
                        Text(
                          job.requirements!,
                          style: const TextStyle(height: 1.5),
                        ),
                      ],
                      if (job.candidateCriteria.isNotEmpty) ...[
                        const Divider(height: 24),
                        const Text(
                          'Tiêu chí AI sàng lọc',
                          style: TextStyle(
                              fontSize: 15, fontWeight: FontWeight.w800),
                        ),
                        const SizedBox(height: 8),
                        Wrap(
                          spacing: 8,
                          runSpacing: 8,
                          children: job.candidateCriteria
                              .map(
                                (c) => Chip(
                                  backgroundColor: c.isRequired
                                      ? AppColors.sky
                                      : AppColors.mist,
                                  label: Text(
                                    '${c.criterionName}: ${c.criterionValue}',
                                    style: const TextStyle(fontSize: 12),
                                  ),
                                ),
                              )
                              .toList(),
                        ),
                      ],
                    ],
                  ),
                ),
              ),
              const SizedBox(height: 20),
            ],
          ),
        ),
      ),
    );
  }
}
