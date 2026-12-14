import 'package:campusjob_mobileapp/core/constants/api_endpoints.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/screens/applications/application_detail_screen.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

class OfferFixture {
  final dio = Dio();
  final posts = <RequestOptions>[];
  int affected;
  bool stale;
  bool blocking;
  int revision = 1;
  int staleCode = 3030;
  final timing = <String, dynamic>{};

  OfferFixture({this.affected = 0, this.stale = false, this.blocking = false}) {
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (request, handler) {
          final offer = {
            'id': 118,
            'applicationId': 118,
            'jobId': 24,
            'jobType': 1,
            'status': 1,
            'jobTitle': 'Pha chế',
            'companyName': 'Campus Hub',
            'workDate': '2026-12-16',
            'startTime': '08:00:00',
            'endTime': '12:00:00',
            'appliedAtUtc': '2026-12-14T10:00:00Z',
          };
          Map<String, dynamic> conflict(int n) => {
            'applicationId': 119 + n,
            'jobId': 2 + n,
            'jobTitle': 'Trực quầy $n',
            'companyName': 'Doanh nghiệp $n',
            'workDate': '2026-12-16',
            'startTime': n == 5 ? '22:00:00' : '09:00:00',
            'endTime': n == 5 ? '06:00:00' : '13:00:00',
            if (n == 5) ...{
              'recurringDaysOfWeek': '[1,3,5]',
              'recurringStartDate': '2026-12-16',
              'recurringEndDate': '2026-12-31',
            },
            'status': n.isEven ? 1 : 0,
            'resultingStatus': n.isEven ? 5 : 7,
          };
          dynamic data = {
            'items': [],
            'totalCount': 0,
            'pageNumber': 1,
            'pageSize': 10,
          };
          if (request.path == ApiEndpoints.applicationDetail(118)) {
            data = {
              ...offer,
              if (posts.isNotEmpty && !stale && revision == 1) 'status': 2,
            };
          } else if (request.path == ApiEndpoints.offerDetail(118)) {
            data = {
              ...offer,
              'canConfirm': true,
              'canDecline': true,
              ...timing,
              'impact': {
                'impactVersion': 'version-$revision',
                'affectedApplications': List.generate(affected, conflict),
                'blockingConfirmedApplications': [
                  if (blocking)
                    {...conflict(8), 'status': 2, 'resultingStatus': null},
                ],
              },
            };
          } else if (request.method == 'POST') {
            posts.add(request);
            if (stale) {
              stale = false;
              revision++;
              affected++;
              handler.reject(
                DioException.badResponse(
                  statusCode: 409,
                  requestOptions: request,
                  response: Response(
                    requestOptions: request,
                    statusCode: 409,
                    data: {'code': staleCode, 'message': 'Offer changed'},
                  ),
                ),
              );
              return;
            }
          }
          handler.resolve(
            Response(requestOptions: request, statusCode: 200, data: data),
          );
        },
      ),
    );
  }

  Future<void> open(WidgetTester t) async {
    await t.binding.setSurfaceSize(const Size(390, 780));
    addTearDown(() => t.binding.setSurfaceSize(null));
    await t.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => ApplicationProvider(dio: dio),
        child: const MaterialApp(
          home: ApplicationDetailScreen(applicationId: 118),
        ),
      ),
    );
    await t.pumpAndSettle();
  }
}

Future<void> press(WidgetTester t, Finder f) async {
  await t.ensureVisible(f);
  await t.pumpAndSettle();
  await t.tap(f);
  await t.pumpAndSettle();
}

