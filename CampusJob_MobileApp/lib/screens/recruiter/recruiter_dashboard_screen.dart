import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/network/api_client.dart';
import '../../models/recruiter_model.dart';
import '../../providers/auth_provider.dart';
import '../../providers/notification_provider.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/campusjob_logo.dart';
import '../../widgets/recruiter_ui_kit.dart';
import '../../widgets/status_badge.dart';
import '../notifications/notifications_screen.dart';
import 'recruiter_candidate_detail_screen.dart';
import 'recruiter_create_job_screen.dart';
import 'recruiter_ekyc_screen.dart';
import 'recruiter_job_detail_screen.dart';
import 'recruiter_packages_screen.dart';

class RecruiterDashboardScreen extends StatefulWidget {
  final VoidCallback? onGoToJobs;
  final VoidCallback? onGoToCandidates;

  const RecruiterDashboardScreen({
    super.key,
    this.onGoToJobs,
    this.onGoToCandidates,
  });

  @override
  State<RecruiterDashboardScreen> createState() =>
      _RecruiterDashboardScreenState();
}

class _RecruiterDashboardScreenState extends State<RecruiterDashboardScreen> {
  String _range = '7d'; // today | 7d | 30d
  final ScrollController _trendsScrollController = ScrollController();

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadAll();
    });
  }

  @override
  void dispose() {
    _trendsScrollController.dispose();
    super.dispose();
  }

  void _scrollTrendsToLatest() {
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted || !_trendsScrollController.hasClients) return;
      final maxExtent = _trendsScrollController.position.maxScrollExtent;
      if (maxExtent > 0) {
        _trendsScrollController.jumpTo(maxExtent);
      }
    });
  }

  Future<void> _selectRange(String nextRange) async {
    if (_range == nextRange) return;
    setState(() => _range = nextRange);
    await context.read<RecruiterProvider>().fetchDashboard(range: nextRange);
    if (nextRange == '30d') {
      _scrollTrendsToLatest();
    }
  }

  Future<void> _loadAll() async {
    final rec = context.read<RecruiterProvider>();
    await Future.wait([
      rec.fetchDashboard(range: _range),
      rec.fetchRecruiterProfile(),
      rec.fetchMyVerification(),
      context.read<NotificationProvider>().fetchNotifications(),
    ]);
    if (_range == '30d') {
      _scrollTrendsToLatest();
    }
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final auth = context.watch<AuthProvider>();
    final notif = context.watch<NotificationProvider>();
    final isWide = MediaQuery.sizeOf(context).width >= 820;

    final dash = rec.dashboard;
    final profile = rec.profile;
    final summary = rec.verificationSummary;
    final companyName = (profile?.companyName.trim().isNotEmpty ?? false)
        ? profile!.companyName.trim()
        : 'Nhà tuyển dụng CampusJob';
    final displayName = (auth.currentUser?.fullName?.trim().isNotEmpty ?? false)
        ? auth.currentUser!.fullName!.trim()
        : companyName;
    final showCompanySubtitle =
        companyName.toLowerCase() != displayName.toLowerCase();
    final quota = rec.quota;

    final dbStatus = (summary?.verificationStatus ??
            profile?.verificationStatus ??
            'UNVERIFIED')
        .trim()
        .toUpperCase();
    final isVerified = (summary != null
            ? summary.isVerified
            : (profile?.isVerified ?? false)) &&
        (dbStatus == 'VERIFIED' ||
            (dbStatus == 'PENDING_REVIEW' &&
                (summary?.verifiedAtUtc?.isNotEmpty == true ||
                    profile?.verifiedAtUtc?.isNotEmpty == true)));
    final activeStatus = summary?.latestRequest?.status ?? dbStatus;
    final isPending = activeStatus == 'PENDING_REVIEW';
    final isChanges = activeStatus == 'CHANGES_REQUESTED';
    final isRevoked = activeStatus == 'REVOKED';
    final isRejected = activeStatus == 'REJECTED';

    final badgeText = isVerified
        ? (summary?.verifiedBadgeLabel ??
            profile?.verifiedBadgeLabel ??
            'Đã xác minh')
        : isPending
            ? 'Đang chờ duyệt'
            : isChanges
                ? 'Cần bổ sung'
                : 'Chưa xác minh';

    final badgeDotColor = isVerified
        ? RecruiterPalette.success
        : isPending
            ? RecruiterPalette.brand
            : (isRejected || isRevoked)
                ? RecruiterPalette.danger
                : RecruiterPalette.warning;

    return Scaffold(
      backgroundColor: RecruiterPalette.canvas,
      appBar: AppBar(
        backgroundColor: RecruiterPalette.surface,
        surfaceTintColor: Colors.transparent,
        elevation: 0,
        bottom: const PreferredSize(
          preferredSize: Size.fromHeight(1),
          child: Divider(height: 1, color: RecruiterPalette.border),
        ),
        title: isWide
            ? Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text(
                    'Tổng quan tuyển dụng',
                    style: TextStyle(
                      fontSize: 16,
                      fontWeight: FontWeight.w700,
                      color: RecruiterPalette.ink,
                    ),
                  ),
                  Text(
                    companyName,
                    style: const TextStyle(
                      fontSize: 12,
                      color: RecruiterPalette.inkSecondary,
                      fontWeight: FontWeight.w500,
                    ),
                  ),
                ],
              )
            : const CampusJobLogo(size: 30, roleBadge: 'Nhà tuyển dụng'),
        actions: [
          IconButton(
            tooltip: 'Thông báo',
            onPressed: () => Navigator.push(
              context,
              MaterialPageRoute(builder: (_) => const NotificationsScreen()),
            ),
            icon: notif.unreadCount > 0
                ? Badge(
                    label: Text('${notif.unreadCount}'),
                    child: const Icon(
                      CupertinoIcons.bell,
                      size: 21,
                      color: RecruiterPalette.ink,
                    ),
                  )
                : const Icon(
                    CupertinoIcons.bell,
                    size: 21,
                    color: RecruiterPalette.ink,
                  ),
          ),
          const SizedBox(width: 6),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: _loadAll,
        child: SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.fromLTRB(16, 16, 16, 28),
          child: ResponsiveContainer(
            maxWidth: 1120,
            child: rec.isLoadingDashboard && dash == null
                ? const Padding(
                    padding: EdgeInsets.symmetric(vertical: 80),
                    child: Center(child: CircularProgressIndicator()),
                  )
                : Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      if (rec.dashboardError != null) ...[
                        RecruiterVerificationStrip(
                          accentColor: RecruiterPalette.danger,
                          icon: CupertinoIcons.exclamationmark_circle,
                          title: 'Không thể tải dữ liệu tổng quan',
                          subtitle: rec.dashboardError!,
                          ctaLabel: 'Thử lại',
                          onAction: _loadAll,
                        ),
                        const SizedBox(height: 12),
                      ],
                      // Clean Editorial Workspace Overview Card with crisp brand color
                      Container(
                        decoration: BoxDecoration(
                          gradient: const LinearGradient(
                            colors: [Color(0xFFF5F9FF), Colors.white],
                            begin: Alignment.topCenter,
                            end: Alignment.bottomCenter,
                            stops: [0.0, 0.55],
                          ),
                          borderRadius: BorderRadius.circular(16),
                          border:
                              Border.all(color: RecruiterPalette.brandBorder),
                        ),
                        padding: const EdgeInsets.all(18),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      Text(
                                        'Xin chào, $displayName',
                                        style: const TextStyle(
                                          fontSize: 20,
                                          fontWeight: FontWeight.w700,
                                          color: RecruiterPalette.ink,
                                          letterSpacing: -0.4,
                                          height: 1.2,
                                        ),
                                      ),
                                      if (showCompanySubtitle) ...[
                                        const SizedBox(height: 4),
                                        Text(
                                          companyName,
                                          maxLines: 1,
                                          overflow: TextOverflow.ellipsis,
                                          style: const TextStyle(
                                            fontSize: 13,
                                            color:
                                                RecruiterPalette.inkSecondary,
                                            fontWeight: FontWeight.w500,
                                          ),
                                        ),
                                      ],
                                    ],
                                  ),
                                ),
                                const SizedBox(width: 10),
                                RecruiterStatusDotChip(
                                  label: badgeText,
                                  dotColor: badgeDotColor,
                                  onTap: () => Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) =>
                                          const RecruiterEkycScreen(),
                                    ),
                                  ).then((_) => _loadAll()),
                                ),
                              ],
                            ),
                            const SizedBox(height: 16),
                            Container(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 14, vertical: 12),
                              decoration: BoxDecoration(
                                color: Colors.white,
                                borderRadius: BorderRadius.circular(12),
                                border: Border.all(
                                    color: RecruiterPalette.brandBorder
                                        .withValues(alpha: 0.7)),
                              ),
                              child: IntrinsicHeight(
                                child: Row(
                                  children: [
                                    Expanded(
                                      child: _QuotaInlineMetric(
                                        label: 'Tin thường còn lại',
                                        value:
                                            '${quota?.normalPostsRemaining ?? 0}',
                                        valueColor: RecruiterPalette.brand,
                                      ),
                                    ),
                                    const VerticalDivider(
                                      width: 24,
                                      thickness: 1,
                                      color: RecruiterPalette.border,
                                    ),
                                    Expanded(
                                      child: _QuotaInlineMetric(
                                        label: 'Tin tuyển gấp',
                                        value:
                                            '${quota?.urgentPostsRemaining ?? 0}',
                                        valueColor: RecruiterPalette.orange,
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                            const SizedBox(height: 14),
                            Row(
                              children: [
                                Expanded(
                                  child: FilledButton.icon(
                                    style: FilledButton.styleFrom(
                                      backgroundColor: RecruiterPalette.brand,
                                      foregroundColor: Colors.white,
                                      elevation: 0,
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 12, vertical: 12),
                                      shape: RoundedRectangleBorder(
                                        borderRadius: BorderRadius.circular(11),
                                      ),
                                    ),
                                    onPressed: () => Navigator.push(
                                      context,
                                      MaterialPageRoute(
                                        builder: (_) =>
                                            const RecruiterCreateJobScreen(),
                                      ),
                                    ).then((_) => _loadAll()),
                                    icon: const Icon(CupertinoIcons.plus,
                                        size: 16),
                                    label: const Text(
                                      'Đăng tin mới',
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                      style: TextStyle(
                                          fontWeight: FontWeight.w600,
                                          fontSize: 13.5),
                                    ),
                                  ),
                                ),
                                const SizedBox(width: 10),
                                Expanded(
                                  child: OutlinedButton.icon(
                                    style: OutlinedButton.styleFrom(
                                      backgroundColor:
                                          RecruiterPalette.brandSoft,
                                      foregroundColor:
                                          RecruiterPalette.brandDark,
                                      side: const BorderSide(
                                          color: RecruiterPalette.brandBorder),
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 12, vertical: 12),
                                      shape: RoundedRectangleBorder(
                                        borderRadius: BorderRadius.circular(11),
                                      ),
                                    ),
                                    onPressed: () => Navigator.push(
                                      context,
                                      MaterialPageRoute(
                                        builder: (_) =>
                                            const RecruiterPackagesScreen(),
                                      ),
                                    ).then((_) => _loadAll()),
                                    icon: const Icon(CupertinoIcons.ticket,
                                        size: 16),
                                    label: const Text(
                                      'Mua thêm gói',
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                      style: TextStyle(
                                          fontWeight: FontWeight.w600,
                                          fontSize: 13.5),
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ],
                        ),
                      ),

                      const SizedBox(height: 12),

                      // Minimalist Verification Notice Strip
                      if (!(isVerified && activeStatus == 'VERIFIED')) ...[
                        RecruiterVerificationStrip(
                          accentColor: isPending
                              ? RecruiterPalette.brand
                              : (isRejected || isRevoked)
                                  ? RecruiterPalette.danger
                                  : RecruiterPalette.warning,
                          icon: isPending
                              ? CupertinoIcons.clock
                              : CupertinoIcons.checkmark_shield,
                          title: isPending
                              ? 'Hồ sơ xác minh đang chờ duyệt'
                              : isChanges
                                  ? 'Cần bổ sung hồ sơ xác minh'
                                  : isRevoked
                                      ? 'Huy hiệu xác minh đã bị thu hồi'
                                      : isRejected
                                          ? 'Hồ sơ xác minh chưa được duyệt'
                                          : 'Xác minh nhà tuyển dụng để tăng độ tin cậy',
                          subtitle: summary?.latestRequest?.rejectionReason ??
                              summary?.latestRequest?.reviewNotes ??
                              'Hỗ trợ Cá nhân, Cửa hàng/Hộ kinh doanh và Doanh nghiệp.',
                          ctaLabel: isPending
                              ? 'Xem'
                              : isChanges
                                  ? 'Bổ sung'
                                  : 'Xác minh',
                          onAction: () => Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => const RecruiterEkycScreen(),
                            ),
                          ).then((_) => _loadAll()),
                        ),
                        const SizedBox(height: 12),
                      ],

                      if (quota != null && quota.normalPostsRemaining < 2) ...[
                        RecruiterVerificationStrip(
                          accentColor: RecruiterPalette.warning,
                          icon: CupertinoIcons.exclamationmark_triangle,
                          title: quota.normalPostsRemaining <= 0
                              ? 'Đã hết hạn mức đăng tin'
                              : 'Sắp hết hạn mức đăng tin',
                          subtitle: quota.normalPostsRemaining <= 0
                              ? 'Bạn đã hết lượt đăng tin thường (0 lượt). Mua gói để tiếp tục đăng tin.'
                              : 'Còn ${quota.normalPostsRemaining} tin thường khả dụng.',
                          ctaLabel: 'Mua gói',
                          onAction: () => Navigator.push(
                            context,
                            MaterialPageRoute(
                              builder: (_) => const RecruiterPackagesScreen(),
                            ),
                          ).then((_) => _loadAll()),
                        ),
                        const SizedBox(height: 12),
                      ],

                      // Minimalist KPI Grid
                      LayoutBuilder(
                        builder: (context, constraints) {
                          final cols = constraints.maxWidth >= 700 ? 4 : 2;
                          return GridView.count(
                            shrinkWrap: true,
                            physics: const NeverScrollableScrollPhysics(),
                            crossAxisCount: cols,
                            crossAxisSpacing: 10,
                            mainAxisSpacing: 10,
                            childAspectRatio: cols == 4 ? 1.55 : 1.38,
                            children: [
                              _MetricTile(
                                label: 'Tin đang tuyển',
                                value: '${dash?.openJobsCount ?? 0}',
                                sub: 'Tổng ${dash?.totalJobsCount ?? 0} tin',
                                icon: CupertinoIcons.briefcase,
                                accentColor: RecruiterPalette.brand,
                                onTap: widget.onGoToJobs,
                              ),
                              _MetricTile(
                                label: 'Chờ xét duyệt',
                                value:
                                    '${dash?.pendingApplicationsCount ?? 0}',
                                sub: 'Tất cả đang chờ',
                                icon: CupertinoIcons.clock,
                                accentColor: RecruiterPalette.orange,
                                onTap: widget.onGoToCandidates,
                              ),
                              _MetricTile(
                                label: 'Đã nhận ca',
                                value:
                                    '${dash?.confirmedApplicationsCount ?? 0}',
                                sub:
                                    '${dash?.offeredApplicationsCount ?? 0} chờ phản hồi',
                                icon: CupertinoIcons.calendar_today,
                                accentColor: RecruiterPalette.success,
                                onTap: widget.onGoToCandidates,
                              ),
                              _MetricTile(
                                label: 'Đã hoàn thành',
                                value:
                                    '${dash?.completedApplicationsCount ?? 0}',
                                sub:
                                    '${dash?.totalApplicationsCount ?? 0} đơn (${_range == 'today' ? 'Hôm nay' : _range == '30d' ? '30 ngày' : '7 ngày'})',
                                icon: CupertinoIcons.checkmark_circle,
                                accentColor: RecruiterPalette.indigo,
                                onTap: widget.onGoToCandidates,
                              ),
                            ],
                          );
                        },
                      ),

                      const SizedBox(height: 22),

                      // Pending candidates preview
                      RecruiterSectionHeader(
                        title: 'Ứng viên chờ xử lý gần đây',
                        actionLabel:
                            widget.onGoToCandidates != null ? 'Tất cả' : null,
                        onAction: widget.onGoToCandidates,
                      ),
                      const SizedBox(height: 10),
                      if (dash == null || dash.recentPendingCandidates.isEmpty)
                        RecruiterSurfaceCard(
                          padding: const EdgeInsets.all(16),
                          child: const Row(
                            children: [
                              Icon(
                                CupertinoIcons.tray,
                                size: 19,
                                color: RecruiterPalette.inkMuted,
                              ),
                              SizedBox(width: 10),
                              Expanded(
                                child: Text(
                                  'Hiện không có ứng viên nào đang chờ duyệt.',
                                  style: TextStyle(
                                    fontSize: 13.5,
                                    color: RecruiterPalette.inkSecondary,
                                  ),
                                ),
                              ),
                            ],
                          ),
                        )
                      else
                        RecruiterSurfaceCard(
                          child: Column(
                            children: [
                              for (int i = 0;
                                  i < dash.recentPendingCandidates.length;
                                  i++) ...[
                                if (i > 0)
                                  const Divider(
                                    height: 1,
                                    indent: 64,
                                    color: RecruiterPalette.borderSubtle,
                                  ),
                                _PendingCandidateRow(
                                  candidate: dash.recentPendingCandidates[i],
                                  onTap: () => Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) =>
                                          RecruiterCandidateDetailScreen(
                                        jobId:
                                            dash.recentPendingCandidates[i].jobId,
                                        applicationId: dash
                                            .recentPendingCandidates[i]
                                            .applicationId,
                                      ),
                                    ),
                                  ).then((_) => _loadAll()),
                                ),
                              ],
                            ],
                          ),
                        ),

                      const SizedBox(height: 20),

                      // Trends Chart Card (always show range switcher when dashboard loaded)
                      if (dash != null) ...[
                        RecruiterSurfaceCard(
                          padding: const EdgeInsets.all(16),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              LayoutBuilder(
                                builder: (context, chartConstraints) {
                                  final stackHeader =
                                      chartConstraints.maxWidth < 400;
                                  final rangeControl = Container(
                                    padding: const EdgeInsets.all(2),
                                    decoration: BoxDecoration(
                                      color: RecruiterPalette.surfaceSubtle,
                                      borderRadius: BorderRadius.circular(9),
                                      border: Border.all(
                                          color: RecruiterPalette.border),
                                    ),
                                    child: Row(
                                      mainAxisSize: stackHeader
                                          ? MainAxisSize.max
                                          : MainAxisSize.min,
                                      children: [
                                        for (final opt
                                            in const <(String, String)>[
                                          ('today', 'Hôm nay'),
                                          ('7d', '7 ngày'),
                                          ('30d', '30 ngày'),
                                        ])
                                          if (stackHeader)
                                            Expanded(
                                              child: _RangeSegmentItem(
                                                label: opt.$2,
                                                selected: _range == opt.$1,
                                                onTap: () => _selectRange(opt.$1),
                                              ),
                                            )
                                          else
                                            _RangeSegmentItem(
                                              label: opt.$2,
                                              selected: _range == opt.$1,
                                              onTap: () => _selectRange(opt.$1),
                                            ),
                                      ],
                                    ),
                                  );

                                  if (stackHeader) {
                                    return Column(
                                      crossAxisAlignment:
                                          CrossAxisAlignment.stretch,
                                      children: [
                                        const Text(
                                          'Xu hướng đơn ứng tuyển',
                                          style: TextStyle(
                                            fontSize: 15,
                                            fontWeight: FontWeight.w700,
                                            color: RecruiterPalette.ink,
                                          ),
                                        ),
                                        const SizedBox(height: 10),
                                        rangeControl,
                                      ],
                                    );
                                  }

                                  return Row(
                                    children: [
                                      const Expanded(
                                        child: Text(
                                          'Xu hướng đơn ứng tuyển',
                                          style: TextStyle(
                                            fontSize: 15,
                                            fontWeight: FontWeight.w700,
                                            color: RecruiterPalette.ink,
                                          ),
                                        ),
                                      ),
                                      rangeControl,
                                    ],
                                  );
                                },
                              ),
                              const SizedBox(height: 18),
                              if (dash.weeklyTrends.isEmpty)
                                const Padding(
                                  padding: EdgeInsets.symmetric(vertical: 12),
                                  child: Text(
                                    'Chưa có dữ liệu đơn ứng tuyển trong khoảng thời gian này.',
                                    style: TextStyle(
                                      fontSize: 13,
                                      color: RecruiterPalette.inkSecondary,
                                    ),
                                  ),
                                )
                              else
                                SizedBox(
                                  height: 112,
                                  child: Stack(
                                  children: [
                                    const Positioned(
                                      left: 0,
                                      right: 0,
                                      bottom: 22,
                                      child: Divider(
                                        height: 1,
                                        color: RecruiterPalette.border,
                                      ),
                                    ),
                                    const Positioned(
                                      left: 0,
                                      right: 0,
                                      bottom: 54,
                                      child: Divider(
                                        height: 1,
                                        color: RecruiterPalette.borderSubtle,
                                      ),
                                    ),
                                    Builder(
                                      builder: (_) {
                                        final maxCount = dash.weeklyTrends
                                            .map((e) => e.count)
                                            .fold<int>(
                                                1, (a, b) => a > b ? a : b);
                                        final useScroll =
                                            dash.weeklyTrends.length > 7;
                                        Widget buildBar(
                                            RecruiterDashboardTrendDto t) {
                                          final h = maxCount > 0
                                              ? (t.count / maxCount) * 62
                                              : 0.0;
                                          return Column(
                                            mainAxisAlignment:
                                                MainAxisAlignment.end,
                                            children: [
                                              Text(
                                                '${t.count}',
                                                style: TextStyle(
                                                  fontSize: 11,
                                                  fontWeight: FontWeight.w600,
                                                  color: t.count > 0
                                                      ? RecruiterPalette.brand
                                                      : RecruiterPalette
                                                          .inkMuted,
                                                ),
                                              ),
                                              const SizedBox(height: 4),
                                              Container(
                                                width: 16,
                                                height: h < 4 ? 4 : h,
                                                decoration: BoxDecoration(
                                                  color: t.count > 0
                                                      ? RecruiterPalette.brand
                                                      : RecruiterPalette
                                                          .brandBorder
                                                          .withValues(
                                                              alpha: 0.6),
                                                  borderRadius:
                                                      BorderRadius.circular(4),
                                                ),
                                              ),
                                              const SizedBox(height: 6),
                                              Text(
                                                t.dayLabel,
                                                maxLines: 1,
                                                overflow: TextOverflow.ellipsis,
                                                style: const TextStyle(
                                                  fontSize: 10.5,
                                                  color: RecruiterPalette
                                                      .inkSecondary,
                                                ),
                                              ),
                                            ],
                                          );
                                        }

                                        if (useScroll) {
                                          return SingleChildScrollView(
                                            controller: _trendsScrollController,
                                            scrollDirection: Axis.horizontal,
                                            child: Row(
                                              crossAxisAlignment:
                                                  CrossAxisAlignment.end,
                                              children: dash.weeklyTrends
                                                  .map((t) => SizedBox(
                                                        width: 40,
                                                        child: buildBar(t),
                                                      ))
                                                  .toList(),
                                            ),
                                          );
                                        }
                                        return Row(
                                          crossAxisAlignment:
                                              CrossAxisAlignment.end,
                                          children: dash.weeklyTrends
                                              .map((t) =>
                                                  Expanded(child: buildBar(t)))
                                              .toList(),
                                        );
                                      },
                                    ),
                                  ],
                                ),
                              ),
                            ],
                          ),
                        ),
                        const SizedBox(height: 22),
                      ],

                      // Open Jobs preview (synced with Web "Tin tuyển dụng đang mở")
                      RecruiterSectionHeader(
                        title: 'Tin tuyển dụng đang mở',
                        actionLabel:
                            widget.onGoToJobs != null ? 'Quản lý tin' : null,
                        onAction: widget.onGoToJobs,
                      ),
                      const SizedBox(height: 10),
                      Builder(
                        builder: (context) {
                          final openJobs = (dash?.recentJobs ??
                                  const <RecruiterRecentJobDto>[])
                              .where((j) => j.status == 'OPEN')
                              .toList();
                          if (openJobs.isEmpty) {
                            return RecruiterSurfaceCard(
                              padding: const EdgeInsets.all(16),
                              child: const Text(
                                'Chưa có tin tuyển dụng nào đang mở.',
                                style: TextStyle(
                                  fontSize: 13.5,
                                  color: RecruiterPalette.inkSecondary,
                                ),
                              ),
                            );
                          }
                          return RecruiterSurfaceCard(
                            child: Column(
                              children: [
                                for (int i = 0; i < openJobs.length; i++) ...[
                                  if (i > 0)
                                    const Divider(
                                      height: 1,
                                      indent: 16,
                                      color: RecruiterPalette.borderSubtle,
                                    ),
                                  ListTile(
                                    contentPadding: const EdgeInsets.symmetric(
                                        horizontal: 14, vertical: 4),
                                    onTap: () => Navigator.push(
                                      context,
                                      MaterialPageRoute(
                                        builder: (_) =>
                                            RecruiterJobDetailScreen(
                                                jobId: openJobs[i].id),
                                      ),
                                    ).then((_) => _loadAll()),
                                    title: Text(
                                      openJobs[i].title,
                                      maxLines: 1,
                                      overflow: TextOverflow.ellipsis,
                                      style: const TextStyle(
                                        fontSize: 14,
                                        fontWeight: FontWeight.w600,
                                        color: RecruiterPalette.ink,
                                      ),
                                    ),
                                    subtitle: Text(
                                      '${openJobs[i].totalApplications} ứng viên đã nộp${openJobs[i].shiftsCount > 0 ? ' • ${openJobs[i].shiftsCount} ca làm' : ''}',
                                      style: const TextStyle(
                                        fontSize: 12.5,
                                        color: RecruiterPalette.inkSecondary,
                                      ),
                                    ),
                                    trailing: StatusBadge(
                                        status: openJobs[i].status),
                                  ),
                                ],
                              ],
                            ),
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

class _RangeSegmentItem extends StatelessWidget {
  final String label;
  final bool selected;
  final VoidCallback onTap;

  const _RangeSegmentItem({
    required this.label,
    required this.selected,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return InkWell(
      borderRadius: BorderRadius.circular(7),
      onTap: onTap,
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 140),
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
        decoration: BoxDecoration(
          color: selected ? RecruiterPalette.brand : Colors.transparent,
          borderRadius: BorderRadius.circular(7),
        ),
        child: Text(
          label,
          textAlign: TextAlign.center,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: TextStyle(
            fontSize: 11.5,
            fontWeight: FontWeight.w600,
            color: selected ? Colors.white : RecruiterPalette.inkSecondary,
          ),
        ),
      ),
    );
  }
}

class _QuotaInlineMetric extends StatelessWidget {
  final String label;
  final String value;
  final Color valueColor;

  const _QuotaInlineMetric({
    required this.label,
    required this.value,
    this.valueColor = RecruiterPalette.ink,
  });

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          label,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: const TextStyle(
            fontSize: 11.5,
            color: RecruiterPalette.inkSecondary,
            fontWeight: FontWeight.w500,
          ),
        ),
        const SizedBox(height: 3),
        Text(
          value,
          style: TextStyle(
            fontSize: 19,
            fontWeight: FontWeight.w800,
            color: valueColor,
            fontFeatures: const [FontFeature.tabularFigures()],
          ),
        ),
      ],
    );
  }
}

