import 'dart:math';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../core/network/paged_items.dart';
import '../models/job_model.dart';
import '../models/preference_model.dart';

class JobProvider extends ChangeNotifier {
  JobProvider({Dio? dio}) : _dioOverride = dio;

  final Dio? _dioOverride;
  Dio get _apiDio => _dioOverride ?? ApiClient().dio;

  List<JobSummaryDto> _featuredJobs = [];
  List<JobSummaryDto> _urgentJobs = [];
  List<MatchingJobDto> _matchingJobs = [];
  List<JobSummaryDto> _searchedJobs = [];
  List<JobSummaryDto> _savedJobs = [];
  List<CategoryOptionDto> _categories = [];
  final Set<int> _savedJobIds = {};
  final Set<int> _inFlightSaveIds = {};
  int _sessionEpoch = 0;

  JobDetailDto? _selectedJobDetail;

  bool _isLoadingFeatured = false;
  bool _isLoadingSearch = false;
  bool _isLoadingMore = false;
  bool _isLoadingSaved = false;
  int _savedRequest = 0;
  bool _isLoadingMatching = false;
  bool _isLoadingDetail = false;
  String? _errorMessage;
  String? _matchingError;
  String? _savedError;

  int _currentPage = 1;
  int _totalCount = 0;
  bool _hasNextPage = false;

  // Filter state (đồng bộ Website Jobs.tsx)
  String _searchKeyword = '';
  List<int> _selectedCategoryIds = [];
  String _provinceCode = '';
  String _districtCode = '';
  String _provinceName = '';
  String _districtName = '';
  num? _filterMinSalary;
  num? _filterMaxSalary;
  bool _filterUrgentOnly = false;
  bool _filterRemoteOnly = false;
  int? _filterJobType;
  double? _filterRadiusKm;
  double? _userLatitude;
  double? _userLongitude;
  String? _userLocationSource; // 'profile' | 'gps'
  String _sortBy = 'createdAt';

  // Getters
  List<JobSummaryDto> get featuredJobs => _featuredJobs;
  List<JobSummaryDto> get urgentJobs => _urgentJobs;
  List<MatchingJobDto> get matchingJobs => _matchingJobs;
  List<JobSummaryDto> get searchedJobs => _searchedJobs;
  List<JobSummaryDto> get savedJobs => _savedJobs;
  List<CategoryOptionDto> get categories => _categories;
  JobDetailDto? get selectedJobDetail => _selectedJobDetail;

  bool get isLoading => _isLoadingSearch || _isLoadingFeatured;
  bool get isLoadingFeatured => _isLoadingFeatured;
  bool get isLoadingSearch => _isLoadingSearch;
  bool get isLoadingMore => _isLoadingMore;
  bool get isLoadingSaved => _isLoadingSaved;
  bool get isLoadingMatching => _isLoadingMatching;
  bool get isLoadingDetail => _isLoadingDetail;
  String? get errorMessage => _errorMessage;
  String? get matchingError => _matchingError;
  String? get savedError => _savedError;

  int get totalCount => _totalCount;
  bool get hasNextPage => _hasNextPage;

  String get searchKeyword => _searchKeyword;
  List<int> get selectedCategoryIds => List.unmodifiable(_selectedCategoryIds);
  int? get selectedCategoryId =>
      _selectedCategoryIds.isEmpty ? null : _selectedCategoryIds.first;
  String get provinceCode => _provinceCode;
  String get districtCode => _districtCode;
  String get provinceName => _provinceName;
  String get districtName => _districtName;
  num? get filterMinSalary => _filterMinSalary;
  num? get filterMaxSalary => _filterMaxSalary;
  bool get filterUrgentOnly => _filterUrgentOnly;
  bool get filterRemoteOnly => _filterRemoteOnly;
  int? get filterJobType => _filterJobType;
  double? get filterRadiusKm => _filterRadiusKm;
  double? get userLatitude => _userLatitude;
  double? get userLongitude => _userLongitude;
  String? get userLocationSource => _userLocationSource;
  String get sortBy => _sortBy;

  bool isJobSaved(int jobId) => _savedJobIds.contains(jobId);

