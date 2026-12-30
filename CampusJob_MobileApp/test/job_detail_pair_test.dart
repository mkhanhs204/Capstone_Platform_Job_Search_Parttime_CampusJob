import 'package:campusjob_mobileapp/core/constants/api_endpoints.dart';
import 'package:campusjob_mobileapp/core/services/shift_pair_api.dart';
import 'package:campusjob_mobileapp/models/user_model.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/providers/job_provider.dart';
import 'package:campusjob_mobileapp/providers/profile_provider.dart';
import 'package:campusjob_mobileapp/providers/shift_pair_provider.dart';
import 'package:campusjob_mobileapp/screens/jobs/job_detail_screen.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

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
  bool get isAuthenticated => true;

  @override
  dynamic noSuchMethod(Invocation invocation) => super.noSuchMethod(invocation);
}

Map<String, dynamic> _shift(int id, String start, String end) => {
      'id': id,
      'workDate': '2027-02-01',
      'startTime': start,
      'endTime': end,
      'vacancies': 2,
      'appliedCount': 0,
      'remainingVacancies': 2,
    };

void main() {
  Future<List<RequestOptions>> open(
    WidgetTester tester, {
    List<Map<String, dynamic>> criteria = const [],
  }) async {
    final posts = <RequestOptions>[];
    final dio = Dio();
    dio.interceptors.add(InterceptorsWrapper(onRequest: (options, handler) {
      Object data = {'items': const [], 'totalPages': 1};
      var status = 200;
      if (options.method == 'POST') {
        posts.add(options);
        data = options.path == ApiEndpoints.applyForShift ? 101 : {};
        status = 201;
      } else if (options.path.endsWith('/jobs/9')) {
        data = {
          'id': 9,
          'title': 'Gia sư',
          'jobType': 1,
          'remainingVacancies': 4,
          'recruiter': {'id': 'r', 'companyName': 'B'},
          'candidateCriteria': criteria,
          'shifts': [
            _shift(3, '08:00:00', '10:00:00'),
            _shift(4, '17:00:00', '19:00:00'),
          ],
        };
      }
      handler.resolve(
          Response(requestOptions: options, statusCode: status, data: data));
    }));

    final pairs = ShiftPairProvider(api: ShiftPairApi(dio: dio));
    pairs.save(PendingShiftPair(
      userId: 'u1',
      primaryApplicationId: 100,
      primaryTitle: 'Phục vụ quán A',
      secondJobId: 9,
      secondShiftRef: 'slot:4',
      restMinutes: 15,
      savedAt: DateTime.now(),
    ));

    await tester.binding.setSurfaceSize(const Size(420, 1000));
    addTearDown(() => tester.binding.setSurfaceSize(null));
    await tester.pumpWidget(MultiProvider(
      providers: [
        ChangeNotifierProvider<AuthProvider>(create: (_) => _Auth()),
        ChangeNotifierProvider(create: (_) => JobProvider(dio: dio)),
        ChangeNotifierProvider(create: (_) => ApplicationProvider(dio: dio)),
        ChangeNotifierProvider(create: (_) => ProfileProvider(dio: dio)),
        ChangeNotifierProvider<ShiftPairProvider>.value(value: pairs),
      ],
      child: const MaterialApp(home: JobDetailScreen(jobId: 9)),
    ));
    await tester.pumpAndSettle();
    expect(find.text("Ca 2, ghép với 'Phục vụ quán A'"), findsOneWidget);
    return posts;
  }

  Future<void> send(WidgetTester tester) async {
    await tester.tap(find.text('Ứng tuyển ngay'));
    await tester.pumpAndSettle();
    final button = find.text('Gửi đơn ứng tuyển');
    await tester.ensureVisible(button);
    await tester.tap(button);
    await tester.pumpAndSettle();
  }

  testWidgets('ứng tuyển ca 2: chọn sẵn đúng ca rồi ghép với ca 1',
      (tester) async {
    final posts = await open(tester);
    await send(tester);

    expect(posts.first.path, ApiEndpoints.applyForShift);
    expect(posts.first.data['jobTimeSlotId'], 4);
    expect(posts.last.path, ApiEndpoints.shiftPairs);
    expect(posts.last.data['primaryApplicationId'], 100);
    expect(posts.last.data['secondaryApplicationId'], 101);
    expect(find.textContaining('Đã ghép hai ca.'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  const criteria = [
    {
      'id': 1,
      'criterionName': 'Giao tiếp',
      'criterionValue': 'Tốt',
      'isRequired': true,
    }
  ];

  testWidgets('không đánh dấu đồng ý AI thì vẫn nộp được và không gửi đồng ý',
      (tester) async {
    final posts = await open(tester, criteria: criteria);
    await send(tester);

    final apply =
        posts.firstWhere((p) => p.path == ApiEndpoints.applyForShift);
    expect(apply.data.containsKey('aiScreeningConsent'), isFalse);
  });

  testWidgets('đánh dấu đồng ý AI thì đơn gửi kèm đồng ý', (tester) async {
    final posts = await open(tester, criteria: criteria);
    await tester.tap(find.text('Ứng tuyển ngay'));
    await tester.pumpAndSettle();
    final consent = find.byKey(const Key('ai_screening_consent'));
    await tester.ensureVisible(consent);
    await tester.pumpAndSettle();
    expect(tester.widget<CheckboxListTile>(consent).value, isFalse);
    await tester.tap(consent);
    await tester.pumpAndSettle();
    expect(tester.widget<CheckboxListTile>(consent).value, isTrue);
    final button = find.text('Gửi đơn ứng tuyển');
    await tester.ensureVisible(button);
    await tester.tap(button);
    await tester.pumpAndSettle();

    final apply =
        posts.firstWhere((p) => p.path == ApiEndpoints.applyForShift);
    expect(apply.data['aiScreeningConsent'], isTrue);
    expect(tester.takeException(), isNull);
  });

  testWidgets('tin không có tiêu chí thì không hỏi đồng ý AI', (tester) async {
    await open(tester);
    await tester.tap(find.text('Ứng tuyển ngay'));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('ai_screening_consent')), findsNothing);
  });

  testWidgets('người dùng tự chọn ca khác thì nộp đúng ca đó và không ghép',
      (tester) async {
    final posts = await open(tester);
    final other = find.textContaining('08:00');
    await tester.ensureVisible(other.first);
    await tester.pumpAndSettle();
    await tester.tap(other.first);
    await tester.pumpAndSettle();
    await send(tester);

    expect(posts.single.path, ApiEndpoints.applyForShift);
    expect(posts.single.data['jobTimeSlotId'], 3);
  });

  testWidgets('ca đã đủ người chỉ người đang có đơn mới có nút xem đường',
      (tester) async {
    final dio = Dio();
    dio.interceptors.add(InterceptorsWrapper(onRequest: (options, handler) {
      Object data = {'items': const [], 'totalPages': 1};
      if (options.path == ApiEndpoints.myApplications) {
        data = {
          'items': [
            {'id': 77, 'jobId': 9, 'jobTimeSlotId': 4, 'status': 'Confirmed'},
          ],
          'pageNumber': 1,
          'totalCount': 1,
          'totalPages': 1,
          'hasNextPage': false,
        };
      } else if (options.path.endsWith('/jobs/9')) {
        data = {
          'id': 9,
          'title': 'Gia sư',
          'jobType': 1,
          'recruiter': {'id': 'r', 'companyName': 'B'},
          'shifts': [
            {..._shift(3, '08:00:00', '10:00:00'), 'remainingVacancies': 0},
            {..._shift(4, '17:00:00', '19:00:00'), 'remainingVacancies': 0},
          ],
        };
      }
      handler.resolve(
          Response(requestOptions: options, statusCode: 200, data: data));
    }));
    await tester.binding.setSurfaceSize(const Size(420, 1000));
    addTearDown(() => tester.binding.setSurfaceSize(null));
    await tester.pumpWidget(MultiProvider(
      providers: [
        ChangeNotifierProvider<AuthProvider>(create: (_) => _Auth()),
        ChangeNotifierProvider(create: (_) => JobProvider(dio: dio)),
        ChangeNotifierProvider(create: (_) => ApplicationProvider(dio: dio)),
        ChangeNotifierProvider(create: (_) => ProfileProvider(dio: dio)),
        ChangeNotifierProvider<ShiftPairProvider>(
            create: (_) => ShiftPairProvider(api: ShiftPairApi(dio: dio))),
      ],
      child: const MaterialApp(home: JobDetailScreen(jobId: 9)),
    ));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('job-detail-shift-journey-4')), findsOneWidget);
    expect(find.byKey(const Key('job-detail-shift-journey-3')), findsNothing);
  });
}
