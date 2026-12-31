import 'dart:async';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import 'package:geolocator/geolocator.dart';
import 'package:latlong2/latlong.dart';
import '../core/network/api_client.dart';
import '../core/services/administrative_service.dart';
import '../core/services/job_discovery_api.dart';
import '../core/services/location_service.dart';
import '../core/services/place_search_api.dart';
import '../core/utils/chosen_school.dart';
import '../core/utils/map_zoom_clusterer.dart';
import '../models/job_discovery_models.dart';
import '../models/job_model.dart';
import '../models/journey_models.dart';

enum MapCameraCommandType { moveTo, fitPoints }

class MapCameraCommand {
  final int nonce;
  final MapCameraCommandType type;
  final LatLng? center;
  final double? zoom;
  final List<LatLng> points;

  const MapCameraCommand({
    required this.nonce,
    required this.type,
    this.center,
    this.zoom,
    this.points = const [],
  });
}

const String defaultJourneyDepartTime = '17:15';

/// Một gợi ý trong ô nhập trường.
class SchoolSuggestion {
  final JourneyOriginDraft school;
  final String detail;

  const SchoolSuggestion(this.school, this.detail);
}

final RegExp _schoolName = RegExp(
    r'^(trường|đại học|học viện|cao đẳng|đh )',
    caseSensitive: false,
    unicode: true);

class JobMapDiscoveryProvider extends ChangeNotifier {
  final JobDiscoveryApi _api;
  final SequencedRequestTracker _searchTracker = SequencedRequestTracker();
  final SequencedRequestTracker _pinTracker = SequencedRequestTracker();
  final SequencedRequestTracker _journeyTracker = SequencedRequestTracker();
  final SequencedRequestTracker _refTracker = SequencedRequestTracker();
  final SequencedRequestTracker _areaCountTracker = SequencedRequestTracker();

  JobMapDiscoveryProvider({JobDiscoveryApi? api, PlaceSearch? placeSearch})
      : _api = api ?? JobDiscoveryApi(),
        _placeSearch = placeSearch ?? searchTrackAsiaPlaces {
    // Không điền sẵn trường nào: chỉ dùng trường người dùng đã tự chọn.
    _journeyOrigin = ChosenSchool.value;
    _schoolCenter = ChosenSchool.value;
  }

  final PlaceSearch _placeSearch;

  /// Tâm "Quanh trường".
  JourneyOriginDraft? _schoolCenter;

  /// Gợi ý trường: danh mục của hệ thống trước, sau đó tới tìm địa điểm.
  Stream<List<SchoolSuggestion>> searchSchools(String query) async* {
    var found = <SchoolSuggestion>[];
    try {
      final areas = await _api.getReferenceAreas(query: query);
      found = [
        for (final campus in areas.campuses.take(6))
          SchoolSuggestion(_campusSchool(campus), campus.address),
      ];
    } catch (_) {
      // Danh mục lỗi thì vẫn còn gợi ý địa điểm.
    }
    yield found;
    try {
      final places = await _placeSearch(query);
      final seen = {for (final item in found) item.school.label.toLowerCase()};
      // Dịch vụ trả cả xã, đường, cửa hàng: đưa địa điểm tên là trường lên trước.
      final ranked = [
        ...places.where((place) => _schoolName.hasMatch(place.name)),
        ...places.where((place) => !_schoolName.hasMatch(place.name)),
      ];
      yield [
        ...found,
        for (final place in ranked)
          if (seen.add(place.name.toLowerCase()))
            SchoolSuggestion(
              JourneyOriginDraft(
                latitude: place.latitude,
                longitude: place.longitude,
                label: place.name,
                source: 'campus',
              ),
              place.label,
            ),
      ];
    } catch (_) {
      // Không gọi được dịch vụ thì giữ gợi ý từ danh mục.
    }
  }

  JourneyOriginDraft _campusSchool(CampusReferenceDto campus) =>
      JourneyOriginDraft(
        latitude: campus.latitude,
        longitude: campus.longitude,
        label: campus.shortLabel,
        source: 'campus',
      );

  /// Chọn trường làm điểm đi: bản đồ dời tới, đang có kết quả thì tính lại ngay.
  void chooseSchoolOrigin(JourneyOriginDraft school) {
    ChosenSchool.value = school;
    _schoolCenter = school;
    final hadResult = _journeyResult != null;
    _emitMoveCamera(LatLng(school.latitude, school.longitude), 14.8);
    setJourneyOrigin(school);
    if (hadResult) evaluateJourneyNow();
  }

  /// Chọn trường là điểm đến sau ca.
  void chooseSchoolDestination(JourneyOriginDraft school) {
    final draft = _journeyAfterShift;
    if (draft == null) return;
    ChosenSchool.value = school;
    final hadResult = _journeyResult != null;
    updateJourneyAfterShift(draft.copyWith(destination: school));
    if (hadResult) evaluateJourneyNow();
  }

  // --- Map & Camera ---
  String _mapProvider = 'google'; // 'google' mặc định | 'trackasia'
  String get mapProvider => _mapProvider;

  double _currentZoom = 11.8;
  double get currentZoom => _currentZoom;

  int _cameraNonce = 0;
  MapCameraCommand? _cameraCommand;
  MapCameraCommand? get cameraCommand => _cameraCommand;

  // --- Geo Scope ---
  JobDiscoveryGeoMode _geoMode = JobDiscoveryGeoMode.adminArea;
  JobDiscoveryGeoMode get geoMode => _geoMode;

  ViewportBoundsDto? _appliedViewport;
  ViewportBoundsDto? _pendingViewport;
  ViewportBoundsDto? get pendingViewport => _pendingViewport;

  String _originKind = 'campus'; // 'campus' | 'home' | 'gps'
  String get originKind => _originKind;

  double _radiusKm = 3.0;
  double get radiusKm => _radiusKm;

  ({double latitude, double longitude, String label})? _homeOrigin;
  ({double latitude, double longitude, String label})? get homeOrigin =>
      _homeOrigin;

  ({double latitude, double longitude, String label})? _gpsOrigin;
  ({double latitude, double longitude, String label})? get gpsOrigin =>
      _gpsOrigin;

  bool _locatingOrigin = false;
  bool get locatingOrigin => _locatingOrigin;

  String? _originNotice;
  String? get originNotice => _originNotice;

  bool _permissionDeniedForever = false;
  bool get permissionDeniedForever => _permissionDeniedForever;

  // --- Map picking modes ---
  bool _pickingHomeOnMap = false;
  bool get pickingHomeOnMap => _pickingHomeOnMap;

