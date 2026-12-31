import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/weekly_commitment.dart';
import '../../models/journey_models.dart';
import '../../models/journey_route_models.dart';
import '../../providers/auth_provider.dart';
import '../../providers/second_shift_controller.dart';
import '../../providers/shift_pair_provider.dart';
import 'second_shift_week_table.dart';
import '../../screens/schedule/preferences_screen.dart';

const TextStyle _strong =
    TextStyle(fontWeight: FontWeight.w800, color: Color(0xFF0F172A));
const TextStyle _semi = TextStyle(fontWeight: FontWeight.w600);
const TextStyle _warning =
    TextStyle(fontWeight: FontWeight.w600, color: Color(0xFFB45309));

const List<(int, String)> _restChoices = [
  (0, 'Không nghỉ'),
  (15, '15 phút'),
  (30, '30 phút'),
  (60, '1 giờ'),
];
const List<(String, String)> _placeChoices = [
  ('SCHOOL', 'Ở trường'),
  ('HOME', 'Ở nhà'),
  ('STAY', 'Không cần di chuyển'),
];

enum _ApplyState { idle, checking, needFirst, error }

String _summary(SecondShiftSuggestionDto item) {
  final perSession = item.endDate != null ? ' mỗi buổi' : '';
  final pay = item.addedPay;
  final travel = item.addedTravelMin;
  final later = item.laterHomeMin;
  return [
    '+${durationText(item.addedWorkMinutes)}$perSession',
    pay != null ? '+${_money(pay)}đ$perSession' : item.salaryLabel,
    if (travel != null)
      travel >= 0
          ? 'đi thêm ${durationText(travel)}'
          : 'đi bớt ${durationText(-travel)}',
    if (later != null && later > 0) 'về muộn hơn ${durationText(later)}',
  ].where((part) => part.isNotEmpty).join(' · ');
}

/// Nhóm hàng nghìn bằng dấu chấm, như `toLocaleString("vi-VN")`.
String _money(num value) => value.round().toString().replaceAllMapped(
    RegExp(r'(\d)(?=(\d{3})+$)'), (match) => '${match[1]}.');

/// "Tìm ca 2 cùng ngày", nằm cuối bảng đường đi.
class SecondShiftSection extends StatefulWidget {
  const SecondShiftSection({
    super.key,
    required this.controller,
    required this.onOpenJob,
  });

  final SecondShiftController controller;

  /// Mở trang việc để ứng tuyển.
  final ValueChanged<int> onOpenJob;

  @override
  State<SecondShiftSection> createState() => _SecondShiftSectionState();
}

class _SecondShiftSectionState extends State<SecondShiftSection> {
  String? _committing;
  String? _applyKey;
  _ApplyState _apply = _ApplyState.idle;

  SecondShiftController get controller => widget.controller;

  /// Cặp đang xem; kết quả kiểm tra đơn ca 1 chỉ đúng cho đúng cặp này.
  String? get _pairKey {
    final request = controller.routes.request;
    final choice = controller.chosen;
    return request == null || choice == null
        ? null
        : '${request.jobId}:${request.shiftRef}>${choice.jobId}:${choice.shiftRef}';
  }

  Future<void> _applySecond() async {
    final request = controller.routes.request;
    final choice = controller.chosen;
    final key = _pairKey;
    if (request == null || choice == null || key == null) return;
    final user = context.read<AuthProvider?>()?.currentUser;
    final pairs = context.read<ShiftPairProvider?>();
    // Khách đi thẳng tới trang việc; việc ghép cặp chỉ dành cho ứng viên đã đăng nhập.
    if (user == null || !user.isJobSeeker || pairs == null) {
      widget.onOpenJob(choice.jobId);
      return;
    }
    final plan = controller.routes.plan;
    setState(() {
      _applyKey = key;
      _apply = _ApplyState.checking;
    });
    try {
      final first =
          await pairs.findOpenApplication(request.jobId, request.shiftRef);
      if (!mounted) return;
      if (key != _pairKey) {
        _forget(key);
        return;
      }
      if (first == null) {
        setState(() => _apply = _ApplyState.needFirst);
        return;
      }
      pairs.save(PendingShiftPair(
        userId: user.id,
        primaryApplicationId: first.id,
        primaryTitle: (plan?.title.isNotEmpty ?? false) ? plan!.title : 'ca 1',
        secondJobId: choice.jobId,
        secondShiftRef: choice.shiftRef,
        restMinutes: choice.restMinutes,
        primaryLeaveAtLocal: plan?.latestDepartLocal,
        secondaryLeaveAtLocal: plan?.legs
            .where((leg) =>
                leg.kind == 'BETWEEN_SHIFTS' || leg.kind == 'FROM_MID_STOP')
            .firstOrNull
            ?.latestDepartLocal,
        savedAt: pairs.now(),
      ));
      setState(() => _apply = _ApplyState.idle);
      widget.onOpenJob(choice.jobId);
    } catch (_) {
      if (!mounted) return;
      if (key != _pairKey) {
        _forget(key);
        return;
      }
      setState(() => _apply = _ApplyState.error);
    }
  }

