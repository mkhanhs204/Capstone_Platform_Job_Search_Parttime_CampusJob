import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/journey_home_by.dart';
import '../../models/journey_models.dart';
import '../../providers/job_map_discovery_provider.dart';
import 'school_search_field.dart';

/// Modal Bottom Sheet 3 bước tinh gọn cho tính năng "Đi có kịp không?" (1 chặng & 2 chặng sau ca)
class JourneyPlannerSheet extends StatefulWidget {
  final JobMapDiscoveryProvider provider;
  final VoidCallback onPickOriginOnMap;
  final VoidCallback onPickDestinationOnMap;
  final VoidCallback onShowLinkClosedSheet;
  final void Function(JourneyJobEvaluationDto job,
      JourneyOccurrenceEvaluationDto occurrence)? onShowRoute;

  /// Chọn trường làm điểm đi; bỏ trống thì chỉ cập nhật điểm đi.
  final ValueChanged<JourneyOriginDraft>? onChooseSchool;

  const JourneyPlannerSheet({
    super.key,
    required this.provider,
    required this.onPickOriginOnMap,
    required this.onPickDestinationOnMap,
    required this.onShowLinkClosedSheet,
    this.onShowRoute,
    this.onChooseSchool,
  });

  @override
  State<JourneyPlannerSheet> createState() => _JourneyPlannerSheetState();
}

class _JourneyPlannerSheetState extends State<JourneyPlannerSheet> {
  bool _showAdvanced = false;

  @override
  void initState() {
    super.initState();
    if (widget.provider.journeyAfterShift != null ||
        widget.provider.journeyBufferMinutes != 10) {
      _showAdvanced = true;
    }
  }

  Future<void> _pickDate(
      BuildContext context, JobMapDiscoveryProvider p) async {
    final initial = DateTime.tryParse(p.journeyWorkDate) ?? DateTime.now();
    final picked = await showDatePicker(
      context: context,
      initialDate: initial,
      firstDate: DateTime.now().subtract(const Duration(days: 1)),
      lastDate: DateTime.now().add(const Duration(days: 90)),
      locale: const Locale('vi', 'VN'),
    );
    if (picked != null) {
      final iso =
          '${picked.year.toString().padLeft(4, '0')}-${picked.month.toString().padLeft(2, '0')}-${picked.day.toString().padLeft(2, '0')}';
      p.setJourneyWorkDate(iso);
    }
  }

  Future<void> _pickTime(
    BuildContext context, {
    required String currentHHmm,
    required ValueChanged<String> onPicked,
  }) async {
    final parts = currentHHmm.split(':');
    final initial = TimeOfDay(
      hour: parts.length >= 2 ? (int.tryParse(parts[0]) ?? 17) : 17,
      minute: parts.length >= 2 ? (int.tryParse(parts[1]) ?? 15) : 15,
    );
    final picked = await showTimePicker(
      context: context,
      initialTime: initial,
      builder: (ctx, child) => MediaQuery(
        data: MediaQuery.of(ctx).copyWith(alwaysUse24HourFormat: true),
        child: child ?? const SizedBox.shrink(),
      ),
    );
    if (picked != null) {
      final hh = picked.hour.toString().padLeft(2, '0');
      final mm = picked.minute.toString().padLeft(2, '0');
      onPicked('$hh:$mm');
    }
  }

