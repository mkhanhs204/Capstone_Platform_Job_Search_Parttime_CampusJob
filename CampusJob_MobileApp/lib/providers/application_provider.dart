import 'dart:async';

import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../core/network/paged_items.dart';
import '../models/application_model.dart';

class ApplicationProvider extends ChangeNotifier {
  ApplicationProvider({Dio? dio}) : _dioOverride = dio;

  final Dio? _dioOverride;
  Dio get _dio => _dioOverride ?? ApiClient().dio;

  List<ApplicationSummaryDto> _applications = [];
  List<ApplicationSummaryDto> _confirmedApplications = [];
  List<OfferInboxItemDto> _offers = [];
  ApplicationDetailDto? _selectedApplication;
  OfferDetailDto? _selectedOfferDetail;

  bool _isLoading = false;
  bool _isLoadingApplicationDetail = false;
  String? _applicationDetailError;
  String? _applicationsError;
  String? _offersError;
  int _applicationRequest = 0;
  bool _isLoadingConfirmed = false;
  bool _isLoadingOffers = false;
  bool _isLoadingOfferDetail = false;
  bool _isSubmitting = false;
  String? _errorMessage;
  int? _lastErrorCode;
  int _sessionEpoch = 0;
  int _detailRequest = 0;
  Timer? _offerBoundary;

  // Wake the UI only at the next change of eligibility, without polling.
  void _scheduleOfferBoundary() {
    _offerBoundary?.cancel();
    final delays = <OfferTiming>[
      ..._offers,
      ?_selectedOfferDetail,
    ].expand((o) => o.upcomingBoundaries).toList()..sort();
    if (delays.isEmpty) return;
    _offerBoundary = Timer(delays.first, () {
      _scheduleOfferBoundary();
      notifyListeners();
    });
  }

  @override
  void dispose() {
    _sessionEpoch++;
    _detailRequest++;
    _offerBoundary?.cancel();
    super.dispose();
  }

  List<ApplicationSummaryDto> get applications => _applications;

  int? _lastCreatedId;

  /// Mã đơn vừa gửi, để ghép cặp ca.
  int? get lastCreatedId => _lastCreatedId;
  List<ApplicationSummaryDto> get confirmedApplications =>
      _confirmedApplications;
  List<OfferInboxItemDto> get offers => _offers;
  ApplicationDetailDto? get selectedApplication => _selectedApplication;
  OfferDetailDto? get selectedOfferDetail => _selectedOfferDetail;
  bool get isLoading => _isLoading;
  bool get isLoadingApplicationDetail => _isLoadingApplicationDetail;
  String? get applicationDetailError => _applicationDetailError;
  String? get applicationsError => _applicationsError;
  String? get offersError => _offersError;
  bool get isLoadingConfirmed => _isLoadingConfirmed;
  bool get isLoadingOffers => _isLoadingOffers;
  bool get isLoadingOfferDetail => _isLoadingOfferDetail;
  bool get isSubmitting => _isSubmitting;
  String? get errorMessage => _errorMessage;
  int? get lastErrorCode => _lastErrorCode;

  void clearState() {
    _offerBoundary?.cancel();
    _detailRequest++;
    _sessionEpoch++;
    _loadedJobId = null;
    _loadingJobId = null;
    _jobApplications = [];
    _statusFilter = null;
    _applications = [];
    _confirmedApplications = [];
    _offers = [];
    _selectedApplication = null;
    _selectedOfferDetail = null;
    _isLoading = false;
    _isLoadingApplicationDetail = false;
    _applicationDetailError = null;
    _applicationsError = null;
    _offersError = null;
    _isLoadingConfirmed = false;
    _isLoadingOffers = false;
    _isLoadingOfferDetail = false;
    _isSubmitting = false;
    _errorMessage = null;
    _lastErrorCode = null;
    notifyListeners();
  }

  int _listRequest = 0;
  int _offersRequest = 0;
  int _confirmedRequest = 0;
  int _jobRequest = 0;
  int? _loadedJobId;
  int? _loadingJobId;
  bool checkingJob(int id) => _loadingJobId == id;
  List<ApplicationSummaryDto> _jobApplications = [];
  String? _statusFilter;
  String? get statusFilter => _statusFilter;

