import 'dart:async';
import 'dart:io';

import 'package:campusjob_mobileapp/core/services/job_discovery_api.dart';
import 'package:campusjob_mobileapp/core/services/place_search_api.dart';
import 'package:campusjob_mobileapp/core/utils/chosen_school.dart';
import 'package:campusjob_mobileapp/core/utils/upcoming_work_date.dart';
import 'package:campusjob_mobileapp/models/journey_models.dart';
import 'package:campusjob_mobileapp/models/journey_route_models.dart';
import 'package:campusjob_mobileapp/providers/job_map_discovery_provider.dart';
import 'package:campusjob_mobileapp/providers/job_provider.dart';
import 'package:campusjob_mobileapp/providers/journey_route_provider.dart';
import 'package:campusjob_mobileapp/screens/map/job_map_explorer_screen.dart';
import 'package:campusjob_mobileapp/widgets/map/journey_guide.dart';
import 'package:campusjob_mobileapp/widgets/map/school_search_field.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:shared_preferences/shared_preferences.dart';

Map<String, dynamic> _plan(int jobId) => {
      'jobId': jobId,
      'title': 'Phục vụ quán A',
      'status': 'OK',
      'shift': {
        'shiftRef': 'slot:99',
        'workDate': '2027-01-04',
        'startLocal': '2027-01-04T18:00:00',
        'endLocal': '2027-01-04T22:00:00',
      },
      'legs': const [],
    };

Map<String, dynamic> _occurrence(String ref) => {
      'shiftRef': ref,
      'workDate': '2027-01-04',
      'startTime': '18:00:00',
      'endTime': '22:00:00',
      'verdict': 'ON_TIME_WITH_BUFFER',
      'reasonText': 'Kịp',
    };

