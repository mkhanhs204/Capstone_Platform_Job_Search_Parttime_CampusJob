import 'dart:io';

import 'package:campusjob_mobileapp/providers/schedule_provider.dart';
import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';

class _StubAdapter implements HttpClientAdapter {
  final Future<ResponseBody> Function(RequestOptions options) handler;
  _StubAdapter(this.handler);

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<List<int>>? requestStream,
    Future<void>? cancelFuture,
  ) =>
      handler(options);

  @override
  void close({bool force = false}) {}
}

void main() {
  group('Medium & Low Mobile fixes (M-FE-3, M-FE-4, M-FE-5, L-FE-1, L-FE-2)', () {
    test('L-FE-1: ScheduleProvider sorts specificBusyDates by busyDate then startTime', () async {
      final dio = Dio(BaseOptions(baseUrl: 'http://test.local/api'));
      dio.httpClientAdapter = _StubAdapter((options) async {
        if (options.method == 'GET' && options.path.contains('/schedule')) {
          return ResponseBody.fromString(
            '''
            {
              "jobSeekerId": "js-1",
              "availableGridSlots": [],
              "weeklySchedule": [],
              "specificBusyDates": [
                {"id": 1, "busyDate": "2026-11-26", "timeSlotId": 10, "startTime": "14:00", "endTime": "16:00", "note": "Chiều"}
              ]
            }
            ''',
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          );
        }
        return ResponseBody.fromString(
          '{"id": 2, "busyDate": "2026-11-26", "timeSlotId": 11, "startTime": "08:00", "endTime": "10:00", "note": "Sáng"}',
          201,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      final provider = ScheduleProvider(dio: dio);
      await provider.fetchMySchedule();
      final ok = await provider.addSpecificBusyDate(
        busyDate: '2026-11-26',
        startTime: '08:00',
        endTime: '10:00',
        note: 'Sáng',
      );
      expect(ok, isTrue);
      final dates = provider.scheduleOverview!.specificBusyDates;
      expect(dates.length, 2);
      expect(dates[0].startTime, '08:00');
      expect(dates[1].startTime, '14:00');
    });

    test('M-FE-3, M-FE-4, M-FE-5, L-FE-1, L-FE-2 source contract verification', () {
      final recruiterDetail =
          File('lib/screens/recruiter/recruiter_job_detail_screen.dart')
              .readAsStringSync();
      expect(recruiterDetail, contains('bool isSubmitting = false'));
      expect(recruiterDetail, contains('String? modalError'));
      expect(recruiterDetail, contains('fetchJobCriteriaManagement'));
      expect(recruiterDetail, contains("lockReason"));

      final discovery =
          File('lib/screens/jobs/job_discovery_screen.dart').readAsStringSync();
      expect(discovery, contains('initialShowMatching'));
      expect(discovery, contains('jobProvider.matchingError'));
      expect(discovery, contains('jobProvider.totalCount'));

      final home =
          File('lib/screens/home/home_screen.dart').readAsStringSync();
      expect(home, contains('initialShowMatching: true'));
      expect(home, contains('jobProvider.matchingError'));

      final jobCard = File('lib/widgets/job_card.dart').readAsStringSync();
      expect(jobCard, contains('job.scoreExplanation != null'));
      expect(jobCard, contains('Khoảng cách'));

      final weekly =
          File('lib/screens/schedule/weekly_schedule_screen.dart')
              .readAsStringSync();
      expect(weekly, contains('PopScope'));
      expect(weekly, contains('appProvider?.errorMessage'));
      expect(weekly, contains('seenLockedKeys'));

      final prefs = File('lib/screens/schedule/preferences_screen.dart')
          .readAsStringSync();
      expect(prefs, contains('PopScope'));
      expect(prefs, contains('_distanceSliderMax'));
      expect(prefs, contains('_weightSchedule = 1.0'));
    });
  });
}
