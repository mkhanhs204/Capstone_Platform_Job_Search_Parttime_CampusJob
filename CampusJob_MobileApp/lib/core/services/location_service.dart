import 'package:geolocator/geolocator.dart';

class LocationService {
  static final LocationService _instance = LocationService._internal();
  factory LocationService() => _instance;
  LocationService._internal();

  Position? _lastKnownPosition;
  Position? get lastKnownPosition => _lastKnownPosition;

  /// Lấy tọa độ GPS hiện tại của thiết bị (Mobile-Only)
  Future<Position?> getCurrentPosition() async {
    try {
      bool serviceEnabled = await Geolocator.isLocationServiceEnabled();
      if (!serviceEnabled) {
        return null;
      }

      LocationPermission permission = await Geolocator.checkPermission();
      if (permission == LocationPermission.denied) {
        permission = await Geolocator.requestPermission();
        if (permission == LocationPermission.denied) {
          return null;
        }
      }

      if (permission == LocationPermission.deniedForever) {
        return null;
      }

      _lastKnownPosition = await Geolocator.getCurrentPosition(
        locationSettings: const LocationSettings(
          accuracy: LocationAccuracy.high,
          timeLimit: Duration(seconds: 10),
        ),
      );
      return _lastKnownPosition;
    } catch (_) {
      return null;
    }
  }

  /// Tính khoảng cách giữa vị trí hiện tại và địa điểm làm việc (theo km)
  double? calculateDistanceKm({
    required double destinationLat,
    required double destinationLng,
    double? originLat,
    double? originLng,
  }) {
    final startLat = originLat ?? _lastKnownPosition?.latitude;
    final startLng = originLng ?? _lastKnownPosition?.longitude;

    if (startLat == null || startLng == null) return null;

    final distanceInMeters = Geolocator.distanceBetween(
      startLat,
      startLng,
      destinationLat,
      destinationLng,
    );

    return distanceInMeters / 1000.0;
  }

  /// Định dạng khoảng cách hiển thị thân thiện
  static String formatDistance(double? km) {
    if (km == null) return 'Chưa rõ khoảng cách';
    if (km < 1.0) {
      final meters = (km * 1000).round();
      return '$meters m';
    }
    return '${km.toStringAsFixed(1)} km';
  }
}
