import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';
import '../../core/constants/app_colors.dart';
import '../../providers/job_map_discovery_provider.dart';

const String journeyGuideClosedKey = 'cjs_journey_guide_closed';

/// Chỉ nói "kịp giờ" khi mọi kết quả được đếm đều có dự báo kẹt xe (BR-JNY-08, 09).
String journeyButtonSummary(JobMapDiscoveryProvider provider) {
  final counts = provider.journeyVerdictCounts;
  const counted = {'ON_TIME_WITH_BUFFER', 'SHORT_BUFFER', 'AT_RISK_LATE'};
  final reachable = (provider.journeyResult?.results ?? const [])
      .where((item) => counted.contains(item.summaryVerdict));
  final forecast = reachable.isNotEmpty &&
      reachable.every((item) => item.outboundLeg?.basis == 'Forecast');
  final onTime = '${counts.onTime} ${forecast ? 'kịp giờ' : 'có thể kịp'}';
  return counts.shortBuffer > 0 ? '$onTime · ${counts.shortBuffer} sát' : onTime;
}

/// Lối vào chức năng trên bản đồ: lần đầu là thẻ 3 bước, đóng rồi thì chỉ còn nút lớn.
class JourneyGuide extends StatefulWidget {
  const JourneyGuide({super.key, required this.onStart, this.summary});

  final VoidCallback onStart;

  /// Số việc tới kịp khi đang có kết quả.
  final String? summary;

  @override
  State<JourneyGuide> createState() => _JourneyGuideState();
}

class _JourneyGuideState extends State<JourneyGuide> {
  /// Null khi chưa đọc xong, để thẻ không chớp lên rồi mất.
  bool? _closed;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    var closed = false;
    try {
      final preferences = await SharedPreferences.getInstance();
      closed = preferences.getBool(journeyGuideClosedKey) ?? false;
    } catch (_) {
      // Không đọc được thì cứ hiện hướng dẫn.
    }
    if (mounted) setState(() => _closed = closed);
  }

  Future<void> _close() async {
    setState(() => _closed = true);
    try {
      final preferences = await SharedPreferences.getInstance();
      await preferences.setBool(journeyGuideClosedKey, true);
    } catch (_) {
      // Chỉ mất việc ghi nhớ.
    }
  }

  @override
  Widget build(BuildContext context) {
    final closed = _closed;
    if (closed == null) return const SizedBox.shrink();
    if (closed) {
      return Align(
        alignment: Alignment.centerLeft,
        child: FilledButton.icon(
          key: const Key('journey-planner-toggle'),
          style: FilledButton.styleFrom(
            backgroundColor: AppColors.primary,
            elevation: 4,
            padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
          ),
          onPressed: widget.onStart,
          icon: const Icon(Icons.schedule_rounded, size: 18),
          label: Text(widget.summary ?? 'Đi có kịp không?',
              style: const TextStyle(fontWeight: FontWeight.w800)),
        ),
      );
    }
    return Material(
      key: const Key('journey-guide-card'),
      color: Colors.white,
      elevation: 6,
      borderRadius: BorderRadius.circular(18),
      child: Padding(
        padding: const EdgeInsets.fromLTRB(14, 8, 8, 14),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                const Expanded(
                  child: Text('Đi có kịp không?',
                      style:
                          TextStyle(fontSize: 15, fontWeight: FontWeight.w800)),
                ),
                IconButton(
                  key: const Key('journey-guide-close'),
                  tooltip: 'Đóng hướng dẫn',
                  onPressed: _close,
                  icon: const Icon(Icons.close_rounded, size: 18),
                ),
              ],
            ),
            for (final (number, text) in const [
              (1, 'Chọn nơi bạn đi từ đâu'),
              (2, 'Xem ca nào bạn tới kịp'),
              (3, 'Xem đường đi rồi ứng tuyển'),
            ])
              Padding(
                padding: const EdgeInsets.only(bottom: 4),
                child: Text('$number. $text',
                    style: const TextStyle(fontSize: 13)),
              ),
            const SizedBox(height: 6),
            FilledButton(
              key: const Key('journey-guide-start'),
              style:
                  FilledButton.styleFrom(backgroundColor: AppColors.primary),
              onPressed: () {
                _close();
                widget.onStart();
              },
              child: const Text('Bắt đầu'),
            ),
          ],
        ),
      ),
    );
  }
}
