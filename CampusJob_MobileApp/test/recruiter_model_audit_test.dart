import 'package:campusjob_mobileapp/core/network/error_localizer.dart';
import 'package:campusjob_mobileapp/models/recruiter_model.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('Bước 4 Audit - Recruiter Model & Guard Unit Tests', () {
    test('CandidateCriterionEvalDto parses numeric 0/1/2 and string matchStatus', () {
      final match = CandidateCriterionEvalDto.fromJson({
        'criterionName': 'Kỹ năng giao tiếp',
        'isRequired': true,
        'matchStatus': 0,
        'aiReason': 'Đạt yêu cầu',
      });
      final noMatch = CandidateCriterionEvalDto.fromJson({
        'criterionName': 'Tiếng Anh',
        'isRequired': true,
        'matchStatus': 1,
      });
      final unknown = CandidateCriterionEvalDto.fromJson({
        'criterionName': 'Kinh nghiệm POS',
        'isRequired': false,
        'matchStatus': 2,
      });
      final strMatch = CandidateCriterionEvalDto.fromJson({
        'criterionName': 'Đúng giờ',
        'matchStatus': 'no_match',
      });

      expect(match.matchStatus, 'MATCH');
      expect(noMatch.matchStatus, 'NO_MATCH');
      expect(unknown.matchStatus, 'UNKNOWN');
      expect(strMatch.matchStatus, 'NO_MATCH');
    });

    test('CandidateStatusHistoryDto reads backend oldStatus/newStatus/details/createdAtUtc', () {
      final dto = CandidateStatusHistoryDto.fromJson({
        'oldStatus': 'OFFERED',
        'newStatus': 'CONFIRMED',
        'reasonCode': 'OFFER_ACCEPTED',
        'details': 'Ứng viên đã xác nhận nhận ca',
        'createdAtUtc': '2026-11-22T10:00:00Z',
      });

      expect(dto.fromStatus, 'OFFERED');
      expect(dto.toStatus, 'CONFIRMED');
      expect(dto.reason, 'Ứng viên đã xác nhận nhận ca');
      expect(dto.changedAtUtc, '2026-11-22T10:00:00Z');
    });

    test('RecruiterCandidateDetailDto parses firstShiftEndsAtUtc and submitted review', () {
      final detail = RecruiterCandidateDetailDto.fromJson({
        'applicationId': 99,
        'jobId': 12,
        'jobTitle': 'Phục vụ ca sáng',
        'jobType': 2,
        'jobSeekerId': 'user-1',
        'fullName': 'Nguyễn Văn A',
        'status': 'COMPLETED',
        'appliedAtUtc': '2026-11-10T01:00:00Z',
        'firstShiftEndsAtUtc': '2026-11-12T05:00:00Z',
        'workStartsAtUtc': '2026-11-12T01:00:00Z',
        'workEndsAtUtc': '2026-12-12T05:00:00Z',
        'hasReview': true,
        'review': {
          'id': 77,
          'rating': 5,
          'comment': 'Làm việc rất chăm chỉ',
          'createdAtUtc': '2026-11-13T08:00:00Z',
        },
      });

      expect(detail.firstShiftEndsAtUtc, '2026-11-12T05:00:00Z');
      expect(detail.hasReview, isTrue);
      expect(detail.review, isNotNull);
      expect(detail.review!.rating, 5);
      expect(detail.review!.comment, 'Làm việc rất chăm chỉ');
    });

    test('RecruiterJobSummaryDto.canEditJob blocks CLOSED/EXPIRED/REJECTED even with CHANGES_REQUESTED', () {
      RecruiterJobSummaryDto makeJob({
        required String status,
        String? expiredAtUtc,
        String managerModerationStatus = 'NOT_REQUIRED',
        String aiModerationStatus = 'APPROVED',
        int totalApplications = 0,
      }) =>
          RecruiterJobSummaryDto(
            id: 1,
            categoryId: 1,
            categoryName: 'F&B',
            title: 'Test Job',
            urgent: false,
            address: 'Hà Nội',
            status: status,
            createdAtUtc: '2026-11-01T00:00:00Z',
            expiredAtUtc: expiredAtUtc,
            managerModerationStatus: managerModerationStatus,
            aiModerationStatus: aiModerationStatus,
            totalApplications: totalApplications,
          );

      expect(
        makeJob(
          status: 'CLOSED',
          managerModerationStatus: 'CHANGES_REQUESTED',
        ).canEditJob,
        isFalse,
      );
      expect(
        makeJob(
          status: 'OPEN',
          expiredAtUtc: '2020-01-01T00:00:00Z',
          managerModerationStatus: 'CHANGES_REQUESTED',
        ).canEditJob,
        isFalse,
      );
      expect(
        makeJob(
          status: 'OPEN',
          expiredAtUtc: '2099-01-01T00:00:00Z',
          managerModerationStatus: 'CHANGES_REQUESTED',
          totalApplications: 5,
        ).canEditJob,
        isTrue,
      );
      expect(
        makeJob(
          status: 'OPEN',
          expiredAtUtc: '2099-01-01T00:00:00Z',
          managerModerationStatus: 'REJECTED',
        ).canEditJob,
        isFalse,
      );
      expect(
        makeJob(status: 'DRAFT').canEditJob,
        isTrue,
      );
    });

    test('evaluateWorkActionGuard enforces SpecificShift boundaries and +72h cap', () {
      final now = DateTime.utc(2026, 11, 22, 12, 0);

      // Before shift ends -> cannot complete
      final beforeEnd = evaluateWorkActionGuard(
        jobType: 1,
        workStartsAtUtc: '2026-11-22T10:00:00Z',
        workEndsAtUtc: '2026-11-22T14:00:00Z',
        nowUtc: now,
      );
      expect(beforeEnd.canConfirmComplete, isFalse);
      expect(beforeEnd.canReportNoShow, isTrue);

      // After shift ends (within 72h) -> can complete & no-show
      final afterEnd = evaluateWorkActionGuard(
        jobType: 1,
        workStartsAtUtc: '2026-11-22T06:00:00Z',
        workEndsAtUtc: '2026-11-22T10:00:00Z',
        nowUtc: now,
      );
      expect(afterEnd.canConfirmComplete, isTrue);
      expect(afterEnd.canReportNoShow, isTrue);

      // Past +72h grace -> both blocked
      final expiredGrace = evaluateWorkActionGuard(
        jobType: 1,
        workStartsAtUtc: '2026-11-18T06:00:00Z',
        workEndsAtUtc: '2026-11-18T10:00:00Z',
        nowUtc: now,
      );
      expect(expiredGrace.canConfirmComplete, isFalse);
      expect(expiredGrace.canReportNoShow, isFalse);
    });

    test('evaluateWorkActionGuard preserves Recurring early completion after firstShiftEndsAtUtc and +72h cap', () {
      final now = DateTime.utc(2026, 11, 22, 12, 0);

      // Before first shift ends -> cannot complete
      final beforeFirstEnd = evaluateWorkActionGuard(
        jobType: 2,
        workStartsAtUtc: '2026-11-22T10:00:00Z',
        firstShiftEndsAtUtc: '2026-11-22T14:00:00Z',
        workEndsAtUtc: '2026-12-22T14:00:00Z',
        nowUtc: now,
      );
      expect(beforeFirstEnd.canConfirmComplete, isFalse);

      // After first shift ends (even while long-term cycle still running) -> early completion allowed
      final afterFirstEnd = evaluateWorkActionGuard(
        jobType: 2,
        workStartsAtUtc: '2026-11-22T06:00:00Z',
        firstShiftEndsAtUtc: '2026-11-22T10:00:00Z',
        workEndsAtUtc: '2026-12-22T10:00:00Z',
        nowUtc: now,
      );
      expect(afterFirstEnd.canConfirmComplete, isTrue);
      expect(afterFirstEnd.canReportNoShow, isTrue);

      // Past workEndsAtUtc + 72h -> blocked
      final pastGrace = evaluateWorkActionGuard(
        jobType: 2,
        workStartsAtUtc: '2026-11-01T06:00:00Z',
        firstShiftEndsAtUtc: '2026-11-01T10:00:00Z',
        workEndsAtUtc: '2026-11-18T10:00:00Z',
        nowUtc: now,
      );
      expect(pastGrace.canConfirmComplete, isFalse);
      expect(pastGrace.canReportNoShow, isFalse);
    });

    test('evaluateWorkActionGuard supports ProjectDeadline early completion and +72h cap', () {
      final now = DateTime.utc(2026, 11, 22, 12, 0);

      final beforeDeadline = evaluateWorkActionGuard(
        jobType: 3,
        deadline: '2026-11-28T16:59:00Z',
        nowUtc: now,
      );
      expect(beforeDeadline.canConfirmComplete, isTrue);
      expect(beforeDeadline.canReportNoShow, isFalse);

      final pastDeadlineGrace = evaluateWorkActionGuard(
        jobType: 3,
        deadline: '2026-11-18T10:00:00Z',
        nowUtc: now,
      );
      expect(pastDeadlineGrace.canConfirmComplete, isFalse);
      expect(pastDeadlineGrace.canReportNoShow, isFalse);
    });

    test('ErrorLocalizer maps 3008, 3009, 3036, 3037, 7013 accurately', () {
      final msg3008 = ErrorLocalizer.localize('', appCode: 3008);
      final msg3009 = ErrorLocalizer.localize('', appCode: 3009);
      final msg3036 = ErrorLocalizer.localize('', appCode: 3036);
      final msg3037 = ErrorLocalizer.localize('', appCode: 3037);
      final msg7013 = ErrorLocalizer.localize('', appCode: 7013);

      expect(msg3008, contains('vắng mặt'));
      expect(msg3008, contains('500'));
      expect(msg3009, contains('từ chối'));
      expect(msg3009, contains('500'));
      expect(msg3036, contains('72 giờ'));
      expect(msg3037, contains('5 ký tự'));
      expect(msg7013, contains('chính mình'));
    });

    test('formatRecurringShiftTitle avoids duplicating HH:mm range', () {
      expect(
        formatRecurringShiftTitle('Ca sáng (08:00 – 12:00)', '08:00:00', '12:00:00'),
        'Ca sáng (08:00 – 12:00)',
      );
      expect(
        formatRecurringShiftTitle('Ca sáng T2-4-6', '08:00:00', '12:00:00'),
        'Ca sáng T2-4-6 (08:00–12:00)',
      );
    });

    test('formatApplicationStatusReasonVi translates system English notes while preserving user Vietnamese notes', () {
      expect(
        formatApplicationStatusReasonVi(
          'System expired the unanswered offer at its response deadline.',
          reasonCode: 'OFFER_EXPIRED',
        ),
        contains('tự động hủy lời mời'),
      );
      expect(
        formatApplicationStatusReasonVi(
          'Job offer issued; one vacancy reserved until response or deadline (UTC).',
          reasonCode: 'RECRUITER_SENT_OFFER',
        ),
        contains('tạm giữ 1 vị trí'),
      );
      expect(
        formatApplicationStatusReasonVi(
          'Ứng viên báo bận lịch thi đột xuất',
          reasonCode: 'CANDIDATE_NO_SHOW',
        ),
        'Ứng viên báo bận lịch thi đột xuất',
      );
    });
  });
}
