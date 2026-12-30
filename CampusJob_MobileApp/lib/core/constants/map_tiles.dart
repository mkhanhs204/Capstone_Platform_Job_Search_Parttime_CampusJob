/// Địa chỉ ảnh bản đồ TrackAsia. Truyền key khi build:
/// `--dart-define=TRACKASIA_API_KEY=...`
class MapTiles {
  static const String _trackAsiaKey = String.fromEnvironment('TRACKASIA_API_KEY',
      defaultValue: 'your-trackasia-api-key');

  static const String trackAsiaKey = _trackAsiaKey;

  static const String trackAsia =
      'https://tiles.track-asia.com/raster-tiles/v2/{z}/{x}/{y}.png?key=$_trackAsiaKey';
}
