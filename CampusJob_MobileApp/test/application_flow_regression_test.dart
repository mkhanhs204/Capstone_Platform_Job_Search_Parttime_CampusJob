import 'dart:async';

import 'package:campusjob_mobileapp/core/constants/api_endpoints.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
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
}
