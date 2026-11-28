import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/administrative_service.dart';
import '../../models/job_discovery_models.dart';
import '../../models/preference_model.dart';
import '../../providers/job_map_discovery_provider.dart';

/// Sheet tìm kiếm hợp nhất: từ khóa việc làm + Gần trường ĐH + Hành chính kép (Quận cũ ⇄ Phường mới)
class MapUnifiedSearchSheet extends StatefulWidget {
  final JobMapDiscoveryProvider provider;

  const MapUnifiedSearchSheet({super.key, required this.provider});

  @override
  State<MapUnifiedSearchSheet> createState() => _MapUnifiedSearchSheetState();
}

class _MapUnifiedSearchSheetState extends State<MapUnifiedSearchSheet> {
  late final TextEditingController _controller;

  @override
  void initState() {
    super.initState();
    _controller = TextEditingController(text: widget.provider.keyword);
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return ChangeNotifierProvider.value(
      value: widget.provider,
      child: Consumer<JobMapDiscoveryProvider>(
        builder: (context, p, _) {
          final query = _controller.text.trim().toLowerCase();
          final filteredCampuses = query.isEmpty
              ? p.campuses.take(5).toList()
              : p.campuses
                  .where((c) =>
                      c.shortLabel.toLowerCase().contains(query) ||
                      c.universityName.toLowerCase().contains(query) ||
                      c.address.toLowerCase().contains(query))
                  .take(6)
                  .toList();

          final activeLevel = p.areaCountLevel;

          return DraggableScrollableSheet(
            initialChildSize: 0.88,
            minChildSize: 0.55,
            maxChildSize: 0.95,
            expand: false,
            builder: (context, scrollController) {
              return Container(
                decoration: const BoxDecoration(
                  color: Colors.white,
                  borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
                ),
                child: Column(
                  children: [
                    const SizedBox(height: 10),
                    Container(
                      width: 40,
                      height: 4,
                      decoration: BoxDecoration(
                        color: const Color(0xFFCBD5E1),
                        borderRadius: BorderRadius.circular(999),
                      ),
                    ),
                    Padding(
                      padding: const EdgeInsets.fromLTRB(14, 12, 14, 10),
                      child: Row(
                        children: [
                          Expanded(
                            child: Container(
                              height: 46,
                              decoration: BoxDecoration(
                                color: const Color(0xFFF4F5F7),
                                borderRadius: BorderRadius.circular(14),
                                border: Border.all(
                                  color: AppColors.primary.withValues(alpha: 0.35),
                                ),
                              ),
                              child: TextField(
                                controller: _controller,
                                autofocus: true,
                                textInputAction: TextInputAction.search,
                                onChanged: (val) {
                                  setState(() {});
                                  p.updateKeyword(val);
                                },
                                onSubmitted: (val) {
                                  p.updateKeyword(val);
                                  Navigator.pop(context);
                                },
                                decoration: InputDecoration(
                                  hintText:
                                      'Tìm việc, Quận cũ / Phường mới, Trường ĐH…',
                                  hintStyle: const TextStyle(
                                    fontSize: 13.5,
                                    color: Color(0xFF64748B),
                                  ),
                                  prefixIcon: const Icon(
                                    Icons.search_rounded,
                                    color: AppColors.primary,
                                  ),
                                  suffixIcon: _controller.text.isNotEmpty
                                      ? IconButton(
                                          onPressed: () {
                                            _controller.clear();
                                            setState(() {});
                                            p.updateKeyword('');
                                          },
                                          icon: const Icon(
                                            Icons.close_rounded,
                                            size: 18,
                                          ),
                                        )
                                      : null,
                                  border: InputBorder.none,
                                  contentPadding: const EdgeInsets.symmetric(
                                    vertical: 12,
                                  ),
                                ),
                              ),
                            ),
                          ),
                          const SizedBox(width: 8),
                          TextButton(
                            onPressed: () => Navigator.pop(context),
                            child: const Text(
                              'Đóng',
                              style: TextStyle(fontWeight: FontWeight.w700),
                            ),
                          ),
                        ],
                      ),
                    ),
                    const Divider(height: 1, color: Color(0xFFE2E8F0)),
                    Expanded(
                      child: ListView(
                        controller: scrollController,
                        padding: const EdgeInsets.fromLTRB(14, 12, 14, 24),
                        children: [
                          if (query.isNotEmpty) ...[
                            ListTile(
                              contentPadding: const EdgeInsets.symmetric(
                                horizontal: 10,
                                vertical: 2,
                              ),
                              shape: RoundedRectangleBorder(
                                borderRadius: BorderRadius.circular(14),
                              ),
                              tileColor: const Color(0xFFEEF4FF),
                              leading: const Icon(
                                Icons.search_rounded,
                                color: AppColors.primary,
                              ),
                              title: Text(
                                'Tìm việc với từ khóa "${_controller.text.trim()}"',
                                style: const TextStyle(
                                  fontSize: 13,
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.primary,
                                ),
                              ),
                              trailing: const Icon(
                                Icons.arrow_forward_rounded,
                                size: 18,
                                color: AppColors.primary,
                              ),
                              onTap: () {
                                p.updateKeyword(_controller.text.trim());
                                Navigator.pop(context);
                              },
                            ),
                            const SizedBox(height: 14),
                          ],

                          // NHÓM 1: GẦN TRƯỜNG ĐẠI HỌC
                          if (filteredCampuses.isNotEmpty) ...[
                            const Padding(
                              padding: EdgeInsets.symmetric(horizontal: 6),
                              child: Text(
                                '🏫 GẦN TRƯỜNG ĐẠI HỌC',
                                style: TextStyle(
                                  fontSize: 11,
                                  fontWeight: FontWeight.w800,
                                  letterSpacing: 0.6,
                                  color: Color(0xFF94A3B8),
                                ),
                              ),
                            ),
                            const SizedBox(height: 6),
                            for (final c in filteredCampuses)
                              ListTile(
                                dense: true,
                                contentPadding: const EdgeInsets.symmetric(
                                  horizontal: 8,
                                  vertical: 2,
                                ),
                                shape: RoundedRectangleBorder(
                                  borderRadius: BorderRadius.circular(12),
                                ),
                                leading: Container(
                                  width: 34,
                                  height: 34,
                                  decoration: BoxDecoration(
                                    color: const Color(0xFFEEF4FF),
                                    borderRadius: BorderRadius.circular(10),
                                  ),
                                  alignment: Alignment.center,
                                  child: const Text('🏫',
                                      style: TextStyle(fontSize: 15)),
                                ),
                                title: Text(
                                  c.shortLabel,
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  style: const TextStyle(
                                    fontSize: 13,
                                    fontWeight: FontWeight.w700,
                                    color: Color(0xFF0F172A),
                                  ),
                                ),
                                subtitle: Text(
                                  c.address,
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  style: const TextStyle(
                                    fontSize: 11.5,
                                    color: Color(0xFF64748B),
                                  ),
                                ),
                                trailing: Container(
                                  padding: const EdgeInsets.symmetric(
                                    horizontal: 8,
                                    vertical: 3,
                                  ),
                                  decoration: BoxDecoration(
                                    color: const Color(0xFFEEF4FF),
                                    borderRadius: BorderRadius.circular(999),
                                  ),
                                  child: const Text(
                                    '3 km',
                                    style: TextStyle(
                                      fontSize: 11,
                                      fontWeight: FontWeight.w800,
                                      color: AppColors.primary,
                                    ),
                                  ),
                                ),
                                onTap: () {
                                  Navigator.pop(context);
                                  p.selectCampus(c.code, radiusKm: 3.0);
                                },
                              ),
                            const SizedBox(height: 14),
                          ],

                          // NHÓM 2: KHU VỰC (HÀNH CHÍNH KÉP: QUẬN CŨ ⇄ PHƯỜNG MỚI)
                          Padding(
                            padding: const EdgeInsets.symmetric(horizontal: 6),
                            child: Row(
                              mainAxisAlignment: MainAxisAlignment.spaceBetween,
                              children: [
                                const Text(
                                  '📍 KHU VỰC (HÀNH CHÍNH KÉP)',
                                  style: TextStyle(
                                    fontSize: 11,
                                    fontWeight: FontWeight.w800,
                                    letterSpacing: 0.6,
                                    color: Color(0xFF94A3B8),
                                  ),
                                ),
                                Container(
                                  padding: const EdgeInsets.all(2),
                                  decoration: BoxDecoration(
                                    color: const Color(0xFFF1F5F9),
                                    borderRadius: BorderRadius.circular(999),
                                  ),
                                  child: Row(
                                    mainAxisSize: MainAxisSize.min,
                                    children: [
                                      _LevelSegment(
                                        label: 'Quận cũ',
                                        selected:
                                            activeLevel == 'legacyDistrict',
                                        onTap: () => p.setAreaCountLevel(
                                          'legacyDistrict',
                                        ),
                                      ),
                                      _LevelSegment(
                                        label: 'Phường mới',
                                        selected: activeLevel == 'ward',
                                        onTap: () =>
                                            p.setAreaCountLevel('ward'),
                                      ),
                                    ],
                                  ),
                                ),
                              ],
                            ),
                          ),
                          const SizedBox(height: 8),

                          if (query.isEmpty && p.areaCounts.isNotEmpty)
                            ...p.areaCounts.take(10).map(
                                  (ac) => ListTile(
                                    dense: true,
                                    contentPadding: const EdgeInsets.symmetric(
                                      horizontal: 8,
                                      vertical: 2,
                                    ),
                                    shape: RoundedRectangleBorder(
                                      borderRadius: BorderRadius.circular(12),
                                    ),
                                    leading: Container(
                                      width: 34,
                                      height: 34,
                                      decoration: BoxDecoration(
                                        color: activeLevel == 'legacyDistrict'
                                            ? const Color(0xFFFFFBEB)
                                            : const Color(0xFFEFF6FF),
                                        borderRadius: BorderRadius.circular(10),
                                      ),
                                      alignment: Alignment.center,
                                      child: const Text('📍',
                                          style: TextStyle(fontSize: 15)),
                                    ),
                                    title: Text(
                                      ac.name,
                                      style: const TextStyle(
                                        fontSize: 13,
                                        fontWeight: FontWeight.w700,
                                        color: Color(0xFF0F172A),
                                      ),
                                    ),
                                    subtitle: ac.secondaryHint != null &&
                                            ac.secondaryHint!.isNotEmpty
                                        ? Text(
                                            ac.secondaryHint!,
                                            maxLines: 1,
                                            overflow: TextOverflow.ellipsis,
                                            style: const TextStyle(
                                              fontSize: 11,
                                              color: Color(0xFF64748B),
                                            ),
                                          )
                                        : null,
                                    trailing: Container(
                                      padding: const EdgeInsets.symmetric(
                                        horizontal: 8,
                                        vertical: 3,
                                      ),
                                      decoration: BoxDecoration(
                                        color: const Color(0xFFEEF4FF),
                                        borderRadius:
                                            BorderRadius.circular(999),
                                      ),
                                      child: Text(
                                        '${ac.jobCount} việc',
                                        style: const TextStyle(
                                          fontSize: 11,
                                          fontWeight: FontWeight.w800,
                                          color: AppColors.primary,
                                        ),
                                      ),
                                    ),
                                    onTap: () {
                                      Navigator.pop(context);
                                      p.selectAdminArea(
                                        activeLevel == 'legacyDistrict'
                                            ? AdminAreaSelection(
                                                provinceCode: ac.provinceCode,
                                                legacyDistrictCode: ac.code,
                                                legacyDistrictName: ac.name,
                                              )
                                            : AdminAreaSelection(
                                                provinceCode: ac.provinceCode,
                                                wardCode: ac.code,
                                                wardName: ac.name,
                                              ),
                                      );
                                    },
                                  ),
                                )
                          else if (activeLevel == 'legacyDistrict')
                            ...p.suggestedLegacyDistricts.take(10).map(
                                  (ld) => ListTile(
                                    dense: true,
                                    title: Text(
                                      ld.name,
                                      style: const TextStyle(
                                        fontSize: 13,
                                        fontWeight: FontWeight.w700,
                                      ),
                                    ),
                                    subtitle: ld.mappedWardNames.isNotEmpty
                                        ? Text(
                                            'Gồm ${ld.mappedWardNames.take(3).join(', ')}',
                                            maxLines: 1,
                                            overflow: TextOverflow.ellipsis,
                                            style:
                                                const TextStyle(fontSize: 11),
                                          )
                                        : null,
                                    trailing: Container(
                                      padding: const EdgeInsets.symmetric(
                                        horizontal: 7,
                                        vertical: 2,
                                      ),
                                      decoration: BoxDecoration(
                                        color: const Color(0xFFFEF3C7),
                                        borderRadius: BorderRadius.circular(6),
                                      ),
                                      child: const Text(
                                        'Quận cũ',
                                        style: TextStyle(
                                          fontSize: 10,
                                          fontWeight: FontWeight.w700,
                                          color: Color(0xFF92400E),
                                        ),
                                      ),
                                    ),
                                    onTap: () {
                                      Navigator.pop(context);
                                      p.selectAdminArea(
                                        AdminAreaSelection(
                                          provinceCode: ld.provinceCode,
                                          legacyDistrictCode: ld.code,
                                          legacyDistrictName: ld.name,
                                        ),
                                      );
                                    },
                                  ),
                                )
                          else
                            ...p.suggestedWards.take(10).map(
                                  (w) => ListTile(
                                    dense: true,
                                    title: Text(
                                      w.name,
                                      style: const TextStyle(
                                        fontSize: 13,
                                        fontWeight: FontWeight.w700,
                                      ),
                                    ),
                                    subtitle: w.legacyDistrictNames.isNotEmpty
                                        ? Text(
                                            'Trước đây thuộc ${w.legacyDistrictNames.join(', ')}',
                                            maxLines: 1,
                                            overflow: TextOverflow.ellipsis,
                                            style:
                                                const TextStyle(fontSize: 11),
                                          )
                                        : null,
                                    trailing: Container(
                                      padding: const EdgeInsets.symmetric(
                                        horizontal: 7,
                                        vertical: 2,
                                      ),
                                      decoration: BoxDecoration(
                                        color: const Color(0xFFEFF6FF),
                                        borderRadius: BorderRadius.circular(6),
                                      ),
                                      child: const Text(
                                        'Phường mới',
                                        style: TextStyle(
                                          fontSize: 10,
                                          fontWeight: FontWeight.w700,
                                          color: AppColors.primary,
                                        ),
                                      ),
                                    ),
                                    onTap: () {
                                      Navigator.pop(context);
                                      p.selectAdminArea(
                                        AdminAreaSelection(
                                          provinceCode: w.provinceCode,
                                          wardCode: w.code,
                                          wardName: w.name,
                                        ),
                                      );
                                    },
                                  ),
                                ),
                        ],
                      ),
                    ),
                  ],
                ),
              );
            },
          );
        },
      ),
    );
  }
}