void main() {
  late List<RequestOptions> calls;
  late JobDiscoveryApi api;
  Completer<void>? holdPlan;
  var verdict = 'ON_TIME_WITH_BUFFER';

  // Lớp nền bản đồ hỏi thư mục tạm; môi trường test không có plugin.
  setUpAll(() {
    TestWidgetsFlutterBinding.ensureInitialized()
        .defaultBinaryMessenger
        .setMockMethodCallHandler(
            const MethodChannel('plugins.flutter.io/path_provider'),
            (_) async => Directory.systemTemp.path);
  });

  setUp(() {
    ChosenSchool.value = null;
    calls = [];
    holdPlan = null;
    verdict = 'ON_TIME_WITH_BUFFER';
    final dio = Dio();
    dio.interceptors
        .add(InterceptorsWrapper(onRequest: (options, handler) async {
      calls.add(options);
      Object data = options.path.contains('reference')
          ? {
              'campuses': [
                {
                  'code': 'HUST',
                  'shortLabel': 'ĐH Bách khoa',
                  'address': 'Số 1 Đại Cồ Việt',
                  'latitude': 21.005,
                  'longitude': 105.845,
                }
              ],
            }
          : <String, dynamic>{};
      if (options.path == '/journeys/route-plan') {
        if (holdPlan != null) await holdPlan!.future;
        data = _plan(options.data['jobId'] as int);
      }
      if (options.path == '/journeys/second-shift-suggestions') {
        data = {
          'status': 'OK',
          'scheduleChecked': true,
          'suggestions': [
            {'jobId': 1, 'shiftRef': 'slot:1', 'title': 'Pha chế', 'fitGroup': 'MATCH'},
          ],
        };
      }
      if (options.path == '/journeys/evaluate') {
        data = {
          'travelMode': 'moto',
          'results': [
            {
              'jobId': 7,
              'title': 'Phục vụ quán A',
              'summaryVerdict': verdict,
              'occurrences': [_occurrence('slot:9'), _occurrence('slot:10')],
            }
          ],
        };
      }
      handler.resolve(
          Response(requestOptions: options, statusCode: 200, data: data));
    }));
    api = JobDiscoveryApi(dio: dio);
  });

  JobMapDiscoveryProvider provider([List<PlaceSuggestion> places = const []]) {
    final map =
        JobMapDiscoveryProvider(api: api, placeSearch: (_) async => places);
    addTearDown(map.dispose);
    return map;
  }

  test('ngày làm gần nhất còn đi được của một ca', () {
    final now = DateTime(2026, 12, 29, 19); // Thứ Ba
    String? single(String date, [String start = '18:00:00']) =>
        upcomingWorkDate(startTime: start, workDate: date, now: now);
    expect(single('2027-01-04'), '2027-01-04');
    expect(single('2026-12-29', '20:00'), '2026-12-29');
    expect(single('2026-12-29'), isNull);
    expect(single('2026-12-28'), isNull);
    String? weekly(String days,
            [String from = '2026-12-01', String to = '2027-02-28']) =>
        upcomingWorkDate(
            startTime: '18:00',
            recurring: true,
            daysOfWeek: days,
            startDate: from,
            endDate: to,
            now: now);
    expect(weekly('[1,4]'), '2026-12-31');
    expect(weekly('2'), '2027-01-05');
    expect(weekly('1', '2027-01-20'), '2027-01-25');
    expect(weekly('1', '2026-12-01', '2026-12-31'), isNull);
    expect(weekly(''), isNull);
  });

  test('không có điểm đi mặc định; trường đã chọn được nhớ khi mở lại', () {
    final first = provider();
    expect(first.journeyOrigin, isNull);
    expect(first.fallbackJourneyOrigin, isNull);
    first.chooseSchoolOrigin(const JourneyOriginDraft(
        latitude: 21.005,
        longitude: 105.845,
        label: 'ĐH Bách khoa',
        source: 'campus'));
    expect(provider().journeyOrigin?.label, 'ĐH Bách khoa');
  });

  test('gợi ý trường: danh mục trước, địa điểm tên trường lên trên', () async {
    final results = await provider(const [
      PlaceSuggestion(
          name: 'Ngõ Bách Khoa', label: 'x', latitude: 1, longitude: 2),
      PlaceSuggestion(
          name: 'Trường Bách Nghệ', label: 'y', latitude: 1, longitude: 2),
      PlaceSuggestion(
          name: 'đh bách khoa', label: 'trùng', latitude: 1, longitude: 2),
    ]).searchSchools('bách').toList();
    expect(results.last.map((item) => item.school.label),
        ['ĐH Bách khoa', 'Trường Bách Nghệ', 'Ngõ Bách Khoa']);
  });

  testWidgets('gõ dở chưa đổi gì, chọn gợi ý mới có điểm đi', (tester) async {
    final chosen = <String>[];
    final map = provider();
    await tester.pumpWidget(MaterialApp(
      home: Scaffold(
        body: SchoolSearchField(
          provider: map,
          selectedLabel: null,
          onSelected: (school) => chosen.add(school.label),
        ),
      ),
    ));
    await tester.enterText(
        find.byKey(const Key('journey-origin-school')), 'bách');
    await tester.pump(const Duration(milliseconds: 300));
    await tester.pumpAndSettle();
    expect(chosen, isEmpty);
    await tester.tap(find.byKey(const Key('school-option-0')));
    await tester.pump();
    expect(chosen, ['ĐH Bách khoa']);
    expect(find.byKey(const Key('school-option-0')), findsNothing);
  });

  testWidgets('lần đầu có thẻ hướng dẫn, đóng rồi chỉ còn nút lớn',
      (tester) async {
    SharedPreferences.setMockInitialValues({});
    var started = 0;
    Future<void> show() async {
      await tester.pumpWidget(MaterialApp(
        home: Scaffold(
            body: JourneyGuide(key: UniqueKey(), onStart: () => started++)),
      ));
      await tester.pumpAndSettle();
    }

    await show();
    expect(find.byKey(const Key('journey-guide-card')), findsOneWidget);
    await tester.tap(find.byKey(const Key('journey-guide-close')));
    await tester.pumpAndSettle();
    await show();
    expect(find.byKey(const Key('journey-guide-card')), findsNothing);
    await tester.tap(find.byKey(const Key('journey-planner-toggle')));
    expect(started, 1);
  });

  test('đủ ca và ngày thì vẽ luôn, không qua bước tính cả danh sách', () async {
    final map = provider()
      ..setJourneyOrigin(const JourneyOriginDraft(
          latitude: 21.005,
          longitude: 105.845,
          label: 'ĐH Bách khoa',
          source: 'campus'));
    final routes = JourneyRouteProvider(map, api: api);
    addTearDown(routes.dispose);
    expect(
        await routes.openForJob(7,
            shiftRef: 'slot:99',
            workDate: '2027-01-04',
            startTime: '18:00:00',
            endTime: '22:00:00'),
        isTrue);
    expect(routes.request?.shiftRef, 'slot:99');
    expect(routes.request?.workDate, '2027-01-04');
    expect(calls.map((call) => call.path), isNot(contains('/journeys/evaluate')));
  });

  test('đọc nhóm và lý do của ca 2; thiếu thì để trống', () {
    final item = SecondShiftSuggestionDto.fromJson({
      'jobId': 1,
      'shiftRef': 'slot:1',
      'fitGroup': 'MATCH',
      'fitReasons': ['Đúng ngành bạn chọn'],
    });
    expect(item.fitGroup, 'MATCH');
    expect(item.fitReasons, ['Đúng ngành bạn chọn']);
    final old = SecondShiftSuggestionDto.fromJson({'jobId': 1});
    expect(old.fitGroup, isNull);
    expect(old.fitReasons, isEmpty);
  });

  testWidgets('mở đường khi chưa có điểm đi: hỏi trường rồi vẽ đúng ca đó',
      (tester) async {
    SharedPreferences.setMockInitialValues({journeyGuideClosedKey: true});
    tester.view.physicalSize = const Size(390, 900);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    // Màn hình tự hủy provider của nó.
    final map =
        JobMapDiscoveryProvider(api: api, placeSearch: (_) async => const []);
    await tester.pumpWidget(ChangeNotifierProvider<JobProvider>(
      create: (_) => JobProvider(),
      child: MaterialApp(
        home: JobMapExplorerScreen(
          autoInitialize: false,
          provider: map,
          journeyApi: api,
          initialJourneyJobId: 7,
          initialShiftRef: 'slot:99',
          initialWorkDate: '2027-01-04',
          initialStartTime: '18:00:00',
        ),
      ),
    ));
    await tester.pump();
    await tester.pump(const Duration(seconds: 1));
    final field = find.byKey(const Key('journey-origin-school'));
    expect(field, findsOneWidget);
    expect(calls.map((call) => call.path), isNot(contains('/journeys/route-plan')));

    await tester.enterText(field, 'bách');
    await tester.pump(const Duration(milliseconds: 300));
    await tester.pump(const Duration(milliseconds: 300));
    await tester.tap(find.byKey(const Key('school-option-0')));
    for (var i = 0; i < 6; i++) {
      await tester.pump(const Duration(milliseconds: 300));
    }
    expect(field, findsNothing);
    final plan =
        calls.where((call) => call.path == '/journeys/route-plan').toList();
    expect(plan, hasLength(1));
    expect(plan.single.data['shiftRef'], 'slot:99');

    // Đổi trường khi đang xem đường: bảng nhập tự đóng, đường vẽ lại đúng ca đó.
    await tester.tap(find.text('Đổi'));
    await tester.pumpAndSettle(const Duration(milliseconds: 300));
    await tester.enterText(field, 'bách');
    await tester.pump(const Duration(milliseconds: 300));
    await tester.pump(const Duration(milliseconds: 300));
    await tester.tap(find.byKey(const Key('school-option-0')));
    for (var i = 0; i < 6; i++) {
      await tester.pump(const Duration(milliseconds: 300));
    }
    expect(field, findsNothing);
    final again =
        calls.where((call) => call.path == '/journeys/route-plan').toList();
    expect(again.length, greaterThan(1));
    expect(again.last.data['shiftRef'], 'slot:99');
    await tester.pumpWidget(const SizedBox());
    await tester.pump(const Duration(seconds: 1));
  });

  Future<void> tick(WidgetTester tester) async {
    for (var i = 0; i < 8; i++) {
      await tester.pump(const Duration(milliseconds: 200));
    }
  }

  Future<JobMapDiscoveryProvider> explorer(WidgetTester tester,
      {bool second = false, bool dated = true}) async {
    SharedPreferences.setMockInitialValues({journeyGuideClosedKey: true});
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final map =
        JobMapDiscoveryProvider(api: api, placeSearch: (_) async => const []);
    await tester.pumpWidget(ChangeNotifierProvider<JobProvider>(
      create: (_) => JobProvider(),
      child: MaterialApp(
        home: JobMapExplorerScreen(
          autoInitialize: false,
          provider: map,
          journeyApi: api,
          initialJourneyJobId: 7,
          initialShiftRef: dated ? 'slot:99' : null,
          initialWorkDate: dated ? '2027-01-04' : null,
          initialStartTime: dated ? '18:00:00' : null,
          initialSecondShift: second,
        ),
      ),
    ));
    await tick(tester);
    return map;
  }

  Future<void> chooseSchool(WidgetTester tester) async {
    await tester.enterText(
        find.byKey(const Key('journey-origin-school')), 'bách');
    await tick(tester);
    await tester.tap(find.byKey(const Key('school-option-0')));
    await tick(tester);
  }

  Future<void> close(WidgetTester tester) async {
    await tester.pumpWidget(const SizedBox());
    await tester.pump(const Duration(seconds: 1));
  }

  int sent(String path) => calls.where((call) => call.path.endsWith(path)).length;

  testWidgets('mở thẳng ca 2 thì cuộn tới danh sách', (tester) async {
    await explorer(tester, second: true);
    await chooseSchool(tester);
    final list = find.byKey(const Key('second-shift-match'));
    expect(tester.getTopLeft(list).dy, lessThan(844));
    await close(tester);
  });

  testWidgets('rời đường khi đang tải thì không tự nhảy sang ca 2',
      (tester) async {
    holdPlan = Completer<void>();
    await explorer(tester, second: true);
    await chooseSchool(tester);
    final sheet = find.byKey(const Key('journey-route-sheet'));
    await tester.tap(
        find.descendant(of: sheet, matching: find.byType(IconButton)).first);
    await tick(tester);
    holdPlan!.complete();
    await tick(tester);
    expect(sent('second-shift-suggestions'), 0);
    await close(tester);
  });

  testWidgets('đổi trường khi đang chọn ca thì tính lại đúng việc đó',
      (tester) async {
    await explorer(tester, dated: false);
    await chooseSchool(tester);
    final before = sent('/journeys/evaluate');
    await tester.tap(find.text('Đổi'));
    await tick(tester);
    await chooseSchool(tester);
    expect(sent('/journeys/evaluate'), greaterThan(before));
    expect(find.byKey(const Key('journey-origin-school')), findsNothing);
    expect(find.byKey(const Key('journey-route-sheet')), findsOneWidget);
    await close(tester);
  });

  test('nút lớn chỉ nói "kịp giờ" khi có dự báo', () async {
    final map = provider()
      ..setJourneyOrigin(const JourneyOriginDraft(
          latitude: 21.005,
          longitude: 105.845,
          label: 'ĐH Bách khoa',
          source: 'campus'));
    await map.evaluateJourneyNow(extraJobIds: [7]);
    expect(journeyButtonSummary(map), '1 có thể kịp');
    verdict = 'LATE';
    await map.evaluateJourneyNow(extraJobIds: [7]);
    expect(journeyButtonSummary(map), '0 có thể kịp');
  });
}
