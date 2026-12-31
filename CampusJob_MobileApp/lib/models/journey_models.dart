import 'package:flutter/material.dart';
import '../core/utils/journey_home_by.dart';
import 'job_model.dart';

const String baselineEstimateDisclaimer =
    'Ước tính thông thường (chưa tính biến động giao thông theo giờ)';

class JourneyOriginDraft {
  final double latitude;
  final double longitude;
  final String label;
  final String source; // 'campus' | 'radius' | 'gps' | 'map-pin'

  const JourneyOriginDraft({
    required this.latitude,
    required this.longitude,
    required this.label,
    required this.source,
  });

  Map<String, dynamic> toApiJson({String? overrideLabel}) => {
        'latitude': latitude,
        'longitude': longitude,
        'label': overrideLabel ?? label,
      };
}

class JourneyAfterShiftDraft {
  final String direction; // 'school-to-home' | 'home-to-school'
  final JourneyOriginDraft? destination;
  final String mustArriveByAt; // '' or 'YYYY-MM-DDTHH:mm:ss' or 'HH:mm'
  /// Giờ muốn về nhà "HH:mm" (chỉ chiều về nhà); '' là không giới hạn.
  final String homeBy;
  final String deadlineMode; // 'required' | 'preferred'
  final int bufferMinutes;

  const JourneyAfterShiftDraft({
    this.direction = 'school-to-home',
    this.destination,
    this.mustArriveByAt = '',
    this.homeBy = '',
    this.deadlineMode = 'required',
    this.bufferMinutes = 0,
  });

  JourneyAfterShiftDraft copyWith({
    String? direction,
    JourneyOriginDraft? destination,
    bool clearDestination = false,
    String? mustArriveByAt,
    String? homeBy,
    String? deadlineMode,
    int? bufferMinutes,
  }) {
    return JourneyAfterShiftDraft(
      direction: direction ?? this.direction,
      destination:
          clearDestination ? null : (destination ?? this.destination),
      mustArriveByAt: mustArriveByAt ?? this.mustArriveByAt,
      homeBy: homeBy ?? this.homeBy,
      deadlineMode: deadlineMode ?? this.deadlineMode,
      bufferMinutes: bufferMinutes ?? this.bufferMinutes,
    );
  }
}

class JourneyAfterShiftDto {
  final String direction;
  final String destinationLabel;
  final String deadlineMode;
  final String? mustArriveByAt;
  final int bufferMinutes;

  const JourneyAfterShiftDto({
    required this.direction,
    required this.destinationLabel,
    required this.deadlineMode,
    this.mustArriveByAt,
    this.bufferMinutes = 0,
  });

  factory JourneyAfterShiftDto.fromJson(Map<String, dynamic> json) {
    return JourneyAfterShiftDto(
      direction: (json['direction'] ?? 'school-to-home').toString(),
      destinationLabel: (json['destinationLabel'] ?? 'Điểm đến').toString(),
      deadlineMode: (json['deadlineMode'] ?? 'required').toString(),
      mustArriveByAt: json['mustArriveByAt'] as String?,
      bufferMinutes: (json['bufferMinutes'] as num?)?.toInt() ?? 0,
    );
  }
}

class JourneyAfterShiftOccurrenceDto {
  final String shiftEndLocal;
  final String? arrivalLocal;
  final String? arrivalLowLocal;
  final String? arrivalHighLocal;
  final String? mustArriveByAt;
  final int? deadlineSlackMinutes;
  final String deadlineStatus;
  final bool? meetsRequiredConstraints;
  final int? totalTravelMinutes;
  final int? extraTravelMinutes;
  final int? extraTravelMeters;

  const JourneyAfterShiftOccurrenceDto({
    required this.shiftEndLocal,
    this.arrivalLocal,
    this.arrivalLowLocal,
    this.arrivalHighLocal,
    this.mustArriveByAt,
    this.deadlineSlackMinutes,
    required this.deadlineStatus,
    this.meetsRequiredConstraints,
    this.totalTravelMinutes,
    this.extraTravelMinutes,
    this.extraTravelMeters,
  });

