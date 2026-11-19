import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../providers/schedule_provider.dart';
import '../../widgets/adaptive_role_shell.dart';

class PreferencesScreen extends StatefulWidget {
  const PreferencesScreen({super.key});

  @override
  State<PreferencesScreen> createState() => _PreferencesScreenState();
}

class _PreferencesScreenState extends State<PreferencesScreen> {
  double _maxDistanceKm = 10.0;
  bool _enableMinSalary = false;
  double _minSalarySlider = 30000;
  double _weightDistance = 1.0;
  double _weightSalary = 1.0;
  double _weightCategory = 1.0;
  double _weightSchedule = 1.5;
  final Set<int> _selectedCategoryIds = {};
  bool _loadedSuccessfully = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadPreferences();
    });
  }

  Future<void> _loadPreferences() async {
    final scheduleProvider = context.read<ScheduleProvider>();
    final ok = await scheduleProvider.fetchMyPreferences();
    if (!mounted) return;

    final prefs = scheduleProvider.preferences;
    if (ok && prefs != null) {
      setState(() {
        _loadedSuccessfully = true;
        _maxDistanceKm = prefs.maxDistanceKm.clamp(1.0, 50.0);
        if (prefs.expectedSalaryMin != null && prefs.expectedSalaryMin! > 0) {
          _enableMinSalary = true;
          _minSalarySlider =
              prefs.expectedSalaryMin!.toDouble().clamp(20000.0, 100000.0);
        } else {
          _enableMinSalary = false;
        }
        _weightDistance = prefs.weightDistance.clamp(0.0, 3.0);
        _weightSalary = prefs.weightSalary.clamp(0.0, 3.0);
        _weightCategory = prefs.weightCategory.clamp(0.0, 3.0);
        _weightSchedule = prefs.weightSchedule.clamp(0.0, 3.0);
        _selectedCategoryIds
          ..clear()
          ..addAll(prefs.preferredCategories.map((c) => c.categoryId));
      });
    }
  }

  void _resetDefaults() {
    setState(() {
      _maxDistanceKm = 10.0;
      _enableMinSalary = false;
      _minSalarySlider = 30000;
      _weightDistance = 1.0;
      _weightSalary = 1.0;
      _weightCategory = 1.0;
      _weightSchedule = 1.5;
      _selectedCategoryIds.clear();
    });
  }

  Future<void> _savePreferences() async {
    final totalWeight =
        _weightDistance + _weightSalary + _weightCategory + _weightSchedule;
    if (totalWeight <= 0) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Tổng trọng số ưu tiên phải lớn hơn 0.'),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }

    final scheduleProvider = context.read<ScheduleProvider>();
    final success = await scheduleProvider.updatePreferences(
      expectedSalaryMin: _enableMinSalary ? _minSalarySlider.round() : null,
      maxDistanceKm: _maxDistanceKm.roundToDouble(),
      weightDistance: double.parse(_weightDistance.toStringAsFixed(1)),
      weightSalary: double.parse(_weightSalary.toStringAsFixed(1)),
      weightCategory: double.parse(_weightCategory.toStringAsFixed(1)),
      weightSchedule: double.parse(_weightSchedule.toStringAsFixed(1)),
      preferredCategoryIds: _selectedCategoryIds.toList(),
    );

    if (!mounted) return;

    if (success) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Đã cập nhật tiêu chí tìm việc thành công!'),
          backgroundColor: AppColors.success,
        ),
      );
      Navigator.pop(context);
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            scheduleProvider.errorMessage ?? 'Không thể lưu tiêu chí tìm việc.',
          ),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  int _pct(double w, double total) {
    if (total <= 0) return 0;
    return ((w / total) * 100).round();
  }

  Widget _buildWeightSlider({
    required String label,
    required double value,
    required double total,
    required Color color,
    required ValueChanged<double> onChanged,
  }) {
    final pct = _pct(value, total);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          mainAxisAlignment: MainAxisAlignment.spaceBetween,
          children: [
            Text(
              label,
              style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13),
            ),
            Text(
              '${value.toStringAsFixed(1)} ($pct%)',
              style: TextStyle(
                fontWeight: FontWeight.w800,
                fontSize: 12.5,
                color: color,
              ),
            ),
          ],
        ),
        Slider(
          value: value,
          min: 0.0,
          max: 3.0,
          divisions: 30,
          activeColor: color,
          onChanged: onChanged,
        ),
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    final scheduleProvider = context.watch<ScheduleProvider>();
    final availableCategories =
        scheduleProvider.preferences?.availableCategories ?? [];
    final totalWeight =
        _weightDistance + _weightSalary + _weightCategory + _weightSchedule;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Tiêu chí tìm việc (Matching)'),
        actions: [
          if (_loadedSuccessfully)
            TextButton(
              onPressed: scheduleProvider.isSaving ? null : _resetDefaults,
              child: const Text('Mặc định'),
            ),
        ],
      ),
      body: scheduleProvider.isLoadingPreferences && !_loadedSuccessfully
          ? const Center(child: CircularProgressIndicator())
          : (scheduleProvider.preferencesError != null && !_loadedSuccessfully)
              ? Center(
                  child: Padding(
                    padding: const EdgeInsets.all(24),
                    child: Column(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        const Icon(Icons.error_outline_rounded,
                            size: 48, color: AppColors.error),
                        const SizedBox(height: 12),
                        Text(
                          scheduleProvider.preferencesError!,
                          textAlign: TextAlign.center,
                          style: const TextStyle(color: AppColors.textSecondary),
                        ),
                        const SizedBox(height: 16),
                        ElevatedButton.icon(
                          onPressed: _loadPreferences,
                          icon: const Icon(Icons.refresh_rounded),
                          label: const Text('Thử lại'),
                        ),
                      ],
                    ),
                  ),
                )
              : RefreshIndicator(
                  onRefresh: _loadPreferences,
                  child: SingleChildScrollView(
                    physics: const AlwaysScrollableScrollPhysics(),
                    padding: const EdgeInsets.symmetric(
                        horizontal: 16, vertical: 16),
                    child: ResponsiveContainer(
                      maxWidth: 760,
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          // Khoảng cách tối đa (1..50 km)
                          Row(
                            mainAxisAlignment: MainAxisAlignment.spaceBetween,
                            children: [
                              const Text(
                                'Khoảng cách tối đa từ trường/nhà:',
                                style: TextStyle(
                                    fontWeight: FontWeight.w700, fontSize: 14),
                              ),
                              Text(
                                '${_maxDistanceKm.round()} km',
                                style: const TextStyle(
                                  fontWeight: FontWeight.w800,
                                  color: AppColors.primary,
                                ),
                              ),
                            ],
                          ),
                          Slider(
                            value: _maxDistanceKm,
                            min: 1,
                            max: 50,
                            divisions: 49,
                            activeColor: AppColors.primary,
                            onChanged: (val) {
                              setState(() => _maxDistanceKm = val);
                            },
                          ),
                          const SizedBox(height: 12),

                          // Lương kỳ vọng tối thiểu
                          SwitchListTile.adaptive(
                            contentPadding: EdgeInsets.zero,
                            value: _enableMinSalary,
                            onChanged: (v) =>
                                setState(() => _enableMinSalary = v),
                            title: const Text(
                              'Đặt mức lương tối thiểu (quy đổi giờ)',
                              style: TextStyle(
                                  fontWeight: FontWeight.w700, fontSize: 14),
                            ),
                            subtitle: Text(
                              _enableMinSalary
                                  ? CurrencyFormatter.formatPerHour(
                                      _minSalarySlider.round())
                                  : 'Không giới hạn mức lương tối thiểu',
                              style: const TextStyle(
                                fontWeight: FontWeight.w600,
                                color: AppColors.primary,
                              ),
                            ),
                          ),
                          if (_enableMinSalary)
                            Slider(
                              value: _minSalarySlider,
                              min: 20000,
                              max: 100000,
                              divisions: 16,
                              activeColor: AppColors.secondary,
                              onChanged: (val) {
                                setState(() => _minSalarySlider = val);
                              },
                            ),
                          const SizedBox(height: 16),

                          // Trọng số Matching Engine (thang 0.0 - 3.0 đồng bộ Web & Backend)
                          Container(
                            padding: const EdgeInsets.all(14),
                            decoration: BoxDecoration(
                              color: AppColors.primaryContainer
                                  .withValues(alpha: 0.3),
                              borderRadius: BorderRadius.circular(14),
                              border:
                                  Border.all(color: AppColors.primaryContainer),
                            ),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                const Text(
                                  'Trọng số ưu tiên Matching (thang 0.0 – 3.0)',
                                  style: TextStyle(
                                    fontWeight: FontWeight.w800,
                                    fontSize: 14.5,
                                    color: AppColors.primaryDark,
                                  ),
                                ),
                                const SizedBox(height: 4),
                                const Text(
                                  'Hệ thống tự chuẩn hóa tỉ lệ % theo tổng 4 yếu tố. Đặt 0.0 nếu muốn bỏ qua yếu tố đó.',
                                  style: TextStyle(
                                    fontSize: 12,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                                const SizedBox(height: 10),
                                // Normalized 4-color bar
                                ClipRRect(
                                  borderRadius: BorderRadius.circular(6),
                                  child: SizedBox(
                                    height: 10,
                                    child: totalWeight > 0
                                        ? Row(
                                            children: [
                                              if (_weightDistance > 0)
                                                Expanded(
                                                  flex: (_weightDistance * 100)
                                                      .round(),
                                                  child: Container(
                                                      color: AppColors.primary),
                                                ),
                                              if (_weightSalary > 0)
                                                Expanded(
                                                  flex: (_weightSalary * 100)
                                                      .round(),
                                                  child: Container(
                                                      color:
                                                          AppColors.secondary),
                                                ),
                                              if (_weightCategory > 0)
                                                Expanded(
                                                  flex: (_weightCategory * 100)
                                                      .round(),
                                                  child: Container(
                                                      color: AppColors.warning),
                                                ),
                                              if (_weightSchedule > 0)
                                                Expanded(
                                                  flex: (_weightSchedule * 100)
                                                      .round(),
                                                  child: Container(
                                                      color: AppColors.success),
                                                ),
                                            ],
                                          )
                                        : Container(color: AppColors.errorLight),
                                  ),
                                ),
                                const SizedBox(height: 14),
                                _buildWeightSlider(
                                  label: 'Khoảng cách gần',
                                  value: _weightDistance,
                                  total: totalWeight,
                                  color: AppColors.primary,
                                  onChanged: (v) =>
                                      setState(() => _weightDistance = v),
                                ),
                                _buildWeightSlider(
                                  label: 'Mức lương cao',
                                  value: _weightSalary,
                                  total: totalWeight,
                                  color: AppColors.secondary,
                                  onChanged: (v) =>
                                      setState(() => _weightSalary = v),
                                ),
                                _buildWeightSlider(
                                  label: 'Đúng ngành nghề',
                                  value: _weightCategory,
                                  total: totalWeight,
                                  color: AppColors.warning,
                                  onChanged: (v) =>
                                      setState(() => _weightCategory = v),
                                ),
                                _buildWeightSlider(
                                  label: 'Khớp lịch rảnh',
                                  value: _weightSchedule,
                                  total: totalWeight,
                                  color: AppColors.success,
                                  onChanged: (v) =>
                                      setState(() => _weightSchedule = v),
                                ),
                                if (totalWeight <= 0)
                                  const Text(
                                    'Vui lòng chọn ít nhất một yếu tố lớn hơn 0.0.',
                                    style: TextStyle(
                                      fontSize: 12,
                                      color: AppColors.error,
                                      fontWeight: FontWeight.w600,
                                    ),
                                  ),
                              ],
                            ),
                          ),
                          const SizedBox(height: 20),

                          // Danh mục ngành nghề quan tâm
                          if (availableCategories.isNotEmpty) ...[
                            const Text(
                              'Ngành nghề ưu tiên tìm kiếm:',
                              style: TextStyle(
                                  fontWeight: FontWeight.w700, fontSize: 14),
                            ),
                            const SizedBox(height: 8),
                            Wrap(
                              spacing: 8,
                              runSpacing: 6,
                              children: availableCategories.map((c) {
                                final isSelected = _selectedCategoryIds
                                    .contains(c.categoryId);
                                return FilterChip(
                                  label: Text(c.name),
                                  selected: isSelected,
                                  selectedColor: AppColors.primary,
                                  checkmarkColor: Colors.white,
                                  labelStyle: TextStyle(
                                    color: isSelected
                                        ? Colors.white
                                        : AppColors.textPrimary,
                                    fontWeight: isSelected
                                        ? FontWeight.w700
                                        : FontWeight.w500,
                                  ),
                                  onSelected: (val) {
                                    setState(() {
                                      if (val) {
                                        _selectedCategoryIds.add(c.categoryId);
                                      } else {
                                        _selectedCategoryIds
                                            .remove(c.categoryId);
                                      }
                                    });
                                  },
                                );
                              }).toList(),
                            ),
                          ],
                          const SizedBox(height: 24),

                          SizedBox(
                            width: double.infinity,
                            child: ElevatedButton(
                              onPressed: (scheduleProvider.isSaving ||
                                      !_loadedSuccessfully ||
                                      totalWeight <= 0)
                                  ? null
                                  : _savePreferences,
                              child: scheduleProvider.isSaving
                                  ? const SizedBox(
                                      height: 20,
                                      width: 20,
                                      child: CircularProgressIndicator(
                                        strokeWidth: 2,
                                        color: Colors.white,
                                      ),
                                    )
                                  : const Text('Lưu tiêu chí tìm việc'),
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
    );
  }
}
