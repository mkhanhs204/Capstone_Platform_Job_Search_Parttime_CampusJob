import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/location_service.dart';
import '../../core/utils/currency_formatter.dart';
import '../../providers/job_provider.dart';

class JobFilterSheet extends StatefulWidget {
  const JobFilterSheet({super.key});

  @override
  State<JobFilterSheet> createState() => _JobFilterSheetState();
}

class _JobFilterSheetState extends State<JobFilterSheet> {
  late num? _minSalary;
  late num? _maxSalary;
  late bool _urgentOnly;
  late bool _remoteOnly;
  late int? _jobType;
  late bool _enableRadius;
  late double _radiusKm;
  bool _locating = false;
  int? _selectedCategoryId;

  @override
  void initState() {
    super.initState();
    final p = context.read<JobProvider>();
    _minSalary = p.filterMinSalary;
    _maxSalary = p.filterMaxSalary;
    _urgentOnly = p.filterUrgentOnly;
    _remoteOnly = p.filterRemoteOnly;
    _jobType = p.filterJobType;
    _enableRadius = p.filterRadiusKm != null && p.filterRadiusKm! > 0;
    _radiusKm = (p.filterRadiusKm ?? 10.0).clamp(1.0, 30.0);
    _selectedCategoryId = p.selectedCategoryId;
  }

  Future<void> _detectGps() async {
    setState(() => _locating = true);
    final pos = await LocationService().getCurrentPosition();
    if (!mounted) return;
    setState(() => _locating = false);
    if (pos != null) {
      context.read<JobProvider>().updateUserLocation(pos.latitude, pos.longitude);
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Không thể lấy GPS. Vui lòng bật quyền vị trí.'),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  String get _payPreset {
    if (_minSalary == null && _maxSalary == 25000) return 'low';
    if (_minSalary == 25000 && _maxSalary == 40000) return 'mid';
    if (_minSalary == 40000 && _maxSalary == null) return 'high';
    if ((_minSalary ?? 0) == 0 && (_maxSalary ?? 0) == 0) return 'all';
    return 'custom';
  }

  void _selectPayPreset(String key) {
    setState(() {
      switch (key) {
        case 'low':
          _minSalary = null;
          _maxSalary = 25000;
          break;
        case 'mid':
          _minSalary = 25000;
          _maxSalary = 40000;
          break;
        case 'high':
          _minSalary = 40000;
          _maxSalary = null;
          break;
        default:
          _minSalary = null;
          _maxSalary = null;
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    final categories = context.watch<JobProvider>().categories;

    return Container(
      padding: const EdgeInsets.fromLTRB(20, 14, 20, 20),
      decoration: const BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      child: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Center(
              child: Container(
                width: 40,
                height: 4,
                decoration: BoxDecoration(
                  color: AppColors.rule,
                  borderRadius: BorderRadius.circular(4),
                ),
              ),
            ),
            const SizedBox(height: 10),
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                const Text(
                  'Bộ lọc tìm việc',
                  style: TextStyle(
                    fontSize: 18,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
                IconButton(
                  icon: const Icon(Icons.close),
                  onPressed: () => Navigator.pop(context),
                ),
              ],
            ),
            const Divider(),
            const SizedBox(height: 10),

            // 1. Mức độ ưu tiên & Làm việc từ xa (đồng bộ Web Jobs.tsx)
            Container(
              decoration: BoxDecoration(
                color: _urgentOnly
                    ? const Color(0xFFFFF1F2)
                    : AppColors.snow,
                borderRadius: BorderRadius.circular(14),
                border: Border.all(
                  color: _urgentOnly
                      ? const Color(0xFFFECACA)
                      : AppColors.rule,
                ),
              ),
              child: SwitchListTile(
                dense: true,
                title: const Text(
                  'Chỉ hiện tin tuyển gấp',
                  style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5),
                ),
                subtitle: const Text(
                  'Ưu tiên ca cần nhân sự đi làm ngay',
                  style: TextStyle(fontSize: 11.5, color: AppColors.textSecondary),
                ),
                value: _urgentOnly,
                activeThumbColor: const Color(0xFFE11D48),
                onChanged: (val) => setState(() => _urgentOnly = val),
              ),
            ),
            const SizedBox(height: 8),
            Container(
              decoration: BoxDecoration(
                color: _remoteOnly
                    ? const Color(0xFFECFDF5)
                    : AppColors.snow,
                borderRadius: BorderRadius.circular(14),
                border: Border.all(
                  color: _remoteOnly
                      ? const Color(0xFFA7F3D0)
                      : AppColors.rule,
                ),
              ),
              child: SwitchListTile(
                dense: true,
                title: const Text(
                  'Làm việc online từ xa',
                  style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5),
                ),
                subtitle: const Text(
                  'Các công việc có thể làm việc trực tuyến',
                  style: TextStyle(fontSize: 11.5, color: AppColors.textSecondary),
                ),
                value: _remoteOnly,
                activeThumbColor: const Color(0xFF059669),
                onChanged: (val) => setState(() => _remoteOnly = val),
              ),
            ),

            const SizedBox(height: 16),

            // 2. Loại hình tuyển dụng
            const Text(
              'Hình thức & Loại hình tuyển dụng',
              style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5),
            ),
            const SizedBox(height: 8),
            Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [
                ChoiceChip(
                  label: const Text('Tất cả loại hình'),
                  selected: _jobType == null,
                  onSelected: (_) => setState(() => _jobType = null),
                ),
                ChoiceChip(
                  label: const Text('Theo ca cụ thể'),
                  selected: _jobType == 1,
                  onSelected: (_) => setState(() => _jobType = 1),
                ),
                ChoiceChip(
                  label: const Text('Part-time định kỳ'),
                  selected: _jobType == 2,
                  onSelected: (_) => setState(() => _jobType = 2),
                ),
                ChoiceChip(
                  label: const Text('Dự án / Freelance'),
                  selected: _jobType == 3,
                  onSelected: (_) => setState(() => _jobType = 3),
                ),
              ],
            ),

            if (categories.isNotEmpty) ...[
              const SizedBox(height: 16),
              const Text(
                'Ngành nghề',
                style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5),
              ),
              const SizedBox(height: 8),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: [
                  ChoiceChip(
                    label: const Text('Tất cả'),
                    selected: _selectedCategoryId == null,
                    onSelected: (_) =>
                        setState(() => _selectedCategoryId = null),
                  ),
                  ...categories.map(
                    (cat) => ChoiceChip(
                      label: Text(cat.name),
                      selected: _selectedCategoryId == cat.categoryId,
                      onSelected: (_) => setState(
                          () => _selectedCategoryId = cat.categoryId),
                    ),
                  ),
                ],
              ),
            ],

