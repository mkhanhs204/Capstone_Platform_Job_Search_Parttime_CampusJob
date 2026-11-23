import 'dart:io' show Platform;
import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:shared_preferences/shared_preferences.dart';

class SecureStorage {
  static final SecureStorage _instance = SecureStorage._internal();
  factory SecureStorage() => _instance;
  SecureStorage._internal();

  final FlutterSecureStorage _storage = const FlutterSecureStorage();

  static const String _keyAccessToken = 'cjs_mobile_access_token';
  static const String _keyRefreshToken = 'cjs_mobile_refresh_token';
  static const String _keyBaseUrl = 'cjs_mobile_base_url';
  static const String _keyUserJson = 'cjs_mobile_cached_user';

  // Dùng native SecureStorage (Keystore/Keychain) trên Android và iOS
  // Trên Windows Desktop / Web dùng SharedPreferences trực tiếp để đảm bảo ổn định 100%
  bool get _isMobileDevice {
    if (kIsWeb) return false;
    try {
      if (Platform.environment.containsKey('FLUTTER_TEST')) return false;
    } catch (_) {}
    return defaultTargetPlatform == TargetPlatform.android ||
        defaultTargetPlatform == TargetPlatform.iOS;
  }

  // Access Token
  Future<void> saveAccessToken(String token) async {
    if (_isMobileDevice) {
      try {
        await _storage.write(key: _keyAccessToken, value: token);
        // Xóa bản fallback plaintext cũ trong SharedPreferences nếu có
        try {
          final prefs = await SharedPreferences.getInstance();
          await prefs.remove(_keyAccessToken);
        } catch (_) {}
        return;
      } catch (_) {}
    }
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.setString(_keyAccessToken, token);
    } catch (e) {
      debugPrint('SecureStorage.saveAccessToken error: $e');
    }
  }

  Future<String?> getAccessToken() async {
    if (_isMobileDevice) {
      try {
        final val = await _storage.read(key: _keyAccessToken);
        if (val != null) return val;
      } catch (_) {}
    }
    try {
      final prefs = await SharedPreferences.getInstance();
      return prefs.getString(_keyAccessToken);
    } catch (_) {
      return null;
    }
  }

  // Refresh Token
  Future<void> saveRefreshToken(String token) async {
    if (_isMobileDevice) {
      try {
        await _storage.write(key: _keyRefreshToken, value: token);
        // Xóa bản fallback plaintext cũ trong SharedPreferences nếu có
        try {
          final prefs = await SharedPreferences.getInstance();
          await prefs.remove(_keyRefreshToken);
        } catch (_) {}
        return;
      } catch (_) {}
    }
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.setString(_keyRefreshToken, token);
    } catch (_) {}
  }

  Future<String?> getRefreshToken() async {
    if (_isMobileDevice) {
      try {
        final val = await _storage.read(key: _keyRefreshToken);
        if (val != null) return val;
      } catch (_) {}
    }
    try {
      final prefs = await SharedPreferences.getInstance();
      return prefs.getString(_keyRefreshToken);
    } catch (_) {
      return null;
    }
  }

  // Clear auth session
  Future<void> clearAuthSession() async {
    if (_isMobileDevice) {
      try {
        await _storage.delete(key: _keyAccessToken);
        await _storage.delete(key: _keyRefreshToken);
      } catch (_) {}
    }
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.remove(_keyAccessToken);
      await prefs.remove(_keyRefreshToken);
      await prefs.remove(_keyUserJson);
    } catch (_) {}
  }

  // Configurable Base URL
  Future<void> saveBaseUrl(String url) async {
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.setString(_keyBaseUrl, url);
    } catch (_) {}
  }

  Future<String?> getBaseUrl() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      return prefs.getString(_keyBaseUrl);
    } catch (_) {
      return null;
    }
  }

  // Cache user info JSON
  Future<void> saveCachedUser(String userJson) async {
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.setString(_keyUserJson, userJson);
    } catch (_) {}
  }

  Future<String?> getCachedUser() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      return prefs.getString(_keyUserJson);
    } catch (_) {
      return null;
    }
  }
}
