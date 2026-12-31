import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../core/constants/app_colors.dart';
import '../providers/auth_provider.dart';
import '../providers/shift_pair_provider.dart';

/// Dải nhắc ở trang việc của ca 2: đang ghép với ca nào, hoặc ghép chưa được.
class PendingPairBanner extends StatelessWidget {
  const PendingPairBanner({
    super.key,
    required this.jobId,
    this.selectedShiftRef,
  });

  final int jobId;

  /// Ca đang chọn trong hộp ứng tuyển; chỉ ghép khi đúng ca đã gợi ý.
  final String? selectedShiftRef;

  @override
  Widget build(BuildContext context) {
    final pairs = context.watch<ShiftPairProvider?>();
    final userId = context.watch<AuthProvider?>()?.currentUser?.id;
    if (pairs == null || userId == null) return const SizedBox.shrink();
    final pair = pairs.pendingFor(userId);
    final pending = pair != null && pair.secondJobId == jobId ? pair : null;
    if (pending == null && pairs.linkedJobId != jobId) {
      return const SizedBox.shrink();
    }

    final List<Widget> children;
    if (pending == null) {
      children = const [
        Text('Đã ghép hai ca. Lời nhắc và thông báo sẽ tính cả cặp.'),
      ];
    } else if (pending.secondaryApplicationId != null) {
      children = [
        const Text('Đã ứng tuyển, nhưng chưa ghép được hai ca. Thử lại.'),
        if (pairs.linkError != null)
          Text(pairs.linkError!,
              style: const TextStyle(color: Color(0xFFB91C1C))),
        Wrap(
          children: [
            TextButton(
              key: const Key('pair-retry'),
              onPressed: pairs.linking ? null : () => pairs.link(pending),
              child: const Text('Thử ghép lại'),
            ),
            TextButton(
              onPressed: pairs.clear,
              child: const Text('Không ghép'),
            ),
          ],
        ),
      ];
    } else {
      final mismatch = selectedShiftRef != null &&
          selectedShiftRef != pending.secondShiftRef;
      children = [
        Text(mismatch
            ? 'Ca đang chọn không phải ca đã gợi ý nên sẽ không được ghép.'
            : "Ca 2, ghép với '${pending.primaryTitle}'"),
        TextButton(
          key: const Key('pair-drop'),
          onPressed: pairs.clear,
          child: const Text('Không ghép'),
        ),
      ];
    }

    return Container(
      key: const Key('pending-pair-banner'),
      width: double.infinity,
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
      decoration: BoxDecoration(
        color: AppColors.sky,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: AppColors.primary.withValues(alpha: 0.3)),
      ),
      child: DefaultTextStyle.merge(
        style: const TextStyle(
          fontSize: 12.5,
          fontWeight: FontWeight.w600,
          color: AppColors.navy,
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: children,
        ),
      ),
    );
  }
}
