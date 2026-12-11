import 'dart:convert';
import 'dart:typed_data';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:provider/provider.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:campusjob_mobileapp/core/network/api_client.dart';
import 'package:campusjob_mobileapp/core/storage/secure_storage.dart';
import 'package:campusjob_mobileapp/core/utils/html_text_formatter.dart';
import 'package:campusjob_mobileapp/models/community_model.dart';
import 'package:campusjob_mobileapp/models/notification_model.dart';
import 'package:campusjob_mobileapp/models/preference_model.dart';
import 'package:campusjob_mobileapp/models/recruiter_model.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/providers/community_provider.dart';
import 'package:campusjob_mobileapp/providers/job_provider.dart';
import 'package:campusjob_mobileapp/providers/notification_provider.dart';
import 'package:campusjob_mobileapp/providers/profile_provider.dart';
import 'package:campusjob_mobileapp/providers/recruiter_provider.dart';
import 'package:campusjob_mobileapp/providers/schedule_provider.dart';
import 'package:campusjob_mobileapp/screens/auth/login_screen.dart';
import 'package:campusjob_mobileapp/screens/auth/register_screen.dart';
import 'package:campusjob_mobileapp/screens/community/community_feed_screen.dart';
import 'package:campusjob_mobileapp/screens/community/post_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_candidate_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_candidates_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_jobs_screen.dart';
import 'package:campusjob_mobileapp/screens/main_nav_screen.dart';
import 'package:campusjob_mobileapp/widgets/status_badge.dart';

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

class _CapturedCall {
  final String method;
  final String path;
  final dynamic data;

