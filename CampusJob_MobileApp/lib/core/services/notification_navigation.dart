import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../models/notification_model.dart';
import '../../providers/auth_provider.dart';
import '../../screens/applications/application_detail_screen.dart';
import '../../screens/applications/my_applications_screen.dart';
import '../../screens/recruiter/recruiter_candidate_detail_screen.dart';
import '../../screens/jobs/job_detail_screen.dart';
import '../../screens/jobs/job_discovery_screen.dart';
import '../../screens/map/job_map_explorer_screen.dart';
import '../../screens/notifications/notifications_screen.dart';
import '../../screens/profile/profile_workspace_screen.dart';
import '../../screens/recruiter/recruiter_candidates_screen.dart';
import '../../screens/recruiter/recruiter_job_detail_screen.dart';

/// Global navigator key để điều hướng trực tiếp khi người dùng chạm vào
/// Local Notification hoặc FCM Push Notification ngoài màn hình điện thoại.
final GlobalKey<NavigatorState> rootNavigatorKey = GlobalKey<NavigatorState>();

class NotificationNavigationHelper {
  static void openFromNotification(
    BuildContext context,
    NotificationDto notification,
  ) {
    openFromDataMap(
      Navigator.of(context),
      {
        if (notification.payload != null) ...notification.payload!,
        if (notification.targetUrl != null) 'targetUrl': notification.targetUrl,
        if (notification.type != null) 'notificationType': notification.type,
        if (notification.title.isNotEmpty) 'title': notification.title,
        if (notification.content.isNotEmpty) 'content': notification.content,
      },
      fallbackToNotifications: false,
    );
  }

  /// Prefer structured IDs over URLs, including for notifications created before deep links.
  static Widget? applicationTarget(Map<String, dynamic> data, {required bool recruiter}) {
    final type = (data['notificationType'] ?? data['eventType'] ?? '').toString().trim().toUpperCase();
    final job = _parseInt(data['jobId']);
    final rawId = data['applicationId'];
    final id = rawId is int || rawId is String ? int.tryParse(rawId.toString()) : null;
    const results = {
      'APPLICATION_REJECTED', 'APPLICATION_NO_SHOW',
      'SHIFT_COMPLETED', 'APPLICATION_COMPLETED',
    };
    if (!recruiter && results.contains(type)) {
      return id != null && id > 0
          ? ApplicationDetailScreen(applicationId: id)
          : const MyApplicationsScreen();
    }
    // Ca 2 không thành: mở bản đồ tại ca 1 để tìm ca 2 khác.
    if (!recruiter && type == 'PAIR_SECONDARY_ENDED') {
      final map = _journeyTarget(data);
      if (map != null) return map;
    }
    // Cặp ca: báo kết quả và trùng lịch đều mở đơn được nhắc tới.
    const pairs = {
      'PAIR_PRIMARY_ENDED', 'PAIR_SECONDARY_ENDED', 'PAIR_SCHEDULE_CONFLICT',
    };
    if (!recruiter && pairs.contains(type)) {
      return id != null && id > 0
          ? ApplicationDetailScreen(applicationId: id)
          : const MyApplicationsScreen();
    }
    const responses = {
      'APPLICATION_WITHDRAWN', 'OFFER_CONFIRMED', 'OFFER_DECLINED',
      'AUTO_CANCELLED_CONFLICT', 'AUTO_WITHDRAWN_CONFLICT',
    };
    final expired = type == 'JOB_OFFER_EXPIRED' || type == 'APPLICATION_OFFER_EXPIRED';
    // Lời mời mới và lời nhắc trước hạn đều mở thẳng lời mời.
    final received = type == 'JOB_OFFER_RECEIVED' || type == 'APPLICATION_OFFERED' ||
        type == 'JOB_OFFER_REMINDER' || type == 'OFFER_REMINDER';
    if (expired || received || responses.contains(type) || type == 'NEW_APPLICATION') {
      if (recruiter) {
        if (received || job == null || job <= 0) return const RecruiterCandidatesScreen();
        if (type != 'NEW_APPLICATION' && id != null && id > 0) {
          return RecruiterCandidateDetailScreen(jobId: job, applicationId: id);
        }
        return RecruiterJobDetailScreen(jobId: job);
      }
      if ((expired || received) && id != null && id > 0) {
        return ApplicationDetailScreen(applicationId: id);
      }
      return MyApplicationsScreen(initialTabIndex: received ? 1 : 0);
    }
    return null;
  }

  static final RegExp _shiftRef = RegExp(r'^(slot|recurring):[1-9]\d*$');

  /// Đọc `journeyJob` và `journeyShift` trong đường dẫn của web; không bao giờ có tọa độ.
  static Widget? _journeyTarget(Map<String, dynamic> data) {
    final url = (data['targetUrl'] ?? data['url'])?.toString() ?? '';
    final query = Uri.tryParse(url)?.queryParameters;
    final job = int.tryParse(query?['journeyJob'] ?? '');
    if (job == null || job <= 0) return null;
    final shift = query?['journeyShift'] ?? '';
    return JobMapExplorerScreen(
      initialJourneyJobId: job,
      initialShiftRef: _shiftRef.hasMatch(shift) ? shift : null,
    );
  }

