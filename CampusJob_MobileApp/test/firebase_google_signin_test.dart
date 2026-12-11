import 'dart:convert';
import 'dart:typed_data';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:campusjob_mobileapp/core/services/firebase_google_auth_service.dart';
import 'package:campusjob_mobileapp/core/storage/secure_storage.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/screens/auth/login_screen.dart';

class _MemStorage implements SecureStorage {
  String? accessToken;
  String? refreshToken;
  String? cachedUser;
  String? baseUrl;

  @override
  Future<void> saveAccessToken(String token) async => accessToken = token;
  @override
  Future<String?> getAccessToken() async => accessToken;
  @override
  Future<void> saveRefreshToken(String token) async => refreshToken = token;
  @override
  Future<String?> getRefreshToken() async => refreshToken;
  @override
  Future<void> clearAuthSession() async {
    accessToken = null;
    refreshToken = null;
    cachedUser = null;
  }

  @override
  Future<void> saveBaseUrl(String url) async => baseUrl = url;
  @override
  Future<String?> getBaseUrl() async => baseUrl;
  @override
  Future<void> saveCachedUser(String userJson) async => cachedUser = userJson;
  @override
  Future<String?> getCachedUser() async => cachedUser;
}

class _StubAdapter implements HttpClientAdapter {
  final ResponseBody Function(RequestOptions options) handler;
  _StubAdapter(this.handler);

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async =>
      handler(options);

  @override
  void close({bool force = false}) {}
}

ResponseBody _jsonResponse(Map<String, dynamic> body, [int status = 200]) {
  return ResponseBody.fromString(
    jsonEncode(body),
    status,
    headers: {
      Headers.contentTypeHeader: [Headers.jsonContentType],
    },
  );
}

