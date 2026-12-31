import 'package:flutter/material.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/journey_route_texts.dart';
import '../../models/journey_models.dart';
import '../../models/journey_route_models.dart';
import '../../providers/journey_route_provider.dart';

const TextStyle _strong =
    TextStyle(fontWeight: FontWeight.w800, color: Color(0xFF0F172A));
const TextStyle _semi = TextStyle(fontWeight: FontWeight.w600);

/// Bảng đường đi nằm đè trên bản đồ, cùng nội dung với bảng bên web.
class JourneyRouteSheet extends StatelessWidget {
  const JourneyRouteSheet({
    super.key,
    required this.routes,
    this.onChangeOrigin,
    this.secondShift,
  });

  final JourneyRouteProvider routes;
  final VoidCallback? onChangeOrigin;

  /// Phần "làm thêm một ca", nằm cuối bảng.
  final Widget? secondShift;

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: Listenable.merge([routes, routes.map]),
      builder: (context, _) {
        if (!routes.isOpen) return const SizedBox.shrink();
        return DraggableScrollableSheet(
          initialChildSize: 0.5,
          minChildSize: 0.14,
          maxChildSize: 0.92,
          snap: true,
          builder: (context, controller) => Material(
            key: const Key('journey-route-sheet'),
            color: Colors.white,
            elevation: 10,
            borderRadius:
                const BorderRadius.vertical(top: Radius.circular(22)),
            child: SingleChildScrollView(
              controller: controller,
              padding: const EdgeInsets.fromLTRB(14, 10, 14, 24),
              child: DefaultTextStyle.merge(
                style: const TextStyle(fontSize: 13, color: Color(0xFF334155)),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: _content(context),
                ),
              ),
            ),
          ),
        );
      },
    );
  }

  List<Widget> _content(BuildContext context) {
    final plan = routes.plan;
    final shift = plan?.shift;
    final ask = routes.askDepart;
    final chooser = routes.chooser;
    final request = routes.request;
    final note = routes.scheduleNote;
    final origin = routes.map.journeyOrigin;
    final title = (plan?.title.isNotEmpty ?? false)
        ? plan!.title
        : ask?.title ?? chooser?.title ?? 'Đường đi';

    return [
      Center(
        child: Container(
          width: 40,
          height: 4,
          decoration: BoxDecoration(
            color: const Color(0xFFCBD5E1),
            borderRadius: BorderRadius.circular(999),
          ),
        ),
      ),
      Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const SizedBox(height: 6),
                Text(title, style: _strong.copyWith(fontSize: 15)),
                if (plan != null && plan.companyName.isNotEmpty)
                  Text(plan.companyName,
                      style: const TextStyle(color: Color(0xFF64748B))),
                if (shift != null)
                  Text(
                    'Ca ${formatShiftSpanHHmm(formatLocalTimeHHmm(shift.startLocal), formatLocalTimeHHmm(shift.endLocal))}'
                    ' · ${formatShortDateDdMm(shift.workDate)}'
                    '${shift.isOvernight ? ' · qua đêm' : ''}',
                    style: _semi,
                  ),
              ],
            ),
          ),
          IconButton(
            key: const Key('journey-route-close'),
            tooltip: 'Đóng đường đi',
            onPressed: routes.close,
            icon: const Icon(Icons.close_rounded),
          ),
        ],
      ),
      if (origin != null)
        Row(
          children: [
            Expanded(
              child: Text.rich(TextSpan(children: [
                const TextSpan(text: 'Đi từ: '),
                TextSpan(text: origin.label, style: _strong),
              ])),
            ),
            if (onChangeOrigin != null)
              TextButton(onPressed: onChangeOrigin, child: const Text('Đổi')),
          ],
        ),
      if (ask != null) ...[
        Text(
          'Ca ${formatShiftSpanHHmm(ask.occurrence.startTime, ask.occurrence.endTime)}'
          ' · ${formatShortDateDdMm(ask.occurrence.workDate)}',
          style: _semi,
        ),
        const Text('Bạn rảnh và đi được từ mấy giờ?', style: _strong),
      ],
      if (chooser == null)
        Align(
          alignment: Alignment.centerLeft,
          child: OutlinedButton.icon(
            key: const Key('journey-route-depart-time'),
            onPressed: () => _pickDepartTime(context),
            icon: const Icon(Icons.schedule_rounded, size: 16),
            label: Text(ask != null
                ? 'Chọn giờ đi'
                : 'Đi lúc ${routes.map.journeyDepartTime}'),
          ),
        ),
      if (note != null)
        Text(
          note.text,
          key: const Key('journey-schedule-note'),
          style: _semi.copyWith(
              color: note.conflict
                  ? const Color(0xFFB45309)
                  : const Color(0xFF64748B)),
        ),
      if (chooser != null) ..._chooser(chooser),
      if (routes.status == JourneyRouteStatus.loading) ...[
        const SizedBox(height: 8),
        const Text('Đang tìm đường…', style: _semi),
      ],
      if (routes.status == JourneyRouteStatus.error)
        _Retry(
          message: routes.error ?? 'Chưa tính được đường đi.',
          onRetry: routes.retry,
        ),
      if (routes.status == JourneyRouteStatus.ready && plan != null) ...[
        if (plan.status != 'OK') Text(plan.statusText ?? '', style: _semi),
        if (request != null) ..._plan(plan, request),
      ],
      if (ask == null && chooser == null && secondShift != null) secondShift!,
    ];
  }

  Future<void> _pickDepartTime(BuildContext context) async {
    final parts = routes.map.journeyDepartTime.split(':');
    final picked = await showTimePicker(
      context: context,
      initialTime: TimeOfDay(
        hour: int.tryParse(parts.first) ?? 17,
        minute: int.tryParse(parts.length > 1 ? parts[1] : '') ?? 15,
      ),
      builder: (ctx, child) => MediaQuery(
        data: MediaQuery.of(ctx).copyWith(alwaysUse24HourFormat: true),
        child: child ?? const SizedBox.shrink(),
      ),
    );
    if (picked == null) return;
    String two(int n) => n.toString().padLeft(2, '0');
    routes.applyDepartTime('${two(picked.hour)}:${two(picked.minute)}');
  }

  /// Một việc có nhiều ca: chọn ca để xem đường.
  List<Widget> _chooser(JourneyJobEvaluationDto job) {
    final basis = job.outboundLeg?.basis ?? 'Baseline';
    if (job.occurrences.isEmpty) {
      return [Text(job.summaryReason, style: _semi)];
    }
    return [
      const SizedBox(height: 6),
      for (final occurrence in job.occurrences)
        Card(
          margin: const EdgeInsets.only(bottom: 8),
          elevation: 0,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(12),
            side: const BorderSide(color: Color(0xFFE2E8F0)),
          ),
          child: Padding(
            padding: const EdgeInsets.all(10),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  'Ca ${formatShiftSpanHHmm(occurrence.startTime, occurrence.endTime)}'
                  ' · ${formatShortDateDdMm(occurrence.workDate)}',
                  style: _strong,
                ),
                _verdict(occurrence.verdict, basis, occurrence.lateMinutes),
                if (occurrence.reasonText.isNotEmpty)
                  Text(occurrence.reasonText),
                OutlinedButton(
                  key: Key('journey-show-route-${occurrence.shiftRef}'),
                  onPressed: () =>
                      routes.showShift(job.jobId, job.title, occurrence),
                  child: const Text('Xem đường đi'),
                ),
              ],
            ),
          ),
        ),
    ];
  }

  Widget _verdict(String verdict, String basis, int? late) {
    final meta = getJourneyVerdictMeta(verdict, basis: basis, lateMinutes: late);
    return Align(
      alignment: Alignment.centerLeft,
      child: Container(
        margin: const EdgeInsets.symmetric(vertical: 4),
        padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 3),
        decoration: BoxDecoration(
          color: meta.bgColor,
          borderRadius: BorderRadius.circular(999),
          border: Border.all(color: meta.borderColor),
        ),
        child: Text(
          '${meta.icon} ${meta.label}',
          style: TextStyle(
            fontSize: 12,
            fontWeight: FontWeight.w800,
            color: meta.textColor,
          ),
        ),
      ),
    );
  }

  List<Widget> _plan(RoutePlanResponse plan, RoutePlanRequest request) {
    RouteLegDto? leg(String kind) =>
        plan.legs.where((item) => item.kind == kind).firstOrNull;
    final toShift = leg('TO_SHIFT');
    final after = leg('AFTER_SHIFT');
    final toMidStop = leg('TO_MID_STOP');
    final between = leg('BETWEEN_SHIFTS') ?? leg('FROM_MID_STOP');
    final stopName =
        request.secondShift?.midStop?.place == 'HOME' ? 'nhà' : 'trường';
    final toSchool = plan.afterShiftDirection == 'home-to-school';
    final second = plan.secondShift;
    final multi = after != null || between != null;
    final timeline = multi
        ? routeTimeline(plan, routes.routeFor, stopName,
            request.secondShift?.midStop?.busyTo)
        : null;

    return [
      if (timeline != null)
        _Box(
          key: const Key('journey-timeline'),
          color: const Color(0xFFEEF4FF),
          child: Text(timeline, style: _strong),
        ),
      if (toShift != null) ...[
        if (multi) ...[
          const SizedBox(height: 8),
          const Text('Đến chỗ làm', style: _strong),
        ],
        ..._problem(toShift),
        if (toShift.status == 'OK') ..._toShift(plan, toShift, request),
      ],
      if (plan.secondShiftStatusText != null)
        Padding(
          padding: const EdgeInsets.only(top: 8),
          child: Text(plan.secondShiftStatusText!,
              style: _semi.copyWith(color: const Color(0xFFB45309))),
        ),
      if (second != null && between != null) ...[
        const Divider(height: 24),
        Text('Sang ca 2: ${second.title}', style: _strong),
        Text(
          'Ca ${formatShiftSpanHHmm(formatLocalTimeHHmm(second.startLocal), formatLocalTimeHHmm(second.endLocal))}',
          style: _semi,
        ),
        if (toMidStop != null) ...[
          ..._problem(toMidStop),
          if (toMidStop.status == 'OK') ..._toMidStop(plan, toMidStop, stopName),
          const SizedBox(height: 8),
          Text('Từ $stopName đến ca 2', style: _strong),
        ],
        ..._problem(between),
        if (between.status == 'OK') ..._between(plan, between),
      ],
      if (after != null) ...[
        const Divider(height: 24),
        Text(toSchool ? 'Đến trường' : 'Về nhà', style: _strong),
        ..._problem(after),
        if (after.status == 'OK') ..._after(plan, after),
      ],
    ];
  }

  List<Widget> _problem(RouteLegDto leg) => [
        if (leg.status == 'NO_ROUTE')
          const Padding(
            padding: EdgeInsets.only(top: 8),
            child: Text('Không tìm được đường phù hợp.', style: _semi),
          ),
        if (leg.status == 'ROUTE_UNAVAILABLE')
          _Retry(message: 'Chưa tính được đường đi.', onRetry: routes.retry),
      ];

  List<Widget> _toShift(
      RoutePlanResponse plan, RouteLegDto leg, RoutePlanRequest request) {
    final route = routes.routeFor(leg);
    if (route == null) return const [];
    final latest = latestDepartText(plan, request, route);
    return [
      KeyedSubtree(
        key: const Key('journey-route-verdict'),
        child: _verdict(route.verdict, leg.basis, route.lateMinutes),
      ),
      Text(route.reasonText),
      if (latest != null)
        _Box(
          key: const Key('journey-latest-depart'),
          child: Text(latest, style: _strong),
        ),
      ..._routeList(plan, leg, route),
    ];
  }

  List<Widget> _toMidStop(
      RoutePlanResponse plan, RouteLegDto leg, String stopName) {
    final route = routes.routeFor(leg);
    if (route == null) return const [];
    final result = midStopResult(leg, route, stopName);
    final samePlace = isSamePlace(route);
    return [
      _Box.tone(
        key: const Key('journey-mid-stop-result'),
        tone: result.tone,
        text: result.text,
      ),
      if (!samePlace && leg.latestDepartLocal != null)
        _Box(
          child: Text(
              'Rời ca 1 muộn nhất ${formatLocalTimeHHmm(leg.latestDepartLocal)}',
              style: _strong),
        ),
      if (!samePlace) ..._routeList(plan, leg, route),
    ];
  }

  List<Widget> _between(RoutePlanResponse plan, RouteLegDto leg) {
    final route = routes.routeFor(leg);
    if (route == null) return const [];
    final result =
        betweenResult(leg, route, plan.secondShift?.restMinutes ?? 0);
    final samePlace = isSamePlace(route);
    return [
      _Box.tone(
        key: const Key('journey-between-result'),
        tone: result.tone,
        text: result.text,
      ),
      if (samePlace)
        const Text('Cùng chỗ, không cần di chuyển.', style: _semi),
      if (!samePlace && leg.latestDepartLocal != null)
        _Box(
          child: Text(
              '${leg.kind == 'FROM_MID_STOP' ? 'Rời đó muộn nhất' : 'Rời ca 1 muộn nhất'} '
              '${formatLocalTimeHHmm(leg.latestDepartLocal)}',
              style: _strong),
        ),
      if (!samePlace) ..._routeList(plan, leg, route),
    ];
  }

  List<Widget> _after(RoutePlanResponse plan, RouteLegDto leg) {
    final route = routes.routeFor(leg);
    if (route == null) return const [];
    final result = deadlineResult(plan, leg, route);
    return [
      if (result != null)
        _Box.tone(
          key: const Key('journey-deadline-result'),
          tone: result.tone,
          text: result.text,
        ),
      ..._routeList(plan, leg, route),
    ];
  }

  List<Widget> _routeList(
      RoutePlanResponse plan, RouteLegDto leg, RouteOptionDto current) {
    return [
      const SizedBox(height: 8),
      for (var index = 0; index < leg.routes.length; index++)
        _RouteTile(
          route: leg.routes[index],
          selected: leg.routes[index].routeId == current.routeId,
          recommended: index == 0 && leg.routes.length > 1,
          showFreeFlow: plan.travelMode != 'walk',
          onTap: () =>
              routes.selectRoute(leg.kind, leg.routes[index].routeId),
        ),
      if (current.steps.isNotEmpty)
        ExpansionTile(
          key: ValueKey('steps-${leg.kind}-${current.routeId}'),
          tilePadding: EdgeInsets.zero,
          childrenPadding: EdgeInsets.zero,
          expandedCrossAxisAlignment: CrossAxisAlignment.start,
          shape: const Border(),
          title: Text('Chỉ dẫn từng bước (${current.steps.length})',
              style: _strong.copyWith(color: AppColors.primary, fontSize: 13)),
          children: [
            for (var i = 0; i < current.steps.length; i++)
              Padding(
                padding: const EdgeInsets.only(bottom: 4),
                child: Text(
                  '${i + 1}. ${current.steps[i].text}'
                  '${current.steps[i].distanceMeters > 0 ? ' · ${routeDistanceText(current.steps[i].distanceMeters)}' : ''}',
                ),
              ),
          ],
        ),
      if (leg.basis == 'Baseline')
        Padding(
          padding: const EdgeInsets.only(top: 6),
          child: Text(
            trafficFallbackText(leg.fallbackReason),
            key: Key('journey-route-fallback-${leg.kind}'),
            style: _semi.copyWith(color: const Color(0xFFB45309), fontSize: 12),
          ),
        ),
    ];
  }
}

