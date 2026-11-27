import 'dart:convert';
import 'dart:typed_data';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:provider/provider.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:campusjob_mobileapp/core/storage/secure_storage.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/providers/community_provider.dart';
import 'package:campusjob_mobileapp/providers/job_provider.dart';
import 'package:campusjob_mobileapp/providers/notification_provider.dart';
import 'package:campusjob_mobileapp/providers/profile_provider.dart';
import 'package:campusjob_mobileapp/providers/recruiter_provider.dart';
import 'package:campusjob_mobileapp/providers/schedule_provider.dart';
import 'package:campusjob_mobileapp/screens/jobs/job_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/jobs/job_discovery_screen.dart';
import 'package:campusjob_mobileapp/screens/main_nav_screen.dart';
import 'package:campusjob_mobileapp/widgets/campusjob_logo.dart';

class _MemStorage implements SecureStorage {
  String? accessToken;
  String? refreshToken;
  String? cachedUser;
  String? baseUrl;

  @override
  Future<void> clearAuthSession() async {
    accessToken = null;
    refreshToken = null;
    cachedUser = null;
  }

  @override
  Future<String?> getAccessToken() async => accessToken;

  @override
  Future<String?> getBaseUrl() async => baseUrl;

  @override
  Future<String?> getCachedUser() async => cachedUser;

  @override
  Future<String?> getRefreshToken() async => refreshToken;

  @override
  Future<void> saveAccessToken(String token) async => accessToken = token;

  @override
  Future<void> saveBaseUrl(String url) async => baseUrl = url;

  @override
  Future<void> saveCachedUser(String userJson) async => cachedUser = userJson;

  @override
  Future<void> saveRefreshToken(String token) async => refreshToken = token;
}

class _StubAdapter implements HttpClientAdapter {
  final ResponseBody Function(RequestOptions options) onRequest;
  _StubAdapter(this.onRequest);

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async =>
      onRequest(options);

  @override
  void close({bool force = false}) {}
}

ResponseBody _json(dynamic data, [int statusCode = 200]) {
  return ResponseBody.fromString(
    jsonEncode(data),
    statusCode,
    headers: {
      Headers.contentTypeHeader: [Headers.jsonContentType],
    },
  );
}

Dio _buildHomeStubDio() {
  final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
  dio.httpClientAdapter = _StubAdapter((options) {
    if (options.path == '/jobs/101') {
      return _json({
        'id': 101,
        'title': 'Thiết kế Website giới thiệu sản phẩm',
        'description': 'Thiết kế giao diện và triển khai responsive cho trang chủ.',
        'requirements': 'Có kinh nghiệm Flutter hoặc React.',
        'urgent': false,
        'address': 'Cầu Giấy, Hà Nội',
        'latitude': 21.03,
        'longitude': 105.78,
        'salaryType': 'PROJECT',
        'salary': 5000000,
        'salaryDisplay': '5.000.000đ/dự án',
        'categoryId': 8,
        'categoryName': 'Thiết kế đồ họa & Media',
        'recruiter': {
          'id': 'rec-1',
          'companyName': 'Studio Sáng Tạo',
          'isVerified': true,
        },
        'shifts': [],
        'recurringShifts': [],
        'requiredSkills': [
          {'skillId': 1, 'skillName': 'Flutter', 'minimumLevel': 'Cơ bản'},
        ],
        'candidateCriteria': [
          {
            'id': 1,
            'criterionName': 'Đúng hạn',
            'criterionValue': 'Bàn giao đúng tiến độ',
            'isRequired': true,
          },
        ],
        'jobType': 3,
        'vacancies': 1,
        'remainingVacancies': 1,
        'isSaved': false,
        'hasApplied': false,
      });
    }
    if (options.path.contains('/auth/me')) {
      return _json({
        'userId': 'seeker-1',
        'fullName': 'Nguyễn Văn A',
        'email': 'student@fpt.edu.vn',
        'role': 'JOBSEEKER',
        'accountStatus': 'ACTIVE',
      });
    }
    if (options.path.contains('/job-seekers/me/profile')) {
      return _json({
        'userId': 'seeker-1',
        'displayName': 'Nguyễn Văn A',
        'latitude': 21.03,
        'longitude': 105.78,
      });
    }
    if (options.path.contains('/job-seekers/me/schedule')) {
      return _json({
        'jobSeekerId': 'seeker-1',
        'availableGridSlots': [],
        'weeklySchedule': [],
        'specificBusyDates': [],
      });
    }
    if (options.path.contains('/notifications') || options.path.contains('/community')) {
      return _json({'items': [], 'totalCount': 0, 'unreadCount': 0});
    }
    if (options.path.contains('/categories')) {
      return _json([
        {'id': 1, 'name': 'F&B - Nhà hàng & Quán cà phê'},
        {'id': 2, 'name': 'Gia sư & Dạy kèm'},
        {'id': 3, 'name': 'Bán hàng & Thu ngân'},
        {'id': 4, 'name': 'Lễ tân & Sự kiện'},
      ]);
    }
    if (options.path.contains('/job-seekers/me/matching-jobs')) {
      return _json([
        {
          'jobId': 303,
          'title': 'Gia sư Toán lớp 9 (Gợi ý)',
          'companyName': 'Trung tâm Trí Việt',
          'category': 'Gia sư & Dạy kèm',
          'address': 'Thanh Xuân, Hà Nội',
          'salaryPerHour': 120000,
          'distanceKm': 2.5,
          'matchScore': 92,
          'urgent': false,
          'availableShiftsCount': 1,
        },
      ]);
    }
    if (options.path.contains('/jobs/featured') ||
        options.path == '/jobs') {
      final list = [
        {
          'id': 101,
          'title': 'Nhân viên phục vụ quán cà phê (Part-time)',
          'companyName': 'Góc Mộc Café',
          'categoryId': 1,
          'categoryName': 'F&B',
          'address': 'Cầu Giấy, Hà Nội',
          'latitude': 21.03,
          'longitude': 105.78,
          'salaryPerHour': 25000,
          'urgent': true,
          'nextStartTime': '13:00:00',
          'nextEndTime': '18:00:00',
          'availableShiftsCount': 2,
          'isSaved': false,
          'isCompanyVerified': true,
        },
        {
          'id': 102,
          'title': 'Nhân viên bán hàng (Part-time)',
          'companyName': 'Mây Mart',
          'categoryId': 3,
          'categoryName': 'Bán hàng',
          'address': 'Đống Đa, Hà Nội',
          'latitude': 21.01,
          'longitude': 105.82,
          'salaryPerHour': 30000,
          'urgent': true,
          'nextStartTime': '17:00:00',
          'nextEndTime': '22:00:00',
          'availableShiftsCount': 1,
          'isSaved': false,
          'isCompanyVerified': true,
        },
      ];
      return _json(options.path == '/jobs' ? {'items': list} : list);
    }
    return _json([]);
  });
  return dio;
}

