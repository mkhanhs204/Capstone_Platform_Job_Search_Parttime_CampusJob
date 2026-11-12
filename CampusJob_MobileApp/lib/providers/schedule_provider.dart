import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/preference_model.dart';
import '../models/schedule_model.dart';

class ScheduleProvider extends ChangeNotifier {
  final ApiClient _apiClient = ApiClient();

  JobSeekerScheduleOverviewDto? _scheduleOverview;
  JobSeekerPreferencesDto? _preferences;

  // Bản đồ trạng thái bận: Map<dayOfWeek, Set<slotId>>
  final Map<String, Set<int>> _weeklyBusyMap = {
    'MONDAY': {},
    'TUESDAY': {},
    'WEDNESDAY': {},
    'THURSDAY': {},
    'FRIDAY': {},
    'SATURDAY': {},
    'SUNDAY': {},
  };

  bool _isLoading = false;
  bool _isSaving = false;
  String? _errorMessage;

  JobSeekerScheduleOverviewDto? get scheduleOverview => _scheduleOverview;
  JobSeekerPreferencesDto? get preferences => _preferences;
  Map<String, Set<int>> get weeklyBusyMap => _weeklyBusyMap;
  bool get isLoading => _isLoading;
  bool get isSaving => _isSaving;
  String? get errorMessage => _errorMessage;

  bool isSlotBusy(String dayOfWeek, int slotId) {
    return _weeklyBusyMap[dayOfWeek.toUpperCase()]?.contains(slotId) ?? false;
  }

  // Chuyển đổi trạng thái bận/rảnh của ô giờ (Chạm vuốt trên màn hình cảm ứng)
  void toggleSlotBusy(String dayOfWeek, int slotId) {
    final key = dayOfWeek.toUpperCase();
    if (!_weeklyBusyMap.containsKey(key)) {
      _weeklyBusyMap[key] = {};
    }

    if (_weeklyBusyMap[key]!.contains(slotId)) {
      _weeklyBusyMap[key]!.remove(slotId);
    } else {
      _weeklyBusyMap[key]!.add(slotId);
    }
    notifyListeners();
  }

  // Tải tổng quan thời khóa biểu
  Future<void> fetchMySchedule() async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.get(ApiEndpoints.mySchedule);
      if (response.statusCode == 200 && response.data != null) {
        _scheduleOverview = JobSeekerScheduleOverviewDto.fromJson(response.data);

        // Khởi tạo lại map
        for (final key in _weeklyBusyMap.keys) {
          _weeklyBusyMap[key]?.clear();
        }

        for (final day in _scheduleOverview!.weeklySchedule) {
          final dayKey = day.dayOfWeek.toUpperCase();
          _weeklyBusyMap[dayKey] =
              day.busySlots.map((s) => s.timeSlotId).toSet();
        }
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  // Lưu cấu hình lịch bận hàng tuần
  Future<bool> saveWeeklySchedule() async {
    _isSaving = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final daysPayload = _weeklyBusyMap.entries.map((entry) {
        return {
          'dayOfWeek': entry.key,
          'timeSlotIds': entry.value.toList(),
        };
      }).toList();

      final response = await _apiClient.dio.put(
        ApiEndpoints.updateWeeklySchedule,
        data: {'days': daysPayload},
      );

      if (response.statusCode == 200) {
        _isSaving = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSaving = false;
    notifyListeners();
    return false;
  }

  // Thêm ngày bận đột xuất
  Future<bool> addSpecificBusyDate({
    required String busyDate,
    required String startTime,
    required String endTime,
    String? note,
  }) async {
    _isSaving = true;
    notifyListeners();

    try {
      final response = await _apiClient.dio.post(
        ApiEndpoints.specificBusyDates,
        data: {
          'busyDate': busyDate,
          'startTime': startTime,
          'endTime': endTime,
          'note': note,
        },
      );

      if (response.statusCode == 200 || response.statusCode == 201) {
        await fetchMySchedule();
        _isSaving = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSaving = false;
    notifyListeners();
    return false;
  }

  // Tải cấu hình tiêu chí tìm việc cá nhân (Preferences & Trọng số Matching)
  Future<void> fetchMyPreferences() async {
    try {
      final response = await _apiClient.dio.get(ApiEndpoints.myPreferences);
      if (response.statusCode == 200 && response.data != null) {
        _preferences = JobSeekerPreferencesDto.fromJson(response.data);
        notifyListeners();
      }
    } catch (_) {}
  }

  // Cập nhật tiêu chí & trọng số tìm việc
  Future<bool> updatePreferences({
    num? expectedSalaryMin,
    required double maxDistanceKm,
    required double weightDistance,
    required double weightSalary,
    required double weightCategory,
    required List<int> preferredCategoryIds,
  }) async {
    _isSaving = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.put(
        ApiEndpoints.myPreferences,
        data: {
          'expectedSalaryMin': expectedSalaryMin,
          'maxDistanceKm': maxDistanceKm,
          'weightDistance': weightDistance,
          'weightSalary': weightSalary,
          'weightCategory': weightCategory,
          'preferredCategoryIds': preferredCategoryIds,
        },
      );

      if (response.statusCode == 200 && response.data != null) {
        _preferences = JobSeekerPreferencesDto.fromJson(response.data);
        _isSaving = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isSaving = false;
    notifyListeners();
    return false;
  }
}
