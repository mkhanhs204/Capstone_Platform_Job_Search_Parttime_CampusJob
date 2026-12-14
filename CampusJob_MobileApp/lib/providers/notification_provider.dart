import 'dart:async';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import 'package:signalr_netcore/signalr_client.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../core/services/push_notification_service.dart';
import '../models/notification_model.dart';

class NotificationProvider extends ChangeNotifier {
  NotificationProvider({Dio? dio}) : _dioOverride = dio;

  final Dio? _dioOverride;
  Dio get _apiDio => _dioOverride ?? ApiClient().dio;

  List<NotificationDto> _notifications = [];
  int? _serverUnreadCount;
  bool _isLoading = false;
  String? _activeUserId;
  HubConnection? _hubConnection;
  Timer? _pollTimer;
  int _session = 0;
  int _request = 0;
  int? _startingHub;
  final Set<int> _knownNotificationIds = <int>{};
  bool _hasSeededKnownIds = false;

  List<NotificationDto> get notifications => _notifications;
  bool get isLoading => _isLoading;
  int get unreadCount =>
      _serverUnreadCount ?? _notifications.where((n) => !n.isRead).length;

  void clearState() {
    unawaited(stopRealtimeSync(unregisterDevice: false));
    notifyListeners();
  }

  /// Khởi động kết nối SignalR realtime + đồng bộ FCM device token + fallback polling cho user đã đăng nhập.
  Future<void> startRealtimeSync(String userId) async {
    if (userId.trim().isEmpty) return;
    if (_activeUserId == userId &&
        (_hubConnection != null || _pollTimer != null)) {
      return;
    }

    final stopping = stopRealtimeSync(unregisterDevice: false);
    final session = _session;
    await stopping;
    if (_session != session) return;
    _activeUserId = userId;
    PushNotificationService.instance.beginSession(userId);

    // Tải danh sách hiện có trước để làm baseline (không bắn lại local push cho các thông báo cũ)
    await fetchNotifications(triggerLocalPushForNew: false);
    if (_session != session) return;

    // Đồng bộ FCM device token (nếu đã cấu hình Firebase)
    unawaited(
      PushNotificationService.instance.syncDeviceTokenWithBackend(dio: _apiDio),
    );

    // Kết nối SignalR Hub để nhận thông báo chuông + Local OS Notification tức thì
    unawaited(_connectSignalR(userId));

    // Fallback polling mỗi 20 giây phòng trường hợp WebSocket bị ngắt trên mạng di động
    _pollTimer?.cancel();
    _pollTimer = Timer.periodic(const Duration(seconds: 20), (_) {
      if (_session != session || _activeUserId != userId) return;
      if (_hubConnection == null ||
          _hubConnection!.state == HubConnectionState.Disconnected) {
        unawaited(_connectSignalR(userId));
      }
      unawaited(fetchNotifications(silent: true, triggerLocalPushForNew: true));
    });
  }

  Future<void> stopRealtimeSync({bool unregisterDevice = true}) async {
    _session++;
    _activeUserId = null;
    _notifications = [];
    _serverUnreadCount = null;
    _knownNotificationIds.clear();
    _hasSeededKnownIds = false;
    _isLoading = false;
    final push = PushNotificationService.instance;
    push.clearSession();
    if (unregisterDevice) unawaited(push.unregisterDeviceToken(dio: _apiDio));
    _pollTimer?.cancel();
    _pollTimer = null;

    final conn = _hubConnection;
    _hubConnection = null;
    if (conn != null) {
      try {
        await conn.stop();
      } catch (_) {}
    }
  }

  Future<void> _connectSignalR(String userId) async {
    final session = _session;
    if (_startingHub == session || _activeUserId != userId) return;
    _startingHub = session;
    try {
      final token = await ApiClient().getAccessToken();
      if (token == null || token.isEmpty || _session != session || _activeUserId != userId) return;

      final hubUrl = ApiEndpoints.notificationHubUrl(_apiDio.options.baseUrl);
      final connection = HubConnectionBuilder()
          .withUrl(
            hubUrl,
            options: HttpConnectionOptions(
              accessTokenFactory: () async =>
                  (await ApiClient().getAccessToken()) ?? '',
            ),
          )
          .withAutomaticReconnect()
          .build();

      connection.on('ReceiveNotification', (List<Object?>? args) {
        if (_session != session || _activeUserId != userId || args == null || args.isEmpty) return;
        final raw = args.first;
        if (raw is Map) {
          final map = raw.map((k, v) => MapEntry(k.toString(), v));
          handleIncomingRealtimeEvent(map);
        } else {
          unawaited(fetchNotifications(silent: true, triggerLocalPushForNew: true));
        }
      });

      connection.on('NotificationsUpdated', (_) {
        if (_session != session || _activeUserId != userId) return;
        unawaited(fetchNotifications(silent: true, triggerLocalPushForNew: false));
      });

      connection.on('NotificationRead', (_) {
        if (_session != session || _activeUserId != userId) return;
        unawaited(fetchNotifications(silent: true, triggerLocalPushForNew: false));
      });

      await connection.start();
      if (_session != session || _activeUserId != userId) {
        await connection.stop();
        return;
      }
      _hubConnection = connection;
    } catch (e) {
      debugPrint(
        '[NotificationProvider] SignalR connect skipped (fallback polling active): $e',
      );
    } finally {
      if (_startingHub == session) _startingHub = null;
    }
  }

