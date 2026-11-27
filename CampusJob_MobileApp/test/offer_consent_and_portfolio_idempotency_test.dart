import 'dart:async';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/providers/profile_provider.dart';
import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';

class _StubAdapter implements HttpClientAdapter {
  _StubAdapter(this._handler);
  final Future<ResponseBody> Function(RequestOptions options) _handler;

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<List<int>>? requestStream,
    Future<void>? cancelFuture,
  ) =>
      _handler(options);

  @override
  void close({bool force = false}) {}
}

ResponseBody _jsonResponse(String body, {int statusCode = 200}) {
  return ResponseBody.fromString(
    body,
    statusCode,
    headers: {
      Headers.contentTypeHeader: [Headers.jsonContentType],
    },
  );
}

void main() {
  group('R09: Offer confirm impactVersion consent', () {
    test(
      'respondToOffer(accept: true) refuses without impactVersion and does not silently fetch offer detail',
      () async {
        final requestedPaths = <String>[];
        final dio = Dio();
        dio.httpClientAdapter = _StubAdapter((options) async {
          requestedPaths.add('${options.method} ${options.path}');
          return _jsonResponse('{}');
        });

        final provider = ApplicationProvider(dio: dio);
        final ok = await provider.respondToOffer(
          applicationId: 42,
          accept: true,
          impactVersionOverride: null,
        );

        expect(ok, isFalse);
        expect(requestedPaths, isEmpty);
        expect(provider.errorMessage, isNotNull);
      },
    );

    test(
      'respondToOffer(accept: true) sends supplied impactVersion and exposes code 3030 on 409 conflict',
      () async {
        RequestOptions? captured;
        final dio = Dio();
        dio.httpClientAdapter = _StubAdapter((options) async {
          captured = options;
          return _jsonResponse(
            '{"code": 3030, "message": "Offer conflict preview changed"}',
            statusCode: 409,
          );
        });

        final provider = ApplicationProvider(dio: dio);
        final ok = await provider.respondToOffer(
          applicationId: 42,
          accept: true,
          impactVersionOverride: 'v-stale-1',
        );

        expect(ok, isFalse);
        expect(captured?.method, 'POST');
        expect(captured?.data, {'impactVersion': 'v-stale-1'});
        expect(provider.lastErrorCode, 3030);
      },
    );
  });

  group('R10: ProfileProvider Idempotency-Key and _sessionEpoch', () {
    test(
      'addPortfolioLink sends Idempotency-Key header and preserves caller key on retry',
      () async {
        final capturedKeys = <String?>[];
        final dio = Dio();
        dio.httpClientAdapter = _StubAdapter((options) async {
          if (options.method == 'POST') {
            capturedKeys.add(options.headers['Idempotency-Key']?.toString());
            return _jsonResponse('{"id": 1}', statusCode: 201);
          }
          if (options.path.contains('skills')) {
            return _jsonResponse('[]');
          }
          return _jsonResponse('{"userId": "u1", "fullName": "Tester"}');
        });

        final provider = ProfileProvider(dio: dio);
        final ok1 = await provider.addPortfolioLink(
          url: 'https://github.com/example/project',
          caption: 'Demo',
        );
        final ok2 = await provider.addPortfolioLink(
          url: 'https://github.com/example/project',
          caption: 'Demo',
          idempotencyKey: 'fixed-retry-key-123',
        );

        expect(ok1, isTrue);
        expect(ok2, isTrue);
        expect(capturedKeys.length, 2);
        expect(capturedKeys[0], isNotNull);
        expect(capturedKeys[0]!.length, greaterThanOrEqualTo(32));
        expect(capturedKeys[1], 'fixed-retry-key-123');
      },
    );

    test(
      'clearState increments _sessionEpoch so stale fetchProfile cannot overwrite after account switch',
      () async {
        final firstCompleter = Completer<ResponseBody>();
        final dio = Dio();
        dio.httpClientAdapter = _StubAdapter((options) {
          if (options.path.contains('skills')) {
            return Future.value(_jsonResponse('[]'));
          }
          return firstCompleter.future;
        });

        final provider = ProfileProvider(dio: dio);
        final staleFetch = provider.fetchProfile();

        // Account A logs out before response returns
        provider.clearState();

        // Late response from Account A arrives
        firstCompleter.complete(
          _jsonResponse('{"userId": "user-a", "fullName": "Account A"}'),
        );
        await staleFetch;

        expect(provider.profile, isNull);
        expect(provider.isLoading, isFalse);
      },
    );
  });
}
