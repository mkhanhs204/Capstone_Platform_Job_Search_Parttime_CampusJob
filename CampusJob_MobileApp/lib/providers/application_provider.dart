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
  ApplicationDetailDto? _selectedApplication;

  bool _isLoading = false;
  bool _isSubmitting = false;
  String? _errorMessage;

  List<ApplicationSummaryDto> get applications => _applications;
  ApplicationDetailDto? get selectedApplication => _selectedApplication;
  bool get isLoading => _isLoading;
  bool get isSubmitting => _isSubmitting;
  String? get errorMessage => _errorMessage;

  void clearState() {
    _applications = [];
    _selectedApplication = null;
    _errorMessage = null;
    notifyListeners();
  }

  /// Lấy danh sách đơn ứng tuyển của Sinh viên
  Future<void> fetchMyApplications({String? statusFilter}) async {
    _isLoading = true;
    _errorMessage = null;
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

      if (response.statusCode == 200 && response.data != null) {
        final items =
            (response.data['items'] ?? response.data) as List<dynamic>;
        _applications = items
            .map((e) =>
                ApplicationSummaryDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
      _applications = [];
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  /// Lấy chi tiết đơn ứng tuyển
  Future<void> fetchApplicationDetail(int applicationId) async {
    _isLoading = true;
    _selectedApplication = null;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.get(
        ApiEndpoints.applicationDetail(applicationId),
      );

      if (response.statusCode == 200 && response.data != null) {
        _selectedApplication = ApplicationDetailDto.fromJson(
          response.data as Map<String, dynamic>,
        );
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  /// Nộp đơn ứng tuyển (hỗ trợ cả SpecificShift, RecurringParttime và ProjectDeadline)
  Future<bool> applyForShift({
    required int jobId,
    int? jobTimeSlotId,
    int? jobRecurringShiftId,
    String? coverLetter,
    bool attachCurrentCv = true,
  }) async {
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

      if (response.statusCode == 200 || response.statusCode == 201) {
        _isSubmitting = false;
        notifyListeners();
        await fetchMyApplications();
        return true;
      }

      _errorMessage = 'Ứng tuyển không thành công.';
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Rút đơn ứng tuyển khi còn đang PENDING
  Future<bool> withdrawApplication(int applicationId) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.withdrawApplication(applicationId),
      );
      if (response.statusCode == 200 || response.statusCode == 204) {
        _isSubmitting = false;
        notifyListeners();
        await fetchApplicationDetail(applicationId);
        await fetchMyApplications();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Phản hồi Offer từ nhà tuyển dụng (Confirm kèm ImpactVersion từ /api/offers/{id})
  Future<bool> respondToOffer({
    required int applicationId,
    required bool accept,
    String? reason,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      if (accept) {
        final offerDetailRes = await _dio.get(
          ApiEndpoints.offerDetail(applicationId),
        );
        final impact = (offerDetailRes.data is Map<String, dynamic>)
            ? (offerDetailRes.data['impact'] as Map<String, dynamic>?)
            : null;
        final impactVersion =
            (impact?['impactVersion'] ?? '').toString();

        final response = await _dio.post(
          ApiEndpoints.confirmOffer(applicationId),
          data: {'impactVersion': impactVersion},
        );
        if (response.statusCode == 200) {
          _isSubmitting = false;
          notifyListeners();
          await fetchApplicationDetail(applicationId);
          await fetchMyApplications();
          return true;
        }
      } else {
        final response = await _dio.post(
          ApiEndpoints.declineOffer(applicationId),
        );
        if (response.statusCode == 200) {
          _isSubmitting = false;
          notifyListeners();
          await fetchApplicationDetail(applicationId);
          await fetchMyApplications();
          return true;
        }
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSubmitting = false;
    notifyListeners();
    return false;
  }

  /// Điểm danh / Check-In bằng mã QR
  Future<bool> checkInAttendance({
    required int applicationId,
    required String qrPayload,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.qrCheckIn(applicationId),
        data: {'qrData': qrPayload},
      );

      if (response.statusCode == 200) {
        _isSubmitting = false;
        notifyListeners();
        await fetchApplicationDetail(applicationId);
        await fetchMyApplications();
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
