import 'job_model.dart';

enum JobDiscoveryGeoMode {
  adminArea('AdminArea'),
  viewport('Viewport'),
  radius('Radius');

  final String apiValue;
  const JobDiscoveryGeoMode(this.apiValue);

  static JobDiscoveryGeoMode fromApi(dynamic raw) {
    final s = (raw ?? '').toString().trim().toLowerCase();
    if (s == 'viewport') return JobDiscoveryGeoMode.viewport;
    if (s == 'radius') return JobDiscoveryGeoMode.radius;
    return JobDiscoveryGeoMode.adminArea;
  }
}

class ViewportBoundsDto {
  final double minLat;
  final double minLng;
  final double maxLat;
  final double maxLng;

  const ViewportBoundsDto({
    required this.minLat,
    required this.minLng,
    required this.maxLat,
    required this.maxLng,
  });

  factory ViewportBoundsDto.fromJson(Map<String, dynamic> json) {
    return ViewportBoundsDto(
      minLat: (json['minLat'] as num?)?.toDouble() ?? 0.0,
      minLng: (json['minLng'] as num?)?.toDouble() ?? 0.0,
      maxLat: (json['maxLat'] as num?)?.toDouble() ?? 0.0,
      maxLng: (json['maxLng'] as num?)?.toDouble() ?? 0.0,
    );
  }

  Map<String, dynamic> toJson() => {
        'minLat': minLat,
        'minLng': minLng,
        'maxLat': maxLat,
        'maxLng': maxLng,
      };
}

class RadiusCenterDto {
  final double latitude;
  final double longitude;
  final double radiusKm;
  final String? centerLabel;
  final String? originKind; // 'campus' | 'home' | 'gps' | 'custom'

  const RadiusCenterDto({
    required this.latitude,
    required this.longitude,
    required this.radiusKm,
    this.centerLabel,
    this.originKind,
  });

  factory RadiusCenterDto.fromJson(Map<String, dynamic> json) {
    return RadiusCenterDto(
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
      radiusKm: (json['radiusKm'] as num?)?.toDouble() ?? 3.0,
      centerLabel: json['centerLabel'] as String?,
      originKind: json['originKind'] as String?,
    );
  }

  Map<String, dynamic> toJson() => {
        'latitude': latitude,
        'longitude': longitude,
        'radiusKm': radiusKm,
        if (centerLabel != null) 'centerLabel': centerLabel,
        if (originKind != null) 'originKind': originKind,
      };
}

class JobDiscoveryFilterDto {
  final String? keyword;
  final List<int>? categoryIds;
  final int? jobType;
  final bool? urgent;
  final num? minSalary;
  final num? maxSalary;
  final String? salaryType;
  final String? workDate;
  final String? startTime;
  final String? endTime;
  final String? provinceCode;
  final String? provinceName;
  final String? wardCode;
  final String? districtName;
  final String? legacyDistrictCode;
  final String? legacyDistrictName;

  const JobDiscoveryFilterDto({
    this.keyword,
    this.categoryIds,
    this.jobType,
    this.urgent,
    this.minSalary,
    this.maxSalary,
    this.salaryType,
    this.workDate,
    this.startTime,
    this.endTime,
    this.provinceCode,
    this.provinceName,
    this.wardCode,
    this.districtName,
    this.legacyDistrictCode,
    this.legacyDistrictName,
  });

