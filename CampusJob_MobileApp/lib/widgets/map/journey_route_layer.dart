import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import '../../core/utils/polyline_codec.dart';
import '../../providers/journey_route_provider.dart';

typedef _RouteHit = ({String kind, String routeId});

const Color _alternativeColor = Color(0xFF94A3B8);

Color _selectedColor(String kind) => switch (kind) {
      'AFTER_SHIFT' => const Color(0xFF0F766E),
      'BETWEEN_SHIFTS' ||
      'TO_MID_STOP' ||
      'FROM_MID_STOP' =>
        const Color(0xFFB45309),
      _ => const Color(0xFF1847C6),
    };

/// Mọi điểm của các tuyến đang có, để canh khung bản đồ.
List<LatLng> routePoints(JourneyRouteProvider routes) => [
      for (final leg in routes.routedLegs)
        for (final route in leg.routes) ...decodePolyline(route.polyline),
    ];

/// Đường đi thật. Tuyến đang chọn vẽ sau cùng để nằm trên; chạm vào tuyến nào thì chọn tuyến đó.
class JourneyRouteLayer extends StatefulWidget {
  const JourneyRouteLayer({super.key, required this.routes});

  final JourneyRouteProvider routes;

  @override
  State<JourneyRouteLayer> createState() => _JourneyRouteLayerState();
}

class _JourneyRouteLayerState extends State<JourneyRouteLayer> {
  final LayerHitNotifier<_RouteHit> _hits = ValueNotifier(null);

  @override
  void dispose() {
    _hits.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final routes = widget.routes;
    final alternatives = <Polyline<_RouteHit>>[];
    final chosen = <Polyline<_RouteHit>>[];
    for (final leg in routes.routedLegs) {
      final current = routes.routeFor(leg)?.routeId;
      for (final route in leg.routes) {
        final points = decodePolyline(route.polyline);
        if (points.length < 2) continue;
        final selected = route.routeId == current;
        (selected ? chosen : alternatives).add(Polyline<_RouteHit>(
          points: points,
          color: selected ? _selectedColor(leg.kind) : _alternativeColor,
          strokeWidth: selected ? 6 : 5,
          hitValue: (kind: leg.kind, routeId: route.routeId),
        ));
      }
    }

    return GestureDetector(
      behavior: HitTestBehavior.deferToChild,
      onTap: () {
        // Tuyến nằm trên cùng đứng đầu danh sách chạm trúng.
        final hit = _hits.value?.hitValues.firstOrNull;
        if (hit != null) routes.selectRoute(hit.kind, hit.routeId);
      },
      child: PolylineLayer<_RouteHit>(
        hitNotifier: _hits,
        minimumHitbox: 18,
        polylines: [...alternatives, ...chosen],
      ),
    );
  }
}

/// Nhãn A, Việc (Ca 1), Ghé, Ca 2, B khi đường đi có từ hai chặng.
List<Marker> journeyRoutePointMarkers(JourneyRouteProvider routes) {
  final legs = routes.routedLegs;
  if (legs.length < 2) return const [];
  final toShift = legs.where((leg) => leg.kind == 'TO_SHIFT').firstOrNull;
  if (toShift == null) return const [];
  final between = legs
      .where((leg) =>
          leg.kind == 'BETWEEN_SHIFTS' || leg.kind == 'FROM_MID_STOP')
      .firstOrNull;
  final midStop = legs.where((leg) => leg.kind == 'TO_MID_STOP').firstOrNull;
  final after = legs.where((leg) => leg.kind == 'AFTER_SHIFT').firstOrNull;
  final points = <(String, LatLng)>[
    ('A', LatLng(toShift.fromLatitude, toShift.fromLongitude)),
    (
      between != null ? 'Ca 1' : 'Việc',
      LatLng(toShift.toLatitude, toShift.toLongitude)
    ),
    if (midStop != null)
      ('Ghé', LatLng(midStop.toLatitude, midStop.toLongitude)),
    if (between != null)
      ('Ca 2', LatLng(between.toLatitude, between.toLongitude)),
    if (after != null) ('B', LatLng(after.toLatitude, after.toLongitude)),
  ];

  return [
    for (final (text, point) in points)
      Marker(
        point: point,
        width: 52,
        height: 26,
        alignment: Alignment.topCenter,
        child: IgnorePointer(
          child: Container(
            alignment: Alignment.center,
            decoration: BoxDecoration(
              color: const Color(0xFF3730A3),
              borderRadius: BorderRadius.circular(999),
              border: Border.all(color: Colors.white, width: 1.5),
            ),
            child: Text(
              text,
              maxLines: 1,
              textScaler: TextScaler.noScaling,
              style: const TextStyle(
                color: Colors.white,
                fontSize: 10.5,
                fontWeight: FontWeight.w800,
              ),
            ),
          ),
        ),
      ),
  ];
}