  /// Đổi ca giữa lúc đang kiểm tra: bỏ lượt đó, để chọn lại thì nút vẫn bấm được.
  void _forget(String key) {
    if (_applyKey == key) setState(() => _apply = _ApplyState.idle);
  }

  void _applyWithoutPair(int jobId) {
    context.read<ShiftPairProvider?>()?.clear();
    setState(() => _apply = _ApplyState.idle);
    widget.onOpenJob(jobId);
  }

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: controller,
      builder: (context, _) {
        final routes = controller.routes;
        final request = routes.request;
        if (request == null ||
            (routes.plan?.status != 'OK' &&
                controller.status == SecondShiftStatus.idle)) {
          return const SizedBox.shrink();
        }
        return Column(
          key: const Key('second-shift-panel'),
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            const Divider(height: 24),
            const Text('Tìm ca 2 cùng ngày', style: _strong),
            Row(
              children: [
                const Expanded(child: Text('Nghỉ giữa hai ca')),
                DropdownButton<int>(
                  key: const Key('second-shift-rest'),
                  value: controller.restMinutes,
                  items: [
                    for (final (value, label) in _restChoices)
                      DropdownMenuItem(value: value, child: Text(label)),
                  ],
                  onChanged: (value) {
                    if (value != null) controller.changeRest(value);
                  },
                ),
              ],
            ),
            ..._chosenBlock(context, request),
            ..._results(context),
          ],
        );
      },
    );
  }

  List<Widget> _chosenBlock(BuildContext context, RoutePlanRequest request) {
    final choice = controller.chosen;
    if (choice == null) return const [];
    final item = controller.chosenItem;
    final weekly = item?.endDate != null ? item : null;
    final problem = controller.routes.plan?.secondShiftStatusText != null;
    final state = _applyKey == _pairKey ? _apply : _ApplyState.idle;
    final notice =
        state == _ApplyState.needFirst || state == _ApplyState.error;
    final key = '${choice.jobId}:${choice.shiftRef}';
    final weeklyMinutes = weekly?.weeklyMinutes;

    return [
      Wrap(
        spacing: 8,
        children: [
          if (!problem)
            ElevatedButton(
              key: const Key('second-shift-apply'),
              onPressed: state == _ApplyState.checking
                  ? null
                  : weekly != null
                      ? () => setState(() => _committing = key)
                      : _applySecond,
              child: const Text('Ứng tuyển ca 2'),
            ),
          OutlinedButton(
            key: const Key('second-shift-remove'),
            onPressed: controller.remove,
            child: const Text('Bỏ ca 2'),
          ),
        ],
      ),
      if (weekly != null && _committing == key && !problem && !notice)
        _Panel(
          key: const Key('second-shift-commitment'),
          color: const Color(0xFFEEF4FF),
          children: [
            Text(
              'Bạn sẽ làm ca 2 vào ${dayListText(weekly.days.map((day) => day.isoDay))}'
              ' đến hết ${longDateText(weekly.endDate!)}'
              '${weeklyMinutes == null ? '' : ', tổng ${durationText(weeklyMinutes)} mỗi tuần${request.shiftRef.startsWith('recurring:') ? ' cho cả hai việc' : ' cho ca 2'}'}.',
              style: _semi,
            ),
            Wrap(
              spacing: 8,
              children: [
                ElevatedButton(
                  key: const Key('second-shift-commit'),
                  onPressed:
                      state == _ApplyState.checking ? null : _applySecond,
                  child: const Text('Tiếp tục ứng tuyển'),
                ),
                TextButton(
                  onPressed: () => setState(() => _committing = null),
                  child: const Text('Để sau'),
                ),
              ],
            ),
          ],
        ),
      if (!problem && notice)
        _Panel(
          key: const Key('second-shift-pair-notice'),
          color: const Color(0xFFFFFBEB),
          children: [
            Text(
              state == _ApplyState.needFirst
                  ? 'Bạn cần ứng tuyển ca 1 trước để ghép hai ca.'
                  : 'Chưa kiểm tra được đơn ca 1. Vui lòng thử lại.',
              style: _strong,
            ),
            Wrap(
              spacing: 8,
              children: [
                ElevatedButton(
                  key: const Key('second-shift-apply-first'),
                  onPressed: state == _ApplyState.needFirst
                      ? () => _applyWithoutPair(request.jobId)
                      : _applySecond,
                  child: Text(state == _ApplyState.needFirst
                      ? 'Ứng tuyển ca 1'
                      : 'Thử lại'),
                ),
                OutlinedButton(
                  key: const Key('second-shift-apply-only'),
                  onPressed: () => _applyWithoutPair(choice.jobId),
                  child: const Text('Chỉ ứng tuyển ca 2'),
                ),
              ],
            ),
          ],
        ),
      if (weekly != null)
        SecondShiftWeekTable(
          controller: controller,
          suggestion: weekly,
          viewedDate: request.workDate,
        ),
    ];
  }

  List<Widget> _results(BuildContext context) {
    final status = controller.status;
    final data = controller.data;
    return [
      if (status == SecondShiftStatus.idle ||
          status == SecondShiftStatus.error)
        OutlinedButton(
          key: const Key('second-shift-find'),
          onPressed: controller.find,
          child: const Text('Tìm ca 2'),
        ),
      if (status == SecondShiftStatus.error)
        Text(controller.error ?? '',
            style: _semi.copyWith(color: const Color(0xFFB91C1C))),
      if (status == SecondShiftStatus.loading)
        const Padding(
          padding: EdgeInsets.only(top: 8),
          child: Text('Đang tìm ca…', style: _semi),
        ),
      if (status == SecondShiftStatus.ready && data != null) ...[
        if (!data.scheduleChecked && data.status != 'NOT_SUPPORTED')
          const Text(
            'Chưa đối chiếu với lịch của bạn. Đăng nhập để kiểm tra trùng lịch và xếp ca hợp với bạn lên đầu.',
            style: _warning,
          ),
        if (data.statusText != null) Text(data.statusText!, style: _semi),
        for (final question in data.midStopQuestions)
          _Question(
            key: ValueKey('mid-stop-${question.isoDay}'),
            question: question,
            questions: data.midStopQuestions,
            controller: controller,
          ),
        if (data.waitingForAnswer > 0)
          Text('Còn ${data.waitingForAnswer} ca đang chờ câu trả lời của bạn.',
              style: _semi.copyWith(color: const Color(0xFF64748B))),
        if (controller.answers.isNotEmpty)
          Align(
            alignment: Alignment.centerLeft,
            child: TextButton(
              onPressed: controller.resetAnswers,
              child: const Text('Trả lời lại về giờ bận'),
            ),
          ),
        const SizedBox(height: 8),
        ..._suggestionList(context, data),
        if (data.suggestions.isNotEmpty)
          Text(data.estimateDisclaimer,
              style: _warning.copyWith(fontSize: 12)),
      ],
    ];
  }

  List<Widget> _suggestionList(
      BuildContext context, SecondShiftResponse data) {
    final items = data.suggestions;
    if (items.isEmpty) return const [];
    // Có nhóm nghĩa là ứng viên đã khai ngành hoặc lương mong muốn.
    if (items.every((item) => item.fitGroup == null)) {
      return [
        // Khách đã có dòng mời đăng nhập ở trên.
        if (data.scheduleChecked) _preferencesHint(context),
        for (final item in items) _suggestion(item),
      ];
    }
    final matched = items.where((item) => item.fitGroup == 'MATCH').toList();
    final others = items.where((item) => item.fitGroup != 'MATCH').toList();
    return [
      const Text('Hợp với bạn',
          key: Key('second-shift-match'), style: _strong),
      if (matched.isEmpty)
        const Padding(
          padding: EdgeInsets.only(bottom: 6),
          child: Text('Chưa có ca nào đúng ngành và mức lương bạn chọn.',
              style: _semi),
        ),
      for (final item in matched) _suggestion(item),
      if (others.isNotEmpty) ...[
        const Text('Ca khác vừa giờ',
            key: Key('second-shift-other'), style: _strong),
        for (final item in others) _suggestion(item),
      ],
    ];
  }

  Widget _preferencesHint(BuildContext context) {
    return Align(
      key: const Key('second-shift-prefs-hint'),
      alignment: Alignment.centerLeft,
      child: TextButton(
        onPressed: () => Navigator.push(
          context,
          MaterialPageRoute(builder: (_) => const PreferencesScreen()),
        ),
        child: const Text('Khai ngành và lương mong muốn'),
      ),
    );
  }

  Widget _suggestion(SecondShiftSuggestionDto item) {
    final active = controller.chosen?.jobId == item.jobId &&
        controller.chosen?.shiftRef == item.shiftRef;
    final days = dayListText(item.days.map((day) => day.isoDay));
    return Padding(
      padding: const EdgeInsets.only(bottom: 6),
      child: Semantics(
        button: true,
        selected: active,
        child: InkWell(
          key: Key('second-shift-option-${item.shiftRef}'),
          onTap: () => controller.select(item),
          borderRadius: BorderRadius.circular(12),
          child: Container(
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
            decoration: BoxDecoration(
              color: active ? const Color(0xFFFFFBEB) : Colors.white,
              borderRadius: BorderRadius.circular(12),
              border: Border.all(
                color:
                    active ? const Color(0xFFB45309) : const Color(0xFFE2E8F0),
              ),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(item.title, style: _strong),
                Text(
                  '${formatShiftSpanHHmm(formatLocalTimeHHmm(item.startLocal), formatLocalTimeHHmm(item.endLocal))}'
                  ' · ${item.companyName}',
                  style: const TextStyle(color: Color(0xFF64748B)),
                ),
                if (item.endDate != null)
                  Text(
                    'Hằng tuần · $days · đến ${longDateText(item.endDate!)}',
                    style: _warning,
                  ),
                if (item.fitReasons.isNotEmpty)
                  Text(
                    item.fitReasons.join(' · '),
                    style: _semi.copyWith(
                        color: item.fitGroup == 'MATCH'
                            ? const Color(0xFF047857)
                            : const Color(0xFF64748B)),
                  ),
                Text('Có thể kịp, dư ${item.slackMin} phút',
                    style: _semi.copyWith(color: const Color(0xFF047857))),
                Text(_summary(item), style: _semi),
                if (item.weeklyMinutes != null)
                  Text('Tổng ${durationText(item.weeklyMinutes!)} mỗi tuần'),
                for (final warning in item.warnings)
                  Text(warning,
                      style: const TextStyle(color: Color(0xFFB45309))),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _Panel extends StatelessWidget {
  const _Panel({super.key, required this.color, required this.children});

  final Color color;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => Container(
        margin: const EdgeInsets.only(top: 8),
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(
          color: color,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: AppColors.primary.withValues(alpha: 0.25)),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: children,
        ),
      );
}

class _Question extends StatefulWidget {
  const _Question({
    super.key,
    required this.question,
    required this.questions,
    required this.controller,
  });

  final MidStopQuestionDto question;
  final List<MidStopQuestionDto> questions;
  final SecondShiftController controller;

  @override
  State<_Question> createState() => _QuestionState();
}

class _QuestionState extends State<_Question> {
  bool _applyAll = true;

  @override
  Widget build(BuildContext context) {
    final question = widget.question;
    final sameTime = [
      for (final item in widget.questions)
        if (item.busyFrom == question.busyFrom &&
            item.busyTo == question.busyTo)
          item.isoDay,
    ];
    final places = widget.controller.routes.knownPlaces;
    return _Panel(
      color: const Color(0xFFFFFBEB),
      children: [
        Text(
          '${question.dayLabel}, bạn bận ${question.busyFrom}–${question.busyTo}. Lúc đó bạn ở đâu?',
          style: _strong,
        ),
        Wrap(
          spacing: 6,
          children: [
            for (final (place, label) in _placeChoices)
              OutlinedButton(
                key: Key('mid-stop-${question.isoDay}-$place'),
                // Chưa biết điểm này thì phải chọn trong phần hành trình trước.
                onPressed: (place == 'SCHOOL' && places.school == null) ||
                        (place == 'HOME' && places.home == null)
                    ? null
                    : () => widget.controller.answer(
                        _applyAll ? sameTime : [question.isoDay], place),
                child: Text(label),
              ),
          ],
        ),
        if (sameTime.length > 1)
          CheckboxListTile(
            contentPadding: EdgeInsets.zero,
            controlAffinity: ListTileControlAffinity.leading,
            dense: true,
            value: _applyAll,
            onChanged: (value) => setState(() => _applyAll = value == true),
            title: const Text('Áp dụng cho mọi thứ có cùng giờ'),
          ),
      ],
    );
  }
}