  _CapturedCall(this.method, this.path, this.data);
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

void main() {
  setUp(() {
    SharedPreferences.setMockInitialValues({});
    GoogleFonts.config.allowRuntimeFetching = false;
  });

  group('1. Backend Contract DTO Compatibility Tests', () {
    test('CommunityPost & CommunityComment parse real BE camelCase fields', () {
      final post = CommunityPost.fromJson({
        'id': 7,
        'authorId': 'usr-1',
        'authorName': 'Minh Anh',
        'authorRole': 'RECRUITER',
        'content': 'Chia sẻ kinh nghiệm phỏng vấn',
        'type': 'TIP',
        'likeCount': 12,
        'commentCount': 4,
        'createdAtUtc': '2026-11-16T08:00:00Z',
      });
      expect(post.likesCount, 12);
      expect(post.commentsCount, 4);
      expect(post.authorRole, 'RECRUITER');
      expect(post.type, 'TIP');

      final comment = CommunityComment.fromJson({
        'id': 19,
        'postId': 7,
        'userId': 'usr-2',
        'userName': 'Hiếu SV',
        'userRole': 'JOBSEEKER',
        'content': 'Bài viết rất hữu ích!',
        'createdAtUtc': '2026-11-16T09:00:00Z',
      });
      expect(comment.authorId, 'usr-2');
      expect(comment.authorName, 'Hiếu SV');
      expect(comment.authorRole, 'JOBSEEKER');
    });

    test('NotificationDto reads notificationType fallback & Preferences reads weightSchedule', () {
      final notif = NotificationDto.fromJson({
        'id': 3,
        'notificationType': 'OFFER',
        'title': 'Bạn nhận được Offer mới',
        'content': 'Ca sáng Thứ 7',
        'isRead': false,
        'createdAtUtc': '2026-11-16T09:30:00Z',
      });
      expect(notif.type, 'OFFER');

      final prefs = JobSeekerPreferencesDto.fromJson({
        'jobSeekerId': 'js-1',
        'maxDistanceKm': 8,
        'weightDistance': 0.3,
        'weightSalary': 0.3,
        'weightCategory': 0.2,
        'weightSchedule': 0.2,
      });
      expect(prefs.weightSchedule, 0.2);
    });

    test('Recruiter DTOs parse dashboard, jobs, candidates & packages', () {
      final dash = RecruiterDashboardDto.fromJson({
        'openJobsCount': 4,
        'totalJobsCount': 9,
        'pendingApplicationsCount': 6,
        'offeredApplicationsCount': 2,
        'confirmedApplicationsCount': 5,
        'completedApplicationsCount': 10,
        'rejectedApplicationsCount': 1,
        'totalApplicationsCount': 24,
        'quota': {
          'normalPostsRemaining': 5,
          'urgentPostsRemaining': 2,
        },
        'recentPendingCandidates': [
          {
            'applicationId': 91,
            'jobId': 12,
            'jobTitle': 'Phục vụ bàn',
            'jobSeekerId': 'sv-1',
            'fullName': 'Nguyễn Thảo',
            'appliedAtUtc': '2026-11-16T07:00:00Z',
            'matchedCriteriaCount': 3,
            'totalCriteriaCount': 3,
          },
        ],
        'recentJobs': [
          {
            'id': 12,
            'title': 'Phục vụ bàn',
            'status': 1,
            'statusName': 'OPEN',
            'createdAtUtc': '2026-11-15T07:00:00Z',
            'totalApplications': 8,
            'shiftsCount': 4,
          },
        ],
      });
      expect(dash.openJobsCount, 4);
      expect(dash.quota.normalPostsRemaining, 5);
      expect(dash.quota.urgentPostsRemaining, 2);
      expect(dash.recentPendingCandidates.single.fullName, 'Nguyễn Thảo');
      expect(dash.recentJobs.single.status, 'OPEN');

      final candidate = RecruiterCandidateItemDto.fromJson({
        'applicationId': 91,
        'jobId': 12,
        'jobSeekerId': 'sv-1',
        'fullName': 'Nguyễn Thảo',
        'status': 0,
        'appliedAtUtc': '2026-11-16T07:00:00Z',
        'skills': [
          {'skillId': 1, 'skillName': 'Pha chế'},
          'Giao tiếp',
        ],
      });
      expect(candidate.status, 'PENDING');
      expect(candidate.skills, ['Pha chế', 'Giao tiếp']);

      final pkg = PackageDto.fromJson({
        'id': 2,
        'name': 'Gói Pro Tuyển Nhanh',
        'price': 199000,
        'normalPostLimit': 10,
        'urgentPostLimit': 3,
      });
      expect(pkg.price, 199000);
      expect(pkg.urgentPostLimit, 3);
    });
  });

  group('2. RecruiterProvider API Wiring Tests', () {
    test('calls exact Backend endpoints for dashboard, jobs, candidates and PayOS checkout', () async {
      final calls = <_CapturedCall>[];
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        calls.add(_CapturedCall(options.method, options.path, options.data));

        dynamic body = <String, dynamic>{};
        if (options.path.endsWith('/dashboards/recruiter')) {
          body = {
            'openJobsCount': 3,
            'totalJobsCount': 5,
            'pendingApplicationsCount': 4,
            'offeredApplicationsCount': 1,
            'confirmedApplicationsCount': 2,
            'completedApplicationsCount': 6,
            'rejectedApplicationsCount': 0,
            'totalApplicationsCount': 13,
            'quota': {'normalPostsRemaining': 8, 'urgentPostsRemaining': 2},
            'recentPendingCandidates': [],
            'recentJobs': [],
          };
        } else if (options.path.endsWith('/jobs/my-jobs')) {
          body = {
            'items': [
              {
                'id': 50,
                'categoryId': 1,
                'categoryName': 'F&B',
                'title': 'Barista ca sáng',
                'urgent': true,
                'address': 'Thủ Đức',
                'salary': 35000,
                'salaryType': 'HOURLY',
                'status': 'OPEN',
                'createdAtUtc': '2026-11-16T07:00:00Z',
                'totalApplications': 2,
              }
            ],
          };
        } else if (options.path.endsWith('/payments/create-checkout')) {
          body = {
            'purchaseId': 101,
            'packageId': 2,
            'packageName': 'Gói Pro',
            'orderCode': 20261116,
            'pricePaid': 199000,
            'status': 'PENDING',
            'checkoutUrl': 'https://pay.payos.vn/web/abc',
            'qrCode': 'QR_PAYOS_123',
          };
        }

        return ResponseBody.fromString(
          jsonEncode(body),
          200,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      final provider = RecruiterProvider(dio: dio);

      await provider.fetchDashboard();
      expect(provider.dashboard?.openJobsCount, 3);
      expect(provider.quota?.normalPostsRemaining, 8);

      await provider.fetchMyJobs();
      expect(provider.myJobs.single.title, 'Barista ca sáng');

      final offerSent = await provider.sendCandidateOffer(50, 901);
      expect(offerSent, isTrue);

      final checkout = await provider.createPackageCheckout(2);
      expect(checkout?.orderCode, 20261116);
      expect(checkout?.qrCode, 'QR_PAYOS_123');

      expect(
        calls.any((c) => c.method == 'GET' && c.path.endsWith('/dashboards/recruiter')),
        isTrue,
      );
      expect(
        calls.any((c) => c.method == 'POST' && c.path.endsWith('/jobs/50/applications/901/offer')),
        isTrue,
      );
      expect(
        calls.any((c) => c.method == 'POST' && c.path.endsWith('/payments/create-checkout')),
        isTrue,
      );
    });
  });

  group('3. Role Splitting UI & StatusBadge Tests', () {
    Future<void> pumpMainNavForRole(WidgetTester tester, String role) async {
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        final userJson = {
          'id': 'u-$role',
          'username': 'user_$role',
          'email': '$role@campusjob.vn',
          'fullName': role == 'RECRUITER' ? 'Công ty Test' : 'Sinh viên Test',
          'role': role,
          'accountStatus': 'ACTIVE',
        };
        dynamic body = <String, dynamic>{};
        if (options.path.endsWith('/auth/login')) {
          body = {
            'accessToken': 'tok-$role',
            'refreshToken': 'ref-$role',
            'expiresInSeconds': 3600,
            'user': userJson,
          };
        } else if (options.path.endsWith('/account/profile')) {
          body = userJson;
        } else if (options.path.endsWith('/dashboards/recruiter')) {
          body = {
            'openJobsCount': 1,
            'totalJobsCount': 1,
            'pendingApplicationsCount': 0,
            'offeredApplicationsCount': 0,
            'confirmedApplicationsCount': 0,
            'completedApplicationsCount': 0,
            'rejectedApplicationsCount': 0,
            'totalApplicationsCount': 0,
            'quota': {'normalPostsRemaining': 5, 'urgentPostsRemaining': 3},
            'recentPendingCandidates': [],
            'recentJobs': [],
          };
        } else if (options.path.endsWith('/recruiters/me/profile')) {
          body = {
            'id': 'u-RECRUITER',
            'companyName': 'The Coffee Lab',
            'isVerified': false,
          };
        } else if (options.path.endsWith('/recruiters/me/quota')) {
          body = {
            'recruiterId': 'u-RECRUITER',
            'normalPostsRemaining': 5,
            'urgentPostsRemaining': 3,
          };
        } else if (options.path.endsWith('/categories') ||
            options.path.endsWith('/jobs/featured') ||
            options.path.endsWith('/job-seekers/me/matching-jobs')) {
          body = [];
        } else {
          body = {'items': []};
        }

        return ResponseBody.fromString(
          jsonEncode(body),
          200,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      final storage = _MemStorage();
      final authProvider = AuthProvider(dio: dio, storage: storage);
      await authProvider.loginWithGoogleSessionData({
        'accessToken': 'tok-$role',
        'refreshToken': 'ref-$role',
        'expiresInSeconds': 3600,
        'user': {
          'id': 'u-$role',
          'username': 'user_$role',
          'email': '$role@campusjob.vn',
          'fullName': role == 'RECRUITER' ? 'Công ty Test' : 'Sinh viên Test',
          'role': role,
          'accountStatus': 'ACTIVE',
        },
      });

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<AuthProvider>.value(value: authProvider),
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
      await tester.pump(const Duration(milliseconds: 100));
    }

    testWidgets('MainNavScreen renders JOBSEEKER navigation tabs for Sinh viên',
        (tester) async {
      await pumpMainNavForRole(tester, 'JOBSEEKER');

      expect(find.text('Trang chủ'), findsWidgets);
      expect(find.text('Tìm việc'), findsWidgets);
      expect(find.text('Lịch cá nhân'), findsWidgets);
      expect(find.text('Cộng đồng'), findsWidgets);
      expect(find.text('Cá nhân'), findsWidgets);

      expect(find.text('Tổng quan'), findsNothing);
      expect(find.text('Tin tuyển'), findsNothing);
      expect(find.text('Ứng viên'), findsNothing);
    });

    testWidgets('MainNavScreen renders RECRUITER navigation tabs for Nhà tuyển dụng',
        (tester) async {
      await pumpMainNavForRole(tester, 'RECRUITER');

      expect(find.text('Tổng quan'), findsWidgets);
      expect(find.text('Tin tuyển'), findsWidgets);
      expect(find.text('Ứng viên'), findsWidgets);
      expect(find.text('Cộng đồng'), findsWidgets);
      expect(find.text('Tài khoản'), findsWidgets);

      expect(find.text('Trang chủ'), findsNothing);
      expect(find.text('Lịch cá nhân'), findsNothing);
    });

    testWidgets('RegisterScreen toggles CompanyName field when selecting Nhà tuyển dụng',
        (tester) async {
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      final authProvider = AuthProvider(dio: dio, storage: _MemStorage());

      await tester.pumpWidget(
        ChangeNotifierProvider<AuthProvider>.value(
          value: authProvider,
          child: const MaterialApp(home: RegisterScreen()),
        ),
      );

      expect(find.text('Tên doanh nghiệp / Cửa hàng'), findsNothing);
      expect(find.text('Email'), findsOneWidget);
      expect(find.text('Nhập email của bạn'), findsOneWidget);
      expect(find.text('Nhập mật khẩu của bạn'), findsOneWidget);
      expect(find.text('Nhập lại mật khẩu của bạn'), findsOneWidget);
      await tester.tap(find.text('Nhà tuyển dụng'));
      await tester.pumpAndSettle();

      expect(find.text('Tên doanh nghiệp / Cửa hàng'), findsOneWidget);
      expect(find.text('Đăng ký Nhà tuyển dụng'), findsOneWidget);
    });

    testWidgets('StatusBadge renders Recruiter job & payment labels correctly',
        (tester) async {
      await tester.pumpWidget(
        const MaterialApp(
          home: Scaffold(
            body: Column(
              children: [
                StatusBadge(status: 'OPEN'),
                StatusBadge(status: 'PAID'),
                StatusBadge(status: 'DRAFT'),
              ],
            ),
          ),
        ),
      );

      expect(find.text('Đang tuyển'), findsOneWidget);
      expect(find.text('Đã thanh toán'), findsOneWidget);
      expect(find.text('Bản nháp'), findsOneWidget);
    });
  });

  group('4. Google Sign-In Flow & Role Check Tests', () {
    testWidgets('LoginScreen renders Google Sign-In button', (tester) async {
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      final authProvider = AuthProvider(dio: dio, storage: _MemStorage());

      await tester.pumpWidget(
        ChangeNotifierProvider<AuthProvider>.value(
          value: authProvider,
          child: const MaterialApp(home: LoginScreen()),
        ),
      );

      expect(find.byKey(const Key('google_signin_button')), findsOneWidget);
      expect(find.text('Đăng nhập bằng Google'), findsOneWidget);
    });

    test('loginWithGoogleSessionData permits JOBSEEKER/RECRUITER and rejects ADMIN',
        () async {
      final storage = _MemStorage();
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      final provider = AuthProvider(dio: dio, storage: storage);

      final denied = await provider.loginWithGoogleSessionData({
        'accessToken': 'tok-admin',
        'expiresInSeconds': 3600,
        'user': {
          'id': 'a1',
          'username': 'admin',
          'email': 'admin@campusjob.vn',
          'role': 'ADMIN',
          'accountStatus': 'ACTIVE',
        },
      });
      expect(denied, isFalse);
      expect(provider.isAuthenticated, isFalse);
      expect(provider.errorMessage, AuthProvider.roleNotAllowedMessage);
      expect(storage.accessToken, isNull);

      final ok = await provider.loginWithGoogleSessionData({
        'accessToken': 'tok-seeker',
        'expiresInSeconds': 3600,
        'user': {
          'id': 's1',
          'username': 'google_abc',
          'email': 'sv@gmail.com',
          'fullName': 'Nguyễn Sinh Viên',
          'role': 'JOBSEEKER',
          'accountStatus': 'ACTIVE',
        },
      });
      expect(ok, isTrue);
      expect(provider.isAuthenticated, isTrue);
      expect(provider.currentUser?.isJobSeeker, isTrue);
      expect(storage.accessToken, 'tok-seeker');
    });

    test('authenticateWithGoogleIdToken sends Cookie and handles AUTHENTICATED session',
        () async {
      String? seenCookie;
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        seenCookie = options.headers['Cookie']?.toString();
        return ResponseBody.fromString(
          jsonEncode({
            'status': 'AUTHENTICATED',
            'session': {
              'accessToken': 'g-tok',
              'expiresInSeconds': 3600,
              'user': {
                'id': 'rec-1',
                'username': 'google_rec',
                'email': 'hr@shop.vn',
                'role': 'RECRUITER',
                'accountStatus': 'ACTIVE',
              },
            },
          }),
          200,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      final provider = AuthProvider(dio: dio, storage: _MemStorage());
      final res = await provider.authenticateWithGoogleIdToken(
        idToken: 'fake-jwt-token',
        challengeCookie: '__Host-cjs_google=abc123',
      );

      expect(seenCookie, '__Host-cjs_google=abc123');
      expect(res.status, 'AUTHENTICATED');
      expect(provider.isAuthenticated, isTrue);
      expect(provider.currentUser?.isRecruiter, isTrue);
    });

    test('ApiClient.extractErrorMessage handles PascalCase Detail & Code 1005 on 401',
        () {
      final unactivatedErr = DioException(
        requestOptions: RequestOptions(path: '/auth/login'),
        type: DioExceptionType.badResponse,
        response: Response(
          requestOptions: RequestOptions(path: '/auth/login'),
          statusCode: 401,
          data: {
            'Code': 1005,
            'Title': 'Application Error',
            'Status': 401,
            'Detail':
                'Your account is not activated. Please check your email to verify your account.',
          },
        ),
      );
      expect(
        ApiClient.extractErrorMessage(unactivatedErr),
        'Tài khoản chưa được kích hoạt. Vui lòng kiểm tra email để xác thực OTP.',
      );

      final genericLogin401 = DioException(
        requestOptions: RequestOptions(path: '/auth/login'),
        type: DioExceptionType.badResponse,
        response: Response(
          requestOptions: RequestOptions(path: '/auth/login'),
          statusCode: 401,
        ),
      );
      expect(
        ApiClient.extractErrorMessage(genericLogin401),
        'Tài khoản hoặc mật khẩu không chính xác.',
      );
    });

    testWidgets(
        'LoginScreen hides API server settings & shows OTP CTA on unactivated 401',
        (tester) async {
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        return ResponseBody.fromString(
          jsonEncode({
            'Code': 1005,
            'Title': 'Application Error',
            'Status': 401,
            'Detail':
                'Your account is not activated. Please check your email to verify your account.',
          }),
          401,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      final provider = AuthProvider(dio: dio, storage: _MemStorage());
      await tester.pumpWidget(
        ChangeNotifierProvider<AuthProvider>.value(
          value: provider,
          child: const MaterialApp(home: LoginScreen()),
        ),
      );

      expect(find.byIcon(Icons.settings_outlined), findsNothing);
      expect(find.text('Tên đăng nhập hoặc Email'), findsOneWidget);
      expect(find.text('Nhập tên đăng nhập hoặc email'), findsOneWidget);
      expect(find.text('Nhập mật khẩu của bạn'), findsOneWidget);

      await tester.enterText(find.byType(TextFormField).at(0), 're@gmail.com');
      await tester.enterText(find.byType(TextFormField).at(1), 'Hieu2004.');
      await tester.tap(find.widgetWithText(ElevatedButton, 'Đăng nhập'));
      await tester.pumpAndSettle();

      expect(
        find.text(
          'Tài khoản chưa được kích hoạt. Vui lòng kiểm tra email để xác thực OTP.',
        ),
        findsOneWidget,
      );
      expect(find.text('Kích hoạt tài khoản bằng OTP'), findsOneWidget);
    });
  });

  group('5. Community HTML Sanitization & PostType Tests', () {
    test('HtmlTextFormatter strips tags, decodes entities, and extracts images cleanly',
        () {
      const sampleHtml =
          '<span style="color: rgb(5, 5, 5); font-family: -apple-system, &quot;Segoe UI&quot;;">Tuyển dụng Gia sư Tiếng Anh &amp; Toán.<br><img src="https://res.cloudinary.com/demo/image/upload/v1/sample.jpg"></span>';

      final images = HtmlTextFormatter.extractImageUrls(sampleHtml);
      final plain = HtmlTextFormatter.toPlainText(
        sampleHtml,
        stripImageUrls: images,
      );

      expect(images, ['https://res.cloudinary.com/demo/image/upload/v1/sample.jpg']);
      expect(plain, 'Tuyển dụng Gia sư Tiếng Anh & Toán.');

      final intTypePost = CommunityPost.fromJson({
        'id': 217,
        'authorId': 'u-mgr',
        'authorName': 'Hiếu',
        'authorRole': 'MANAGER',
        'type': 1,
        'content':
            '<span style="color: rgb(5, 5, 5);">Tuyển dụng Gia sư Tiếng Anh dạy kèm học sinh cấp 2 khu vực Thanh Xuân, 200k/buổi.</span>',
        'likeCount': 0,
        'commentCount': 0,
        'createdAtUtc': '2026-11-11T13:13:15Z',
      });
      expect(intTypePost.type, 'TIP');
      expect(
        intTypePost.displayContent,
        'Tuyển dụng Gia sư Tiếng Anh dạy kèm học sinh cấp 2 khu vực Thanh Xuân, 200k/buổi.',
      );
    });

    testWidgets(
        'CommunityFeedScreen renders stripped HTML post, composer box & dropdown filter',
        (tester) async {
      final requestedTypes = <String?>[];
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        if (options.path.endsWith('/auth/login')) {
          return ResponseBody.fromString(
            jsonEncode({
              'accessToken': 'tok-js',
              'refreshToken': 'ref-js',
              'expiresInSeconds': 3600,
              'user': {
                'id': 'sv-1',
                'username': 'minh_hieu',
                'email': 'hieu@sv.vn',
                'fullName': 'Minh Hiếu',
                'role': 'JOBSEEKER',
                'accountStatus': 'ACTIVE',
              },
            }),
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          );
        }
        requestedTypes.add(options.queryParameters['type']?.toString());
        return ResponseBody.fromString(
          jsonEncode({
            'items': [
              {
                'id': 217,
                'authorId': 'mgr-1',
                'authorName': 'Hiếu',
                'authorRole': 'MANAGER',
                'type': 1,
                'content':
                    '<span style="color: rgb(5, 5, 5); font-family: &quot;Segoe UI&quot;;">Tuyển dụng Gia sư Tiếng Anh dạy kèm học sinh cấp 2 khu vực Thanh Xuân, 200k/buổi.</span>',
                'likeCount': 2,
                'commentCount': 1,
                'createdAtUtc': '2026-11-11T13:13:15Z',
              }
            ],
          }),
          200,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      final auth = AuthProvider(dio: dio, storage: _MemStorage());
      await auth.loginWithGoogleSessionData({
        'accessToken': 'tok-js',
        'expiresInSeconds': 3600,
        'user': {
          'id': 'sv-1',
          'username': 'minh_hieu',
          'email': 'hieu@sv.vn',
          'fullName': 'Minh Hiếu',
          'role': 'JOBSEEKER',
          'accountStatus': 'ACTIVE',
        },
      });
      final provider = CommunityProvider(dio: dio);

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<AuthProvider>.value(value: auth),
            ChangeNotifierProvider<CommunityProvider>.value(value: provider),
          ],
          child: const MaterialApp(home: CommunityFeedScreen()),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));

      expect(
        find.text(
          'Tuyển dụng Gia sư Tiếng Anh dạy kèm học sinh cấp 2 khu vực Thanh Xuân, 200k/buổi.',
        ),
        findsOneWidget,
      );
      expect(find.textContaining('<span'), findsNothing);
      expect(find.text('Mẹo hay'), findsOneWidget);
      expect(find.text('Quản lý'), findsOneWidget);
      expect(find.text('Bạn đang nghĩ gì?'), findsOneWidget);
      expect(find.text('M'), findsOneWidget);

      await tester.tap(find.byKey(const Key('community_type_dropdown')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));
      await tester.tap(find.text('Kinh nghiệm').last);
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));

      expect(requestedTypes.contains('EXPERIENCE'), isTrue);

      await tester.tap(find.byKey(const Key('community_composer_box')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 350));

      expect(find.text('Tạo bài viết mới'), findsOneWidget);
    });

    testWidgets('RecruiterJobsScreen parses BE string enums & uses dropdown filter',
        (tester) async {
      final requestedStatuses = <String?>[];
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        requestedStatuses.add(options.queryParameters['status']?.toString());
        return ResponseBody.fromString(
          jsonEncode({
            'items': [
              {
                'id': 50,
                'categoryId': 1,
                'categoryName': 'F&B',
                'title': 'Pha chế ca sáng',
                'urgent': false,
                'address': 'Cầu Giấy',
                'salary': 30000,
                'salaryType': 'Hourly',
                'jobType': 'SpecificShift',
                'status': 1,
                'aiModerationStatus': 1,
                'managerModerationStatus': 2,
                'createdAtUtc': '2026-11-16T07:00:00Z',
                'totalApplications': 3,
              }
            ],
          }),
          200,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      final detail = RecruiterJobDetailDto.fromJson({
        'id': 50,
        'categoryId': 1,
        'categoryName': 'F&B',
        'title': 'Pha chế ca sáng',
        'description': 'Mô tả',
        'urgent': false,
        'address': 'Cầu Giấy',
        'salary': 30000,
        'salaryType': 'Hourly',
        'jobType': 'RecurringParttime',
        'status': 'OPEN',
        'createdAtUtc': '2026-11-16T07:00:00Z',
      });
      expect(detail.jobType, 2);
      expect(detail.salaryType, 'Hourly');

      final rec = RecruiterProvider(dio: dio);
      await tester.pumpWidget(
        ChangeNotifierProvider<RecruiterProvider>.value(
          value: rec,
          child: const MaterialApp(home: RecruiterJobsScreen()),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));

      expect(find.text('Pha chế ca sáng'), findsOneWidget);
      expect(find.byKey(const Key('recruiter_job_status_dropdown')), findsOneWidget);

      await tester.tap(find.byKey(const Key('recruiter_job_status_dropdown')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));
      await tester.tap(find.text('Đang tuyển').last);
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));

      expect(requestedStatuses.contains('OPEN'), isTrue);
    });

    testWidgets('RecruiterCandidatesScreen ranks by AI fit and keeps status filters',
        (tester) async {
      await tester.binding.setSurfaceSize(const Size(800, 900));
      addTearDown(() => tester.binding.setSurfaceSize(null));
      final requestedStatuses = <String?>[];
      final requestedSorts = <String?>[];
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        if (options.path.endsWith('/jobs/my-jobs')) {
          return ResponseBody.fromString(
            jsonEncode({
              'items': [
                {
                  'id': 50,
                  'categoryId': 1,
                  'categoryName': 'F&B',
                  'title': 'Pha chế ca sáng',
                  'urgent': false,
                  'address': 'Cầu Giấy',
                  'salary': 30000,
                  'salaryType': 'Hourly',
                  'jobType': 'SpecificShift',
                  'status': 'OPEN',
                  'createdAtUtc': '2026-11-16T07:00:00Z',
                  'totalApplications': 1,
                }
              ],
            }),
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          );
        }
        if (options.path.endsWith('/candidates')) {
          requestedStatuses.add(options.queryParameters['status']?.toString());
          requestedSorts.add(options.queryParameters['sortBy']?.toString());
        }
        return ResponseBody.fromString(
          jsonEncode({
            'items': [
              {
                'applicationId': 901,
                'jobId': 50,
                'jobSeekerId': 'js-1',
                'fullName': 'Nguyễn Văn A',
                'jobType': 'SpecificShift',
                'status': 'PENDING',
                'appliedAtUtc': '2026-11-16T08:00:00Z',
                'aiMatchPercentage': 97.77,
                'totalCriteriaCount': 1,
                'matchedCriteriaCount': 1,
              },
              {
                'applicationId': 902,
                'jobId': 50,
                'jobSeekerId': 'js-2',
                'fullName': 'Nguyễn Văn B',
                'jobType': 'SpecificShift',
                'status': 'PENDING',
                'appliedAtUtc': '2026-11-16T07:00:00Z',
                'aiMatchPercentage': 97.78,
                'totalCriteriaCount': 1,
                'matchedCriteriaCount': 1,
              },
              {
                'applicationId': 903,
                'jobId': 50,
                'jobSeekerId': 'js-3',
                'fullName': 'Nguyễn Văn C',
                'jobType': 'SpecificShift',
                'status': 'PENDING',
                'appliedAtUtc': '2026-11-16T09:00:00Z',
                'aiMatchPercentage': 0,
                'aiScreeningRecommendation': 'REQUIRED_CRITERIA_NOT_MET',
              },
            ],
          }),
          200,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      final rec = RecruiterProvider(dio: dio);
      await tester.pumpWidget(
        ChangeNotifierProvider<RecruiterProvider>.value(
          value: rec,
          child: const MaterialApp(
            home: RecruiterCandidatesScreen(
              initialJobId: 50,
              initialJobTitle: 'Pha chế ca sáng',
            ),
          ),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));

      expect(find.text('Nguyễn Văn A'), findsOneWidget);
      expect(requestedSorts, ['AI_SCORE']);
      final higherScore = find.text('AI phù hợp 97,78%');
      final lowerScore = find.text('AI phù hợp 97,77%');
      expect(higherScore, findsOneWidget);
      expect(lowerScore, findsOneWidget);
      final notSuitable = find.text('Không phù hợp');
      expect(notSuitable, findsOneWidget);
      expect(find.text('AI phù hợp 0%'), findsNothing);
      expect(tester.getTopLeft(higherScore).dy,
          lessThan(tester.getTopLeft(lowerScore).dy));
      expect(tester.getTopLeft(lowerScore).dy,
          lessThan(tester.getTopLeft(notSuitable).dy));
      expect(
        find.byKey(const Key('recruiter_candidate_status_dropdown')),
        findsOneWidget,
      );

      await tester.tap(find.byKey(const Key('recruiter_candidate_status_dropdown')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));
      await tester.tap(find.text('Chờ duyệt').last);
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));

      expect(requestedStatuses.contains('PENDING'), isTrue);
    });
  });

  group('6. SRS BF-02 & BF-04 Completeness Tests', () {
    testWidgets(
        'RecruiterCandidateDetailScreen shows Xem CV (PDF) & Xem Portfolio sheet',
        (tester) async {
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        return ResponseBody.fromString(
          jsonEncode({
            'applicationId': 901,
            'jobId': 50,
            'jobTitle': 'Pha chế ca sáng',
            'jobSeekerId': 'js-1',
            'fullName': 'Nguyễn Văn An',
            'status': 'PENDING',
            'cvSnapshotUrl': 'https://res.cloudinary.com/demo/cv_an.pdf',
            'appliedAtUtc': '2026-11-16T08:00:00Z',
            'aiScreeningStatus': 'COMPLETED',
            'skills': [
              {'skillName': 'Pha chế Espresso'},
            ],
            'portfolioMedia': [
              {
                'id': 1,
                'mediaType': 'IMAGE',
                'mediaUrl': 'https://example.com/latte.png',
                'caption': 'Latte Art thực tế',
                'displayOrder': 0,
              },
              {
                'id': 2,
                'mediaType': 'LINK',
                'mediaUrl': 'https://portfolio.example.com/an',
                'caption': 'Website cá nhân',
                'displayOrder': 1,
              },
            ],
            'criteriaEvaluations': [],
          }),
          200,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      final rec = RecruiterProvider(dio: dio);
      await tester.pumpWidget(
        ChangeNotifierProvider<RecruiterProvider>.value(
          value: rec,
          child: const MaterialApp(
            home: RecruiterCandidateDetailScreen(jobId: 50, applicationId: 901),
          ),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));

      expect(find.byKey(const Key('view_cv_pdf_button')), findsOneWidget);
      expect(find.text('Xem CV (PDF)'), findsOneWidget);
      expect(find.byKey(const Key('view_portfolio_button')), findsOneWidget);
      expect(find.text('Xem Portfolio (2)'), findsOneWidget);

      await tester.tap(find.byKey(const Key('view_portfolio_button')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 300));

      expect(find.text('Portfolio & Minh chứng (2)'), findsOneWidget);
      expect(find.text('Latte Art thực tế'), findsOneWidget);
      expect(find.text('Website cá nhân'), findsOneWidget);
    });

    testWidgets(
        'RecruiterCandidatesScreen filters by AI Criteria chips with AND / OR mode',
        (tester) async {
      final capturedQueries = <Map<String, dynamic>>[];
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        if (options.path.endsWith('/jobs/my-jobs')) {
          return ResponseBody.fromString(
            jsonEncode({
              'items': [
                {
                  'id': 50,
                  'categoryId': 1,
                  'categoryName': 'F&B',
                  'title': 'Pha chế ca sáng',
                  'urgent': false,
                  'address': 'Cầu Giấy',
                  'salary': 30000,
                  'salaryType': 'Hourly',
                  'jobType': 'SpecificShift',
                  'status': 'OPEN',
                  'createdAtUtc': '2026-11-16T07:00:00Z',
                  'totalApplications': 1,
                }
              ],
            }),
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          );
        }
        if (options.path.endsWith('/jobs/50/manage')) {
          return ResponseBody.fromString(
            jsonEncode({
              'id': 50,
              'categoryId': 1,
              'categoryName': 'F&B',
              'title': 'Pha chế ca sáng',
              'description': 'Mô tả chi tiết công việc pha chế tại quầy',
              'urgent': false,
              'address': 'Cầu Giấy',
              'salary': 30000,
              'salaryType': 'Hourly',
              'jobType': 'SpecificShift',
              'status': 'OPEN',
              'createdAtUtc': '2026-11-16T07:00:00Z',
              'candidateCriteria': [
                {
                  'id': 101,
                  'criterionName': 'IELTS 6.5+',
                  'criterionValue': 'Giao tiếp',
                  'isRequired': true,
                },
                {
                  'id': 102,
                  'criterionName': 'Kinh nghiệm F&B',
                  'criterionValue': 'Từ 6 tháng',
                  'isRequired': false,
                },
              ],
            }),
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          );
        }
        capturedQueries.add(Map<String, dynamic>.from(options.queryParameters));
        return ResponseBody.fromString(
          jsonEncode({
            'items': [
              {
                'applicationId': 901,
                'jobId': 50,
                'jobSeekerId': 'js-1',
                'fullName': 'Nguyễn Văn A',
                'jobType': 'SpecificShift',
                'status': 'PENDING',
                'appliedAtUtc': '2026-11-16T08:00:00Z',
              }
            ],
          }),
          200,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      final rec = RecruiterProvider(dio: dio);
      await tester.pumpWidget(
        ChangeNotifierProvider<RecruiterProvider>.value(
          value: rec,
          child: const MaterialApp(
            home: RecruiterCandidatesScreen(
              initialJobId: 50,
              initialJobTitle: 'Pha chế ca sáng',
            ),
          ),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));

      expect(find.byKey(const Key('criterion_chip_101')), findsOneWidget);
      expect(find.byKey(const Key('criterion_chip_102')), findsOneWidget);
      expect(find.byKey(const Key('criteria_mode_and')), findsOneWidget);
      expect(find.byKey(const Key('criteria_mode_or')), findsOneWidget);

      await tester.tap(find.byKey(const Key('criterion_chip_101')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 200));
      await tester.tap(find.byKey(const Key('criterion_chip_102')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 200));
      await tester.tap(find.byKey(const Key('criteria_mode_or')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 200));
      await tester.tap(find.byKey(const Key('only_required_criteria_toggle')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 200));

      final lastQuery = capturedQueries.last;
      expect(lastQuery['matchedCriterionIds'], [101, 102]);
      expect(lastQuery['matchMode'], 'OR');
      expect(lastQuery['onlyRequiredCriteriaMatched'], true);
    });

    testWidgets(
        'RecruiterJobsScreen opens Edit Job Posting for CHANGES_REQUESTED & submits PUT /jobs/{id}',
        (tester) async {
      dynamic putPayload;
      String? putPath;
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        if (options.path.endsWith('/categories')) {
          return ResponseBody.fromString(
            jsonEncode([
              {'categoryId': 1, 'name': 'F&B'},
            ]),
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          );
        }
        if (options.path.endsWith('/jobs/my-jobs')) {
          return ResponseBody.fromString(
            jsonEncode({
              'items': [
                {
                  'id': 50,
                  'categoryId': 1,
                  'categoryName': 'F&B',
                  'title': 'Pha chế ca sáng',
                  'urgent': false,
                  'address': 'Cầu Giấy',
                  'salary': 30000,
                  'salaryType': 'Hourly',
                  'jobType': 'SpecificShift',
                  'status': 'OPEN',
                  'managerModerationStatus': 'CHANGES_REQUESTED',
                  'createdAtUtc': '2026-11-16T07:00:00Z',
                  'totalApplications': 0,
                }
              ],
            }),
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          );
        }
        if (options.path.endsWith('/jobs/50/manage')) {
          return ResponseBody.fromString(
            jsonEncode({
              'id': 50,
              'categoryId': 1,
              'categoryName': 'F&B',
              'title': 'Pha chế ca sáng',
              'description': 'Pha chế đồ uống và phục vụ khách tại quầy cafe',
              'requirements': 'Chăm chỉ, nhanh nhẹn',
              'urgent': false,
              'address': 'Cầu Giấy, Hà Nội',
              'salary': 30000,
              'salaryType': 'Hourly',
              'jobType': 'SpecificShift',
              'status': 'OPEN',
              'managerModerationStatus': 'CHANGES_REQUESTED',
              'moderationReason': 'Vui lòng ghi rõ thời gian nghỉ giải lao.',
              'createdAtUtc': '2026-11-16T07:00:00Z',
              'vacancies': 2,
              'shifts': [
                {
                  'id': 701,
                  'workDate': DateTime.now().add(const Duration(days: 5)).toIso8601String().split('T').first,
                  'startTime': '08:00:00',
                  'endTime': '12:00:00',
                  'vacancies': 2,
                }
              ],
              'candidateCriteria': [
                {
                  'id': 101,
                  'criterionName': 'Đúng giờ',
                  'criterionValue': 'Có mặt trước 10 phút',
                  'isRequired': true,
                }
              ],
            }),
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          );
        }
        if (options.method == 'PUT' && options.path.endsWith('/jobs/50')) {
          putPath = options.path;
          putPayload = options.data;
          return ResponseBody.fromString(
            jsonEncode({
              'id': 50,
              'categoryId': 1,
              'categoryName': 'F&B',
              'title': 'Pha chế ca sáng (Đã sửa)',
              'description': 'Pha chế đồ uống và phục vụ khách tại quầy cafe',
              'urgent': false,
              'address': 'Cầu Giấy, Hà Nội',
              'salary': 35000,
              'salaryType': 'Hourly',
              'jobType': 'SpecificShift',
              'status': 'OPEN',
              'managerModerationStatus': 'PENDING',
              'createdAtUtc': '2026-11-16T07:00:00Z',
            }),
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          );
        }
        return ResponseBody.fromString(
          jsonEncode({'items': []}),
          200,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });

      await tester.binding.setSurfaceSize(const Size(800, 1000));
      addTearDown(() => tester.binding.setSurfaceSize(null));

      final rec = RecruiterProvider(dio: dio);
      await tester.pumpWidget(
        ChangeNotifierProvider<RecruiterProvider>.value(
          value: rec,
          child: const MaterialApp(home: RecruiterJobsScreen()),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));

      expect(find.byKey(const Key('edit_job_button_50')), findsOneWidget);
      expect(find.text('Sửa & Gửi duyệt lại'), findsOneWidget);

      await tester.ensureVisible(find.byKey(const Key('edit_job_button_50')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('edit_job_button_50')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 50));
      await tester.pump(const Duration(milliseconds: 350));

      expect(find.text('Chỉnh sửa tin tuyển dụng'), findsOneWidget);
      expect(find.text('Lưu & Gửi duyệt lại'), findsOneWidget);
      expect(
        find.textContaining('Vui lòng ghi rõ thời gian nghỉ giải lao.'),
        findsOneWidget,
      );

      await tester.enterText(
        find.byType(TextFormField).first,
        'Pha chế ca sáng (Đã sửa)',
      );
      await tester.ensureVisible(
        find.byKey(const Key('submit_job_form_button')),
      );
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('submit_job_form_button')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 50));
      await tester.pump(const Duration(milliseconds: 300));

      expect(putPath, '/jobs/50');
      expect((putPayload as Map)['title'], 'Pha chế ca sáng (Đã sửa)');
      expect(((putPayload as Map)['shifts'] as List).first['id'], 701);
      expect(
        ((putPayload as Map)['candidateCriteria'] as List).first['id'],
        101,
      );
    });

    testWidgets(
        'PostDetailScreen allows author to edit own comment via PUT /comments/{id}',
        (tester) async {
      dynamic putCommentPayload;
      String? putCommentPath;
      String currentContent = 'bài viết hay';

      final storage = _MemStorage();
      final auth = AuthProvider(dio: Dio(), storage: storage);
      await auth.loginWithGoogleSessionData({
        'accessToken': 'tok',
        'expiresInSeconds': 3600,
        'user': {
          'id': 'usr-hieu',
          'username': 'hieu',
          'fullName': 'Hiếu',
          'email': 'hieu@campusjob.vn',
          'role': 'JOBSEEKER',
          'accountStatus': 'ACTIVE',
        },
      });

      final commDio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      commDio.httpClientAdapter = _StubAdapter((options) {
        if (options.method == 'PUT' &&
            options.path.endsWith('/community/posts/7/comments/10')) {
          putCommentPath = options.path;
          putCommentPayload = options.data;
          currentContent = (options.data as Map)['content'].toString();
          return ResponseBody.fromString('', 204);
        }
        if (options.path.endsWith('/community/posts/7/comments')) {
          return ResponseBody.fromString(
            jsonEncode({
              'items': [
                {
                  'id': 10,
                  'postId': 7,
                  'userId': 'usr-hieu',
                  'userName': 'Hiếu',
                  'userRole': 'JOBSEEKER',
                  'content': currentContent,
                  'createdAtUtc': '2026-11-18T11:00:00Z',
                },
                {
                  'id': 11,
                  'postId': 7,
                  'userId': 'usr-other',
                  'userName': 'Minh',
                  'userRole': 'JOBSEEKER',
                  'content': 'Bình luận của người khác',
                  'createdAtUtc': '2026-11-18T11:01:00Z',
                },
              ],
            }),
            200,
            headers: {
              Headers.contentTypeHeader: [Headers.jsonContentType],
            },
          );
        }
        return ResponseBody.fromString(
          jsonEncode({}),
          200,
          headers: {
            Headers.contentTypeHeader: [Headers.jsonContentType],
          },
        );
      });
      final comm = CommunityProvider(dio: commDio);
      final post = CommunityPost(
        id: 7,
        authorId: 'usr-mgr',
        authorName: 'Hiếu Quản lý',
        content: 'Tuyển dụng gia sư',
        createdAtUtc: '2026-11-12T08:00:00Z',
      );

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<AuthProvider>.value(value: auth),
            ChangeNotifierProvider<CommunityProvider>.value(value: comm),
          ],
          child: MaterialApp(home: PostDetailScreen(post: post)),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 250));

      expect(find.byKey(const Key('edit_comment_10')), findsOneWidget);
      expect(find.byKey(const Key('delete_comment_10')), findsOneWidget);
      expect(find.byKey(const Key('edit_comment_11')), findsNothing);

      await tester.ensureVisible(find.byKey(const Key('edit_comment_10')));
      await tester.tap(find.byKey(const Key('edit_comment_10')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 300));

      await tester.enterText(
        find.descendant(
          of: find.byType(AlertDialog),
          matching: find.byType(TextField),
        ),
        'bài viết rất hay và hữu ích',
      );
      await tester.pump();
      await tester.tap(
        find.descendant(
          of: find.byType(AlertDialog),
          matching: find.text('Lưu'),
        ),
      );
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 50));
      await tester.pump(const Duration(milliseconds: 300));

      expect(putCommentPath, '/community/posts/7/comments/10');
      expect((putCommentPayload as Map)['content'], 'bài viết rất hay và hữu ích');
      expect(find.text('bài viết rất hay và hữu ích'), findsOneWidget);
    });
  });
}
