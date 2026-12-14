import 'dart:async';
import 'package:campusjob_mobileapp/core/services/notification_session.dart';
import 'package:campusjob_mobileapp/providers/notification_provider.dart';
import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test(
    'FCM, SignalR and polling share one ID in every arrival order',
    () async {
      for (final ids in [
        ['185', 185, 185],
        [185, 185, '185'],
        [185, '185', 185],
      ]) {
        final session = NotificationSession('a');
        var shown = 0;
        await Future.wait(
          ids.map(
            (id) => session.display(
              id: id,
              show: () async {
                shown++;
              },
            ),
          ),
        );
        await session.display(
          id: 0,
          eventId: 'notification:185',
          show: () async {
            shown++;
          },
        );
        expect(shown, 1);
        await session.display(
          id: 186,
          show: () async {
            shown++;
          },
        );
        expect(shown, 2);
      }
    },
  );

  test(
    'deduplication also covers pending notifications and retries after a platform error',
    () async {
      final session = NotificationSession('a');
      final pending = Completer<void>();
      var shown = 0;
      final first = session.display(id: 185, show: () => pending.future);
      await session.display(
        id: '185',
        show: () async {
          shown++;
        },
      );
      expect(shown, 0);
      pending.complete();
      await first;
      await expectLater(
        session.display(
          id: 186,
          show: () async => throw StateError('plugin failed'),
        ),
        throwsStateError,
      );
      await session.display(
        id: 186,
        show: () async {
          shown++;
        },
      );
      expect(shown, 1);
    },
  );

  test(
    'a closed session or delayed event addressed to another user cannot display',
    () async {
      var shown = 0;
      Future<void> show() async {
        shown++;
      }

      final a = NotificationSession('a');
      await a.display(id: 185, recipient: 'a', show: show);
      a.close();
      await a.display(id: 186, show: show);
      final b = NotificationSession('b');
      await b.display(id: 185, recipient: 'a', show: show);
      expect(shown, 1);
      await b.display(id: 185, recipient: 'b', show: show);
      expect(shown, 2);
    },
  );

  test(
    'stable event fallback, no unidentified replay and bounded memory',
    () async {
      final session = NotificationSession('a');
      var shown = 0;
      Future<void> show() async {
        shown++;
      }

      await session.display(id: 0, show: show);
      await session.display(id: 0, eventId: 'event-a', show: show);
      await session.display(id: 0, eventId: 'event-a', show: show);
      expect(shown, 1);
      for (var i = 1; i <= 500; i++) {
        await session.display(id: i, show: show);
      }
      await session.display(id: 0, eventId: 'event-a', show: show);
      expect(shown, 502);
    },
  );

  test('a late inbox response cannot repopulate a cleared account', () async {
    final dio = Dio();
    final started = Completer<void>();
    final release = Completer<void>();
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) async {
          if (!started.isCompleted) started.complete();
          await release.future;
          handler.resolve(
            Response(
              requestOptions: options,
              statusCode: 200,
              data: {
                'items': [
                  {'id': 185, 'title': 'Private A', 'content': 'Old account'},
                ],
                'unreadCount': 1,
              },
            ),
          );
        },
      ),
    );
    final provider = NotificationProvider(dio: dio);
    final load = provider.fetchNotifications();
    await started.future;
    provider.clearState();
    release.complete();
    await load;
    expect(provider.notifications, isEmpty);
    expect(provider.unreadCount, 0);
    expect(provider.isLoading, isFalse);
    provider.dispose();
  });

  test(
    'duplicate SignalR messages add one inbox item even while the API is offline',
    () async {
      final dio = Dio();
      dio.interceptors.add(
        InterceptorsWrapper(
          onRequest: (options, handler) {
            handler.reject(DioException(requestOptions: options));
          },
        ),
      );
      final provider = NotificationProvider(dio: dio);
      for (var i = 0; i < 2; i++) {
        provider.handleIncomingRealtimeEvent({
          'id': 185,
          'message': 'Hello',
          'title': 'Offer',
        });
      }
      await Future<void>.delayed(Duration.zero);
      expect(provider.notifications.single.id, 185);
      expect(provider.unreadCount, 1);
      provider.dispose();
    },
  );
}
