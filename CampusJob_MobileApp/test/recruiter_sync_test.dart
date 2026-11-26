import 'package:campusjob_mobileapp/models/recruiter_model.dart';
import 'package:campusjob_mobileapp/widgets/status_badge.dart';
import 'dart:convert';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:campusjob_mobileapp/providers/recruiter_provider.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_candidate_detail_screen.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_packages_screen.dart';

void main() {
  group('Recruiter candidate DTO parsing', () {
    test('parses jobType and schedule fields on RecruiterCandidateItemDto', () {
      final item = RecruiterCandidateItemDto.fromJson({
        'applicationId': 101,
        'jobId': 12,
        'jobTitle': 'Phụ bếp cuối tuần',
        'jobType': 'RecurringParttime',
        'jobSeekerId': 'js-1',
        'fullName': 'Nguyễn Văn A',
        'status': 'Offered',
        'appliedAtUtc': '2026-11-10T08:00:00Z',
        'workStartsAtUtc': '2026-11-12T01:00:00Z',
        'workEndsAtUtc': '2026-11-12T05:00:00Z',
        'offerExpiresAtUtc': '2026-11-11T12:00:00Z',
        'recurringShiftName': 'Ca sáng T7-CN',
        'recurringDaysOfWeek': '[6,0]',
      });

      expect(item.jobType, 2);
      expect(item.isRecurringParttime, isTrue);
      expect(item.isProjectDeadline, isFalse);
      expect(item.status, 'OFFERED');
      expect(item.workStartsAtUtc, '2026-11-12T01:00:00Z');
      expect(item.workEndsAtUtc, '2026-11-12T05:00:00Z');
      expect(item.offerExpiresAtUtc, '2026-11-11T12:00:00Z');
      expect(item.recurringShiftName, 'Ca sáng T7-CN');
      expect(item.recurringDaysOfWeek, '[6,0]');
    });

    test('parses ProjectDeadline, workExperiences, and statusHistory on DetailDto', () {
      final detail = RecruiterCandidateDetailDto.fromJson({
        'applicationId': 202,
        'jobId': 33,
        'jobTitle': 'Thiết kế landing page',
        'jobType': 3,
        'status': 'Confirmed',
        'jobSeekerId': 'js-2',
        'fullName': 'Trần Thị B',
        'gender': 'Nữ',
        'dateOfBirth': '2004-05-12',
        'appliedAtUtc': '2026-11-10T09:00:00Z',
        'deadline': '2026-11-25T16:59:00Z',
        'workExperiences': [
          {
            'id': 1,
            'companyName': 'Studio ABC',
            'position': 'UI Designer',
            'startDate': '2025-01-01',
            'isCurrent': true,
          }
        ],
        'statusHistory': [
          {
            'fromStatus': 'PENDING',
            'toStatus': 'OFFERED',
            'changedAtUtc': '2026-11-10T10:00:00Z',
          }
        ],
      });

      expect(detail.jobType, 3);
      expect(detail.isProjectDeadline, isTrue);
      expect(detail.status, 'CONFIRMED');
      expect(detail.deadline, '2026-11-25T16:59:00Z');
      expect(detail.gender, 'Nữ');
      expect(detail.dateOfBirth, '2004-05-12');
      expect(detail.workExperiences.length, 1);
      expect(detail.workExperiences.first.position, 'UI Designer');
      expect(detail.statusHistory.length, 1);
      expect(detail.statusHistory.first.toStatus, 'OFFERED');
    });

    test('parses CandidateHistoricalReviewDto', () {
      final rev = CandidateHistoricalReviewDto.fromJson({
        'id': 7,
        'recruiterName': 'Cafe X',
        'jobTitle': 'Phục vụ sáng',
        'rating': 5,
        'comment': 'Rất đúng giờ',
        'createdAtUtc': '2026-10-01T08:00:00Z',
      });
      expect(rev.recruiterName, 'Cafe X');
      expect(rev.rating, 5);
      expect(rev.comment, 'Rất đúng giờ');
    });
  });

  group('RecruiterJobSummaryDto editability & labels', () {
    test('enforces Web/BE canEditJob rules', () {
      final futureExp = DateTime.now()
          .toUtc()
          .add(const Duration(days: 5))
          .toIso8601String();
      final pastExp = DateTime.now()
          .toUtc()
          .subtract(const Duration(days: 1))
          .toIso8601String();

      final openNoApps = RecruiterJobSummaryDto.fromJson({
        'id': 1,
        'categoryId': 1,
        'title': 'Job A',
        'urgent': false,
        'address': 'HN',
        'status': 'OPEN',
        'createdAtUtc': '2026-11-10T00:00:00Z',
        'expiredAtUtc': futureExp,
        'totalApplications': 0,
      });
      final openWithApps = RecruiterJobSummaryDto.fromJson({
        'id': 2,
        'categoryId': 1,
        'title': 'Job B',
        'urgent': false,
        'address': 'HN',
        'status': 'OPEN',
        'createdAtUtc': '2026-11-10T00:00:00Z',
        'expiredAtUtc': futureExp,
        'totalApplications': 3,
      });
      final changesRequestedWithApps = RecruiterJobSummaryDto.fromJson({
        'id': 3,
        'categoryId': 1,
        'title': 'Job C',
        'urgent': false,
        'address': 'HN',
        'status': 'OPEN',
        'managerModerationStatus': 'CHANGES_REQUESTED',
        'createdAtUtc': '2026-11-10T00:00:00Z',
        'expiredAtUtc': futureExp,
        'totalApplications': 2,
      });
      final expiredOpen = RecruiterJobSummaryDto.fromJson({
        'id': 4,
        'categoryId': 1,
        'title': 'Job D',
        'urgent': false,
        'address': 'HN',
        'status': 'OPEN',
        'createdAtUtc': '2026-11-10T00:00:00Z',
        'expiredAtUtc': pastExp,
        'totalApplications': 0,
      });

      expect(openNoApps.canEditJob, isTrue);
      expect(openWithApps.canEditJob, isFalse);
      expect(changesRequestedWithApps.canEditJob, isTrue);
      expect(expiredOpen.isExpired, isTrue);
      expect(expiredOpen.canEditJob, isFalse);
      expect(jobTypeBadgeLabel(1), 'Theo ca cụ thể');
      expect(jobTypeBadgeLabel(2), 'Part-time định kỳ');
      expect(jobTypeBadgeLabel(3), 'Dự án / Freelance');
    });
  });

  group('Multi-shift candidate grouping', () {
    RecruiterCandidateItemDto makeItem({
      required int appId,
      required int jobId,
      required String seekerId,
      required String status,
      required String appliedAtUtc,
      int jobType = 1,
      String workDate = '2026-11-20',
      String startTime = '08:00:00',
    }) {
      return RecruiterCandidateItemDto(
        applicationId: appId,
        jobId: jobId,
        jobType: jobType,
        jobSeekerId: seekerId,
        fullName: 'Ứng viên $seekerId',
        status: status,
        appliedAtUtc: appliedAtUtc,
        workDate: workDate,
        startTime: startTime,
        endTime: '12:00:00',
      );
    }

    test('groups SpecificShift by (jobId, jobSeekerId) and picks highest priority primary', () {
      final groups = groupCandidateApplications([
        makeItem(
          appId: 1,
          jobId: 10,
          seekerId: 'u1',
          status: 'CONFIRMED',
          appliedAtUtc: '2026-11-10T08:00:00Z',
          workDate: '2026-11-21',
        ),
        makeItem(
          appId: 2,
          jobId: 10,
          seekerId: 'u1',
          status: 'PENDING',
          appliedAtUtc: '2026-11-10T10:00:00Z',
          workDate: '2026-11-20',
        ),
        makeItem(
          appId: 3,
          jobId: 10,
          seekerId: 'u2',
          status: 'COMPLETED',
          appliedAtUtc: '2026-11-10T09:00:00Z',
        ),
      ]);

      expect(groups.length, 2);
      expect(groups.first.isMultiShift, isTrue);
      expect(groups.first.applications.length, 2);
      expect(groups.first.primary.applicationId, 2);
      expect(groups.last.isMultiShift, isFalse);
    });

    test('does not group ProjectDeadline applications', () {
      final groups = groupCandidateApplications([
        makeItem(
          appId: 11,
          jobId: 99,
          seekerId: 'u1',
          jobType: 3,
          status: 'PENDING',
          appliedAtUtc: '2026-11-10T08:00:00Z',
        ),
        makeItem(
          appId: 12,
          jobId: 99,
          seekerId: 'u1',
          jobType: 3,
          status: 'CONFIRMED',
          appliedAtUtc: '2026-11-10T09:00:00Z',
        ),
      ]);

      expect(groups.length, 2);
      expect(groups.every((g) => !g.isMultiShift), isTrue);
    });
  });

  group('Work action guard', () {
    test('enforces post-deadline no-show window and allows early completion for ProjectDeadline', () {
      final noDeadline = evaluateWorkActionGuard(jobType: 3);
      expect(noDeadline.canReportNoShow, isFalse);
      expect(noDeadline.canConfirmComplete, isTrue);

      final afterDeadline = evaluateWorkActionGuard(
        jobType: 3,
        deadline: '2026-11-20T08:00:00Z',
        nowUtc: DateTime.utc(2026, 11, 21, 10, 0),
      );
      expect(afterDeadline.canReportNoShow, isTrue);
      expect(afterDeadline.canConfirmComplete, isTrue);
    });

    test('disables actions before workStartsAtUtc', () {
      final guard = evaluateWorkActionGuard(
        jobType: 1,
        workStartsAtUtc: '2026-11-20T08:00:00Z',
        workEndsAtUtc: '2026-11-20T12:00:00Z',
        nowUtc: DateTime.utc(2026, 11, 20, 7, 30),
      );
      expect(guard.canReportNoShow, isFalse);
      expect(guard.canConfirmComplete, isFalse);
      expect(guard.completeDisabledReason, contains('Chưa đến giờ'));
    });

    test('allows actions during 72h window after shift starts', () {
      final guard = evaluateWorkActionGuard(
        jobType: 1,
        workStartsAtUtc: '2026-11-20T08:00:00Z',
        workEndsAtUtc: '2026-11-20T12:00:00Z',
        nowUtc: DateTime.utc(2026, 11, 21, 10, 0),
      );
      expect(guard.canReportNoShow, isTrue);
      expect(guard.canConfirmComplete, isTrue);
    });

    test('disables actions after 72h grace window from workEndsAtUtc', () {
      final guard = evaluateWorkActionGuard(
        jobType: 2,
        workStartsAtUtc: '2026-11-20T08:00:00Z',
        workEndsAtUtc: '2026-11-20T12:00:00Z',
        nowUtc: DateTime.utc(2026, 11, 23, 12, 1),
      );
      expect(guard.canReportNoShow, isFalse);
      expect(guard.canConfirmComplete, isFalse);
      expect(guard.completeDisabledReason, contains('72 giờ'));
    });
  });

  testWidgets('StatusBadge renders localized Vietnamese labels synced with Web', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: Scaffold(
          body: Column(
            children: [
              StatusBadge(status: 'PENDING'),
              StatusBadge(status: 'OFFERED'),
              StatusBadge(status: 'CONFIRMED', jobType: 1),
              StatusBadge(status: 'CONFIRMED', jobType: 3),
              StatusBadge(status: 'NO_SHOW', jobType: 1),
              StatusBadge(status: 'NO_SHOW', jobType: 3),
              StatusBadge(status: 'REJECTED'),
              StatusBadge(status: 'DECLINED'),
              StatusBadge(status: 'COMPLETED'),
              StatusBadge(status: 'OFFER_EXPIRED'),
              StatusBadge(status: 'PAYMENT_PENDING'),
            ],
          ),
        ),
      ),
    );

    expect(find.text('Chờ duyệt'), findsOneWidget);
    expect(find.text('Đã gửi lời mời'), findsOneWidget);
    expect(find.text('Đã chốt ca'), findsOneWidget);
    expect(find.text('Đã nhận việc'), findsOneWidget);
    expect(find.text('Vắng mặt'), findsOneWidget);
    expect(find.text('Không bàn giao'), findsOneWidget);
    expect(find.text('Đã từ chối'), findsOneWidget);
    expect(find.text('Từ chối lời mời'), findsOneWidget);
    expect(find.text('Hoàn thành'), findsOneWidget);
    expect(find.text('Hết hạn lời mời'), findsOneWidget);
    expect(find.text('Chờ thanh toán'), findsOneWidget);
  });

  testWidgets('RecruiterCandidateDetailScreen shows 4 Web-aligned tabs, full-shift guard, and hides reason on PENDING', (tester) async {
    tester.view.physicalSize = const Size(430, 900);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
    dio.httpClientAdapter = _FakeJsonAdapter((options) {
      if (options.path.contains('/applications/501')) {
        return jsonEncode({
          'applicationId': 501,
          'jobId': 12,
          'jobTitle': 'Phục vụ sự kiện',
          'jobType': 1,
          'jobSeekerId': 'js-501',
          'fullName': 'Lê Minh C',
          'status': 'PENDING',
          'statusReason': 'Internal note should not display on pending',
          'appliedAtUtc': '2026-11-20T08:00:00Z',
          'workDate': '2026-11-25',
          'startTime': '08:00:00',
          'endTime': '12:00:00',
          'shiftVacancies': 2,
          'shiftConfirmedCount': 1,
          'shiftActiveOfferedCount': 1,
          'aiScreeningStatus': 'NOT_REQUIRED',
          'skills': [],
          'workExperiences': [],
          'portfolioMedia': [],
          'statusHistory': [],
        });
      }
      return jsonEncode({});
    });

    final rec = RecruiterProvider(dio: dio);
    await tester.pumpWidget(
      ChangeNotifierProvider<RecruiterProvider>.value(
        value: rec,
        child: const MaterialApp(
          home: RecruiterCandidateDetailScreen(
            jobId: 12,
            applicationId: 501,
          ),
        ),
      ),
    );
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 200));

    expect(find.text('Tổng quan'), findsOneWidget);
    expect(find.text('Đánh giá AI'), findsOneWidget);
    expect(find.text('CV & KN'), findsOneWidget);
    expect(find.text('Lịch sử'), findsOneWidget);
    expect(find.text('Đang giữ đủ chỗ (Chờ phản hồi)'), findsOneWidget);
    expect(find.textContaining('Lý do:'), findsNothing);
    expect(tester.takeException(), isNull);
  });

  testWidgets('RecruiterPackagesScreen renders without overflow on 360x780 mobile viewport', (tester) async {
    tester.view.physicalSize = const Size(360, 780);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
    dio.httpClientAdapter = _FakeJsonAdapter((options) {
      if (options.path.endsWith('/packages')) {
        return jsonEncode([
          {
            'id': 1,
            'name': 'Gói Doanh nghiệp Pro',
            'description': 'Tăng tốc tuyển dụng với lượt đăng tin thường và tin tuyển gấp.',
            'price': 299000,
            'normalPostLimit': 10,
            'urgentPostLimit': 3,
          }
        ]);
      }
      if (options.path.endsWith('/payments/history')) {
        return jsonEncode({'items': []});
      }
      return jsonEncode({});
    });

    final rec = RecruiterProvider(dio: dio);
    await tester.pumpWidget(
      ChangeNotifierProvider<RecruiterProvider>.value(
        value: rec,
        child: const MaterialApp(
          home: RecruiterPackagesScreen(),
        ),
      ),
    );
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 200));

    expect(find.text('Gói dịch vụ & Thanh toán'), findsOneWidget);
    expect(find.text('Gói Doanh nghiệp Pro'), findsOneWidget);
    expect(find.text('Mua qua PayOS'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  group('Real-DB data formatting & totalVacancies regression tests', () {
    test('formatGenderVi maps Backend int & string Gender enums to Vietnamese', () {
      expect(formatGenderVi(0), 'Nam');
      expect(formatGenderVi('0'), 'Nam');
      expect(formatGenderVi('MALE'), 'Nam');
      expect(formatGenderVi(1), 'Nữ');
      expect(formatGenderVi('1'), 'Nữ');
      expect(formatGenderVi('FEMALE'), 'Nữ');
      expect(formatGenderVi(2), 'Khác');
      expect(formatGenderVi(null), isNull);
    });

    test('formatApplicationStatusReasonVi maps system codes to Vietnamese', () {
      expect(formatApplicationStatusReasonVi('OFFER_CONFIRMED'), 'Ứng viên đã đồng ý nhận việc.');
      expect(formatApplicationStatusReasonVi('CANDIDATE_NO_SHOW'), 'Nhà tuyển dụng ghi nhận vắng mặt / không bàn giao công việc.');
      expect(formatApplicationStatusReasonVi('OFFER_EXPIRED'), 'Lời mời nhận việc đã hết thời hạn phản hồi.');
      expect(formatApplicationStatusReasonVi('Lý do tùy chỉnh'), 'Lý do tùy chỉnh');
    });

    test('RecruiterJobDetailDto.totalVacancies sums shift vacancies across all shifts', () {
      final job = RecruiterJobDetailDto.fromJson({
        'id': 102,
        'categoryId': 1,
        'title': 'Phục vụ bàn 6 ca',
        'description': 'Desc',
        'urgent': false,
        'address': 'HN',
        'status': 'OPEN',
        'createdAtUtc': '2026-11-10T00:00:00Z',
        'jobType': 1,
        'vacancies': 3,
        'totalConfirmed': 2,
        'shifts': List.generate(6, (i) => {
          'id': i + 1,
          'workDate': '2026-11-25',
          'startTime': '18:00:00',
          'endTime': '22:00:00',
          'vacancies': 3,
        }),
      });
      expect(job.totalVacancies, 18);
    });
  });

  group('RecruiterProvider 2-way location, reverseGeocode & locationOrigin sync', () {
    test('geocodeAddress parses isFallback and reverseGeocode returns formattedAddress', () async {
      final dio = Dio();
      dio.httpClientAdapter = _FakeJsonAdapter((options) {
        if (options.path == '/locations/geocode') {
          final addr = (options.data as Map<String, dynamic>)['address'] as String;
          if (addr.contains('Fallback')) {
            return jsonEncode({
              'latitude': 10.77099,
              'longitude': 106.68111,
              'formattedAddress': '86 Đường Cao Thắng, TP.HCM',
              'isFallback': true,
            });
          }
          return jsonEncode({
            'latitude': 21.0134,
            'longitude': 105.5253,
            'formattedAddress': 'Xã Hoà Lạc, Thành phố Hà Nội',
            'isFallback': false,
          });
        }
        if (options.path == '/locations/reverse-geocode') {
          return jsonEncode({
            'latitude': 21.03434,
            'longitude': 105.80068,
            'formattedAddress': '  Phường Nghĩa Đô, Thành phố Hà Nội  ',
            'isFallback': false,
          });
        }
        return jsonEncode({});
      });

      final provider = RecruiterProvider(dio: dio);

      final realGeo = await provider.geocodeAddress('Đại học FPT Hòa Lạc');
      expect(realGeo, isNotNull);
      expect(realGeo!.isFallback, isFalse);
      expect(realGeo.latitude, 21.0134);

      final fallbackGeo = await provider.geocodeAddress('Địa chỉ Fallback');
      expect(fallbackGeo, isNotNull);
      expect(fallbackGeo!.isFallback, isTrue);

      final reverseAddr = await provider.reverseGeocode(21.03434, 105.80068);
      expect(reverseAddr, 'Phường Nghĩa Đô, Thành phố Hà Nội');
    });

    test('createJobPosting & updateJobPosting transmit locationOrigin, isGeocodeFallback, and skip geocode for isRemote', () async {
      final capturedBodies = <String, Map<String, dynamic>>{};
      int geocodeCalls = 0;

      final dio = Dio();
      dio.httpClientAdapter = _FakeJsonAdapter((options) {
        if (options.path == '/locations/geocode') {
          geocodeCalls++;
          return jsonEncode({
            'latitude': 10.77099,
            'longitude': 106.68111,
            'formattedAddress': '86 Đường Cao Thắng',
            'isFallback': true,
          });
        }
        if (options.path == '/jobs' && options.method == 'POST') {
          capturedBodies['create_${capturedBodies.length}'] =
              Map<String, dynamic>.from(options.data as Map);
          return jsonEncode({'jobId': 501});
        }
        if (options.path == '/jobs/501' && options.method == 'PUT') {
          capturedBodies['update'] =
              Map<String, dynamic>.from(options.data as Map);
          return jsonEncode({
            'id': 501,
            'categoryId': 1,
            'title': 'Updated',
            'description': 'Desc',
            'urgent': false,
            'address': 'Hà Nội',
            'status': 'OPEN',
            'createdAtUtc': '2026-11-20T00:00:00Z',
          });
        }
        if (options.path == '/jobs/my-jobs') {
          return jsonEncode({'items': [], 'totalCount': 0});
        }
        if (options.path == '/dashboards/recruiter') {
          return jsonEncode({});
        }
        return jsonEncode({});
      });

      final provider = RecruiterProvider(dio: dio);

      // 1) Onsite create without coords -> auto-geocodes and propagates fallback origin
      final okOnsite = await provider.createJobPosting(
        categoryId: 1,
        title: 'Nhân viên phục vụ',
        description: 'Mô tả công việc',
        urgent: false,
        address: '123 Cầu Giấy, Hà Nội',
        salary: 30000,
        locationOrigin: 'GeocodedAddress',
      );
      expect(okOnsite, isTrue);
      expect(geocodeCalls, 1);
      expect(capturedBodies['create_0']!['locationOrigin'], 'FallbackCoordinate');
      expect(capturedBodies['create_0']!['isGeocodeFallback'], isTrue);

      // 2) Remote create -> skips geocode completely
      final okRemote = await provider.createJobPosting(
        categoryId: 1,
        title: 'Thiết kế banner Online',
        description: 'Làm việc từ xa',
        urgent: false,
        address: 'Làm việc trực tuyến (Online)',
        salary: 500000,
        salaryType: 'PROJECT',
        jobType: 3,
        isRemote: true,
        locationOrigin: 'FallbackCoordinate',
      );
      expect(okRemote, isTrue);
      expect(geocodeCalls, 1);
      expect(capturedBodies['create_1']!['isRemote'], isTrue);
      expect(capturedBodies['create_1']!['locationOrigin'], 'FallbackCoordinate');

      // 3) Update keeping existing pin -> sends Unchanged
      final okUpdate = await provider.updateJobPosting(
        jobId: 501,
        categoryId: 1,
        title: 'Updated',
        description: 'Desc',
        urgent: false,
        address: 'Hà Nội',
        latitude: 21.0134,
        longitude: 105.5253,
        locationOrigin: 'Unchanged',
        salary: 35000,
        jobType: 1,
      );
      expect(okUpdate, isTrue);
      expect(capturedBodies['update']!['locationOrigin'], 'Unchanged');
      expect(capturedBodies['update']!['latitude'], 21.0134);
    });
  });
}
class _FakeJsonAdapter implements HttpClientAdapter {
  final String Function(RequestOptions options) handler;
  _FakeJsonAdapter(this.handler);

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<List<int>>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    return ResponseBody.fromString(
      handler(options),
      200,
      headers: {
        Headers.contentTypeHeader: [Headers.jsonContentType],
      },
    );
  }

  @override
  void close({bool force = false}) {}
}
