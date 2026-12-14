import 'dart:async';
import 'dart:convert';
import 'dart:io' show Platform;
import 'dart:ui' show Color;
import 'package:dio/dio.dart';
import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';
import '../constants/api_endpoints.dart';
import '../network/api_client.dart';
import 'notification_navigation.dart';
import 'notification_session.dart';

/// Top-level background handler bắt buộc cho Firebase Cloud Messaging khi app bị đóng/background.
@pragma('vm:entry-point')
Future<void> firebaseMessagingBackgroundHandler(RemoteMessage message) async {
  try {
    if (Firebase.apps.isEmpty) {
      await Firebase.initializeApp();
    }
  } catch (e) {
    debugPrint('[PushNotificationService] Background Firebase init skipped: $e');
  }
}

/// Quản lý đồng thời:
/// 1) Local OS Notification (`flutter_local_notifications`) — hoạt động ngay khi nhận SignalR/FCM foreground.
/// 2) Firebase Cloud Messaging (FCM) — tự động kích hoạt khi có `google-services.json` / `GoogleService-Info.plist`,
///    và fallback an toàn (không crash) nếu chưa cấu hình Firebase project.
class PushNotificationService {
  PushNotificationService._();
  static final PushNotificationService instance = PushNotificationService._();

  static const String highMatchChannelId = 'high_match_job_alerts';
  static const String highMatchChannelName = 'Việc làm mới phù hợp';
  static const String highMatchChannelDescription =
      'Thông báo khi có công việc mới đạt Match Score cao theo tiêu chí của bạn.';

  final FlutterLocalNotificationsPlugin _localNotifications =
      FlutterLocalNotificationsPlugin();

  bool _localInitialized = false;
  bool _firebaseInitialized = false;
  bool _fcmListenersBound = false;
  String? _registeredToken;
  StreamSubscription<String>? _tokenRefreshSub;
  NotificationSession? _session;
  Map<String, dynamic>? _pendingOpen;

  void beginSession(String userId) {
    clearSession();
    _session = NotificationSession(userId);
    final initial = _pendingOpen;
    _pendingOpen = null;
    if (initial != null) _openMessage(initial);
  }

  void _openMessage(Map<String, dynamic> data) {
    final session = _session;
    if (session == null || rootNavigatorKey.currentState == null) {
      _pendingOpen = data;
      return;
    }
    if (session.accepts(data['recipientUserId'])) {
      NotificationNavigationHelper.openFromDataMap(rootNavigatorKey.currentState, data);
    }
  }

  bool get isFirebaseReady => _firebaseInitialized;

  Future<void> initialize() async {
    await _initLocalNotifications();
    await _tryInitFirebase();
  }

  Future<void> _initLocalNotifications() async {
    if (_localInitialized || kIsWeb) return;
    try {
      const androidSettings =
          AndroidInitializationSettings('@drawable/ic_stat_campusjob');
      const darwinSettings = DarwinInitializationSettings(
        requestAlertPermission: false,
        requestBadgePermission: false,
        requestSoundPermission: false,
      );
      const initSettings = InitializationSettings(
        android: androidSettings,
        iOS: darwinSettings,
        macOS: darwinSettings,
      );

      await _localNotifications.initialize(
        settings: initSettings,
        onDidReceiveNotificationResponse: (NotificationResponse response) {
          _openLocalPayload(response.payload);
        },
      );

      final androidPlugin =
          _localNotifications.resolvePlatformSpecificImplementation<
              AndroidFlutterLocalNotificationsPlugin>();
      if (androidPlugin != null) {
        const channel = AndroidNotificationChannel(
          highMatchChannelId,
          highMatchChannelName,
          description: highMatchChannelDescription,
          importance: Importance.high,
          playSound: true,
          enableVibration: true,
        );
        await androidPlugin.createNotificationChannel(channel);
      }

      _localInitialized = true;
      final launch = await _localNotifications.getNotificationAppLaunchDetails();
      if (launch?.didNotificationLaunchApp == true) {
        _openLocalPayload(launch?.notificationResponse?.payload);
      }
    } catch (e) {
      debugPrint('[PushNotificationService] Local notification init error: $e');
    }
  }

  void _openLocalPayload(String? payload) {
    if (payload == null) return;
    try {
      final data = jsonDecode(payload);
      if (data is Map<String, dynamic>) _openMessage(data);
    } on FormatException {
      // Ignore stale payloads from unsupported app versions.
    }
  }

  Future<void> _tryInitFirebase() async {
    if (_firebaseInitialized || kIsWeb) return;
    try {
      if (!Platform.isAndroid && !Platform.isIOS) return;
      if (Firebase.apps.isEmpty) {
        await Firebase.initializeApp();
      }
      FirebaseMessaging.onBackgroundMessage(firebaseMessagingBackgroundHandler);
      _firebaseInitialized = true;

      if (!_fcmListenersBound) {
        _fcmListenersBound = true;

        FirebaseMessaging.onMessage.listen((RemoteMessage message) {
          final notif = message.notification;
          final title =
              notif?.title ?? message.data['title']?.toString() ?? 'CampusJob';
          final body = notif?.body ?? message.data['body']?.toString() ?? '';
          unawaited(showLocalNotification(
            id: int.tryParse(message.data['notificationId']?.toString() ?? '') ?? 0,
            title: title,
            body: body,
            payload: message.data,
            eventId: message.data['eventId']?.toString() ?? message.messageId,
          ));
        });

        FirebaseMessaging.onMessageOpenedApp.listen((RemoteMessage message) {
          _openMessage(message.data);
        });

        final initialMessage =
            await FirebaseMessaging.instance.getInitialMessage();
        if (initialMessage != null) {
          _openMessage(initialMessage.data);
        }
      }
    } catch (e) {
      // Chưa có google-services.json / GoogleService-Info.plist -> chạy fallback bằng Local Notification + SignalR
      _firebaseInitialized = false;
      debugPrint(
        '[PushNotificationService] Firebase not configured yet (graceful fallback active): $e',
      );
    }
  }

