/// DTO cho đường đi thật, ca làm thêm và kiểm tra cả tuần.
/// Mọi kết luận do backend trả về; thiếu trường thì đọc thành giá trị an toàn.
library;

String _text(Object? value) => (value ?? '').toString();
String? _textOrNull(Object? value) => value?.toString();
int? _intOrNull(Object? value) => value is num ? value.toInt() : null;
int _int(Object? value) => _intOrNull(value) ?? 0;
double _double(Object? value) => value is num ? value.toDouble() : 0;

List<T> _list<T>(Object? value, T Function(Map<String, dynamic>) parse) => [
      if (value is List)
        for (final item in value)
          if (item is Map) parse(item.cast<String, dynamic>()),
    ];

T? _object<T>(Object? value, T Function(Map<String, dynamic>) parse) =>
    value is Map ? parse(value.cast<String, dynamic>()) : null;

/// Một điểm gửi lên server. Không bao giờ lưu xuống máy.
class JourneyPoint {
  final double latitude;
  final double longitude;

  const JourneyPoint(this.latitude, this.longitude);

  Map<String, dynamic> toJson() =>
      {'latitude': latitude, 'longitude': longitude};
}

/// Ứng viên đang ở đâu trong giờ bận giữa hai ca: 'SCHOOL' | 'HOME' | 'STAY'.
class RouteMidStop {
  final String place;
  final String busyFrom; // HH:mm:ss
  final String busyTo;
  final JourneyPoint? location;

  const RouteMidStop({
    required this.place,
    required this.busyFrom,
    required this.busyTo,
    this.location,
  });

  RouteMidStop at(JourneyPoint? point) => RouteMidStop(
      place: place, busyFrom: busyFrom, busyTo: busyTo, location: point);

  Map<String, dynamic> toJson() => {
        'place': place,
        'busyFrom': busyFrom,
        'busyTo': busyTo,
        if (location != null) 'location': location!.toJson(),
      };
}

/// Ca 2 được ghép khi vẽ đường.
class SecondShiftChoice {
  final int jobId;
  final String shiftRef;
  final int restMinutes;
  final RouteMidStop? midStop;

  const SecondShiftChoice({
    required this.jobId,
    required this.shiftRef,
    required this.restMinutes,
    this.midStop,
  });

  SecondShiftChoice copyWith({int? restMinutes}) => SecondShiftChoice(
        jobId: jobId,
        shiftRef: shiftRef,
        restMinutes: restMinutes ?? this.restMinutes,
        midStop: midStop,
      );

  SecondShiftChoice withMidStop(RouteMidStop? stop) => SecondShiftChoice(
        jobId: jobId,
        shiftRef: shiftRef,
        restMinutes: restMinutes,
        midStop: stop,
      );

  Map<String, dynamic> toJson() => {
        'jobId': jobId,
        'shiftRef': shiftRef,
        'restMinutes': restMinutes,
        if (midStop != null) 'midStop': midStop!.toJson(),
      };
}

class RoutePlanRequest {
  final int jobId;
  final String shiftRef;
  final String workDate;
  final JourneyPoint origin;
  final String departTime; // HH:mm:ss
  final String travelMode;
  final int bufferMinutes;
  final Map<String, dynamic>? afterShift;
  final SecondShiftChoice? secondShift;

  const RoutePlanRequest({
    required this.jobId,
    required this.shiftRef,
    required this.workDate,
    required this.origin,
    required this.departTime,
    required this.travelMode,
    required this.bufferMinutes,
    this.afterShift,
    this.secondShift,
  });

  RoutePlanRequest withSecondShift(SecondShiftChoice? choice) =>
      RoutePlanRequest(
        jobId: jobId,
        shiftRef: shiftRef,
        workDate: workDate,
        origin: origin,
        departTime: departTime,
        travelMode: travelMode,
        bufferMinutes: bufferMinutes,
        afterShift: afterShift,
        secondShift: choice,
      );

  Map<String, dynamic> toJson() => {
        'jobId': jobId,
        'shiftRef': shiftRef,
        'workDate': workDate,
        'origin': origin.toJson(),
        'departTime': departTime,
        'travelMode': travelMode,
        'bufferMinutes': bufferMinutes,
        if (afterShift != null) 'afterShift': afterShift,
        if (secondShift != null) 'secondShift': secondShift!.toJson(),
      };
}

