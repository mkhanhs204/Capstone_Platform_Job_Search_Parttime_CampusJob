import 'package:flutter/material.dart';
import '../../models/job_discovery_models.dart';

const Color kMapOrange = Color(0xFFFF6300);
const Color kMapOrangeDark = Color(0xFFEA580C);

/// Ô tròn cam đếm tổng số việc làm ở mức zoom tổng quan / trung bình (zoom < 14).
class OrangeClusterMarker extends StatelessWidget {
  final int count;
  final VoidCallback onTap;

  const OrangeClusterMarker({
    super.key,
    required this.count,
    required this.onTap,
  });

  static double diameterForCount(int count) {
    final len = count.toString().length;
    if (len >= 3) return 44;
    if (len == 2) return 38;
    return 34;
  }

  @override
  Widget build(BuildContext context) {
    final size = diameterForCount(count);
    final label = count.toString();
    return GestureDetector(
      behavior: HitTestBehavior.opaque,
      onTap: onTap,
      child: Center(
        child: Container(
          width: size,
          height: size,
          decoration: BoxDecoration(
            color: kMapOrange,
            shape: BoxShape.circle,
            border: Border.all(
              color: Colors.white.withValues(alpha: 0.94),
              width: 1.8,
            ),
            boxShadow: [
              BoxShadow(
                color: const Color(0xFF0F172A).withValues(alpha: 0.24),
                blurRadius: 6,
                offset: const Offset(0, 2),
              ),
            ],
          ),
          alignment: Alignment.center,
          child: Text(
            label,
            maxLines: 1,
            style: TextStyle(
              color: Colors.white,
              fontSize: label.length >= 3 ? 12 : 13,
              fontWeight: FontWeight.w800,
              height: 1.0,
            ),
          ),
        ),
      ),
    );
  }
}

/// Thẻ tag việc làm dạng speech-bubble trắng kèm chấm cam neo cố định tại đúng tâm [lat, lng].
/// Được đặt trong `Marker(alignment: Alignment.center)` kích thước cố định để tâm `(0, 0)`
/// của chấm cam luôn khóa cứng vào đúng vị trí tòa nhà/con đường khi pinch-zoom và kéo.
class PinnedJobTagMarker extends StatelessWidget {
  static const double markerWidth = 172;
  static const double markerHeight = 114;

  final MapLocationPinDto pin;
  final bool isSelected;
  final bool passthrough;
  final Color? statusDotColor;
  final VoidCallback onTap;

  const PinnedJobTagMarker({
    super.key,
    required this.pin,
    required this.isSelected,
    this.passthrough = false,
    this.statusDotColor,
    required this.onTap,
  });

