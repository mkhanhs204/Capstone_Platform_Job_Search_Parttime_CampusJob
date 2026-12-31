import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:provider/provider.dart';
import 'core/constants/app_colors.dart';
import 'core/network/api_client.dart';
import 'core/services/notification_navigation.dart';
import 'core/services/push_notification_service.dart';
import 'core/theme/app_theme.dart';
import 'providers/application_provider.dart';
import 'providers/auth_provider.dart';
import 'providers/community_provider.dart';
import 'providers/job_provider.dart';
import 'providers/notification_provider.dart';
import 'providers/profile_provider.dart';
import 'providers/recruiter_provider.dart';
import 'providers/schedule_provider.dart';
import 'providers/shift_pair_provider.dart';
import 'screens/auth/login_screen.dart';
import 'screens/main_nav_screen.dart';
import 'widgets/campusjob_logo.dart';

void main() async {
  WidgetsFlutterBinding.ensureInitialized();
  FlutterError.onError = (FlutterErrorDetails details) {
    if (kDebugMode) {
      FlutterError.presentError(details);
    } else {
      debugPrint('FlutterError: ${details.exceptionAsString()}');
    }
  };

  PlatformDispatcher.instance.onError = (Object error, StackTrace stack) {
    debugPrint('Unhandled async error: $error');
    return true;
  };

  await ApiClient().init();
  await PushNotificationService.instance.initialize();
  runApp(const CampusJobApp());
}

class CampusJobApp extends StatelessWidget {
  const CampusJobApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MultiProvider(
      providers: [
        ChangeNotifierProvider(create: (_) => AuthProvider()),
        ChangeNotifierProvider(create: (_) => JobProvider()),
        ChangeNotifierProvider(create: (_) => ApplicationProvider()),
        ChangeNotifierProvider(create: (_) => ScheduleProvider()),
        ChangeNotifierProvider(create: (_) => CommunityProvider()),
        ChangeNotifierProvider(create: (_) => ProfileProvider()),
        ChangeNotifierProvider(create: (_) => RecruiterProvider()),
        ChangeNotifierProvider(create: (_) => NotificationProvider()),
        ChangeNotifierProvider(create: (_) => ShiftPairProvider()),
      ],
      child: MaterialApp(
        navigatorKey: rootNavigatorKey,
        title: 'CampusJob — Sinh viên & Nhà tuyển dụng',
        debugShowCheckedModeBanner: false,
        locale: const Locale('vi', 'VN'),
        supportedLocales: const [
          Locale('vi', 'VN'),
          Locale('en', 'US'),
        ],
        localizationsDelegates: const [
          GlobalMaterialLocalizations.delegate,
          GlobalWidgetsLocalizations.delegate,
          GlobalCupertinoLocalizations.delegate,
        ],
        theme: AppTheme.lightTheme,
        home: const AuthWrapper(),
      ),
    );
  }
}

class AuthWrapper extends StatefulWidget {
  const AuthWrapper({super.key});

  @override
  State<AuthWrapper> createState() => _AuthWrapperState();
}

class _AuthWrapperState extends State<AuthWrapper> {
  String? _syncedNotifUserId;

  @override
  void initState() {
    super.initState();
    ApiClient().onSessionExpired = _handleSessionExpired;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<AuthProvider>().tryAutoLogin();
    });
  }

  void _syncNotificationLifecycle(AuthProvider authProvider) {
    final user = authProvider.currentUser;
    final userId = (authProvider.isAuthenticated &&
            user != null &&
            user.isAllowedLoginRole)
        ? user.id
        : null;
    if (userId == _syncedNotifUserId) return;

    final previousUserId = _syncedNotifUserId;
    _syncedNotifUserId = userId;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      final notifProvider = context.read<NotificationProvider>();
      if (userId != null) {
        notifProvider.startRealtimeSync(userId);
      } else if (previousUserId != null) {
        notifProvider.stopRealtimeSync(unregisterDevice: true);
      }
    });
  }

  void _handleSessionExpired() {
    if (!mounted) return;
    context.read<JobProvider>().clearState();
    context.read<ApplicationProvider>().clearState();
    context.read<ScheduleProvider>().clearState();
    context.read<ProfileProvider>().clearState();
    context.read<RecruiterProvider>().clearState();
    context.read<CommunityProvider>().clearState();
    context.read<NotificationProvider>().clearState();
    context.read<ShiftPairProvider>().clearState();
    context.read<AuthProvider>().handleSessionExpired();
    Navigator.of(context, rootNavigator: true).popUntil((r) => r.isFirst);
  }

  @override
  void dispose() {
    if (ApiClient().onSessionExpired == _handleSessionExpired) {
      ApiClient().onSessionExpired = null;
    }
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final authProvider = context.watch<AuthProvider>();
    _syncNotificationLifecycle(authProvider);

    if (!authProvider.isInitialized) {
      return Scaffold(
        backgroundColor: AppColors.snow,
        body: Center(
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: const [
              CampusJobLogo(size: 72),
              SizedBox(height: 16),
              Text(
                'Đang kết nối hệ thống...',
                style: TextStyle(color: AppColors.textSecondary, fontSize: 13.5),
              ),
              SizedBox(height: 24),
              CircularProgressIndicator(color: AppColors.primary),
            ],
          ),
        ),
      );
    }

    if ((authProvider.isAuthenticated &&
            (authProvider.currentUser?.isAllowedLoginRole ?? false)) ||
        authProvider.isGuest) {
      return const MainNavScreen();
    }

    return const LoginScreen();
  }
}