  Map<String, dynamic> toJson() {
    final map = <String, dynamic>{};
    if (keyword != null && keyword!.trim().isNotEmpty) {
      map['keyword'] = keyword!.trim();
    }
    if (categoryIds != null && categoryIds!.isNotEmpty) {
      map['categoryIds'] = categoryIds;
    }
    if (jobType != null && jobType! > 0) map['jobType'] = jobType;
    if (urgent == true) map['urgent'] = true;
    if (minSalary != null && minSalary! > 0) map['minSalary'] = minSalary;
    if (maxSalary != null && maxSalary! > 0) map['maxSalary'] = maxSalary;
    if (salaryType != null && salaryType!.isNotEmpty) {
      map['salaryType'] = salaryType;
    }
    if (workDate != null && workDate!.isNotEmpty) map['workDate'] = workDate;
    if (startTime != null && startTime!.isNotEmpty) map['startTime'] = startTime;
    if (endTime != null && endTime!.isNotEmpty) map['endTime'] = endTime;
    if (provinceCode != null &&
        provinceCode!.isNotEmpty &&
        provinceCode != 'all') {
      map['provinceCode'] = provinceCode;
    }
    if (provinceName != null && provinceName!.trim().isNotEmpty) {
      map['provinceName'] = provinceName!.trim();
    }
    // Mutual exclusivity: legacyDistrictCode excludes wardCode/districtName
    if (legacyDistrictCode != null && legacyDistrictCode!.trim().isNotEmpty) {
      map['legacyDistrictCode'] = legacyDistrictCode!.trim();
      if (legacyDistrictName != null && legacyDistrictName!.trim().isNotEmpty) {
        map['legacyDistrictName'] = legacyDistrictName!.trim();
      }
    } else {
      if (wardCode != null && wardCode!.trim().isNotEmpty) {
        map['wardCode'] = wardCode!.trim();
      }
      if (districtName != null && districtName!.trim().isNotEmpty) {
        map['districtName'] = districtName!.trim();
      }
    }
    return map;
  }
}

class AppliedDiscoveryScopeDto {
  final JobDiscoveryGeoMode geoMode;
  final String scopeLabel;
  final ViewportBoundsDto? viewport;
  final String? provinceCode;
  final String? provinceName;
  final String? wardCode;
  final String? districtName;
  final RadiusCenterDto? radiusCenter;
  final String? legacyDistrictCode;
  final String? legacyDistrictName;

  const AppliedDiscoveryScopeDto({
    required this.geoMode,
    required this.scopeLabel,
    this.viewport,
    this.provinceCode,
    this.provinceName,
    this.wardCode,
    this.districtName,
    this.radiusCenter,
    this.legacyDistrictCode,
    this.legacyDistrictName,
  });

  factory AppliedDiscoveryScopeDto.fromJson(Map<String, dynamic> json) {
    return AppliedDiscoveryScopeDto(
      geoMode: JobDiscoveryGeoMode.fromApi(json['geoMode']),
      scopeLabel: (json['scopeLabel'] ?? 'Toàn quốc').toString(),
      viewport: json['viewport'] is Map<String, dynamic>
          ? ViewportBoundsDto.fromJson(json['viewport'] as Map<String, dynamic>)
          : null,
      provinceCode: json['provinceCode'] as String?,
      provinceName: json['provinceName'] as String?,
      wardCode: json['wardCode'] as String?,
      districtName: json['districtName'] as String?,
      radiusCenter: json['radiusCenter'] is Map<String, dynamic>
          ? RadiusCenterDto.fromJson(
              json['radiusCenter'] as Map<String, dynamic>,
            )
          : null,
      legacyDistrictCode: json['legacyDistrictCode'] as String?,
      legacyDistrictName: json['legacyDistrictName'] as String?,
    );
  }
}

class JobDiscoveryTotalsDto {
  final int locationCount;
  final int jobCount;
  final int openShiftCount;
  final int openVacancies;
  final int remoteJobCount;

  const JobDiscoveryTotalsDto({
    this.locationCount = 0,
    this.jobCount = 0,
    this.openShiftCount = 0,
    this.openVacancies = 0,
    this.remoteJobCount = 0,
  });

  factory JobDiscoveryTotalsDto.fromJson(Map<String, dynamic> json) {
    return JobDiscoveryTotalsDto(
      locationCount: (json['locationCount'] as num?)?.toInt() ?? 0,
      jobCount: (json['jobCount'] as num?)?.toInt() ?? 0,
      openShiftCount: (json['openShiftCount'] as num?)?.toInt() ?? 0,
      openVacancies: (json['openVacancies'] as num?)?.toInt() ?? 0,
      remoteJobCount: (json['remoteJobCount'] as num?)?.toInt() ?? 0,
    );
  }
}

