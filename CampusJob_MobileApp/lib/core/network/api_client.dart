import 'dart:convert';
import 'package:dio/dio.dart';
import '../constants/api_endpoints.dart';
import '../storage/secure_storage.dart';
import 'error_localizer.dart';

class ApiClient {
  static final ApiClient _instance = ApiClient._internal();
  factory ApiClient() => _instance;

  late final Dio dio;
  final SecureStorage _storage = SecureStorage();

  ApiClient._internal() {
    dio = Dio(
      BaseOptions(
        baseUrl: ApiEndpoints.defaultBaseUrl,
        connectTimeout: const Duration(seconds: 10),
        receiveTimeout: const Duration(seconds: 30),
        sendTimeout: const Duration(seconds: 15),
        headers: {
          'Content-Type': 'application/json',
          'Accept': 'application/json',
        },
      ),
    );

    _initBaseUrl();
    _setupInterceptors();
  }

  Future<void> _initBaseUrl() async {
    try {
      final customUrl = await _storage.getBaseUrl();
      if (customUrl != null && customUrl.isNotEmpty) {
        dio.options.baseUrl = customUrl;
      }
    } catch (_) {}
  }

  void updateBaseUrl(String newUrl) {
    dio.options.baseUrl = newUrl;
    _storage.saveBaseUrl(newUrl);
  }

  static bool _shouldSkipAuthRefresh(String path) {
    final lower = path.toLowerCase();
    return lower.contains('/auth/login') ||
        lower.contains('/auth/register') ||
        lower.contains('/auth/refresh-token') ||
        lower.contains('/auth/google/') ||
        lower.contains('/auth/verify-email') ||
        lower.contains('/auth/resend-verification') ||
        lower.contains('/auth/forgot-password') ||
        lower.contains('/auth/reset-password');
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
    return ErrorLocalizer.localize(raw, appCode: appCode);
  }

  void _setupInterceptors() {
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) async {
          try {
            if (!options.headers.containsKey('Authorization') &&
                !_shouldSkipAuthRefresh(options.path)) {
              final token = await _storage.getAccessToken();
              if (token != null && token.isNotEmpty) {
                options.headers['Authorization'] = 'Bearer $token';
              }
            }
          } catch (_) {}
          return handler.next(options);
        },
        onError: (DioException error, handler) async {
          // Xử lý tự động refresh token khi gặp 401 (trừ các endpoint xác thực/đăng nhập)
          if (error.response?.statusCode == 401 &&
              !_shouldSkipAuthRefresh(error.requestOptions.path) &&
              error.requestOptions.extra['_authRetried'] != true) {
            String? newAccessToken;
            try {
              final refreshToken = await _storage.getRefreshToken();
              if (refreshToken != null && refreshToken.isNotEmpty) {
                final refreshResponse = await dio.post(
                  ApiEndpoints.refreshToken,
                  data: {'refreshToken': refreshToken},
                  options: Options(headers: {'Authorization': ''}),
                );

                if (refreshResponse.statusCode == 200 &&
                    refreshResponse.data != null) {
                  final body = _decodeErrorPayload(refreshResponse.data);
                  newAccessToken = body != null
                      ? _lookupCaseInsensitive(body, ['accessToken'])?.toString()
                      : null;
                  final newRefreshToken = body != null
                      ? _lookupCaseInsensitive(body, ['refreshToken'])?.toString()
                      : null;

                  if (newAccessToken != null && newAccessToken.isNotEmpty) {
                    await _storage.saveAccessToken(newAccessToken);
                    if (newRefreshToken != null && newRefreshToken.isNotEmpty) {
                      await _storage.saveRefreshToken(newRefreshToken);
                    }
                  }
                }
              }
            } catch (_) {
              // Chỉ xóa phiên khi bản thân refresh-token thất bại
              await _storage.clearAuthSession();
              return handler.next(error);
            }

            if (newAccessToken != null && newAccessToken.isNotEmpty) {
              try {
                // Retry request ban đầu với token mới (lỗi nghiệp vụ 4xx/5xx của request này không được xóa phiên)
                final opts = error.requestOptions;
                final retryHeaders = Map<String, dynamic>.from(opts.headers);
                retryHeaders['Authorization'] = 'Bearer $newAccessToken';
                final retryExtra = Map<String, dynamic>.from(opts.extra);
                retryExtra['_authRetried'] = true;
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
              }
            }
          }
          return handler.next(error);
        },
      ),
    );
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
            if (_shouldSkipAuthRefresh(error.requestOptions.path)) {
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
}
