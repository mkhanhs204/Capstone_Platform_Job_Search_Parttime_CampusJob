import 'package:campusjob_mobileapp/models/recruiter_model.dart';
import 'package:campusjob_mobileapp/providers/recruiter_provider.dart';
import 'package:campusjob_mobileapp/screens/recruiter/recruiter_candidate_detail_screen.dart';
import 'package:campusjob_mobileapp/widgets/ai_screening_consent_tile.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

void main() {
  testWidgets('Ô đồng ý dùng AI không đánh dấu sẵn và không tràn ở 390px',
      (tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    var consent = false;
    var openedPrivacy = false;
    await tester.pumpWidget(MaterialApp(
      home: Scaffold(
        body: Padding(
          padding: const EdgeInsets.all(16),
          child: StatefulBuilder(
            builder: (context, setState) => AiScreeningConsentTile(
              value: consent,
              onChanged: (v) => setState(() => consent = v),
              onOpenPrivacy: () => openedPrivacy = true,
            ),
          ),
        ),
      ),
    ));

    Checkbox box() => tester.widget<Checkbox>(find.byType(Checkbox));
    expect(box().value, isFalse);
    expect(find.textContaining('dịch vụ AI Gemini của Google'), findsOneWidget);
    expect(tester.takeException(), isNull);

    await tester.tap(find.byKey(const Key('ai_screening_consent')));
    await tester.pump();
    expect(consent, isTrue);
    expect(box().value, isTrue);

    await tester.tap(find.text('Xem Chính sách bảo mật'));
    expect(openedPrivacy, isTrue);
  });

  Future<void> openCandidate(
      WidgetTester tester, Map<String, dynamic> extra) async {
    tester.view.physicalSize = const Size(390, 1600);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final dio = Dio();
    dio.interceptors.add(InterceptorsWrapper(onRequest: (options, handler) {
      handler.resolve(Response(
        requestOptions: options,
        statusCode: 200,
        data: options.path.contains('/applications/9')
            ? {
                'applicationId': 9,
                'jobId': 5,
                'jobTitle': 'Phục vụ',
                'jobSeekerId': 'u1',
                'fullName': 'Ứng Viên Thử',
                'status': 'PENDING',
                'appliedAtUtc': '2026-12-30T01:00:00Z',
                ...extra,
              }
            : <String, dynamic>{},
      ));
    }));
    await tester.pumpWidget(ChangeNotifierProvider<RecruiterProvider>(
      create: (_) => RecruiterProvider(dio: dio),
      child: const MaterialApp(
        home: RecruiterCandidateDetailScreen(jobId: 5, applicationId: 9),
      ),
    ));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 200));
    await tester.tap(find.text('Đánh giá AI'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 500));
    expect(tester.takeException(), isNull);
  }

  Map<String, dynamic> criterion(int id, String name, String by, Object? status) =>
      {
        'criterionId': id,
        'criterionName': name,
        'criterionValue': 'x',
        'evaluatedBy': by,
        'matchStatus': status,
      };

  testWidgets('Ứng viên không dùng AI: có thông báo, không có nút phân tích lại',
      (tester) async {
    await openCandidate(tester, {
      'aiScreeningStatus': 'NOT_CONSENTED',
      'hasAiConsent': false,
      'criteriaEvaluations': [
        criterion(1, 'Giao tiếp', 'AI', null),
        criterion(2, 'Giới tính', 'RECRUITER', 'UNKNOWN'),
      ],
    });

    expect(find.text('Ứng viên không dùng AI — Hãy xem hồ sơ trực tiếp.'),
        findsOneWidget);
    expect(find.text('Phân tích lại'), findsNothing);
    expect(find.text('Chưa chấm'), findsOneWidget);
    expect(find.text('Bạn tự xem'), findsOneWidget);
    expect(find.textContaining('Chưa rõ'), findsNothing);
    expect(find.text('✓ 0 Đạt'), findsNothing);
  });

  testWidgets('AI không đọc được CV: báo xem thủ công và vẫn cho phân tích lại',
      (tester) async {
    await openCandidate(tester, {
      'aiScreeningStatus': 'MANUAL_REVIEW',
      'aiManualReviewReason': 'CV_UNREADABLE',
      'hasAiConsent': true,
      'criteriaEvaluations': [criterion(1, 'Giao tiếp', 'AI', null)],
    });

    expect(
        find.text(
            'Cần xem thủ công — AI không đọc được CV này. Hãy mở CV để xem.'),
        findsOneWidget);
    expect(find.text('Phân tích lại'), findsOneWidget);
  });

  testWidgets('Tiêu chí tự xem không bị đếm vào kết quả chấm', (tester) async {
    await openCandidate(tester, {
      'aiScreeningStatus': 'COMPLETED',
      'aiMatchPercentage': 100,
      'hasAiConsent': true,
      'criteriaEvaluations': [
        criterion(1, 'Độ tuổi', 'SYSTEM', 'MATCH'),
        criterion(2, 'Giới tính', 'RECRUITER', 'UNKNOWN'),
      ],
    });

    expect(find.text('✓ 1 Đạt'), findsOneWidget);
    expect(find.textContaining('Chưa rõ'), findsNothing);
    expect(find.text('Hệ thống xét'), findsOneWidget);
    expect(find.text('Không tính vào điểm phù hợp'), findsOneWidget);
  });

  test('Đọc được người chấm tiêu chí, trạng thái chưa chấm và lý do xem thủ công',
      () {
    final gender = CandidateCriterionEvalDto.fromJson({
      'criterionId': 1,
      'criterionName': 'Giới tính',
      'evaluatedBy': 'RECRUITER',
      'matchStatus': 2,
    });
    expect(gender.isForRecruiter, isTrue);
    expect(gender.isEvaluated, isTrue);

    final pending = CandidateCriterionEvalDto.fromJson(
        {'criterionId': 2, 'criterionName': 'Giao tiếp', 'matchStatus': null});
    expect(pending.evaluatedBy, 'AI');
    expect(pending.isEvaluated, isFalse);
    expect(
        CandidateCriterionEvalDto.fromJson(
            {'criterionId': 3, 'matchStatus': 'UNPROCESSED'}).isEvaluated,
        isFalse);

    final detail = RecruiterCandidateDetailDto.fromJson({
      'applicationId': 9,
      'jobId': 5,
      'aiScreeningStatus': 'MANUAL_REVIEW',
      'aiManualReviewReason': 'CV_UNREADABLE',
      'hasAiConsent': false,
    });
    expect(detail.aiScreeningStatus, 'MANUAL_REVIEW');
    expect(detail.aiManualReviewReason, 'CV_UNREADABLE');
    expect(detail.hasAiConsent, isFalse);
    // Máy chủ cũ không trả trường này thì giữ nút chấm lại như trước.
    expect(
        RecruiterCandidateDetailDto.fromJson({'applicationId': 9, 'jobId': 5})
            .hasAiConsent,
        isTrue);
  });
}
