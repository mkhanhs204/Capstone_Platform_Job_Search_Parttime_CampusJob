/// Câu chữ của bảng đường đi, giống web (JourneyRoutePanel). Kết luận lấy từ backend,
/// ở đây chỉ ghép chữ; chỉ dự báo giao thông mới được nói chắc.
library;

import '../../models/journey_models.dart';
import '../../models/journey_route_models.dart';

enum RouteTone { good, warn, bad }

const Map<String, String> _fallbackText = {
  'NOT_CONFIGURED': 'Hệ thống chưa bật dự báo giao thông.',
  'DAILY_LIMIT': 'Hôm nay đã hết lượt dự báo giao thông.',
  'PROVIDER_ERROR': 'Chưa lấy được dự báo giao thông.',
};

String trafficFallbackText(String? reason) =>
    'Chưa tính kẹt xe. ${_fallbackText[reason ?? ''] ?? ''}'.trim();

String routeDistanceText(int meters) =>
    formatDistanceMetersVi(meters).replaceFirst('.', ',');

/// Chặng nối hai điểm cùng một chỗ: không có gì để đi, cũng không cần dự báo.
bool isSamePlace(RouteOptionDto route) =>
    route.durationMin == 0 && route.distanceMeters == 0;

String _maybe(bool certain, String text) => certain
    ? text
    : 'Có thể ${text[0].toLowerCase()}${text.substring(1)}';

RouteLegDto? _leg(RoutePlanResponse plan, bool Function(String kind) match) =>
    plan.legs.where((leg) => match(leg.kind)).firstOrNull;

bool _isBetween(String kind) =>
    kind == 'BETWEEN_SHIFTS' || kind == 'FROM_MID_STOP';

/// Cả hành trình trong một dòng chữ, theo tuyến đang chọn của từng chặng.
String? routeTimeline(
  RoutePlanResponse plan,
  RouteOptionDto? Function(RouteLegDto leg) pick,
  String stopName,
  String? busyUntil,
) {
  final toShift = _leg(plan, (kind) => kind == 'TO_SHIFT');
  final shift = plan.shift;
  if (toShift == null || shift == null) return null;
  final after = _leg(plan, (kind) => kind == 'AFTER_SHIFT');
  final between = _leg(plan, _isBetween);
  final midStop = _leg(plan, (kind) => kind == 'TO_MID_STOP');
  final second = between == null ? null : plan.secondShift;
  final arrive = pick(toShift);
  final toStop = midStop == null ? null : pick(midStop);
  final toSecond = between == null ? null : pick(between);
  final home = after == null ? null : pick(after);
  final end =
      plan.afterShiftDirection == 'home-to-school' ? 'tới trường' : 'về tới nhà';
  String time(String iso) => formatLocalTimeHHmm(iso);
  String span(String from, String to) =>
      formatShiftSpanHHmm(time(from), time(to));

  return [
    '${time(toShift.departLocal)} đi',
    if (arrive != null) '${time(arrive.arriveLocal)} đến',
    '${span(shift.startLocal, shift.endLocal)} làm${second != null ? ' ca 1' : ''}',
    if (second != null && toStop != null) ...[
      '${time(toStop.arriveLocal)} đến $stopName',
      if (busyUntil != null && busyUntil.length >= 5)
        'bận đến ${busyUntil.substring(0, 5)}',
    ],
    if (second != null) ...[
      if (toSecond != null) '${time(toSecond.arriveLocal)} đến ca 2',
      if (second.restMinutes > 0) 'nghỉ',
      '${span(second.startLocal, second.endLocal)} làm ca 2',
    ],
    if (home != null) '${time(home.arriveLocal)} $end',
  ].join(' → ');
}

/// "Rời muộn nhất HH:mm …" của chặng đến chỗ làm; null khi không có giờ để nói.
String? latestDepartText(
    RoutePlanResponse plan, RoutePlanRequest request, RouteOptionDto route) {
  if (plan.latestDepartPassed) return 'Đã quá giờ nên đi';
  final latest = plan.latestDepartLocal;
  if (latest == null) return null;
  final day = latest.split('T').first;
  final otherDay = day != plan.shift?.workDate
      ? ' ngày ${formatShortDateDdMm(day)}'
      : '';
  final goal = request.bufferMinutes > 0
      ? ' để đến sớm ${request.bufferMinutes} phút'
      : ' để đến đúng giờ';
  final first = plan.legs
      .where((leg) => leg.kind == 'TO_SHIFT')
      .firstOrNull
      ?.routes
      .firstOrNull;
  final note = first != null && first.routeId != route.routeId
      ? ' (tính theo tuyến đề xuất)'
      : '';
  return 'Rời muộn nhất ${formatLocalTimeHHmm(latest)}$otherDay$goal$note';
}

({String text, RouteTone tone}) midStopResult(
    RouteLegDto leg, RouteOptionDto route, String stopName) {
  final late = route.verdict != 'ON_TIME_WITH_BUFFER';
  final text = late
      ? 'Đến $stopName trễ ${route.lateMinutes ?? ''} phút'
      : 'Kịp đến $stopName trước giờ bận';
  return (
    text: _maybe(leg.basis == 'Forecast' || isSamePlace(route), text),
    tone: late ? RouteTone.bad : RouteTone.good,
  );
}

({String text, RouteTone tone}) betweenResult(
    RouteLegDto leg, RouteOptionDto route, int rest) {
  final certain = leg.basis == 'Forecast' || isSamePlace(route);
  return switch (route.verdict) {
    'ON_TIME_WITH_BUFFER' => (
        text: _maybe(certain,
            rest > 0 ? 'Kịp ca 2, đủ $rest phút nghỉ' : 'Kịp ca 2'),
        tone: RouteTone.good,
      ),
    'SHORT_BUFFER' => (
        text: _maybe(certain, 'Kịp ca 2 nhưng không đủ $rest phút nghỉ'),
        tone: RouteTone.warn,
      ),
    _ => (
        text: _maybe(certain, 'Trễ ca 2 ${route.lateMinutes ?? ''} phút'),
        tone: RouteTone.bad,
      ),
  };
}

({String text, RouteTone tone})? deadlineResult(
    RoutePlanResponse plan, RouteLegDto leg, RouteOptionDto route) {
  final slack = route.deadlineSlackMinutes;
  final met = route.deadlineStatus == 'MET';
  if (slack == null || (!met && route.deadlineStatus != 'LATE')) return null;

  final action =
      plan.afterShiftDirection == 'home-to-school' ? 'Đến trường' : 'Về';
  final buffer = plan.afterShiftBufferMinutes;
  final deadline = formatLocalTimeHHmm(plan.mustArriveByAt);
  // `slack` đã trừ dự phòng, nên phần muộn so với chính hạn phải cộng dự phòng lại.
  final lateBy = -slack - buffer;
  final text = met
      ? '$action trước $deadline: đạt, dư $slack phút${buffer > 0 ? ' sau khi trừ $buffer phút dự phòng' : ''}'
      : lateBy > 0
          ? '$action muộn $lateBy phút so với $deadline'
          : '$action trước $deadline nhưng không đủ $buffer phút dự phòng';
  return (
    text: _maybe(leg.basis == 'Forecast', text),
    tone: met
        ? RouteTone.good
        : plan.deadlineMode == 'preferred'
            ? RouteTone.warn
            : RouteTone.bad,
  );
}
