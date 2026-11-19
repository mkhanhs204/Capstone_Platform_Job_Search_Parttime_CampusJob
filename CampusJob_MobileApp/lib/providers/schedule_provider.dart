import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/preference_model.dart';
import '../models/schedule_model.dart';

class ScheduleProvider extends ChangeNotifier {
  ScheduleProvider({Dio? dio}) : _dioOverride = dio;

  final Dio? _dioOverride;
  Dio get _dio => _dioOverride ?? ApiClient().dio;

  JobSeekerScheduleOverviewDto? _scheduleOverview;
  JobSeekerPreferencesDto? _preferences;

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

  void clearState() {
    _scheduleOverview = null;
    _preferences = null;
    for (final key in _weeklyBusyMap.keys) {
      _weeklyBusyMap[key]?.clear();
    }
    _errorMessage = null;
    notifyListeners();
  }

  bool isSlotBusy(String dayOfWeek, int slotId) {
    return _weeklyBusyMap[dayOfWeek.toUpperCase()]?.contains(slotId) ?? false;
  }

  void toggleSlotBusy(String dayOfWeek, int slotId) {
    final key = dayOfWeek.toUpperCase();
    _weeklyBusyMap.putIfAbsent(key, () => {});
    if (_weeklyBusyMap[key]!.contains(slotId)) {
      _weeklyBusyMap[key]!.remove(slotId);
    } else {
      _weeklyBusyMap[key]!.add(slotId);
    }
    notifyListeners();
  }

  void setSlotBusy(String dayOfWeek, int slotId, bool busy,
      {bool notify = true}) {
    final key = dayOfWeek.toUpperCase();
    _weeklyBusyMap.putIfAbsent(key, () => {});
    if (busy) {
      _weeklyBusyMap[key]!.add(slotId);
    } else {
      _weeklyBusyMap[key]!.remove(slotId);
    }
    if (notify) notifyListeners();
  }

  void batchNotify() => notifyListeners();

  Future<void> fetchMySchedule() async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.get(ApiEndpoints.mySchedule);
      if (response.statusCode == 200 && response.data != null) {
        _scheduleOverview = JobSeekerScheduleOverviewDto.fromJson(
          response.data as Map<String, dynamic>,
        );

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

      final response = await _dio.put(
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

  Future<bool> addSpecificBusyDate({
    required String busyDate,
    required String startTime,
    required String endTime,
    String? note,
  }) async {
    _isSaving = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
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

  Future<bool> deleteSpecificBusyDate(int busyDateId) async {
    _isSaving = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.delete(
        ApiEndpoints.deleteSpecificBusyDate(busyDateId),
      );
      if (response.statusCode == 200 || response.statusCode == 204) {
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

  Future<void> fetchMyPreferences() async {
    try {
      final response = await _dio.get(ApiEndpoints.myPreferences);
      if (response.statusCode == 200 && response.data != null) {
        _preferences = JobSeekerPreferencesDto.fromJson(
          response.data as Map<String, dynamic>,
        );
        notifyListeners();
      }
    } catch (_) {}
  }

  Future<bool> updatePreferences({
    num? expectedSalaryMin,
    required double maxDistanceKm,
    required double weightDistance,
    required double weightSalary,
    required double weightCategory,
    double weightSchedule = 0.0,
    required List<int> preferredCategoryIds,
  }) async {
    _isSaving = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.put(
        ApiEndpoints.myPreferences,
        data: {
          'expectedSalaryMin': expectedSalaryMin,
          'maxDistanceKm': maxDistanceKm,
          'weightDistance': weightDistance,
          'weightSalary': weightSalary,
          'weightCategory': weightCategory,
          'weightSchedule': weightSchedule,
          'preferredCategoryIds': preferredCategoryIds,
        },
      );

      if (response.statusCode == 200 && response.data != null) {
        _preferences = JobSeekerPreferencesDto.fromJson(
          response.data as Map<String, dynamic>,
        );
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
