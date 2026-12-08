import 'dart:async';
import 'dart:convert';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart' show VoidCallback, kReleaseMode;
import '../constants/api_endpoints.dart';
import '../storage/secure_storage.dart';
import 'api_error_messages.dart';
import 'error_localizer.dart';

class ApiClient {
  static final ApiClient _instance = ApiClient._internal();
  factory ApiClient() => _instance;

  late final Dio dio;
  final SecureStorage _storage = SecureStorage();
  Completer<String?>? _refreshCompleter;
  String? _refreshingForToken;
  String? _lastRefreshedFromToken;
  String? _lastRefreshedToToken;
  VoidCallback? onSessionExpired;

  ApiClient._internal() {
    dio = Dio(
      BaseOptions(
        baseUrl: ApiEndpoints.defaultBaseUrl,
        connectTimeout: const Duration(seconds: 15),
        receiveTimeout: const Duration(seconds: 30),
        sendTimeout: const Duration(seconds: 15),
        headers: {
          'Content-Type': 'application/json',
          'Accept': 'application/json',
        },
      ),
    );

    _setupInterceptors();
  }

  /// Khởi tạo Base URL đã lưu trước khi ứng dụng gửi request đầu tiên.
  Future<void> init() async {
    try {
      final customUrl = await _storage.getBaseUrl();
      if (customUrl != null && customUrl.isNotEmpty) {
        final isLocalDevUrl = customUrl.contains('10.0.2.2') ||
            customUrl.contains('localhost') ||
            customUrl.contains('127.0.0.1');
        if (!kReleaseMode || !isLocalDevUrl) {
          dio.options.baseUrl = customUrl;
        }
      }
    } catch (_) {}
  }

  void updateBaseUrl(String newUrl) {
    dio.options.baseUrl = newUrl;
    _storage.saveBaseUrl(newUrl);
  }

  Future<String?> getAccessToken() => _storage.getAccessToken();

  /// Các endpoint công khai không cần gắn header Authorization: Bearer.
  /// Lưu ý: /auth/logout và /auth/logout-all BẮT BUỘC phải gửi Bearer token để server thu hồi phiên Redis!
  static bool shouldSkipAuthHeader(String path) {
    final lower = path.toLowerCase();
    return lower.contains('/auth/login') ||
        lower.contains('/auth/register') ||
        lower.contains('/auth/refresh-token') ||
        lower.contains('/auth/google/') ||
        lower.contains('/auth/verify-email') ||
        lower.contains('/auth/resend-otp') ||
        lower.contains('/auth/forgot-password') ||
        lower.contains('/auth/reset-password');
  }

  /// Các endpoint không nên tự động gọi refresh-token khi gặp 401 (tránh vòng lặp hoặc refresh khi đang đăng xuất).
  static bool shouldSkipAuthRefresh(String path) {
    final lower = path.toLowerCase();
    return shouldSkipAuthHeader(path) ||
        lower.contains('/auth/logout') ||
        lower.contains('/auth/logout-all');
  }

  /// Trả về true nếu lỗi khi gọi /auth/refresh-token là lỗi mạng/server tạm thời
  /// (KHÔNG được xóa SecureStorage hoặc ép đăng xuất người dùng).
  static bool isTransientRefreshError(Object error) {
    if (error is! DioException) return true;
    final status = error.response?.statusCode;
    if (status == 401 || status == 403) return false;
    return true;
  }

  static dynamic _lookupCaseInsensitive(Map map, List<String> candidates) {
    final lowerTargets = candidates.map((e) => e.toLowerCase()).toSet();
    for (final entry in map.entries) {
      if (lowerTargets.contains(entry.key.toString().toLowerCase())) {
        if (entry.value != null) return entry.value;
      }
    }
    return null;
  }

  static Map<dynamic, dynamic>? _decodeErrorPayload(dynamic data) {
    if (data is Map) return data;
    if (data is String) {
      final trimmed = data.trim();
      if (trimmed.startsWith('{') && trimmed.endsWith('}')) {
        try {
          final decoded = jsonDecode(trimmed);
          if (decoded is Map) return decoded;
        } catch (_) {}
      }
    }
    return null;
  }

  static String _localizeBackendErrorMessage(String raw, {int? appCode}) {
    final fromShared = ApiErrorMessages.localize(raw, appCode: appCode);
    return ErrorLocalizer.localize(fromShared, appCode: appCode);
  }

