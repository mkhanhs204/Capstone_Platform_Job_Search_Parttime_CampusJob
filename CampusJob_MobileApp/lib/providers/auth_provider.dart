import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../core/services/firebase_google_auth_service.dart';
import '../core/services/push_notification_service.dart';
import '../core/storage/secure_storage.dart';
import '../core/utils/external_url_opener.dart';
import '../models/user_model.dart';

class AuthProvider extends ChangeNotifier {
  static const String roleNotAllowedMessage =
      'Ứng dụng di động chỉ hỗ trợ Người tìm kiếm việc làm và Nhà tuyển dụng. Quản lý vận hành & Quản trị viên vui lòng sử dụng Web App.';

  AuthProvider({
    Dio? dio,
    SecureStorage? storage,
    Future<FirebaseGoogleSignInOutcome> Function()? firebaseGoogleTokenProvider,
    bool? nativeGoogleSignInOverride,
  })  : _dioOverride = dio,
        _storage = storage ?? SecureStorage(),
        _firebaseGoogleTokenProvider = firebaseGoogleTokenProvider ??
            FirebaseGoogleAuthService.instance.signInAndGetFirebaseIdToken,
        _nativeGoogleSignInOverride = nativeGoogleSignInOverride;

  final Dio? _dioOverride;
  final SecureStorage _storage;
  final Future<FirebaseGoogleSignInOutcome> Function()
      _firebaseGoogleTokenProvider;
  final bool? _nativeGoogleSignInOverride;

  Dio get _dio => _dioOverride ?? ApiClient().dio;

  bool get supportsNativeGoogleSignIn =>
      _nativeGoogleSignInOverride ??
      FirebaseGoogleAuthService.isSupportedPlatform;

  UserAuthDto? _currentUser;
  bool _isGuest = false;
  bool _isLoading = false;
  bool _isInitialized = false;
  String? _errorMessage;
  HttpServer? _googleLoopbackServer;
  Completer<Map<String, dynamic>?>? _googleCompleter;
  String? _pendingGoogleAuthUrl;

  UserAuthDto? get currentUser => _currentUser;
  bool get isGuest => _isGuest && !isAuthenticated;
  bool get isLoading => _isLoading;
  bool get isInitialized => _isInitialized;
  String? get errorMessage => _errorMessage;
  String? get pendingGoogleAuthUrl => _pendingGoogleAuthUrl;
  bool get isAuthenticated =>
      _currentUser != null && _currentUser!.isAllowedLoginRole;

  void enterGuestMode() {
    _isGuest = true;
    _errorMessage = null;
    notifyListeners();
  }

  void exitGuestMode() {
    if (_isGuest) {
      _isGuest = false;
      notifyListeners();
    }
  }

  void clearError() {
    if (_errorMessage != null) {
      _errorMessage = null;
      notifyListeners();
    }
  }

  /// Khởi tạo & Auto-login từ Token đã lưu (nếu chưa đăng nhập, vào thẳng Trang chủ ở chế độ Khách)
  Future<void> tryAutoLogin() async {
    try {
      final token = await _storage.getAccessToken();
      if (token == null || token.isEmpty) {
        _isGuest = true;
        _isInitialized = true;
        notifyListeners();
        return;
      }

      final cachedUserJson = await _storage.getCachedUser();
      if (cachedUserJson != null) {
        final decoded = jsonDecode(cachedUserJson) as Map<String, dynamic>;
        final cachedUser = UserAuthDto.fromJson(decoded);
        if (!cachedUser.isAllowedLoginRole) {
          await _clearDisallowedSession();
          _isGuest = true;
          _isInitialized = true;
          notifyListeners();
          return;
        }
        _currentUser = cachedUser;
      }

      try {
        final response = await _dio.get(ApiEndpoints.me);
        if (response.statusCode == 200 && response.data != null) {
          final rawData = response.data as Map<String, dynamic>;
          final userMap = rawData['user'] is Map<String, dynamic>
              ? rawData['user'] as Map<String, dynamic>
              : rawData;
          final fetchedUser = UserAuthDto.fromJson(userMap);
          final statusUpper = fetchedUser.accountStatus.trim().toUpperCase();
          final isActive = statusUpper.isEmpty || statusUpper == 'ACTIVE';
          if (!fetchedUser.isAllowedLoginRole || !isActive) {
            await _clearDisallowedSession();
            _isGuest = true;
            _isInitialized = true;
            notifyListeners();
            return;
          }
          _currentUser = fetchedUser;
          _isGuest = false;
          await _storage.saveCachedUser(jsonEncode(_currentUser!.toJson()));
        }
      } catch (e) {
        final status = e is DioException ? e.response?.statusCode : null;
        if (status == 401 || status == 403) {
          await _safeClearAuthSession();
          _currentUser = null;
          _isGuest = true;
        }
      }
    } catch (_) {
      await _safeClearAuthSession();
      _currentUser = null;
      _isGuest = true;
    } finally {
      _isInitialized = true;
      notifyListeners();
    }
  }

