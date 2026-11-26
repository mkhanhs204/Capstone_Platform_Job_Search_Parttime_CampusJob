import 'dart:math' as math;
import 'package:latlong2/latlong.dart';
import '../../models/job_discovery_models.dart';

/// Mức zoom chuyển từ ô tròn cam đếm tổng số việc sang thẻ tag chi tiết (tên việc + mức lương)
const double mapDetailTagZoom = 14.0;

/// Kết quả gom cụm theo mức zoom hiện tại (hiển thị vòng tròn cam chứa tổng số job)
class MapZoomCluster {
  final double latitude;
  final double longitude;
  final int totalJobCount;
  final List<MapLocationPinDto> pins;

  const MapZoomCluster({
    required this.latitude,
    required this.longitude,
    required this.totalJobCount,
    required this.pins,
  });

  bool get isSinglePin => pins.length == 1;
  MapLocationPinDto get primaryPin => pins.first;
}

/// Gom cụm địa điểm dựa trên khoảng cách pixel trên phép chiếu Web Mercator theo từng mức zoom.
/// Đảm bảo ở mọi mức zoom (< 14), các điểm gần nhau tự gộp thành ô tròn cam cộng dồn tổng `jobCount`.
List<MapZoomCluster> clusterLocationsByZoom(
  List<MapLocationPinDto> locations,
  double zoom, {
  double clusterRadiusPx = 44.0,
}) {
  if (locations.isEmpty) return const [];

  final clampedZoom = zoom.floorToDouble().clamp(4.0, 19.0);
  final worldSize = 256.0 * math.pow(2.0, clampedZoom);
  final radiusSq = clusterRadiusPx * clusterRadiusPx;

  final projected = locations.map((pin) {
    final x = (pin.longitude + 180.0) / 360.0 * worldSize;
    final latRad = pin.latitude.clamp(-85.05112878, 85.05112878) * math.pi / 180.0;
    final y = (1.0 -
            math.log(math.tan(latRad) + 1.0 / math.cos(latRad)) / math.pi) /
        2.0 *
        worldSize;
    return (pin: pin, x: x, y: y);
  }).toList(growable: false);

  // Sắp xếp điểm nhiều việc trước để tâm cụm bám sát các cụm trọng điểm
  projected.sort((a, b) => b.pin.jobCount.compareTo(a.pin.jobCount));

  final visited = List<bool>.filled(projected.length, false);
  final clusters = <MapZoomCluster>[];

  for (int i = 0; i < projected.length; i++) {
    if (visited[i]) continue;
    visited[i] = true;

    final seed = projected[i];
    final group = <MapLocationPinDto>[seed.pin];
    double weightedLat = seed.pin.latitude * seed.pin.jobCount;
    double weightedLng = seed.pin.longitude * seed.pin.jobCount;
    int sumJobs = seed.pin.jobCount;

    for (int j = i + 1; j < projected.length; j++) {
      if (visited[j]) continue;
      final candidate = projected[j];
      final dx = candidate.x - seed.x;
      final dy = candidate.y - seed.y;
      if (dx * dx + dy * dy <= radiusSq) {
        visited[j] = true;
        group.add(candidate.pin);
        weightedLat += candidate.pin.latitude * candidate.pin.jobCount;
        weightedLng += candidate.pin.longitude * candidate.pin.jobCount;
        sumJobs += candidate.pin.jobCount;
      }
    }

    clusters.add(
      MapZoomCluster(
        latitude: group.length == 1 ? seed.pin.latitude : weightedLat / sumJobs,
        longitude:
            group.length == 1 ? seed.pin.longitude : weightedLng / sumJobs,
        totalJobCount: sumJobs,
        pins: group,
      ),
    );
  }

  return clusters;
}

/// Tạo đa giác vòng tròn bán kính theo km (khép kín, chính xác hình cầu Trái Đất)
List<LatLng> buildRadiusCirclePoints(
  double centerLat,
  double centerLng,
  double radiusKm, {
  int steps = 64,
}) {
  const earthRadiusKm = 6371.0;
  final latRad = centerLat * math.pi / 180.0;
  final lngRad = centerLng * math.pi / 180.0;
  final angularDist = radiusKm / earthRadiusKm;
  final points = <LatLng>[];

  for (int i = 0; i <= steps; i++) {
    final bearing = (2.0 * math.pi * i) / steps;
    final sinLat = math.sin(latRad) * math.cos(angularDist) +
        math.cos(latRad) * math.sin(angularDist) * math.cos(bearing);
    final ptLat = math.asin(sinLat.clamp(-1.0, 1.0));
    final ptLng = lngRad +
        math.atan2(
          math.sin(bearing) * math.sin(angularDist) * math.cos(latRad),
          math.cos(angularDist) - math.sin(latRad) * math.sin(ptLat),
        );
    points.add(LatLng(ptLat * 180.0 / math.pi, ptLng * 180.0 / math.pi));
  }
  return points;
}

double resolveRadiusZoom(double radiusKm) {
  if (radiusKm <= 3) return 13.3;
  if (radiusKm <= 5) return 12.6;
  if (radiusKm <= 7) return 12.1;
  if (radiusKm <= 10) return 11.5;
  return 10.8;
}

({LatLng center, double zoom}) resolveProvinceCamera(String? provinceCode) {
  switch (provinceCode) {
    case '79':
      return (center: const LatLng(10.7769, 106.6881), zoom: 12.0);
    case '48':
      return (center: const LatLng(16.0544, 108.2022), zoom: 12.2);
    case '31':
      return (center: const LatLng(20.8449, 106.6881), zoom: 12.0);
    case '92':
      return (center: const LatLng(10.0452, 105.7851), zoom: 12.2);
    case '01':
    default:
      return (center: const LatLng(21.0285, 105.8048), zoom: 11.8);
  }
}

/// Emoji nhận diện nhanh cho nhóm ngành (đồng bộ với Web)
String categoryEmoji(String name) {
  final n = name.toLowerCase();
  if (n.contains('f&b') || n.contains('phục vụ') || n.contains('pha chế')) {
    return '🍽';
  }
  if (n.contains('gia sư') || n.contains('dạy') || n.contains('giáo dục')) {
    return '🎓';
  }
  if (n.contains('bán hàng') || n.contains('thu ngân')) return '🛒';
  if (n.contains('sự kiện') || n.contains('lễ tân')) return '🎉';
  if (n.contains('văn phòng') || n.contains('nhập liệu')) return '💻';
  if (n.contains('giao hàng') || n.contains('logistics')) return '📦';
  if (n.contains('marketing') || n.contains('nội dung')) return '📣';
  if (n.contains('thiết kế') || n.contains('media')) return '🎨';
  if (n.contains('cntt') || n.contains('lập trình') || n.contains('it')) {
    return '⚙';
  }
  if (n.contains('chăm sóc') || n.contains('tư vấn')) return '🎧';
  return '💼';
}
