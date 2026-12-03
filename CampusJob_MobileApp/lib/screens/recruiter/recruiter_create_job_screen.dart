import 'dart:io';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/services/camera_service.dart';
import '../../core/services/location_service.dart';
import '../../core/utils/date_formatter.dart';
import '../../models/recruiter_model.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/confirm_dialog.dart';
import '../../widgets/custom_text_field.dart';
import '../../widgets/recruiter_ui_kit.dart';
import 'recruiter_account_screen.dart';
import 'recruiter_packages_screen.dart';

class RecruiterCreateJobScreen extends StatefulWidget {
  final RecruiterJobDetailDto? editingJob;

  const RecruiterCreateJobScreen({super.key, this.editingJob});

  @override
  State<RecruiterCreateJobScreen> createState() =>
      _RecruiterCreateJobScreenState();
}

class _RecruiterCreateJobScreenState extends State<RecruiterCreateJobScreen> {
  final _formKey = GlobalKey<FormState>();
  final _scrollController = ScrollController();
  final _titleController = TextEditingController();
  final _addressController = TextEditingController();
  final _salaryController = TextEditingController();
  final _descriptionController = TextEditingController();
  final _requirementsController = TextEditingController();
  final _vacanciesController = TextEditingController();
  final _criterionNameController = TextEditingController();
  final _criterionValController = TextEditingController();

  // SpecificShift & RecurringShift inputs (de trong mac dinh khi tao moi)
  final _recurShiftNameController = TextEditingController();
  final _shiftDateController = TextEditingController();
  final _recurEndDateController = TextEditingController();
  final _shiftStartController = TextEditingController();
  final _shiftEndController = TextEditingController();

  // Project deadline & job application expiration
  final _deadlineController = TextEditingController();
  final _deadlineTimeController = TextEditingController();
  final _expiredDateController = TextEditingController();
  final _expiredTimeController = TextEditingController();

  int _currentStep = 0; // 0: Co ban & Dia diem, 1: Lich lam & Han nop, 2: Mo ta & Tieu chi AI
  final Set<int> _attemptedSteps = <int>{};
  final Set<String> _touchedFields = <String>{};
  int? _categoryId;
  int _jobType = 1; // 1: SpecificShift, 2: Recurring, 3: Project
  String _salaryType = 'HOURLY';
  bool _urgent = false;
  bool _isRemote = false;
  bool _publishNow = true;
  bool _criterionRequired = true;
  List<int> _recurDays = [];

  double? _latitude;
  double? _longitude;
  bool _isMapVerified = false;
  String _locationOrigin = 'GeocodedAddress';
  bool _isGeocodeFallback = false;
  bool _geocoding = false;
  String _lastAddressTrimmed = '';

  AutovalidateMode _fieldValidateMode(String fieldKey, int step) {
    return (_touchedFields.contains(fieldKey) || _attemptedSteps.contains(step))
        ? AutovalidateMode.always
        : AutovalidateMode.disabled;
  }

  void _markTouched(String fieldKey) {
    if (!_touchedFields.contains(fieldKey)) {
      setState(() => _touchedFields.add(fieldKey));
    }
  }

  final List<Map<String, dynamic>> _shifts = [];
  final List<Map<String, dynamic>> _recurringShifts = [];
  final List<Map<String, dynamic>> _criteria = [];
  int? _editingShiftIndex;
  int? _editingRecurringIndex;

  File? _coverImageFile;
  String? _existingCoverImageUrl;
  bool _removeExistingCover = false;

  bool get _isEditing => widget.editingJob != null;
  bool get _isOpenEditing =>
      _isEditing && widget.editingJob!.status.toUpperCase() == 'OPEN';
  bool get _hasApplications =>
      _isEditing && widget.editingJob!.totalApplications > 0;
  bool get _isRestrictedChangesRequested =>
      _isOpenEditing &&
      _hasApplications &&
      widget.editingJob?.managerModerationStatus == 'CHANGES_REQUESTED';

  static DateTime _vnNow() =>
      DateTime.now().toUtc().add(const Duration(hours: 7));

  static DateTime _vnToday() {
    final vn = _vnNow();
    return DateTime(vn.year, vn.month, vn.day);
  }

  static DateTime? _firstRecurringDate(
    DateTime start,
    DateTime end,
    List<int> daysOfWeek,
  ) {
    if (daysOfWeek.isEmpty || end.isBefore(start)) return null;
    final daySet = daysOfWeek.toSet();
    final diffDays = end.difference(start).inDays;
    final limit = diffDays >= 6 ? 6 : diffDays;
    for (int i = 0; i <= limit; i++) {
      final candidate = start.add(Duration(days: i));
      if (daySet.contains(candidate.weekday)) {
        return DateTime(candidate.year, candidate.month, candidate.day);
      }
    }
    return null;
  }

  static bool _rangeContainsAnyWeekday(
    DateTime start,
    DateTime end,
    List<int> daysOfWeek,
  ) =>
      _firstRecurringDate(start, end, daysOfWeek) != null;

  bool _areDuplicateRecurringGroups(
    Map<String, dynamic> a,
    Map<String, dynamic> b,
  ) {
    final aStart = DateTime.tryParse((a['startDate'] ?? '').toString());
    final aEnd = DateTime.tryParse((a['endDate'] ?? '').toString());
    final bStart = DateTime.tryParse((b['startDate'] ?? '').toString());
    final bEnd = DateTime.tryParse((b['endDate'] ?? '').toString());
    if (aStart == null || aEnd == null || bStart == null || bEnd == null) {
      return false;
    }
    if (aStart.isAfter(bEnd) || bStart.isAfter(aEnd)) return false;
    if (_shortHHmm((a['startTime'] ?? '').toString()) !=
            _shortHHmm((b['startTime'] ?? '').toString()) ||
        _shortHHmm((a['endTime'] ?? '').toString()) !=
            _shortHHmm((b['endTime'] ?? '').toString())) {
      return false;
    }
    final daysA = _parseDaysOfWeek((a['daysOfWeek'] ?? '').toString()).join(',');
    final daysB = _parseDaysOfWeek((b['daysOfWeek'] ?? '').toString()).join(',');
    return daysA.isNotEmpty && daysA == daysB;
  }

  static List<int> _parseDaysOfWeek(String raw) {
    final days = raw
        .replaceAll('[', '')
        .replaceAll(']', '')
        .split(',')
        .map((e) => int.tryParse(e.trim()))
        .whereType<int>()
        .map((d) => d == 0 ? 7 : d)
        .where((d) => d >= 1 && d <= 7)
        .toSet()
        .toList()
      ..sort();
    return days;
  }

  static String _toIsoDate(DateTime dt) =>
      '${dt.year.toString().padLeft(4, '0')}-${dt.month.toString().padLeft(2, '0')}-${dt.day.toString().padLeft(2, '0')}';

  static String _formatDisplayDate(String iso) {
    final parts = iso.split('-');
    if (parts.length == 3) {
      return '${parts[2]}/${parts[1]}/${parts[0]}';
    }
    return iso;
  }

  static String _normalizeSalaryTypeKey(String? raw) {
    final s = (raw ?? 'HOURLY').trim().toUpperCase();
    const valid = {'HOURLY', 'SHIFT', 'DAILY', 'MONTHLY', 'PROJECT'};
    return valid.contains(s) ? s : 'HOURLY';
  }

  static List<Map<String, String>> _salaryOptionsForJobType(int jobType) {
    if (jobType == 3) {
      return const [
        {'value': 'PROJECT', 'label': '/ dự án'},
      ];
    }
    if (jobType == 2) {
      return const [
        {'value': 'HOURLY', 'label': '/ giờ'},
        {'value': 'SHIFT', 'label': '/ ca'},
        {'value': 'DAILY', 'label': '/ ngày'},
        {'value': 'MONTHLY', 'label': '/ tháng'},
      ];
    }
    return const [
      {'value': 'HOURLY', 'label': '/ giờ'},
      {'value': 'SHIFT', 'label': '/ ca'},
      {'value': 'DAILY', 'label': '/ ngày'},
    ];
  }

  static String _coerceSalaryType(int jobType, String current) {
    final allowed = _salaryOptionsForJobType(jobType).map((e) => e['value']!);
    if (allowed.contains(current)) return current;
    return jobType == 3 ? 'PROJECT' : 'HOURLY';
  }

  static String _normalizeTimeHHmmss(String raw) {
    final parts = raw.trim().split(':');
    final hh = (parts.isNotEmpty ? int.tryParse(parts[0]) : null) ?? 8;
    final mm = (parts.length > 1 ? int.tryParse(parts[1]) : null) ?? 0;
    return '${hh.clamp(0, 23).toString().padLeft(2, '0')}:${mm.clamp(0, 59).toString().padLeft(2, '0')}:00';
  }

  static String _shortHHmm(String raw) {
    final full = _normalizeTimeHHmmss(raw);
    return full.substring(0, 5);
  }

  static int _durationMinutes(String startHHmm, String endHHmm) {
    final sp = _shortHHmm(startHHmm).split(':');
    final ep = _shortHHmm(endHHmm).split(':');
    final startMin = int.parse(sp[0]) * 60 + int.parse(sp[1]);
    var endMin = int.parse(ep[0]) * 60 + int.parse(ep[1]);
    if (endMin <= startMin) endMin += 24 * 60;
    return endMin - startMin;
  }

  static String _formatDurationVi(int totalMinutes) {
    final h = totalMinutes ~/ 60;
    final m = totalMinutes % 60;
    if (h > 0 && m > 0) return '$h tiếng $m phút';
    if (h > 0) return '$h tiếng';
    return '$m phút';
  }

  Widget _buildShiftDurationPreview() {
    if (_shiftStartController.text.trim().isEmpty ||
        _shiftEndController.text.trim().isEmpty) {
      return const SizedBox.shrink();
    }
    final s = _shortHHmm(_shiftStartController.text);
    final e = _shortHHmm(_shiftEndController.text);
    final sp = s.split(':');
    final ep = e.split(':');
    final startMin = int.parse(sp[0]) * 60 + int.parse(sp[1]);
    final endMin = int.parse(ep[0]) * 60 + int.parse(ep[1]);

    if (startMin == endMin) {
      return Container(
        margin: const EdgeInsets.only(top: 8),
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
        decoration: BoxDecoration(
          color: AppColors.warningLight,
          borderRadius: BorderRadius.circular(10),
        ),
        child: const Text(
          '⚠️ Giờ bắt đầu và giờ kết thúc không được trùng nhau.',
          style: TextStyle(
            fontSize: 12,
            fontWeight: FontWeight.w600,
            color: AppColors.navy,
          ),
        ),
      );
    }

    final mins = _durationMinutes(s, e);
    final durLabel = _formatDurationVi(mins);
    final isOvernight = endMin < startMin;
    final isInvalid = mins < 60 || mins > 600;

    return Container(
      margin: const EdgeInsets.only(top: 8),
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
      decoration: BoxDecoration(
        color: isInvalid
            ? AppColors.warningLight
            : isOvernight
                ? AppColors.sky.withValues(alpha: 0.65)
                : AppColors.successLight,
        borderRadius: BorderRadius.circular(10),
      ),
      child: Text(
        isInvalid
            ? '⚠️ Khung giờ 24h: $s → $e${isOvernight ? " hôm sau" : ""} ($durLabel — cần từ 1 đến 10 tiếng/ca).'
            : isOvernight
                ? '🌙 Ca qua đêm (24h): $s → $e sáng hôm sau ($durLabel)'
                : '⏱ Khung giờ 24h: $s → $e (Thời lượng: $durLabel)',
        style: TextStyle(
          fontSize: 12,
          fontWeight: FontWeight.w600,
          color: isInvalid
              ? AppColors.navy
              : isOvernight
                  ? AppColors.primary
                  : AppColors.success,
        ),
      ),
    );
  }

  @override
  void initState() {
    super.initState();
    final job = widget.editingJob;
    if (job != null) {
      _existingCoverImageUrl = job.coverImageUrl;
      _titleController.text = job.title;
      _descriptionController.text = job.description;
      _requirementsController.text = job.requirements ?? '';
      _addressController.text = job.address;
      _lastAddressTrimmed = job.address.trim();
      _locationOrigin = 'Unchanged';
      _isGeocodeFallback = false;
      if (job.latitude != null &&
          job.longitude != null &&
          (job.latitude != 0 || job.longitude != 0)) {
        final srcUpper = (job.locationSource ?? '').trim().toUpperCase();
        _latitude = job.latitude;
        _longitude = job.longitude;
        _isMapVerified = srcUpper == 'RECRUITER_CONFIRMED_PIN' ||
            srcUpper == 'RECRUITERCONFIRMEDPIN';
        _isGeocodeFallback = srcUpper == 'FALLBACK_COORDINATE' ||
            srcUpper == 'FALLBACKCOORDINATE';
      }
      if (job.salary != null) {
        _salaryController.text = job.salary!.toStringAsFixed(0);
      }
      _vacanciesController.text = '${job.vacancies < 1 ? 1 : job.vacancies}';
      _categoryId = job.categoryId;
      _jobType = job.jobType;
      _salaryType = _coerceSalaryType(
        _jobType,
        _normalizeSalaryTypeKey(job.salaryType),
      );
      _urgent = job.urgent;
      _isRemote = job.isRemote;
      _publishNow = job.status.toUpperCase() == 'OPEN';
      if (job.deadline != null && job.deadline!.isNotEmpty) {
        final dl = DateFormatter.tryParseLocal(job.deadline);
        if (dl != null) {
          _deadlineController.text = _toIsoDate(dl);
          _deadlineTimeController.text =
              '${dl.hour.toString().padLeft(2, '0')}:${dl.minute.toString().padLeft(2, '0')}';
        } else {
          _deadlineController.text = job.deadline!.split('T').first;
        }
      }
      if (job.expiredAtUtc != null && job.expiredAtUtc!.isNotEmpty) {
        final exp = DateFormatter.tryParseLocal(job.expiredAtUtc);
        if (exp != null) {
          _expiredDateController.text = _toIsoDate(exp);
          _expiredTimeController.text =
              '${exp.hour.toString().padLeft(2, '0')}:${exp.minute.toString().padLeft(2, '0')}';
        }
      }
      for (final s in job.shifts) {
        _shifts.add({
          'id': s.id,
          'workDate': s.workDate.split('T').first,
          'startTime': _normalizeTimeHHmmss(s.startTime),
          'endTime': _normalizeTimeHHmmss(s.endTime),
          'vacancies': s.vacancies < 1 ? 1 : s.vacancies,
        });
      }
      if (job.shifts.isNotEmpty) {
        final first = job.shifts.first;
        if (job.expiredAtUtc == null || job.expiredAtUtc!.isEmpty) {
          final firstStart = _parseLocalDateTime(
            first.workDate.split('T').first,
            _shortHHmm(first.startTime),
          );
          if (firstStart != null && firstStart.isAfter(DateTime.now())) {
            final safeExp = firstStart.subtract(const Duration(minutes: 1));
            _expiredDateController.text = _toIsoDate(safeExp);
            _expiredTimeController.text =
                '${safeExp.hour.toString().padLeft(2, '0')}:${safeExp.minute.toString().padLeft(2, '0')}';
          }
        }
      }
      for (final r in job.recurringShifts) {
        _recurringShifts.add({
          'id': r.id,
          'shiftName': r.shiftName,
          'daysOfWeek': r.daysOfWeek,
          'startTime': _normalizeTimeHHmmss(r.startTime),
          'endTime': _normalizeTimeHHmmss(r.endTime),
          'startDate': r.startDate.split('T').first,
          'endDate': r.endDate.split('T').first,
          'vacancies': r.vacancies < 1 ? 1 : r.vacancies,
        });
      }
      if (job.recurringShifts.isNotEmpty) {
        // Không pre-fill nhóm ca cũ lên form thêm mới để tránh hiểu lầm đang sửa trực tiếp;
        // người dùng bấm nút Sửa (✏️) trên từng nhóm ca để chỉnh sửa.
        _recurDays = [];
      }
      for (final c in job.candidateCriteria) {
        _criteria.add({
          'id': c.id,
          'criterionName': c.criterionName,
          'criterionValue': c.criterionValue,
          'isRequired': c.isRequired,
        });
      }
    }

    for (final ctrl in [
      _titleController,
      _addressController,
      _salaryController,
      _descriptionController,
      _requirementsController,
      _vacanciesController,
    ]) {
      ctrl.addListener(_onFieldTextChanged);
    }

    WidgetsBinding.instance.addPostFrameCallback((_) async {
      final rec = context.read<RecruiterProvider>();
      await Future.wait([
        rec.fetchCategories(),
        if (rec.quota == null) rec.fetchDashboard(),
        if (rec.profile == null) rec.fetchRecruiterProfile(),
      ]);
      if (mounted && rec.categories.isNotEmpty && _categoryId == null) {
        setState(() => _categoryId = rec.categories.first.categoryId);
      }
    });
  }

  void _onFieldTextChanged() {
    if (mounted) setState(() {});
  }

  @override
  void dispose() {
    for (final ctrl in [
      _titleController,
      _addressController,
      _salaryController,
      _descriptionController,
      _requirementsController,
      _vacanciesController,
    ]) {
      ctrl.removeListener(_onFieldTextChanged);
    }
    _scrollController.dispose();
    _titleController.dispose();
    _addressController.dispose();
    _salaryController.dispose();
    _descriptionController.dispose();
    _requirementsController.dispose();
    _vacanciesController.dispose();
    _criterionNameController.dispose();
    _criterionValController.dispose();
    _recurShiftNameController.dispose();
    _shiftDateController.dispose();
    _recurEndDateController.dispose();
    _shiftStartController.dispose();
    _shiftEndController.dispose();
    _deadlineController.dispose();
    _deadlineTimeController.dispose();
    _expiredDateController.dispose();
    _expiredTimeController.dispose();
    super.dispose();
  }

