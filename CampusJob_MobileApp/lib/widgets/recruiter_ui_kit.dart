import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';

/// Hệ thống màu & thành phần hiện đại, tối giản cho phân hệ Nhà tuyển dụng.
class RecruiterPalette {
  RecruiterPalette._();

  static const Color canvas = Color(0xFFF7F8FA);
  static const Color surface = Colors.white;
  static const Color surfaceSubtle = Color(0xFFF8FAFC);
  static const Color border = Color(0xFFE5E7EB);
  static const Color borderSubtle = Color(0xFFF1F5F9);

  static const Color ink = Color(0xFF0F172A);
  static const Color inkSecondary = Color(0xFF475569);
  static const Color inkMuted = Color(0xFF94A3B8);

  static const Color brand = Color(0xFF2563EB);
  static const Color brandDark = Color(0xFF1D4ED8);
  static const Color brandSoft = Color(0xFFEFF6FF);
  static const Color brandBorder = Color(0xFFBFDBFE);

  static const Color indigo = Color(0xFF4F46E5);
  static const Color indigoSoft = Color(0xFFEEF2FF);
  static const Color orange = Color(0xFFEA580C);
  static const Color orangeSoft = Color(0xFFFFF7ED);
  static const Color teal = Color(0xFF0D9488);

  static const Color success = Color(0xFF059669);
  static const Color successSoft = Color(0xFFECFDF5);
  static const Color warning = Color(0xFFD97706);
  static const Color warningSoft = Color(0xFFFFFBEB);
  static const Color danger = Color(0xFFDC2626);
  static const Color dangerSoft = Color(0xFFFEF2F2);
}

/// Thẻ nền trắng phẳng tối giản với viền mảnh trung tính 1px.
class RecruiterSurfaceCard extends StatelessWidget {
  final Widget child;
  final EdgeInsetsGeometry? padding;
  final EdgeInsetsGeometry? margin;
  final VoidCallback? onTap;
  final double radius;
  final Color? color;
  final Color? borderColor;

  const RecruiterSurfaceCard({
    super.key,
    required this.child,
    this.padding,
    this.margin,
    this.onTap,
    this.radius = 14,
    this.color,
    this.borderColor,
  });

  @override
  Widget build(BuildContext context) {
    final content = padding != null ? Padding(padding: padding!, child: child) : child;
    return Container(
      margin: margin,
      decoration: BoxDecoration(
        color: color ?? RecruiterPalette.surface,
        borderRadius: BorderRadius.circular(radius),
        border: Border.all(color: borderColor ?? RecruiterPalette.border),
      ),
      child: onTap != null
          ? Material(
              color: Colors.transparent,
              borderRadius: BorderRadius.circular(radius),
              child: InkWell(
                borderRadius: BorderRadius.circular(radius),
                onTap: onTap,
                child: content,
              ),
            )
          : ClipRRect(
              borderRadius: BorderRadius.circular(radius),
              child: content,
            ),
    );
  }
}

/// Nhãn trạng thái tối giản với chấm tròn 6px (không lạm dụng badge màu gắt).
class RecruiterStatusDotChip extends StatelessWidget {
  final String label;
  final Color dotColor;
  final Color? textColor;
  final Color? backgroundColor;
  final VoidCallback? onTap;

  final Color? borderColor;

  const RecruiterStatusDotChip({
    super.key,
    required this.label,
    required this.dotColor,
    this.textColor,
    this.backgroundColor,
    this.borderColor,
    this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    final pill = Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
      decoration: BoxDecoration(
        color: backgroundColor ?? dotColor.withValues(alpha: 0.08),
        borderRadius: BorderRadius.circular(999),
        border: Border.all(
          color: borderColor ?? dotColor.withValues(alpha: 0.28),
        ),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Container(
            width: 6,
            height: 6,
            decoration: BoxDecoration(
              color: dotColor,
              shape: BoxShape.circle,
            ),
          ),
          const SizedBox(width: 6),
          Text(
            label,
            style: TextStyle(
              fontSize: 12,
              fontWeight: FontWeight.w600,
              color: textColor ?? dotColor,
              height: 1.1,
            ),
          ),
        ],
      ),
    );

    if (onTap == null) return pill;
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(999),
      child: pill,
    );
  }
}

