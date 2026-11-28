import 'dart:convert';
import 'dart:typed_data';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';
import 'package:provider/provider.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:campusjob_mobileapp/core/services/administrative_service.dart';
import 'package:campusjob_mobileapp/core/storage/secure_storage.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/providers/job_provider.dart';
import 'package:campusjob_mobileapp/providers/notification_provider.dart';
import 'package:campusjob_mobileapp/providers/profile_provider.dart';
import 'package:campusjob_mobileapp/screens/jobs/job_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/jobs/job_discovery_screen.dart';
import 'package:campusjob_mobileapp/screens/jobs/job_filter_sheet.dart';
import 'package:campusjob_mobileapp/widgets/job_location_map.dart';

class _MemStorage implements SecureStorage {
  @override
  Future<void> clearAuthSession() async {}
  @override
  Future<String?> getAccessToken() async => null;
  @override
  Future<String?> getBaseUrl() async => null;
  @override
  Future<String?> getCachedUser() async => null;
  @override
  Future<String?> getRefreshToken() async => null;
  @override
  Future<void> saveAccessToken(String token) async {}
  @override
  Future<void> saveBaseUrl(String url) async {}
  @override
  Future<void> saveCachedUser(String userJson) async {}
  @override
  Future<void> saveRefreshToken(String token) async {}
}

class _StubAdapter implements HttpClientAdapter {
  final ResponseBody Function(RequestOptions options) onRequest;
  _StubAdapter(this.onRequest);

  @override
  void close({bool force = false}) {}

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    return onRequest(options);
  }
}

