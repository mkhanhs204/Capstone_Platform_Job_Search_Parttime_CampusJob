import 'dart:convert';
import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/constants/api_endpoints.dart';
import '../../core/network/api_client.dart';
import '../../core/utils/currency_formatter.dart';
import '../../core/utils/date_formatter.dart';
import '../../core/utils/upcoming_work_date.dart';
import '../../models/application_model.dart';
import '../../models/job_model.dart';
import '../../models/shift_model.dart';
import '../../providers/application_provider.dart';
import '../../providers/auth_provider.dart';
import '../../providers/job_provider.dart';
import '../../providers/profile_provider.dart';
import '../../providers/shift_pair_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/ai_screening_consent_tile.dart';
import '../../widgets/auth_prompt_dialog.dart';
import '../../widgets/job_card.dart';
import '../../widgets/job_location_map.dart';
import '../../widgets/pending_pair_banner.dart';
import '../map/open_job_route.dart';
import '../../widgets/report_dialog.dart';
import '../../widgets/status_badge.dart';
import '../profile/profile_workspace_screen.dart';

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
  List<JobSummaryDto> _similarJobs = [];

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadInitialData();
    });
  }

  Future<void> _loadInitialData() async {
    final jobProvider = context.read<JobProvider>();
    final auth = context.read<AuthProvider>();
    context.read<ShiftPairProvider?>()?.forgetLinked();
    await jobProvider.fetchJobDetail(widget.jobId);
    if (!mounted) return;
    final detail = jobProvider.selectedJobDetail;
    final futures = <Future<void>>[
      if (detail != null && detail.categoryId > 0)
        jobProvider
            .fetchSimilarJobs(
          categoryId: detail.categoryId,
          excludeJobId: detail.id,
        )
            .then((list) {
          if (mounted) setState(() => _similarJobs = list);
        }),
      if (auth.isAuthenticated && (auth.currentUser?.isJobSeeker ?? false)) ...[
        if (context.read<ProfileProvider>().profile == null)
          context.read<ProfileProvider>().fetchProfile(),
        context.read<ApplicationProvider>().fetchJobApplications(widget.jobId),
      ],
    ];
    if (futures.isNotEmpty) {
      await Future.wait(futures);
    }
  }

  @override
  void dispose() {
    _coverLetterController.dispose();
    super.dispose();
  }

  /// Mở đường của một ca. Ca đã đủ người chỉ người đang có đơn ở ca đó mới vẽ
  /// được, nên nút phải mang đủ ngày giờ để vẽ thẳng.
  VoidCallback? _shiftRoute(
    int jobId, {
    required String shiftRef,
    required bool isFull,
    required ApplicationSummaryDto? existing,
    required String startTime,
    required String endTime,
    String? workDate,
    bool recurring = false,
    String? startDate,
    String? endDate,
    String? daysOfWeek,
  }) {
    final date = upcomingWorkDate(
      startTime: startTime,
      workDate: workDate,
      recurring: recurring,
      startDate: startDate,
      endDate: endDate,
      daysOfWeek: daysOfWeek,
    );
    final holds = const {'PENDING', 'OFFERED', 'CONFIRMED'}
        .contains(existing?.status.toUpperCase());
    if (isFull && (!holds || date == null)) return null;
    return () => openJobRoute(
          context,
          jobId,
          shiftRef: shiftRef,
          workDate: date,
          startTime: startTime,
          endTime: endTime,
        );
  }

  Map<int, ApplicationSummaryDto> _appliedShiftMap(
    JobDetailDto job,
    List<ApplicationSummaryDto> myApps,
  ) {
    final map = <int, ApplicationSummaryDto>{};
    final isRecurring = job.jobType == 2;
    for (final app in myApps) {
      if (app.jobId == job.id) {
        final key = isRecurring
            ? (app.jobRecurringShiftId ?? -1)
            : app.jobTimeSlotId;
        if (key > 0) {
          map[key] = app;
        }
      }
    }
    return map;
  }

  bool _isProjectAlreadyApplied(
    JobDetailDto job,
    List<ApplicationSummaryDto> myApps,
  ) {
    if (job.hasApplied) return true;
    return job.jobType == 3 && myApps.any((a) => a.jobId == job.id);
  }

  String _formatAcceptedBadge({
    required int vacancies,
    required int remainingVacancies,
  }) {
    final total = vacancies < 0 ? 0 : vacancies;
    final remaining = remainingVacancies.clamp(0, total);
    final filled = (total - remaining).clamp(0, total);
    if (total > 0 && remaining <= 0) {
      return 'Đã nhận đủ ($total/$total)';
    }
    return 'Đã nhận $filled/$total';
  }

  String _formatSlotProgress({
    required int vacancies,
    required int remainingVacancies,
  }) {
    final total = vacancies < 0 ? 0 : vacancies;
    final remaining = remainingVacancies.clamp(0, total);
    final filled = (total - remaining).clamp(0, total);
    if (total > 0 && remaining <= 0) {
      return 'Đã nhận đủ ($total/$total)';
    }
    return 'Còn trống $remaining chỗ (Đã nhận $filled/$total)';
  }

  String _formatDaysOfWeek(String raw) {
    try {
      final decoded = jsonDecode(raw);
      if (decoded is List) {
        final labels = decoded.map((d) {
          switch (d) {
            case 1:
              return 'T2';
            case 2:
              return 'T3';
            case 3:
              return 'T4';
            case 4:
              return 'T5';
            case 5:
              return 'T6';
            case 6:
              return 'T7';
            case 7:
              return 'CN';
            default:
              return '$d';
          }
        }).toList();
        return labels.join(', ');
      }
    } catch (_) {}
    return raw;
  }

  String? _computeDaysRemaining(String? isoDate) {
    if (isoDate == null || isoDate.isEmpty) return null;
    try {
      final trimmed = isoDate.trim();
      final hasTz = trimmed.endsWith('Z') ||
          RegExp(r'[+-]\d{2}:?\d{2}$').hasMatch(trimmed);
      final deadline =
          DateTime.parse(hasTz ? trimmed : '${trimmed}Z').toLocal();
      final diff = deadline.difference(DateTime.now());
      if (diff.isNegative) return 'đã hết hạn';
      if (diff.inHours < 24) return 'hết hạn hôm nay';
      final diffDays = (diff.inHours / 24).ceil();
      return 'còn $diffDays ngày';
    } catch (_) {
      return null;
    }
  }

  Future<void> _shareJob(JobDetailDto job, String salaryText) async {
    final text =
        '${job.title} - ${job.recruiter.companyName}\nMức lương: $salaryText\nĐịa chỉ: ${job.address}\nTìm thấy trên CampusJob!';
    await Clipboard.setData(ClipboardData(text: text));
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      const SnackBar(
        content: Text('Đã sao chép thông tin công việc để chia sẻ!'),
        backgroundColor: AppColors.success,
      ),
    );
  }

  void _openApplySheet(
    JobDetailDto job, {
    JobShiftDetailDto? preselectedShift,
    JobRecurringShiftDto? preselectedRecurring,
  }) {
    final auth = context.read<AuthProvider>();
    if (!auth.isAuthenticated) {
      showGuestAuthPrompt(context, actionLabel: 'nộp đơn ứng tuyển việc làm');
      return;
    }
    if (!(auth.currentUser?.isJobSeeker ?? false)) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Chỉ tài khoản Sinh viên mới có thể ứng tuyển việc làm.'),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }

    final applications = context.read<ApplicationProvider>();
    final myApps = applications.applicationsForJob(job.id);
    if (myApps == null) {
      if (!applications.checkingJob(job.id)) applications.fetchJobApplications(job.id);
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Đang kiểm tra các đơn đã nộp. Vui lòng thử lại sau.')),
      );
      return;
    }
    final appliedMap = _appliedShiftMap(job, myApps);
    final isProject = job.jobType == 3;
    final isRecurring = job.jobType == 2;

    // Ca 2 đang chờ ghép thì chọn sẵn đúng ca đó, trừ khi người dùng đã tự chọn ca khác.
    final pair = context
        .read<ShiftPairProvider?>()
        ?.pendingFor(auth.currentUser?.id);
    final wantedRef = pair?.secondJobId == job.id ? pair?.secondShiftRef : null;
    final wantedShift = job.shifts
        .where((s) =>
            'slot:${s.id}' == wantedRef &&
            !appliedMap.containsKey(s.id) &&
            s.remainingVacancies > 0)
        .firstOrNull;
    final wantedRecurring = job.recurringShifts
        .where((r) =>
            'recurring:${r.id}' == wantedRef &&
            !appliedMap.containsKey(r.id) &&
            r.availableVacancies > 0)
        .firstOrNull;

    JobShiftDetailDto? modalShift =
        preselectedShift ?? _selectedShift ?? wantedShift;
    JobRecurringShiftDto? modalRecurring =
        preselectedRecurring ?? _selectedRecurring ?? wantedRecurring;

    if (!isProject && !isRecurring) {
      final available = job.shifts
          .where((s) => !appliedMap.containsKey(s.id) && s.remainingVacancies > 0)
          .toList();
      if (modalShift == null ||
          appliedMap.containsKey(modalShift.id) ||
          modalShift.remainingVacancies <= 0) {
        modalShift = available.isNotEmpty ? available.first : null;
      }
      if (available.isEmpty && job.shifts.isNotEmpty) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text('Tất cả ca làm việc của tin này đã hết suất hoặc bạn đã ứng tuyển.'),
            backgroundColor: AppColors.warning,
          ),
        );
        return;
      }
      if (job.shifts.isEmpty) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text('Tin tuyển dụng hiện chưa mở ca làm nào để ứng tuyển.'),
            backgroundColor: AppColors.warning,
          ),
        );
        return;
      }
    }

    if (isRecurring) {
      final available = job.recurringShifts
          .where((r) => !appliedMap.containsKey(r.id) && r.availableVacancies > 0)
          .toList();
      if (modalRecurring == null ||
          appliedMap.containsKey(modalRecurring.id) ||
          modalRecurring.availableVacancies <= 0) {
        modalRecurring = available.isNotEmpty ? available.first : null;
      }
      if (available.isEmpty) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text('Hiện không còn lịch làm cố định trống để ứng tuyển.'),
            backgroundColor: AppColors.warning,
          ),
        );
        return;
      }
    }

    final profileProvider = context.read<ProfileProvider>();
    var currentCv = profileProvider.profile?.currentCv;
    bool attachCurrentCv = currentCv != null;
    bool aiConsent = false;
    bool submitting = false;

    showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.white,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setSheetState) {
          final canSubmit = !submitting &&
              (isProject
                  ? !_isProjectAlreadyApplied(job, myApps) &&
                      job.remainingVacancies > 0
                  : isRecurring
                      ? modalRecurring != null
                      : modalShift != null);

          return Padding(
            padding: EdgeInsets.only(
              left: 20,
              right: 20,
              top: 16,
              bottom: MediaQuery.of(ctx).viewInsets.bottom + 20,
            ),
            child: SingleChildScrollView(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Center(
                    child: Container(
                      width: 40,
                      height: 4,
                      decoration: BoxDecoration(
                        color: AppColors.rule,
                        borderRadius: BorderRadius.circular(4),
                      ),
                    ),
                  ),
                  const SizedBox(height: 14),
                  Row(
                    children: [
                      Expanded(
                        child: Text(
                          isProject
                              ? 'Ứng tuyển dự án'
                              : (isRecurring
                                  ? 'Ứng tuyển lịch định kỳ'
                                  : 'Ứng tuyển theo ca làm việc'),
                          style: const TextStyle(
                            fontSize: 18,
                            fontWeight: FontWeight.w800,
                            color: AppColors.navy,
                          ),
                        ),
                      ),
                      IconButton(
                        onPressed: submitting ? null : () => Navigator.pop(ctx),
                        icon: const Icon(Icons.close_rounded),
                      ),
                    ],
                  ),
                  Text(
                    '${job.title} · ${job.recruiter.companyName}',
                    style: const TextStyle(
                      fontSize: 13,
                      fontWeight: FontWeight.w600,
                      color: AppColors.textSecondary,
                    ),
                  ),
                  const SizedBox(height: 10),
                  PendingPairBanner(
                    jobId: job.id,
                    selectedShiftRef: isProject
                        ? null
                        : isRecurring
                            ? 'recurring:${modalRecurring?.id}'
                            : 'slot:${modalShift?.id}',
                  ),
                  const SizedBox(height: 6),

                  // Bước 1: Chọn ca làm / thông tin dự án
                  Text(
                    isProject
                        ? '1. Thông tin dự án ứng tuyển'
                        : (isRecurring
                            ? '1. Chọn nhóm lịch làm việc'
                            : '1. Chọn ca làm việc'),
                    style: const TextStyle(
                      fontSize: 14,
                      fontWeight: FontWeight.w800,
                      color: AppColors.navy,
                    ),
                  ),
                  const SizedBox(height: 8),
                  if (isProject)
                    Container(
                      padding: const EdgeInsets.all(12),
                      decoration: BoxDecoration(
                        color: AppColors.sky,
                        borderRadius: BorderRadius.circular(14),
                        border: Border.all(
                            color: AppColors.primary.withValues(alpha: 0.25)),
                      ),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'Ứng tuyển trực tiếp vào dự án (Khoán việc)',
                            style: TextStyle(
                              fontWeight: FontWeight.w700,
                              fontSize: 13,
                              color: AppColors.navy,
                            ),
                          ),
                          const SizedBox(height: 4),
                          Text(
                            'Hạn bàn giao: ${DateFormatter.formatDate(job.deadline)} · ${_formatSlotProgress(vacancies: job.vacancies, remainingVacancies: job.remainingVacancies)}',
                            style: const TextStyle(
                              fontSize: 12,
                              color: AppColors.textSecondary,
                            ),
                          ),
                        ],
                      ),
                    )
                  else if (isRecurring)
                    ...job.recurringShifts.map((rs) {
                      final existing = appliedMap[rs.id];
                      final isFull = rs.availableVacancies <= 0;
                      final disabled = existing != null || isFull;
                      final selected = modalRecurring?.id == rs.id && !disabled;
                      return Container(
                        margin: const EdgeInsets.only(bottom: 8),
                        decoration: BoxDecoration(
                          color: selected ? AppColors.sky : Colors.white,
                          borderRadius: BorderRadius.circular(14),
                          border: Border.all(
                            color: selected ? AppColors.primary : AppColors.rule,
                            width: selected ? 1.8 : 1,
                          ),
                        ),
                        child: ListTile(
                          enabled: !disabled,
                          onTap: disabled
                              ? null
                              : () {
                                  setSheetState(() => modalRecurring = rs);
                                  setState(() => _selectedRecurring = rs);
                                },
                          leading: Icon(
                            selected
                                ? Icons.radio_button_checked
                                : Icons.radio_button_off,
                            color: disabled
                                ? AppColors.textMuted
                                : AppColors.primary,
                          ),
                          title: Text(
                            '${rs.shiftName} (${_formatDaysOfWeek(rs.daysOfWeek)})',
                            style: const TextStyle(
                              fontWeight: FontWeight.w700,
                              fontSize: 13.5,
                            ),
                          ),
                          subtitle: Text(
                            '${DateFormatter.formatShiftDuration(rs.startTime, rs.endTime)} · ${_formatSlotProgress(vacancies: rs.vacancies, remainingVacancies: rs.availableVacancies)}',
                            style: const TextStyle(fontSize: 12),
                          ),
                          trailing: existing != null
                              ? StatusBadge(status: existing.status)
                              : (isFull
                                  ? const Text(
                                      'Hết suất',
                                      style: TextStyle(
                                        fontSize: 11.5,
                                        color: AppColors.error,
                                        fontWeight: FontWeight.w700,
                                      ),
                                    )
                                  : null),
                        ),
                      );
                    })
                  else
                    ...job.shifts.map((s) {
                      final existing = appliedMap[s.id];
                      final isFull = s.remainingVacancies <= 0;
                      final disabled = existing != null || isFull;
                      final selected = modalShift?.id == s.id && !disabled;
                      return Container(
                        margin: const EdgeInsets.only(bottom: 8),
                        decoration: BoxDecoration(
                          color: selected ? AppColors.sky : Colors.white,
                          borderRadius: BorderRadius.circular(14),
                          border: Border.all(
                            color: selected ? AppColors.primary : AppColors.rule,
                            width: selected ? 1.8 : 1,
                          ),
                        ),
                        child: ListTile(
                          enabled: !disabled,
                          onTap: disabled
                              ? null
                              : () {
                                  setSheetState(() => modalShift = s);
                                  setState(() => _selectedShift = s);
                                },
                          leading: Icon(
                            selected
                                ? Icons.radio_button_checked
                                : Icons.radio_button_off,
                            color: disabled
                                ? AppColors.textMuted
                                : AppColors.primary,
                          ),
                          title: Text(
                            '${DateFormatter.formatDate(s.workDate)} · ${DateFormatter.formatShiftDuration(s.startTime, s.endTime)}',
                            style: const TextStyle(
                              fontWeight: FontWeight.w700,
                              fontSize: 13.5,
                            ),
                          ),
                          subtitle: Text(
                            _formatSlotProgress(
                              vacancies: s.vacancies,
                              remainingVacancies: s.remainingVacancies,
                            ),
                            style: const TextStyle(fontSize: 12),
                          ),
                          trailing: existing != null
                              ? StatusBadge(status: existing.status)
                              : (isFull
                                  ? const Text(
                                      'Hết suất',
                                      style: TextStyle(
                                        fontSize: 11.5,
                                        color: AppColors.error,
                                        fontWeight: FontWeight.w700,
                                      ),
                                    )
                                  : null),
                        ),
                      );
                    }),

                  const SizedBox(height: 14),

                  // Bước 2: AI & CV PDF
                  const Text(
                    '2. Đính kèm CV (không bắt buộc)',
                    style: TextStyle(
                      fontSize: 14,
                      fontWeight: FontWeight.w800,
                      color: AppColors.navy,
                    ),
                  ),
                  const SizedBox(height: 8),
                  if (currentCv != null)
                    Container(
                      decoration: BoxDecoration(
                        color: AppColors.snow,
                        borderRadius: BorderRadius.circular(12),
                        border: Border.all(
                          color:
                              attachCurrentCv ? AppColors.primary : AppColors.rule,
                        ),
                      ),
                      child: CheckboxListTile(
                        dense: true,
                        value: attachCurrentCv,
                        onChanged: (v) =>
                            setSheetState(() => attachCurrentCv = v ?? false),
                        title: Text(
                          'Đính kèm CV: ${currentCv?.originalFileName ?? "CV mặc định.pdf"}',
                          style: const TextStyle(
                            fontSize: 13,
                            fontWeight: FontWeight.w700,
                          ),
                        ),
                        subtitle: const Text(
                          'Hệ thống lưu bản chụp (snapshot) của CV này cùng đơn ứng tuyển.',
                          style: TextStyle(fontSize: 11.5),
                        ),
                      ),
                    )
                  else
                    Container(
                      padding: const EdgeInsets.all(12),
                      decoration: BoxDecoration(
                        color: AppColors.snow,
                        borderRadius: BorderRadius.circular(12),
                        border: Border.all(color: AppColors.rule),
                      ),
                      child: Row(
                        children: [
                          const Expanded(
                            child: Text(
                              'Chưa có CV PDF. Bạn vẫn có thể nộp đơn không kèm CV hoặc tải CV lên ngay.',
                              style: TextStyle(
                                fontSize: 12,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                          TextButton(
                            onPressed: () async {
                              await Navigator.push(
                                ctx,
                                MaterialPageRoute(
                                  builder: (_) =>
                                      const ProfileWorkspaceScreen(),
                                ),
                              );
                              if (!mounted) return;
                              await profileProvider.fetchProfile();
                              setSheetState(() {
                                currentCv = profileProvider.profile?.currentCv;
                                attachCurrentCv = currentCv != null;
                              });
                            },
                            child: const Text('Tải CV'),
                          ),
                        ],
                      ),
                    ),

                  if (job.candidateCriteria.isNotEmpty) ...[
                    const SizedBox(height: 12),
                    AiScreeningConsentTile(
                      value: aiConsent,
                      onChanged: (v) => setSheetState(() => aiConsent = v),
                      onOpenPrivacy: () => context
                          .read<AuthProvider>()
                          .launchExternalUrl(
                              '${ApiEndpoints.resolveWebOrigin(ApiClient().dio.options.baseUrl)}/info/privacy'),
                    ),
                  ],
                  const SizedBox(height: 14),

                  // Bước 3: Lời nhắn
                  Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      const Expanded(
                        child: Text(
                        '3. Lời nhắn gửi nhà tuyển dụng (tùy chọn)',
                        style: TextStyle(
                          fontSize: 14,
                          fontWeight: FontWeight.w800,
                          color: AppColors.navy,
                        ),
                        ),
                      ),
                      Text(
                        '${_coverLetterController.text.length}/1000',
                        style: const TextStyle(
                          fontSize: 11.5,
                          color: AppColors.textMuted,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 8),
                  TextField(
                    controller: _coverLetterController,
                    maxLength: 1000,
                    maxLines: 3,
                    onChanged: (_) => setSheetState(() {}),
                    decoration: const InputDecoration(
                      counterText: '',
                      hintText:
                          'Giới thiệu ngắn gọn kinh nghiệm, điểm mạnh và cam kết đúng giờ của bạn...',
                    ),
                  ),
                  const SizedBox(height: 16),

                  Row(
                    children: [
                      Expanded(
                        child: OutlinedButton(
                          onPressed:
                              submitting ? null : () => Navigator.pop(ctx),
                          child: const Text('Hủy'),
                        ),
                      ),
                      const SizedBox(width: 12),
                      Expanded(
                        flex: 2,
                        child: ElevatedButton.icon(
                          onPressed: canSubmit
                              ? () async {
                                  setSheetState(() => submitting = true);
                                  final appProvider =
                                      context.read<ApplicationProvider>();
                                  final pairs =
                                      context.read<ShiftPairProvider?>();
                                  final pending = pairs?.pendingFor(context
                                      .read<AuthProvider>()
                                      .currentUser
                                      ?.id);
                                  final appliedRef = isRecurring
                                      ? 'recurring:${modalRecurring?.id}'
                                      : 'slot:${modalShift?.id}';
                                  final success =
                                      await appProvider.applyForShift(
                                    jobId: widget.jobId,
                                    jobTimeSlotId: (!isProject && !isRecurring)
                                        ? modalShift!.id
                                        : null,
                                    jobRecurringShiftId: isRecurring
                                        ? modalRecurring!.id
                                        : null,
                                    coverLetter: _coverLetterController.text,
                                    attachCurrentCv: attachCurrentCv,
                                    aiScreeningConsent: aiConsent &&
                                        job.candidateCriteria.isNotEmpty,
                                  );

                                  if (!mounted) return;
                                  if (ctx.mounted) Navigator.pop(ctx);

                                  if (success) {
                                    _coverLetterController.clear();
                                    ScaffoldMessenger.of(context).showSnackBar(
                                      const SnackBar(
                                        content: Text(
                                            'Nộp đơn ứng tuyển thành công!'),
                                        backgroundColor: AppColors.success,
                                      ),
                                    );
                                    // Ghép sau khi đã báo nộp đơn xong: lỗi ghép không làm hỏng đơn.
                                    final createdId = appProvider.lastCreatedId;
                                    if (pairs != null &&
                                        pending != null &&
                                        !isProject &&
                                        createdId != null &&
                                        pending.secondJobId == widget.jobId &&
                                        pending.secondShiftRef == appliedRef) {
                                      await pairs.link(
                                          pending.withSecondary(createdId));
                                      if (!mounted) return;
                                    }
                                    await Future.wait([
                                      context
                                          .read<JobProvider>()
                                          .fetchJobDetail(widget.jobId),
                                      appProvider.fetchJobApplications(widget.jobId),
                                    ]);
                                  } else if (appProvider.errorMessage != null) {
                                    ScaffoldMessenger.of(context).showSnackBar(
                                      SnackBar(
                                        content:
                                            Text(appProvider.errorMessage!),
                                        backgroundColor: AppColors.error,
                                      ),
                                    );
                                  }
                                }
                              : null,
                          icon: submitting
                              ? const SizedBox(
                                  width: 16,
                                  height: 16,
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2,
                                    color: Colors.white,
                                  ),
                                )
                              : const Icon(Icons.send_rounded, size: 18),
                          label: Text(
                            submitting ? 'Đang gửi đơn...' : 'Gửi đơn ứng tuyển',
                          ),
                        ),
                      ),
                    ],
                  ),
                ],
              ),
            ),
          );
        },
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final jobProvider = context.watch<JobProvider>();
    final applications = context.watch<ApplicationProvider>();
    final isSeeker = context.watch<AuthProvider>().currentUser?.isJobSeeker ?? false;
    final history = applications.applicationsForJob(widget.jobId);
    final myApps = history ?? const <ApplicationSummaryDto>[];
    final job = jobProvider.selectedJobDetail;

    if (jobProvider.isLoadingDetail) {
      return Scaffold(
        appBar: AppBar(title: const Text('Chi tiết việc làm')),
        body: const Center(child: CircularProgressIndicator()),
      );
    }

    if (job == null || job.id != widget.jobId) {
      return Scaffold(
        appBar: AppBar(title: const Text('Chi tiết việc làm')),
        body: Center(
          child: Padding(
            padding: const EdgeInsets.all(24),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                const Icon(Icons.error_outline_rounded,
                    size: 44, color: AppColors.error),
                const SizedBox(height: 12),
                Text(
                  jobProvider.errorMessage ??
                      'Không thể tải thông tin công việc.',
                  textAlign: TextAlign.center,
                  style: const TextStyle(color: AppColors.textSecondary),
                ),
                const SizedBox(height: 14),
                ElevatedButton.icon(
                  onPressed: _loadInitialData,
                  icon: const Icon(Icons.refresh_rounded, size: 18),
                  label: const Text('Thử lại'),
                ),
              ],
            ),
          ),
        ),
      );
    }

    final salaryText = CurrencyFormatter.formatSalaryDisplay(
      salaryDisplay: job.salaryDisplay,
      salaryType: job.salaryType,
      salary: job.salary,
      salaryPerHour: job.salaryPerHour,
    );

    final isProject = job.jobType == 3;
    final isRecurring = job.jobType == 2;
    final showRoute = canShowJobRoute(context,
        isRemote: job.isRemote, jobType: job.jobType);
    final appliedMap = _appliedShiftMap(job, myApps);
    final allApplied = isProject
        ? _isProjectAlreadyApplied(job, myApps)
        : (isRecurring
            ? job.recurringShifts.isNotEmpty &&
                job.recurringShifts.every((r) => appliedMap.containsKey(r.id))
            : job.shifts.isNotEmpty &&
                job.shifts.every((s) => appliedMap.containsKey(s.id)));

    final hasAvailableSlot = isProject
        ? !allApplied && job.remainingVacancies > 0
        : (isRecurring
            ? job.recurringShifts.any(
                (r) => !appliedMap.containsKey(r.id) && r.availableVacancies > 0)
            : job.shifts.any(
                (s) => !appliedMap.containsKey(s.id) && s.remainingVacancies > 0));

    final shiftSummaryText = isProject
        ? 'Khoán theo dự án'
        : isRecurring
            ? '${job.recurringShifts.length} lịch cố định'
            : (job.shifts.isEmpty
                ? 'Chưa mở ca'
                : '${job.shifts.length} ca làm việc');

    final applyDeadlineIso =
        (job.expiredAtUtc != null && job.expiredAtUtc!.isNotEmpty)
            ? job.expiredAtUtc
            : job.deadline;
    final deadlineLabel =
        (applyDeadlineIso != null && applyDeadlineIso.isNotEmpty)
            ? DateFormatter.formatDate(applyDeadlineIso)
            : 'Đang mở';
    final daysRemaining = _computeDaysRemaining(applyDeadlineIso);

    final totalRemainingSlots = isProject
        ? job.remainingVacancies
        : isRecurring
            ? job.recurringShifts
                .fold<int>(0, (sum, r) => sum + r.availableVacancies)
            : job.shifts
                .fold<int>(0, (sum, s) => sum + s.remainingVacancies);
    final totalSlots = isProject
        ? job.vacancies
        : isRecurring
            ? job.recurringShifts.fold<int>(0, (sum, r) => sum + r.vacancies)
            : job.shifts.fold<int>(0, (sum, s) => sum + s.vacancies);
    final totalFilledSlots =
        (totalSlots - totalRemainingSlots).clamp(0, totalSlots);

    final similarJobs = _similarJobs.isNotEmpty
        ? _similarJobs.take(3).toList()
        : jobProvider.searchedJobs
            .where((j) => j.id != job.id)
            .take(3)
            .toList();

    return Scaffold(
      appBar: AppBar(
        title: const Text('Chi tiết công việc'),
        actions: [
          IconButton(
            tooltip: 'Chia sẻ tin tuyển dụng',
            icon: const Icon(Icons.share_outlined),
            onPressed: () => _shareJob(job, salaryText),
          ),
          if (!((context.watch<AuthProvider>().currentUser?.id ?? '')
                  .isNotEmpty &&
              context.watch<AuthProvider>().currentUser?.id.toLowerCase() ==
                  job.recruiter.id.toLowerCase()))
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
              if (!(auth.currentUser?.isJobSeeker ?? false)) {
                ScaffoldMessenger.of(context).showSnackBar(
                  const SnackBar(
                    content: Text('Chỉ tài khoản Sinh viên mới có thể lưu việc làm.'),
                    backgroundColor: AppColors.warning,
                  ),
                );
                return;
              }
              jobProvider.toggleSaveJob(job.id);
            },
          ),
        ],
      ),
      bottomNavigationBar: SafeArea(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 20),
              child: PendingPairBanner(jobId: job.id),
            ),
            Container(
          padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 12),
          decoration: const BoxDecoration(
            color: Colors.white,
            border: Border(top: BorderSide(color: AppColors.rule)),
          ),
          child: Center(
            heightFactor: 1.0,
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 960),
              child: Row(
                children: [
                  Flexible(
                    child: Column(
                      mainAxisSize: MainAxisSize.min,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Text(
                          'Mức lương',
                          style: TextStyle(
                              fontSize: 11.5, color: AppColors.textMuted),
                        ),
                        Text(
                          salaryText,
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: const TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.w800,
                            color: AppColors.primary,
                          ),
                        ),
                      ],
                    ),
                  ),
                  const SizedBox(width: 16),
                  Expanded(
                    child: isSeeker && history == null
                        ? ElevatedButton(
                            onPressed: applications.checkingJob(job.id)
                                ? null
                                : () => applications.fetchJobApplications(job.id),
                            child: Text(applications.checkingJob(job.id)
                                ? 'Đang kiểm tra đơn…'
                                : 'Tải lại đơn đã nộp'),
                          )
                        : ElevatedButton.icon(
                      onPressed: allApplied || !hasAvailableSlot
                          ? null
                          : () => _openApplySheet(job),
                      icon: Icon(
                        allApplied
                            ? Icons.check_circle_outline
                            : Icons.send_rounded,
                      ),
                      label: Text(
                        allApplied
                            ? 'Đã ứng tuyển'
                            : (!hasAvailableSlot
                                ? 'Hiện chưa có suất'
                                : 'Ứng tuyển ngay'),
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
          ],
        ),
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 960,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              // 1. Hero Info Card + 4 Overview Metrics (đồng bộ JobDetail.tsx)
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(18),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      if (job.coverImageUrl?.isNotEmpty == true) ...[
                        ClipRRect(
                          borderRadius: BorderRadius.circular(10),
                          child: CachedNetworkImage(
                            imageUrl: ApiClient.resolveMediaUrl(job.coverImageUrl!),
                            height: 180,
                            width: double.infinity,
                            fit: BoxFit.cover,
                            errorWidget: (context, url, error) => const SizedBox.shrink(),
                          ),
                        ),
                        const SizedBox(height: 14),
                      ],
                      Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          _CompanyLogoBox(
                            avatarUrl: job.recruiter.avatarUrl,
                            companyName: job.recruiter.companyName,
                          ),
                          const SizedBox(width: 12),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  job.title,
                                  style: const TextStyle(
                                    fontSize: 19,
                                    fontWeight: FontWeight.w800,
                                    color: AppColors.textPrimary,
                                    height: 1.25,
                                  ),
                                ),
                                const SizedBox(height: 4),
                                Row(
                                  children: [
                                    Flexible(
                                      child: Text(
                                        job.recruiter.companyName,
                                        maxLines: 1,
                                        overflow: TextOverflow.ellipsis,
                                        style: const TextStyle(
                                          fontSize: 14,
                                          fontWeight: FontWeight.w700,
                                          color: AppColors.textSecondary,
                                        ),
                                      ),
                                    ),
                                    if (job.recruiter.isVerified) ...[
                                      const SizedBox(width: 5),
                                      const Icon(Icons.verified_rounded,
                                          size: 16, color: AppColors.primary),
                                    ],
                                  ],
                                ),
                              ],
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 12),
                      Wrap(
                        spacing: 6,
                        runSpacing: 6,
                        children: [
                          if (job.recruiter.isVerified)
                            _TagBadge(
                              label: '✓ ${job.recruiter.verificationBadgeLabel ?? 'Đã xác minh'}',
                              bgColor: AppColors.mint,
                              textColor: AppColors.success,
                            ),
                          if (job.urgent)
                            _TagBadge(
                              label: '⚡ Tuyển gấp',
                              bgColor: AppColors.urgentLight,
                              textColor: AppColors.urgent,
                            ),
                          _TagBadge(
                            label: isProject
                                ? 'Dự án / Freelance'
                                : (isRecurring
                                    ? 'Part-time định kỳ'
                                    : 'Theo ca cụ thể'),
                            bgColor: AppColors.sky,
                            textColor: AppColors.primary,
                          ),
                          if (job.isRemote)
                            _TagBadge(
                              label: 'Online / Từ xa',
                              bgColor: AppColors.mint,
                              textColor: AppColors.success,
                            ),
                          _TagBadge(
                            label: job.categoryName,
                            bgColor: AppColors.mist,
                            textColor: AppColors.navy,
                          ),
                          _TagBadge(
                            label: totalSlots > 0 && totalRemainingSlots <= 0
                                ? 'Đã nhận đủ ($totalSlots/$totalSlots)'
                                : 'Đã nhận $totalFilledSlots/$totalSlots · Còn $totalRemainingSlots vị trí',
                            bgColor: totalRemainingSlots > 0
                                ? const Color(0xFFF0FDF4)
                                : AppColors.errorLight,
                            textColor: totalRemainingSlots > 0
                                ? const Color(0xFF16A34A)
                                : AppColors.error,
                          ),
                        ],
                      ),
                      const Divider(height: 24, color: AppColors.divider),
                      LayoutBuilder(
                        builder: (context, constraints) {
                          final wide = constraints.maxWidth >= 560;
                          final items = [
                            _OverviewTile(
                              icon: Icons.payments_outlined,
                              iconBg: const Color(0xFFECFDF5),
                              iconColor: const Color(0xFF059669),
                              label: 'Mức lương',
                              value: salaryText,
                              valueColor: const Color(0xFF059669),
                            ),
                            _OverviewTile(
                              icon: job.isRemote
                                  ? Icons.laptop_mac_rounded
                                  : Icons.location_on_outlined,
                              iconBg: job.isRemote
                                  ? AppColors.successLight
                                  : const Color(0xFFEFF6FF),
                              iconColor: job.isRemote
                                  ? AppColors.success
                                  : AppColors.primary,
                              label: job.isRemote ? 'Nơi làm việc' : 'Địa điểm',
                              value: job.isRemote
                                  ? 'Online / Từ xa'
                                  : (job.address.isNotEmpty
                                      ? job.address
                                      : 'Linh hoạt'),
                            ),
                            _OverviewTile(
                              icon: Icons.calendar_today_outlined,
                              iconBg: const Color(0xFFFFFBEB),
                              iconColor: const Color(0xFFD97706),
                              label: 'Hình thức / Ca làm',
                              value: shiftSummaryText,
                            ),
                            _OverviewTile(
                              icon: Icons.schedule_rounded,
                              iconBg: const Color(0xFFFFF1F2),
                              iconColor: const Color(0xFFE11D48),
                              label: 'Hạn ứng tuyển',
                              value: daysRemaining != null
                                  ? '$deadlineLabel ($daysRemaining)'
                                  : deadlineLabel,
                            ),
                          ];
                          if (wide) {
                            return Row(
                              children: items
                                  .map((tile) => Expanded(child: tile))
                                  .toList(),
                            );
                          }
                          return Column(
                            children: [
                              Row(
                                children: [
                                  Expanded(child: items[0]),
                                  const SizedBox(width: 10),
                                  Expanded(child: items[1]),
                                ],
                              ),
                              const SizedBox(height: 12),
                              Row(
                                children: [
                                  Expanded(child: items[2]),
                                  const SizedBox(width: 10),
                                  Expanded(child: items[3]),
                                ],
                              ),
                            ],
                          );
                        },
                      ),
                    ],
                  ),
                ),
              ),

              const SizedBox(height: 16),

              // 2. Mô tả, Yêu cầu, Kỹ năng & Tiêu chí NTD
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
                      ...job.description
                          .split(RegExp(r'\r?\n'))
                          .map((l) => l.trim())
                          .where((l) => l.isNotEmpty)
                          .map((line) => Padding(
                                padding: const EdgeInsets.only(bottom: 4),
                                child: Row(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    const Text('• ',
                                        style: TextStyle(
                                            fontWeight: FontWeight.w700,
                                            color: AppColors.primary)),
                                    Expanded(
                                      child: Text(
                                        line.replaceFirst(
                                            RegExp(r'^[-•*]\s*'), ''),
                                        style: const TextStyle(height: 1.5),
                                      ),
                                    ),
                                  ],
                                ),
                              )),
                      const Divider(height: 24),
                      const Text(
                        'Yêu cầu ứng viên',
                        style: TextStyle(
                            fontSize: 16, fontWeight: FontWeight.w800),
                      ),
                      const SizedBox(height: 8),
                      if (job.requirements != null &&
                          job.requirements!.trim().isNotEmpty)
                        ...job.requirements!
                            .split(RegExp(r'\r?\n'))
                            .map((l) => l.trim())
                            .where((l) => l.isNotEmpty)
                            .map((line) => Padding(
                                  padding: const EdgeInsets.only(bottom: 4),
                                  child: Row(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      const Text('• ',
                                          style: TextStyle(
                                              fontWeight: FontWeight.w700,
                                              color: AppColors.primary)),
                                      Expanded(
                                        child: Text(
                                          line.replaceFirst(
                                              RegExp(r'^[-•*]\s*'), ''),
                                          style: const TextStyle(height: 1.5),
                                        ),
                                      ),
                                    ],
                                  ),
                                ))
                      else
                        Container(
                          padding: const EdgeInsets.all(12),
                          decoration: BoxDecoration(
                            color: AppColors.snow,
                            borderRadius: BorderRadius.circular(12),
                            border: Border.all(color: AppColors.rule),
                          ),
                          child: const Text(
                            'Nhà tuyển dụng không đặt yêu cầu ràng buộc. Phù hợp cho mọi sinh viên đáp ứng được thời gian công việc.',
                            style: TextStyle(
                              fontSize: 12.5,
                              color: AppColors.textSecondary,
                            ),
                          ),
                        ),
                      if (job.requiredSkills.isNotEmpty) ...[
                        const Divider(height: 24),
                        const Text(
                          'Kỹ năng yêu cầu',
                          style: TextStyle(
                              fontSize: 15.5, fontWeight: FontWeight.w800),
                        ),
                        const SizedBox(height: 10),
                        Wrap(
                          spacing: 8,
                          runSpacing: 8,
                          children: job.requiredSkills.map((sk) {
                            final level = (sk.minimumLevel ?? '').isNotEmpty
                                ? ' (${sk.minimumLevel})'
                                : '';
                            return Chip(
                              backgroundColor: AppColors.sky,
                              label: Text(
                                '${sk.skillName}$level',
                                style: const TextStyle(
                                  fontSize: 12,
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.navy,
                                ),
                              ),
                            );
                          }).toList(),
                        ),
                      ],
                      if (job.candidateCriteria.isNotEmpty) ...[
                        const Divider(height: 24),
                        const Text(
                          'Tiêu chí tuyển dụng từ nhà tuyển dụng',
                          style: TextStyle(
                              fontSize: 15.5, fontWeight: FontWeight.w800),
                        ),
                        const SizedBox(height: 10),
                        ...job.candidateCriteria.map(
                          (c) => Container(
                            margin: const EdgeInsets.only(bottom: 8),
                            padding: const EdgeInsets.all(12),
                            decoration: BoxDecoration(
                              color: AppColors.snow,
                              borderRadius: BorderRadius.circular(14),
                              border: Border.all(color: AppColors.rule),
                            ),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Row(
                                  children: [
                                    Expanded(
                                      child: Text(
                                        '✓ ${c.criterionName}',
                                        style: const TextStyle(
                                          fontWeight: FontWeight.w700,
                                          fontSize: 13.5,
                                          color: AppColors.navy,
                                        ),
                                      ),
                                    ),
                                    Container(
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 8, vertical: 3),
                                      decoration: BoxDecoration(
                                        color: c.isRequired
                                            ? const Color(0xFFFFF1F2)
                                            : AppColors.sky,
                                        borderRadius: BorderRadius.circular(12),
                                      ),
                                      child: Text(
                                        c.isRequired ? 'Bắt buộc' : 'Ưu tiên',
                                        style: TextStyle(
                                          fontSize: 11,
                                          fontWeight: FontWeight.w700,
                                          color: c.isRequired
                                              ? const Color(0xFFE11D48)
                                              : AppColors.primary,
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                                const SizedBox(height: 4),
                                Text(
                                  'Yêu cầu cụ thể: ${c.criterionValue}',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ),
                      ],
                    ],
                  ),
                ),
              ),

              const SizedBox(height: 16),

              // 3. Ca làm việc / Lịch định kỳ / Chỉ tiêu dự án (đồng bộ 1 mẫu Card chung)
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        children: [
                          Icon(
                            isProject
                                ? Icons.assignment_outlined
                                : (isRecurring
                                    ? Icons.repeat_rounded
                                    : Icons.calendar_month_outlined),
                            color: AppColors.primary,
                            size: 20,
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: Text(
                              isProject
                                  ? 'Chỉ tiêu & Bàn giao dự án'
                                  : (isRecurring
                                      ? 'Lịch làm việc định kỳ'
                                      : 'Danh sách ca làm việc'),
                              style: const TextStyle(
                                fontSize: 16,
                                fontWeight: FontWeight.w800,
                                color: AppColors.navy,
                              ),
                            ),
                          ),
                          const SizedBox(width: 8),
                          _TagBadge(
                            label: isProject
                                ? _formatAcceptedBadge(
                                    vacancies: job.vacancies,
                                    remainingVacancies: job.remainingVacancies,
                                  )
                                : (isRecurring
                                    ? '${job.recurringShifts.length} lịch · ${_formatAcceptedBadge(vacancies: totalSlots, remainingVacancies: totalRemainingSlots)}'
                                    : '${job.shifts.length} ca · ${_formatAcceptedBadge(vacancies: totalSlots, remainingVacancies: totalRemainingSlots)}'),
                            bgColor: AppColors.sky,
                            textColor: AppColors.primary,
                          ),
                        ],
                      ),
                      const SizedBox(height: 12),
                      if (isProject)
                        _WorkSlotItemBox(
                          title: 'Bàn giao sản phẩm theo dự án',
                          subtitle:
                              'Hạn hoàn thành: ${DateFormatter.formatDate(job.deadline)} • ${_formatSlotProgress(vacancies: job.vacancies, remainingVacancies: job.remainingVacancies)}',
                          isSelected: false,
                          statusBadge: allApplied
                              ? const _AppliedPill()
                              : null,
                          isFull: job.remainingVacancies <= 0,
                          onApply: () => _openApplySheet(job),
                        )
                      else if (isRecurring) ...[
                        if (job.recurringShifts.isEmpty)
                          const Text(
                            'Hiện chưa có lịch làm định kỳ nào.',
                            style: TextStyle(color: AppColors.textSecondary),
                          )
                        else
                          ...job.recurringShifts.map((rs) {
                            final existing = appliedMap[rs.id];
                            final isFull = rs.availableVacancies <= 0;
                            final selected = _selectedRecurring?.id == rs.id;
                            return _WorkSlotItemBox(
                              title:
                                  '${rs.shiftName} · ${_formatDaysOfWeek(rs.daysOfWeek)}',
                              subtitle:
                                  '${DateFormatter.formatShiftDuration(rs.startTime, rs.endTime)} • ${DateFormatter.formatDate(rs.startDate)} - ${DateFormatter.formatDate(rs.endDate)} • ${_formatSlotProgress(vacancies: rs.vacancies, remainingVacancies: rs.availableVacancies)}',
                              isSelected: selected,
                              statusBadge: existing != null
                                  ? StatusBadge(status: existing.status)
                                  : null,
                              isFull: isFull,
                              onTap: existing != null || isFull
                                  ? null
                                  : () =>
                                      setState(() => _selectedRecurring = rs),
                              onApply: () {
                                setState(() => _selectedRecurring = rs);
                                _openApplySheet(job, preselectedRecurring: rs);
                              },
                              routeKey: Key('job-detail-shift-journey-${rs.id}'),
                              onCheckRoute: showRoute
                                  ? _shiftRoute(
                                      job.id,
                                      shiftRef: 'recurring:${rs.id}',
                                      isFull: isFull,
                                      existing: existing,
                                      startTime: rs.startTime,
                                      endTime: rs.endTime,
                                      recurring: true,
                                      startDate: rs.startDate,
                                      endDate: rs.endDate,
                                      daysOfWeek: rs.daysOfWeek,
                                    )
                                  : null,
                            );
                          }),
                      ] else ...[
                        if (job.shifts.isEmpty)
                          const Text(
                            'Hiện chưa có ca làm mở.',
                            style: TextStyle(color: AppColors.textSecondary),
                          )
                        else
                          ...job.shifts.map((s) {
                            final existing = appliedMap[s.id];
                            final isFull = s.remainingVacancies <= 0;
                            final selected = _selectedShift?.id == s.id;
                            return _WorkSlotItemBox(
                              title: DateFormatter.formatDate(s.workDate),
                              subtitle:
                                  '${DateFormatter.formatShiftDuration(s.startTime, s.endTime)} • ${_formatSlotProgress(vacancies: s.vacancies, remainingVacancies: s.remainingVacancies)}',
                              isSelected: selected,
                              statusBadge: existing != null
                                  ? StatusBadge(status: existing.status)
                                  : null,
                              isFull: isFull,
                              onTap: existing != null || isFull
                                  ? null
                                  : () => setState(() => _selectedShift = s),
                              onApply: () {
                                setState(() => _selectedShift = s);
                                _openApplySheet(job, preselectedShift: s);
                              },
                              routeKey: Key('job-detail-shift-journey-${s.id}'),
                              onCheckRoute: showRoute
                                  ? _shiftRoute(
                                      job.id,
                                      shiftRef: 'slot:${s.id}',
                                      isFull: isFull,
                                      existing: existing,
                                      startTime: s.startTime,
                                      endTime: s.endTime,
                                      workDate: s.workDate,
                                    )
                                  : null,
                            );
                          }),
                      ],
                    ],
                  ),
                ),
              ),

              const SizedBox(height: 16),

              // 4. Địa điểm làm việc & Bản đồ (đồng bộ JobLocationMap trên Web)
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        job.isRemote
                            ? 'Địa chỉ đơn vị tuyển dụng'
                            : 'Địa điểm làm việc',
                        style: const TextStyle(
                          fontSize: 16,
                          fontWeight: FontWeight.w800,
                          color: AppColors.navy,
                        ),
                      ),
                      if (job.isRemote) ...[
                        const SizedBox(height: 6),
                        Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 10, vertical: 5),
                          decoration: BoxDecoration(
                            color: AppColors.successLight,
                            borderRadius: BorderRadius.circular(8),
                          ),
                          child: const Text(
                            'Làm việc Online / Từ xa — Không yêu cầu đến văn phòng',
                            style: TextStyle(
                              fontSize: 11.5,
                              fontWeight: FontWeight.w700,
                              color: AppColors.success,
                            ),
                          ),
                        ),
                      ],
                      const SizedBox(height: 4),
                      Text(
                        job.address.isNotEmpty
                            ? job.address
                            : 'Chưa cập nhật địa chỉ cụ thể',
                        style: const TextStyle(
                          fontSize: 13,
                          color: AppColors.textSecondary,
                        ),
                      ),
                      const SizedBox(height: 12),
                      if (job.isRemote &&
                          (job.latitude == 0.0 || job.longitude == 0.0))
                        Container(
                          padding: const EdgeInsets.all(14),
                          decoration: BoxDecoration(
                            color: AppColors.mint,
                            borderRadius: BorderRadius.circular(14),
                          ),
                          child: const Row(
                            children: [
                              Icon(Icons.laptop_mac_rounded,
                                  color: AppColors.success),
                              SizedBox(width: 10),
                              Expanded(
                                child: Text(
                                  'Công việc Online / Từ xa — bạn có thể làm việc linh hoạt tại nhà mà không cần di chuyển.',
                                  style: TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w600,
                                    color: AppColors.navy,
                                  ),
                                ),
                              ),
                            ],
                          ),
                        )
                      else
                        JobLocationMap(
                          latitude: job.latitude,
                          longitude: job.longitude,
                          address: job.address,
                          companyName: job.recruiter.companyName,
                        ),
                      if (canShowJobRoute(context,
                          isRemote: job.isRemote, jobType: job.jobType)) ...[
                        const SizedBox(height: 12),
                        SizedBox(
                          width: double.infinity,
                          child: ElevatedButton.icon(
                            key: const Key('job-detail-route'),
                            onPressed: () => openJobRoute(context, job.id),
                            icon: const Icon(Icons.alt_route_rounded, size: 18),
                            label: const Text('Xem đường đi'),
                          ),
                        ),
                      ],
                    ],
                  ),
                ),
              ),

              const SizedBox(height: 16),

              // 5. Lưu ý an toàn khi ứng tuyển (đồng bộ Web)
              Container(
                padding: const EdgeInsets.all(16),
                decoration: BoxDecoration(
                  color: const Color(0xFFFFFBEB),
                  borderRadius: BorderRadius.circular(18),
                  border: Border.all(color: const Color(0xFFFDE68A)),
                ),
                child: const Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      children: [
                        Icon(Icons.warning_amber_rounded,
                            size: 18, color: Color(0xFFB45309)),
                        SizedBox(width: 6),
                        Expanded(
                          child: Text(
                            'Lưu ý an toàn khi ứng tuyển',
                            style: TextStyle(
                              fontSize: 13.5,
                              fontWeight: FontWeight.w800,
                              color: Color(0xFF78350F),
                            ),
                          ),
                        ),
                      ],
                    ),
                    SizedBox(height: 6),
                    Text(
                      'Tuyệt đối KHÔNG nộp bất kỳ khoản phí nào (đặt cọc, giữ chỗ, mua đồng phục, phí đào tạo...). Nếu phát hiện tin đăng có dấu hiệu bất thường, vui lòng nhấn biểu tượng Cờ ở góc trên để báo cáo cho CampusJob.',
                      style: TextStyle(
                        fontSize: 12.5,
                        color: Color(0xFF92400E),
                        height: 1.45,
                      ),
                    ),
                  ],
                ),
              ),

              // 6. Việc làm tương tự
              if (similarJobs.isNotEmpty) ...[
                const SizedBox(height: 20),
                const Text(
                  'Việc làm tương tự',
                  style: TextStyle(
                    fontSize: 16.5,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
                const SizedBox(height: 10),
                ...similarJobs.map(
                  (sim) => JobCard(
                    job: sim,
                    onTap: () => Navigator.pushReplacement(
                      context,
                      MaterialPageRoute(
                        builder: (_) => JobDetailScreen(jobId: sim.id),
                      ),
                    ),
                    onToggleSave: () {
                      final auth = context.read<AuthProvider>();
                      if (!auth.isAuthenticated) {
                        showGuestAuthPrompt(context,
                            actionLabel: 'lưu công việc này');
                        return;
                      }
                      jobProvider.toggleSaveJob(sim.id);
                    },
                  ),
                ),
              ],

              const SizedBox(height: 20),
            ],
          ),
        ),
      ),
    );
  }
}

