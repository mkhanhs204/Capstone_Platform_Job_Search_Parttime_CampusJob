import 'dart:async';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:campusjob_mobileapp/models/journey_models.dart';
import 'package:campusjob_mobileapp/core/services/job_discovery_api.dart';
import 'package:campusjob_mobileapp/models/job_model.dart';
import 'package:campusjob_mobileapp/models/schedule_model.dart';
import 'package:campusjob_mobileapp/providers/job_map_discovery_provider.dart';
import 'package:campusjob_mobileapp/providers/journey_route_provider.dart';
import 'package:campusjob_mobileapp/widgets/job_card.dart';
import 'package:campusjob_mobileapp/widgets/map/journey_route_sheet.dart';

Map<String, dynamic> _route(String id, String verdict, int minutes) => {
      'routeId': id,
      'durationMin': minutes,
      'distanceMeters': 3200,
      'arriveLocal': '2026-12-29T17:$minutes:00',
      'verdict': verdict,
      'reasonText': 'Lý do $id',
      'polyline': r'_p~iF~ps|U_ulLnnqC',
      'steps': [
        {'text': 'Đi thẳng', 'distanceMeters': 1200},
      ],
    };

Map<String, dynamic> _plan({String basis = 'Baseline', int jobId = 7}) => {
      'jobId': jobId,
      'title': 'Phục vụ quán $jobId',
      'companyName': 'Quán A',
      'status': 'OK',
      'travelMode': 'moto',
      'shift': {
        'shiftRef': 'slot:1',
        'workDate': '2026-12-29',
        'startLocal': '2026-12-29T18:00:00',
        'endLocal': '2026-12-29T21:00:00',
      },
      'latestDepartLocal': '2026-12-29T17:30:00',
      'legs': [
        {
          'kind': 'TO_SHIFT',
          'status': 'OK',
          'basis': basis,
          'fallbackReason': basis == 'Baseline' ? 'DAILY_LIMIT' : null,
          'departLocal': '2026-12-29T17:00:00',
          'routes': [
            _route('r1', 'ON_TIME_WITH_BUFFER', 20),
            _route('r2', 'SHORT_BUFFER', 45),
          ],
        },
      ],
    };

const _evaluation = {
  'results': [
    {
      'jobId': 7,
      'title': 'Phục vụ quán 7',
      'summaryVerdict': 'ON_TIME_WITH_BUFFER',
      'occurrences': [
        {
          'shiftRef': 'slot:1',
          'workDate': '2026-12-29',
          'startTime': '18:00:00',
          'endTime': '21:00:00',
          'verdict': 'ON_TIME_WITH_BUFFER',
        },
      ],
    },
  ],
};

