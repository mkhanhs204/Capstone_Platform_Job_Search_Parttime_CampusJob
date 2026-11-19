import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../providers/schedule_provider.dart';

class PreferencesScreen extends StatefulWidget {
  const PreferencesScreen({super.key});

  @override
  State<PreferencesScreen> createState() => _PreferencesScreenState();
}

class _PreferencesScreenState extends State<PreferencesScreen> {
  double _maxDistanceKm = 10.0;
  num? _expectedSalaryMin;
  double _weightDistance = 0.30;
  double _weightSalary = 0.30;
  double _weightCategory = 0.20;
  double _weightSchedule = 0.20;
  final Set<int> _selectedCategoryIds = {};

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadPreferences();
    });
  }

  void _loadPreferences() async {
    final scheduleProvider = context.read<ScheduleProvider>();
    await scheduleProvider.fetchMyPreferences();

    final prefs = scheduleProvider.preferences;
    if (prefs != null) {
      var wd = prefs.weightDistance;
      var ws = prefs.weightSalary;
      var wc = prefs.weightCategory;
      var wsch = prefs.weightSchedule;
      final sum = wd + ws + wc + wsch;
      if ((wd > 0.8 || ws > 0.8 || wc > 0.8 || wsch > 0.8) && sum > 0) {
        wd = wd / sum;
        ws = ws / sum;
        wc = wc / sum;
        wsch = wsch / sum;
      }
      setState(() {
        _maxDistanceKm = prefs.maxDistanceKm.clamp(2.0, 30.0);
        _expectedSalaryMin = prefs.expectedSalaryMin;
        _weightDistance = wd.clamp(0.1, 0.8);
        _weightSalary = ws.clamp(0.1, 0.8);
        _weightCategory = wc.clamp(0.1, 0.8);
        _weightSchedule = wsch.clamp(0.1, 0.8);
        _selectedCategoryIds.clear();
        for (final c in prefs.preferredCategories) {
          _selectedCategoryIds.add(c.categoryId);
        }
      });
    }
  }

  void _savePreferences() async {
    final scheduleProvider = context.read<ScheduleProvider>();
    final success = await scheduleProvider.updatePreferences(
      expectedSalaryMin: _expectedSalaryMin,
      maxDistanceKm: _maxDistanceKm,
      weightDistance: _weightDistance,
      weightSalary: _weightSalary,
      weightCategory: _weightCategory,
      weightSchedule: _weightSchedule,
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
    }
  }

  @override
  Widget build(BuildContext context) {
    final scheduleProvider = context.watch<ScheduleProvider>();
    final availableCategories =
        scheduleProvider.preferences?.availableCategories ?? [];

    return Scaffold(
      appBar: AppBar(
        title: const Text('Tiêu chí tìm việc (Matching)'),
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            // Khoảng cách tối đa (km)
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                const Text(
                  'Khoảng cách tối đa từ trường/nhà:',
                  style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
                ),
                Text(
                  '${_maxDistanceKm.round()} km',
                  style: const TextStyle(
                    fontWeight: FontWeight.w700,
                    color: AppColors.primary,
                  ),
                ),
              ],
            ),
            Slider(
              value: _maxDistanceKm,
              min: 2,
              max: 30,
              divisions: 14,
              activeColor: AppColors.primary,
              onChanged: (val) {
                setState(() => _maxDistanceKm = val);
              },
            ),
            const SizedBox(height: 16),

            // Lương kỳ vọng tối thiểu
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                const Text(
                  'Mức lương kỳ vọng tối thiểu:',
                  style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
                ),
                Text(
                  _expectedSalaryMin != null
                      ? CurrencyFormatter.formatPerHour(_expectedSalaryMin)
                      : 'Không yêu cầu',
                  style: const TextStyle(
                    fontWeight: FontWeight.w700,
                    color: AppColors.primary,
                  ),
                ),
              ],
            ),
            Slider(
              value: (_expectedSalaryMin ?? 0).toDouble().clamp(0.0, 80000.0),
              min: 0,
              max: 80000,
              divisions: 8,
              activeColor: AppColors.secondary,
              onChanged: (val) {
                setState(() => _expectedSalaryMin = val > 0 ? val.round() : null);
              },
            ),
            const SizedBox(height: 20),

            // Trọng số Matching Engine BF-05
            Container(
              padding: const EdgeInsets.all(14),
              decoration: BoxDecoration(
                color: AppColors.primaryContainer.withValues(alpha: 0.3),
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: AppColors.primaryContainer),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text(
                    'Ưu tiên gợi ý việc làm phù hợp',
                    style: TextStyle(
                      fontWeight: FontWeight.w700,
                      fontSize: 15,
                      color: AppColors.primaryDark,
                    ),
                  ),
                  const SizedBox(height: 4),
                  const Text(
                    'Điều chỉnh mức độ ưu tiên giữa khoảng cách, lương, ngành nghề và lịch rảnh:',
                    style: TextStyle(
                        fontSize: 12, color: AppColors.textSecondary),
                  ),
                  const SizedBox(height: 12),

                  // Trọng số khoảng cách
                  Text('Ưu tiên Khoảng cách gần: ${(_weightDistance * 100).round()}%'),
                  Slider(
                    value: _weightDistance,
                    min: 0.1,
                    max: 0.8,
                    activeColor: AppColors.primary,
                    onChanged: (v) => setState(() => _weightDistance = v),
                  ),

                  // Trọng số lương
                  Text('Ưu tiên Mức lương cao: ${(_weightSalary * 100).round()}%'),
                  Slider(
                    value: _weightSalary,
                    min: 0.1,
                    max: 0.8,
                    activeColor: AppColors.secondary,
                    onChanged: (v) => setState(() => _weightSalary = v),
                  ),

                  // Trọng số ngành nghề
                  Text('Ưu tiên Đúng ngành nghề: ${(_weightCategory * 100).round()}%'),
                  Slider(
                    value: _weightCategory,
                    min: 0.1,
                    max: 0.8,
                    activeColor: AppColors.warning,
                    onChanged: (v) => setState(() => _weightCategory = v),
                  ),

                  // Trọng số lịch rảnh
                  Text('Ưu tiên Khớp lịch rảnh: ${(_weightSchedule * 100).round()}%'),
                  Slider(
                    value: _weightSchedule,
                    min: 0.1,
                    max: 0.8,
                    activeColor: AppColors.success,
                    onChanged: (v) => setState(() => _weightSchedule = v),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 20),

            // Danh mục ngành nghề quan tâm
            if (availableCategories.isNotEmpty) ...[
              const Text(
                'Ngành nghề ưu tiên tìm kiếm:',
                style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
              ),
              const SizedBox(height: 8),
              Wrap(
                spacing: 8,
                children: availableCategories.map((c) {
                  final isSelected =
                      _selectedCategoryIds.contains(c.categoryId);
                  return FilterChip(
                    label: Text(c.name),
                    selected: isSelected,
                    selectedColor: AppColors.primary,
                    checkmarkColor: Colors.white,
                    labelStyle: TextStyle(
                      color: isSelected ? Colors.white : AppColors.textPrimary,
                      fontWeight:
                          isSelected ? FontWeight.w700 : FontWeight.w500,
                    ),
                    onSelected: (val) {
                      setState(() {
                        if (val) {
                          _selectedCategoryIds.add(c.categoryId);
                        } else {
                          _selectedCategoryIds.remove(c.categoryId);
                        }
                      });
                    },
                  );
                }).toList(),
              ),
            ],
            const SizedBox(height: 24),

            ElevatedButton(
              onPressed: scheduleProvider.isSaving ? null : _savePreferences,
              child: scheduleProvider.isSaving
                  ? const CircularProgressIndicator(color: Colors.white)
                  : const Text('Lưu tiêu chí tìm việc'),
            ),
          ],
        ),
      ),
    );
  }
}
