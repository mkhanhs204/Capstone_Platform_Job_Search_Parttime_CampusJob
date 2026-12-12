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
  final Set<String> _shownKeys = <String>{};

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
          NotificationNavigationHelper.openFromEncodedPayload(response.payload);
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
    } catch (e) {
      debugPrint('[PushNotificationService] Local notification init error: $e');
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
          final id = int.tryParse(message.data['notificationId']?.toString() ?? '') ??
              DateTime.now().millisecondsSinceEpoch.remainder(100000);
          showLocalNotification(
            id: id,
            title: title,
            body: body,
            payload: message.data,
            dedupKey: message.data['notificationId']?.toString() ??
                message.messageId,
          );
        });

        FirebaseMessaging.onMessageOpenedApp.listen((RemoteMessage message) {
          NotificationNavigationHelper.openFromDataMap(
            rootNavigatorKey.currentState,
            message.data,
            fallbackToNotifications: true,
          );
        });

        final initialMessage =
            await FirebaseMessaging.instance.getInitialMessage();
        if (initialMessage != null) {
          Future<void>.delayed(const Duration(milliseconds: 600), () {
            NotificationNavigationHelper.openFromDataMap(
              rootNavigatorKey.currentState,
              initialMessage.data,
              fallbackToNotifications: true,
            );
          });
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
    if (kIsWeb) return;
    await _tryInitFirebase();
    if (!_firebaseInitialized) return;

    final client = dio ?? ApiClient().dio;
    try {
      // ignore: deprecated_member_use
      final token = await FirebaseMessaging.instance.getToken();
      if (token != null && token.isNotEmpty) {
        await _postDeviceToken(client, token);
      }

      _tokenRefreshSub ??=
          // ignore: deprecated_member_use
          FirebaseMessaging.instance.onTokenRefresh.listen((newToken) {
        if (newToken.isNotEmpty) {
          _postDeviceToken(ApiClient().dio, newToken);
        }
      });
    } catch (e) {
      debugPrint('[PushNotificationService] Failed to sync FCM token: $e');
    }
  }

  Future<void> _postDeviceToken(Dio client, String token) async {
    try {
      final platform = Platform.isIOS ? 'ios' : 'android';
      await client.post(
        ApiEndpoints.notificationDevices,
        data: {
          'deviceToken': token,
          'platform': platform,
        },
      );
      _registeredToken = token;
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
    String? dedupKey,
  }) async {
    if (kIsWeb) return;
    if (!_localInitialized) {
      await _initLocalNotifications();
    }
    if (!_localInitialized) return;

    final key = dedupKey ?? 'notif:$id';
    if (_shownKeys.contains(key)) return;
    _shownKeys.add(key);
    if (_shownKeys.length > 500) {
      _shownKeys.remove(_shownKeys.first);
    }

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
      await _localNotifications.show(
        id: id > 0 ? id : DateTime.now().millisecondsSinceEpoch.remainder(100000),
        title: title,
        body: body,
        notificationDetails: details,
        payload: payload != null ? jsonEncode(payload) : null,
      );
    } catch (e) {
      debugPrint('[PushNotificationService] Show local notification error: $e');
    }
  }

  void clearSession() {
    _shownKeys.clear();
  }
}
