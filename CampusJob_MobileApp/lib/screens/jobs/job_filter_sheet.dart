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

  @override
  void initState() {
    super.initState();
    final p = context.read<JobProvider>();
    _minSalary = p.filterMinSalary;
    _urgentOnly = p.filterUrgentOnly;
    _radiusKm = p.filterRadiusKm ?? 10.0;
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(20),
      decoration: const BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
      ),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          // Header
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              const Text(
                'Bộ lọc tìm kiếm',
                style: TextStyle(
                  fontSize: 18,
                  fontWeight: FontWeight.w700,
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
          const SizedBox(height: 10),

          // Lọc tuyển gấp
          SwitchListTile(
            title: const Text(
              'Chỉ việc tuyển gấp (Urgent)',
              style: TextStyle(fontWeight: FontWeight.w600, fontSize: 15),
            ),
            subtitle: const Text(
              'Các ca làm việc cần người ngay',
              style: TextStyle(fontSize: 12, color: AppColors.textSecondary),
            ),
            value: _urgentOnly,
            activeThumbColor: AppColors.urgent,
            contentPadding: EdgeInsets.zero,
            onChanged: (val) {
              setState(() {
                _urgentOnly = val;
              });
            },
          ),
          const SizedBox(height: 12),

          // Lọc mức lương tối thiểu
          Text(
            'Mức lương tối thiểu: ${_minSalary != null && _minSalary! > 0 ? CurrencyFormatter.formatPerHour(_minSalary) : 'Tất cả'}',
            style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14),
          ),
          Slider(
            value: (_minSalary ?? 0).toDouble(),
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
          const SizedBox(height: 12),

          // Lọc bán kính GPS "Gần tôi" (Mobile-Only)
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              const Text(
                'Bán kính quanh tôi (GPS):',
                style: TextStyle(fontWeight: FontWeight.w600, fontSize: 14),
              ),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
                decoration: BoxDecoration(
                  color: AppColors.primaryContainer,
                  borderRadius: BorderRadius.circular(6),
                ),
                child: Text(
                  '${_radiusKm?.round() ?? 10} km',
                  style: const TextStyle(
                    fontWeight: FontWeight.w700,
                    color: AppColors.primaryDark,
                    fontSize: 12,
                  ),
                ),
              ),
            ],
          ),
          Slider(
            value: _radiusKm ?? 10.0,
            min: 2,
            max: 30,
            divisions: 14,
            activeColor: AppColors.secondary,
            label: '${_radiusKm?.round() ?? 10} km',
            onChanged: (val) {
              setState(() {
                _radiusKm = val;
              });
            },
          ),
          const SizedBox(height: 20),

          // Nút hành động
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
                          minSalary: _minSalary,
                          urgentOnly: _urgentOnly,
                          radiusKm: _radiusKm,
                        );
                    Navigator.pop(context);
                  },
                  child: const Text('Áp dụng'),
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }
}