  Future<void> _safeClearAuthSession() async {
    try {
      await _storage.clearAuthSession();
    } catch (_) {
      // Bỏ qua nếu môi trường test chưa mock platform storage
    }
  }

  Future<void> _clearDisallowedSession() async {
    await _safeClearAuthSession();
    _currentUser = null;
  }

  /// Đăng nhập (chỉ chấp nhận role JOBSEEKER hoặc RECRUITER)
  Future<bool> login({
    required String usernameOrEmail,
    required String password,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.login,
        data: {
          'usernameOrEmail': usernameOrEmail.trim(),
          'password': password,
          'clientType': 'MOBILE',
        },
      );

      if (response.statusCode == 200 && response.data != null) {
        final result = AuthTokensResultDto.fromJson(
          response.data as Map<String, dynamic>,
        );

        if (!result.user.isAllowedLoginRole) {
          try {
            await _dio.post(
              ApiEndpoints.logout,
              options: Options(
                headers: {'Authorization': 'Bearer ${result.accessToken}'},
              ),
            );
          } catch (_) {}
          await _clearDisallowedSession();
          _errorMessage = roleNotAllowedMessage;
          _isLoading = false;
          notifyListeners();
          return false;
        }

        await _storage.saveAccessToken(result.accessToken);
        if (result.refreshToken != null) {
          await _storage.saveRefreshToken(result.refreshToken!);
        }
        await _storage.saveCachedUser(jsonEncode(result.user.toJson()));

        _currentUser = result.user;
        _isGuest = false;
        _isLoading = false;
        notifyListeners();
        return true;
      }

      _errorMessage = 'Đăng nhập thất bại. Vui lòng thử lại.';
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return false;
  }

  /// Lưu phiên đăng nhập từ Google Sign-In Session DTO (kèm kiểm tra role hợp lệ)
  Future<bool> loginWithGoogleSessionData(
    Map<String, dynamic> rawSession,
  ) async {
    final result = AuthTokensResultDto.fromJson(rawSession);

    if (!result.user.isAllowedLoginRole) {
      try {
        await _dio.post(
          ApiEndpoints.logout,
          options: Options(
            headers: {'Authorization': 'Bearer ${result.accessToken}'},
          ),
        );
      } catch (_) {}
      await _clearDisallowedSession();
      _errorMessage = roleNotAllowedMessage;
      notifyListeners();
      return false;
    }

    await _storage.saveAccessToken(result.accessToken);
    if (result.refreshToken != null) {
      await _storage.saveRefreshToken(result.refreshToken!);
    }
    await _storage.saveCachedUser(jsonEncode(result.user.toJson()));

    _currentUser = result.user;
    _isGuest = false;
    _errorMessage = null;
    notifyListeners();
    return true;
  }

