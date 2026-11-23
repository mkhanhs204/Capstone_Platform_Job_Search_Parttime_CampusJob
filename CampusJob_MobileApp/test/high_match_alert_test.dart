import 'dart:convert';
import 'package:campusjob_mobileapp/models/notification_model.dart';
import 'package:campusjob_mobileapp/models/preference_model.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('High-Match Alert Preferences & Notification Parsing', () {
    test('JobSeekerPreferencesDto defaults highMatchAlertEnabled to false and threshold to 80', () {
      final dto = JobSeekerPreferencesDto.fromJson({
        'jobSeekerId': 'js-1',
        'maxDistanceKm': 10.0,
        'weightDistance': 1.0,
        'weightSalary': 1.0,
        'weightCategory': 1.0,
        'weightSchedule': 1.5,
        'preferredCategories': [],
        'availableCategories': [],
      });

      expect(dto.highMatchAlertEnabled, isFalse);
      expect(dto.highMatchAlertThreshold, 80);
    });

    test('JobSeekerPreferencesDto parses explicit alert toggle and custom threshold', () {
      final dto = JobSeekerPreferencesDto.fromJson({
        'jobSeekerId': 'js-1',
        'maxDistanceKm': 15.0,
        'weightDistance': 1.0,
        'weightSalary': 1.0,
        'weightCategory': 1.0,
        'weightSchedule': 1.5,
        'highMatchAlertEnabled': true,
        'highMatchAlertThreshold': 85,
        'preferredCategories': [],
        'availableCategories': [],
      });

      expect(dto.highMatchAlertEnabled, isTrue);
      expect(dto.highMatchAlertThreshold, 85);
    });

    test('NotificationDto parses single high-match job alert JSON payload', () {
      final dto = NotificationDto.fromJson({
        'id': 77,
        'notificationType': 'HIGH_MATCH_JOB_ALERT',
        'title': 'Việc làm phù hợp 92%: Pha chế Part-time',
        'content': 'The Coffee House • 32.000đ/giờ • Cách 1.4 km',
        'isRead': false,
        'createdAtUtc': '2026-11-23T08:00:00Z',
        'payload': jsonEncode({
          'alertMode': 'single',
          'jobId': 42,
          'jobIds': [42],
          'minScore': 80,
          'matchScore': 92,
          'targetUrl': '#/jobs/42',
        }),
      });

      expect(dto.isHighMatchAlert, isTrue);
      expect(dto.alertMode, 'single');
      expect(dto.jobId, 42);
      expect(dto.jobIds, [42]);
      expect(dto.minScore, 80);
      expect(dto.targetUrl, '#/jobs/42');
    });

    test('NotificationDto parses grouped digest alert JSON payload', () {
      final dto = NotificationDto.fromJson({
        'id': 78,
        'notificationType': 'HIGH_MATCH_JOB_ALERT',
        'title': 'Có 3 việc làm mới phù hợp > 85%',
        'content': 'Nổi bật: Pha chế (92%), Gia sư (88%) và 1 việc khác.',
        'isRead': false,
        'createdAtUtc': '2026-11-23T08:05:00Z',
        'payload': jsonEncode({
          'alertMode': 'digest',
          'jobId': 101,
          'jobIds': [101, 105, 112],
          'minScore': 85,
          'targetUrl': '#/jobs?tab=matching&minScore=85&alertJobs=101,105,112',
        }),
      });

      expect(dto.isHighMatchAlert, isTrue);
      expect(dto.alertMode, 'digest');
      expect(dto.jobIds, [101, 105, 112]);
      expect(dto.minScore, 85);
      expect(dto.targetUrl, '#/jobs?tab=matching&minScore=85&alertJobs=101,105,112');
    });
  });
}