class _RouteTile extends StatelessWidget {
  const _RouteTile({
    required this.route,
    required this.selected,
    required this.recommended,
    required this.showFreeFlow,
    required this.onTap,
  });

  final RouteOptionDto route;
  final bool selected;
  final bool recommended;
  final bool showFreeFlow;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 6),
      child: Semantics(
        button: true,
        selected: selected,
        child: InkWell(
          key: Key('journey-route-option-${route.routeId}'),
          onTap: onTap,
          borderRadius: BorderRadius.circular(12),
          child: Container(
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 9),
            decoration: BoxDecoration(
              color: selected ? const Color(0xFFEEF4FF) : Colors.white,
              borderRadius: BorderRadius.circular(12),
              border: Border.all(
                color: selected ? AppColors.primary : const Color(0xFFE2E8F0),
              ),
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Expanded(
                      child: Text(
                        '${route.durationMin} phút · ${routeDistanceText(route.distanceMeters)}'
                        ' · đến ${formatLocalTimeHHmm(route.arriveLocal)}',
                        style: _strong,
                      ),
                    ),
                    if (recommended)
                      Text('Đề xuất',
                          style: _strong.copyWith(
                              color: AppColors.primary, fontSize: 11)),
                  ],
                ),
                if (route.freeFlowMin != null && showFreeFlow)
                  Text('Đường thoáng: ${route.freeFlowMin} phút',
                      style: const TextStyle(
                          fontSize: 12, color: Color(0xFF64748B))),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _Box extends StatelessWidget {
  const _Box({super.key, required this.child, this.color});

  _Box.tone({super.key, required RouteTone tone, required String text})
      : color = switch (tone) {
          RouteTone.good => const Color(0xFFECFDF5),
          RouteTone.warn => const Color(0xFFFFFBEB),
          RouteTone.bad => const Color(0xFFFEF2F2),
        },
        child = Text(
          text,
          style: TextStyle(
            fontWeight: FontWeight.w800,
            color: switch (tone) {
              RouteTone.good => const Color(0xFF065F46),
              RouteTone.warn => const Color(0xFF78350F),
              RouteTone.bad => const Color(0xFFB91C1C),
            },
          ),
        );

  final Widget child;
  final Color? color;

  @override
  Widget build(BuildContext context) => Container(
        margin: const EdgeInsets.only(top: 8),
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 9),
        decoration: BoxDecoration(
          color: color ?? const Color(0xFFF1F5F9),
          borderRadius: BorderRadius.circular(12),
        ),
        child: child,
      );
}

class _Retry extends StatelessWidget {
  const _Retry({required this.message, required this.onRetry});

  final String message;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(top: 8),
        child: Row(
          children: [
            Expanded(
              child: Text(message,
                  style: _semi.copyWith(color: const Color(0xFFB91C1C))),
            ),
            OutlinedButton(onPressed: onRetry, child: const Text('Thử lại')),
          ],
        ),
      );
}
