import 'package:campusjob_mobileapp/core/services/notification_navigation.dart';
import 'package:campusjob_mobileapp/screens/applications/application_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/applications/my_applications_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_candidate_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_candidates_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_job_detail_screen.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  final target = NotificationNavigationHelper.applicationTarget;
  test('legacy inbox offer and FCM string IDs open the exact application', () {
    for (final id in [119, '119']) {
      final screen = target({
        'notificationType': 'JOB_OFFER_RECEIVED',
        'jobId': 2,
        'applicationId': id,
      }, recruiter: false);
      expect((screen as ApplicationDetailScreen).applicationId, 119);
    }
  });
  test(
    'recruiter responses open the exact candidate, new applications keep the job',
    () {
      for (final type in [
        'OFFER_CONFIRMED',
        'OFFER_DECLINED',
        'AUTO_CANCELLED_CONFLICT',
        'AUTO_WITHDRAWN_CONFLICT',
        'APPLICATION_WITHDRAWN',
        'JOB_OFFER_EXPIRED',
      ]) {
        final screen =
            target({
                  'notificationType': type,
                  'jobId': '24',
                  'applicationId': '118',
                }, recruiter: true)
                as RecruiterCandidateDetailScreen;
        expect(screen.applicationId, 118);
        expect(screen.jobId, 24);
      }
      expect(
        target({
          'notificationType': 'NEW_APPLICATION',
          'jobId': 24,
          'applicationId': 118,
        }, recruiter: true),
        isA<RecruiterJobDetailScreen>(),
      );
    },
  );
  test(
    'expiry follows recipient, malformed or cross-role IDs stay within portal',
    () {
      expect(
        target({
          'notificationType': 'JOB_OFFER_EXPIRED',
          'applicationId': 119,
        }, recruiter: false),
        isA<ApplicationDetailScreen>(),
      );
      expect(
        target({
          'notificationType': 'JOB_OFFER_RECEIVED',
          'applicationId': -1,
        }, recruiter: false),
        isA<MyApplicationsScreen>(),
      );
      expect(
        target({
          'notificationType': 'OFFER_CONFIRMED',
          'jobId': 24,
        }, recruiter: false),
        isA<MyApplicationsScreen>(),
      );
      expect(
        target({
          'notificationType': 'JOB_OFFER_RECEIVED',
          'jobId': 2,
        }, recruiter: true),
        isA<RecruiterCandidatesScreen>(),
      );
      expect(
        target({
          'notificationType': 'HIGH_MATCH_JOB_ALERT',
          'jobId': 2,
        }, recruiter: false),
        isNull,
      );
    },
  );
}
