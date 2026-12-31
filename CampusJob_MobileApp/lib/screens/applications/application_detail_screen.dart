import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../core/utils/external_url_opener.dart';
import '../../core/utils/weekly_commitment.dart';
import '../../models/application_model.dart';
import '../../models/shift_pair_models.dart';
import '../../providers/application_provider.dart';
import '../../providers/shift_pair_provider.dart';
import '../../core/utils/upcoming_work_date.dart';
import '../map/job_map_explorer_screen.dart';
import '../map/open_job_route.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/recruiter_contact_actions.dart';
import '../../widgets/report_dialog.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/status_badge.dart';
import 'offer_impact_item.dart';
import 'offer_notice.dart';
import 'pair_offer_notice.dart';

class ApplicationDetailScreen extends StatefulWidget {
  final int applicationId;

  const ApplicationDetailScreen({super.key, required this.applicationId});

  @override
  State<ApplicationDetailScreen> createState() =>
      _ApplicationDetailScreenState();
}

class _ApplicationDetailScreenState extends State<ApplicationDetailScreen> {
  bool _initialLoad = true;
  late final AppLifecycleListener _lifecycle;
  OfferPairContextDto? _pairContext;
  int _pairRequest = 0;

  @override
  void initState() {
    super.initState();
    _lifecycle = AppLifecycleListener(onResume: () {
      final provider = context.read<ApplicationProvider>();
      if (provider.selectedApplication?.id == widget.applicationId &&
          !provider.isSubmitting && !provider.isLoadingApplicationDetail) {
        _refreshStatus();
      }
    });
    _scheduleLoad();
  }

  Future<void> _refreshStatus() async {
    final provider = context.read<ApplicationProvider>();
    await Future.wait([
      _loadDetail(),
      provider.refreshApplications(),
      provider.fetchMyOffers(),
    ]);
  }

