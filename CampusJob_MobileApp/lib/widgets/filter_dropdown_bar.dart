import 'package:flutter/material.dart';
import '../core/constants/app_colors.dart';

/// Một lựa chọn trong thanh bộ lọc dạng dropdown.
class FilterDropdownOption {
  final String key;
  final String label;

  const FilterDropdownOption(this.key, this.label);
}

/// Thanh tiêu đề kèm Dropdown chọn bộ lọc gọn gàng, tái sử dụng cho nhiều màn danh sách.
class FilterDropdownBar extends StatelessWidget {
  final String leadingText;
  final String selectedKey;
  final List<FilterDropdownOption> options;
  final ValueChanged<String> onChanged;
  final Key? dropdownKey;
  final EdgeInsetsGeometry padding;

  const FilterDropdownBar({
    super.key,
    required this.leadingText,
    required this.selectedKey,
    required this.options,
    required this.onChanged,
    this.dropdownKey,
    this.padding = const EdgeInsets.fromLTRB(16, 4, 16, 8),
  });

  String get _selectedLabel {
    for (final opt in options) {
      if (opt.key == selectedKey) return opt.label;
    }
    return options.isNotEmpty ? options.first.label : '';
  }

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: padding,
      child: Row(
        children: [
          Expanded(
            child: Text(
              leadingText,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(
                fontSize: 14,
                fontWeight: FontWeight.w700,
                color: AppColors.textPrimary,
              ),
            ),
          ),
          const SizedBox(width: 12),
          PopupMenuButton<String>(
            key: dropdownKey,
            initialValue: selectedKey,
            tooltip: 'Chọn bộ lọc',
            position: PopupMenuPosition.under,
            offset: const Offset(0, 6),
            color: Colors.white,
            surfaceTintColor: Colors.transparent,
            elevation: 8,
            shadowColor: AppColors.navy.withValues(alpha: 0.14),
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(14),
              side: const BorderSide(color: AppColors.rule),
            ),
            onSelected: (next) {
              if (next != selectedKey) {
                onChanged(next);
              }
            },
            itemBuilder: (ctx) => options
                .map(
                  (opt) {
                    final isSelected = opt.key == selectedKey;
                    return PopupMenuItem<String>(
                      value: opt.key,
                      height: 42,
                      padding: const EdgeInsets.symmetric(
                        horizontal: 8,
                        vertical: 2,
                      ),
                      child: Container(
                        width: 170,
                        padding: const EdgeInsets.symmetric(
                          horizontal: 10,
                          vertical: 8,
                        ),
                        decoration: BoxDecoration(
                          color: isSelected
                              ? AppColors.sky
                              : Colors.transparent,
                          borderRadius: BorderRadius.circular(10),
                        ),
                        child: Row(
                          children: [
                            Expanded(
                              child: Text(
                                opt.label,
                                style: TextStyle(
                                  fontSize: 13.5,
                                  fontWeight: isSelected
                                      ? FontWeight.w700
                                      : FontWeight.w500,
                                  color: isSelected
                                      ? AppColors.primary
                                      : AppColors.textPrimary,
                                ),
                              ),
                            ),
                            if (isSelected)
                              const Icon(
                                Icons.check_rounded,
                                size: 17,
                                color: AppColors.primary,
                              ),
                          ],
                        ),
                      ),
                    );
                  },
                )
                .toList(),
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: AppColors.rule),
                boxShadow: [
                  BoxShadow(
                    color: AppColors.navy.withValues(alpha: 0.04),
                    blurRadius: 8,
                    offset: const Offset(0, 2),
                  ),
                ],
              ),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  const Icon(
                    Icons.tune_rounded,
                    size: 16,
                    color: AppColors.primary,
                  ),
                  const SizedBox(width: 6),
                  Text(
                    _selectedLabel,
                    style: const TextStyle(
                      fontSize: 13.5,
                      fontWeight: FontWeight.w600,
                      color: AppColors.textPrimary,
                    ),
                  ),
                  const SizedBox(width: 4),
                  const Icon(
                    Icons.keyboard_arrow_down_rounded,
                    size: 18,
                    color: AppColors.textSecondary,
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}
