import 'package:flutter_test/flutter_test.dart';
import 'package:campusjob_mobileapp/models/user_model.dart';
import 'package:campusjob_mobileapp/models/job_model.dart';
import 'package:campusjob_mobileapp/models/shift_model.dart';
import 'package:campusjob_mobileapp/models/application_model.dart';
import 'package:campusjob_mobileapp/models/schedule_model.dart';
import 'package:campusjob_mobileapp/models/preference_model.dart';
import 'package:campusjob_mobileapp/models/community_model.dart';
import 'package:campusjob_mobileapp/models/notification_model.dart';

void main() {
  group('1. UserModel Tests', () {
    test('UserAuthDto parses from JSON and detects isJobSeeker', () {
      final json = {
        'id': 'usr-001',
        'username': 'sinhvien_hieu',
        'email': 'hieu@campus.edu.vn',
        'fullName': 'Nguyễn Văn Hiếu',
        'role': 'JOBSEEKER',
        'accountStatus': 'ACTIVE',
        'phoneNumber': '0901234567',
      };

      final user = UserAuthDto.fromJson(json);
      expect(user.id, 'usr-001');
      expect(user.username, 'sinhvien_hieu');
      expect(user.isJobSeeker, isTrue);

      final serialized = user.toJson();
      expect(serialized['email'], 'hieu@campus.edu.vn');
      expect(serialized['role'], 'JOBSEEKER');
    });

    test('JobSeekerProfileDto parses skills and location', () {
      final json = {
        'jobSeekerId': 'usr-001',
        'displayName': 'Hiếu Dev',
        'address': 'KTX Khu B, TP. Thủ Đức',
        'location': {'latitude': 10.87, 'longitude': 106.80},
        'selfIntroduction': 'Sinh viên CNTT nhiệt huyết',
        'profileVisibility': 'PUBLIC',
        'publishedAtUtc': '2026-11-01T08:00:00Z',
        'skills': [
          {'skillId': 1, 'name': 'Giao tiếp', 'proficiencyLevel': 'ADVANCED'},
          {'skillId': 2, 'name': 'Pha chế', 'proficiencyLevel': 'INTERMEDIATE'},
        ],
      };

      final profile = JobSeekerProfileDto.fromJson(json);
      expect(profile.jobSeekerId, 'usr-001');
      expect(profile.publishedAtUtc, isNotNull);
      expect(profile.latitude, 10.87);
      expect(profile.longitude, 106.80);
      expect(profile.skills.length, 2);
      expect(profile.skills.first.name, 'Giao tiếp');
    });
  });

  group('2. JobModel & ShiftModel Tests', () {
    test('JobShiftDetailDto detects vacancy availability', () {
      final availableShift = JobShiftDetailDto.fromJson({
        'id': 10,
        'workDate': '2026-11-20',
        'startTime': '08:00:00',
        'endTime': '12:00:00',
        'vacancies': 5,
        'remainingVacancies': 2,
      });
      expect(availableShift.isAvailable, isTrue);

      final fullShift = JobShiftDetailDto.fromJson({
        'id': 11,
        'workDate': '2026-11-20',
        'startTime': '13:00:00',
        'endTime': '17:00:00',
        'vacancies': 3,
        'remainingVacancies': 0,
      });
      expect(fullShift.isAvailable, isFalse);
    });

    test('JobSummaryDto parses tags, salary, urgent and matchScore', () {
      final json = {
        'id': 101,
        'title': 'Nhân viên phục vụ quán cafe The Coffee House',
        'companyName': 'The Coffee House',
        'categoryId': 1,
        'categoryName': 'F&B - Phục vụ',
        'address': 'Quận 1, TP.HCM',
        'latitude': 10.77,
        'longitude': 106.70,
        'salaryPerHour': 30000,
        'urgent': true,
        'distanceKm': 2.5,
        'availableShiftsCount': 3,
        'matchScore': 0.88,
        'isSaved': false,
      };

      final job = JobSummaryDto.fromJson(json);
      expect(job.id, 101);
      expect(job.urgent, isTrue);
      expect(job.salaryPerHour, 30000);
      expect(job.distanceKm, 2.5);
      expect(job.matchScore, 0.88);
    });

    test('MatchingJobDto parses explanation highlights', () {
      final json = {
        'jobId': 202,
        'title': 'Trợ giảng tiếng Anh part-time',
        'companyName': 'IELTS Center',
        'category': 'Giáo dục / Gia sư',
        'salaryPerHour': 60000,
        'distanceKm': 1.2,
        'matchScore': 0.95,
        'explanation': {
          'highlights': [
            'Lịch làm việc trùng khớp 100% với lịch rảnh của bạn',
            'Cách bạn chỉ 1.2 km',
          ],
        },
      };

      final matching = MatchingJobDto.fromJson(json);
      expect(matching.jobId, 202);
      expect(matching.matchScore, 0.95);
      expect(matching.highlights.length, 2);
      expect(matching.highlights.first.contains('100%'), isTrue);
    });
  });

  group('3. ApplicationModel Tests', () {
    test('ApplicationSummaryDto status helper methods work as expected', () {
      final offeredApp = ApplicationSummaryDto.fromJson({
        'id': 1,
        'jobId': 10,
        'jobTimeSlotId': 100,
        'jobTitle': 'Thu ngân Circle K',
        'companyName': 'Circle K',
        'workDate': '2026-11-22',
        'startTime': '18:00:00',
        'endTime': '22:00:00',
        'salary': 28000,
        'status': 'OFFERED',
        'appliedAtUtc': '2026-11-10T09:00:00Z',
      });
      expect(offeredApp.isOffered, isTrue);
      expect(offeredApp.isConfirmed, isFalse);
      expect(offeredApp.isPending, isFalse);

      final confirmedApp = ApplicationSummaryDto.fromJson({
        'id': 2,
        'jobId': 11,
        'jobTimeSlotId': 101,
        'jobTitle': 'Phục vụ bàn',
        'companyName': 'Highlands Coffee',
        'workDate': '2026-11-23',
        'startTime': '07:00:00',
        'endTime': '12:00:00',
        'status': 'CONFIRMED',
        'appliedAtUtc': '2026-11-10T09:00:00Z',
      });
      expect(confirmedApp.isConfirmed, isTrue);
    });
  });

  group('4. Schedule & Preferences Model Tests', () {
    test('JobSeekerScheduleOverviewDto parses available slots and weekly schedule', () {
      final json = {
        'jobSeekerId': 'usr-001',
        'availableGridSlots': [
          {'timeSlotId': 1, 'startTime': '07:00:00', 'endTime': '08:00:00'},
          {'timeSlotId': 2, 'startTime': '08:00:00', 'endTime': '09:00:00'},
        ],
        'weeklySchedule': [
          {
            'dayOfWeek': 'MONDAY',
            'busySlots': [
              {'timeSlotId': 1, 'startTime': '07:00:00', 'endTime': '08:00:00'},
            ],
          },
        ],
        'specificBusyDates': [
          {
            'id': 99,
            'busyDate': '2026-11-25',
            'startTime': '08:00:00',
            'endTime': '11:00:00',
            'note': 'Thi cuối kỳ',
          },
        ],
      };

      final schedule = JobSeekerScheduleOverviewDto.fromJson(json);
      expect(schedule.availableGridSlots.length, 2);
      expect(schedule.weeklySchedule.first.dayOfWeek, 'MONDAY');
      expect(schedule.weeklySchedule.first.busySlots.length, 1);
      expect(schedule.specificBusyDates.first.note, 'Thi cuối kỳ');
    });

    test('JobSeekerPreferencesDto parses matching weights', () {
      final json = {
        'jobSeekerId': 'usr-001',
        'expectedSalaryMin': 25000,
        'maxDistanceKm': 8.5,
        'weightDistance': 0.40,
        'weightSalary': 0.35,
        'weightCategory': 0.25,
        'preferredCategories': [
          {'categoryId': 1, 'categoryName': 'F&B'},
        ],
        'availableCategories': [
          {'categoryId': 1, 'name': 'F&B', 'description': 'Ăn uống'},
          {'categoryId': 2, 'name': 'Bán lẻ', 'description': 'Cửa hàng tiện lợi'},
        ],
      };

      final prefs = JobSeekerPreferencesDto.fromJson(json);
      expect(prefs.maxDistanceKm, 8.5);
      expect(prefs.weightDistance, 0.40);
      expect(prefs.preferredCategories.length, 1);
      expect(prefs.availableCategories.length, 2);
    });
  });

  group('5. Community & Notification Model Tests', () {
    test('CommunityPost parses likes, comments and user interaction', () {
      final post = CommunityPost.fromJson({
        'id': 10,
        'authorId': 'sv-123',
        'authorName': 'Trần Thị B',
        'title': 'Kinh nghiệm phỏng vấn Circle K',
        'content': 'Môi trường làm việc thân thiện, quản lý hỗ trợ sinh viên đổi ca...',
        'likesCount': 15,
        'commentsCount': 4,
        'isLiked': true,
        'createdAtUtc': '2026-11-09T10:00:00Z',
      });

      expect(post.id, 10);
      expect(post.likesCount, 15);
      expect(post.commentsCount, 4);
      expect(post.isLiked, isTrue);
    });

    test('NotificationDto parses read status', () {
      final notif = NotificationDto.fromJson({
        'id': 88,
        'title': 'Lời mời làm việc mới',
        'content': 'Nhà tuyển dụng The Coffee House vừa gửi cho bạn một lời mời làm việc.',
        'type': 'OFFER',
        'isRead': false,
        'createdAtUtc': '2026-11-10T08:00:00Z',
      });

      expect(notif.id, 88);
      expect(notif.isRead, isFalse);
      expect(notif.type, 'OFFER');
    });
  });
}