  Future<String?> _refreshAccessToken(String expectedToken) async {
    if (_refreshCompleter != null) {
      if (_refreshingForToken == expectedToken) {
        return _refreshCompleter!.future;
      }
      return null;
    }

    final completer = Completer<String?>();
    _refreshCompleter = completer;
    _refreshingForToken = expectedToken;

    try {
      final refreshToken = await _storage.getRefreshToken();
      if (refreshToken == null || refreshToken.isEmpty) {
        if (await _storage.getAccessToken() == expectedToken) {
          await _storage.clearAuthSession();
          onSessionExpired?.call();
        }
        completer.complete(null);
        return null;
      }

      final refreshResponse = await dio.post(
        ApiEndpoints.refreshToken,
        data: {'refreshToken': refreshToken},
        options: Options(headers: {'Authorization': ''}),
      );

      if (refreshResponse.statusCode == 200 && refreshResponse.data != null) {
        final body = _decodeErrorPayload(refreshResponse.data);
        final newAccessToken = body != null
            ? _lookupCaseInsensitive(body, ['accessToken'])?.toString()
            : null;
        final newRefreshToken = body != null
            ? _lookupCaseInsensitive(body, ['refreshToken'])?.toString()
            : null;

        if (newAccessToken != null && newAccessToken.isNotEmpty) {
          // Bảo vệ trước race condition: nếu người dùng vừa đăng xuất hoặc đổi tài khoản trong lúc refresh thì không ghi đè
          if (await _storage.getAccessToken() != expectedToken) {
            completer.complete(null);
            return null;
          }
          _lastRefreshedFromToken = expectedToken;
          _lastRefreshedToToken = newAccessToken;
          await _storage.saveAccessToken(newAccessToken);
          if (newRefreshToken != null && newRefreshToken.isNotEmpty) {
            await _storage.saveRefreshToken(newRefreshToken);
          }
          completer.complete(newAccessToken);
          return newAccessToken;
        }
      }

      if (await _storage.getAccessToken() == expectedToken) {
        await _storage.clearAuthSession();
        onSessionExpired?.call();
      }
      completer.complete(null);
      return null;
    } catch (e) {
      // Chỉ xóa phiên và ép đăng xuất khi server từ chối rõ ràng (401/403).
      // Lỗi mạng tạm thời (timeout, mất mạng, 5xx) KHÔNG được xóa SecureStorage!
      if (!isTransientRefreshError(e) &&
          await _storage.getAccessToken() == expectedToken) {
        await _storage.clearAuthSession();
        onSessionExpired?.call();
      }
      if (!completer.isCompleted) completer.complete(null);
      return null;
    } finally {
      _refreshCompleter = null;
      _refreshingForToken = null;
    }
  }

