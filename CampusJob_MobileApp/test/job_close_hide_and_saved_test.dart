import 'package:flutter_test/flutter_test.dart';
import 'package:campusjob_mobileapp/models/job_model.dart';
import 'package:campusjob_mobileapp/models/recruiter_model.dart';

void main() {
  group('JobSummaryDto saved job availability', () {
    test('marks hidden or unavailable saved job as unavailable with clear label', () {
      final hidden = JobSummaryDto.fromJson({
        'jobId': 11,
        'title': 'Hidden Saved Job',
        'companyName': 'Shop A',
        'address': 'Q1',
        'urgent': true,
        'jobStatus': 'OPEN',
        'isExpired': false,
        'isHidden': true,
        'isAvailable': false,
      });

      expect(hidden.isHidden, isTrue);
      expect(hidden.isAvailable, isFalse);
      expect(hidden.isUnavailableSavedJob, isTrue);
      expect(hidden.unavailableSavedJobLabel, 'Đang tạm ẩn');
    });

    test('distinguishes expired vs closed vs open saved jobs', () {
      final expired = JobSummaryDto.fromJson({
        'id': 12,
        'title': 'Expired Job',
        'companyName': 'Shop B',
        'address': 'Q3',
        'urgent': false,
        'jobStatus': 'EXPIRED',
        'isExpired': true,
        'isHidden': false,
        'isAvailable': false,
      });
      final closed = JobSummaryDto.fromJson({
        'id': 13,
        'title': 'Closed Job',
        'companyName': 'Shop C',
        'address': 'Q3',
        'urgent': false,
        'jobStatus': 'CLOSED',
        'isExpired': false,
        'isHidden': false,
        'isAvailable': false,
      });
      final open = JobSummaryDto.fromJson({
        'id': 14,
        'title': 'Open Job',
        'companyName': 'Shop D',
        'address': 'Q3',
        'urgent': false,
        'jobStatus': 'OPEN',
        'isExpired': false,
        'isHidden': false,
        'isAvailable': true,
      });

      expect(expired.isUnavailableSavedJob, isTrue);
      expect(expired.unavailableSavedJobLabel, 'Đã hết hạn');
      expect(closed.isUnavailableSavedJob, isTrue);
      expect(closed.unavailableSavedJobLabel, 'Đã đóng tuyển');
      expect(open.isUnavailableSavedJob, isFalse);
    });
  });

  group('RecruiterCandidateDetailDto offer guard fields', () {
    test('parses jobStatus and canSendOffer with safe defaults', () {
      final closedCandidate = RecruiterCandidateDetailDto.fromJson({
        'applicationId': 1,
        'jobId': 10,
        'jobTitle': 'Barista',
        'jobStatus': 'Closed',
        'canSendOffer': false,
        'status': 'Pending',
        'jobSeekerId': 'seeker-1',
        'fullName': 'Nguyễn Văn A',
        'appliedAtUtc': '2026-12-01T00:00:00Z',
      });

      expect(closedCandidate.jobStatus, 'CLOSED');
      expect(closedCandidate.canSendOffer, isFalse);

      final legacyPayload = RecruiterCandidateDetailDto.fromJson({
        'applicationId': 2,
        'jobId': 11,
        'jobTitle': 'Legacy',
        'status': 'Pending',
        'jobSeekerId': 'seeker-2',
        'fullName': 'Trần Thị B',
        'appliedAtUtc': '2026-12-01T00:00:00Z',
      });

      expect(legacyPayload.jobStatus, isNull);
      expect(legacyPayload.canSendOffer, isTrue);
    });
  });
}
