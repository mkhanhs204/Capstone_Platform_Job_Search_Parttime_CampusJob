import 'package:flutter_test/flutter_test.dart';
import 'package:campusjob_mobileapp/core/utils/currency_formatter.dart';
import 'package:campusjob_mobileapp/core/utils/date_formatter.dart';
import 'package:campusjob_mobileapp/core/services/location_service.dart';

void main() {
  group('1. CurrencyFormatter Tests', () {
    test('format handles null as "Thỏa thuận"', () {
      expect(CurrencyFormatter.format(null), 'Thỏa thuận');
    });

    test('format formats numbers with VNĐ symbol', () {
      final formatted = CurrencyFormatter.format(30000);
      expect(formatted.contains('30.000'), isTrue);
      expect(formatted.contains('VNĐ'), isTrue);
    });

    test('formatPerHour handles null and values', () {
      expect(CurrencyFormatter.formatPerHour(null), 'Thỏa thuận / giờ');
      final formatted = CurrencyFormatter.formatPerHour(25000);
      expect(formatted.contains('25.000'), isTrue);
      expect(formatted.contains('/giờ'), isTrue);
    });

    test('formatSalaryDisplay prioritizes salaryDisplay and formats all SalaryType units', () {
      expect(
        CurrencyFormatter.formatSalaryDisplay(
          salaryDisplay: '150.000 VNĐ/ca',
          salaryType: 'Shift',
          salary: 150000,
        ),
        '150.000 VNĐ/ca',
      );
      expect(
        CurrencyFormatter.formatSalaryDisplay(
          salaryType: 'Shift',
          salary: 150000,
        ),
        '150.000 VNĐ/ca',
      );
      expect(
        CurrencyFormatter.formatSalaryDisplay(
          salaryType: 'Daily',
          salary: 300000,
        ),
        '300.000 VNĐ/ngày',
      );
      expect(
        CurrencyFormatter.formatSalaryDisplay(
          salaryType: 'Monthly',
          salary: 5000000,
        ),
        '5.000.000 VNĐ/tháng',
      );
      expect(
        CurrencyFormatter.formatSalaryDisplay(
          salaryType: 'Project',
          salary: 2000000,
        ),
        '2.000.000 VNĐ/dự án',
      );
      expect(
        CurrencyFormatter.formatSalaryDisplay(salaryPerHour: 30000),
        '30.000 VNĐ/giờ',
      );
      expect(CurrencyFormatter.formatSalaryDisplay(), 'Thỏa thuận');
    });
  });

  group('2. DateFormatter Tests', () {
    test('Offer #114 is the same instant with legacy, UTC or Vietnam timestamps', () {
      final deadline = DateTime.utc(2026, 12, 14, 23, 12, 40);
      for (final value in [
        '2026-12-14T23:12:40',
        '2026-12-14T23:12:40Z',
        '2026-12-15T06:12:40+07:00',
      ]) {
        expect(DateFormatter.tryParseUtc(value), deadline);
        expect(DateFormatter.formatDateTime(value),
            DateFormatter.formatDateTime(deadline.toIso8601String()));
      }
    });

    test('formatDate formats YYYY-MM-DD correctly', () {
      expect(DateFormatter.formatDate(null), '--');
      expect(DateFormatter.formatDate(''), '--');
      final formatted = DateFormatter.formatDate('2026-11-20T08:00:00Z');
      expect(formatted, '20/11/2026');
    });

    test('formatTime extracts HH:mm correctly', () {
      expect(DateFormatter.formatTime(null), '--:--');
      expect(DateFormatter.formatTime('08:30:00'), '08:30');
      expect(DateFormatter.formatTime('14:00:00'), '14:00');
    });

    test('formatShiftDuration combines start and end time', () {
      final duration = DateFormatter.formatShiftDuration('08:00:00', '12:00:00');
      expect(duration, '08:00 - 12:00');
    });

    test('formatDayOfWeek converts English day names to Vietnamese', () {
      expect(DateFormatter.formatDayOfWeek('MONDAY'), 'Thứ Hai');
      expect(DateFormatter.formatDayOfWeek('TUESDAY'), 'Thứ Ba');
      expect(DateFormatter.formatDayOfWeek('WEDNESDAY'), 'Thứ Tư');
      expect(DateFormatter.formatDayOfWeek('THURSDAY'), 'Thứ Năm');
      expect(DateFormatter.formatDayOfWeek('FRIDAY'), 'Thứ Sáu');
      expect(DateFormatter.formatDayOfWeek('SATURDAY'), 'Thứ Bảy');
      expect(DateFormatter.formatDayOfWeek('SUNDAY'), 'Chủ Nhật');
    });
  });

  group('3. LocationService (GPS) Tests', () {
    test('calculateDistanceKm calculates distance between coordinates', () {
      final locationService = LocationService();
      // Distance between Thu Duc (10.8700, 106.8000) and District 1 (10.7769, 106.7009) ~ 14-16km
      final distance = locationService.calculateDistanceKm(
        originLat: 10.8700,
        originLng: 106.8000,
        destinationLat: 10.7769,
        destinationLng: 106.7009,
      );

      expect(distance, isNotNull);
      expect(distance! > 10.0, isTrue);
      expect(distance < 20.0, isTrue);
    });

    test('formatDistance handles null, meters (<1km), and kilometers', () {
      expect(LocationService.formatDistance(null), 'Chưa rõ khoảng cách');
      expect(LocationService.formatDistance(0.45), '450 m');
      expect(LocationService.formatDistance(2.34), '2.3 km');
      expect(LocationService.formatDistance(12.0), '12.0 km');
    });
  });
}