  bool _pickingJourneyOriginOnMap = false;
  bool get pickingJourneyOriginOnMap => _pickingJourneyOriginOnMap;

  bool _pickingJourneyDestinationOnMap = false;
  bool get pickingJourneyDestinationOnMap => _pickingJourneyDestinationOnMap;

  bool get isPickingPointOnMap =>
      _pickingHomeOnMap ||
      _pickingJourneyOriginOnMap ||
      _pickingJourneyDestinationOnMap;

  // --- Filters ---
  String _keyword = '';
  String get keyword => _keyword;

  String _provinceCode = '01'; // Mặc định Hà Nội giống Web
  String get provinceCode => _provinceCode;

  String _wardCode = '';
  String get wardCode => _wardCode;

  String _districtName = '';
  String get districtName => _districtName;

  String _legacyDistrictCode = '';
  String get legacyDistrictCode => _legacyDistrictCode;

  String _legacyDistrictName = '';
  String get legacyDistrictName => _legacyDistrictName;

  int _categoryId = 0;
  int get categoryId => _categoryId;

  bool _onlyUrgent = false;
  bool get onlyUrgent => _onlyUrgent;

  bool _onlyEvening = false;
  bool get onlyEvening => _onlyEvening;

  String _pay = ''; // '' | 'low' | 'mid' | 'high'
  String get pay => _pay;

  String _jobKind = ''; // '' | '1' | '2' | '3'
  String get jobKind => _jobKind;

  String _sortBy = 'createdAt'; // 'createdAt' | 'salary'
  String get sortBy => _sortBy;

  bool _onlyRequiredJourney = false;
  bool get onlyRequiredJourney => _onlyRequiredJourney;

  int _page = 1;
  int get page => _page;
  static const int pageSize = 20;

  int _totalPages = 1;
  int get totalPages => _totalPages;

  // --- Reference data ---
  List<CampusReferenceDto> _campuses = defaultFallbackCampuses;
  List<CampusReferenceDto> get campuses => _campuses;

  List<WardReferenceDto> _suggestedWards = const [];
  List<WardReferenceDto> get suggestedWards => _suggestedWards;

  List<LegacyDistrictReferenceDto> _suggestedLegacyDistricts = const [];
  List<LegacyDistrictReferenceDto> get suggestedLegacyDistricts =>
      _suggestedLegacyDistricts;

  String _areaCountLevel = 'legacyDistrict'; // 'legacyDistrict' | 'ward'
  String get areaCountLevel => _areaCountLevel;

  List<AreaCountItemDto> _areaCounts = const [];
  List<AreaCountItemDto> get areaCounts => _areaCounts;

  // --- Discovery Result ---
  String _responseMode = 'points';
  String get responseMode => _responseMode;

  AppliedDiscoveryScopeDto _appliedScope = const AppliedDiscoveryScopeDto(
    geoMode: JobDiscoveryGeoMode.adminArea,
    scopeLabel: 'Hà Nội',
  );
  AppliedDiscoveryScopeDto get appliedScope => _appliedScope;

  JobDiscoveryTotalsDto _totals = const JobDiscoveryTotalsDto();
  JobDiscoveryTotalsDto get totals => _totals;

  List<MapLocationPinDto> _locations = const [];
  List<MapLocationPinDto> get locations => _locations;

  List<MapGridCellDto> _gridCells = const [];
  List<MapGridCellDto> get gridCells => _gridCells;

  List<JobSummaryDto> _listItems = const [];
  List<JobSummaryDto> get listItems => _listItems;

  bool _searching = false;
  bool get searching => _searching;

  String? _searchError;
  String? get searchError => _searchError;

  // --- Pin Detail ---
  String? _selectedLocationKey;
  String? get selectedLocationKey => _selectedLocationKey;

  GetLocationJobsResponse? _selectedPinDetail;
  GetLocationJobsResponse? get selectedPinDetail => _selectedPinDetail;

  bool _loadingPinDetail = false;
  bool get loadingPinDetail => _loadingPinDetail;

  String? _pinDetailError;
  String? get pinDetailError => _pinDetailError;

  // --- Journey Planner ---
  JourneyOriginDraft? _journeyOrigin;
  JourneyOriginDraft? get journeyOrigin => _journeyOrigin;
  JourneyOriginDraft? _journeyOneLegOriginBackup;

  JourneyAfterShiftDraft? _journeyAfterShift;
  JourneyAfterShiftDraft? get journeyAfterShift => _journeyAfterShift;

  JourneyJobEvaluationDto? _journeyLinkedJob;
  JourneyJobEvaluationDto? get journeyLinkedJob => _journeyLinkedJob;

  String _journeyWorkDate = defaultLocalDateIso();
  String get journeyWorkDate => _journeyWorkDate;

  String _journeyDepartTime = defaultJourneyDepartTime;
  String get journeyDepartTime => _journeyDepartTime;

  /// Người dùng đã tự chọn giờ đi thì không còn gợi ý theo thời khóa biểu nữa.
  bool _journeyDepartTimeTouched = false;
  bool get journeyDepartTimeTouched => _journeyDepartTimeTouched;
  int _journeyClearNonce = 0;

  /// Những gì làm đường đi đổi. Không gồm vùng bản đồ và bộ lọc.
  String get journeyRouteInputs {
    final o = _journeyOrigin;
    final a = _journeyAfterShift;
    return '${o?.latitude},${o?.longitude}|$_journeyWorkDate|$_journeyDepartTime|'
        '$_journeyTravelMode|$_journeyBufferMinutes|${a?.direction}|'
        '${a?.destination?.latitude},${a?.destination?.longitude}|'
        '${a?.mustArriveByAt}|${a?.homeBy}|${a?.deadlineMode}|${a?.bufferMinutes}|'
        '$_journeyClearNonce';
  }

  String? get journeyDeadline => resolveJourneyDeadline(
        _journeyWorkDate,
        _journeyDepartTime,
        _journeyAfterShift?.mustArriveByAt ?? '',
      );

  String? get journeyDeadlineError {
    final deadline = journeyDeadline;
    if (deadline == null) return null;
    final departure =
        '${_journeyWorkDate}T${normalizeDepartTimeToApi(_journeyDepartTime)}';
    if (deadline.compareTo(departure) <= 0) {
      return 'Hạn đến phải sau giờ xuất phát. Hãy chọn ngày hôm sau hoặc đổi giờ đến.';
    }
    return null;
  }

  void setJourneyDeadline(String hhmm, {String? date}) {
    final draft = _journeyAfterShift;
    if (draft == null) return;
    final deadline = date == null
        ? resolveJourneyDeadline(_journeyWorkDate, _journeyDepartTime, hhmm)
        : '${date}T${normalizeDepartTimeToApi(hhmm)}';
    updateJourneyAfterShift(draft.copyWith(mustArriveByAt: deadline ?? ''));
  }