class _CompanyLogoBox extends StatelessWidget {
  final String? avatarUrl;
  final String companyName;

  const _CompanyLogoBox({
    required this.avatarUrl,
    required this.companyName,
  });

  @override
  Widget build(BuildContext context) {
    final initials = companyName.trim().isNotEmpty
        ? companyName.trim()[0].toUpperCase()
        : 'C';
    return ClipRRect(
      borderRadius: BorderRadius.circular(14),
      child: avatarUrl != null && avatarUrl!.isNotEmpty
          ? CachedNetworkImage(
              imageUrl: avatarUrl!,
              width: 56,
              height: 56,
              fit: BoxFit.cover,
              errorWidget: (_, _, _) => _fallback(initials),
            )
          : _fallback(initials),
    );
  }

  Widget _fallback(String initials) {
    return Container(
      width: 56,
      height: 56,
      decoration: BoxDecoration(
        gradient: const LinearGradient(
          colors: [AppColors.primary, AppColors.navy],
          begin: Alignment.topLeft,
          end: Alignment.bottomRight,
        ),
        borderRadius: BorderRadius.circular(14),
      ),
      child: Center(
        child: Text(
          initials,
          style: const TextStyle(
            fontSize: 22,
            fontWeight: FontWeight.w800,
            color: Colors.white,
          ),
        ),
      ),
    );
  }
}

