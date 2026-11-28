import 'dart:convert';
import 'dart:typed_data';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:campusjob_mobileapp/core/network/api_client.dart';
import 'package:campusjob_mobileapp/models/job_model.dart';
import 'package:campusjob_mobileapp/models/preference_model.dart';
import 'package:campusjob_mobileapp/models/user_model.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/providers/job_provider.dart';
import 'package:campusjob_mobileapp/providers/notification_provider.dart';
import 'package:campusjob_mobileapp/providers/profile_provider.dart';
import 'package:campusjob_mobileapp/providers/recruiter_provider.dart';
import 'package:campusjob_mobileapp/providers/schedule_provider.dart';
import 'package:campusjob_mobileapp/screens/auth/verify_email_otp_screen.dart';
import 'package:campusjob_mobileapp/screens/jobs/job_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_dashboard_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_ekyc_screen.dart';
import 'package:campusjob_mobileapp/screens/schedule/preferences_screen.dart';
import 'package:campusjob_mobileapp/screens/schedule/weekly_schedule_screen.dart';
import 'package:campusjob_mobileapp/widgets/job_card.dart';

class _RecordingAdapter implements HttpClientAdapter {
  final ResponseBody Function(RequestOptions options) handler;
  final List<RequestOptions> requests = [];

  _RecordingAdapter(this.handler);

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    requests.add(options);
    return handler(options);
  }

  @override
  void close({bool force = false}) {}
}

