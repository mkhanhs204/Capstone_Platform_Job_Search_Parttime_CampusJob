import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../core/network/paged_items.dart';
import '../core/services/shift_pair_api.dart';
import '../models/application_model.dart';

/// Cặp ca đang chờ ứng tuyển ca 2. Chỉ giữ trong bộ nhớ và không bao giờ giữ tọa độ.
class PendingShiftPair {
  final String userId;
  final int primaryApplicationId;
  final String primaryTitle;
  final int secondJobId;
  final String secondShiftRef;
  final int restMinutes;
  final String? primaryLeaveAtLocal;
  final String? secondaryLeaveAtLocal;
  final DateTime savedAt;

  /// Có khi đã ứng tuyển ca 2 nhưng ghép chưa được, để thử lại.
  final int? secondaryApplicationId;

  const PendingShiftPair({
    required this.userId,
    required this.primaryApplicationId,
    required this.primaryTitle,
    required this.secondJobId,
    required this.secondShiftRef,
    required this.restMinutes,
    this.primaryLeaveAtLocal,
    this.secondaryLeaveAtLocal,
    required this.savedAt,
    this.secondaryApplicationId,
  });

  PendingShiftPair withSecondary(int applicationId) => PendingShiftPair(
        userId: userId,
        primaryApplicationId: primaryApplicationId,
        primaryTitle: primaryTitle,
        secondJobId: secondJobId,
        secondShiftRef: secondShiftRef,
        restMinutes: restMinutes,
        primaryLeaveAtLocal: primaryLeaveAtLocal,
        secondaryLeaveAtLocal: secondaryLeaveAtLocal,
        savedAt: savedAt,
        secondaryApplicationId: applicationId,
      );
}

const Set<String> _openStatuses = {'PENDING', 'OFFERED', 'CONFIRMED'};

/// Đơn ứng tuyển có đúng ca "slot:N" hoặc "recurring:N" không.
bool matchesShiftRef(ApplicationSummaryDto application, String shiftRef) {
  final id = int.tryParse(shiftRef.split(':').last);
  return shiftRef.startsWith('recurring:')
      ? application.jobRecurringShiftId == id
      : application.jobTimeSlotId == id;
}

class ShiftPairProvider extends ChangeNotifier {
  ShiftPairProvider({ShiftPairApi? api, Dio? dio, DateTime Function()? clock})
      : _apiOverride = api,
        _dioOverride = dio,
        _clock = clock ?? DateTime.now;

  static const Duration maxAge = Duration(hours: 2);

  final ShiftPairApi? _apiOverride;
  final Dio? _dioOverride;
  ShiftPairApi get api => _apiOverride ?? ShiftPairApi(dio: _dioOverride);
  final DateTime Function() _clock;

  PendingShiftPair? _pending;
  int _epoch = 0;
  bool _linking = false;
  bool get linking => _linking;
  int? _linkedJobId;

  /// Việc vừa ghép xong, để báo ngay tại trang đó.
  int? get linkedJobId => _linkedJobId;
  String? _linkError;
  String? get linkError => _linkError;

  /// Đơn còn mở của đúng ca này; null là chưa ứng tuyển. Ném lỗi khi không đọc được.
  Future<ApplicationSummaryDto?> findOpenApplication(
      int jobId, String shiftRef) async {
    final items = await readPagedItems<ApplicationSummaryDto>(
      dio: _dioOverride ?? ApiClient().dio,
      path: ApiEndpoints.myApplications,
      parse: ApplicationSummaryDto.fromJson,
      id: (item) => item.id,
      current: () => true,
      filters: {'jobId': jobId},
    );
    return items
        ?.where((item) =>
            item.jobId == jobId &&
            _openStatuses.contains(item.status.toUpperCase()) &&
            matchesShiftRef(item, shiftRef))
        .firstOrNull;
  }

  /// Của tài khoản khác hoặc quá hạn thì bỏ luôn.
  PendingShiftPair? pendingFor(String? userId) {
    final pair = _pending;
    if (pair == null || userId == null) return null;
    if (pair.userId == userId && _clock().difference(pair.savedAt) <= maxAge) {
      return pair;
    }
    _pending = null;
    return null;
  }

  void save(PendingShiftPair pair) {
    _pending = pair;
    _linkedJobId = null;
    _linkError = null;
    notifyListeners();
  }

  /// Bỏ việc ghép; không đụng gì tới đơn ứng tuyển.
  void clear() {
    _pending = null;
    _linkedJobId = null;
    _linkError = null;
    notifyListeners();
  }

  /// Gọi khi đăng xuất hoặc đổi tài khoản.
  void clearState() {
    _epoch++;
    _linking = false;
    clear();
  }

  DateTime now() => _clock();

  /// Mở lại trang việc thì không báo "đã ghép" nữa.
  void forgetLinked() {
    if (_linkedJobId == null) return;
    _linkedJobId = null;
    notifyListeners();
  }

  /// Lỗi ghép không làm hỏng kết quả ứng tuyển; giữ thông tin chờ để thử lại.
  Future<void> link(PendingShiftPair pair) async {
    final secondary = pair.secondaryApplicationId;
    if (secondary == null || _linking) return;
    final epoch = _epoch;
    _pending = pair;
    _linking = true;
    _linkError = null;
    notifyListeners();
    try {
      await api.create(
        primaryApplicationId: pair.primaryApplicationId,
        secondaryApplicationId: secondary,
        restMinutes: pair.restMinutes,
        primaryLeaveAtLocal: pair.primaryLeaveAtLocal,
        secondaryLeaveAtLocal: pair.secondaryLeaveAtLocal,
      );
      if (epoch != _epoch) return;
      _pending = null;
      _linkedJobId = pair.secondJobId;
    } catch (error) {
      if (epoch != _epoch) return;
      _linkError = ApiClient.extractErrorMessage(error);
    }
    _linking = false;
    notifyListeners();
  }
}