  Future<void> _pickDate(
    TextEditingController controller, {
    DateTime? firstDate,
    int defaultDaysFromToday = 1,
  }) async {
    final now = DateTime.now();
    final today = DateTime(now.year, now.month, now.day);
    final initial = DateTime.tryParse(controller.text.trim()) ??
        today.add(Duration(days: defaultDaysFromToday));
    final minDate = firstDate ?? today;
    final safeInitial = initial.isBefore(minDate) ? minDate : initial;

    final picked = await showDatePicker(
      context: context,
      initialDate: safeInitial,
      firstDate: minDate,
      lastDate: DateTime(now.year + 2, 12, 31),
    );
    if (picked != null && mounted) {
      setState(() {
        controller.text = _toIsoDate(picked);
        if (controller == _expiredDateController &&
            _expiredTimeController.text.trim().isEmpty) {
          _expiredTimeController.text = '23:59';
        } else if (controller == _deadlineController &&
            _deadlineTimeController.text.trim().isEmpty) {
          _deadlineTimeController.text = '23:59';
        }
      });
    }
  }

  Future<void> _pickTime(
    TextEditingController controller, {
    TimeOfDay defaultTime = const TimeOfDay(hour: 8, minute: 0),
  }) async {
    final raw = controller.text.trim();
    final TimeOfDay initial;
    if (raw.isEmpty) {
      initial = defaultTime;
    } else {
      final parts = _shortHHmm(raw).split(':');
      initial = TimeOfDay(
        hour: int.tryParse(parts[0]) ?? defaultTime.hour,
        minute: int.tryParse(parts[1]) ?? defaultTime.minute,
      );
    }
    final picked = await showTimePicker(
      context: context,
      initialTime: initial,
      builder: (context, child) {
        return MediaQuery(
          data: MediaQuery.of(context).copyWith(alwaysUse24HourFormat: true),
          child: child!,
        );
      },
    );
    if (picked != null && mounted) {
      setState(() {
        controller.text =
            '${picked.hour.toString().padLeft(2, '0')}:${picked.minute.toString().padLeft(2, '0')}';
      });
    }
  }

  Future<void> _useCompanyAddress() async {
    final rec = context.read<RecruiterProvider>();
    final companyAddr = rec.profile?.companyAddress?.trim() ?? '';
    if (companyAddr.isEmpty) {
      _showNotice('Hồ sơ của bạn chưa có địa chỉ. Vui lòng cập nhật ở mục Tài khoản.');
      return;
    }
    setState(() {
      _addressController.text = companyAddr;
      _lastAddressTrimmed = companyAddr.trim();
      _touchedFields.add('address');
      _latitude = null;
      _longitude = null;
      _isMapVerified = false;
      _locationOrigin = 'GeocodedAddress';
      _isGeocodeFallback = false;
      _geocoding = true;
    });
    final geo = await rec.geocodeAddress(companyAddr);
    if (!mounted) return;
    setState(() {
      _geocoding = false;
      if (geo != null && geo.isFallback) {
        _latitude = null;
        _longitude = null;
        _isMapVerified = false;
        _isGeocodeFallback = true;
        _locationOrigin = 'FallbackCoordinate';
      } else if (geo != null) {
        _latitude = geo.latitude;
        _longitude = geo.longitude;
        _isMapVerified = false;
        _isGeocodeFallback = false;
        _locationOrigin = 'GeocodedAddress';
      }
    });
    _showNotice(
      geo == null
          ? 'Đã lấy địa chỉ trong hồ sơ.'
          : (geo.isFallback
              ? 'Đã lấy địa chỉ trong hồ sơ nhưng chưa định vị tự động được. Vui lòng bấm "Chọn trên bản đồ" để chấm vị trí!'
              : 'Đã lấy địa chỉ trong hồ sơ & ước tính tọa độ. Bạn nên kiểm tra lại trên bản đồ!'),
      color: (geo != null && geo.isFallback)
          ? AppColors.warning
          : AppColors.success,
    );
  }