  void _scheduleLoad() {
    _initialLoad = true;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted && _initialLoad) _loadDetail();
    });
  }

  Future<void> _loadDetail() async {
    _initialLoad = false;
    final provider = context.read<ApplicationProvider>();
    final id = widget.applicationId;
    _loadPair(id);
    await provider.fetchApplicationDetail(id);
    if (!mounted || id != widget.applicationId) return;
    final detail = provider.selectedApplication;
    if (detail != null && detail.id == id && detail.status == 'OFFERED') {
      await provider.fetchOfferDetail(id);
    }
  }

  /// Cặp ca tải song song với chi tiết đơn. Lỗi thì coi như không có cặp.
  Future<void> _loadPair(int id) async {
    final pairs = context.read<ShiftPairProvider?>();
    if (pairs == null) return;
    final request = ++_pairRequest;
    if (_pairContext != null && _pairContext!.applicationId != id) {
      setState(() => _pairContext = null);
    }
    OfferPairContextDto? result;
    try {
      result = await pairs.api.getPairContext(id);
    } catch (_) {}
    if (!mounted || request != _pairRequest) return;
    setState(() => _pairContext = result?.applicationId == id ? result : null);
  }

  /// Mở bản đồ với đúng ca của đơn này để tính lại hành trình.
  void _openJourney(int jobId, {int? slotId, int? recurringId}) {
    Navigator.push(
      context,
      MaterialPageRoute(
        builder: (_) => JobMapExplorerScreen(
          initialJourneyJobId: jobId,
          initialShiftRef: recurringId != null && recurringId > 0
              ? 'recurring:$recurringId'
              : slotId != null && slotId > 0
                  ? 'slot:$slotId'
                  : null,
        ),
      ),
    );
  }

  /// Mở đường của ca đã ứng tuyển; null khi đơn hết hiệu lực hoặc ca đã qua.
  void Function(bool second)? _journeyOpener(ApplicationDetailDto app) {
    final status = app.status.toUpperCase();
    if (!const {'PENDING', 'OFFERED', 'CONFIRMED'}.contains(status) ||
        app.isRemote ||
        app.jobType == 3) {
      return null;
    }
    final recurring = app.jobType == 2;
    final workDate = upcomingWorkDate(
      startTime: app.startTime,
      workDate: app.workDate,
      recurring: recurring,
      startDate: app.recurringStartDate,
      endDate: app.recurringEndDate,
      daysOfWeek: app.recurringDaysOfWeek,
    );
    final shiftId = recurring ? app.jobRecurringShiftId : app.jobTimeSlotId;
    if (workDate == null || shiftId == null || shiftId <= 0) return null;
    return (second) => openJobRoute(
          context,
          app.jobId,
          shiftRef: '${recurring ? 'recurring' : 'slot'}:$shiftId',
          workDate: workDate,
          startTime: app.startTime,
          endTime: app.endTime.isEmpty ? null : app.endTime,
          second: second,
        );
  }

  /// Đủ ngày ca thì vẽ thẳng; thiếu thì mở đường của ca đó.
  void _openShiftJourney(ApplicationDetailDto app, {required bool second}) {
    final open = _journeyOpener(app);
    if (open != null) return open(second);
    _openJourney(
      app.jobId,
      slotId: app.jobTimeSlotId,
      recurringId: app.jobRecurringShiftId,
    );
  }

  /// Đơn còn hiệu lực của ca sắp tới thì xem được đường và tìm thêm ca 2 cùng ngày.
  List<Widget> _journeyActions(ApplicationDetailDto app) {
    final open = _journeyOpener(app);
    if (open == null) return const [];
    return [
      Row(
        children: [
          Expanded(
            child: OutlinedButton(
              key: const Key('application-route'),
              onPressed: () => open(false),
              child: const Text('Xem đường đi'),
            ),
          ),
          const SizedBox(width: 8),
          Expanded(
            child: OutlinedButton(
              key: const Key('application-second'),
              onPressed: () => open(true),
              child: const Text('Tìm ca 2 cùng ngày', textAlign: TextAlign.center),
            ),
          ),
        ],
      ),
      const SizedBox(height: 10),
    ];
  }

  /// Nhắc rõ cam kết của việc hằng tuần trước khi xác nhận lời mời.
  String? _commitmentText(OfferDetailDto offer) =>
      offer.status == 'OFFERED' && offer.jobRecurringShiftId != null
          ? offerCommitmentText(
              daysOfWeek: offer.recurringDaysOfWeek,
              endDate: offer.recurringEndDate,
              startTime: offer.startTime,
              endTime: offer.endTime,
            )
          : null;

  Widget _pairNotice(ApplicationDetailDto app, OfferDetailDto? offer) {
    final pairContext = _pairContext;
    if (pairContext == null || pairContext.applicationId != app.id) {
      return const SizedBox.shrink();
    }
    final current = offer?.applicationId == app.id ? offer : null;
    final provider = context.read<ApplicationProvider>();
    return PairOfferNotice(
      key: ValueKey('pair-notice-${app.id}'),
      pairContext: pairContext,
      status: (current?.status ?? app.status).toUpperCase(),
      canConfirm: current != null && _allowed(current, true),
      canDecline: current != null && _allowed(current, false),
      busy: provider.isSubmitting || provider.isLoadingOfferDetail,
      onConfirm: () => _respondOffer(true, current),
      onDecline: () => _respondOffer(false, current),
      onClose: () => Navigator.maybePop(context),
      onFindAnotherSecondShift: () => _openShiftJourney(app, second: true),
      onReplan: () => _openShiftJourney(app, second: false),
      onSetReminder: (enabled) =>
          context.read<ShiftPairProvider>().api.setReminder(app.id, enabled),
    );
  }

  @override
  void didUpdateWidget(covariant ApplicationDetailScreen oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (widget.applicationId != oldWidget.applicationId) _scheduleLoad();
  }

  @override
  void dispose() {
    _lifecycle.dispose();
    super.dispose();
  }

  bool _allowed(OfferDetailDto offer, bool accept) => accept
      ? offer.canAcceptNow && offer.blockingConfirmedApplications.isEmpty &&
          offer.impactVersion.trim().isNotEmpty
      : offer.canDeclineNow;

  Future<void> _respondOffer(bool accept, OfferDetailDto? offerDetail) async {
    if (offerDetail == null || !_allowed(offerDetail, accept)) return;
    final provider = context.read<ApplicationProvider>();
    final affected = offerDetail.affectedApplications;
    final needsConsent = accept && affected.isNotEmpty;
    final version = offerDetail.impactVersion;
    var agreed = false;
    final approved = await showDialog<bool>(
      context: context,
      builder: (ctx) => ListenableBuilder(
        listenable: provider,
        builder: (_, _) {
          final latest = provider.selectedOfferDetail;
          if (latest == null || latest.applicationId != widget.applicationId ||
              !_allowed(latest, accept) || (accept && latest.impactVersion != version)) {
            return AlertDialog(
              title: const Text('Lời mời đã thay đổi'),
              content: Text(latest?.applicationId == widget.applicationId
                  ? offerNotice(latest!) ?? 'Vui lòng kiểm tra lại thông tin trước khi phản hồi.'
                  : 'Vui lòng kiểm tra lại thông tin trước khi phản hồi.'),
              actions: [TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Xem lại'))],
            );
          }
          return StatefulBuilder(
            builder: (ctx, update) => AlertDialog(
              scrollable: true,
              title: Text(accept ? 'Đồng ý nhận việc?' : 'Từ chối lời mời?'),
              content: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                mainAxisSize: MainAxisSize.min,
                children: [
                  if (needsConsent) ...[
                    Text('Nếu nhận việc, hệ thống sẽ tự động rút hoặc hủy ${affected.length} đơn trùng lịch sau đây.'),
                    for (final item in affected) OfferImpactItem(item),
                    CheckboxListTile(
                      contentPadding: EdgeInsets.zero,
                      controlAffinity: ListTileControlAffinity.leading,
                      value: agreed,
                      onChanged: (value) => update(() => agreed = value == true),
                      title: const Text('Tôi đồng ý rút hoặc hủy các đơn trùng lịch nêu trên.'),
                    ),
                  ] else
                    Text(accept
                        ? 'Bạn xác nhận sẽ tham gia làm việc? Hệ thống sẽ chốt lịch tự động.'
                        : 'Bạn có chắc chắn muốn từ chối lời mời này không?'),
                  if (accept && _commitmentText(latest) != null)
                    Padding(
                      padding: const EdgeInsets.only(top: 10),
                      child: Text(
                        _commitmentText(latest)!,
                        key: const Key('weekly-offer-commitment-dialog'),
                        style: const TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ),
                  if (!accept &&
                      (_pairContext?.pairs.any((item) => !item.isPrimary) ??
                          false))
                    const Padding(
                      padding: EdgeInsets.only(top: 10),
                      child: Text(
                        'Bạn sẽ không ứng tuyển lại được đúng ca này. Đơn ca 1 không bị ảnh hưởng.',
                        style: TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ),
                ],
              ),
              actions: [
                TextButton(
                  onPressed: () => Navigator.pop(ctx, false),
                  child: const Text('Xem lại'),
                ),
                ElevatedButton(
                  onPressed: needsConsent && !agreed
                      ? null
                      : () => Navigator.pop(ctx, true),
                  child: Text(accept ? 'Đồng ý' : 'Từ chối'),
                ),
              ],
            ),
          );
        },
      ),
    );
    if (!mounted || approved != true || provider.isSubmitting) return;
    final current = provider.selectedOfferDetail;
    if (current == null || current.applicationId != widget.applicationId) return;
    if (!_allowed(current, accept)) {
      await provider.fetchOfferDetail(widget.applicationId);
      return;
    }
    // Consent applies exclusively to the impact version the user just read.
    final changed = accept && current.impactVersion != version;
    final success = !changed && await provider.respondToOffer(
      applicationId: widget.applicationId,
      accept: accept,
      impactVersionOverride: version,
    );
    if (!mounted) return;
    // Trả lời xong thì tình huống của cặp ca đã đổi: bỏ câu cũ rồi đọc lại.
    setState(() => _pairContext = null);
    _loadPair(widget.applicationId);
    String message;
    if (success) {
      message = accept ? 'Đã nhận việc thành công!' : 'Đã từ chối lời mời.';
    } else if (changed || (accept && provider.lastErrorCode == 3030)) {
      final refreshed = await provider.fetchOfferDetail(widget.applicationId);
      if (!mounted) return;
      message = refreshed == null
          ? 'Chưa tải được danh sách mới. Vui lòng mở lại chi tiết đơn.'
          : 'Danh sách trùng lịch đã thay đổi. Vui lòng xem lại trước khi xác nhận.';
    } else {
      message = provider.errorMessage ?? 'Chưa thể phản hồi lời mời.';
      if (provider.lastErrorCode == 3035 || provider.lastErrorCode == 3029) {
        await _refreshStatus();
        if (!mounted) return;
      }
    }
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(message),
        backgroundColor: success
            ? (accept ? AppColors.success : AppColors.warning)
            : AppColors.error,
      ),
    );
  }

  void _confirmWithdraw() {
    final provider = context.read<ApplicationProvider>();
    final original = provider.selectedApplication;
    if (original == null || original.id != widget.applicationId ||
        original.status != 'PENDING') {
      return;
    }
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('Rút đơn ứng tuyển?'),
        content: const Text(
          'Sau khi rút đơn, nhà tuyển dụng sẽ không thấy hồ sơ ứng tuyển này nữa.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx),
            child: const Text('Hủy'),
          ),
          ElevatedButton(
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.error),
            onPressed: () async {
              Navigator.pop(ctx);
              if (!mounted || provider.isSubmitting ||
                  !identical(original, provider.selectedApplication) ||
                  original.id != widget.applicationId) {
                return;
              }
              final ok = await provider.withdrawApplication(widget.applicationId);
              if (!mounted) return;
              ScaffoldMessenger.of(context).showSnackBar(
                SnackBar(
                  content: Text(
                    ok
                        ? 'Đã rút đơn ứng tuyển thành công.'
                        : (context.read<ApplicationProvider>().errorMessage ??
                            'Không thể rút đơn.'),
                  ),
                  backgroundColor: ok ? AppColors.success : AppColors.error,
                ),
              );
            },
            child: const Text('Rút đơn'),
          ),
        ],
      ),
    );
  }

  Future<void> _openCvSnapshot(bool download) async {
    final provider = context.read<ApplicationProvider>();
    final url = await provider.fetchApplicationCvAccessUrl(
      widget.applicationId,
      download: download,
    );
    if (!mounted) return;
    if (url == null || url.isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            provider.errorMessage ?? 'Không thể mở CV đã đính kèm.',
          ),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }
    await ExternalUrlOpener.open(url);
  }

  @override
  Widget build(BuildContext context) {
    final appProvider = context.watch<ApplicationProvider>();
    final app = appProvider.selectedApplication;

    if (_initialLoad || appProvider.isLoadingApplicationDetail) {
      return Scaffold(
        appBar: AppBar(title: const Text('Chi tiết đơn ứng tuyển')),
        body: const Center(child: CircularProgressIndicator()),
      );
    }
    if (app == null || app.id != widget.applicationId) {
      return Scaffold(
        appBar: AppBar(title: const Text('Chi tiết đơn ứng tuyển')),
        body: Center(child: SingleChildScrollView(child: EmptyState(
          icon: Icons.assignment_late_outlined,
          title: 'Chưa tải được đơn ứng tuyển',
          description: appProvider.applicationDetailError ??
              'Vui lòng tải lại để xem đúng đơn đã chọn.',
          buttonText: 'Thử lại',
          onButtonPressed: _loadDetail,
        ))),
      );
    }

    final isProject = app.jobType == 3;
    final isRecurring = app.jobType == 2;
    final selected = appProvider.selectedOfferDetail;
    final offerDetail = selected?.applicationId == widget.applicationId
        ? selected
        : null;
    final hasBlockingConflict =
        (offerDetail?.blockingConfirmedApplications.isNotEmpty ?? false);
    final canConfirmOffer = offerDetail != null &&
        !appProvider.isLoadingOfferDetail && _allowed(offerDetail, true);
    final notice = offerDetail == null ? null : offerNotice(offerDetail);

    return Scaffold(
      appBar: AppBar(
        title: const Text('Chi tiết đơn ứng tuyển'),
        actions: [
          IconButton(
            tooltip: 'Báo cáo tin tuyển dụng',
            icon: const Icon(Icons.flag_outlined),
            onPressed: () => showReportDialog(
              context,
              targetType: 'JOB',
              targetId: '${app.jobId}',
              targetLabel: app.jobTitle,
            ),
          ),
        ],
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 880,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              // Thông tin chính
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(18),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          Expanded(
                            child: Text(
                              app.jobTitle,
                              style: const TextStyle(
                                fontSize: 18,
                                fontWeight: FontWeight.w800,
                                color: AppColors.navy,
                              ),
                            ),
                          ),
                          const SizedBox(width: 8),
                          StatusBadge(
                            status: app.status,
                            jobType: app.jobType,
                          ),
                        ],
                      ),
                      const SizedBox(height: 6),
                      Text(
                        app.companyName,
                        style: const TextStyle(
                          fontSize: 14.5,
                          fontWeight: FontWeight.w600,
                          color: AppColors.textSecondary,
                        ),
                      ),
                      if (app.recruiterContact != null) ...[
                        const SizedBox(height: 12),
                        RecruiterContactActions(contact: app.recruiterContact!),
                      ],
                      const Divider(height: 24),
                      if (isProject) ...[
                        Row(
                          children: [
                            const Icon(Icons.flag_outlined,
                                size: 16, color: AppColors.primary),
                            const SizedBox(width: 8),
                            Text(
                              'Hạn bàn giao dự án: ${DateFormatter.formatDate(app.deadline)}',
                              style: const TextStyle(
                                  fontSize: 13.5, fontWeight: FontWeight.w600),
                            ),
                          ],
                        ),
                      ] else ...[
                        Row(
                          children: [
                            const Icon(Icons.calendar_today,
                                size: 16, color: AppColors.primary),
                            const SizedBox(width: 8),
                            Expanded(
                              child: Text(
                                isRecurring
                                    ? 'Nhóm định kỳ: ${app.recurringShiftName ?? "Lịch tuần"}'
                                    : 'Ngày làm: ${DateFormatter.formatDate(app.workDate)}',
                                style: const TextStyle(
                                    fontSize: 13.5, fontWeight: FontWeight.w600),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 8),
                        Row(
                          children: [
                            const Icon(Icons.access_time,
                                size: 16, color: AppColors.primary),
                            const SizedBox(width: 8),
                            Text(
                              'Ca làm: ${DateFormatter.formatShiftDuration(app.startTime, app.endTime)}',
                              style: const TextStyle(
                                  fontSize: 13.5, fontWeight: FontWeight.w600),
                            ),
                          ],
                        ),
                      ],
                      const SizedBox(height: 8),
                      Row(
                        children: [
                          Icon(
                            app.isRemote
                                ? Icons.laptop_mac_rounded
                                : Icons.location_on_outlined,
                            size: 16,
                            color: AppColors.textMuted,
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: Text(
                              app.isRemote
                                  ? 'Làm việc từ xa (Online)'
                                  : app.address,
                              style: const TextStyle(
                                  fontSize: 13.5,
                                  color: AppColors.textSecondary),
                            ),
                          ),
                        ],
                      ),
                      if (app.hasCvSnapshot) ...[
                        const SizedBox(height: 12),
                        OutlinedButton.icon(
                          onPressed: () => _openCvSnapshot(false),
                          icon: const Icon(Icons.picture_as_pdf_outlined,
                              size: 18),
                          label: const Text('Xem CV đã nộp theo đơn này'),
                        ),
                      ],
                      if (app.rejectionReason != null &&
                          app.rejectionReason!.trim().isNotEmpty) ...[
                        const SizedBox(height: 12),
                        Container(
                          padding: const EdgeInsets.all(12),
                          decoration: BoxDecoration(
                            color: AppColors.errorLight,
                            borderRadius: BorderRadius.circular(12),
                          ),
                          child: Text(
                            'Lý do / Ghi chú: ${app.rejectionReason}',
                            style: const TextStyle(
                              fontSize: 13,
                              color: AppColors.error,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                        ),
                      ],
                    ],
                  ),
                ),
              ),
              const SizedBox(height: 14),
              ..._journeyActions(app),
              if (app.status.toUpperCase() == 'PENDING')
                OutlinedButton.icon(
                  onPressed:
                      appProvider.isSubmitting ? null : _confirmWithdraw,
                  style: OutlinedButton.styleFrom(
                    foregroundColor: AppColors.error,
                    side: const BorderSide(color: AppColors.error),
                  ),
                  icon: const Icon(Icons.undo_rounded),
                  label: const Text('Rút đơn ứng tuyển'),
                ),
              _pairNotice(app, offerDetail),
              if (offerDetail != null &&
                  offerDetail.applicationId == app.id &&
                  _commitmentText(offerDetail) != null)
                Card(
                  key: const Key('weekly-offer-commitment'),
                  child: Padding(
                    padding: const EdgeInsets.all(14),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          _commitmentText(offerDetail)!,
                          style: const TextStyle(fontWeight: FontWeight.w700),
                        ),
                        TextButton(
                          key: const Key('offer-replan'),
                          onPressed: () => _openJourney(
                            offerDetail.jobId,
                            recurringId: offerDetail.jobRecurringShiftId,
                          ),
                          child: const Text('Tính lại hành trình'),
                        ),
                      ],
                    ),
                  ),
                ),
              if (app.status.toUpperCase() == 'OFFERED') ...[
                Card(
                  color: AppColors.sky,
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(18),
                    side: const BorderSide(color: AppColors.primary),
                  ),
                  child: Padding(
                    padding: const EdgeInsets.all(18),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Row(
                          children: [
                            Icon(Icons.celebration, color: AppColors.primary),
                            SizedBox(width: 8),
                            Expanded(
                              child: Text(
                                'Bạn nhận được lời mời làm việc!',
                                style: TextStyle(
                                  fontSize: 15.5,
                                  fontWeight: FontWeight.w800,
                                  color: AppColors.navy,
                                ),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 8),
                        if (offerDetail == null && !appProvider.isLoadingOfferDetail)
                          TextButton(
                            onPressed: () => appProvider.fetchOfferDetail(app.id),
                            child: const Text('Chưa tải được lời mời. Thử lại'),
                          ),
                        if (notice != null)
                          Text(notice, style: const TextStyle(color: AppColors.navy, fontWeight: FontWeight.w600)),
                        if (offerDetail?.effectiveDeadlineUtc != null && (notice == null || canConfirmOffer))
                          Text('Hạn phản hồi: ${offerTime(offerDetail!.effectiveDeadlineUtc)}',
                              style: const TextStyle(color: AppColors.textSecondary)),
                        if (hasBlockingConflict && offerDetail?.canDeclineNow == true) ...[
                          const SizedBox(height: 12),
                          Container(
                            padding: const EdgeInsets.all(12),
                            decoration: BoxDecoration(
                              color: AppColors.errorLight,
                              borderRadius: BorderRadius.circular(12),
                            ),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                const Text(
                                  'Không thể nhận do trùng với ca đã chốt:',
                                  style: TextStyle(
                                    fontSize: 13,
                                    fontWeight: FontWeight.w700,
                                    color: AppColors.error,
                                  ),
                                ),
                                const SizedBox(height: 4),
                                ...offerDetail!.blockingConfirmedApplications
                                    .map(
                                  (b) => Text(
                                    '• ${b.jobTitle} (${DateFormatter.formatDate(b.workDate)})',
                                    style: const TextStyle(
                                      fontSize: 12.5,
                                      color: AppColors.error,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ] else if (canConfirmOffer &&
                            offerDetail.affectedApplications.isNotEmpty) ...[
                          const SizedBox(height: 12),
                          Container(
                            padding: const EdgeInsets.all(12),
                            decoration: BoxDecoration(
                              color: AppColors.butter,
                              borderRadius: BorderRadius.circular(12),
                            ),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  'Nếu nhận việc, hệ thống sẽ tự động rút hoặc hủy ${offerDetail.affectedApplications.length} đơn trùng lịch sau đây.',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppColors.navy,
                                  ),
                                ),
                                const SizedBox(height: 4),
                                for (final item in offerDetail.affectedApplications)
                                  OfferImpactItem(item),
                              ],
                            ),
                          ),
                        ],
                        const SizedBox(height: 16),
                        Row(
                          children: [
                            Expanded(
                              child: OutlinedButton(
                                style: OutlinedButton.styleFrom(
                                  foregroundColor: AppColors.error,
                                  side: const BorderSide(color: AppColors.error),
                                ),
                                onPressed: appProvider.isSubmitting ||
                                        offerDetail?.canDeclineNow != true
                                    ? null
                                    : () => _respondOffer(false, offerDetail),
                                child: const Text('Từ chối'),
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: ElevatedButton(
                                onPressed: (!canConfirmOffer ||
                                        appProvider.isSubmitting)
                                    ? null
                                    : () => _respondOffer(true, offerDetail),
                                child: const Text('Đồng ý nhận ca'),
                              ),
                            ),
                          ],
                        ),
                      ],
                    ),
                  ),
                ),
                const SizedBox(height: 14),
              ],
              if (app.jobDescription.isNotEmpty)
                Card(
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const Text(
                          'Mô tả công việc',
                          style: TextStyle(
                              fontSize: 15, fontWeight: FontWeight.w700),
                        ),
                        const SizedBox(height: 8),
                        Text(
                          app.jobDescription,
                          style: const TextStyle(height: 1.5),
                        ),
                      ],
                    ),
                  ),
                ),
            ],
          ),
        ),
      ),
    );
  }
}