            const SizedBox(height: 16),

            // 3. Mức lương theo giờ
            const Text(
              'Mức lương tối thiểu (theo giờ)',
              style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5),
            ),
            const SizedBox(height: 2),
            const Text(
              'Lọc theo mức quy đổi tương đương theo giờ (đ/giờ)',
              style: TextStyle(fontSize: 11.5, color: AppColors.textSecondary),
            ),
            const SizedBox(height: 8),
            Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [
                ChoiceChip(
                  label: const Text('Tất cả'),
                  selected: _payPreset == 'all',
                  onSelected: (_) => _selectPayPreset('all'),
                ),
                ChoiceChip(
                  label: const Text('Dưới 25.000đ/h'),
                  selected: _payPreset == 'low',
                  onSelected: (_) => _selectPayPreset('low'),
                ),
                ChoiceChip(
                  label: const Text('25.000 – 40.000đ/h'),
                  selected: _payPreset == 'mid',
                  onSelected: (_) => _selectPayPreset('mid'),
                ),
                ChoiceChip(
                  label: const Text('Trên 40.000đ/h'),
                  selected: _payPreset == 'high',
                  onSelected: (_) => _selectPayPreset('high'),
                ),
              ],
            ),
            const SizedBox(height: 8),
            Text(
              'Hoặc mức tối thiểu: ${_minSalary != null && _minSalary! > 0 ? CurrencyFormatter.formatPerHour(_minSalary) : 'Không giới hạn'}',
              style: const TextStyle(fontSize: 12.5, color: AppColors.textSecondary),
            ),
            Slider(
              value: (_minSalary ?? 0).toDouble().clamp(0, 100000),
              min: 0,
              max: 100000,
              divisions: 10,
              activeColor: AppColors.primary,
              label: _minSalary != null && _minSalary! > 0
                  ? '${(_minSalary! / 1000).round()}k/h'
                  : 'Tất cả',
              onChanged: (val) {
                setState(() {
                  _minSalary = val > 0 ? val.round() : null;
                  _maxSalary = null;
                });
              },
            ),

            const SizedBox(height: 6),
            Builder(builder: (context) {
              final jp = context.watch<JobProvider>();
              final hasGps = jp.userLatitude != null && jp.userLongitude != null;
              return Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  SwitchListTile.adaptive(
                    contentPadding: EdgeInsets.zero,
                    value: _enableRadius,
                    onChanged: (v) async {
                      setState(() => _enableRadius = v);
                      if (v && !hasGps) {
                        await _detectGps();
                      }
                    },
                    title: const Text(
                      'Lọc theo bán kính GPS',
                      style:
                          TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5),
                    ),
                    subtitle: Text(
                      _enableRadius
                          ? 'Trong vòng ${_radiusKm.round()} km${hasGps ? "" : " (cần bật GPS)"}'
                          : 'Không giới hạn khoảng cách',
                      style: const TextStyle(
                        fontSize: 12,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ),
                  if (_enableRadius) ...[
                    if (!hasGps)
                      Align(
                        alignment: Alignment.centerLeft,
                        child: TextButton.icon(
                          onPressed: _locating ? null : _detectGps,
                          icon: const Icon(Icons.my_location_rounded, size: 16),
                          label: Text(_locating
                              ? 'Đang lấy GPS...'
                              : 'Bật GPS để áp dụng bán kính'),
                        ),
                      ),
                    Slider(
                      value: _radiusKm,
                      min: 1,
                      max: 30,
                      divisions: 29,
                      activeColor: AppColors.primary,
                      label: '${_radiusKm.round()} km',
                      onChanged: (val) => setState(() => _radiusKm = val),
                    ),
                  ],
                ],
              );
            }),
            const SizedBox(height: 14),
            Row(
              children: [
                Expanded(
                  child: OutlinedButton(
                    onPressed: () {
                      context.read<JobProvider>().resetFilters();
                      Navigator.pop(context, true);
                    },
                    child: const Text('Đặt lại'),
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: ElevatedButton(
                    onPressed: () {
                      context.read<JobProvider>().searchJobs(
                            categoryId: _selectedCategoryId ?? 0,
                            minSalary: _minSalary ?? 0,
                            maxSalary: _maxSalary ?? 0,
                            urgentOnly: _urgentOnly,
                            remoteOnly: _remoteOnly,
                            jobType: _jobType ?? 0,
                            radiusKm: _enableRadius ? _radiusKm : 0,
                          );
                      Navigator.pop(context, true);
                    },
                    child: const Text('Áp dụng lọc'),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 8),
          ],
        ),
      ),
    );
  }
}