ResponseBody _jsonBody(Object data, {int status = 200}) {
  final bytes = utf8.encode(jsonEncode(data));
  return ResponseBody.fromBytes(
    bytes,
    status,
    headers: {
      Headers.contentTypeHeader: ['application/json; charset=utf-8'],
    },
  );
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  setUpAll(() {
    GoogleFonts.config.allowRuntimeFetching = false;
  });

  setUp(() {
    SharedPreferences.setMockInitialValues({});
  });

  test('AdministrativeService loads provinces and matches locations like Website', () async {
    final provinces = await AdministrativeService.instance.loadProvinces();
    expect(provinces.length, 34);
    expect(
      AdministrativeService.cleanProvinceName('Thành phố Hà Nội'),
      'Hà Nội',
    );
    expect(
      AdministrativeService.cleanDistrictName('Phường Cầu Giấy'),
      'Cầu Giấy',
    );
    expect(
      AdministrativeService.matchesLocationFilter(
        address: 'Số 82 Chùa Bộc, Đống Đa, Hà Nội',
        provinceName: 'Hà Nội',
        districtName: 'Đống Đa',
      ),
      isTrue,
    );
    expect(
      AdministrativeService.matchesLocationFilter(
        address: 'Quận 1, TPHCM',
        provinceName: 'Thành phố Hồ Chí Minh',
      ),
      isTrue,
    );
    expect(
      AdministrativeService.matchesLocationFilter(
        address: 'Cầu Giấy, Hà Nội',
        provinceName: 'Thành phố Đà Nẵng',
      ),
      isFalse,
    );
  });

  test('JobProvider sends multi-category, province/district, and salary filters to API', () async {
    Map<String, dynamic>? capturedQuery;
    final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
    dio.httpClientAdapter = _StubAdapter((options) {
      if (options.path.endsWith('/jobs')) {
        capturedQuery = Map<String, dynamic>.from(options.queryParameters);
        return _jsonBody({
          'items': [
            {
              'id': 1,
              'title': 'Phục vụ gấp',
              'companyName': 'Highlands',
              'categoryId': 1,
              'categoryName': 'F&B - Nhà hàng & Quán cà phê',
              'address': 'Phường Cầu Giấy, Hà Nội',
              'salaryPerHour': 30000,
              'salary': 30000,
              'salaryType': 'HOURLY',
              'urgent': true,
              'availableShiftsCount': 2,
              'jobType': 1,
              'isRemote': false,
            },
            {
              'id': 2,
              'title': 'Thu ngân gấp',
              'companyName': 'Circle K',
              'categoryId': 3,
              'categoryName': 'Bán hàng & Thu ngân',
              'address': 'Phường Đống Đa, Hà Nội',
              'salaryPerHour': 28000,
              'salary': 28000,
              'salaryType': 'HOURLY',
              'urgent': true,
              'availableShiftsCount': 1,
              'jobType': 1,
              'isRemote': false,
            },
          ],
          'totalCount': 2,
          'totalPages': 1,
          'hasNextPage': false,
        });
      }
      return _jsonBody([]);
    });

    final jp = JobProvider(dio: dio);
    await jp.fetchUrgentJobs();
    expect(jp.urgentJobs.length, 2);
    jp.shuffleUrgentJobs();
    expect(jp.urgentJobs.map((j) => j.id).toSet(), {1, 2});

    await jp.searchJobs(
      categoryIds: [1, 3],
      provinceCode: '01',
      districtCode: '00166',
      provinceName: 'Hà Nội',
      districtName: 'Cầu Giấy',
      minSalary: 25000,
      maxSalary: 40000,
      jobType: 2,
      remoteOnly: true,
      urgentOnly: true,
    );

    expect(capturedQuery?['categories'], '1,3');
    expect(capturedQuery?['categoryIds'], [1, 3]);
    expect(capturedQuery?['provinceCode'], '01');
    expect(capturedQuery?['districtCode'], '00166');
    expect(capturedQuery?['provinceName'], 'Hà Nội');
    expect(capturedQuery?['districtName'], 'Cầu Giấy');
    expect(capturedQuery?['minSalary'], 25000);
    expect(capturedQuery?['maxSalary'], 40000);
    expect(capturedQuery?['jobType'], 2);
    expect(capturedQuery?['isRemote'], true);
    expect(capturedQuery?['urgent'], true);
    expect(jp.activeFilterCount, 7);
  });

  testWidgets(
    'JobFilterSheet renders Website filter options and applies multi-category & salary preset',
    timeout: const Timeout(Duration(seconds: 15)),
    (tester) async {
      tester.view.physicalSize = const Size(412 * 2, 915 * 2);
      tester.view.devicePixelRatio = 2.0;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);

      Map<String, dynamic>? lastQuery;
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        if (options.path.endsWith('/categories')) {
          return _jsonBody([
            {'id': 1, 'name': 'F&B - Nhà hàng & Quán cà phê', 'totalActiveJobs': 12},
            {'id': 2, 'name': 'Gia sư & Dạy kèm', 'totalActiveJobs': 5},
            {'id': 3, 'name': 'Bán hàng & Thu ngân', 'totalActiveJobs': 8},
            {'id': 4, 'name': 'Lễ tân & Sự kiện', 'totalActiveJobs': 3},
            {'id': 5, 'name': 'Văn phòng & Nhập liệu', 'totalActiveJobs': 4},
            {'id': 6, 'name': 'Giao hàng & Logistics', 'totalActiveJobs': 6},
            {'id': 7, 'name': 'Marketing & Sáng tạo nội dung', 'totalActiveJobs': 7},
          ]);
        }
        if (options.path.endsWith('/jobs')) {
          lastQuery = Map<String, dynamic>.from(options.queryParameters);
          return _jsonBody({'items': [], 'totalCount': 0, 'totalPages': 1});
        }
        return _jsonBody([]);
      });

      final jp = JobProvider(dio: dio);
      await tester.runAsync(() async {
        await AdministrativeService.instance.loadProvinces();
        await jp.fetchCategories();
      });

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<JobProvider>.value(value: jp),
            ChangeNotifierProvider<ProfileProvider>(
              create: (_) => ProfileProvider(dio: dio),
            ),
          ],
          child: MaterialApp(
            home: Scaffold(
              body: Builder(
                builder: (context) => ElevatedButton(
                  onPressed: () => showModalBottomSheet(
                    context: context,
                    isScrollControlled: true,
                    builder: (_) => const JobFilterSheet(),
                  ),
                  child: const Text('Mở lọc'),
                ),
              ),
            ),
          ),
        ),
      );

      await tester.tap(find.text('Mở lọc'));
      await tester.pumpAndSettle();

      expect(find.text('Chỉ hiện tin tuyển gấp'), findsOneWidget);
      expect(find.text('Khu vực làm việc'), findsOneWidget);
      expect(find.text('Part-time định kỳ'), findsOneWidget);
      expect(find.text('Làm việc online từ xa'), findsWidgets);
      expect(find.text('+ Xem thêm (1)'), findsOneWidget);
      expect(find.text('Dưới 25.000 VNĐ/giờ'), findsOneWidget);
      expect(find.text('25.000 – 40.000 VNĐ/giờ'), findsOneWidget);
      expect(find.text('Trên 40.000 VNĐ/giờ'), findsOneWidget);

      await tester.ensureVisible(find.text('F&B - Nhà hàng & Quán cà phê'));
      await tester.tap(find.text('F&B - Nhà hàng & Quán cà phê'));
      await tester.pump();
      await tester.ensureVisible(find.text('Bán hàng & Thu ngân'));
      await tester.tap(find.text('Bán hàng & Thu ngân'));
      await tester.pump();
      await tester.ensureVisible(find.text('25.000 – 40.000 VNĐ/giờ'));
      await tester.tap(find.text('25.000 – 40.000 VNĐ/giờ'));
      await tester.pump();
      await tester.ensureVisible(find.text('Áp dụng lọc'));
      await tester.tap(find.text('Áp dụng lọc'));
      await tester.pumpAndSettle();

      expect(jp.selectedCategoryIds, [1, 3]);
      expect(jp.filterMinSalary, 25000);
      expect(jp.filterMaxSalary, 40000);
      expect(lastQuery?['categories'], '1,3');
    },
  );

  testWidgets('JobDiscoveryScreen renders urgent marquee with Chạy tự động and Trộn', (tester) async {
    tester.view.physicalSize = const Size(390 * 2, 844 * 2);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
    dio.httpClientAdapter = _StubAdapter((options) {
      if (options.path.endsWith('/categories')) {
        return _jsonBody([
          {'id': 1, 'name': 'F&B - Nhà hàng & Quán cà phê', 'totalActiveJobs': 5},
        ]);
      }
      if (options.path.endsWith('/jobs')) {
        return _jsonBody({
          'items': [
            {
              'id': 501,
              'title': 'Cộng tác viên quản lý Fanpage Facebook',
              'companyName': 'Quán Cà Phê Nứa',
              'categoryId': 1,
              'categoryName': 'F&B - Nhà hàng & Quán cà phê',
              'address': 'Hà Nội',
              'salaryPerHour': 30000,
              'salary': 30000,
              'salaryType': 'HOURLY',
              'urgent': true,
              'availableShiftsCount': 2,
              'jobType': 1,
              'isRemote': true,
            },
          ],
          'totalCount': 1,
          'totalPages': 1,
        });
      }
      return _jsonBody([]);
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

    expect(find.text('Công việc tuyển gấp'), findsOneWidget);
    expect(find.text('Chạy tự động'), findsOneWidget);
    expect(find.text('Trộn'), findsOneWidget);
    expect(find.text('Xem tất cả →'), findsWidgets);
  });

  testWidgets('JobLocationMap defaults to TrackAsia instead of OSM', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: Scaffold(
          body: JobLocationMap(
            latitude: 21.0085,
            longitude: 105.8266,
            address: 'Số 82 Chùa Bộc, Đống Đa, Hà Nội',
          ),
        ),
      ),
    );
    await tester.pump();

    expect(find.text('TrackAsia'), findsOneWidget);
    expect(find.text('Google'), findsOneWidget);
    expect(find.text('OSM'), findsNothing);
  });

  testWidgets('JobDetailScreen displays Đã nhận 0/2 format for project vacancies', (tester) async {
    tester.view.physicalSize = const Size(390 * 2, 844 * 2);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
    dio.httpClientAdapter = _StubAdapter((options) {
      if (options.path.endsWith('/jobs/77')) {
        return _jsonBody({
          'id': 77,
          'title': 'Thiết kế Website giới thiệu sản phẩm',
          'description': 'Thiết kế giao diện responsive',
          'urgent': false,
          'jobType': 3,
          'vacancies': 2,
          'remainingVacancies': 2,
          'deadline': '2026-12-07T00:00:00Z',
          'address': 'Số 82 Chùa Bộc, Đống Đa, Hà Nội',
          'latitude': 21.0085,
          'longitude': 105.8266,
          'salaryPerHour': 5000000,
          'salary': 5000000,
          'salaryType': 'PROJECT',
          'categoryId': 8,
          'categoryName': 'Thiết kế đồ họa & Media',
          'recruiter': {
            'id': 'rec-1',
            'companyName': 'Phúc Long Tea & Coffee',
            'isVerified': true,
          },
          'shifts': [],
          'recurringShifts': [],
          'candidateCriteria': [],
          'requiredSkills': [],
          'isSaved': false,
          'hasApplied': false,
        });
      }
      return _jsonBody({'items': []});
    });

    final auth = AuthProvider(dio: dio, storage: _MemStorage())..enterGuestMode();
    await tester.pumpWidget(
      MultiProvider(
        providers: [
          ChangeNotifierProvider<AuthProvider>.value(value: auth),
          ChangeNotifierProvider(create: (_) => JobProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => ApplicationProvider(dio: dio)),
          ChangeNotifierProvider(create: (_) => ProfileProvider(dio: dio)),
        ],
        child: const MaterialApp(home: JobDetailScreen(jobId: 77)),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Đã nhận 0/2'), findsOneWidget);
    expect(
      find.textContaining('Còn trống 2 chỗ (Đã nhận 0/2)'),
      findsOneWidget,
    );
    expect(find.text('TrackAsia'), findsOneWidget);
    expect(find.text('OSM'), findsNothing);
  });
}
