import 'dart:async';

import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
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

  /// Lấy riêng danh sách đơn CONFIRMED cho Lịch làm việc (không ghi đè _applications / huy hiệu Offer)
  Future<void> fetchConfirmedApplications() async {
    final epoch = _sessionEpoch;
    _isLoadingConfirmed = true;
    notifyListeners();

    try {
      final collected = <ApplicationSummaryDto>[];
      int page = 1;
      const pageSize = 50;
      while (page <= 5) {
        final response = await _dio.get(
          ApiEndpoints.myApplications,
          queryParameters: {
            'status': 'CONFIRMED',
            'pageNumber': page,
            'pageSize': pageSize,
          },
        );
        if (epoch != _sessionEpoch) return;
        if (response.statusCode != 200 || response.data == null) break;
        final raw = response.data;
        final items = raw is List<dynamic>
            ? raw
            : (raw is Map<String, dynamic>
                ? (raw['items'] as List<dynamic>? ?? [])
                : <dynamic>[]);
        collected.addAll(
          items.map(
            (e) => ApplicationSummaryDto.fromJson(e as Map<String, dynamic>),
          ),
        );
        final hasNext = raw is Map<String, dynamic> &&
            (raw['hasNextPage'] == true ||
                ((raw['totalPages'] as num?)?.toInt() ?? 1) > page);
        if (!hasNext || items.length < pageSize) break;
        page++;
      }
      if (epoch != _sessionEpoch) return;
      _confirmedApplications = collected;
    } catch (e) {
      if (epoch != _sessionEpoch) return;
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      if (epoch == _sessionEpoch) {
        _isLoadingConfirmed = false;
        notifyListeners();
      }
    }
  }

  /// Lấy danh sách đơn ứng tuyển của Sinh viên
  Future<void> fetchMyApplications({String? statusFilter}) async {
    final epoch = _sessionEpoch;
    _isLoading = true;
    _applicationsError = null;
    notifyListeners();

    try {
      final Map<String, dynamic> params = {
        'pageNumber': 1,
        'pageSize': 50,
      };
      if (statusFilter != null &&
          statusFilter.isNotEmpty &&
          statusFilter != 'ALL') {
        params['status'] = statusFilter;
      }

      final response = await _dio.get(
        ApiEndpoints.myApplications,
        queryParameters: params,
      );
      if (epoch != _sessionEpoch) return;

      if (response.statusCode == 200 && response.data != null) {
        final raw = response.data;
        final items = raw is List<dynamic>
            ? raw
            : (raw is Map<String, dynamic>
                ? (raw['items'] as List<dynamic>? ?? [])
                : <dynamic>[]);
        _applications = items
            .map((e) =>
                ApplicationSummaryDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return;
      _applicationsError = ApiClient.extractErrorMessage(e);
      _applications = [];
    } finally {
      if (epoch == _sessionEpoch) {
        _isLoading = false;
        notifyListeners();
      }
    }
  }

  /// Lấy danh sách Hộp thư Offer (/api/offers/my-offers)
  Future<void> fetchMyOffers({String? statusFilter}) async {
    final epoch = _sessionEpoch;
    _isLoadingOffers = true;
    _offersError = null;
    notifyListeners();

    try {
      final Map<String, dynamic> params = {
        'pageNumber': 1,
        'pageSize': 30,
      };
      if (statusFilter != null &&
          statusFilter.isNotEmpty &&
          statusFilter != 'ALL') {
        params['status'] = statusFilter;
      }

      final response = await _dio.get(
        ApiEndpoints.myOffers,
        queryParameters: params,
      );
      if (epoch != _sessionEpoch) return;

      if (response.statusCode == 200 && response.data != null) {
        final raw = response.data;
        final items = raw is List<dynamic>
            ? raw
            : (raw is Map<String, dynamic>
                ? (raw['items'] as List<dynamic>? ?? [])
                : <dynamic>[]);
        _offers = items
            .map((e) => OfferInboxItemDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return;
      _offersError = ApiClient.extractErrorMessage(e);
      _offers = [];
    } finally {
      if (epoch == _sessionEpoch) {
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
        },
      );

      if (epoch != _sessionEpoch) return false;
      if (response.statusCode == 200 || response.statusCode == 201) {
        _isSubmitting = false;
        notifyListeners();
        await fetchMyApplications();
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
          fetchMyApplications(),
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
            fetchMyApplications(),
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
