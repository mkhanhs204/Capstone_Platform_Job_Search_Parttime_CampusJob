import 'dart:convert';
import 'dart:typed_data';
import 'package:campusjob_mobileapp/models/recruiter_model.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/providers/recruiter_provider.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_ekyc_screen.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

class _StubAdapter implements HttpClientAdapter {
  final Map<String, dynamic> responses;
  final List<RequestOptions> requests = [];

  _StubAdapter(this.responses);

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    requests.add(options);
    final payload = responses[options.path] ?? {};
    return ResponseBody.fromString(
      jsonEncode(payload),
      200,
      headers: {
        Headers.contentTypeHeader: [Headers.jsonContentType],
      },
    );
  }

  @override
  void close({bool force = false}) {}
}

void main() {
  group('Recruiter Verification DTO & Provider', () {
    test('parses complete verification summary, history, and document metadata', () {
      final summary = RecruiterVerificationSummaryDto.fromJson({
        'isVerified': false,
        'employerType': 'INDIVIDUAL',
        'verificationStatus': 'CHANGES_REQUESTED',
        'citizenIdMasked': '001*****2345',
        'latestRequest': {
          'id': 42,
          'employerType': 'INDIVIDUAL',
          'status': 'CHANGES_REQUESTED',
          'contactPersonName': 'Nguyễn Minh An',
          'contactPersonRole': 'Phụ huynh',
          'contactPhone': '0912345678',
          'contactEmail': 'an@example.com',
          'workplaceAddress': '144 Xuân Thủy, Cầu Giấy, Hà Nội',
          'relationToJob': 'Phụ huynh tìm gia sư',
          'recruitmentPurpose': 'Tìm gia sư Toán lớp 9 dạy tại nhà 3 buổi/tuần',
          'backupContactPhone': '0987654321',
          'citizenIdMaskedSnapshot': '001*****2345',
          'branchAddress': 'Cơ sở 2 Cầu Giấy',
          'rejectionReason': 'Vui lòng bổ sung ảnh rõ hơn',
          'submittedAtUtc': '2026-11-18T10:00:00Z',
          'documents': [
            {
              'id': 77,
              'documentType': 'REPRESENTATIVE_ID_CARD',
              'originalFileName': 'cccd_front.jpg',
              'contentType': 'image/jpeg',
              'fileSizeBytes': 245760,
              'uploadedAtUtc': '2026-11-18T10:00:00Z',
            }
          ],
        },
        'history': [
          {
            'id': 42,
            'employerType': 'INDIVIDUAL',
            'status': 'CHANGES_REQUESTED',
            'submittedAtUtc': '2026-11-18T10:00:00Z',
            'rejectionReason': 'Vui lòng bổ sung ảnh rõ hơn',
            'documents': [],
          }
        ],
      });

      expect(summary.verificationStatus, 'CHANGES_REQUESTED');
      expect(summary.citizenIdMasked, '001*****2345');
      expect(summary.latestRequest?.relationToJob, 'Phụ huynh tìm gia sư');
      expect(summary.latestRequest?.backupContactPhone, '0987654321');
      expect(summary.latestRequest?.branchAddress, 'Cơ sở 2 Cầu Giấy');
      expect(summary.latestRequest?.documents.length, 1);
      expect(
        verificationDocumentTypeLabel(summary.latestRequest!.documents.first.documentType),
        'Giấy tờ định danh / CCCD',
      );
    });

    test('getVerificationDocumentAccessUrl calls signed document endpoint', () async {
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      final adapter = _StubAdapter({
        '/recruiters/me/verification/documents/77/access': {
          'url': 'https://res.cloudinary.com/demo/signed-proof.pdf',
        },
      });
      dio.httpClientAdapter = adapter;

      final provider = RecruiterProvider(dio: dio);
      final url = await provider.getVerificationDocumentAccessUrl(77);

      expect(url, 'https://res.cloudinary.com/demo/signed-proof.pdf');
      expect(
        adapter.requests.any(
          (r) => r.path == '/recruiters/me/verification/documents/77/access',
        ),
        isTrue,
      );
    });
  });

  group('RecruiterEkycScreen 3-Type Verification UI', () {
    testWidgets('renders all 3 employer types including RelationToJob & LegalRepresentativeName', (tester) async {
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter({
        '/recruiters/me/profile': {
          'id': 'rec-1',
          'companyName': 'Gia đình anh Minh',
          'companyAddress': '144 Xuân Thủy, Hà Nội',
          'employerType': 'INDIVIDUAL',
          'verificationStatus': 'CHANGES_REQUESTED',
          'citizenIdMasked': '001*****2345',
        },
        '/recruiters/me/quota': {
          'recruiterId': 'rec-1',
          'normalPostsRemaining': 5,
          'urgentPostsRemaining': 2,
        },
        '/recruiters/me/verification': {
          'isVerified': false,
          'employerType': 'INDIVIDUAL',
          'verificationStatus': 'CHANGES_REQUESTED',
          'citizenIdMasked': '001*****2345',
          'latestRequest': {
            'id': 12,
            'employerType': 'INDIVIDUAL',
            'status': 'CHANGES_REQUESTED',
            'contactPersonName': 'Nguyễn Minh',
            'contactPersonRole': 'Phụ huynh',
            'contactPhone': '0912345678',
            'contactEmail': 'minh@gmail.com',
            'workplaceAddress': '144 Xuân Thủy, Hà Nội',
            'relationToJob': 'Phụ huynh',
            'recruitmentPurpose': 'Tuyển gia sư dạy Toán lớp 8 tại nhà',
            'rejectionReason': 'Bổ sung địa chỉ chi tiết số nhà',
            'submittedAtUtc': '2026-11-18T08:00:00Z',
            'documents': [
              {
                'id': 91,
                'documentType': 'REPRESENTATIVE_ID_CARD',
                'originalFileName': 'proof.pdf',
                'contentType': 'application/pdf',
                'fileSizeBytes': 102400,
                'uploadedAtUtc': '2026-11-18T08:00:00Z',
              }
            ],
          },
          'history': [
            {
              'id': 12,
              'employerType': 'INDIVIDUAL',
              'status': 'CHANGES_REQUESTED',
              'submittedAtUtc': '2026-11-18T08:00:00Z',
              'rejectionReason': 'Bổ sung địa chỉ chi tiết số nhà',
              'documents': [
                {
                  'id': 91,
                  'documentType': 'REPRESENTATIVE_ID_CARD',
                  'originalFileName': 'proof.pdf',
                  'contentType': 'application/pdf',
                  'fileSizeBytes': 102400,
                  'uploadedAtUtc': '2026-11-18T08:00:00Z',
                }
              ],
            }
          ],
        },
      });

      final recProvider = RecruiterProvider(dio: dio);
      final authProvider = AuthProvider();

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider<AuthProvider>.value(value: authProvider),
            ChangeNotifierProvider<RecruiterProvider>.value(value: recProvider),
          ],
          child: const MaterialApp(home: RecruiterEkycScreen()),
        ),
      );
      await tester.pumpAndSettle();

      // Feedback banner & INDIVIDUAL required fields
      expect(find.text('Quản lý yêu cầu bổ sung hồ sơ'), findsOneWidget);
      expect(find.text('Mối quan hệ với công việc tuyển dụng *'), findsOneWidget);
      expect(find.text('Số điện thoại dự phòng (tùy chọn)'), findsOneWidget);
      expect(find.text('Gửi lại hồ sơ đã bổ sung'), findsOneWidget);
      expect(find.text('Xem tệp'), findsOneWidget);

      // Switch to HOUSEHOLD_STORE
      await tester.tap(find.text('Cửa hàng / Hộ kinh doanh'));
      await tester.pumpAndSettle();
      expect(find.text('Tên cửa hàng / Quán / HKD *'), findsOneWidget);

      // Switch to ENTERPRISE
      await tester.tap(find.text('Doanh nghiệp / Công ty'));
      await tester.pumpAndSettle();
      expect(find.text('Tên pháp lý đầy đủ theo ĐKDN *'), findsOneWidget);
      expect(find.text('Người đại diện pháp luật trên ĐKDN *'), findsOneWidget);
      expect(find.text('Địa chỉ chi nhánh / Văn phòng làm việc (tùy chọn)'), findsOneWidget);
    });
  });
}