class _TagBadge extends StatelessWidget {
  final String label;
  final Color bgColor;
  final Color textColor;

  const _TagBadge({
    required this.label,
    required this.bgColor,
    required this.textColor,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 4),
      decoration: BoxDecoration(
        color: bgColor,
        borderRadius: BorderRadius.circular(16),
      ),
      child: Text(
        label,
        style: TextStyle(
          fontSize: 11,
          fontWeight: FontWeight.w700,
          color: textColor,
        ),
      ),
    );
  }
}

class _OverviewTile extends StatelessWidget {
  final IconData icon;
  final Color iconBg;
  final Color iconColor;
  final String label;
  final String value;
  final Color? valueColor;

  const _OverviewTile({
    required this.icon,
    required this.iconBg,
    required this.iconColor,
    required this.label,
    required this.value,
    this.valueColor,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Container(
          width: 36,
          height: 36,
          decoration: BoxDecoration(
            color: iconBg,
            borderRadius: BorderRadius.circular(10),
          ),
          child: Icon(icon, color: iconColor, size: 18),
        ),
        const SizedBox(width: 8),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                label,
                style: const TextStyle(
                  fontSize: 11,
                  color: AppColors.textMuted,
                  fontWeight: FontWeight.w500,
                ),
              ),
              const SizedBox(height: 1),
              Text(
                value,
                maxLines: 2,
                overflow: TextOverflow.ellipsis,
                style: TextStyle(
                  fontSize: 12.5,
                  fontWeight: FontWeight.w800,
                  color: valueColor ?? AppColors.navy,
                ),
              ),
            ],
          ),
        ),
      ],
    );
  }
}

