import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/application_model.dart';

class ApplicationProvider extends ChangeNotifier {
  final ApiClient _apiClient = ApiClient();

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

  // Lấy danh sách ca làm việc đã nộp đơn
  Future<void> fetchMyApplications({String? statusFilter}) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final Map<String, dynamic> params = {
        'pageNumber': 1,
        'pageSize': 50,
      };
      if (statusFilter != null && statusFilter.isNotEmpty && statusFilter != 'ALL') {
        params['status'] = statusFilter;
      }

      final response = await _apiClient.dio.get(
        ApiEndpoints.myApplications,
        queryParameters: params,
      );

      if (response.statusCode == 200 && response.data != null) {
        final items = (response.data['items'] ?? response.data) as List<dynamic>;
        _applications = items
            .map((e) => ApplicationSummaryDto.fromJson(e as Map<String, dynamic>))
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

  // Lấy chi tiết đơn ứng tuyển
  Future<void> fetchApplicationDetail(int applicationId) async {
    _isLoading = true;
    _selectedApplication = null;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.get(
        ApiEndpoints.applicationDetail(applicationId),
      );

      if (response.statusCode == 200 && response.data != null) {
        _selectedApplication = ApplicationDetailDto.fromJson(response.data);
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  // Nộp đơn ứng tuyển cho một ca làm việc
  Future<bool> applyForShift({
    required int jobId,
    required int jobTimeSlotId,
    String? coverLetter,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.post(
        ApiEndpoints.applyForShift,
        data: {
          'jobId': jobId,
          'jobTimeSlotId': jobTimeSlotId,
          'coverLetter': coverLetter,
        },
      );

      if (response.statusCode == 200 || response.statusCode == 201) {
        _isSubmitting = false;
        notifyListeners();
        // Refresh danh sách đơn
        fetchMyApplications();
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

  // Phản hồi Offer từ nhà tuyển dụng (Chấp nhận hoặc Từ chối)
  Future<bool> respondToOffer({
    required int applicationId,
    required bool accept,
    String? reason,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final endpoint = accept
          ? ApiEndpoints.confirmOffer(applicationId)
          : ApiEndpoints.declineOffer(applicationId);
      final response = await _apiClient.dio.post(
        endpoint,
        data: accept ? {} : {'reason': reason},
      );

      if (response.statusCode == 200) {
        _isSubmitting = false;
        notifyListeners();
        // Refresh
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

  // [Mobile-Only] Điểm danh / Check-In vào ca làm việc bằng mã QR
  Future<bool> checkInAttendance({
    required int applicationId,
    required String qrPayload,
  }) async {
    _isSubmitting = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.post(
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
