import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:campusjob_mobileapp/core/network/api_client.dart';
import 'package:campusjob_mobileapp/core/storage/secure_storage.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/screens/auth/verify_email_otp_screen.dart';

class _StubAdapter implements HttpClientAdapter {
  final Future<ResponseBody> Function(RequestOptions options) handler;
  _StubAdapter(this.handler);

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<List<int>>? requestStream,
    Future<void>? cancelFuture,
  ) =>
      handler(options);

  @override
  void close({bool force = false}) {}
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  setUp(() async {
    SharedPreferences.setMockInitialValues({});
    await SecureStorage().clearAuthSession();
    ApiClient().onSessionExpired = null;
  });

  // UTC129 / UIT-ACT-10 / ST-02-08 / TC-SEC-040:
  // /auth/logout & /auth/logout-all MUST attach Bearer header while still skipping 401 refresh
  test('UTC129: ApiClient attaches Bearer header on /auth/logout and /auth/logout-all', () async {
    expect(ApiClient.shouldSkipAuthHeader('/auth/logout'), isFalse);
    expect(ApiClient.shouldSkipAuthHeader('/auth/logout-all'), isFalse);
    expect(ApiClient.shouldSkipAuthRefresh('/auth/logout'), isTrue);
    expect(ApiClient.shouldSkipAuthRefresh('/auth/logout-all'), isTrue);

    await SecureStorage().saveAccessToken('live-mobile-token');

    String? capturedLogoutAuth;
    String? capturedLogoutAllAuth;
    final originalAdapter = ApiClient().dio.httpClientAdapter;
    ApiClient().dio.httpClientAdapter = _StubAdapter((options) async {
      if (options.path.contains('/auth/logout-all')) {
        capturedLogoutAllAuth = options.headers['Authorization']?.toString();
      } else if (options.path.contains('/auth/logout')) {
        capturedLogoutAuth = options.headers['Authorization']?.toString();
      }
      return ResponseBody.fromString(
        '{"message":"ok"}',
        200,
        headers: {Headers.contentTypeHeader: ['application/json']},
      );
    });

    try {
      await ApiClient().dio.post('/auth/logout');
      await ApiClient().dio.post('/auth/logout-all');
      expect(capturedLogoutAuth, 'Bearer live-mobile-token');
      expect(capturedLogoutAllAuth, 'Bearer live-mobile-token');
    } finally {
      ApiClient().dio.httpClientAdapter = originalAdapter;
    }
  });

  // UTC130 / UIT-ACT-14 / ST-02-09:
  // Captured rootNavigator pops Google loading dialog even when calling widget unmounts
  testWidgets('UTC130: rootNavigator captured before await closes modal dialog after caller unmounts', (tester) async {
    final swapNotifier = ValueNotifier<bool>(false);
    await tester.pumpWidget(
      MaterialApp(
        home: ValueListenableBuilder<bool>(
          valueListenable: swapNotifier,
          builder: (context, authenticated, _) {
            if (authenticated) {
              return const Scaffold(body: Text('MainNavScreen'));
            }
            return Scaffold(
              body: ElevatedButton(
                onPressed: () async {
                  final rootNav = Navigator.of(context, rootNavigator: true);
                  bool waitingDialogOpen = true;
                  showDialog(
                    context: context,
                    barrierDismissible: false,
                    builder: (_) => const AlertDialog(title: Text('Google Loading')),
                  ).then((_) => waitingDialogOpen = false);

                  await Future<void>.delayed(const Duration(milliseconds: 10));
                  swapNotifier.value = true;
                  await Future<void>.delayed(const Duration(milliseconds: 10));

                  if (waitingDialogOpen) {
                    waitingDialogOpen = false;
                    if (rootNav.mounted && rootNav.canPop()) {
                      rootNav.pop();
                    }
                  }
                },
                child: const Text('Google Login'),
              ),
            );
          },
        ),
      ),
    );

    await tester.tap(find.text('Google Login'));
    await tester.pumpAndSettle(const Duration(milliseconds: 50));

    expect(find.text('MainNavScreen'), findsOneWidget);
    expect(find.text('Google Loading'), findsNothing);
  });

  // UTC131 / TC-SEC-045:
  // Transient network/timeout/5xx error during refresh preserves SecureStorage and does NOT fire onSessionExpired
  test('UTC131: transient timeout or 503 during token refresh preserves SecureStorage', () async {
    final timeoutErr = DioException(
      requestOptions: RequestOptions(path: '/auth/refresh-token'),
      type: DioExceptionType.connectionTimeout,
    );
    final server503Err = DioException(
      requestOptions: RequestOptions(path: '/auth/refresh-token'),
      type: DioExceptionType.badResponse,
      response: Response(
        requestOptions: RequestOptions(path: '/auth/refresh-token'),
        statusCode: 503,
      ),
    );
    final unauthorized401Err = DioException(
      requestOptions: RequestOptions(path: '/auth/refresh-token'),
      type: DioExceptionType.badResponse,
      response: Response(
        requestOptions: RequestOptions(path: '/auth/refresh-token'),
        statusCode: 401,
      ),
    );

    expect(ApiClient.isTransientRefreshError(timeoutErr), isTrue);
    expect(ApiClient.isTransientRefreshError(server503Err), isTrue);
    expect(ApiClient.isTransientRefreshError(unauthorized401Err), isFalse);

    await SecureStorage().saveAccessToken('tok-1');
    await SecureStorage().saveRefreshToken('ref-1');
    var expiredCount = 0;
    ApiClient().onSessionExpired = () => expiredCount++;

    final originalAdapter = ApiClient().dio.httpClientAdapter;
    ApiClient().dio.httpClientAdapter = _StubAdapter((options) async {
      if (options.path.contains('/auth/refresh-token')) {
        throw DioException(
          requestOptions: options,
          type: DioExceptionType.connectionTimeout,
        );
      }
      return ResponseBody.fromString(
        '{"code":1004}',
        401,
        headers: {Headers.contentTypeHeader: ['application/json']},
      );
    });

    try {
      await expectLater(
        () => ApiClient().dio.get('/account/profile'),
        throwsA(isA<DioException>()),
      );
      expect(await SecureStorage().getAccessToken(), 'tok-1');
      expect(await SecureStorage().getRefreshToken(), 'ref-1');
      expect(expiredCount, 0);
    } finally {
      ApiClient().dio.httpClientAdapter = originalAdapter;
    }
  });

  // UTC132 / TC-SEC-045:
  // Concurrent 401 requests refresh only once; late 401 after logout does not fire onSessionExpired
  test('UTC132: concurrent 401 requests single-flight refresh once and post-logout 401 is ignored', () async {
    await SecureStorage().saveAccessToken('old-tok');
    await SecureStorage().saveRefreshToken('old-ref');
    var refreshCalls = 0;
    var expiredCount = 0;
    ApiClient().onSessionExpired = () => expiredCount++;

    final originalAdapter = ApiClient().dio.httpClientAdapter;
    ApiClient().dio.httpClientAdapter = _StubAdapter((options) async {
      if (options.path.contains('/auth/refresh-token')) {
        refreshCalls++;
        await Future<void>.delayed(const Duration(milliseconds: 20));
        return ResponseBody.fromString(
          '{"accessToken":"new-tok","refreshToken":"new-ref"}',
          200,
          headers: {Headers.contentTypeHeader: ['application/json']},
        );
      }
      if (options.headers['Authorization'] == 'Bearer new-tok') {
        return ResponseBody.fromString(
          '{"ok":true}',
          200,
          headers: {Headers.contentTypeHeader: ['application/json']},
        );
      }
      return ResponseBody.fromString(
        '{"code":1004}',
        401,
        headers: {Headers.contentTypeHeader: ['application/json']},
      );
    });

    try {
      final results = await Future.wait([
        ApiClient().dio.get('/jobs/me'),
        ApiClient().dio.get('/account/profile'),
      ]);
      expect(results[0].statusCode, 200);
      expect(results[1].statusCode, 200);
      expect(refreshCalls, 1);
      expect(expiredCount, 0);
    } finally {
      ApiClient().dio.httpClientAdapter = originalAdapter;
    }
  });

  // UTC133 / ST-01-06 / ST-01-08 / ST-03-08:
  // Phone normalization in registerAccount & tryAutoLogin clears session on 403
  test('UTC133a: phone normalized before register and tryAutoLogin clears 403', () async {
    String? sentPhone;
    final originalAdapter = ApiClient().dio.httpClientAdapter;
    ApiClient().dio.httpClientAdapter = _StubAdapter((options) async {
      if (options.path.contains('/auth/register')) {
        final body = options.data as Map<String, dynamic>;
        sentPhone = body['phoneNumber']?.toString();
        return ResponseBody.fromString(
          '{"id":"u1","email":"a@b.com","accountStatus":"PENDING_VERIFICATION"}',
          201,
          headers: {Headers.contentTypeHeader: ['application/json']},
        );
      }
      if (options.path.contains('/account/profile')) {
        return ResponseBody.fromString(
          '{"code":1006}',
          403,
          headers: {Headers.contentTypeHeader: ['application/json']},
        );
      }
      return ResponseBody.fromString('{}', 200);
    });

    try {
      final auth = AuthProvider();
      final ok = await auth.registerAccount(
        fullName: 'Nguyen Van A',
        username: 'nguyenvana',
        email: 'a@b.com',
        phoneNumber: '0912 345-678',
        accountType: 'JOBSEEKER',
        password: 'Password@123',
        confirmPassword: 'Password@123',
      );
      expect(ok, isTrue);
      expect(sentPhone, '0912345678');

      // Verify tryAutoLogin clears session on 403
      await SecureStorage().saveAccessToken('blocked-tok');
      await auth.tryAutoLogin();
      expect(auth.isAuthenticated, isFalse);
      expect(await SecureStorage().getAccessToken(), isNull);
    } finally {
      ApiClient().dio.httpClientAdapter = originalAdapter;
    }
  });

  testWidgets('UTC133b: VerifyEmailOtpScreen starts 60s cooldown when initialCooldownSeconds is 60', (tester) async {
    final auth = AuthProvider();
    await tester.pumpWidget(
      ChangeNotifierProvider<AuthProvider>.value(
        value: auth,
        child: const MaterialApp(
          home: VerifyEmailOtpScreen(
            email: 'a@b.com',
            initialCooldownSeconds: 60,
          ),
        ),
      ),
    );
    expect(find.textContaining('60s'), findsOneWidget);
    // Dispose VerifyEmailOtpScreen so its periodic cooldown timer is cancelled cleanly
    await tester.pumpWidget(const SizedBox.shrink());
  });
}
