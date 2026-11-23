import 'dart:convert';
import 'dart:typed_data';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:campusjob_mobileapp/core/storage/secure_storage.dart';
import 'package:campusjob_mobileapp/models/user_model.dart';
import 'package:campusjob_mobileapp/providers/auth_provider.dart';
import 'package:campusjob_mobileapp/screens/auth/login_screen.dart';

class _InMemorySecureStorage implements SecureStorage {
  String? accessToken;
  String? refreshToken;
  String? cachedUser;
  String? baseUrl;
  bool cleared = false;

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
    cleared = true;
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

class _StubHttpAdapter implements HttpClientAdapter {
  final ResponseBody Function(RequestOptions options) handler;

  _StubHttpAdapter(this.handler);

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    return handler(options);
  }

  @override
  void close({bool force = false}) {}
}

Dio _mockDioWithRole(String role) {
  final dio = Dio(BaseOptions(baseUrl: 'http://localhost:5042/api'));
  dio.httpClientAdapter = _StubHttpAdapter((options) {
    final userJson = {
      'id': 'u-1',
      'username': 'user_$role',
      'email': '$role@campusjob.vn',
      'fullName': 'Test $role',
      'role': role,
      'accountStatus': 'ACTIVE',
    };
    final body = options.path.endsWith('/auth/me')
        ? userJson
        : {
            'accessToken': 'token-$role',
            'refreshToken': 'refresh-$role',
            'expiresInSeconds': 3600,
            'user': userJson,
          };
    return ResponseBody.fromString(
      jsonEncode(body),
      200,
      headers: {
        Headers.contentTypeHeader: [Headers.jsonContentType],
      },
    );
  });
  return dio;
}

void main() {
  group('UserAuthDto role checks', () {
    test('allows only JOBSEEKER and RECRUITER roles (case-insensitive)', () {
      for (final allowed in ['JOBSEEKER', 'jobseeker', 'RECRUITER', ' recruiter ']) {
        final dto = UserAuthDto.fromJson({'id': '1', 'username': 'u', 'email': 'u@a.com', 'role': allowed});
        expect(dto.isAllowedLoginRole, isTrue, reason: 'Role $allowed should be allowed');
      }

      for (final denied in ['ADMIN', 'MANAGER', 'admin', 'manager', '', 'GUEST', null]) {
        final dto = UserAuthDto.fromJson({'id': '1', 'username': 'u', 'email': 'u@a.com', 'role': denied});
        expect(dto.isAllowedLoginRole, isFalse, reason: 'Role $denied should be denied');
      }
    });
  });

  group('AuthProvider login role restrictions', () {
    test('allows JOBSEEKER login and persists session', () async {
      final storage = _InMemorySecureStorage();
      final provider = AuthProvider(dio: _mockDioWithRole('JOBSEEKER'), storage: storage);

      final ok = await provider.login(usernameOrEmail: 'seeker', password: 'Password@123');

      expect(ok, isTrue);
      expect(provider.isAuthenticated, isTrue);
      expect(provider.currentUser?.isJobSeeker, isTrue);
      expect(provider.errorMessage, isNull);
      expect(storage.accessToken, 'token-JOBSEEKER');
      expect(storage.refreshToken, 'refresh-JOBSEEKER');
      expect(storage.cachedUser, isNotNull);
    });

    test('allows RECRUITER login and persists session', () async {
      final storage = _InMemorySecureStorage();
      final provider = AuthProvider(dio: _mockDioWithRole('RECRUITER'), storage: storage);

      final ok = await provider.login(usernameOrEmail: 'recruiter', password: 'Password@123');

      expect(ok, isTrue);
      expect(provider.isAuthenticated, isTrue);
      expect(provider.currentUser?.isRecruiter, isTrue);
      expect(provider.errorMessage, isNull);
      expect(storage.accessToken, 'token-RECRUITER');
      expect(storage.refreshToken, 'refresh-RECRUITER');
    });

    for (final blockedRole in ['ADMIN', 'MANAGER']) {
      test('rejects $blockedRole login without saving session', () async {
        final storage = _InMemorySecureStorage();
        final provider = AuthProvider(dio: _mockDioWithRole(blockedRole), storage: storage);

        final ok = await provider.login(usernameOrEmail: blockedRole, password: 'Password@123');

        expect(ok, isFalse);
        expect(provider.isAuthenticated, isFalse);
        expect(provider.currentUser, isNull);
        expect(provider.errorMessage, AuthProvider.roleNotAllowedMessage);
        expect(storage.accessToken, isNull);
        expect(storage.refreshToken, isNull);
        expect(storage.cachedUser, isNull);
        expect(storage.cleared, isTrue);
      });
    }

    test('tryAutoLogin clears disallowed cached role session', () async {
      final storage = _InMemorySecureStorage()
        ..accessToken = 'old-admin-token'
        ..cachedUser = jsonEncode({
          'id': 'admin-1',
          'username': 'admin',
          'email': 'admin@campusjob.vn',
          'role': 'ADMIN',
          'accountStatus': 'ACTIVE',
        });
      final provider = AuthProvider(dio: _mockDioWithRole('ADMIN'), storage: storage);

      await provider.tryAutoLogin();

      expect(provider.isAuthenticated, isFalse);
      expect(provider.currentUser, isNull);
      expect(storage.cleared, isTrue);
      expect(storage.accessToken, isNull);
      expect(storage.cachedUser, isNull);
    });
  });

  group('LoginScreen widget test', () {
    testWidgets('shows role restriction error when ADMIN tries to log in', (tester) async {
      final storage = _InMemorySecureStorage();
      final provider = AuthProvider(dio: _mockDioWithRole('ADMIN'), storage: storage);

      await tester.pumpWidget(
        ChangeNotifierProvider<AuthProvider>.value(
          value: provider,
          child: const MaterialApp(home: LoginScreen()),
        ),
      );

      expect(find.text('Dành cho Người tìm kiếm việc làm & Nhà tuyển dụng'), findsOneWidget);

      await tester.enterText(find.byType(TextFormField).at(0), 'admin@campusjob.vn');
      await tester.enterText(find.byType(TextFormField).at(1), 'Password@123');
      await tester.tap(find.widgetWithText(ElevatedButton, 'Đăng nhập'));
      await tester.pumpAndSettle();

      expect(find.text(AuthProvider.roleNotAllowedMessage), findsWidgets);
      expect(provider.isAuthenticated, isFalse);
    });
  });
}