void main() {
  group('Native Firebase Google Sign-In', () {
    test('sends authProvider=FIREBASE and authenticates JOBSEEKER', () async {
      Map<String, dynamic>? sentBody;
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        sentBody = Map<String, dynamic>.from(options.data as Map);
        return _jsonResponse({
          'status': 'AUTHENTICATED',
          'session': {
            'accessToken': 'fb-access-token',
            'refreshToken': 'fb-refresh-token',
            'expiresInSeconds': 3600,
            'user': {
              'id': 'seeker-fb-1',
              'username': 'g_student',
              'email': 'student@gmail.com',
              'fullName': 'Sinh Vien',
              'role': 'JOBSEEKER',
              'accountStatus': 'ACTIVE',
            },
          },
        });
      });

      final storage = _MemStorage();
      final auth = AuthProvider(
        dio: dio,
        storage: storage,
        nativeGoogleSignInOverride: true,
        firebaseGoogleTokenProvider: () async =>
            const FirebaseGoogleSignInOutcome(firebaseIdToken: 'firebase-jwt'),
      );

      final res = await auth.signInWithGoogleNativeFirebase();

      expect(res.status, 'AUTHENTICATED');
      expect(sentBody?['idToken'], 'firebase-jwt');
      expect(sentBody?['clientType'], 'MOBILE');
      expect(sentBody?['authProvider'], 'FIREBASE');
      expect(auth.isAuthenticated, isTrue);
      expect(storage.accessToken, 'fb-access-token');
      expect(storage.refreshToken, 'fb-refresh-token');
    });

    test('returns CANCELLED cleanly when user dismisses Google popup', () async {
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      final auth = AuthProvider(
        dio: dio,
        storage: _MemStorage(),
        nativeGoogleSignInOverride: true,
        firebaseGoogleTokenProvider: () async =>
            const FirebaseGoogleSignInOutcome(cancelled: true),
      );

      final res = await auth.signInWithGoogleNativeFirebase();

      expect(res.status, 'CANCELLED');
      expect(auth.errorMessage, isNull);
      expect(auth.isAuthenticated, isFalse);
    });

    test('rejects MANAGER role from Firebase Google Sign-In', () async {
      final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
      dio.httpClientAdapter = _StubAdapter((options) {
        if (options.path.contains('/auth/logout')) {
          return _jsonResponse({'ok': true});
        }
        return _jsonResponse({
          'status': 'AUTHENTICATED',
          'session': {
            'accessToken': 'mgr-tok',
            'refreshToken': 'mgr-ref',
            'expiresInSeconds': 3600,
            'user': {
              'id': 'mgr-1',
              'username': 'manager',
              'email': 'nguyenhieutd2k4@gmail.com',
              'role': 'MANAGER',
              'accountStatus': 'ACTIVE',
            },
          },
        });
      });

      final storage = _MemStorage();
      final auth = AuthProvider(
        dio: dio,
        storage: storage,
        nativeGoogleSignInOverride: true,
        firebaseGoogleTokenProvider: () async =>
            const FirebaseGoogleSignInOutcome(firebaseIdToken: 'firebase-jwt'),
      );

      final res = await auth.signInWithGoogleNativeFirebase();

      expect(res.status, 'ROLE_DENIED');
      expect(auth.isAuthenticated, isFalse);
      expect(storage.accessToken, isNull);
    });

    testWidgets(
      'LoginScreen opens in-app registration dialog on REGISTER_REQUIRED and sends bindingToken',
      (tester) async {
        Map<String, dynamic>? completeBody;
        final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
        dio.httpClientAdapter = _StubAdapter((options) {
          if (options.path.contains('/auth/google/login')) {
            return _jsonResponse({
              'status': 'REGISTER_REQUIRED',
              'ticket': 'a' * 64,
              'bindingToken': 'b' * 64,
              'email': 'newstudent@gmail.com',
              'fullName': 'Nguyen Moi',
            });
          }
          if (options.path.contains('/auth/google/complete')) {
            completeBody = Map<String, dynamic>.from(options.data as Map);
            return _jsonResponse({
              'status': 'AUTHENTICATED',
              'session': {
                'accessToken': 'new-access',
                'refreshToken': 'new-refresh',
                'expiresInSeconds': 3600,
                'user': {
                  'id': 'new-1',
                  'username': 'g_new',
                  'email': 'newstudent@gmail.com',
                  'fullName': 'Nguyen Moi',
                  'role': 'JOBSEEKER',
                  'accountStatus': 'ACTIVE',
                },
              },
            });
          }
          return _jsonResponse({});
        });

        final auth = AuthProvider(
          dio: dio,
          storage: _MemStorage(),
          nativeGoogleSignInOverride: true,
          firebaseGoogleTokenProvider: () async =>
              const FirebaseGoogleSignInOutcome(firebaseIdToken: 'fb-new-jwt'),
        );

        await tester.pumpWidget(
          ChangeNotifierProvider<AuthProvider>.value(
            value: auth,
            child: const MaterialApp(home: LoginScreen()),
          ),
        );

        await tester.ensureVisible(
          find.byKey(const Key('google_signin_button')),
        );
        await tester.tap(find.byKey(const Key('google_signin_button')));
        await tester.pumpAndSettle();

        expect(find.text('Hoàn tất đăng ký CampusJob'), findsOneWidget);
        expect(find.text('newstudent@gmail.com'), findsOneWidget);

        await tester.enterText(
          find.widgetWithText(TextField, 'Số điện thoại *'),
          '0912345678',
        );
        await tester.tap(find.text('Hoàn tất đăng ký'));
        await tester.pumpAndSettle();

        expect(completeBody?['ticket'], 'a' * 64);
        expect(completeBody?['bindingToken'], 'b' * 64);
        expect(completeBody?['fullName'], 'Nguyen Moi');
        expect(completeBody?['phoneNumber'], '0912345678');
        expect(completeBody?['agreeTerms'], isTrue);
        expect(auth.isAuthenticated, isTrue);
      },
    );
  });
}
