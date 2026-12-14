import 'dart:convert';
import 'dart:typed_data';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:provider/provider.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:campusjob_mobileapp/core/storage/secure_storage.dart';
import 'package:campusjob_mobileapp/models/application_model.dart';
import 'package:campusjob_mobileapp/models/user_model.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/providers/community_provider.dart';
import 'package:campusjob_mobileapp/providers/job_provider.dart';
import 'package:campusjob_mobileapp/providers/notification_provider.dart';
import 'package:campusjob_mobileapp/providers/profile_provider.dart';
import 'package:campusjob_mobileapp/providers/recruiter_provider.dart';
import 'package:campusjob_mobileapp/providers/schedule_provider.dart';
import 'package:campusjob_mobileapp/screens/applications/my_applications_screen.dart';
import 'package:campusjob_mobileapp/screens/auth/login_screen.dart';
import 'package:campusjob_mobileapp/screens/guest/guest_portal_screen.dart';
import 'package:campusjob_mobileapp/screens/jobs/job_discovery_screen.dart';
import 'package:campusjob_mobileapp/screens/main_nav_screen.dart';
import 'package:campusjob_mobileapp/screens/profile/profile_workspace_screen.dart';
import 'package:campusjob_mobileapp/screens/schedule/weekly_schedule_screen.dart';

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

ResponseBody _jsonResponse(dynamic data, [int statusCode = 200]) {
  return ResponseBody.fromString(
    jsonEncode(data),
    statusCode,
    headers: {
      Headers.contentTypeHeader: [Headers.jsonContentType],
    },
  );
}