class _LevelSegment extends StatelessWidget {
  final String label;
  final bool selected;
  final VoidCallback onTap;

  const _LevelSegment({
    required this.label,
    required this.selected,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    return GestureDetector(
      onTap: onTap,
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
        decoration: BoxDecoration(
          color: selected ? Colors.white : Colors.transparent,
          borderRadius: BorderRadius.circular(999),
        ),
        child: Text(
          label,
          style: TextStyle(
            fontSize: 11,
            fontWeight: FontWeight.w700,
            color: selected ? AppColors.primary : const Color(0xFF64748B),
          ),
        ),
      ),
    );
  }
}

/// Sheet chọn nhanh trường ĐH hoặc Nhà/Trọ (chấm bản đồ / nhập địa chỉ)
class MapCampusSheet extends StatefulWidget {
  final JobMapDiscoveryProvider provider;

  const MapCampusSheet({super.key, required this.provider});

  @override
  State<MapCampusSheet> createState() => _MapCampusSheetState();
}

class _MapCampusSheetState extends State<MapCampusSheet> {
  final _addressCtrl = TextEditingController();

  @override
  void dispose() {
    _addressCtrl.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final p = widget.provider;
    final bottomInset = MediaQuery.of(context).viewInsets.bottom;

    return Padding(
      padding: EdgeInsets.only(bottom: bottomInset),
      child: Container(
        constraints: BoxConstraints(
          maxHeight: MediaQuery.of(context).size.height * 0.78,
        ),
        decoration: const BoxDecoration(
          color: Colors.white,
          borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const SizedBox(height: 10),
            Container(
              width: 40,
              height: 4,
              decoration: BoxDecoration(
                color: const Color(0xFFCBD5E1),
                borderRadius: BorderRadius.circular(999),
              ),
            ),
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 12, 16, 8),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  const Text(
                    '🏫 Quanh trường / Nhà trọ',
                    style: TextStyle(
                      fontSize: 15,
                      fontWeight: FontWeight.w800,
                      color: Color(0xFF0F172A),
                    ),
                  ),
                  Text(
                    'Bán kính ${p.radiusKm.toInt()} km',
                    style: const TextStyle(
                      fontSize: 12,
                      fontWeight: FontWeight.w700,
                      color: AppColors.primary,
                    ),
                  ),
                ],
              ),
            ),
            const Divider(height: 1, color: Color(0xFFE2E8F0)),
            Flexible(
              child: ListView(
                shrinkWrap: true,
                padding: const EdgeInsets.fromLTRB(14, 10, 14, 18),
                children: [
                  for (final c in p.campuses)
                    Builder(builder: (context) {
                      final active = p.geoMode == JobDiscoveryGeoMode.radius &&
                          p.originKind == 'campus' &&
                          p.selectedCampusCode == c.code;
                      return ListTile(
                        dense: true,
                        selected: active,
                        selectedTileColor: const Color(0xFFEEF4FF),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(12),
                        ),
                        title: Text(
                          c.shortLabel,
                          style: TextStyle(
                            fontSize: 13,
                            fontWeight: FontWeight.w700,
                            color: active
                                ? AppColors.primary
                                : const Color(0xFF0F172A),
                          ),
                        ),
                        subtitle: Text(
                          c.address,
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: const TextStyle(
                            fontSize: 11.5,
                            color: Color(0xFF64748B),
                          ),
                        ),
                        trailing: Container(
                          padding: const EdgeInsets.symmetric(
                            horizontal: 8,
                            vertical: 3,
                          ),
                          decoration: BoxDecoration(
                            color: active
                                ? AppColors.primary
                                : const Color(0xFFF1F5F9),
                            borderRadius: BorderRadius.circular(999),
                          ),
                          child: Text(
                            '${p.radiusKm.toInt()} km',
                            style: TextStyle(
                              fontSize: 11,
                              fontWeight: FontWeight.w700,
                              color: active
                                  ? Colors.white
                                  : const Color(0xFF475569),
                            ),
                          ),
                        ),
                        onTap: () {
                          Navigator.pop(context);
                          p.selectCampus(c.code, radiusKm: p.radiusKm);
                        },
                      );
                    }),
                  const SizedBox(height: 12),
                  const Divider(height: 1, color: Color(0xFFE2E8F0)),
                  const SizedBox(height: 12),
                  OutlinedButton.icon(
                    onPressed: () {
                      Navigator.pop(context);
                      p.startPickHomeOnMap();
                    },
                    style: OutlinedButton.styleFrom(
                      backgroundColor: const Color(0xFFECFDF5),
                      foregroundColor: const Color(0xFF065F46),
                      side: const BorderSide(color: Color(0xFFA7F3D0)),
                      padding: const EdgeInsets.symmetric(vertical: 12),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(12),
                      ),
                    ),
                    icon: const Icon(Icons.add_location_alt_outlined, size: 18),
                    label: const Text(
                      'Chấm vị trí Nhà / Trọ trực tiếp trên bản đồ',
                      style:
                          TextStyle(fontSize: 13, fontWeight: FontWeight.w700),
                    ),
                  ),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      Expanded(
                        child: TextField(
                          controller: _addressCtrl,
                          decoration: InputDecoration(
                            isDense: true,
                            hintText: 'Hoặc nhập tên đường / khu trọ…',
                            hintStyle: const TextStyle(fontSize: 12.5),
                            filled: true,
                            fillColor: const Color(0xFFF8FAFC),
                            border: OutlineInputBorder(
                              borderRadius: BorderRadius.circular(12),
                              borderSide:
                                  const BorderSide(color: Color(0xFFE2E8F0)),
                            ),
                            enabledBorder: OutlineInputBorder(
                              borderRadius: BorderRadius.circular(12),
                              borderSide:
                                  const BorderSide(color: Color(0xFFE2E8F0)),
                            ),
                          ),
                          onSubmitted: (val) {
                            if (val.trim().isEmpty) return;
                            Navigator.pop(context);
                            p.geocodeHomeAddress(val);
                          },
                        ),
                      ),
                      const SizedBox(width: 8),
                      ElevatedButton(
                        onPressed: () {
                          if (_addressCtrl.text.trim().isEmpty) return;
                          Navigator.pop(context);
                          p.geocodeHomeAddress(_addressCtrl.text);
                        },
                        style: ElevatedButton.styleFrom(
                          backgroundColor: const Color(0xFF1E293B),
                          foregroundColor: Colors.white,
                          padding: const EdgeInsets.symmetric(
                            horizontal: 16,
                            vertical: 13,
                          ),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(12),
                          ),
                        ),
                        child: const Text(
                          'Tìm',
                          style: TextStyle(fontWeight: FontWeight.w700),
                        ),
                      ),
                    ],
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