void main() {
  final dialog = find.byType(AlertDialog);
  final confirm = find.widgetWithText(ElevatedButton, 'Đồng ý');
  final accept = find.text('Đồng ý nhận ca');
  final check = find.byType(CheckboxListTile);
  testWidgets('A-H9 at recruitment cutoff blocks acceptance, keeps decline', (
    t,
  ) async {
    final f = OfferFixture(affected: 1);
    f.timing.addAll({
      'serverTimeUtc': '2026-12-14T11:36:00Z',
      'recruitmentExpiresAtUtc': '2026-12-14T11:36:00Z',
      'effectiveDeadlineUtc': '2026-12-14T23:12:40Z',
    });
    await f.open(t);
    expect(find.textContaining('Tin đã hết hạn tuyển'), findsOneWidget);
    expect(find.textContaining('06:12 · 15/12/2026'), findsOneWidget);
    expect(find.textContaining('Nếu nhận việc'), findsNothing);
    expect(
      t
          .widget<ElevatedButton>(
            find.widgetWithText(ElevatedButton, 'Đồng ý nhận ca'),
          )
          .onPressed,
      isNull,
    );
    await press(t, find.text('Từ chối'));
    await press(t, find.descendant(of: dialog, matching: find.text('Từ chối')));
    expect(f.posts.single.path, ApiEndpoints.declineOffer(118));
  });

  testWidgets('A-H9 resumed dialog cannot submit after recruitment ends', (
    t,
  ) async {
    final f = OfferFixture();
    f.timing.addAll({
      'serverTimeUtc': '2026-12-14T11:35:00Z',
      'recruitmentExpiresAtUtc': '2026-12-14T11:36:00Z',
      'effectiveDeadlineUtc': '2026-12-14T23:12:40Z',
    });
    await f.open(t);
    await press(t, accept);
    expect(confirm, findsOneWidget);
    t.binding.handleAppLifecycleStateChanged(AppLifecycleState.inactive);
    f.timing['serverTimeUtc'] = '2026-12-14T11:37:00Z';
    t.binding.handleAppLifecycleStateChanged(AppLifecycleState.resumed);
    await t.pumpAndSettle();
    expect(confirm, findsNothing);
    expect(
      find.descendant(
        of: dialog,
        matching: find.textContaining('Tin đã hết hạn tuyển'),
      ),
      findsOneWidget,
    );
    await press(t, find.text('Xem lại'));
    expect(
      t
          .widget<OutlinedButton>(
            find.widgetWithText(OutlinedButton, 'Từ chối'),
          )
          .onPressed,
      isNotNull,
    );
    expect(f.posts, isEmpty);
  });

  testWidgets(
    'A-H9 3035 refreshes permissions without sending a second confirmation',
    (t) async {
      final f = OfferFixture(stale: true)..staleCode = 3035;
      f.timing.addAll({
        'serverTimeUtc': '2026-12-14T10:00:00Z',
        'recruitmentExpiresAtUtc': '2026-12-14T11:36:00Z',
        'effectiveDeadlineUtc': '2026-12-14T23:12:40Z',
      });
      await f.open(t);
      expect(find.textContaining('18:36 · 14/12/2026'), findsOneWidget);
      await press(t, accept);
      f.timing.addAll({
        'canConfirm': false,
        'confirmBlockedReason': 'JOB_CLOSED',
      });
      await press(t, confirm);
      expect(find.textContaining('đã đóng tin'), findsOneWidget);
      expect(f.posts, hasLength(1));
      expect(
        t
            .widget<OutlinedButton>(
              find.widgetWithText(OutlinedButton, 'Từ chối'),
            )
            .onPressed,
        isNotNull,
      );
    },
  );

  testWidgets('A-H9 response cutoff takes precedence over an expired posting', (
    t,
  ) async {
    final f = OfferFixture();
    f.timing.addAll({
      'serverTimeUtc': '2026-12-14T23:12:40Z',
      'effectiveDeadlineUtc': '2026-12-14T23:12:40Z',
      'confirmBlockedReason': 'JOB_EXPIRED',
    });
    await f.open(t);
    expect(find.textContaining('Lời mời đã hết hạn phản hồi'), findsOneWidget);
    expect(
      t
          .widget<OutlinedButton>(
            find.widgetWithText(OutlinedButton, 'Từ chối'),
          )
          .onPressed,
      isNull,
    );
    expect(
      t
          .widget<ElevatedButton>(
            find.widgetWithText(ElevatedButton, 'Đồng ý nhận ca'),
          )
          .onPressed,
      isNull,
    );
    expect(f.posts, isEmpty);
  });
  testWidgets(
    'six conflicts: all rows, company, hours, status and consent before POST',
    (t) async {
      final f = OfferFixture(affected: 6);
      await f.open(t);
      await press(t, accept);
      Finder inDialog(String text) =>
          find.descendant(of: dialog, matching: find.textContaining(text));
      for (final label in [
        '#119',
        '09:00 - 13:00',
        'Doanh nghiệp 5',
        '#124',
        'Trực quầy 5',
        'T2, T4, T6',
        '22:00 - 06:00 (hôm sau)',
        'Hủy do trùng ca',
        'Đã rút đơn',
        '16/12/2026',
      ]) {
        expect(inDialog(label), findsWidgets);
      }
      expect(t.widget<ElevatedButton>(confirm).onPressed, isNull);
      expect(f.posts, isEmpty);
      await press(t, check);
      await press(t, confirm);
      expect(f.posts.single.data, {'impactVersion': 'version-1'});
      expect(t.takeException(), isNull);
    },
  );
  testWidgets('409/3030 reloads impact and requires a fresh acknowledgement', (
    t,
  ) async {
    final f = OfferFixture(affected: 1, stale: true);
    await f.open(t);
    await press(t, accept);
    await press(t, check);
    await press(t, confirm);
    expect(f.posts.single.data, {'impactVersion': 'version-1'});
    expect(
      find.textContaining('Danh sách trùng lịch đã thay đổi'),
      findsOneWidget,
    );
    await t.pump(const Duration(seconds: 5));
    await t.pumpAndSettle();
    await press(t, accept);
    expect(t.widget<CheckboxListTile>(check).value, isFalse);
    expect(t.widget<ElevatedButton>(confirm).onPressed, isNull);
    expect(
      find.descendant(of: dialog, matching: find.textContaining('#120')),
      findsOneWidget,
    );
    await press(t, check);
    await press(t, confirm);
    expect(f.posts.last.data, {'impactVersion': 'version-2'});
    expect(f.posts, hasLength(2));
  });
  testWidgets(
    'backing out never submits or carries consent into the next dialog',
    (t) async {
      final f = OfferFixture(affected: 1);
      await f.open(t);
      await press(t, accept);
      await press(t, check);
      await press(t, find.text('Xem lại'));
      expect(f.posts, isEmpty);
      await press(t, accept);
      expect(t.widget<CheckboxListTile>(check).value, isFalse);
      expect(t.widget<ElevatedButton>(confirm).onPressed, isNull);
    },
  );
  testWidgets('clean confirmation requires no checkbox', (t) async {
    final f = OfferFixture();
    await f.open(t);
    await press(t, accept);
    expect(check, findsNothing);
    await press(t, confirm);
    expect(f.posts.single.path, ApiEndpoints.confirmOffer(118));
  });
  testWidgets(
    'confirmed conflicts block acceptance, decline remains independent',
    (t) async {
      final f = OfferFixture(blocking: true);
      await f.open(t);
      expect(
        t
            .widget<ElevatedButton>(
              find.widgetWithText(ElevatedButton, 'Đồng ý nhận ca'),
            )
            .onPressed,
        isNull,
      );
      await press(t, find.text('Từ chối'));
      expect(check, findsNothing);
      await press(
        t,
        find.descendant(of: dialog, matching: find.text('Từ chối')),
      );
      expect(f.posts.single.path, ApiEndpoints.declineOffer(118));
    },
  );
}