class _WorkSlotItemBox extends StatelessWidget {
  final String title;
  final String subtitle;
  final bool isSelected;
  final Widget? statusBadge;
  final bool isFull;
  final VoidCallback? onTap;
  final VoidCallback onApply;
  final Key? routeKey;
  final VoidCallback? onCheckRoute;

  const _WorkSlotItemBox({
    required this.title,
    required this.subtitle,
    required this.isSelected,
    this.statusBadge,
    required this.isFull,
    this.onTap,
    required this.onApply,
    this.routeKey,
    this.onCheckRoute,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      margin: const EdgeInsets.only(bottom: 10),
      decoration: BoxDecoration(
        color: isSelected ? AppColors.sky : AppColors.snow,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(
          color: isSelected ? AppColors.primary : AppColors.rule,
          width: isSelected ? 1.8 : 1,
        ),
      ),
      child: InkWell(
        borderRadius: BorderRadius.circular(14),
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(12),
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      title,
                      style: const TextStyle(
                        fontWeight: FontWeight.w800,
                        fontSize: 13.5,
                        color: AppColors.navy,
                      ),
                    ),
                    const SizedBox(height: 3),
                    Text(
                      subtitle,
                      style: const TextStyle(
                        fontSize: 12,
                        color: AppColors.textSecondary,
                        height: 1.35,
                      ),
                    ),
                    if (onCheckRoute != null)
                      TextButton.icon(
                        key: routeKey,
                        style: TextButton.styleFrom(
                          padding: EdgeInsets.zero,
                          visualDensity: VisualDensity.compact,
                        ),
                        onPressed: onCheckRoute,
                        icon: const Icon(Icons.schedule_rounded, size: 16),
                        label: const Text('Đi có kịp không?'),
                      ),
                  ],
                ),
              ),
              const SizedBox(width: 10),
              if (statusBadge != null)
                statusBadge!
              else if (isFull)
                const Text(
                  'Hết suất',
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                    color: AppColors.error,
                  ),
                )
              else
                OutlinedButton(
                  style: OutlinedButton.styleFrom(
                    padding: const EdgeInsets.symmetric(
                        horizontal: 12, vertical: 8),
                    visualDensity: VisualDensity.compact,
                  ),
                  onPressed: onApply,
                  child: const Text('Ứng tuyển'),
                ),
            ],
          ),
        ),
      ),
    );
  }
}

class _AppliedPill extends StatelessWidget {
  const _AppliedPill();

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
      decoration: BoxDecoration(
        color: AppColors.mint,
        borderRadius: BorderRadius.circular(16),
      ),
      child: const Text(
        'Đã nộp',
        style: TextStyle(
          fontSize: 11.5,
          fontWeight: FontWeight.w700,
          color: AppColors.success,
        ),
      ),
    );
  }
}