void main() {
  setUp(() {
    SharedPreferences.setMockInitialValues({});
    GoogleFonts.config.allowRuntimeFetching = false;
  });

  test('tryAutoLogin enters Guest mode when no token is saved', () async {
    final dio = _buildHomeStubDio();
    final auth = AuthProvider(dio: dio, storage: _MemStorage());

    await auth.tryAutoLogin();

    expect(auth.isInitialized, isTrue);
    expect(auth.isAuthenticated, isFalse);
    expect(auth.isGuest, isTrue);
  });

  testWidgets('HomeScreen renders mockup sections, logo and jobs without overflow',
      (tester) async {
    tester.view.physicalSize = const Size(390 * 2, 844 * 2);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final dio = _buildHomeStubDio();
    final auth = AuthProvider(dio: dio, storage: _MemStorage())..enterGuestMode();

    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider<AuthProvider>.value(value: auth),
          ChangeNotifierProvider(create: (_) => JobProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => ApplicationProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => ScheduleProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => CommunityProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => ProfileProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => RecruiterProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => NotificationProvider(dio: dio)),
        ],
        child: const MaterialApp(home: MainNavScreen()),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.byType(CampusJobLogo), findsOneWidget);
    expect(find.text('Tìm công việc, công ty, địa điểm...'), findsOneWidget);
    expect(find.text('Linh hoạt thời gian'), findsOneWidget);
    expect(find.text('Gần bạn'), findsOneWidget);
    expect(find.text('Tuyển gấp'), findsWidgets);
    expect(find.text('Việc của tôi'), findsWidgets);
    expect(find.text('Khám phá theo ngành nghề'), findsOneWidget);
    expect(find.text('Việc làm tuyển gấp'), findsOneWidget);
    expect(find.text('Việc làm nổi bật'), findsOneWidget);
    expect(find.text('Việc làm gợi ý cho bạn'), findsNothing);
    expect(find.text('Được gợi ý cho bạn'), findsNothing);
    expect(
      find.text('Nhân viên phục vụ quán cà phê (Part-time)'),
      findsWidgets,
    );
    expect(find.text('Cập nhật ngay'), findsOneWidget);

    final urgentTop = tester.getTopLeft(find.text('Việc làm tuyển gấp')).dy;
    final featuredTop = tester.getTopLeft(find.text('Việc làm nổi bật')).dy;
    expect(urgentTop, lessThan(featuredTop));
  });

  testWidgets(
      'HomeScreen shows Việc làm gợi ý cho bạn after Tuyển gấp and Nổi bật when logged in as JobSeeker',
      (tester) async {
    tester.view.physicalSize = const Size(390 * 2, 844 * 2);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final dio = _buildHomeStubDio();
    final auth = AuthProvider(dio: dio, storage: _MemStorage());
    await auth.loginWithGoogleSessionData({
      'accessToken': 'fake-jwt-token',
      'refreshToken': 'fake-refresh-token',
      'expiresInSeconds': 3600,
      'user': {
        'id': 'seeker-1',
        'username': 'seeker_1',
        'email': 'student@fpt.edu.vn',
        'fullName': 'Nguyễn Văn A',
        'role': 'JOBSEEKER',
        'accountStatus': 'ACTIVE',
      },
    });

    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider<AuthProvider>.value(value: auth),
          ChangeNotifierProvider(create: (_) => JobProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => ApplicationProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => ScheduleProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => CommunityProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => ProfileProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => RecruiterProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => NotificationProvider(dio: dio)),
        ],
        child: const MaterialApp(home: MainNavScreen()),
      ),
    );
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 300));

    expect(find.text('Việc làm tuyển gấp'), findsOneWidget);
    expect(find.text('Việc làm nổi bật'), findsOneWidget);
    expect(find.text('Việc làm gợi ý cho bạn'), findsOneWidget);
    expect(find.text('Được gợi ý cho bạn'), findsOneWidget);
    expect(find.text('Gia sư Toán lớp 9 (Gợi ý)'), findsOneWidget);

    final urgentTop = tester.getTopLeft(find.text('Việc làm tuyển gấp')).dy;
    final featuredTop = tester.getTopLeft(find.text('Việc làm nổi bật')).dy;
    final recommendedTop =
        tester.getTopLeft(find.text('Việc làm gợi ý cho bạn')).dy;
    expect(urgentTop, lessThan(featuredTop));
    expect(featuredTop, lessThan(recommendedTop));
  });

  testWidgets('JobDetailScreen renders body and keeps bottom bar at the bottom',
      (tester) async {
    tester.view.physicalSize = const Size(390 * 2, 844 * 2);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final dio = _buildHomeStubDio();
    final auth = AuthProvider(dio: dio, storage: _MemStorage())..enterGuestMode();

    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider<AuthProvider>.value(value: auth),
          ChangeNotifierProvider(create: (_) => JobProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => ApplicationProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => ProfileProvider(dio: dio)),
        ],
        child: const MaterialApp(home: JobDetailScreen(jobId: 101)),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Chi tiết công việc'), findsOneWidget);
    expect(find.text('Thiết kế Website giới thiệu sản phẩm'), findsOneWidget);
    expect(find.text('Mô tả công việc'), findsOneWidget);
    expect(find.text('Kỹ năng yêu cầu'), findsOneWidget);
    expect(find.text('Bản đồ vị trí'), findsOneWidget);
    expect(find.text('Google Maps'), findsOneWidget);
    expect(find.text('Lưu ý an toàn khi ứng tuyển'), findsOneWidget);
    expect(find.text('5.000.000đ/dự án'), findsWidgets);
    expect(find.text('Ứng tuyển ngay'), findsOneWidget);

    final applyButtonTop = tester.getTopLeft(find.text('Ứng tuyển ngay')).dy;
    expect(applyButtonTop, greaterThan(600));
  });

  testWidgets('JobDiscoveryScreen renders Web-aligned Hero, 5 tabs, showcases and list without overflow',
      (tester) async {
    tester.view.physicalSize = const Size(390 * 2, 844 * 2);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final dio = _buildHomeStubDio();
    final auth = AuthProvider(dio: dio, storage: _MemStorage())..enterGuestMode();

    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider<AuthProvider>.value(value: auth),
          ChangeNotifierProvider(create: (_) => JobProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => NotificationProvider(dio: dio)),
        ],
        child: const MaterialApp(home: JobDiscoveryScreen()),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Tìm việc làm'), findsOneWidget);
    expect(
      find.text('Tìm việc làm part-time phù hợp với sinh viên'),
      findsOneWidget,
    );
    expect(find.text('Tất cả việc làm'), findsOneWidget);
    expect(find.text('Tuyển gấp'), findsWidgets);
    expect(find.text('Nổi bật'), findsOneWidget);
    expect(find.text('Gợi ý cho bạn'), findsOneWidget);
    expect(find.text('Theo dõi'), findsOneWidget);
    expect(find.text('Công việc tuyển gấp'), findsOneWidget);
    expect(find.text('Công việc nổi bật'), findsOneWidget);
    expect(find.text('Bản đồ'), findsOneWidget);
  });
}
