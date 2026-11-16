import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/notification_model.dart';

class NotificationProvider extends ChangeNotifier {
  NotificationProvider({Dio? dio}) : _dioOverride = dio;

  final Dio? _dioOverride;
  Dio get _apiDio => _dioOverride ?? ApiClient().dio;

  List<NotificationDto> _notifications = [];
  bool _isLoading = false;

  List<NotificationDto> get notifications => _notifications;
  bool get isLoading => _isLoading;
  int get unreadCount => _notifications.where((n) => !n.isRead).length;

  void clearState() {
    _notifications = [];
    notifyListeners();
  }

  Future<void> fetchNotifications() async {
    _isLoading = true;
    notifyListeners();

    try {
      final response = await _apiDio.get(
        ApiEndpoints.notifications,
        queryParameters: {'pageNumber': 1, 'pageSize': 30},
      );
      if (response.statusCode == 200 && response.data != null) {
        final items =
            (response.data['items'] ?? response.data) as List<dynamic>;
        _notifications = items
            .map((e) => NotificationDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (_) {
      _notifications = [];
    } finally {
      _isLoading = false;
      notifyListeners();
    }
  }

  Future<void> markAsRead(int notificationId) async {
    final idx = _notifications.indexWhere((n) => n.id == notificationId);
    if (idx < 0) return;
    _notifications[idx].isRead = true;
    notifyListeners();

    try {
      await _apiDio
          .post(ApiEndpoints.markNotificationRead(notificationId));
    } catch (_) {}
  }

  Future<void> markAllAsRead() async {
    for (final n in _notifications) {
      n.isRead = true;
    }
    notifyListeners();

    try {
      await _apiDio.post(ApiEndpoints.markAllNotificationsRead);
    } catch (_) {}
  }
}