  /// Lấy Google Challenge & Cookie từ Backend (/api/auth/google/challenge)
  Future<({String clientId, String nonce, String? cookie})?>
      fetchGoogleChallenge() async {
    try {
      final response = await _dio.post(ApiEndpoints.googleChallenge);
      if (response.statusCode == 200 &&
          response.data is Map<String, dynamic>) {
        final data = response.data as Map<String, dynamic>;
        final setCookies = response.headers['set-cookie'] ?? [];
        String? googleCookie;
        for (final raw in setCookies) {
          if (raw.contains('__Host-cjs_google=')) {
            googleCookie = raw.split(';').first.trim();
            break;
          }
        }
        return (
          clientId: (data['clientId'] ?? '').toString(),
          nonce: (data['nonce'] ?? '').toString(),
          cookie: googleCookie,
        );
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }
    return null;
  }

  /// Gửi Google / Firebase ID Token trực tiếp lên /api/auth/google/login (dùng cho Native Mobile / Test)
  Future<({
    String status,
    String? ticket,
    String? bindingToken,
    String? email,
    String? fullName,
    String? message,
  })> authenticateWithGoogleIdToken({
    required String idToken,
    String? challengeCookie,
    String? authProvider,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final payload = <String, dynamic>{
        'idToken': idToken,
        'clientType': 'MOBILE',
      };
      if (authProvider != null && authProvider.isNotEmpty) {
        payload['authProvider'] = authProvider;
      }

      final response = await _dio.post(
        ApiEndpoints.googleLogin,
        data: payload,
        options: challengeCookie != null
            ? Options(headers: {'Cookie': challengeCookie})
            : null,
      );
      final data = response.data as Map<String, dynamic>;
      final status = (data['status'] ?? '').toString().toUpperCase();
      if (status == 'AUTHENTICATED' && data['session'] is Map<String, dynamic>) {
        final ok = await loginWithGoogleSessionData(
          data['session'] as Map<String, dynamic>,
        );
        _isLoading = false;
        notifyListeners();
        return (
          status: ok ? 'AUTHENTICATED' : 'ROLE_DENIED',
          ticket: null,
          bindingToken: null,
          email: null,
          fullName: null,
          message: ok ? null : _errorMessage,
        );
      }
      _isLoading = false;
      notifyListeners();
      return (
        status: status,
        ticket: data['ticket'] as String?,
        bindingToken: data['bindingToken'] as String?,
        email: data['email'] as String?,
        fullName: data['fullName'] as String?,
        message: null,
      );
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
      _isLoading = false;
      notifyListeners();
      return (
        status: 'ERROR',
        ticket: null,
        bindingToken: null,
        email: null,
        fullName: null,
        message: _errorMessage,
      );
    }
  }

  /// Đăng nhập Google native bằng Google Sign-In + Firebase Auth trên Android/iOS
  Future<({
    String status,
    String? ticket,
    String? bindingToken,
    String? email,
    String? fullName,
    String? message,
  })> signInWithGoogleNativeFirebase() async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    final outcome = await _firebaseGoogleTokenProvider();
    if (outcome.cancelled) {
      _isLoading = false;
      notifyListeners();
      return (
        status: 'CANCELLED',
        ticket: null,
        bindingToken: null,
        email: null,
        fullName: null,
        message: null,
      );
    }

    if (!outcome.isSuccess) {
      _errorMessage = outcome.errorMessage ??
          'Không thể đăng nhập bằng Google qua Firebase.';
      _isLoading = false;
      notifyListeners();
      return (
        status: 'ERROR',
        ticket: null,
        bindingToken: null,
        email: null,
        fullName: null,
        message: _errorMessage,
      );
    }

    return authenticateWithGoogleIdToken(
      idToken: outcome.firebaseIdToken!,
      authProvider: 'FIREBASE',
    );
  }