  Future<void> _pickOnMap() async {
    final rec = context.read<RecruiterProvider>();
    double initLat = (!_isGeocodeFallback && _latitude != null)
        ? _latitude!
        : 21.0285;
    double initLng = (!_isGeocodeFallback && _longitude != null)
        ? _longitude!
        : 105.8542;

    if ((_latitude == null || _longitude == null || _isGeocodeFallback) &&
        _addressController.text.trim().length >= 5) {
      setState(() => _geocoding = true);
      final geo = await rec.geocodeAddress(_addressController.text.trim());
      if (!mounted) return;
      setState(() => _geocoding = false);
      if (geo != null && !geo.isFallback) {
        initLat = geo.latitude;
        initLng = geo.longitude;
      }
    }

    LatLng selected = LatLng(initLat, initLng);
    final mapController = MapController();
    final searchCtrl =
        TextEditingController(text: _addressController.text.trim());
    bool locatingInSheet = false;
    bool searchingInSheet = false;
    bool reverseGeocodingInSheet = false;
    int reverseRequestSeq = 0;
    bool useGoogleMaps = true;
    String? searchedAddress;
    String? searchError;

    final result =
        await showModalBottomSheet<({LatLng point, String? address})>(
      context: context,
      isScrollControlled: true,
      enableDrag: false,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
      ),
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setModalState) {
          Future<void> runReverseGeocode(LatLng point) async {
            final reqId = ++reverseRequestSeq;
            setModalState(() {
              reverseGeocodingInSheet = true;
              searchedAddress = null;
              searchError = null;
            });
            final addr =
                await rec.reverseGeocode(point.latitude, point.longitude);
            if (!ctx.mounted || reqId != reverseRequestSeq) return;
            setModalState(() {
              reverseGeocodingInSheet = false;
              if (addr != null && addr.isNotEmpty) {
                searchedAddress = addr;
                searchCtrl.text = addr;
              }
            });
          }

          Future<void> runMapSearch() async {
            final q = searchCtrl.text.trim();
            if (q.length < 3) {
              setModalState(
                () => searchError = 'Nhập ít nhất 3 ký tự để tìm địa chỉ.',
              );
              return;
            }
            FocusScope.of(ctx).unfocus();
            reverseRequestSeq++;
            setModalState(() {
              searchingInSheet = true;
              reverseGeocodingInSheet = false;
              searchError = null;
            });
            final geo = await rec.geocodeAddress(q);
            if (!ctx.mounted) return;
            setModalState(() {
              searchingInSheet = false;
              if (geo != null && !geo.isFallback) {
                selected = LatLng(geo.latitude, geo.longitude);
                searchedAddress =
                    (geo.formattedAddress?.trim().isNotEmpty == true)
                        ? geo.formattedAddress!.trim()
                        : q;
                mapController.move(selected, 16);
              } else {
                searchError =
                    'Không tìm thấy địa chỉ này. Hãy thêm quận/thành phố hoặc chạm trực tiếp lên bản đồ.';
              }
            });
          }

          return SafeArea(
            child: Padding(
              padding: EdgeInsets.only(
                bottom: MediaQuery.viewInsetsOf(ctx).bottom,
              ),
              child: SizedBox(
                height: MediaQuery.sizeOf(ctx).height * 0.82,
                child: Column(
                  children: [
                    Padding(
                      padding: const EdgeInsets.fromLTRB(16, 12, 8, 6),
                      child: Row(
                        children: [
                          const Icon(Icons.location_on_rounded,
                              color: AppColors.primary, size: 20),
                          const SizedBox(width: 8),
                          const Expanded(
                            child: Text(
                              'Chạm bản đồ để ghim nơi làm việc',
                              style: TextStyle(
                                fontSize: 15.5,
                                fontWeight: FontWeight.w800,
                                color: AppColors.navy,
                              ),
                            ),
                          ),
                          IconButton(
                            onPressed: () => Navigator.pop(ctx),
                            icon: const Icon(Icons.close),
                          ),
                        ],
                      ),
                    ),
                    // Thanh tìm kiếm địa chỉ ngay trong popup bản đồ
                    Padding(
                      padding: const EdgeInsets.fromLTRB(16, 0, 16, 6),
                      child: Row(
                        children: [
                          Expanded(
                            child: TextField(
                              controller: searchCtrl,
                              textInputAction: TextInputAction.search,
                              onSubmitted: (_) => runMapSearch(),
                              style: const TextStyle(fontSize: 13.5),
                              decoration: InputDecoration(
                                hintText: 'Tìm địa chỉ, tòa nhà, đường...',
                                hintStyle: const TextStyle(
                                  fontSize: 13,
                                  color: AppColors.textMuted,
                                ),
                                prefixIcon: const Icon(
                                  Icons.search_rounded,
                                  size: 19,
                                  color: AppColors.textSecondary,
                                ),
                                suffixIcon: searchCtrl.text.isNotEmpty
                                    ? IconButton(
                                        tooltip: 'Xóa',
                                        icon: const Icon(Icons.clear_rounded,
                                            size: 17),
                                        onPressed: () {
                                          searchCtrl.clear();
                                          setModalState(() {
                                            searchError = null;
                                          });
                                        },
                                      )
                                    : null,
                                isDense: true,
                                filled: true,
                                fillColor: AppColors.snow,
                                contentPadding: const EdgeInsets.symmetric(
                                    horizontal: 10, vertical: 10),
                                border: OutlineInputBorder(
                                  borderRadius: BorderRadius.circular(12),
                                  borderSide: const BorderSide(
                                      color: RecruiterPalette.border),
                                ),
                                enabledBorder: OutlineInputBorder(
                                  borderRadius: BorderRadius.circular(12),
                                  borderSide: const BorderSide(
                                      color: RecruiterPalette.border),
                                ),
                                focusedBorder: OutlineInputBorder(
                                  borderRadius: BorderRadius.circular(12),
                                  borderSide: const BorderSide(
                                      color: RecruiterPalette.brand,
                                      width: 1.5),
                                ),
                              ),
                              onChanged: (_) => setModalState(() {}),
                            ),
                          ),
                          const SizedBox(width: 8),
                          FilledButton(
                            onPressed: searchingInSheet ? null : runMapSearch,
                            style: FilledButton.styleFrom(
                              backgroundColor: RecruiterPalette.brand,
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 14, vertical: 11),
                              shape: RoundedRectangleBorder(
                                borderRadius: BorderRadius.circular(12),
                              ),
                            ),
                            child: searchingInSheet
                                ? const SizedBox(
                                    width: 16,
                                    height: 16,
                                    child: CircularProgressIndicator(
                                      strokeWidth: 2,
                                      color: Colors.white,
                                    ),
                                  )
                                : const Text(
                                    'Tìm',
                                    style: TextStyle(
                                      fontSize: 13,
                                      fontWeight: FontWeight.w700,
                                    ),
                                  ),
                          ),
                        ],
                      ),
                    ),
                    if (searchError != null)
                      Padding(
                        padding: const EdgeInsets.fromLTRB(16, 0, 16, 6),
                        child: Align(
                          alignment: Alignment.centerLeft,
                          child: Text(
                            searchError!,
                            style: const TextStyle(
                              fontSize: 12,
                              color: AppColors.error,
                              fontWeight: FontWeight.w500,
                            ),
                          ),
                        ),
                      )
                    else if (reverseGeocodingInSheet)
                      const Padding(
                        padding: EdgeInsets.fromLTRB(16, 0, 16, 6),
                        child: Row(
                          children: [
                            SizedBox(
                              width: 12,
                              height: 12,
                              child: CircularProgressIndicator(strokeWidth: 2),
                            ),
                            SizedBox(width: 6),
                            Text(
                              'Đang tra cứu địa chỉ từ tọa độ...',
                              style: TextStyle(
                                fontSize: 12,
                                color: AppColors.textSecondary,
                                fontWeight: FontWeight.w500,
                              ),
                            ),
                          ],
                        ),
                      )
                    else if (searchedAddress != null)
                      Padding(
                        padding: const EdgeInsets.fromLTRB(16, 0, 16, 6),
                        child: Row(
                          children: [
                            const Icon(Icons.check_circle_rounded,
                                size: 14, color: AppColors.success),
                            const SizedBox(width: 5),
                            Expanded(
                              child: Text(
                                searchedAddress!,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: const TextStyle(
                                  fontSize: 12,
                                  color: AppColors.success,
                                  fontWeight: FontWeight.w600,
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),
                    Padding(
                      padding: const EdgeInsets.fromLTRB(16, 0, 16, 6),
                      child: Row(
                        children: [
                          Expanded(
                            child: Text(
                              'Tọa độ: ${selected.latitude.toStringAsFixed(5)}, ${selected.longitude.toStringAsFixed(5)}',
                              style: const TextStyle(
                                fontSize: 12.5,
                                color: AppColors.textSecondary,
                                fontWeight: FontWeight.w600,
                              ),
                            ),
                          ),
                          TextButton.icon(
                            onPressed: locatingInSheet
                                ? null
                                : () async {
                                    setModalState(
                                        () => locatingInSheet = true);
                                    final pos = await LocationService()
                                        .getCurrentPosition();
                                    if (!ctx.mounted) return;
                                    setModalState(() {
                                      locatingInSheet = false;
                                      if (pos != null) {
                                        selected =
                                            LatLng(pos.latitude, pos.longitude);
                                        mapController.move(selected, 16);
                                      }
                                    });
                                    if (pos != null) {
                                      runReverseGeocode(
                                          LatLng(pos.latitude, pos.longitude));
                                    }
                                  },
                            icon: locatingInSheet
                                ? const SizedBox(
                                    width: 14,
                                    height: 14,
                                    child: CircularProgressIndicator(
                                        strokeWidth: 2),
                                  )
                                : const Icon(Icons.my_location_rounded,
                                    size: 16),
                            label: const Text('GPS của tôi',
                                style: TextStyle(fontSize: 12)),
                          ),
                        ],
                      ),
                    ),
                    Expanded(
                      child: Stack(
                        children: [
                          FlutterMap(
                            mapController: mapController,
                            options: MapOptions(
                              initialCenter: selected,
                              initialZoom: 15,
                              minZoom: 4,
                              maxZoom: 19,
                              onTap: (_, point) {
                                setModalState(() => selected = point);
                                runReverseGeocode(point);
                              },
                            ),
                            children: [
                              if (useGoogleMaps)
                                TileLayer(
                                  key: const ValueKey('google_maps_tiles'),
                                  urlTemplate:
                                      'https://mt{s}.google.com/vt/lyrs=m&x={x}&y={y}&z={z}',
                                  subdomains: const ['0', '1', '2', '3'],
                                  userAgentPackageName:
                                      'vn.campusjob.mobileapp',
                                )
                              else
                                TileLayer(
                                  key: const ValueKey('trackasia_tiles'),
                                  urlTemplate:
                                      'https://tiles.track-asia.com/raster-tiles/v2/{z}/{x}/{y}.png?key=your-trackasia-api-key',
                                  tileDimension: 512,
                                  zoomOffset: -1,
                                  minNativeZoom: 1,
                                  maxNativeZoom: 16,
                                  userAgentPackageName:
                                      'vn.campusjob.mobileapp',
                                ),
                              MarkerLayer(
                                markers: [
                                  Marker(
                                    point: selected,
                                    width: 44,
                                    height: 44,
                                    child: const Icon(
                                      Icons.location_pin,
                                      size: 40,
                                      color: AppColors.error,
                                    ),
                                  ),
                                ],
                              ),
                            ],
                          ),
                          // Nút chuyển nhanh Google Maps ↔ TrackAsia (đồng bộ Website)
                          Positioned(
                            top: 10,
                            right: 10,
                            child: Material(
                              color: Colors.white.withValues(alpha: 0.95),
                              elevation: 3,
                              borderRadius: BorderRadius.circular(12),
                              child: Container(
                                padding: const EdgeInsets.all(3),
                                decoration: BoxDecoration(
                                  borderRadius: BorderRadius.circular(12),
                                  border: Border.all(
                                      color: RecruiterPalette.border),
                                ),
                                child: Row(
                                  mainAxisSize: MainAxisSize.min,
                                  children: [
                                    InkWell(
                                      onTap: () => setModalState(
                                          () => useGoogleMaps = true),
                                      borderRadius: BorderRadius.circular(9),
                                      child: Container(
                                        padding: const EdgeInsets.symmetric(
                                            horizontal: 10, vertical: 6),
                                        decoration: BoxDecoration(
                                          color: useGoogleMaps
                                              ? RecruiterPalette.brand
                                              : Colors.transparent,
                                          borderRadius:
                                              BorderRadius.circular(9),
                                        ),
                                        child: Text(
                                          'Google Maps',
                                          style: TextStyle(
                                            fontSize: 11.5,
                                            fontWeight: FontWeight.w700,
                                            color: useGoogleMaps
                                                ? Colors.white
                                                : AppColors.navy,
                                          ),
                                        ),
                                      ),
                                    ),
                                    InkWell(
                                      onTap: () => setModalState(
                                          () => useGoogleMaps = false),
                                      borderRadius: BorderRadius.circular(9),
                                      child: Container(
                                        padding: const EdgeInsets.symmetric(
                                            horizontal: 10, vertical: 6),
                                        decoration: BoxDecoration(
                                          color: !useGoogleMaps
                                              ? RecruiterPalette.brand
                                              : Colors.transparent,
                                          borderRadius:
                                              BorderRadius.circular(9),
                                        ),
                                        child: Text(
                                          'TrackAsia',
                                          style: TextStyle(
                                            fontSize: 11.5,
                                            fontWeight: FontWeight.w700,
                                            color: !useGoogleMaps
                                                ? Colors.white
                                                : AppColors.navy,
                                          ),
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ),
                          ),
                        ],
                      ),
                    ),
                    Padding(
                      padding: const EdgeInsets.all(16),
                      child: SizedBox(
                        width: double.infinity,
                        child: FilledButton.icon(
                          style: FilledButton.styleFrom(
                            backgroundColor: RecruiterPalette.brand,
                            padding: const EdgeInsets.symmetric(vertical: 13),
                          ),
                          onPressed: reverseGeocodingInSheet
                              ? null
                              : () => Navigator.pop(
                                    ctx,
                                    (point: selected, address: searchedAddress),
                                  ),
                          icon: reverseGeocodingInSheet
                              ? const SizedBox(
                                  width: 16,
                                  height: 16,
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2,
                                    color: Colors.white,
                                  ),
                                )
                              : const Icon(Icons.check_circle_outline),
                          label: Text(
                            reverseGeocodingInSheet
                                ? 'Đang xác định địa chỉ...'
                                : 'Xác nhận vị trí trên bản đồ',
                          ),
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ),
          );
        },
      ),
    );
    searchCtrl.dispose();
    mapController.dispose();

    if (result != null && mounted) {
      setState(() {
        _latitude = result.point.latitude;
        _longitude = result.point.longitude;
        _isMapVerified = true;
        _locationOrigin = 'RecruiterConfirmedPin';
        _isGeocodeFallback = false;
        if (result.address != null &&
            result.address!.isNotEmpty &&
            (_addressController.text.trim().isEmpty ||
                result.address != _addressController.text.trim())) {
          _addressController.text = result.address!;
          _lastAddressTrimmed = result.address!.trim();
          _touchedFields.add('address');
        }
      });
      _showNotice('Đã xác thực vị trí nơi làm việc trên bản đồ!',
          color: AppColors.success);
    }
  }


  void _showNotice(String msg, {Color color = AppColors.warning}) {
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(content: Text(msg), backgroundColor: color),
    );
  }

  (DateTime, DateTime)? _shiftInterval(Map<String, dynamic> s) {
    final start = _parseLocalDateTime(
      (s['workDate'] ?? '').toString(),
      (s['startTime'] ?? '08:00').toString(),
    );
    if (start == null) return null;
    final mins = _durationMinutes(
      (s['startTime'] ?? '08:00').toString(),
      (s['endTime'] ?? '12:00').toString(),
    );
    return (start, start.add(Duration(minutes: mins)));
  }

  bool _shiftsOverlap(Map<String, dynamic> a, Map<String, dynamic> b) {
    final ia = _shiftInterval(a);
    final ib = _shiftInterval(b);
    if (ia == null || ib == null) return false;
    return ia.$1.isBefore(ib.$2) && ib.$1.isBefore(ia.$2);
  }

  bool _validateShiftInputs({bool isRecurring = false}) {
    final workDateRaw = _shiftDateController.text.trim();
    final parsedDate = DateTime.tryParse(workDateRaw);
    if (parsedDate == null) {
      _showNotice('Vui lòng chọn ngày làm việc hợp lệ.');
      return false;
    }
    final dateOnly = DateTime(parsedDate.year, parsedDate.month, parsedDate.day);
    final vnToday = _vnToday();
    if (dateOnly.isBefore(vnToday)) {
      _showNotice(
        isRecurring
            ? 'Ngày bắt đầu lịch lặp không được ở trong quá khứ.'
            : 'Ngày làm việc không được ở trong quá khứ.',
      );
      return false;
    }
    if (_shiftStartController.text.trim().isEmpty ||
        _shiftEndController.text.trim().isEmpty) {
      _showNotice('Vui lòng chọn đầy đủ giờ bắt đầu và giờ kết thúc ca.');
      return false;
    }
    if (!isRecurring && dateOnly == vnToday) {
      final vnNow = _vnNow();
      final sp = _shortHHmm(_shiftStartController.text).split(':');
      final startMin = int.parse(sp[0]) * 60 + int.parse(sp[1]);
      final nowMin = vnNow.hour * 60 + vnNow.minute;
      if (startMin <= nowMin) {
        _showNotice(
          'Giờ bắt đầu ca hôm nay đã trôi qua. Vui lòng chọn khung giờ trong tương lai.',
        );
        return false;
      }
    }
    final duration =
        _durationMinutes(_shiftStartController.text, _shiftEndController.text);
    if (duration < 60 || duration > 600) {
      _showNotice('Thời lượng mỗi ca cần từ 1 tiếng đến 10 tiếng.');
      return false;
    }
    final vac = int.tryParse(_vacanciesController.text.trim()) ?? 0;
    if (vac < 1 || vac > 20) {
      _showNotice('Số người cần tuyển mỗi ca phải từ 1 đến 20.');
      return false;
    }
    return true;
  }

  void _startEditShift(int index) {
    if (index < 0 || index >= _shifts.length) return;
    final target = _shifts[index];
    if (_isRestrictedChangesRequested ||
        (_hasApplications && target['id'] != null)) {
      _showNotice('Ca đã có ứng viên nên không thể chỉnh sửa.');
      return;
    }
    setState(() {
      _editingShiftIndex = index;
      _shiftDateController.text = target['workDate'].toString();
      _shiftStartController.text = _shortHHmm(target['startTime'].toString());
      _shiftEndController.text = _shortHHmm(target['endTime'].toString());
      _vacanciesController.text = '${target['vacancies'] ?? 1}';
    });
  }

  void _cancelEditShift() {
    setState(() {
      _editingShiftIndex = null;
      _shiftDateController.clear();
      _shiftStartController.clear();
      _shiftEndController.clear();
      _vacanciesController.clear();
    });
  }

  void _removeShiftAt(int index) {
    if (index < 0 || index >= _shifts.length) return;
    setState(() {
      if (_editingShiftIndex == index) {
        _editingShiftIndex = null;
      } else if (_editingShiftIndex != null && index < _editingShiftIndex!) {
        _editingShiftIndex = _editingShiftIndex! - 1;
      }
      _shifts.removeAt(index);
    });
  }

  void _addShift() {
    final isEditingShift = _editingShiftIndex != null &&
        _editingShiftIndex! >= 0 &&
        _editingShiftIndex! < _shifts.length;
    if (!isEditingShift && _shifts.length >= 10) {
      _showNotice('Mỗi tin chỉ thiết lập tối đa 10 ca làm việc.');
      return;
    }
    if (!_validateShiftInputs()) return;
    final vac = int.tryParse(_vacanciesController.text.trim()) ?? 1;
    final existingId = isEditingShift ? _shifts[_editingShiftIndex!]['id'] : null;
    final candidate = <String, dynamic>{
      'id': ?existingId,
      'workDate': _shiftDateController.text.trim(),
      'startTime': _normalizeTimeHHmmss(_shiftStartController.text),
      'endTime': _normalizeTimeHHmmss(_shiftEndController.text),
      'vacancies': vac.clamp(1, 20),
    };
    for (int i = 0; i < _shifts.length; i++) {
      if (isEditingShift && i == _editingShiftIndex) continue;
      if (_shiftsOverlap(_shifts[i], candidate)) {
        _showNotice('Khung giờ ca này bị trùng hoặc chồng lấn với ca đã thêm.');
        return;
      }
    }
    setState(() {
      if (isEditingShift) {
        _shifts[_editingShiftIndex!] = candidate;
        _editingShiftIndex = null;
      } else {
        _shifts.add(candidate);
      }
    });
    if (isEditingShift) {
      _showNotice('Đã cập nhật ca làm việc.', color: AppColors.success);
    }
  }

  void _startEditRecurringShift(int index) {
    if (index < 0 || index >= _recurringShifts.length) return;
    final target = _recurringShifts[index];
    if (_isRestrictedChangesRequested ||
        (_hasApplications && target['id'] != null)) {
      _showNotice('Nhóm ca đã có ứng viên nên không thể chỉnh sửa.');
      return;
    }
    setState(() {
      _editingRecurringIndex = index;
      _recurShiftNameController.text = (target['shiftName'] ?? '').toString();
      _shiftDateController.text = target['startDate'].toString();
      _recurEndDateController.text = target['endDate'].toString();
      _shiftStartController.text = _shortHHmm(target['startTime'].toString());
      _shiftEndController.text = _shortHHmm(target['endTime'].toString());
      _vacanciesController.text = '${target['vacancies'] ?? 1}';
      _recurDays = _parseDaysOfWeek(target['daysOfWeek'].toString());
    });
  }

  void _cancelEditRecurringShift() {
    setState(() {
      _editingRecurringIndex = null;
      _recurShiftNameController.clear();
      _shiftDateController.clear();
      _recurEndDateController.clear();
      _shiftStartController.clear();
      _shiftEndController.clear();
      _vacanciesController.clear();
      _recurDays = [];
    });
  }

  void _removeRecurringShiftAt(int index) {
    if (index < 0 || index >= _recurringShifts.length) return;
    setState(() {
      if (_editingRecurringIndex == index) {
        _editingRecurringIndex = null;
        _recurShiftNameController.clear();
      } else if (_editingRecurringIndex != null &&
          index < _editingRecurringIndex!) {
        _editingRecurringIndex = _editingRecurringIndex! - 1;
      }
      _recurringShifts.removeAt(index);
    });
  }

  void _addRecurringShift() {
    final isEditingRecur = _editingRecurringIndex != null &&
        _editingRecurringIndex! >= 0 &&
        _editingRecurringIndex! < _recurringShifts.length;
    if (!isEditingRecur && _recurringShifts.length >= 10) {
      _showNotice('Mỗi tin chỉ thiết lập tối đa 10 nhóm ca lặp lại.');
      return;
    }
    if (_recurDays.isEmpty) {
      _showNotice('Vui lòng chọn ít nhất 1 thứ làm việc trong tuần.');
      return;
    }
    if (!_validateShiftInputs(isRecurring: true)) return;
    final start = DateTime.tryParse(_shiftDateController.text.trim());
    final end = DateTime.tryParse(_recurEndDateController.text.trim());
    if (start == null || end == null || end.isBefore(start)) {
      _showNotice('Ngày kết thúc chu kỳ phải sau hoặc bằng ngày bắt đầu.');
      return;
    }
    final firstDate = _firstRecurringDate(start, end, _recurDays);
    if (firstDate == null) {
      _showNotice(
        'Khoảng thời gian từ ngày bắt đầu đến ngày kết thúc không chứa thứ nào đã chọn.',
      );
      return;
    }
    if (firstDate == _vnToday()) {
      final vnNow = _vnNow();
      final sp = _shortHHmm(_shiftStartController.text).split(':');
      final startMin = int.parse(sp[0]) * 60 + int.parse(sp[1]);
      final nowMin = vnNow.hour * 60 + vnNow.minute;
      if (startMin <= nowMin) {
        _showNotice(
          'Buổi làm đầu tiên diễn ra hôm nay nhưng giờ bắt đầu đã trôi qua.',
        );
        return;
      }
    }
    final customName = _recurShiftNameController.text.trim();
    if (customName.length > 100) {
      _showNotice('Tên nhóm ca không được vượt quá 100 ký tự.');
      return;
    }
    final vac = int.tryParse(_vacanciesController.text.trim()) ?? 1;
    final sortedDays = [..._recurDays]..sort();
    final existingId =
        isEditingRecur ? _recurringShifts[_editingRecurringIndex!]['id'] : null;
    final item = <String, dynamic>{
      'id': ?existingId,
      'shiftName': customName.isNotEmpty
          ? customName
          : 'Ca (${_shortHHmm(_shiftStartController.text)}-${_shortHHmm(_shiftEndController.text)})',
      'daysOfWeek': '[${sortedDays.join(',')}]',
      'startTime': _normalizeTimeHHmmss(_shiftStartController.text),
      'endTime': _normalizeTimeHHmmss(_shiftEndController.text),
      'startDate': _shiftDateController.text.trim(),
      'endDate': _recurEndDateController.text.trim(),
      'vacancies': vac.clamp(1, 20),
    };
    for (int i = 0; i < _recurringShifts.length; i++) {
      if (isEditingRecur && i == _editingRecurringIndex) continue;
      if (_areDuplicateRecurringGroups(_recurringShifts[i], item)) {
        _showNotice(
          'Nhóm ca lặp này trùng hệt lịch (thứ, khung giờ và giai đoạn) với nhóm ca đã có.',
        );
        return;
      }
    }
    setState(() {
      if (isEditingRecur) {
        _recurringShifts[_editingRecurringIndex!] = item;
        _editingRecurringIndex = null;
      } else {
        _recurringShifts.add(item);
      }
      _recurShiftNameController.clear();
      _recurDays = [];
    });
    if (isEditingRecur) {
      _showNotice('Đã cập nhật nhóm ca lặp.', color: AppColors.success);
    }
  }

  void _addCriterion() {
    if (_criteria.length >= 5) {
      _showNotice('Mỗi tin tuyển dụng tối đa 5 tiêu chí sàng lọc AI.');
      return;
    }
    final name = _criterionNameController.text.trim();
    final val = _criterionValController.text.trim();
    if (name.length < 2 || name.length > 150) {
      _showNotice('Tên tiêu chí phải từ 2 đến 150 ký tự.');
      return;
    }
    if (val.length < 2 || val.length > 500) {
      _showNotice('Mức yêu cầu phải từ 2 đến 500 ký tự.');
      return;
    }
    final duplicate = _criteria.any(
      (c) => c['criterionName'].toString().trim().toLowerCase() ==
          name.toLowerCase(),
    );
    if (duplicate) {
      _showNotice('Tiêu chí "$name" đã tồn tại trong danh sách.');
      return;
    }
    setState(() {
      _criteria.add({
        'criterionName': name,
        'criterionValue': val,
        'isRequired': _criterionRequired,
      });
      _criterionNameController.clear();
      _criterionValController.clear();
      _criterionRequired = true;
    });
  }

  String? _validateSalary(String? raw) {
    final salary = int.tryParse(raw?.trim() ?? '');
    if (salary == null || salary <= 0) {
      return 'Nhập mức lương hợp lệ (> 0)';
    }
    final bounds = switch (_salaryType) {
      'SHIFT' => (50000, 5000000, '50.000 - 5.000.000 VNĐ/ca'),
      'DAILY' => (100000, 10000000, '100.000 - 10.000.000 VNĐ/ngày'),
      'MONTHLY' => (1000000, 50000000, '1.000.000 - 50.000.000 VNĐ/tháng'),
      'PROJECT' => (50000, 100000000, '50.000 - 100.000.000 VNĐ/dự án'),
      _ => (10000, 1000000, '10.000 - 1.000.000 VNĐ/giờ'),
    };
    if (salary < bounds.$1 || salary > bounds.$2) {
      return 'Mức hợp lệ: ${bounds.$3}';
    }
    return null;
  }

  DateTime? _parseLocalDateTime(String dateText, String timeText) {
    final d = DateTime.tryParse(dateText.trim());
    if (d == null) return null;
    final parts = _shortHHmm(timeText).split(':');
    return DateTime(
      d.year,
      d.month,
      d.day,
      int.parse(parts[0]),
      int.parse(parts[1]),
    );
  }

  bool _isStepComplete(int step) {
    if (step == 0) {
      final t = _titleController.text.trim();
      if (t.length < 5 || t.length > 150) return false;
      if (_categoryId == null) return false;
      if (!_isRestrictedChangesRequested) {
        if (_validateSalary(_salaryController.text) != null) return false;
        if (!_isRemote) {
          final addr = _addressController.text.trim();
          if (addr.length < 5 || addr.length > 255) return false;
        }
      }
      return true;
    }
    if (step == 1) {
      if (_jobType == 1 && _editingShiftIndex != null) return false;
      if (_jobType == 2 && _editingRecurringIndex != null) return false;
      if (_isRestrictedChangesRequested) return true;
      final expiredAt = _parseLocalDateTime(
        _expiredDateController.text,
        _expiredTimeController.text.trim().isEmpty
            ? '23:59'
            : _expiredTimeController.text,
      );
      final now = DateTime.now();
      if (expiredAt == null || !expiredAt.isAfter(now)) return false;
      if (_jobType == 1) {
        if (_shifts.isEmpty) {
          final wd = DateTime.tryParse(_shiftDateController.text.trim());
          final vac = int.tryParse(_vacanciesController.text.trim()) ?? 0;
          if (wd == null ||
              _shiftStartController.text.trim().isEmpty ||
              _shiftEndController.text.trim().isEmpty ||
              vac < 1 ||
              vac > 20) {
            return false;
          }
          final mins = _durationMinutes(
              _shiftStartController.text, _shiftEndController.text);
          if (mins < 60 || mins > 600) return false;
        }
      } else if (_jobType == 2) {
        if (_recurringShifts.isEmpty) {
          final s = DateTime.tryParse(_shiftDateController.text.trim());
          final e = DateTime.tryParse(_recurEndDateController.text.trim());
          final vac = int.tryParse(_vacanciesController.text.trim()) ?? 0;
          if (s == null ||
              e == null ||
              e.isBefore(s) ||
              _recurDays.isEmpty ||
              _shiftStartController.text.trim().isEmpty ||
              _shiftEndController.text.trim().isEmpty ||
              vac < 1 ||
              vac > 20 ||
              !_rangeContainsAnyWeekday(s, e, _recurDays)) {
            return false;
          }
        }
      } else {
        final vac = int.tryParse(_vacanciesController.text.trim()) ?? 0;
        final dl = _parseLocalDateTime(
          _deadlineController.text,
          _deadlineTimeController.text.trim().isEmpty
              ? '23:59'
              : _deadlineTimeController.text,
        );
        if (vac < 1 || vac > 20 || dl == null || !dl.isAfter(expiredAt)) {
          return false;
        }
      }
      return true;
    }
    final desc = _descriptionController.text.trim();
    if (desc.length < 10 || desc.length > 2000) return false;
    if (_requirementsController.text.trim().length > 2000) return false;
    return true;
  }

  void _goToStep(int step) {
    final target = step.clamp(0, 2);
    if (target == _currentStep) return;
    setState(() => _currentStep = target);
    if (_scrollController.hasClients) {
      _scrollController.animateTo(
        0,
        duration: const Duration(milliseconds: 220),
        curve: Curves.easeOut,
      );
    }
  }

  bool _validateStep0() {
    final t = _titleController.text.trim();
    if (t.isEmpty) {
      _showNotice('Vui lòng nhập tiêu đề công việc.');
      return false;
    }
    if (t.length < 5 || t.length > 150) {
      _showNotice('Tiêu đề công việc cần từ 5 đến 150 ký tự.');
      return false;
    }
    if (_categoryId == null) {
      _showNotice('Vui lòng chọn ngành nghề.');
      return false;
    }
    if (!_isRestrictedChangesRequested) {
      final salaryErr = _validateSalary(_salaryController.text);
      if (salaryErr != null) {
        _showNotice(salaryErr);
        return false;
      }
      if (!_isRemote) {
        final addr = _addressController.text.trim();
        if (addr.isEmpty) {
          _showNotice('Vui lòng nhập địa điểm làm việc.');
          return false;
        }
        if (addr.length < 5 || addr.length > 255) {
          _showNotice('Địa chỉ làm việc cần từ 5 đến 255 ký tự.');
          return false;
        }
      }
    }
    return true;
  }

  bool _validateStep1() {
    if (_jobType == 1 && _editingShiftIndex != null) {
      _showNotice(
        'Bạn đang sửa dở Ca ${_editingShiftIndex! + 1}. Vui lòng bấm "Lưu thay đổi ca" hoặc "Hủy" trước.',
      );
      return false;
    }
    if (_jobType == 2 && _editingRecurringIndex != null) {
      _showNotice(
        'Bạn đang sửa dở nhóm ca #${_editingRecurringIndex! + 1}. Vui lòng bấm "Lưu thay đổi nhóm ca" hoặc "Hủy" trước.',
      );
      return false;
    }
    if (_isRestrictedChangesRequested) return true;

    final expiredAt = _parseLocalDateTime(
      _expiredDateController.text,
      _expiredTimeController.text.trim().isEmpty
          ? '23:59'
          : _expiredTimeController.text,
    );
    final now = DateTime.now();
    if (expiredAt == null || !expiredAt.isAfter(now)) {
      _showNotice('Vui lòng chọn hạn đóng nhận hồ sơ ở trong tương lai.');
      return false;
    }
    final lifetimeAnchor = (_isOpenEditing &&
            widget.editingJob?.createdAtUtc.isNotEmpty == true)
        ? (DateFormatter.tryParseLocal(widget.editingJob!.createdAtUtc) ?? now)
        : now;
    if (expiredAt.isAfter(lifetimeAnchor.add(const Duration(days: 60)))) {
      _showNotice(
        _isOpenEditing
            ? 'Hạn nhận hồ sơ không được vượt quá 60 ngày kể từ ngày tạo tin.'
            : 'Hạn nhận hồ sơ không được vượt quá 60 ngày kể từ hôm nay.',
      );
      return false;
    }

    if (_jobType == 1 && _shifts.isEmpty && !_validateShiftInputs()) {
      return false;
    }
    if (_jobType == 2 && _recurringShifts.isEmpty) {
      if (_recurDays.isEmpty) {
        _showNotice('Vui lòng chọn ít nhất 1 thứ làm việc trong tuần.');
        return false;
      }
      if (!_validateShiftInputs(isRecurring: true)) return false;
      final start = DateTime.tryParse(_shiftDateController.text.trim());
      final end = DateTime.tryParse(_recurEndDateController.text.trim());
      if (start == null || end == null || end.isBefore(start)) {
        _showNotice('Ngày kết thúc chu kỳ phải sau hoặc bằng ngày bắt đầu.');
        return false;
      }
      if (!_rangeContainsAnyWeekday(start, end, _recurDays)) {
        _showNotice(
          'Khoảng thời gian từ ngày bắt đầu đến ngày kết thúc không chứa thứ nào đã chọn.',
        );
        return false;
      }
    }
    if (_jobType == 3) {
      final vac = int.tryParse(_vacanciesController.text.trim()) ?? 0;
      if (vac < 1 || vac > 20) {
        _showNotice('Số người cần tuyển phải từ 1 đến 20.');
        return false;
      }
      final resolvedDeadline = _parseLocalDateTime(
        _deadlineController.text,
        _deadlineTimeController.text.trim().isEmpty
            ? '23:59'
            : _deadlineTimeController.text,
      );
      if (resolvedDeadline == null ||
          !resolvedDeadline.isAfter(now) ||
          !resolvedDeadline.isAfter(expiredAt)) {
        _showNotice(
          'Hạn bàn giao dự án phải ở trong tương lai và sau hạn đóng nhận hồ sơ.',
        );
        return false;
      }
    }
    return true;
  }

  bool _validateStep2() {
    final desc = _descriptionController.text.trim();
    if (desc.length < 10) {
      _showNotice('Mô tả công việc cần ít nhất 10 ký tự.');
      return false;
    }
    if (desc.length > 2000) {
      _showNotice('Mô tả công việc tối đa 2000 ký tự.');
      return false;
    }
    if (_requirementsController.text.trim().length > 2000) {
      _showNotice('Yêu cầu ứng viên tối đa 2000 ký tự.');
      return false;
    }
    return true;
  }

  Future<void> _submit() async {
    setState(() => _attemptedSteps.addAll([0, 1, 2]));
    _formKey.currentState?.validate();
    if (!_validateStep0()) {
      _goToStep(0);
      WidgetsBinding.instance.addPostFrameCallback((_) {
        _formKey.currentState?.validate();
      });
      return;
    }
    if (!_validateStep1()) {
      _goToStep(1);
      WidgetsBinding.instance.addPostFrameCallback((_) {
        _formKey.currentState?.validate();
      });
      return;
    }
    if (!_validateStep2()) {
      _goToStep(2);
      WidgetsBinding.instance.addPostFrameCallback((_) {
        _formKey.currentState?.validate();
      });
      return;
    }

    final isLockedAppliedRevision = _isRestrictedChangesRequested;
    final expiredAt = _parseLocalDateTime(
      _expiredDateController.text,
      _expiredTimeController.text.trim().isEmpty
          ? '23:59'
          : _expiredTimeController.text,
    );
    final now = DateTime.now();

    final salary = num.tryParse(_salaryController.text.trim()) ?? 0;
    final vacancies =
        (int.tryParse(_vacanciesController.text.trim()) ?? 1).clamp(1, 20);

    final shiftsPayload = _jobType == 1
        ? (_shifts.isNotEmpty
            ? _shifts
            : [
                {
                  'workDate': _shiftDateController.text.trim(),
                  'startTime': _normalizeTimeHHmmss(_shiftStartController.text),
                  'endTime': _normalizeTimeHHmmss(_shiftEndController.text),
                  'vacancies': vacancies,
                }
              ])
        : <Map<String, dynamic>>[];

    final sortedDays = [..._recurDays]..sort();
    final customFallbackName = _recurShiftNameController.text.trim();
    final recurringPayload = _jobType == 2
        ? (_recurringShifts.isNotEmpty
            ? _recurringShifts
            : [
                {
                  'shiftName': customFallbackName.isNotEmpty
                      ? customFallbackName
                      : 'Ca (${_shortHHmm(_shiftStartController.text)}-${_shortHHmm(_shiftEndController.text)})',
                  'daysOfWeek':
                      '[${(sortedDays.isEmpty ? [1, 2, 3, 4, 5] : sortedDays).join(',')}]',
                  'startTime': _normalizeTimeHHmmss(_shiftStartController.text),
                  'endTime': _normalizeTimeHHmmss(_shiftEndController.text),
                  'startDate': _shiftDateController.text.trim(),
                  'endDate': _recurEndDateController.text.trim(),
                  'vacancies': vacancies,
                }
              ])
        : <Map<String, dynamic>>[];

    if (!isLockedAppliedRevision) {
      if (_jobType == 1 && shiftsPayload.length > 1) {
        for (int i = 0; i < shiftsPayload.length; i++) {
          for (int j = i + 1; j < shiftsPayload.length; j++) {
            if (_shiftsOverlap(shiftsPayload[i], shiftsPayload[j])) {
              _goToStep(1);
              _showNotice('Các ca làm việc trong tin không được trùng hoặc chồng lấn giờ nhau.');
              return;
            }
          }
        }
      }
      if (_jobType == 2 && recurringPayload.isNotEmpty) {
        for (int i = 0; i < recurringPayload.length; i++) {
          final r = recurringPayload[i];
          final rs = DateTime.tryParse((r['startDate'] ?? '').toString());
          final re = DateTime.tryParse((r['endDate'] ?? '').toString());
          final rDays = _parseDaysOfWeek((r['daysOfWeek'] ?? '').toString());
          if (rs == null ||
              re == null ||
              re.isBefore(rs) ||
              !_rangeContainsAnyWeekday(rs, re, rDays)) {
            _goToStep(1);
            _showNotice(
              'Mỗi nhóm ca lặp cần có khoảng ngày hợp lệ và chứa ít nhất 1 thứ đã chọn.',
            );
            return;
          }
          for (int j = i + 1; j < recurringPayload.length; j++) {
            if (_areDuplicateRecurringGroups(r, recurringPayload[j])) {
              _goToStep(1);
              _showNotice(
                'Các nhóm ca lặp trong tin không được trùng hệt lịch (thứ, khung giờ và giai đoạn) nhau.',
              );
              return;
            }
          }
        }
      }
    }

    final provider = context.read<RecruiterProvider>();
    final trimmedAddr = _addressController.text.trim();
    final resolvedAddress = _isRemote
        ? (trimmedAddr.isNotEmpty ? trimmedAddr : 'Làm việc trực tuyến (Online)')
        : trimmedAddr;
    if (!isLockedAppliedRevision && expiredAt != null) {
      final vnToday = _vnToday();
      if (_jobType == 1) {
        DateTime? earliest;
        for (final s in shiftsPayload) {
          final wd = DateTime.tryParse((s['workDate'] ?? '').toString());
          if (s['id'] != null && wd != null) {
            final wdOnly = DateTime(wd.year, wd.month, wd.day);
            if (wdOnly.isBefore(vnToday)) continue;
          }
          final dt = _parseLocalDateTime(
            (s['workDate'] ?? '').toString(),
            (s['startTime'] ?? '00:00').toString(),
          );
          if (dt != null && (earliest == null || dt.isBefore(earliest))) {
            earliest = dt;
          }
        }
        if (earliest != null && expiredAt.isAfter(earliest)) {
          _goToStep(1);
          _showNotice(
              'Hạn đóng nhận hồ sơ phải trước hoặc bằng giờ bắt đầu ca sớm nhất.');
          return;
        }
      } else if (_jobType == 2) {
        DateTime? earliest;
        for (final s in recurringPayload) {
          final rs = DateTime.tryParse((s['startDate'] ?? '').toString());
          final re = DateTime.tryParse((s['endDate'] ?? '').toString());
          if (s['id'] != null && rs != null) {
            final rsOnly = DateTime(rs.year, rs.month, rs.day);
            if (rsOnly.isBefore(vnToday)) continue;
          }
          final rDays = _parseDaysOfWeek((s['daysOfWeek'] ?? '').toString());
          final firstMatch = (rs != null && re != null)
              ? _firstRecurringDate(rs, re, rDays)
              : rs;
          final targetDateStr = firstMatch != null
              ? _toIsoDate(firstMatch)
              : (s['startDate'] ?? '').toString();
          final dt = _parseLocalDateTime(
            targetDateStr,
            (s['startTime'] ?? '00:00').toString(),
          );
          if (dt != null && (earliest == null || dt.isBefore(earliest))) {
            earliest = dt;
          }
        }
        if (earliest != null && expiredAt.isAfter(earliest)) {
          _goToStep(1);
          _showNotice(
              'Hạn đóng nhận hồ sơ phải trước hoặc bằng buổi làm đầu tiên của lịch lặp.');
          return;
        }
      }
    }

    final resolvedDeadline = _jobType == 3
        ? _parseLocalDateTime(
            _deadlineController.text,
            _deadlineTimeController.text.trim().isEmpty
                ? '23:59'
                : _deadlineTimeController.text,
          )
        : null;
    if (!isLockedAppliedRevision &&
        _jobType == 3 &&
        (resolvedDeadline == null ||
            !resolvedDeadline.isAfter(now) ||
            (expiredAt != null && !resolvedDeadline.isAfter(expiredAt)))) {
      _goToStep(1);
      _showNotice(
          'Hạn bàn giao dự án phải ở trong tương lai và sau hạn đóng nhận hồ sơ.');
      return;
    }

    final requiresQuota = (!_isEditing || !_isOpenEditing) && _publishNow;
    if (requiresQuota && provider.profile?.hasCompletePublishingProfile == false) {
      final missing = provider.profile!.missingPublishingProfileFields;
      _showNotice(
        'Vui lòng cập nhật đầy đủ hồ sơ nhà tuyển dụng trước khi đăng tin (${missing.join(', ')}).',
      );
      return;
    }
    if (requiresQuota && provider.quota != null) {
      final q = provider.quota!;
      if (_urgent && q.urgentPostsRemaining <= 0) {
        _showNotice('Bạn đã hết lượt đăng tin tuyển gấp. Vui lòng mua thêm gói.');
        return;
      }
      if (!_urgent && q.normalPostsRemaining <= 0) {
        _showNotice('Bạn đã hết lượt đăng tin thường. Vui lòng mua thêm gói.');
        return;
      }
    }

    if (requiresQuota) {
      final q = provider.quota;
      final remainingAfter = q == null
          ? null
          : (_urgent
              ? (q.urgentPostsRemaining - 1).clamp(0, 999999)
              : (q.normalPostsRemaining - 1).clamp(0, 999999));
      final confirmed = await showConfirmDialog(
        context,
        title: 'Xác nhận đăng tin tuyển dụng?',
        message:
            'Tin "${_titleController.text.trim()}" sẽ được xuất bản và đưa vào kiểm duyệt AI.',
        bullets: [
          _urgent
              ? 'Hạn mức sử dụng: 1 lượt Tin tuyển gấp (Urgent).'
              : 'Hạn mức sử dụng: 1 lượt Tin thường (Normal).',
          if (remainingAfter != null)
            _urgent
                ? 'Số dư còn lại sau khi đăng: $remainingAfter lượt gấp.'
                : 'Số dư còn lại sau khi đăng: $remainingAfter lượt thường.',
          'Sau khi có ứng viên đầu tiên nộp đơn, nội dung chính và tiêu chí AI sẽ bị khóa để đảm bảo công bằng.',
        ],
        confirmLabel: 'Xác nhận đăng tin',
        cancelLabel: 'Xem lại',
      );
      if (!confirmed || !mounted) return;
    }

    final bool ok;
    if (_isEditing) {
      final keepExistingCoords =
          resolvedAddress == widget.editingJob!.address.trim();
      final double? submitLat = _isRemote
          ? null
          : (_latitude ?? (keepExistingCoords ? widget.editingJob!.latitude : null));
      final double? submitLng = _isRemote
          ? null
          : (_longitude ?? (keepExistingCoords ? widget.editingJob!.longitude : null));
      ok = await provider.updateJobPosting(
        jobId: widget.editingJob!.id,
        categoryId: _categoryId!,
        title: _titleController.text,
        description: _descriptionController.text,
        requirements: _requirementsController.text,
        urgent: _urgent,
        address: resolvedAddress,
        latitude: submitLat,
        longitude: submitLng,
        locationOrigin: _isRemote ? 'FallbackCoordinate' : _locationOrigin,
        isGeocodeFallback: _isRemote ? false : _isGeocodeFallback,
        salary: salary,
        salaryType: _salaryType,
        jobType: _jobType,
        vacancies: vacancies,
        deadline: resolvedDeadline,
        expiredAtUtc: expiredAt,
        isRemote: _isRemote,
        publishNow: _publishNow,
        shifts: shiftsPayload,
        recurringShifts: recurringPayload,
        candidateCriteria: _criteria,
        coverImageFile: _coverImageFile,
        removeExistingCover: _removeExistingCover,
      );
    } else {
      ok = await provider.createJobPosting(
        categoryId: _categoryId!,
        title: _titleController.text,
        description: _descriptionController.text,
        requirements: _requirementsController.text,
        urgent: _urgent,
        address: resolvedAddress,
        latitude: _isRemote ? null : _latitude,
        longitude: _isRemote ? null : _longitude,
        locationOrigin: _isRemote ? 'FallbackCoordinate' : _locationOrigin,
        isGeocodeFallback: _isRemote ? false : _isGeocodeFallback,
        salary: salary,
        salaryType: _salaryType,
        jobType: _jobType,
        vacancies: vacancies,
        deadline: resolvedDeadline,
        expiredAtUtc: expiredAt,
        isRemote: _isRemote,
        publishNow: _publishNow,
        shifts: shiftsPayload,
        recurringShifts: recurringPayload,
        candidateCriteria: _criteria,
        coverImageFile: _coverImageFile,
      );
    }

    if (!mounted) return;
    if (ok) {
      if (!_isEditing &&
          provider.coverUploadWarning != null &&
          provider.coverUploadWarning!.isNotEmpty) {
        _showNotice(
          '${provider.coverUploadWarning!} Bạn có thể vào Sửa tin để tải lại ảnh bìa.',
          color: AppColors.warning,
        );
        Navigator.pop(context, true);
        return;
      }
      final successText = _isEditing
          ? (widget.editingJob!.managerModerationStatus == 'CHANGES_REQUESTED'
              ? 'Đã cập nhật & gửi duyệt lại thành công!'
              : (!_isOpenEditing && _publishNow
                  ? 'Xuất bản tin tuyển dụng thành công!'
                  : (!_isOpenEditing && !_publishNow
                      ? 'Đã cập nhật bản nháp thành công!'
                      : 'Cập nhật tin tuyển dụng thành công!')))
          : (_publishNow
              ? 'Đăng tin tuyển dụng thành công!'
              : 'Đã lưu tin ở dạng bản nháp.');
      _showNotice(successText, color: AppColors.success);
      Navigator.pop(context, true);
    } else {
      final errMsg = provider.errorMessage ??
          (_isEditing
              ? 'Không thể cập nhật tin tuyển dụng.'
              : 'Không thể tạo tin tuyển dụng.');
      if (errMsg.startsWith('Tải ảnh bìa thất bại') ||
          errMsg.startsWith('Xóa ảnh bìa thất bại')) {
        _goToStep(0);
      }
      _showNotice(errMsg, color: AppColors.error);
    }
  }

  Widget _buildLabeledDropdown<T>({
    required String label,
    Key? fieldKey,
    required T? value,
    required List<DropdownMenuItem<T>> items,
    required ValueChanged<T?>? onChanged,
  }) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          label,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: const TextStyle(
            fontSize: 13.5,
            fontWeight: FontWeight.w600,
            color: AppColors.textPrimary,
          ),
        ),
        const SizedBox(height: 6),
        DropdownButtonFormField<T>(
          key: fieldKey,
          initialValue: value,
          isExpanded: true,
          dropdownColor: Colors.white,
          style: const TextStyle(
            fontSize: 14.5,
            fontWeight: FontWeight.w500,
            color: AppColors.textPrimary,
          ),
          decoration: const InputDecoration(),
          items: items,
          onChanged: onChanged,
        ),
      ],
    );
  }

  String _formatDaysLabel(String raw) {
    const names = {
      1: 'T2',
      2: 'T3',
      3: 'T4',
      4: 'T5',
      5: 'T6',
      6: 'T7',
      7: 'CN',
      0: 'CN',
    };
    final nums = _parseDaysOfWeek(raw);
    return nums.map((n) => names[n] ?? 'T$n').join(', ');
  }

  Widget _buildCompactPickerField({
    required TextEditingController controller,
    required String label,
    required IconData icon,
    required bool enabled,
    required VoidCallback? onTap,
    String hint = 'Chọn...',
    String? Function(String?)? validator,
    AutovalidateMode? autovalidateMode,
  }) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          label,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: const TextStyle(
            fontSize: 13.5,
            fontWeight: FontWeight.w600,
            color: AppColors.textPrimary,
          ),
        ),
        const SizedBox(height: 6),
        TextFormField(
          controller: controller,
          enabled: enabled,
          readOnly: true,
          onTap: onTap,
          validator: validator,
          autovalidateMode: autovalidateMode,
          style: const TextStyle(
            fontSize: 13.5,
            fontWeight: FontWeight.w500,
            color: AppColors.textPrimary,
          ),
          decoration: InputDecoration(
            hintText: hint,
            hintStyle: const TextStyle(
              fontSize: 13,
              color: AppColors.textMuted,
              fontWeight: FontWeight.w400,
            ),
            isDense: true,
            contentPadding: const EdgeInsets.symmetric(
              horizontal: 11,
              vertical: 14,
            ),
            suffixIcon: Icon(
              icon,
              size: 17,
              color: AppColors.textSecondary,
            ),
            suffixIconConstraints: const BoxConstraints(
              minWidth: 34,
              minHeight: 34,
            ),
          ),
        ),
      ],
    );
  }

  Widget _buildEditingShiftBanner({
    required String title,
    required VoidCallback onCancel,
  }) {
    return Container(
      margin: const EdgeInsets.only(bottom: 10),
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
      decoration: BoxDecoration(
        color: AppColors.sky.withValues(alpha: 0.7),
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: AppColors.primary.withValues(alpha: 0.35)),
      ),
      child: Row(
        children: [
          const Icon(Icons.edit_rounded, size: 16, color: AppColors.primary),
          const SizedBox(width: 8),
          Expanded(
            child: Text(
              title,
              style: const TextStyle(
                fontSize: 12.5,
                fontWeight: FontWeight.w700,
                color: AppColors.primary,
              ),
            ),
          ),
          TextButton(
            onPressed: onCancel,
            style: TextButton.styleFrom(
              padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
              minimumSize: Size.zero,
              tapTargetSize: MaterialTapTargetSize.shrinkWrap,
            ),
            child: const Text(
              'Hủy sửa',
              style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildStepHeaderBar() {
    const steps = [
      (idx: 0, label: '1. Cơ bản'),
      (idx: 1, label: '2. Lịch làm'),
      (idx: 2, label: '3. Nội dung'),
    ];
    return Container(
      decoration: const BoxDecoration(
        color: RecruiterPalette.surface,
        border: Border(bottom: BorderSide(color: RecruiterPalette.border)),
      ),
      padding: const EdgeInsets.fromLTRB(16, 8, 16, 10),
      child: Container(
        padding: const EdgeInsets.all(3),
        decoration: BoxDecoration(
          color: RecruiterPalette.surfaceSubtle,
          borderRadius: BorderRadius.circular(11),
          border: Border.all(color: RecruiterPalette.border),
        ),
        child: Row(
          children: steps.map((s) {
            final active = _currentStep == s.idx;
            final completed = _isStepComplete(s.idx);
            final hasError = _attemptedSteps.contains(s.idx) && !completed;
            return Expanded(
              child: InkWell(
                key: Key('job_form_step_${s.idx}'),
                borderRadius: BorderRadius.circular(8),
                onTap: () => _goToStep(s.idx),
                child: AnimatedContainer(
                  duration: const Duration(milliseconds: 160),
                  padding: const EdgeInsets.symmetric(vertical: 8, horizontal: 4),
                  decoration: BoxDecoration(
                    color: active ? RecruiterPalette.brand : Colors.transparent,
                    borderRadius: BorderRadius.circular(8),
                  ),
                  child: Row(
                    mainAxisAlignment: MainAxisAlignment.center,
                    children: [
                      if (completed && !active) ...[
                        const Icon(
                          Icons.check_circle_rounded,
                          size: 13,
                          color: AppColors.success,
                        ),
                        const SizedBox(width: 4),
                      ] else if (hasError && !active) ...[
                        const Icon(
                          Icons.error_outline_rounded,
                          size: 13,
                          color: AppColors.error,
                        ),
                        const SizedBox(width: 4),
                      ],
                      Flexible(
                        child: Text(
                          s.label,
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: TextStyle(
                            fontSize: 12,
                            fontWeight: active ? FontWeight.w700 : FontWeight.w600,
                            color: active
                                ? Colors.white
                                : hasError
                                    ? AppColors.error
                                    : RecruiterPalette.inkSecondary,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            );
          }).toList(),
        ),
      ),
    );
  }

  Widget _buildLocationSection(RecruiterProvider rec) {
    final hasProfileAddr =
        (rec.profile?.companyAddress?.trim().isNotEmpty ?? false);
    final hasPinnedCoords = _latitude != null &&
        _longitude != null &&
        (_latitude != 0 || _longitude != 0);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SizedBox(height: 6),
        Row(
          children: [
            const Expanded(
              child: Text(
                'Địa điểm làm việc *',
                style: TextStyle(
                  fontSize: 13.5,
                  fontWeight: FontWeight.w600,
                  color: AppColors.textPrimary,
                ),
              ),
            ),
            if (hasProfileAddr)
              InkWell(
                borderRadius: BorderRadius.circular(10),
                onTap: (_isRestrictedChangesRequested || _geocoding)
                    ? null
                    : _useCompanyAddress,
                child: Container(
                  padding:
                      const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                  decoration: BoxDecoration(
                    color: RecruiterPalette.surfaceSubtle,
                    borderRadius: BorderRadius.circular(10),
                    border: Border.all(color: RecruiterPalette.border),
                  ),
                  child: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      if (_geocoding)
                        const SizedBox(
                          width: 12,
                          height: 12,
                          child: CircularProgressIndicator(strokeWidth: 2),
                        )
                      else
                        const Icon(Icons.location_on_outlined,
                            size: 14, color: RecruiterPalette.brand),
                      const SizedBox(width: 4),
                      const Text(
                        'Lấy địa chỉ trong hồ sơ',
                        style: TextStyle(
                          fontSize: 11.5,
                          fontWeight: FontWeight.w700,
                          color: AppColors.navy,
                        ),
                      ),
                    ],
                  ),
                ),
              ),
          ],
        ),
        const SizedBox(height: 6),
        CustomTextField(
          controller: _addressController,
          label: '',
          hint: 'Số nhà, tên đường, phường/xã, quận/huyện...',
          enabled: !_isRestrictedChangesRequested,
          maxLines: 2,
          autovalidateMode: _fieldValidateMode('address', 0),
          onChanged: (val) {
            _markTouched('address');
            final trimmed = val.trim();
            if (trimmed != _lastAddressTrimmed) {
              _lastAddressTrimmed = trimmed;
              setState(() {
                _latitude = null;
                _longitude = null;
                _isMapVerified = false;
                _locationOrigin = 'GeocodedAddress';
                _isGeocodeFallback = false;
              });
            }
          },
          validator: (v) {
            if (_isRemote) return null;
            final addr = v?.trim() ?? '';
            if (addr.isEmpty) {
              return 'Vui lòng nhập địa chỉ làm việc';
            }
            if (addr.length < 5) {
              return 'Địa chỉ cần ít nhất 5 ký tự';
            }
            if (addr.length > 255) {
              return 'Địa chỉ tối đa 255 ký tự';
            }
            return null;
          },
        ),
        const SizedBox(height: 10),
        FilledButton(
          key: const Key('job_form_map_picker_button'),
          style: FilledButton.styleFrom(
            backgroundColor: RecruiterPalette.brand,
            foregroundColor: Colors.white,
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
            shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(12),
            ),
          ),
          onPressed: (_isRestrictedChangesRequested || _geocoding)
              ? null
              : _pickOnMap,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              const Icon(Icons.map_rounded, size: 18),
              const SizedBox(width: 8),
              const Text(
                'Chọn trên bản đồ',
                style: TextStyle(fontSize: 13.5, fontWeight: FontWeight.w700),
              ),
              const SizedBox(width: 8),
              Container(
                padding:
                    const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                decoration: BoxDecoration(
                  color: Colors.white.withValues(alpha: 0.22),
                  borderRadius: BorderRadius.circular(6),
                ),
                child: const Text(
                  'KHUYÊN DÙNG',
                  style: TextStyle(
                    fontSize: 9.5,
                    fontWeight: FontWeight.w800,
                    letterSpacing: 0.4,
                  ),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 6),
        const Text(
          '💡 Bạn có thể nhập địa chỉ để hệ thống tự tìm tọa độ, hoặc bấm "Chọn trên bản đồ" để ghim vị trí chính xác nhất.',
          style: TextStyle(
            fontSize: 11.5,
            color: AppColors.textSecondary,
            height: 1.35,
          ),
        ),
        if (hasPinnedCoords) ...[
          const SizedBox(height: 10),
          if (_isMapVerified)
            Container(
              padding: const EdgeInsets.all(11),
              decoration: BoxDecoration(
                color: AppColors.successLight,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(
                  color: AppColors.success.withValues(alpha: 0.4),
                ),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Container(
                        padding: const EdgeInsets.symmetric(
                            horizontal: 7, vertical: 2.5),
                        decoration: BoxDecoration(
                          color: AppColors.success,
                          borderRadius: BorderRadius.circular(999),
                        ),
                        child: const Text(
                          '✓ ĐÃ XÁC THỰC BẢN ĐỒ',
                          style: TextStyle(
                            fontSize: 9.5,
                            fontWeight: FontWeight.w800,
                            color: Colors.white,
                          ),
                        ),
                      ),
                      const Spacer(),
                      if (!_isRestrictedChangesRequested) ...[
                        InkWell(
                          onTap: _pickOnMap,
                          child: const Text(
                            'Đổi vị trí',
                            style: TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w700,
                              color: AppColors.success,
                            ),
                          ),
                        ),
                        const Padding(
                          padding: EdgeInsets.symmetric(horizontal: 6),
                          child: Text('·',
                              style: TextStyle(color: AppColors.textMuted)),
                        ),
                        InkWell(
                          onTap: () => setState(() {
                            _latitude = null;
                            _longitude = null;
                            _isMapVerified = false;
                            _locationOrigin = 'GeocodedAddress';
                            _isGeocodeFallback = false;
                          }),
                          child: const Text(
                            'Xóa',
                            style: TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w700,
                              color: AppColors.error,
                            ),
                          ),
                        ),
                      ],
                    ],
                  ),
                  const SizedBox(height: 6),
                  Text(
                    'Vị trí chuẩn xác cao (${_latitude!.toStringAsFixed(4)}, ${_longitude!.toStringAsFixed(4)})',
                    style: const TextStyle(
                      fontSize: 12,
                      fontWeight: FontWeight.w600,
                      color: AppColors.navy,
                    ),
                  ),
                ],
              ),
            )
          else
            Container(
              padding: const EdgeInsets.all(11),
              decoration: BoxDecoration(
                color: AppColors.warningLight,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(
                  color: AppColors.warning.withValues(alpha: 0.45),
                ),
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Container(
                        padding: const EdgeInsets.symmetric(
                            horizontal: 7, vertical: 2.5),
                        decoration: BoxDecoration(
                          color: AppColors.sunDeep,
                          borderRadius: BorderRadius.circular(999),
                        ),
                        child: const Text(
                          '📍 VỊ TRÍ ƯỚC TÍNH',
                          style: TextStyle(
                            fontSize: 9.5,
                            fontWeight: FontWeight.w800,
                            color: Colors.white,
                          ),
                        ),
                      ),
                      const Spacer(),
                      if (!_isRestrictedChangesRequested)
                        InkWell(
                          onTap: () => setState(() {
                            _latitude = null;
                            _longitude = null;
                            _isMapVerified = false;
                            _locationOrigin = 'GeocodedAddress';
                            _isGeocodeFallback = false;
                          }),
                          child: const Text(
                            'Xóa',
                            style: TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w700,
                              color: AppColors.error,
                            ),
                          ),
                        ),
                    ],
                  ),
                  const SizedBox(height: 6),
                  const Text(
                    'Tọa độ tự động có thể bị lệch số nhà/ngõ. Bạn nên kiểm tra lại trên bản đồ để ứng viên tìm đúng địa điểm.',
                    style: TextStyle(
                      fontSize: 11.5,
                      color: AppColors.navy,
                      height: 1.35,
                    ),
                  ),
                  if (!_isRestrictedChangesRequested) ...[
                    const SizedBox(height: 8),
                    FilledButton.icon(
                      style: FilledButton.styleFrom(
                        backgroundColor: AppColors.sunDeep,
                        foregroundColor: Colors.white,
                        padding: const EdgeInsets.symmetric(
                            horizontal: 12, vertical: 7),
                        minimumSize: Size.zero,
                        tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(10),
                        ),
                      ),
                      onPressed: _pickOnMap,
                      icon: const Icon(Icons.map_outlined, size: 15),
                      label: const Text(
                        'Kiểm tra trên bản đồ',
                        style: TextStyle(
                            fontSize: 12, fontWeight: FontWeight.w700),
                      ),
                    ),
                  ],
                ],
              ),
            ),
        ],
      ],
    );
  }

  Future<void> _pickCoverImage() async {
    final file = await CameraService().pickFromGallery();
    if (file != null && mounted) {
      setState(() {
        _coverImageFile = file;
        _removeExistingCover = false;
      });
    }
  }

  void _removeCoverImage() {
    setState(() {
      _coverImageFile = null;
      _existingCoverImageUrl = null;
      _removeExistingCover =
          widget.editingJob?.coverImageUrl?.trim().isNotEmpty == true;
    });
  }

  Widget _buildCoverImageSection() {
    final hasImage = _coverImageFile != null ||
        (_existingCoverImageUrl != null && _existingCoverImageUrl!.isNotEmpty);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            const Text(
              'Ảnh bìa tin tuyển dụng',
              style: TextStyle(
                fontSize: 13.5,
                fontWeight: FontWeight.w600,
                color: AppColors.textPrimary,
              ),
            ),
            const SizedBox(width: 6),
            const Text(
              '(Tùy chọn)',
              style: TextStyle(
                fontSize: 12,
                color: AppColors.textSecondary,
              ),
            ),
            const Spacer(),
            if (hasImage)
              TextButton.icon(
                onPressed: _removeCoverImage,
                icon: const Icon(Icons.delete_outline,
                    size: 16, color: AppColors.error),
                label: const Text(
                  'Xóa ảnh',
                  style: TextStyle(color: AppColors.error, fontSize: 12.5),
                ),
                style: TextButton.styleFrom(
                  padding:
                      const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
                  minimumSize: Size.zero,
                  tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                ),
              ),
          ],
        ),
        const SizedBox(height: 8),
        if (_coverImageFile != null) ...[
          ClipRRect(
            borderRadius: BorderRadius.circular(12),
            child: Stack(
              children: [
                Image.file(
                  _coverImageFile!,
                  height: 180,
                  width: double.infinity,
                  fit: BoxFit.cover,
                ),
                Positioned(
                  bottom: 10,
                  right: 10,
                  child: ElevatedButton.icon(
                    onPressed: _pickCoverImage,
                    icon: const Icon(Icons.photo_library_outlined, size: 16),
                    label:
                        const Text('Thay đổi', style: TextStyle(fontSize: 12)),
                    style: ElevatedButton.styleFrom(
                      backgroundColor: Colors.black.withValues(alpha: 0.7),
                      foregroundColor: Colors.white,
                      padding: const EdgeInsets.symmetric(
                          horizontal: 10, vertical: 6),
                      minimumSize: Size.zero,
                    ),
                  ),
                ),
              ],
            ),
          ),
        ] else if (_existingCoverImageUrl != null &&
            _existingCoverImageUrl!.isNotEmpty) ...[
          ClipRRect(
            borderRadius: BorderRadius.circular(12),
            child: Stack(
              children: [
                Image.network(
                  ApiClient.resolveMediaUrl(_existingCoverImageUrl!),
                  height: 180,
                  width: double.infinity,
                  fit: BoxFit.cover,
                  errorBuilder: (context, error, stackTrace) => Container(
                    height: 140,
                    color: AppColors.mist,
                    child: const Center(
                      child: Icon(Icons.broken_image_outlined,
                          size: 36, color: AppColors.textMuted),
                    ),
                  ),
                ),
                Positioned(
                  bottom: 10,
                  right: 10,
                  child: ElevatedButton.icon(
                    onPressed: _pickCoverImage,
                    icon: const Icon(Icons.photo_library_outlined, size: 16),
                    label:
                        const Text('Thay đổi', style: TextStyle(fontSize: 12)),
                    style: ElevatedButton.styleFrom(
                      backgroundColor: Colors.black.withValues(alpha: 0.7),
                      foregroundColor: Colors.white,
                      padding: const EdgeInsets.symmetric(
                          horizontal: 10, vertical: 6),
                      minimumSize: Size.zero,
                    ),
                  ),
                ),
              ],
            ),
          ),
        ] else ...[
          InkWell(
            onTap: _pickCoverImage,
            borderRadius: BorderRadius.circular(12),
            child: Container(
              height: 120,
              width: double.infinity,
              decoration: BoxDecoration(
                color: AppColors.mist.withValues(alpha: 0.5),
                borderRadius: BorderRadius.circular(12),
                border: Border.all(
                  color: AppColors.border,
                  width: 1.2,
                  style: BorderStyle.solid,
                ),
              ),
              child: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  Container(
                    padding: const EdgeInsets.all(10),
                    decoration: BoxDecoration(
                      color: AppColors.primary.withValues(alpha: 0.1),
                      shape: BoxShape.circle,
                    ),
                    child: const Icon(
                      Icons.add_photo_alternate_outlined,
                      size: 26,
                      color: AppColors.primary,
                    ),
                  ),
                  const SizedBox(height: 8),
                  const Text(
                    'Nhấn để chọn ảnh bìa (JPEG, PNG, WebP)',
                    style: TextStyle(
                      fontSize: 13,
                      fontWeight: FontWeight.w600,
                      color: AppColors.primary,
                    ),
                  ),
                  const SizedBox(height: 2),
                  const Text(
                    'Dung lượng tối đa 5MB • Giúp tin nổi bật hơn',
                    style: TextStyle(
                      fontSize: 11,
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ),
            ),
          ),
        ],
      ],
    );
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final profile = rec.profile;
    if (!_isEditing &&
        profile != null &&
        !profile.hasCompletePublishingProfile) {
      final checklist = <(String, bool)>[
        ('Tên đơn vị / người đại diện', profile.companyName.trim().isNotEmpty),
        (
          'Địa chỉ làm việc',
          profile.companyAddress?.trim().isNotEmpty ?? false,
        ),
        ('Phương thức liên lạc (SĐT hoặc Email)', profile.hasContactMethod),
        (
          'Giới thiệu & nhu cầu công việc',
          profile.description?.trim().isNotEmpty ?? false,
        ),
      ];
      return PopScope(
        canPop: true,
        child: Scaffold(
          backgroundColor: RecruiterPalette.canvas,
          appBar: AppBar(
            title: const Text('Đăng tin tuyển dụng mới'),
            backgroundColor: RecruiterPalette.surface,
            foregroundColor: RecruiterPalette.ink,
            elevation: 0,
          ),
          body: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(20),
            child: Container(
              constraints: const BoxConstraints(maxWidth: 460),
              padding: const EdgeInsets.all(22),
              decoration: BoxDecoration(
                color: Colors.white,
                borderRadius: BorderRadius.circular(20),
                border: Border.all(color: const Color(0xFFFCD34D), width: 1.5),
              ),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const Text(
                    'Bắt buộc cập nhật hồ sơ nhà tuyển dụng mới có thể đăng tin',
                    textAlign: TextAlign.center,
                    style: TextStyle(
                      fontSize: 17,
                      fontWeight: FontWeight.w800,
                      color: RecruiterPalette.ink,
                    ),
                  ),
                  const SizedBox(height: 8),
                  const Text(
                    'Vui lòng hoàn thiện đầy đủ thông tin công khai trong Hồ sơ nhà tuyển dụng trước khi đăng tin.',
                    textAlign: TextAlign.center,
                    style: TextStyle(
                      fontSize: 13.5,
                      color: RecruiterPalette.inkSecondary,
                    ),
                  ),
                  const SizedBox(height: 16),
                  ...checklist.map(
                    (item) => Padding(
                      padding: const EdgeInsets.only(bottom: 8),
                      child: Row(
                        children: [
                          Icon(
                            item.$2
                                ? Icons.check_circle_rounded
                                : Icons.error_rounded,
                            size: 18,
                            color: item.$2
                                ? AppColors.success
                                : const Color(0xFFD97706),
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            child: Text(
                              item.$1,
                              style: TextStyle(
                                fontSize: 13.5,
                                fontWeight:
                                    item.$2 ? FontWeight.w500 : FontWeight.w700,
                                color: RecruiterPalette.ink,
                              ),
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                  const SizedBox(height: 16),
                  FilledButton(
                    style: FilledButton.styleFrom(
                      backgroundColor: RecruiterPalette.brand,
                      foregroundColor: Colors.white,
                      padding: const EdgeInsets.symmetric(vertical: 13),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(12),
                      ),
                    ),
                    onPressed: () async {
                      final recProvider = context.read<RecruiterProvider>();
                      await Navigator.push(
                        context,
                        MaterialPageRoute(
                          builder: (_) => const RecruiterAccountScreen(),
                        ),
                      );
                      if (mounted) {
                        await recProvider.fetchRecruiterProfile();
                      }
                    },
                    child: const Text(
                      'Cập nhật hồ sơ nhà tuyển dụng ngay',
                      style: TextStyle(fontWeight: FontWeight.w700),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
      );
    }

    final isChangesRequested = _isEditing &&
        widget.editingJob!.managerModerationStatus == 'CHANGES_REQUESTED';

    final salaryOptions = _salaryOptionsForJobType(_jobType);
    final effectiveSalaryType = _coerceSalaryType(_jobType, _salaryType);
    final submitLabel = rec.isSubmitting
        ? 'Đang xử lý...'
        : (_isEditing
            ? (isChangesRequested
                ? 'Lưu & Gửi duyệt lại'
                : (!_isOpenEditing && _publishNow
                    ? 'Xuất bản tin tuyển dụng'
                    : (!_isOpenEditing && !_publishNow
                        ? 'Lưu bản nháp'
                        : 'Cập nhật tin tuyển dụng')))
            : (_publishNow ? 'Đăng tin tuyển dụng' : 'Lưu bản nháp'));

    final hasUnsavedInput = !rec.isSubmitting &&
        (_titleController.text.trim().isNotEmpty ||
            _descriptionController.text.trim().isNotEmpty ||
            _shifts.isNotEmpty ||
            _recurringShifts.isNotEmpty ||
            _criteria.isNotEmpty);

    return PopScope(
      canPop: !hasUnsavedInput,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        final discard = await showConfirmDialog(
          context,
          title: 'Rời khỏi biểu mẫu đăng tin?',
          message:
              'Các thông tin bạn đang soạn thảo chưa được lưu sẽ bị mất nếu rời trang lúc này.',
          confirmLabel: 'Rời trang',
          cancelLabel: 'Tiếp tục soạn',
          isDanger: true,
        );
        if (discard && context.mounted) {
          Navigator.of(context).pop();
        }
      },
      child: Scaffold(
      backgroundColor: RecruiterPalette.canvas,
      appBar: AppBar(
        backgroundColor: RecruiterPalette.surface,
        surfaceTintColor: Colors.transparent,
        elevation: 0,
        title: Text(
          _isEditing ? 'Chỉnh sửa tin tuyển dụng' : 'Đăng tin tuyển dụng mới',
          style: const TextStyle(
            fontSize: 16.5,
            fontWeight: FontWeight.w700,
            color: RecruiterPalette.ink,
          ),
        ),
      ),
      body: Column(
        children: [
          _buildStepHeaderBar(),
          Expanded(
            child: SingleChildScrollView(
              controller: _scrollController,
              padding: const EdgeInsets.fromLTRB(16, 14, 16, 20),
              child: ResponsiveContainer(
                maxWidth: 820,
                child: Card(
                  child: Padding(
                    padding: const EdgeInsets.all(18),
                    child: Form(
                      key: _formKey,
                      autovalidateMode: AutovalidateMode.disabled,
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.stretch,
                        children: [
                          if ((!_isEditing || !_isOpenEditing) &&
                              rec.quota != null &&
                              _currentStep == 0) ...[
                            Container(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 12, vertical: 10),
                              margin: const EdgeInsets.only(bottom: 14),
                              decoration: BoxDecoration(
                                color: (_urgent
                                        ? rec.quota!.urgentPostsRemaining <= 0
                                        : rec.quota!.normalPostsRemaining <= 0)
                                    ? AppColors.errorLight
                                    : AppColors.sky.withValues(alpha: 0.55),
                                borderRadius: BorderRadius.circular(12),
                                border: Border.all(color: AppColors.rule),
                              ),
                              child: Row(
                                children: [
                                  const Icon(Icons.confirmation_number_outlined,
                                      size: 18, color: AppColors.primary),
                                  const SizedBox(width: 8),
                                  Expanded(
                                    child: Text(
                                      'Hạn mức còn lại: ${rec.quota!.normalPostsRemaining} tin thường • ${rec.quota!.urgentPostsRemaining} tin gấp',
                                      style: const TextStyle(
                                        fontSize: 12.5,
                                        fontWeight: FontWeight.w700,
                                        color: AppColors.navy,
                                      ),
                                    ),
                                  ),
                                  if (rec.quota!.normalPostsRemaining <= 0 ||
                                      rec.quota!.urgentPostsRemaining <= 0)
                                    TextButton(
                                      onPressed: () => Navigator.push(
                                        context,
                                        MaterialPageRoute(
                                          builder: (_) =>
                                              const RecruiterPackagesScreen(),
                                        ),
                                      ),
                                      child: const Text('Mua thêm'),
                                    ),
                                ],
                              ),
                            ),
                          ],
                          if (isChangesRequested) ...[
                            Container(
                              padding: const EdgeInsets.all(12),
                              margin: const EdgeInsets.only(bottom: 14),
                              decoration: BoxDecoration(
                                color: AppColors.warningLight,
                                borderRadius: BorderRadius.circular(12),
                                border: Border.all(
                                  color:
                                      AppColors.warning.withValues(alpha: 0.45),
                                ),
                              ),
                              child: Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  const Icon(Icons.edit_notifications_outlined,
                                      color: AppColors.warning),
                                  const SizedBox(width: 8),
                                  Expanded(
                                    child: Column(
                                      crossAxisAlignment:
                                          CrossAxisAlignment.start,
                                      children: [
                                        Text(
                                          (widget.editingJob!.moderationReason
                                                      ?.trim()
                                                      .isNotEmpty ??
                                                  false)
                                              ? 'Yêu cầu chỉnh sửa từ Quản lý: ${widget.editingJob!.moderationReason!}'
                                              : 'Quản lý yêu cầu bạn chỉnh sửa lại nội dung tin này trước khi duyệt lại.',
                                          style: const TextStyle(
                                            fontSize: 13,
                                            fontWeight: FontWeight.w600,
                                            color: AppColors.navy,
                                          ),
                                        ),
                                        const SizedBox(height: 4),
                                        const Text(
                                          'Lượt đăng tin (quota) của bạn vẫn được giữ nguyên — bạn sẽ không bị trừ thêm lượt khi sửa tin này.',
                                          style: TextStyle(
                                            fontSize: 12,
                                            fontWeight: FontWeight.w500,
                                            color: AppColors.navy,
                                          ),
                                        ),
                                        if (_isRestrictedChangesRequested) ...[
                                          const SizedBox(height: 6),
                                          const Text(
                                            'Tin đã công khai và có ứng viên nộp đơn — bạn chỉ được phép chỉnh sửa Tiêu đề, Mô tả, Yêu cầu ứng viên và Ảnh bìa. Các trường thông tin cốt lõi đã được khóa.',
                                            style: TextStyle(
                                              fontSize: 12,
                                              fontWeight: FontWeight.w500,
                                              color: AppColors.navy,
                                            ),
                                          ),
                                        ],
                                      ],
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ],
                          if (_currentStep == 0) ...[
                            _buildCoverImageSection(),
                            const SizedBox(height: 16),
                            CustomTextField(
                              controller: _titleController,
                              label: 'Tiêu đề công việc',
                              hint: 'vd: Nhân viên pha chế Part-time ca sáng',
                              autovalidateMode: _fieldValidateMode('title', 0),
                              onChanged: (_) => _markTouched('title'),
                              validator: (v) {
                                final t = v?.trim() ?? '';
                                if (t.isEmpty) return 'Vui lòng nhập tiêu đề';
                                if (t.length < 5) {
                                  return 'Tiêu đề cần ít nhất 5 ký tự';
                                }
                                if (t.length > 150) {
                                  return 'Tiêu đề tối đa 150 ký tự';
                                }
                                return null;
                              },
                            ),
                            const SizedBox(height: 14),
                            _buildLabeledDropdown<int>(
                              label: 'Ngành nghề',
                              value: _categoryId,
                              items: [
                                if (_categoryId != null &&
                                    !rec.categories.any(
                                        (c) => c.categoryId == _categoryId))
                                  DropdownMenuItem<int>(
                                    value: _categoryId,
                                    child: Text(
                                      widget.editingJob?.categoryName
                                                  .isNotEmpty ==
                                              true
                                          ? widget.editingJob!.categoryName
                                          : 'Ngành nghề #$_categoryId',
                                    ),
                                  ),
                                ...rec.categories.map(
                                  (c) => DropdownMenuItem(
                                    value: c.categoryId,
                                    child: Text(c.name),
                                  ),
                                ),
                              ],
                              onChanged: _isRestrictedChangesRequested
                                  ? null
                                  : (val) => setState(() => _categoryId = val),
                            ),
                            const SizedBox(height: 14),
                            const Text(
                              'Hình thức công việc',
                              style: TextStyle(
                                fontSize: 13.5,
                                fontWeight: FontWeight.w600,
                                color: AppColors.textPrimary,
                              ),
                            ),
                            const SizedBox(height: 8),
                            Wrap(
                              spacing: 8,
                              runSpacing: 8,
                              children: [
                                ChoiceChip(
                                  label: const Text('Theo ca cụ thể'),
                                  selected: _jobType == 1,
                                  onSelected: _isOpenEditing
                                      ? null
                                      : (_) => setState(() {
                                            _jobType = 1;
                                            _editingShiftIndex = null;
                                            _editingRecurringIndex = null;
                                            _salaryType = _coerceSalaryType(
                                                1, _salaryType);
                                          }),
                                ),
                                ChoiceChip(
                                  label: const Text('Part-time định kỳ'),
                                  selected: _jobType == 2,
                                  onSelected: _isOpenEditing
                                      ? null
                                      : (_) => setState(() {
                                            _jobType = 2;
                                            _editingShiftIndex = null;
                                            _editingRecurringIndex = null;
                                            _salaryType = _coerceSalaryType(
                                                2, _salaryType);
                                          }),
                                ),
                                ChoiceChip(
                                  label: const Text('Dự án / Freelance'),
                                  selected: _jobType == 3,
                                  onSelected: _isOpenEditing
                                      ? null
                                      : (_) => setState(() {
                                            _jobType = 3;
                                            _editingShiftIndex = null;
                                            _editingRecurringIndex = null;
                                            _salaryType = 'PROJECT';
                                          }),
                                ),
                              ],
                            ),
                            if (_isOpenEditing) ...[
                              const SizedBox(height: 6),
                              const Text(
                                'Không thể thay đổi hình thức công việc sau khi tin đã công khai.',
                                style: TextStyle(
                                  fontSize: 12,
                                  color: AppColors.textMuted,
                                ),
                              ),
                            ],
                            const SizedBox(height: 14),
                            Row(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Expanded(
                                  flex: 3,
                                  child: CustomTextField(
                                    controller: _salaryController,
                                    label: 'Mức lương (VNĐ)',
                                    hint: 'vd: 35000',
                                    enabled: !_isRestrictedChangesRequested,
                                    keyboardType: TextInputType.number,
                                    inputFormatters: [
                                      FilteringTextInputFormatter.digitsOnly,
                                    ],
                                    autovalidateMode:
                                        _fieldValidateMode('salary', 0),
                                    onChanged: (_) => _markTouched('salary'),
                                    validator: _validateSalary,
                                  ),
                                ),
                                const SizedBox(width: 10),
                                Expanded(
                                  flex: 2,
                                  child: _buildLabeledDropdown<String>(
                                    fieldKey: ValueKey('salary_unit_$_jobType'),
                                    label: 'Đơn vị',
                                    value: effectiveSalaryType,
                                    items: salaryOptions
                                        .map(
                                          (opt) => DropdownMenuItem(
                                            value: opt['value']!,
                                            child: Text(
                                              opt['label']!,
                                              maxLines: 1,
                                              overflow: TextOverflow.ellipsis,
                                            ),
                                          ),
                                        )
                                        .toList(),
                                    onChanged: _isRestrictedChangesRequested
                                        ? null
                                        : (val) {
                                            setState(
                                              () => _salaryType =
                                                  val ?? effectiveSalaryType,
                                            );
                                          },
                                  ),
                                ),
                              ],
                            ),
                            const SizedBox(height: 10),
                            SwitchListTile(
                              contentPadding: EdgeInsets.zero,
                              title: const Text(
                                'Làm việc từ xa (Online)',
                                style: TextStyle(
                                  fontSize: 14,
                                  fontWeight: FontWeight.w600,
                                  color: AppColors.textPrimary,
                                ),
                              ),
                              subtitle: const Text(
                                'Bật nếu sinh viên làm trực tuyến; tắt để nhập địa điểm cụ thể',
                                style: TextStyle(
                                  fontSize: 12,
                                  color: AppColors.textSecondary,
                                ),
                              ),
                              value: _isRemote,
                              onChanged: _isRestrictedChangesRequested
                                  ? null
                                  : (v) => setState(() => _isRemote = v),
                            ),
                            if (!_isRemote) _buildLocationSection(rec),
                          ] else if (_currentStep == 1) ...[
                            if (_jobType == 1) ...[
                              const Text(
                                'Thiết lập ca làm việc',
                                style: TextStyle(
                                  fontSize: 14.5,
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.textPrimary,
                                ),
                              ),
                              const SizedBox(height: 10),
                              if (_editingShiftIndex != null)
                                _buildEditingShiftBanner(
                                  title:
                                      'Đang chỉnh sửa Ca ${_editingShiftIndex! + 1}',
                                  onCancel: _cancelEditShift,
                                ),
                              Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Expanded(
                                    flex: 3,
                                    child: _buildCompactPickerField(
                                      controller: _shiftDateController,
                                      label: 'Ngày làm việc',
                                      hint: 'Chọn ngày',
                                      icon: Icons.calendar_today_outlined,
                                      enabled: !_isRestrictedChangesRequested,
                                      validator: (v) {
                                        if (_isRestrictedChangesRequested ||
                                            _shifts.isNotEmpty) {
                                          return null;
                                        }
                                        if (v == null || v.trim().isEmpty) {
                                          return 'Chọn ngày làm';
                                        }
                                        return null;
                                      },
                                      onTap: _isRestrictedChangesRequested
                                          ? null
                                          : () => _pickDate(
                                                _shiftDateController,
                                                defaultDaysFromToday: 1,
                                              ),
                                    ),
                                  ),
                                  const SizedBox(width: 10),
                                  Expanded(
                                    flex: 2,
                                    child: CustomTextField(
                                      controller: _vacanciesController,
                                      label: 'Số người cần',
                                      hint: 'VD: 2',
                                      enabled: !_isRestrictedChangesRequested,
                                      keyboardType: TextInputType.number,
                                      inputFormatters: [
                                        FilteringTextInputFormatter.digitsOnly,
                                      ],
                                      autovalidateMode:
                                          _fieldValidateMode('vacancies', 1),
                                      onChanged: (_) =>
                                          _markTouched('vacancies'),
                                      validator: (v) {
                                        if (_shifts.isNotEmpty &&
                                            (v == null || v.trim().isEmpty)) {
                                          return null;
                                        }
                                        final n =
                                            int.tryParse(v?.trim() ?? '') ?? 0;
                                        if (n < 1 || n > 20) return 'Từ 1 - 20';
                                        return null;
                                      },
                                    ),
                                  ),
                                ],
                              ),
                              const SizedBox(height: 10),
                              Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Expanded(
                                    child: _buildCompactPickerField(
                                      controller: _shiftStartController,
                                      label: 'Giờ bắt đầu',
                                      hint: 'VD: 08:00',
                                      icon: Icons.access_time_rounded,
                                      enabled: !_isRestrictedChangesRequested,
                                      validator: (v) {
                                        if (_isRestrictedChangesRequested) {
                                          return null;
                                        }
                                        if ((_jobType == 1 &&
                                                _shifts.isNotEmpty) ||
                                            (_jobType == 2 &&
                                                _recurringShifts.isNotEmpty)) {
                                          return null;
                                        }
                                        if (v == null || v.trim().isEmpty) {
                                          return 'Chọn giờ bắt đầu';
                                        }
                                        return null;
                                      },
                                      onTap: _isRestrictedChangesRequested
                                          ? null
                                          : () => _pickTime(
                                                _shiftStartController,
                                                defaultTime: const TimeOfDay(
                                                    hour: 8, minute: 0),
                                              ),
                                    ),
                                  ),
                                  const SizedBox(width: 10),
                                  Expanded(
                                    child: _buildCompactPickerField(
                                      controller: _shiftEndController,
                                      label: 'Giờ kết thúc',
                                      hint: 'VD: 12:00',
                                      icon: Icons.access_time_rounded,
                                      enabled: !_isRestrictedChangesRequested,
                                      validator: (v) {
                                        if (_isRestrictedChangesRequested) {
                                          return null;
                                        }
                                        if ((_jobType == 1 &&
                                                _shifts.isNotEmpty) ||
                                            (_jobType == 2 &&
                                                _recurringShifts.isNotEmpty)) {
                                          return null;
                                        }
                                        if (v == null || v.trim().isEmpty) {
                                          return 'Chọn giờ kết thúc';
                                        }
                                        return null;
                                      },
                                      onTap: _isRestrictedChangesRequested
                                          ? null
                                          : () => _pickTime(
                                                _shiftEndController,
                                                defaultTime: const TimeOfDay(
                                                    hour: 12, minute: 0),
                                              ),
                                    ),
                                  ),
                                ],
                              ),
                              _buildShiftDurationPreview(),
                              const SizedBox(height: 10),
                              Wrap(
                                spacing: 8,
                                runSpacing: 8,
                                children: [
                                  if (_editingShiftIndex != null)
                                    FilledButton.icon(
                                      onPressed: _isRestrictedChangesRequested
                                          ? null
                                          : _addShift,
                                      icon: const Icon(Icons.check_rounded,
                                          size: 18),
                                      label: const Text('Lưu thay đổi ca'),
                                    )
                                  else
                                    OutlinedButton.icon(
                                      onPressed: _isRestrictedChangesRequested
                                          ? null
                                          : _addShift,
                                      icon: const Icon(Icons.add_circle_outline,
                                          size: 18),
                                      label: const Text('Thêm ca vào danh sách'),
                                    ),
                                  if (_editingShiftIndex != null)
                                    OutlinedButton(
                                      onPressed: _cancelEditShift,
                                      child: const Text('Hủy'),
                                    ),
                                ],
                              ),
                              if (_shifts.isNotEmpty) ...[
                                const SizedBox(height: 12),
                                Text(
                                  'Danh sách ca đã thêm (${_shifts.length} ca):',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w600,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                                const SizedBox(height: 8),
                                Column(
                                  children: List.generate(_shifts.length, (idx) {
                                    final s = _shifts[idx];
                                    final isRowEditing =
                                        _editingShiftIndex == idx;
                                    final isLocked =
                                        _isRestrictedChangesRequested ||
                                            (_hasApplications &&
                                                s['id'] != null);
                                    return Container(
                                      margin: const EdgeInsets.only(bottom: 8),
                                      padding: const EdgeInsets.symmetric(
                                        horizontal: 12,
                                        vertical: 10,
                                      ),
                                      decoration: BoxDecoration(
                                        color: isRowEditing
                                            ? AppColors.sky
                                                .withValues(alpha: 0.45)
                                            : AppColors.snow,
                                        borderRadius: BorderRadius.circular(12),
                                        border: Border.all(
                                          color: isRowEditing
                                              ? AppColors.primary
                                              : AppColors.border,
                                          width: isRowEditing ? 1.5 : 1,
                                        ),
                                      ),
                                      child: Row(
                                        children: [
                                          Expanded(
                                            child: Column(
                                              crossAxisAlignment:
                                                  CrossAxisAlignment.start,
                                              children: [
                                                Text(
                                                  'Ca ${idx + 1} · ${_formatDisplayDate(s['workDate'].toString())}',
                                                  style: const TextStyle(
                                                    fontSize: 13,
                                                    fontWeight: FontWeight.w700,
                                                    color:
                                                        AppColors.textPrimary,
                                                  ),
                                                ),
                                                const SizedBox(height: 2),
                                                Text(
                                                  '${_shortHHmm(s['startTime'].toString())}–${_shortHHmm(s['endTime'].toString())} · ${s['vacancies']} người',
                                                  style: const TextStyle(
                                                    fontSize: 12,
                                                    color:
                                                        AppColors.textSecondary,
                                                  ),
                                                ),
                                              ],
                                            ),
                                          ),
                                          if (!isLocked) ...[
                                            IconButton(
                                              tooltip: isRowEditing
                                                  ? 'Hủy sửa ca'
                                                  : 'Sửa ca',
                                              visualDensity:
                                                  VisualDensity.compact,
                                              onPressed: () => isRowEditing
                                                  ? _cancelEditShift()
                                                  : _startEditShift(idx),
                                              icon: Icon(
                                                isRowEditing
                                                    ? Icons.close_rounded
                                                    : Icons.edit_outlined,
                                                size: 18,
                                                color: AppColors.primary,
                                              ),
                                            ),
                                            IconButton(
                                              tooltip: 'Xóa ca',
                                              visualDensity:
                                                  VisualDensity.compact,
                                              onPressed: () =>
                                                  _removeShiftAt(idx),
                                              icon: const Icon(
                                                Icons.delete_outline_rounded,
                                                size: 18,
                                                color: AppColors.error,
                                              ),
                                            ),
                                          ],
                                        ],
                                      ),
                                    );
                                  }),
                                ),
                              ],
                            ] else if (_jobType == 2) ...[
                              const Text(
                                'Thiết lập lịch lặp hàng tuần',
                                style: TextStyle(
                                  fontSize: 14.5,
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.textPrimary,
                                ),
                              ),
                              const SizedBox(height: 10),
                              if (_editingRecurringIndex != null)
                                _buildEditingShiftBanner(
                                  title:
                                      'Đang chỉnh sửa nhóm ca #${_editingRecurringIndex! + 1}',
                                  onCancel: _cancelEditRecurringShift,
                                ),
                              Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Expanded(
                                    flex: 3,
                                    child: CustomTextField(
                                      controller: _recurShiftNameController,
                                      label: 'Tên nhóm ca (tùy chọn)',
                                      hint: 'vd: Ca sáng, Ca tối...',
                                      enabled: !_isRestrictedChangesRequested,
                                    ),
                                  ),
                                  const SizedBox(width: 10),
                                  Expanded(
                                    flex: 2,
                                    child: CustomTextField(
                                      controller: _vacanciesController,
                                      label: 'Số người cần',
                                      hint: 'VD: 2',
                                      enabled: !_isRestrictedChangesRequested,
                                      keyboardType: TextInputType.number,
                                      inputFormatters: [
                                        FilteringTextInputFormatter.digitsOnly,
                                      ],
                                      autovalidateMode:
                                          _fieldValidateMode('vacancies', 1),
                                      onChanged: (_) =>
                                          _markTouched('vacancies'),
                                      validator: (v) {
                                        if (_recurringShifts.isNotEmpty &&
                                            (v == null || v.trim().isEmpty)) {
                                          return null;
                                        }
                                        final n =
                                            int.tryParse(v?.trim() ?? '') ?? 0;
                                        if (n < 1 || n > 20) return '1 - 20';
                                        return null;
                                      },
                                    ),
                                  ),
                                ],
                              ),
                              const SizedBox(height: 10),
                              Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Expanded(
                                    child: _buildCompactPickerField(
                                      controller: _shiftDateController,
                                      label: 'Từ ngày',
                                      hint: 'Chọn ngày',
                                      icon: Icons.calendar_today_outlined,
                                      enabled: !_isRestrictedChangesRequested,
                                      validator: (v) {
                                        if (_isRestrictedChangesRequested ||
                                            _recurringShifts.isNotEmpty) {
                                          return null;
                                        }
                                        if (v == null || v.trim().isEmpty) {
                                          return 'Chọn ngày bắt đầu';
                                        }
                                        return null;
                                      },
                                      onTap: _isRestrictedChangesRequested
                                          ? null
                                          : () => _pickDate(
                                                _shiftDateController,
                                                defaultDaysFromToday: 1,
                                              ),
                                    ),
                                  ),
                                  const SizedBox(width: 10),
                                  Expanded(
                                    child: _buildCompactPickerField(
                                      controller: _recurEndDateController,
                                      label: 'Đến ngày',
                                      hint: 'Chọn ngày',
                                      icon: Icons.calendar_today_outlined,
                                      enabled: !_isRestrictedChangesRequested,
                                      validator: (v) {
                                        if (_isRestrictedChangesRequested ||
                                            _recurringShifts.isNotEmpty) {
                                          return null;
                                        }
                                        if (v == null || v.trim().isEmpty) {
                                          return 'Chọn ngày kết thúc';
                                        }
                                        return null;
                                      },
                                      onTap: _isRestrictedChangesRequested
                                          ? null
                                          : () => _pickDate(
                                                _recurEndDateController,
                                                defaultDaysFromToday: 30,
                                              ),
                                    ),
                                  ),
                                ],
                              ),
                              const SizedBox(height: 10),
                              Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Expanded(
                                    child: _buildCompactPickerField(
                                      controller: _shiftStartController,
                                      label: 'Giờ bắt đầu',
                                      hint: 'VD: 08:00',
                                      icon: Icons.access_time_rounded,
                                      enabled: !_isRestrictedChangesRequested,
                                      validator: (v) {
                                        if (_isRestrictedChangesRequested) {
                                          return null;
                                        }
                                        if ((_jobType == 1 &&
                                                _shifts.isNotEmpty) ||
                                            (_jobType == 2 &&
                                                _recurringShifts.isNotEmpty)) {
                                          return null;
                                        }
                                        if (v == null || v.trim().isEmpty) {
                                          return 'Chọn giờ bắt đầu';
                                        }
                                        return null;
                                      },
                                      onTap: _isRestrictedChangesRequested
                                          ? null
                                          : () => _pickTime(
                                                _shiftStartController,
                                                defaultTime: const TimeOfDay(
                                                    hour: 8, minute: 0),
                                              ),
                                    ),
                                  ),
                                  const SizedBox(width: 10),
                                  Expanded(
                                    child: _buildCompactPickerField(
                                      controller: _shiftEndController,
                                      label: 'Giờ kết thúc',
                                      hint: 'VD: 12:00',
                                      icon: Icons.access_time_rounded,
                                      enabled: !_isRestrictedChangesRequested,
                                      validator: (v) {
                                        if (_isRestrictedChangesRequested) {
                                          return null;
                                        }
                                        if ((_jobType == 1 &&
                                                _shifts.isNotEmpty) ||
                                            (_jobType == 2 &&
                                                _recurringShifts.isNotEmpty)) {
                                          return null;
                                        }
                                        if (v == null || v.trim().isEmpty) {
                                          return 'Chọn giờ kết thúc';
                                        }
                                        return null;
                                      },
                                      onTap: _isRestrictedChangesRequested
                                          ? null
                                          : () => _pickTime(
                                                _shiftEndController,
                                                defaultTime: const TimeOfDay(
                                                    hour: 12, minute: 0),
                                              ),
                                    ),
                                  ),
                                ],
                              ),
                              _buildShiftDurationPreview(),
                              const SizedBox(height: 10),
                              const Text(
                                'Ngày làm trong tuần',
                                style: TextStyle(
                                  fontSize: 13,
                                  fontWeight: FontWeight.w600,
                                  color: AppColors.textPrimary,
                                ),
                              ),
                              const SizedBox(height: 6),
                              Wrap(
                                spacing: 6,
                                runSpacing: 6,
                                children: List.generate(7, (idx) {
                                  final day = idx + 1;
                                  final label = day == 7 ? 'CN' : 'T${day + 1}';
                                  final selected = _recurDays.contains(day);
                                  return FilterChip(
                                    label: Text(label),
                                    selected: selected,
                                    onSelected: _isRestrictedChangesRequested
                                        ? null
                                        : (v) {
                                            setState(() {
                                              if (v) {
                                                if (!_recurDays.contains(day)) {
                                                  _recurDays.add(day);
                                                }
                                              } else {
                                                _recurDays.remove(day);
                                              }
                                            });
                                          },
                                  );
                                }),
                              ),
                              const SizedBox(height: 10),
                              Wrap(
                                spacing: 8,
                                runSpacing: 8,
                                children: [
                                  if (_editingRecurringIndex != null)
                                    FilledButton.icon(
                                      onPressed: _isRestrictedChangesRequested
                                          ? null
                                          : _addRecurringShift,
                                      icon: const Icon(Icons.check_rounded,
                                          size: 18),
                                      label: const Text('Lưu thay đổi nhóm ca'),
                                    )
                                  else
                                    OutlinedButton.icon(
                                      onPressed: _isRestrictedChangesRequested
                                          ? null
                                          : _addRecurringShift,
                                      icon: const Icon(Icons.add_circle_outline,
                                          size: 18),
                                      label: const Text('Thêm nhóm ca lặp'),
                                    ),
                                  if (_editingRecurringIndex != null)
                                    OutlinedButton(
                                      onPressed: _cancelEditRecurringShift,
                                      child: const Text('Hủy'),
                                    ),
                                ],
                              ),
                              if (_recurringShifts.isNotEmpty) ...[
                                const SizedBox(height: 12),
                                Text(
                                  'Nhóm ca đã thêm (${_recurringShifts.length}):',
                                  style: const TextStyle(
                                    fontSize: 12.5,
                                    fontWeight: FontWeight.w600,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                                const SizedBox(height: 8),
                                Column(
                                  children: List.generate(
                                      _recurringShifts.length, (idx) {
                                    final r = _recurringShifts[idx];
                                    final isRowEditing =
                                        _editingRecurringIndex == idx;
                                    final isLocked =
                                        _isRestrictedChangesRequested ||
                                            (_hasApplications &&
                                                r['id'] != null);
                                    final name =
                                        (r['shiftName'] ?? '').toString().trim();
                                    return Container(
                                      margin: const EdgeInsets.only(bottom: 8),
                                      padding: const EdgeInsets.symmetric(
                                        horizontal: 12,
                                        vertical: 10,
                                      ),
                                      decoration: BoxDecoration(
                                        color: isRowEditing
                                            ? AppColors.sky
                                                .withValues(alpha: 0.45)
                                            : AppColors.snow,
                                        borderRadius: BorderRadius.circular(12),
                                        border: Border.all(
                                          color: isRowEditing
                                              ? AppColors.primary
                                              : AppColors.border,
                                          width: isRowEditing ? 1.5 : 1,
                                        ),
                                      ),
                                      child: Row(
                                        children: [
                                          Expanded(
                                            child: Column(
                                              crossAxisAlignment:
                                                  CrossAxisAlignment.start,
                                              children: [
                                                Text(
                                                  name.isNotEmpty
                                                      ? name
                                                      : 'Nhóm ca ${idx + 1}',
                                                  style: const TextStyle(
                                                    fontSize: 13,
                                                    fontWeight: FontWeight.w700,
                                                    color:
                                                        AppColors.textPrimary,
                                                  ),
                                                ),
                                                const SizedBox(height: 2),
                                                Text(
                                                  '${_formatDaysLabel(r['daysOfWeek'].toString())} · ${_shortHHmm(r['startTime'].toString())}–${_shortHHmm(r['endTime'].toString())} (${r['vacancies']} người)',
                                                  style: const TextStyle(
                                                    fontSize: 12,
                                                    color:
                                                        AppColors.textSecondary,
                                                  ),
                                                ),
                                                const SizedBox(height: 2),
                                                Text(
                                                  '${_formatDisplayDate(r['startDate'].toString())} → ${_formatDisplayDate(r['endDate'].toString())}',
                                                  style: const TextStyle(
                                                    fontSize: 11.5,
                                                    color: AppColors.textMuted,
                                                  ),
                                                ),
                                              ],
                                            ),
                                          ),
                                          if (!isLocked) ...[
                                            IconButton(
                                              tooltip: isRowEditing
                                                  ? 'Hủy sửa nhóm ca'
                                                  : 'Sửa nhóm ca',
                                              visualDensity:
                                                  VisualDensity.compact,
                                              onPressed: () => isRowEditing
                                                  ? _cancelEditRecurringShift()
                                                  : _startEditRecurringShift(
                                                      idx),
                                              icon: Icon(
                                                isRowEditing
                                                    ? Icons.close_rounded
                                                    : Icons.edit_outlined,
                                                size: 18,
                                                color: AppColors.primary,
                                              ),
                                            ),
                                            IconButton(
                                              tooltip: 'Xóa nhóm ca',
                                              visualDensity:
                                                  VisualDensity.compact,
                                              onPressed: () =>
                                                  _removeRecurringShiftAt(idx),
                                              icon: const Icon(
                                                Icons.delete_outline_rounded,
                                                size: 18,
                                                color: AppColors.error,
                                              ),
                                            ),
                                          ],
                                        ],
                                      ),
                                    );
                                  }),
                                ),
                              ],
                            ] else ...[
                              const Text(
                                'Thời hạn bàn giao & chỉ tiêu dự án',
                                style: TextStyle(
                                  fontSize: 14.5,
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.textPrimary,
                                ),
                              ),
                              const SizedBox(height: 10),
                              Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Expanded(
                                    flex: 3,
                                    child: _buildCompactPickerField(
                                      controller: _deadlineController,
                                      label: 'Ngày hạn bàn giao',
                                      hint: 'Chọn ngày',
                                      icon: Icons.calendar_today_outlined,
                                      enabled: !_isRestrictedChangesRequested,
                                      validator: (v) {
                                        if (_isRestrictedChangesRequested) {
                                          return null;
                                        }
                                        if (v == null || v.trim().isEmpty) {
                                          return 'Chọn hạn bàn giao';
                                        }
                                        return null;
                                      },
                                      onTap: _isRestrictedChangesRequested
                                          ? null
                                          : () => _pickDate(
                                                _deadlineController,
                                                defaultDaysFromToday: 14,
                                              ),
                                    ),
                                  ),
                                  const SizedBox(width: 8),
                                  Expanded(
                                    flex: 2,
                                    child: _buildCompactPickerField(
                                      controller: _deadlineTimeController,
                                      label: 'Giờ bàn giao',
                                      hint: '23:59',
                                      icon: Icons.access_time_rounded,
                                      enabled: !_isRestrictedChangesRequested,
                                      onTap: _isRestrictedChangesRequested
                                          ? null
                                          : () => _pickTime(
                                                _deadlineTimeController,
                                                defaultTime: const TimeOfDay(
                                                    hour: 23, minute: 59),
                                              ),
                                    ),
                                  ),
                                ],
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _vacanciesController,
                                label: 'Số người cần tuyển (1 - 20)',
                                hint: 'VD: 2',
                                enabled: !_isRestrictedChangesRequested,
                                keyboardType: TextInputType.number,
                                inputFormatters: [
                                  FilteringTextInputFormatter.digitsOnly,
                                ],
                                autovalidateMode:
                                    _fieldValidateMode('vacancies', 1),
                                onChanged: (_) => _markTouched('vacancies'),
                                validator: (v) {
                                  final n = int.tryParse(v?.trim() ?? '') ?? 0;
                                  if (n < 1 || n > 20) return 'Từ 1 - 20';
                                  return null;
                                },
                              ),
                            ],
                            const Divider(height: 28),
                            const Text(
                              'Hạn đóng nhận hồ sơ',
                              style: TextStyle(
                                fontSize: 14.5,
                                fontWeight: FontWeight.w700,
                                color: AppColors.textPrimary,
                              ),
                            ),
                            const SizedBox(height: 10),
                            Row(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Expanded(
                                  flex: 3,
                                  child: _buildCompactPickerField(
                                    controller: _expiredDateController,
                                    label: 'Ngày hết hạn nộp',
                                    hint: 'Chọn ngày',
                                    icon: Icons.event_available_outlined,
                                    enabled: !_isRestrictedChangesRequested,
                                    validator: (v) {
                                      if (_isRestrictedChangesRequested) {
                                        return null;
                                      }
                                      if (v == null || v.trim().isEmpty) {
                                        return 'Chọn hạn nhận hồ sơ';
                                      }
                                      return null;
                                    },
                                    onTap: _isRestrictedChangesRequested
                                        ? null
                                        : () => _pickDate(
                                              _expiredDateController,
                                              defaultDaysFromToday: 1,
                                            ),
                                  ),
                                ),
                                const SizedBox(width: 10),
                                Expanded(
                                  flex: 2,
                                  child: _buildCompactPickerField(
                                    controller: _expiredTimeController,
                                    label: 'Giờ đóng đơn',
                                    hint: '23:59',
                                    icon: Icons.access_time_rounded,
                                    enabled: !_isRestrictedChangesRequested,
                                    onTap: _isRestrictedChangesRequested
                                        ? null
                                        : () => _pickTime(
                                              _expiredTimeController,
                                              defaultTime: const TimeOfDay(
                                                  hour: 23, minute: 59),
                                            ),
                                  ),
                                ),
                              ],
                            ),
                          ] else ...[
                            CustomTextField(
                              controller: _descriptionController,
                              label: 'Mô tả công việc chi tiết',
                              hint:
                                  'Mô tả các công việc chính, môi trường làm việc, quyền lợi...',
                              maxLines: 5,
                              autovalidateMode:
                                  _fieldValidateMode('description', 2),
                              onChanged: (_) => _markTouched('description'),
                              validator: (v) {
                                final t = v?.trim() ?? '';
                                if (t.length < 10) {
                                  return 'Mô tả cần ít nhất 10 ký tự';
                                }
                                if (t.length > 2000) {
                                  return 'Mô tả tối đa 2000 ký tự';
                                }
                                return null;
                              },
                            ),
                            const SizedBox(height: 14),
                            CustomTextField(
                              controller: _requirementsController,
                              label: 'Yêu cầu ứng viên (tùy chọn)',
                              hint:
                                  'vd: Đúng giờ, giao tiếp lịch sự, ưu tiên sinh viên...',
                              maxLines: 3,
                              autovalidateMode:
                                  _fieldValidateMode('requirements', 2),
                              onChanged: (_) => _markTouched('requirements'),
                              validator: (v) {
                                final t = v?.trim() ?? '';
                                if (t.length > 2000) {
                                  return 'Yêu cầu ứng viên tối đa 2000 ký tự';
                                }
                                return null;
                              },
                            ),
                            const SizedBox(height: 14),
                            const Text(
                              'Tiêu chí AI sàng lọc ứng viên (tùy chọn)',
                              style: TextStyle(
                                fontSize: 13.5,
                                fontWeight: FontWeight.w600,
                                color: AppColors.textPrimary,
                              ),
                            ),
                            const SizedBox(height: 8),
                            if (_hasApplications)
                              const Padding(
                                padding: EdgeInsets.only(bottom: 8),
                                child: Text(
                                  'Tin đã có ứng viên nên không thể sửa đổi bộ tiêu chí AI.',
                                  style: TextStyle(
                                    fontSize: 12,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              ),
                            if (!_hasApplications) ...[
                              Row(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Expanded(
                                    child: CustomTextField(
                                      controller: _criterionNameController,
                                      label: 'Tên tiêu chí',
                                      hint: 'vd: Giao tiếp',
                                    ),
                                  ),
                                  const SizedBox(width: 8),
                                  Expanded(
                                    child: CustomTextField(
                                      controller: _criterionValController,
                                      label: 'Mức yêu cầu',
                                      hint: 'vd: Khá trở lên',
                                    ),
                                  ),
                                  const SizedBox(width: 8),
                                  Padding(
                                    padding: const EdgeInsets.only(top: 25),
                                    child: SizedBox(
                                      height: 48,
                                      width: 48,
                                      child: IconButton.filledTonal(
                                        onPressed: _addCriterion,
                                        tooltip: 'Thêm tiêu chí',
                                        icon: const Icon(Icons.add),
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                              CheckboxListTile(
                                contentPadding: EdgeInsets.zero,
                                controlAffinity:
                                    ListTileControlAffinity.leading,
                                dense: true,
                                value: _criterionRequired,
                                onChanged: (v) => setState(
                                    () => _criterionRequired = v ?? true),
                                title: const Text(
                                  'Tiêu chí bắt buộc (*)',
                                  style: TextStyle(
                                    fontSize: 13,
                                    fontWeight: FontWeight.w500,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                              ),
                            ],
                            if (_criteria.isNotEmpty) ...[
                              const SizedBox(height: 4),
                              Wrap(
                                spacing: 6,
                                runSpacing: 6,
                                children: _criteria
                                    .map(
                                      (c) => Chip(
                                        label: Text(
                                          '${c['criterionName']}: ${c['criterionValue']}${c['isRequired'] == true ? ' (*)' : ''}',
                                          style:
                                              const TextStyle(fontSize: 12.5),
                                        ),
                                        onDeleted: _hasApplications
                                            ? null
                                            : () => setState(
                                                () => _criteria.remove(c)),
                                      ),
                                    )
                                    .toList(),
                              ),
                            ],
                            const SizedBox(height: 12),
                            SwitchListTile(
                              contentPadding: EdgeInsets.zero,
                              title: const Text(
                                'Tin tuyển gấp',
                                style: TextStyle(
                                  fontSize: 14,
                                  fontWeight: FontWeight.w600,
                                  color: AppColors.textPrimary,
                                ),
                              ),
                              subtitle: Text(
                                _isOpenEditing
                                    ? 'Không thể bật hoặc tắt Tin tuyển gấp sau khi tin đã công khai'
                                    : 'Ưu tiên hiển thị nổi bật (sử dụng 1 lượt tin gấp)',
                                style: const TextStyle(
                                  fontSize: 12,
                                  color: AppColors.textSecondary,
                                ),
                              ),
                              value: _urgent,
                              onChanged: _isOpenEditing
                                  ? null
                                  : (v) => setState(() => _urgent = v),
                            ),
                            if (!_isOpenEditing)
                              SwitchListTile(
                                contentPadding: EdgeInsets.zero,
                                title: const Text(
                                  'Công khai tin tuyển dụng ngay',
                                  style: TextStyle(
                                    fontSize: 14,
                                    fontWeight: FontWeight.w600,
                                    color: AppColors.textPrimary,
                                  ),
                                ),
                                subtitle: const Text(
                                  'Tắt nếu muốn lưu bản nháp (chưa trừ lượt đăng)',
                                  style: TextStyle(
                                    fontSize: 12,
                                    color: AppColors.textSecondary,
                                  ),
                                ),
                                value: _publishNow,
                                onChanged: (v) =>
                                    setState(() => _publishNow = v),
                              ),
                          ],
                        ],
                      ),
                    ),
                  ),
                ),
              ),
            ),
          ),
        ],
      ),
      bottomNavigationBar: Container(
        decoration: const BoxDecoration(
          color: RecruiterPalette.surface,
          border: Border(top: BorderSide(color: RecruiterPalette.border)),
        ),
        child: SafeArea(
          top: false,
          child: Padding(
            padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
            child: _isEditing
                ? Row(
                    children: [
                      if (_currentStep > 0)
                        IconButton.outlined(
                          tooltip: 'Bước trước',
                          onPressed: () => _goToStep(_currentStep - 1),
                          icon: const Icon(Icons.chevron_left_rounded),
                        ),
                      if (_currentStep < 2) ...[
                        if (_currentStep > 0) const SizedBox(width: 6),
                        IconButton.outlined(
                          tooltip: 'Bước tiếp theo',
                          onPressed: () => _goToStep(_currentStep + 1),
                          icon: const Icon(Icons.chevron_right_rounded),
                        ),
                      ],
                      const SizedBox(width: 10),
                      Expanded(
                        child: ElevatedButton.icon(
                          key: const Key('submit_job_form_button'),
                          onPressed: rec.isSubmitting ? null : _submit,
                          icon: const Icon(Icons.save_rounded, size: 18),
                          label: Text(submitLabel),
                        ),
                      ),
                    ],
                  )
                : Row(
                    children: [
                      if (_currentStep > 0) ...[
                        OutlinedButton.icon(
                          style: OutlinedButton.styleFrom(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 14, vertical: 13),
                          ),
                          onPressed: () => _goToStep(_currentStep - 1),
                          icon: const Icon(Icons.arrow_back_rounded, size: 17),
                          label: const Text(
                            'Quay lại',
                            maxLines: 1,
                            softWrap: false,
                          ),
                        ),
                        const SizedBox(width: 10),
                      ],
                      if (_currentStep < 2)
                        Expanded(
                          child: FilledButton.icon(
                            style: FilledButton.styleFrom(
                              backgroundColor: RecruiterPalette.brand,
                              padding: const EdgeInsets.symmetric(vertical: 13),
                            ),
                            onPressed: () {
                              setState(
                                  () => _attemptedSteps.add(_currentStep));
                              _formKey.currentState?.validate();
                              if (_currentStep == 0 && !_validateStep0()) {
                                return;
                              }
                              if (_currentStep == 1 && !_validateStep1()) {
                                return;
                              }
                              _goToStep(_currentStep + 1);
                            },
                            icon: const Icon(Icons.arrow_forward_rounded,
                                size: 17),
                            label: Text(
                              _currentStep == 0
                                  ? 'Tiếp theo: Lịch làm'
                                  : 'Tiếp theo: Nội dung',
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                        )
                      else
                        Expanded(
                          child: ElevatedButton.icon(
                            key: const Key('submit_job_form_button'),
                            onPressed: rec.isSubmitting ? null : _submit,
                            icon: const Icon(Icons.publish_rounded, size: 18),
                            label: Text(
                              submitLabel,
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                        ),
                    ],
                  ),
          ),
        ),
      ),
      ),
    );
  }
}