Dio _buildStubDio() {
  final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
  dio.httpClientAdapter = _StubAdapter((options) {
    final path = options.path;
    if (path.contains('/packages')) {
      return _jsonResponse([
        {
          'id': 1,
          'name': 'Gói Khởi Đầu',
          'description': 'Phù hợp quán cà phê và cửa hàng nhỏ',
          'price': 99000,
          'normalJobQuota': 3,
          'urgentJobQuota': 1,
          'durationDays': 30,
        }
      ]);
    }
    if (path.contains('/offers/my-offers')) {
      return _jsonResponse([
        {
          'applicationId': 401,
          'jobId': 15,
          'jobTimeSlotId': 90,
          'jobTitle': 'Trợ giảng tiếng Anh tối T2-T4',
          'companyName': 'IELTS Arena',
          'workDate': '2026-11-22',
          'startTime': '18:00:00',
          'endTime': '21:00:00',
          'salaryPerHour': 55000,
          'salaryType': 'HOURLY',
          'status': 'OFFERED',
          'isExpired': false,
          'offerExpiresAtUtc': '2026-11-21T12:00:00Z',
          'hasValidOfferTerms': true,
          'canConfirm': true,
          'canDecline': true,
          'effectiveDeadlineUtc': '2026-11-21T12:00:00Z',
          'serverTimeUtc': '2026-11-21T10:00:00Z',
        }
      ]);
    }
    if (path.contains('/applications/my-applications')) {
      return _jsonResponse({
        'items': [
          {
            'id': 401,
            'jobId': 15,
            'jobTimeSlotId': 90,
            'jobTitle': 'Trợ giảng tiếng Anh tối T2-T4',
            'companyName': 'IELTS Arena',
            'workDate': '2026-11-22',
            'startTime': '18:00:00',
            'endTime': '21:00:00',
            'salary': 55000,
            'salaryType': 'HOURLY',
            'status': 'CONFIRMED',
            'appliedAtUtc': '2026-11-16T08:00:00Z',
            'jobType': 2,
            'recurringShiftName': 'Tối 2-4-6',
            'recurringDaysOfWeek': 'MONDAY,WEDNESDAY,FRIDAY',
            'recurringStartDate': '2026-11-01',
            'recurringEndDate': '2026-12-31',
          }
        ],
      });
    }
    if (path.contains('/job-seekers/me/schedule')) {
      return _jsonResponse({
        'jobSeekerId': 'js-1',
        'availableGridSlots': [
          {'timeSlotId': 1, 'startTime': '07:00:00', 'endTime': '08:00:00'},
          {'timeSlotId': 2, 'startTime': '08:00:00', 'endTime': '09:00:00'},
        ],
        'weeklySchedule': [
          {'dayOfWeek': 'MONDAY', 'busySlots': []},
        ],
        'specificBusyDates': [],
      });
    }
    if (path.contains('/reviews')) {
      return _jsonResponse({
        'summary': {
          'averageRating': 5.0,
          'totalReviewsCount': 1,
          'isEligibleForAiScreening': false,
          'completedCountAllTime': 3,
          'noShowCountLast12Months': 0,
          'visibleCount': 1,
          'disputedCount': 0,
          'hiddenCount': 0,
        },
        'items': [
          {
            'reviewId': 9,
            'id': 9,
            'applicationId': 101,
            'jobId': 22,
            'companyName': 'Quán Cà Phê Sáng',
            'recruiterName': 'Nguyễn Quản Lý',
            'jobTitle': 'Barista Part-time',
            'rating': 5,
            'comment': 'Đúng giờ và nhiệt tình.',
            'createdAtUtc': '2026-11-15T10:00:00Z',
          }
        ]
      });
    }
    if (path.endsWith('/job-seekers/me/profile/preview')) {
      return _jsonResponse({
        'fullName': 'Nguyễn Văn Hiếu',
        'displayName': 'Hiếu xem trước',
        'address': 'TP. Thủ Đức',
        'selfIntroduction': 'Sinh viên năm 3 CNTT',
        'skills': [
          {'skillId': 1, 'name': 'Dart/Flutter', 'proficiencyLevel': 'ADVANCED'}
        ],
        'workExperiences': [],
        'portfolioMedia': [],
      });
    }
    if (path.contains('/job-seekers/me')) {
      return _jsonResponse({
        'jobSeekerId': 'js-1',
        'displayName': 'Hiếu Dev',
        'address': 'TP. Thủ Đức',
        'selfIntroduction': 'Sinh viên năm 3 CNTT',
        'skills': [
          {'skillId': 1, 'name': 'Dart/Flutter', 'proficiencyLevel': 'ADVANCED'}
        ],
        'availableSkills': [
          {'skillId': 1, 'name': 'Dart/Flutter'},
          {'skillId': 2, 'name': 'Tiếng Anh giao tiếp'},
        ],
        'currentCv': {
          'id': 88,
          'originalFileName': 'CV_NguyenVanHieu.pdf',
          'uploadedAtUtc': '2026-11-12T10:00:00Z',
        },
        'workExperiences': [],
        'portfolioMedia': [],
      });
    }
    if (path.contains('/categories')) {
      return _jsonResponse([
        {'id': 1, 'name': 'F&B - Pha chế'}
      ]);
    }
    if (path.contains('/jobs')) {
      return _jsonResponse({'items': []});
    }
    if (path.contains('/community')) {
      return _jsonResponse({'items': []});
    }
    if (path.contains('/notifications')) {
      return _jsonResponse({'items': []});
    }
    return _jsonResponse({});
  });
  return dio;
}

Future<AuthProvider> _signedInSeeker(Dio dio) async {
  final auth = AuthProvider(dio: dio, storage: _MemStorage());
  await auth.loginWithGoogleSessionData({
    'accessToken': 'tok-js',
    'refreshToken': 'ref-js',
    'expiresInSeconds': 3600,
    'user': {
      'id': 'js-1',
      'username': 'hieu_sv',
      'email': 'hieu@campusjob.vn',
      'fullName': 'Nguyễn Văn Hiếu',
      'role': 'JOBSEEKER',
      'accountStatus': 'ACTIVE',
      'dateOfBirth': '2004-05-12',
      'gender': 'Male',
      'isEmailVerified': true,
    },
  });
  return auth;
}