  String _journeyTravelMode = 'moto'; // 'moto' | 'walk'
  String get journeyTravelMode => _journeyTravelMode;

  int _journeyBufferMinutes = 10;
  int get journeyBufferMinutes => _journeyBufferMinutes;

  bool _journeyEvaluating = false;
  bool get journeyEvaluating => _journeyEvaluating;

  String? _journeyError;
  String? get journeyError => _journeyError;

  EvaluateJourneyResponse? _journeyResult;
  EvaluateJourneyResponse? get journeyResult => _journeyResult;
  String _journeyEvalSig = '';

  Timer? _searchDebounce;
  bool _disposed = false;

  // --- Derived getters ---
  RadiusCenterDto? get activeRadiusCenter {
    if (_geoMode != JobDiscoveryGeoMode.radius) return null;
    if (_originKind == 'campus' && _schoolCenter != null) {
      return RadiusCenterDto(
        latitude: _schoolCenter!.latitude,
        longitude: _schoolCenter!.longitude,
        radiusKm: _radiusKm,
        centerLabel: _schoolCenter!.label,
        originKind: 'campus',
      );
    }
    if (_originKind == 'home' && _homeOrigin != null) {
      return RadiusCenterDto(
        latitude: _homeOrigin!.latitude,
        longitude: _homeOrigin!.longitude,
        radiusKm: _radiusKm,
        centerLabel: _homeOrigin!.label,
        originKind: 'home',
      );
    }
    if (_originKind == 'gps' && _gpsOrigin != null) {
      return RadiusCenterDto(
        latitude: _gpsOrigin!.latitude,
        longitude: _gpsOrigin!.longitude,
        radiusKm: _radiusKm,
        centerLabel: _gpsOrigin!.label,
        originKind: 'gps',
      );
    }
    return null;
  }

  JourneyOriginDraft? get fallbackJourneyOrigin {
    final rc = activeRadiusCenter;
    if (rc != null) {
      return JourneyOriginDraft(
        latitude: rc.latitude,
        longitude: rc.longitude,
        label: rc.centerLabel ?? 'Tâm tìm kiếm đang chọn',
        source: rc.originKind == 'campus' ? 'campus' : 'radius',
      );
    }
    return ChosenSchool.value;
  }

  JourneyOriginDraft? get journeyHomeDraft {
    if (_homeOrigin == null) return null;
    return JourneyOriginDraft(
      latitude: _homeOrigin!.latitude,
      longitude: _homeOrigin!.longitude,
      label: 'Nhà/Trọ đã chọn',
      source: 'map-pin',
    );
  }

  bool get hasCustomScope =>
      _geoMode == JobDiscoveryGeoMode.radius ||
      _geoMode == JobDiscoveryGeoMode.viewport ||
      _wardCode.isNotEmpty ||
      _legacyDistrictCode.isNotEmpty;

  int get activeFilterCount {
    int count = 0;
    if (_keyword.trim().isNotEmpty) count++;
    if (_categoryId > 0) count++;
    if (_onlyUrgent) count++;
    if (_onlyEvening) count++;
    if (_pay.isNotEmpty) count++;
    if (_jobKind.isNotEmpty) count++;
    if (_wardCode.isNotEmpty || _legacyDistrictCode.isNotEmpty) count++;
    return count;
  }

  String _currentJourneySignature() {
    final o = _journeyOrigin;
    final a = _journeyAfterShift;
    return '${_appliedScope.scopeLabel}|$_keyword|$_categoryId|$_onlyUrgent|'
        '$_onlyEvening|$_pay|$_jobKind|$_provinceCode|$_wardCode|$_legacyDistrictCode|'
        '${o?.latitude.toStringAsFixed(5)},${o?.longitude.toStringAsFixed(5)}|'
        '$_journeyWorkDate|$_journeyDepartTime|$_journeyTravelMode|$_journeyBufferMinutes|'
        '${a?.direction}|${a?.destination?.latitude},${a?.destination?.longitude}|'
        '${a?.mustArriveByAt}|${a?.homeBy}|${a?.deadlineMode}|${a?.bufferMinutes}';
  }

  bool get journeyIsStale =>
      _journeyResult != null && _journeyEvalSig != _currentJourneySignature();

  bool get isJourneyActive => _journeyResult != null && !journeyIsStale;

  Map<int, JourneyJobEvaluationDto> get journeyEvaluationMap {
    if (!isJourneyActive) return const {};
    return {for (final item in _journeyResult!.results) item.jobId: item};
  }

  JourneyVerdictCounts get journeyVerdictCounts => isJourneyActive
      ? summarizeJourneyVerdicts(_journeyResult!.results)
      : const JourneyVerdictCounts();

  bool get showJourneyLink =>
      _journeyLinkedJob != null &&
      _journeyOrigin != null &&
      _journeyAfterShift?.destination != null &&
      isJourneyActive &&
      _journeyLinkedJob!.latitude != null &&
      _journeyLinkedJob!.longitude != null;

  bool get hasMultiJobPinSelected =>
      _selectedLocationKey != null &&
      _selectedPinDetail != null &&
      _selectedPinDetail!.jobCount > 1;

  bool get hasSingleJobPinSelected =>
      _selectedLocationKey != null &&
      _selectedPinDetail != null &&
      _selectedPinDetail!.jobCount == 1 &&
      _selectedPinDetail!.items.isNotEmpty;

  List<JobSummaryDto> get displayedSheetItems {
    final base = hasMultiJobPinSelected ? _selectedPinDetail!.items : _listItems;
    if (!_onlyRequiredJourney || !isJourneyActive || _journeyResult?.afterShift == null) {
      return base;
    }
    final evalMap = journeyEvaluationMap;
    return base.where((job) {
      final ev = evalMap[job.id];
      if (ev == null) return false;
      return ev.occurrences.any((o) => o.afterShift?.meetsRequiredConstraints == true);
    }).toList();
  }

  List<int> get journeyCandidateJobIds {
    final ordered = <int>[];
    final seen = <int>{};
    void add(int id) {
      if (id > 0 && seen.add(id)) ordered.add(id);
    }

    if (_selectedPinDetail != null) {
      for (final j in _selectedPinDetail!.items) {
        add(j.id);
      }
    }
    for (final j in _listItems) {
      add(j.id);
    }
    for (final loc in _locations) {
      for (final p in loc.previewJobs) {
        add(p.jobId);
      }
    }
    return ordered.take(120).toList();
  }

