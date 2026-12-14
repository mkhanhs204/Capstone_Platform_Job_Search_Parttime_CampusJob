import 'package:campusjob_mobileapp/core/services/job_discovery_api.dart';
import 'package:campusjob_mobileapp/models/job_discovery_models.dart';
import 'package:campusjob_mobileapp/providers/job_map_discovery_provider.dart';
import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  late JobMapDiscoveryProvider map;
  late List<RequestOptions> calls;
  late Map<String, dynamic> result;
  late int status;

  setUp(() {
    calls = [];
    status = 200;
    result = {'latitude': 21.036789, 'longitude': 105.78321};
    final dio = Dio();
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) {
          calls.add(options);
          final response = Response(
            requestOptions: options,
            statusCode: status,
            data: calls.length == 1 ? result : <String, dynamic>{},
          );
          if (status != 200) {
            handler.reject(
              DioException(requestOptions: options, response: response),
            );
          } else {
            handler.resolve(response);
          }
        },
      ),
    );
    map = JobMapDiscoveryProvider(api: JobDiscoveryApi(dio: dio));
    addTearDown(map.dispose);
  });

  test(
    'home address posts JSON then searches around the returned pin',
    () async {
      await map.geocodeHomeAddress('  144 Xuan Thuy  ');
      expect(calls, hasLength(2));
      expect(calls.first.method, 'POST');
      expect(calls.first.path, '/locations/geocode');
      expect(calls.first.queryParameters, isEmpty);
      expect(calls.first.data, {'address': '144 Xuan Thuy'});
      expect(calls.last.path, '/job-discovery/search');
      expect(calls.last.data['radiusCenter']['latitude'], 21.03679);
      expect(calls.last.data['radiusCenter']['longitude'], 105.78321);
      expect(calls.last.data['radiusCenter']['radiusKm'], 3);
      expect(map.geoMode, JobDiscoveryGeoMode.radius);
      expect(map.originNotice, isNull);
      expect(map.searchError, isNull);
      expect(map.locatingOrigin, isFalse);
    },
  );

  for (final fallback in [true, false]) {
    test('rejects ${fallback ? "fallback" : "missing"} coordinates', () async {
      result = fallback ? {...result, 'isFallback': true} : {};
      await map.geocodeHomeAddress('Cau Giay');
      expect(map.homeOrigin, isNull);
      expect(map.originNotice, contains('tọa độ chính xác'));
      expect(calls, hasLength(1));
    });
  }

  for (final code in [400, 405, 500]) {
    test(
      'geocode HTTP $code distinguishes no match from service failure',
      () async {
        status = code;
        result = code == 400 ? {'code': 8002} : {};
        await map.geocodeHomeAddress('Cau Giay');
        expect(
          map.originNotice,
          contains(code == 400 ? 'Không tìm được' : 'Chưa thể tra cứu'),
        );
        expect(map.locatingOrigin, isFalse);
        expect(map.homeOrigin, isNull);
        expect(calls, hasLength(1));
      },
    );
  }
}
