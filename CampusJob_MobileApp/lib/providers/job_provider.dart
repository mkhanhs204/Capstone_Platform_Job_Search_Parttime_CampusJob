import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/job_model.dart';
import '../models/preference_model.dart';

class JobProvider extends ChangeNotifier {
  final ApiClient _apiClient = ApiClient();

  List<JobSummaryDto> _featuredJobs = [];
  List<MatchingJobDto> _matchingJobs = [];
  List<JobSummaryDto> _searchedJobs = [];
  List<JobSummaryDto> _savedJobs = [];
  final List<CategoryOptionDto> _categories = [];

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

  void updateUserLocation(double lat, double lng) {
    _userLatitude = lat;
    _userLongitude = lng;
    notifyListeners();
  }

  // Tải việc làm nổi bật (Trang chủ)
  Future<void> fetchFeaturedJobs() async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.get(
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

  // Tải việc làm phù hợp nhất (Matching Engine BF-05)
  Future<void> fetchMatchingJobs() async {
    _isLoadingMatching = true;
    notifyListeners();

    try {
      final response = await _apiClient.dio.get(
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

  // Tìm kiếm việc làm & Bộ lọc đa tiêu chí
  Future<void> searchJobs({
    String? keyword,
    int? categoryId,
    num? minSalary,
    bool? urgentOnly,
    double? radiusKm,
  }) async {
    if (keyword != null) _searchKeyword = keyword;
    if (categoryId != null) _selectedCategoryId = categoryId;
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

      // Hỗ trợ GPS "Việc làm gần tôi" (Mobile-Only)
      if (_userLatitude != null && _userLongitude != null) {
        params['latitude'] = _userLatitude;
        params['longitude'] = _userLongitude;
        if (_filterRadiusKm != null && _filterRadiusKm! > 0) {
          params['radiusKm'] = _filterRadiusKm;
        }
      }

      final response = await _apiClient.dio.get(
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

  // Chi tiết tin tuyển dụng
  Future<void> fetchJobDetail(int jobId) async {
    _isLoadingDetail = true;
    _selectedJobDetail = null;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.get(ApiEndpoints.jobDetail(jobId));
      if (response.statusCode == 200 && response.data != null) {
        _selectedJobDetail = JobDetailDto.fromJson(response.data);
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoadingDetail = false;
      notifyListeners();
    }
  }

  // Lưu hoặc Bỏ lưu tin tuyển dụng
  Future<bool> toggleSaveJob(int jobId) async {
    try {
      // Toggle optimistic
      if (_selectedJobDetail?.id == jobId) {
        _selectedJobDetail!.isSaved = !_selectedJobDetail!.isSaved;
      }
      for (final j in _searchedJobs) {
        if (j.id == jobId) j.isSaved = !j.isSaved;
      }
      for (final j in _featuredJobs) {
        if (j.id == jobId) j.isSaved = !j.isSaved;
      }
      notifyListeners();

      await _apiClient.dio.post(ApiEndpoints.toggleSaveJob(jobId));
      return true;
    } catch (_) {
      // Rollback nếu lỗi
      if (_selectedJobDetail?.id == jobId) {
        _selectedJobDetail!.isSaved = !_selectedJobDetail!.isSaved;
      }
      notifyListeners();
      return false;
    }
  }

  // Danh sách công việc đã lưu
  Future<void> fetchSavedJobs() async {
    _isLoading = true;
    notifyListeners();

    try {
      final response = await _apiClient.dio.get(
        ApiEndpoints.savedJobs,
        queryParameters: {'page': 1, 'pageSize': 50},
      );

      if (response.statusCode == 200 && response.data != null) {
        final items = (response.data['items'] ?? []) as List<dynamic>;
        _savedJobs = items
            .map((e) => JobSummaryDto.fromJson(e as Map<String, dynamic>))
            .toList();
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
