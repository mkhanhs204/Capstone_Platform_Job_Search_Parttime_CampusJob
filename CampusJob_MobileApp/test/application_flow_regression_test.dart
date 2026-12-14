import 'dart:async';

import 'package:campusjob_mobileapp/core/constants/api_endpoints.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/providers/job_provider.dart';
import 'package:campusjob_mobileapp/screens/applications/application_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/applications/my_applications_screen.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

Map<String, dynamic> row(int id, [int status = 0]) => {
  'id': id,
  'applicationId': id,
  'jobTitle': 'JOB-$id',
  'companyName': 'CampusHub',
  'jobId': id,
  'jobTimeSlotId': id,
  'jobType': 1,
  'status': status,
  'workDate': '2026-12-16',
  'startTime': '08:00:00',
  'endTime': '12:00:00',
  'appliedAtUtc': '2026-12-14T10:00:00Z',
};

Dio stub(FutureOr<dynamic> Function(RequestOptions) reply) {
  final dio = Dio();
  dio.interceptors.add(
    InterceptorsWrapper(
      onRequest: (r, h) async {
        final data = await reply(r);
        if (data == null) {
          h.reject(
            DioException.connectionError(requestOptions: r, reason: 'offline'),
          );
          return;
        }
        h.resolve(Response(requestOptions: r, statusCode: 200, data: data));
      },
    ),
  );
  return dio;
}

Widget ui(ApplicationProvider p, Widget child) => ChangeNotifierProvider.value(
  value: p,
  child: MaterialApp(home: child),
);

