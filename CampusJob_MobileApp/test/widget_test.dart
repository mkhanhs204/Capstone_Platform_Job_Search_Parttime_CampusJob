import 'package:flutter_test/flutter_test.dart';
import 'package:campusjob_mobileapp/main.dart';

void main() {
  testWidgets('App smoke test', (WidgetTester tester) async {
    await tester.pumpWidget(const CampusJobApp());
    // Chờ các timer timeout và animation khởi động hoàn tất
    await tester.pump(const Duration(seconds: 1));
    await tester.pump(const Duration(seconds: 3));
    await tester.pumpAndSettle();
    expect(find.byType(CampusJobApp), findsOneWidget);
  });
}
