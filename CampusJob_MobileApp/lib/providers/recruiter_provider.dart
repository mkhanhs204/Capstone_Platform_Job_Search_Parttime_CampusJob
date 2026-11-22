import 'dart:io';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/preference_model.dart';
import '../models/recruiter_model.dart';
import '../models/user_model.dart';

class RecruiterProvider extends ChangeNotifier {
  RecruiterProvider({Dio? dio}) : _dioOverride = dio;

  final Dio? _dioOverride;
  Dio get _dio => _dioOverride ?? ApiClient().dio;

  RecruiterDashboardDto? _dashboard;
  RecruiterProfileDto? _profile;
  RecruiterVerificationSummaryDto? _verificationSummary;
  RecruiterQuotaDto? _quota;
  List<CategoryOptionDto> _categories = [];
  List<RecruiterJobSummaryDto> _myJobs = [];
  RecruiterJobDetailDto? _selectedJobDetail;
  List<RecruiterCandidateItemDto> _candidates = [];
  RecruiterCandidateDetailDto? _selectedCandidate;
  List<PackageDto> _packages = [];
  List<TransactionHistoryItemDto> _transactions = [];

  bool _isLoadingDashboard = false;
  bool _isLoadingJobs = false;
  bool _isLoadingJobDetail = false;
  bool _isLoadingCandidates = false;
  bool _isLoadingCandidateDetail = false;
  bool _isLoadingProfile = false;
  bool _isLoadingPackages = false;
  bool _isSubmitting = false;
  String? _errorMessage;

  RecruiterDashboardDto? get dashboard => _dashboard;
  RecruiterProfileDto? get profile => _profile;
  RecruiterVerificationSummaryDto? get verificationSummary =>
      _verificationSummary;
  RecruiterQuotaDto? get quota => _quota ?? _dashboard?.quota;
  List<CategoryOptionDto> get categories => _categories;
  List<RecruiterJobSummaryDto> get myJobs => _myJobs;
  RecruiterJobDetailDto? get selectedJobDetail => _selectedJobDetail;
  List<RecruiterCandidateItemDto> get candidates => _candidates;
  RecruiterCandidateDetailDto? get selectedCandidate => _selectedCandidate;
  List<PackageDto> get packages => _packages;
  List<TransactionHistoryItemDto> get transactions => _transactions;

  bool get isLoadingDashboard => _isLoadingDashboard;
  bool get isLoadingJobs => _isLoadingJobs;
  bool get isLoadingJobDetail => _isLoadingJobDetail;
  bool get isLoadingCandidates => _isLoadingCandidates;
  bool get isLoadingCandidateDetail => _isLoadingCandidateDetail;
  bool get isLoadingProfile => _isLoadingProfile;
  bool get isLoadingPackages => _isLoadingPackages;
  String? _jobsError;
  String? _jobDetailError;
  String? _candidatesError;
  String? _candidateDetailError;
  String? _dashboardError;
  String? _verificationError;

  bool get isSubmitting => _isSubmitting;
  String? get errorMessage => _errorMessage;
  String? get jobsError => _jobsError;
  String? get jobDetailError => _jobDetailError;
  String? get candidatesError => _candidatesError;
  String? get candidateDetailError => _candidateDetailError;
  String? get dashboardError => _dashboardError;
  String? get verificationError => _verificationError;

  void clearState() {
    _jobsError = null;
    _jobDetailError = null;
    _candidatesError = null;
    _candidateDetailError = null;
    _dashboardError = null;
    _verificationError = null;
    _dashboard = null;
    _profile = null;
    _verificationSummary = null;
    _quota = null;
    _myJobs = [];
    _selectedJobDetail = null;
    _candidates = [];
    _selectedCandidate = null;
    _transactions = [];
    _errorMessage = null;
    notifyListeners();
  }

  /// Tổng quan dashboard nhà tuyển dụng (/api/dashboards/recruiter)
  Future<void> fetchDashboard({String range = '7d'}) async {
    _isLoadingDashboard = true;
    _dashboardError = null;
    _errorMessage = null;
    notifyListeners();

    try {
      final res = await _dio.get(
        ApiEndpoints.recruiterDashboard,
        queryParameters: {'range': range},
      );
      if (res.statusCode == 200 && res.data is Map<String, dynamic>) {
        _dashboard =
            RecruiterDashboardDto.fromJson(res.data as Map<String, dynamic>);
        _quota = _dashboard?.quota;
      }
    } catch (e) {
      _dashboardError = ApiClient.extractErrorMessage(e);
      _errorMessage = _dashboardError;
    } finally {
      _isLoadingDashboard = false;
      notifyListeners();
    }
  }

