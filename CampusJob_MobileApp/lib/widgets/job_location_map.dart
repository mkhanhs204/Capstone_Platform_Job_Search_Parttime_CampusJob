import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import '../core/constants/app_colors.dart';
import '../core/utils/external_url_opener.dart';

/// Bản đồ hiển thị vị trí làm việc (tương đương JobLocationMap.tsx trên Web App)
class JobLocationMap extends StatefulWidget {
  final double latitude;
  final double longitude;
  final String address;
  final String? companyName;
  final double height;

  const JobLocationMap({
    super.key,
    required this.latitude,
    required this.longitude,
    required this.address,
    this.companyName,
    this.height = 220,
  });

  @override
  State<JobLocationMap> createState() => _JobLocationMapState();
}

class _JobLocationMapState extends State<JobLocationMap> {
  static const _trackAsiaTileUrl =
      'https://tiles.track-asia.com/raster-tiles/v2/{z}/{x}/{y}.png?key=your-trackasia-api-key';
  static const _googleTileUrl =
      'https://mt{s}.google.com/vt/lyrs=m&x={x}&y={y}&z={z}&hl=vi';
  static const _mobileUserAgent =
      'Mozilla/5.0 (Linux; Android 14; Pixel 7a) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Mobile Safari/537.36';

  NetworkTileProvider? _googleTileProvider;

  NetworkTileProvider _obtainGoogleTileProvider() {
    return _googleTileProvider ??= NetworkTileProvider(
      headers: <String, String>{'User-Agent': _mobileUserAgent},
    );
  }

  final MapController _mapController = MapController();
  bool _useTrackAsia = false;
  double _zoom = 15.5;

  bool get _hasValidCoords =>
      widget.latitude != 0.0 &&
      widget.longitude != 0.0 &&
      widget.latitude.abs() <= 90 &&
      widget.longitude.abs() <= 180;

  String get _googleMapsSearchUrl => _hasValidCoords
      ? 'https://www.google.com/maps/search/?api=1&query=${widget.latitude},${widget.longitude}'
      : 'https://www.google.com/maps/search/?api=1&query=${Uri.encodeComponent(widget.address)}';

  void _recenter() {
    if (!_hasValidCoords) return;
    _zoom = 15.5;
    _mapController.move(LatLng(widget.latitude, widget.longitude), _zoom);
  }

  void _zoomBy(double delta) {
    if (!_hasValidCoords) return;
    _zoom = (_zoom + delta).clamp(4.0, 19.0);
    _mapController.move(_mapController.camera.center, _zoom);
  }

