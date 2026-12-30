import 'package:flutter/material.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/shift_pair_models.dart';
import 'offer_notice.dart';

const Set<String> _situations = {
  'SECOND_OFFER_FIRST_PENDING',
  'FIRST_OFFER_SECOND_PENDING',
  'BOTH_OFFERED',
  'FIRST_ENDED',
  'SECOND_ENDED',
};
const Set<String> _ended = {
  'REJECTED',
  'OFFER_EXPIRED',
  'WITHDRAWN',
  'DECLINED',
  'CANCELLED_CONFLICT',
};
const TextStyle _strong =
    TextStyle(fontWeight: FontWeight.w800, color: Color(0xFF0F172A));
const TextStyle _semi = TextStyle(fontWeight: FontWeight.w600);

/// Khối đầu lời mời: ca kia đang ra sao và ứng viên có những lựa chọn nào.
class PairOfferNotice extends StatelessWidget {
  const PairOfferNotice({
    super.key,
    required this.pairContext,
    required this.status,
    required this.canConfirm,
    required this.canDecline,
    required this.busy,
    required this.onConfirm,
    required this.onDecline,
    required this.onClose,
    required this.onFindAnotherSecondShift,
    required this.onReplan,
    required this.onSetReminder,
  });

  final OfferPairContextDto pairContext;

  /// Trạng thái của đơn đang mở.
  final String status;
  final bool canConfirm;
  final bool canDecline;
  final bool busy;
  final VoidCallback onConfirm;
  final VoidCallback onDecline;
  final VoidCallback onClose;
  final VoidCallback onFindAnotherSecondShift;

  /// Ca 1 không thành: tính lại đường cho ca đang giữ.
  final VoidCallback onReplan;
  final Future<void> Function(bool enabled) onSetReminder;

  @override
  Widget build(BuildContext context) {
    final items = pairContext.pairs
        .where((item) =>
            _situations.contains(item.situation) || item.travelFits == false)
        .toList();
    if (items.isEmpty || (status != 'OFFERED' && status != 'CONFIRMED')) {
      return const SizedBox.shrink();
    }
    return Column(
      key: const Key('pair-offer-notice'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        for (final item in items)
          _PairItem(
              key: ValueKey('pair-${item.pairId}'), item: item, notice: this),
      ],
    );
  }
}

class _PairItem extends StatefulWidget {
  const _PairItem({super.key, required this.item, required this.notice});

  final OfferPairItemDto item;
  final PairOfferNotice notice;

  @override
  State<_PairItem> createState() => _PairItemState();
}

class _PairItemState extends State<_PairItem> {
  late bool _remind = widget.item.reminderEnabled;
  bool _saving = false;
  String? _error;

  int? get _minutesLeft {
    final deadline = DateFormatter.tryParseUtc(
        widget.notice.pairContext.effectiveDeadlineUtc);
    return deadline == null
        ? null
        : (deadline.difference(DateTime.now()).inSeconds / 60).ceil();
  }

