import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/network/api_client.dart';
import '../core/services/job_discovery_api.dart';
import '../core/utils/journey_free_time.dart';
import '../models/journey_models.dart';
import '../models/journey_route_models.dart';
import '../models/schedule_model.dart';
import 'job_map_discovery_provider.dart';

enum JourneyRouteStatus { idle, loading, ready, error }

/// Một ca cần xem đường.
class RouteTarget {
  final int jobId;
  final String title;
  final JourneyOccurrenceEvaluationDto occurrence;

  const RouteTarget(this.jobId, this.title, this.occurrence);
}

/// Câu báo lỗi cho các lời gọi đường đi; không lộ thông tin kỹ thuật.
String journeyApiError(Object error, String fallback) {
  if (error is! DioException || error.response == null) return fallback;
  if (error.response!.statusCode == 429) {
    return 'Bạn xem quá nhanh. Vui lòng đợi một phút rồi thử lại.';
  }
  final data = error.response!.data;
  return data is Map ? ApiClient.extractErrorMessage(error) : fallback;
}

/// Giữ đường đi đang xem và điều phối việc chọn giờ đi cho một ca.
class JourneyRouteProvider extends ChangeNotifier {
  JourneyRouteProvider(this.map, {JobDiscoveryApi? api, this.loadSchedule})
      : _api = api ?? JobDiscoveryApi() {
    map.addListener(_syncInputs);
  }

  final JobMapDiscoveryProvider map;
  final JobDiscoveryApi _api;

  /// Đọc thời khóa biểu (chỉ đọc). Null khi không phải ứng viên.
  final Future<JobSeekerScheduleOverviewDto?> Function()? loadSchedule;

  final SequencedRequestTracker _tracker = SequencedRequestTracker();
  Future<void>? _scheduleLoad;
  JobSeekerScheduleOverviewDto? _schedule;
  bool _autoDepartTime = false;
  bool _disposed = false;

  /// Đang tính ca của một việc vừa được mở thẳng.
  bool _opening = false;
  int _openSeq = 0;

  JourneyRouteStatus _status = JourneyRouteStatus.idle;
  JourneyRouteStatus get status =>
      _opening ? JourneyRouteStatus.loading : _status;
  RoutePlanRequest? _request;
  RoutePlanRequest? get request => _request;
  RoutePlanResponse? _plan;
  RoutePlanResponse? get plan => _plan;
  String? _error;
  String? get error => _error;
  Map<String, String> _selected = const {};
  Map<String, String> get selected => _selected;

  RouteTarget? _askDepart;
  RouteTarget? get askDepart => _askDepart;
  JourneyJobEvaluationDto? _chooser;
  JourneyJobEvaluationDto? get chooser => _chooser;
  RouteTarget? _shown;
  RouteTarget? get shown => _shown;

  /// Những gì người dùng đã chọn khi mở; đổi thì đường đang xem bị bỏ.
  String? _inputs;

  /// Ca 2 gắn với ca 1: vẽ lại đúng ca 1 thì vẫn giữ ca 2.
  ({String first, SecondShiftChoice choice})? _kept;

  bool get isOpen =>
      _opening ||
      _status != JourneyRouteStatus.idle ||
      _askDepart != null ||
      _chooser != null;

  /// Các chặng đã có đường thật; từ hai chặng trở lên thì không cần đường nối minh họa.
  List<RouteLegDto> get routedLegs => [
        for (final leg in _plan?.legs ?? const <RouteLegDto>[])
          if (leg.routes.isNotEmpty) leg,
      ];

  RouteOptionDto? routeFor(RouteLegDto leg) {
    if (leg.routes.isEmpty) return null;
    return leg.routes.firstWhere(
      (route) => route.routeId == _selected[leg.kind],
      orElse: () => leg.routes.first,
    );
  }

  void selectRoute(String kind, String routeId) {
    _selected = {..._selected, kind: routeId};
    _notify();
  }

  Future<void> prepareSchedule() => _scheduleLoad ??= () async {
        try {
          _schedule = await loadSchedule?.call();
        } catch (_) {
          _schedule = null;
        }
        _notify();
      }();

  /// Điều thời khóa biểu cho biết về ca đang xem.
  ({String text, bool conflict})? get scheduleNote {
    final target = _askDepart ?? _shown;
    final schedule = _schedule;
    if (schedule == null || target == null || !isOpen) return null;
    final free = suggestFreeTime(
        schedule, target.occurrence.workDate, target.occurrence.startTime);
    return switch (free) {
      FreeTimeConflict(:final from, :final to) => (
          text: 'Ca này trùng giờ bạn đã đánh dấu bận ($from–$to).',
          conflict: true,
        ),
      FreeTimeSuggest(:final time) when time == map.journeyDepartTime => (
          text: 'Theo lịch của bạn, bạn bận đến $time.',
          conflict: false,
        ),
      _ => null,
    };
  }