  factory JourneyAfterShiftOccurrenceDto.fromJson(Map<String, dynamic> json) {
    return JourneyAfterShiftOccurrenceDto(
      shiftEndLocal: (json['shiftEndLocal'] ?? '').toString(),
      arrivalLocal: json['arrivalLocal'] as String?,
      arrivalLowLocal: json['arrivalLowLocal'] as String?,
      arrivalHighLocal: json['arrivalHighLocal'] as String?,
      mustArriveByAt: json['mustArriveByAt'] as String?,
      deadlineSlackMinutes: (json['deadlineSlackMinutes'] as num?)?.toInt(),
      deadlineStatus: (json['deadlineStatus'] ?? 'NOT_SET').toString(),
      meetsRequiredConstraints: json['meetsRequiredConstraints'] as bool?,
      totalTravelMinutes: (json['totalTravelMinutes'] as num?)?.toInt(),
      extraTravelMinutes: (json['extraTravelMinutes'] as num?)?.toInt(),
      extraTravelMeters: (json['extraTravelMeters'] as num?)?.toInt(),
    );
  }
}

class JourneyLegEstimateDto {
  final String status;
  final int? durationMin;
  final int? durationLowMin;
  final int? durationHighMin;
  final int? distanceMeters;
  final String basis;
  final String basisLabel;
  final String provider;
  final String calculatedAtUtc;
  final String? qualityReason;
  final bool fromCache;

  const JourneyLegEstimateDto({
    required this.status,
    this.durationMin,
    this.durationLowMin,
    this.durationHighMin,
    this.distanceMeters,
    required this.basis,
    required this.basisLabel,
    required this.provider,
    required this.calculatedAtUtc,
    this.qualityReason,
    this.fromCache = false,
  });

  factory JourneyLegEstimateDto.fromJson(Map<String, dynamic> json) {
    return JourneyLegEstimateDto(
      status: (json['status'] ?? 'ROUTE_UNAVAILABLE').toString(),
      durationMin: (json['durationMin'] as num?)?.toInt(),
      durationLowMin: (json['durationLowMin'] as num?)?.toInt(),
      durationHighMin: (json['durationHighMin'] as num?)?.toInt(),
      distanceMeters: (json['distanceMeters'] as num?)?.toInt(),
      basis: (json['basis'] ?? 'Unknown').toString(),
      basisLabel: (json['basisLabel'] ?? '').toString(),
      provider: (json['provider'] ?? 'trackasia').toString(),
      calculatedAtUtc: (json['calculatedAtUtc'] ?? '').toString(),
      qualityReason: json['qualityReason'] as String?,
      fromCache: json['fromCache'] == true,
    );
  }
}

class JourneyOccurrenceEvaluationDto {
  final String shiftRef;
  final String? shiftName;
  final String workDate;
  final String startTime;
  final String endTime;
  final bool isOvernight;
  final int remainingSlots;
  final String departAtLocal;
  final String? expectedArrivalLocal;
  final String desiredArrivalLocal;
  final String shiftStartLocal;
  final String verdict;
  final int? waitMinutes;
  final int? bufferSlackMinutes;
  final int? lateMinutes;
  final String reasonText;
  final String? waitNote;
  final JourneyAfterShiftOccurrenceDto? afterShift;

  const JourneyOccurrenceEvaluationDto({
    required this.shiftRef,
    this.shiftName,
    required this.workDate,
    required this.startTime,
    required this.endTime,
    this.isOvernight = false,
    this.remainingSlots = 0,
    required this.departAtLocal,
    this.expectedArrivalLocal,
    required this.desiredArrivalLocal,
    required this.shiftStartLocal,
    required this.verdict,
    this.waitMinutes,
    this.bufferSlackMinutes,
    this.lateMinutes,
    required this.reasonText,
    this.waitNote,
    this.afterShift,
  });