class RouteStepDto {
  final String text;
  final int distanceMeters;

  const RouteStepDto({required this.text, required this.distanceMeters});

  factory RouteStepDto.fromJson(Map<String, dynamic> json) => RouteStepDto(
        text: _text(json['text']),
        distanceMeters: _int(json['distanceMeters']),
      );
}

class RouteOptionDto {
  final String routeId;
  final int distanceMeters;
  final int durationMin;
  final int? freeFlowMin;
  final String arriveLocal;
  final String verdict;
  final int? lateMinutes;
  final String reasonText;
  final String polyline;
  final List<RouteStepDto> steps;
  final String? deadlineStatus;
  final int? deadlineSlackMinutes;

  const RouteOptionDto({
    required this.routeId,
    this.distanceMeters = 0,
    this.durationMin = 0,
    this.freeFlowMin,
    this.arriveLocal = '',
    this.verdict = '',
    this.lateMinutes,
    this.reasonText = '',
    this.polyline = '',
    this.steps = const [],
    this.deadlineStatus,
    this.deadlineSlackMinutes,
  });

  factory RouteOptionDto.fromJson(Map<String, dynamic> json) => RouteOptionDto(
        routeId: _text(json['routeId']),
        distanceMeters: _int(json['distanceMeters']),
        durationMin: _int(json['durationMin']),
        freeFlowMin: _intOrNull(json['freeFlowMin']),
        arriveLocal: _text(json['arriveLocal']),
        verdict: _text(json['verdict']),
        lateMinutes: _intOrNull(json['lateMinutes']),
        reasonText: _text(json['reasonText']),
        polyline: _text(json['polyline']),
        steps: _list(json['steps'], RouteStepDto.fromJson),
        deadlineStatus: _textOrNull(json['deadlineStatus']),
        deadlineSlackMinutes: _intOrNull(json['deadlineSlackMinutes']),
      );
}

class RouteLegDto {
  /// TO_SHIFT | AFTER_SHIFT | TO_MID_STOP | BETWEEN_SHIFTS | FROM_MID_STOP
  final String kind;
  final String status;
  final String? statusText;
  final String basis;
  final String? fallbackReason;
  final String departLocal;
  final double fromLatitude;
  final double fromLongitude;
  final double toLatitude;
  final double toLongitude;
  final List<RouteOptionDto> routes;
  final String? latestDepartLocal;

  const RouteLegDto({
    required this.kind,
    this.status = 'ROUTE_UNAVAILABLE',
    this.statusText,
    this.basis = 'Baseline',
    this.fallbackReason,
    this.departLocal = '',
    this.fromLatitude = 0,
    this.fromLongitude = 0,
    this.toLatitude = 0,
    this.toLongitude = 0,
    this.routes = const [],
    this.latestDepartLocal,
  });

  bool get sameLocation =>
      fromLatitude == toLatitude && fromLongitude == toLongitude;

  factory RouteLegDto.fromJson(Map<String, dynamic> json) => RouteLegDto(
        kind: _text(json['kind']),
        status: _textOrNull(json['status']) ?? 'ROUTE_UNAVAILABLE',
        statusText: _textOrNull(json['statusText']),
        basis: _textOrNull(json['basis']) ?? 'Baseline',
        fallbackReason: _textOrNull(json['fallbackReason']),
        departLocal: _text(json['departLocal']),
        fromLatitude: _double(json['fromLatitude']),
        fromLongitude: _double(json['fromLongitude']),
        toLatitude: _double(json['toLatitude']),
        toLongitude: _double(json['toLongitude']),
        routes: _list(json['routes'], RouteOptionDto.fromJson),
        latestDepartLocal: _textOrNull(json['latestDepartLocal']),
      );
}

class RouteShiftDto {
  final String shiftRef;
  final String? shiftName;
  final String workDate;
  final String startLocal;
  final String endLocal;
  final bool isOvernight;

  const RouteShiftDto({
    required this.shiftRef,
    this.shiftName,
    this.workDate = '',
    this.startLocal = '',
    this.endLocal = '',
    this.isOvernight = false,
  });

