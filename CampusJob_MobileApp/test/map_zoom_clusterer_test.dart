import 'package:flutter_test/flutter_test.dart';
import 'package:campusjob_mobileapp/core/utils/map_zoom_clusterer.dart';
import 'package:campusjob_mobileapp/models/job_discovery_models.dart';
import 'package:campusjob_mobileapp/models/journey_models.dart';

MapLocationPinDto _pin(
  String key,
  double lat,
  double lng, {
  int jobCount = 1,
}) {
  return MapLocationPinDto(
    locationKey: key,
    latitude: lat,
    longitude: lng,
    label: 'Quán $key',
    address: 'Hà Nội',
    jobCount: jobCount,
    openShiftCount: jobCount,
    openVacancies: jobCount * 2,
    primarySalaryDisplay: '35K/giờ',
    primaryJobType: 1,
    hasUrgent: false,
    verifiedAny: true,
  );
}

void main() {
  test('clusterLocationsByZoom merges nearby pins and sums totalJobCount dynamically', () {
    final pins = [
      _pin('a', 21.0368, 105.7832, jobCount: 3),
      _pin('b', 21.0395, 105.7865, jobCount: 2),
      _pin('far', 21.0131, 105.5262, jobCount: 4),
    ];

    final zoomedOut = clusterLocationsByZoom(pins, 11.0);
    expect(zoomedOut.length, 2);
    final countsOut = zoomedOut.map((c) => c.totalJobCount).toList()..sort();
    expect(countsOut, [4, 5]);

    final zoomedClose = clusterLocationsByZoom(pins, 15.0);
    expect(zoomedClose.length, 3);
    final countsClose = zoomedClose.map((c) => c.totalJobCount).toList()..sort();
    expect(countsClose, [2, 3, 4]);
  });

  test('buildRadiusCirclePoints creates a closed geodesic polygon', () {
    final pts = buildRadiusCirclePoints(21.0131, 105.5262, 3.0, steps: 32);
    expect(pts.length, 33);
    expect(pts.first.latitude, closeTo(pts.last.latitude, 1e-6));
    expect(pts.first.longitude, closeTo(pts.last.longitude, 1e-6));
  });

  test('JobDiscoveryFilterDto enforces mutual exclusivity between legacyDistrictCode and wardCode', () {
    const legacy = JobDiscoveryFilterDto(
      provinceCode: '01',
      wardCode: '00166',
      districtName: 'Phường Cầu Giấy',
      legacyDistrictCode: '005',
      legacyDistrictName: 'Quận Cầu Giấy',
    );
    final legacyJson = legacy.toJson();
    expect(legacyJson['legacyDistrictCode'], '005');
    expect(legacyJson.containsKey('wardCode'), isFalse);
    expect(legacyJson.containsKey('districtName'), isFalse);

    const ward = JobDiscoveryFilterDto(
      provinceCode: '01',
      wardCode: '00166',
      districtName: 'Phường Cầu Giấy',
    );
    final wardJson = ward.toJson();
    expect(wardJson['wardCode'], '00166');
    expect(wardJson.containsKey('legacyDistrictCode'), isFalse);
  });

  test('Journey helpers format single baseline estimate honestly and separate SHORT_BUFFER from LATE', () {
    final shortBuf = getJourneyVerdictMeta('SHORT_BUFFER');
    final late = getJourneyVerdictMeta('LATE');
    expect(shortBuf.label, contains('Chưa đủ dự phòng'));
    expect(shortBuf.label.toLowerCase(), isNot(contains('trễ')));
    expect(late.label.toLowerCase(), contains('trễ'));

    const leg = JourneyLegEstimateDto(
      status: 'OK',
      durationMin: 15,
      durationLowMin: 15,
      durationHighMin: 15,
      distanceMeters: 7163,
      basis: 'Baseline',
      basisLabel: baselineEstimateDisclaimer,
      provider: 'trackasia',
      calculatedAtUtc: '2026-11-26T00:00:00Z',
    );
    expect(
      formatLegTravelSummary(leg, travelMode: 'moto'),
      '~15 phút xe máy · 7.2 km',
    );
  });
}
