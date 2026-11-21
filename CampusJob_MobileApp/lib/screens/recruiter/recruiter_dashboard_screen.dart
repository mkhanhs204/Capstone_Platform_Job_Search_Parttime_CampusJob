import 'package:cached_network_image/cached_network_image.dart';
import 'package:flutter/material.dart';
import '../../core/network/api_client.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/recruiter_model.dart';
import '../../providers/auth_provider.dart';
import '../../providers/notification_provider.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/campusjob_logo.dart';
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

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadAll();
    });
  }

  Future<void> _loadAll() async {
    final rec = context.read<RecruiterProvider>();
    await Future.wait([
      rec.fetchDashboard(range: _range),
      rec.fetchRecruiterProfile(),
      rec.fetchMyVerification(),
      context.read<NotificationProvider>().fetchNotifications(),
    ]);
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final auth = context.watch<AuthProvider>();
    final notif = context.watch<NotificationProvider>();
    final isWide = MediaQuery.sizeOf(context).width >= 820;

    final dash = rec.dashboard;
    final companyName = rec.profile?.companyName ?? 'Doanh nghiệp CampusJob';
    final quota = rec.quota;

    return Scaffold(
      appBar: AppBar(
        title: isWide
            ? Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text('Tổng quan Tuyển dụng'),
                  Text(
                    companyName,
                    style: const TextStyle(
                      fontSize: 12,
                      color: AppColors.textSecondary,
                      fontWeight: FontWeight.w500,
                    ),
                  ),
                ],
              )
            : CampusJobLogo(size: 32, roleBadge: 'Nhà tuyển dụng'),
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
                    child: const Icon(Icons.notifications_none_rounded),
                  )
                : const Icon(Icons.notifications_none_rounded),
          ),
          const SizedBox(width: 8),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: _loadAll,
        child: SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(16),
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
                      // Hero Header Card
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
                                      horizontal: 10, vertical: 4),
                                  decoration: BoxDecoration(
                                    color: AppColors.sun,
                                    borderRadius: BorderRadius.circular(20),
                                  ),
                                  child: const Text(
                                    'KHÔNG GIAN TUYỂN DỤNG',
                                    style: TextStyle(
                                      color: AppColors.navy,
                                      fontSize: 10.5,
                                      fontWeight: FontWeight.w800,
                                    ),
                                  ),
                                ),
                                const Spacer(),
                                Builder(builder: (context) {
                                  final summary = rec.verificationSummary;
                                  final profile = rec.profile;
                                  final isVerified =
                                      summary?.isVerified == true ||
                                          profile?.isVerified == true;
                                  final activeStatus =
                                      summary?.latestRequest?.status ??
                                          summary?.verificationStatus ??
                                          profile?.verificationStatus ??
                                          (isVerified
                                              ? 'VERIFIED'
                                              : 'UNVERIFIED');
                                  final badgeText = isVerified
                                      ? (summary?.verifiedBadgeLabel ??
                                          profile?.verifiedBadgeLabel ??
                                          'Đã xác minh')
                                      : activeStatus == 'PENDING_REVIEW'
                                          ? 'Đang chờ duyệt'
                                          : activeStatus == 'CHANGES_REQUESTED'
                                              ? 'Cần bổ sung hồ sơ'
                                              : 'Chưa xác minh';
                                  return InkWell(
                                    onTap: () => Navigator.push(
                                      context,
                                      MaterialPageRoute(
                                        builder: (_) =>
                                            const RecruiterEkycScreen(),
                                      ),
                                    ),
                                    borderRadius: BorderRadius.circular(20),
                                    child: Container(
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 10, vertical: 4),
                                      decoration: BoxDecoration(
                                        color:
                                            Colors.white.withValues(alpha: 0.14),
                                        borderRadius: BorderRadius.circular(20),
                                      ),
                                      child: Row(
                                        mainAxisSize: MainAxisSize.min,
                                        children: [
                                          Icon(
                                            isVerified
                                                ? Icons.verified_rounded
                                                : activeStatus ==
                                                        'PENDING_REVIEW'
                                                    ? Icons
                                                        .hourglass_top_rounded
                                                    : Icons.shield_outlined,
                                            size: 15,
                                            color: isVerified
                                                ? AppColors.aqua
                                                : AppColors.sun,
                                          ),
                                          const SizedBox(width: 4),
                                          Text(
                                            badgeText,
                                            style: const TextStyle(
                                              color: Colors.white,
                                              fontSize: 11.5,
                                              fontWeight: FontWeight.w600,
                                            ),
                                          ),
                                        ],
                                      ),
                                    ),
                                  );
                                }),
                              ],
                            ),
                            const SizedBox(height: 10),
                            Text(
                              'Xin chào, ${auth.currentUser?.fullName ?? companyName}',
                              style: const TextStyle(
                                color: Colors.white,
                                fontSize: 19,
                                fontWeight: FontWeight.w800,
                              ),
                            ),
                            const SizedBox(height: 4),
                            Text(
                              'Hạn mức hiện có: ${quota?.normalPostsRemaining ?? 0} tin thường • ${quota?.urgentPostsRemaining ?? 0} tin tuyển gấp',
                              style: const TextStyle(
                                color: Colors.white70,
                                fontSize: 13,
                              ),
                            ),
                            const SizedBox(height: 14),
                            Wrap(
                              spacing: 10,
                              runSpacing: 8,
                              children: [
                                ElevatedButton.icon(
                                  style: ElevatedButton.styleFrom(
                                    backgroundColor: AppColors.sun,
                                    foregroundColor: AppColors.navy,
                                  ),
                                  onPressed: () => Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) =>
                                          const RecruiterCreateJobScreen(),
                                    ),
                                  ),
                                  icon: const Icon(Icons.add_circle_outline),
                                  label: const Text('Đăng tin mới'),
                                ),
                                OutlinedButton.icon(
                                  style: OutlinedButton.styleFrom(
                                    backgroundColor:
                                        Colors.white.withValues(alpha: 0.12),
                                    foregroundColor: Colors.white,
                                    side: const BorderSide(
                                        color: Colors.white30),
                                  ),
                                  onPressed: () => Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) =>
                                          const RecruiterPackagesScreen(),
                                    ),
                                  ),
                                  icon: const Icon(Icons.workspace_premium),
                                  label: const Text('Mua thêm gói tin'),
                                ),
                              ],
                            ),
                          ],
                        ),
                      ),

                      const SizedBox(height: 14),

                      // Verification Callout Banner (when not verified or has active review state)
                      Builder(builder: (context) {
                        final summary = rec.verificationSummary;
                        final profile = rec.profile;
                        final isVerified = summary?.isVerified == true ||
                            profile?.isVerified == true;
                        final activeStatus = summary?.latestRequest?.status ??
                            summary?.verificationStatus ??
                            profile?.verificationStatus ??
                            (isVerified ? 'VERIFIED' : 'UNVERIFIED');
                        if (isVerified && activeStatus == 'VERIFIED') {
                          return const SizedBox.shrink();
                        }
                        final isPending = activeStatus == 'PENDING_REVIEW';
                        final isChanges = activeStatus == 'CHANGES_REQUESTED';
                        final isRevoked = activeStatus == 'REVOKED';
                        final isRejected = activeStatus == 'REJECTED';
                        final bg = isPending
                            ? AppColors.sky
                            : (isRejected || isRevoked)
                                ? AppColors.errorLight
                                : AppColors.warningLight;
                        final iconColor = isPending
                            ? AppColors.primary
                            : (isRejected || isRevoked)
                                ? AppColors.error
                                : AppColors.sunDeep;
                        final title = isPending
                            ? 'Hồ sơ xác minh đang chờ Quản lý duyệt'
                            : isChanges
                                ? 'Quản lý yêu cầu bổ sung hồ sơ xác minh'
                                : isRevoked
                                    ? 'Huy hiệu xác minh đã bị thu hồi'
                                    : isRejected
                                        ? 'Hồ sơ xác minh chưa được duyệt'
                                        : 'Xác minh nhà tuyển dụng để tăng độ tin cậy';
                        final cta = isPending
                            ? 'Xem'
                            : isChanges
                                ? 'Bổ sung'
                                : 'Xác minh';
                        return Padding(
                          padding: const EdgeInsets.only(bottom: 14),
                          child: Card(
                            color: bg,
                            child: ListTile(
                              leading: Icon(
                                isPending
                                    ? Icons.hourglass_top_rounded
                                    : Icons.verified_user_outlined,
                                color: iconColor,
                              ),
                              title: Text(
                                title,
                                style: const TextStyle(
                                  fontWeight: FontWeight.w700,
                                  fontSize: 13.5,
                                ),
                              ),
                              subtitle: Text(
                                summary?.latestRequest?.rejectionReason ??
                                    summary?.latestRequest?.reviewNotes ??
                                    'Hỗ trợ Cá nhân, Cửa hàng/Hộ kinh doanh và Doanh nghiệp.',
                                maxLines: 2,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(fontSize: 12),
                              ),
                              trailing: FilledButton(
                                onPressed: () => Navigator.push(
                                  context,
                                  MaterialPageRoute(
                                    builder: (_) => const RecruiterEkycScreen(),
                                  ),
                                ),
                                child: Text(cta),
                              ),
                            ),
                          ),
                        );
                      }),

                      // KPI Grid
                      LayoutBuilder(
                        builder: (context, constraints) {
                          final cols = constraints.maxWidth >= 700 ? 4 : 2;
                          return GridView.count(
                            shrinkWrap: true,
                            physics: const NeverScrollableScrollPhysics(),
                            crossAxisCount: cols,
                            crossAxisSpacing: 12,
                            mainAxisSpacing: 12,
                            childAspectRatio: cols == 4 ? 1.55 : 1.7,
                            children: [
                              _KpiCard(
                                label: 'Tin đang tuyển',
                                value: '${dash?.openJobsCount ?? 0}',
                                sub: 'Tổng ${dash?.totalJobsCount ?? 0} tin',
                                icon: Icons.campaign_rounded,
                                color: AppColors.primary,
                                bg: AppColors.sky,
                              ),
                              _KpiCard(
                                label: 'Chờ xét duyệt',
                                value:
                                    '${dash?.pendingApplicationsCount ?? 0}',
                                sub: 'Ứng viên mới',
                                icon: Icons.hourglass_top_rounded,
                                color: AppColors.urgent,
                                bg: AppColors.urgentLight,
                              ),
                              _KpiCard(
                                label: 'Đã nhận ca',
                                value:
                                    '${dash?.confirmedApplicationsCount ?? 0}',
                                sub: '${dash?.offeredApplicationsCount ?? 0} đang chờ phản hồi lời mời',
                                icon: Icons.event_available_rounded,
                                color: AppColors.success,
                                bg: AppColors.successLight,
                              ),
                              _KpiCard(
                                label: 'Đã hoàn thành',
                                value:
                                    '${dash?.completedApplicationsCount ?? 0}',
                                sub: 'Tổng ${dash?.totalApplicationsCount ?? 0} đơn',
                                icon: Icons.verified_user_rounded,
                                color: AppColors.navy,
                                bg: AppColors.mist,
                              ),
                            ],
                          );
                        },
                      ),

                      const SizedBox(height: 22),

                      // Pending candidates preview
                      Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          const Text(
                            'Ứng viên chờ xử lý gần đây',
                            style: TextStyle(
                              fontSize: 16.5,
                              fontWeight: FontWeight.w800,
                              color: AppColors.textPrimary,
                            ),
                          ),
                          if (widget.onGoToCandidates != null)
                            TextButton(
                              onPressed: widget.onGoToCandidates,
                              child: const Text('Xem tất cả'),
                            ),
                        ],
                      ),
                      const SizedBox(height: 8),
                      if (dash == null || dash.recentPendingCandidates.isEmpty)
                        const Card(
                          child: Padding(
                            padding: EdgeInsets.all(16),
                            child: Row(
                              children: [
                                Icon(Icons.inbox_outlined,
                                    color: AppColors.textMuted),
                                SizedBox(width: 10),
                                Expanded(
                                  child: Text(
                                    'Hiện không có ứng viên nào đang chờ duyệt.',
                                  ),
                                ),
                              ],
                            ),
                          ),
                        )
                      else
                        ...dash.recentPendingCandidates.map(
                          (c) => Card(
                            margin: const EdgeInsets.only(bottom: 10),
                            child: ListTile(
                              onTap: () => Navigator.push(
                                context,
                                MaterialPageRoute(
                                  builder: (_) =>
                                      RecruiterCandidateDetailScreen(
                                    jobId: c.jobId,
                                    applicationId: c.applicationId,
                                  ),
                                ),
                              ),
                              leading: CircleAvatar(
                                backgroundColor: AppColors.sky,
                                foregroundImage: (c.avatarUrl != null &&
                                        c.avatarUrl!.isNotEmpty)
                                    ? CachedNetworkImageProvider(
                                        ApiClient.resolveMediaUrl(c.avatarUrl!),
                                      )
                                    : null,
                                onForegroundImageError: (c.avatarUrl != null &&
                                        c.avatarUrl!.isNotEmpty)
                                    ? (_, _) {}
                                    : null,
                                child: Text(
                                  c.fullName.isNotEmpty
                                      ? c.fullName[0].toUpperCase()
                                      : 'U',
                                  style: const TextStyle(
                                    color: AppColors.primary,
                                    fontWeight: FontWeight.w800,
                                  ),
                                ),
                              ),
                              title: Text(
                                c.fullName,
                                style: const TextStyle(fontWeight: FontWeight.w700),
                              ),
                              subtitle: Text(
                                '${c.jobTitle} • AI đạt ${c.matchedCriteriaCount}/${c.totalCriteriaCount} tiêu chí',
                                maxLines: 2,
                                overflow: TextOverflow.ellipsis,
                              ),
                              trailing: const Icon(Icons.chevron_right_rounded),
                            ),
                          ),
                        ),

                      const SizedBox(height: 18),

                      if (quota != null && quota.normalPostsRemaining < 2) ...[
                        Container(
                          margin: const EdgeInsets.only(bottom: 16),
                          padding: const EdgeInsets.all(12),
                          decoration: BoxDecoration(
                            color: AppColors.warningLight,
                            borderRadius: BorderRadius.circular(14),
                            border: Border.all(
                              color: AppColors.warning.withValues(alpha: 0.4),
                            ),
                          ),
                          child: Row(
                            children: [
                              const Icon(Icons.warning_amber_rounded,
                                  color: AppColors.warning),
                              const SizedBox(width: 10),
                              Expanded(
                                child: Text(
                                  'Sắp hết hạn mức đăng tin (${quota.normalPostsRemaining} tin thường còn lại).',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w700,
                                    color: AppColors.navy,
                                  ),
                                ),
                              ),
                              TextButton(
                                onPressed: () => Navigator.push(
                                  context,
                                  MaterialPageRoute(
                                    builder: (_) =>
                                        const RecruiterPackagesScreen(),
                                  ),
                                ),
                                child: const Text('Mua gói'),
                              ),
                            ],
                          ),
                        ),
                      ],
                      // Time range selector
                      Wrap(
                        spacing: 6,
                        runSpacing: 6,
                        crossAxisAlignment: WrapCrossAlignment.center,
                        children: [
                          const Text(
                            'Thống kê theo:',
                            style: TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w700,
                              color: AppColors.textSecondary,
                            ),
                          ),
                          for (final opt in const <(String, String)>[
                            ('today', 'Hôm nay'),
                            ('7d', '7 ngày'),
                            ('30d', '30 ngày'),
                          ])
                            ChoiceChip(
                              label: Text(opt.$2,
                                  style: const TextStyle(fontSize: 12)),
                              selected: _range == opt.$1,
                              onSelected: (_) {
                                if (_range == opt.$1) return;
                                setState(() => _range = opt.$1);
                                context
                                    .read<RecruiterProvider>()
                                    .fetchDashboard(range: opt.$1);
                              },
                            ),
                        ],
                      ),
                      if (dash != null && dash.weeklyTrends.isNotEmpty) ...[
                        const SizedBox(height: 10),
                        Card(
                          child: Padding(
                            padding: const EdgeInsets.all(14),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                const Text(
                                  'Xu hướng đơn ứng tuyển',
                                  style: TextStyle(
                                    fontSize: 14.5,
                                    fontWeight: FontWeight.w800,
                                  ),
                                ),
                                const SizedBox(height: 12),
                                SizedBox(
                                  height: 108,
                                  child: Stack(
                                    children: [
                                      Positioned(
                                        left: 0,
                                        right: 0,
                                        bottom: 20,
                                        child: Divider(
                                          height: 1,
                                          color: AppColors.rule,
                                        ),
                                      ),
                                      Positioned(
                                        left: 0,
                                        right: 0,
                                        bottom: 52,
                                        child: Divider(
                                          height: 1,
                                          color: AppColors.rule.withValues(alpha: 0.5),
                                        ),
                                      ),
                                      Builder(
                                    builder: (_) {
                                      final maxCount = dash.weeklyTrends
                                          .map((e) => e.count)
                                          .fold<int>(1, (a, b) => a > b ? a : b);
                                      final useScroll =
                                          dash.weeklyTrends.length > 7;
                                      Widget buildBar(RecruiterDashboardTrendDto t) {
                                        final h = maxCount > 0
                                            ? (t.count / maxCount) * 62
                                            : 0.0;
                                        return Column(
                                          mainAxisAlignment:
                                              MainAxisAlignment.end,
                                          children: [
                                            Text(
                                              '${t.count}',
                                              style: const TextStyle(
                                                fontSize: 11,
                                                fontWeight: FontWeight.w700,
                                                color: AppColors.primary,
                                              ),
                                            ),
                                            const SizedBox(height: 4),
                                            Container(
                                              width: 18,
                                              height: h < 4 ? 4 : h,
                                              decoration: BoxDecoration(
                                                color: t.count > 0
                                                    ? AppColors.primary
                                                    : AppColors.mist,
                                                borderRadius:
                                                    BorderRadius.circular(6),
                                              ),
                                            ),
                                            const SizedBox(height: 4),
                                            Text(
                                              t.dayLabel,
                                              maxLines: 1,
                                              overflow: TextOverflow.ellipsis,
                                              style: const TextStyle(
                                                fontSize: 10.5,
                                                color: AppColors.textSecondary,
                                              ),
                                            ),
                                          ],
                                        );
                                      }
                                      if (useScroll) {
                                        return SingleChildScrollView(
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
                        ),
                      ],
                      const SizedBox(height: 14),
                      // Recent Jobs preview
                      Row(
                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                        children: [
                          const Text(
                            'Tin tuyển dụng gần đây',
                            style: TextStyle(
                              fontSize: 16.5,
                              fontWeight: FontWeight.w800,
                              color: AppColors.textPrimary,
                            ),
                          ),
                          if (widget.onGoToJobs != null)
                            TextButton(
                              onPressed: widget.onGoToJobs,
                              child: const Text('Quản lý tin'),
                            ),
                        ],
                      ),
                      const SizedBox(height: 8),
                      if (dash == null || dash.recentJobs.isEmpty)
                        const Card(
                          child: Padding(
                            padding: EdgeInsets.all(16),
                            child: Text('Bạn chưa có tin tuyển dụng nào.'),
                          ),
                        )
                      else
                        ...dash.recentJobs.map(
                          (j) => Card(
                            margin: const EdgeInsets.only(bottom: 10),
                            child: ListTile(
                              onTap: () => Navigator.push(
                                context,
                                MaterialPageRoute(
                                  builder: (_) =>
                                      RecruiterJobDetailScreen(jobId: j.id),
                                ),
                              ).then((_) => _loadAll()),
                              title: Text(
                                j.title,
                                style: const TextStyle(fontWeight: FontWeight.w700),
                              ),
                              subtitle: Text(
                                '${j.totalApplications} ứng viên • ${DateFormatter.formatDate(j.createdAtUtc)}',
                              ),
                              trailing: StatusBadge(status: j.status),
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

class _KpiCard extends StatelessWidget {
  final String label;
  final String value;
  final String sub;
  final IconData icon;
  final Color color;
  final Color bg;

  const _KpiCard({
    required this.label,
    required this.value,
    required this.sub,
    required this.icon,
    required this.color,
    required this.bg,
  });

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Container(
                  padding: const EdgeInsets.all(7),
                  decoration: BoxDecoration(
                    color: bg,
                    borderRadius: BorderRadius.circular(10),
                  ),
                  child: Icon(icon, size: 18, color: color),
                ),
                const Spacer(),
                Text(
                  value,
                  style: TextStyle(
                    fontSize: 22,
                    fontWeight: FontWeight.w800,
                    color: color,
                  ),
                ),
              ],
            ),
            const Spacer(),
            Text(
              label,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(
                fontSize: 13,
                fontWeight: FontWeight.w700,
                color: AppColors.textPrimary,
              ),
            ),
            Text(
              sub,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(
                fontSize: 11,
                color: AppColors.textSecondary,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
