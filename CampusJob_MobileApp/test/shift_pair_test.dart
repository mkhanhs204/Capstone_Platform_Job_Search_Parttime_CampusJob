import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:campusjob_mobileapp/models/journey_models.dart';
import 'package:campusjob_mobileapp/core/services/job_discovery_api.dart';
import 'package:campusjob_mobileapp/core/services/shift_pair_api.dart';
import 'package:campusjob_mobileapp/core/utils/weekly_commitment.dart';
import 'package:campusjob_mobileapp/models/shift_pair_models.dart';
import 'package:campusjob_mobileapp/models/user_model.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/providers/job_map_discovery_provider.dart';
import 'package:campusjob_mobileapp/providers/journey_route_provider.dart';
import 'package:campusjob_mobileapp/providers/second_shift_controller.dart';
import 'package:campusjob_mobileapp/providers/shift_pair_provider.dart';
import 'package:campusjob_mobileapp/screens/applications/pair_offer_notice.dart';
import 'package:campusjob_mobileapp/widgets/map/second_shift_section.dart';
import 'package:campusjob_mobileapp/widgets/pending_pair_banner.dart';

class _Auth extends ChangeNotifier implements AuthProvider {
  @override
  UserAuthDto? currentUser = UserAuthDto(
    id: 'u1',
    username: 'sv',
    email: 'sv@example.test',
    role: 'JobSeeker',
    accountStatus: 'Active',
  );

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

Map<String, dynamic> _plan() => {
      'jobId': 7,
      'title': 'Phục vụ quán A',
      'status': 'OK',
      'travelMode': 'moto',
      'shift': {
        'shiftRef': 'slot:1',
        'workDate': '2026-12-29',
        'startLocal': '2026-12-29T08:00:00',
        'endLocal': '2026-12-29T11:00:00',
      },
      'latestDepartLocal': '2026-12-29T07:30:00',
      'legs': const [],
    };

Map<String, dynamic> _suggestions({bool weekly = false, bool ask = false}) => {
      'status': 'OK',
      'scheduleChecked': true,
      'waitingForAnswer': ask ? 1 : 0,
      'estimateDisclaimer': 'Ước tính',
      'midStopQuestions': [
        if (ask)
          {
            'isoDay': 2,
            'dayLabel': 'T3',
            'busyFrom': '13:00',
            'busyTo': '15:00'
          },
      ],
      'suggestions': [
        {
          'jobId': 9,
          'shiftRef': weekly ? 'recurring:4' : 'slot:4',
          'title': 'Gia sư',
          'companyName': 'B',
          'startLocal': '2026-12-29T17:00:00',
          'endLocal': '2026-12-29T19:00:00',
          'travelMin': 18,
          'slackMin': 42,
          'addedWorkMinutes': 120,
          'addedTravelMin': -5,
          'addedPay': 120000,
          'days': [
            {
              'isoDay': 2,
              'dayLabel': 'T3',
              'sampleDate': '2026-12-29',
              'hasFirstShift': true
            },
          ],
          if (weekly) 'endDate': '2027-03-31',
          if (weekly) 'weeklyMinutes': 300,
        },
      ],
    };

Dio _dio(Object Function(RequestOptions options) reply,
    [List<RequestOptions>? calls]) {
  final dio = Dio();
  dio.interceptors.add(InterceptorsWrapper(onRequest: (options, handler) {
    calls?.add(options);
    final data = reply(options);
    if (data is int) {
      handler.reject(DioException(
        requestOptions: options,
        response: Response(requestOptions: options, statusCode: data),
      ));
    } else {
      handler.resolve(
          Response(requestOptions: options, statusCode: 200, data: data));
    }
  }));
  return dio;
}

PendingShiftPair _pending({DateTime? savedAt}) => PendingShiftPair(
      userId: 'u1',
      primaryApplicationId: 100,
      primaryTitle: 'Phục vụ quán A',
      secondJobId: 9,
      secondShiftRef: 'slot:4',
      restMinutes: 15,
      savedAt: savedAt ?? DateTime.now(),
    );

void main() {
  group('lời mời của cặp ca', () {
    final soon =
        DateTime.now().toUtc().add(const Duration(minutes: 40)).toIso8601String();

    Future<List<String>> pump(
      WidgetTester tester,
      String situation, {
      String status = 'OFFERED',
      bool isPrimary = false,
      String? deadline,
      String? leaveAt,
      bool? travelFits,
    }) async {
      final events = <String>[];
      await tester.pumpWidget(MaterialApp(
        home: Scaffold(
          body: SingleChildScrollView(
            child: PairOfferNotice(
              pairContext: OfferPairContextDto(
                applicationId: 1,
                effectiveDeadlineUtc: deadline ?? soon,
                pairs: [
                  OfferPairItemDto(
                    pairId: 5,
                    situation: situation,
                    otherApplicationId: 2,
                    otherJobTitle: 'Ca kia',
                    otherStatus: 'PENDING',
                    leaveAtUtc: leaveAt,
                    travelFits: travelFits,
                    isPrimary: isPrimary,
                  ),
                ],
              ),
              status: status,
              canConfirm: true,
              canDecline: true,
              busy: false,
              onConfirm: () => events.add('confirm'),
              onDecline: () => events.add('decline'),
              onClose: () => events.add('close'),
              onFindAnotherSecondShift: () => events.add('find'),
              onReplan: () => events.add('replan'),
              onSetReminder: (value) async => events.add('remind:$value'),
            ),
          ),
        ),
      ));
      return events;
    }

    testWidgets('ca 2 được mời trước: chờ thêm có nhắc, từ chối, vẫn nhận',
        (tester) async {
      final events = await pump(tester, 'SECOND_OFFER_FIRST_PENDING');
      expect(find.text("Ca 1 'Ca kia' chưa có kết quả."), findsOneWidget);
      await tester.tap(find.byKey(const Key('pair-remind')));
      await tester.pump();
      await tester.tap(find.byKey(const Key('pair-wait')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('pair-decline')));
      await tester.tap(find.byKey(const Key('pair-confirm')));
      expect(events, ['remind:true', 'close', 'decline', 'confirm']);
      expect(find.text('Nếu ca 1 bị từ chối, bạn vẫn phải đi làm ca 2.'),
          findsOneWidget);
    });

    testWidgets('màn 360px, chữ lớn: khối lời mời không tràn', (tester) async {
      tester.view.physicalSize = const Size(360, 780);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      tester.platformDispatcher.textScaleFactorTestValue = 1.6;
      addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
      await pump(tester, 'SECOND_OFFER_FIRST_PENDING');
      expect(tester.takeException(), isNull);
      await pump(tester, 'BOTH_OFFERED');
      expect(tester.takeException(), isNull);
    });

    testWidgets('còn dưới 15 phút thì không hẹn nhắc', (tester) async {
      final events = await pump(tester, 'SECOND_OFFER_FIRST_PENDING',
          deadline: DateTime.now()
              .toUtc()
              .add(const Duration(minutes: 9, seconds: 30))
              .toIso8601String());
      expect(find.text('Còn 10 phút để trả lời'), findsOneWidget);
      expect(find.byKey(const Key('pair-remind')), findsNothing);
      await tester.tap(find.byKey(const Key('pair-wait')));
      expect(events, ['close']);
    });

    testWidgets('quá giờ xuất phát thì nói rõ', (tester) async {
      final past = DateTime.now()
          .toUtc()
          .subtract(const Duration(minutes: 5))
          .toIso8601String();
      await pump(tester, 'SECOND_OFFER_FIRST_PENDING',
          deadline: past, leaveAt: past);
      expect(find.textContaining('Đã qua giờ cần xuất phát'), findsOneWidget);
    });

    testWidgets('các tình huống còn lại', (tester) async {
      await pump(tester, 'FIRST_OFFER_SECOND_PENDING', isPrimary: true);
      expect(find.text("Nhận ca này không ảnh hưởng đến đơn ca 2 'Ca kia'."),
          findsOneWidget);

      await pump(tester, 'BOTH_OFFERED');
      expect(find.textContaining('lời mời cho cả hai ca'), findsOneWidget);
      expect(find.textContaining('Ca 1: hạn trả lời'), findsOneWidget);

      var events = await pump(tester, 'FIRST_ENDED', status: 'CONFIRMED');
      expect(
          find.text(
              'Ca 1 không thành. Ca 2 vẫn còn hiệu lực, bạn vẫn cần đi làm.'),
          findsOneWidget);
      await tester.tap(find.byKey(const Key('pair-replan')));
      // Tính lại đường cho ca đang giữ, không tìm ca 2 khác.
      expect(events, ['replan']);

      await pump(tester, 'FIRST_ENDED');
      expect(find.text("Ca 1 'Ca kia' không thành. Bạn muốn giữ hay bỏ ca 2?"),
          findsOneWidget);

      events = await pump(tester, 'SECOND_ENDED',
          status: 'CONFIRMED', isPrimary: true);
      await tester.tap(find.byKey(const Key('pair-find-another')));
      expect(events, ['find']);

      await pump(tester, 'BOTH_PENDING', travelFits: false);
      expect(find.text('Thời gian giữa hai ca có thể không đủ để di chuyển.'),
          findsOneWidget);

      await pump(tester, 'BOTH_OFFERED', status: 'PENDING');
      expect(find.byKey(const Key('pair-offer-notice')), findsNothing);
    });
  });

  test('câu cam kết hằng tuần, kể cả ca qua đêm', () {
    expect(
      offerCommitmentText(
          daysOfWeek: '1,3',
          endDate: '2027-03-31',
          startTime: '22:00:00',
          endTime: '00:30:00'),
      'Bạn sẽ làm T2, T4 đến hết 31/03/2027, tổng 5 giờ mỗi tuần.',
    );
    expect(
      offerCommitmentText(
          daysOfWeek: null,
          endDate: '2027-03-31',
          startTime: '08:00',
          endTime: '09:00'),
      isNull,
    );
  });

  test('cặp đang chờ: của người khác hay quá 2 giờ thì bỏ', () {
    final provider = ShiftPairProvider();
    provider.save(_pending());
    expect(provider.pendingFor('u2'), isNull);
    expect(provider.pendingFor('u1'), isNull);
    provider.save(_pending(
        savedAt: DateTime.now().subtract(const Duration(hours: 3))));
    expect(provider.pendingFor('u1'), isNull);
    provider.save(_pending());
    provider.clearState();
    expect(provider.pendingFor('u1'), isNull);
  });

  testWidgets('ghép lỗi thì giữ lại để thử lại, ghép được thì báo',
      (tester) async {
    var fail = true;
    final calls = <RequestOptions>[];
    final provider = ShiftPairProvider(
        api: ShiftPairApi(
            dio: _dio((_) => fail ? 500 : <String, dynamic>{}, calls)));
    provider.save(_pending());
    await tester.pumpWidget(MultiProvider(
      providers: [
        ChangeNotifierProvider<AuthProvider>(create: (_) => _Auth()),
        ChangeNotifierProvider<ShiftPairProvider>.value(value: provider),
      ],
      child: const MaterialApp(
          home: Scaffold(
              body: PendingPairBanner(jobId: 9, selectedShiftRef: 'slot:5'))),
    ));
    expect(find.textContaining('nên sẽ không được ghép'), findsOneWidget);

    await tester.runAsync(
        () => provider.link(provider.pendingFor('u1')!.withSecondary(101)));
    await tester.pump();
    expect(find.textContaining('chưa ghép được hai ca'), findsOneWidget);

    fail = false;
    await tester.runAsync(() async {
      await tester.tap(find.byKey(const Key('pair-retry')));
      await Future<void>.delayed(const Duration(milliseconds: 40));
    });
    await tester.pump();
    expect(find.textContaining('Đã ghép hai ca.'), findsOneWidget);
    expect(calls.last.data['secondaryApplicationId'], 101);
  });

  group('ca làm thêm', () {
    late JobMapDiscoveryProvider map;
    late JourneyRouteProvider routes;
    late SecondShiftController controller;
    late List<RequestOptions> calls;
    var weekly = false;
    var ask = false;

    setUp(() {
      calls = [];
      weekly = false;
      ask = false;
      final api = JobDiscoveryApi(
          dio: _dio((options) {
        if (options.path == '/journeys/route-plan') return _plan();
        if (options.path == '/journeys/second-shift-suggestions') {
          return _suggestions(weekly: weekly, ask: ask);
        }
        return {
          'results': [
            {
              'jobId': 7,
              'title': 'Phục vụ quán A',
              'occurrences': [
                {
                  'shiftRef': 'slot:1',
                  'workDate': '2026-12-29',
                  'startTime': '08:00:00',
                  'endTime': '11:00:00',
                },
              ],
            },
          ],
        };
      }, calls));
      map = JobMapDiscoveryProvider(api: api)
      ..setJourneyWorkDate('2026-12-29')
      ..setJourneyOrigin(const JourneyOriginDraft(
          latitude: 21.00500,
          longitude: 105.84500,
          label: 'ĐH Bách khoa',
          source: 'campus',
        ));
      map.suggestJourneyDepartTime('07:00');
      routes = JourneyRouteProvider(map, api: api);
      controller = SecondShiftController(routes, api: api);
      addTearDown(() {
        controller.dispose();
        routes.dispose();
        map.dispose();
      });
    });

    Future<void> settle() =>
        Future<void>.delayed(const Duration(milliseconds: 40));

    Future<void> open() async {
      await routes.openForJob(7);
      await settle();
    }

    Map<String, dynamic> lastBody(String path) => calls
        .lastWhere((call) => call.path == path)
        .data as Map<String, dynamic>;

    test('tìm, chọn ca 2 thì vẽ lại có ca 2; đổi giờ đi thì bỏ', () async {
      await open();
      await controller.find();
      expect(controller.status, SecondShiftStatus.ready);
      controller.select(controller.data!.suggestions.single);
      await settle();
      expect(lastBody('/journeys/route-plan')['secondShift']['jobId'], 9);
      expect(controller.chosenItem?.jobId, 9);

      map.setJourneyDepartTime('06:00');
      await settle();
      expect(controller.status, SecondShiftStatus.idle);
      expect(controller.data, isNull);
    });

    test('trả lời "lúc đó bạn ở đâu" thì tìm lại kèm câu trả lời', () async {
      ask = true;
      await open();
      await controller.find();
      controller.answer([2], 'STAY');
      await settle();
      final body = lastBody('/journeys/second-shift-suggestions');
      expect(body['midStops'], isNotEmpty);
      expect(controller.answers, {2: 'STAY'});
    });

    Future<void> pumpSection(
        WidgetTester tester, List<int> opened, ShiftPairProvider pairs) async {
      tester.view.physicalSize = const Size(360, 1600);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      await tester.pumpWidget(MultiProvider(
        providers: [
          ChangeNotifierProvider<AuthProvider>(create: (_) => _Auth()),
          ChangeNotifierProvider<ShiftPairProvider>.value(value: pairs),
        ],
        child: MaterialApp(
          home: Scaffold(
            body: SingleChildScrollView(
              child: SecondShiftSection(
                  controller: controller, onOpenJob: opened.add),
            ),
          ),
        ),
      ));
    }

    testWidgets('việc hằng tuần nhắc cam kết trước, thiếu đơn ca 1 thì hỏi lại',
        (tester) async {
      weekly = true;
      final opened = <int>[];
      final pairs = ShiftPairProvider(
          dio: _dio((_) => {'items': const [], 'hasNextPage': false}));
      await tester.runAsync(() async {
        await open();
        await controller.find();
        controller.select(controller.data!.suggestions.single);
        await settle();
      });
      await pumpSection(tester, opened, pairs);

      await tester.tap(find.byKey(const Key('second-shift-apply')));
      await tester.pump();
      expect(
          find.text(
              'Bạn sẽ làm ca 2 vào T3 đến hết 31/03/2027, tổng 5 giờ mỗi tuần cho ca 2.'),
          findsOneWidget);
      expect(find.byKey(const Key('second-shift-week-check')), findsOneWidget);
      expect(opened, isEmpty);

      await tester.runAsync(() async {
        await tester.tap(find.byKey(const Key('second-shift-commit')));
        await settle();
      });
      await tester.pump();
      expect(find.text('Bạn cần ứng tuyển ca 1 trước để ghép hai ca.'),
          findsOneWidget);
      await tester.tap(find.byKey(const Key('second-shift-apply-only')));
      expect(opened, [9]);
      expect(tester.takeException(), isNull);
    });

    testWidgets('màn 360px, chữ lớn: phần ca làm thêm không tràn',
        (tester) async {
      tester.platformDispatcher.textScaleFactorTestValue = 1.6;
      addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
      weekly = true;
      ask = true;
      await tester.runAsync(() async {
        await open();
        await controller.find();
        controller.select(controller.data!.suggestions.single);
        await settle();
      });
      await pumpSection(tester, <int>[], ShiftPairProvider());
      await tester.tap(find.byKey(const Key('second-shift-apply')));
      await tester.pump();
      expect(tester.takeException(), isNull);
    });

    testWidgets('đã có đơn ca 1 thì nhớ cặp rồi mở việc ca 2', (tester) async {
      final opened = <int>[];
      final pairs = ShiftPairProvider(
          dio: _dio((_) => {
                'items': [
                  {
                    'id': 100,
                    'jobId': 7,
                    'jobTimeSlotId': 1,
                    'status': 'PENDING'
                  },
                ],
                'hasNextPage': false,
              }));
      await tester.runAsync(() async {
        await open();
        await controller.find();
        controller.select(controller.data!.suggestions.single);
        await settle();
      });
      await pumpSection(tester, opened, pairs);
      await tester.runAsync(() async {
        await tester.tap(find.byKey(const Key('second-shift-apply')));
        await settle();
      });
      await tester.pump();
      expect(opened, [9]);
      final pending = pairs.pendingFor('u1')!;
      expect(pending.primaryApplicationId, 100);
      expect(pending.secondShiftRef, 'slot:4');
      expect(pending.primaryLeaveAtLocal, '2026-12-29T07:30:00');
    });
  });
}