  /// Một việc được mở thẳng để xem đường: tính một lượt, rõ ca thì vẽ luôn, nhiều ca thì để người dùng chọn.
  /// Trả về false khi không tính được để nơi gọi báo cho người dùng.
  Future<bool> openForJob(
    int jobId, {
    String? shiftRef,
    String? workDate,
    String? startTime,
    String? endTime,
  }) async {
    close();
    // Đủ ca và ngày thì vẽ luôn, vì bước tính cả danh sách bỏ qua ca đã đủ người.
    if (shiftRef != null && workDate != null && startTime != null) {
      final fallback = map.journeyOrigin ?? map.fallbackJourneyOrigin;
      if (fallback == null) return false;
      if (map.journeyOrigin == null) map.setJourneyOrigin(fallback);
      map.setJourneyWorkDate(workDate);
      final opening = _openSeq;
      _opening = true;
      _notify();
      await prepareSchedule();
      if (_disposed || opening != _openSeq) return true;
      _opening = false;
      showShift(
        jobId,
        'Đường đi',
        JourneyOccurrenceEvaluationDto(
          shiftRef: shiftRef,
          workDate: workDate,
          startTime: startTime,
          endTime: endTime ?? startTime,
          departAtLocal: '',
          desiredArrivalLocal: '',
          shiftStartLocal: '',
          verdict: '',
          reasonText: '',
        ),
      );
      return true;
    }
    final seq = _openSeq;
    _opening = true;
    _notify();
    await prepareSchedule();
    await map.evaluateJourneyNow(extraJobIds: [jobId]);
    // Người dùng đã đóng hoặc mở việc khác trong lúc chờ.
    if (_disposed || seq != _openSeq) return true;
    _opening = false;
    final job = map.isJourneyActive
        ? map.journeyResult!.results
            .where((item) => item.jobId == jobId)
            .firstOrNull
        : null;
    if (job == null) {
      _notify();
      return false;
    }
    final match = job.occurrences
            .where((item) => item.shiftRef == shiftRef)
            .firstOrNull ??
        (job.occurrences.length == 1 ? job.occurrences.first : null);
    if (match != null) {
      showShift(job.jobId, job.title, match);
    } else {
      _chooser = job;
      _inputs = map.journeyRouteInputs;
      _notify();
    }
    return true;
  }

  void showShift(
      int jobId, String title, JourneyOccurrenceEvaluationDto occurrence) {
    final origin = map.journeyOrigin;
    if (origin == null) return;
    final target = RouteTarget(jobId, title, occurrence);
    _chooser = null;
    _askDepart = null;
    _shown = target;
    final start = occurrence.startTime.length >= 5
        ? occurrence.startTime.substring(0, 5)
        : occurrence.startTime;

    String? suggested;
    final schedule = _schedule;
    if (schedule != null && !map.journeyDepartTimeTouched && start.isNotEmpty) {
      final free = suggestFreeTime(schedule, occurrence.workDate, start);
      suggested = free is FreeTimeSuggest ? free.time : null;
      final next = suggested ??
          (_autoDepartTime ? defaultJourneyDepartTime : map.journeyDepartTime);
      _autoDepartTime = suggested != null;
      if (next != map.journeyDepartTime) {
        // Đổi giờ đi trước khi ghi dấu nhận diện; danh sách việc cũng được tính lại theo giờ mới.
        _inputs = null;
        map.suggestJourneyDepartTime(next);
        map.evaluateJourneyNow(extraJobIds: [jobId]);
      }
    }

    if (!map.journeyDepartTimeTouched &&
        suggested == null &&
        start.isNotEmpty &&
        map.journeyDepartTime.compareTo(start) >= 0) {
      _dropPlan();
      _askDepart = target;
      _inputs = map.journeyRouteInputs;
      _notify();
      return;
    }

    var after = map.journeyAfterShift;
    // Hạn đến trường là một thời điểm cụ thể nên chỉ gửi khi xem đúng ngày đã nhập hạn.
    if (after != null &&
        after.direction == 'home-to-school' &&
        occurrence.workDate != map.journeyWorkDate) {
      after = after.copyWith(mustArriveByAt: '');
    }
    final key = '$jobId:${occurrence.shiftRef}:${occurrence.workDate}';
    if (_kept?.first != key) _kept = null;

    open(RoutePlanRequest(
      jobId: jobId,
      shiftRef: occurrence.shiftRef,
      workDate: occurrence.workDate,
      origin: JourneyPoint(origin.latitude, origin.longitude),
      departTime: normalizeDepartTimeToApi(map.journeyDepartTime),
      travelMode: map.journeyTravelMode,
      bufferMinutes: map.journeyBufferMinutes,
      afterShift: afterShiftToApiJson(
          after, occurrence.workDate, map.journeyDepartTime),
      secondShift: _kept == null ? null : _locateStop(_kept!.choice),
    ));
  }

