import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/push_notification_service.dart';
import '../../core/utils/currency_formatter.dart';
import '../../providers/job_provider.dart';
import '../../providers/schedule_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/confirm_dialog.dart';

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
  bool _highMatchAlertEnabled = false;
  int _highMatchAlertThreshold = 80;
  final Set<int> _selectedCategoryIds = {};
  bool _loadedSuccessfully = false;
  bool _isDirty = false;

  double get _distanceSliderMax =>
      _maxDistanceKm > 50.0 ? _maxDistanceKm.ceilToDouble().clamp(50.0, 500.0) : 50.0;
  double get _salarySliderMax =>
      _minSalarySlider > 100000.0
          ? _minSalarySlider.ceilToDouble().clamp(100000.0, 100000000.0)
          : 100000.0;
  double get _salarySliderMin =>
      _minSalarySlider < 20000.0
          ? _minSalarySlider.floorToDouble().clamp(1.0, 20000.0)
          : 20000.0;
  double _weightSliderMax(double val) =>
      val > 3.0 ? val.ceilToDouble().clamp(3.0, 99.99) : 3.0;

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
        _isDirty = false;
        // Không tự cắt cụt giá trị hợp lệ từ Backend (<= 500 km, <= 100M VND/h, weight <= 99.99)
        _maxDistanceKm = prefs.maxDistanceKm.clamp(0.01, 500.0);
        if (prefs.expectedSalaryMin != null && prefs.expectedSalaryMin! > 0) {
          _enableMinSalary = true;
          _minSalarySlider =
              prefs.expectedSalaryMin!.toDouble().clamp(0.01, 100000000.0);
        } else {
          _enableMinSalary = false;
        }
        _weightDistance = prefs.weightDistance.clamp(0.0, 99.99);
        _weightSalary = prefs.weightSalary.clamp(0.0, 99.99);
        _weightCategory = prefs.weightCategory.clamp(0.0, 99.99);
        _weightSchedule = prefs.weightSchedule.clamp(0.0, 99.99);
        _highMatchAlertEnabled = prefs.highMatchAlertEnabled;
        _highMatchAlertThreshold = prefs.highMatchAlertThreshold.clamp(50, 95);
        _selectedCategoryIds
          ..clear()
          ..addAll(prefs.preferredCategories.map((c) => c.categoryId));
      });
    }
  }

  Future<void> _resetDefaults() async {
    final confirmed = await showConfirmDialog(
      context,
      title: 'Khôi phục tiêu chí về mặc định?',
      message:
          'Toàn bộ ngành nghề đã chọn, mức lương kỳ vọng, 4 trọng số và cài đặt cảnh báo việc làm khớp cao sẽ được đặt lại về giá trị mặc định (chưa lưu cho tới khi bạn bấm Lưu).',
      confirmLabel: 'Khôi phục mặc định',
      isDanger: true,
    );
    if (!confirmed || !mounted) return;

    setState(() {
      _isDirty = true;
      _maxDistanceKm = 10.0;
      _enableMinSalary = false;
      _minSalarySlider = 30000;
      _weightDistance = 1.0;
      _weightSalary = 1.0;
      _weightCategory = 1.0;
      _weightSchedule = 1.0;
      _highMatchAlertEnabled = false;
      _highMatchAlertThreshold = 80;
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
      highMatchAlertEnabled: _highMatchAlertEnabled,
      highMatchAlertThreshold: _highMatchAlertThreshold,
      preferredCategoryIds: _selectedCategoryIds.toList(),
    );

    if (!mounted) return;

    if (success) {
      setState(() => _isDirty = false);
      context.read<JobProvider>().fetchMatchingJobs();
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
    String? helperText,
    bool isWarning = false,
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
          value: value.clamp(0.0, _weightSliderMax(value)),
          min: 0.0,
          max: _weightSliderMax(value),
          divisions: (_weightSliderMax(value) * 10).round(),
          activeColor: color,
          onChanged: (v) {
            _isDirty = true;
            onChanged(v);
          },
        ),
        if (helperText != null) ...[
          Padding(
            padding: const EdgeInsets.only(bottom: 6),
            child: Text(
              helperText,
              style: TextStyle(
                fontSize: 11.5,
                color: isWarning ? AppColors.warning : AppColors.textSecondary,
                fontWeight: isWarning ? FontWeight.w600 : FontWeight.w400,
              ),
            ),
          ),
        ],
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

    return PopScope(
      canPop: !_isDirty,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        final discard = await showDialog<bool>(
          context: context,
          builder: (ctx) => AlertDialog(
            title: const Text('Thay đổi chưa được lưu'),
            content: const Text(
              'Bạn có thay đổi tiêu chí tìm việc chưa lưu. Bạn có chắc muốn rời khỏi trang và hủy các thay đổi này?',
            ),
            actions: [
              TextButton(
                onPressed: () => Navigator.pop(ctx, false),
                child: const Text('Ở lại'),
              ),
              ElevatedButton(
                onPressed: () => Navigator.pop(ctx, true),
                child: const Text('Hủy thay đổi'),
              ),
            ],
          ),
        );
        if (discard == true && context.mounted) {
          Navigator.of(context).pop();
        }
      },
      child: Scaffold(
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
                  onRefresh: () async {
                    if (_isDirty) {
                      final discard = await showDialog<bool>(
                        context: context,
                        builder: (ctx) => AlertDialog(
                          title: const Text('Tải lại sẽ mất thay đổi chưa lưu'),
                          content: const Text(
                            'Bạn có thay đổi tiêu chí chưa lưu. Tiếp tục tải lại từ máy chủ?',
                          ),
                          actions: [
                            TextButton(
                              onPressed: () => Navigator.pop(ctx, false),
                              child: const Text('Hủy'),
                            ),
                            ElevatedButton(
                              onPressed: () => Navigator.pop(ctx, true),
                              child: const Text('Tải lại'),
                            ),
                          ],
                        ),
                      );
                      if (discard != true) return;
                    }
                    await _loadPreferences();
                  },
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
                            value: _maxDistanceKm.clamp(1.0, _distanceSliderMax),
                            min: 1,
                            max: _distanceSliderMax,
                            divisions: (_distanceSliderMax - 1).round().clamp(1, 500),
                            activeColor: AppColors.primary,
                            onChanged: (val) {
                              setState(() {
                                _isDirty = true;
                                _maxDistanceKm = val;
                              });
                            },
                          ),
                          const SizedBox(height: 12),

                          // Mức lương mục tiêu theo giờ (Soft Matching)
                          SwitchListTile.adaptive(
                            contentPadding: EdgeInsets.zero,
                            value: _enableMinSalary,
                            onChanged: (v) => setState(() {
                              _isDirty = true;
                              _enableMinSalary = v;
                            }),
                            title: const Text(
                              'Mức lương mục tiêu theo giờ',
                              style: TextStyle(
                                  fontWeight: FontWeight.w700, fontSize: 14),
                            ),
                            subtitle: Text(
                              _enableMinSalary
                                  ? CurrencyFormatter.formatPerHour(
                                      _minSalarySlider.round())
                                  : 'Không đặt mức lương mục tiêu',
                              style: const TextStyle(
                                fontWeight: FontWeight.w600,
                                color: AppColors.primary,
                              ),
                            ),
                          ),
                          const Text(
                            'Dùng để chấm điểm mức độ phù hợp về lương — không loại cứng việc có lương thấp hơn; lương theo ca/ngày/tháng được quy đổi ước lượng sang VNĐ/giờ.',
                            style: TextStyle(
                              fontSize: 12,
                              height: 1.4,
                              color: AppColors.textSecondary,
                            ),
                          ),
                          if (_enableMinSalary)
                            Slider(
                              value: _minSalarySlider.clamp(
                                  _salarySliderMin, _salarySliderMax),
                              min: _salarySliderMin,
                              max: _salarySliderMax,
                              divisions: 16,
                              activeColor: AppColors.secondary,
                              onChanged: (val) {
                                setState(() {
                                  _isDirty = true;
                                  _minSalarySlider = val;
                                });
                              },
                            ),
                          if (_enableMinSalary && _weightSalary <= 0)
                            Container(
                              width: double.infinity,
                              margin: const EdgeInsets.only(top: 6),
                              padding: const EdgeInsets.symmetric(
                                horizontal: 12,
                                vertical: 8,
                              ),
                              decoration: BoxDecoration(
                                color: AppColors.warning.withValues(alpha: 0.12),
                                borderRadius: BorderRadius.circular(10),
                                border: Border.all(
                                  color: AppColors.warning.withValues(alpha: 0.45),
                                ),
                              ),
                              child: const Text(
                                'Trọng số lương đang là 0.0 — mức lương mục tiêu tạm thời không được tính vào điểm gợi ý.',
                                style: TextStyle(
                                  fontSize: 12,
                                  color: AppColors.textPrimary,
                                  fontWeight: FontWeight.w600,
                                ),
                              ),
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
                                  helperText: _weightSalary <= 0
                                      ? 'Trọng số 0.0 — tiêu chí lương đang tắt, không tính vào điểm gợi ý.'
                                      : (_enableMinSalary
                                          ? 'Mục tiêu: ${CurrencyFormatter.formatPerHour(_minSalarySlider.round())}'
                                          : 'Mọi mức lương'),
                                  isWarning: _weightSalary <= 0,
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
                                  label: 'Khớp lịch nhận việc',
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
                          const SizedBox(height: 20),

                          // Cảnh báo việc làm mới phù hợp cao (Chuông + Push điện thoại)
                          Container(
                            padding: const EdgeInsets.all(14),
                            decoration: BoxDecoration(
                              color: Colors.white,
                              borderRadius: BorderRadius.circular(14),
                              border: Border.all(
                                color: _highMatchAlertEnabled
                                    ? AppColors.primary.withValues(alpha: 0.45)
                                    : AppColors.border,
                              ),
                            ),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                SwitchListTile.adaptive(
                                  contentPadding: EdgeInsets.zero,
                                  title: const Text(
                                    'Báo khi có việc làm mới phù hợp',
                                    style: TextStyle(
                                      fontWeight: FontWeight.w700,
                                      fontSize: 14,
                                    ),
                                  ),
                                  subtitle: const Padding(
                                    padding: EdgeInsets.only(top: 4),
                                    child: Text(
                                      'Hệ thống chạy ngầm và gửi thông báo chuông kèm Push ngoài màn hình điện thoại khi có việc mới đạt điểm phù hợp cao.',
                                      style: TextStyle(
                                        fontSize: 12,
                                        color: AppColors.textSecondary,
                                      ),
                                    ),
                                  ),
                                  value: _highMatchAlertEnabled,
                                  activeTrackColor: AppColors.primary,
                                  onChanged: (val) async {
                                    final messenger =
                                        ScaffoldMessenger.of(context);
                                    setState(() => _highMatchAlertEnabled = val);
                                    if (val) {
                                      final granted = await PushNotificationService
                                          .instance
                                          .requestPermission();
                                      if (!granted && mounted) {
                                        messenger.showSnackBar(
                                          const SnackBar(
                                            content: Text(
                                              'Bạn chưa cấp quyền thông báo điện thoại. Hãy bật quyền trong Cài đặt để nhận Push ngoài màn hình.',
                                            ),
                                            backgroundColor: AppColors.warning,
                                          ),
                                        );
                                      }
                                    }
                                  },
                                ),
                                if (_highMatchAlertEnabled) ...[
                                  const Divider(height: 18),
                                  Row(
                                    mainAxisAlignment:
                                        MainAxisAlignment.spaceBetween,
                                    children: [
                                      const Expanded(
                                        child: Text(
                                          'Ngưỡng Match Score tối thiểu:',
                                          style: TextStyle(
                                            fontWeight: FontWeight.w600,
                                            fontSize: 13,
                                          ),
                                        ),
                                      ),
                                      Container(
                                        padding: const EdgeInsets.symmetric(
                                            horizontal: 10, vertical: 4),
                                        decoration: BoxDecoration(
                                          color: AppColors.primary,
                                          borderRadius:
                                              BorderRadius.circular(20),
                                        ),
                                        child: Text(
                                          '> $_highMatchAlertThreshold%',
                                          style: const TextStyle(
                                            color: Colors.white,
                                            fontWeight: FontWeight.w700,
                                            fontSize: 12.5,
                                          ),
                                        ),
                                      ),
                                    ],
                                  ),
                                  Slider(
                                    value: _highMatchAlertThreshold.toDouble(),
                                    min: 50,
                                    max: 95,
                                    divisions: 9,
                                    label: '> $_highMatchAlertThreshold%',
                                    activeColor: AppColors.primary,
                                    onChanged: (v) => setState(
                                      () => _highMatchAlertThreshold = v.round(),
                                    ),
                                  ),
                                  Wrap(
                                    spacing: 8,
                                    children: [70, 80, 85, 90].map((preset) {
                                      final selected =
                                          _highMatchAlertThreshold == preset;
                                      return ChoiceChip(
                                        label: Text('> $preset%'),
                                        selected: selected,
                                        selectedColor: AppColors.primary,
                                        labelStyle: TextStyle(
                                          fontSize: 12,
                                          fontWeight: FontWeight.w600,
                                          color: selected
                                              ? Colors.white
                                              : AppColors.textPrimary,
                                        ),
                                        onSelected: (_) => setState(
                                          () =>
                                              _highMatchAlertThreshold = preset,
                                        ),
                                      );
                                    }).toList(),
                                  ),
                                  const SizedBox(height: 8),
                                  const Text(
                                    'Nếu có nhiều việc mới cùng vượt ngưỡng, hệ thống sẽ gộp thành 1 thông báo — chạm vào để xem danh sách đã lọc sẵn.',
                                    style: TextStyle(
                                      fontSize: 11.5,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                                ],
                              ],
                            ),
                          ),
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
      ),
    );
  }
}
