import 'package:dio/dio.dart';
import '../../models/job_discovery_models.dart';
import '../../models/journey_models.dart';
import '../../models/journey_route_models.dart';
import '../constants/api_endpoints.dart';
import '../network/api_client.dart';

/// Khóa thứ tự request chống phản hồi mạng cũ ghi đè phản hồi mới (tương đương Web)
class SequencedRequestTracker {
  int _seq = 0;
  CancelToken? _activeToken;

  ({int seq, CancelToken cancelToken}) begin() {
    if (_activeToken != null && !_activeToken!.isCancelled) {
      _activeToken!.cancel('Superseded by newer map request');
    }
    _seq += 1;
    final token = CancelToken();
    _activeToken = token;
    return (seq: _seq, cancelToken: token);
  }

  bool isCurrent(int seq) {
    return seq == _seq &&
        _activeToken != null &&
        !_activeToken!.isCancelled;
  }

  void abortAll() {
    _seq += 1;
    if (_activeToken != null && !_activeToken!.isCancelled) {
      _activeToken!.cancel('Aborted');
    }
    _activeToken = null;
  }
}

class JobDiscoveryApi {
  final Dio _dio;

  JobDiscoveryApi({Dio? dio}) : _dio = dio ?? ApiClient().dio;

  Future<SearchJobDiscoveryResponse> search({
    required JobDiscoveryGeoMode geoMode,
    ViewportBoundsDto? viewport,
    RadiusCenterDto? radiusCenter,
    JobDiscoveryFilterDto? filters,
    double? zoom,
    String sortBy = 'createdAt',
    String sortOrder = 'desc',
    int page = 1,
    int pageSize = 20,
    bool includeMapFeatures = true,
    CancelToken? cancelToken,
  }) async {
    final body = <String, dynamic>{
      'geoMode': geoMode.apiValue,
      'viewport': geoMode == JobDiscoveryGeoMode.viewport
          ? viewport?.toJson()
          : null,
      'radiusCenter': geoMode == JobDiscoveryGeoMode.radius
          ? radiusCenter?.toJson()
          : null,
      'filters': filters?.toJson() ?? <String, dynamic>{},
      'zoom': ?zoom,
      'sortBy': sortBy,
      'sortOrder': sortOrder,
      'page': page,
      'pageSize': pageSize,
      'includeMapFeatures': includeMapFeatures,
    };

    final res = await _dio.post<dynamic>(
      ApiEndpoints.jobDiscoverySearch,
      data: body,
      cancelToken: cancelToken,
    );
    return SearchJobDiscoveryResponse.fromJson(
      res.data as Map<String, dynamic>,
    );
  }

  Future<GetLocationJobsResponse> getLocationJobs({
    required String locationKey,
    required JobDiscoveryGeoMode geoMode,
    ViewportBoundsDto? viewport,
    RadiusCenterDto? radiusCenter,
    JobDiscoveryFilterDto? filters,
    String sortBy = 'createdAt',
    String sortOrder = 'desc',
    CancelToken? cancelToken,
  }) async {
    final body = <String, dynamic>{
      'locationKey': locationKey,
      'geoMode': geoMode.apiValue,
      'viewport': geoMode == JobDiscoveryGeoMode.viewport
          ? viewport?.toJson()
          : null,
      'radiusCenter': geoMode == JobDiscoveryGeoMode.radius
          ? radiusCenter?.toJson()
          : null,
      'filters': filters?.toJson() ?? <String, dynamic>{},
      'sortBy': sortBy,
      'sortOrder': sortOrder,
    };

    final res = await _dio.post<dynamic>(
      ApiEndpoints.jobDiscoveryLocationJobs,
      data: body,
      cancelToken: cancelToken,
    );
    return GetLocationJobsResponse.fromJson(res.data as Map<String, dynamic>);
  }

