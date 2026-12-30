import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:geolocator/geolocator.dart';
import 'package:latlong2/latlong.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/constants/map_tiles.dart';
import '../../core/services/job_discovery_api.dart';
import '../../core/utils/map_zoom_clusterer.dart';
import '../../models/job_discovery_models.dart';
import '../../models/journey_models.dart';
import '../../models/schedule_model.dart';
import '../../providers/auth_provider.dart';
import '../../providers/job_map_discovery_provider.dart';
import '../../providers/job_provider.dart';
import '../../providers/journey_route_provider.dart';
import '../../providers/second_shift_controller.dart';
import '../../providers/schedule_provider.dart';
import '../../widgets/map/journey_guide.dart';
import '../../widgets/map/journey_planner_sheet.dart';
import '../../widgets/map/journey_route_layer.dart';
import '../../widgets/map/journey_route_sheet.dart';
import '../../widgets/map/map_bottom_sheet.dart';
import '../../widgets/map/map_marker_widgets.dart';
import '../../widgets/map/map_search_and_filter_sheets.dart';
import '../../widgets/map/map_white_header.dart';
import '../../widgets/map/second_shift_section.dart';
import '../jobs/job_detail_screen.dart';

/// Màn hình Bản đồ khám phá việc làm toàn màn hình (UX mới đồng bộ với Web):
/// - Nền trắng 2 hàng ở trên (Thanh tìm kiếm hợp nhất + Dải chip & tất cả nhóm ngành)
/// - Nền bản đồ mặc định Google Maps tiếng Việt nét 2x (chuyển đổi TrackAsia qua nút 🗺)
/// - Zoom < 14: Ô tròn cam `#FF6300` cộng dồn tổng số job động theo từng mức zoom
/// - Zoom >= 14: Thẻ tag trắng tên việc + lương kèm chấm cam neo cố định tại tọa độ thực
/// - GPS 1 chạm, Quanh trường / Nhà 3–5–7 km, Hành chính kép, Đi có kịp không?, Bottom Sheet 3 nấc
class JobMapExplorerScreen extends StatefulWidget {
  final String? initialKeyword;
  final int? initialCategoryId;
  final bool initialUrgentOnly;
  final String? initialProvinceCode;
  final bool autoTriggerGps;
  final bool autoInitialize;

  /// Chỉ dùng cho kiểm thử: thay dịch vụ gọi API.
  final JobMapDiscoveryProvider? provider;
  final JobDiscoveryApi? journeyApi;

  /// Mở thẳng đường đi của một việc (từ nút "Xem đường đi" ở màn khác).
  final int? initialJourneyJobId;
  final String? initialShiftRef;
  final String? initialWorkDate;
  final String? initialStartTime;
  final String? initialEndTime;

  /// Mở thẳng "Tìm ca 2 cùng ngày" sau khi vẽ xong ca 1.
  final bool initialSecondShift;

  const JobMapExplorerScreen({
    super.key,
    this.initialKeyword,
    this.initialCategoryId,
    this.initialUrgentOnly = false,
    this.initialProvinceCode,
    this.autoTriggerGps = false,
    this.autoInitialize = true,
    this.initialJourneyJobId,
    this.initialShiftRef,
    this.initialWorkDate,
    this.initialStartTime,
    this.initialEndTime,
    this.initialSecondShift = false,
    this.provider,
    this.journeyApi,
  });

  @override
  State<JobMapExplorerScreen> createState() => _JobMapExplorerScreenState();
}

class _JobMapExplorerScreenState extends State<JobMapExplorerScreen> {
  static const _googleTileUrl =
      'https://mt{s}.google.com/vt/lyrs=m&x={x}&y={y}&z={z}&hl=vi';
  static const _trackAsiaTileUrl =
      MapTiles.trackAsia;
  static const _mobileUserAgent =
      'Mozilla/5.0 (Linux; Android 14; Pixel 7a) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Mobile Safari/537.36';

  NetworkTileProvider? _googleTileProvider;

  NetworkTileProvider _obtainGoogleTileProvider() {
    return _googleTileProvider ??= NetworkTileProvider(
      headers: <String, String>{'User-Agent': _mobileUserAgent},
    );
  }

  late final JobMapDiscoveryProvider _provider;
  late final JourneyRouteProvider _routes;
  late final SecondShiftController _secondShift;
  Object? _fittedPlan;
  final MapController _mapController = MapController();
  final DraggableScrollableController _sheetController =
      DraggableScrollableController();

  double _liveZoom = 11.8;
  LatLngBounds? _liveBounds;
  int _lastHandledCameraNonce = 0;
  bool _mapReady = false;
  bool _legendOpen = false;
  bool _suppressNextMovePrompt = false;
  String? _lastAutoExpandedMultiKey;

  /// Việc đang chờ người dùng chọn điểm đi rồi mới tính.
  Future<void> Function()? _pendingOpen;
  bool _journeySheetOpen = false;
  bool _secondRequested = false;
  final GlobalKey _secondSectionKey = GlobalKey();

  @override
  void initState() {
    super.initState();
    _provider = widget.provider ?? JobMapDiscoveryProvider();
    _provider.addListener(_onProviderUpdate);
    _routes = JourneyRouteProvider(_provider,
        api: widget.journeyApi, loadSchedule: _loadSchedule);
    _routes.addListener(_onRoutesUpdate);
    _secondShift = SecondShiftController(_routes, api: widget.journeyApi);

    if (widget.autoInitialize) {
      WidgetsBinding.instance.addPostFrameCallback((_) async {
        if (!mounted) return;
        _routes.prepareSchedule();
        final jobProv = context.read<JobProvider>();
        if (jobProv.categories.isEmpty) {
          jobProv.fetchCategories();
        }
        await _provider.initialize(
          initialKeyword: widget.initialKeyword,
          initialCategoryId: widget.initialCategoryId,
          initialUrgentOnly: widget.initialUrgentOnly,
          initialProvinceCode: widget.initialProvinceCode,
          autoTriggerGps: widget.autoTriggerGps,
        );
        _openInitialJourney();
      });
    } else {
      WidgetsBinding.instance
          .addPostFrameCallback((_) => _openInitialJourney());
    }
  }

  void _openInitialJourney() {
    final jobId = widget.initialJourneyJobId;
    if (mounted && jobId != null && jobId > 0) {
      _openRoute(
        jobId,
        shiftRef: widget.initialShiftRef,
        workDate: widget.initialWorkDate,
        startTime: widget.initialStartTime,
        endTime: widget.initialEndTime,
        second: widget.initialSecondShift,
      );
    }
  }