  JobDiscoveryFilterDto buildFilterDto() {
    final prov = AdministrativeService.instance.getProvinceByCode(_provinceCode);
    final minSalary = _pay == 'mid'
        ? 25000
        : _pay == 'high'
            ? 40000
            : null;
    final maxSalary = _pay == 'low'
        ? 25000
        : _pay == 'mid'
            ? 40000
            : null;
    return JobDiscoveryFilterDto(
      keyword: _keyword.trim().isEmpty ? null : _keyword.trim(),
      categoryIds: _categoryId > 0 ? [_categoryId] : null,
      jobType: _jobKind.isNotEmpty ? int.tryParse(_jobKind) : null,
      urgent: _onlyUrgent ? true : null,
      minSalary: minSalary,
      maxSalary: maxSalary,
      startTime: _onlyEvening ? '17:30:00' : null,
      endTime: _onlyEvening ? '23:59:59' : null,
      provinceCode:
          (_provinceCode.isEmpty || _provinceCode == 'all') ? null : _provinceCode,
      provinceName: prov?.name,
      wardCode: _legacyDistrictCode.isNotEmpty
          ? null
          : (_wardCode.isEmpty ? null : _wardCode),
      districtName: _legacyDistrictCode.isNotEmpty
          ? null
          : (_districtName.isEmpty ? null : _districtName),
      legacyDistrictCode:
          _legacyDistrictCode.isEmpty ? null : _legacyDistrictCode,
      legacyDistrictName:
          _legacyDistrictCode.isEmpty ? null : _legacyDistrictName,
    );
  }

  // --- Initialization ---
  Future<void> initialize({
    String? initialKeyword,
    int? initialCategoryId,
    bool initialUrgentOnly = false,
    String? initialProvinceCode,
    bool autoTriggerGps = false,
  }) async {
    await AdministrativeService.instance.loadProvinces();
    if (initialKeyword != null && initialKeyword.trim().isNotEmpty) {
      _keyword = initialKeyword.trim();
    }
    if (initialCategoryId != null && initialCategoryId > 0) {
      _categoryId = initialCategoryId;
    }
    _onlyUrgent = initialUrgentOnly;
    if (initialProvinceCode != null && initialProvinceCode.isNotEmpty) {
      _provinceCode = initialProvinceCode;
    }

    unawaited(_loadReferenceAreas());
    unawaited(_loadAreaCounts());

    if (autoTriggerGps) {
      await triggerGps();
      if (_geoMode != JobDiscoveryGeoMode.radius) {
        await executeSearch(includeMapFeatures: true, fitToPins: true);
      }
    } else {
      await executeSearch(includeMapFeatures: true, fitToPins: true);
    }
  }

  // --- Camera helpers ---
  void _emitMoveCamera(LatLng center, double zoom) {
    _cameraNonce += 1;
    _cameraCommand = MapCameraCommand(
      nonce: _cameraNonce,
      type: MapCameraCommandType.moveTo,
      center: center,
      zoom: zoom,
    );
  }

  void _emitFitPoints(List<LatLng> points) {
    if (points.isEmpty) return;
    _cameraNonce += 1;
    _cameraCommand = MapCameraCommand(
      nonce: _cameraNonce,
      type: MapCameraCommandType.fitPoints,
      points: points,
    );
  }

  void toggleMapProvider() {
    _mapProvider = _mapProvider == 'google' ? 'trackasia' : 'google';
    _safeNotify();
  }

  void onCameraChanged(double zoom, ViewportBoundsDto? movedByUserBounds) {
    _currentZoom = zoom;
    if (movedByUserBounds != null) {
      _pendingViewport = movedByUserBounds;
      _safeNotify();
    }
  }

  // --- Search Execution ---
  Future<void> executeSearch({
    bool includeMapFeatures = true,
    bool fitToPins = false,
  }) async {
    if (_geoMode == JobDiscoveryGeoMode.radius && activeRadiusCenter == null) {
      _searching = false;
      _safeNotify();
      return;
    }

    final req = _searchTracker.begin();
    _searching = true;
    _searchError = null;
    _safeNotify();

    try {
      final res = await _api.search(
        geoMode: _geoMode,
        viewport: _geoMode == JobDiscoveryGeoMode.viewport
            ? _appliedViewport
            : null,
        radiusCenter:
            _geoMode == JobDiscoveryGeoMode.radius ? activeRadiusCenter : null,
        filters: buildFilterDto(),
        zoom: _currentZoom,
        sortBy: _sortBy,
        sortOrder: 'desc',
        page: _page,
        pageSize: pageSize,
        includeMapFeatures: includeMapFeatures,
        cancelToken: req.cancelToken,
      );
      if (!_searchTracker.isCurrent(req.seq)) return;

      _responseMode = res.mode == 'grid' ? 'grid' : 'points';
      _appliedScope = res.appliedScope;
      _totals = res.totals;
      _listItems = res.listPage.items;
      _totalPages = res.listPage.totalPages;

      if (_responseMode == 'grid') {
        if (res.grid != null) {
          _gridCells = res.grid!;
        }
        _locations = const [];
      } else {
        _gridCells = const [];
        if (res.locations != null) {
          _locations = res.locations!;
          if (fitToPins &&
              _geoMode == JobDiscoveryGeoMode.adminArea &&
              _locations.isNotEmpty) {
            if (_locations.length == 1) {
              _emitMoveCamera(
                LatLng(_locations.first.latitude, _locations.first.longitude),
                14.8,
              );
            } else {
              _emitFitPoints(
                _locations
                    .map((l) => LatLng(l.latitude, l.longitude))
                    .toList(growable: false),
              );
            }
          }
        }
      }

      if (_selectedLocationKey != null) {
        final stillExists =
            _locations.any((l) => l.locationKey == _selectedLocationKey);
        if (!stillExists) {
          _selectedLocationKey = null;
          _selectedPinDetail = null;
        }
      }
    } on DioException catch (e) {
      if (e.type == DioExceptionType.cancel || !_searchTracker.isCurrent(req.seq)) {
        return;
      }
      _searchError = 'Không thể tải dữ liệu việc làm trên bản đồ. Vui lòng thử lại.';
    } catch (_) {
      if (!_searchTracker.isCurrent(req.seq)) return;
      _searchError = 'Không thể tải dữ liệu việc làm trên bản đồ.';
    } finally {
      if (_searchTracker.isCurrent(req.seq)) {
        _searching = false;
        _safeNotify();
      }
    }
  }