  int get activeFilterCount {
    int count = 0;
    if (_searchKeyword.isNotEmpty) count++;
    if (_provinceCode.isNotEmpty && _provinceCode != 'all' ||
        _districtCode.isNotEmpty) {
      count++;
    }
    count += _selectedCategoryIds.length;
    if ((_filterMinSalary ?? 0) > 0 || (_filterMaxSalary ?? 0) > 0) count++;
    if (_filterUrgentOnly) count++;
    if (_filterRemoteOnly) count++;
    if (_filterJobType != null && _filterJobType! > 0) count++;
    if (_filterRadiusKm != null && _filterRadiusKm! > 0) count++;
    return count;
  }

  void clearState() {
    _sessionEpoch++;
    _featuredJobs = [];
    _urgentJobs = [];
    _matchingJobs = [];
    _searchedJobs = [];
    _savedJobs = [];
    _savedJobIds.clear();
    _inFlightSaveIds.clear();
    _selectedJobDetail = null;
    _isLoadingFeatured = false;
    _isLoadingSearch = false;
    _isLoadingMore = false;
    _isLoadingSaved = false;
    _isLoadingMatching = false;
    _isLoadingDetail = false;
    _errorMessage = null;
    _matchingError = null;
    _savedError = null;
    _currentPage = 1;
    _totalCount = 0;
    _hasNextPage = false;
    _searchKeyword = '';
    _selectedCategoryIds = [];
    _provinceCode = '';
    _districtCode = '';
    _provinceName = '';
    _districtName = '';
    _filterMinSalary = null;
    _filterMaxSalary = null;
    _filterUrgentOnly = false;
    _filterRemoteOnly = false;
    _filterJobType = null;
    _filterRadiusKm = null;
    _userLatitude = null;
    _userLongitude = null;
    _userLocationSource = null;
    _sortBy = 'createdAt';
    notifyListeners();
  }

  void updateUserLocation(double lat, double lng, {String? source}) {
    _userLatitude = lat;
    _userLongitude = lng;
    if (source != null) {
      _userLocationSource = source;
    }
    notifyListeners();
  }

  /// Đồng bộ tọa độ đã lưu trong hồ sơ sinh viên vào bộ lọc tìm việc.
  /// Nếu người dùng chưa lấy GPS thiết bị (hoặc đang dùng nguồn hồ sơ, hoặc ép cập nhật),
  /// tọa độ hồ sơ sẽ được dùng làm tâm tính khoảng cách & lọc bán kính.
  void syncProfileLocation(double? lat, double? lng, {bool force = false}) {
    if (lat == null || lng == null || (lat == 0 && lng == 0)) return;
    final shouldApply = force ||
        _userLatitude == null ||
        _userLongitude == null ||
        _userLocationSource == 'profile';
    if (!shouldApply) return;
    if (_userLatitude == lat &&
        _userLongitude == lng &&
        _userLocationSource == 'profile') {
      return;
    }
    _userLatitude = lat;
    _userLongitude = lng;
    _userLocationSource = 'profile';
    notifyListeners();
  }

  void _syncSavedIdsFromJobs(Iterable<JobSummaryDto> jobs) {
    for (final j in jobs) {
      if (_inFlightSaveIds.contains(j.id)) {
        // Giữ trạng thái lạc quan cho job đang có thao tác lưu/bỏ lưu đang gửi lên server
        j.isSaved = _savedJobIds.contains(j.id);
      } else if (j.isSaved) {
        _savedJobIds.add(j.id);
      } else {
        // Tôn trọng trạng thái isSaved = false mới nhất từ server, không ghi đè ngược từ cache cũ
        _savedJobIds.remove(j.id);
      }
    }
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
    final epoch = _sessionEpoch;
    _isLoadingFeatured = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiDio.get(
        ApiEndpoints.featuredJobs,
        queryParameters: {'limit': 6},
      );
      if (epoch != _sessionEpoch) return;

      if (response.statusCode == 200 && response.data != null) {
        final list = response.data as List<dynamic>;
        _featuredJobs = list
            .map((e) => JobSummaryDto.fromJson(e as Map<String, dynamic>))
            .toList();
        _syncSavedIdsFromJobs(_featuredJobs);
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return;
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      if (epoch == _sessionEpoch) {
        _isLoadingFeatured = false;
        notifyListeners();
      }
    }
  }

