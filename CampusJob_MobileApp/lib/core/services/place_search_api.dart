import 'package:dio/dio.dart';
import '../constants/map_tiles.dart';

class PlaceSuggestion {
  final String name;
  final String label;
  final double latitude;
  final double longitude;

  const PlaceSuggestion({
    required this.name,
    required this.label,
    required this.latitude,
    required this.longitude,
  });
}

typedef PlaceSearch = Future<List<PlaceSuggestion>> Function(String query);

/// Dio riêng, không kèm phiên đăng nhập của CampusJob khi gọi ra dịch vụ ngoài.
final Dio _placeDio = Dio(BaseOptions(
  connectTimeout: const Duration(seconds: 6),
  receiveTimeout: const Duration(seconds: 6),
));

/// Gợi ý địa điểm của TrackAsia (cùng khóa với nền bản đồ).
Future<List<PlaceSuggestion>> searchTrackAsiaPlaces(String query) async {
  final response = await _placeDio.get<dynamic>(
    'https://maps.track-asia.com/api/v1/autocomplete',
    queryParameters: {'text': query, 'size': 6, 'key': MapTiles.trackAsiaKey},
  );
  final data = response.data;
  final features = data is Map ? data['features'] : null;
  if (features is! List) return const [];
  final places = <PlaceSuggestion>[];
  for (final feature in features) {
    if (feature is! Map) continue;
    final geometry = feature['geometry'];
    final coordinates = geometry is Map ? geometry['coordinates'] : null;
    if (coordinates is! List || coordinates.length < 2) continue;
    final longitude = coordinates[0], latitude = coordinates[1];
    if (longitude is! num || latitude is! num) continue;
    final properties = feature['properties'] is Map
        ? feature['properties'] as Map
        : const {};
    final name = (properties['name'] ?? properties['label'] ?? query).toString();
    places.add(PlaceSuggestion(
      name: name,
      label: (properties['label'] ?? name).toString(),
      latitude: double.parse(latitude.toStringAsFixed(6)),
      longitude: double.parse(longitude.toStringAsFixed(6)),
    ));
  }
  return places;
}