  Future<void> _loadReferenceAreas({String? query}) async {
    final req = _refTracker.begin();
    final prov =
        (_provinceCode.isEmpty || _provinceCode == 'all') ? '01' : _provinceCode;
    try {
      final res = await _api.getReferenceAreas(
        provinceCode: prov,
        query: query,
        cancelToken: req.cancelToken,
      );
      if (!_refTracker.isCurrent(req.seq)) return;
      if (res.campuses.isNotEmpty && (query == null || query.trim().isEmpty)) {
        _campuses = res.campuses;
      }
      _suggestedWards = res.wards;
      _suggestedLegacyDistricts = res.legacyDistricts;
      _safeNotify();
    } catch (_) {
      // Giữ danh mục fallback khi lỗi mạng
    }
  }

  Future<void> _loadAreaCounts() async {
    if (_geoMode != JobDiscoveryGeoMode.adminArea) return;
    final req = _areaCountTracker.begin();
    final prov =
        (_provinceCode.isEmpty || _provinceCode == 'all') ? '01' : _provinceCode;
    try {
      final res = await _api.getAreaCounts(
        provinceCode: prov,
        level: _areaCountLevel,
        filters: buildFilterDto(),
        cancelToken: req.cancelToken,
      );
      if (!_areaCountTracker.isCurrent(req.seq)) return;
      _areaCounts = res.items;
      _safeNotify();
    } catch (_) {
      if (_areaCountTracker.isCurrent(req.seq)) {
        _areaCounts = const [];
        _safeNotify();
      }
    }
  }

  // --- Scope & Filter Actions ---
  void updateKeyword(String value) {
    _keyword = value;
    _page = 1;
    _safeNotify();

    _searchDebounce?.cancel();
    _searchDebounce = Timer(const Duration(milliseconds: 300), () {
      unawaited(_loadReferenceAreas(query: _keyword));
      unawaited(_loadAreaCounts());
      unawaited(executeSearch(includeMapFeatures: true));
    });
  }

  void setAreaCountLevel(String level) {
    if (_areaCountLevel == level) return;
    _areaCountLevel = level;
    _safeNotify();
    unawaited(_loadAreaCounts());
  }

  Future<void> selectProvince(String code) async {
    _provinceCode = code;
    _wardCode = '';
    _districtName = '';
    _legacyDistrictCode = '';
    _legacyDistrictName = '';
    _geoMode = JobDiscoveryGeoMode.adminArea;
    _appliedViewport = null;
    _pendingViewport = null;
    _selectedLocationKey = null;
    _selectedPinDetail = null;
    _page = 1;
    final cam = resolveProvinceCamera(code);
    _emitMoveCamera(cam.center, cam.zoom);
    _safeNotify();

    unawaited(_loadReferenceAreas());
    unawaited(_loadAreaCounts());
    await executeSearch(includeMapFeatures: true, fitToPins: true);
  }

  Future<void> selectAdminArea(AdminAreaSelection sel) async {
    _keyword = '';
    _provinceCode = sel.provinceCode.isEmpty ? '01' : sel.provinceCode;
    if (sel.legacyDistrictCode != null && sel.legacyDistrictCode!.isNotEmpty) {
      _legacyDistrictCode = sel.legacyDistrictCode!;
      _legacyDistrictName = sel.legacyDistrictName ?? '';
      _wardCode = '';
      _districtName = '';
    } else if (sel.wardCode != null && sel.wardCode!.isNotEmpty) {
      _wardCode = sel.wardCode!;
      _districtName = sel.wardName ?? '';
      _legacyDistrictCode = '';
      _legacyDistrictName = '';
    } else {
      _wardCode = '';
      _districtName = '';
      _legacyDistrictCode = '';
      _legacyDistrictName = '';
    }

    _geoMode = JobDiscoveryGeoMode.adminArea;
    _appliedViewport = null;
    _pendingViewport = null;
    _pickingHomeOnMap = false;
    _selectedLocationKey = null;
    _selectedPinDetail = null;
    _originNotice = null;
    _page = 1;
    _safeNotify();

    unawaited(_loadReferenceAreas());
    unawaited(_loadAreaCounts());
    await executeSearch(includeMapFeatures: true, fitToPins: true);
  }

  Future<void> resetScopeToProvince() async {
    await selectAdminArea(
      AdminAreaSelection(
        provinceCode: (_provinceCode.isEmpty || _provinceCode == 'all')
            ? '01'
            : _provinceCode,
      ),
    );
  }

  Future<void> selectCampus(String campusCode, {double? radiusKm}) async {
    final campus = _campuses.where((c) => c.code == campusCode).firstOrNull;
    if (campus == null) return;
    await selectSchoolArea(_campusSchool(campus), radiusKm: radiusKm);
  }

  /// Xem việc quanh một trường.
  Future<void> selectSchoolArea(JourneyOriginDraft school,
      {double? radiusKm}) async {
    _keyword = '';
    ChosenSchool.value = school;
    _schoolCenter = school;
    _originKind = 'campus';
    if (radiusKm != null) _radiusKm = radiusKm;
    _geoMode = JobDiscoveryGeoMode.radius;
    _appliedViewport = null;
    _pendingViewport = null;
    _pickingHomeOnMap = false;
    _selectedLocationKey = null;
    _selectedPinDetail = null;
    _originNotice = null;
    _page = 1;

    final rc = activeRadiusCenter;
    if (rc != null) {
      _emitMoveCamera(
        LatLng(rc.latitude, rc.longitude),
        resolveRadiusZoom(rc.radiusKm),
      );
      if (_journeyAfterShift == null && _journeyOrigin?.source != 'map-pin') {
        _journeyOrigin = fallbackJourneyOrigin;
      }
    }
    _safeNotify();
    await executeSearch(includeMapFeatures: true);
  }

  Future<void> setRadiusKm(double km) async {
    _radiusKm = km;
    _page = 1;
    final rc = activeRadiusCenter;
    if (rc != null) {
      _emitMoveCamera(
        LatLng(rc.latitude, rc.longitude),
        resolveRadiusZoom(rc.radiusKm),
      );
    }
    _safeNotify();
    await executeSearch(includeMapFeatures: true);
  }