ResponseBody _json(dynamic body, {int status = 200}) {
  return ResponseBody.fromString(
    jsonEncode(body),
    status,
    headers: {
      Headers.contentTypeHeader: ['application/json; charset=utf-8'],
    },
  );
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  setUp(() {
    SharedPreferences.setMockInitialValues({});
  });

  group('Phase 1 (WF01/WF02/WF03) Regression Tests', () {
    test('genderToBackendInt maps MALE/FEMALE/OTHER to 0/1/2 and AuthProvider sends int', () async {
      expect(genderToBackendInt('MALE'), 0);
      expect(genderToBackendInt('FEMALE'), 1);
      expect(genderToBackendInt('OTHER'), 2);
      expect(genderToBackendInt(null), isNull);

      final adapter = _RecordingAdapter((opts) {
        if (opts.path.contains('/account/profile') && opts.method == 'PUT') {
          return _json({
            'id': 'u-1',
            'username': 'sv1',
            'email': 'sv1@fpt.edu.vn',
            'fullName': 'Nguyễn Văn A',
            'role': 'JOBSEEKER',
            'accountStatus': 'ACTIVE',
            'gender': 1,
          });
        }
        return _json({});
      });
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;

      final auth = AuthProvider(dio: dio);
      final ok = await auth.updateAccountProfile(
        fullName: 'Nguyễn Văn A',
        phoneNumber: '0912345678',
        gender: 'FEMALE',
      );

      expect(ok, isTrue);
      final putReq = adapter.requests.firstWhere((r) => r.method == 'PUT');
      expect((putReq.data as Map)['gender'], 1);
      expect(auth.currentUser?.gender, 'FEMALE');
    });

    test('AuthProvider.logout(allDevices: true) calls /auth/logout-all', () async {
      final adapter = _RecordingAdapter((opts) => _json({'message': 'ok'}));
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;
      final auth = AuthProvider(dio: dio);

      await auth.logout(allDevices: true);
      expect(
        adapter.requests.any((r) => r.path.endsWith('/auth/logout-all')),
        isTrue,
      );
    });

    test('ApiClient.extractErrorMessage localizes auth error codes 1002/1006/1009/1010/1014', () {
      DioException makeErr(int code, String msg) => DioException(
            requestOptions: RequestOptions(path: '/auth/login'),
            type: DioExceptionType.badResponse,
            response: Response(
              requestOptions: RequestOptions(path: '/auth/login'),
              statusCode: 400,
              data: {'code': code, 'message': msg},
            ),
          );

      expect(
        ApiClient.extractErrorMessage(
          makeErr(1002, 'Incorrect email or password. Please check again.'),
        ),
        contains('không chính xác'),
      );
      expect(
        ApiClient.extractErrorMessage(makeErr(1006, 'Account locked')),
        contains('bị khóa'),
      );
      expect(
        ApiClient.extractErrorMessage(makeErr(1009, 'Invalid or expired OTP')),
        contains('OTP'),
      );
      expect(
        ApiClient.extractErrorMessage(makeErr(1014, 'Too many failed login attempts')),
        contains('quá nhiều lần'),
      );
    });

    testWidgets('VerifyEmailOtpScreen allows typing email when opened from username login',
        (tester) async {
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = _RecordingAdapter((_) => _json({'message': 'ok'}));

      await tester.pumpWidget(
        ChangeNotifierProvider(
          create: (_) => AuthProvider(dio: dio),
          child: const MaterialApp(
            home: VerifyEmailOtpScreen(email: ''),
          ),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('Email tài khoản *'), findsOneWidget);
      expect(find.text('Mã OTP 6 chữ số'), findsOneWidget);
    });
  });

  group('Phase 2 (WF06) Regression Tests', () {
    test('JobSeekerPreferencesDto defaults all 4 weights to 1.0', () {
      final dto = JobSeekerPreferencesDto.fromJson({'jobSeekerId': 'js-1'});
      expect(dto.weightDistance, 1.0);
      expect(dto.weightSalary, 1.0);
      expect(dto.weightCategory, 1.0);
      expect(dto.weightSchedule, 1.0);
    });

    test('ApplicationProvider.fetchConfirmedApplications does not overwrite applications list',
        () async {
      final adapter = _RecordingAdapter((opts) {
        if (opts.queryParameters['status'] == 'CONFIRMED') {
          return _json({
            'items': [
              {
                'id': 200,
                'jobId': 10,
                'jobTimeSlotId': 1,
                'jobTitle': 'Confirmed Job',
                'companyName': 'Co',
                'status': 'CONFIRMED',
                'appliedAtUtc': '2026-11-18T00:00:00Z',
              }
            ],
            'hasNextPage': false,
          });
        }
        return _json({
          'items': [
            {
              'id': 100,
              'jobId': 9,
              'jobTimeSlotId': 1,
              'jobTitle': 'Offered Job',
              'companyName': 'Co',
              'status': 'OFFERED',
              'appliedAtUtc': '2026-11-18T00:00:00Z',
            }
          ],
        });
      });
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;
      final provider = ApplicationProvider(dio: dio);

      await provider.fetchMyApplications();
      expect(provider.applications.length, 1);
      expect(provider.applications.first.isOffered, isTrue);

      await provider.fetchConfirmedApplications();
      expect(provider.confirmedApplications.length, 1);
      expect(provider.confirmedApplications.first.id, 200);
      // Offer list remains intact!
      expect(provider.applications.length, 1);
      expect(provider.applications.first.isOffered, isTrue);
    });

    testWidgets('PreferencesScreen preserves 0.0-3.0 weights and renders normalized %',
        (tester) async {
      final adapter = _RecordingAdapter((opts) {
        if (opts.path.contains('/job-seekers/me/preferences')) {
          return _json({
            'jobSeekerId': 'js-1',
            'expectedSalaryMin': 35000,
            'maxDistanceKm': 15,
            'weightDistance': 0.0,
            'weightSalary': 2.0,
            'weightCategory': 1.0,
            'weightSchedule': 1.0,
            'preferredCategories': [
              {'categoryId': 1, 'categoryName': 'F&B'},
            ],
            'availableCategories': [
              {'categoryId': 1, 'name': 'F&B'},
            ],
          });
        }
        return _json({});
      });
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;

      await tester.pumpWidget(
        ChangeNotifierProvider(
          create: (_) => ScheduleProvider(dio: dio),
          child: const MaterialApp(home: PreferencesScreen()),
        ),
      );
      await tester.pumpAndSettle();

      // 0.0 (0%), 2.0 (50%), 1.0 (25%), 1.0 (25%)
      expect(find.text('0.0 (0%)'), findsOneWidget);
      expect(find.text('2.0 (50%)'), findsOneWidget);
      expect(find.text('1.0 (25%)'), findsNWidgets(2));
    });

    testWidgets('WeeklyScheduleScreen merges overnight 22:00-06:00 into ONE single chip',
        (tester) async {
      final all24Slots = [
        for (int h = 0; h < 24; h++)
          {
            'timeSlotId': h + 1,
            'startTime': '${h.toString().padLeft(2, '0')}:00:00',
            'endTime': '${((h + 1) % 24).toString().padLeft(2, '0')}:00:00',
          }
      ];
      // Mark hours 0..21 busy on MONDAY (free 22..23) and hours 6..23 busy on TUESDAY (free 0..5)
      // matching CJS-DF-40 cross-midnight overnight rule: D[22..23] + (D+1)[00..05]
      final busyMonday = [
        for (int h = 0; h <= 21; h++)
          {
            'timeSlotId': h + 1,
            'startTime': '${h.toString().padLeft(2, '0')}:00:00',
            'endTime': '${(h + 1).toString().padLeft(2, '0')}:00:00',
          }
      ];
      final busyTuesday = [
        for (int h = 6; h <= 23; h++)
          {
            'timeSlotId': h + 1,
            'startTime': '${h.toString().padLeft(2, '0')}:00:00',
            'endTime': '${((h + 1) % 24).toString().padLeft(2, '0')}:00:00',
          }
      ];
      final adapter = _RecordingAdapter((opts) {
        if (opts.path.contains('/job-seekers/me/schedule')) {
          return _json({
            'jobSeekerId': 'js-1',
            'availableGridSlots': all24Slots,
            'weeklySchedule': [
              {'dayOfWeek': 'MONDAY', 'busySlots': busyMonday},
              {'dayOfWeek': 'TUESDAY', 'busySlots': busyTuesday},
              for (final d in ['WEDNESDAY', 'THURSDAY', 'FRIDAY', 'SATURDAY', 'SUNDAY'])
                {'dayOfWeek': d, 'busySlots': all24Slots},
            ],
            'specificBusyDates': [],
          });
        }
        return _json({'items': []});
      });
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider(create: (_) => ScheduleProvider(dio: dio)),
            ChangeNotifierProvider(create: (_) => ApplicationProvider(dio: dio)),
          ],
          child: const MaterialApp(home: WeeklyScheduleScreen()),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('22:00–06:00 🌙 Ca qua đêm'), findsOneWidget);
      expect(find.text('8h nhận việc / tuần'), findsOneWidget);
    });
  });

  group('Phase 3 (WF07/WF08) Regression Tests', () {
    test('MatchingJobDto parses 4-factor explanation, verified badge, and preserves isSaved', () {
      final dto = MatchingJobDto.fromJson({
        'jobId': 42,
        'title': 'Thiết kế Poster Remote',
        'companyName': 'Studio ABC',
        'category': 'Thiết kế',
        'salaryPerHour': 45000,
        'salaryType': 'PROJECT',
        'salary': 500000,
        'distanceKm': 5.4,
        'matchScore': 0.88,
        'isRemote': true,
        'isCompanyVerified': true,
        'verificationBadgeLabel': 'Doanh nghiệp đã xác minh',
        'explanation': {
          'totalScore': 0.88,
          'distanceScore': 1.0,
          'salaryScore': 0.9,
          'categoryScore': 1.0,
          'scheduleScore': 0.65,
          'highlights': ['Làm việc online linh hoạt', 'Mức lương vượt kỳ vọng'],
        },
      });

      expect(dto.isCompanyVerified, isTrue);
      expect(dto.explanation?.scheduleScore, 0.65);
      final summary = dto.toJobSummary(isSaved: true);
      expect(summary.isSaved, isTrue);
      expect(summary.distanceKm, isNull);
      expect(summary.matchHighlights, contains('Làm việc online linh hoạt'));
      expect(summary.isCompanyVerified, isTrue);
    });

    test('JobProvider syncs saved state across lists and resets filters on clearState', () async {
      final adapter = _RecordingAdapter((opts) {
        if (opts.path.contains('/jobs/featured')) {
          return _json([
            {
              'id': 77,
              'title': 'Barista',
              'companyName': 'Cafe X',
              'categoryId': 1,
              'categoryName': 'F&B',
              'address': 'Hà Nội',
              'latitude': 21.0,
              'longitude': 105.8,
              'urgent': false,
              'availableShiftsCount': 2,
              'isSaved': false,
            }
          ]);
        }
        return _json({'message': 'ok'});
      });
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;
      final jp = JobProvider(dio: dio);

      await jp.fetchFeaturedJobs();
      expect(jp.isJobSaved(77), isFalse);

      final saved = await jp.toggleSaveJob(77);
      expect(saved, isTrue);
      expect(jp.isJobSaved(77), isTrue);
      expect(jp.featuredJobs.first.isSaved, isTrue);
      expect(jp.savedJobs.any((j) => j.id == 77), isTrue);

      await jp.searchJobs(keyword: 'barista', remoteOnly: true);
      expect(jp.searchKeyword, 'barista');
      expect(jp.filterRemoteOnly, isTrue);

      jp.clearState();
      expect(jp.searchKeyword, isEmpty);
      expect(jp.filterRemoteOnly, isFalse);
      expect(jp.isJobSaved(77), isFalse);
    });

    testWidgets('JobCard displays Online / Từ xa for remote jobs, highlights, and handles empty shift time',
        (tester) async {
      final job = JobSummaryDto(
        id: 1,
        title: 'Content Writer Online',
        companyName: 'Media Hub',
        categoryId: 2,
        categoryName: 'Marketing',
        address: 'Quận 1',
        latitude: 10.7,
        longitude: 106.7,
        salaryPerHour: 40000,
        urgent: false,
        distanceKm: 7.5,
        nextStartTime: '',
        nextEndTime: '',
        availableShiftsCount: 1,
        matchScore: 0.91,
        matchHighlights: const ['Phù hợp lịch rảnh'],
        scoreExplanation: const ScoreExplanationDto(
          totalScore: 0.91,
          distanceScore: 1.0,
          salaryScore: 0.9,
          categoryScore: 1.0,
          scheduleScore: 0.7,
          highlights: ['Phù hợp lịch rảnh'],
        ),
        isRemote: true,
      );

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: JobCard(job: job, onTap: () {}, onToggleSave: () {}),
          ),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('Online / Từ xa'), findsOneWidget);
      expect(find.text('7.5 km'), findsNothing);
      expect(find.text('✦ Phù hợp lịch rảnh'), findsOneWidget);
      expect(find.text('Một phần ca trùng lịch'), findsOneWidget);
    });

    testWidgets('JobDetailScreen sums shift remainingVacancies instead of showing Còn 0 vị trí',
        (tester) async {
      final adapter = _RecordingAdapter((opts) {
        if (opts.path.endsWith('/jobs/55')) {
          return _json({
            'id': 55,
            'title': 'Phụ bếp cuối tuần',
            'description': 'Hỗ trợ bếp',
            'categoryId': 1,
            'categoryName': 'F&B',
            'address': 'Cầu Giấy, Hà Nội',
            'latitude': 0.0,
            'longitude': 0.0,
            'salary': 35000,
            'salaryType': 'HOURLY',
            'urgent': false,
            'jobType': 1,
            'remainingVacancies': 0,
            'isRemote': true,
            'recruiter': {
              'id': 'r-1',
              'companyName': 'Quán Ngon',
              'isVerified': true,
              'verificationBadgeLabel': 'Cửa hàng đã xác minh',
            },
            'shifts': [
              {
                'id': 1,
                'workDate': '2026-11-25',
                'startTime': '17:00:00',
                'endTime': '21:00:00',
                'vacancies': 4,
                'appliedCount': 1,
                'remainingVacancies': 3,
              },
              {
                'id': 2,
                'workDate': '2026-11-26',
                'startTime': '17:00:00',
                'endTime': '21:00:00',
                'vacancies': 2,
                'appliedCount': 0,
                'remainingVacancies': 2,
              },
            ],
          });
        }
        return _json({'items': []});
      });
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider(create: (_) => AuthProvider(dio: dio)),
            ChangeNotifierProvider(create: (_) => JobProvider(dio: dio)),
            ChangeNotifierProvider(create: (_) => ApplicationProvider(dio: dio)),
            ChangeNotifierProvider(create: (_) => ProfileProvider(dio: dio)),
          ],
          child: const MaterialApp(home: JobDetailScreen(jobId: 55)),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('Đã nhận 1/6 · Còn 5 vị trí'), findsOneWidget);
      expect(find.text('Còn 0 vị trí'), findsNothing);
    });
  });

  group('Phase 4 (WF11/WF12) Regression Tests', () {
    testWidgets('RecruiterDashboardScreen uses verifiedBadgeLabel and shows callout when unverified',
        (tester) async {
      final adapter = _RecordingAdapter((opts) {
        if (opts.path.contains('/dashboards/recruiter')) {
          return _json({
            'openJobsCount': 2,
            'totalJobsCount': 3,
            'pendingApplicationsCount': 1,
            'confirmedShiftsCount': 0,
            'quota': {'normalPostsRemaining': 5, 'urgentPostsRemaining': 2},
          });
        }
        if (opts.path.contains('/recruiters/me/profile')) {
          return _json({
            'id': 'r-1',
            'companyName': 'Cà Phê Sinh Viên',
            'isVerified': false,
            'employerType': 'HOUSEHOLD_STORE',
            'verificationStatus': 'UNVERIFIED',
          });
        }
        if (opts.path.contains('/recruiters/me/verification')) {
          return _json({
            'isVerified': false,
            'employerType': 'HOUSEHOLD_STORE',
            'verificationStatus': 'UNVERIFIED',
            'history': [],
          });
        }
        return _json({'items': []});
      });
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider(create: (_) => AuthProvider(dio: dio)),
            ChangeNotifierProvider(create: (_) => RecruiterProvider(dio: dio)),
            ChangeNotifierProvider(create: (_) => NotificationProvider(dio: dio)),
          ],
          child: const MaterialApp(home: RecruiterDashboardScreen()),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('eKYC đã xác minh'), findsNothing);
      expect(find.text('Xác minh nhà tuyển dụng để tăng độ tin cậy'), findsOneWidget);
    });

    testWidgets('RecruiterEkycScreen hides form & Cập nhật button when verified recruiter has PENDING_REVIEW update',
        (tester) async {
      final adapter = _RecordingAdapter((opts) {
        if (opts.path.contains('/recruiters/me/profile')) {
          return _json({
            'id': 'r-1',
            'companyName': 'Công ty ABC',
            'isVerified': true,
            'employerType': 'ENTERPRISE',
            'verificationStatus': 'VERIFIED',
            'verifiedBadgeLabel': 'Doanh nghiệp đã xác minh',
          });
        }
        if (opts.path.contains('/recruiters/me/verification')) {
          return _json({
            'isVerified': true,
            'employerType': 'ENTERPRISE',
            'verificationStatus': 'VERIFIED',
            'verifiedBadgeLabel': 'Doanh nghiệp đã xác minh',
            'latestRequest': {
              'id': 99,
              'employerType': 'ENTERPRISE',
              'status': 'PENDING_REVIEW',
              'contactPersonName': 'Nguyễn A',
              'contactPersonRole': 'HR',
              'contactPhone': '0912345678',
              'contactEmail': 'hr@abc.vn',
              'workplaceAddress': 'Hà Nội',
              'submittedAtUtc': '2026-11-19T10:00:00Z',
              'documents': [],
            },
            'history': [],
          });
        }
        return _json({});
      });
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'))
        ..httpClientAdapter = adapter;

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider(create: (_) => AuthProvider(dio: dio)),
            ChangeNotifierProvider(create: (_) => RecruiterProvider(dio: dio)),
          ],
          child: const MaterialApp(home: RecruiterEkycScreen()),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('Doanh nghiệp đã xác minh'), findsOneWidget);
      expect(find.textContaining('Hồ sơ #99'), findsOneWidget);
      expect(find.text('Cập nhật'), findsNothing);
      expect(find.text('1. Loại hình nhà tuyển dụng *'), findsNothing);
    });
  });
}