  @override
  Widget build(BuildContext context) {
    final bgColor = isSelected ? kMapOrange : Colors.white;
    final borderColor =
        isSelected ? kMapOrangeDark : const Color(0xFF0F172A).withValues(alpha: 0.14);
    final titleColor = isSelected
        ? Colors.white.withValues(alpha: 0.94)
        : const Color(0xFF475569);
    final salaryColor = isSelected ? Colors.white : const Color(0xFF0F172A);

    final effectiveDotColor = statusDotColor ??
        (pin.hasUrgent
            ? (isSelected ? const Color(0xFFFEF08A) : const Color(0xFFEF4444))
            : null);

    // Tâm của Marker (y = markerHeight / 2 = 57) là đúng tọa độ [lat, lng].
    // Chấm cam neo đặt đúng tại y = 57; thẻ trắng + mũi tên nằm trọn phía trên (bottom = markerHeight / 2 + 6).
    final content = Stack(
      clipBehavior: Clip.none,
      alignment: Alignment.center,
      children: [
        // 1. Chấm cam định vị chính xác tại tọa độ [lat, lng]
        Positioned(
          top: (markerHeight / 2) - 5,
          child: GestureDetector(
            onTap: passthrough ? null : onTap,
            child: Container(
              width: 10,
              height: 10,
              decoration: BoxDecoration(
                color: isSelected ? kMapOrangeDark : kMapOrange,
                shape: BoxShape.circle,
                border: Border.all(color: Colors.white, width: 2),
                boxShadow: [
                  if (isSelected)
                    BoxShadow(
                      color: kMapOrange.withValues(alpha: 0.36),
                      blurRadius: 0,
                      spreadRadius: 3.5,
                    ),
                  BoxShadow(
                    color: const Color(0xFF0F172A).withValues(alpha: 0.34),
                    blurRadius: 4,
                    offset: const Offset(0, 1),
                  ),
                ],
              ),
            ),
          ),
        ),

        // 2. Thẻ tag trắng + mũi tên trỏ thẳng xuống chấm cam
        Positioned(
          bottom: (markerHeight / 2) + 7,
          child: GestureDetector(
            behavior: HitTestBehavior.opaque,
            onTap: passthrough ? null : onTap,
            child: Stack(
              clipBehavior: Clip.none,
              children: [
                Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Container(
                      constraints: const BoxConstraints(
                        minWidth: 78,
                        maxWidth: 152,
                      ),
                      padding: const EdgeInsets.symmetric(
                        horizontal: 9,
                        vertical: 5,
                      ),
                      decoration: BoxDecoration(
                        color: bgColor,
                        borderRadius: BorderRadius.circular(10),
                        border: Border.all(color: borderColor, width: 1),
                        boxShadow: [
                          BoxShadow(
                            color: isSelected
                                ? kMapOrange.withValues(alpha: 0.4)
                                : const Color(0xFF0F172A)
                                    .withValues(alpha: 0.17),
                            blurRadius: isSelected ? 12 : 8,
                            offset: const Offset(0, 2),
                          ),
                        ],
                      ),
                      child: Column(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          Row(
                            mainAxisSize: MainAxisSize.min,
                            mainAxisAlignment: MainAxisAlignment.center,
                            children: [
                              if (effectiveDotColor != null) ...[
                                Container(
                                  width: 6,
                                  height: 6,
                                  decoration: BoxDecoration(
                                    color: effectiveDotColor,
                                    shape: BoxShape.circle,
                                  ),
                                ),
                                const SizedBox(width: 4),
                              ],
                              Flexible(
                                child: Text(
                                  pin.tagTitle,
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  textAlign: TextAlign.center,
                                  style: TextStyle(
                                    fontSize: 10.5,
                                    fontWeight: FontWeight.w500,
                                    color: titleColor,
                                    height: 1.2,
                                  ),
                                ),
                              ),
                            ],
                          ),
                          const SizedBox(height: 1.5),
                          Text(
                            pin.primarySalaryDisplay.isNotEmpty
                                ? pin.primarySalaryDisplay
                                : 'Thỏa thuận',
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            textAlign: TextAlign.center,
                            style: TextStyle(
                              fontSize: 11,
                              fontWeight: FontWeight.w800,
                              color: salaryColor,
                              height: 1.2,
                            ),
                          ),
                        ],
                      ),
                    ),
                    // Mũi tên trỏ xuống khớp màu thẻ
                    Transform.translate(
                      offset: const Offset(0, -1),
                      child: CustomPaint(
                        size: const Size(11, 6),
                        painter: _TagPointerPainter(
                          fillColor: bgColor,
                          borderColor: borderColor,
                        ),
                      ),
                    ),
                  ],
                ),

                // Huy hiệu cam số lượng việc khi cùng tọa độ có nhiều việc
                if (pin.jobCount > 1)
                  Positioned(
                    top: -7,
                    right: -7,
                    child: Container(
                      constraints: const BoxConstraints(
                        minWidth: 18,
                        minHeight: 18,
                      ),
                      padding: const EdgeInsets.symmetric(horizontal: 4.5),
                      decoration: BoxDecoration(
                        color: isSelected ? const Color(0xFF0F172A) : kMapOrange,
                        borderRadius: BorderRadius.circular(999),
                        border: Border.all(color: Colors.white, width: 1.5),
                        boxShadow: [
                          BoxShadow(
                            color: Colors.black.withValues(alpha: 0.22),
                            blurRadius: 3,
                            offset: const Offset(0, 1),
                          ),
                        ],
                      ),
                      alignment: Alignment.center,
                      child: Text(
                        '${pin.jobCount}',
                        style: const TextStyle(
                          color: Colors.white,
                          fontSize: 9.5,
                          fontWeight: FontWeight.w800,
                          height: 1.0,
                        ),
                      ),
                    ),
                  ),
              ],
            ),
          ),
        ),
      ],
    );

    if (passthrough) {
      return IgnorePointer(child: Opacity(opacity: 0.55, child: content));
    }
    return content;
  }
}

class _TagPointerPainter extends CustomPainter {
  final Color fillColor;
  final Color borderColor;

  const _TagPointerPainter({
    required this.fillColor,
    required this.borderColor,
  });

  @override
  void paint(Canvas canvas, Size size) {
    final path = Path()
      ..moveTo(0, 0)
      ..lineTo(size.width / 2, size.height)
      ..lineTo(size.width, 0)
      ..close();

    final fillPaint = Paint()
      ..color = fillColor
      ..style = PaintingStyle.fill;
    canvas.drawPath(path, fillPaint);

    final borderPath = Path()
      ..moveTo(0, 0)
      ..lineTo(size.width / 2, size.height)
      ..lineTo(size.width, 0);
    final strokePaint = Paint()
      ..color = borderColor
      ..style = PaintingStyle.stroke
      ..strokeWidth = 1.0;
    canvas.drawPath(borderPath, strokePaint);
  }

  @override
  bool shouldRepaint(covariant _TagPointerPainter oldDelegate) {
    return oldDelegate.fillColor != fillColor ||
        oldDelegate.borderColor != borderColor;
  }
}