  Future<void> triggerGps() async {
    _locatingOrigin = true;
    _originNotice = null;
    _permissionDeniedForever = false;
    _safeNotify();

    try {
      final enabled = await Geolocator.isLocationServiceEnabled();
      if (!enabled) {
        _originNotice =
            'Dịch vụ vị trí (GPS) đang tắt. Vui lòng bật GPS trên điện thoại hoặc chọn Chấm vị trí trên bản đồ.';
        _locatingOrigin = false;
        _safeNotify();
        return;
      }

      var permission = await Geolocator.checkPermission();
      if (permission == LocationPermission.denied) {
        permission = await Geolocator.requestPermission();
      }
      if (permission == LocationPermission.denied) {
        _originNotice =
            'Bạn chưa cấp quyền vị trí. Hãy cấp quyền hoặc chấm vị trí Nhà/Trọ trực tiếp trên bản đồ.';
        _locatingOrigin = false;
        _safeNotify();
        return;
      }
      if (permission == LocationPermission.deniedForever) {
        _permissionDeniedForever = true;
        _originNotice =
            'Quyền vị trí bị tắt vĩnh viễn trong Cài đặt ứng dụng. Bấm "Mở Cài đặt" để bật lại GPS.';
        _locatingOrigin = false;
        _safeNotify();
        return;
      }

      final pos = await LocationService().getCurrentPosition();
      if (pos == null) {
        _originNotice =
            'Không xác định được tọa độ GPS lúc này. Hãy thử lại hoặc chọn trường ĐH gần bạn.';
        _locatingOrigin = false;
        _safeNotify();
        return;
      }

      final lat = double.parse(pos.latitude.toStringAsFixed(5));
      final lng = double.parse(pos.longitude.toStringAsFixed(5));
      _gpsOrigin = (
        latitude: lat,
        longitude: lng,
        label: 'Vị trí hiện tại của bạn',
      );
      _originKind = 'gps';
      _geoMode = JobDiscoveryGeoMode.radius;
      _pickingHomeOnMap = false;
      _appliedViewport = null;
      _pendingViewport = null;
      _selectedLocationKey = null;
      _selectedPinDetail = null;
      _page = 1;
      _locatingOrigin = false;

      if (_journeyAfterShift == null && _journeyOrigin?.source != 'map-pin') {
        _journeyOrigin = JourneyOriginDraft(
          latitude: lat,
          longitude: lng,
          label: 'Vị trí hiện tại của bạn',
          source: 'gps',
        );
      }
      _emitMoveCamera(LatLng(lat, lng), resolveRadiusZoom(_radiusKm));
      _safeNotify();
      await executeSearch(includeMapFeatures: true);
    } catch (_) {
      _locatingOrigin = false;
      _originNotice =
          'Gặp sự cố khi lấy tọa độ GPS. Hãy thử chọn trường ĐH hoặc chấm trên bản đồ.';
      _safeNotify();
    }
  }

  void dismissOriginNotice() {
    _originNotice = null;
    _permissionDeniedForever = false;
    _safeNotify();
  }

  void startPickHomeOnMap() {
    _originKind = 'home';
    _pickingJourneyOriginOnMap = false;
    _pickingJourneyDestinationOnMap = false;
    _pickingHomeOnMap = true;
    _originNotice = null;
    _geoMode = JobDiscoveryGeoMode.radius;
    _safeNotify();
  }

  Future<void> geocodeHomeAddress(String rawAddress) async {
    final trimmed = rawAddress.trim();
    if (trimmed.length < 4) {
      _originNotice =
          'Vui lòng nhập tên đường/khu trọ cụ thể hơn hoặc chọn "Chấm trên bản đồ".';
      _safeNotify();
      return;
    }
    _locatingOrigin = true;
    _originNotice = null;
    _safeNotify();

    try {
      final res = await _api.geocodeAddress(trimmed);
      if (res.isFallback ||
          !res.latitude.isFinite || res.latitude.abs() > 90 ||
          !res.longitude.isFinite || res.longitude.abs() > 180 ||
          (res.latitude == 0 && res.longitude == 0)) {
        _originNotice =
            'Chưa tìm được tọa độ chính xác cho địa chỉ này — hãy bấm "Chấm trên bản đồ".';
      } else {
        final lat = double.parse(res.latitude.toStringAsFixed(5));
        final lng = double.parse(res.longitude.toStringAsFixed(5));
        _homeOrigin = (
          latitude: lat,
          longitude: lng,
          label: 'Nhà/Trọ ($trimmed)',
        );
        _originKind = 'home';
        _geoMode = JobDiscoveryGeoMode.radius;
        _pickingHomeOnMap = false;
        _page = 1;
        _emitMoveCamera(LatLng(lat, lng), resolveRadiusZoom(_radiusKm));
        _locatingOrigin = false;
        _safeNotify();
        await executeSearch(includeMapFeatures: true);
        return;
      }
    } catch (error) {
      _originNotice = ApiClient.extractErrorCode(error) == 8002
          ? 'Không tìm được địa chỉ này. Bạn hãy dùng "Chấm trên bản đồ" để đặt điểm chính xác.'
          : 'Chưa thể tra cứu địa chỉ. Vui lòng thử lại hoặc chọn "Chấm trên bản đồ".';
    }
    _locatingOrigin = false;
    _safeNotify();
  }

  Future<void> searchInPendingViewport() async {
    if (_pendingViewport == null) return;
    _appliedViewport = _pendingViewport;
    _pendingViewport = null;
    _geoMode = JobDiscoveryGeoMode.viewport;
    _selectedLocationKey = null;
    _selectedPinDetail = null;
    _page = 1;
    _safeNotify();
    await executeSearch(includeMapFeatures: true);
  }

  void cancelMapPicking() {
    _pickingHomeOnMap = false;
    _pickingJourneyOriginOnMap = false;
    _pickingJourneyDestinationOnMap = false;
    _safeNotify();
  }

  /// Trả về `'journey'` nếu vừa chấm xong điểm hành trình (để mở lại sheet hành trình).
  Future<String?> handleMapTap(LatLng point) async {
    final lat = double.parse(point.latitude.toStringAsFixed(5));
    final lng = double.parse(point.longitude.toStringAsFixed(5));

    if (_pickingJourneyDestinationOnMap) {
      if (_journeyAfterShift != null) {
        _journeyAfterShift = _journeyAfterShift!.copyWith(
          destination: JourneyOriginDraft(
            latitude: lat,
            longitude: lng,
            label: _journeyAfterShift!.direction == 'home-to-school'
                ? 'Trường đã chấm'
                : 'Nhà/Trọ đã chấm',
            source: 'map-pin',
          ),
        );
      }
      _pickingJourneyDestinationOnMap = false;
      _safeNotify();
      return 'journey';
    }

    if (_pickingJourneyOriginOnMap) {
      _journeyOrigin = JourneyOriginDraft(
        latitude: lat,
        longitude: lng,
        label: 'Điểm đi đã chấm',
        source: 'map-pin',
      );
      _pickingJourneyOriginOnMap = false;
      _safeNotify();
      return 'journey';
    }

    if (_pickingHomeOnMap) {
      _homeOrigin = (
        latitude: lat,
        longitude: lng,
        label: 'Nhà/Trọ đã chấm (${lat.toStringAsFixed(3)}, ${lng.toStringAsFixed(3)})',
      );
      _originKind = 'home';
      _pickingHomeOnMap = false;
      _originNotice = null;
      _geoMode = JobDiscoveryGeoMode.radius;
      _page = 1;
      _emitMoveCamera(LatLng(lat, lng), resolveRadiusZoom(_radiusKm));
      _safeNotify();
      await executeSearch(includeMapFeatures: true);
      return 'home';
    }

    if (_selectedLocationKey != null) {
      closeSelectedPin();
    }
    return null;
  }

