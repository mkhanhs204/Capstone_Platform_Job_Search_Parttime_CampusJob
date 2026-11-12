import 'package:dio/dio.dart';
import '../constants/api_endpoints.dart';
import '../storage/secure_storage.dart';

class ApiClient {
  static final ApiClient _instance = ApiClient._internal();
  factory ApiClient() => _instance;

  late final Dio dio;
  final SecureStorage _storage = SecureStorage();

  ApiClient._internal() {
    dio = Dio(
      BaseOptions(
        baseUrl: ApiEndpoints.defaultBaseUrl,
        connectTimeout: const Duration(seconds: 5), // Giảm từ 15s xuống 5s để không bị treo lâu
        receiveTimeout: const Duration(seconds: 5),
        sendTimeout: const Duration(seconds: 5),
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

  void _setupInterceptors() {
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) async {
          try {
            final token = await _storage.getAccessToken();
            if (token != null && token.isNotEmpty) {
              options.headers['Authorization'] = 'Bearer $token';
            }
          } catch (_) {}
          return handler.next(options);
        },
        onError: (DioException error, handler) async {
          // Xử lý tự động refresh token khi gặp 401
          if (error.response?.statusCode == 401) {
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
                  final newAccessToken =
                      refreshResponse.data['accessToken'] as String?;
                  final newRefreshToken =
                      refreshResponse.data['refreshToken'] as String?;

                  if (newAccessToken != null) {
                    await _storage.saveAccessToken(newAccessToken);
                    if (newRefreshToken != null) {
                      await _storage.saveRefreshToken(newRefreshToken);
                    }

                    // Retry request ban đầu
                    final opts = error.requestOptions;
                    opts.headers['Authorization'] = 'Bearer $newAccessToken';
                    final cloneReq = await dio.request(
                      opts.path,
                      options: Options(
                        method: opts.method,
                        headers: opts.headers,
                      ),
                      data: opts.data,
                      queryParameters: opts.queryParameters,
                    );
                    return handler.resolve(cloneReq);
                  }
                }
              }
            } catch (_) {
              await _storage.clearAuthSession();
            }
          }
          return handler.next(error);
        },
      ),
    );
  }

  // Tiện ích lấy thông báo lỗi tiếng Việt
  static String extractErrorMessage(dynamic error) {
    if (error is DioException) {
      if (error.response != null && error.response?.data != null) {
        final data = error.response!.data;
        if (data is Map) {
          if (data['message'] != null) return data['message'].toString();
          if (data['detail'] != null) return data['detail'].toString();
          if (data['title'] != null) return data['title'].toString();
          if (data['errors'] != null && data['errors'] is Map) {
            final firstErrorList =
                (data['errors'] as Map).values.firstOrNull;
            if (firstErrorList is List && firstErrorList.isNotEmpty) {
              return firstErrorList.first.toString();
            }
          }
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
          if (code == 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
          if (code == 403) return 'Bạn không có quyền thực hiện chức năng này.';
          if (code == 404) return 'Không tìm thấy dữ liệu yêu cầu.';
          if (code == 500) return 'Máy chủ gặp sự cố nội bộ. Vui lòng thử lại sau.';
          return 'Yêu cầu không thành công (Mã lỗi: $code).';
        default:
          return 'Đã xảy ra lỗi mạng bất ngờ.';
      }
    }
    return error.toString();
  }
}