/// Thanh thông báo trạng thái xác minh hiện đại với vạch nhấn mảnh bên trái.
class RecruiterVerificationStrip extends StatelessWidget {
  final Color accentColor;
  final IconData icon;
  final String title;
  final String subtitle;
  final String ctaLabel;
  final VoidCallback onAction;

  const RecruiterVerificationStrip({
    super.key,
    required this.accentColor,
    required this.icon,
    required this.title,
    required this.subtitle,
    required this.ctaLabel,
    required this.onAction,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      decoration: BoxDecoration(
        color: Color.lerp(Colors.white, accentColor, 0.045),
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: accentColor.withValues(alpha: 0.24)),
      ),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(13),
        child: LayoutBuilder(
          builder: (context, constraints) {
            final isNarrow = constraints.maxWidth < 400;
            final actionButton = FilledButton(
              onPressed: onAction,
              style: FilledButton.styleFrom(
                foregroundColor: accentColor,
                backgroundColor: accentColor.withValues(alpha: 0.12),
                elevation: 0,
                padding: const EdgeInsets.symmetric(
                  horizontal: 13,
                  vertical: 8,
                ),
                minimumSize: const Size(0, 34),
                shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(9),
                ),
              ),
              child: Text(
                ctaLabel,
                style: const TextStyle(
                  fontSize: 12.5,
                  fontWeight: FontWeight.w700,
                ),
              ),
            );

            return IntrinsicHeight(
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Container(width: 3.5, color: accentColor),
                  Expanded(
                    child: Padding(
                      padding: const EdgeInsets.fromLTRB(13, 12, 12, 12),
                      child: isNarrow
                          ? Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Row(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Padding(
                                      padding: const EdgeInsets.only(top: 1),
                                      child: Icon(icon,
                                          size: 19, color: accentColor),
                                    ),
                                    const SizedBox(width: 10),
                                    Expanded(
                                      child: Column(
                                        crossAxisAlignment:
                                            CrossAxisAlignment.start,
                                        children: [
                                          Text(
                                            title,
                                            style: const TextStyle(
                                              fontSize: 13.5,
                                              fontWeight: FontWeight.w600,
                                              color: RecruiterPalette.ink,
                                              height: 1.25,
                                            ),
                                          ),
                                          const SizedBox(height: 3),
                                          Text(
                                            subtitle,
                                            maxLines: 3,
                                            overflow: TextOverflow.ellipsis,
                                            style: const TextStyle(
                                              fontSize: 12,
                                              color:
                                                  RecruiterPalette.inkSecondary,
                                              height: 1.35,
                                            ),
                                          ),
                                        ],
                                      ),
                                    ),
                                  ],
                                ),
                                const SizedBox(height: 10),
                                Padding(
                                  padding: const EdgeInsets.only(left: 29),
                                  child: actionButton,
                                ),
                              ],
                            )
                          : Row(
                              children: [
                                Icon(icon, size: 20, color: accentColor),
                                const SizedBox(width: 11),
                                Expanded(
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    mainAxisAlignment: MainAxisAlignment.center,
                                    children: [
                                      Text(
                                        title,
                                        style: const TextStyle(
                                          fontSize: 13.5,
                                          fontWeight: FontWeight.w600,
                                          color: RecruiterPalette.ink,
                                          height: 1.25,
                                        ),
                                      ),
                                      const SizedBox(height: 2),
                                      Text(
                                        subtitle,
                                        maxLines: 2,
                                        overflow: TextOverflow.ellipsis,
                                        style: const TextStyle(
                                          fontSize: 12,
                                          color: RecruiterPalette.inkSecondary,
                                          height: 1.35,
                                        ),
                                      ),
                                    ],
                                  ),
                                ),
                                const SizedBox(width: 10),
                                actionButton,
                              ],
                            ),
                    ),
                  ),
                ],
              ),
            );
          },
        ),
      ),
    );
  }
}

/// Tiêu đề mục tối giản kèm liên kết phụ tùy chọn.
class RecruiterSectionHeader extends StatelessWidget {
  final String title;
  final String? actionLabel;
  final VoidCallback? onAction;