  factory RouteShiftDto.fromJson(Map<String, dynamic> json) => RouteShiftDto(
        shiftRef: _text(json['shiftRef']),
        shiftName: _textOrNull(json['shiftName']),
        workDate: _text(json['workDate']),
        startLocal: _text(json['startLocal']),
        endLocal: _text(json['endLocal']),
        isOvernight: json['isOvernight'] == true,
      );
}

class RouteSecondShiftDto {
  final int jobId;
  final String title;
  final String companyName;
  final String shiftRef;
  final String startLocal;
  final String endLocal;
  final int restMinutes;

  const RouteSecondShiftDto({
    required this.jobId,
    this.title = '',
    this.companyName = '',
    this.shiftRef = '',
    this.startLocal = '',
    this.endLocal = '',
    this.restMinutes = 0,
  });

  factory RouteSecondShiftDto.fromJson(Map<String, dynamic> json) =>
      RouteSecondShiftDto(
        jobId: _int(json['jobId']),
        title: _text(json['title']),
        companyName: _text(json['companyName']),
        shiftRef: _text(json['shiftRef']),
        startLocal: _text(json['startLocal']),
        endLocal: _text(json['endLocal']),
        restMinutes: _int(json['restMinutes']),
      );
}

class RoutePlanResponse {
  final int jobId;
  final String title;
  final String companyName;
  final String address;
  final String status;
  final String? statusText;
  final String travelMode;
  final RouteShiftDto? shift;
  final String? latestDepartLocal;
  final bool latestDepartPassed;
  final List<RouteLegDto> legs;
  final String? finalArrivalLocal;
  final bool? meetsDeadline;
  final String? afterShiftDirection;
  final String? deadlineMode;
  final String? mustArriveByAt;
  final int afterShiftBufferMinutes;
  final RouteSecondShiftDto? secondShift;
  final String? secondShiftStatusText;

  const RoutePlanResponse({
    required this.jobId,
    this.title = '',
    this.companyName = '',
    this.address = '',
    this.status = 'UNAVAILABLE',
    this.statusText,
    this.travelMode = 'moto',
    this.shift,
    this.latestDepartLocal,
    this.latestDepartPassed = false,
    this.legs = const [],
    this.finalArrivalLocal,
    this.meetsDeadline,
    this.afterShiftDirection,
    this.deadlineMode,
    this.mustArriveByAt,
    this.afterShiftBufferMinutes = 0,
    this.secondShift,
    this.secondShiftStatusText,
  });

  factory RoutePlanResponse.fromJson(Map<String, dynamic> json) {
    final after = json['afterShift'] is Map
        ? (json['afterShift'] as Map).cast<String, dynamic>()
        : const <String, dynamic>{};
    return RoutePlanResponse(
      jobId: _int(json['jobId']),
      title: _text(json['title']),
      companyName: _text(json['companyName']),
      address: _text(json['address']),
      status: _textOrNull(json['status']) ?? 'UNAVAILABLE',
      statusText: _textOrNull(json['statusText']),
      travelMode: _textOrNull(json['travelMode']) ?? 'moto',
      shift: _object(json['shift'], RouteShiftDto.fromJson),
      latestDepartLocal: _textOrNull(json['latestDepartLocal']),
      latestDepartPassed: json['latestDepartPassed'] == true,
      legs: _list(json['legs'], RouteLegDto.fromJson),
      finalArrivalLocal: _textOrNull(json['finalArrivalLocal']),
      meetsDeadline: json['meetsDeadline'] as bool?,
      afterShiftDirection: _textOrNull(after['direction']),
      deadlineMode: _textOrNull(after['deadlineMode']),
      mustArriveByAt: _textOrNull(after['mustArriveByAt']),
      afterShiftBufferMinutes: _int(after['bufferMinutes']),
      secondShift: _object(json['secondShift'], RouteSecondShiftDto.fromJson),
      secondShiftStatusText: _textOrNull(json['secondShiftStatusText']),
    );
  }
}

class SecondShiftRequest {
  final int jobId;
  final String shiftRef;
  final String workDate;
  final String travelMode;
  final int restMinutes;
  final JourneyPoint? home;
  final String? homeBy; // HH:mm:ss, giờ muốn về nhà
  final JourneyPoint? school;

  /// isoDay → 'SCHOOL' | 'HOME' | 'STAY'.
  final Map<int, String> midStops;