class MapPinJobPreviewDto {
  final int jobId;
  final String title;
  final String companyName;
  final int jobType;
  final bool urgent;
  final bool isCompanyVerified;
  final num? salaryAmount;
  final String? salaryType;
  final String salaryDisplay;
  final int openShiftCount;
  final int openVacancies;

  const MapPinJobPreviewDto({
    required this.jobId,
    required this.title,
    required this.companyName,
    required this.jobType,
    required this.urgent,
    required this.isCompanyVerified,
    this.salaryAmount,
    this.salaryType,
    required this.salaryDisplay,
    required this.openShiftCount,
    required this.openVacancies,
  });

  factory MapPinJobPreviewDto.fromJson(Map<String, dynamic> json) {
    return MapPinJobPreviewDto(
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      title: (json['title'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      jobType: parseJobTypeInt(json['jobType']),
      urgent: json['urgent'] == true,
      isCompanyVerified: json['isCompanyVerified'] == true,
      salaryAmount: json['salaryAmount'] as num?,
      salaryType: parseSalaryTypeValue(json['salaryType']),
      salaryDisplay: (json['salaryDisplay'] ?? 'Thỏa thuận').toString(),
      openShiftCount: (json['openShiftCount'] as num?)?.toInt() ?? 0,
      openVacancies: (json['openVacancies'] as num?)?.toInt() ?? 0,
    );
  }
}

class MapLocationPinDto {
  final String locationKey;
  final double latitude;
  final double longitude;
  final String label;
  final String address;
  final int jobCount;
  final int openShiftCount;
  final int openVacancies;
  final num? minHourly;
  final String primarySalaryDisplay;
  final int primaryJobType;
  final bool hasUrgent;
  final bool verifiedAny;
  final List<MapPinJobPreviewDto> previewJobs;
  final double? distanceKm;
  final String? primaryLocationSource;
  final bool hasVerifiedPin;
  final String? wardCode;
  final String? legacyDistrictCode;

  const MapLocationPinDto({
    required this.locationKey,
    required this.latitude,
    required this.longitude,
    required this.label,
    required this.address,
    required this.jobCount,
    required this.openShiftCount,
    required this.openVacancies,
    this.minHourly,
    required this.primarySalaryDisplay,
    required this.primaryJobType,
    required this.hasUrgent,
    required this.verifiedAny,
    this.previewJobs = const [],
    this.distanceKm,
    this.primaryLocationSource,
    this.hasVerifiedPin = false,
    this.wardCode,
    this.legacyDistrictCode,
  });

  String get tagTitle {
    if (jobCount == 1 && previewJobs.isNotEmpty) {
      final t = previewJobs.first.title.trim();
      if (t.isNotEmpty) return t;
    }
    return label;
  }

  factory MapLocationPinDto.fromJson(Map<String, dynamic> json) {
    final rawPreviews = json['previewJobs'] as List<dynamic>? ?? const [];
    return MapLocationPinDto(
      locationKey: (json['locationKey'] ?? '').toString(),
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
      label: (json['label'] ?? '').toString(),
      address: (json['address'] ?? '').toString(),
      jobCount: (json['jobCount'] as num?)?.toInt() ?? 1,
      openShiftCount: (json['openShiftCount'] as num?)?.toInt() ?? 0,
      openVacancies: (json['openVacancies'] as num?)?.toInt() ?? 0,
      minHourly: json['minHourly'] as num?,
      primarySalaryDisplay:
          (json['primarySalaryDisplay'] ?? 'Thỏa thuận').toString(),
      primaryJobType: parseJobTypeInt(json['primaryJobType']),
      hasUrgent: json['hasUrgent'] == true,
      verifiedAny: json['verifiedAny'] == true,
      previewJobs: rawPreviews
          .whereType<Map<String, dynamic>>()
          .map(MapPinJobPreviewDto.fromJson)
          .toList(),
      distanceKm: (json['distanceKm'] as num?)?.toDouble(),
      primaryLocationSource: json['primaryLocationSource']?.toString(),
      hasVerifiedPin: json['hasVerifiedPin'] == true,
      wardCode: json['wardCode'] as String?,
      legacyDistrictCode: json['legacyDistrictCode'] as String?,
    );
  }
}

class MapGridCellDto {
  final String cellKey;
  final double latitude;
  final double longitude;
  final double minLat;
  final double minLng;
  final double maxLat;
  final double maxLng;
  final int jobCount;
  final int locationCount;
  final int openShiftCount;
  final int openVacancies;
  final num? minHourly;
  final String primarySalaryDisplay;
  final bool hasUrgent;

  const MapGridCellDto({
    required this.cellKey,
    required this.latitude,
    required this.longitude,
    required this.minLat,
    required this.minLng,
    required this.maxLat,
    required this.maxLng,
    required this.jobCount,
    required this.locationCount,
    required this.openShiftCount,
    required this.openVacancies,
    this.minHourly,
    required this.primarySalaryDisplay,
    required this.hasUrgent,
  });

  factory MapGridCellDto.fromJson(Map<String, dynamic> json) {
    return MapGridCellDto(
      cellKey: (json['cellKey'] ?? '').toString(),
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
      minLat: (json['minLat'] as num?)?.toDouble() ?? 0.0,
      minLng: (json['minLng'] as num?)?.toDouble() ?? 0.0,
      maxLat: (json['maxLat'] as num?)?.toDouble() ?? 0.0,
      maxLng: (json['maxLng'] as num?)?.toDouble() ?? 0.0,
      jobCount: (json['jobCount'] as num?)?.toInt() ?? 0,
      locationCount: (json['locationCount'] as num?)?.toInt() ?? 0,
      openShiftCount: (json['openShiftCount'] as num?)?.toInt() ?? 0,
      openVacancies: (json['openVacancies'] as num?)?.toInt() ?? 0,
      minHourly: json['minHourly'] as num?,
      primarySalaryDisplay:
          (json['primarySalaryDisplay'] ?? 'Thỏa thuận').toString(),
      hasUrgent: json['hasUrgent'] == true,
    );
  }
}

class DiscoveryListPageDto {
  final List<JobSummaryDto> items;
  final int totalCount;
  final int pageNumber;
  final int pageSize;
  final int totalPages;
  final bool hasNextPage;

  const DiscoveryListPageDto({
    this.items = const [],
    this.totalCount = 0,
    this.pageNumber = 1,
    this.pageSize = 20,
    this.totalPages = 1,
    this.hasNextPage = false,
  });

  factory DiscoveryListPageDto.fromJson(Map<String, dynamic> json) {
    final rawItems = json['items'] as List<dynamic>? ?? const [];
    final total = (json['totalCount'] as num?)?.toInt() ?? rawItems.length;
    final page = (json['pageNumber'] as num?)?.toInt() ?? 1;
    final size = (json['pageSize'] as num?)?.toInt() ?? 20;
    final pages = (json['totalPages'] as num?)?.toInt() ??
        (size > 0 ? (total / size).ceil().clamp(1, 9999) : 1);
    return DiscoveryListPageDto(
      items: rawItems
          .whereType<Map<String, dynamic>>()
          .map(JobSummaryDto.fromJson)
          .toList(),
      totalCount: total,
      pageNumber: page,
      pageSize: size,
      totalPages: pages < 1 ? 1 : pages,
      hasNextPage: json['hasNextPage'] == true || page < pages,
    );
  }
}

class SearchJobDiscoveryResponse {
  final String mode; // 'points' | 'grid'
  final String evaluatedAtUtc;
  final AppliedDiscoveryScopeDto appliedScope;
  final JobDiscoveryTotalsDto totals;
  final List<MapLocationPinDto>? locations;
  final List<MapGridCellDto>? grid;
  final DiscoveryListPageDto listPage;

  const SearchJobDiscoveryResponse({
    required this.mode,
    required this.evaluatedAtUtc,
    required this.appliedScope,
    required this.totals,
    this.locations,
    this.grid,
    required this.listPage,
  });

  factory SearchJobDiscoveryResponse.fromJson(Map<String, dynamic> json) {
    final rawLocs = json['locations'] as List<dynamic>?;
    final rawGrid = json['grid'] as List<dynamic>?;
    return SearchJobDiscoveryResponse(
      mode: (json['mode'] ?? 'points').toString(),
      evaluatedAtUtc: (json['evaluatedAtUtc'] ?? '').toString(),
      appliedScope: json['appliedScope'] is Map<String, dynamic>
          ? AppliedDiscoveryScopeDto.fromJson(
              json['appliedScope'] as Map<String, dynamic>,
            )
          : const AppliedDiscoveryScopeDto(
              geoMode: JobDiscoveryGeoMode.adminArea,
              scopeLabel: 'Toàn quốc',
            ),
      totals: json['totals'] is Map<String, dynamic>
          ? JobDiscoveryTotalsDto.fromJson(
              json['totals'] as Map<String, dynamic>,
            )
          : const JobDiscoveryTotalsDto(),
      locations: rawLocs
          ?.whereType<Map<String, dynamic>>()
          .map(MapLocationPinDto.fromJson)
          .toList(),
      grid: rawGrid
          ?.whereType<Map<String, dynamic>>()
          .map(MapGridCellDto.fromJson)
          .toList(),
      listPage: json['listPage'] is Map<String, dynamic>
          ? DiscoveryListPageDto.fromJson(
              json['listPage'] as Map<String, dynamic>,
            )
          : const DiscoveryListPageDto(),
    );
  }
}

class GetLocationJobsResponse {
  final String locationKey;
  final double latitude;
  final double longitude;
  final int jobCount;
  final int openShiftCount;
  final int openVacancies;
  final List<JobSummaryDto> items;

  const GetLocationJobsResponse({
    required this.locationKey,
    required this.latitude,
    required this.longitude,
    required this.jobCount,
    required this.openShiftCount,
    required this.openVacancies,
    this.items = const [],
  });

  factory GetLocationJobsResponse.fromJson(Map<String, dynamic> json) {
    final rawItems = json['items'] as List<dynamic>? ?? const [];
    return GetLocationJobsResponse(
      locationKey: (json['locationKey'] ?? '').toString(),
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
      jobCount: (json['jobCount'] as num?)?.toInt() ?? rawItems.length,
      openShiftCount: (json['openShiftCount'] as num?)?.toInt() ?? 0,
      openVacancies: (json['openVacancies'] as num?)?.toInt() ?? 0,
      items: rawItems
          .whereType<Map<String, dynamic>>()
          .map(JobSummaryDto.fromJson)
          .toList(),
    );
  }
}

class AreaCountItemDto {
  final String code;
  final String name;
  final String provinceCode;
  final String? secondaryHint;
  final double latitude;
  final double longitude;
  final int jobCount;
  final int openShiftCount;
  final int openVacancies;

  const AreaCountItemDto({
    required this.code,
    required this.name,
    required this.provinceCode,
    this.secondaryHint,
    required this.latitude,
    required this.longitude,
    required this.jobCount,
    required this.openShiftCount,
    required this.openVacancies,
  });

  factory AreaCountItemDto.fromJson(Map<String, dynamic> json) {
    return AreaCountItemDto(
      code: (json['code'] ?? '').toString(),
      name: (json['name'] ?? '').toString(),
      provinceCode: (json['provinceCode'] ?? '').toString(),
      secondaryHint: json['secondaryHint'] as String?,
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
      jobCount: (json['jobCount'] as num?)?.toInt() ?? 0,
      openShiftCount: (json['openShiftCount'] as num?)?.toInt() ?? 0,
      openVacancies: (json['openVacancies'] as num?)?.toInt() ?? 0,
    );
  }
}

class GetAreaCountsResponse {
  final String level;
  final String? provinceCode;
  final String evaluatedAtUtc;
  final List<AreaCountItemDto> items;

  const GetAreaCountsResponse({
    required this.level,
    this.provinceCode,
    required this.evaluatedAtUtc,
    this.items = const [],
  });

  factory GetAreaCountsResponse.fromJson(Map<String, dynamic> json) {
    final raw = json['items'] as List<dynamic>? ?? const [];
    return GetAreaCountsResponse(
      level: (json['level'] ?? 'legacyDistrict').toString(),
      provinceCode: json['provinceCode'] as String?,
      evaluatedAtUtc: (json['evaluatedAtUtc'] ?? '').toString(),
      items: raw
          .whereType<Map<String, dynamic>>()
          .map(AreaCountItemDto.fromJson)
          .toList(),
    );
  }
}

class CampusReferenceDto {
  final int id;
  final String code;
  final String universityName;
  final String campusName;
  final String shortLabel;
  final String address;
  final String provinceCode;
  final String? wardCode;
  final String? legacyDistrictCode;
  final double latitude;
  final double longitude;

  const CampusReferenceDto({
    required this.id,
    required this.code,
    required this.universityName,
    required this.campusName,
    required this.shortLabel,
    required this.address,
    required this.provinceCode,
    this.wardCode,
    this.legacyDistrictCode,
    required this.latitude,
    required this.longitude,
  });

  factory CampusReferenceDto.fromJson(Map<String, dynamic> json) {
    return CampusReferenceDto(
      id: (json['id'] as num?)?.toInt() ?? 0,
      code: (json['code'] ?? '').toString(),
      universityName: (json['universityName'] ?? '').toString(),
      campusName: (json['campusName'] ?? '').toString(),
      shortLabel: (json['shortLabel'] ?? '').toString(),
      address: (json['address'] ?? '').toString(),
      provinceCode: (json['provinceCode'] ?? '01').toString(),
      wardCode: json['wardCode'] as String?,
      legacyDistrictCode: json['legacyDistrictCode'] as String?,
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
    );
  }
}

class WardReferenceDto {
  final String code;
  final String name;
  final String provinceCode;
  final List<String> legacyDistrictNames;

  const WardReferenceDto({
    required this.code,
    required this.name,
    required this.provinceCode,
    this.legacyDistrictNames = const [],
  });

  factory WardReferenceDto.fromJson(Map<String, dynamic> json) {
    final raw = json['legacyDistrictNames'] as List<dynamic>? ?? const [];
    return WardReferenceDto(
      code: (json['code'] ?? '').toString(),
      name: (json['name'] ?? '').toString(),
      provinceCode: (json['provinceCode'] ?? '01').toString(),
      legacyDistrictNames: raw.map((e) => e.toString()).toList(),
    );
  }
}

class LegacyDistrictReferenceDto {
  final String code;
  final String name;
  final String provinceCode;
  final int mappedWardCount;
  final List<String> mappedWardNames;

  const LegacyDistrictReferenceDto({
    required this.code,
    required this.name,
    required this.provinceCode,
    this.mappedWardCount = 0,
    this.mappedWardNames = const [],
  });

  factory LegacyDistrictReferenceDto.fromJson(Map<String, dynamic> json) {
    final raw = json['mappedWardNames'] as List<dynamic>? ?? const [];
    return LegacyDistrictReferenceDto(
      code: (json['code'] ?? '').toString(),
      name: (json['name'] ?? '').toString(),
      provinceCode: (json['provinceCode'] ?? '01').toString(),
      mappedWardCount: (json['mappedWardCount'] as num?)?.toInt() ?? 0,
      mappedWardNames: raw.map((e) => e.toString()).toList(),
    );
  }
}

class GetReferenceAreasResponse {
  final List<CampusReferenceDto> campuses;
  final List<WardReferenceDto> wards;
  final List<LegacyDistrictReferenceDto> legacyDistricts;

  const GetReferenceAreasResponse({
    this.campuses = const [],
    this.wards = const [],
    this.legacyDistricts = const [],
  });

  factory GetReferenceAreasResponse.fromJson(Map<String, dynamic> json) {
    return GetReferenceAreasResponse(
      campuses: (json['campuses'] as List<dynamic>? ?? const [])
          .whereType<Map<String, dynamic>>()
          .map(CampusReferenceDto.fromJson)
          .toList(),
      wards: (json['wards'] as List<dynamic>? ?? const [])
          .whereType<Map<String, dynamic>>()
          .map(WardReferenceDto.fromJson)
          .toList(),
      legacyDistricts: (json['legacyDistricts'] as List<dynamic>? ?? const [])
          .whereType<Map<String, dynamic>>()
          .map(LegacyDistrictReferenceDto.fromJson)
          .toList(),
    );
  }
}

class AdminAreaSelection {
  final String provinceCode;
  final String? wardCode;
  final String? wardName;
  final String? legacyDistrictCode;
  final String? legacyDistrictName;

  const AdminAreaSelection({
    required this.provinceCode,
    this.wardCode,
    this.wardName,
    this.legacyDistrictCode,
    this.legacyDistrictName,
  });
}

class GeocodeResultDto {
  final double latitude;
  final double longitude;
  final String displayAddress;
  final bool isFallback;

  const GeocodeResultDto({
    required this.latitude,
    required this.longitude,
    required this.displayAddress,
    this.isFallback = false,
  });

  factory GeocodeResultDto.fromJson(Map<String, dynamic> json) {
    return GeocodeResultDto(
      latitude: (json['latitude'] as num?)?.toDouble() ?? 0.0,
      longitude: (json['longitude'] as num?)?.toDouble() ?? 0.0,
      displayAddress:
          (json['displayAddress'] ?? json['formattedAddress'] ?? '').toString(),
      isFallback: json['isFallback'] == true,
    );
  }
}

const List<CampusReferenceDto> defaultFallbackCampuses = [
  CampusReferenceDto(
    id: 1,
    code: 'fpt-hoa-lac',
    universityName: 'Trường Đại học FPT Hà Nội',
    campusName: 'Cơ sở Khu CNC Hòa Lạc',
    shortLabel: 'ĐH FPT Hà Nội - Hòa Lạc',
    address: 'Khu Công nghệ cao Hòa Lạc, Xã Hòa Lạc, Hà Nội',
    provinceCode: '01',
    wardCode: '09988',
    legacyDistrictCode: '276',
    latitude: 21.0131,
    longitude: 105.5262,
  ),
  CampusReferenceDto(
    id: 2,
    code: 'vnu-xuan-thuy',
    universityName: 'Đại học Quốc gia Hà Nội',
    campusName: 'Cơ sở 144 Xuân Thủy',
    shortLabel: 'ĐHQGHN - Cổng Xuân Thủy',
    address: '144 Xuân Thủy, Cầu Giấy, Hà Nội',
    provinceCode: '01',
    wardCode: '00166',
    legacyDistrictCode: '005',
    latitude: 21.0375,
    longitude: 105.7845,
  ),
  CampusReferenceDto(
    id: 3,
    code: 'hvnh-chua-boc',
    universityName: 'Học viện Ngân hàng',
    campusName: 'Trụ sở chính 12 Chùa Bộc',
    shortLabel: 'HV Ngân hàng - Chùa Bộc',
    address: '12 Chùa Bộc, Đống Đa, Hà Nội',
    provinceCode: '01',
    legacyDistrictCode: '006',
    latitude: 21.0091,
    longitude: 105.8286,
  ),
  CampusReferenceDto(
    id: 4,
    code: 'hust-giai-phong',
    universityName: 'Đại học Bách khoa Hà Nội',
    campusName: 'Cổng Giải Phóng',
    shortLabel: 'ĐH Bách khoa HN - Giải Phóng',
    address: 'Số 1 Đại Cồ Việt, Hai Bà Trưng, Hà Nội',
    provinceCode: '01',
    legacyDistrictCode: '007',
    latitude: 21.0051,
    longitude: 105.8433,
  ),
];