  factory JourneyOccurrenceEvaluationDto.fromJson(Map<String, dynamic> json) {
    return JourneyOccurrenceEvaluationDto(
      shiftRef: (json['shiftRef'] ?? '').toString(),
      shiftName: json['shiftName'] as String?,
      workDate: (json['workDate'] ?? '').toString(),
      startTime: (json['startTime'] ?? '').toString(),
      endTime: (json['endTime'] ?? '').toString(),
      isOvernight: json['isOvernight'] == true,
      remainingSlots: (json['remainingSlots'] as num?)?.toInt() ?? 0,
      departAtLocal: (json['departAtLocal'] ?? '').toString(),
      expectedArrivalLocal: json['expectedArrivalLocal'] as String?,
      desiredArrivalLocal: (json['desiredArrivalLocal'] ?? '').toString(),
      shiftStartLocal: (json['shiftStartLocal'] ?? '').toString(),
      verdict: (json['verdict'] ?? 'UNAVAILABLE').toString(),
      waitMinutes: (json['waitMinutes'] as num?)?.toInt(),
      bufferSlackMinutes: (json['bufferSlackMinutes'] as num?)?.toInt(),
      lateMinutes: (json['lateMinutes'] as num?)?.toInt(),
      reasonText: (json['reasonText'] ?? '').toString(),
      waitNote: json['waitNote'] as String?,
      afterShift: json['afterShift'] is Map<String, dynamic>
          ? JourneyAfterShiftOccurrenceDto.fromJson(
              json['afterShift'] as Map<String, dynamic>,
            )
          : null,
    );
  }
}

class JourneyJobEvaluationDto {
  final int jobId;
  final String title;
  final String companyName;
  final String address;
  final int jobType;
  final String? locationKey;
  final double? latitude;
  final double? longitude;
  final String summaryVerdict;
  final String summaryReason;
  final JourneyLegEstimateDto? outboundLeg;
  final List<JourneyOccurrenceEvaluationDto> occurrences;
  final String? nextAvailableWorkDate;
  final JourneyLegEstimateDto? afterShiftLeg;
  final String? salaryLabel;

  const JourneyJobEvaluationDto({
    required this.jobId,
    required this.title,
    required this.companyName,
    required this.address,
    required this.jobType,
    this.locationKey,
    this.latitude,
    this.longitude,
    required this.summaryVerdict,
    required this.summaryReason,
    this.outboundLeg,
    this.occurrences = const [],
    this.nextAvailableWorkDate,
    this.afterShiftLeg,
    this.salaryLabel,
  });

  factory JourneyJobEvaluationDto.fromJson(Map<String, dynamic> json) {
    final rawOccs = json['occurrences'] as List<dynamic>? ?? const [];
    return JourneyJobEvaluationDto(
      jobId: (json['jobId'] as num?)?.toInt() ?? 0,
      title: (json['title'] ?? '').toString(),
      companyName: (json['companyName'] ?? '').toString(),
      address: (json['address'] ?? '').toString(),
      jobType: parseJobTypeInt(json['jobType']),
      locationKey: json['locationKey'] as String?,
      latitude: (json['latitude'] as num?)?.toDouble(),
      longitude: (json['longitude'] as num?)?.toDouble(),
      summaryVerdict: (json['summaryVerdict'] ?? 'UNAVAILABLE').toString(),
      summaryReason: (json['summaryReason'] ?? '').toString(),
      outboundLeg: json['outboundLeg'] is Map<String, dynamic>
          ? JourneyLegEstimateDto.fromJson(
              json['outboundLeg'] as Map<String, dynamic>,
            )
          : null,
      occurrences: rawOccs
          .whereType<Map<String, dynamic>>()
          .map(JourneyOccurrenceEvaluationDto.fromJson)
          .toList(),
      nextAvailableWorkDate: json['nextAvailableWorkDate'] as String?,
      afterShiftLeg: json['afterShiftLeg'] is Map<String, dynamic>
          ? JourneyLegEstimateDto.fromJson(
              json['afterShiftLeg'] as Map<String, dynamic>,
            )
          : null,
      salaryLabel: json['salaryLabel'] as String?,
    );
  }
}