  const SecondShiftRequest({
    required this.jobId,
    required this.shiftRef,
    required this.workDate,
    required this.travelMode,
    required this.restMinutes,
    this.home,
    this.homeBy,
    this.school,
    this.midStops = const {},
  });

  Map<String, dynamic> toJson() => {
        'first': {'jobId': jobId, 'shiftRef': shiftRef, 'workDate': workDate},
        'travelMode': travelMode,
        'restMinutes': restMinutes,
        if (home != null) 'home': home!.toJson(),
        if (homeBy != null) 'homeBy': homeBy,
        if (school != null) 'school': school!.toJson(),
        if (midStops.isNotEmpty)
          'midStops': [
            for (final entry in midStops.entries)
              {'isoDay': entry.key, 'place': entry.value},
          ],
      };
}

class PairDayDto {
  final int isoDay;
  final String dayLabel;
  final String sampleDate;
  final bool hasFirstShift;
  final String? busyFrom;
  final String? busyTo;

  const PairDayDto({
    required this.isoDay,
    this.dayLabel = '',
    this.sampleDate = '',
    this.hasFirstShift = false,
    this.busyFrom,
    this.busyTo,
  });

  factory PairDayDto.fromJson(Map<String, dynamic> json) => PairDayDto(
        isoDay: _int(json['isoDay']),
        dayLabel: _text(json['dayLabel']),
        sampleDate: _text(json['sampleDate']),
        hasFirstShift: json['hasFirstShift'] == true,
        busyFrom: _textOrNull(json['busyFrom']),
        busyTo: _textOrNull(json['busyTo']),
      );
}

class MidStopQuestionDto {
  final int isoDay;
  final String dayLabel;
  final String busyFrom;
  final String busyTo;

  const MidStopQuestionDto({
    required this.isoDay,
    this.dayLabel = '',
    this.busyFrom = '',
    this.busyTo = '',
  });

  factory MidStopQuestionDto.fromJson(Map<String, dynamic> json) =>
      MidStopQuestionDto(
        isoDay: _int(json['isoDay']),
        dayLabel: _text(json['dayLabel']),
        busyFrom: _text(json['busyFrom']),
        busyTo: _text(json['busyTo']),
      );
}

class SecondShiftSuggestionDto {
  final int jobId;
  final String title;
  final String companyName;
  final String shiftRef;
  final String startLocal;
  final String endLocal;
  final bool isOvernight;
  final int travelMin;
  final int slackMin;
  final int addedWorkMinutes;
  final int? addedTravelMin;
  final int? laterHomeMin;
  final num? addedPay;
  final String salaryLabel;
  final List<String> warnings;
  final List<PairDayDto> days;

  /// Chỉ có ở việc hằng tuần.
  final String? endDate;
  final int? weeklyMinutes;

  /// Trống khi là khách hoặc chưa khai ngành và lương mong muốn.
  final String? fitGroup;
  final List<String> fitReasons;

  const SecondShiftSuggestionDto({
    required this.jobId,
    required this.shiftRef,
    this.title = '',
    this.companyName = '',
    this.startLocal = '',
    this.endLocal = '',
    this.isOvernight = false,
    this.travelMin = 0,
    this.slackMin = 0,
    this.addedWorkMinutes = 0,
    this.addedTravelMin,
    this.laterHomeMin,
    this.addedPay,
    this.salaryLabel = '',
    this.warnings = const [],
    this.days = const [],
    this.endDate,
    this.weeklyMinutes,
    this.fitGroup,
    this.fitReasons = const [],
  });