  /// Xin quyền hiển thị thông báo trên Android 13+ và iOS.
  Future<bool> requestPermission() async {
    if (kIsWeb) return false;
    await _initLocalNotifications();

    bool granted = true;
    try {
      final androidPlugin =
          _localNotifications.resolvePlatformSpecificImplementation<
              AndroidFlutterLocalNotificationsPlugin>();
      if (androidPlugin != null) {
        final result = await androidPlugin.requestNotificationsPermission();
        if (result != null) granted = result;
      }

      final iosPlugin =
          _localNotifications.resolvePlatformSpecificImplementation<
              IOSFlutterLocalNotificationsPlugin>();
      if (iosPlugin != null) {
        final result = await iosPlugin.requestPermissions(
          alert: true,
          badge: true,
          sound: true,
        );
        if (result != null) granted = granted && result;
      }

      if (_firebaseInitialized) {
        final settings = await FirebaseMessaging.instance.requestPermission(
          alert: true,
          badge: true,
          sound: true,
        );
        granted = granted &&
            (settings.authorizationStatus == AuthorizationStatus.authorized ||
                settings.authorizationStatus ==
                    AuthorizationStatus.provisional);
      }
    } catch (e) {
      debugPrint('[PushNotificationService] Permission request error: $e');
    }
    return granted;
  }

  /// Đăng ký FCM device token với Backend sau khi đăng nhập (nếu Firebase đã cấu hình).
  Future<void> syncDeviceTokenWithBackend({Dio? dio}) async {
    final session = _session;
    if (kIsWeb || session == null) return;
    await _tryInitFirebase();
    if (!_firebaseInitialized || session != _session) return;

    final client = dio ?? ApiClient().dio;
    try {
      // ignore: deprecated_member_use
      final token = await FirebaseMessaging.instance.getToken();
      if (session != _session) return;
      if (token != null && token.isNotEmpty) {
        await _postDeviceToken(client, token, session);
      }
      if (session != _session) return;

      _tokenRefreshSub ??=
          // ignore: deprecated_member_use
          FirebaseMessaging.instance.onTokenRefresh.listen((newToken) {
        if (newToken.isNotEmpty && session == _session) {
          unawaited(_postDeviceToken(client, newToken, session));
        }
      });
    } catch (e) {
      debugPrint('[PushNotificationService] Failed to sync FCM token: $e');
    }
  }

  Future<void> _postDeviceToken(Dio client, String token, NotificationSession session) async {
    try {
      final platform = Platform.isIOS ? 'ios' : 'android';
      await client.post(
        ApiEndpoints.notificationDevices,
        data: {
          'deviceToken': token,
          'platform': platform,
        },
      );
      if (_session == session) _registeredToken = token;
    } catch (e) {
      debugPrint('[PushNotificationService] Register device token failed: $e');
    }
  }

  /// Huỷ đăng ký FCM device token khi đăng xuất.
  Future<void> unregisterDeviceToken({Dio? dio}) async {
    final token = _registeredToken;
    _registeredToken = null;
    if (token == null || token.isEmpty) return;

    try {
      final client = dio ?? ApiClient().dio;
      await client.delete(
        ApiEndpoints.notificationDevices,
        queryParameters: {'deviceToken': token},
      );
    } catch (e) {
      debugPrint('[PushNotificationService] Unregister device token failed: $e');
    }
  }

  /// Hiển thị thông báo hệ thống ngoài màn hình điện thoại (Android/iOS notification tray).
  Future<void> showLocalNotification({
    required int id,
    required String title,
    required String body,
    Map<String, dynamic>? payload,
    String? eventId,
  }) async {
    final session = _session;
    if (kIsWeb || session == null || !session.accepts(payload?['recipientUserId'])) return;
    if (!_localInitialized) await _initLocalNotifications();
    if (!_localInitialized || session != _session) return;

    const androidDetails = AndroidNotificationDetails(
      highMatchChannelId,
      highMatchChannelName,
      channelDescription: highMatchChannelDescription,
      icon: '@drawable/ic_stat_campusjob',
      color: Color(0xFF1D4ED8),
      importance: Importance.high,
      priority: Priority.high,
      ticker: 'CampusJob',
      playSound: true,
      enableVibration: true,
    );
    const darwinDetails = DarwinNotificationDetails(
      presentAlert: true,
      presentBadge: true,
      presentSound: true,
    );
    const details = NotificationDetails(
      android: androidDetails,
      iOS: darwinDetails,
      macOS: darwinDetails,
    );

    try {
      await session.display(
        id: id,
        eventId: eventId,
        recipient: payload?['recipientUserId'],
        show: () => _localNotifications.show(
          id: id > 0 && id <= 0x7fffffff ? id : (Object.hash(id, eventId) & 0x7fffffff),
          title: title,
          body: body,
          notificationDetails: details,
          payload: jsonEncode({...?payload, 'recipientUserId': session.owner}),
        ),
      );
    } catch (e) {
      debugPrint('[PushNotificationService] Show local notification error: $e');
    }
  }

  void clearSession() {
    _session?.close();
    _session = null;
    unawaited(_tokenRefreshSub?.cancel());
    _tokenRefreshSub = null;
  }
}