  Future<void> _waitMore() async {
    final left = _minutesLeft;
    if (left == null || left < 15) {
      widget.notice.onClose();
      return;
    }
    setState(() {
      _saving = true;
      _error = null;
    });
    try {
      await widget.notice.onSetReminder(_remind);
      if (!mounted) return;
      setState(() => _saving = false);
      widget.notice.onClose();
    } catch (_) {
      if (mounted) {
        setState(() {
          _saving = false;
          _error = 'Chưa lưu được lời nhắc. Vui lòng thử lại.';
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final item = widget.item;
    final notice = widget.notice;
    final second = !item.isPrimary;
    final name = "'${item.otherJobTitle}'";
    final deadline = notice.pairContext.effectiveDeadlineUtc;

    return Container(
      margin: const EdgeInsets.only(bottom: 10),
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: const Color(0xFFFFFBEB),
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: const Color(0xFFFCD34D)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (item.situation == 'SECOND_OFFER_FIRST_PENDING' &&
              second &&
              notice.status == 'OFFERED')
            ..._waiting(item, name, deadline),
          if (item.situation == 'FIRST_OFFER_SECOND_PENDING' && !second)
            Text('Nhận ca này không ảnh hưởng đến đơn ca 2 $name.'),
          if (item.situation == 'BOTH_OFFERED') ...[
            Text(
              'Bạn đang có lời mời cho cả hai ca ($name là ca ${second ? 1 : 2}).',
              style: _strong,
            ),
            Text(
                'Ca 1: hạn trả lời ${offerTime(second ? item.otherDeadlineUtc : deadline)}'),
            Text(
                'Ca 2: hạn trả lời ${offerTime(second ? deadline : item.otherDeadlineUtc)}'),
            if (second) const Text('Nếu ca 1 bị từ chối, bạn vẫn phải đi làm ca 2.'),
          ],
          if (item.situation == 'FIRST_ENDED' && second) ...[
            Text(
              notice.status == 'CONFIRMED'
                  ? 'Ca 1 không thành. Ca 2 vẫn còn hiệu lực, bạn vẫn cần đi làm.'
                  : 'Ca 1 $name không thành. Bạn muốn giữ hay bỏ ca 2?',
              style: _semi,
            ),
            TextButton(
              key: const Key('pair-replan'),
              onPressed: notice.onReplan,
              child: const Text('Tính lại hành trình'),
            ),
          ],
          if (item.situation == 'SECOND_ENDED' && !second) ...[
            const Text('Ca 2 không thành. Ca 1 không thay đổi.', style: _semi),
            TextButton(
              key: const Key('pair-find-another'),
              onPressed: notice.onFindAnotherSecondShift,
              child: const Text('Tìm ca 2 khác'),
            ),
          ],
          if (item.travelFits == false && !_ended.contains(item.otherStatus))
            Text(
              'Thời gian giữa hai ca có thể không đủ để di chuyển.',
              style: _semi.copyWith(color: const Color(0xFF92400E)),
            ),
        ],
      ),
    );
  }

  List<Widget> _waiting(OfferPairItemDto item, String name, String? deadline) {
    final notice = widget.notice;
    final left = _minutesLeft;
    final leave = DateFormatter.tryParseUtc(item.leaveAtUtc);
    final end = DateFormatter.tryParseUtc(deadline);
    final byLeaveTime =
        end != null && leave != null && leave.isAtSameMomentAs(end);

    return [
      Text('Ca 1 $name chưa có kết quả.', style: _strong),
      if (byLeaveTime && left != null && left <= 0)
        Text(
            'Đã qua giờ cần xuất phát (${offerTime(deadline)}). Lời mời vẫn còn hạn, hãy chắc là bạn còn kịp giờ trước khi nhận.')
      else
        Text(
            'Bạn cần trả lời ca 2 trước ${offerTime(deadline)}${byLeaveTime ? ' để kịp xuất phát.' : '.'}'),
      const SizedBox(height: 8),
      OutlinedButton(
        key: const Key('pair-wait'),
        onPressed: _saving || notice.busy ? null : _waitMore,
        child: const Text('Chờ thêm'),
      ),
      if (left != null && left >= 15)
        CheckboxListTile(
          key: const Key('pair-remind'),
          contentPadding: EdgeInsets.zero,
          controlAffinity: ListTileControlAffinity.leading,
          dense: true,
          value: _remind,
          onChanged: (value) => setState(() => _remind = value == true),
          title: const Text('Nhắc tôi trước 15 phút'),
        )
      else if (left != null && left > 0)
        Text('Còn $left phút để trả lời'),
      if (notice.canDecline)
        OutlinedButton(
          key: const Key('pair-decline'),
          onPressed: notice.busy ? null : notice.onDecline,
          style: OutlinedButton.styleFrom(
              foregroundColor: const Color(0xFFB91C1C)),
          child: const Text('Từ chối ca 2'),
        ),
      if (notice.canConfirm) ...[
        ElevatedButton(
          key: const Key('pair-confirm'),
          onPressed: notice.busy ? null : notice.onConfirm,
          child: const Text('Vẫn nhận ca 2'),
        ),
        const Text('Nếu ca 1 bị từ chối, bạn vẫn phải đi làm ca 2.'),
      ],
      if (_error != null)
        Text(_error!,
            style: _semi.copyWith(color: const Color(0xFFB91C1C))),
    ];
  }
}