void main() {
  late JobMapDiscoveryProvider map;
  late JobDiscoveryApi api;
  late List<RequestOptions> calls;
  late List<Completer<Object>> pending;
  var hold = false;

  List<Map<String, dynamic>> routeBodies() => [
        for (final call in calls)
          if (call.path == '/journeys/route-plan')
            call.data as Map<String, dynamic>,
      ];

  setUp(() {
    calls = [];
    pending = [];
    hold = false;
    final dio = Dio();
    dio.interceptors.add(InterceptorsWrapper(
      onRequest: (options, handler) async {
        calls.add(options);
        Object data = options.path == '/journeys/route-plan'
            ? _plan(jobId: options.data['jobId'] as int)
            : _evaluation;
        if (hold && options.path == '/journeys/route-plan') {
          final completer = Completer<Object>();
          pending.add(completer);
          data = await completer.future;
        }
        handler.resolve(Response(
            requestOptions: options, statusCode: 200, data: data));
      },
    ));
    api = JobDiscoveryApi(dio: dio);
    map = JobMapDiscoveryProvider(api: api)
      ..setJourneyWorkDate('2026-12-29')
      ..setJourneyOrigin(const JourneyOriginDraft(
          latitude: 21.00500,
          longitude: 105.84500,
          label: 'ĐH Bách khoa',
          source: 'campus',
        ));
    addTearDown(map.dispose);
  });

  JourneyRouteProvider routes(
      {Future<JobSeekerScheduleOverviewDto?> Function()? schedule}) {
    final provider =
        JourneyRouteProvider(map, api: api, loadSchedule: schedule);
    addTearDown(provider.dispose);
    return provider;
  }

  Future<void> settle() => Future<void>.delayed(const Duration(milliseconds: 40));

  test('mở một việc có đúng một ca thì vẽ luôn, giờ đi mặc định', () async {
    final provider = routes();
    expect(await provider.openForJob(7), isTrue);
    await settle();
    expect(provider.status, JourneyRouteStatus.ready);
    expect(routeBodies().single['shiftRef'], 'slot:1');
    expect(routeBodies().single['departTime'], '17:15:00');
    expect(routeBodies().single.containsKey('secondShift'), isFalse);
  });

  test('đổi giờ đi thì đường cũ bị bỏ ngay', () async {
    final provider = routes();
    await provider.openForJob(7);
    await settle();
    map.setJourneyDepartTime('16:00');
    expect(provider.isOpen, isFalse);
    expect(provider.plan, isNull);
  });

  test('phản hồi cũ về muộn không ghi đè đường mới', () async {
    final provider = routes();
    hold = true;
    await provider.openForJob(7);
    await settle();
    provider.retry();
    await settle();
    expect(pending, hasLength(2));
    pending[1].complete(_plan(jobId: 8));
    await settle();
    pending[0].complete(_plan(jobId: 7));
    await settle();
    expect(provider.plan?.jobId, 8);
  });

  test('đóng khi đang tính thì không mở lại', () async {
    final provider = routes();
    final opening = provider.openForJob(7);
    expect(provider.status, JourneyRouteStatus.loading);
    provider.close();
    await opening;
    await settle();
    expect(provider.isOpen, isFalse);
    expect(routeBodies(), isEmpty);
  });

  test('giờ đi mặc định đã quá giờ vào ca thì hỏi trước khi vẽ', () async {
    final provider = routes();
    map.suggestJourneyDepartTime('19:00');
    await provider.openForJob(7);
    await settle();
    expect(provider.askDepart, isNotNull);
    expect(routeBodies(), isEmpty);
    provider.applyDepartTime('16:30');
    await settle();
    expect(provider.askDepart, isNull);
    expect(routeBodies().single['departTime'], '16:30:00');
  });

  test('thời khóa biểu gợi ý giờ rảnh cho ca đang xem', () async {
    final provider = routes(
      schedule: () async => JobSeekerScheduleOverviewDto.fromJson({
        'specificBusyDates': [
          {
            'busyDate': '2026-12-29',
            'startTime': '13:00:00',
            'endTime': '16:00:00'
          },
        ],
      }),
    );
    await provider.openForJob(7);
    await settle();
    expect(routeBodies().single['departTime'], '16:00:00');
    expect(provider.scheduleNote?.text, 'Theo lịch của bạn, bạn bận đến 16:00.');
    expect(map.journeyDepartTimeTouched, isFalse);
  });

  testWidgets('đổi tuyến thì đổi kết luận; dữ liệu cơ bản không nói Kịp giờ',
      (tester) async {
    tester.view.physicalSize = const Size(360, 900);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    // Màn hẹp và chữ lớn: bảng đường đi không được tràn.
    tester.platformDispatcher.textScaleFactorTestValue = 1.6;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    final provider = routes();
    await tester.pumpWidget(MaterialApp(
      home: Scaffold(
        body: Stack(children: [
          Positioned.fill(child: JourneyRouteSheet(routes: provider)),
        ]),
      ),
    ));
    await tester.runAsync(() async {
      await provider.openForJob(7);
      await settle();
    });
    await tester.pumpAndSettle();

    await tester.drag(
        find.byKey(const Key('journey-route-sheet')), const Offset(0, -500));
    await tester.pumpAndSettle();
    expect(find.text('✓ Có thể kịp'), findsOneWidget);
    expect(find.textContaining('Kịp giờ'), findsNothing);
    expect(
        find.text(
            'Chưa tính kẹt xe. Hôm nay đã hết lượt dự báo giao thông.'),
        findsOneWidget);
    expect(find.text('Rời muộn nhất 17:30 để đến sớm 10 phút'), findsOneWidget);

    final second = find.byKey(const Key('journey-route-option-r2'));
    await tester.ensureVisible(second);
    await tester.pumpAndSettle();
    await tester.tap(second);
    await tester.pumpAndSettle();
    expect(find.text('⚠ Có thể sát giờ'), findsOneWidget);
    expect(find.text('Lý do r2'), findsOneWidget);
    expect(find.textContaining('(tính theo tuyến đề xuất)'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('thẻ việc chỉ có "Xem đường đi" khi phải đi làm theo ca',
      (tester) async {
    Future<void> show(int jobType, bool isRemote) => tester.pumpWidget(
          MaterialApp(
            home: Scaffold(
              body: JobCard(
                job: JobSummaryDto.fromJson({
                  'id': 5,
                  'title': 'Việc',
                  'jobType': jobType,
                  'isRemote': isRemote,
                }),
                onTap: () {},
                onToggleSave: () {},
              ),
            ),
          ),
        );
    final button = find.byKey(const Key('job-card-route-5'));
    await show(1, false);
    expect(button, findsOneWidget);
    await show(3, false);
    expect(button, findsNothing);
    await show(1, true);
    expect(button, findsNothing);
  });
}