  /// Hoàn tất đăng ký / liên kết Google (/api/auth/google/complete) và trả về trạng thái chi tiết
  Future<({String status, String? email, String? message})>
      completeGoogleSignInWithResult({
    required String ticket,
    String? bindingToken,
    String? fullName,
    String? phoneNumber,
    bool agreeTerms = true,
    String? password,
    String? challengeCookie,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final payload = <String, dynamic>{
        'ticket': ticket,
        'fullName': fullName?.trim(),
        if (phoneNumber != null) 'phoneNumber': phoneNumber.trim(),
        'agreeTerms': agreeTerms,
        'password': password,
        'clientType': 'MOBILE',
      };
      if (bindingToken != null && bindingToken.isNotEmpty) {
        payload['bindingToken'] = bindingToken;
      }

      final response = await _dio.post(
        ApiEndpoints.googleComplete,
        data: payload,
        options: challengeCookie != null
            ? Options(headers: {'Cookie': challengeCookie})
            : null,
      );
      if (response.statusCode == 200 &&
          response.data is Map<String, dynamic>) {
        final data = response.data as Map<String, dynamic>;
        final status = (data['status'] ?? '').toString().toUpperCase();
        if (data['session'] is Map<String, dynamic>) {
          final ok = await loginWithGoogleSessionData(
            data['session'] as Map<String, dynamic>,
          );
          _isLoading = false;
          notifyListeners();
          return (
            status: ok ? 'AUTHENTICATED' : 'ROLE_DENIED',
            email: null,
            message: ok ? null : _errorMessage,
          );
        }
        _isLoading = false;
        notifyListeners();
        return (
          status: status.isEmpty ? 'ERROR' : status,
          email: data['email'] as String?,
          message: null,
        );
      }
      _errorMessage = 'Không thể hoàn tất đăng nhập Google.';
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return (status: 'ERROR', email: null, message: _errorMessage);
  }

  /// Hoàn tất đăng ký / liên kết Google (/api/auth/google/complete)
  Future<bool> completeGoogleSignIn({
    required String ticket,
    String? bindingToken,
    String? fullName,
    String? phoneNumber,
    bool agreeTerms = true,
    String? password,
    String? challengeCookie,
  }) async {
    final result = await completeGoogleSignInWithResult(
      ticket: ticket,
      bindingToken: bindingToken,
      fullName: fullName,
      phoneNumber: phoneNumber,
      agreeTerms: agreeTerms,
      password: password,
      challengeCookie: challengeCookie,
    );
    return result.status == 'AUTHENTICATED';
  }

  /// Đăng nhập Google qua trình duyệt (Windows Desktop / Loopback Bridge)
  Future<({bool authenticated, bool cancelled, String? message})>
      signInWithGoogleViaBrowser({
    String webOrigin = 'http://localhost:8443',
    Future<void> Function(String url)? urlLauncher,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      // Kiểm tra Backend đã cấu hình Google Auth chưa trước khi mở trình duyệt
      final challenge = await fetchGoogleChallenge();
      if (challenge == null || challenge.clientId.isEmpty) {
        _errorMessage ??= 'Không thể kết nối xác thực Google trên máy chủ.';
        _isLoading = false;
        notifyListeners();
        return (
          authenticated: false,
          cancelled: false,
          message: _errorMessage,
        );
      }

      await cancelGoogleSignIn(keepLoading: true);

      final server = await HttpServer.bind(InternetAddress.loopbackIPv4, 0);
      _googleLoopbackServer = server;
      final completer = Completer<Map<String, dynamic>?>();
      _googleCompleter = completer;

      final callbackUrl =
          'http://127.0.0.1:${server.port}/google-callback';
      final normalizedOrigin = webOrigin.replaceAll(RegExp(r'/+$'), '');
      final authUrl =
          '$normalizedOrigin/google-mobile-auth?callback=${Uri.encodeComponent(callbackUrl)}';
      _pendingGoogleAuthUrl = authUrl;

      server.listen((HttpRequest request) async {
        if (request.uri.path != '/google-callback') {
          request.response.statusCode = HttpStatus.notFound;
          await request.response.close();
          return;
        }

        try {
          Map<String, dynamic>? sessionMap;
          if (request.method == 'POST') {
            final body = await utf8.decoder.bind(request).join();
            final contentType =
                request.headers.contentType?.mimeType ?? '';
            if (contentType.contains('application/json')) {
              sessionMap = jsonDecode(body) as Map<String, dynamic>?;
            } else {
              final form = Uri.splitQueryString(body);
              final rawPayload = form['payload'];
              if (rawPayload != null && rawPayload.isNotEmpty) {
                sessionMap = jsonDecode(rawPayload) as Map<String, dynamic>?;
              }
            }
          } else {
            final rawPayload = request.uri.queryParameters['payload'];
            if (rawPayload != null && rawPayload.isNotEmpty) {
              sessionMap = jsonDecode(rawPayload) as Map<String, dynamic>?;
            }
          }

          request.response.statusCode = HttpStatus.ok;
          request.response.headers.contentType = ContentType.html;
          request.response.write('''
<!DOCTYPE html>
<html lang="vi">
<head><meta charset="utf-8"><title>CampusJob — Đăng nhập Google</title></head>
<body style="font-family:sans-serif;background:#F6F9FF;color:#0B1A4A;display:flex;align-items:center;justify-content:center;min-height:100vh;margin:0;">
  <div style="background:#fff;border:1px solid #D9E3F7;border-radius:20px;padding:32px;max-width:420px;text-align:center;">
    <h2 style="margin:0 0 8px;color:#1D4ED8;">Đăng nhập Google thành công!</h2>
    <p style="margin:0;color:#4B5A85;font-size:14px;">Bạn có thể đóng tab trình duyệt này và quay lại ứng dụng CampusJob.</p>
  </div>
</body>
</html>''');
          await request.response.close();

          if (!completer.isCompleted) {
            completer.complete(sessionMap);
          }
        } catch (_) {
          request.response.statusCode = HttpStatus.badRequest;
          await request.response.close();
          if (!completer.isCompleted) completer.complete(null);
        }
      });

      if (urlLauncher != null) {
        await urlLauncher(authUrl);
      } else {
        await launchExternalUrl(authUrl);
      }

      final received = await completer.future.timeout(
        const Duration(minutes: 5),
        onTimeout: () => null,
      );

      await _closeGoogleLoopback();

      if (received == null) {
        _isLoading = false;
        notifyListeners();
        return (
          authenticated: false,
          cancelled: true,
          message: _errorMessage,
        );
      }

      final ok = await loginWithGoogleSessionData(received);
      _isLoading = false;
      notifyListeners();
      return (
        authenticated: ok,
        cancelled: false,
        message: ok ? null : _errorMessage,
      );
    } catch (e) {
      await _closeGoogleLoopback();
      _errorMessage = ApiClient.extractErrorMessage(e);
      _isLoading = false;
      notifyListeners();
      return (
        authenticated: false,
        cancelled: false,
        message: _errorMessage,
      );
    }
  }

  Future<void> launchExternalUrl(String url) async {
    await ExternalUrlOpener.open(url);
  }

  Future<void> _closeGoogleLoopback() async {
    _pendingGoogleAuthUrl = null;
    try {
      await _googleLoopbackServer?.close(force: true);
    } catch (_) {}
    _googleLoopbackServer = null;
    if (_googleCompleter != null && !_googleCompleter!.isCompleted) {
      _googleCompleter!.complete(null);
    }
    _googleCompleter = null;
  }

  Future<void> cancelGoogleSignIn({bool keepLoading = false}) async {
    await _closeGoogleLoopback();
    if (!keepLoading) {
      _isLoading = false;
      notifyListeners();
    }
  }

  /// Đăng ký tài khoản Sinh viên (JOBSEEKER) hoặc Nhà tuyển dụng (RECRUITER)
  Future<bool> registerAccount({
    required String fullName,
    required String username,
    required String email,
    required String phoneNumber,
    required String accountType,
    String? companyName,
    required String password,
    required String confirmPassword,
    bool agreeTerms = true,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final normalizedRole = accountType.trim().toUpperCase();
      final cleanedPhone =
          phoneNumber.trim().replaceAll(RegExp(r'[\s\-]'), '');
      final response = await _dio.post(
        ApiEndpoints.register,
        data: {
          'fullName': fullName.trim(),
          'username': username.trim(),
          'email': email.trim(),
          'phoneNumber': cleanedPhone.isEmpty ? null : cleanedPhone,
          'accountType': normalizedRole,
          'companyName': normalizedRole == 'RECRUITER'
              ? (companyName?.trim() ?? '')
              : null,
          'password': password,
          'confirmPassword': confirmPassword,
          'agreeTerms': agreeTerms,
          'otpChannel': 'EMAIL',
        },
      );

      if (response.statusCode == 200 || response.statusCode == 201) {
        _isLoading = false;
        notifyListeners();
        return true;
      }
      _errorMessage = 'Đăng ký không thành công.';
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return false;
  }

  /// Tương thích ngược với helper đăng ký sinh viên
  Future<bool> registerJobSeeker({
    required String fullName,
    required String username,
    required String email,
    required String phoneNumber,
    required String password,
    required String confirmPassword,
  }) {
    return registerAccount(
      fullName: fullName,
      username: username,
      email: email,
      phoneNumber: phoneNumber,
      accountType: 'JOBSEEKER',
      password: password,
      confirmPassword: confirmPassword,
      agreeTerms: true,
    );
  }

  /// Xác thực mã OTP Email sau khi đăng ký
  Future<bool> verifyEmailOtp({
    required String email,
    required String otpCode,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.verifyEmail,
        data: {
          'email': email.trim(),
          'otpCode': otpCode.trim(),
        },
      );

      if (response.statusCode == 200) {
        _isLoading = false;
        notifyListeners();
        return true;
      }
      _errorMessage = 'Xác thực OTP thất bại.';
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return false;
  }

  /// Gửi lại mã OTP Email
  Future<bool> resendEmailOtp(String email) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.resendOtp,
        data: {
          'email': email.trim(),
          'otpChannel': 'EMAIL',
        },
      );

      if (response.statusCode == 200) {
        _isLoading = false;
        notifyListeners();
        return true;
      }
      _errorMessage = 'Không thể gửi lại mã OTP.';
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return false;
  }