  @override
  Widget build(BuildContext context) {
    return ChangeNotifierProvider.value(
      value: widget.provider,
      child: Consumer<JobMapDiscoveryProvider>(
        builder: (context, p, _) {
          final origin = p.journeyOrigin;
          final afterShift = p.journeyAfterShift;
          final counts = p.journeyVerdictCounts;
          final ready = afterShift == null ||
              (afterShift.destination != null && p.journeyDeadlineError == null);

          return DraggableScrollableSheet(
            initialChildSize: 0.78,
            minChildSize: 0.5,
            maxChildSize: 0.94,
            expand: false,
            builder: (context, scrollController) {
              return Container(
                decoration: const BoxDecoration(
                  color: Colors.white,
                  borderRadius: BorderRadius.vertical(top: Radius.circular(22)),
                ),
                child: Column(
                  children: [
                    const SizedBox(height: 10),
                    Container(
                      width: 40,
                      height: 4,
                      decoration: BoxDecoration(
                        color: const Color(0xFFCBD5E1),
                        borderRadius: BorderRadius.circular(999),
                      ),
                    ),
                    Padding(
                      padding: const EdgeInsets.fromLTRB(16, 10, 10, 8),
                      child: Row(
                        children: [
                          const Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  '⏱ Đi có kịp không?',
                                  style: TextStyle(
                                    fontSize: 15.5,
                                    fontWeight: FontWeight.w800,
                                    color: Color(0xFF0F172A),
                                  ),
                                ),
                                SizedBox(height: 1),
                                Text(
                                  '🛵 Tính cho xe máy · Không lưu vị trí',
                                  style: TextStyle(
                                    fontSize: 11.5,
                                    color: Color(0xFF64748B),
                                  ),
                                ),
                              ],
                            ),
                          ),
                          if (p.journeyResult != null)
                            TextButton(
                              onPressed: p.clearJourney,
                              child: const Text(
                                'Xóa kết quả',
                                style: TextStyle(
                                  fontSize: 12,
                                  fontWeight: FontWeight.w700,
                                  color: Color(0xFFDC2626),
                                ),
                              ),
                            ),
                          IconButton(
                            onPressed: () => Navigator.pop(context),
                            icon: const Icon(Icons.close_rounded),
                          ),
                        ],
                      ),
                    ),
                    const Divider(height: 1, color: Color(0xFFE2E8F0)),
                    Expanded(
                      child: ListView(
                        controller: scrollController,
                        padding: const EdgeInsets.fromLTRB(16, 14, 16, 24),
                        children: [
                          // BƯỚC 1: ĐIỂM XUẤT PHÁT
                          Text(
                            afterShift?.direction == 'home-to-school'
                                ? '1. Xuất phát từ Nhà / Trọ'
                                : '1. Bạn đi từ đâu?',
                            style: const TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w800,
                              color: Color(0xFF1E293B),
                            ),
                          ),
                          const SizedBox(height: 8),
                          SchoolSearchField(
                            provider: p,
                            selectedLabel: origin?.source == 'campus'
                                ? origin!.label
                                : null,
                            onSelected:
                                widget.onChooseSchool ?? p.chooseSchoolOrigin,
                          ),
                          if (origin != null && origin.source != 'campus')
                            Padding(
                              padding: const EdgeInsets.only(top: 4),
                              child: Text(
                                'Đang đi từ: ${origin.label}',
                                style: const TextStyle(
                                    fontSize: 12, color: Color(0xFF64748B)),
                              ),
                            ),
                          const SizedBox(height: 8),
                          Row(
                            children: [
                              Expanded(
                                child: OutlinedButton.icon(
                                  onPressed: p.locatingOrigin
                                      ? null
                                      : () async {
                                          await p.triggerGps();
                                          if (p.gpsOrigin != null) {
                                            p.setJourneyOrigin(
                                              JourneyOriginDraft(
                                                latitude: p.gpsOrigin!.latitude,
                                                longitude:
                                                    p.gpsOrigin!.longitude,
                                                label: p.gpsOrigin!.label,
                                                source: 'gps',
                                              ),
                                            );
                                          }
                                        },
                                  style: _smallBtnStyle(),
                                  icon: const Icon(
                                    Icons.my_location_rounded,
                                    size: 16,
                                  ),
                                  label: Text(
                                    p.locatingOrigin
                                        ? 'Đang định vị…'
                                        : 'Vị trí GPS',
                                    style: const TextStyle(
                                      fontSize: 12,
                                      fontWeight: FontWeight.w700,
                                    ),
                                  ),
                                ),
                              ),
                              const SizedBox(width: 8),
                              Expanded(
                                child: OutlinedButton.icon(
                                  onPressed: () {
                                    Navigator.pop(context);
                                    widget.onPickOriginOnMap();
                                  },
                                  style: _smallBtnStyle(),
                                  icon: const Icon(
                                    Icons.add_location_alt_outlined,
                                    size: 16,
                                  ),
                                  label: const Text(
                                    'Chấm bản đồ',
                                    style: TextStyle(
                                      fontSize: 12,
                                      fontWeight: FontWeight.w700,
                                    ),
                                  ),
                                ),
                              ),
                            ],
                          ),

                          const SizedBox(height: 16),

                          // BƯỚC 2: NGÀY, GIỜ XUẤT PHÁT & PHƯƠNG TIỆN
                          const Text(
                            '2. Ngày và giờ rời đi',
                            style: TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w800,
                              color: Color(0xFF1E293B),
                            ),
                          ),
                          const SizedBox(height: 8),
                          Row(
                            children: [
                              Expanded(
                                child: InkWell(
                                  onTap: () => _pickDate(context, p),
                                  borderRadius: BorderRadius.circular(12),
                                  child: InputDecorator(
                                    decoration:
                                        _boxDeco(label: 'Ngày làm việc'),
                                    child: Row(
                                      mainAxisAlignment:
                                          MainAxisAlignment.spaceBetween,
                                      children: [
                                        Text(
                                          formatShortDateDdMm(
                                            p.journeyWorkDate,
                                          ),
                                          style: const TextStyle(
                                            fontSize: 13,
                                            fontWeight: FontWeight.w700,
                                          ),
                                        ),
                                        const Icon(
                                          Icons.calendar_today_rounded,
                                          size: 15,
                                          color: Color(0xFF64748B),
                                        ),
                                      ],
                                    ),
                                  ),
                                ),
                              ),
                              const SizedBox(width: 10),
                              Expanded(
                                child: InkWell(
                                  onTap: () => _pickTime(
                                    context,
                                    currentHHmm: p.journeyDepartTime,
                                    onPicked: p.setJourneyDepartTime,
                                  ),
                                  borderRadius: BorderRadius.circular(12),
                                  child: InputDecorator(
                                    decoration:
                                        _boxDeco(label: 'Giờ xuất phát'),
                                    child: Row(
                                      mainAxisAlignment:
                                          MainAxisAlignment.spaceBetween,
                                      children: [
                                        Text(
                                          p.journeyDepartTime,
                                          style: const TextStyle(
                                            fontSize: 13,
                                            fontWeight: FontWeight.w700,
                                          ),
                                        ),
                                        const Icon(
                                          Icons.schedule_rounded,
                                          size: 16,
                                          color: Color(0xFF64748B),
                                        ),
                                      ],
                                    ),
                                  ),
                                ),
                              ),
                            ],
                          ),
                          const SizedBox(height: 12),

                          // TÙY CHỌN NÂNG CAO (DỰ PHÒNG + CHẶNG SAU CA)
                          InkWell(
                            onTap: () =>
                                setState(() => _showAdvanced = !_showAdvanced),
                            borderRadius: BorderRadius.circular(10),
                            child: Padding(
                              padding: const EdgeInsets.symmetric(vertical: 6),
                              child: Row(
                                children: [
                                  Icon(
                                    _showAdvanced
                                        ? Icons.expand_less_rounded
                                        : Icons.expand_more_rounded,
                                    size: 20,
                                    color: AppColors.primary,
                                  ),
                                  const SizedBox(width: 4),
                                  Expanded(
                                    child: Text(
                                      'Tùy chọn nâng cao (dự phòng ${p.journeyBufferMinutes}p · chặng sau ca)',
                                      style: const TextStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w700,
                                        color: AppColors.primary,
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ),
                          if (_showAdvanced) ...[
                            Container(
                              padding: const EdgeInsets.all(12),
                              decoration: BoxDecoration(
                                color: const Color(0xFFF8FAFC),
                                borderRadius: BorderRadius.circular(14),
                                border:
                                    Border.all(color: const Color(0xFFE2E8F0)),
                              ),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  const Text(
                                    'Đến sớm dự phòng trước ca (phút):',
                                    style: TextStyle(
                                      fontSize: 12,
                                      fontWeight: FontWeight.w700,
                                      color: Color(0xFF334155),
                                    ),
                                  ),
                                  const SizedBox(height: 6),
                                  Wrap(
                                    spacing: 8,
                                    children: [0, 5, 10, 15].map((m) {
                                      final active =
                                          p.journeyBufferMinutes == m;
                                      return ChoiceChip(
                                        label: Text('$m phút'),
                                        selected: active,
                                        onSelected: (_) =>
                                            p.setJourneyBufferMinutes(m),
                                      );
                                    }).toList(),
                                  ),
                                  const SizedBox(height: 10),
                                  const Divider(height: 1),
                                  const SizedBox(height: 8),
                                  SwitchListTile.adaptive(
                                    contentPadding: EdgeInsets.zero,
                                    dense: true,
                                    value: afterShift != null,
                                    onChanged: (_) =>
                                        p.toggleJourneyAfterShift(),
                                    title: const Text(
                                      'Tính thêm chặng sau ca làm (A → Việc → B)',
                                      style: TextStyle(
                                        fontSize: 12.5,
                                        fontWeight: FontWeight.w700,
                                      ),
                                    ),
                                  ),
                                  if (afterShift != null) ...[
                                    const SizedBox(height: 6),
                                    Row(
                                      children: [
                                        Expanded(
                                          child: Text(
                                            afterShift.direction ==
                                                    'school-to-home'
                                                ? 'Chiều: Trường → Việc → Nhà/Trọ'
                                                : 'Chiều: Nhà/Trọ → Việc → Trường',
                                            style: const TextStyle(
                                              fontSize: 11.5,
                                              fontWeight: FontWeight.w700,
                                              color: AppColors.primary,
                                            ),
                                          ),
                                        ),
                                        TextButton.icon(
                                          onPressed: p.reverseJourneyDirection,
                                          icon: const Icon(
                                            Icons.swap_horiz_rounded,
                                            size: 16,
                                          ),
                                          label: const Text(
                                            'Đảo chiều',
                                            style: TextStyle(fontSize: 11.5),
                                          ),
                                        ),
                                      ],
                                    ),
                                    const SizedBox(height: 4),
                                    if (afterShift.direction == 'home-to-school') ...[
                                      SchoolSearchField(
                                        provider: p,
                                        fieldKey: const Key(
                                            'journey-destination-school'),
                                        selectedLabel: afterShift
                                                    .destination?.source ==
                                                'campus'
                                            ? afterShift.destination!.label
                                            : null,
                                        onSelected: p.chooseSchoolDestination,
                                      ),
                                      const SizedBox(height: 6),
                                    ],
                                    OutlinedButton.icon(
                                      onPressed: () {
                                        Navigator.pop(context);
                                        widget.onPickDestinationOnMap();
                                      },
                                      style: _smallBtnStyle(),
                                      icon: const Icon(
                                        Icons.flag_outlined,
                                        size: 16,
                                      ),
                                      label: Text(
                                        afterShift.destination != null
                                            ? 'Điểm B: ${afterShift.destination!.label} (Chấm lại)'
                                            : 'Chấm điểm đến sau ca trên bản đồ',
                                        style: const TextStyle(
                                          fontSize: 12,
                                          fontWeight: FontWeight.w700,
                                        ),
                                      ),
                                    ),
                                    const SizedBox(height: 8),
                                    _arrivalDeadline(p, afterShift),
                                  ],
                                ],
                              ),
                            ),
                          ],

                          const SizedBox(height: 16),

                          // NÚT CHÍNH: KIỂM TRA KỊP GIỜ
                          SizedBox(
                            width: double.infinity,
                            child: ElevatedButton(
                              onPressed: (p.journeyEvaluating || !ready)
                                  ? null
                                  : () => p.evaluateJourneyNow(),
                              style: ElevatedButton.styleFrom(
                                backgroundColor: AppColors.primary,
                                foregroundColor: Colors.white,
                                padding:
                                    const EdgeInsets.symmetric(vertical: 13),
                                shape: RoundedRectangleBorder(
                                  borderRadius: BorderRadius.circular(14),
                                ),
                              ),
                              child: Text(
                                p.journeyEvaluating
                                    ? 'Đang tính tuyến đường…'
                                    : 'Kiểm tra kịp giờ (${p.journeyCandidateJobIds.length} việc)',
                                style: const TextStyle(
                                  fontSize: 13.5,
                                  fontWeight: FontWeight.w800,
                                ),
                              ),
                            ),
                          ),

                          if (p.journeyError != null) ...[
                            const SizedBox(height: 10),
                            Container(
                              padding: const EdgeInsets.all(10),
                              decoration: BoxDecoration(
                                color: const Color(0xFFFEF2F2),
                                borderRadius: BorderRadius.circular(12),
                                border: Border.all(
                                  color: const Color(0xFFFECACA),
                                ),
                              ),
                              child: Text(
                                p.journeyError!,
                                style: const TextStyle(
                                  fontSize: 12,
                                  fontWeight: FontWeight.w600,
                                  color: Color(0xFFB91C1C),
                                ),
                              ),
                            ),
                          ],

                          // TÓM TẮT KẾT QUẢ HÀNH TRÌNH
                          if (p.isJourneyActive && p.journeyResult != null) ...[
                            const SizedBox(height: 14),
                            Container(
                              padding: const EdgeInsets.all(12),
                              decoration: BoxDecoration(
                                color: const Color(0xFFECFDF5),
                                borderRadius: BorderRadius.circular(14),
                                border: Border.all(
                                  color: const Color(0xFFA7F3D0),
                                ),
                              ),
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Text(
                                    counts.onTime > 0 || counts.shortBuffer > 0
                                        ? 'Có ${counts.onTime} việc có thể kịp'
                                            '${counts.shortBuffer > 0 ? ' · ${counts.shortBuffer} việc có thể sát giờ' : ''}'
                                            '${counts.late > 0 ? ' · ${counts.late} việc có thể trễ' : ''}'
                                        : 'Chưa thấy ca có thể kịp trong khung đã chọn',
                                    style: const TextStyle(
                                      fontSize: 13,
                                      fontWeight: FontWeight.w800,
                                      color: Color(0xFF065F46),
                                    ),
                                  ),
                                  const SizedBox(height: 4),
                                  Text(
                                    p.journeyResult!.estimateDisclaimer,
                                    style: const TextStyle(
                                      fontSize: 11,
                                      color: Color(0xFF047857),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                            if (p.journeyResult!.afterShift != null ||
                                widget.onShowRoute != null) ...[
                              const SizedBox(height: 12),
                              Text(
                                p.journeyResult!.afterShift != null
                                    ? 'So sánh hành trình 2 chặng (A → Việc → B):'
                                    : 'Đường đi theo ca:',
                                style: const TextStyle(
                                  fontSize: 12,
                                  fontWeight: FontWeight.w800,
                                  color: Color(0xFF334155),
                                ),
                              ),
                              const SizedBox(height: 8),
                              for (final item
                                  in p.journeyResult!.results.take(8))
                                Card(
                                  margin: const EdgeInsets.only(bottom: 8),
                                  elevation: 0,
                                  shape: RoundedRectangleBorder(
                                    borderRadius: BorderRadius.circular(12),
                                    side: const BorderSide(
                                      color: Color(0xFFE2E8F0),
                                    ),
                                  ),
                                  child: Padding(
                                    padding: const EdgeInsets.all(10),
                                    child: Column(
                                      crossAxisAlignment:
                                          CrossAxisAlignment.start,
                                      children: [
                                    Row(
                                      children: [
                                        Expanded(
                                          child: Column(
                                            crossAxisAlignment:
                                                CrossAxisAlignment.start,
                                            children: [
                                              Text(
                                                item.title,
                                                maxLines: 1,
                                                overflow: TextOverflow.ellipsis,
                                                style: const TextStyle(
                                                  fontSize: 12.5,
                                                  fontWeight: FontWeight.w800,
                                                ),
                                              ),
                                              const SizedBox(height: 2),
                                              Text(
                                                '${getJourneyVerdictMeta(item.summaryVerdict, twoLegs: true, basis: item.outboundLeg?.basis ?? 'Baseline').icon} ${getJourneyVerdictMeta(item.summaryVerdict, twoLegs: true, basis: item.outboundLeg?.basis ?? 'Baseline').label} · ${formatLegTravelSummary(item.outboundLeg, travelMode: p.journeyTravelMode)}',
                                                style: const TextStyle(
                                                  fontSize: 11,
                                                  color: Color(0xFF475569),
                                                ),
                                              ),
                                            ],
                                          ),
                                        ),
                                        if (p.journeyResult!.afterShift !=
                                                null &&
                                            item.latitude != null &&
                                            item.longitude != null)
                                          TextButton(
                                            onPressed: () {
                                              p.showLinkedJourneyOnMap(item);
                                              Navigator.pop(context);
                                              widget.onShowLinkClosedSheet();
                                            },
                                            child: const Text(
                                              'Xem nối →',
                                              style: TextStyle(
                                                fontSize: 11.5,
                                                fontWeight: FontWeight.w800,
                                              ),
                                            ),
                                          ),
                                      ],
                                    ),
                                    if (widget.onShowRoute != null)
                                      for (final occurrence in item.occurrences)
                                        TextButton.icon(
                                          key: Key(
                                              'planner-show-route-${item.jobId}-${occurrence.shiftRef}'),
                                          onPressed: () {
                                            Navigator.pop(context);
                                            widget.onShowRoute!(
                                                item, occurrence);
                                          },
                                          icon: const Icon(
                                              Icons.alt_route_rounded,
                                              size: 15),
                                          label: Text(
                                            'Xem đường đi · ${formatShiftSpanHHmm(occurrence.startTime, occurrence.endTime)}',
                                            style: const TextStyle(
                                              fontSize: 11.5,
                                              fontWeight: FontWeight.w800,
                                            ),
                                          ),
                                        ),
                                      ],
                                    ),
                                  ),
                                ),
                            ],
                          ],
                        ],
                      ),
                    ),
                  ],
                ),
              );
            },
          );
        },
      ),
    );
  }

