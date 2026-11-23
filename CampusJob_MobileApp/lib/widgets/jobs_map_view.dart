import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import '../core/constants/app_colors.dart';
import '../core/utils/currency_formatter.dart';
import '../models/job_model.dart';

/// Chế độ xem Bản đồ các việc làm trên màn hình Tìm việc
class JobsMapView extends StatefulWidget {
  final List<JobSummaryDto> jobs;
  final double? userLatitude;
  final double? userLongitude;
  final ValueChanged<JobSummaryDto> onOpenJob;

  const JobsMapView({
    super.key,
    required this.jobs,
    this.userLatitude,
    this.userLongitude,
    required this.onOpenJob,
  });

  @override
  State<JobsMapView> createState() => _JobsMapViewState();
}

class _JobsMapViewState extends State<JobsMapView> {
  final MapController _mapController = MapController();
  JobSummaryDto? _selectedJob;

  List<JobSummaryDto> get _mappableJobs => widget.jobs
      .where((j) =>
          !j.isRemote &&
          j.latitude != 0.0 &&
          j.longitude != 0.0 &&
          j.latitude.abs() <= 90 &&
          j.longitude.abs() <= 180)
      .toList();

  LatLng get _initialCenter {
    if (widget.userLatitude != null && widget.userLongitude != null) {
      return LatLng(widget.userLatitude!, widget.userLongitude!);
    }
    if (_mappableJobs.isNotEmpty) {
      return LatLng(_mappableJobs.first.latitude, _mappableJobs.first.longitude);
    }
    // Mặc định trung tâm Hà Nội
    return const LatLng(21.0285, 105.8542);
  }

  @override
  void initState() {
    super.initState();
    if (_mappableJobs.isNotEmpty) {
      _selectedJob = _mappableJobs.first;
    }
  }

  @override
  void didUpdateWidget(covariant JobsMapView oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (_mappableJobs.isNotEmpty &&
        (_selectedJob == null ||
            !_mappableJobs.any((j) => j.id == _selectedJob!.id))) {
      _selectedJob = _mappableJobs.first;
    }
  }

  @override
  void dispose() {
    _mapController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final mappable = _mappableJobs;
    if (mappable.isEmpty) {
      return Container(
        height: 360,
        decoration: BoxDecoration(
          color: Colors.white,
          borderRadius: BorderRadius.circular(18),
          border: Border.all(color: AppColors.rule),
        ),
        child: const Center(
          child: Padding(
            padding: EdgeInsets.all(24),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Icon(Icons.map_outlined, size: 42, color: AppColors.textMuted),
                SizedBox(height: 10),
                Text(
                  'Chưa có công việc nào có tọa độ bản đồ trong bộ lọc hiện tại.',
                  textAlign: TextAlign.center,
                  style: TextStyle(
                    fontWeight: FontWeight.w700,
                    color: AppColors.navy,
                  ),
                ),
              ],
            ),
          ),
        ),
      );
    }

    return Container(
      height: 460,
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(20),
        border: Border.all(color: AppColors.rule),
      ),
      clipBehavior: Clip.antiAlias,
      child: Stack(
        children: [
          FlutterMap(
            mapController: _mapController,
            options: MapOptions(
              initialCenter: _initialCenter,
              initialZoom: 12.8,
              minZoom: 4,
              maxZoom: 19,
            ),
            children: [
              TileLayer(
                urlTemplate:
                    'https://tiles.track-asia.com/raster-tiles/v2/{z}/{x}/{y}.png?key=your-trackasia-api-key',
                tileDimension: 512,
                zoomOffset: -1,
                minNativeZoom: 1,
                maxNativeZoom: 16,
                userAgentPackageName: 'vn.campusjob.mobileapp',
              ),
              MarkerLayer(
                markers: [
                  if (widget.userLatitude != null &&
                      widget.userLongitude != null)
                    Marker(
                      point:
                          LatLng(widget.userLatitude!, widget.userLongitude!),
                      width: 28,
                      height: 28,
                      child: Container(
                        decoration: BoxDecoration(
                          color: AppColors.primary,
                          shape: BoxShape.circle,
                          border: Border.all(color: Colors.white, width: 3),
                          boxShadow: [
                            BoxShadow(
                              color: AppColors.primary.withValues(alpha: 0.4),
                              blurRadius: 8,
                            ),
                          ],
                        ),
                      ),
                    ),
                  ...mappable.map((job) {
                    final isSelected = _selectedJob?.id == job.id;
                    final salary = CurrencyFormatter.formatSalaryDisplay(
                      salaryDisplay: job.salaryDisplay,
                      salaryType: job.salaryType,
                      salary: job.salary,
                      salaryPerHour: job.salaryPerHour,
                    );
                    return Marker(
                      point: LatLng(job.latitude, job.longitude),
                      width: 140,
                      height: 44,
                      alignment: Alignment.topCenter,
                      child: GestureDetector(
                        onTap: () {
                          setState(() => _selectedJob = job);
                          _mapController.move(
                            LatLng(job.latitude, job.longitude),
                            _mapController.camera.zoom,
                          );
                        },
                        child: Column(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Container(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 8, vertical: 4),
                              decoration: BoxDecoration(
                                color: isSelected
                                    ? AppColors.navy
                                    : (job.urgent
                                        ? const Color(0xFFDC2626)
                                        : AppColors.primary),
                                borderRadius: BorderRadius.circular(16),
                                border: Border.all(
                                    color: Colors.white, width: 1.5),
                                boxShadow: [
                                  BoxShadow(
                                    color:
                                        Colors.black.withValues(alpha: 0.22),
                                    blurRadius: 6,
                                    offset: const Offset(0, 2),
                                  ),
                                ],
                              ),
                              child: Text(
                                salary,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  color: Colors.white,
                                  fontSize: 10.5,
                                  fontWeight: FontWeight.w800,
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),
                    );
                  }),
                ],
              ),
            ],
          ),
          if (_selectedJob != null)
            Positioned(
              left: 12,
              right: 12,
              bottom: 12,
              child: Material(
                color: Colors.white,
                borderRadius: BorderRadius.circular(16),
                elevation: 6,
                child: InkWell(
                  onTap: () => widget.onOpenJob(_selectedJob!),
                  borderRadius: BorderRadius.circular(16),
                  child: Padding(
                    padding: const EdgeInsets.all(12),
                    child: Row(
                      children: [
                        Container(
                          width: 42,
                          height: 42,
                          decoration: BoxDecoration(
                            color: AppColors.sky,
                            borderRadius: BorderRadius.circular(12),
                          ),
                          child: const Icon(Icons.work_outline_rounded,
                              color: AppColors.primary),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              Text(
                                _selectedJob!.title,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontWeight: FontWeight.w800,
                                  fontSize: 13.5,
                                  color: AppColors.navy,
                                ),
                              ),
                              const SizedBox(height: 2),
                              Text(
                                '${_selectedJob!.companyName} • ${_selectedJob!.address}',
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontSize: 11.5,
                                  color: AppColors.textSecondary,
                                ),
                              ),
                            ],
                          ),
                        ),
                        const SizedBox(width: 8),
                        const Icon(Icons.arrow_forward_ios_rounded,
                            size: 16, color: AppColors.primary),
                      ],
                    ),
                  ),
                ),
              ),
            ),
        ],
      ),
    );
  }
}