  /// Danh sách ngành nghề (/api/categories)
  Future<void> fetchCategories() async {
    try {
      final res = await _dio.get(ApiEndpoints.categories);
      if (res.statusCode == 200 && res.data is List<dynamic>) {
        _categories = (res.data as List<dynamic>)
            .map((e) => CategoryOptionDto.fromJson(e as Map<String, dynamic>))
            .toList();
        notifyListeners();
      }
    } catch (_) {}
  }

  String? _lastJobsKeyword;
  String? _lastJobsStatus;
  bool? _lastJobsIsHidden;

  /// Lấy danh sách tin tuyển dụng của nhà tuyển dụng (/api/jobs/my-jobs)
  Future<void> fetchMyJobs({
    String? keyword,
    String? status,
    bool? isHidden,
    bool preserveLastFilter = false,
  }) async {
    final effectiveKeyword = preserveLastFilter ? _lastJobsKeyword : keyword;
    final effectiveStatus = preserveLastFilter ? _lastJobsStatus : status;
    final effectiveIsHidden = preserveLastFilter ? _lastJobsIsHidden : isHidden;

    if (!preserveLastFilter) {
      _lastJobsKeyword = keyword;
      _lastJobsStatus = status;
      _lastJobsIsHidden = isHidden;
    }

    _isLoadingJobs = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final params = <String, dynamic>{
        'pageNumber': 1,
        'pageSize': 50,
      };
      if (effectiveKeyword != null && effectiveKeyword.trim().isNotEmpty) {
        params['keyword'] = effectiveKeyword.trim();
      }
      if (effectiveStatus != null &&
          effectiveStatus.isNotEmpty &&
          effectiveStatus != 'ALL') {
        params['status'] = effectiveStatus;
      }
      if (effectiveIsHidden != null) {
        params['isHidden'] = effectiveIsHidden;
      }

      final res =
          await _dio.get(ApiEndpoints.recruiterMyJobs, queryParameters: params);
      if (res.statusCode == 200 && res.data != null) {
        final items = (res.data['items'] ?? res.data) as List<dynamic>;
        _myJobs = items
            .map((e) =>
                RecruiterJobSummaryDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
      _myJobs = [];
    } finally {
      _isLoadingJobs = false;
      notifyListeners();
    }
  }

  /// Lấy chi tiết tin tuyển dụng để quản lý (/api/jobs/{id}/manage)
  Future<RecruiterJobDetailDto?> fetchJobManageDetail(int jobId) async {
    _isLoadingJobDetail = true;
    _jobDetailError = null;
    _errorMessage = null;
    notifyListeners();
    try {
      final res = await _dio.get(ApiEndpoints.recruiterJobManage(jobId));
      if (res.statusCode == 200 && res.data is Map<String, dynamic>) {
        _selectedJobDetail =
            RecruiterJobDetailDto.fromJson(res.data as Map<String, dynamic>);
        _isLoadingJobDetail = false;
        notifyListeners();
        return _selectedJobDetail;
      }
      _jobDetailError = 'Không thể tải thông tin chi tiết tin tuyển dụng.';
    } catch (e) {
      final msg = ApiClient.extractErrorMessage(e);
      _errorMessage = msg;
      _jobDetailError = msg;
    }
    _isLoadingJobDetail = false;
    notifyListeners();
    return null;
  }

  Future<Map<String, dynamic>> _buildJobPayload({
    required int categoryId,
    required String title,
    required String description,
    String? requirements,
    required bool urgent,
    required String address,
    double? latitude,
    double? longitude,
    required num salary,
    required String salaryType,
    required int jobType,
    required int vacancies,
    DateTime? deadline,
    DateTime? expiredAtUtc,
    required bool isRemote,
    required bool publishNow,
    required List<Map<String, dynamic>> shifts,
    required List<Map<String, dynamic>> recurringShifts,
    required List<Map<String, dynamic>> candidateCriteria,
  }) async {
    double? resolvedLat = latitude;
    double? resolvedLng = longitude;
    if (!isRemote &&
        (resolvedLat == null || resolvedLng == null) &&
        address.trim().isNotEmpty) {
      try {
        final geo = await _dio.post(
          ApiEndpoints.geocodeAddress,
          data: {'address': address.trim()},
        );
        if (geo.statusCode == 200 && geo.data is Map<String, dynamic>) {
          resolvedLat = (geo.data['latitude'] as num?)?.toDouble();
          resolvedLng = (geo.data['longitude'] as num?)?.toDouble();
        }
      } catch (_) {}
    }

    return <String, dynamic>{
      'categoryId': categoryId,
      'title': title.trim(),
      'description': description.trim(),
      'requirements':
          requirements?.trim().isEmpty == true ? null : requirements?.trim(),
      'urgent': urgent,
      'address': address.trim(),
      'latitude': ?resolvedLat,
      'longitude': ?resolvedLng,
      'salary': salary,
      'salaryType': salaryType,
      'jobType': jobType,
      'vacancies': vacancies,
      'deadline': deadline?.toUtc().toIso8601String(),
      'expiredAtUtc': expiredAtUtc?.toUtc().toIso8601String(),
      'isRemote': isRemote,
      'publishNow': publishNow,
      'shifts': shifts,
      'recurringShifts': recurringShifts,
      'candidateCriteria': candidateCriteria,
    };
  }

  /// Tạo tin tuyển dụng mới (POST /api/jobs)
  Future<bool> createJobPosting({
    required int categoryId,
    required String title,
    required String description,
    String? requirements,
    required bool urgent,
    required String address,
    double? latitude,
    double? longitude,
    required num salary,
    String salaryType = 'HOURLY',
    int jobType = 1,
    int vacancies = 1,
    DateTime? deadline,
    DateTime? expiredAtUtc,
    bool isRemote = false,
    bool publishNow = true,
    List<Map<String, dynamic>> shifts = const [],
    List<Map<String, dynamic>> recurringShifts = const [],
    List<Map<String, dynamic>> candidateCriteria = const [],
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final payload = await _buildJobPayload(
        categoryId: categoryId,
        title: title,
        description: description,
        requirements: requirements,
        urgent: urgent,
        address: address,
        latitude: latitude,
        longitude: longitude,
        salary: salary,
        salaryType: salaryType,
        jobType: jobType,
        vacancies: vacancies,
        deadline: deadline,
        expiredAtUtc: expiredAtUtc,
        isRemote: isRemote,
        publishNow: publishNow,
        shifts: shifts,
        recurringShifts: recurringShifts,
        candidateCriteria: candidateCriteria,
      );

      final res = await _dio.post(ApiEndpoints.jobs, data: payload);
      if (res.statusCode == 200 || res.statusCode == 201) {
        await fetchMyJobs(preserveLastFilter: true);
        await fetchDashboard();
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Cập nhật tin tuyển dụng (PUT /api/jobs/{id} - UC-54, hỗ trợ sửa lại khi CHANGES_REQUESTED)
  Future<bool> updateJobPosting({
    required int jobId,
    required int categoryId,
    required String title,
    required String description,
    String? requirements,
    required bool urgent,
    required String address,
    double? latitude,
    double? longitude,
    required num salary,
    String salaryType = 'HOURLY',
    required int jobType,
    int vacancies = 1,
    DateTime? deadline,
    DateTime? expiredAtUtc,
    bool isRemote = false,
    bool publishNow = true,
    List<Map<String, dynamic>> shifts = const [],
    List<Map<String, dynamic>> recurringShifts = const [],
    List<Map<String, dynamic>> candidateCriteria = const [],
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final payload = await _buildJobPayload(
        categoryId: categoryId,
        title: title,
        description: description,
        requirements: requirements,
        urgent: urgent,
        address: address,
        latitude: latitude,
        longitude: longitude,
        salary: salary,
        salaryType: salaryType,
        jobType: jobType,
        vacancies: vacancies,
        deadline: deadline,
        expiredAtUtc: expiredAtUtc,
        isRemote: isRemote,
        publishNow: publishNow,
        shifts: shifts,
        recurringShifts: recurringShifts,
        candidateCriteria: candidateCriteria,
      );

      final res = await _dio.put(
        ApiEndpoints.recruiterJobUpdate(jobId),
        data: payload,
      );
      if (res.statusCode == 200) {
        if (res.data is Map<String, dynamic>) {
          _selectedJobDetail =
              RecruiterJobDetailDto.fromJson(res.data as Map<String, dynamic>);
        }
        await fetchMyJobs(preserveLastFilter: true);
        await fetchDashboard();
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Ẩn / Hiện tin tuyển dụng (PATCH /api/jobs/{id}/visibility)
  Future<bool> toggleJobVisibility(int jobId, bool isHidden) async {
    if (_isSubmitting) return false;
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final res = await _dio.patch(
        ApiEndpoints.recruiterJobVisibility(jobId),
        data: {'isHidden': isHidden},
      );
      if (res.statusCode == 200) {
        await fetchMyJobs(preserveLastFilter: true);
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }
    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Đóng tin tuyển dụng (POST /api/jobs/{id}/close)
  Future<bool> closeJobPosting(int jobId) async {
    if (_isSubmitting) return false;
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final res = await _dio.post(ApiEndpoints.recruiterJobClose(jobId));
      if (res.statusCode == 200) {
        await fetchMyJobs(preserveLastFilter: true);
        await fetchDashboard();
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }
    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Lấy danh sách ứng viên cho 1 tin tuyển dụng (hoặc tất cả tin đang mở nếu jobId == null),
  /// hỗ trợ lọc nâng cao theo Tiêu chí AI (AND / OR, tiêu chí bắt buộc *).
  Future<void> fetchCandidates({
    int? jobId,
    int? shiftId,
    int? recurringShiftId,
    String? status,
    String? keyword,
    String? aiScreeningStatus,
    List<int> matchedCriterionIds = const [],
    String matchMode = 'AND',
    bool onlyRequiredCriteriaMatched = false,
    int pageNumber = 1,
  }) async {
    _isLoadingCandidates = true;
    _candidatesError = null;
    _errorMessage = null;
    notifyListeners();

    Map<String, dynamic> buildCandidateParams(int pageSize) {
      final params = <String, dynamic>{
        'pageNumber': pageNumber,
        'pageSize': pageSize,
      };
      if (shiftId != null) {
        params['jobTimeSlotId'] = shiftId;
      }
      if (recurringShiftId != null) {
        params['jobRecurringShiftId'] = recurringShiftId;
      }
      if (status != null && status.isNotEmpty && status != 'ALL') {
        const statusToApiEnum = <String, String>{
          'PENDING': 'Pending',
          'OFFERED': 'Offered',
          'CONFIRMED': 'Confirmed',
          'COMPLETED': 'Completed',
          'NO_SHOW': 'NoShow',
          'REJECTED': 'Rejected',
          'DECLINED': 'Declined',
          'OFFER_EXPIRED': 'OfferExpired',
          'WITHDRAWN': 'Withdrawn',
          'CANCELLED_CONFLICT': 'CancelledConflict',
        };
        params['status'] = statusToApiEnum[status.toUpperCase()] ?? status;
      }
      if (keyword != null && keyword.trim().isNotEmpty) {
        params['keyword'] = keyword.trim();
      }
      if (aiScreeningStatus != null &&
          aiScreeningStatus.isNotEmpty &&
          aiScreeningStatus != 'ALL') {
        params['aiScreeningStatus'] = aiScreeningStatus;
      }
      if (matchedCriterionIds.isNotEmpty) {
        params['matchedCriterionIds'] = matchedCriterionIds;
        params['matchMode'] = matchMode;
      }
      if (onlyRequiredCriteriaMatched) {
        params['onlyRequiredCriteriaMatched'] = true;
      }
      return params;
    }

    try {
      if (jobId != null) {
        final res = await _dio.get(
          ApiEndpoints.recruiterJobCandidates(jobId),
          queryParameters: buildCandidateParams(50),
          options: Options(listFormat: ListFormat.multi),
        );
        final items = (res.data['items'] ?? res.data) as List<dynamic>;
        final jobTitle = _myJobs
                .where((j) => j.id == jobId)
                .map((j) => j.title)
                .firstOrNull ??
            (_selectedJobDetail?.id == jobId ? _selectedJobDetail?.title : null) ??
            '';
        _candidates = items
            .map((e) => RecruiterCandidateItemDto.fromJson(
                e as Map<String, dynamic>,
                fallbackJobTitle: jobTitle))
            .toList();
      } else {
        if (_myJobs.isEmpty || _myJobs.every((j) => j.totalApplications == 0)) {
          await fetchMyJobs();
        }
        final activeJobs = _myJobs
            .where((j) => j.status != 'DRAFT' && j.totalApplications > 0)
            .toList();
        final aggregated = <RecruiterCandidateItemDto>[];
        for (final job in activeJobs) {
          try {
            final res = await _dio.get(
              ApiEndpoints.recruiterJobCandidates(job.id),
              queryParameters: buildCandidateParams(50),
              options: Options(listFormat: ListFormat.multi),
            );
            final items = (res.data['items'] ?? res.data) as List<dynamic>;
            aggregated.addAll(items.map((e) =>
                RecruiterCandidateItemDto.fromJson(e as Map<String, dynamic>,
                    fallbackJobTitle: job.title)));
          } catch (_) {}
        }
        _candidates = aggregated;
      }
    } catch (e) {
      final msg = ApiClient.extractErrorMessage(e);
      _errorMessage = msg;
      _candidatesError = msg;
      _candidates = [];
    } finally {
      _isLoadingCandidates = false;
      notifyListeners();
    }
  }

  /// Lấy danh sách các ca/đơn khác của cùng một ứng viên trong cùng tin tuyển dụng
  Future<List<RecruiterCandidateItemDto>> fetchSiblingApplicationsForCandidate(
    int jobId,
    String jobSeekerId,
  ) async {
    try {
      final res = await _dio.get(
        ApiEndpoints.recruiterJobCandidates(jobId),
        queryParameters: {'pageNumber': 1, 'pageSize': 50},
      );
      final items = (res.data['items'] ?? res.data) as List<dynamic>;
      return items
          .map((e) =>
              RecruiterCandidateItemDto.fromJson(e as Map<String, dynamic>))
          .where((item) =>
              item.jobSeekerId.toLowerCase() == jobSeekerId.toLowerCase())
          .toList();
    } catch (_) {
      return const [];
    }
  }

  /// Lấy chi tiết hồ sơ ứng viên của một đơn ứng tuyển
  Future<void> fetchCandidateDetail(int jobId, int applicationId) async {
    _isLoadingCandidateDetail = true;
    _candidateDetailError = null;
    _selectedCandidate = null;
    _errorMessage = null;
    notifyListeners();

    try {
      final res =
          await _dio.get(ApiEndpoints.recruiterCandidateDetail(jobId, applicationId));
      if (res.statusCode == 200 && res.data is Map<String, dynamic>) {
        _selectedCandidate = RecruiterCandidateDetailDto.fromJson(
            res.data as Map<String, dynamic>);
      } else {
        _candidateDetailError = 'Không thể tải chi tiết hồ sơ ứng viên.';
      }
    } catch (e) {
      final msg = ApiClient.extractErrorMessage(e);
      _errorMessage = msg;
      _candidateDetailError = msg;
    }
    _isLoadingCandidateDetail = false;
    notifyListeners();
  }

  /// Gửi Offer tuyển dụng cho ứng viên
  Future<bool> sendCandidateOffer(int jobId, int applicationId) async {
    return _performCandidateAction(
      jobId: jobId,
      applicationId: applicationId,
      request: () =>
          _dio.post(ApiEndpoints.recruiterCandidateOffer(jobId, applicationId)),
    );
  }

  /// Từ chối ứng viên
  Future<bool> rejectCandidate(
      int jobId, int applicationId, String? reason) async {
    return _performCandidateAction(
      jobId: jobId,
      applicationId: applicationId,
      request: () => _dio.post(
        ApiEndpoints.recruiterCandidateReject(jobId, applicationId),
        data: {'reason': reason?.trim().isEmpty == true ? null : reason?.trim()},
      ),
    );
  }

  /// Xác nhận ứng viên hoàn thành công việc
  Future<bool> confirmCandidateCompletion(int jobId, int applicationId) async {
    return _performCandidateAction(
      jobId: jobId,
      applicationId: applicationId,
      request: () => _dio
          .post(ApiEndpoints.recruiterCandidateComplete(jobId, applicationId)),
    );
  }

  /// Báo cáo ứng viên không đến (No-Show)
  Future<bool> reportCandidateNoShow(
      int jobId, int applicationId, String reason) async {
    return _performCandidateAction(
      jobId: jobId,
      applicationId: applicationId,
      request: () => _dio.post(
        ApiEndpoints.recruiterCandidateNoShow(jobId, applicationId),
        data: {'reason': reason.trim()},
      ),
    );
  }

  /// Đánh giá ứng viên sau khi hoàn thành
  Future<bool> submitCandidateReview({
    required int jobId,
    required int applicationId,
    required int rating,
    String? comment,
  }) async {
    return _performCandidateAction(
      jobId: jobId,
      applicationId: applicationId,
      request: () => _dio.post(
        ApiEndpoints.recruiterCandidateReview(jobId, applicationId),
        data: {
          'rating': rating,
          'comment': comment?.trim().isEmpty == true ? null : comment?.trim(),
        },
      ),
    );
  }

  /// Yêu cầu AI chấm lại mức độ phù hợp của ứng viên
  Future<bool> reEvaluateCandidateAi(int jobId, int applicationId) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();
    try {
      final res = await _dio.post(
        ApiEndpoints.recruiterCandidateReEvaluateAi(jobId, applicationId),
      );
      if (res.statusCode == 200 && res.data is Map<String, dynamic>) {
        _selectedCandidate = RecruiterCandidateDetailDto.fromJson(
            res.data as Map<String, dynamic>);
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }
    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  Future<bool> _performCandidateAction({
    required int jobId,
    required int applicationId,
    required Future<Response<dynamic>> Function() request,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final res = await request();
      if (res.statusCode == 200 || res.statusCode == 201) {
        await fetchCandidateDetail(jobId, applicationId);
        await fetchDashboard();
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Hồ sơ doanh nghiệp NTD (/api/recruiters/me/profile & /me/quota)
  Future<void> fetchRecruiterProfile() async {
    _isLoadingProfile = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final results = await Future.wait([
        _dio.get(ApiEndpoints.recruiterProfile),
        _dio.get(ApiEndpoints.recruiterQuota),
      ]);
      if (results[0].statusCode == 200 &&
          results[0].data is Map<String, dynamic>) {
        _profile = RecruiterProfileDto.fromJson(
            results[0].data as Map<String, dynamic>);
      }
      if (results[1].statusCode == 200 &&
          results[1].data is Map<String, dynamic>) {
        _quota = RecruiterQuotaDto.fromJson(
            results[1].data as Map<String, dynamic>);
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoadingProfile = false;
      notifyListeners();
    }
  }

  Future<void> fetchMyVerification() async {
    _verificationError = null;
    try {
      final res = await _dio.get(ApiEndpoints.recruiterVerification);
      if (res.statusCode == 200 && res.data is Map<String, dynamic>) {
        _verificationSummary = RecruiterVerificationSummaryDto.fromJson(
            res.data as Map<String, dynamic>);
        notifyListeners();
      }
    } catch (e) {
      _verificationError = ApiClient.extractErrorMessage(e);
      notifyListeners();
    }
  }

  /// Cập nhật hồ sơ doanh nghiệp (PUT /api/recruiters/me/profile)
  Future<bool> updateRecruiterProfile({
    required String companyName,
    String? companyAddress,
    String? description,
    String? websiteUrl,
    String? employerType,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final res = await _dio.put(
        ApiEndpoints.recruiterProfile,
        data: {
          'companyName': companyName.trim(),
          'companyAddress': companyAddress?.trim().isEmpty == true
              ? null
              : companyAddress?.trim(),
          'description':
              description?.trim().isEmpty == true ? null : description?.trim(),
          'websiteUrl':
              websiteUrl?.trim().isEmpty == true ? null : websiteUrl?.trim(),
          'logoUrl': _profile?.logoUrl,
          if (employerType != null && employerType.trim().isNotEmpty)
            'employerType': employerType.trim(),
        },
      );
      if (res.statusCode == 200 && res.data is Map<String, dynamic>) {
        _profile =
            RecruiterProfileDto.fromJson(res.data as Map<String, dynamic>);
        await fetchMyVerification();
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Gửi hồ sơ xác minh Nhà tuyển dụng (POST /api/recruiters/me/verification)
  Future<bool> submitRecruiterVerification({
    required String employerType,
    required bool agreePrivacyPolicy,
    required String contactPersonName,
    required String contactPersonRole,
    required String contactPhone,
    required String contactEmail,
    required String workplaceAddress,
    String? relationToJob,
    String? recruitmentPurpose,
    String? socialProfileUrl,
    String? backupContactPhone,
    String? declaredCitizenId,
    String? storeName,
    String? ownerOrManagerName,
    String? householdTaxCode,
    String? storefrontPublicUrl,
    String? legalCompanyName,
    String? brandName,
    String? enterpriseTaxCode,
    String? registeredHeadquartersAddress,
    String? branchAddress,
    String? legalRepresentativeName,
    String? companyWebsiteUrl,
    List<MapEntry<File, String>> documents = const [],
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final formMap = <String, dynamic>{
        'EmployerType': employerType,
        'AgreePrivacyPolicy': agreePrivacyPolicy.toString(),
        'ContactPersonName': contactPersonName.trim(),
        'ContactPersonRole': contactPersonRole.trim(),
        'ContactPhone': contactPhone.trim(),
        'ContactEmail': contactEmail.trim(),
        'WorkplaceAddress': workplaceAddress.trim(),
      };

      void addOpt(String k, String? v) {
        if (v != null && v.trim().isNotEmpty) formMap[k] = v.trim();
      }

      addOpt('RelationToJob', relationToJob);
      addOpt('RecruitmentPurpose', recruitmentPurpose);
      addOpt('SocialProfileUrl', socialProfileUrl);
      addOpt('BackupContactPhone', backupContactPhone);
      addOpt('DeclaredCitizenId', declaredCitizenId);
      addOpt('StoreName', storeName);
      addOpt('OwnerOrManagerName', ownerOrManagerName);
      addOpt('HouseholdTaxCode', householdTaxCode);
      addOpt('StorefrontPublicUrl', storefrontPublicUrl);
      addOpt('LegalCompanyName', legalCompanyName);
      addOpt('BrandName', brandName);
      addOpt('EnterpriseTaxCode', enterpriseTaxCode);
      addOpt('RegisteredHeadquartersAddress', registeredHeadquartersAddress);
      addOpt('BranchAddress', branchAddress);
      addOpt('LegalRepresentativeName', legalRepresentativeName);
      addOpt('CompanyWebsiteUrl', companyWebsiteUrl);

      final formData = FormData.fromMap(formMap);
      for (final doc in documents) {
        formData.files.add(MapEntry(
          'Documents',
          await MultipartFile.fromFile(
            doc.key.path,
            filename: doc.key.path.split(Platform.pathSeparator).last,
          ),
        ));
        formData.fields.add(MapEntry('DocumentTypes', doc.value));
      }

      final res = await _dio.post(
        ApiEndpoints.recruiterVerification,
        data: formData,
        options: Options(
          sendTimeout: const Duration(seconds: 60),
          receiveTimeout: const Duration(seconds: 60),
        ),
      );
      if (res.statusCode == 200 || res.statusCode == 201) {
        await Future.wait([fetchRecruiterProfile(), fetchMyVerification()]);
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Lấy URL ký tạm thời để xem lại tệp minh chứng xác minh đã nộp
  Future<String?> getVerificationDocumentAccessUrl(
    int documentId, {
    bool download = false,
  }) async {
    _errorMessage = null;
    try {
      final res = await _dio.get(
        ApiEndpoints.recruiterVerificationDocumentAccess(documentId),
        queryParameters: {'download': download},
      );
      if (res.statusCode == 200 && res.data is Map<String, dynamic>) {
        final url = (res.data['url'] ?? '').toString().trim();
        if (url.isNotEmpty) return url;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
      notifyListeners();
    }
    return null;
  }

  /// Danh sách gói đăng tin & lịch sử giao dịch
  Future<void> fetchPackagesAndHistory() async {
    _isLoadingPackages = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final results = await Future.wait([
        _dio.get(ApiEndpoints.packages),
        _dio.get(
          ApiEndpoints.paymentHistory,
          queryParameters: {'pageNumber': 1, 'pageSize': 20},
        ),
      ]);
      if (results[0].statusCode == 200 && results[0].data is List<dynamic>) {
        _packages = (results[0].data as List<dynamic>)
            .map((e) => PackageDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
      if (results[1].statusCode == 200 && results[1].data != null) {
        final items =
            (results[1].data['items'] ?? results[1].data) as List<dynamic>;
        _transactions = items
            .map((e) =>
                TransactionHistoryItemDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoadingPackages = false;
      notifyListeners();
    }
  }

  /// Cập nhật danh sách tiêu chí sàng lọc AI cho tin tuyển dụng (PUT /api/jobs/{jobId}/criteria)
  Future<bool> updateJobCriteria(
    int jobId,
    List<Map<String, dynamic>> criteria,
  ) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final res = await _dio.put(
        ApiEndpoints.recruiterJobCriteria(jobId),
        data: {'criteria': criteria},
      );
      if (res.statusCode == 200 || res.statusCode == 204) {
        await fetchJobManageDetail(jobId);
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Lấy lịch sử đánh giá từ các nhà tuyển dụng trước của ứng viên
  Future<List<CandidateHistoricalReviewDto>> fetchCandidateHistoricalReviews(
    int jobId,
    int appId,
  ) async {
    try {
      final res = await _dio.get(
        ApiEndpoints.recruiterCandidateHistoricalReviews(jobId, appId),
      );
      if (res.statusCode == 200 && res.data != null) {
        final raw = res.data is Map<String, dynamic>
            ? ((res.data['items'] ?? res.data['reviews'] ?? const [])
                as List<dynamic>)
            : (res.data as List<dynamic>);
        return raw
            .map((e) => CandidateHistoricalReviewDto.fromJson(
                e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }
    return const [];
  }

  /// Cập nhật thông tin tài khoản cá nhân NTD (PUT /api/account/profile)
  Future<bool> updatePersonalProfile({
    required String fullName,
    String? phoneNumber,
    String? dateOfBirth,
    String? gender,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final res = await _dio.put(
        ApiEndpoints.accountProfile,
        data: {
          'fullName': fullName.trim(),
          'phoneNumber':
              phoneNumber?.trim().isEmpty == true ? null : phoneNumber?.trim(),
          'dateOfBirth':
              dateOfBirth?.trim().isEmpty == true ? null : dateOfBirth?.trim(),
          'gender': genderToBackendInt(gender),
        },
      );
      if (res.statusCode == 200 || res.statusCode == 204) {
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Lấy liên kết ký tạm thời (Signed URL) để xem CV ứng viên
  Future<String?> fetchCandidateCvAccessUrl(int jobId, int appId) async {
    _errorMessage = null;
    try {
      final res = await _dio.get(
        ApiEndpoints.recruiterCandidateCvAccess(jobId, appId),
      );
      if (res.statusCode == 200 && res.data is Map<String, dynamic>) {
        final data = res.data as Map<String, dynamic>;
        final url = (data['accessUrl'] ?? data['url'] ?? '').toString().trim();
        if (url.isNotEmpty) return url;
      }
      _errorMessage = 'Không thể tạo liên kết xem CV lúc này.';
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }
    notifyListeners();
    return null;
  }

  String _resolvePaymentCallbackBase() {
    if (kIsWeb && Uri.base.hasScheme && Uri.base.host.isNotEmpty) {
      return Uri.base.origin;
    }
    return 'https://campusjob.vn';
  }

  /// Tạo phiên thanh toán PayOS (POST /api/payments/create-checkout)
  Future<PurchasePackageResultDto?> createPackageCheckout(int packageId) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final origin = _resolvePaymentCallbackBase();
      final res = await _dio.post(
        ApiEndpoints.paymentCheckout,
        data: {
          'packageId': packageId,
          'returnUrl': '$origin/#/recruiter/packages?status=success',
          'cancelUrl': '$origin/#/recruiter/packages?status=cancel',
        },
      );
      if (res.statusCode == 200 && res.data is Map<String, dynamic>) {
        final checkout = PurchasePackageResultDto.fromJson(
            res.data as Map<String, dynamic>);
        await fetchPackagesAndHistory();
        _isSubmitting = false;
        notifyListeners();
        return checkout;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return null;
  }

  /// Kiểm tra trạng thái đơn hàng PayOS (GET /api/payments/{orderCode}/status)
  Future<String?> checkPaymentStatus(int orderCode) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final res = await _dio.get(ApiEndpoints.paymentStatus(orderCode));
      if (res.statusCode == 200 && res.data is Map<String, dynamic>) {
        final status =
            ((res.data as Map<String, dynamic>)['status'] ?? 'PENDING')
                .toString()
                .trim()
                .toUpperCase();
        await Future.wait([
          fetchRecruiterProfile(),
          fetchPackagesAndHistory(),
        ]);
        _isSubmitting = false;
        notifyListeners();
        return status;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return null;
  }

  /// Hủy đơn thanh toán đang chờ (POST /api/payments/{orderCode}/cancel)
  Future<bool> cancelPayment(int orderCode) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final res = await _dio.post(ApiEndpoints.paymentCancel(orderCode));
      if (res.statusCode == 200 || res.statusCode == 204) {
        await fetchPackagesAndHistory();
        _isSubmitting = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }
}