  List<ApplicationSummaryDto>? applicationsForJob(int jobId) =>
      _loadedJobId == jobId ? _jobApplications : null;

  Future<List<ApplicationSummaryDto>?> _readApplications(
    bool Function() current, {
    String? status,
    int? jobId,
  }) => readPagedItems<ApplicationSummaryDto>(
    dio: _dio,
    path: ApiEndpoints.myApplications,
    parse: ApplicationSummaryDto.fromJson,
    id: (a) => a.id,
    current: current,
    filters: {
      if (status != null && status.isNotEmpty && status != 'ALL')
        'status': status,
      'jobId': ?jobId,
    },
  );

  // Job details must not depend on the current filter in My Applications.
  Future<void> fetchJobApplications(int jobId) async {
    final epoch = _sessionEpoch;
    final request = ++_jobRequest;
    bool current() => epoch == _sessionEpoch && request == _jobRequest;
    _loadedJobId = null;
    _loadingJobId = jobId;
    _jobApplications = [];
    notifyListeners();
    try {
      final items = await _readApplications(current, jobId: jobId);
      if (!current() || items == null) return;
      _jobApplications = items.where((a) => a.jobId == jobId).toList();
      _loadedJobId = jobId;
    } catch (e) {
      if (current()) _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      if (current()) {
        _loadingJobId = null;
        notifyListeners();
      }
    }
  }

  Future<void> fetchConfirmedApplications() async {
    final epoch = _sessionEpoch;
    final request = ++_confirmedRequest;
    bool current() => epoch == _sessionEpoch && request == _confirmedRequest;
    _isLoadingConfirmed = true;
    notifyListeners();
    try {
      final items = await _readApplications(current, status: 'CONFIRMED');
      if (current() && items != null) _confirmedApplications = items;
    } catch (e) {
      if (current()) _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      if (current()) {
        _isLoadingConfirmed = false;
        notifyListeners();
      }
    }
  }

  Future<void> refreshApplications() =>
      fetchMyApplications(statusFilter: _statusFilter);

  Future<void> fetchMyApplications({String? statusFilter}) async {
    final epoch = _sessionEpoch;
    final request = ++_listRequest;
    bool current() => epoch == _sessionEpoch && request == _listRequest;
    _statusFilter = statusFilter;
    _applicationsError = null;
    _isLoading = true;
    notifyListeners();
    try {
      final items = await _readApplications(current, status: statusFilter);
      if (current() && items != null) _applications = items;
    } catch (e) {
      if (!current()) return;
      _applicationsError = ApiClient.extractErrorMessage(e);
      _applications = [];
    } finally {
      if (current()) {
        _isLoading = false;
        notifyListeners();
      }
    }
  }

  Future<void> fetchMyOffers({String? statusFilter}) async {
    final epoch = _sessionEpoch;
    final request = ++_offersRequest;
    bool current() => epoch == _sessionEpoch && request == _offersRequest;
    _offersError = null;
    _isLoadingOffers = true;
    notifyListeners();
    try {
      final items = await readPagedItems<OfferInboxItemDto>(
        dio: _dio,
        path: ApiEndpoints.myOffers,
        pageSize: 30,
        parse: OfferInboxItemDto.fromJson,
        id: (o) => o.applicationId,
        current: current,
        filters: {
          if (statusFilter != null &&
              statusFilter.isNotEmpty &&
              statusFilter != 'ALL')
            'status': statusFilter,
        },
      );
      if (current() && items != null) _offers = items;
    } catch (e) {
      if (!current()) return;
      _offersError = ApiClient.extractErrorMessage(e);
      _offers = [];
    } finally {
      if (current()) {
        _isLoadingOffers = false;
        _scheduleOfferBoundary();
        notifyListeners();
      }
    }
  }

