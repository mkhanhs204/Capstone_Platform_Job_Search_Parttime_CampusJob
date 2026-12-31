import 'dart:io' show Platform;
import 'package:flutter/foundation.dart' show kIsWeb, kReleaseMode;

class ApiEndpoints {
  static const String _envBaseUrl = String.fromEnvironment('API_BASE_URL');
  static const String _envWebOrigin = String.fromEnvironment('WEB_BASE_URL');

  // Tự động nhận diện nền tảng:
  // - Ưu tiên --dart-define=API_BASE_URL=... nếu được truyền khi build/run
  // - Bản Release bắt buộc truyền API_BASE_URL và WEB_BASE_URL, tránh gọi nhầm server khác
  // - Bản Debug local: Android Emulator -> http://10.0.2.2:5042/api, còn lại -> http://localhost:5042/api
  static String get defaultBaseUrl {
    if (_envBaseUrl.trim().isNotEmpty) {
      return _envBaseUrl.trim().replaceAll(RegExp(r'/+$'), '');
    }
    if (kReleaseMode) {
      throw StateError(
          'Bản release phải build với --dart-define=API_BASE_URL=https://<domain>/api');
    }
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

  static String resolveWebOrigin(String apiBaseUrl) {
    if (_envWebOrigin.trim().isNotEmpty) {
      return _envWebOrigin.trim().replaceAll(RegExp(r'/+$'), '');
    }
    final apiUri = Uri.tryParse(apiBaseUrl);
    if (apiUri != null && apiUri.scheme == 'https') {
      // Web và API chạy chung một domain (Caddy chuyển /api vào backend).
      return apiUri.origin;
    }
    final host =
        (apiUri != null && apiUri.host.isNotEmpty) ? apiUri.host : 'localhost';
    return 'http://$host:8443';
  }

  // --- Auth ---
  static const String login = '/auth/login';
  static const String logout = '/auth/logout';
  static const String logoutAll = '/auth/logout-all';
  static const String googleChallenge = '/auth/google/challenge';
  static const String googleLogin = '/auth/google/login';
  static const String googleComplete = '/auth/google/complete';
  static const String register = '/auth/register';
  static const String verifyEmail = '/auth/verify-email';
  static const String resendOtp = '/auth/resend-otp';
  static const String me = '/account/profile';
  static const String forgotPassword = '/auth/forgot-password';
  static const String resetPassword = '/auth/reset-password';
  static const String changePassword = '/auth/change-password';
  static const String refreshToken = '/auth/refresh-token';

  // --- Account (Shared: JobSeeker & Recruiter) ---
  static const String accountProfile = '/account/profile';
  static const String uploadAvatar = '/account/avatar';

  // --- Common Lookup ---
  static const String categories = '/categories';
  static const String geocodeAddress = '/locations/geocode';
  static const String reverseGeocode = '/locations/reverse-geocode';

  // --- Jobs (Discovery / Public / Detail) ---
  static const String jobs = '/jobs';
  static const String featuredJobs = '/jobs/featured';
  static const String matchingJobs = '/job-seekers/me/matching-jobs';
  static String jobDetail(int id) => '/jobs/$id';

  // --- Map Job Discovery & Journey Evaluation ---
  static const String jobDiscoverySearch = '/job-discovery/search';
  static const String jobDiscoveryLocationJobs = '/job-discovery/location-jobs';
  static const String jobDiscoveryAreaCounts = '/job-discovery/area-counts';
  static const String jobDiscoveryReferenceAreas = '/job-discovery/reference-areas';
  static const String journeysEvaluate = '/journeys/evaluate';
  static const String journeysRoutePlan = '/journeys/route-plan';
  static const String journeysSecondShift =
      '/journeys/second-shift-suggestions';
  static const String journeysWeeklyCheck = '/journeys/weekly-check';

  // --- Saved Jobs (JobSeeker) ---
  static const String savedJobs = '/job-seekers/me/saved-jobs';
  static String toggleSaveJob(int id) => '/job-seekers/me/saved-jobs/$id';

  // --- Applications & Offers (JobSeeker) ---
  static const String myApplications = '/applications/my-applications';
  static const String applyForShift = '/applications';
  static String applicationDetail(int id) => '/applications/$id';
  static String withdrawApplication(int id) => '/applications/$id/withdraw';
  static String applicationCvAccess(int id) => '/applications/$id/cv/access';
  static const String myOffers = '/offers/my-offers';
  static String offerDetail(int id) => '/offers/$id';
  static String confirmOffer(int id) => '/offers/$id/confirm';
  static String declineOffer(int id) => '/offers/$id/decline';
  static const String shiftPairs = '/job-seekers/me/shift-pairs';
  static String offerPairContext(int id) => '/offers/$id/pair-context';
  static String offerReminder(int id) => '/offers/$id/reminder';

  // --- Schedules & Preferences (JobSeeker) ---
  static const String mySchedule = '/job-seekers/me/schedule';
  static const String updateWeeklySchedule = '/job-seekers/me/schedule/weekly';
  static const String specificBusyDates =
      '/job-seekers/me/schedule/specific-busy-dates';
  static String deleteSpecificBusyDate(int busyDateId) =>
      '/job-seekers/me/schedule/specific-busy-dates/$busyDateId';
  static const String myPreferences = '/job-seekers/me/preferences';

  // --- JobSeeker Profile Workspace ---
  static const String profileWorkspace = '/job-seekers/me/profile';
  static const String profilePreview = '/job-seekers/me/profile/preview';
  static const String profileSelfIntroduction =
      '/job-seekers/me/profile/self-introduction';
  static const String profileAddress = '/job-seekers/me/address';
  static const String profileSkillOptions =
      '/job-seekers/me/profile/skills/options';
  static const String profileSkills = '/job-seekers/me/profile/skills';
  static const String profileCv = '/job-seekers/me/profile/cv';
  static const String profileCvAccess = '/job-seekers/me/profile/cv/access';
  static const String portfolioMediaFiles =
      '/job-seekers/me/profile/portfolio-media/files';
  static const String portfolioMediaLinks =
      '/job-seekers/me/profile/portfolio-media/links';
  static const String portfolioMediaOrder =
      '/job-seekers/me/profile/portfolio-media/order';
  static String deletePortfolioMedia(int mediaId) =>
      '/job-seekers/me/profile/portfolio-media/$mediaId';
  static const String workExperiences =
      '/job-seekers/me/profile/work-experiences';
  static String workExperienceDetail(int id) =>
      '/job-seekers/me/profile/work-experiences/$id';
  static String workExperienceEvidence(int experienceId) =>
      '/job-seekers/me/profile/work-experiences/$experienceId/evidence';
  static String deleteWorkExperienceEvidence(int experienceId, int evidenceId) =>
      '/job-seekers/me/profile/work-experiences/$experienceId/evidence/$evidenceId';
  static String workExperienceEvidenceAccess(int experienceId, int evidenceId) =>
      '/job-seekers/me/profile/work-experiences/$experienceId/evidence/$evidenceId/access';
  static const String skills = '/job-seekers/me/profile/skills/options';

  // --- Recruiter Role APIs ---
  static const String recruiterDashboard = '/dashboards/recruiter';
  static const String recruiterProfile = '/recruiters/me/profile';
  static const String recruiterVerification = '/recruiters/me/verification';
  static String recruiterVerificationDocumentAccess(int documentId) =>
      '/recruiters/me/verification/documents/$documentId/access';
  static const String recruiterQuota = '/recruiters/me/quota';
  static const String recruiterQuotaHistory = '/recruiters/me/quota/history';

  static const String recruiterMyJobs = '/jobs/my-jobs';
  static String recruiterJobManage(int jobId) => '/jobs/$jobId/manage';
  static String recruiterJobUpdate(int jobId) => '/jobs/$jobId';
  static String recruiterJobCover(int jobId) => '/jobs/$jobId/cover-image';
  static String recruiterJobVisibility(int jobId) => '/jobs/$jobId/visibility';
  static String recruiterJobClose(int jobId) => '/jobs/$jobId/close';
  static String recruiterJobDeleteDraft(int jobId) => '/jobs/$jobId';
  static String recruiterJobCriteria(int jobId) => '/jobs/$jobId/criteria';

  static String recruiterJobCandidates(int jobId) => '/jobs/$jobId/candidates';
  static String recruiterCandidateDetail(int jobId, int appId) =>
      '/jobs/$jobId/applications/$appId';
  static String recruiterCandidateReEvaluateAi(int jobId, int appId) =>
      '/jobs/$jobId/applications/$appId/re-evaluate-ai';
  static String recruiterCandidateOffer(int jobId, int appId) =>
      '/jobs/$jobId/applications/$appId/offer';
  static String recruiterCandidateReject(int jobId, int appId) =>
      '/jobs/$jobId/applications/$appId/reject';
  static String recruiterCandidateComplete(int jobId, int appId) =>
      '/jobs/$jobId/applications/$appId/complete';
  static String recruiterCandidateNoShow(int jobId, int appId) =>
      '/jobs/$jobId/applications/$appId/no-show';
  static String recruiterCandidateReview(int jobId, int appId) =>
      '/jobs/$jobId/applications/$appId/review';
  static String recruiterCandidateHistoricalReviews(int jobId, int appId) =>
      '/jobs/$jobId/applications/$appId/candidate-reviews';
  static String recruiterCandidateCvAccess(int jobId, int appId) =>
      '/jobs/$jobId/applications/$appId/cv/access';
  static String recruiterCandidateWorkExperienceEvidenceAccess(
    int jobId,
    int appId,
    int workExperienceId,
    int evidenceId,
  ) =>
      '/jobs/$jobId/applications/$appId/work-experiences/$workExperienceId/evidence/$evidenceId/access';

  // --- Packages & Payments (Recruiter) ---
  static const String packages = '/packages';
  static String packageDetail(int id) => '/packages/$id';
  static const String paymentCheckout = '/payments/create-checkout';
  static String paymentStatus(int orderCode) => '/payments/$orderCode/status';
  static const String paymentHistory = '/payments/history';
  static String paymentCancel(int orderCode) => '/payments/$orderCode/cancel';

  // --- Community (Shared) ---
  static const String communityPosts = '/community/posts';
  static const String myPosts = '/community/posts/mine';
  static const String uploadPostImage = '/community/posts/upload-image';
  static String postDetail(int id) => '/community/posts/$id';
  static String postComments(int id) => '/community/posts/$id/comments';
  static String postCommentDetail(int postId, int commentId) =>
      '/community/posts/$postId/comments/$commentId';
  static String postLike(int id) => '/community/posts/$id/like';
  static String postUnlike(int id) => '/community/posts/$id/unlike';

  // --- Notifications (Shared) ---
  static const String notifications = '/notifications';
  static const String unreadNotificationsCount = '/notifications/unread-count';
  static String markNotificationRead(int id) => '/notifications/$id/mark-read';
  static const String markAllNotificationsRead = '/notifications/mark-all-read';
  static const String notificationDevices = '/notifications/devices';

  static String notificationHubUrl(String apiBaseUrl) {
    final trimmed = apiBaseUrl.trim().replaceAll(RegExp(r'/+$'), '');
    final root = trimmed.endsWith('/api')
        ? trimmed.substring(0, trimmed.length - 4)
        : trimmed;
    return '$root/hubs/notifications';
  }

  // --- Reports & Reviews ---
  static const String reports = '/reports';
  static const String reportEvidenceImages = '/reports/evidence-images';
  static const String myReports = '/reports/mine';
  static const String reviews = '/reviews';
  static const String myReviews = '/job-seekers/me/reviews';
}
