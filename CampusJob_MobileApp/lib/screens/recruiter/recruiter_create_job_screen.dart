import 'package:flutter/material.dart';
import '../../widgets/recruiter_ui_kit.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';
import 'recruiter_packages_screen.dart';
import '../../core/constants/app_colors.dart';
import '../../models/recruiter_model.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/custom_text_field.dart';

class RecruiterCreateJobScreen extends StatefulWidget {
  final RecruiterJobDetailDto? editingJob;

  const RecruiterCreateJobScreen({super.key, this.editingJob});

  @override
  State<RecruiterCreateJobScreen> createState() =>
      _RecruiterCreateJobScreenState();
}

class _RecruiterCreateJobScreenState extends State<RecruiterCreateJobScreen> {
  final _formKey = GlobalKey<FormState>();
  final _titleController = TextEditingController();
  final _addressController = TextEditingController();
  final _salaryController = TextEditingController();
  final _descriptionController = TextEditingController();
  final _requirementsController = TextEditingController();
  final _vacanciesController = TextEditingController(text: '2');
  final _criterionNameController = TextEditingController();
  final _criterionValController = TextEditingController();

  // SpecificShift & RecurringShift inputs
  final _shiftDateController = TextEditingController(
    text: _toIsoDate(DateTime.now().add(const Duration(days: 3))),
  );
  final _recurEndDateController = TextEditingController(
    text: _toIsoDate(DateTime.now().add(const Duration(days: 30))),
  );
  final _shiftStartController = TextEditingController(text: '08:00');
  final _shiftEndController = TextEditingController(text: '12:00');

  // Project deadline & job application expiration
  final _deadlineController = TextEditingController(
    text: _toIsoDate(DateTime.now().add(const Duration(days: 14))),
  );
  final _deadlineTimeController = TextEditingController(text: '23:59');
  final _expiredDateController = TextEditingController(
    text: _toIsoDate(DateTime.now().add(const Duration(days: 2))),
  );
  final _expiredTimeController = TextEditingController(text: '23:59');

  int? _categoryId;
  int _jobType = 1; // 1: SpecificShift, 2: Recurring, 3: Project
  String _salaryType = 'HOURLY';
  bool _urgent = false;
  bool _isRemote = false;
  bool _publishNow = true;
  bool _criterionRequired = true;
  List<int> _recurDays = [1, 2, 3, 4, 5];

  final List<Map<String, dynamic>> _shifts = [];
  final List<Map<String, dynamic>> _recurringShifts = [];
  final List<Map<String, dynamic>> _criteria = [];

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

  static bool _rangeContainsAnyWeekday(
    DateTime start,
    DateTime end,
    List<int> daysOfWeek,
  ) {
    if (daysOfWeek.isEmpty || end.isBefore(start)) return false;
    final daySet = daysOfWeek.toSet();
    final diffDays = end.difference(start).inDays;
    final limit = diffDays >= 6 ? 6 : diffDays;
    for (int i = 0; i <= limit; i++) {
      if (daySet.contains(start.add(Duration(days: i)).weekday)) {
        return true;
      }
    }
    return false;
  }