  const RecruiterSectionHeader({
    super.key,
    required this.title,
    this.actionLabel,
    this.onAction,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(
          child: Text(
            title,
            style: const TextStyle(
              fontSize: 15.5,
              fontWeight: FontWeight.w700,
              color: RecruiterPalette.ink,
              letterSpacing: -0.2,
            ),
          ),
        ),
        if (actionLabel != null && onAction != null)
          InkWell(
            onTap: onAction,
            borderRadius: BorderRadius.circular(8),
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 4),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Text(
                    actionLabel!,
                    style: const TextStyle(
                      fontSize: 13,
                      fontWeight: FontWeight.w600,
                      color: RecruiterPalette.brand,
                    ),
                  ),
                  const SizedBox(width: 2),
                  const Icon(
                    CupertinoIcons.chevron_right,
                    size: 13,
                    color: RecruiterPalette.brand,
                  ),
                ],
              ),
            ),
          ),
      ],
    );
  }
}

/// Nút chọn lọc trạng thái gọn gàng dạng PopupMenu dùng chung trên thanh search.
class RecruiterFilterMenuButton extends StatelessWidget {
  final Key? menuKey;
  final String selectedKey;
  final List<({String key, String label})> options;
  final ValueChanged<String> onChanged;
  final String defaultKey;
  final String tooltip;

  const RecruiterFilterMenuButton({
    super.key,
    this.menuKey,
    required this.selectedKey,
    required this.options,
    required this.onChanged,
    this.defaultKey = 'ALL',
    this.tooltip = 'Lọc trạng thái',
  });

  String get _selectedLabel {
    for (final opt in options) {
      if (opt.key == selectedKey) return opt.label;
    }
    return options.isNotEmpty ? options.first.label : '';
  }

  @override
  Widget build(BuildContext context) {
    final isActive = selectedKey != defaultKey;
    return PopupMenuButton<String>(
      key: menuKey,
      initialValue: selectedKey,
      tooltip: tooltip,
      position: PopupMenuPosition.under,
      offset: const Offset(0, 6),
      color: Colors.white,
      surfaceTintColor: Colors.transparent,
      elevation: 8,
      shadowColor: RecruiterPalette.ink.withValues(alpha: 0.12),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: const BorderSide(color: RecruiterPalette.border),
      ),
      onSelected: (next) {
        if (next != selectedKey) onChanged(next);
      },
      itemBuilder: (_) => options.map((opt) {
        final selected = opt.key == selectedKey;
        return PopupMenuItem<String>(
          value: opt.key,
          height: 40,
          padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
          child: Container(
            width: 164,
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
            decoration: BoxDecoration(
              color: selected ? RecruiterPalette.brandSoft : Colors.transparent,
              borderRadius: BorderRadius.circular(8),
            ),
            child: Row(
              children: [
                Expanded(
                  child: Text(
                    opt.label,
                    style: TextStyle(
                      fontSize: 13,
                      fontWeight: selected ? FontWeight.w600 : FontWeight.w500,
                      color: selected
                          ? RecruiterPalette.brandDark
                          : RecruiterPalette.ink,
                    ),
                  ),
                ),
                if (selected)
                  const Icon(
                    CupertinoIcons.checkmark_alt,
                    size: 16,
                    color: RecruiterPalette.brand,
                  ),
              ],
            ),
          ),
        );
      }).toList(),
      child: Container(
        height: 42,
        padding: const EdgeInsets.symmetric(horizontal: 10),
        decoration: BoxDecoration(
          color: isActive ? RecruiterPalette.brandSoft : Colors.white,
          borderRadius: BorderRadius.circular(11),
          border: Border.all(
            color: isActive
                ? RecruiterPalette.brandBorder
                : RecruiterPalette.border,
          ),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(
              CupertinoIcons.slider_horizontal_3,
              size: 15,
              color: isActive
                  ? RecruiterPalette.brand
                  : RecruiterPalette.inkSecondary,
            ),
            const SizedBox(width: 5),
            ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 82),
              child: Text(
                _selectedLabel,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
                style: TextStyle(
                  fontSize: 12.5,
                  fontWeight: FontWeight.w600,
                  color: isActive
                      ? RecruiterPalette.brandDark
                      : RecruiterPalette.ink,
                ),
              ),
            ),
            const SizedBox(width: 2),
            Icon(
              CupertinoIcons.chevron_down,
              size: 13,
              color: isActive
                  ? RecruiterPalette.brand
                  : RecruiterPalette.inkMuted,
            ),
          ],
        ),
      ),
    );
  }
}