  // --- Quick Filter Toggles ---
  Future<void> toggleUrgent() async {
    _onlyUrgent = !_onlyUrgent;
    _page = 1;
    _safeNotify();
    unawaited(_loadAreaCounts());
    await executeSearch(includeMapFeatures: true);
  }

  Future<void> toggleEvening() async {
    _onlyEvening = !_onlyEvening;
    _page = 1;
    _safeNotify();
    unawaited(_loadAreaCounts());
    await executeSearch(includeMapFeatures: true);
  }

  Future<void> setPay(String nextPay) async {
    _pay = nextPay;
    _page = 1;
    _safeNotify();
    unawaited(_loadAreaCounts());
    await executeSearch(includeMapFeatures: true);
  }

  Future<void> setCategory(int nextCategoryId) async {
    _categoryId = _categoryId == nextCategoryId ? 0 : nextCategoryId;
    _page = 1;
    _safeNotify();
    unawaited(_loadAreaCounts());
    await executeSearch(includeMapFeatures: true);
  }

  Future<void> applyAdvancedFilters({
    required String provinceCode,
    required String wardCode,
    required String districtName,
    required String jobKind,
    required int categoryId,
    required String pay,
  }) async {
    final provinceChanged = _provinceCode != provinceCode;
    _provinceCode = provinceCode;
    _wardCode = wardCode;
    _districtName = districtName;
    if (wardCode.isNotEmpty || provinceChanged) {
      _legacyDistrictCode = '';
      _legacyDistrictName = '';
      _geoMode = JobDiscoveryGeoMode.adminArea;
      _appliedViewport = null;
      _pendingViewport = null;
    }
    _jobKind = jobKind;
    _categoryId = categoryId;
    _pay = pay;
    _page = 1;
    _safeNotify();
    unawaited(_loadReferenceAreas());
    unawaited(_loadAreaCounts());
    await executeSearch(
      includeMapFeatures: true,
      fitToPins: provinceChanged || wardCode.isNotEmpty,
    );
  }

  Future<void> resetAllFilters() async {
    _keyword = '';
    _categoryId = 0;
    _onlyUrgent = false;
    _onlyEvening = false;
    _pay = '';
    _jobKind = '';
    _wardCode = '';
    _districtName = '';
    _legacyDistrictCode = '';
    _legacyDistrictName = '';
    _onlyRequiredJourney = false;
    _page = 1;
    _safeNotify();
    unawaited(_loadAreaCounts());
    await executeSearch(includeMapFeatures: true);
  }

  Future<void> setSortBy(String nextSort) async {
    if (_sortBy == nextSort) return;
    _sortBy = nextSort;
    _page = 1;
    _safeNotify();
    await executeSearch(includeMapFeatures: false);
  }

  void setOnlyRequiredJourney(bool value) {
    _onlyRequiredJourney = value;
    _safeNotify();
  }

  Future<void> goToPage(int nextPage) async {
    final clamped = nextPage.clamp(1, _totalPages);
    if (clamped == _page) return;
    _page = clamped;
    _safeNotify();
    await executeSearch(includeMapFeatures: false);
  }

  // --- Pin Detail ---
  Future<void> openLocationPin(String locationKey) async {
    _selectedLocationKey = locationKey;
    _loadingPinDetail = true;
    _pinDetailError = null;
    _safeNotify();

    final req = _pinTracker.begin();
    try {
      final res = await _api.getLocationJobs(
        locationKey: locationKey,
        geoMode: _geoMode,
        viewport: _geoMode == JobDiscoveryGeoMode.viewport
            ? _appliedViewport
            : null,
        radiusCenter:
            _geoMode == JobDiscoveryGeoMode.radius ? activeRadiusCenter : null,
        filters: buildFilterDto(),
        sortBy: _sortBy,
        sortOrder: 'desc',
        cancelToken: req.cancelToken,
      );
      if (!_pinTracker.isCurrent(req.seq)) return;
      _selectedPinDetail = res;
    } on DioException catch (e) {
      if (e.type == DioExceptionType.cancel || !_pinTracker.isCurrent(req.seq)) {
        return;
      }
      _pinDetailError = 'Không thể tải danh sách việc làm tại địa điểm này.';
    } catch (_) {
      if (!_pinTracker.isCurrent(req.seq)) return;
      _pinDetailError = 'Không thể tải danh sách việc làm tại địa điểm này.';
    } finally {
      if (_pinTracker.isCurrent(req.seq)) {
        _loadingPinDetail = false;
        _safeNotify();
      }
    }
  }

  void closeSelectedPin() {
    _pinTracker.begin();
    _selectedLocationKey = null;
    _selectedPinDetail = null;
    _loadingPinDetail = false;
    _pinDetailError = null;
    _safeNotify();
  }

  // --- Journey Planner Actions ---
  void setJourneyOrigin(JourneyOriginDraft origin) {
    _journeyOrigin = origin;
    _pickingJourneyOriginOnMap = false;
    _journeyError = null;
    _safeNotify();
  }

  void startPickJourneyOriginOnMap() {
    _pickingHomeOnMap = false;
    _pickingJourneyDestinationOnMap = false;
    _pickingJourneyOriginOnMap = true;
    _safeNotify();
  }

  void startPickJourneyDestinationOnMap() {
    _pickingHomeOnMap = false;
    _pickingJourneyOriginOnMap = false;
    _pickingJourneyDestinationOnMap = true;
    _safeNotify();
  }

  void setJourneyWorkDate(String isoDate) {
    if (_journeyWorkDate == isoDate) return;
    _journeyWorkDate = isoDate;
    if (_journeyAfterShift != null &&
        _journeyAfterShift!.mustArriveByAt.isNotEmpty) {
      _journeyAfterShift = _journeyAfterShift!.copyWith(mustArriveByAt: '');
    }
    _journeyError = null;
    _safeNotify();
  }

  void setJourneyDepartTime(String hhmm) {
    _journeyDepartTimeTouched = true;
    _journeyDepartTime = hhmm;
    _journeyError = null;
    _safeNotify();
  }