  @visibleForTesting
  void handleIncomingRealtimeEvent(Map<String, dynamic> map) {
    final normalized = <String, dynamic>{
      'id': map['id'] ?? map['Id'] ?? 0,
      'title': map['title'] ?? map['Title'] ?? 'Thông báo mới',
      'content':
          map['message'] ?? map['Message'] ?? map['content'] ?? map['Content'] ?? '',
      'notificationType': map['notificationType'] ?? map['NotificationType'],
      'payload': map['payload'] ?? map['Payload'],
      'isRead': false,
      'createdAtUtc':
          map['timestamp'] ?? map['Timestamp'] ?? DateTime.now().toUtc().toIso8601String(),
    };

    final dto = NotificationDto.fromJson(normalized);
    if (dto.id > 0 && _knownNotificationIds.add(dto.id)) {
      _notifications = [dto, ..._notifications];
      if (_serverUnreadCount != null) {
        _serverUnreadCount = _serverUnreadCount! + 1;
      }
      notifyListeners();
    }

    // Hiện thông báo hệ thống ngoài màn hình điện thoại ngay lập tức
    unawaited(
      PushNotificationService.instance.showLocalNotification(
        id: dto.id,
        title: dto.title,
        body: dto.content,
        payload: {
          if (dto.payload != null) ...dto.payload!,
          if (dto.targetUrl != null) 'targetUrl': dto.targetUrl,
          if (dto.type != null) 'notificationType': dto.type,
          if (dto.id > 0) 'notificationId': dto.id,
        },
        eventId: (map['eventId'] ?? map['EventId'])?.toString(),
      ),
    );

    unawaited(fetchNotifications(silent: true, triggerLocalPushForNew: false));
  }

  Future<void> fetchNotifications({
    bool silent = false,
    bool triggerLocalPushForNew = false,
  }) async {
    final session = _session;
    final request = ++_request;
    bool current() => session == _session && request == _request;
    if (!silent) {
      _isLoading = true;
      notifyListeners();
    }

    try {
      final response = await _apiDio.get(
        ApiEndpoints.notifications,
        queryParameters: {'pageNumber': 1, 'pageSize': 30},
      );
      if (!current()) return;
      if (response.statusCode == 200 && response.data != null) {
        final items =
            (response.data['items'] ?? response.data) as List<dynamic>;
        final fetched = items
            .map((e) => NotificationDto.fromJson(e as Map<String, dynamic>))
            .toList();

        if (_hasSeededKnownIds && triggerLocalPushForNew) {
          final newlyArrivedUnread = fetched.where(
            (n) => !n.isRead && n.id > 0 && !_knownNotificationIds.contains(n.id),
          );
          for (final n in newlyArrivedUnread) {
            unawaited(
              PushNotificationService.instance.showLocalNotification(
                id: n.id,
                title: n.title,
                body: n.content,
                payload: {
                  if (n.payload != null) ...n.payload!,
                  if (n.targetUrl != null) 'targetUrl': n.targetUrl,
                  if (n.type != null) 'notificationType': n.type,
                  'notificationId': n.id,
                },
              ),
            );
          }
        }

        for (final n in fetched) {
          if (n.id > 0) _knownNotificationIds.add(n.id);
        }
        _hasSeededKnownIds = true;
        _notifications = fetched;
      }
      try {
        final countResp =
            await _apiDio.get(ApiEndpoints.unreadNotificationsCount);
        if (!current()) return;
        if (countResp.statusCode == 200 && countResp.data is Map) {
          final rawCount = (countResp.data as Map)['unreadCount'];
          if (rawCount is num) {
            _serverUnreadCount = rawCount.toInt();
          }
        }
      } catch (_) {}
    } catch (_) {
      if (current() && !silent) {
        _notifications = [];
      }
    } finally {
      if (current()) {
        _isLoading = false;
        notifyListeners();
      }
    }
  }

  Future<void> markAsRead(int notificationId) async {
    final idx = _notifications.indexWhere((n) => n.id == notificationId);
    if (idx < 0) return;
    final wasUnread = !_notifications[idx].isRead;
    _notifications[idx].isRead = true;
    if (wasUnread && _serverUnreadCount != null && _serverUnreadCount! > 0) {
      _serverUnreadCount = _serverUnreadCount! - 1;
    }
    notifyListeners();

    try {
      await _apiDio.post(ApiEndpoints.markNotificationRead(notificationId));
    } catch (_) {}
  }

  Future<void> markAllAsRead() async {
    for (final n in _notifications) {
      n.isRead = true;
    }
    _serverUnreadCount = 0;
    notifyListeners();

    try {
      await _apiDio.post(ApiEndpoints.markAllNotificationsRead);
    } catch (_) {}
  }

  @override
  void dispose() {
    _session++;
    _activeUserId = null;
    _pollTimer?.cancel();
    final conn = _hubConnection;
    _hubConnection = null;
    if (conn != null) {
      unawaited(conn.stop());
    }
    super.dispose();
  }
}
