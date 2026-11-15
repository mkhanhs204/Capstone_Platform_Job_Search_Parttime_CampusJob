import 'dart:convert';
import 'package:flutter/foundation.dart';
import '../core/constants/api_endpoints.dart';
import '../core/network/api_client.dart';
import '../core/storage/secure_storage.dart';
import '../models/user_model.dart';

class AuthProvider extends ChangeNotifier {
  final ApiClient _apiClient = ApiClient();
  final SecureStorage _storage = SecureStorage();

  UserAuthDto? _currentUser;
  bool _isLoading = false;
  String? _errorMessage;

  UserAuthDto? get currentUser => _currentUser;
  bool get isAuthenticated => _currentUser != null;
  bool get isLoading => _isLoading;
  String? get errorMessage => _errorMessage;

  void stopLoading() {
    _isLoading = false;
    notifyListeners();
  }

  // Khôi phục phiên làm việc khi mở ứng dụng (có timeout an toàn không bao giờ treo)
  Future<void> tryAutoLogin() async {
    try {
      final token = await _storage.getAccessToken().timeout(
            const Duration(seconds: 2),
            onTimeout: () => null,
          );

      if (token == null || token.isEmpty) {
        return;
      }

      // Đọc thông tin người dùng lưu tạm
      final cachedUserStr = await _storage.getCachedUser().timeout(
            const Duration(seconds: 2),
            onTimeout: () => null,
          );
      if (cachedUserStr != null && cachedUserStr.isNotEmpty) {
        _currentUser = UserAuthDto.fromJson(jsonDecode(cachedUserStr));
        notifyListeners();
      }

      // Xác thực lại với backend (timeout tối đa 3 giây)
      final response = await _apiClient.dio.get(ApiEndpoints.me).timeout(
            const Duration(seconds: 3),
          );
      if (response.statusCode == 200 && response.data != null) {
        _currentUser = UserAuthDto.fromJson(response.data);
        await _storage.saveCachedUser(jsonEncode(_currentUser!.toJson()));
        notifyListeners();
      }
    } catch (_) {
      if (_currentUser == null) {
        await _storage.clearAuthSession();
      }
    }
  }

  // Đăng nhập tài khoản
  Future<bool> login({
    required String usernameOrEmail,
    required String password,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.post(
        ApiEndpoints.login,
        data: {
          'usernameOrEmail': usernameOrEmail.trim(),
          'password': password,
          'clientType': 'MOBILE',
        },
      );

      if (response.statusCode == 200 && response.data != null) {
        final result = AuthTokensResultDto.fromJson(response.data);
        await _storage.saveAccessToken(result.accessToken);
        if (result.refreshToken != null) {
          await _storage.saveRefreshToken(result.refreshToken!);
        }

        _currentUser = result.user;
        await _storage.saveCachedUser(jsonEncode(_currentUser!.toJson()));
        _isLoading = false;
        notifyListeners();
        return true;
      }

      _errorMessage = 'Đăng nhập không thành công.';
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return false;
  }

  // Đăng ký tài khoản Sinh viên
  Future<bool> registerJobSeeker({
    required String fullName,
    required String username,
    required String email,
    required String password,
    required String confirmPassword,
    String? phoneNumber,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.post(
        ApiEndpoints.register,
        data: {
          'fullName': fullName.trim(),
          'username': username.trim(),
          'email': email.trim(),
          'password': password,
          'confirmPassword': confirmPassword,
          'phoneNumber': phoneNumber?.trim(),
          'accountType': 'JOBSEEKER',
          'agreeTerms': true,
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

  // Quên mật khẩu
  Future<bool> forgotPassword(String email) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      await _apiClient.dio.post(
        ApiEndpoints.forgotPassword,
        data: {'email': email.trim()},
      );
      _isLoading = false;
      notifyListeners();
      return true;
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
      _isLoading = false;
      notifyListeners();
      return false;
    }
  }

  // Đổi mật khẩu kèm tùy chọn duy trì phiên đăng nhập hiện tại
  Future<({bool success, bool stayedSignedIn, String message})> changePassword({
    required String currentPassword,
    required String newPassword,
    required String confirmNewPassword,
    required bool staySignedIn,
  }) async {
    _isLoading = true;
    _errorMessage = null;
    notifyListeners();

    try {
      final response = await _apiClient.dio.post(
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
        final newAccessToken = data['accessToken'] as String?;
        final newRefreshToken = data['refreshToken'] as String?;
        final msg = (data['message'] as String?) ??
            (stayed
                ? 'Đổi mật khẩu thành công. Các phiên đăng nhập trên thiết bị khác đã được đăng xuất.'
                : 'Đổi mật khẩu thành công. Vui lòng đăng nhập lại.');

        if (stayed && newAccessToken != null && newAccessToken.isNotEmpty) {
          await _storage.saveAccessToken(newAccessToken);
          if (newRefreshToken != null && newRefreshToken.isNotEmpty) {
            await _storage.saveRefreshToken(newRefreshToken);
          }
          _isLoading = false;
          notifyListeners();
          return (success: true, stayedSignedIn: true, message: msg);
        } else {
          await logout();
          _isLoading = false;
          notifyListeners();
          return (success: true, stayedSignedIn: false, message: msg);
        }
      }

      _errorMessage = 'Đổi mật khẩu không thành công.';
    } catch (e) {
      _errorMessage = ApiClient.extractErrorMessage(e);
    }

    _isLoading = false;
    notifyListeners();
    return (
      success: false,
      stayedSignedIn: staySignedIn,
      message: _errorMessage ?? 'Đổi mật khẩu không thành công.',
    );
  }

  // Đăng xuất
  Future<void> logout() async {
    await _storage.clearAuthSession();
    _currentUser = null;
    notifyListeners();
  }
}
