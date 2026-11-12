import 'dart:io' show Platform;
import 'package:flutter/foundation.dart' show kIsWeb;

class ApiEndpoints {
  // Tự động nhận diện nền tảng với Port 5042 của Backend ASP.NET Core:
  // - Android Emulator: http://10.0.2.2:5042/api
  // - Windows Desktop / Web / Linux / macOS: http://localhost:5042/api
  static String get defaultBaseUrl {
    if (kIsWeb) return 'http://localhost:5042/api';
    try {
      if (Platform.isAndroid) {
        return 'http://10.0.2.2:5042/api';
      }
      return 'http://localhost:5042/api';
    } catch (_) {
      return 'http://localhost:5042/api';
    }
  }

  // Auth
  static const String login = '/auth/login';
  static const String register = '/auth/register';
  static const String me = '/auth/me';
  static const String forgotPassword = '/auth/forgot-password';
  static const String verifyOtp = '/auth/verify-otp';
  static const String resetPassword = '/auth/reset-password';
  static const String changePassword = '/auth/change-password';
  static const String refreshToken = '/auth/refresh-token';

  // Jobs
  static const String jobs = '/jobs';
  static const String featuredJobs = '/jobs/featured';
  static const String matchingJobs = '/job-seekers/me/matching-jobs';
  static String jobDetail(int id) => '/jobs/$id';

  // Saved Jobs
  static const String savedJobs = '/job-seekers/me/saved-jobs';
  static String toggleSaveJob(int id) => '/job-seekers/me/saved-jobs/$id';

  // Applications
  static const String myApplications = '/applications/my-applications';
  static const String applyForShift = '/applications';
  static String applicationDetail(int id) => '/applications/$id';
  static String confirmOffer(int id) => '/offers/$id/confirm';
  static String declineOffer(int id) => '/offers/$id/decline';
  static String qrCheckIn(int id) => '/applications/$id/check-in';

  // Schedules & Preferences
  static const String mySchedule = '/job-seekers/me/schedule';
  static const String updateWeeklySchedule = '/job-seekers/me/schedule/weekly';
  static const String specificBusyDates = '/job-seekers/me/schedule/specific-dates';
  static const String myPreferences = '/job-seekers/me/preferences';

  // Profile & eKYC
  static const String profileWorkspace = '/job-seekers/me/profile';
  static const String uploadAvatar = '/job-seekers/me/avatar';
  static const String ekycUpload = '/job-seekers/me/ekyc';
  static const String skills = '/skills';

  // Community
  static const String communityPosts = '/community/posts';
  static const String myPosts = '/community/posts/mine';
  static String postDetail(int id) => '/community/posts/$id';
  static String postComments(int id) => '/community/posts/$id/comments';
  static String postLike(int id) => '/community/posts/$id/like';
  static String postUnlike(int id) => '/community/posts/$id/unlike';

  // Notifications
  static const String notifications = '/notifications';
  static String markNotificationRead(int id) => '/notifications/$id/read';
  static const String markAllNotificationsRead = '/notifications/read-all';
}