  Future<GetAreaCountsResponse> getAreaCounts({
    String? provinceCode,
    String level = 'legacyDistrict',
    JobDiscoveryFilterDto? filters,
    CancelToken? cancelToken,
  }) async {
    final params = <String, dynamic>{
      if (provinceCode != null &&
          provinceCode.isNotEmpty &&
          provinceCode != 'all')
        'provinceCode': provinceCode,
      'level': level,
      if (filters?.keyword != null && filters!.keyword!.trim().isNotEmpty)
        'keyword': filters.keyword!.trim(),
      if (filters?.categoryIds != null && filters!.categoryIds!.isNotEmpty)
        'categoryIds': filters.categoryIds!.join(','),
      if (filters?.jobType != null && filters!.jobType! > 0)
        'jobType': filters.jobType,
      if (filters?.urgent == true) 'urgent': true,
      if (filters?.minSalary != null) 'minSalary': filters!.minSalary,
      if (filters?.maxSalary != null) 'maxSalary': filters!.maxSalary,
      if (filters?.salaryType != null) 'salaryType': filters!.salaryType,
      if (filters?.workDate != null) 'workDate': filters!.workDate,
      if (filters?.startTime != null) 'startTime': filters!.startTime,
      if (filters?.endTime != null) 'endTime': filters!.endTime,
    };

    final res = await _dio.get<dynamic>(
      ApiEndpoints.jobDiscoveryAreaCounts,
      queryParameters: params,
      cancelToken: cancelToken,
    );
    return GetAreaCountsResponse.fromJson(res.data as Map<String, dynamic>);
  }

  Future<GetReferenceAreasResponse> getReferenceAreas({
    String? provinceCode,
    String? query,
    CancelToken? cancelToken,
  }) async {
    final params = <String, dynamic>{
      if (provinceCode != null &&
          provinceCode.isNotEmpty &&
          provinceCode != 'all')
        'provinceCode': provinceCode,
      if (query != null && query.trim().isNotEmpty) 'q': query.trim(),
    };

    final res = await _dio.get<dynamic>(
      ApiEndpoints.jobDiscoveryReferenceAreas,
      queryParameters: params,
      cancelToken: cancelToken,
    );
    return GetReferenceAreasResponse.fromJson(res.data as Map<String, dynamic>);
  }

  Future<RoutePlanResponse> planRoute(RoutePlanRequest request,
      {CancelToken? cancelToken}) async {
    final res = await _dio.post<dynamic>(
      ApiEndpoints.journeysRoutePlan,
      data: request.toJson(),
      cancelToken: cancelToken,
    );
    return RoutePlanResponse.fromJson((res.data as Map).cast<String, dynamic>());
  }

  Future<SecondShiftResponse> suggestSecondShift(SecondShiftRequest request,
      {CancelToken? cancelToken}) async {
    final res = await _dio.post<dynamic>(
      ApiEndpoints.journeysSecondShift,
      data: request.toJson(),
      cancelToken: cancelToken,
    );
    return SecondShiftResponse.fromJson(
        (res.data as Map).cast<String, dynamic>());
  }

  Future<WeeklyCheckResponse> checkWeeklyPair(
      SecondShiftRequest request, int secondJobId, String secondShiftRef,
      {CancelToken? cancelToken}) async {
    final res = await _dio.post<dynamic>(
      ApiEndpoints.journeysWeeklyCheck,
      data: {
        ...request.toJson(),
        'second': {'jobId': secondJobId, 'shiftRef': secondShiftRef},
      },
      cancelToken: cancelToken,
    );
    return WeeklyCheckResponse.fromJson(
        (res.data as Map).cast<String, dynamic>());
  }

  Future<EvaluateJourneyResponse> evaluateJourney({
    required List<int> targetJobIds,
    required JourneyOriginDraft origin,
    required String workDate,
    required String departTime,
    required String travelMode,
    required int bufferMinutes,
    JourneyAfterShiftDraft? afterShift,
    CancelToken? cancelToken,
  }) async {
    final originLabel = afterShift != null
        ? (afterShift.direction == 'home-to-school' ? 'Nhà/Trọ' : 'Trường')
        : origin.label;

    final body = <String, dynamic>{
      'targets': targetJobIds.take(120).map((id) => {'jobId': id}).toList(),
      'origin': origin.toApiJson(overrideLabel: originLabel),
      'workDate': workDate,
      'departTime': normalizeDepartTimeToApi(departTime),
      'travelMode': travelMode,
      'bufferMinutes': bufferMinutes,
      if (afterShift?.destination != null)
        'afterShift': afterShiftToApiJson(afterShift, workDate, departTime),
    };

    final res = await _dio.post<dynamic>(
      ApiEndpoints.journeysEvaluate,
      data: body,
      cancelToken: cancelToken,
    );
    return EvaluateJourneyResponse.fromJson(res.data as Map<String, dynamic>);
  }

  Future<GeocodeResultDto> geocodeAddress(String address) async {
    final res = await _dio.post<dynamic>(
      ApiEndpoints.geocodeAddress,
      data: {'address': address.trim()},
    );
    return GeocodeResultDto.fromJson(res.data as Map<String, dynamic>);
  }
}
