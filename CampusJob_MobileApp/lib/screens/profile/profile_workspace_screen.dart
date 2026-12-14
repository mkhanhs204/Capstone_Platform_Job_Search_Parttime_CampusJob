import 'dart:io';
import 'package:cached_network_image/cached_network_image.dart';
import 'package:file_picker/file_picker.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/camera_service.dart';
import '../../core/utils/date_formatter.dart';
import '../../core/utils/external_url_opener.dart';
import '../../models/user_model.dart';
import '../../providers/auth_provider.dart';
import '../../providers/profile_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/confirm_dialog.dart';
import '../../widgets/empty_state.dart';
import '../../widgets/report_dialog.dart';

/// Không gian Hồ sơ năng lực Sinh viên (4 tab đồng bộ seeker/Me.tsx trên Web App)
class ProfileWorkspaceScreen extends StatefulWidget {
  final int initialTab;

  const ProfileWorkspaceScreen({super.key, this.initialTab = 0});

  @override
  State<ProfileWorkspaceScreen> createState() => _ProfileWorkspaceScreenState();
}

class _ProfileWorkspaceScreenState extends State<ProfileWorkspaceScreen> {
  final _introCtrl = TextEditingController();
  bool _introLoaded = false;

  int? _pickedSkillId;
  String _pickedProficiency = 'INTERMEDIATE';

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) async {
      final profileProvider = context.read<ProfileProvider>();
      final userId = context.read<AuthProvider>().currentUser?.id;
      await _loadWorkspace(profileProvider);
      if (mounted && userId != null && userId.isNotEmpty &&
          context.read<AuthProvider>().currentUser?.id == userId) {
        await profileProvider.fetchMyReviews(userId);
      }
    });
  }

  Future<void> _loadWorkspace(ProfileProvider provider) async {
    await provider.fetchProfile();
    if (!mounted || _introLoaded || provider.profile == null) return;
    _introCtrl.text = provider.profile!.selfIntroduction ?? '';
    _introLoaded = true;
  }

  @override
  void dispose() {
    _introCtrl.dispose();
    super.dispose();
  }

  void _snack(String msg, {bool error = false}) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(msg),
        backgroundColor: error ? AppColors.error : AppColors.success,
      ),
    );
  }

  String _proficiencyLabel(String? level) {
    switch ((level ?? '').toUpperCase()) {
      case '':
        return 'Chưa chọn';
      case 'BEGINNER':
        return 'Cơ bản';
      case 'ADVANCED':
        return 'Thành thạo';
      default:
        return 'Trung bình';
    }
  }

  String _employmentTypeLabel(String type) {
    switch (type.toUpperCase()) {
      case 'INTERNSHIP':
        return 'Thực tập';
      case 'OTHER':
        return 'Khác';
      case 'FULL_TIME':
        return 'Toàn thời gian';
      case 'VOLUNTEER':
        return 'Tình nguyện';
      default:
        return 'Bán thời gian';
    }
  }

  // ---- Skills handlers ----
  Future<void> _addOrUpdateSkill(JobSeekerProfileDto profile) async {
    if (_pickedSkillId == null) return;
    final current = List<Map<String, dynamic>>.from(
      profile.skills.map((s) => {
            'skillId': s.skillId,
            'proficiencyLevel': s.proficiencyLevel,
          }),
    );
    final idx = current.indexWhere((e) => e['skillId'] == _pickedSkillId);
    if (idx >= 0) {
      current[idx]['proficiencyLevel'] = _pickedProficiency;
    } else {
      current.add({
        'skillId': _pickedSkillId,
        'proficiencyLevel': _pickedProficiency,
      });
    }
    final provider = context.read<ProfileProvider>();
    final ok = await provider.updateSkills(current);
    if (!mounted) return;
    _snack(
      ok
          ? 'Đã cập nhật kỹ năng.'
          : (provider.errorMessage ?? 'Cập nhật kỹ năng thất bại.'),
      error: !ok,
    );
  }

  Future<void> _removeSkill(JobSeekerProfileDto profile, int skillId) async {
    final target = profile.skills.where((s) => s.skillId == skillId).firstOrNull;
    final confirmed = await showConfirmDialog(
      context,
      title: 'Gỡ kỹ năng khỏi hồ sơ?',
      message:
          'Bạn có chắc muốn gỡ kỹ năng "${target?.name ?? 'này'}" khỏi hồ sơ năng lực? Thay đổi có thể ảnh hưởng tới kết quả sàng lọc AI.',
      confirmLabel: 'Gỡ kỹ năng',
      isDanger: true,
    );
    if (!confirmed || !mounted) return;

    final next = profile.skills
        .where((s) => s.skillId != skillId)
        .map((s) => {
              'skillId': s.skillId,
              'proficiencyLevel': s.proficiencyLevel,
            })
        .toList();
    final provider = context.read<ProfileProvider>();
    final ok = await provider.updateSkills(next);
    if (!mounted) return;
    _snack(
      ok
          ? 'Đã gỡ kỹ năng.'
          : (provider.errorMessage ?? 'Không thể gỡ.'),
      error: !ok,
    );
  }

  // ---- Work Experience modal ----
  Future<void> _openExperienceDialog({WorkExperienceDto? existing}) async {
    var role = existing?.role ?? '';
    var organization = existing?.organization ?? '';
    var shift = existing?.recurringShift ?? '';
    var description = existing?.description ?? '';
    var saving = false;
    String? error;
    final provider = context.read<ProfileProvider>();
    var empType = existing?.employmentType ?? 'PART_TIME';
    DateTime startDate = existing != null
        ? (DateTime.tryParse(existing.startDate.split('T').first) ??
              DateTime.now())
        : DateTime(DateTime.now().year, DateTime.now().month, 1);
    DateTime? endDate = existing?.endDate != null
        ? DateTime.tryParse(existing!.endDate!.split('T').first)
        : null;
    bool isCurrent = existing?.isCurrent ?? false;

    String fmtIso(DateTime d) =>
        '${d.year.toString().padLeft(4, '0')}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';

    await showDialog<void>(
      context: context,
      barrierDismissible: false,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setModalState) => PopScope(
          canPop: !saving,
          child: AlertDialog(
            title: Text(
              existing == null
                  ? 'Thêm kinh nghiệm làm việc'
                  : 'Sửa kinh nghiệm',
              style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w800),
            ),
            content: AbsorbPointer(
              absorbing: saving,
              child: SingleChildScrollView(
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    TextFormField(
                      initialValue: role,
                      onChanged: (value) => role = value,
                      decoration: const InputDecoration(
                        labelText: 'Vị trí / Vai trò *',
                      ),
                    ),
                    const SizedBox(height: 10),
                    TextFormField(
                      initialValue: organization,
                      onChanged: (value) => organization = value,
                      decoration: const InputDecoration(
                        labelText: 'Đơn vị / Cửa hàng *',
                      ),
                    ),
                    const SizedBox(height: 10),
                    DropdownButtonFormField<String>(
                      initialValue: empType,
                      isExpanded: true,
                      decoration: const InputDecoration(labelText: 'Hình thức'),
                      items: const [
                        DropdownMenuItem(
                          value: 'PART_TIME',
                          child: Text('Bán thời gian'),
                        ),
                        DropdownMenuItem(
                          value: 'INTERNSHIP',
                          child: Text('Thực tập'),
                        ),
                        DropdownMenuItem(value: 'OTHER', child: Text('Khác')),
                        DropdownMenuItem(
                          value: 'FULL_TIME',
                          child: Text('Toàn thời gian'),
                        ),
                        DropdownMenuItem(
                          value: 'VOLUNTEER',
                          child: Text('Tình nguyện'),
                        ),
                      ],
                      onChanged: (v) {
                        if (v != null) setModalState(() => empType = v);
                      },
                    ),
                    const SizedBox(height: 10),
                    Row(
                      children: [
                        Expanded(
                          child: OutlinedButton(
                            onPressed: () async {
                              final picked = await showDatePicker(
                                context: ctx,
                                initialDate: startDate,
                                firstDate: startDate.year < 2015
                                    ? startDate
                                    : DateTime(2015),
                                lastDate: DateTime.now(),
                              );
                              if (picked != null && ctx.mounted) {
                                setModalState(() {
                                  startDate = picked;
                                  if (endDate?.isBefore(picked) ?? false) {
                                    endDate = null;
                                  }
                                });
                              }
                            },
                            child: Text('Từ: ${fmtIso(startDate)}'),
                          ),
                        ),
                        const SizedBox(width: 8),
                        Expanded(
                          child: OutlinedButton(
                            onPressed: isCurrent
                                ? null
                                : () async {
                                    final picked = await showDatePicker(
                                      context: ctx,
                                      initialDate: endDate ?? DateTime.now(),
                                      firstDate: startDate,
                                      lastDate: DateTime.now(),
                                    );
                                    if (picked != null && ctx.mounted) {
                                      setModalState(() => endDate = picked);
                                    }
                                  },
                            child: Text(
                              isCurrent
                                  ? 'Hiện tại'
                                  : (endDate != null
                                        ? 'Đến: ${fmtIso(endDate!)}'
                                        : 'Chọn ngày kết thúc'),
                            ),
                          ),
                        ),
                      ],
                    ),
                    CheckboxListTile(
                      dense: true,
                      contentPadding: EdgeInsets.zero,
                      value: isCurrent,
                      onChanged: (v) => setModalState(() {
                        isCurrent = v ?? false;
                        if (isCurrent) endDate = null;
                      }),
                      title: const Text('Đang làm việc tại đây'),
                    ),
                    TextFormField(
                      initialValue: shift,
                      onChanged: (value) => shift = value,
                      decoration: const InputDecoration(
                        labelText: 'Ca làm việc (tùy chọn)',
                        hintText: 'VD: T2, T4, T6 tối',
                      ),
                    ),
                    const SizedBox(height: 10),
                    TextFormField(
                      initialValue: description,
                      onChanged: (value) => description = value,
                      maxLines: 3,
                      decoration: const InputDecoration(
                        labelText: 'Mô tả công việc',
                      ),
                    ),
                    if (error != null)
                      Text(
                        error!,
                        style: const TextStyle(color: AppColors.error),
                      ),
                  ],
                ),
              ),
            ),
            actions: [
              TextButton(
                onPressed: saving ? null : () => Navigator.pop(ctx),
                child: const Text('Hủy'),
              ),
              ElevatedButton(
                onPressed: saving
                    ? null
                    : () async {
                        if (saving) return;
                        if (role.trim().isEmpty ||
                            organization.trim().isEmpty) {
                          setModalState(
                            () => error = 'Vui lòng nhập vị trí và tên đơn vị.',
                          );
                          return;
                        }
                        if (!isCurrent && endDate == null) {
                          setModalState(
                            () => error = 'Vui lòng chọn ngày kết thúc.',
                          );
                          return;
                        }
                        setModalState(() {
                          saving = true;
                          error = null;
                        });
                        bool ok;
                        if (existing == null) {
                          ok = await provider.createWorkExperience(
                            role: role,
                            organization: organization,
                            employmentType: empType,
                            startDate: fmtIso(startDate),
                            endDate: endDate != null ? fmtIso(endDate!) : null,
                            isCurrent: isCurrent,
                            recurringShift: shift,
                            description: description,
                          );
                        } else {
                          ok = await provider.updateWorkExperience(
                            id: existing.id,
                            version: existing.version,
                            role: role,
                            organization: organization,
                            employmentType: empType,
                            startDate: fmtIso(startDate),
                            endDate: endDate != null ? fmtIso(endDate!) : null,
                            isCurrent: isCurrent,
                            recurringShift: shift,
                            description: description,
                          );
                        }
                        if (!ctx.mounted) return;
                        if (ok) {
                          Navigator.pop(ctx);
                          _snack('Đã lưu kinh nghiệm làm việc.');
                        } else {
                          setModalState(() {
                            saving = false;
                            error =
                                provider.errorMessage ??
                                'Không thể lưu kinh nghiệm.';
                          });
                        }
                      },
                child: const Text('Lưu'),
              ),
            ],
          ),
        ),
      ),
    );
  }

  // ---- CV PDF Upload ----
  Future<void> _pickAndUploadCv() async {
    final provider = context.read<ProfileProvider>();
    const maxBytes = 5 * 1024 * 1024;
    final bool ok;
    try {
      final picked = await FilePicker.pickFile(
        type: FileType.custom,
        allowedExtensions: ['pdf'],
      );
      if (picked == null || !mounted) return;
      final length = await picked.length();
      if (!mounted) return;
      if (length != null && length > maxBytes) {
        _snack('File CV PDF không được vượt quá 5 MB.', error: true);
        return;
      }
      final bytes = await picked.readAsBytes();
      if (!mounted) return;
      if (bytes.length > maxBytes) {
        _snack('File CV PDF không được vượt quá 5 MB.', error: true);
        return;
      }
      ok = await provider.uploadCv(picked.name, bytes);
    } catch (_) {
      if (mounted) _snack('Không thể đọc tệp PDF. Vui lòng chọn lại.', error: true);
      return;
    }
    if (!mounted) return;
    _snack(
      ok
          ? 'Đã tải lên CV PDF thành công!'
          : (provider.errorMessage ?? 'Tải lên CV thất bại.'),
      error: !ok,
    );
  }

  // ---- Evidence Upload ----
  Future<void> _pickAndUploadEvidence(WorkExperienceDto exp) async {
    final provider = context.read<ProfileProvider>();
    final picked = await FilePicker.pickFile(
      type: FileType.custom,
      allowedExtensions: ['pdf', 'jpg', 'jpeg', 'png', 'webp'],
    );
    if (picked == null || picked.path == null) return;
    final file = File(picked.path!);
    if (!mounted) return;
    final ok = await provider.uploadWorkExperienceEvidence(
      experienceId: exp.id,
      version: exp.version,
      file: file,
    );
    if (!mounted) return;
    _snack(
      ok
          ? 'Đã đính kèm minh chứng!'
          : (provider.errorMessage ?? 'Tải minh chứng thất bại.'),
      error: !ok,
    );
  }

  // ---- Portfolio ----
  Future<void> _addPortfolioLinkDialog() async {
    final urlCtrl = TextEditingController();
    final captionCtrl = TextEditingController();
    bool submitting = false;
    String? attemptKey;
    String? attemptSignature;
    await showDialog<void>(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setDialogState) => AlertDialog(
          title: const Text('Thêm liên kết Portfolio'),
          content: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              TextField(
                controller: urlCtrl,
                enabled: !submitting,
                keyboardType: TextInputType.url,
                decoration: const InputDecoration(
                  labelText: 'Đường dẫn URL *',
                  hintText: 'https://github.com/... hoặc Behance/Drive',
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: captionCtrl,
                enabled: !submitting,
                decoration: const InputDecoration(labelText: 'Mô tả ngắn'),
              ),
            ],
          ),
          actions: [
            TextButton(
              onPressed: submitting ? null : () => Navigator.pop(ctx),
              child: const Text('Hủy'),
            ),
            ElevatedButton(
              onPressed: submitting
                  ? null
                  : () async {
                      final url = urlCtrl.text.trim();
                      final uri = Uri.tryParse(url);
                      if (uri == null ||
                          !(uri.scheme == 'http' || uri.scheme == 'https') ||
                          uri.host.trim().isEmpty) {
                        _snack(
                          'URL không hợp lệ (cần bắt đầu bằng http:// hoặc https:// và có tên miền).',
                          error: true,
                        );
                        return;
                      }
                      final signature = '$url|${captionCtrl.text.trim()}';
                      if (attemptKey == null || attemptSignature != signature) {
                        attemptKey = ProfileProvider.generateIdempotencyKey();
                        attemptSignature = signature;
                      }
                      setDialogState(() => submitting = true);
                      final provider = context.read<ProfileProvider>();
                      final ok = await provider.addPortfolioLink(
                        url: url,
                        caption: captionCtrl.text,
                        idempotencyKey: attemptKey,
                      );
                      if (!ctx.mounted) return;
                      if (ok) {
                        Navigator.pop(ctx);
                      } else {
                        setDialogState(() => submitting = false);
                      }
                      if (!mounted) return;
                      _snack(
                        ok
                            ? 'Đã thêm liên kết Portfolio.'
                            : (provider.errorMessage ?? 'Không thể thêm.'),
                        error: !ok,
                      );
                    },
              child: submitting
                  ? const SizedBox(
                      width: 16,
                      height: 16,
                      child: CircularProgressIndicator(
                        strokeWidth: 2,
                        color: Colors.white,
                      ),
                    )
                  : const Text('Thêm'),
            ),
          ],
        ),
      ),
    );
    urlCtrl.dispose();
    captionCtrl.dispose();
  }

  Future<void> _uploadPortfolioImage() async {
    final provider = context.read<ProfileProvider>();
    final file = await CameraService().pickFromGallery();
    if (file == null || !mounted) return;
    final ok = await provider.uploadPortfolioFile(
      file: file,
      mediaType: 'IMAGE',
    );
    if (!mounted) return;
    _snack(
      ok
          ? 'Đã tải ảnh Portfolio thành công!'
          : (provider.errorMessage ?? 'Tải ảnh thất bại.'),
      error: !ok,
    );
  }

  @override
  Widget build(BuildContext context) {
    final profileProvider = context.watch<ProfileProvider>();
    final profile = profileProvider.profile;

    return DefaultTabController(
      initialIndex: widget.initialTab,
      length: 5,
      child: Scaffold(
        appBar: AppBar(
          title: const Text('Hồ sơ năng lực'),
          bottom: const TabBar(
            isScrollable: true,
            labelColor: AppColors.primary,
            unselectedLabelColor: AppColors.textSecondary,
            indicatorColor: AppColors.primary,
            tabs: [
              Tab(text: 'Giới thiệu'),
              Tab(text: 'Uy tín & Đánh giá'),
              Tab(text: 'Kỹ năng & Kinh nghiệm'),
              Tab(text: 'CV & Portfolio'),
              Tab(text: 'Xem trước'),
            ],
          ),
        ),
        body: profileProvider.isLoading && profile == null
            ? const Center(child: CircularProgressIndicator())
            : profile == null
                ? EmptyState(
                    icon: Icons.person_search_outlined,
                    title: 'Không tải được hồ sơ',
                    description: profileProvider.errorMessage ??
                        'Vui lòng kiểm tra kết nối và thử lại.',
                    buttonText: 'Thử lại',
                    onButtonPressed: () => _loadWorkspace(profileProvider),
                  )
                : ResponsiveContainer(
                    maxWidth: 960,
                    child: TabBarView(
                      children: [
                        _buildOverviewTab(profile, profileProvider),
                        _buildReviewsTab(profileProvider),
                        _buildSkillsAndExpTab(profile, profileProvider),
                        _buildCvAndPortfolioTab(profile, profileProvider),
                        Builder(builder: (_) => _buildPreviewTab(profileProvider)),
                      ],
                    ),
                  ),
      ),
    );
  }

  Widget _buildOverviewTab(
      JobSeekerProfileDto profile, ProfileProvider provider) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Card(
          child: Padding(
            padding: const EdgeInsets.all(18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                const Text(
                  'Giới thiệu bản thân',
                  style: TextStyle(
                    fontSize: 16,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
                const SizedBox(height: 6),
                const Text(
                  'Tóm tắt mục tiêu, lịch học linh hoạt hoặc thế mạnh giúp Nhà tuyển dụng chú ý đến bạn.',
                  style:
                      TextStyle(fontSize: 12.5, color: AppColors.textSecondary),
                ),
                const SizedBox(height: 12),
                TextField(
                  controller: _introCtrl,
                  onChanged: (_) => _introLoaded = true,
                  maxLines: 5,
                  maxLength: 1000,
                  decoration: const InputDecoration(
                    hintText:
                        'VD: Sinh viên năm 3 ngành CNTT, có thể làm các buổi tối và cuối tuần...',
                  ),
                ),
                const SizedBox(height: 12),
                ElevatedButton.icon(
                  onPressed: provider.isMutating
                      ? null
                      : () async {
                          final ok = await provider
                              .updateSelfIntroduction(_introCtrl.text);
                          _snack(
                            ok
                                ? 'Đã lưu giới thiệu bản thân!'
                                : (provider.errorMessage ?? 'Lưu thất bại.'),
                            error: !ok,
                          );
                        },
                  icon: const Icon(Icons.save_outlined),
                  label: const Text('Lưu giới thiệu'),
                ),
              ],
            ),
          ),
        ),
      ],
    );
  }

  Widget _buildReviewsTab(ProfileProvider provider) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Card(
          child: Padding(
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Expanded(
                      child: Text(
                        'Uy tín & Đánh giá (${provider.reviews.length})',
                        style: const TextStyle(
                          fontSize: 16,
                          fontWeight: FontWeight.w800,
                          color: AppColors.navy,
                        ),
                      ),
                    ),
                    IconButton(
                      tooltip: 'Quy tắc đánh giá',
                      visualDensity: VisualDensity.compact,
                      icon: const Icon(
                        Icons.info_outline_rounded,
                        size: 19,
                        color: AppColors.textSecondary,
                      ),
                      onPressed: () {
                        showDialog<void>(
                          context: context,
                          builder: (ctx) => AlertDialog(
                            title: const Text('Quy tắc đánh giá'),
                            content: const Text(
                              'Đánh giá sao chỉ áp dụng cho việc Online & Dự án (trong 14 ngày sau hoàn thành). '
                              'Việc theo ca trực tiếp được ghi nhận qua số ca hoàn thành & vắng mặt (12 tháng). '
                              'Bạn có thể khiếu nại đánh giá sai sự thật (1 lần/đánh giá) để tạm ẩn trong lúc QTV xác minh.',
                            ),
                            actions: [
                              TextButton(
                                onPressed: () => Navigator.pop(ctx),
                                child: const Text('Đã hiểu'),
                              ),
                            ],
                          ),
                        );
                      },
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: Container(
                        padding: const EdgeInsets.all(10),
                        decoration: BoxDecoration(
                          color: const Color(0xFFECFDF5),
                          borderRadius: BorderRadius.circular(12),
                          border: Border.all(color: const Color(0xFFA7F3D0)),
                        ),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            const Text(
                              'Hoàn thành',
                              style: TextStyle(
                                fontSize: 11,
                                fontWeight: FontWeight.w600,
                                color: Color(0xFF065F46),
                              ),
                            ),
                            const SizedBox(height: 2),
                            Text(
                              '${provider.reviewsSummary.completedCountAllTime} việc',
                              style: const TextStyle(
                                fontSize: 15,
                                fontWeight: FontWeight.w900,
                                color: Color(0xFF047857),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Container(
                        padding: const EdgeInsets.all(10),
                        decoration: BoxDecoration(
                          color: const Color(0xFFFFF1F2),
                          borderRadius: BorderRadius.circular(12),
                          border: Border.all(color: const Color(0xFFFECDD3)),
                        ),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            const Text(
                              'Vắng (12t)',
                              style: TextStyle(
                                fontSize: 11,
                                fontWeight: FontWeight.w600,
                                color: Color(0xFF9F1239),
                              ),
                            ),
                            const SizedBox(height: 2),
                            Text(
                              '${provider.reviewsSummary.noShowCountLast12Months} lần',
                              style: const TextStyle(
                                fontSize: 15,
                                fontWeight: FontWeight.w900,
                                color: Color(0xFFB4235A),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Container(
                        padding: const EdgeInsets.all(10),
                        decoration: BoxDecoration(
                          color: const Color(0xFFFFFBEB),
                          borderRadius: BorderRadius.circular(12),
                          border: Border.all(color: const Color(0xFFFDE68A)),
                        ),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            const Text(
                              'Đánh giá',
                              style: TextStyle(
                                fontSize: 11,
                                fontWeight: FontWeight.w600,
                                color: Color(0xFF92400E),
                              ),
                            ),
                            const SizedBox(height: 2),
                            Text(
                              provider.reviewsSummary.averageRating != null
                                  ? '★ ${provider.reviewsSummary.averageRating!.toStringAsFixed(1)} (${provider.reviewsSummary.totalReviewsCount})'
                                  : 'Chưa có',
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(
                                fontSize: 14,
                                fontWeight: FontWeight.w900,
                                color: Color(0xFFB45309),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                Wrap(
                  spacing: 6,
                  runSpacing: 6,
                  children: [
                    for (final item in [
                      (
                        'ALL',
                        'Tất cả (${provider.reviewsSummary.visibleCount + provider.reviewsSummary.disputedCount + provider.reviewsSummary.hiddenCount})'
                      ),
                      (
                        'VISIBLE',
                        'Hiển thị (${provider.reviewsSummary.visibleCount})'
                      ),
                      (
                        'DISPUTED',
                        'Khiếu nại (${provider.reviewsSummary.disputedCount})'
                      ),
                      (
                        'HIDDEN',
                        'Đã ẩn (${provider.reviewsSummary.hiddenCount})'
                      ),
                    ])
                      ChoiceChip(
                        showCheckmark: false,
                        label: Text(
                          item.$2,
                          style: TextStyle(
                            fontSize: 11.5,
                            fontWeight: FontWeight.w600,
                            color: provider.reviewStatusFilter == item.$1
                                ? Colors.white
                                : AppColors.navy,
                          ),
                        ),
                        selected: provider.reviewStatusFilter == item.$1,
                        selectedColor: AppColors.navy,
                        backgroundColor: AppColors.snow,
                        side: const BorderSide(color: AppColors.rule),
                        padding: const EdgeInsets.symmetric(
                            horizontal: 8, vertical: 2),
                        visualDensity: VisualDensity.compact,
                        materialTapTargetSize: MaterialTapTargetSize.shrinkWrap,
                        onSelected: (_) {
                          provider.fetchMyReviews(null, item.$1, false);
                        },
                      ),
                  ],
                ),
                const SizedBox(height: 10),
                if (provider.isLoadingReviews && provider.reviews.isEmpty)
                  const Padding(
                    padding: EdgeInsets.symmetric(vertical: 20),
                    child: Center(child: CircularProgressIndicator()),
                  )
                else if (provider.reviews.isEmpty)
                  Text(
                    provider.reviewStatusFilter == 'ALL'
                        ? 'Chưa có đánh giá nào từ việc Dự án / Freelance / Online.'
                        : 'Không có đánh giá nào thuộc trạng thái này.',
                    style: const TextStyle(
                      fontSize: 13,
                      color: AppColors.textSecondary,
                    ),
                  )
                else
                  ...provider.reviews.map(
                    (rev) {
                      final statusLabel = rev.isHidden
                          ? 'Đã ẩn bởi QTV'
                          : rev.isDisputedActive
                              ? 'Đang xác minh khiếu nại'
                              : 'Đang hiển thị';
                      final statusBg = rev.isHidden
                          ? const Color(0xFFF1F5F9)
                          : rev.isDisputedActive
                              ? const Color(0xFFFEF3C7)
                              : const Color(0xFFECFDF5);
                      final statusFg = rev.isHidden
                          ? const Color(0xFF475569)
                          : rev.isDisputedActive
                              ? const Color(0xFF92400E)
                              : const Color(0xFF047857);

                      return Container(
                        margin: const EdgeInsets.only(bottom: 10),
                        padding: const EdgeInsets.all(12),
                        decoration: BoxDecoration(
                          color: rev.isHidden ? const Color(0xFFF8FAFC) : AppColors.snow,
                          borderRadius: BorderRadius.circular(14),
                          border: Border.all(color: AppColors.rule),
                        ),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Expanded(
                                  child: Text(
                                    rev.companyName ??
                                        rev.recruiterName ??
                                        rev.jobTitle,
                                    style: const TextStyle(
                                      fontWeight: FontWeight.w700,
                                      color: AppColors.navy,
                                    ),
                                  ),
                                ),
                                const SizedBox(width: 8),
                                Container(
                                  padding: const EdgeInsets.symmetric(
                                      horizontal: 8, vertical: 3),
                                  decoration: BoxDecoration(
                                    color: statusBg,
                                    borderRadius: BorderRadius.circular(99),
                                  ),
                                  child: Text(
                                    statusLabel,
                                    style: TextStyle(
                                      fontSize: 10.5,
                                      fontWeight: FontWeight.w700,
                                      color: statusFg,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                            const SizedBox(height: 4),
                            Row(
                              children: [
                                ...List.generate(
                                  5,
                                  (i) => Icon(
                                    i < rev.rating
                                        ? Icons.star_rounded
                                        : Icons.star_border_rounded,
                                    size: 16,
                                    color: AppColors.sunDeep,
                                  ),
                                ),
                                const SizedBox(width: 6),
                                Expanded(
                                  child: Text(
                                    rev.jobTitle,
                                    maxLines: 1,
                                    overflow: TextOverflow.ellipsis,
                                    style: const TextStyle(
                                      fontSize: 12,
                                      color: AppColors.textMuted,
                                    ),
                                  ),
                                ),
                              ],
                            ),
                            if ((rev.comment ?? '').isNotEmpty) ...[
                              const SizedBox(height: 6),
                              Text(
                                rev.comment!,
                                style: const TextStyle(fontSize: 13),
                              ),
                            ],
                            if (rev.createdAtUtc != null) ...[
                              const SizedBox(height: 6),
                              Text(
                                DateFormatter.formatDateTime(
                                  rev.createdAtUtc!.toIso8601String(),
                                ),
                                style: const TextStyle(
                                  fontSize: 11,
                                  color: AppColors.textMuted,
                                ),
                              ),
                            ],
                            if (rev.isHidden) ...[
                              const SizedBox(height: 4),
                              const Text(
                                'Không tính vào điểm uy tín',
                                style: TextStyle(
                                  fontSize: 11,
                                  color: AppColors.textMuted,
                                ),
                              ),
                            ],
                            if (rev.isDisputedActive) ...[
                              const SizedBox(height: 4),
                              const Text(
                                'Đang tạm ẩn trong lúc chờ duyệt',
                                style: TextStyle(
                                  fontSize: 11,
                                  color: Color(0xFF92400E),
                                ),
                              ),
                            ],
                            if (rev.canReport) ...[
                              const SizedBox(height: 8),
                              Align(
                                alignment: Alignment.centerRight,
                                child: OutlinedButton.icon(
                                  onPressed: () async {
                                    await showReportDialog(
                                      context,
                                      targetType: 'REVIEW',
                                      targetId: '${rev.id}',
                                      targetLabel:
                                          '${rev.companyName ?? 'Nhà tuyển dụng'} · ★ ${rev.rating}/5 (${rev.jobTitle})',
                                    );
                                    if (!mounted) return;
                                    await provider.fetchMyReviews(
                                      null,
                                      provider.reviewStatusFilter,
                                      false,
                                    );
                                  },
                                  icon: const Icon(Icons.flag_outlined, size: 14),
                                  label: const Text('Khiếu nại đánh giá'),
                                  style: OutlinedButton.styleFrom(
                                    foregroundColor: AppColors.textSecondary,
                                    side: const BorderSide(color: AppColors.rule),
                                    padding: const EdgeInsets.symmetric(
                                        horizontal: 10, vertical: 6),
                                    textStyle: const TextStyle(
                                        fontSize: 12, fontWeight: FontWeight.w600),
                                  ),
                                ),
                              ),
                            ],
                          ],
                        ),
                      );
                    },
                  ),
                if (provider.hasMoreReviews) ...[
                  const SizedBox(height: 6),
                  Center(
                    child: OutlinedButton(
                      onPressed: provider.isLoadingMoreReviews
                          ? null
                          : () => provider.fetchMyReviews(
                                null,
                                provider.reviewStatusFilter,
                                true,
                              ),
                      child: Text(
                        provider.isLoadingMoreReviews
                            ? 'Đang tải thêm...'
                            : 'Xem thêm đánh giá',
                      ),
                    ),
                  ),
                ],
              ],
            ),
          ),
        ),
      ],
    );
  }

  Widget _buildSkillsAndExpTab(
      JobSeekerProfileDto profile, ProfileProvider provider) {
    final options = provider.availableSkills;
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        // Skills card
        Card(
          child: Padding(
            padding: const EdgeInsets.all(18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  'Kỹ năng chuyên môn & mềm',
                  style: TextStyle(
                    fontSize: 16,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
                const SizedBox(height: 10),
                if (profile.skills.isEmpty)
                  const Text(
                    'Bạn chưa thêm kỹ năng nào.',
                    style: TextStyle(color: AppColors.textMuted, fontSize: 13),
                  )
                else
                  Wrap(
                    spacing: 8,
                    runSpacing: 8,
                    children: profile.skills
                        .map(
                          (s) => Chip(
                            backgroundColor: AppColors.sky,
                            label: Text(
                              '${s.name} (${_proficiencyLabel(s.proficiencyLevel)})',
                              style: const TextStyle(
                                fontSize: 12.5,
                                fontWeight: FontWeight.w600,
                                color: AppColors.navy,
                              ),
                            ),
                            onDeleted: provider.isMutating
                                ? null
                                : () => _removeSkill(profile, s.skillId),
                          ),
                        )
                        .toList(),
                  ),
                if (options.isNotEmpty) ...[
                  const Divider(height: 24),
                  DropdownButtonFormField<int>(
                    initialValue: _pickedSkillId,
                    isExpanded: true,
                    decoration:
                        const InputDecoration(labelText: 'Chọn kỹ năng'),
                    items: options
                        .map(
                          (o) => DropdownMenuItem<int>(
                            value: o.skillId,
                            child: Text(o.name,
                                overflow: TextOverflow.ellipsis),
                          ),
                        )
                        .toList(),
                    onChanged: (v) => setState(() => _pickedSkillId = v),
                  ),
                  const SizedBox(height: 10),
                  DropdownButtonFormField<String>(
                    initialValue: _pickedProficiency,
                    isExpanded: true,
                    decoration: const InputDecoration(labelText: 'Mức độ'),
                    items: const [
                      DropdownMenuItem(
                          value: 'BEGINNER', child: Text('Cơ bản')),
                      DropdownMenuItem(
                          value: 'INTERMEDIATE', child: Text('Trung bình')),
                      DropdownMenuItem(
                          value: 'ADVANCED', child: Text('Thành thạo')),
                    ],
                    onChanged: (v) {
                      if (v != null) {
                        setState(() => _pickedProficiency = v);
                      }
                    },
                  ),
                  const SizedBox(height: 10),
                  ElevatedButton.icon(
                    onPressed: (provider.isMutating || _pickedSkillId == null)
                        ? null
                        : () => _addOrUpdateSkill(profile),
                    icon: const Icon(Icons.add_rounded),
                    label: const Text('Thêm / Cập nhật kỹ năng'),
                  ),
                ],
              ],
            ),
          ),
        ),
        const SizedBox(height: 16),

        // Work Experiences card
        Card(
          child: Padding(
            padding: const EdgeInsets.all(18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    const Expanded(
                      child: Text(
                        'Kinh nghiệm làm việc',
                        style: TextStyle(
                          fontSize: 16,
                          fontWeight: FontWeight.w800,
                          color: AppColors.navy,
                        ),
                      ),
                    ),
                    ElevatedButton.icon(
                      onPressed: provider.isMutating
                          ? null
                          : () => _openExperienceDialog(),
                      icon: const Icon(Icons.add_rounded, size: 18),
                      label: const Text('Thêm'),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                if (profile.workExperiences.isEmpty)
                  const Text(
                    'Chưa có kinh nghiệm làm việc nào. Thêm kinh nghiệm thực tế hoặc làm thêm giúp tăng tỷ lệ được chọn.',
                    style:
                        TextStyle(fontSize: 13, color: AppColors.textSecondary),
                  )
                else
                  ...profile.workExperiences.map(
                    (exp) => Container(
                      margin: const EdgeInsets.only(bottom: 12),
                      padding: const EdgeInsets.all(14),
                      decoration: BoxDecoration(
                        color: AppColors.snow,
                        borderRadius: BorderRadius.circular(14),
                        border: Border.all(color: AppColors.rule),
                      ),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              Expanded(
                                child: Text(
                                  '${exp.role} • ${exp.organization}',
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w800,
                                    color: AppColors.navy,
                                  ),
                                ),
                              ),
                              IconButton(
                                icon: const Icon(Icons.edit_outlined, size: 19),
                                onPressed: () =>
                                    _openExperienceDialog(existing: exp),
                              ),
                              IconButton(
                                icon: const Icon(Icons.delete_outline,
                                    size: 19, color: AppColors.error),
                                onPressed: () async {
                                  final confirmed = await showConfirmDialog(
                                    context,
                                    title: 'Xóa kinh nghiệm làm việc?',
                                    message:
                                        'Bạn có chắc chắn muốn xóa kinh nghiệm "${exp.role} • ${exp.organization}" cùng các minh chứng đính kèm? Thao tác này không thể hoàn tác.',
                                    confirmLabel: 'Xóa kinh nghiệm',
                                    isDanger: true,
                                  );
                                  if (!confirmed || !mounted) return;
                                  final ok =
                                      await provider.deleteWorkExperience(
                                    id: exp.id,
                                    version: exp.version,
                                  );
                                  _snack(
                                    ok
                                        ? 'Đã xóa kinh nghiệm.'
                                        : (provider.errorMessage ??
                                            'Xóa thất bại.'),
                                    error: !ok,
                                  );
                                },
                              ),
                            ],
                          ),
                          Text(
                            '${_employmentTypeLabel(exp.employmentType)} • ${exp.startDate} → ${exp.isCurrent ? "Hiện tại" : (exp.endDate ?? "")}',
                            style: const TextStyle(
                              fontSize: 12,
                              color: AppColors.textMuted,
                            ),
                          ),
                          if ((exp.description ?? '').isNotEmpty) ...[
                            const SizedBox(height: 6),
                            Text(exp.description!,
                                style: const TextStyle(fontSize: 13)),
                          ],
                          const SizedBox(height: 8),
                          Wrap(
                            spacing: 6,
                            runSpacing: 6,
                            children: [
                              ...exp.evidence.map(
                                (ev) => ActionChip(
                                  avatar: const Icon(Icons.attach_file, size: 15),
                                  label: Text(
                                    ev.originalFileName,
                                    style: const TextStyle(fontSize: 11.5),
                                  ),
                                  onPressed: () async {
                                    final url = await provider
                                        .getWorkExperienceEvidenceAccessUrl(
                                      experienceId: exp.id,
                                      evidenceId: ev.id,
                                    );
                                    if (url != null) {
                                      await ExternalUrlOpener.open(url);
                                    }
                                  },
                                ),
                              ),
                              ActionChip(
                                avatar: const Icon(Icons.upload_file_outlined,
                                    size: 15),
                                label: const Text('Thêm minh chứng',
                                    style: TextStyle(fontSize: 11.5)),
                                onPressed: () => _pickAndUploadEvidence(exp),
                              ),
                            ],
                          ),
                        ],
                      ),
                    ),
                  ),
              ],
            ),
          ),
        ),
      ],
    );
  }

  Widget _buildCvAndPortfolioTab(
      JobSeekerProfileDto profile, ProfileProvider provider) {
    final cv = profile.currentCv;
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        // CV PDF Card
        Card(
          child: Padding(
            padding: const EdgeInsets.all(18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  'CV đính kèm (PDF ≤ 5 MB)',
                  style: TextStyle(
                    fontSize: 16,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
                const SizedBox(height: 8),
                if (cv == null)
                  const Text(
                    'Bạn chưa tải CV mặc định lên. Khi có CV, bạn có thể đính kèm nhanh vào mỗi đơn ứng tuyển.',
                    style:
                        TextStyle(fontSize: 13, color: AppColors.textSecondary),
                  )
                else
                  Container(
                    padding: const EdgeInsets.all(12),
                    decoration: BoxDecoration(
                      color: AppColors.sky,
                      borderRadius: BorderRadius.circular(14),
                    ),
                    child: Row(
                      children: [
                        const Icon(Icons.picture_as_pdf_rounded,
                            color: AppColors.primary, size: 28),
                        const SizedBox(width: 12),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                cv.originalFileName ?? 'CV_CampusJob.pdf',
                                style: const TextStyle(
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.navy,
                                ),
                              ),
                              if (cv.uploadedAtUtc != null)
                                Text(
                                  'Tải lên: ${DateFormatter.formatDateTime(cv.uploadedAtUtc!.toIso8601String())}',
                                  style: const TextStyle(
                                    fontSize: 11.5,
                                    color: AppColors.textMuted,
                                  ),
                                ),
                            ],
                          ),
                        ),
                      ],
                    ),
                  ),
                const SizedBox(height: 12),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: [
                    ElevatedButton.icon(
                      onPressed:
                          provider.isMutating ? null : _pickAndUploadCv,
                      icon: const Icon(Icons.upload_file_rounded, size: 18),
                      label: Text(cv == null ? 'Tải CV PDF lên' : 'Thay CV mới'),
                    ),
                    if (cv != null) ...[
                      OutlinedButton.icon(
                        onPressed: () async {
                          final url =
                              await provider.getCvAccessUrl(download: false);
                          if (url != null) {
                            await ExternalUrlOpener.open(url);
                          } else {
                            _snack(
                              provider.errorMessage ?? 'Không thể mở CV.',
                              error: true,
                            );
                          }
                        },
                        icon: const Icon(Icons.open_in_new_rounded, size: 18),
                        label: const Text('Xem CV'),
                      ),
                      OutlinedButton.icon(
                        style: OutlinedButton.styleFrom(
                          foregroundColor: AppColors.error,
                          side: const BorderSide(color: AppColors.error),
                        ),
                        onPressed: provider.isMutating
                            ? null
                            : () async {
                                final confirmed = await showConfirmDialog(
                                  context,
                                  title: 'Xóa CV hiện tại?',
                                  message:
                                      'Bạn có chắc chắn muốn xóa tệp "${cv.originalFileName ?? 'CV_CampusJob.pdf'}" khỏi hồ sơ? Các đơn ứng tuyển đã nộp trước đó vẫn giữ bản sao CV đã chụp.',
                                  confirmLabel: 'Xóa CV',
                                  isDanger: true,
                                );
                                if (!confirmed || !mounted) return;
                                final ok = await provider.deleteCv();
                                _snack(
                                  ok
                                      ? 'Đã xóa CV.'
                                      : (provider.errorMessage ??
                                          'Xóa thất bại.'),
                                  error: !ok,
                                );
                              },
                        icon: const Icon(Icons.delete_outline, size: 18),
                        label: const Text('Xóa CV'),
                      ),
                    ],
                  ],
                ),
              ],
            ),
          ),
        ),
        const SizedBox(height: 16),

        // Portfolio Media Card
        Card(
          child: Padding(
            padding: const EdgeInsets.all(18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                const Text(
                  'Portfolio / Sản phẩm & Liên kết',
                  style: TextStyle(
                    fontSize: 16,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
                const SizedBox(height: 10),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: [
                    OutlinedButton.icon(
                      onPressed:
                          provider.isMutating ? null : _uploadPortfolioImage,
                      icon: const Icon(Icons.add_photo_alternate_outlined,
                          size: 18),
                      label: const Text('Thêm ảnh'),
                    ),
                    OutlinedButton.icon(
                      onPressed:
                          provider.isMutating ? null : _addPortfolioLinkDialog,
                      icon: const Icon(Icons.link_rounded, size: 18),
                      label: const Text('Thêm liên kết'),
                    ),
                  ],
                ),
                const SizedBox(height: 12),
                if (profile.portfolioMedia.isEmpty)
                  const Text(
                    'Chưa có mục Portfolio nào.',
                    style:
                        TextStyle(fontSize: 13, color: AppColors.textSecondary),
                  )
                else
                  ...profile.portfolioMedia.map(
                    (item) => ListTile(
                      contentPadding: EdgeInsets.zero,
                      leading: item.mediaType == 'IMAGE'
                          ? ClipRRect(
                              borderRadius: BorderRadius.circular(8),
                              child: CachedNetworkImage(
                                imageUrl: item.mediaUrl,
                                width: 48,
                                height: 48,
                                fit: BoxFit.cover,
                                placeholder: (_, _) => Container(
                                  width: 48,
                                  height: 48,
                                  color: AppColors.sky,
                                  child: const Icon(Icons.image_outlined,
                                      color: AppColors.primary),
                                ),
                                errorWidget: (_, _, _) => Container(
                                  width: 48,
                                  height: 48,
                                  color: AppColors.sky,
                                  child: const Icon(Icons.broken_image_outlined,
                                      color: AppColors.textMuted),
                                ),
                              ),
                            )
                          : const CircleAvatar(
                              backgroundColor: AppColors.sky,
                              child: Icon(Icons.link_rounded,
                                  color: AppColors.primary),
                            ),
                      title: Text(
                        item.caption?.isNotEmpty == true
                            ? item.caption!
                            : item.mediaUrl,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                      ),
                      subtitle: Text(item.mediaType,
                          style: const TextStyle(fontSize: 11.5)),
                      trailing: IconButton(
                        icon: const Icon(Icons.delete_outline,
                            color: AppColors.error),
                        onPressed: () async {
                          final label = item.caption?.isNotEmpty == true
                              ? item.caption!
                              : item.mediaUrl;
                          final confirmed = await showConfirmDialog(
                            context,
                            title: 'Xóa mục Portfolio?',
                            message:
                                'Bạn có chắc chắn muốn xóa "$label" khỏi Portfolio? Thao tác này không thể hoàn tác.',
                            confirmLabel: 'Xóa mục',
                            isDanger: true,
                          );
                          if (!confirmed || !mounted) return;
                          final ok =
                              await provider.deletePortfolioMedia(item.id);
                          _snack(
                            ok
                                ? 'Đã xóa mục Portfolio.'
                                : (provider.errorMessage ?? 'Xóa thất bại.'),
                            error: !ok,
                          );
                        },
                      ),
                      onTap: () => ExternalUrlOpener.open(item.mediaUrl),
                    ),
                  ),
              ],
            ),
          ),
        ),
      ],
    );
  }

  Widget _buildPreviewTab(ProfileProvider provider) {
    if (provider.isLoading) {
      return const Center(child: CircularProgressIndicator());
    }
    return FutureBuilder<PublicProfilePreviewDto>(
      future: provider.fetchPublicPreview(),
      builder: (context, snapshot) {
        if (snapshot.connectionState != ConnectionState.done) {
          return const Center(child: CircularProgressIndicator());
        }
        if (!snapshot.hasData) {
          return EmptyState(
            icon: Icons.refresh,
            title: 'Không tải được bản xem trước',
            description: 'Vui lòng kiểm tra kết nối và thử lại.',
            buttonText: 'Thử lại',
            onButtonPressed: provider.invalidatePreview,
          );
        }
        return _previewContent(snapshot.requireData, provider);
      },
    );
  }

  Widget _previewContent(
      PublicProfilePreviewDto preview, ProfileProvider provider) {
    final name = preview.displayName ?? 'Sinh viên';
    final bio = preview.selfIntroduction ?? '';
    final skills = preview.skills;
    final experiences = preview.workExperiences;

    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Card(
          child: Padding(
            padding: const EdgeInsets.all(18),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  name,
                  style: const TextStyle(
                    fontSize: 20,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
                if ((preview.address ?? '').isNotEmpty) ...[
                  const SizedBox(height: 4),
                  Text(
                    preview.address!,
                    style: const TextStyle(color: AppColors.textSecondary),
                  ),
                ],
                const SizedBox(height: 14),
                Row(
                  children: [
                    Expanded(
                      child: Container(
                        padding: const EdgeInsets.all(10),
                        decoration: BoxDecoration(
                          color: const Color(0xFFECFDF5),
                          borderRadius: BorderRadius.circular(12),
                          border: Border.all(color: const Color(0xFFA7F3D0)),
                        ),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            const Text(
                              'Hoàn thành',
                              style: TextStyle(
                                fontSize: 10.5,
                                fontWeight: FontWeight.w600,
                                color: Color(0xFF065F46),
                              ),
                            ),
                            const SizedBox(height: 2),
                            Text(
                              '${provider.reviewsSummary.completedCountAllTime} việc',
                              style: const TextStyle(
                                fontSize: 14,
                                fontWeight: FontWeight.w900,
                                color: Color(0xFF047857),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Container(
                        padding: const EdgeInsets.all(10),
                        decoration: BoxDecoration(
                          color: const Color(0xFFFFF1F2),
                          borderRadius: BorderRadius.circular(12),
                          border: Border.all(color: const Color(0xFFFECDD3)),
                        ),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            const Text(
                              'Vắng (12t)',
                              style: TextStyle(
                                fontSize: 10.5,
                                fontWeight: FontWeight.w600,
                                color: Color(0xFF9F1239),
                              ),
                            ),
                            const SizedBox(height: 2),
                            Text(
                              '${provider.reviewsSummary.noShowCountLast12Months} lần',
                              style: const TextStyle(
                                fontSize: 14,
                                fontWeight: FontWeight.w900,
                                color: Color(0xFFB4235A),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Container(
                        padding: const EdgeInsets.all(10),
                        decoration: BoxDecoration(
                          color: const Color(0xFFFFFBEB),
                          borderRadius: BorderRadius.circular(12),
                          border: Border.all(color: const Color(0xFFFDE68A)),
                        ),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            const Text(
                              'Đánh giá',
                              style: TextStyle(
                                fontSize: 10.5,
                                fontWeight: FontWeight.w600,
                                color: Color(0xFF92400E),
                              ),
                            ),
                            const SizedBox(height: 2),
                            Text(
                              provider.reviewsSummary.averageRating != null
                                  ? '★ ${provider.reviewsSummary.averageRating!.toStringAsFixed(1)} (${provider.reviewsSummary.totalReviewsCount})'
                                  : 'Chưa có',
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(
                                fontSize: 13.5,
                                fontWeight: FontWeight.w900,
                                color: Color(0xFFB45309),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ],
                ),
                if (bio.isNotEmpty) ...[
                  const Divider(height: 24),
                  const Text(
                    'Giới thiệu',
                    style: TextStyle(fontWeight: FontWeight.w800),
                  ),
                  const SizedBox(height: 6),
                  Text(bio, style: const TextStyle(height: 1.45)),
                ],
                if (skills.isNotEmpty) ...[
                  const Divider(height: 24),
                  const Text(
                    'Kỹ năng',
                    style: TextStyle(fontWeight: FontWeight.w800),
                  ),
                  const SizedBox(height: 8),
                  Wrap(
                    spacing: 6,
                    runSpacing: 6,
                    children: skills
                        .map(
                          (s) => Chip(
                            backgroundColor: AppColors.sky,
                            label: Text(
                              '${s.name} (${_proficiencyLabel(s.proficiencyLevel)})',
                              style: const TextStyle(fontSize: 12),
                            ),
                          ),
                        )
                        .toList(),
                  ),
                ],
                if (experiences.isNotEmpty) ...[
                  const Divider(height: 24),
                  const Text(
                    'Kinh nghiệm làm việc',
                    style: TextStyle(fontWeight: FontWeight.w800),
                  ),
                  const SizedBox(height: 8),
                  ...experiences.map(
                    (e) => Padding(
                      padding: const EdgeInsets.only(bottom: 10),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            '${e.role} — ${e.organization}',
                            style: const TextStyle(fontWeight: FontWeight.w700),
                          ),
                          Text(
                            '${e.startDate} → ${e.isCurrent ? "Hiện tại" : (e.endDate ?? "")}',
                            style: const TextStyle(
                              fontSize: 12,
                              color: AppColors.textMuted,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ],
              ],
            ),
          ),
        ),
      ],
    );
  }
}