  factory SecondShiftSuggestionDto.fromJson(Map<String, dynamic> json) =>
      SecondShiftSuggestionDto(
        jobId: _int(json['jobId']),
        shiftRef: _text(json['shiftRef']),
        title: _text(json['title']),
        companyName: _text(json['companyName']),
        startLocal: _text(json['startLocal']),
        endLocal: _text(json['endLocal']),
        isOvernight: json['isOvernight'] == true,
        travelMin: _int(json['travelMin']),
        slackMin: _int(json['slackMin']),
        addedWorkMinutes: _int(json['addedWorkMinutes']),
        addedTravelMin: _intOrNull(json['addedTravelMin']),
        laterHomeMin: _intOrNull(json['laterHomeMin']),
        addedPay: json['addedPay'] is num ? json['addedPay'] as num : null,
        salaryLabel: _text(json['salaryLabel']),
        warnings: [
          if (json['warnings'] is List)
            for (final item in json['warnings'] as List) _text(item),
        ],
        days: _list(json['days'], PairDayDto.fromJson),
        endDate: _textOrNull(json['endDate']),
        weeklyMinutes: _intOrNull(json['weeklyMinutes']),
        fitGroup: _textOrNull(json['fitGroup']),
        fitReasons: [
          if (json['fitReasons'] is List)
            for (final item in json['fitReasons'] as List) _text(item),
        ],
      );
}

class SecondShiftResponse {
  final String status;
  final String? statusText;
  final bool scheduleChecked;
  final int waitingForAnswer;
  final List<MidStopQuestionDto> midStopQuestions;
  final String estimateDisclaimer;
  final List<SecondShiftSuggestionDto> suggestions;

  const SecondShiftResponse({
    required this.status,
    this.statusText,
    this.scheduleChecked = false,
    this.waitingForAnswer = 0,
    this.midStopQuestions = const [],
    this.estimateDisclaimer = '',
    this.suggestions = const [],
  });

  factory SecondShiftResponse.fromJson(Map<String, dynamic> json) =>
      SecondShiftResponse(
        status: _textOrNull(json['status']) ?? 'EMPTY',
        statusText: _textOrNull(json['statusText']),
        scheduleChecked: json['scheduleChecked'] == true,
        waitingForAnswer: _int(json['waitingForAnswer']),
        midStopQuestions:
            _list(json['midStopQuestions'], MidStopQuestionDto.fromJson),
        estimateDisclaimer: _text(json['estimateDisclaimer']),
        suggestions:
            _list(json['suggestions'], SecondShiftSuggestionDto.fromJson),
      );
}

class WeeklyCheckLegDto {
  final String kind;
  final String basis;
  final int? durationMin;
  final int? slackMin;

  /// OK | AMPLE | FAIL | UNKNOWN
  final String status;

  const WeeklyCheckLegDto({
    required this.kind,
    this.basis = 'Baseline',
    this.durationMin,
    this.slackMin,
    this.status = 'UNKNOWN',
  });

  factory WeeklyCheckLegDto.fromJson(Map<String, dynamic> json) =>
      WeeklyCheckLegDto(
        kind: _text(json['kind']),
        basis: _textOrNull(json['basis']) ?? 'Baseline',
        durationMin: _intOrNull(json['durationMin']),
        slackMin: _intOrNull(json['slackMin']),
        status: _textOrNull(json['status']) ?? 'UNKNOWN',
      );
}

class WeeklyCheckDayDto {
  final int isoDay;
  final String dayLabel;
  final bool hasFirstShift;

  /// OK | FAIL | POSSIBLE | UNKNOWN
  final String verdict;
  final List<WeeklyCheckLegDto> legs;

  const WeeklyCheckDayDto({
    required this.isoDay,
    this.dayLabel = '',
    this.hasFirstShift = false,
    this.verdict = 'UNKNOWN',
    this.legs = const [],
  });

  factory WeeklyCheckDayDto.fromJson(Map<String, dynamic> json) =>
      WeeklyCheckDayDto(
        isoDay: _int(json['isoDay']),
        dayLabel: _text(json['dayLabel']),
        hasFirstShift: json['hasFirstShift'] == true,
        verdict: _textOrNull(json['verdict']) ?? 'UNKNOWN',
        legs: _list(json['legs'], WeeklyCheckLegDto.fromJson),
      );
}

class WeeklyCheckResponse {
  final String overall;
  final String overallText;
  final List<WeeklyCheckDayDto> days;

  const WeeklyCheckResponse({
    this.overall = 'UNKNOWN',
    this.overallText = '',
    this.days = const [],
  });

  factory WeeklyCheckResponse.fromJson(Map<String, dynamic> json) =>
      WeeklyCheckResponse(
        overall: _textOrNull(json['overall']) ?? 'UNKNOWN',
        overallText: _text(json['overallText']),
        days: _list(json['days'], WeeklyCheckDayDto.fromJson),
      );
}
