import 'package:campusjob_mobileapp/screens/map/job_map_explorer_screen.dart';
import 'package:campusjob_mobileapp/core/services/notification_navigation.dart';
import 'package:campusjob_mobileapp/screens/applications/application_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/applications/my_applications_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_candidate_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_candidates_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_job_detail_screen.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  final target = NotificationNavigationHelper.applicationTarget;
  test(
    'Seeker outcomes use the application even for a closed or hidden job',
    () {
      for (final type in [
        'APPLICATION_REJECTED',
        'APPLICATION_NO_SHOW',
        'SHIFT_COMPLETED',
        'APPLICATION_COMPLETED',
      ]) {
        for (final id in [119, '119']) {
          final screen = target({
            'notificationType': type,
            'applicationId': id,
            'jobId': 2,
            'targetUrl': '/job/2',
          }, recruiter: false);
          expect((screen as ApplicationDetailScreen).applicationId, 119);
        }
        for (final id in [null, 0, -1, 'invalid', 4.5]) {
          final fallback = target({
            'eventType': type,
            'applicationId': id,
            'jobId': 2,
          }, recruiter: false);
          expect((fallback as MyApplicationsScreen).initialTabIndex, 0);
        }
        expect(
          target({
            'eventType': type,
            'applicationId': 119,
            'jobId': 2,
          }, recruiter: true),
          isNot(isA<ApplicationDetailScreen>()),
        );
      }
    },
  );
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
  test('offer reminders open the exact application', () {
    for (final type in ['JOB_OFFER_REMINDER', 'OFFER_REMINDER']) {
      final screen = target({
        'notificationType': type,
        'applicationId': '119',
      }, recruiter: false);
      expect((screen as ApplicationDetailScreen).applicationId, 119);
    }
  });
  test('shift pair notices open the application they name', () {
    for (final type in [
      'PAIR_PRIMARY_ENDED',
      'PAIR_SECONDARY_ENDED',
      'PAIR_SCHEDULE_CONFLICT',
    ]) {
      final screen = target({
        'notificationType': type,
        'applicationId': '119',
        'jobId': '7',
      }, recruiter: false);
      expect((screen as ApplicationDetailScreen).applicationId, 119);
    }
  });
  test('second shift that fell through opens the map on the first shift', () {
    final data = {
      'notificationType': 'PAIR_SECONDARY_ENDED',
      'applicationId': '119',
      'jobId': '7',
      'targetUrl': '/jobs?view=map&journeyJob=7&journeyShift=recurring%3A4',
    };
    final screen = target(data, recruiter: false) as JobMapExplorerScreen;
    expect(screen.initialJourneyJobId, 7);
    expect(screen.initialShiftRef, 'recurring:4');
    expect(target(data, recruiter: true), isNot(isA<JobMapExplorerScreen>()));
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