  /// Giờ đi gợi ý theo thời khóa biểu; không tính là người dùng tự chọn.
  void suggestJourneyDepartTime(String hhmm) {
    if (_journeyDepartTime == hhmm) return;
    _journeyDepartTime = hhmm;
    _journeyError = null;
    _safeNotify();
  }

  void setJourneyTravelMode(String mode) {
    _journeyTravelMode = mode;
    _journeyError = null;
    _safeNotify();
  }

  void setJourneyBufferMinutes(int mins) {
    _journeyBufferMinutes = mins;
    _journeyError = null;
    _safeNotify();
  }

  void toggleJourneyAfterShift() {
    _journeyError = null;
    if (_journeyAfterShift != null) {
      final restored = _journeyOneLegOriginBackup;
      _journeyOneLegOriginBackup = null;
      _journeyOrigin = restored ?? _journeyOrigin ?? fallbackJourneyOrigin;
      _journeyAfterShift = null;
      _pickingJourneyDestinationOnMap = false;
      _journeyLinkedJob = null;
    } else {
      _journeyOneLegOriginBackup = _journeyOrigin;
      _journeyOrigin ??= fallbackJourneyOrigin;
      _journeyAfterShift = JourneyAfterShiftDraft(
        direction: 'school-to-home',
        destination: journeyHomeDraft,
      );
    }
    _safeNotify();
  }

  void updateJourneyAfterShift(JourneyAfterShiftDraft next) {
    _journeyAfterShift = next;
    _journeyError = null;
    _safeNotify();
  }

  void reverseJourneyDirection() {
    final cur = _journeyAfterShift;
    if (cur == null) return;
    final oldOrigin = _journeyOrigin;
    _journeyOrigin = cur.destination;
    _journeyAfterShift = JourneyAfterShiftDraft(
      direction: cur.direction == 'school-to-home'
          ? 'home-to-school'
          : 'school-to-home',
      destination: oldOrigin,
      mustArriveByAt: '',
      homeBy: '',
      deadlineMode: 'required',
      bufferMinutes: 0,
    );
    _pickingJourneyOriginOnMap = false;
    _pickingJourneyDestinationOnMap = false;
    _journeyError = null;
    _safeNotify();
  }

  void showLinkedJourneyOnMap(JourneyJobEvaluationDto job) {
    closeSelectedPin();
    _journeyLinkedJob = job;
    if (_journeyOrigin != null &&
        _journeyAfterShift?.destination != null &&
        job.latitude != null &&
        job.longitude != null) {
      _emitFitPoints([
        LatLng(_journeyOrigin!.latitude, _journeyOrigin!.longitude),
        LatLng(job.latitude!, job.longitude!),
        LatLng(
          _journeyAfterShift!.destination!.latitude,
          _journeyAfterShift!.destination!.longitude,
        ),
      ]);
    }
    _safeNotify();
  }

  void hideLinkedJourneyOnMap() {
    _journeyLinkedJob = null;
    _safeNotify();
  }

  void clearJourney() {
    _journeyClearNonce++;
    _journeyTracker.begin();
    _journeyEvaluating = false;
    _journeyError = null;
    _journeyResult = null;
    _journeyEvalSig = '';
    _journeyLinkedJob = null;
    if (_journeyAfterShift != null) {
      final restored = _journeyOneLegOriginBackup;
      _journeyOneLegOriginBackup = null;
      _journeyOrigin = restored ?? _journeyOrigin ?? fallbackJourneyOrigin;
      _journeyAfterShift = null;
    }
    _pickingJourneyOriginOnMap = false;
    _pickingJourneyDestinationOnMap = false;
    _onlyRequiredJourney = false;
    _safeNotify();
  }

  Future<void> evaluateJourneyNow({
    String? overrideWorkDate,
    List<int> extraJobIds = const [],
  }) async {
    final origin = _journeyOrigin ?? fallbackJourneyOrigin;
    if (origin == null) {
      _journeyError =
          'Vui lòng chọn điểm xuất phát (gõ tên trường, GPS hoặc chấm trên bản đồ).';
      _safeNotify();
      return;
    }
    if (_journeyAfterShift != null && _journeyAfterShift!.destination == null) {
      _journeyError = 'Vui lòng chọn điểm đến sau ca.';
      _safeNotify();
      return;
    }

    final targets = <int>[];
    final seen = <int>{};
    for (final id in [...extraJobIds, ...journeyCandidateJobIds]) {
      if (id > 0 && seen.add(id)) targets.add(id);
    }
    if (targets.isEmpty) {
      _journeyError =
          'Chưa có việc làm nào trong vùng đang chọn để tính thời gian di chuyển.';
      _safeNotify();
      return;
    }

    if (overrideWorkDate != null && overrideWorkDate.isNotEmpty) {
      setJourneyWorkDate(overrideWorkDate);
    }
    if (journeyDeadlineError != null) {
      _journeyError = journeyDeadlineError;
      _safeNotify();
      return;
    }
    _journeyOrigin = origin;
    final evalSig = _currentJourneySignature();

    final req = _journeyTracker.begin();
    _journeyEvaluating = true;
    _journeyError = null;
    _safeNotify();

    try {
      final res = await _api.evaluateJourney(
        targetJobIds: targets,
        origin: origin,
        workDate: _journeyWorkDate,
        departTime: _journeyDepartTime,
        travelMode: _journeyTravelMode,
        bufferMinutes: _journeyBufferMinutes,
        afterShift: _journeyAfterShift,
        cancelToken: req.cancelToken,
      );
      if (!_journeyTracker.isCurrent(req.seq)) return;
      _journeyLinkedJob = null;
      _journeyResult = res;
      _journeyEvalSig = evalSig;
    } on DioException catch (e) {
      if (e.type == DioExceptionType.cancel ||
          !_journeyTracker.isCurrent(req.seq)) {
        return;
      }
      _journeyError = ApiClient.extractErrorMessage(e);
    } catch (_) {
      if (!_journeyTracker.isCurrent(req.seq)) return;
      _journeyError = 'Chưa tính được thời gian di chuyển. Vui lòng thử lại.';
    } finally {
      if (_journeyTracker.isCurrent(req.seq)) {
        _journeyEvaluating = false;
        _safeNotify();
      }
    }
  }

  void _safeNotify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    _searchDebounce?.cancel();
    _searchTracker.abortAll();
    _pinTracker.abortAll();
    _journeyTracker.abortAll();
    _refTracker.abortAll();
    _areaCountTracker.abortAll();
    super.dispose();
  }
}
