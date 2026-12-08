import 'dart:convert';
import 'dart:typed_data';
import 'package:campusjob_mobileapp/models/recruiter_model.dart';
import 'package:campusjob_mobileapp/models/user_model.dart';
import 'package:campusjob_mobileapp/providers/profile_provider.dart';
import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';

class _StubReviewsAdapter implements HttpClientAdapter {
  _StubReviewsAdapter(this.handler);

  final Map<String, dynamic> Function(RequestOptions options) handler;

  @override
  void close({bool force = false}) {}

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    final body = jsonEncode(handler(options));
    return ResponseBody.fromString(
      body,
      200,
      headers: {
        Headers.contentTypeHeader: [Headers.jsonContentType],
      },
    );
  }
}

void main() {
  group('SeekerReviewDto & SeekerReviewsSummaryDto', () {
    test('parses /job-seekers/me/reviews payload with disputeStatus and canReport', () {
      final summary = SeekerReviewsSummaryDto.fromJson({
        'averageRating': 4.75,
        'totalReviewsCount': 4,
        'isEligibleForAiScreening': true,
        'completedCountAllTime': 12,
        'noShowCountLast12Months': 1,
        'visibleCount': 3,
        'disputedCount': 1,
        'hiddenCount': 0,
      });

      expect(summary.averageRating, 4.75);
      expect(summary.totalReviewsCount, 4);
      expect(summary.isEligibleForAiScreening, isTrue);
      expect(summary.completedCountAllTime, 12);
      expect(summary.noShowCountLast12Months, 1);

      final item = SeekerReviewDto.fromJson({
        'reviewId': 55,
        'applicationId': 120,
        'jobId': 15,
        'jobTitle': 'Thiết kế banner Online',
        'jobType': 3,
        'isRemote': true,
        'companyName': 'ABC Studio',
        'rating': 2,
        'comment': 'Chậm tiến độ',
        'isHidden': false,
        'disputeStatus': 'PENDING',
        'canReport': false,
      });

      expect(item.id, 55);
      expect(item.isProjectDeadline, isTrue);
      expect(item.isRemote, isTrue);
      expect(item.isDisputedActive, isTrue);
      expect(item.canReport, isFalse);
    });
  });

  group('RecruiterCandidateDetailDto review eligibility', () {
    test('offline specific shift is not review eligible', () {
      final dto = RecruiterCandidateDetailDto.fromJson({
        'applicationId': 1,
        'jobId': 10,
        'jobTitle': 'Phục vụ cafe',
        'jobType': 1,
        'isRemote': false,
        'status': 'COMPLETED',
        'jobSeekerId': 's1',
        'fullName': 'Nguyễn Văn A',
        'appliedAtUtc': '2026-11-01T00:00:00Z',
        'hasReview': false,
      });

      expect(dto.isReviewEligible, isFalse);
      expect(dto.canSubmitReview, isFalse);
    });

    test('online shift and offline project deadline are review eligible', () {
      final onlineShift = RecruiterCandidateDetailDto.fromJson({
        'applicationId': 2,
        'jobId': 11,
        'jobTitle': 'Trực fanpage Online',
        'jobType': 1,
        'isRemote': true,
        'status': 'COMPLETED',
        'jobSeekerId': 's1',
        'fullName': 'Nguyễn Văn A',
        'appliedAtUtc': '2026-11-01T00:00:00Z',
        'hasReview': false,
      });

      final offlineProject = RecruiterCandidateDetailDto.fromJson({
        'applicationId': 3,
        'jobId': 12,
        'jobTitle': 'Chụp ảnh sự kiện',
        'jobType': 3,
        'isRemote': false,
        'status': 'COMPLETED',
        'jobSeekerId': 's1',
        'fullName': 'Nguyễn Văn A',
        'appliedAtUtc': '2026-11-01T00:00:00Z',
        'hasReview': false,
      });

      expect(onlineShift.isReviewEligible, isTrue);
      expect(onlineShift.canSubmitReview, isTrue);
      expect(offlineProject.isReviewEligible, isTrue);
      expect(offlineProject.canSubmitReview, isTrue);
    });
  });

  group('RecruiterCandidateItemDto & ProfileProvider review filters', () {
    test('RecruiterCandidateItemDto distinguishes offline vs online/project eligibility', () {
      final offlineShift = RecruiterCandidateItemDto.fromJson({
        'applicationId': 10,
        'jobId': 4,
        'jobType': 1,
        'isRemote': false,
        'jobSeekerId': 's1',
        'fullName': 'Nguyễn Minh Anh',
        'status': 'COMPLETED',
        'appliedAtUtc': '2026-12-01T00:00:00Z',
        'completedShiftsCount': 6,
        'noShowCount': 0,
        'averageRating': 4.5,
        'totalReviewsCount': 2,
      });

      final onlineProject = RecruiterCandidateItemDto.fromJson({
        'applicationId': 11,
        'jobId': 6,
        'jobType': 3,
        'isRemote': true,
        'jobSeekerId': 's1',
        'fullName': 'Nguyễn Minh Anh',
        'status': 'COMPLETED',
        'appliedAtUtc': '2026-12-01T00:00:00Z',
        'completedShiftsCount': 6,
        'noShowCount': 1,
      });

      expect(offlineShift.isReviewEligible, isFalse);
      expect(offlineShift.completedShiftsCount, 6);
      expect(offlineShift.noShowCount, 0);
      expect(onlineProject.isReviewEligible, isTrue);
      expect(onlineProject.noShowCount, 1);
    });

    test('ProfileProvider supports statusFilter switching and paginated append without duplicates', () async {
      final requests = <Map<String, dynamic>>[];
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubReviewsAdapter((options) {
        requests.add(Map<String, dynamic>.from(options.queryParameters));
        final page = options.queryParameters['pageNumber'] as int? ?? 1;
        final filter = options.queryParameters['statusFilter']?.toString() ?? 'ALL';
        return {
          'summary': {
            'averageRating': 4.5,
            'totalReviewsCount': 2,
            'completedCountAllTime': 6,
            'noShowCountLast12Months': 0,
            'visibleCount': 2,
            'disputedCount': 0,
            'hiddenCount': 1,
          },
          'pageNumber': page,
          'pageSize': 20,
          'hasMore': page == 1 && filter == 'ALL',
          'items': page == 1
              ? [
                  {
                    'reviewId': 61,
                    'applicationId': 101,
                    'jobId': 10,
                    'jobTitle': 'Job 1',
                    'rating': 5,
                    'isHidden': false,
                    'disputeStatus': 'NONE',
                    'canReport': true,
                  },
                ]
              : [
                  {
                    'reviewId': 61, // duplicate should be ignored
                    'applicationId': 101,
                    'jobId': 10,
                    'jobTitle': 'Job 1',
                    'rating': 5,
                    'isHidden': false,
                    'disputeStatus': 'NONE',
                    'canReport': true,
                  },
                  {
                    'reviewId': 62,
                    'applicationId': 102,
                    'jobId': 11,
                    'jobTitle': 'Job 2',
                    'rating': 4,
                    'isHidden': false,
                    'disputeStatus': 'NONE',
                    'canReport': true,
                  },
                ],
        };
      });

      final provider = ProfileProvider(dio: dio);
      await provider.fetchMyReviews(null, 'ALL', false);
      expect(provider.reviewStatusFilter, 'ALL');
      expect(provider.reviews.length, 1);
      expect(provider.hasMoreReviews, isTrue);

      await provider.fetchMyReviews(null, 'ALL', true);
      expect(provider.reviews.map((r) => r.id).toList(), [61, 62]);
      expect(provider.hasMoreReviews, isFalse);

      await provider.fetchMyReviews(null, 'HIDDEN', false);
      expect(provider.reviewStatusFilter, 'HIDDEN');
      expect(requests.last['statusFilter'], 'HIDDEN');
      expect(requests.last['pageNumber'], 1);
    });
  });
}