  void _setupInterceptors() {
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) async {
          try {
            if (!options.headers.containsKey('Authorization') &&
                !shouldSkipAuthHeader(options.path)) {
              final token = await _storage.getAccessToken();
              if (token != null && token.isNotEmpty) {
                options.headers['Authorization'] = 'Bearer $token';
              }
            }
          } catch (_) {}
          return handler.next(options);
        },
        onError: (DioException error, handler) async {
          final alreadyRetried = error.requestOptions.extra['_retry'] == true;
          // Xử lý tự động refresh token một lần duy nhất (single-flight) khi gặp 401
          if (error.response?.statusCode == 401 &&
              !alreadyRetried &&
              !shouldSkipAuthRefresh(error.requestOptions.path)) {
            final authHeader =
                error.requestOptions.headers['Authorization']?.toString() ?? '';
            final sentToken = authHeader.startsWith('Bearer ')
                ? authHeader.substring(7).trim()
                : '';

            // Request khách (không gửi Bearer token) không kích hoạt refresh
            if (sentToken.isEmpty) {
              return handler.next(error);
            }

            final currentToken = await _storage.getAccessToken();
            String? tokenForRetry;

            if (currentToken == null || currentToken.isEmpty) {
              // Người dùng đã đăng xuất trước khi response 401 trả về -> bỏ qua, không gọi onSessionExpired
              return handler.next(error);
            } else if (currentToken != sentToken) {
              // Nếu một request song song vừa xoay vòng đúng phiên này, dùng ngay token mới để retry
              if (_lastRefreshedFromToken == sentToken &&
                  _lastRefreshedToToken == currentToken) {
                tokenForRetry = currentToken;
              } else {
                // Đã đổi sang phiên/tài khoản khác -> tuyệt đối không replay chéo tài khoản
                return handler.next(error);
              }
            } else {
              tokenForRetry = await _refreshAccessToken(sentToken);
            }

            if (tokenForRetry != null && tokenForRetry.isNotEmpty) {
              try {
                final opts = error.requestOptions;
                final retryHeaders = Map<String, dynamic>.from(opts.headers);
                retryHeaders['Authorization'] = 'Bearer $tokenForRetry';
                final retryExtra = Map<String, dynamic>.from(opts.extra);
                retryExtra['_retry'] = true;

                final cloneReq = await dio.request(
                  opts.path,
                  options: Options(
                    method: opts.method,
                    headers: retryHeaders,
                    extra: retryExtra,
                    contentType: opts.contentType,
                    responseType: opts.responseType,
                    listFormat: opts.listFormat,
                  ),
                  data: opts.data,
                  queryParameters: opts.queryParameters,
                );
                return handler.resolve(cloneReq);
              } on DioException catch (retryError) {
                return handler.next(retryError);
              } catch (_) {
                // Fall through to original error
              }
            }
          }
          return handler.next(error);
        },
      ),
    );
  }

  /// Trích xuất mã lỗi ứng dụng (code) từ response Backend nếu có.
  static int? extractErrorCode(dynamic error) {
    if (error is DioException) {
      final dataMap = _decodeErrorPayload(error.response?.data);
      if (dataMap != null) {
        final rawAppCode = _lookupCaseInsensitive(dataMap, ['code']);
        return rawAppCode is num
            ? rawAppCode.toInt()
            : int.tryParse(rawAppCode?.toString() ?? '');
      }
    }
    return null;
  }

  /// Trích xuất thông báo lỗi dễ hiểu từ response Backend (PascalCase hoặc camelCase).
  static String extractErrorMessage(dynamic error) {
    if (error is DioException) {
      final dataMap = _decodeErrorPayload(error.response?.data);
      if (dataMap != null) {
        final rawAppCode = _lookupCaseInsensitive(dataMap, ['code']);
        final appCode = rawAppCode is num
            ? rawAppCode.toInt()
            : int.tryParse(rawAppCode?.toString() ?? '');

        final errorsObj = _lookupCaseInsensitive(dataMap, ['errors']);
        if (errorsObj is Map && errorsObj.values.isNotEmpty) {
          final firstErrorList = errorsObj.values.firstOrNull;
          if (firstErrorList is List && firstErrorList.isNotEmpty) {
            return _localizeBackendErrorMessage(
              firstErrorList.first.toString(),
              appCode: appCode,
            );
          }
        }

        final message = _lookupCaseInsensitive(dataMap, ['message', 'detail']);
        if (message != null && message.toString().trim().isNotEmpty) {
          return _localizeBackendErrorMessage(
            message.toString(),
            appCode: appCode,
          );
        }

        final title = _lookupCaseInsensitive(dataMap, ['title']);
        if (title != null && title.toString().trim().isNotEmpty) {
          return _localizeBackendErrorMessage(
            title.toString(),
            appCode: appCode,
          );
        }
      }

      switch (error.type) {
        case DioExceptionType.connectionTimeout:
        case DioExceptionType.sendTimeout:
        case DioExceptionType.receiveTimeout:
          return 'Kết nối mạng quá thời hạn. Vui lòng kiểm tra lại kết nối internet.';
        case DioExceptionType.connectionError:
          return 'Không thể kết nối đến máy chủ. Vui lòng kiểm tra địa chỉ API Backend.';
        case DioExceptionType.badResponse:
          final code = error.response?.statusCode;
          if (code == 401) {
            if (shouldSkipAuthRefresh(error.requestOptions.path)) {
              return 'Tài khoản hoặc mật khẩu không chính xác.';
            }
            return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
          }
          if (code == 400) return 'Dữ liệu gửi lên không hợp lệ. Vui lòng kiểm tra lại.';
          if (code == 403) return 'Bạn không có quyền thực hiện chức năng này.';
          if (code == 404) return 'Không tìm thấy dữ liệu yêu cầu.';
          if (code == 409) return 'Dữ liệu đang bị xung đột hoặc vừa thay đổi. Vui lòng tải lại.';
          if (code == 429) return 'Bạn thao tác quá nhanh. Vui lòng chờ một lát rồi thử lại.';
          if (code == 500) return 'Máy chủ gặp sự cố nội bộ. Vui lòng thử lại sau.';
          return 'Yêu cầu không thành công (Mã lỗi: $code).';
        default:
          return 'Đã xảy ra lỗi mạng bất ngờ. Vui lòng thử lại.';
      }
    }
    return ErrorLocalizer.localize(error.toString());
  }

  /// Chuẩn hóa đường dẫn media tương đối (/uploads/...) thành URL đầy đủ theo baseUrl hiện tại.
  static String resolveMediaUrl(String raw) {
    final trimmed = raw.trim();
    if (trimmed.isEmpty) return trimmed;
    if (trimmed.startsWith('http://') || trimmed.startsWith('https://')) {
      return trimmed;
    }
    final base = ApiClient().dio.options.baseUrl;
    final uri = Uri.tryParse(base);
    if (uri != null && uri.hasScheme && uri.host.isNotEmpty) {
      final portPart = uri.hasPort ? ':${uri.port}' : '';
      final prefix = trimmed.startsWith('/') ? '' : '/';
      return '${uri.scheme}://${uri.host}$portPart$prefix$trimmed';
    }
    return trimmed;
  }
}