void main() {
  setUp(() {
    SharedPreferences.setMockInitialValues({});
    GoogleFonts.config.allowRuntimeFetching = false;
  });

  group('Guest Mode & Mobile Scope Guards', () {
    test('AuthProvider enterGuestMode/exitGuestMode manages guest flag without token', () async {
      final dio = _buildStubDio();
      final auth = AuthProvider(dio: dio, storage: _MemStorage());

      expect(auth.isGuest, isFalse);
      expect(auth.isAuthenticated, isFalse);

      auth.enterGuestMode();
      expect(auth.isGuest, isTrue);
      expect(auth.isAuthenticated, isFalse);
      expect(auth.currentUser, isNull);

      auth.exitGuestMode();
      expect(auth.isGuest, isFalse);
    });

    test('AuthProvider rejects MANAGER and ADMIN on Mobile App with Web App message', () async {
      final storage = _MemStorage();
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((_) => _jsonResponse({
            'accessToken': 'tok',
            'refreshToken': 'ref',
            'expiresInSeconds': 3600,
            'user': {
              'id': 'mgr-1',
              'username': 'manager01',
              'email': 'mgr@campusjob.vn',
              'fullName': 'System Manager',
              'role': 'MANAGER',
              'accountStatus': 'ACTIVE',
            },
          }));
      final auth = AuthProvider(dio: dio, storage: storage);

      final ok = await auth.login(
        usernameOrEmail: 'mgr@campusjob.vn',
        password: 'Secret123!',
      );
      expect(ok, isFalse);
      expect(auth.errorMessage, contains('Web App'));
      expect(await storage.getAccessToken(), isNull);
    });
  });

  group('SRS v6 New Model DTO Parsing', () {
    test('OfferDetailDto parses conflict warnings cleanly', () {
      final offer = OfferDetailDto.fromJson({
        'applicationId': 401,
        'jobId': 15,
        'jobTitle': 'Trợ giảng tiếng Anh',
        'companyName': 'IELTS Arena',
        'status': 'OFFERED',
        'canConfirm': true,
        'impact': {
          'impactVersion': '3',
          'affectedApplications': [
            {
              'applicationId': 399,
              'jobId': 12,
              'jobTitle': 'Phục vụ sáng',
              'workDate': '2026-11-22',
              'startTime': '18:30:00',
              'endTime': '20:30:00',
              'status': 'PENDING',
            }
          ],
          'blockingConfirmedApplications': [],
        },
      });

      expect(offer.applicationId, 401);
      expect(offer.canConfirm, isTrue);
      expect(offer.impactVersion, '3');
      expect(offer.affectedApplications.single.jobTitle, 'Phục vụ sáng');
      expect(offer.blockingConfirmedApplications, isEmpty);
    });

    test('SeekerReviewDto and WorkExperienceDto parse complete workspace data', () {
      final review = SeekerReviewDto.fromJson({
        'id': 9,
        'applicationId': 101,
        'jobId': 22,
        'companyName': 'Quán Cà Phê Sáng',
        'recruiterName': 'Nguyễn Quản Lý',
        'jobTitle': 'Barista',
        'rating': 5,
        'comment': 'Làm việc chuyên nghiệp',
        'createdAtUtc': '2026-11-15T10:00:00Z',
      });
      expect(review.rating, 5);
      expect(review.companyName, 'Quán Cà Phê Sáng');

      final profile = JobSeekerProfileDto.fromJson({
        'jobSeekerId': 'js-1',
        'displayName': 'Hiếu Dev',
        'currentCv': {
          'id': 88,
          'originalFileName': 'CV_Hieu.pdf',
          'uploadedAtUtc': '2026-11-12T10:00:00Z',
        },
        'workExperiences': [
          {
            'id': 1,
            'role': 'Gia sư Toán',
            'organization': 'Trung tâm Ánh Sáng',
            'employmentType': 'PART_TIME',
            'startDate': '2026-01-01',
            'isCurrent': true,
            'version': '2',
            'evidence': [
              {
                'id': 5,
                'originalFileName': 'hop_dong.pdf',
                'contentType': 'application/pdf',
              }
            ],
          }
        ],
        'portfolioMedia': [
          {
            'id': 12,
            'mediaType': 'LINK',
            'mediaUrl': 'https://github.com/hieu',
            'caption': 'GitHub Portfolio',
          }
        ],
      });

      expect(profile.currentCv?.originalFileName, 'CV_Hieu.pdf');
      expect(profile.workExperiences.single.evidence.single.originalFileName,
          'hop_dong.pdf');
      expect(profile.portfolioMedia.single.mediaType, 'LINK');
    });

    test('UserModel DTOs map ASP.NET integer enums cleanly', () {
      final user = UserAuthDto.fromJson({
        'id': 'usr-sv-01',
        'username': 'seeker.khanh',
        'email': 'duykhanh.student@gmail.com',
        'role': 'JOBSEEKER',
        'accountStatus': 'Active',
        'gender': 0,
      });
      expect(user.gender, 'MALE');

      final profile = JobSeekerProfileDto.fromJson({
        'jobSeekerId': 'usr-sv-01',
        'displayName': 'Bùi Duy Khánh',
        'hasEkycVerified': true,
        'skills': [
          {'skillId': 2, 'name': 'Giao tiếp', 'proficiencyLevel': 2},
          {'skillId': 5, 'name': 'Teamwork', 'proficiencyLevel': 1},
        ],
        'portfolioMedia': [
          {'id': 201, 'mediaType': 0, 'mediaUrl': 'https://example.com/a.jpg'},
          {'id': 202, 'mediaType': 2, 'mediaUrl': 'https://github.com/test'},
        ],
        'workExperiences': [
          {
            'id': 202,
            'role': 'Barista',
            'organization': 'Katinat',
            'employmentType': 1,
            'startDate': '2024-09-01',
            'isCurrent': true,
            'version': 'v1',
          }
        ],
      });
      expect(profile.hasEkycVerified, isTrue);
      expect(profile.skills[0].proficiencyLevel, 'ADVANCED');
      expect(profile.skills[1].proficiencyLevel, 'INTERMEDIATE');
      expect(profile.portfolioMedia[0].mediaType, 'IMAGE');
      expect(profile.portfolioMedia[1].mediaType, 'LINK');
      expect(profile.workExperiences.single.employmentType, 'PART_TIME');
    });
  });

  group('Guest Flow & Screens Widget Tests', () {
    testWidgets('LoginScreen renders Guest button and enters Guest mode on tap',
        (tester) async {
      final dio = _buildStubDio();
      final auth = AuthProvider(dio: dio, storage: _MemStorage());

      await tester.pumpWidget(
        ChangeNotifierProvider<AuthProvider>.value(
          value: auth,
          child: const MaterialApp(home: LoginScreen()),
        ),
      );

      final guestBtn = find.byKey(const Key('guest_browse_button'));
      expect(guestBtn, findsOneWidget);
      expect(find.textContaining('Web App'), findsOneWidget);

      await tester.ensureVisible(guestBtn);
      await tester.tap(guestBtn);
      await tester.pump();
      expect(auth.isGuest, isTrue);
    });

    testWidgets('MainNavScreen in Guest mode opens Home & shows 5 Student/Guest tabs',
        (tester) async {
      final dio = _buildStubDio();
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
      await tester.pump(const Duration(milliseconds: 120));

      expect(find.text('Trang chủ'), findsWidgets);
      expect(find.text('Tìm việc'), findsWidgets);
      expect(find.text('Lịch cá nhân'), findsWidgets);
      expect(find.text('Cộng đồng'), findsWidgets);
      expect(find.text('Cá nhân'), findsWidgets);
      expect(find.text('Khám phá theo ngành nghề'), findsOneWidget);

      expect(find.text('Tổng quan'), findsNothing);
    });

    testWidgets('GuestPortalScreen renders Employer Solutions and Service Packages from API',
        (tester) async {
      final dio = _buildStubDio();
      final auth = AuthProvider(dio: dio, storage: _MemStorage())..enterGuestMode();

      await tester.pumpWidget(
        ChangeNotifierProvider<AuthProvider>.value(
          value: auth,
          child: MaterialApp(home: GuestPortalScreen(dio: dio)),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('Gói Khởi Đầu'), findsOneWidget);
      expect(find.text('Đăng ký mua gói'), findsOneWidget);
      expect(find.text('Đăng nhập'), findsWidgets);
    });
  });

  group('JobSeeker New Workspaces Widget Tests', () {
    testWidgets('MyApplicationsScreen shows Đã ứng tuyển, Lời mời nhận ca & Đã lưu tabs',
        (tester) async {
      final dio = _buildStubDio();
      final auth = await _signedInSeeker(dio);

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<AuthProvider>.value(value: auth),
            ChangeNotifierProvider(create: (_) => ApplicationProvider(dio: dio)),
            ChangeNotifierProvider(create: (_) => JobProvider(dio: dio)),
          ],
          child: const MaterialApp(home: MyApplicationsScreen()),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('Việc của tôi'), findsOneWidget);
      expect(find.text('Đã ứng tuyển'), findsOneWidget);
      expect(find.text('Lời mời nhận ca (1)'), findsOneWidget);
      expect(find.text('Đã lưu'), findsOneWidget);

      await tester.tap(find.text('Lời mời nhận ca (1)'));
      await tester.pumpAndSettle();
      expect(find.text('Trợ giảng tiếng Anh tối T2-T4'), findsWidgets);
      expect(find.text('IELTS Arena'), findsWidgets);
    });

    testWidgets('WeeklyScheduleScreen switches between Lịch nhận ca and Ca làm đã nhận',
        (tester) async {
      final dio = _buildStubDio();
      final auth = await _signedInSeeker(dio);

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<AuthProvider>.value(value: auth),
            ChangeNotifierProvider(create: (_) => ScheduleProvider(dio: dio)),
            ChangeNotifierProvider(create: (_) => ApplicationProvider(dio: dio)),
          ],
          child: const MaterialApp(home: WeeklyScheduleScreen()),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('Lịch cá nhân'), findsOneWidget);
      expect(find.text('Lịch nhận ca'), findsOneWidget);
      expect(find.text('Ca làm đã nhận'), findsOneWidget);

      await tester.tap(find.text('Ca làm đã nhận'));
      await tester.pumpAndSettle();

      expect(find.text('14 ngày'), findsOneWidget);
      expect(find.textContaining('Trợ giảng tiếng Anh'), findsWidgets);
    });

    testWidgets('ProfileWorkspaceScreen renders 5 Web-synced tabs cleanly',
        (tester) async {
      final dio = _buildStubDio();
      final auth = await _signedInSeeker(dio);

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<AuthProvider>.value(value: auth),
            ChangeNotifierProvider(create: (_) => ProfileProvider(dio: dio)),
          ],
          child: const MaterialApp(home: ProfileWorkspaceScreen()),
        ),
      );
      await tester.pumpAndSettle();

      expect(find.text('Giới thiệu'), findsOneWidget);
      expect(find.text('Uy tín & Đánh giá'), findsOneWidget);
      expect(find.text('Kỹ năng & Kinh nghiệm'), findsOneWidget);
      expect(find.text('CV & Portfolio'), findsOneWidget);
      expect(find.text('Xem trước'), findsOneWidget);

      final reviewsTab = find.text('Uy tín & Đánh giá');
      await tester.ensureVisible(reviewsTab);
      await tester.pumpAndSettle();
      await tester.tap(reviewsTab);
      await tester.pumpAndSettle();
      expect(find.text('Quán Cà Phê Sáng'), findsOneWidget);

      final previewTab = find.text('Xem trước');
      await tester.ensureVisible(previewTab);
      await tester.pumpAndSettle();
      await tester.tap(previewTab);
      await tester.pumpAndSettle();
      expect(find.text('Hiếu xem trước'), findsOneWidget);
      expect(find.textContaining('Hồ sơ của bạn đang ở chế độ'), findsNothing);
    });

    testWidgets('JobDiscoveryScreen renders featured jobs with long address without overflow',
        (tester) async {
      await tester.binding.setSurfaceSize(const Size(360, 800));
      addTearDown(() => tester.binding.setSurfaceSize(null));

      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        final path = options.path;
        if (path.contains('/categories')) {
          return _jsonResponse([
            {'id': 1, 'name': 'F&B - Pha chế'}
          ]);
        }
        if (path.contains('/jobs/featured') || path.contains('/jobs')) {
          return _jsonResponse({
            'items': [
              {
                'id': 901,
                'title': 'Nhân viên Pha chế Ca tối Quận Bình Thạnh',
                'companyName': 'Cửa hàng Cà Phê Landmark 81',
                'categoryName': 'F&B - Pha chế',
                'address':
                    'Số 208 Nguyễn Hữu Cảnh, Phường 22, Quận Bình Thạnh, TP. Hồ Chí Minh',
                'salary': 350000,
                'salaryType': 'DAILY',
                'salaryDisplay': '350.000đ/ngày',
                'isUrgent': false,
                'availableShiftsCount': 2,
              }
            ],
            'totalCount': 1,
          });
        }
        if (path.contains('/notifications')) {
          return _jsonResponse({'items': []});
        }
        return _jsonResponse({});
      });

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

      expect(tester.takeException(), isNull);
      expect(find.text('Công việc nổi bật'), findsOneWidget);
      expect(find.text('Nhân viên Pha chế Ca tối Quận Bình Thạnh'), findsWidgets);
      expect(find.text('Quận Bình Thạnh, TP. Hồ Chí Minh'), findsWidgets);
    });
  });
}