  static void openFromDataMap(
    NavigatorState? nav,
    Map<String, dynamic> data, {
    bool fallbackToNotifications = true,
  }) {
    if (nav == null) return;

    final user = nav.context.read<AuthProvider>().currentUser;
    if (user == null || !user.isAllowedLoginRole) return;
    if (data['recipientUserId'] != null && data['recipientUserId'].toString() != user.id) return;
    final application = applicationTarget(data, recruiter: user.isRecruiter);
    if (application != null) {
      nav.push(MaterialPageRoute(builder: (_) => application));
      return;
    }

    final alertMode = data['alertMode']?.toString().toLowerCase();
    final notifType = data['notificationType']?.toString().toUpperCase() ?? '';
    final titleLower = (data['title'] ?? '').toString().toLowerCase();
    final contentLower = (data['content'] ?? data['body'] ?? '').toString().toLowerCase();
    final minScore = _parseInt(data['minScore']);
    final jobIds = _parseIntList(data['jobIds'] ?? data['alertJobs']);
    final jobId = _parseInt(data['jobId']);
    final targetUrl = (data['targetUrl'] ?? data['url'])?.toString() ?? '';

    final isReviewReminderForRecruiter =
        notifType == 'POST_JOB_REVIEW_REMINDER' ||
        titleLower.contains('nhắc nhở đánh giá');

    if (!isReviewReminderForRecruiter &&
        (notifType == 'CANDIDATE_REVIEW_RECEIVED' ||
            targetUrl.contains('tab=reviews') ||
            titleLower.contains('đánh giá') ||
            contentLower.contains('về đánh giá'))) {
      nav.push(
        MaterialPageRoute(
          builder: (_) => const ProfileWorkspaceScreen(initialTab: 1),
        ),
      );
      return;
    }

    // 1. Digest (nhiều việc làm cùng vượt ngưỡng) -> Mở trang Tìm việc lọc sẵn > minScore + badge Mới
    if (alertMode == 'digest' ||
        (minScore != null && jobIds.length >= 2) ||
        targetUrl.contains('minScore=')) {
      final resolvedMinScore = minScore ?? _extractQueryInt(targetUrl, 'minScore') ?? 80;
      final resolvedAlertIds = jobIds.isNotEmpty
          ? jobIds
          : _extractQueryIntList(targetUrl, 'alertJobs');
      nav.push(
        MaterialPageRoute(
          builder: (_) => JobDiscoveryScreen(
            initialMatchingMinScore: resolvedMinScore.toDouble(),
            initialAlertJobIds: resolvedAlertIds,
          ),
        ),
      );
      return;
    }

    // 2. Recruiter application / job notifications -> Mở màn hình chi tiết tin / ứng viên của NTD
    final isRecruiterTarget = user.isRecruiter &&
        (targetUrl.startsWith('/r/job/') || targetUrl.startsWith('/r/candidates') || jobId != null);
    final resolvedJobId = jobId ?? _extractJobIdFromUrl(targetUrl);

    if (isRecruiterTarget) {
      if (resolvedJobId != null && resolvedJobId > 0) {
        nav.push(
          MaterialPageRoute(
            builder: (_) => RecruiterJobDetailScreen(jobId: resolvedJobId),
          ),
        );
        return;
      }
      nav.push(
        MaterialPageRoute(builder: (_) => const RecruiterCandidatesScreen()),
      );
      return;
    }

    // 3. Single job alert (Job Seeker) -> Mở thẳng trang Chi tiết công việc
    if (resolvedJobId != null && resolvedJobId > 0) {
      nav.push(
        MaterialPageRoute(
          builder: (_) => JobDetailScreen(jobId: resolvedJobId),
        ),
      );
      return;
    }

    if (fallbackToNotifications) {
      nav.push(MaterialPageRoute(builder: (_) => const NotificationsScreen()));
    }
  }

  static int? _parseInt(dynamic value) {
    if (value == null) return null;
    if (value is int) return value;
    if (value is num) return value.toInt();
    return int.tryParse(value.toString().trim());
  }

  static List<int> _parseIntList(dynamic value) {
    if (value == null) return const [];
    if (value is List) {
      return value
          .map(_parseInt)
          .whereType<int>()
          .where((id) => id > 0)
          .toList();
    }
    if (value is String && value.trim().isNotEmpty) {
      return value
          .split(',')
          .map((s) => int.tryParse(s.trim()))
          .whereType<int>()
          .where((id) => id > 0)
          .toList();
    }
    return const [];
  }

  static int? _extractJobIdFromUrl(String url) {
    final match = RegExp(r'/(?:r/)?jobs?/(\d+)').firstMatch(url);
    return match != null ? int.tryParse(match.group(1)!) : null;
  }

  static int? _extractQueryInt(String url, String key) {
    final match = RegExp('$key=(\\d+)').firstMatch(url);
    return match != null ? int.tryParse(match.group(1)!) : null;
  }

  static List<int> _extractQueryIntList(String url, String key) {
    final match = RegExp('$key=([0-9,]+)').firstMatch(url);
    if (match == null) return const [];
    return _parseIntList(match.group(1));
  }
}
