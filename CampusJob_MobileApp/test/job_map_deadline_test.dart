import 'package:campusjob_mobileapp/core/services/job_discovery_api.dart';
import 'package:campusjob_mobileapp/models/journey_models.dart';
import 'package:campusjob_mobileapp/providers/job_map_discovery_provider.dart';
import 'package:campusjob_mobileapp/widgets/map/journey_planner_sheet.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  late JobMapDiscoveryProvider map;
  late List<RequestOptions> calls;
  setUp(() {
    calls = [];
    final dio = Dio();
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) {
          calls.add(options);
          handler.resolve(
            Response(
              requestOptions: options,
              statusCode: 200,
              data: <String, dynamic>{'results': []},
            ),
          );
        },
      ),
    );
    map = JobMapDiscoveryProvider(api: JobDiscoveryApi(dio: dio))
      ..setJourneyWorkDate('2026-12-16')
      ..setJourneyDepartTime('19:00')
      ..setJourneyOrigin(const JourneyOriginDraft(
          latitude: 21.00500,
          longitude: 105.84500,
          label: 'ĐH Bách khoa',
          source: 'campus',
        ))
      ..toggleJourneyAfterShift();
    map.updateJourneyAfterShift(
      map.journeyAfterShift!.copyWith(
        destination: const JourneyOriginDraft(
          latitude: 21.04,
          longitude: 105.78,
          label: 'Nhà',
          source: 'map-pin',
        ),
      ),
    );
    addTearDown(map.dispose);
  });

  for (final reverse in [false, true]) {
    test(
      'overnight job #22 sends next-day local time, reverse=$reverse',
      () async {
        // Chiều về nhà dùng "về trước mấy giờ"; chiều đến trường dùng hạn đến.
        if (reverse) {
          map.reverseJourneyDirection();
          map.setJourneyDeadline('07:00');
        } else {
          map.updateJourneyAfterShift(
              map.journeyAfterShift!.copyWith(homeBy: '01:00'));
        }
        await map.evaluateJourneyNow(extraJobIds: [22]);
        expect(map.journeyError, isNull);
        expect(calls.single.path, '/journeys/evaluate');
        final body = calls.single.data;
        expect(body['workDate'], '2026-12-16');
        expect(body['departTime'], '19:00:00');
        expect(
          body['afterShift']['direction'],
          reverse ? 'home-to-school' : 'school-to-home',
        );
        expect(body['afterShift']['mustArriveByAt'],
            reverse ? '2026-12-17T07:00:00' : '2026-12-17T01:00:00');
        expect(map.journeyIsStale, isFalse);
        if (!reverse) return;
        map.setJourneyDeadline('07:00', date: '2026-12-16');
        expect(map.journeyIsStale, isTrue);
        await map.evaluateJourneyNow(extraJobIds: [22]);
        expect(map.journeyError, contains('sau giờ xuất phát'));
        expect(calls, hasLength(1));
      },
    );
  }

  test(
    'later time defaults to same day, explicit tomorrow remains valid',
    () async {
      map.reverseJourneyDirection();
      map.setJourneyDeadline('22:30');
      expect(map.journeyDeadline, '2026-12-16T22:30:00');
      map.setJourneyDeadline('22:30', date: '2026-12-17');
      await map.evaluateJourneyNow(extraJobIds: [22]);
      expect(
        calls.single.data['afterShift']['mustArriveByAt'],
        '2026-12-17T22:30:00',
      );
      map.setJourneyWorkDate('2026-12-18');
      expect(map.journeyDeadline, isNull);
      map.setJourneyDeadline('07:00');
      map.reverseJourneyDirection();
      expect(map.journeyDeadline, isNull);
    },
  );

  test(
    'equal times require next day, including year and leap day boundaries',
    () {
      expect(
        resolveJourneyDeadline('2026-12-31', '19:00', '19:00'),
        '2027-01-01T19:00:00',
      );
      expect(
        resolveJourneyDeadline('2028-02-28', '19:00', '00:00'),
        '2028-02-29T00:00:00',
      );
      map.setJourneyDeadline('19:00', date: '2026-12-16');
      expect(map.journeyDeadlineError, isNotNull);
    },
  );

  test('no deadline and single-leg requests still work', () async {
    await map.evaluateJourneyNow(extraJobIds: [22]);
    expect(calls.single.data['afterShift']['mustArriveByAt'], isNull);
    map.toggleJourneyAfterShift();
    await map.evaluateJourneyNow(extraJobIds: [22]);
    expect(calls.last.data.containsKey('afterShift'), isFalse);
  });

  testWidgets(
    'planner displays the date, validates day changes and clears the deadline',
    (tester) async {
      tester.view.physicalSize = const Size(390, 900);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);
      map.reverseJourneyDirection();
      map.setJourneyDeadline('07:00');
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: JourneyPlannerSheet(
              provider: map,
              onPickOriginOnMap: () {},
              onPickDestinationOnMap: () {},
              onShowLinkClosedSheet: () {},
            ),
          ),
        ),
      );
      await tester.pumpAndSettle();
      final sameDay = find.text('Cùng ngày · 16/12');
      await tester.ensureVisible(sameDay);
      await tester.pumpAndSettle();
      expect(find.text('07:00 · 17/12/2026'), findsOneWidget);
      await tester.tap(sameDay);
      await tester.pumpAndSettle();
      expect(find.textContaining('sau giờ xuất phát'), findsOneWidget);
      final next = find.text('Hôm sau · 17/12');
      await tester.ensureVisible(next);
      await tester.pumpAndSettle();
      await tester.tap(next);
      await tester.pumpAndSettle();
      expect(map.journeyDeadline, '2026-12-17T07:00:00');
      await tester.tap(find.byTooltip('Xóa hạn đến'));
      await tester.pumpAndSettle();
      expect(map.journeyDeadline, isNull);
      expect(find.text('Không đặt giới hạn'), findsOneWidget);
    },
  );
}