/// Sheet bộ lọc nâng cao (Tỉnh/Thành, Phường/Xã, Hình thức, Ngành nghề, Mức lương)
class MapAdvancedFilterSheet extends StatefulWidget {
  final JobMapDiscoveryProvider provider;
  final List<CategoryOptionDto> categories;

  const MapAdvancedFilterSheet({
    super.key,
    required this.provider,
    required this.categories,
  });

  @override
  State<MapAdvancedFilterSheet> createState() => _MapAdvancedFilterSheetState();
}

class _MapAdvancedFilterSheetState extends State<MapAdvancedFilterSheet> {
  late String _provinceCode;
  late String _wardCode;
  late String _districtName;
  late String _jobKind;
  late int _categoryId;
  late String _pay;

  @override
  void initState() {
    super.initState();
    _provinceCode = widget.provider.provinceCode;
    _wardCode = widget.provider.wardCode;
    _districtName = widget.provider.districtName;
    _jobKind = widget.provider.jobKind;
    _categoryId = widget.provider.categoryId;
    _pay = widget.provider.pay;
  }

  @override
  Widget build(BuildContext context) {
    final provinces = AdministrativeService.instance.cachedProvinces;
    final selectedProv =
        AdministrativeService.instance.getProvinceByCode(_provinceCode);
    final districts = selectedProv?.districts ?? const <DistrictOption>[];

    return Container(
      constraints: BoxConstraints(
        maxHeight: MediaQuery.of(context).size.height * 0.82,
      ),
      decoration: const BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
      ),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const SizedBox(height: 10),
          Container(
            width: 40,
            height: 4,
            decoration: BoxDecoration(
              color: const Color(0xFFCBD5E1),
              borderRadius: BorderRadius.circular(999),
            ),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 12, 12, 8),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                const Text(
                  '🎛️ Bộ lọc nâng cao',
                  style: TextStyle(
                    fontSize: 15.5,
                    fontWeight: FontWeight.w800,
                    color: Color(0xFF0F172A),
                  ),
                ),
                IconButton(
                  onPressed: () => Navigator.pop(context),
                  icon: const Icon(Icons.close_rounded),
                ),
              ],
            ),
          ),
          const Divider(height: 1, color: Color(0xFFE2E8F0)),
          Flexible(
            child: ListView(
              shrinkWrap: true,
              padding: const EdgeInsets.fromLTRB(16, 14, 16, 16),
              children: [
                const _FieldLabel('Tỉnh / Thành phố'),
                DropdownButtonFormField<String>(
                  initialValue:
                      provinces.any((p) => p.code == _provinceCode) ||
                              _provinceCode == 'all'
                          ? _provinceCode
                          : 'all',
                  decoration: _inputDeco(),
                  items: [
                    const DropdownMenuItem(
                        value: 'all', child: Text('Toàn quốc')),
                    ...provinces.map(
                      (p) => DropdownMenuItem(
                        value: p.code,
                        child: Text(
                          AdministrativeService.cleanProvinceName(p.name),
                        ),
                      ),
                    ),
                  ],
                  onChanged: (val) {
                    setState(() {
                      _provinceCode = val ?? 'all';
                      _wardCode = '';
                      _districtName = '';
                    });
                  },
                ),
                const SizedBox(height: 14),
                const _FieldLabel('Phường / Xã'),
                DropdownButtonFormField<String>(
                  initialValue:
                      districts.any((d) => d.code == _wardCode) ? _wardCode : '',
                  decoration: _inputDeco(),
                  items: [
                    const DropdownMenuItem(
                        value: '', child: Text('Tất cả phường/xã')),
                    ...districts.map(
                      (d) => DropdownMenuItem(
                        value: d.code,
                        child: Text(d.name),
                      ),
                    ),
                  ],
                  onChanged: districts.isEmpty
                      ? null
                      : (val) {
                          final chosen = districts
                              .where((d) => d.code == val)
                              .firstOrNull;
                          setState(() {
                            _wardCode = val ?? '';
                            _districtName = chosen?.name ?? '';
                          });
                        },
                ),
                const SizedBox(height: 14),
                const _FieldLabel('Hình thức tuyển dụng'),
                DropdownButtonFormField<String>(
                  initialValue: _jobKind,
                  decoration: _inputDeco(),
                  items: const [
                    DropdownMenuItem(value: '', child: Text('Tất cả loại hình')),
                    DropdownMenuItem(value: '1', child: Text('Theo ca cụ thể')),
                    DropdownMenuItem(
                        value: '2', child: Text('Part-time định kỳ theo tuần')),
                    DropdownMenuItem(
                        value: '3', child: Text('Dự án / Freelance')),
                  ],
                  onChanged: (val) => setState(() => _jobKind = val ?? ''),
                ),
                if (widget.categories.isNotEmpty) ...[
                  const SizedBox(height: 14),
                  const _FieldLabel('Ngành nghề'),
                  DropdownButtonFormField<int>(
                    initialValue: widget.categories
                            .any((c) => c.categoryId == _categoryId)
                        ? _categoryId
                        : 0,
                    decoration: _inputDeco(),
                    items: [
                      const DropdownMenuItem(
                          value: 0, child: Text('Mọi ngành nghề')),
                      ...widget.categories.map(
                        (c) => DropdownMenuItem(
                          value: c.categoryId,
                          child: Text(c.name),
                        ),
                      ),
                    ],
                    onChanged: (val) =>
                        setState(() => _categoryId = val ?? 0),
                  ),
                ],
                const SizedBox(height: 14),
                const _FieldLabel('Mức lương (theo giờ)'),
                DropdownButtonFormField<String>(
                  initialValue: _pay,
                  decoration: _inputDeco(),
                  items: const [
                    DropdownMenuItem(value: '', child: Text('Mọi mức lương')),
                    DropdownMenuItem(value: 'low', child: Text('Dưới 25K/giờ')),
                    DropdownMenuItem(
                        value: 'mid', child: Text('25K – 40K/giờ')),
                    DropdownMenuItem(
                        value: 'high', child: Text('Trên 40K/giờ')),
                  ],
                  onChanged: (val) => setState(() => _pay = val ?? ''),
                ),
              ],
            ),
          ),
          SafeArea(
            top: false,
            child: Container(
              padding: const EdgeInsets.fromLTRB(16, 10, 16, 14),
              decoration: const BoxDecoration(
                border: Border(top: BorderSide(color: Color(0xFFE2E8F0))),
              ),
              child: Row(
                children: [
                  Expanded(
                    child: OutlinedButton(
                      onPressed: () {
                        Navigator.pop(context);
                        widget.provider.resetAllFilters();
                      },
                      style: OutlinedButton.styleFrom(
                        padding: const EdgeInsets.symmetric(vertical: 12),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(12),
                        ),
                      ),
                      child: const Text(
                        'Đặt lại',
                        style: TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    flex: 2,
                    child: ElevatedButton(
                      onPressed: () {
                        Navigator.pop(context);
                        widget.provider.applyAdvancedFilters(
                          provinceCode: _provinceCode,
                          wardCode: _wardCode,
                          districtName: _districtName,
                          jobKind: _jobKind,
                          categoryId: _categoryId,
                          pay: _pay,
                        );
                      },
                      style: ElevatedButton.styleFrom(
                        backgroundColor: AppColors.primary,
                        foregroundColor: Colors.white,
                        padding: const EdgeInsets.symmetric(vertical: 12),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(12),
                        ),
                      ),
                      child: const Text(
                        'Áp dụng bộ lọc',
                        style: TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }

  InputDecoration _inputDeco() {
    return InputDecoration(
      isDense: true,
      filled: true,
      fillColor: const Color(0xFFF8FAFC),
      contentPadding: const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
      border: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(color: Color(0xFFE2E8F0)),
      ),
      enabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(color: Color(0xFFE2E8F0)),
      ),
    );
  }
}

class _FieldLabel extends StatelessWidget {
  final String text;
  const _FieldLabel(this.text);

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 6),
      child: Text(
        text,
        style: const TextStyle(
          fontSize: 12.5,
          fontWeight: FontWeight.w700,
          color: Color(0xFF334155),
        ),
      ),
    );
  }
}
