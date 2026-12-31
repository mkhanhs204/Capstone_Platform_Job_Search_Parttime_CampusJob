import 'package:flutter_test/flutter_test.dart';
import 'package:campusjob_mobileapp/core/utils/journey_free_time.dart';
import 'package:campusjob_mobileapp/core/utils/journey_home_by.dart';
import 'package:campusjob_mobileapp/core/utils/polyline_codec.dart';
import 'package:campusjob_mobileapp/models/journey_models.dart';
import 'package:campusjob_mobileapp/models/journey_route_models.dart';
import 'package:campusjob_mobileapp/models/schedule_model.dart';
import 'package:campusjob_mobileapp/models/shift_pair_models.dart';

// Cùng dữ liệu với kiểm thử web (tests/journey-routes.test.mjs) để hai bên kết luận giống nhau.
void main() {
  test('giải mã polyline như web', () {
    final points = decodePolyline(r'_p~iF~ps|U_ulLnnqC_mqNvxq`@');
    expect([for (final p in points) [p.latitude, p.longitude]], [
      [38.5, -120.2],
      [40.7, -120.95],
      [43.252, -126.453],
    ]);
    expect(decodePolyline(''), isEmpty);
    expect(decodePolyline('_p~iF'), isEmpty);
  });

  test('giờ muốn về nhà đến 06:00 là rạng sáng hôm sau', () {
    const cases = [
      ('2026-12-29', '22:30', '2026-12-29T22:30'),
      ('2026-12-29', '00:00', '2026-12-30T00:00'),
      ('2026-12-29', '06:00', '2026-12-30T06:00'),
      ('2026-12-29', '06:01', '2026-12-29T06:01'),
      ('2026-12-31', '01:00', '2027-01-01T01:00'),
      ('2026-12-29', '', null),
      ('2026-12-29', null, null),
    ];
    for (final (date, time, expected) in cases) {
      expect(resolveHomeBy(date, time), expected, reason: '$date $time');
    }
    expect(describeHomeBy('2026-12-30T01:00'), 'trước 01:00 thứ Tư 30/12');
  });

  test('giờ rảnh theo thời khóa biểu', () {
    JobSeekerScheduleOverviewDto schedule(List<(String, String)> weekly,
            [List<(String, String, String)> specific = const []]) =>
        JobSeekerScheduleOverviewDto.fromJson({
          'weeklySchedule': [
            {
              'dayOfWeek': 'TUESDAY',
              'busySlots': [
                for (final (start, end) in weekly)
                  {'startTime': '$start:00', 'endTime': '$end:00'},
              ],
            },
          ],
          'specificBusyDates': [
            for (final (date, start, end) in specific)
              {'busyDate': date, 'startTime': '$start:00', 'endTime': '$end:00'},
          ],
        });
    String at(JobSeekerScheduleOverviewDto value,
            [String date = '2026-12-29']) =>
        switch (suggestFreeTime(value, date, '18:00')) {
          FreeTimeSuggest(:final time) => 'suggest $time',
          FreeTimeConflict(:final from, :final to) => 'conflict $from-$to',
          FreeTimeNone() => 'none',
        };

    expect(at(schedule([('13:00', '14:30'), ('14:30', '16:30')])),
        'suggest 16:30');
    expect(at(schedule([('19:00', '21:00')])), 'none');
    expect(at(schedule([('17:00', '19:00')])), 'conflict 17:00-19:00');
    expect(at(schedule([('16:00', '18:00')])), 'suggest 18:00');
    final mixed =
        schedule([('13:00', '15:00')], [('2026-12-29', '15:30', '17:00')]);
    expect(at(mixed), 'suggest 17:00');
    expect(at(mixed, '2026-12-30'), 'none');
  });

  test('chỉ dự báo giao thông mới được nói Kịp giờ', () {
    String label(String verdict, [String basis = 'Baseline', int? late]) =>
        getJourneyVerdictMeta(verdict, basis: basis, lateMinutes: late).label;

    expect(label('ON_TIME_WITH_BUFFER', 'Forecast'), 'Kịp giờ');
    expect(label('SHORT_BUFFER', 'Forecast'), 'Sát giờ');
    expect(label('LATE', 'Forecast', 7), 'Trễ khoảng 7 phút');
    expect(label('LATE', 'Forecast'), 'Trễ giờ');
    expect(label('ON_TIME_WITH_BUFFER'), 'Có thể kịp');
    expect(label('SHORT_BUFFER'), 'Có thể sát giờ');
    expect(label('LATE', 'Baseline', 7), 'Có thể trễ');
    expect(getJourneyVerdictMeta('ON_TIME_WITH_BUFFER').label, 'Có thể kịp');
  });

  test('chiều về nhà gửi giờ muốn về, chiều đến trường giữ hạn đến', () {
    const destination = JourneyOriginDraft(
        latitude: 21, longitude: 105, label: 'B', source: 'map-pin');
    final home = afterShiftToApiJson(
      const JourneyAfterShiftDraft(destination: destination, homeBy: '01:00'),
      '2026-12-29',
      '17:00',
    )!;
    expect(home['mustArriveByAt'], '2026-12-30T01:00:00');
    expect(home['deadlineMode'], 'required');

    final school = afterShiftToApiJson(
      const JourneyAfterShiftDraft(
        direction: 'home-to-school',
        destination: destination,
        mustArriveByAt: '2026-12-29T22:00:00',
        homeBy: '01:00',
        deadlineMode: 'preferred',
      ),
      '2026-12-29',
      '17:00',
    )!;
    expect(school['mustArriveByAt'], '2026-12-29T22:00:00');
    expect(school['deadlineMode'], 'preferred');
    expect(
      afterShiftToApiJson(
          const JourneyAfterShiftDraft(), '2026-12-29', '17:00'),
      isNull,
    );
  });

  test('JSON thiếu trường vẫn đọc được', () {
    final plan = RoutePlanResponse.fromJson({
      'jobId': 1,
      'legs': [
        {'kind': 'TO_SHIFT', 'routes': [{'routeId': 'a'}]},
      ],
    });
    expect(plan.status, 'UNAVAILABLE');
    expect(plan.legs.single.basis, 'Baseline');
    expect(plan.legs.single.routes.single.steps, isEmpty);
    expect(plan.meetsDeadline, isNull);
    expect(plan.secondShift, isNull);

    final second = SecondShiftResponse.fromJson({});
    expect(second.status, 'EMPTY');
    expect(second.scheduleChecked, isFalse);
    expect(second.suggestions, isEmpty);
    expect(WeeklyCheckResponse.fromJson({}).days, isEmpty);
    expect(OfferPairContextDto.fromJson({}).pairs, isEmpty);
  });

  test('yêu cầu gửi lên không mang trường rỗng', () {
    const request = RoutePlanRequest(
      jobId: 1,
      shiftRef: 'slot:2',
      workDate: '2026-12-29',
      origin: JourneyPoint(21, 105),
      departTime: '17:00:00',
      travelMode: 'moto',
      bufferMinutes: 10,
    );
    expect(request.toJson().keys, isNot(contains('secondShift')));
    expect(request.toJson().keys, isNot(contains('afterShift')));
    final paired = request.withSecondShift(const SecondShiftChoice(
        jobId: 3, shiftRef: 'slot:4', restMinutes: 15));
    expect(paired.toJson()['secondShift'],
        {'jobId': 3, 'shiftRef': 'slot:4', 'restMinutes': 15});
  });
}