  Widget _homeBy(JobMapDiscoveryProvider p, JourneyAfterShiftDraft draft) {
    final resolved = resolveHomeBy(p.journeyWorkDate, draft.homeBy);
    void set(String value) =>
        p.updateJourneyAfterShift(draft.copyWith(homeBy: value));
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        const Text(
          'Bạn muốn về nhà trước mấy giờ?',
          style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
        ),
        const SizedBox(height: 4),
        Wrap(
          spacing: 8,
          children: [
            ChoiceChip(
              key: const Key('journey-home-by-none'),
              label: const Text('Không giới hạn'),
              selected: draft.homeBy.isEmpty,
              onSelected: (_) => set(''),
            ),
            ChoiceChip(
              key: const Key('journey-home-by-time'),
              label: Text(draft.homeBy.isEmpty
                  ? 'Trước…'
                  : 'Trước ${draft.homeBy}'),
              selected: draft.homeBy.isNotEmpty,
              onSelected: (_) => _pickTime(
                context,
                currentHHmm: draft.homeBy.isEmpty ? '22:00' : draft.homeBy,
                onPicked: set,
              ),
            ),
          ],
        ),
        if (resolved != null)
          Text(
            'Về nhà ${describeHomeBy(resolved)}',
            style: const TextStyle(fontSize: 11.5, color: Color(0xFF64748B)),
          ),
        if (draft.homeBy.isNotEmpty && draft.destination == null)
          const Text(
            'Chọn điểm Nhà/Trọ để tính giờ về.',
            style: TextStyle(
              fontSize: 11.5,
              fontWeight: FontWeight.w700,
              color: Color(0xFFB45309),
            ),
          ),
      ],
    );
  }

  Widget _arrivalDeadline(JobMapDiscoveryProvider p, JourneyAfterShiftDraft draft) {
    if (draft.direction == 'school-to-home') return _homeBy(p, draft);
    final deadline = p.journeyDeadline;
    final time = formatLocalTimeHHmm(deadline);
    final today = p.journeyWorkDate;
    final tomorrow = nextJourneyDate(today);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        InkWell(
          key: const Key('journey-arrival-time'),
          onTap: () => _pickTime(
            context,
            currentHHmm: deadline == null ? '22:00' : time,
            onPicked: (hhmm) => p.setJourneyDeadline(hhmm),
          ),
          child: InputDecorator(
            decoration: _boxDeco(label: 'Cần tới trường trước (tùy chọn)').copyWith(errorText: p.journeyDeadlineError, errorMaxLines: 3),
            child: Row(
              children: [
                Expanded(
                  child: Text(
                    deadline == null
                        ? 'Không đặt giới hạn'
                        : '$time · ${deadline.split('T').first.split('-').reversed.join('/')}',
                    style: const TextStyle(fontSize: 12.5, fontWeight: FontWeight.w600),
                  ),
                ),
                if (deadline != null)
                  IconButton(
                    tooltip: 'Xóa hạn đến',
                    onPressed: () => p.setJourneyDeadline(''),
                    icon: const Icon(Icons.close_rounded, size: 18),
                  ),
              ],
            ),
          ),
        ),
        if (deadline != null)
          Wrap(
            spacing: 8,
            children: [
              for (final day in [today, tomorrow])
                ChoiceChip(
                  label: Text(
                    '${day == today ? "Cùng ngày" : "Hôm sau"} · ${formatShortDateDdMm(day)}',
                    style: const TextStyle(fontSize: 12),
                  ),
                  selected: deadline.startsWith('${day}T'),
                  onSelected: (_) => p.setJourneyDeadline(time, date: day),
                ),
            ],
          ),
      ],
    );
  }

  InputDecoration _boxDeco({String? label}) {
    return InputDecoration(
      labelText: label,
      isDense: true,
      filled: true,
      fillColor: const Color(0xFFF8FAFC),
      contentPadding: const EdgeInsets.symmetric(horizontal: 12, vertical: 11),
      border: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(color: Color(0xFFE2E8F0)),
      ),
      enabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(color: Color(0xFFE2E8F0)),
      ),
    );
  }

  ButtonStyle _smallBtnStyle() {
    return OutlinedButton.styleFrom(
      foregroundColor: AppColors.primary,
      side: BorderSide(color: AppColors.primary.withValues(alpha: 0.35)),
      padding: const EdgeInsets.symmetric(vertical: 10, horizontal: 10),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(11)),
    );
  }
}
