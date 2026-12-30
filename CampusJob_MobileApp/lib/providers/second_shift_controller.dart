import 'package:flutter/foundation.dart';
import '../core/services/job_discovery_api.dart';
import '../models/journey_route_models.dart';
import 'journey_route_provider.dart';

enum SecondShiftStatus { idle, loading, ready, error }

/// Giữ danh sách ca làm thêm của ca đang xem. Đổi ca 1, phương tiện, điểm nhà
/// hay giờ về thì danh sách và câu trả lời cũ không còn đúng nữa.
class SecondShiftController extends ChangeNotifier {
  SecondShiftController(this.routes, {JobDiscoveryApi? api})
      : _api = api ?? JobDiscoveryApi() {
    routes.addListener(_onRoutes);
  }

  final JourneyRouteProvider routes;
  final JobDiscoveryApi _api;
  final SequencedRequestTracker _tracker = SequencedRequestTracker();
  final SequencedRequestTracker _weekTracker = SequencedRequestTracker();

  String _signature = '';
  SecondShiftStatus _status = SecondShiftStatus.idle;
  SecondShiftResponse? _data;
  String? _error;
  int _restMinutes = 15;
  Map<int, String> _answers = const {};
  SecondShiftSuggestionDto? _chosen;
  String _weekKey = '';
  bool _weekLoading = false;
  WeeklyCheckResponse? _week;
  String? _weekError;
  bool _disposed = false;

  bool get _current => _signature.isNotEmpty && _signature == _signatureNow();
  SecondShiftStatus get status =>
      _current ? _status : SecondShiftStatus.idle;
  SecondShiftResponse? get data => _current ? _data : null;
  String? get error => _current ? _error : null;
  int get restMinutes => _restMinutes;
  Map<int, String> get answers => _current ? _answers : const {};

  /// Ca 2 đang được vẽ trên bản đồ.
  SecondShiftChoice? get chosen => routes.request?.secondShift;

  /// Gợi ý của ca 2 đang chọn, để hiện cam kết và bảng cả tuần.
  SecondShiftSuggestionDto? get chosenItem {
    final choice = chosen;
    final item = _chosen;
    return choice != null &&
            item != null &&
            item.jobId == choice.jobId &&
            item.shiftRef == choice.shiftRef
        ? item
        : null;
  }

  // Kết quả cả tuần chỉ còn hiện khi cặp ca và các lựa chọn chưa đổi.
  String? get _weekKeyNow {
    final item = chosenItem;
    return item == null
        ? null
        : '${item.jobId}|${item.shiftRef}|$_restMinutes|$answers|${_signatureNow()}';
  }

  bool get weekLoading => _weekLoading && _weekKey == _weekKeyNow;
  WeeklyCheckResponse? get week => _weekKey == _weekKeyNow ? _week : null;
  String? get weekError => _weekKey == _weekKeyNow ? _weekError : null;

  SecondShiftRequest? _request(int rest, Map<int, String> answers) {
    final request = routes.request;
    if (request == null) return null;
    final places = routes.knownPlaces;
    final after = routes.map.journeyAfterShift;
    final toHome = after?.direction == 'school-to-home' ? after : null;
    final destination = toHome?.destination;
    final homeBy = toHome?.homeBy ?? '';
    final answeredHome = answers.containsValue('HOME');
    return SecondShiftRequest(
      jobId: request.jobId,
      shiftRef: request.shiftRef,
      workDate: request.workDate,
      travelMode: request.travelMode,
      restMinutes: rest,
      home: answeredHome
          ? places.home
          : destination == null
              ? null
              : JourneyPoint(destination.latitude, destination.longitude),
      homeBy: destination != null && homeBy.isNotEmpty ? '$homeBy:00' : null,
      school: answers.containsValue('SCHOOL') ? places.school : null,
      midStops: answers,
    );
  }

  // Điểm Trường và Nhà cũng làm đổi danh sách khi bận giữa hai ca, nên nằm trong dấu nhận diện.
  String _signatureNow() {
    final base = _request(0, const {});
    if (base == null) return '';
    final places = routes.knownPlaces;
    return '${base.toJson()}|${places.school?.toJson()}|${places.home?.toJson()}';
  }

  void _onRoutes() {
    final now = _signatureNow();
    if (now.isNotEmpty && _signature.isNotEmpty && now != _signature) {
      _tracker.abortAll();
      _signature = '';
      _status = SecondShiftStatus.idle;
      _data = null;
      _answers = const {};
    }
    _notify();
  }

  Future<void> find({Map<int, String>? answers}) async {
    final next = answers ?? this.answers;
    final request = _request(_restMinutes, next);
    if (request == null) return;
    final ticket = _tracker.begin();
    _signature = _signatureNow();
    _answers = next;
    _status = SecondShiftStatus.loading;
    _data = null;
    _error = null;
    _notify();
    try {
      final data = await _api.suggestSecondShift(request,
          cancelToken: ticket.cancelToken);
      if (!_tracker.isCurrent(ticket.seq)) return;
      _data = data;
      _status = SecondShiftStatus.ready;
    } catch (error) {
      if (!_tracker.isCurrent(ticket.seq)) return;
      _error = journeyApiError(
          error, 'Chưa tìm được ca làm thêm. Vui lòng thử lại.');
      _status = SecondShiftStatus.error;
    }
    _notify();
  }

  void answer(Iterable<int> isoDays, String place) {
    find(answers: {...answers, for (final day in isoDays) day: place});
  }

  void resetAnswers() => find(answers: const {});

  void changeRest(int minutes) {
    final searched = status != SecondShiftStatus.idle;
    final choice = chosen;
    _restMinutes = minutes;
    if (searched) find();
    if (choice != null) {
      routes.setSecondShift(choice.copyWith(restMinutes: minutes));
    }
    _notify();
  }

  void select(SecondShiftSuggestionDto item) {
    final request = routes.request;
    if (request == null) return;
    final day = item.days
        .where((value) => value.sampleDate == request.workDate)
        .firstOrNull;
    final place = day == null ? null : answers[day.isoDay];
    _chosen = item;
    routes.setSecondShift(SecondShiftChoice(
      jobId: item.jobId,
      shiftRef: item.shiftRef,
      restMinutes: _restMinutes,
      midStop: day?.busyFrom != null && day?.busyTo != null && place != null
          ? RouteMidStop(
              place: place,
              busyFrom: '${day!.busyFrom}:00',
              busyTo: '${day.busyTo}:00',
            )
          : null,
    ));
  }

  void remove() => routes.setSecondShift(null);

  Future<void> checkWeek() async {
    final item = chosenItem;
    final request = _request(_restMinutes, answers);
    final key = _weekKeyNow;
    if (item == null || request == null || key == null) return;
    final ticket = _weekTracker.begin();
    _weekKey = key;
    _weekLoading = true;
    _week = null;
    _weekError = null;
    _notify();
    try {
      final result = await _api.checkWeeklyPair(
          request, item.jobId, item.shiftRef,
          cancelToken: ticket.cancelToken);
      if (!_weekTracker.isCurrent(ticket.seq)) return;
      _week = result;
    } catch (error) {
      if (!_weekTracker.isCurrent(ticket.seq)) return;
      _weekError = journeyApiError(
          error, 'Chưa kiểm tra được cả tuần. Vui lòng thử lại.');
    }
    _weekLoading = false;
    _notify();
  }

  void _notify() {
    if (!_disposed) notifyListeners();
  }

  @override
  void dispose() {
    _disposed = true;
    routes.removeListener(_onRoutes);
    _tracker.abortAll();
    _weekTracker.abortAll();
    super.dispose();
  }
}