  /// Quên mật khẩu (gửi OTP reset về email)
  Future<bool> forgotPassword(String email) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.forgotPassword,
        data: {'email': email.trim()},
      );

      if (response.statusCode == 200) {
        _isLoading = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return false;
  }

  /// Đặt lại mật khẩu mới bằng OTP email
  Future<bool> resetPassword({
    required String email,
    required String otpCode,
    required String newPassword,
    required String confirmNewPassword,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.resetPassword,
        data: {
          'email': email.trim(),
          'otpCode': otpCode.trim(),
          'newPassword': newPassword,
          'confirmNewPassword': confirmNewPassword,
        },
      );

      if (response.statusCode == 200) {
        _isLoading = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return false;
  }

  /// Đổi mật khẩu (hỗ trợ giữ đăng nhập hoặc đăng xuất các phiên)
  Future<({bool success, bool stayedSignedIn, String message})> changePassword({
    required String currentPassword,
    required String newPassword,
    required String confirmNewPassword,
    bool staySignedIn = true,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.post(
        ApiEndpoints.changePassword,
        data: {
          'currentPassword': currentPassword,
          'newPassword': newPassword,
          'confirmNewPassword': confirmNewPassword,
          'staySignedIn': staySignedIn,
        },
      );

      if (response.statusCode == 200) {
        final data = response.data is Map<String, dynamic>
            ? response.data as Map<String, dynamic>
            : <String, dynamic>{};
        final stayed = data['stayedSignedIn'] as bool? ?? staySignedIn;
        final newAccess = data['accessToken'] as String?;
        final newRefresh = data['refreshToken'] as String?;

        if (stayed) {
          if (newAccess != null && newAccess.isNotEmpty) {
            await _storage.saveAccessToken(newAccess);
          }
          if (newRefresh != null && newRefresh.isNotEmpty) {
            await _storage.saveRefreshToken(newRefresh);
          }
        } else {
          await _storage.clearAuthSession();
          _currentUser = null;
        }

        _isLoading = false;
        notifyListeners();
        return (
          success: true,
          stayedSignedIn: stayed,
          message: (data['message'] ?? 'Đổi mật khẩu thành công!').toString(),
        );
      }
      _errorMessage = 'Đổi mật khẩu thất bại.';
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return (
      success: false,
      stayedSignedIn: true,
      message: _errorMessage ?? 'Đổi mật khẩu thất bại.',
    );
  }

  /// Cập nhật thông tin tài khoản chung (Họ tên, SĐT, Ngày sinh, Giới tính) dùng chung cho cả 2 role
  Future<bool> updateAccountProfile({
    required String fullName,
    String? phoneNumber,
    String? dateOfBirth,
    String? gender,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _dio.put(
        ApiEndpoints.accountProfile,
        data: {
          'fullName': fullName.trim(),
          'phoneNumber':
              phoneNumber?.trim().isEmpty == true ? null : phoneNumber?.trim(),
          'dateOfBirth':
              dateOfBirth?.trim().isEmpty == true ? null : dateOfBirth?.trim(),
          'gender': genderToBackendInt(gender),
        },
      );

      if (response.statusCode == 200 && response.data != null) {
        _currentUser = UserAuthDto.fromJson(
          response.data as Map<String, dynamic>,
        );
        await _storage.saveCachedUser(jsonEncode(_currentUser!.toJson()));
        _isLoading = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return false;
  }

  /// Tải lại thông tin User hiện tại từ /api/account/profile
  Future<void> refreshAccountProfile() async {
    try {
      final response = await _dio.get(ApiEndpoints.accountProfile);
      if (response.statusCode == 200 && response.data != null) {
        _currentUser = UserAuthDto.fromJson(
          response.data as Map<String, dynamic>,
        );
        await _storage.saveCachedUser(jsonEncode(_currentUser!.toJson()));
        notifyListeners();
      }
    } catch (_) {}
  }

  static DioMediaType? _imageMediaTypeFor(String fileName) {
    final ext = fileName.contains('.') ? fileName.split('.').last.toLowerCase() : '';
    switch (ext) {
      case 'jpg':
      case 'jpeg':
        return DioMediaType('image', 'jpeg');
      case 'png':
        return DioMediaType('image', 'png');
      case 'webp':
        return DioMediaType('image', 'webp');
      default:
        return null;
    }
  }

  /// Tải ảnh đại diện dùng API AccountController (/api/account/avatar)
  Future<bool> uploadAccountAvatar(File imageFile) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final fileName = imageFile.path.split(Platform.pathSeparator).last;
      final mediaType = _imageMediaTypeFor(fileName);
      if (mediaType == null) {
        _errorMessage = 'Chỉ hỗ trợ ảnh JPG, PNG hoặc WEBP.';
        _isLoading = false;
        notifyListeners();
        return false;
      }
      if (imageFile.existsSync() && imageFile.lengthSync() > 2 * 1024 * 1024) {
        _errorMessage = 'Ảnh đại diện vượt quá giới hạn 2 MB.';
        _isLoading = false;
        notifyListeners();
        return false;
      }

      final formData = FormData.fromMap({
        'File': await MultipartFile.fromFile(
          imageFile.path,
          filename: fileName,
          contentType: mediaType,
        ),
      });

      final response = await _dio.post(
        ApiEndpoints.uploadAvatar,
        data: formData,
        options: Options(
          sendTimeout: const Duration(seconds: 30),
          receiveTimeout: const Duration(seconds: 30),
        ),
      );

      if (response.statusCode == 200) {
        final avatarUrl = (response.data is Map<String, dynamic>)
            ? (response.data['avatarUrl'] ?? response.data['AvatarUrl'])
                ?.toString()
            : null;
        if (_currentUser != null && avatarUrl != null && avatarUrl.isNotEmpty) {
          _currentUser = UserAuthDto(
            id: _currentUser!.id,
            username: _currentUser!.username,
            email: _currentUser!.email,
            fullName: _currentUser!.fullName,
            role: _currentUser!.role,
            accountStatus: _currentUser!.accountStatus,
            avatarUrl: avatarUrl,
            phoneNumber: _currentUser!.phoneNumber,
            dateOfBirth: _currentUser!.dateOfBirth,
            gender: _currentUser!.gender,
            isEmailVerified: _currentUser!.isEmailVerified,
          );
          await _storage.saveCachedUser(jsonEncode(_currentUser!.toJson()));
        }
        _isLoading = false;
        notifyListeners();
        return true;
      }
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return false;
  }

  /// Đồng bộ trạng thái khi refresh token thất bại (phiên hết hạn từ ApiClient)
  void handleSessionExpired() {
    if (_currentUser == null && !_isGuest) return;
    _currentUser = null;
    _isGuest = false;
    _errorMessage = 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    notifyListeners();
  }

  /// Đăng xuất & xóa Session (hỗ trợ đăng xuất thiết bị hiện tại hoặc tất cả thiết bị)
  Future<void> logout({bool allDevices = false}) async {
    // The device endpoint needs the still-authenticated session.
    final push = PushNotificationService.instance;
    push.clearSession();
    await push.unregisterDeviceToken(dio: _dio).timeout(const Duration(seconds: 5), onTimeout: () {});
    try {
      await _dio.post(
        allDevices ? ApiEndpoints.logoutAll : ApiEndpoints.logout,
      );
    } catch (_) {
      // Bỏ qua lỗi mạng khi đăng xuất cục bộ
    }
    try {
      await FirebaseGoogleAuthService.instance.signOut();
    } catch (_) {}
    await _storage.clearAuthSession();
    _currentUser = null;
    _isGuest = false;
    _errorMessage = null;
    notifyListeners();
  }
}