class EvaluateJourneyResponse {
  final String evaluatedAtUtc;
  final String travelMode;
  final String originLabel;
  final String workDate;
  final String departTime;
  final int bufferMinutes;
  final String estimateDisclaimer;
  final List<JourneyJobEvaluationDto> results;
  final JourneyAfterShiftDto? afterShift;

  const EvaluateJourneyResponse({
    required this.evaluatedAtUtc,
    required this.travelMode,
    required this.originLabel,
    required this.workDate,
    required this.departTime,
    required this.bufferMinutes,
    required this.estimateDisclaimer,
    this.results = const [],
    this.afterShift,
  });

  factory EvaluateJourneyResponse.fromJson(Map<String, dynamic> json) {
    final rawResults = json['results'] as List<dynamic>? ?? const [];
    return EvaluateJourneyResponse(
      evaluatedAtUtc: (json['evaluatedAtUtc'] ?? '').toString(),
      travelMode: (json['travelMode'] ?? 'moto').toString(),
      originLabel: (json['originLabel'] ?? '').toString(),
      workDate: (json['workDate'] ?? '').toString(),
      departTime: (json['departTime'] ?? '').toString(),
      bufferMinutes: (json['bufferMinutes'] as num?)?.toInt() ?? 10,
      estimateDisclaimer:
          (json['estimateDisclaimer'] ?? baselineEstimateDisclaimer).toString(),
      results: rawResults
          .whereType<Map<String, dynamic>>()
          .map(JourneyJobEvaluationDto.fromJson)
          .toList(),
      afterShift: json['afterShift'] is Map<String, dynamic>
          ? JourneyAfterShiftDto.fromJson(
              json['afterShift'] as Map<String, dynamic>,
            )
          : null,
    );
  }
}

class JourneyVerdictMeta {
  final String label;
  final String icon;
  final Color bgColor;
  final Color borderColor;
  final Color textColor;
  final Color dotColor;

  const JourneyVerdictMeta({
    required this.label,
    required this.icon,
    required this.bgColor,
    required this.borderColor,
    required this.textColor,
    required this.dotColor,
  });
}