  /// Chỉ đọc thời khóa biểu, và không đọc lại khi người dùng còn thay đổi chưa lưu.
  Future<JobSeekerScheduleOverviewDto?> _loadSchedule() async {
    if (!mounted) return null;
    final user = context.read<AuthProvider>().currentUser;
    if (user == null || user.isRecruiter) return null;
    final schedule = context.read<ScheduleProvider>();
    if (!schedule.hasUnsavedWeeklyChanges) await schedule.fetchMySchedule();
    return schedule.scheduleOverview;
  }

  Future<void> _openRoute(
    int jobId, {
    String? shiftRef,
    String? workDate,
    String? startTime,
    String? endTime,
    bool second = false,
  }) async {
    _provider.closeSelectedPin();
    // Chưa có điểm đi thì hỏi trước, chọn xong tính tiếp đúng việc đó.
    if (_provider.journeyOrigin == null &&
        _provider.fallbackJourneyOrigin == null) {
      _pendingOpen = () => _openRoute(jobId,
          shiftRef: shiftRef,
          workDate: workDate,
          startTime: startTime,
          endTime: endTime,
          second: second);
      _openJourneySheet();
      return;
    }
    final opening = _routes.openForJob(jobId,
        shiftRef: shiftRef,
        workDate: workDate,
        startTime: startTime,
        endTime: endTime);
    // Đặt sau lời gọi: mở việc mới đóng đường cũ, việc đóng đó xóa cờ.
    _secondRequested = second;
    final opened = await opening;
    if (!mounted || opened) return;
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(
      content: Text(_provider.journeyError ??
          'Chưa tính được đường đi. Vui lòng thử lại.'),
    ));
  }

  void _showRoute(int jobId, [JourneyOccurrenceEvaluationDto? occurrence]) {
    if (occurrence == null) {
      _openRoute(jobId);
      return;
    }
    final title = _provider.journeyResult?.results
            .where((item) => item.jobId == jobId)
            .firstOrNull
            ?.title ??
        'Đường đi';
    _provider.closeSelectedPin();
    // Xem đường ca khác thì thôi mở thẳng ca 2.
    _secondRequested = false;
    _routes.showShift(jobId, title, occurrence);
  }

  void _onRoutesUpdate() {
    if (!mounted) return;
    setState(() {});
    // Đã rời đường của ca 1 thì không tự nhảy sang ca 2 ở lần xem sau.
    if (!_routes.isOpen) _secondRequested = false;
    if (_secondRequested &&
        (_routes.status == JourneyRouteStatus.ready ||
            _routes.status == JourneyRouteStatus.error)) {
      _secondRequested = false;
      if (_routes.plan?.status == 'OK') scheduleMicrotask(_findAndReveal);
    }
    // Chỉ canh khung khi có kết quả mới, không canh lại khi đổi tuyến.
    final plan = _routes.plan;
    if (plan == null) {
      _fittedPlan = null;
      return;
    }
    if (identical(plan, _fittedPlan) || !_mapReady) return;
    _fittedPlan = plan;
    final points = routePoints(_routes);
    if (points.length < 2) return;
    final size = _mapController.camera.nonRotatedSize;
    _suppressNextMovePrompt = true;
    _mapController.fitCamera(CameraFit.bounds(
      bounds: LatLngBounds.fromPoints(points),
      // Bảng đường đi che nửa dưới bản đồ.
      padding: EdgeInsets.fromLTRB(32, 40, 32, size.height * 0.52),
      maxZoom: 16,
    ));
    _liveZoom = _mapController.camera.zoom;
    _liveBounds = _mapController.camera.visibleBounds;
  }

  void _onProviderUpdate() {
    if (!mounted) return;
    final pending = _pendingOpen;
    if (pending != null && _provider.journeyOrigin != null) {
      _pendingOpen = null;
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (!mounted) return;
        if (_journeySheetOpen) Navigator.pop(context);
        pending();
      });
      WidgetsBinding.instance.ensureVisualUpdate();
    }
    if (_provider.mapProvider != 'google') {
      _googleTileProvider = null;
    }
    // Thực thi lệnh di chuyển camera từ provider (chọn trường, GPS, chọn khu vực, đường nối hành trình)
    final cmd = _provider.cameraCommand;
    if (_mapReady && cmd != null && cmd.nonce != _lastHandledCameraNonce) {
      _lastHandledCameraNonce = cmd.nonce;
      _suppressNextMovePrompt = true;
      if (cmd.type == MapCameraCommandType.moveTo &&
          cmd.center != null &&
          cmd.zoom != null) {
        _mapController.move(cmd.center!, cmd.zoom!);
        _liveZoom = cmd.zoom!;
      } else if (cmd.type == MapCameraCommandType.fitPoints &&
          cmd.points.isNotEmpty) {
        if (cmd.points.length == 1) {
          _mapController.move(cmd.points.first, 14.8);
          _liveZoom = 14.8;
        } else {
          final bounds = LatLngBounds.fromPoints(cmd.points);
          _mapController.fitCamera(
            CameraFit.bounds(
              bounds: bounds,
              padding: const EdgeInsets.fromLTRB(44, 72, 44, 120),
              maxZoom: 15.0,
            ),
          );
          _liveZoom = _mapController.camera.zoom;
        }
      }
      _liveBounds = _mapController.camera.visibleBounds;
    }

    // Tự động kéo Bottom Sheet lên nấc 1 khi bấm vào ghim đa việc (jobCount > 1)
    if (_provider.hasMultiJobPinSelected &&
        _provider.selectedLocationKey != _lastAutoExpandedMultiKey) {
      _lastAutoExpandedMultiKey = _provider.selectedLocationKey;
      if (_sheetController.isAttached) {
        _sheetController.animateTo(
          0.42,
          duration: const Duration(milliseconds: 260),
          curve: Curves.easeOutCubic,
        );
      }
    } else if (!_provider.hasMultiJobPinSelected) {
      _lastAutoExpandedMultiKey = null;
    }
  }

  @override
  void dispose() {
    _routes.removeListener(_onRoutesUpdate);
    _secondShift.dispose();
    _routes.dispose();
    _provider.removeListener(_onProviderUpdate);
    _provider.dispose();
    _mapController.dispose();
    _sheetController.dispose();
    super.dispose();
  }

  void _zoomBy(double delta) {
    if (!_mapReady) return;
    final next = (_mapController.camera.zoom + delta).clamp(4.5, 19.0);
    _suppressNextMovePrompt = true;
    _mapController.move(_mapController.camera.center, next);
    setState(() {
      _liveZoom = next;
      _liveBounds = _mapController.camera.visibleBounds;
    });
  }

  void _openUnifiedSearch() {
    showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => MapUnifiedSearchSheet(provider: _provider),
    );
  }

  void _openCampusSheet() {
    showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => MapCampusSheet(provider: _provider),
    );
  }

  void _openAdvancedFilters() {
    final categories = context.read<JobProvider>().categories;
    showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => MapAdvancedFilterSheet(
        provider: _provider,
        categories: categories,
      ),
    );
  }

  void _openSalaryQuickSheet() {
    showModalBottomSheet<void>(
      context: context,
      backgroundColor: Colors.white,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
      ),
      builder: (ctx) {
        final options = const [
          ('', 'Mọi mức lương'),
          ('low', 'Dưới 25K / giờ'),
          ('mid', '25K – 40K / giờ'),
          ('high', 'Trên 40K / giờ'),
        ];
        return SafeArea(
          child: Padding(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 16),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  '💰 Chọn khoảng lương theo giờ',
                  style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800),
                ),
                const SizedBox(height: 8),
                for (final opt in options)
                  ListTile(
                    dense: true,
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(12),
                    ),
                    selected: _provider.pay == opt.$1,
                    selectedTileColor: const Color(0xFFEEF4FF),
                    title: Text(
                      opt.$2,
                      style: TextStyle(
                        fontWeight: FontWeight.w700,
                        color: _provider.pay == opt.$1
                            ? AppColors.primary
                            : const Color(0xFF0F172A),
                      ),
                    ),
                    trailing: _provider.pay == opt.$1
                        ? const Icon(Icons.check_rounded,
                            color: AppColors.primary)
                        : null,
                    onTap: () {
                      Navigator.pop(ctx);
                      _provider.setPay(opt.$1);
                    },
                  ),
              ],
            ),
          ),
        );
      },
    );
  }

  void _openJourneySheet({int? focusJobId}) {
    if (focusJobId != null) {
      _provider.evaluateJourneyNow(extraJobIds: [focusJobId]);
    }
    _journeySheetOpen = true;
    showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => JourneyPlannerSheet(
        provider: _provider,
        onChooseSchool: _chooseSchool,
        onPickOriginOnMap: _provider.startPickJourneyOriginOnMap,
        onPickDestinationOnMap: _provider.startPickJourneyDestinationOnMap,
        onShowLinkClosedSheet: () {},
        onShowRoute: (job, occurrence) => _showRoute(job.jobId, occurrence),
      ),
    ).whenComplete(() {
      _journeySheetOpen = false;
      // Đóng bảng mà không chọn điểm đi thì thôi, không tính nữa.
      if (_provider.journeyOrigin == null && !_provider.isPickingPointOnMap) {
        _pendingOpen = null;
      }
    });
  }

  /// Đổi trường khi đang xem đường hoặc đang chọn ca thì tính lại đúng việc đó.
  void _chooseSchool(JourneyOriginDraft school) {
    final target = _routes.isOpen ? _routes.askDepart ?? _routes.shown : null;
    final choosing = _routes.isOpen ? _routes.chooser?.jobId : null;
    _provider.chooseSchoolOrigin(school);
    if (target == null && choosing == null) return;
    // Đóng bảng nhập để thấy kết quả mới.
    if (_journeySheetOpen) Navigator.pop(context);
    if (target != null) {
      _routes.showShift(target.jobId, target.title, target.occurrence);
    } else {
      _openRoute(choosing!);
    }
  }

  /// Tìm ca 2 rồi cuộn tới danh sách, vì phần này nằm cuối bảng đường đi.
  Future<void> _findAndReveal() async {
    await _secondShift.find();
    if (!mounted) return;
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final section = _secondSectionKey.currentContext;
      if (section == null || !section.mounted) return;
      Scrollable.ensureVisible(section,
          duration: const Duration(milliseconds: 300));
    });
    WidgetsBinding.instance.ensureVisualUpdate();
  }

  List<Marker> _buildJobMarkers(JobMapDiscoveryProvider p) {
    final markers = <Marker>[];

    // 1. Chấm tâm tìm kiếm (Trường / Nhà / GPS / Điểm đi hành trình)
    final rc = p.activeRadiusCenter;
    if (rc != null) {
      markers.add(
        Marker(
          point: LatLng(rc.latitude, rc.longitude),
          width: 22,
          height: 22,
          alignment: Alignment.center,
          child: Container(
            decoration: BoxDecoration(
              color: rc.originKind == 'gps'
                  ? AppColors.primary
                  : const Color(0xFF0F172A),
              shape: BoxShape.circle,
              border: Border.all(color: Colors.white, width: 3),
              boxShadow: [
                BoxShadow(
                  color: AppColors.primary.withValues(alpha: 0.38),
                  blurRadius: 8,
                ),
              ],
            ),
          ),
        ),
      );
    }

    // 2. Nhãn điểm A / Việc / B khi đang hiển thị đường nối hành trình 2 chặng
    if (p.showJourneyLink &&
        _routes.routedLegs.length < 2 &&
        p.journeyOrigin != null &&
        p.journeyAfterShift?.destination != null &&
        p.journeyLinkedJob?.latitude != null &&
        p.journeyLinkedJob?.longitude != null) {
      final linkPoints = [
        (LatLng(p.journeyOrigin!.latitude, p.journeyOrigin!.longitude), 'A'),
        (
          LatLng(p.journeyLinkedJob!.latitude!, p.journeyLinkedJob!.longitude!),
          'Việc'
        ),
        (
          LatLng(
            p.journeyAfterShift!.destination!.latitude,
            p.journeyAfterShift!.destination!.longitude,
          ),
          'B'
        ),
      ];
      for (final item in linkPoints) {
        markers.add(
          Marker(
            point: item.$1,
            width: 52,
            height: 26,
            alignment: Alignment.topCenter,
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
              decoration: BoxDecoration(
                color: const Color(0xFF3730A3),
                borderRadius: BorderRadius.circular(999),
                border: Border.all(color: Colors.white, width: 1.5),
              ),
              alignment: Alignment.center,
              child: Text(
                item.$2,
                style: const TextStyle(
                  color: Colors.white,
                  fontSize: 10.5,
                  fontWeight: FontWeight.w800,
                ),
              ),
            ),
          ),
        );
      }
    }

    // 3. Chế độ lưới mật độ (grid) từ backend
    if (p.responseMode == 'grid') {
      for (final cell in p.gridCells) {
        final d = OrangeClusterMarker.diameterForCount(cell.jobCount) + 8;
        markers.add(
          Marker(
            point: LatLng(cell.latitude, cell.longitude),
            width: d,
            height: d,
            alignment: Alignment.center,
            child: OrangeClusterMarker(
              count: cell.jobCount,
              onTap: () {
                if (p.isPickingPointOnMap) return;
                _suppressNextMovePrompt = true;
                _mapController.fitCamera(
                  CameraFit.bounds(
                    bounds: LatLngBounds(
                      LatLng(cell.minLat, cell.minLng),
                      LatLng(cell.maxLat, cell.maxLng),
                    ),
                    padding: const EdgeInsets.all(48),
                    maxZoom: 16.0,
                  ),
                );
                setState(() {
                  _liveZoom = _mapController.camera.zoom;
                  _liveBounds = _mapController.camera.visibleBounds;
                });
              },
            ),
          ),
        );
      }
      return markers;
    }

    // 4. Zoom < 14: Ô tròn cam `#FF6300` gom cụm & cộng dồn số job động theo mức zoom
    if (_liveZoom < mapDetailTagZoom) {
      final clusters = clusterLocationsByZoom(p.locations, _liveZoom);
      for (final cluster in clusters) {
        final d = OrangeClusterMarker.diameterForCount(cluster.totalJobCount) + 8;
        markers.add(
          Marker(
            point: LatLng(cluster.latitude, cluster.longitude),
            width: d,
            height: d,
            alignment: Alignment.center,
            child: OrangeClusterMarker(
              count: cluster.totalJobCount,
              onTap: () {
                if (p.isPickingPointOnMap) return;
                if (cluster.isSinglePin) {
                  _suppressNextMovePrompt = true;
                  final targetZoom = _liveZoom < 14.8 ? 14.8 : _liveZoom;
                  _mapController.move(
                    LatLng(
                      cluster.primaryPin.latitude,
                      cluster.primaryPin.longitude,
                    ),
                    targetZoom,
                  );
                  setState(() {
                    _liveZoom = targetZoom;
                    _liveBounds = _mapController.camera.visibleBounds;
                  });
                  p.openLocationPin(cluster.primaryPin.locationKey);
                } else {
                  _suppressNextMovePrompt = true;
                  final nextZoom = (_liveZoom + 1.6).clamp(10.0, 16.5);
                  _mapController.move(
                    LatLng(cluster.latitude, cluster.longitude),
                    nextZoom,
                  );
                  setState(() {
                    _liveZoom = nextZoom;
                    _liveBounds = _mapController.camera.visibleBounds;
                  });
                }
              },
            ),
          ),
        );
      }
      return markers;
    }

    // 5. Zoom >= 14: Thẻ tag trắng tên việc + lương neo cố định vào chấm cam tại đúng [lat, lng]
    final evalMap = p.journeyEvaluationMap;
    List<MapLocationPinDto> visiblePins = p.locations;
    final b = _liveBounds;
    if (b != null && p.locations.length > 30) {
      final latPad = ((b.north - b.south) * 0.25).clamp(0.004, 0.2);
      final lngPad = ((b.east - b.west) * 0.25).clamp(0.004, 0.2);
      visiblePins = p.locations.where((loc) {
        if (loc.locationKey == p.selectedLocationKey) return true;
        return loc.latitude >= b.south - latPad &&
            loc.latitude <= b.north + latPad &&
            loc.longitude >= b.west - lngPad &&
            loc.longitude <= b.east + lngPad;
      }).toList();
    }
    if (visiblePins.length > 90) {
      visiblePins = [...visiblePins]
        ..sort((a, b) {
          if (a.locationKey == p.selectedLocationKey) return -1;
          if (b.locationKey == p.selectedLocationKey) return 1;
          if (a.hasUrgent != b.hasUrgent) return a.hasUrgent ? -1 : 1;
          return b.jobCount.compareTo(a.jobCount);
        });
      visiblePins = visiblePins.take(90).toList();
    }

    // Đưa ghim đang chọn xuống cuối danh sách để luôn vẽ nổi trên cùng (z-index cao nhất)
    final orderedPins = [
      ...visiblePins.where((l) => l.locationKey != p.selectedLocationKey),
      ...visiblePins.where((l) => l.locationKey == p.selectedLocationKey),
    ];

    for (final pin in orderedPins) {
      Color? journeyDot;
      if (evalMap.isNotEmpty) {
        final verdicts = pin.previewJobs
            .map((j) => evalMap[j.jobId]?.summaryVerdict)
            .whereType<String>()
            .toList();
        if (verdicts.contains('ON_TIME_WITH_BUFFER')) {
          journeyDot = const Color(0xFF10B981);
        } else if (verdicts.contains('SHORT_BUFFER') ||
            verdicts.contains('AT_RISK_LATE')) {
          journeyDot = const Color(0xFFF59E0B);
        } else if (verdicts.contains('LATE')) {
          journeyDot = const Color(0xFFEF4444);
        }
      }

      markers.add(
        Marker(
          point: LatLng(pin.latitude, pin.longitude),
          width: PinnedJobTagMarker.markerWidth,
          height: PinnedJobTagMarker.markerHeight,
          alignment: Alignment.center,
          child: PinnedJobTagMarker(
            pin: pin,
            isSelected: pin.locationKey == p.selectedLocationKey,
            passthrough: p.isPickingPointOnMap,
            statusDotColor: journeyDot,
            onTap: () => p.openLocationPin(pin.locationKey),
          ),
        ),
      );
    }

    return markers;
  }

  @override
  Widget build(BuildContext context) {
    final categories = context.watch<JobProvider>().categories;
    final initialCam = resolveProvinceCamera(widget.initialProvinceCode ?? '01');

    return ChangeNotifierProvider.value(
      value: _provider,
      child: Consumer<JobMapDiscoveryProvider>(
        builder: (context, p, _) {
          final radiusCenter = p.activeRadiusCenter;
          final radiusPolyPoints = radiusCenter != null
              ? buildRadiusCirclePoints(
                  radiusCenter.latitude,
                  radiusCenter.longitude,
                  radiusCenter.radiusKm,
                )
              : const <LatLng>[];

          final topBannerOffset = p.hasCustomScope ? 54.0 : 12.0;

          return PopScope(
            // Nút quay lại đóng đường đi trước, rồi mới rời bản đồ.
            canPop: !_routes.isOpen,
            onPopInvokedWithResult: (didPop, _) {
              if (!didPop) _routes.close();
            },
            child: Scaffold(
            backgroundColor: Colors.white,
            body: Column(
              children: [
                // HEADER TRẮNG 2 HÀNG
                MapWhiteHeader(
                  provider: p,
                  categories: categories,
                  onBack: () => Navigator.pop(context),
                  onOpenSearch: _openUnifiedSearch,
                  onOpenAdvancedFilters: _openAdvancedFilters,
                  onOpenCampusSheet: _openCampusSheet,
                  onOpenSalarySheet: _openSalaryQuickSheet,
                ),

                // KHÔNG GIAN BẢN ĐỒ + OVERLAY + BOTTOM SHEET
                Expanded(
                  child: Stack(
                    children: [
                      FlutterMap(
                        mapController: _mapController,
                        options: MapOptions(
                          initialCenter: initialCam.center,
                          initialZoom: initialCam.zoom,
                          minZoom: 4.5,
                          maxZoom: 19.0,
                          interactionOptions: const InteractionOptions(
                            flags: InteractiveFlag.all & ~InteractiveFlag.rotate,
                          ),
                          onMapReady: () {
                            _mapReady = true;
                            _liveZoom = _mapController.camera.zoom;
                            _liveBounds = _mapController.camera.visibleBounds;
                            _onProviderUpdate();
                            if (mounted) setState(() {});
                          },
                          onTap: (_, point) async {
                            final resuming = _pendingOpen != null;
                            final res = await p.handleMapTap(point);
                            if (res == 'journey' && mounted && !resuming) {
                              _openJourneySheet();
                            }
                          },
                          onPositionChanged: (camera, hasGesture) {
                            final prevBucket = _liveZoom.floor();
                            final prevWasTag = _liveZoom >= mapDetailTagZoom;
                            final nextZoom = camera.zoom;
                            final nextBucket = nextZoom.floor();
                            final nextIsTag = nextZoom >= mapDetailTagZoom;
                            _liveZoom = nextZoom;
                            _liveBounds = camera.visibleBounds;

                            if (prevBucket != nextBucket ||
                                prevWasTag != nextIsTag) {
                              setState(() {});
                            }
                          },
                          onMapEvent: (event) {
                            if (event is MapEventMoveEnd ||
                                event is MapEventFlingAnimationEnd ||
                                event is MapEventDoubleTapZoomEnd) {
                              final cam = _mapController.camera;
                              _liveZoom = cam.zoom;
                              _liveBounds = cam.visibleBounds;
                              if (mounted) setState(() {});

                              if (_suppressNextMovePrompt) {
                                _suppressNextMovePrompt = false;
                                return;
                              }
                              final b = cam.visibleBounds;
                              p.onCameraChanged(
                                cam.zoom,
                                ViewportBoundsDto(
                                  minLat: double.parse(
                                      b.south.toStringAsFixed(5)),
                                  minLng:
                                      double.parse(b.west.toStringAsFixed(5)),
                                  maxLat: double.parse(
                                      b.north.toStringAsFixed(5)),
                                  maxLng:
                                      double.parse(b.east.toStringAsFixed(5)),
                                ),
                              );
                            }
                          },
                        ),
                        children: [
                          if (p.mapProvider == 'google')
                            TileLayer(
                              key: const ValueKey('google-tiles'),
                              urlTemplate: _googleTileUrl,
                              subdomains: const ['0', '1', '2', '3'],
                              maxNativeZoom: 20,
                              tileProvider: _obtainGoogleTileProvider(),
                            )
                          else
                            TileLayer(
                              key: const ValueKey('trackasia-tiles'),
                              urlTemplate: _trackAsiaTileUrl,
                              tileDimension: 512,
                              zoomOffset: -1,
                              minNativeZoom: 1,
                              maxNativeZoom: 16,
                              userAgentPackageName: 'vn.campusjob.mobileapp',
                            ),
                          if (radiusPolyPoints.isNotEmpty)
                            PolygonLayer(
                              polygons: [
                                Polygon(
                                  points: radiusPolyPoints,
                                  color: AppColors.primary
                                      .withValues(alpha: 0.08),
                                  borderColor: AppColors.primary,
                                  borderStrokeWidth: 2,
                                ),
                              ],
                            ),
                          if (p.showJourneyLink &&
                              _routes.routedLegs.length < 2 &&
                              p.journeyOrigin != null &&
                              p.journeyAfterShift?.destination != null &&
                              p.journeyLinkedJob?.latitude != null &&
                              p.journeyLinkedJob?.longitude != null)
                            PolylineLayer(
                              polylines: [
                                Polyline(
                                  points: [
                                    LatLng(
                                      p.journeyOrigin!.latitude,
                                      p.journeyOrigin!.longitude,
                                    ),
                                    LatLng(
                                      p.journeyLinkedJob!.latitude!,
                                      p.journeyLinkedJob!.longitude!,
                                    ),
                                    LatLng(
                                      p.journeyAfterShift!.destination!.latitude,
                                      p.journeyAfterShift!.destination!
                                          .longitude,
                                    ),
                                  ],
                                  color: const Color(0xFF4338CA),
                                  strokeWidth: 3,
                                  pattern: const StrokePattern.dotted(
                                    spacingFactor: 2.2,
                                  ),
                                ),
                              ],
                            ),
                          JourneyRouteLayer(routes: _routes),
                          MarkerLayer(markers: _buildJobMarkers(p)),
                          MarkerLayer(
                              markers: journeyRoutePointMarkers(_routes)),
                        ],
                      ),

                      // PILL PHẠM VI ĐANG LỌC (GÓC TRÊN TRÁI)
                      if (p.hasCustomScope)
                        Positioned(
                          left: 12,
                          top: 10,
                          right: 12,
                          child: Align(
                            alignment: Alignment.centerLeft,
                            child: Container(
                              padding: const EdgeInsets.symmetric(
                                horizontal: 11,
                                vertical: 6,
                              ),
                              decoration: BoxDecoration(
                                color: const Color(0xFF0F172A)
                                    .withValues(alpha: 0.92),
                                borderRadius: BorderRadius.circular(999),
                                boxShadow: [
                                  BoxShadow(
                                    color: Colors.black.withValues(alpha: 0.2),
                                    blurRadius: 10,
                                    offset: const Offset(0, 3),
                                  ),
                                ],
                              ),
                              child: Wrap(
                                spacing: 7,
                                runSpacing: 4,
                                crossAxisAlignment: WrapCrossAlignment.center,
                                children: [
                                  Text(
                                    '${p.geoMode == JobDiscoveryGeoMode.radius && p.originKind == 'gps' ? '◎ ' : p.geoMode == JobDiscoveryGeoMode.radius && p.originKind == 'campus' ? '🏫 ' : p.geoMode == JobDiscoveryGeoMode.radius && p.originKind == 'home' ? '🏠 ' : '📍 '}${p.appliedScope.scopeLabel}',
                                    style: const TextStyle(
                                      color: Colors.white,
                                      fontSize: 11.5,
                                      fontWeight: FontWeight.w700,
                                    ),
                                  ),
                                  if (p.geoMode == JobDiscoveryGeoMode.radius)
                                    Container(
                                      padding: const EdgeInsets.all(2),
                                      decoration: BoxDecoration(
                                        color:
                                            Colors.white.withValues(alpha: 0.16),
                                        borderRadius:
                                            BorderRadius.circular(999),
                                      ),
                                      child: Row(
                                        mainAxisSize: MainAxisSize.min,
                                        children: [3.0, 5.0, 7.0].map((km) {
                                          final selected = p.radiusKm == km;
                                          return GestureDetector(
                                            onTap: () => p.setRadiusKm(km),
                                            child: Container(
                                              padding:
                                                  const EdgeInsets.symmetric(
                                                horizontal: 7,
                                                vertical: 2,
                                              ),
                                              decoration: BoxDecoration(
                                                color: selected
                                                    ? Colors.white
                                                    : Colors.transparent,
                                                borderRadius:
                                                    BorderRadius.circular(999),
                                              ),
                                              child: Text(
                                                '${km.toInt()} km',
                                                style: TextStyle(
                                                  fontSize: 10.5,
                                                  fontWeight: FontWeight.w800,
                                                  color: selected
                                                      ? AppColors.primary
                                                      : const Color(0xFFE2E8F0),
                                                ),
                                              ),
                                            ),
                                          );
                                        }).toList(),
                                      ),
                                    ),
                                  GestureDetector(
                                    onTap: p.resetScopeToProvince,
                                    child: Container(
                                      width: 20,
                                      height: 20,
                                      decoration: BoxDecoration(
                                        color:
                                            Colors.white.withValues(alpha: 0.2),
                                        shape: BoxShape.circle,
                                      ),
                                      alignment: Alignment.center,
                                      child: const Icon(
                                        Icons.close_rounded,
                                        size: 13,
                                        color: Colors.white,
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ),
                        ),

                      // PILL HƯỚNG DẪN CHẤM ĐIỂM TRÊN BẢN ĐỒ
                      if (p.isPickingPointOnMap)
                        Positioned(
                          left: 16,
                          right: 16,
                          top: topBannerOffset,
                          child: Center(
                            child: Container(
                              padding: const EdgeInsets.symmetric(
                                horizontal: 14,
                                vertical: 8,
                              ),
                              decoration: BoxDecoration(
                                color: AppColors.primary,
                                borderRadius: BorderRadius.circular(999),
                                boxShadow: [
                                  BoxShadow(
                                    color:
                                        AppColors.primary.withValues(alpha: 0.35),
                                    blurRadius: 12,
                                  ),
                                ],
                              ),
                              child: Row(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  Flexible(
                                    child: Text(
                                      p.pickingJourneyDestinationOnMap
                                          ? '📍 Chạm bản đồ để chọn điểm đến sau ca'
                                          : p.pickingJourneyOriginOnMap
                                              ? '📍 Chạm bản đồ để chọn điểm xuất phát'
                                              : '📍 Chạm bản đồ để đặt vị trí Nhà/Trọ',
                                      style: const TextStyle(
                                        color: Colors.white,
                                        fontSize: 12,
                                        fontWeight: FontWeight.w700,
                                      ),
                                    ),
                                  ),
                                  const SizedBox(width: 8),
                                  GestureDetector(
                                    onTap: p.cancelMapPicking,
                                    child: Container(
                                      padding: const EdgeInsets.symmetric(
                                        horizontal: 8,
                                        vertical: 2,
                                      ),
                                      decoration: BoxDecoration(
                                        color:
                                            Colors.white.withValues(alpha: 0.22),
                                        borderRadius:
                                            BorderRadius.circular(999),
                                      ),
                                      child: const Text(
                                        'Hủy',
                                        style: TextStyle(
                                          color: Colors.white,
                                          fontSize: 11,
                                          fontWeight: FontWeight.w800,
                                        ),
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ),
                        ),

                      // NÚT NỔI "↻ Tìm lại ở bản đồ này"
                      if (p.pendingViewport != null &&
                          !p.isPickingPointOnMap &&
                          !p.showJourneyLink)
                        Positioned(
                          left: 16,
                          right: 16,
                          top: topBannerOffset,
                          child: Center(
                            child: Material(
                              color: Colors.white,
                              borderRadius: BorderRadius.circular(999),
                              elevation: 5,
                              child: InkWell(
                                onTap: p.searchInPendingViewport,
                                borderRadius: BorderRadius.circular(999),
                                child: Container(
                                  padding: const EdgeInsets.symmetric(
                                    horizontal: 15,
                                    vertical: 8,
                                  ),
                                  decoration: BoxDecoration(
                                    borderRadius: BorderRadius.circular(999),
                                    border: Border.all(
                                      color: kMapOrange.withValues(alpha: 0.55),
                                    ),
                                  ),
                                  child: const Text(
                                    '↻ Tìm lại ở bản đồ này',
                                    style: TextStyle(
                                      fontSize: 12,
                                      fontWeight: FontWeight.w800,
                                      color: kMapOrangeDark,
                                    ),
                                  ),
                                ),
                              ),
                            ),
                          ),
                        ),

                      // GHI CHÚ ĐƯỜNG NỐI HÀNH TRÌNH A → VIỆC → B
                      if (p.showJourneyLink && _routes.routedLegs.length < 2)
                        Positioned(
                          left: 12,
                          right: 12,
                          top: topBannerOffset,
                          child: Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 12,
                              vertical: 8,
                            ),
                            decoration: BoxDecoration(
                              color: Colors.white.withValues(alpha: 0.96),
                              borderRadius: BorderRadius.circular(14),
                              border: Border.all(
                                color: const Color(0xFFC7D2FE),
                              ),
                              boxShadow: [
                                BoxShadow(
                                  color: Colors.black.withValues(alpha: 0.1),
                                  blurRadius: 10,
                                ),
                              ],
                            ),
                            child: Row(
                              children: [
                                Expanded(
                                  child: Text(
                                    'A → ${p.journeyLinkedJob?.title} → B. Đường nối minh họa thứ tự, không phải chỉ đường.',
                                    style: const TextStyle(
                                      fontSize: 11.5,
                                      fontWeight: FontWeight.w600,
                                      color: Color(0xFF334155),
                                    ),
                                  ),
                                ),
                                const SizedBox(width: 8),
                                TextButton(
                                  onPressed: p.hideLinkedJourneyOnMap,
                                  style: TextButton.styleFrom(
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 8,
                                      vertical: 4,
                                    ),
                                    minimumSize: Size.zero,
                                  ),
                                  child: const Text(
                                    'Ẩn',
                                    style: TextStyle(
                                      fontSize: 11.5,
                                      fontWeight: FontWeight.w800,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ),

                      // THÔNG BÁO LỖI GPS / GEOCODE
                      if (p.originNotice != null)
                        Positioned(
                          left: 12,
                          right: 12,
                          top: topBannerOffset + 42,
                          child: Container(
                            padding: const EdgeInsets.all(10),
                            decoration: BoxDecoration(
                              color: const Color(0xFFFFFBEB),
                              borderRadius: BorderRadius.circular(14),
                              border:
                                  Border.all(color: const Color(0xFFFDE68A)),
                              boxShadow: [
                                BoxShadow(
                                  color: Colors.black.withValues(alpha: 0.1),
                                  blurRadius: 10,
                                ),
                              ],
                            ),
                            child: Row(
                              children: [
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      Text(
                                        p.originNotice!,
                                        style: const TextStyle(
                                          fontSize: 11.5,
                                          fontWeight: FontWeight.w600,
                                          color: Color(0xFF78350F),
                                        ),
                                      ),
                                      if (p.permissionDeniedForever)
                                        TextButton(
                                          onPressed: Geolocator.openAppSettings,
                                          style: TextButton.styleFrom(
                                            padding: EdgeInsets.zero,
                                            minimumSize: const Size(0, 28),
                                          ),
                                          child: const Text(
                                            'Mở Cài đặt vị trí →',
                                            style: TextStyle(
                                              fontSize: 11.5,
                                              fontWeight: FontWeight.w800,
                                            ),
                                          ),
                                        ),
                                    ],
                                  ),
                                ),
                                IconButton(
                                  onPressed: p.dismissOriginNotice,
                                  icon: const Icon(
                                    Icons.close_rounded,
                                    size: 18,
                                    color: Color(0xFF78350F),
                                  ),
                                ),
                              ],
                            ),
                          ),
                        ),

                      // CỤM NÚT NỔI GÓC PHẢI DƯỚI: ZOOM +/- | GPS 1 CHẠM | ĐỔI NỀN 🗺 | CHÚ THÍCH ?
                      Positioned(
                        right: 12,
                        bottom: p.hasSingleJobPinSelected ? 196 : 96,
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.end,
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            if (_legendOpen)
                              Container(
                                margin: const EdgeInsets.only(bottom: 8),
                                padding: const EdgeInsets.all(11),
                                decoration: BoxDecoration(
                                  color: Colors.white.withValues(alpha: 0.96),
                                  borderRadius: BorderRadius.circular(14),
                                  border: Border.all(
                                    color: const Color(0xFFE2E8F0),
                                  ),
                                  boxShadow: [
                                    BoxShadow(
                                      color:
                                          Colors.black.withValues(alpha: 0.14),
                                      blurRadius: 12,
                                    ),
                                  ],
                                ),
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    const Text(
                                      'Chú thích bản đồ',
                                      style: TextStyle(
                                        fontSize: 11.5,
                                        fontWeight: FontWeight.w800,
                                        color: Color(0xFF0F172A),
                                      ),
                                    ),
                                    const SizedBox(height: 6),
                                    const _LegendRow(
                                      leading: CircleAvatar(
                                        radius: 8,
                                        backgroundColor: kMapOrange,
                                        child: Text(
                                          '8',
                                          style: TextStyle(
                                            color: Colors.white,
                                            fontSize: 9,
                                            fontWeight: FontWeight.w800,
                                          ),
                                        ),
                                      ),
                                      text: 'Số việc theo mức zoom',
                                    ),
                                    const SizedBox(height: 5),
                                    const _LegendRow(
                                      leading: CircleAvatar(
                                        radius: 5,
                                        backgroundColor: kMapOrange,
                                      ),
                                      text: 'Chấm neo + thẻ khi zoom sâu',
                                    ),
                                    const SizedBox(height: 5),
                                    const _LegendRow(
                                      leading: CircleAvatar(
                                        radius: 4.5,
                                        backgroundColor: Color(0xFFEF4444),
                                      ),
                                      text: 'Tin tuyển gấp',
                                    ),
                                    const Divider(height: 12),
                                    Text(
                                      'Nền: ${p.mapProvider == 'google' ? 'Google Maps' : 'TrackAsia'}',
                                      style: const TextStyle(
                                        fontSize: 10,
                                        color: Color(0xFF64748B),
                                      ),
                                    ),
                                  ],
                                ),
                              ),

                            // Zoom +/-
                            Container(
                              decoration: BoxDecoration(
                                color: Colors.white,
                                borderRadius: BorderRadius.circular(999),
                                border: Border.all(
                                  color: const Color(0xFFE2E8F0),
                                ),
                                boxShadow: [
                                  BoxShadow(
                                    color: Colors.black.withValues(alpha: 0.14),
                                    blurRadius: 10,
                                    offset: const Offset(0, 3),
                                  ),
                                ],
                              ),
                              child: Column(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  InkWell(
                                    onTap: () => _zoomBy(1),
                                    borderRadius: const BorderRadius.vertical(
                                      top: Radius.circular(999),
                                    ),
                                    child: const SizedBox(
                                      width: 40,
                                      height: 38,
                                      child: Icon(Icons.add_rounded, size: 20),
                                    ),
                                  ),
                                  const SizedBox(
                                    width: 24,
                                    child: Divider(height: 1),
                                  ),
                                  InkWell(
                                    onTap: () => _zoomBy(-1),
                                    borderRadius: const BorderRadius.vertical(
                                      bottom: Radius.circular(999),
                                    ),
                                    child: const SizedBox(
                                      width: 40,
                                      height: 38,
                                      child:
                                          Icon(Icons.remove_rounded, size: 20),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                            const SizedBox(height: 8),

                            // GPS 1 CHẠM (LUÔN HIỂN THỊ)
                            _FloatingMapCircleButton(
                              active: p.geoMode == JobDiscoveryGeoMode.radius &&
                                  p.originKind == 'gps',
                              tooltip: 'Vị trí hiện tại của tôi (GPS)',
                              onTap: p.locatingOrigin ? null : p.triggerGps,
                              child: p.locatingOrigin
                                  ? const SizedBox(
                                      width: 18,
                                      height: 18,
                                      child: CircularProgressIndicator(
                                        strokeWidth: 2.2,
                                      ),
                                    )
                                  : Icon(
                                      Icons.my_location_rounded,
                                      size: 21,
                                      color: p.geoMode ==
                                                  JobDiscoveryGeoMode.radius &&
                                              p.originKind == 'gps'
                                          ? Colors.white
                                          : AppColors.primary,
                                    ),
                            ),
                            const SizedBox(height: 8),

                            // ĐỔI NỀN GOOGLE MAPS ↔ TRACKASIA
                            _FloatingMapCircleButton(
                              tooltip: p.mapProvider == 'google'
                                  ? 'Đang dùng Google Maps — Bấm đổi sang TrackAsia'
                                  : 'Đang dùng TrackAsia — Bấm đổi sang Google Maps',
                              onTap: () {
                                _googleTileProvider = null;
                                p.toggleMapProvider();
                              },
                              child: const Text('🗺',
                                  style: TextStyle(fontSize: 17)),
                            ),
                            const SizedBox(height: 8),

                            // CHÚ THÍCH ?
                            _FloatingMapCircleButton(
                              active: _legendOpen,
                              tooltip: 'Chú thích bản đồ',
                              onTap: () =>
                                  setState(() => _legendOpen = !_legendOpen),
                              child: Text(
                                '?',
                                style: TextStyle(
                                  fontSize: 14,
                                  fontWeight: FontWeight.w800,
                                  color: _legendOpen
                                      ? Colors.white
                                      : const Color(0xFF334155),
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),

                      // THẺ PREVIEW MINI KHI CHỌN GHIM ĐƠN (1 VIỆC) HOẶC BOTTOM SHEET 3 NẤC
                      // Nhường chỗ cho các dải thông báo cũng nằm ở mép trên.
                      if (!_routes.isOpen &&
                          !p.isPickingPointOnMap &&
                          !p.hasSingleJobPinSelected &&
                          p.originNotice == null &&
                          !(p.showJourneyLink && _routes.routedLegs.length < 2))
                        Positioned(
                          left: 12,
                          right: 72,
                          top: topBannerOffset +
                              (p.pendingViewport != null ? 48 : 0),
                          child: JourneyGuide(
                            onStart: _openJourneySheet,
                            summary: p.isJourneyActive
                                ? journeyButtonSummary(p)
                                : null,
                          ),
                        ),
                      if (p.hasSingleJobPinSelected)
                        Positioned(
                          left: 12,
                          right: 12,
                          bottom: 14,
                          child: SafeArea(
                            top: false,
                            child: MapSinglePinPreviewCard(
                              job: p.selectedPinDetail!.items.first,
                              journeyEval: p.journeyEvaluationMap[
                                  p.selectedPinDetail!.items.first.id],
                              travelMode: p.journeyTravelMode,
                              onClose: p.closeSelectedPin,
                              onShowRoute: (occurrence) => _showRoute(
                                p.selectedPinDetail!.items.first.id,
                                occurrence,
                              ),
                              onCheckJourney: () => _openJourneySheet(
                                focusJobId: p.selectedPinDetail!.items.first.id,
                              ),
                              onOpenDetail: () {
                                final job = p.selectedPinDetail!.items.first;
                                Navigator.push(
                                  context,
                                  MaterialPageRoute(
                                    builder: (_) =>
                                        JobDetailScreen(jobId: job.id),
                                  ),
                                );
                              },
                            ),
                          ),
                        )
                      else if (_routes.isOpen)
                        Positioned.fill(
                          child: JourneyRouteSheet(
                            routes: _routes,
                            onChangeOrigin: _openJourneySheet,
                            secondShift: SecondShiftSection(
                              key: _secondSectionKey,
                              controller: _secondShift,
                              onOpenJob: (jobId) => Navigator.push(
                                context,
                                MaterialPageRoute(
                                  builder: (_) => JobDetailScreen(jobId: jobId),
                                ),
                              ),
                            ),
                          ),
                        )
                      else
                        MapJobsBottomSheet(
                          controller: _sheetController,
                          provider: p,
                          onOpenJob: (job) {
                            Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) => JobDetailScreen(jobId: job.id),
                              ),
                            );
                          },
                          onCheckJourneyForJob: (jobId) =>
                              _openJourneySheet(focusJobId: jobId),
                          onShowRouteForJob: _showRoute,
                        ),
                    ],
                  ),
                ),
              ],
            ),
          ),
          );
        },
      ),
    );
  }
}

class _FloatingMapCircleButton extends StatelessWidget {
  final Widget child;
  final String tooltip;
  final bool active;
  final VoidCallback? onTap;

  const _FloatingMapCircleButton({
    required this.child,
    required this.tooltip,
    this.active = false,
    this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return Tooltip(
      message: tooltip,
      child: Material(
        color: active ? AppColors.primary : Colors.white,
        shape: const CircleBorder(),
        elevation: 5,
        shadowColor: Colors.black.withValues(alpha: 0.22),
        child: InkWell(
          onTap: onTap,
          customBorder: const CircleBorder(),
          child: Container(
            width: 42,
            height: 42,
            decoration: BoxDecoration(
              shape: BoxShape.circle,
              border: Border.all(
                color: active ? AppColors.primary : const Color(0xFFE2E8F0),
              ),
            ),
            alignment: Alignment.center,
            child: child,
          ),
        ),
      ),
    );
  }
}

class _LegendRow extends StatelessWidget {
  final Widget leading;
  final String text;

  const _LegendRow({required this.leading, required this.text});

  @override
  Widget build(BuildContext context) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        SizedBox(width: 18, child: Center(child: leading)),
        const SizedBox(width: 7),
        Text(
          text,
          style: const TextStyle(
            fontSize: 11,
            fontWeight: FontWeight.w600,
            color: Color(0xFF334155),
          ),
        ),
      ],
    );
  }
}
