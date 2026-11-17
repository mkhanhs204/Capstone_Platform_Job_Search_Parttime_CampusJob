import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/job_model.dart';
import '../models/preference_model.dart';

class JobProvider extends ChangeNotifier {
  JobProvider({Dio? dio}) : _dioOverride = dio;

  final Dio? _dioOverride;
  Dio get _apiDio => _dioOverride ?? ApiClient().dio;

  List<JobSummaryDto> _featuredJobs = [];
  List<MatchingJobDto> _matchingJobs = [];
  List<JobSummaryDto> _searchedJobs = [];
  List<JobSummaryDto> _savedJobs = [];
  List<CategoryOptionDto> _categories = [];

  JobDetailDto? _selectedJobDetail;

  bool _isLoading = false;
  bool _isLoadingMatching = false;
  bool _isLoadingDetail = false;
  String? _errorMessage;

  // Filter state
  String _searchKeyword = '';
  int? _selectedCategoryId;
  num? _filterMinSalary;
  bool _filterUrgentOnly = false;
  double? _filterRadiusKm;
  double? _userLatitude;
  double? _userLongitude;

  // Getters
  List<JobSummaryDto> get featuredJobs => _featuredJobs;
  List<MatchingJobDto> get matchingJobs => _matchingJobs;
  List<JobSummaryDto> get searchedJobs => _searchedJobs;
  List<JobSummaryDto> get savedJobs => _savedJobs;
  List<CategoryOptionDto> get categories => _categories;
  JobDetailDto? get selectedJobDetail => _selectedJobDetail;

  bool get isLoading => _isLoading;
  bool get isLoadingMatching => _isLoadingMatching;
  bool get isLoadingDetail => _isLoadingDetail;
  String? get errorMessage => _errorMessage;

  String get searchKeyword => _searchKeyword;
  int? get selectedCategoryId => _selectedCategoryId;
  num? get filterMinSalary => _filterMinSalary;
  bool get filterUrgentOnly => _filterUrgentOnly;
  double? get filterRadiusKm => _filterRadiusKm;

  void clearState() {
    _featuredJobs = [];
    _matchingJobs = [];
    _searchedJobs = [];
    _savedJobs = [];
    _selectedJobDetail = null;
    _errorMessage = null;
    notifyListeners();
  }

  void updateUserLocation(double lat, double lng) {
    _userLatitude = lat;
    _userLongitude = lng;
    notifyListeners();
  }

  /// Tải danh mục ngành nghề thật từ /api/categories
  Future<void> fetchCategories() async {
    try {
      final response = await _apiDio.get(ApiEndpoints.categories);
      if (response.statusCode == 200 && response.data is List<dynamic>) {
        _categories = (response.data as List<dynamic>)
            .map((e) => CategoryOptionDto.fromJson(e as Map<String, dynamic>))
            .toList();
        notifyListeners();
      }
    } catch (_) {}
  }

  /// Tải việc làm nổi bật
  Future<void> fetchFeaturedJobs() async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiDio.get(
        ApiEndpoints.featuredJobs,
        queryParameters: {'limit': 6},
      );