void main() {
  const detail = ApplicationDetailScreen(applicationId: 202);
  for (final logout in [false, true]) {
    testWidgets(
      'Ignore late detail after switching ${logout ? "account" : "application"}',
      (t) async {
        final gate = Completer<void>();
        var sent = false;
        final p = ApplicationProvider(
          dio: stub((r) async {
            if (r.path == ApiEndpoints.applicationDetail(101)) {
              sent = true;
              await gate.future;
              return row(101);
            }
            return row(202);
          }),
        );
        await t.pumpWidget(ui(p, const SizedBox()));
        unawaited(p.fetchApplicationDetail(101));
        await t.pump(const Duration(milliseconds: 10));
        expect(sent, isTrue);
        if (logout) p.clearState();
        await t.pumpWidget(ui(p, detail));
        await t.pumpAndSettle();
        expect(find.text('JOB-202'), findsOneWidget);
        gate.complete();
        await t.pump(const Duration(milliseconds: 10));
        await t.pumpAndSettle();
        expect(p.selectedApplication?.id, 202);
        expect(find.text('JOB-101'), findsNothing);
        expect(find.text('JOB-202'), findsOneWidget);
      },
    );
  }
  testWidgets(
    'Retry detail after network failure and reject mismatched payload',
    (t) async {
      var calls = 0;
      final p = ApplicationProvider(
        dio: stub(
          (_) => switch (++calls) {
            1 => null,
            2 => row(101),
            _ => row(202),
          },
        ),
      );
      await t.pumpWidget(ui(p, detail));
      await t.pumpAndSettle();
      for (var i = 0; i < 2; i++) {
        expect(find.byType(CircularProgressIndicator), findsNothing);
        expect(find.text('Rút đơn ứng tuyển'), findsNothing);
        await t.tap(find.text('Thử lại'));
        await t.pumpAndSettle();
      }
      expect(find.text('JOB-202'), findsOneWidget);
    },
  );
  testWidgets('Network failure and empty inbox have different states', (
    t,
  ) async {
    var offline = true;
    final p = ApplicationProvider(
      dio: stub(
        (r) => offline && r.path == ApiEndpoints.myApplications
            ? null
            : {'items': []},
      ),
    );
    await t.pumpWidget(ui(p, const MyApplicationsScreen()));
    await t.pumpAndSettle();
    expect(find.text('Chưa tải được danh sách đơn'), findsOneWidget);
    expect(find.text('Chưa có đơn ứng tuyển'), findsNothing);
    expect(p.offersError, isNull);
    offline = false;
    await t.tap(find.text('Thử lại'));
    await t.pumpAndSettle();
    expect(find.text('Chưa có đơn ứng tuyển'), findsOneWidget);
  });

  testWidgets(
    'Refresh both details and inbox after accepting on another device',
    (t) async {
      var status = 1;
      final p = ApplicationProvider(
        dio: stub((r) {
          final data = {
            ...row(202, status),
            'canConfirm': status == 1,
            'canDecline': status == 1,
          };
          if (r.path == ApiEndpoints.myOffers ||
              r.path == ApiEndpoints.myApplications) {
            return {
              'items': [data],
            };
          }
          return data;
        }),
      );
      await t.pumpWidget(ui(p, detail));
      await t.pumpAndSettle();
      expect(find.text('Bạn nhận được lời mời làm việc!'), findsOneWidget);
      t.binding.handleAppLifecycleStateChanged(AppLifecycleState.inactive);
      status = 2;
      t.binding.handleAppLifecycleStateChanged(AppLifecycleState.resumed);
      await t.pumpAndSettle();
      expect(p.selectedApplication?.status, 'CONFIRMED');
      expect(p.offers.single.status, 'CONFIRMED');
      expect(p.applications.single.status, 'CONFIRMED');
      expect(find.text('Bạn nhận được lời mời làm việc!'), findsNothing);
    },
  );

  test(
    'Ignore slow PENDING response after switching filter to CONFIRMED',
    () async {
      final sent = Completer<void>(), gate = Completer<void>();
      final p = ApplicationProvider(
        dio: stub((r) async {
          if (r.queryParameters['status'] == 'PENDING') {
            sent.complete();
            await gate.future;
            return {
              'items': [row(101)],
            };
          }
          return {
            'items': [row(202, 2)],
          };
        }),
      );
      final old = p.fetchMyApplications(statusFilter: 'PENDING');
      await sent.future.timeout(const Duration(seconds: 2));
      await p.fetchMyApplications(statusFilter: 'CONFIRMED');
      gate.complete();
      await old;
      expect(p.applications.single.id, 202);
      expect(p.statusFilter, 'CONFIRMED');
      expect(p.isLoading, isFalse);
      expect(p.applicationsError, isNull);
    },
  );

  test(
    'All three inboxes include page two and use the correct query fields',
    () async {
      final calls = <String>[];
      final dio = stub((r) {
        final isSaved = r.path == ApiEndpoints.savedJobs;
        final page = r.queryParameters[isSaved ? 'page' : 'pageNumber'] as int;
        final size = r.queryParameters['pageSize'] as int;
        calls.add('${r.path}-$page');
        return {
          'pageNumber': page,
          'pageSize': size,
          'totalCount': size + 1,
          'items': List.generate(page == 1 ? size : 1, (i) {
            final id = (page - 1) * size + i + 1;
            return isSaved ? {'jobId': id, 'status': 'OPEN'} : row(id, 1);
          }),
        };
      });
      final p = ApplicationProvider(dio: dio);
      final jobs = JobProvider(dio: dio);
      await Future.wait([
        p.fetchMyApplications(),
        p.fetchMyOffers(),
        jobs.fetchSavedJobs(),
      ]);
      expect(p.applications.last.id, 51);
      expect(p.offers.last.applicationId, 31);
      expect(jobs.savedJobs.last.id, 51);
      expect(jobs.isJobSaved(51), isTrue);
      expect(calls.length, 6);
    },
  );

  test(
    'Job-specific history ignores inbox status and preserves it after refresh',
    () async {
      final queries = <Map<String, dynamic>>[];
      final p = ApplicationProvider(
        dio: stub((r) {
          queries.add(r.queryParameters);
          if (r.queryParameters['jobId'] == 202) {
            final first = r.queryParameters['pageNumber'] == 1;
            return {
              'items': [
                if (first) {...row(111), 'jobId': 202} else row(202),
              ],
              'hasNextPage': first,
            };
          }
          return {
            'items': [row(101, 2)],
          };
        }),
      );
      await p.fetchMyApplications(statusFilter: 'CONFIRMED');
      await p.fetchJobApplications(202);
      expect(p.applicationsForJob(202)?.map((a) => a.id), [111, 202]);
      expect(p.applicationsForJob(101), isNull);
      expect(queries[1].containsKey('status'), isFalse);
      expect(p.applications.single.id, 101);
      await p.refreshApplications();
      expect(queries.last['status'], 'CONFIRMED');
      p.clearState();
      expect(p.applicationsForJob(202), isNull);
    },
  );

  test(
    'Discard incomplete page sequences on failure or session reset',
    () async {
      final second = Completer<void>(), gate = Completer<void>();
      var offline = true;
      final p = ApplicationProvider(
        dio: stub((r) async {
          if (r.queryParameters['pageNumber'] == 1) {
            return {
              'items': [row(101)],
              'totalPages': 2,
            };
          }
          if (offline) return null;
          second.complete();
          await gate.future;
          return {
            'items': [row(202)],
            'totalPages': 2,
          };
        }),
      );
      await p.fetchMyApplications();
      expect(p.applicationsError, isNotNull);
      expect(p.applications, isEmpty);
      offline = false;
      final pending = p.fetchMyApplications();
      await second.future.timeout(const Duration(seconds: 2));
      p.clearState();
      gate.complete();
      await pending;
      expect(p.applications, isEmpty);
      expect(p.applicationsError, isNull);
    },
  );
}
