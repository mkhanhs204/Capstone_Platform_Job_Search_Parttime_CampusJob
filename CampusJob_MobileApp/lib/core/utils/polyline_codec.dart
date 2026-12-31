import 'package:latlong2/latlong.dart';

/// Giải mã polyline độ chính xác 5 chữ số. Chuỗi hỏng thì dừng ở điểm cuối đọc được.
List<LatLng> decodePolyline(String encoded) {
  final points = <LatLng>[];
  var index = 0;
  var latitude = 0;
  var longitude = 0;

  int? nextDelta() {
    var result = 0;
    var shift = 0;
    int chunk;
    do {
      if (index >= encoded.length) return null;
      chunk = encoded.codeUnitAt(index++) - 63;
      if (chunk < 0) return null;
      result |= (chunk & 0x1f) << shift;
      shift += 5;
    } while (chunk >= 0x20);
    return result.isOdd ? -((result + 1) >> 1) : result >> 1;
  }

  while (index < encoded.length) {
    final latitudeDelta = nextDelta();
    final longitudeDelta = latitudeDelta == null ? null : nextDelta();
    if (longitudeDelta == null) break;
    latitude += latitudeDelta!;
    longitude += longitudeDelta;
    final lat = latitude / 1e5;
    final lng = longitude / 1e5;
    if (lat.abs() > 90 || lng.abs() > 180) break;
    points.add(LatLng(lat, lng));
  }
  return points;
}
