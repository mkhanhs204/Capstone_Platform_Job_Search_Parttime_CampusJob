import 'dart:ui' show PointerDeviceKind;
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:campusjob_mobileapp/core/utils/map_zoom_clusterer.dart';
import 'package:campusjob_mobileapp/models/job_discovery_models.dart';
import 'package:campusjob_mobileapp/models/journey_models.dart';
import 'package:campusjob_mobileapp/providers/job_map_discovery_provider.dart';
import 'package:campusjob_mobileapp/providers/job_provider.dart';
import 'package:campusjob_mobileapp/screens/map/job_map_explorer_screen.dart';
import 'package:campusjob_mobileapp/widgets/job_location_map.dart';
import 'package:campusjob_mobileapp/widgets/map/map_bottom_sheet.dart';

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

  testWidgets('JobLocationMap and JobMapExplorerScreen mount and toggle basemaps without errors', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: Scaffold(
          body: JobLocationMap(
            latitude: 21.0131,
            longitude: 105.5262,
            address: 'ĐH FPT Hòa Lạc',
            companyName: 'Campus Hub',
          ),
        ),
      ),
    );
    await tester.pump();
    expect(tester.takeException(), isNull);

    // Toggle Google -> TrackAsia -> Google on JobLocationMap
    await tester.tap(find.text('TrackAsia'));
    await tester.pump();
    expect(tester.takeException(), isNull);

    await tester.tap(find.text('Google'));
    await tester.pump();
    expect(tester.takeException(), isNull);

    await tester.pumpWidget(
      ChangeNotifierProvider<JobProvider>(
        create: (_) => JobProvider(),
        child: const MaterialApp(
          home: JobMapExplorerScreen(autoInitialize: false),
        ),
      ),
    );
    await tester.pump();
    expect(tester.takeException(), isNull);

    // Toggle Google -> TrackAsia -> Google on JobMapExplorerScreen
    await tester.tap(find.text('🗺'));
    await tester.pump();
    expect(tester.takeException(), isNull);

    await tester.tap(find.text('🗺'));
    await tester.pump();
    expect(tester.takeException(), isNull);

    await tester.pumpWidget(const SizedBox.shrink());
    await tester.pump();
  });

  testWidgets('MapJobsBottomSheet expands via mouse drag and tap on handle', (tester) async {
    final sheetController = DraggableScrollableController();
    final mapProvider = JobMapDiscoveryProvider();
    addTearDown(() {
      sheetController.dispose();
      mapProvider.dispose();
    });

    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: SizedBox(
            width: 900,
            height: 600,
            child: Stack(
              children: [
                MapJobsBottomSheet(
                  controller: sheetController,
                  provider: mapProvider,
                  onOpenJob: (_) {},
                  onCheckJourneyForJob: (_) {},
                ),
              ],
            ),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    final initialSize = sheetController.size;
    expect(initialSize, lessThan(0.25));

    // Drag upward with desktop mouse pointer on the handle (multi-step realistic drag)
    final handleFinder = find.byKey(const ValueKey('map-bottom-sheet-handle'));
    final start = tester.getCenter(handleFinder);
    final gesture = await tester.startGesture(
      start,
      kind: PointerDeviceKind.mouse,
    );
    for (int i = 0; i < 12; i++) {
      await gesture.moveBy(const Offset(0, -20));
      await tester.pump(const Duration(milliseconds: 16));
    }
    await gesture.up();
    await tester.pumpAndSettle();

    expect(sheetController.size, greaterThan(0.35));

    // Drag downward with mouse back to collapsed
    final expandedStart = tester.getCenter(handleFinder);
    final downGesture = await tester.startGesture(
      expandedStart,
      kind: PointerDeviceKind.mouse,
    );
    for (int i = 0; i < 12; i++) {
      await downGesture.moveBy(const Offset(0, 20));
      await tester.pump(const Duration(milliseconds: 16));
    }
    await downGesture.up();
    await tester.pumpAndSettle();
    expect(sheetController.size, closeTo(initialSize, 0.02));

    // Tap header cycles collapsed -> mid -> max -> collapsed
    await tester.tap(handleFinder);
    await tester.pumpAndSettle();
    expect(sheetController.size, greaterThan(0.35));

    await tester.tap(handleFinder);
    await tester.pumpAndSettle();
    expect(sheetController.size, greaterThan(0.75));

    await tester.tap(handleFinder);
    await tester.pumpAndSettle();
    expect(sheetController.size, closeTo(initialSize, 0.02));
    expect(tester.takeException(), isNull);
  });
}