  static List<int> _parseDaysOfWeek(String raw) {
    return raw
        .replaceAll('[', '')
        .replaceAll(']', '')
        .split(',')
        .map((e) => int.tryParse(e.trim()))
        .whereType<int>()
        .where((d) => d >= 1 && d <= 7)
        .toList();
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

  @override
  void initState() {
    super.initState();
    final job = widget.editingJob;
    if (job != null) {
      _titleController.text = job.title;
      _descriptionController.text = job.description;
      _requirementsController.text = job.requirements ?? '';
      _addressController.text = job.address;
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
        final dl = DateTime.tryParse(job.deadline!)?.toLocal();
        if (dl != null) {
          _deadlineController.text = _toIsoDate(dl);
          _deadlineTimeController.text =
              '${dl.hour.toString().padLeft(2, '0')}:${dl.minute.toString().padLeft(2, '0')}';
        } else {
          _deadlineController.text = job.deadline!.split('T').first;
        }
      }
      if (job.expiredAtUtc != null && job.expiredAtUtc!.isNotEmpty) {
        final exp = DateTime.tryParse(job.expiredAtUtc!)?.toLocal();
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
        _shiftDateController.text = first.workDate.split('T').first;
        _shiftStartController.text = _shortHHmm(first.startTime);
        _shiftEndController.text = _shortHHmm(first.endTime);
        _vacanciesController.text =
            '${first.vacancies < 1 ? 1 : first.vacancies}';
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
        final first = job.recurringShifts.first;
        _shiftDateController.text = first.startDate.split('T').first;
        _recurEndDateController.text = first.endDate.split('T').first;
        _shiftStartController.text = _shortHHmm(first.startTime);
        _shiftEndController.text = _shortHHmm(first.endTime);
        _vacanciesController.text =
            '${first.vacancies < 1 ? 1 : first.vacancies}';
        final parsedDays = first.daysOfWeek
            .replaceAll('[', '')
            .replaceAll(']', '')
            .split(',')
            .map((e) => int.tryParse(e.trim()))
            .whereType<int>()
            .where((d) => d >= 1 && d <= 7)
            .toList();
        if (parsedDays.isNotEmpty) {
          _recurDays = parsedDays;
        }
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

    WidgetsBinding.instance.addPostFrameCallback((_) async {
      final rec = context.read<RecruiterProvider>();
      await rec.fetchCategories();
      if (mounted && rec.categories.isNotEmpty && _categoryId == null) {
        setState(() => _categoryId = rec.categories.first.categoryId);
      }
      if (mounted &&
          !_isEditing &&
          _addressController.text.isEmpty &&
          (rec.profile?.companyAddress?.isNotEmpty ?? false)) {
        _addressController.text = rec.profile!.companyAddress!;
      }
    });
  }

  @override
  void dispose() {
    _titleController.dispose();
    _addressController.dispose();
    _salaryController.dispose();
    _descriptionController.dispose();
    _requirementsController.dispose();
    _vacanciesController.dispose();
    _criterionNameController.dispose();
    _criterionValController.dispose();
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
  }) async {
    final now = DateTime.now();
    final today = DateTime(now.year, now.month, now.day);
    final initial = DateTime.tryParse(controller.text.trim()) ?? today;
    final minDate = firstDate ?? today;
    final safeInitial = initial.isBefore(minDate) ? minDate : initial;

    final picked = await showDatePicker(
      context: context,
      initialDate: safeInitial,
      firstDate: minDate,
      lastDate: DateTime(now.year + 2, 12, 31),
    );
    if (picked != null && mounted) {
      setState(() => controller.text = _toIsoDate(picked));
    }
  }

  Future<void> _pickTime(TextEditingController controller) async {
    final parts = _shortHHmm(controller.text).split(':');
    final initial = TimeOfDay(
      hour: int.tryParse(parts[0]) ?? 8,
      minute: int.tryParse(parts[1]) ?? 0,
    );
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

  void _addShift() {
    if (_shifts.length >= 10) {
      _showNotice('Mỗi tin chỉ thiết lập tối đa 10 ca làm việc.');
      return;
    }
    if (!_validateShiftInputs()) return;
    final vac = int.tryParse(_vacanciesController.text.trim()) ?? 1;
    final candidate = <String, dynamic>{
      'workDate': _shiftDateController.text.trim(),
      'startTime': _normalizeTimeHHmmss(_shiftStartController.text),
      'endTime': _normalizeTimeHHmmss(_shiftEndController.text),
      'vacancies': vac.clamp(1, 20),
    };
    if (_shifts.any((existing) => _shiftsOverlap(existing, candidate))) {
      _showNotice('Khung giờ ca này bị trùng hoặc chồng lấn với ca đã thêm.');
      return;
    }
    setState(() {
      _shifts.add(candidate);
    });
  }

  void _addRecurringShift() {
    if (_recurringShifts.length >= 10) {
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
    if (!_rangeContainsAnyWeekday(start, end, _recurDays)) {
      _showNotice(
        'Khoảng thời gian từ ngày bắt đầu đến ngày kết thúc không chứa thứ nào đã chọn.',
      );
      return;
    }
    final vac = int.tryParse(_vacanciesController.text.trim()) ?? 1;
    final sortedDays = [..._recurDays]..sort();
    setState(() {
      _recurringShifts.add({
        'shiftName':
            'Ca (${_shortHHmm(_shiftStartController.text)}-${_shortHHmm(_shiftEndController.text)})',
        'daysOfWeek': '[${sortedDays.join(',')}]',
        'startTime': _normalizeTimeHHmmss(_shiftStartController.text),
        'endTime': _normalizeTimeHHmmss(_shiftEndController.text),
        'startDate': _shiftDateController.text.trim(),
        'endDate': _recurEndDateController.text.trim(),
        'vacancies': vac.clamp(1, 20),
      });
    });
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
      'SHIFT' => (50000, 5000000, '50.000 - 5.000.000đ / ca'),
      'DAILY' => (100000, 10000000, '100.000 - 10.000.000đ / ngày'),
      'MONTHLY' => (1000000, 50000000, '1.000.000 - 50.000.000đ / tháng'),
      'PROJECT' => (50000, 100000000, '50.000 - 100.000.000đ / dự án'),
      _ => (10000, 1000000, '10.000 - 1.000.000đ / giờ'),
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

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;
    if (_categoryId == null) {
      _showNotice('Vui lòng chọn ngành nghề.');
      return;
    }

    final isLockedAppliedRevision = _isRestrictedChangesRequested;
    final expiredAt = _parseLocalDateTime(
      _expiredDateController.text,
      _expiredTimeController.text,
    );
    final now = DateTime.now();
    if (!isLockedAppliedRevision) {
      if (expiredAt == null || !expiredAt.isAfter(now)) {
        _showNotice('Hạn đóng nhận hồ sơ phải nằm trong tương lai.');
        return;
      }
      final lifetimeAnchor = (_isOpenEditing &&
              widget.editingJob?.createdAtUtc.isNotEmpty == true)
          ? (DateTime.tryParse(widget.editingJob!.createdAtUtc)?.toLocal() ??
              now)
          : now;
      if (expiredAt.isAfter(lifetimeAnchor.add(const Duration(days: 60)))) {
        _showNotice(
          _isOpenEditing
              ? 'Hạn nhận hồ sơ không được vượt quá 60 ngày kể từ ngày tạo tin.'
              : 'Hạn nhận hồ sơ không được vượt quá 60 ngày kể từ hôm nay.',
        );
        return;
      }

      if (_jobType == 1 && _shifts.isEmpty && !_validateShiftInputs()) return;
      if (_jobType == 2 && _recurringShifts.isEmpty) {
        if (_recurDays.isEmpty || !_validateShiftInputs(isRecurring: true)) {
          return;
        }
        final start = DateTime.tryParse(_shiftDateController.text.trim());
        final end = DateTime.tryParse(_recurEndDateController.text.trim());
        if (start == null || end == null || end.isBefore(start)) {
          _showNotice('Ngày kết thúc chu kỳ phải sau hoặc bằng ngày bắt đầu.');
          return;
        }
        if (!_rangeContainsAnyWeekday(start, end, _recurDays)) {
          _showNotice(
            'Khoảng thời gian từ ngày bắt đầu đến ngày kết thúc không chứa thứ nào đã chọn.',
          );
          return;
        }
      }
    }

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
    final recurringPayload = _jobType == 2
        ? (_recurringShifts.isNotEmpty
            ? _recurringShifts
            : [
                {
                  'shiftName':
                      'Ca (${_shortHHmm(_shiftStartController.text)}-${_shortHHmm(_shiftEndController.text)})',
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
              _showNotice('Các ca làm việc trong tin không được trùng hoặc chồng lấn giờ nhau.');
              return;
            }
          }
        }
      }
      if (_jobType == 2 && recurringPayload.isNotEmpty) {
        for (final r in recurringPayload) {
          final rs = DateTime.tryParse((r['startDate'] ?? '').toString());
          final re = DateTime.tryParse((r['endDate'] ?? '').toString());
          final rDays = _parseDaysOfWeek((r['daysOfWeek'] ?? '').toString());
          if (rs == null ||
              re == null ||
              re.isBefore(rs) ||
              !_rangeContainsAnyWeekday(rs, re, rDays)) {
            _showNotice(
              'Mỗi nhóm ca lặp cần có khoảng ngày hợp lệ và chứa ít nhất 1 thứ đã chọn.',
            );
            return;
          }
        }
      }
    }

    if (!isLockedAppliedRevision && expiredAt != null) {
      final expiredDateOnly =
          DateTime(expiredAt.year, expiredAt.month, expiredAt.day);
      if (_jobType == 1 && shiftsPayload.isNotEmpty) {
        final shiftDates = shiftsPayload
            .map((s) => DateTime.tryParse(s['workDate'].toString()))
            .whereType<DateTime>()
            .toList()
          ..sort();
        if (shiftDates.isNotEmpty && expiredDateOnly.isAfter(shiftDates.first)) {
          _showNotice(
            'Hạn nhận hồ sơ không được sau ngày làm việc sớm nhất (${_formatDisplayDate(_toIsoDate(shiftDates.first))}).',
          );
          return;
        }
      } else if (_jobType == 2 && recurringPayload.isNotEmpty) {
        final startDates = recurringPayload
            .map((r) => DateTime.tryParse(r['startDate'].toString()))
            .whereType<DateTime>()
            .toList()
          ..sort();
        if (startDates.isNotEmpty && expiredDateOnly.isAfter(startDates.first)) {
          _showNotice(
            'Hạn nhận hồ sơ không được sau ngày bắt đầu lịch lặp sớm nhất (${_formatDisplayDate(_toIsoDate(startDates.first))}).',
          );
          return;
        }
      }
    }

    final provider = context.read<RecruiterProvider>();
    final resolvedAddress =
        _isRemote ? 'Làm việc trực tuyến (Online)' : _addressController.text;
    if (!isLockedAppliedRevision && expiredAt != null) {
      if (_jobType == 1) {
        DateTime? earliest;
        for (final s in shiftsPayload) {
          final dt = _parseLocalDateTime(
            (s['workDate'] ?? '').toString(),
            (s['startTime'] ?? '00:00').toString(),
          );
          if (dt != null && (earliest == null || dt.isBefore(earliest))) {
            earliest = dt;
          }
        }
        if (earliest != null && expiredAt.isAfter(earliest)) {
          _showNotice(
              'Hạn đóng nhận hồ sơ phải trước hoặc bằng giờ bắt đầu ca sớm nhất.');
          return;
        }
      } else if (_jobType == 2) {
        DateTime? earliest;
        for (final s in recurringPayload) {
          final dt = _parseLocalDateTime(
            (s['startDate'] ?? '').toString(),
            (s['startTime'] ?? '00:00').toString(),
          );
          if (dt != null && (earliest == null || dt.isBefore(earliest))) {
            earliest = dt;
          }
        }
        if (earliest != null && expiredAt.isAfter(earliest)) {
          _showNotice(
              'Hạn đóng nhận hồ sơ phải trước hoặc bằng ngày bắt đầu chu kỳ sớm nhất.');
          return;
        }
      }
    }

    final resolvedDeadline = _jobType == 3
        ? _parseLocalDateTime(
            _deadlineController.text,
            _deadlineTimeController.text,
          )
        : null;
    if (!isLockedAppliedRevision &&
        _jobType == 3 &&
        (resolvedDeadline == null ||
            !resolvedDeadline.isAfter(now) ||
            (expiredAt != null && !resolvedDeadline.isAfter(expiredAt)))) {
      _showNotice(
          'Hạn bàn giao dự án phải ở trong tương lai và sau hạn đóng nhận hồ sơ.');
      return;
    }

    final requiresQuota = (!_isEditing || !_isOpenEditing) && _publishNow;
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

    final bool ok;
    if (_isEditing) {
      ok = await provider.updateJobPosting(
        jobId: widget.editingJob!.id,
        categoryId: _categoryId!,
        title: _titleController.text,
        description: _descriptionController.text,
        requirements: _requirementsController.text,
        urgent: _urgent,
        address: resolvedAddress,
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
      );
    } else {
      ok = await provider.createJobPosting(
        categoryId: _categoryId!,
        title: _titleController.text,
        description: _descriptionController.text,
        requirements: _requirementsController.text,
        urgent: _urgent,
        address: resolvedAddress,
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
      );
    }

    if (!mounted) return;
    if (ok) {
      final successText = _isEditing
          ? (widget.editingJob!.managerModerationStatus == 'CHANGES_REQUESTED'
              ? 'Đã cập nhật & gửi duyệt lại thành công!'
              : 'Cập nhật tin tuyển dụng thành công!')
          : (_publishNow
              ? 'Đăng tin tuyển dụng thành công!'
              : 'Đã lưu tin ở dạng bản nháp.');
      _showNotice(successText, color: AppColors.success);
      Navigator.pop(context, true);
    } else {
      _showNotice(
        provider.errorMessage ??
            (_isEditing
                ? 'Không thể cập nhật tin tuyển dụng.'
                : 'Không thể tạo tin tuyển dụng.'),
        color: AppColors.error,
      );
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
    };
    final nums = raw
        .replaceAll('[', '')
        .replaceAll(']', '')
        .split(',')
        .map((e) => int.tryParse(e.trim()))
        .whereType<int>()
        .toList()
      ..sort();
    return nums.map((n) => names[n] ?? 'T$n').join(', ');
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final isChangesRequested = _isEditing &&
        widget.editingJob!.managerModerationStatus == 'CHANGES_REQUESTED';

    final salaryOptions = _salaryOptionsForJobType(_jobType);
    final effectiveSalaryType = _coerceSalaryType(_jobType, _salaryType);

    return Scaffold(
      backgroundColor: RecruiterPalette.canvas,
      appBar: AppBar(
        backgroundColor: RecruiterPalette.surface,
        surfaceTintColor: Colors.transparent,
        elevation: 0,
        bottom: const PreferredSize(
          preferredSize: Size.fromHeight(1),
          child: Divider(height: 1, color: RecruiterPalette.border),
        ),
        title: Text(
          _isEditing ? 'Chỉnh sửa tin tuyển dụng' : 'Đăng tin tuyển dụng mới',
          style: const TextStyle(
            fontSize: 16.5,
            fontWeight: FontWeight.w700,
            color: RecruiterPalette.ink,
          ),
        ),
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 820,
          child: Card(
            child: Padding(
              padding: const EdgeInsets.all(20),
              child: Form(
                key: _formKey,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    if ((!_isEditing || !_isOpenEditing) && rec.quota != null) ...[
                      Container(
                        padding: const EdgeInsets.symmetric(
                            horizontal: 12, vertical: 10),
                        margin: const EdgeInsets.only(bottom: 14),
                        decoration: BoxDecoration(
                          color: (rec.quota!.normalPostsRemaining <= 0 ||
                                  (_urgent &&
                                      rec.quota!.urgentPostsRemaining <= 0))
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
                        margin: const EdgeInsets.only(bottom: 16),
                        decoration: BoxDecoration(
                          color: AppColors.warningLight,
                          borderRadius: BorderRadius.circular(12),
                          border: Border.all(
                            color: AppColors.warning.withValues(alpha: 0.45),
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
                                crossAxisAlignment: CrossAxisAlignment.start,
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
                                  if (_isRestrictedChangesRequested) ...[
                                    const SizedBox(height: 6),
                                    const Text(
                                      'Tin đã công khai và có ứng viên nộp đơn — bạn chỉ được phép chỉnh sửa Tiêu đề, Mô tả và Yêu cầu ứng viên. Các trường thông tin cốt lõi đã được khóa.',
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
                    CustomTextField(
                      controller: _titleController,
                      label: 'Tiêu đề công việc',
                      hint: 'vd: Nhân viên pha chế Part-time ca sáng',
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
                            !rec.categories
                                .any((c) => c.categoryId == _categoryId))
                          DropdownMenuItem<int>(
                            value: _categoryId,
                            child: Text(
                              widget.editingJob?.categoryName.isNotEmpty == true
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
                          label: const Text('Ca lẻ cụ thể'),
                          selected: _jobType == 1,
                          onSelected: _isOpenEditing
                              ? null
                              : (_) => setState(() {
                                    _jobType = 1;
                                    _salaryType =
                                        _coerceSalaryType(1, _salaryType);
                                  }),
                        ),
                        ChoiceChip(
                          label: const Text('Lịch lặp hàng tuần'),
                          selected: _jobType == 2,
                          onSelected: _isOpenEditing
                              ? null
                              : (_) => setState(() {
                                    _jobType = 2;
                                    _salaryType =
                                        _coerceSalaryType(2, _salaryType);
                                  }),
                        ),
                        ChoiceChip(
                          label: const Text('Theo dự án / Deadline'),
                          selected: _jobType == 3,
                          onSelected: _isOpenEditing
                              ? null
                              : (_) => setState(() {
                                    _jobType = 3;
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
                                : (val) => setState(
                                      () => _salaryType =
                                          val ?? effectiveSalaryType,
                                    ),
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
                    if (!_isRemote) ...[
                      const SizedBox(height: 6),
                      CustomTextField(
                        controller: _addressController,
                        label: 'Địa điểm làm việc',
                        hint: 'Số nhà, Đường, Quận/Huyện, TP',
                        enabled: !_isRestrictedChangesRequested,
                        maxLines: 2,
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
                    ],
                    const SizedBox(height: 16),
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
                      Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Expanded(
                            flex: 3,
                            child: CustomTextField(
                              controller: _shiftDateController,
                              label: 'Ngày làm việc',
                              enabled: !_isRestrictedChangesRequested,
                              readOnly: true,
                              onTap: _isRestrictedChangesRequested
                                  ? null
                                  : () => _pickDate(_shiftDateController),
                              suffixIcon: const Icon(
                                Icons.calendar_today_outlined,
                                size: 18,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            flex: 2,
                            child: CustomTextField(
                              controller: _vacanciesController,
                              label: 'Số người cần',
                              enabled: !_isRestrictedChangesRequested,
                              keyboardType: TextInputType.number,
                              inputFormatters: [
                                FilteringTextInputFormatter.digitsOnly,
                              ],
                              validator: (v) {
                                final n = int.tryParse(v?.trim() ?? '') ?? 0;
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
                            child: CustomTextField(
                              controller: _shiftStartController,
                              label: 'Giờ bắt đầu',
                              enabled: !_isRestrictedChangesRequested,
                              readOnly: true,
                              onTap: _isRestrictedChangesRequested
                                  ? null
                                  : () => _pickTime(_shiftStartController),
                              suffixIcon: const Icon(
                                Icons.access_time_rounded,
                                size: 18,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            child: CustomTextField(
                              controller: _shiftEndController,
                              label: 'Giờ kết thúc',
                              enabled: !_isRestrictedChangesRequested,
                              readOnly: true,
                              onTap: _isRestrictedChangesRequested
                                  ? null
                                  : () => _pickTime(_shiftEndController),
                              suffixIcon: const Icon(
                                Icons.access_time_rounded,
                                size: 18,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 10),
                      Align(
                        alignment: Alignment.centerLeft,
                        child: OutlinedButton.icon(
                          onPressed:
                              _isRestrictedChangesRequested ? null : _addShift,
                          icon: const Icon(Icons.add_circle_outline, size: 18),
                          label: const Text('Thêm ca vào danh sách'),
                        ),
                      ),
                      if (_shifts.isNotEmpty) ...[
                        const SizedBox(height: 10),
                        Text(
                          'Danh sách ca đã thêm (${_shifts.length} ca):',
                          style: const TextStyle(
                            fontSize: 12.5,
                            fontWeight: FontWeight.w600,
                            color: AppColors.textSecondary,
                          ),
                        ),
                        const SizedBox(height: 6),
                        Wrap(
                          spacing: 6,
                          runSpacing: 6,
                          children: _shifts
                              .map(
                                (s) => Chip(
                                  label: Text(
                                    '${_formatDisplayDate(s['workDate'].toString())} · ${_shortHHmm(s['startTime'].toString())}–${_shortHHmm(s['endTime'].toString())} (${s['vacancies']} người)',
                                    style: const TextStyle(fontSize: 12),
                                  ),
                                  onDeleted: (_isRestrictedChangesRequested ||
                                          (_hasApplications && s['id'] != null))
                                      ? null
                                      : () => setState(() => _shifts.remove(s)),
                                ),
                              )
                              .toList(),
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
                      Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Expanded(
                            child: CustomTextField(
                              controller: _shiftDateController,
                              label: 'Từ ngày',
                              enabled: !_isRestrictedChangesRequested,
                              readOnly: true,
                              onTap: _isRestrictedChangesRequested
                                  ? null
                                  : () => _pickDate(_shiftDateController),
                              suffixIcon: const Icon(
                                Icons.calendar_today_outlined,
                                size: 18,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            child: CustomTextField(
                              controller: _recurEndDateController,
                              label: 'Đến ngày',
                              enabled: !_isRestrictedChangesRequested,
                              readOnly: true,
                              onTap: _isRestrictedChangesRequested
                                  ? null
                                  : () => _pickDate(_recurEndDateController),
                              suffixIcon: const Icon(
                                Icons.calendar_today_outlined,
                                size: 18,
                                color: AppColors.textSecondary,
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
                            child: CustomTextField(
                              controller: _shiftStartController,
                              label: 'Giờ bắt đầu',
                              enabled: !_isRestrictedChangesRequested,
                              readOnly: true,
                              onTap: _isRestrictedChangesRequested
                                  ? null
                                  : () => _pickTime(_shiftStartController),
                              suffixIcon: const Icon(
                                Icons.access_time_rounded,
                                size: 18,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            child: CustomTextField(
                              controller: _shiftEndController,
                              label: 'Giờ kết thúc',
                              enabled: !_isRestrictedChangesRequested,
                              readOnly: true,
                              onTap: _isRestrictedChangesRequested
                                  ? null
                                  : () => _pickTime(_shiftEndController),
                              suffixIcon: const Icon(
                                Icons.access_time_rounded,
                                size: 18,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                          Expanded(
                            child: CustomTextField(
                              controller: _vacanciesController,
                              label: 'Số người',
                              enabled: !_isRestrictedChangesRequested,
                              keyboardType: TextInputType.number,
                              inputFormatters: [
                                FilteringTextInputFormatter.digitsOnly,
                              ],
                              validator: (v) {
                                final n = int.tryParse(v?.trim() ?? '') ?? 0;
                                if (n < 1 || n > 20) return '1 - 20';
                                return null;
                              },
                            ),
                          ),
                        ],
                      ),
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
                      Align(
                        alignment: Alignment.centerLeft,
                        child: OutlinedButton.icon(
                          onPressed: _isRestrictedChangesRequested
                              ? null
                              : _addRecurringShift,
                          icon: const Icon(Icons.add_circle_outline, size: 18),
                          label: const Text('Thêm nhóm ca lặp'),
                        ),
                      ),
                      if (_recurringShifts.isNotEmpty) ...[
                        const SizedBox(height: 10),
                        Text(
                          'Nhóm ca đã thêm (${_recurringShifts.length}):',
                          style: const TextStyle(
                            fontSize: 12.5,
                            fontWeight: FontWeight.w600,
                            color: AppColors.textSecondary,
                          ),
                        ),
                        const SizedBox(height: 6),
                        Wrap(
                          spacing: 6,
                          runSpacing: 6,
                          children: _recurringShifts
                              .map(
                                (r) => Chip(
                                  label: Text(
                                    '${_formatDaysLabel(r['daysOfWeek'].toString())} · ${_shortHHmm(r['startTime'].toString())}–${_shortHHmm(r['endTime'].toString())} (${r['vacancies']} người)',
                                    style: const TextStyle(fontSize: 12),
                                  ),
                                  onDeleted: (_isRestrictedChangesRequested ||
                                          (_hasApplications && r['id'] != null))
                                      ? null
                                      : () => setState(
                                            () => _recurringShifts.remove(r),
                                          ),
                                ),
                              )
                              .toList(),
                        ),
                      ],
                    ] else ...[
                      Row(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Expanded(
                            flex: 3,
                            child: CustomTextField(
                              controller: _deadlineController,
                              label: 'Ngày hạn bàn giao',
                              enabled: !_isRestrictedChangesRequested,
                              readOnly: true,
                              onTap: _isRestrictedChangesRequested
                                  ? null
                                  : () => _pickDate(_deadlineController),
                              suffixIcon: const Icon(
                                Icons.calendar_today_outlined,
                                size: 18,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                          const SizedBox(width: 8),
                          Expanded(
                            flex: 2,
                            child: CustomTextField(
                              controller: _deadlineTimeController,
                              label: 'Giờ bàn giao',
                              enabled: !_isRestrictedChangesRequested,
                              readOnly: true,
                              onTap: _isRestrictedChangesRequested
                                  ? null
                                  : () => _pickTime(_deadlineTimeController),
                              suffixIcon: const Icon(
                                Icons.access_time_rounded,
                                size: 18,
                                color: AppColors.textSecondary,
                              ),
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 10),
                      CustomTextField(
                        controller: _vacanciesController,
                        label: 'Số người cần tuyển (1 - 20)',
                        enabled: !_isRestrictedChangesRequested,
                        keyboardType: TextInputType.number,
                        inputFormatters: [
                          FilteringTextInputFormatter.digitsOnly,
                        ],
                        validator: (v) {
                          final n = int.tryParse(v?.trim() ?? '') ?? 0;
                          if (n < 1 || n > 20) return 'Từ 1 - 20';
                          return null;
                        },
                      ),
                    ],
                    const SizedBox(height: 14),
                    Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Expanded(
                          flex: 3,
                          child: CustomTextField(
                            controller: _expiredDateController,
                            label: 'Hạn nhận hồ sơ',
                            enabled: !_isRestrictedChangesRequested,
                            readOnly: true,
                            onTap: _isRestrictedChangesRequested
                                ? null
                                : () => _pickDate(_expiredDateController),
                            suffixIcon: const Icon(
                              Icons.event_available_outlined,
                              size: 18,
                              color: AppColors.textSecondary,
                            ),
                          ),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          flex: 2,
                          child: CustomTextField(
                            controller: _expiredTimeController,
                            label: 'Giờ đóng đơn',
                            enabled: !_isRestrictedChangesRequested,
                            readOnly: true,
                            onTap: _isRestrictedChangesRequested
                                ? null
                                : () => _pickTime(_expiredTimeController),
                            suffixIcon: const Icon(
                              Icons.access_time_rounded,
                              size: 18,
                              color: AppColors.textSecondary,
                            ),
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 14),

                    CustomTextField(
                      controller: _descriptionController,
                      label: 'Mô tả công việc chi tiết',
                      hint:
                          'Mô tả các công việc chính, môi trường làm việc, quyền lợi...',
                      maxLines: 4,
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
                      hint: 'vd: Đúng giờ, giao tiếp lịch sự, ưu tiên sinh viên...',
                      maxLines: 2,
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
                        controlAffinity: ListTileControlAffinity.leading,
                        dense: true,
                        value: _criterionRequired,
                        onChanged: (v) =>
                            setState(() => _criterionRequired = v ?? true),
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
                                  style: const TextStyle(fontSize: 12.5),
                                ),
                                onDeleted: _hasApplications
                                    ? null
                                    : () =>
                                        setState(() => _criteria.remove(c)),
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
                        onChanged: (v) => setState(() => _publishNow = v),
                      ),
                    const SizedBox(height: 18),
                    ElevatedButton.icon(
                      key: const Key('submit_job_form_button'),
                      onPressed: rec.isSubmitting ? null : _submit,
                      icon: Icon(_isEditing
                          ? Icons.save_rounded
                          : Icons.publish_rounded),
                      label: rec.isSubmitting
                          ? const Text('Đang xử lý...')
                          : Text(
                              _isEditing
                                  ? (isChangesRequested
                                      ? 'Lưu & Gửi duyệt lại'
                                      : 'Cập nhật tin tuyển dụng')
                                  : (_publishNow
                                      ? 'Đăng tin tuyển dụng'
                                      : 'Lưu bản nháp'),
                            ),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