// Mặc định là ước tính cơ bản để nơi nào quên truyền nguồn cũng không thể hiện nhầm "Kịp giờ".
JourneyVerdictMeta getJourneyVerdictMeta(String? verdict,
    {bool twoLegs = false, String basis = 'Baseline', int? lateMinutes}) {
  final forecast = basis == 'Forecast';
  switch (verdict) {
    case 'ON_TIME_WITH_BUFFER':
      return JourneyVerdictMeta(
        label: forecast ? 'Kịp giờ' : 'Có thể kịp',
        icon: '✓',
        bgColor: const Color(0xFFD1FAE5),
        borderColor: const Color(0xFFA7F3D0),
        textColor: const Color(0xFF065F46),
        dotColor: const Color(0xFF10B981),
      );
    case 'SHORT_BUFFER':
      return JourneyVerdictMeta(
        label: forecast ? 'Sát giờ' : 'Có thể sát giờ',
        icon: '⚠',
        bgColor: const Color(0xFFFEF3C7),
        borderColor: const Color(0xFFFCD34D),
        textColor: const Color(0xFF78350F),
        dotColor: const Color(0xFFF59E0B),
      );
    case 'AT_RISK_LATE':
      return const JourneyVerdictMeta(
        label: 'Có nguy cơ trễ ca',
        icon: '⚠',
        bgColor: Color(0xFFFFEDD5),
        borderColor: Color(0xFFFDBA74),
        textColor: Color(0xFF7C2D12),
        dotColor: Color(0xFFF97316),
      );
    case 'LATE':
      return JourneyVerdictMeta(
        label: !forecast
            ? 'Có thể trễ'
            : (lateMinutes ?? 0) > 0
                ? 'Trễ khoảng $lateMinutes phút'
                : 'Trễ giờ',
        icon: '✕',
        bgColor: const Color(0xFFFEE2E2),
        borderColor: const Color(0xFFFECACA),
        textColor: const Color(0xFFB91C1C),
        dotColor: const Color(0xFFEF4444),
      );
    case 'NO_ROUTE':
      return const JourneyVerdictMeta(
        label: 'Không có tuyến',
        icon: '⊘',
        bgColor: Color(0xFFE2E8F0),
        borderColor: Color(0xFFCBD5E1),
        textColor: Color(0xFF334155),
        dotColor: Color(0xFF64748B),
      );
    case 'ROUTE_UNAVAILABLE':
      return const JourneyVerdictMeta(
        label: 'Chưa tính được',
        icon: '…',
        bgColor: Color(0xFFF1F5F9),
        borderColor: Color(0xFFE2E8F0),
        textColor: Color(0xFF475569),
        dotColor: Color(0xFF94A3B8),
      );
    case 'NOT_EVALUATED_LIMIT_REACHED':
      return JourneyVerdictMeta(
        label: twoLegs ? 'Vượt giới hạn lượt tính' : 'Vượt giới hạn 40 điểm',
        icon: '⋯',
        bgColor: const Color(0xFFF1F5F9),
        borderColor: const Color(0xFFE2E8F0),
        textColor: const Color(0xFF475569),
        dotColor: const Color(0xFF94A3B8),
      );
    case 'NO_SHIFT_ON_DATE':
      return const JourneyVerdictMeta(
        label: 'Không có ca ngày này',
        icon: '📅',
        bgColor: Color(0xFFF1F5F9),
        borderColor: Color(0xFFE2E8F0),
        textColor: Color(0xFF475569),
        dotColor: Color(0xFF94A3B8),
      );
    case 'NOT_SHIFT_BASED':
      return const JourneyVerdictMeta(
        label: 'Việc theo dự án',
        icon: '📋',
        bgColor: Color(0xFFF0FDFA),
        borderColor: Color(0xFF99F6E4),
        textColor: Color(0xFF115E59),
        dotColor: Color(0xFF14B8A6),
      );
    default:
      return const JourneyVerdictMeta(
        label: 'Hết chỗ / Đã đóng',
        icon: '—',
        bgColor: Color(0xFFF1F5F9),
        borderColor: Color(0xFFE2E8F0),
        textColor: Color(0xFF64748B),
        dotColor: Color(0xFF94A3B8),
      );
  }
}

String formatDistanceMetersVi(int? meters) {
  if (meters == null || meters < 0) return '';
  if (meters < 1000) return '$meters m';
  return '${(meters / 1000).toStringAsFixed(1)} km';
}

String formatLegTravelSummary(
  JourneyLegEstimateDto? leg, {
  String travelMode = 'moto',
}) {
  if (leg == null) return 'Chưa tính được thời gian di chuyển';
  if (leg.status == 'NO_ROUTE') {
    return leg.qualityReason ?? 'Không tìm được tuyến phù hợp cho phương tiện này';
  }
  if (leg.status == 'NOT_EVALUATED_LIMIT_REACHED') {
    return leg.qualityReason ?? 'Chưa tính do vượt trần 40 địa điểm/lượt';
  }
  if (leg.status != 'OK' || leg.durationMin == null) {
    return leg.qualityReason ?? 'Chưa tính được thời gian di chuyển';
  }
  final modeLabel = travelMode == 'walk' ? 'đi bộ' : 'xe máy';
  final distStr = formatDistanceMetersVi(leg.distanceMeters);
  final distPart = distStr.isNotEmpty ? ' · $distStr' : '';
  final lo = leg.durationLowMin ?? leg.durationMin!;
  final hi = leg.durationHighMin ?? leg.durationMin!;
  if (lo < hi) {
    return '$lo–$hi phút $modeLabel$distPart';
  }
  return '~${leg.durationMin} phút $modeLabel$distPart';
}

class JourneyVerdictCounts {
  final int onTime;
  final int shortBuffer;
  final int late;
  final int unavailable;

  const JourneyVerdictCounts({
    this.onTime = 0,
    this.shortBuffer = 0,
    this.late = 0,
    this.unavailable = 0,
  });
}

