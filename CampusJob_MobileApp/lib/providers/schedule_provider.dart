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
  bool _isLoadingPreferences = false;
  bool _hasUnsavedWeeklyChanges = false;
  String? _errorMessage;
  String? _preferencesError;
  int _sessionEpoch = 0;

  JobSeekerScheduleOverviewDto? get scheduleOverview => _scheduleOverview;
  JobSeekerPreferencesDto? get preferences => _preferences;
  Map<String, Set<int>> get weeklyBusyMap => _weeklyBusyMap;
  bool get isLoading => _isLoading;
  bool get isSaving => _isSaving;
  bool get isLoadingPreferences => _isLoadingPreferences;
  bool get hasUnsavedWeeklyChanges => _hasUnsavedWeeklyChanges;
  String? get errorMessage => _errorMessage;
  String? get preferencesError => _preferencesError;

  void clearState() {
    _sessionEpoch++;
    _scheduleOverview = null;
    _preferences = null;
    for (final key in _weeklyBusyMap.keys) {
      _weeklyBusyMap[key]?.clear();
    }
    _isLoading = false;
    _isSaving = false;
    _isLoadingPreferences = false;
    _hasUnsavedWeeklyChanges = false;
    _errorMessage = null;
    _preferencesError = null;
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
    _hasUnsavedWeeklyChanges = true;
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
    _hasUnsavedWeeklyChanges = true;
    if (notify) notifyListeners();
  }

  void batchNotify() => notifyListeners();

  Future<void> fetchMySchedule() async {
    final epoch = _sessionEpoch;
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.get(ApiEndpoints.mySchedule);
      if (epoch != _sessionEpoch) return;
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
        _hasUnsavedWeeklyChanges = false;
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return;
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      if (epoch == _sessionEpoch) {
        _isLoading = false;
        notifyListeners();
      }
    }
  }

  Future<bool> saveWeeklySchedule() async {
    final epoch = _sessionEpoch;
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
      if (epoch != _sessionEpoch) return false;

      if (response.statusCode == 200) {
        if (response.data is Map<String, dynamic> &&
            (response.data as Map<String, dynamic>)
                .containsKey('weeklySchedule')) {
          _scheduleOverview = JobSeekerScheduleOverviewDto.fromJson(
            response.data as Map<String, dynamic>,
          );
        } else if (response.data is List<dynamic>) {
          final updatedWeekly = (response.data as List<dynamic>)
              .whereType<Map<String, dynamic>>()
              .map(WeeklyDayScheduleDto.fromJson)
              .toList();
          if (_scheduleOverview != null) {
            _scheduleOverview = JobSeekerScheduleOverviewDto(
              jobSeekerId: _scheduleOverview!.jobSeekerId,
              availableGridSlots: _scheduleOverview!.availableGridSlots,
              weeklySchedule: updatedWeekly,
              specificBusyDates: _scheduleOverview!.specificBusyDates,
            );
          }
        }
        _hasUnsavedWeeklyChanges = false;
        _isSaving = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    if (epoch == _sessionEpoch) {
      _isSaving = false;
      notifyListeners();
    }
    return false;
  }

  Future<bool> addSpecificBusyDate({
    required String busyDate,
    required String startTime,
    required String endTime,
    String? note,
  }) async {
    final epoch = _sessionEpoch;
    _isSaving = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final cleanNote = note?.trim();
      final response = await _dio.post(
        ApiEndpoints.specificBusyDates,
        data: {
          'busyDate': busyDate.trim(),
          'startTime': startTime.trim(),
          'endTime': endTime.trim(),
          'note': (cleanNote == null || cleanNote.isEmpty) ? null : cleanNote,
        },
      );
      if (epoch != _sessionEpoch) return false;

      if (response.statusCode == 200 || response.statusCode == 201) {
        if (_scheduleOverview != null && response.data is Map<String, dynamic>) {
          final created = SpecificBusyDateItemDto.fromJson(
            response.data as Map<String, dynamic>,
          );
          final updatedDates = [
            ..._scheduleOverview!.specificBusyDates,
            created,
          ]..sort((a, b) {
              final dateCmp = a.busyDate.compareTo(b.busyDate);
              return dateCmp != 0 ? dateCmp : a.startTime.compareTo(b.startTime);
            });
          _scheduleOverview = JobSeekerScheduleOverviewDto(
            jobSeekerId: _scheduleOverview!.jobSeekerId,
            availableGridSlots: _scheduleOverview!.availableGridSlots,
            weeklySchedule: _scheduleOverview!.weeklySchedule,
            specificBusyDates: updatedDates,
          );
        } else {
          await fetchMySchedule();
        }
        _isSaving = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    if (epoch == _sessionEpoch) {
      _isSaving = false;
      notifyListeners();
    }
    return false;
  }

  Future<bool> deleteSpecificBusyDate(int busyDateId) async {
    final epoch = _sessionEpoch;
    _isSaving = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.delete(
        ApiEndpoints.deleteSpecificBusyDate(busyDateId),
      );
      if (epoch != _sessionEpoch) return false;

      if (response.statusCode == 200 || response.statusCode == 204) {
        if (_scheduleOverview != null) {
          final updatedDates = _scheduleOverview!.specificBusyDates
              .where((d) => d.id != busyDateId)
              .toList();
          _scheduleOverview = JobSeekerScheduleOverviewDto(
            jobSeekerId: _scheduleOverview!.jobSeekerId,
            availableGridSlots: _scheduleOverview!.availableGridSlots,
            weeklySchedule: _scheduleOverview!.weeklySchedule,
            specificBusyDates: updatedDates,
          );
        }
        _isSaving = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    if (epoch == _sessionEpoch) {
      _isSaving = false;
      notifyListeners();
    }
    return false;
  }

  Future<bool> fetchMyPreferences() async {
    final epoch = _sessionEpoch;
    _isLoadingPreferences = true;
    _preferencesError = null;
    notifyListeners();

    try {
      final response = await _dio.get(ApiEndpoints.myPreferences);
      if (epoch != _sessionEpoch) return false;
      if (response.statusCode == 200 && response.data != null) {
        _preferences = JobSeekerPreferencesDto.fromJson(
          response.data as Map<String, dynamic>,
        );
        _isLoadingPreferences = false;
        notifyListeners();
        return true;
      }
      _preferencesError = 'Không thể tải tiêu chí tìm việc.';
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _preferencesError = ApiClient.extractErrorMessage(e);
    }

    if (epoch == _sessionEpoch) {
      _isLoadingPreferences = false;
      notifyListeners();
    }
    return false;
  }

  Future<bool> updatePreferences({
    num? expectedSalaryMin,
    required double maxDistanceKm,
    required double weightDistance,
    required double weightSalary,
    required double weightCategory,
    double weightSchedule = 1.0,
    bool? highMatchAlertEnabled,
    int? highMatchAlertThreshold,
    required List<int> preferredCategoryIds,
  }) async {
    final epoch = _sessionEpoch;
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
          'highMatchAlertEnabled': ?highMatchAlertEnabled,
          'highMatchAlertThreshold': ?highMatchAlertThreshold,
          'preferredCategoryIds': preferredCategoryIds,
        },
      );
      if (epoch != _sessionEpoch) return false;

      if (response.statusCode == 200 && response.data != null) {
        _preferences = JobSeekerPreferencesDto.fromJson(
          response.data as Map<String, dynamic>,
        );
        _isSaving = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    if (epoch == _sessionEpoch) {
      _isSaving = false;
      notifyListeners();
    }
    return false;
  }
}