  List<JobSummaryDto> _shuffledUrgentList(List<JobSummaryDto> list) {
    final copy = List<JobSummaryDto>.from(list);
    final rng = Random();
    for (int i = copy.length - 1; i > 0; i--) {
      final j = rng.nextInt(i + 1);
      final tmp = copy[i];
      copy[i] = copy[j];
      copy[j] = tmp;
    }
    return copy;
  }

  /// Xáo trộn ngẫu nhiên danh sách việc tuyển gấp (giống nút "Trộn ngẫu nhiên" trên Web)
  void shuffleUrgentJobs() {
    if (_urgentJobs.length <= 1) return;
    _urgentJobs = _shuffledUrgentList(_urgentJobs);
    notifyListeners();
  }

  /// Tải danh sách riêng việc tuyển gấp và xáo trộn ngẫu nhiên như Website Jobs.tsx
  Future<void> fetchUrgentJobs() async {
    final epoch = _sessionEpoch;
    try {
      final response = await _apiDio.get(
        ApiEndpoints.jobs,
        queryParameters: {
          'page': 1,
          'pageSize': 20,
          'urgent': true,
        },
      );
      if (epoch != _sessionEpoch) return;
      if (response.statusCode == 200 && response.data != null) {
        final items = (response.data['items'] ?? response.data) as List<dynamic>;
        final parsed = items
            .map((e) => JobSummaryDto.fromJson(e as Map<String, dynamic>))
            .where((j) => j.availableShiftsCount > 0)
            .toList();
        _urgentJobs = _shuffledUrgentList(parsed);
        _syncSavedIdsFromJobs(_urgentJobs);
        notifyListeners();
      }
    } catch (_) {}
  }

