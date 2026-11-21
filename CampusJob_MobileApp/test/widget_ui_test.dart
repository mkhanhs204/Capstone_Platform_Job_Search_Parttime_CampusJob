import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:campusjob_mobileapp/models/job_model.dart';
import 'package:campusjob_mobileapp/models/shift_model.dart';
import 'package:campusjob_mobileapp/models/schedule_model.dart';
import 'package:campusjob_mobileapp/widgets/status_badge.dart';
import 'package:campusjob_mobileapp/widgets/empty_state.dart';
import 'package:campusjob_mobileapp/widgets/shift_card.dart';
import 'package:campusjob_mobileapp/widgets/job_card.dart';
import 'package:campusjob_mobileapp/widgets/touch_schedule_grid.dart';
import 'package:campusjob_mobileapp/widgets/custom_text_field.dart';

void main() {
  Widget createTestWidget(Widget child) {
    return MaterialApp(
      home: Scaffold(
        body: child,
      ),
    );
  }

  group('1. StatusBadge Widget Tests', () {
    testWidgets('renders correct text for PENDING status', (tester) async {
      await tester.pumpWidget(createTestWidget(
        const StatusBadge(status: 'PENDING'),
      ));
      expect(find.text('Đang chờ duyệt'), findsOneWidget);
    });

    testWidgets('renders correct text for OFFERED status', (tester) async {
      await tester.pumpWidget(createTestWidget(
        const StatusBadge(status: 'OFFERED'),
      ));
      expect(find.text('Đã gửi lời mời'), findsOneWidget);
    });

    testWidgets('renders correct text for CONFIRMED status', (tester) async {
      await tester.pumpWidget(createTestWidget(
        const StatusBadge(status: 'CONFIRMED'),
      ));
      expect(find.text('Đã xác nhận ca'), findsOneWidget);
    });

    testWidgets('renders correct text for COMPLETED status', (tester) async {
      await tester.pumpWidget(createTestWidget(
        const StatusBadge(status: 'COMPLETED'),
      ));
      expect(find.text('Đã hoàn thành'), findsOneWidget);
    });
  });

  group('2. EmptyState Widget Tests', () {
    testWidgets('renders icon, title, description and triggers button callback',
        (tester) async {
      bool buttonPressed = false;

      await tester.pumpWidget(createTestWidget(
        EmptyState(
          icon: Icons.search_off,
          title: 'Không tìm thấy việc làm',
          description: 'Vui lòng thử lại với từ khóa khác.',
          buttonText: 'Thử lại',
          onButtonPressed: () {
            buttonPressed = true;
          },
        ),
      ));

      expect(find.text('Không tìm thấy việc làm'), findsOneWidget);
      expect(find.text('Vui lòng thử lại với từ khóa khác.'), findsOneWidget);
      expect(find.text('Thử lại'), findsOneWidget);

      await tester.tap(find.text('Thử lại'));
      await tester.pump();

      expect(buttonPressed, isTrue);
    });
  });

  group('3. ShiftCard Widget Tests', () {
    testWidgets('renders shift details and handles selection', (tester) async {
      bool selected = false;
      final shift = JobShiftDetailDto(
        id: 1,
        workDate: '2026-11-20',
        startTime: '08:00:00',
        endTime: '12:00:00',
        vacancies: 5,
        remainingVacancies: 3,
      );

      await tester.pumpWidget(createTestWidget(
        ShiftCard(
          shift: shift,
          isSelected: false,
          onSelect: () {
            selected = true;
          },
        ),
      ));

      expect(find.text('20/11/2026'), findsOneWidget);
      expect(find.text('Ca làm: 08:00 - 12:00'), findsOneWidget);
      expect(find.text('Còn 3/5 chỗ'), findsOneWidget);

      await tester.tap(find.byType(ShiftCard));
      await tester.pump();

      expect(selected, isTrue);
    });
  });

  group('4. JobCard Widget Tests', () {
    testWidgets('renders title, company, formatted salary, urgent badge, and triggers callbacks',
        (tester) async {
      bool tapped = false;
      bool savedToggled = false;

      final job = JobSummaryDto(
        id: 10,
        title: 'Nhân viên phục vụ part-time',
        companyName: 'Highlands Coffee',
        categoryId: 1,
        categoryName: 'F&B',
        address: 'Quận 1, TP.HCM',
        latitude: 10.77,
        longitude: 106.70,
        salaryPerHour: 30000,
        urgent: true,
        distanceKm: 1.5,
        availableShiftsCount: 2,
        matchScore: 0.9,
      );

      await tester.pumpWidget(createTestWidget(
        JobCard(
          job: job,
          onTap: () {
            tapped = true;
          },
          onToggleSave: () {
            savedToggled = true;
          },
        ),
      ));

      expect(find.text('Nhân viên phục vụ part-time'), findsOneWidget);
      expect(find.text('Highlands Coffee'), findsOneWidget);
      expect(find.text('Tuyển gấp'), findsOneWidget);
      expect(find.text('1.5 km'), findsOneWidget);

      // Tap on card
      await tester.tap(find.text('Nhân viên phục vụ part-time'));
      await tester.pump();
      expect(tapped, isTrue);

      // Tap on bookmark icon button
      await tester.tap(find.byType(IconButton));
      await tester.pump();
      expect(savedToggled, isTrue);
    });
  });

  group('5. TouchScheduleGrid (Mobile-Only) Widget Tests', () {
    testWidgets('renders days and 60-min slots and toggles busy state on tap',
        (tester) async {
      final slots = [
        TimeSlotItemDto(timeSlotId: 1, startTime: '07:00:00', endTime: '08:00:00'),
        TimeSlotItemDto(timeSlotId: 2, startTime: '08:00:00', endTime: '09:00:00'),
      ];

      final busyMap = <String, Set<int>>{
        'MONDAY': {1},
      };

      String? toggledDay;
      int? toggledSlot;

      await tester.pumpWidget(createTestWidget(
        TouchScheduleGrid(
          availableSlots: slots,
          isSlotBusy: (day, slotId) =>
              busyMap[day.toUpperCase()]?.contains(slotId) ?? false,
          onToggleSlot: (day, slotId) {
            toggledDay = day;
            toggledSlot = slotId;
          },
        ),
      ));

      // Check legend
      expect(find.text('Rảnh (Nhận việc)'), findsOneWidget);
      expect(find.text('Bận (Bận học/Việc riêng)'), findsOneWidget);

      // Check slot texts
      expect(find.text('07:00 - 08:00'), findsOneWidget);
      expect(find.text('BẬN'), findsOneWidget);
      expect(find.text('RẢNH'), findsOneWidget);

      // Tap slot 2 to toggle
      await tester.tap(find.text('08:00 - 09:00'));
      await tester.pump();

      expect(toggledDay, 'MONDAY');
      expect(toggledSlot, 2);
    });
  });

  group('6. CustomTextField Widget Tests', () {
    testWidgets('renders label and receives text input', (tester) async {
      final controller = TextEditingController();

      await tester.pumpWidget(createTestWidget(
        CustomTextField(
          controller: controller,
          label: 'Họ và tên',
          hint: 'Nhập họ tên',
        ),
      ));

      expect(find.text('Họ và tên'), findsOneWidget);

      await tester.enterText(find.byType(TextFormField), 'Nguyễn Văn Test');
      await tester.pump();

      expect(controller.text, 'Nguyễn Văn Test');
    });
  });
}
