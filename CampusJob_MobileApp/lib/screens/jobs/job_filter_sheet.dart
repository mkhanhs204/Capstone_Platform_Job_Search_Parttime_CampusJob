import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/administrative_service.dart';
import '../../core/services/location_service.dart';
import '../../providers/job_provider.dart';
import '../../providers/profile_provider.dart';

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
  late List<int> _selectedCategoryIds;
  bool _showAllCategories = false;

  late String _provinceCode;
  late String _districtCode;
  List<ProvinceOption> _provinces = const [];
  bool _loadingAdmin = true;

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
    _selectedCategoryIds = List<int>.from(p.selectedCategoryIds);
    _provinceCode = p.provinceCode;
    _districtCode = p.districtCode;
    if (_selectedCategoryIds.isNotEmpty) {
      final cats = p.categories;
      if (_selectedCategoryIds
          .any((id) => cats.indexWhere((c) => c.categoryId == id) >= 6)) {
        _showAllCategories = true;
      }
    }
    _loadAdminData();
    WidgetsBinding.instance.addPostFrameCallback((_) async {
      if (!mounted) return;
      final profileProv = context.read<ProfileProvider>();
      final jobProv = context.read<JobProvider>();
      if (profileProv.profile == null) {
        await profileProv.fetchProfile();
        if (!mounted) return;
      }
      final prof = profileProv.profile;
      if (prof != null) {
        jobProv.syncProfileLocation(prof.latitude, prof.longitude);
      }
    });
  }

  Future<void> _loadAdminData() async {
    final list = await AdministrativeService.instance.loadProvinces();
    if (!mounted) return;
    setState(() {
      _provinces = list;
      _loadingAdmin = false;
    });
  }

  Future<void> _detectGps() async {
    setState(() => _locating = true);
    final pos = await LocationService().getCurrentPosition();
    if (!mounted) return;
    setState(() => _locating = false);
    if (pos != null) {
      context
          .read<JobProvider>()
          .updateUserLocation(pos.latitude, pos.longitude, source: 'gps');
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            'Đã cập nhật GPS máy (${pos.latitude.toStringAsFixed(4)}, ${pos.longitude.toStringAsFixed(4)})',
          ),
          backgroundColor: AppColors.success,
        ),
      );
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Không thể lấy GPS. Vui lòng bật quyền vị trí.'),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  void _useProfileLocation() {
    final profile = context.read<ProfileProvider>().profile;
    final lat = profile?.latitude;
    final lng = profile?.longitude;
    if (lat != null && lng != null && (lat != 0 || lng != 0)) {
      context
          .read<JobProvider>()
          .updateUserLocation(lat, lng, source: 'profile');
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            'Đã chọn vị trí hồ sơ (${lat.toStringAsFixed(4)}, ${lng.toStringAsFixed(4)})',
          ),
          backgroundColor: AppColors.success,
        ),
      );
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
            'Hồ sơ chưa có tọa độ. Hãy cập nhật địa chỉ trong mục Cá nhân.',
          ),
          backgroundColor: AppColors.warning,
        ),
      );
    }
  }

  String get _payPreset {
    if (_minSalary == null && _maxSalary == 25000) return 'low';
    if (_minSalary == 25000 && _maxSalary == 40000) return 'mid';
    if (_minSalary == 40000 && _maxSalary == null) return 'high';
    return 'all';
  }

  void _selectPayPreset(String key) {
    setState(() {
      final target = _payPreset == key && key != 'all' ? 'all' : key;
      switch (target) {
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

  ProvinceOption? get _selectedProvince {
    if (_provinceCode.isEmpty) return null;
    for (final p in _provinces) {
      if (p.code == _provinceCode) return p;
    }
    return null;
  }

  DistrictOption? get _selectedDistrict {
    final prov = _selectedProvince;
    if (prov == null || _districtCode.isEmpty) return null;
    for (final d in prov.districts) {
      if (d.code == _districtCode) return d;
    }
    return null;
  }

  Future<void> _pickProvince() async {
    if (_provinces.isEmpty) return;
    final major = _provinces.where((p) => p.isMajor).toList();
    final others = _provinces.where((p) => !p.isMajor).toList();
    final ordered = [...major, ...others];

    final picked = await showModalBottomSheet<String>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => _AdminPickerSheet(
        title: 'Chọn Tỉnh / Thành phố',
        allLabel: 'Tất cả Tỉnh / Thành',
        selectedCode: _provinceCode,
        items: ordered
            .map((p) => _AdminPickerItem(
                  code: p.code,
                  label: p.name,
                  isHighlighted: p.isMajor,
                ))
            .toList(),
      ),
    );
    if (picked == null || !mounted) return;
    setState(() {
      _provinceCode = picked;
      _districtCode = '';
    });
  }

  Future<void> _pickDistrict() async {
    final prov = _selectedProvince;
    if (prov == null || prov.districts.isEmpty) return;

    final picked = await showModalBottomSheet<String>(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => _AdminPickerSheet(
        title: 'Chọn Phường / Xã (${AdministrativeService.cleanProvinceName(prov.name)})',
        allLabel: 'Tất cả Phường / Xã',
        selectedCode: _districtCode,
        items: prov.districts
            .map((d) => _AdminPickerItem(code: d.code, label: d.name))
            .toList(),
      ),
    );
    if (picked == null || !mounted) return;
    setState(() {
      _districtCode = picked;
    });
  }

  void _toggleCategory(int categoryId) {
    setState(() {
      if (_selectedCategoryIds.contains(categoryId)) {
        _selectedCategoryIds.remove(categoryId);
      } else {
        _selectedCategoryIds.add(categoryId);
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    final categories = context.watch<JobProvider>().categories;
    final visibleCategories =
        _showAllCategories ? categories : categories.take(6).toList();
    final selectedProvince = _selectedProvince;
    final selectedDistrict = _selectedDistrict;

    return Container(
      constraints: BoxConstraints(
        maxHeight: MediaQuery.sizeOf(context).height * 0.9,
      ),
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
              children: [
                const Expanded(
                  child: Text(
                    'Bộ lọc tìm việc',
                    style: TextStyle(
                      fontSize: 18,
                      fontWeight: FontWeight.w800,
                      color: AppColors.navy,
                    ),
                  ),
                ),
                TextButton(
                  onPressed: () {
                    context.read<JobProvider>().resetFilters();
                    Navigator.pop(context, true);
                  },
                  child: const Text(
                    'Đặt lại',
                    style: TextStyle(
                      fontSize: 12.5,
                      fontWeight: FontWeight.w700,
                    ),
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

            // 1. Mức độ ưu tiên & Làm việc online từ xa (giống Website Jobs.tsx)
            const _SectionLabel('Mức độ ưu tiên'),
            const SizedBox(height: 8),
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
            const SizedBox(height: 14),

            // 2. Khu vực làm việc (Tỉnh / Thành phố & Phường / Xã giống Website)
            const _SectionLabel('Khu vực làm việc'),
            const SizedBox(height: 8),
            Row(
              children: [
                Expanded(
                  child: _LocationSelectorTile(
                    icon: Icons.location_city_rounded,
                    label: 'Tỉnh / Thành phố',
                    value: _loadingAdmin
                        ? 'Đang tải...'
                        : (selectedProvince?.name ?? 'Tất cả Tỉnh / Thành'),
                    selected: selectedProvince != null,
                    onTap: _loadingAdmin ? null : _pickProvince,
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: _LocationSelectorTile(
                    icon: Icons.place_outlined,
                    label: 'Phường / Xã',
                    value: selectedProvince == null
                        ? 'Chọn Tỉnh trước'
                        : (selectedDistrict?.name ?? 'Tất cả Phường / Xã'),
                    selected: selectedDistrict != null,
                    enabled: selectedProvince != null,
                    onTap: selectedProvince == null ? null : _pickDistrict,
                  ),
                ),
              ],
            ),
            const SizedBox(height: 16),

            // 3. Hình thức & Loại hình tuyển dụng (giống Website jobKinds)
            const _SectionLabel('Hình thức & Loại hình tuyển dụng'),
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

            const SizedBox(height: 16),

            // 4. Làm việc online từ xa
            const _SectionLabel('Làm việc online từ xa'),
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

            // 5. Ngành nghề (Chọn nhiều + Số tin đang tuyển + Xem thêm giống Website)
            if (categories.isNotEmpty) ...[
              const SizedBox(height: 16),
              Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  const _SectionLabel('Ngành nghề'),
                  if (_selectedCategoryIds.isNotEmpty)
                    InkWell(
                      onTap: () =>
                          setState(() => _selectedCategoryIds.clear()),
                      child: const Text(
                        'Bỏ chọn ngành',
                        style: TextStyle(
                          fontSize: 12,
                          fontWeight: FontWeight.w700,
                          color: AppColors.primary,
                        ),
                      ),
                    ),
                ],
              ),
              const SizedBox(height: 6),
              ...visibleCategories.map((cat) {
                final checked = _selectedCategoryIds.contains(cat.categoryId);
                return InkWell(
                  onTap: () => _toggleCategory(cat.categoryId),
                  borderRadius: BorderRadius.circular(10),
                  child: Padding(
                    padding: const EdgeInsets.symmetric(vertical: 4),
                    child: Row(
                      children: [
                        SizedBox(
                          width: 24,
                          height: 24,
                          child: Checkbox(
                            value: checked,
                            onChanged: (_) => _toggleCategory(cat.categoryId),
                            materialTapTargetSize:
                                MaterialTapTargetSize.shrinkWrap,
                          ),
                        ),
                        const SizedBox(width: 8),
                        Expanded(
                          child: Text(
                            cat.name,
                            style: TextStyle(
                              fontSize: 13.5,
                              fontWeight:
                                  checked ? FontWeight.w700 : FontWeight.w500,
                              color: AppColors.navy,
                            ),
                          ),
                        ),
                        if (cat.totalActiveJobs > 0)
                          Text(
                            '${cat.totalActiveJobs}',
                            style: const TextStyle(
                              fontSize: 12,
                              color: AppColors.textSecondary,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                      ],
                    ),
                  ),
                );
              }),
              if (categories.length > 6)
                Align(
                  alignment: Alignment.centerLeft,
                  child: TextButton(
                    style: TextButton.styleFrom(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 0, vertical: 4),
                      minimumSize: Size.zero,
                      tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                    ),
                    onPressed: () => setState(
                        () => _showAllCategories = !_showAllCategories),
                    child: Text(
                      _showAllCategories
                          ? 'Thu gọn'
                          : '+ Xem thêm (${categories.length - 6})',
                      style: const TextStyle(
                        fontSize: 12.5,
                        fontWeight: FontWeight.w700,
                        color: AppColors.primary,
                      ),
                    ),
                  ),
                ),
            ],

            const SizedBox(height: 16),

            // 6. Mức lương (theo giờ) - đồng bộ 100% với Website pays[]
            const _SectionLabel('Mức lương (theo giờ)'),
            const SizedBox(height: 2),
            const Text(
              'Lọc theo mức quy đổi tương đương theo giờ (VNĐ/giờ)',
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
                  label: const Text('Dưới 25.000 VNĐ/giờ'),
                  selected: _payPreset == 'low',
                  onSelected: (_) => _selectPayPreset('low'),
                ),
                ChoiceChip(
                  label: const Text('25.000 – 40.000 VNĐ/giờ'),
                  selected: _payPreset == 'mid',
                  onSelected: (_) => _selectPayPreset('mid'),
                ),
                ChoiceChip(
                  label: const Text('Trên 40.000 VNĐ/giờ'),
                  selected: _payPreset == 'high',
                  onSelected: (_) => _selectPayPreset('high'),
                ),
              ],
            ),

            const SizedBox(height: 12),
            const Divider(),

            // 7. Bán kính vị trí (hỗ trợ cả Vị trí hồ sơ đã ghim & GPS thiết bị)
            Builder(builder: (context) {
              final jp = context.watch<JobProvider>();
              final profile = context.watch<ProfileProvider>().profile;
              final hasProfileLoc = profile?.latitude != null &&
                  profile?.longitude != null &&
                  (profile!.latitude != 0 || profile.longitude != 0);
              final hasLoc =
                  jp.userLatitude != null && jp.userLongitude != null;
              final sourceLabel = jp.userLocationSource == 'profile'
                  ? 'Vị trí hồ sơ'
                  : 'GPS máy';
              return Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  SwitchListTile.adaptive(
                    contentPadding: EdgeInsets.zero,
                    value: _enableRadius,
                    onChanged: (v) async {
                      setState(() => _enableRadius = v);
                      if (v && !hasLoc) {
                        if (hasProfileLoc) {
                          jp.updateUserLocation(
                            profile.latitude!,
                            profile.longitude!,
                            source: 'profile',
                          );
                        } else {
                          await _detectGps();
                        }
                      }
                    },
                    title: const Text(
                      'Lọc theo bán kính vị trí',
                      style:
                          TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5),
                    ),
                    subtitle: Text(
                      _enableRadius
                          ? 'Trong vòng ${_radiusKm.round()} km${hasLoc ? " · $sourceLabel" : " (chưa có tọa độ)"}'
                          : 'Không giới hạn khoảng cách',
                      style: const TextStyle(
                        fontSize: 12,
                        color: AppColors.textSecondary,
                      ),
                    ),
                  ),
                  if (_enableRadius) ...[
                    if (hasLoc)
                      Padding(
                        padding: const EdgeInsets.only(bottom: 6),
                        child: Text(
                          'Tâm lọc hiện tại ($sourceLabel): ${jp.userLatitude!.toStringAsFixed(4)}, ${jp.userLongitude!.toStringAsFixed(4)}',
                          style: const TextStyle(
                            fontSize: 11.5,
                            fontWeight: FontWeight.w600,
                            color: AppColors.primary,
                          ),
                        ),
                      ),
                    Wrap(
                      spacing: 8,
                      runSpacing: 6,
                      children: [
                        if (hasProfileLoc)
                          OutlinedButton.icon(
                            onPressed: _useProfileLocation,
                            icon: const Icon(Icons.home_outlined, size: 16),
                            label: const Text('Dùng vị trí hồ sơ'),
                          ),
                        OutlinedButton.icon(
                          onPressed: _locating ? null : _detectGps,
                          icon: const Icon(Icons.my_location_rounded, size: 16),
                          label: Text(_locating
                              ? 'Đang lấy GPS...'
                              : 'Cập nhật GPS máy'),
                        ),
                      ],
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
                      final jp = context.read<JobProvider>();
                      if (_enableRadius &&
                          (jp.userLatitude == null ||
                              jp.userLongitude == null)) {
                        final prof = context.read<ProfileProvider>().profile;
                        if (prof?.latitude != null &&
                            prof?.longitude != null &&
                            (prof!.latitude != 0 || prof.longitude != 0)) {
                          jp.updateUserLocation(
                            prof.latitude!,
                            prof.longitude!,
                            source: 'profile',
                          );
                        }
                      }
                      final provName = AdministrativeService.cleanProvinceName(
                          selectedProvince?.name);
                      final distName = AdministrativeService.cleanDistrictName(
                          selectedDistrict?.name);
                      jp.searchJobs(
                            categoryIds: _selectedCategoryIds,
                            provinceCode: _provinceCode,
                            districtCode: _districtCode,
                            provinceName: provName,
                            districtName: distName,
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

class _SectionLabel extends StatelessWidget {
  final String text;
  const _SectionLabel(this.text);

  @override
  Widget build(BuildContext context) {
    return Text(
      text,
      style: const TextStyle(
        fontSize: 12.5,
        fontWeight: FontWeight.w800,
        color: AppColors.textSecondary,
        letterSpacing: 0.3,
      ),
    );
  }
}

class _LocationSelectorTile extends StatelessWidget {
  final IconData icon;
  final String label;
  final String value;
  final bool selected;
  final bool enabled;
  final VoidCallback? onTap;

  const _LocationSelectorTile({
    required this.icon,
    required this.label,
    required this.value,
    required this.selected,
    this.enabled = true,
    this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return Material(
      color: !enabled
          ? AppColors.snow.withValues(alpha: 0.6)
          : selected
              ? const Color(0xFFEFF6FF)
              : Colors.white,
      borderRadius: BorderRadius.circular(12),
      child: InkWell(
        onTap: enabled ? onTap : null,
        borderRadius: BorderRadius.circular(12),
        child: Container(
          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 9),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(12),
            border: Border.all(
              color: selected ? AppColors.primary : AppColors.rule,
            ),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Icon(
                    icon,
                    size: 13,
                    color: selected ? AppColors.primary : AppColors.textMuted,
                  ),
                  const SizedBox(width: 4),
                  Expanded(
                    child: Text(
                      label,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: const TextStyle(
                        fontSize: 10.5,
                        color: AppColors.textSecondary,
                        fontWeight: FontWeight.w600,
                      ),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 3),
              Row(
                children: [
                  Expanded(
                    child: Text(
                      value,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(
                        fontSize: 12.5,
                        fontWeight: selected ? FontWeight.w700 : FontWeight.w600,
                        color: !enabled
                            ? AppColors.textMuted
                            : selected
                                ? AppColors.primary
                                : AppColors.navy,
                      ),
                    ),
                  ),
                  const Icon(
                    Icons.keyboard_arrow_down_rounded,
                    size: 16,
                    color: AppColors.textMuted,
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _AdminPickerItem {
  final String code;
  final String label;
  final bool isHighlighted;

  const _AdminPickerItem({
    required this.code,
    required this.label,
    this.isHighlighted = false,
  });
}

class _AdminPickerSheet extends StatefulWidget {
  final String title;
  final String allLabel;
  final String selectedCode;
  final List<_AdminPickerItem> items;

  const _AdminPickerSheet({
    required this.title,
    required this.allLabel,
    required this.selectedCode,
    required this.items,
  });

  @override
  State<_AdminPickerSheet> createState() => _AdminPickerSheetState();
}

class _AdminPickerSheetState extends State<_AdminPickerSheet> {
  String _query = '';

  @override
  Widget build(BuildContext context) {
    final foldedQuery = AdministrativeService.foldVi(_query);
    final filtered = foldedQuery.isEmpty
        ? widget.items
        : widget.items
            .where((e) =>
                AdministrativeService.foldVi(e.label).contains(foldedQuery))
            .toList();

    return Container(
      height: MediaQuery.sizeOf(context).height * 0.72,
      padding: const EdgeInsets.fromLTRB(16, 12, 16, 16),
      decoration: const BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
      ),
      child: Column(
        children: [
          Container(
            width: 38,
            height: 4,
            decoration: BoxDecoration(
              color: AppColors.rule,
              borderRadius: BorderRadius.circular(4),
            ),
          ),
          const SizedBox(height: 10),
          Row(
            children: [
              Expanded(
                child: Text(
                  widget.title,
                  style: const TextStyle(
                    fontSize: 16,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
              ),
              IconButton(
                icon: const Icon(Icons.close),
                onPressed: () => Navigator.pop(context),
              ),
            ],
          ),
          TextField(
            decoration: InputDecoration(
              hintText: 'Tìm nhanh...',
              prefixIcon: const Icon(Icons.search_rounded, size: 19),
              isDense: true,
              contentPadding: const EdgeInsets.symmetric(vertical: 10),
              border: OutlineInputBorder(
                borderRadius: BorderRadius.circular(12),
              ),
            ),
            onChanged: (v) => setState(() => _query = v),
          ),
          const SizedBox(height: 10),
          Expanded(
            child: ListView(
              children: [
                if (foldedQuery.isEmpty)
                  ListTile(
                    dense: true,
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(10),
                    ),
                    selected: widget.selectedCode.isEmpty,
                    selectedTileColor: const Color(0xFFEFF6FF),
                    title: Text(
                      widget.allLabel,
                      style: TextStyle(
                        fontWeight: widget.selectedCode.isEmpty
                            ? FontWeight.w700
                            : FontWeight.w600,
                      ),
                    ),
                    trailing: widget.selectedCode.isEmpty
                        ? const Icon(Icons.check_rounded,
                            color: AppColors.primary, size: 18)
                        : null,
                    onTap: () => Navigator.pop(context, ''),
                  ),
                ...filtered.map((item) {
                  final isSel = widget.selectedCode == item.code;
                  return ListTile(
                    dense: true,
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(10),
                    ),
                    selected: isSel,
                    selectedTileColor: const Color(0xFFEFF6FF),
                    title: Text(
                      item.label,
                      style: TextStyle(
                        fontWeight: isSel
                            ? FontWeight.w700
                            : item.isHighlighted
                                ? FontWeight.w600
                                : FontWeight.w500,
                      ),
                    ),
                    trailing: isSel
                        ? const Icon(Icons.check_rounded,
                            color: AppColors.primary, size: 18)
                        : null,
                    onTap: () => Navigator.pop(context, item.code),
                  );
                }),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