JourneyVerdictCounts summarizeJourneyVerdicts(
  List<JourneyJobEvaluationDto> results,
) {
  int onTime = 0;
  int shortBuffer = 0;
  int late = 0;
  int unavailable = 0;
  for (final r in results) {
    switch (r.summaryVerdict) {
      case 'ON_TIME_WITH_BUFFER':
        onTime++;
        break;
      case 'SHORT_BUFFER':
      case 'AT_RISK_LATE':
        shortBuffer++;
        break;
      case 'LATE':
        late++;
        break;
      default:
        unavailable++;
        break;
    }
  }
  return JourneyVerdictCounts(
    onTime: onTime,
    shortBuffer: shortBuffer,
    late: late,
    unavailable: unavailable,
  );
}

String normalizeDepartTimeToApi(String hhmm) {
  final trimmed = hhmm.trim();
  if (trimmed.length == 5 && trimmed.contains(':')) return '$trimmed:00';
  return trimmed;
}

// Work with calendar dates only. The API expects Vietnam wall time without a zone suffix.
String nextJourneyDate(String workDate) {
  final date = DateTime.parse('${workDate}T00:00:00Z');
  return date.add(const Duration(days: 1)).toIso8601String().split('T').first;
}

String? resolveJourneyDeadline(String workDate, String departTime, String raw) {
  final value = raw.trim();
  if (value.isEmpty) return null;
  // Preserve an explicit day, including an invalid same-day choice for validation.
  if (value.contains('T')) return value;
  final arrival = normalizeDepartTimeToApi(value);
  final nextDay = arrival.compareTo(normalizeDepartTimeToApi(departTime)) <= 0;
  return '${nextDay ? nextJourneyDate(workDate) : workDate}T$arrival';
}

/// Phần "hành trình sau ca" gửi lên API. Chiều về nhà dùng giờ muốn về, chiều đến trường dùng hạn đến.
Map<String, dynamic>? afterShiftToApiJson(
    JourneyAfterShiftDraft? draft, String workDate, String departTime) {
  final destination = draft?.destination;
  if (draft == null || destination == null) return null;
  final toHome = draft.direction == 'school-to-home';
  return {
    'direction': draft.direction,
    'destination': {
      'latitude': destination.latitude,
      'longitude': destination.longitude,
    },
    'mustArriveByAt': toHome
        ? switch (resolveHomeBy(workDate, draft.homeBy)) {
            final value? => '$value:00',
            null => null,
          }
        : resolveJourneyDeadline(workDate, departTime, draft.mustArriveByAt),
    'deadlineMode': toHome ? 'required' : draft.deadlineMode,
    'bufferMinutes': draft.bufferMinutes,
  };
}

String defaultLocalDateIso() {
  final now = DateTime.now();
  final y = now.year.toString().padLeft(4, '0');
  final m = now.month.toString().padLeft(2, '0');
  final d = now.day.toString().padLeft(2, '0');
  return '$y-$m-$d';
}

String formatLocalTimeHHmm(String? isoLocal) {
  if (isoLocal == null || isoLocal.isEmpty) return '';
  final tIdx = isoLocal.indexOf('T');
  if (tIdx >= 0 && isoLocal.length >= tIdx + 6) {
    return isoLocal.substring(tIdx + 1, tIdx + 6);
  }
  return isoLocal.length >= 5 ? isoLocal.substring(0, 5) : isoLocal;
}

String formatShiftSpanHHmm(String? startTime, String? endTime) {
  final s = (startTime ?? '').length >= 5
      ? startTime!.substring(0, 5)
      : (startTime ?? '');
  final e = (endTime ?? '').length >= 5
      ? endTime!.substring(0, 5)
      : (endTime ?? '');
  if (s.isEmpty && e.isEmpty) return '';
  return '$s–$e';
}

String formatShortDateDdMm(String? isoDate) {
  if (isoDate == null || isoDate.isEmpty) return '';
  final parts = isoDate.split('-');
  if (parts.length != 3) return isoDate;
  return '${parts[2]}/${parts[1]}';
}