class _MetricTile extends StatelessWidget {
  final String label;
  final String value;
  final String sub;
  final IconData icon;
  final Color accentColor;
  final VoidCallback? onTap;

  const _MetricTile({
    required this.label,
    required this.value,
    required this.sub,
    required this.icon,
    required this.accentColor,
    this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      decoration: BoxDecoration(
        color: RecruiterPalette.surface,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: RecruiterPalette.border),
      ),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(13),
        child: Material(
          color: Colors.transparent,
          child: InkWell(
            onTap: onTap,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Container(
                  height: 3,
                  color: accentColor.withValues(alpha: 0.85),
                ),
                Expanded(
                  child: Padding(
                    padding: const EdgeInsets.fromLTRB(14, 12, 14, 12),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          children: [
                            Expanded(
                              child: Text(
                                label,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontSize: 12.5,
                                  fontWeight: FontWeight.w600,
                                  color: RecruiterPalette.inkSecondary,
                                ),
                              ),
                            ),
                            Icon(icon, size: 17, color: accentColor),
                          ],
                        ),
                        const Spacer(),
                        Text(
                          value,
                          style: TextStyle(
                            fontSize: 26,
                            fontWeight: FontWeight.w800,
                            color: value != '0'
                                ? accentColor
                                : RecruiterPalette.ink,
                            height: 1.05,
                            letterSpacing: -0.5,
                            fontFeatures: const [FontFeature.tabularFigures()],
                          ),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          sub,
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: const TextStyle(
                            fontSize: 11.5,
                            color: RecruiterPalette.inkMuted,
                          ),
                        ),
                      ],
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

class _PendingCandidateRow extends StatelessWidget {
  final RecruiterPendingCandidatePreviewDto candidate;
  final VoidCallback onTap;

  const _PendingCandidateRow({
    required this.candidate,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    final c = candidate;
    final hasAvatar = c.avatarUrl != null && c.avatarUrl!.isNotEmpty;
    return ListTile(
      contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 4),
      onTap: onTap,
      leading: CircleAvatar(
        radius: 20,
        backgroundColor: RecruiterPalette.surfaceSubtle,
        foregroundImage: hasAvatar
            ? CachedNetworkImageProvider(
                ApiClient.resolveMediaUrl(c.avatarUrl!),
              )
            : null,
        onForegroundImageError: hasAvatar ? (_, _) {} : null,
        child: Text(
          c.fullName.isNotEmpty ? c.fullName[0].toUpperCase() : 'U',
          style: const TextStyle(
            color: RecruiterPalette.ink,
            fontWeight: FontWeight.w700,
            fontSize: 14,
          ),
        ),
      ),
      title: Text(
        c.fullName,
        maxLines: 1,
        overflow: TextOverflow.ellipsis,
        style: const TextStyle(
          fontSize: 14,
          fontWeight: FontWeight.w600,
          color: RecruiterPalette.ink,
        ),
      ),
      subtitle: Text(
        c.jobTitle,
        maxLines: 1,
        overflow: TextOverflow.ellipsis,
        style: const TextStyle(
          fontSize: 12.5,
          color: RecruiterPalette.inkSecondary,
        ),
      ),
      trailing: const Icon(
        CupertinoIcons.chevron_right,
        size: 16,
        color: RecruiterPalette.inkMuted,
      ),
    );
  }
}
