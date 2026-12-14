import 'package:dio/dio.dart';

/// Follow the API's paging metadata, including endpoints using "page" instead
/// of "pageNumber". A bare array is an unpaged response.
Future<List<T>?> readPagedItems<T>({
  required Dio dio,
  required String path,
  required T Function(Map<String, dynamic>) parse,
  required int Function(T) id,
  required bool Function() current,
  Map<String, dynamic> filters = const {},
  String pageKey = 'pageNumber',
  int pageSize = 50,
}) async {
  final rows = <int, T>{};
  for (var page = 1; current(); page++) {
    final response = await dio.get(
      path,
      queryParameters: {...filters, pageKey: page, 'pageSize': pageSize},
    );
    if (!current()) return null;
    final raw = response.data;
    final meta = raw is Map ? raw : null;
    final items = meta == null ? raw : meta['items'];
    if (response.statusCode != 200 ||
        items is! List ||
        (meta?['pageNumber'] != null && meta?['pageNumber'] != page)) {
      throw const FormatException('Trang dữ liệu không hợp lệ.');
    }
    final previousCount = rows.length;
    for (final entry in items) {
      final item = parse(entry as Map<String, dynamic>);
      rows[id(item)] = item;
    }
    final pages = meta?['totalPages'] as int?;
    final total = meta?['totalCount'] as int?;
    final size = meta?['pageSize'] as int? ?? pageSize;
    final more =
        meta?['hasNextPage'] as bool? ??
        (pages != null ? page < pages : total != null && page * size < total);
    if (!more || items.isEmpty) return rows.values.toList();
    if (rows.length == previousCount) {
      throw const FormatException('Trang dữ liệu bị lặp.');
    }
  }
  return null;
}
