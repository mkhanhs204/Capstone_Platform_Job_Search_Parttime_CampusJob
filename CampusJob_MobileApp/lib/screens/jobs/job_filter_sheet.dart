import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../providers/job_provider.dart';

class JobFilterSheet extends StatefulWidget {
  const JobFilterSheet({super.key});

  @override
  State<JobFilterSheet> createState() => _JobFilterSheetState();
}

class _JobFilterSheetState extends State<JobFilterSheet> {
  late num? _minSalary;
  late bool _urgentOnly;
  late double? _radiusKm;
  int? _selectedCategoryId;

  @override
  void initState() {
    super.initState();
    final p = context.read<JobProvider>();
    _minSalary = p.filterMinSalary;
    _urgentOnly = p.filterUrgentOnly;
    _radiusKm = p.filterRadiusKm ?? 10.0;
    _selectedCategoryId = p.selectedCategoryId;
  }

  @override
  Widget build(BuildContext context) {
    final categories = context.watch<JobProvider>().categories;

    return Container(
      padding: const EdgeInsets.all(20),
      decoration: const BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      child: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                const Text(
                  'Bộ lọc tìm việc',
                  style: TextStyle(
                    fontSize: 18,
                    fontWeight: FontWeight.w800,
                    color: AppColors.textPrimary,
                  ),
                ),
                IconButton(
                  icon: const Icon(Icons.close),
                  onPressed: () => Navigator.pop(context),
                ),
              ],
            ),
            const Divider(),
            const SizedBox(height: 12),
            if (categories.isNotEmpty) ...[
              const Text(
                'Ngành nghề',
                style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
              ),
              const SizedBox(height: 8),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: [
                  ChoiceChip(
                    label: const Text('Tất cả'),
                    selected: _selectedCategoryId == null,
                    onSelected: (_) => setState(() => _selectedCategoryId = null),
                  ),
                  ...categories.map(
                    (cat) => ChoiceChip(
                      label: Text(cat.name),
                      selected: _selectedCategoryId == cat.categoryId,
                      onSelected: (_) =>
                          setState(() => _selectedCategoryId = cat.categoryId),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 16),
            ],
            SwitchListTile(
              title: const Text(
                'Chỉ việc tuyển gấp (Urgent)',
                style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5),
              ),
              subtitle: const Text(
                'Ưu tiên các ca làm cần nhân sự ngay',
                style: TextStyle(fontSize: 12, color: AppColors.textSecondary),
              ),
              value: _urgentOnly,
              activeThumbColor: AppColors.urgent,
              contentPadding: EdgeInsets.zero,
              onChanged: (val) => setState(() => _urgentOnly = val),
            ),
            const SizedBox(height: 10),
            Text(
              'Mức lương tối thiểu: ${_minSalary != null && _minSalary! > 0 ? CurrencyFormatter.formatPerHour(_minSalary) : 'Tất cả'}',
              style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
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
                });
              },
            ),
            const SizedBox(height: 8),
            Text(
              'Bán kính tìm kiếm: ${(_radiusKm ?? 10).round()} km',
              style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
            ),
            Slider(
              value: (_radiusKm ?? 10).clamp(1, 30),
              min: 1,
              max: 30,
              divisions: 29,
              activeColor: AppColors.primary,
              label: '${(_radiusKm ?? 10).round()} km',
              onChanged: (val) => setState(() => _radiusKm = val),
            ),
            const SizedBox(height: 16),
            Row(
              children: [
                Expanded(
                  child: OutlinedButton(
                    onPressed: () {
                      context.read<JobProvider>().resetFilters();
                      Navigator.pop(context);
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
                            urgentOnly: _urgentOnly,
                            radiusKm: _radiusKm,
                          );
                      Navigator.pop(context);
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