/// Nút sắp xếp gọn dạng icon 42x42 mở PopupMenu lựa chọn sắp xếp.
class RecruiterSortIconButton extends StatelessWidget {
  final String selectedKey;
  final List<({String key, String label})> options;
  final ValueChanged<String> onChanged;
  final String defaultKey;

  const RecruiterSortIconButton({
    super.key,
    required this.selectedKey,
    required this.options,
    required this.onChanged,
    this.defaultKey = 'NEWEST',
  });

  @override
  Widget build(BuildContext context) {
    final isActive = selectedKey != defaultKey;
    return PopupMenuButton<String>(
      initialValue: selectedKey,
      tooltip: 'Sắp xếp',
      position: PopupMenuPosition.under,
      offset: const Offset(0, 6),
      color: Colors.white,
      surfaceTintColor: Colors.transparent,
      elevation: 8,
      shadowColor: RecruiterPalette.ink.withValues(alpha: 0.12),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: const BorderSide(color: RecruiterPalette.border),
      ),
      onSelected: (next) {
        if (next != selectedKey) onChanged(next);
      },
      itemBuilder: (_) => options.map((opt) {
        final selected = opt.key == selectedKey;
        return PopupMenuItem<String>(
          value: opt.key,
          height: 40,
          padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
          child: Container(
            width: 170,
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
            decoration: BoxDecoration(
              color: selected ? RecruiterPalette.brandSoft : Colors.transparent,
              borderRadius: BorderRadius.circular(8),
            ),
            child: Row(
              children: [
                Expanded(
                  child: Text(
                    opt.label,
                    style: TextStyle(
                      fontSize: 13,
                      fontWeight: selected ? FontWeight.w600 : FontWeight.w500,
                      color: selected
                          ? RecruiterPalette.brandDark
                          : RecruiterPalette.ink,
                    ),
                  ),
                ),
                if (selected)
                  const Icon(
                    CupertinoIcons.checkmark_alt,
                    size: 16,
                    color: RecruiterPalette.brand,
                  ),
              ],
            ),
          ),
        );
      }).toList(),
      child: Container(
        width: 42,
        height: 42,
        decoration: BoxDecoration(
          color: isActive ? RecruiterPalette.brandSoft : Colors.white,
          borderRadius: BorderRadius.circular(11),
          border: Border.all(
            color: isActive
                ? RecruiterPalette.brandBorder
                : RecruiterPalette.border,
          ),
        ),
        child: Icon(
          CupertinoIcons.arrow_up_arrow_down,
          size: 16,
          color: isActive
              ? RecruiterPalette.brand
              : RecruiterPalette.inkSecondary,
        ),
      ),
    );
  }
}

/// Nút lọc dạng pill tối giản (nền xanh thương hiệu khi chọn).
class RecruiterFilterPill extends StatelessWidget {
  final String label;
  final bool selected;
  final VoidCallback onTap;
  final IconData? icon;

  const RecruiterFilterPill({
    super.key,
    required this.label,
    required this.selected,
    required this.onTap,
    this.icon,
  });

  @override
  Widget build(BuildContext context) {
    return InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(9),
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 140),
        padding: const EdgeInsets.symmetric(horizontal: 11, vertical: 7),
        decoration: BoxDecoration(
          color: selected ? RecruiterPalette.brand : RecruiterPalette.surface,
          borderRadius: BorderRadius.circular(9),
          border: Border.all(
            color: selected ? RecruiterPalette.brand : RecruiterPalette.border,
          ),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (icon != null) ...[
              Icon(
                icon,
                size: 14,
                color: selected ? Colors.white : RecruiterPalette.inkSecondary,
              ),
              const SizedBox(width: 5),
            ],
            Text(
              label,
              style: TextStyle(
                fontSize: 12.5,
                fontWeight: selected ? FontWeight.w600 : FontWeight.w500,
                color: selected ? Colors.white : RecruiterPalette.inkSecondary,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
