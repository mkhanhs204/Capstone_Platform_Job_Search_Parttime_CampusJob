import 'package:campusjob_mobileapp/core/constants/api_endpoints.dart';
import 'package:campusjob_mobileapp/core/services/shift_pair_api.dart';
import 'package:campusjob_mobileapp/providers/application_provider.dart';
import 'package:campusjob_mobileapp/providers/shift_pair_provider.dart';
import 'package:campusjob_mobileapp/screens/applications/application_detail_screen.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';

import 'offer_impact_screen_test.dart' show OfferFixture, press;

void main() {
  const commitment =
      'Bạn sẽ làm T2, T4 đến hết 31/03/2027, tổng 4 giờ mỗi tuần.';

  Future<List<RequestOptions>> open(
      WidgetTester tester, OfferFixture offer) async {
    offer.timing.addAll({
      'jobRecurringShiftId': 4,
      'recurringDaysOfWeek': '[1,3]',
      'recurringEndDate': '2027-03-31',
      'startTime': '08:00:00',
      'endTime': '10:00:00',
    });
    final calls = <RequestOptions>[];
    final dio = Dio();
    dio.interceptors.add(InterceptorsWrapper(onRequest: (options, handler) {
      calls.add(options);
      handler.resolve(
          Response(requestOptions: options, statusCode: 200, data: {
        'applicationId': 118,
        'role': 'SECONDARY',
        'pairs': [
          // Trả lời xong thì không còn hai lời mời cùng lúc.
          if (offer.posts.isEmpty)
            {
              'pairId': 5,
              'situation': 'BOTH_OFFERED',
              'otherApplicationId': 100,
              'otherJobTitle': 'Phục vụ',
              'otherStatus': 'OFFERED',
              'isPrimary': false,
            },
        ],
      }));
    }));

    await tester.binding.setSurfaceSize(const Size(390, 900));
    addTearDown(() => tester.binding.setSurfaceSize(null));
    await tester.pumpWidget(MultiProvider(
      providers: [
        ChangeNotifierProvider(
            create: (_) => ApplicationProvider(dio: offer.dio)),
        ChangeNotifierProvider(
            create: (_) => ShiftPairProvider(api: ShiftPairApi(dio: dio))),
      ],
      child: const MaterialApp(
          home: ApplicationDetailScreen(applicationId: 118)),
    ));
    await tester.pumpAndSettle();
    return calls;
  }

  testWidgets('cam kết hằng tuần hiện trước khi nhận, nhận xong đọc lại cặp ca',
      (tester) async {
    final offer = OfferFixture();
    final calls = await open(tester, offer);
    expect(calls.single.path, ApiEndpoints.offerPairContext(118));
    expect(find.textContaining('lời mời cho cả hai ca'), findsOneWidget);
    expect(find.text(commitment), findsOneWidget);
    expect(find.byKey(const Key('offer-replan')), findsOneWidget);

    await press(tester, find.text('Đồng ý nhận ca'));
    expect(find.byKey(const Key('weekly-offer-commitment-dialog')),
        findsOneWidget);
    await press(tester, find.widgetWithText(ElevatedButton, 'Đồng ý'));

    expect(offer.posts.single.path, ApiEndpoints.confirmOffer(118));
    expect(calls, hasLength(2));
    expect(find.textContaining('lời mời cho cả hai ca'), findsNothing);
  });

  testWidgets('từ chối ca 2 thì nói rõ không ứng tuyển lại được',
      (tester) async {
    await open(tester, OfferFixture());
    await press(tester, find.text('Từ chối'));
    expect(
        find.text(
            'Bạn sẽ không ứng tuyển lại được đúng ca này. Đơn ca 1 không bị ảnh hưởng.'),
        findsOneWidget);
    expect(find.byKey(const Key('weekly-offer-commitment-dialog')),
        findsNothing);
  });
}
