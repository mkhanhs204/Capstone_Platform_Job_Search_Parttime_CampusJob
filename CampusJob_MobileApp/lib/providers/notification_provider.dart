import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../models/notification_model.dart';

class NotificationProvider extends ChangeNotifier {
  final ApiClient _apiClient = ApiClient();

  List<NotificationDto> _notifications = [];
  bool _isLoading = false;

  List<NotificationDto> get notifications => _notifications;
  bool get isLoading => _isLoading;
  int get unreadCount => _notifications.where((n) => !n.isRead).length;

  Future<void> fetchNotifications() async {
    _isLoading = true;
    notifyListeners();

    try {
      final response = await _apiClient.dio.get(ApiEndpoints.notifications);
      if (response.statusCode == 200 && response.data != null) {
        final items = (response.data['items'] ?? response.data) as List<dynamic>;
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
    final notification =
        _notifications.firstWhere((n) => n.id == notificationId);
    notification.isRead = true;
    notifyListeners();

    try {
      await _apiClient.dio.post(ApiEndpoints.markNotificationRead(notificationId));
    } catch (_) {}
  }

  Future<void> markAllAsRead() async {
    for (final n in _notifications) {
      n.isRead = true;
    }
    notifyListeners();

    try {
      await _apiClient.dio.post(ApiEndpoints.markAllNotificationsRead);
    } catch (_) {}
  }
}
