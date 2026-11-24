import 'dart:async';
import 'package:campusjob_mobileapp/core/utils/date_formatter.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/providers/job_provider.dart';
import 'package:campusjob_mobileapp/providers/schedule_provider.dart';
import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';

class _StubAdapter implements HttpClientAdapter {
  _StubAdapter(this._handler);
  final Future<ResponseBody> Function(RequestOptions options) _handler;

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<List<int>>? requestStream,
    Future<void>? cancelFuture,
  ) =>
      _handler(options);

  @override
  void close({bool force = false}) {}
}

ResponseBody _jsonResponse(String body, {int statusCode = 200}) {
  return ResponseBody.fromString(
    body,
    statusCode,
    headers: {
      Headers.contentTypeHeader: [Headers.jsonContentType],
    },
  );
}

void main() {
  group('High-priority Mobile fixes (H-FE-3, H-FE-6, H-FE-8)', () {
    test('H-FE-6: DateFormatter.formatShiftDuration returns empty string when start and end are null/empty', () {
      expect(DateFormatter.formatShiftDuration(null, null), '');
      expect(DateFormatter.formatShiftDuration('', '  '), '');
      expect(DateFormatter.formatShiftDuration('08:00:00', '12:00:00'), '08:00 - 12:00');
    });

    test('H-FE-3: ScheduleProvider.saveWeeklySchedule parses JSON Array response and updates scheduleOverview.weeklySchedule', () async {
      final dio = Dio();
      dio.httpClientAdapter = _StubAdapter((options) async {
        if (options.method == 'GET') {
          return _jsonResponse('''
          {
            "jobSeekerId": "js-1",
            "availableGridSlots": [
              {"timeSlotId": 1, "startTime": "00:00:00", "endTime": "01:00:00"},
              {"timeSlotId": 2, "startTime": "01:00:00", "endTime": "02:00:00"}
            ],
            "weeklySchedule": [],
            "specificBusyDates": []
          }
          ''');
        }
        // Backend PUT /api/job-seekers/me/schedule/weekly returns JSON Array
        return _jsonResponse('''
        [
          {
            "dayOfWeek": "MONDAY",
            "busySlots": [
              {"timeSlotId": 1, "startTime": "00:00:00", "endTime": "01:00:00"}
            ]
          }
        ]
        ''');
      });

      final provider = ScheduleProvider(dio: dio);
      await provider.fetchMySchedule();
      provider.setSlotBusy('MONDAY', 1, true);
      final saved = await provider.saveWeeklySchedule();

      expect(saved, isTrue);
      expect(provider.scheduleOverview?.weeklySchedule.length, 1);
      expect(provider.scheduleOverview?.weeklySchedule.first.dayOfWeek, 'MONDAY');
      expect(provider.scheduleOverview?.weeklySchedule.first.busySlots.first.timeSlotId, 1);
      expect(provider.scheduleOverview?.availableGridSlots.length, 2);
    });

    test('H-FE-8: JobProvider respects server isSaved=false on refresh and drops stale responses after clearState()', () async {
      final staleCompleter = Completer<ResponseBody>();
      int featuredCalls = 0;

      final dio = Dio();
      dio.httpClientAdapter = _StubAdapter((options) async {
        if (options.path.contains('featured')) {
          featuredCalls++;
          if (featuredCalls == 1) {
            return _jsonResponse('''
            [
              {"id": 10, "title": "Barista", "companyName": "Cafe", "address": "HN", "salaryPerHour": 30000, "isSaved": true}
            ]
            ''');
          }
          return _jsonResponse('''
          [
            {"id": 10, "title": "Barista", "companyName": "Cafe", "address": "HN", "salaryPerHour": 30000, "isSaved": false}
          ]
          ''');
        }
        if (options.path.contains('matching-jobs')) {
          return staleCompleter.future;
        }
        return _jsonResponse('[]');
      });

      final provider = JobProvider(dio: dio);
      await provider.fetchFeaturedJobs();
      expect(provider.isJobSaved(10), isTrue);

      // Server now reports isSaved=false (e.g., unsaved on Web) -> must NOT resurrect true from cache
      await provider.fetchFeaturedJobs();
      expect(provider.isJobSaved(10), isFalse);
      expect(provider.featuredJobs.first.isSaved, isFalse);

      // Start matching request under session A, then clearState() for account switch -> late response must be dropped
      final matchingFuture = provider.fetchMatchingJobs();
      provider.clearState();
      staleCompleter.complete(_jsonResponse('''
      [
        {"jobId": 99, "title": "Private A Match", "companyName": "Co", "matchScore": 95}
      ]
      '''));
      await matchingFuture;
      expect(provider.matchingJobs, isEmpty);
    });

    test('H-FE-8: ApplicationProvider drops late fetchMyApplications response after clearState()', () async {
      final completer = Completer<ResponseBody>();
      final dio = Dio();
      dio.httpClientAdapter = _StubAdapter((_) => completer.future);

      final provider = ApplicationProvider(dio: dio);
      final req = provider.fetchMyApplications();
      provider.clearState();
      completer.complete(_jsonResponse('''
      {
        "items": [
          {"id": 501, "jobId": 10, "jobTitle": "Secret App A", "companyName": "Co", "status": "PENDING"}
        ]
      }
      '''));
      await req;

      expect(provider.applications, isEmpty);
    });
  });
}