  @override
  void dispose() {
    _mapController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final pinLabel = widget.address.isNotEmpty
        ? widget.address
        : (widget.companyName?.isNotEmpty == true
            ? widget.companyName!
            : 'Vị trí làm việc');

    return Container(
      decoration: BoxDecoration(
        color: AppColors.snow,
        borderRadius: BorderRadius.circular(18),
        border: Border.all(color: AppColors.rule),
      ),
      clipBehavior: Clip.antiAlias,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Container(
            color: Colors.white,
            padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
            child: Wrap(
              spacing: 8,
              runSpacing: 6,
              alignment: WrapAlignment.spaceBetween,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                Wrap(
                  spacing: 6,
                  runSpacing: 4,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: [
                    const Icon(Icons.map_outlined,
                        size: 16, color: AppColors.primary),
                    const Text(
                      'Bản đồ vị trí',
                      style: TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w800,
                        color: AppColors.navy,
                      ),
                    ),
                    if (_hasValidCoords)
                      Container(
                        padding: const EdgeInsets.symmetric(
                            horizontal: 7, vertical: 2),
                        decoration: BoxDecoration(
                          color: AppColors.sky,
                          borderRadius: BorderRadius.circular(12),
                        ),
                        child: Text(
                          _useTrackAsia ? 'TrackAsia' : 'Google',
                          style: const TextStyle(
                            fontSize: 10,
                            fontWeight: FontWeight.w700,
                            color: AppColors.primary,
                          ),
                        ),
                      ),
                  ],
                ),
                Wrap(
                  spacing: 6,
                  runSpacing: 4,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: [
                    if (_hasValidCoords) ...[
                      InkWell(
                        onTap: () => setState(() {
                          _googleTileProvider = null;
                          _useTrackAsia = !_useTrackAsia;
                        }),
                        borderRadius: BorderRadius.circular(14),
                        child: Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 8, vertical: 4),
                          decoration: BoxDecoration(
                            color: AppColors.snow,
                            borderRadius: BorderRadius.circular(14),
                            border: Border.all(color: AppColors.rule),
                          ),
                          child: Text(
                            _useTrackAsia ? 'Google' : 'TrackAsia',
                            style: const TextStyle(
                              fontSize: 11,
                              fontWeight: FontWeight.w600,
                              color: AppColors.navy,
                            ),
                          ),
                        ),
                      ),
                      InkWell(
                        onTap: _recenter,
                        borderRadius: BorderRadius.circular(14),
                        child: Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 8, vertical: 4),
                          decoration: BoxDecoration(
                            color: AppColors.snow,
                            borderRadius: BorderRadius.circular(14),
                            border: Border.all(color: AppColors.rule),
                          ),
                          child: const Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              Icon(Icons.my_location_rounded,
                                  size: 12, color: AppColors.navy),
                              SizedBox(width: 3),
                              Text(
                                'Về ghim',
                                style: TextStyle(
                                  fontSize: 11,
                                  fontWeight: FontWeight.w600,
                                  color: AppColors.navy,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ),
                    ],
                    InkWell(
                      onTap: () async {
                        final ok =
                            await ExternalUrlOpener.open(_googleMapsSearchUrl);
                        if (!ok && context.mounted) {
                          ScaffoldMessenger.of(context).showSnackBar(
                            const SnackBar(
                              content: Text(
                                  'Không thể mở Google Maps trên thiết bị này.'),
                            ),
                          );
                        }
                      },
                      borderRadius: BorderRadius.circular(14),
                      child: const Padding(
                        padding:
                            EdgeInsets.symmetric(horizontal: 4, vertical: 4),
                        child: Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Text(
                              'Google Maps',
                              style: TextStyle(
                                fontSize: 11.5,
                                fontWeight: FontWeight.w700,
                                color: AppColors.primary,
                              ),
                            ),
                            SizedBox(width: 2),
                            Icon(Icons.open_in_new_rounded,
                                size: 13, color: AppColors.primary),
                          ],
                        ),
                      ),
                    ),
                  ],
                ),
              ],
            ),
          ),
          const Divider(height: 1, color: AppColors.rule),
          if (!_hasValidCoords)
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 22),
              color: AppColors.snow,
              child: Column(
                children: [
                  const Icon(Icons.location_off_outlined,
                      size: 30, color: AppColors.textMuted),
                  const SizedBox(height: 8),
                  Text(
                    pinLabel,
                    textAlign: TextAlign.center,
                    style: const TextStyle(
                      fontSize: 13,
                      fontWeight: FontWeight.w700,
                      color: AppColors.navy,
                    ),
                  ),
                  const SizedBox(height: 4),
                  const Text(
                    'Tin tuyển dụng chưa có tọa độ bản đồ chi tiết.',
                    style:
                        TextStyle(fontSize: 11.5, color: AppColors.textMuted),
                  ),
                  if (widget.address.trim().isNotEmpty) ...[
                    const SizedBox(height: 10),
                    OutlinedButton.icon(
                      onPressed: () =>
                          ExternalUrlOpener.open(_googleMapsSearchUrl),
                      icon: const Icon(Icons.open_in_new_rounded, size: 15),
                      label: const Text('Tìm địa chỉ trên Google Maps'),
                    ),
                  ],
                ],
              ),
            )
          else
            SizedBox(
              height: widget.height,
              child: Stack(
                children: [
                  FlutterMap(
                    mapController: _mapController,
                    options: MapOptions(
                      initialCenter: LatLng(widget.latitude, widget.longitude),
                      initialZoom: _zoom,
                      minZoom: 4,
                      maxZoom: 19,
                    ),
                    children: [
                      if (_useTrackAsia)
                        TileLayer(
                          key: const ValueKey('trackasia-tiles'),
                          urlTemplate: _trackAsiaTileUrl,
                          tileDimension: 512,
                          zoomOffset: -1,
                          minNativeZoom: 1,
                          maxNativeZoom: 16,
                          userAgentPackageName: 'vn.campusjob.mobileapp',
                        )
                      else
                        TileLayer(
                          key: const ValueKey('google-tiles'),
                          urlTemplate: _googleTileUrl,
                          subdomains: const ['0', '1', '2', '3'],
                          maxNativeZoom: 20,
                          tileProvider: _obtainGoogleTileProvider(),
                        ),
                      MarkerLayer(
                        markers: [
                          Marker(
                            point: LatLng(widget.latitude, widget.longitude),
                            width: 220,
                            height: 84,
                            alignment: Alignment.topCenter,
                            child: Column(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Container(
                                  constraints:
                                      const BoxConstraints(maxWidth: 210),
                                  padding: const EdgeInsets.symmetric(
                                      horizontal: 10, vertical: 4),
                                  decoration: BoxDecoration(
                                    color: Colors.white,
                                    borderRadius: BorderRadius.circular(20),
                                    border: Border.all(
                                        color: AppColors.rule, width: 1.2),
                                    boxShadow: [
                                      BoxShadow(
                                        color:
                                            Colors.black.withValues(alpha: 0.16),
                                        blurRadius: 8,
                                        offset: const Offset(0, 3),
                                      ),
                                    ],
                                  ),
                                  child: Text(
                                    pinLabel,
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: const TextStyle(
                                      fontSize: 11,
                                      fontWeight: FontWeight.w700,
                                      color: AppColors.navy,
                                    ),
                                  ),
                                ),
                                const SizedBox(height: 3),
                                Container(
                                  width: 34,
                                  height: 34,
                                  decoration: BoxDecoration(
                                    color: const Color(0xFFDC2626),
                                    shape: BoxShape.circle,
                                    border: Border.all(
                                        color: Colors.white, width: 2.5),
                                    boxShadow: [
                                      BoxShadow(
                                        color:
                                            Colors.black.withValues(alpha: 0.28),
                                        blurRadius: 8,
                                        offset: const Offset(0, 3),
                                      ),
                                    ],
                                  ),
                                  child: const Icon(
                                    Icons.location_on_rounded,
                                    color: Colors.white,
                                    size: 19,
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ],
                      ),
                    ],
                  ),
                  Positioned(
                    left: 10,
                    top: 10,
                    child: Container(
                      decoration: BoxDecoration(
                        color: Colors.white,
                        borderRadius: BorderRadius.circular(10),
                        boxShadow: [
                          BoxShadow(
                            color: Colors.black.withValues(alpha: 0.14),
                            blurRadius: 6,
                          ),
                        ],
                      ),
                      child: Column(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          InkWell(
                            onTap: () => _zoomBy(1),
                            child: const Padding(
                              padding: EdgeInsets.all(6),
                              child: Icon(Icons.add_rounded,
                                  size: 18, color: AppColors.navy),
                            ),
                          ),
                          const Divider(height: 1, color: AppColors.rule),
                          InkWell(
                            onTap: () => _zoomBy(-1),
                            child: const Padding(
                              padding: EdgeInsets.all(6),
                              child: Icon(Icons.remove_rounded,
                                  size: 18, color: AppColors.navy),
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ],
              ),
            ),
        ],
      ),
    );
  }
}