  /// Lấy chi tiết Offer + Impact xung đột lịch trước khi Confirm (/api/offers/{id})
  Future<OfferDetailDto?> fetchOfferDetail(int applicationId) async {
    final request = ++_detailRequest;
    _isLoadingOfferDetail = true;
    _selectedOfferDetail = null;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.get(ApiEndpoints.offerDetail(applicationId));
      if (request != _detailRequest) return null;
      if (response.statusCode == 200 && response.data is Map<String, dynamic>) {
        _selectedOfferDetail = OfferDetailDto.fromJson(
          response.data as Map<String, dynamic>,
        );
      }
    } catch (e) {
      if (request != _detailRequest) return null;
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      if (request == _detailRequest) {
        _isLoadingOfferDetail = false;
        _scheduleOfferBoundary();
        notifyListeners();
      }
    }
    return _selectedOfferDetail;
  }

  /// Lấy chi tiết đơn ứng tuyển
  Future<void> fetchApplicationDetail(int applicationId) async {
    final epoch = _sessionEpoch;
    final request = ++_applicationRequest;
    bool current() => epoch == _sessionEpoch && request == _applicationRequest;
    _isLoadingApplicationDetail = true;
    _applicationDetailError = null;
    _detailRequest++;
    _selectedOfferDetail = null;
    _isLoadingOfferDetail = false;
    _scheduleOfferBoundary();
    _selectedApplication = null;
    notifyListeners();

    try {
      final response = await _dio.get(
        ApiEndpoints.applicationDetail(applicationId),
      );

      if (!current()) return;
      final detail =
          response.statusCode == 200 && response.data is Map<String, dynamic>
          ? ApplicationDetailDto.fromJson(response.data as Map<String, dynamic>)
          : null;
      if (detail == null || detail.id != applicationId) {
        _applicationDetailError = 'Không tìm thấy đơn ứng tuyển này.';
      } else {
        _selectedApplication = detail;
      }
    } catch (e) {
      if (current()) _applicationDetailError = ApiClient.extractErrorMessage(e);
    } finally {
      if (current()) {
        _isLoadingApplicationDetail = false;
        notifyListeners();
      }
    }
  }

  /// Lấy signed URL xem/tải CV snapshot đã đính kèm trong đơn ứng tuyển
  Future<String?> fetchApplicationCvAccessUrl(
    int applicationId, {
    bool download = false,
  }) async {
    final epoch = _sessionEpoch;
    final request = _applicationRequest;
    try {
      final response = await _dio.get(
        ApiEndpoints.applicationCvAccess(applicationId),
        queryParameters: {'download': download},
      );
      if (epoch != _sessionEpoch || request != _applicationRequest) return null;
      if (response.statusCode == 200 && response.data is Map<String, dynamic>) {
        final data = response.data as Map<String, dynamic>;
        return (data['accessUrl'] ?? data['url'])?.toString();
      }
    } catch (e) {
      if (epoch != _sessionEpoch || request != _applicationRequest) return null;
      _errorMessage = ApiClient.extractErrorMessage(e);
      notifyListeners();
    }
    return null;
  }

  /// Nộp đơn ứng tuyển (hỗ trợ cả SpecificShift, RecurringParttime và ProjectDeadline)
  Future<bool> applyForShift({
    required int jobId,
    int? jobTimeSlotId,
    int? jobRecurringShiftId,
    String? coverLetter,
    bool attachCurrentCv = true,
    bool aiScreeningConsent = false,
  }) async {
    final epoch = _sessionEpoch;
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.applyForShift,
        data: {
          'jobId': jobId,
          'jobTimeSlotId': jobTimeSlotId,
          'jobRecurringShiftId': jobRecurringShiftId,
          'coverNote': coverLetter?.trim().isEmpty == true
              ? null
              : coverLetter?.trim(),
          'attachCurrentCv': attachCurrentCv,
          // Chỉ gửi khi sinh viên đã đồng ý; vắng trường này máy chủ hiểu là không đồng ý.
          if (aiScreeningConsent) 'aiScreeningConsent': true,
        },
      );

      if (epoch != _sessionEpoch) return false;
      if (response.statusCode == 200 || response.statusCode == 201) {
        final data = response.data;
        _lastCreatedId = data is num ? data.toInt() : null;
        _isSubmitting = false;
        notifyListeners();
        await refreshApplications();
        return true;
      }

      _errorMessage = 'Ứng tuyển không thành công.';
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Rút đơn ứng tuyển khi còn đang PENDING
  Future<bool> withdrawApplication(int applicationId) async {
    final epoch = _sessionEpoch;
    final request = _applicationRequest;
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.withdrawApplication(applicationId),
      );
      if (epoch != _sessionEpoch) return false;
      if (response.statusCode == 200 || response.statusCode == 204) {
        _isSubmitting = false;
        notifyListeners();
        await Future.wait([
          if (request == _applicationRequest)
            fetchApplicationDetail(applicationId),
          refreshApplications(),
        ]);
        return true;
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Phản hồi Offer từ nhà tuyển dụng (Confirm bắt buộc kèm ImpactVersion từ preview đã hiển thị)
  Future<bool> respondToOffer({
    required int applicationId,
    required bool accept,
    String? impactVersionOverride,
  }) async {
    final epoch = _sessionEpoch;
    final request = _applicationRequest;
    _isSubmitting = true;
    _errorMessage = null;
    _lastErrorCode = null;
    notifyListeners();

    try {
      final version = (impactVersionOverride ?? '').trim();
      if (accept && version.isEmpty) {
        _errorMessage =
            'Chưa tải xong thông tin ảnh hưởng lịch trình. Vui lòng tải lại trước khi xác nhận Offer.';
      } else {
        final response = accept
            ? await _dio.post(
                ApiEndpoints.confirmOffer(applicationId),
                data: {'impactVersion': version},
              )
            : await _dio.post(ApiEndpoints.declineOffer(applicationId));
        if (epoch != _sessionEpoch) return false;
        if (response.statusCode == 200) {
          _isSubmitting = false;
          await Future.wait([
            if (request == _applicationRequest)
              fetchApplicationDetail(applicationId),
            refreshApplications(),
            fetchMyOffers(),
          ]);
          return epoch == _sessionEpoch;
        }
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _lastErrorCode = ApiClient.extractErrorCode(e);
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  static int _reportTargetTypeToInt(String targetType) {
    switch (targetType.trim().toUpperCase()) {
      case '0':
      case 'USER':
        return 0;
      case '1':
      case 'JOB':
        return 1;
      case '2':
      case 'APPLICATION':
        return 2;
      case '3':
      case 'REVIEW':
        return 3;
      case '4':
      case 'POST':
      case 'COMMUNITY_POST':
        return 4;
      case '5':
      case 'COMMENT':
        return 5;
      default:
        return 4;
    }
  }

  /// Tải 1 ảnh làm bằng chứng báo cáo vi phạm (/api/reports/evidence-images)
  Future<String?> uploadReportEvidenceImage({
    required Uint8List bytes,
    required String fileName,
  }) async {
    try {
      final formData = FormData.fromMap({
        'file': MultipartFile.fromBytes(bytes, filename: fileName),
      });
      final response = await _dio.post(
        ApiEndpoints.reportEvidenceImages,
        data: formData,
        options: Options(contentType: 'multipart/form-data'),
      );
      if (response.statusCode == 200 || response.statusCode == 201) {
        final data = response.data;
        if (data is Map) {
          final url = (data['imageUrl'] ?? data['ImageUrl'])?.toString();
          if (url != null && url.isNotEmpty) {
            return url;
          }
        }
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }
    return null;
  }

  /// Gửi báo cáo vi phạm (/api/reports) cho USER / JOB / APPLICATION / REVIEW / POST / COMMENT
  Future<bool> submitReport({
    required String targetType,
    required String targetId,
    required String reason,
    List<String> evidenceImageUrls = const [],
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.reports,
        data: {
          'targetType': _reportTargetTypeToInt(targetType),
          'targetId': targetId.trim(),
          'reason': reason.trim(),
          'evidenceImageUrls': evidenceImageUrls,
        },
      );
      if (response.statusCode == 200 || response.statusCode == 201) {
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