  /// Tải việc làm phù hợp nhất (Matching Engine)
  Future<void> fetchMatchingJobs() async {
    final epoch = _sessionEpoch;
    _isLoadingMatching = true;
    _matchingError = null;
    notifyListeners();

    try {
      final params = <String, dynamic>{'limit': 30};
      if (_userLatitude != null && _userLongitude != null) {
        params['lat'] = _userLatitude;
        params['lng'] = _userLongitude;
      }

      final response = await _apiDio.get(
        ApiEndpoints.matchingJobs,
        queryParameters: params,
      );
      if (epoch != _sessionEpoch) return;

      if (response.statusCode == 200 && response.data != null) {
        final list = response.data as List<dynamic>;
        _matchingJobs = list
            .map((e) => MatchingJobDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return;
      _matchingError = ApiClient.extractErrorMessage(e);
    } finally {
      if (epoch == _sessionEpoch) {
        _isLoadingMatching = false;
        notifyListeners();
      }
    }
  }

  Map<String, dynamic> _buildSearchParams({required int page}) {
    final Map<String, dynamic> params = {
      'page': page,
      'pageSize': 20,
      'sortBy': _sortBy,
      'sortOrder': _sortBy == 'distance' ? 'asc' : 'desc',
    };

    if (_searchKeyword.isNotEmpty) params['keyword'] = _searchKeyword;
    if (_provinceCode.isNotEmpty && _provinceCode != 'all') {
      params['provinceCode'] = _provinceCode;
    }
    if (_districtCode.isNotEmpty) {
      params['districtCode'] = _districtCode;
    }
    if (_provinceName.isNotEmpty) {
      params['provinceName'] = _provinceName;
    }
    if (_districtName.isNotEmpty) {
      params['districtName'] = _districtName;
    }
    if (_selectedCategoryIds.length == 1) {
      params['categoryId'] = _selectedCategoryIds.first;
    }
    if (_selectedCategoryIds.isNotEmpty) {
      params['categoryIds'] = _selectedCategoryIds;
      params['categories'] = _selectedCategoryIds.join(',');
    }
    if (_filterMinSalary != null && _filterMinSalary! > 0) {
      params['minSalary'] = _filterMinSalary;
    }
    if (_filterMaxSalary != null && _filterMaxSalary! > 0) {
      params['maxSalary'] = _filterMaxSalary;
    }
    if (_filterUrgentOnly) params['urgent'] = true;
    if (_filterRemoteOnly) params['isRemote'] = true;
    if (_filterJobType != null && _filterJobType! > 0) {
      params['jobType'] = _filterJobType;
    }

    if (_userLatitude != null && _userLongitude != null) {
      params['latitude'] = _userLatitude;
      params['longitude'] = _userLongitude;
      if (_filterRadiusKm != null && _filterRadiusKm! > 0) {
        params['radiusKm'] = _filterRadiusKm;
      }
    }
    return params;
  }

  Future<void> toggleCategoryFilter(int categoryId) {
    final next = List<int>.from(_selectedCategoryIds);
    if (next.contains(categoryId)) {
      next.remove(categoryId);
    } else {
      next.add(categoryId);
    }
    return searchJobs(categoryIds: next);
  }

  /// Tìm kiếm việc làm & Bộ lọc đa tiêu chí (đồng bộ Web Jobs.tsx)
  Future<void> searchJobs({
    String? keyword,
    int? categoryId,
    List<int>? categoryIds,
    String? provinceCode,
    String? districtCode,
    String? provinceName,
    String? districtName,
    num? minSalary,
    num? maxSalary,
    bool? urgentOnly,
    bool? remoteOnly,
    int? jobType,
    double? radiusKm,
    String? sortBy,
  }) async {
    if (keyword != null) _searchKeyword = keyword;
    if (categoryIds != null) {
      _selectedCategoryIds =
          categoryIds.where((id) => id > 0).toSet().toList();
    } else if (categoryId != null) {
      _selectedCategoryIds = categoryId <= 0 ? [] : [categoryId];
    }
    if (provinceCode != null) {
      _provinceCode = provinceCode == 'all' ? '' : provinceCode;
    }
    if (districtCode != null) _districtCode = districtCode;
    if (provinceName != null) _provinceName = provinceName;
    if (districtName != null) _districtName = districtName;
    if (minSalary != null) _filterMinSalary = minSalary <= 0 ? null : minSalary;
    if (maxSalary != null) _filterMaxSalary = maxSalary <= 0 ? null : maxSalary;
    if (urgentOnly != null) _filterUrgentOnly = urgentOnly;
    if (remoteOnly != null) _filterRemoteOnly = remoteOnly;
    if (jobType != null) {
      _filterJobType = jobType <= 0 ? null : jobType;
    }
    if (radiusKm != null) _filterRadiusKm = radiusKm <= 0 ? null : radiusKm;
    if (sortBy != null && sortBy.isNotEmpty) _sortBy = sortBy;

    final epoch = _sessionEpoch;
    _isLoadingSearch = true;
    _errorMessage = null;
    _currentPage = 1;
    notifyListeners();

    try {
      final response = await _apiDio.get(
        ApiEndpoints.jobs,
        queryParameters: _buildSearchParams(page: 1),
      );
      if (epoch != _sessionEpoch) return;

      if (response.statusCode == 200 && response.data != null) {
        final raw = response.data;
        final items =
            (raw is Map ? (raw['items'] ?? const []) : raw) as List<dynamic>;
        final parsed = items
            .map((e) => JobSummaryDto.fromJson(e as Map<String, dynamic>))
            .toList();
        parsed.sort((a, b) {
          if (a.urgent != b.urgent) return a.urgent ? -1 : 1;
          return 0;
        });
        _searchedJobs = parsed;
        _syncSavedIdsFromJobs(_searchedJobs);
        if (raw is Map<String, dynamic>) {
          _totalCount =
              (raw['totalCount'] as num?)?.toInt() ?? _searchedJobs.length;
          final totalPages = (raw['totalPages'] as num?)?.toInt() ?? 1;
          _hasNextPage =
              raw['hasNextPage'] == true || _currentPage < totalPages;
        } else {
          _totalCount = _searchedJobs.length;
          _hasNextPage = false;
        }
      }
    } catch (e) {
      if (epoch != _sessionEpoch) return;
      _errorMessage = ApiClient.extractErrorMessage(e);
      _searchedJobs = [];
      _totalCount = 0;
      _hasNextPage = false;
    } finally {
      if (epoch == _sessionEpoch) {
        _isLoadingSearch = false;
        notifyListeners();
      }
    }
  }

  /// Tải thêm trang tiếp theo cho danh sách tìm kiếm
  Future<void> loadMoreJobs() async {
    if (_isLoadingMore || _isLoadingSearch || !_hasNextPage) return;
    _isLoadingMore = true;
    notifyListeners();

    try {
      final nextPage = _currentPage + 1;
      final response = await _apiDio.get(
        ApiEndpoints.jobs,
        queryParameters: _buildSearchParams(page: nextPage),
      );

      if (response.statusCode == 200 && response.data != null) {
        final raw = response.data;
        final items =
            (raw is Map ? (raw['items'] ?? const []) : raw) as List<dynamic>;
        final more = items
            .map((e) => JobSummaryDto.fromJson(e as Map<String, dynamic>))
            .toList();
        _syncSavedIdsFromJobs(more);
        final existingIds = _searchedJobs.map((j) => j.id).toSet();
        for (final job in more) {
          if (existingIds.add(job.id)) {
            _searchedJobs.add(job);
          }
        }
        _currentPage = nextPage;
        if (raw is Map<String, dynamic>) {
          _totalCount =
              (raw['totalCount'] as num?)?.toInt() ?? _searchedJobs.length;
          final totalPages = (raw['totalPages'] as num?)?.toInt() ?? nextPage;
          _hasNextPage =
              raw['hasNextPage'] == true || _currentPage < totalPages;
        } else {
          _hasNextPage = false;
        }
      }
    } catch (_) {
      // Giữ nguyên danh sách hiện tại
    } finally {
      _isLoadingMore = false;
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
        if (_selectedJobDetail!.isSaved) {
          _savedJobIds.add(jobId);
        } else {
          _savedJobIds.remove(jobId);
        }
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    } finally {
      _isLoadingDetail = false;
      notifyListeners();
    }
  }

  /// Lấy việc làm cùng danh mục cho trang Chi tiết
  Future<List<JobSummaryDto>> fetchSimilarJobs({
    required int categoryId,
    required int excludeJobId,
  }) async {
    try {
      final response = await _apiDio.get(
        ApiEndpoints.jobs,
        queryParameters: {
          'categoryId': categoryId,
          'page': 1,
          'pageSize': 6,
        },
      );
      if (response.statusCode == 200 && response.data != null) {
        final raw = response.data;
        final items =
            (raw is Map ? (raw['items'] ?? const []) : raw) as List<dynamic>;
        final list = items
            .map((e) => JobSummaryDto.fromJson(e as Map<String, dynamic>))
            .where((j) => j.id != excludeJobId)
            .take(4)
            .toList();
        _syncSavedIdsFromJobs(list);
        return list;
      }
    } catch (_) {}
    return const [];
  }

  JobSummaryDto? _findJobSummaryById(int jobId) {
    for (final list in [_searchedJobs, _featuredJobs, _urgentJobs, _savedJobs]) {
      for (final j in list) {
        if (j.id == jobId) return j;
      }
    }
    for (final m in _matchingJobs) {
      if (m.jobId == jobId) return m.toJobSummary(isSaved: true);
    }
    if (_selectedJobDetail?.id == jobId) {
      final d = _selectedJobDetail!;
      return JobSummaryDto(
        id: d.id,
        title: d.title,
        companyName: d.recruiter.companyName,
        companyAvatarUrl: d.recruiter.avatarUrl,
        categoryId: d.categoryId,
        categoryName: d.categoryName,
        address: d.address,
        latitude: d.latitude,
        longitude: d.longitude,
        salaryPerHour: d.salaryPerHour,
        salaryType: d.salaryType,
        salary: d.salary,
        salaryDisplay: d.salaryDisplay,
        urgent: d.urgent,
        availableShiftsCount: d.shifts.length,
        isSaved: true,
        isCompanyVerified: d.recruiter.isVerified,
        verifiedEmployerType: d.recruiter.verifiedEmployerType,
        verificationBadgeLabel: d.recruiter.verificationBadgeLabel,
        jobType: d.jobType,
        isRemote: d.isRemote,
        deadline: d.deadline,
      );
    }
    return null;
  }

  void _setSavedFlag(int jobId, bool value) {
    if (value) {
      _savedJobIds.add(jobId);
    } else {
      _savedJobIds.remove(jobId);
    }
    if (_selectedJobDetail?.id == jobId) {
      _selectedJobDetail!.isSaved = value;
    }
    for (final j in _searchedJobs) {
      if (j.id == jobId) j.isSaved = value;
    }
    for (final j in _featuredJobs) {
      if (j.id == jobId) j.isSaved = value;
    }
    for (final j in _urgentJobs) {
      if (j.id == jobId) j.isSaved = value;
    }
    if (!value) {
      _savedJobs.removeWhere((j) => j.id == jobId);
    } else if (!_savedJobs.any((j) => j.id == jobId)) {
      final candidate = _findJobSummaryById(jobId);
      if (candidate != null) {
        _savedJobs.insert(0, candidate.copyWith(isSaved: true));
      }
    }
  }

  /// Lưu hoặc Bỏ lưu tin tuyển dụng (POST để lưu, DELETE để bỏ lưu theo SavedJobsController)
  Future<bool> toggleSaveJob(int jobId) async {
    final epoch = _sessionEpoch;
    final currentlySaved = _savedJobIds.contains(jobId) ||
        (_selectedJobDetail?.id == jobId && _selectedJobDetail!.isSaved) ||
        _searchedJobs.any((j) => j.id == jobId && j.isSaved) ||
        _featuredJobs.any((j) => j.id == jobId && j.isSaved) ||
        _urgentJobs.any((j) => j.id == jobId && j.isSaved) ||
        _savedJobs.any((j) => j.id == jobId);

    final previousSavedSnapshot = List<JobSummaryDto>.from(_savedJobs);
    final targetSaved = !currentlySaved;
    _inFlightSaveIds.add(jobId);
    _setSavedFlag(jobId, targetSaved);
    notifyListeners();

    try {
      if (targetSaved) {
        await _apiDio.post(ApiEndpoints.toggleSaveJob(jobId));
      } else {
        await _apiDio.delete(ApiEndpoints.toggleSaveJob(jobId));
      }
      if (epoch != _sessionEpoch) return false;
      return true;
    } catch (e) {
      if (epoch != _sessionEpoch) return false;
      _errorMessage = ApiClient.extractErrorMessage(e);
      _savedJobs = previousSavedSnapshot;
      _setSavedFlag(jobId, currentlySaved);
      if (currentlySaved) {
        _savedJobs = previousSavedSnapshot;
      }
      notifyListeners();
      return false;
    } finally {
      if (epoch == _sessionEpoch) {
        _inFlightSaveIds.remove(jobId);
      }
    }
  }

  /// Danh sách công việc đã lưu
  Future<void> fetchSavedJobs() async {
    final epoch = _sessionEpoch;
    final request = ++_savedRequest;
    bool current() => epoch == _sessionEpoch && request == _savedRequest;
    _isLoadingSaved = true;
    _savedError = null;
    notifyListeners();

    try {
      // Local search, categories and bookmark flags need all pages.
      final jobs = await readPagedItems<JobSummaryDto>(
        dio: _apiDio, path: ApiEndpoints.savedJobs, pageKey: 'page',
        current: current, id: (job) => job.id,
        parse: (entry) {
          final raw = Map<String, dynamic>.from(entry);
          raw['id'] ??= raw['jobId'];
          raw['isSaved'] ??= true;
          return JobSummaryDto.fromJson(raw);
        },
      );
      if (current() && jobs != null) {
        _savedJobs = jobs;
        _savedJobIds
          ..clear()
          ..addAll(_savedJobs.map((j) => j.id));
        for (final list in [_searchedJobs, _featuredJobs, _urgentJobs]) {
          for (final j in list) {
            j.isSaved = _savedJobIds.contains(j.id);
          }
        }
        if (_selectedJobDetail != null) {
          _selectedJobDetail!.isSaved =
              _savedJobIds.contains(_selectedJobDetail!.id);
        }
      }
    } catch (e) {
      if (!current()) return;
      _savedError = ApiClient.extractErrorMessage(e);
    } finally {
      if (current()) {
        _isLoadingSaved = false;
        notifyListeners();
      }
    }
  }

  void resetFilters() {
    _searchKeyword = '';
    _selectedCategoryIds = [];
    _provinceCode = '';
    _districtCode = '';
    _provinceName = '';
    _districtName = '';
    _filterMinSalary = null;
    _filterMaxSalary = null;
    _filterUrgentOnly = false;
    _filterRemoteOnly = false;
    _filterJobType = null;
    _filterRadiusKm = null;
    _sortBy = 'createdAt';
    notifyListeners();
    searchJobs();
  }
}