  /// Người dùng nhập giờ đi ngay trong bảng đường đi.
  void applyDepartTime(String hhmm) {
    final target = _askDepart ?? _shown;
    if (target == null || hhmm.isEmpty) return;
    _autoDepartTime = false;
    _inputs = null;
    map.setJourneyDepartTime(hhmm);
    showShift(target.jobId, target.title, target.occurrence);
    map.evaluateJourneyNow(extraJobIds: [target.jobId]);
  }

  Future<void> open(RoutePlanRequest request) async {
    final ticket = _tracker.begin();
    _request = request;
    _status = JourneyRouteStatus.loading;
    _plan = null;
    _error = null;
    _selected = const {};
    _inputs = map.journeyRouteInputs;
    _notify();
    try {
      final plan =
          await _api.planRoute(request, cancelToken: ticket.cancelToken);
      if (!_tracker.isCurrent(ticket.seq)) return;
      _plan = plan;
      _status = JourneyRouteStatus.ready;
    } catch (error) {
      if (!_tracker.isCurrent(ticket.seq)) return;
      _error = journeyApiError(
          error, 'Chưa tính được đường đi. Vui lòng thử lại.');
      _status = JourneyRouteStatus.error;
    }
    _notify();
  }

  void retry() {
    final request = _request;
    if (request != null) open(request);
  }

  /// Trường và Nhà suy ra từ hành trình đang chọn, dùng khi bận giữa hai ca.
  ({JourneyPoint? school, JourneyPoint? home}) get knownPlaces {
    JourneyPoint? point(JourneyOriginDraft? place) =>
        place == null ? null : JourneyPoint(place.latitude, place.longitude);
    final origin = map.journeyOrigin;
    final after = map.journeyAfterShift;
    final direction = after?.destination == null ? null : after!.direction;
    final school = direction == 'home-to-school'
        ? after?.destination
        : direction == 'school-to-home' || origin?.source == 'campus'
            ? origin
            : null;
    final home = direction == 'school-to-home'
        ? after?.destination
        : direction == 'home-to-school' || origin?.source != 'campus'
            ? origin
            : null;
    return (school: point(school), home: point(home));
  }

  // Tọa độ chỗ ghé lấy lại mỗi lần vẽ, để đổi điểm trên hành trình thì chặng ghé đổi theo.
  SecondShiftChoice _locateStop(SecondShiftChoice choice) {
    final stop = choice.midStop;
    if (stop == null) return choice;
    final places = knownPlaces;
    final location = stop.place == 'SCHOOL'
        ? places.school
        : stop.place == 'HOME'
            ? places.home
            : null;
    if (stop.place != 'STAY' && location == null) {
      return choice.withMidStop(null);
    }
    return choice.withMidStop(stop.at(location));
  }

  /// Ghép (hoặc bỏ) ca 2 vào đường đang xem.
  void setSecondShift(SecondShiftChoice? choice) {
    final request = _request;
    if (request == null) return;
    _kept = choice == null
        ? null
        : (
            first: '${request.jobId}:${request.shiftRef}:${request.workDate}',
            choice: choice,
          );
    open(request.withSecondShift(choice == null ? null : _locateStop(choice)));
  }

  void _dropPlan() {
    _tracker.abortAll();
    _status = JourneyRouteStatus.idle;
    _request = null;
    _plan = null;
    _error = null;
    _selected = const {};
  }

  void close() {
    final wasOpen = isOpen;
    _openSeq++;
    _opening = false;
    _dropPlan();
    _askDepart = null;
    _chooser = null;
    _shown = null;
    _inputs = null;
    if (wasOpen) _notify();
  }

  void _syncInputs() {
    if (_inputs != null && isOpen && _inputs != map.journeyRouteInputs) close();
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    map.removeListener(_syncInputs);
    _tracker.abortAll();
    super.dispose();
  }
}