      if (response.statusCode == 200 && response.data != null) {
        final list = response.data as List<dynamic>;
        _featuredJobs = list
            .map((e) => JobSummaryDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  /// Tải việc làm phù hợp nhất (Matching Engine)
  Future<void> fetchMatchingJobs() async {
    _isLoadingMatching = true;
    notifyListeners();

    try {
      final response = await _apiDio.get(
        ApiEndpoints.matchingJobs,
        queryParameters: {'limit': 10},
      );

      if (response.statusCode == 200 && response.data != null) {
        final list = response.data as List<dynamic>;
        _matchingJobs = list
            .map((e) => MatchingJobDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (_) {
      _matchingJobs = [];
    } finally {
      _isLoadingMatching = false;
      notifyListeners();
    }
  }

  /// Tìm kiếm việc làm & Bộ lọc đa tiêu chí
  Future<void> searchJobs({
    String? keyword,
    int? categoryId,
    num? minSalary,
    bool? urgentOnly,
    double? radiusKm,
  }) async {
    if (keyword != null) _searchKeyword = keyword;
    if (categoryId != null) {
      _selectedCategoryId = categoryId <= 0 ? null : categoryId;
    }
    if (minSalary != null) _filterMinSalary = minSalary;
    if (urgentOnly != null) _filterUrgentOnly = urgentOnly;
    if (radiusKm != null) _filterRadiusKm = radiusKm;

    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final Map<String, dynamic> params = {
        'page': 1,
        'pageSize': 30,
      };

      if (_searchKeyword.isNotEmpty) params['keyword'] = _searchKeyword;
      if (_selectedCategoryId != null && _selectedCategoryId! > 0) {
        params['categoryId'] = _selectedCategoryId;
      }
      if (_filterMinSalary != null && _filterMinSalary! > 0) {
        params['minSalary'] = _filterMinSalary;
      }
      if (_filterUrgentOnly) params['urgent'] = true;

      if (_userLatitude != null && _userLongitude != null) {
        params['latitude'] = _userLatitude;
        params['longitude'] = _userLongitude;
        if (_filterRadiusKm != null && _filterRadiusKm! > 0) {
          params['radiusKm'] = _filterRadiusKm;
        }
      }

      final response = await _apiDio.get(
        ApiEndpoints.jobs,
        queryParameters: params,
      );

      if (response.statusCode == 200 && response.data != null) {
        final items = (response.data['items'] ?? response.data) as List<dynamic>;
        _searchedJobs = items
            .map((e) => JobSummaryDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
      _searchedJobs = [];
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  /// Chi tiết tin tuyển dụng
  Future<void> fetchJobDetail(int jobId) async {
    _isLoadingDetail = true;
    _selectedJobDetail = null;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiDio.get(ApiEndpoints.jobDetail(jobId));
      if (response.statusCode == 200 && response.data != null) {
        _selectedJobDetail =
            JobDetailDto.fromJson(response.data as Map<String, dynamic>);
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoadingDetail = false;
      notifyListeners();
    }
  }

  void _setSavedFlag(int jobId, bool value) {
    if (_selectedJobDetail?.id == jobId) {
      _selectedJobDetail!.isSaved = value;
    }
    for (final j in _searchedJobs) {
      if (j.id == jobId) j.isSaved = value;
    }
    for (final j in _featuredJobs) {
      if (j.id == jobId) j.isSaved = value;
    }
    if (!value) {
      _savedJobs.removeWhere((j) => j.id == jobId);
    }
  }

  /// Lưu hoặc Bỏ lưu tin tuyển dụng (POST để lưu, DELETE để bỏ lưu theo SavedJobsController)
  Future<bool> toggleSaveJob(int jobId) async {
    bool currentlySaved = false;
    if (_selectedJobDetail?.id == jobId) {
      currentlySaved = _selectedJobDetail!.isSaved;
    } else {
      final inSearched = _searchedJobs.where((j) => j.id == jobId);
      if (inSearched.isNotEmpty) {
        currentlySaved = inSearched.first.isSaved;
      } else {
        currentlySaved = _savedJobs.any((j) => j.id == jobId);
      }
    }

    final targetSaved = !currentlySaved;
    _setSavedFlag(jobId, targetSaved);
    notifyListeners();

    try {
      if (targetSaved) {
        await _apiDio.post(ApiEndpoints.toggleSaveJob(jobId));
      } else {
        await _apiDio.delete(ApiEndpoints.toggleSaveJob(jobId));
      }
      return true;
    } catch (_) {
      _setSavedFlag(jobId, currentlySaved);
      notifyListeners();
      return false;
    }
  }

  /// Danh sách công việc đã lưu
  Future<void> fetchSavedJobs() async {
    _isLoading = true;
    notifyListeners();

    try {
      final response = await _apiDio.get(
        ApiEndpoints.savedJobs,
        queryParameters: {'page': 1, 'pageSize': 50},
      );

      if (response.statusCode == 200 && response.data != null) {
        final items = (response.data['items'] ?? []) as List<dynamic>;
        _savedJobs = items.map((e) {
          final raw = Map<String, dynamic>.from(e as Map<String, dynamic>);
          raw['id'] ??= raw['jobId'];
          raw['isSaved'] ??= true;
          return JobSummaryDto.fromJson(raw);
        }).toList();
      }
    } catch (_) {
      _savedJobs = [];
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  void resetFilters() {
    _searchKeyword = '';
    _selectedCategoryId = null;
    _filterMinSalary = null;
    _filterUrgentOnly = false;
    _filterRadiusKm = null;
    notifyListeners();
    searchJobs();
  }
}
