import 'dart:io';
import 'package:file_picker/file_picker.dart';
import 'package:flutter/material.dart';
import '../../widgets/recruiter_ui_kit.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/camera_service.dart';
import '../../core/utils/date_formatter.dart';
import '../../core/utils/external_url_opener.dart';
import '../../models/recruiter_model.dart';
import '../../providers/auth_provider.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/confirm_dialog.dart';
import '../../widgets/custom_text_field.dart';
import '../../widgets/status_badge.dart';

class _PickedVerificationDoc {
  final File file;
  String documentType;

  _PickedVerificationDoc({required this.file, required this.documentType});
}

class RecruiterEkycScreen extends StatefulWidget {
  const RecruiterEkycScreen({super.key});

  @override
  State<RecruiterEkycScreen> createState() => _RecruiterEkycScreenState();
}

class _RecruiterEkycScreenState extends State<RecruiterEkycScreen> {
  static const int _maxFileCount = 5;
  static const int _maxFileSizeBytes = 5 * 1024 * 1024;
  static const Set<String> _freeEmailDomains = {
    'gmail.com',
    'yahoo.com',
    'yahoo.com.vn',
    'hotmail.com',
    'outlook.com',
    'live.com',
    'icloud.com',
    'zoho.com',
    'proton.me',
    'protonmail.com',
  };

  final _formKey = GlobalKey<FormState>();

  String _employerType = 'INDIVIDUAL';
  bool _agreePrivacy = false;
  bool _isEditingWhenVerified = false;
  int? _openingDocId;

  // Common contact fields
  final _contactNameCtrl = TextEditingController();
  final _contactRoleCtrl = TextEditingController();
  final _contactPhoneCtrl = TextEditingController();
  final _contactEmailCtrl = TextEditingController();
  final _workplaceCtrl = TextEditingController();

  // INDIVIDUAL fields
  final _relationCtrl = TextEditingController();
  final _purposeCtrl = TextEditingController();
  final _citizenIdCtrl = TextEditingController();
  final _backupPhoneCtrl = TextEditingController();
  final _socialUrlCtrl = TextEditingController();

  // HOUSEHOLD_STORE fields
  final _storeNameCtrl = TextEditingController();
  final _ownerNameCtrl = TextEditingController();
  final _householdTaxCtrl = TextEditingController();
  final _storefrontUrlCtrl = TextEditingController();

  // ENTERPRISE fields
  final _legalCompanyCtrl = TextEditingController();
  final _brandNameCtrl = TextEditingController();
  final _enterpriseTaxCtrl = TextEditingController();
  final _hqAddressCtrl = TextEditingController();
  final _branchAddressCtrl = TextEditingController();
  final _legalRepCtrl = TextEditingController();
  final _companyWebsiteCtrl = TextEditingController();

  String _selectedDocType = 'REPRESENTATIVE_ID_CARD';
  final List<_PickedVerificationDoc> _pickedDocs = [];

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) => _initLoad());
  }

  Future<void> _initLoad() async {
    final rec = context.read<RecruiterProvider>();
    await Future.wait([rec.fetchRecruiterProfile(), rec.fetchMyVerification()]);
    if (!mounted) return;
    _prefillFromState();
  }

  void _prefillFromState() {
    final rec = context.read<RecruiterProvider>();
    final user = context.read<AuthProvider>().currentUser;
    final profile = rec.profile;
    final latest = rec.verificationSummary?.latestRequest;

    final resolvedType =
        latest?.employerType ?? profile?.employerType ?? 'INDIVIDUAL';

    setState(() {
      _employerType = resolvedType;
      _selectedDocType = _defaultDocTypeFor(resolvedType);

      _contactNameCtrl.text = latest?.contactPersonName.isNotEmpty == true
          ? latest!.contactPersonName
          : (user?.fullName ?? profile?.companyName ?? '');
      _contactRoleCtrl.text = latest?.contactPersonRole ?? '';
      _contactPhoneCtrl.text = latest?.contactPhone.isNotEmpty == true
          ? latest!.contactPhone
          : (user?.phoneNumber ?? '');
      _contactEmailCtrl.text = latest?.contactEmail.isNotEmpty == true
          ? latest!.contactEmail
          : (user?.email ?? '');
      _workplaceCtrl.text = latest?.workplaceAddress.isNotEmpty == true
          ? latest!.workplaceAddress
          : (profile?.companyAddress ?? '');

      _relationCtrl.text = latest?.relationToJob ?? '';
      _purposeCtrl.text =
          latest?.recruitmentPurpose ?? profile?.description ?? '';
      _backupPhoneCtrl.text = latest?.backupContactPhone ?? '';
      _socialUrlCtrl.text =
          latest?.socialProfileUrl ?? profile?.websiteUrl ?? '';

      _storeNameCtrl.text = latest?.storeName ?? profile?.companyName ?? '';
      _ownerNameCtrl.text =
          latest?.ownerOrManagerName ?? user?.fullName ?? '';
      _householdTaxCtrl.text = latest?.householdTaxCode ?? '';
      _storefrontUrlCtrl.text =
          latest?.storefrontPublicUrl ?? profile?.websiteUrl ?? '';

      _legalCompanyCtrl.text =
          latest?.legalCompanyName ?? profile?.companyName ?? '';
      _brandNameCtrl.text = latest?.brandName ?? '';
      _enterpriseTaxCtrl.text = latest?.enterpriseTaxCode ?? '';
      _hqAddressCtrl.text = latest?.registeredHeadquartersAddress ??
          profile?.companyAddress ??
          '';
      _branchAddressCtrl.text = latest?.branchAddress ?? '';
      _legalRepCtrl.text = latest?.legalRepresentativeName ?? '';
      _companyWebsiteCtrl.text =
          latest?.companyWebsiteUrl ?? profile?.websiteUrl ?? '';
    });
  }

  @override
  void dispose() {
    _contactNameCtrl.dispose();
    _contactRoleCtrl.dispose();
    _contactPhoneCtrl.dispose();
    _contactEmailCtrl.dispose();
    _workplaceCtrl.dispose();
    _relationCtrl.dispose();
    _purposeCtrl.dispose();
    _citizenIdCtrl.dispose();
    _backupPhoneCtrl.dispose();
    _socialUrlCtrl.dispose();
    _storeNameCtrl.dispose();
    _ownerNameCtrl.dispose();
    _householdTaxCtrl.dispose();
    _storefrontUrlCtrl.dispose();
    _legalCompanyCtrl.dispose();
    _brandNameCtrl.dispose();
    _enterpriseTaxCtrl.dispose();
    _hqAddressCtrl.dispose();
    _branchAddressCtrl.dispose();
    _legalRepCtrl.dispose();
    _companyWebsiteCtrl.dispose();
    super.dispose();
  }

  String _defaultDocTypeFor(String type) {
    switch (type) {
      case 'INDIVIDUAL':
        return 'REPRESENTATIVE_ID_CARD';
      case 'HOUSEHOLD_STORE':
        return 'STOREFRONT_PHOTO';
      default:
        return 'BUSINESS_LICENSE';
    }
  }

  String _defaultRoleFor(String type) {
    switch (type) {
      case 'HOUSEHOLD_STORE':
        return 'Chủ quán / Quản lý cửa hàng';
      case 'ENTERPRISE':
        return 'Nhân sự / Đại diện tuyển dụng';
      default:
        return 'Cá nhân / Chủ hộ';
    }
  }

  String _typeLabel(String type) {
    switch (type) {
      case 'HOUSEHOLD_STORE':
        return 'Cửa hàng / Hộ kinh doanh';
      case 'ENTERPRISE':
        return 'Doanh nghiệp / Công ty';
      default:
        return 'Cá nhân / Hộ gia đình';
    }
  }

  String _typeSubtitle(String type) {
    switch (type) {
      case 'HOUSEHOLD_STORE':
        return 'Quán cà phê, trà sữa, quán ăn, shop bán lẻ...';
      case 'ENTERPRISE':
        return 'Công ty TNHH, Cổ phần, văn phòng, agency, trung tâm...';
      default:
        return 'Gia sư, trông trẻ, phụ việc gia đình, chăm sóc thú cưng...';
    }
  }

  bool _isValidVnPhone(String raw) {
    final normalized = raw.trim().replaceAll(RegExp(r'[\s\.\-\(\)]+'), '');
    return RegExp(r'^(\+84|84|0)\d{8,10}$').hasMatch(normalized);
  }

  bool _isValidEmail(String raw) {
    final trimmed = raw.trim();
    final at = trimmed.indexOf('@');
    if (at <= 0 || at != trimmed.lastIndexOf('@') || at >= trimmed.length - 1) {
      return false;
    }
    final domain = trimmed.substring(at + 1);
    return domain.contains('.') &&
        !domain.startsWith('.') &&
        !domain.endsWith('.') &&
        !trimmed.contains(RegExp(r'\s'));
  }

  bool _isValidHttpUrl(String raw) {
    final uri = Uri.tryParse(raw.trim());
    return uri != null &&
        (uri.scheme == 'http' || uri.scheme == 'https') &&
        uri.host.isNotEmpty;
  }

  bool _isValidTaxCode(String raw) {
    final norm = raw.trim().replaceAll(RegExp(r'\s+'), '');
    return RegExp(r'^\d{10}(-\d{3})?$').hasMatch(norm);
  }

  bool _isFreeWebmail(String email) {
    if (!_isValidEmail(email)) return true;
    final domain = email.trim().split('@')[1].toLowerCase();
    return _freeEmailDomains.contains(domain);
  }

  bool _isSamePersonName(String a, String b) {
    final normA = a.trim().replaceAll(RegExp(r'\s+'), ' ').toLowerCase();
    final normB = b.trim().replaceAll(RegExp(r'\s+'), ' ').toLowerCase();
    return normA.isNotEmpty && normA == normB;
  }

  String _formatFileSize(int bytes) {
    if (bytes >= 1024 * 1024) {
      return '${(bytes / (1024 * 1024)).toStringAsFixed(1)} MB';
    }
    return '${(bytes / 1024).clamp(1, 9999).toStringAsFixed(0)} KB';
  }

  void _showSnack(String message, Color color) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(content: Text(message), backgroundColor: color),
    );
  }

  void _addCandidateFiles(List<File> files) {
    if (files.isEmpty) return;
    final allowedExt = {'jpg', 'jpeg', 'png', 'webp', 'pdf'};
    final rejected = <String>[];

    setState(() {
      for (final file in files) {
        if (_pickedDocs.length >= _maxFileCount) {
          rejected.add('Tối đa $_maxFileCount tệp cho mỗi hồ sơ.');
          break;
        }
        final name = file.path.split(Platform.pathSeparator).last;
        final ext = name.contains('.') ? name.split('.').last.toLowerCase() : '';
        if (!allowedExt.contains(ext)) {
          rejected.add('$name: chỉ hỗ trợ JPG, PNG, WEBP hoặc PDF.');
          continue;
        }
        final size = file.existsSync() ? file.lengthSync() : 0;
        if (size <= 0 || size > _maxFileSizeBytes) {
          rejected.add('$name: vượt quá giới hạn 5 MB.');
          continue;
        }
        _pickedDocs.add(
          _PickedVerificationDoc(file: file, documentType: _selectedDocType),
        );
      }
    });

    if (rejected.isNotEmpty) {
      _showSnack(rejected.first, AppColors.warning);
    }
  }

  Future<void> _pickDocuments() async {
    final files = await FilePicker.pickFiles(
      type: FileType.custom,
      allowedExtensions: ['jpg', 'jpeg', 'png', 'webp', 'pdf'],
    );
    if (files.isEmpty) return;
    _addCandidateFiles(
      files.where((f) => f.path != null).map((f) => File(f.path!)).toList(),
    );
  }

  Future<void> _captureDocumentPhoto() async {
    final file = await CameraService().takeDocumentPhoto();
    if (file != null) _addCandidateFiles([file]);
  }

  Future<void> _pickGalleryPhoto() async {
    final file = await CameraService().pickFromGallery();
    if (file != null) _addCandidateFiles([file]);
  }

  Future<void> _openSubmittedDocument(int documentId) async {
    setState(() => _openingDocId = documentId);
    final rec = context.read<RecruiterProvider>();
    final url = await rec.getVerificationDocumentAccessUrl(documentId);
    if (!mounted) return;
    setState(() => _openingDocId = null);

    if (url == null) {
      _showSnack(
        rec.errorMessage ?? 'Không thể mở tài liệu minh chứng lúc này.',
        AppColors.error,
      );
      return;
    }

    final opened = await ExternalUrlOpener.open(url);
    if (!opened && mounted) {
      _showSnack('Không thể mở trình xem tài liệu trên thiết bị.', AppColors.error);
    }
  }

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;

    final rec = context.read<RecruiterProvider>();
    final existingMasked = rec.verificationSummary?.citizenIdMasked ??
        rec.profile?.citizenIdMasked;

    // Cross-field validation matching Backend SubmitRecruiterVerificationHandler
    if (_employerType == 'INDIVIDUAL') {
      final hasExistingCccd =
          existingMasked != null && existingMasked.trim().isNotEmpty;
      final hasDeclaredCccd = _citizenIdCtrl.text.trim().isNotEmpty;
      if (!hasExistingCccd && !hasDeclaredCccd && _pickedDocs.isEmpty) {
        _showSnack(
          'Nhóm Cá nhân cần nhập số CCCD 12 số hoặc tải lên ít nhất 1 ảnh giấy tờ định danh.',
          AppColors.warning,
        );
        return;
      }
    } else if (_employerType == 'HOUSEHOLD_STORE') {
      if (_householdTaxCtrl.text.trim().isEmpty &&
          _storefrontUrlCtrl.text.trim().isEmpty &&
          _pickedDocs.isEmpty) {
        _showSnack(
          'Vui lòng cung cấp ít nhất 1 kênh xác minh: MST hộ kinh doanh, link Google Maps/Fanpage hoặc ảnh biển hiệu/ĐKHKD.',
          AppColors.warning,
        );
        return;
      }
    } else if (_employerType == 'ENTERPRISE') {
      final freeMail = _isFreeWebmail(_contactEmailCtrl.text);
      final sameRep = _isSamePersonName(
        _contactNameCtrl.text,
        _legalRepCtrl.text,
      );
      if (freeMail && !sameRep && _pickedDocs.isEmpty) {
        _showSnack(
          'Vì bạn dùng email cá nhân và khác tên Người đại diện pháp luật, vui lòng đính kèm Giấy ĐKDN hoặc Giấy ủy quyền nhân sự.',
          AppColors.warning,
        );
        return;
      }
    }

    if (!_agreePrivacy) {
      _showSnack(
        'Vui lòng đồng ý điều khoản xử lý dữ liệu theo Nghị định 13/2023/NĐ-CP.',
        AppColors.warning,
      );
      return;
    }

    final isIndividual = _employerType == 'INDIVIDUAL';
    final isHousehold = _employerType == 'HOUSEHOLD_STORE';
    final isEnterprise = _employerType == 'ENTERPRISE';

    final confirmed = await showConfirmDialog(
      context,
      title: 'Xác nhận gửi hồ sơ xác minh?',
      message:
          'Bạn sắp gửi hồ sơ xác minh theo mô hình ${_typeLabel(_employerType)} lên Quản lý thẩm định.',
      bullets: [
        'Số tệp minh chứng đính kèm mới: ${_pickedDocs.length} tệp.',
        'Người liên hệ: ${_contactNameCtrl.text.trim()} (${_contactPhoneCtrl.text.trim()}).',
        'Sau khi gửi, hồ sơ sẽ chuyển sang Chờ duyệt (PENDING_REVIEW) và tạm khóa chỉnh sửa cho tới khi có kết quả thẩm định.',
      ],
      confirmLabel: 'Xác nhận gửi hồ sơ',
      cancelLabel: 'Kiểm tra lại',
    );
    if (!confirmed || !mounted) return;

    final ok = await rec.submitRecruiterVerification(
      employerType: _employerType,
      agreePrivacyPolicy: _agreePrivacy,
      contactPersonName: _contactNameCtrl.text,
      contactPersonRole: _contactRoleCtrl.text.trim().isEmpty
          ? _defaultRoleFor(_employerType)
          : _contactRoleCtrl.text,
      contactPhone: _contactPhoneCtrl.text,
      contactEmail: _contactEmailCtrl.text,
      workplaceAddress: _workplaceCtrl.text,
      relationToJob: isIndividual ? _relationCtrl.text : null,
      recruitmentPurpose: isIndividual ? _purposeCtrl.text : null,
      socialProfileUrl: isIndividual ? _socialUrlCtrl.text : null,
      backupContactPhone: isIndividual ? _backupPhoneCtrl.text : null,
      declaredCitizenId: isIndividual ? _citizenIdCtrl.text : null,
      storeName: isHousehold ? _storeNameCtrl.text : null,
      ownerOrManagerName: isHousehold ? _ownerNameCtrl.text : null,
      householdTaxCode: isHousehold ? _householdTaxCtrl.text : null,
      storefrontPublicUrl: isHousehold ? _storefrontUrlCtrl.text : null,
      legalCompanyName: isEnterprise ? _legalCompanyCtrl.text : null,
      brandName: isEnterprise ? _brandNameCtrl.text : null,
      enterpriseTaxCode: isEnterprise ? _enterpriseTaxCtrl.text : null,
      registeredHeadquartersAddress: isEnterprise ? _hqAddressCtrl.text : null,
      branchAddress: isEnterprise ? _branchAddressCtrl.text : null,
      legalRepresentativeName: isEnterprise ? _legalRepCtrl.text : null,
      companyWebsiteUrl: isEnterprise ? _companyWebsiteCtrl.text : null,
      documents: _pickedDocs
          .map((d) => MapEntry(d.file, d.documentType))
          .toList(),
    );

    if (!mounted) return;
    if (ok) {
      setState(() {
        _isEditingWhenVerified = false;
        _pickedDocs.clear();
        _citizenIdCtrl.clear();
      });
      _showSnack(
        'Đã gửi hồ sơ xác minh để Quản lý thẩm định!',
        AppColors.success,
      );
    } else {
      _showSnack(
        rec.errorMessage ?? 'Không thể gửi hồ sơ xác minh.',
        AppColors.error,
      );
    }
  }

  Widget _buildDocumentRow(RecruiterVerificationDocumentDto doc) {
    final isOpening = _openingDocId == doc.id;
    return ListTile(
      dense: true,
      contentPadding: EdgeInsets.zero,
      leading: const Icon(Icons.description_outlined,
          size: 18, color: AppColors.primary),
      title: Text(
        doc.originalFileName.isNotEmpty ? doc.originalFileName : 'Tệp #${doc.id}',
        overflow: TextOverflow.ellipsis,
        style: const TextStyle(fontSize: 12.5, fontWeight: FontWeight.w600),
      ),
      subtitle: Text(
        '${verificationDocumentTypeLabel(doc.documentType)} • ${_formatFileSize(doc.fileSizeBytes)}',
        style: const TextStyle(fontSize: 11.5, color: AppColors.textSecondary),
      ),
      trailing: TextButton.icon(
        onPressed: isOpening ? null : () => _openSubmittedDocument(doc.id),
        icon: isOpening
            ? const SizedBox(
                width: 14,
                height: 14,
                child: CircularProgressIndicator(strokeWidth: 2),
              )
            : const Icon(Icons.open_in_new_rounded, size: 16),
        label: const Text('Xem tệp'),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final summary = rec.verificationSummary;
    final profile = rec.profile;
    final latest = summary?.latestRequest;
    final isVerified =
        summary?.isVerified == true || profile?.isVerified == true;
    final activeStatus = latest?.status ??
        summary?.verificationStatus ??
        profile?.verificationStatus ??
        (isVerified ? 'VERIFIED' : 'UNVERIFIED');
    final isPending = activeStatus == 'PENDING_REVIEW';
    final isChanges = activeStatus == 'CHANGES_REQUESTED';
    final isRejected = activeStatus == 'REJECTED' || activeStatus == 'REVOKED';
    final existingMasked =
        summary?.citizenIdMasked ?? profile?.citizenIdMasked;
    final showForm = !isPending && (!isVerified || _isEditingWhenVerified);
    final hasUnsavedInput = showForm &&
        !rec.isSubmitting &&
        (_pickedDocs.isNotEmpty ||
            _citizenIdCtrl.text.trim().isNotEmpty ||
            _householdTaxCtrl.text.trim().isNotEmpty ||
            _enterpriseTaxCtrl.text.trim().isNotEmpty);

    return PopScope(
      canPop: !hasUnsavedInput,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        final discard = await showConfirmDialog(
          context,
          title: 'Rời khỏi hồ sơ xác minh?',
          message:
              'Thông tin và chứng từ bạn đã chọn chưa được gửi sẽ bị mất nếu rời trang lúc này.',
          confirmLabel: 'Rời trang',
          cancelLabel: 'Ở lại',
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
        bottom: const PreferredSize(
          preferredSize: Size.fromHeight(1),
          child: Divider(height: 1, color: RecruiterPalette.border),
        ),
        title: const Text(
          'Xác minh nhà tuyển dụng',
          style: TextStyle(
            fontSize: 16.5,
            fontWeight: FontWeight.w700,
            color: RecruiterPalette.ink,
          ),
        ),
      ),
      body: RefreshIndicator(
        onRefresh: _initLoad,
        child: SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(16),
          child: ResponsiveContainer(
            maxWidth: 760,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                // Quy trình thẩm định Banner
                Container(
                  padding: const EdgeInsets.all(14),
                  decoration: BoxDecoration(
                    color: AppColors.sky,
                    borderRadius: BorderRadius.circular(14),
                    border: Border.all(
                      color: AppColors.primary.withValues(alpha: 0.25),
                    ),
                  ),
                  child: const Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        'Quy trình thẩm định thủ công bởi Quản lý',
                        style: TextStyle(
                          fontWeight: FontWeight.w800,
                          color: AppColors.navy,
                          fontSize: 13.5,
                        ),
                      ),
                      SizedBox(height: 4),
                      Text(
                        'Sau khi Quản lý đối soát thông tin liên hệ hoặc tra cứu MST trên Cổng ĐKDN / Tổng cục Thuế, tài khoản sẽ được gắn huy hiệu xác minh công khai trên mọi tin tuyển dụng.',
                        style: TextStyle(
                          fontSize: 12.5,
                          color: AppColors.textSecondary,
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 12),

                if (rec.verificationError != null && summary == null) ...[
                  Card(
                    color: AppColors.errorLight,
                    child: ListTile(
                      leading: const Icon(Icons.error_outline_rounded,
                          color: AppColors.error),
                      title: Text(
                        rec.verificationError!,
                        style: const TextStyle(
                          fontSize: 12.5,
                          color: AppColors.error,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                      trailing: TextButton(
                        onPressed: _initLoad,
                        child: const Text('Thử lại'),
                      ),
                    ),
                  ),
                  const SizedBox(height: 8),
                ],

                // Status Banner: VERIFIED
                if (isVerified)
                  Card(
                    color: AppColors.successLight,
                    child: Padding(
                      padding: const EdgeInsets.all(14),
                      child: Row(
                        children: [
                          const Icon(Icons.verified_rounded,
                              color: AppColors.success, size: 28),
                          const SizedBox(width: 12),
                          Expanded(
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Text(
                                  summary?.verifiedBadgeLabel ??
                                      profile?.verifiedBadgeLabel ??
                                      'Nhà tuyển dụng đã xác minh',
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w800,
                                    color: AppColors.navy,
                                  ),
                                ),
                                if ((summary?.verifiedTaxCode ??
                                        profile?.verifiedTaxCode) !=
                                    null)
                                  Text(
                                    'MST đã xác thực: ${summary?.verifiedTaxCode ?? profile?.verifiedTaxCode}',
                                    style: const TextStyle(
                                      fontSize: 12.5,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                                if ((summary?.verifiedAtUtc ??
                                        profile?.verifiedAtUtc) !=
                                    null)
                                  Text(
                                    'Xác minh lúc: ${DateFormatter.formatDateTime(summary?.verifiedAtUtc ?? profile?.verifiedAtUtc)}',
                                    style: const TextStyle(
                                      fontSize: 12,
                                      color: AppColors.textSecondary,
                                    ),
                                  ),
                              ],
                            ),
                          ),
                          if (!isPending)
                            OutlinedButton(
                              onPressed: () => setState(() {
                                _isEditingWhenVerified =
                                    !_isEditingWhenVerified;
                              }),
                              child: Text(
                                _isEditingWhenVerified
                                    ? 'Đóng form'
                                    : 'Cập nhật',
                              ),
                            ),
                        ],
                      ),
                    ),
                  ),

                // Status Banner: PENDING_REVIEW
                if (isPending)
                  Card(
                    color: AppColors.sky,
                    child: Padding(
                      padding: const EdgeInsets.all(14),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              const Icon(Icons.hourglass_top_rounded,
                                  color: AppColors.primary),
                              const SizedBox(width: 10),
                              Expanded(
                                child: Text(
                                  'Hồ sơ #${latest?.id ?? ""} (${_typeLabel(latest?.employerType ?? _employerType)}) đang chờ Quản lý thẩm định. Bạn không thể đổi loại hình hoặc gửi lại lúc này.',
                                  style: const TextStyle(
                                    fontSize: 13,
                                    fontWeight: FontWeight.w600,
                                  ),
                                ),
                              ),
                            ],
                          ),
                          if (latest != null && latest.documents.isNotEmpty) ...[
                            const Divider(height: 18),
                            const Text(
                              'Tài liệu minh chứng đã nộp:',
                              style: TextStyle(
                                fontWeight: FontWeight.w700,
                                fontSize: 12.5,
                              ),
                            ),
                            for (final doc in latest.documents)
                              _buildDocumentRow(doc),
                          ],
                        ],
                      ),
                    ),
                  ),

                // Status Banner: CHANGES_REQUESTED / REJECTED / REVOKED
                if (isChanges || isRejected)
                  Card(
                    color: isChanges
                        ? AppColors.warningLight
                        : AppColors.errorLight,
                    child: Padding(
                      padding: const EdgeInsets.all(14),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            isChanges
                                ? 'Quản lý yêu cầu bổ sung hồ sơ'
                                : (activeStatus == 'REVOKED'
                                    ? 'Huy hiệu xác minh đã bị thu hồi'
                                    : 'Hồ sơ xác minh không được duyệt'),
                            style: TextStyle(
                              fontWeight: FontWeight.w800,
                              color: isChanges
                                  ? AppColors.sunDeep
                                  : AppColors.error,
                            ),
                          ),
                          if ((latest?.rejectionReason ??
                                  latest?.reviewNotes) !=
                              null) ...[
                            const SizedBox(height: 4),
                            Text(
                              latest?.rejectionReason ??
                                  latest?.reviewNotes ??
                                  '',
                              style: const TextStyle(fontSize: 13),
                            ),
                          ],
                        ],
                      ),
                    ),
                  ),

                if (showForm) ...[
                  const SizedBox(height: 12),
                  Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Form(
                        key: _formKey,
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.stretch,
                          children: [
                            const Text(
                              '1. Loại hình nhà tuyển dụng *',
                              style: TextStyle(
                                fontWeight: FontWeight.w800,
                                fontSize: 14,
                              ),
                            ),
                            const SizedBox(height: 8),
                            Wrap(
                              spacing: 8,
                              runSpacing: 8,
                              children: [
                                for (final type in const [
                                  'INDIVIDUAL',
                                  'HOUSEHOLD_STORE',
                                  'ENTERPRISE',
                                ])
                                  ChoiceChip(
                                    label: Text(_typeLabel(type)),
                                    selected: _employerType == type,
                                    onSelected: isPending
                                        ? null
                                        : (_) => setState(() {
                                              _employerType = type;
                                              _selectedDocType =
                                                  _defaultDocTypeFor(type);
                                            }),
                                  ),
                              ],
                            ),
                            const SizedBox(height: 6),
                            Text(
                              _typeSubtitle(_employerType),
                              style: const TextStyle(
                                fontSize: 12,
                                color: AppColors.textSecondary,
                              ),
                            ),
                            const SizedBox(height: 16),
                            const Text(
                              '2. Thông tin liên hệ & Nơi làm việc',
                              style: TextStyle(
                                fontWeight: FontWeight.w800,
                                fontSize: 14,
                              ),
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _contactNameCtrl,
                              label: 'Họ tên người phụ trách tuyển dụng *',
                              validator: (v) {
                                final t = v?.trim() ?? '';
                                if (t.isEmpty) {
                                  return 'Vui lòng nhập họ tên người liên hệ';
                                }
                                if (t.length > 150) {
                                  return 'Tối đa 150 ký tự';
                                }
                                return null;
                              },
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _contactRoleCtrl,
                              label: 'Vai trò / Chức vụ *',
                              hint: _defaultRoleFor(_employerType),
                              validator: (v) {
                                final t = v?.trim() ?? '';
                                if (t.length > 100) return 'Tối đa 100 ký tự';
                                return null;
                              },
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _contactPhoneCtrl,
                              label: 'Số điện thoại liên hệ *',
                              keyboardType: TextInputType.phone,
                              validator: (v) {
                                final t = v?.trim() ?? '';
                                if (t.isEmpty) {
                                  return 'Vui lòng nhập SĐT liên hệ';
                                }
                                if (!_isValidVnPhone(t)) {
                                  return 'SĐT không đúng định dạng Việt Nam';
                                }
                                return null;
                              },
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _contactEmailCtrl,
                              label: 'Email liên hệ *',
                              keyboardType: TextInputType.emailAddress,
                              validator: (v) =>
                                  (v == null || !_isValidEmail(v))
                                      ? 'Email liên hệ không hợp lệ'
                                      : null,
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _workplaceCtrl,
                              label: 'Địa chỉ nơi làm việc thực tế *',
                              validator: (v) {
                                final t = v?.trim() ?? '';
                                if (t.isEmpty) {
                                  return 'Vui lòng nhập địa chỉ làm việc';
                                }
                                if (t.length > 255) return 'Tối đa 255 ký tự';
                                return null;
                              },
                            ),
                            const SizedBox(height: 16),

                            // Group 1: INDIVIDUAL
                            if (_employerType == 'INDIVIDUAL') ...[
                              const Text(
                                '3. Thông tin Cá nhân / Hộ gia đình',
                                style: TextStyle(
                                  fontWeight: FontWeight.w800,
                                  fontSize: 14,
                                ),
                              ),
                              const SizedBox(height: 10),
                              if (existingMasked != null &&
                                  existingMasked.isNotEmpty) ...[
                                Container(
                                  padding: const EdgeInsets.symmetric(
                                      horizontal: 12, vertical: 8),
                                  decoration: BoxDecoration(
                                    color: AppColors.successLight,
                                    borderRadius: BorderRadius.circular(10),
                                  ),
                                  child: Text(
                                    'Đã lưu định danh CCCD: $existingMasked (không bắt buộc nhập lại)',
                                    style: const TextStyle(
                                      fontSize: 12,
                                      fontWeight: FontWeight.w600,
                                      color: AppColors.navy,
                                    ),
                                  ),
                                ),
                                const SizedBox(height: 10),
                              ],
                              CustomTextField(
                                controller: _relationCtrl,
                                label: 'Mối quan hệ với công việc tuyển dụng *',
                                hint: 'VD: Phụ huynh, Chủ nhà, Cá nhân thuê trực tiếp...',
                                validator: (v) {
                                  final t = v?.trim() ?? '';
                                  if (t.isEmpty) {
                                    return 'Vui lòng nêu rõ mối quan hệ với công việc';
                                  }
                                  if (t.length > 150) return 'Tối đa 150 ký tự';
                                  return null;
                                },
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _purposeCtrl,
                                label: 'Mô tả nhu cầu tuyển dụng * (10–1000 ký tự)',
                                hint: 'VD: Cần gia sư dạy kèm Toán lớp 8 tại nhà 3 buổi/tuần...',
                                maxLines: 3,
                                validator: (v) {
                                  final t = v?.trim() ?? '';
                                  if (t.length < 10) {
                                    return 'Vui lòng mô tả ít nhất 10 ký tự để Quản lý đối soát';
                                  }
                                  if (t.length > 1000) {
                                    return 'Tối đa 1000 ký tự';
                                  }
                                  return null;
                                },
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _citizenIdCtrl,
                                label: 'Số CCCD (12 chữ số)',
                                hint: 'Nhập 12 chữ số nếu chưa đính kèm ảnh giấy tờ',
                                keyboardType: TextInputType.number,
                                inputFormatters: [
                                  FilteringTextInputFormatter.digitsOnly,
                                  LengthLimitingTextInputFormatter(12),
                                ],
                                validator: (v) {
                                  final raw =
                                      (v ?? '').trim().replaceAll(RegExp(r'\s+'), '');
                                  if (raw.isEmpty) return null;
                                  if (!RegExp(r'^\d{12}$').hasMatch(raw)) {
                                    return 'Số CCCD phải gồm đúng 12 chữ số';
                                  }
                                  return null;
                                },
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _backupPhoneCtrl,
                                label: 'Số điện thoại dự phòng (tùy chọn)',
                                keyboardType: TextInputType.phone,
                                validator: (v) {
                                  final t = v?.trim() ?? '';
                                  if (t.isEmpty) return null;
                                  if (!_isValidVnPhone(t)) {
                                    return 'SĐT dự phòng không đúng định dạng Việt Nam';
                                  }
                                  return null;
                                },
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _socialUrlCtrl,
                                label: 'Link Facebook / Zalo / LinkedIn (tùy chọn)',
                                hint: 'https://...',
                                validator: (v) {
                                  final t = v?.trim() ?? '';
                                  if (t.isEmpty) return null;
                                  if (!_isValidHttpUrl(t)) {
                                    return 'Liên kết phải bắt đầu bằng http:// hoặc https://';
                                  }
                                  return null;
                                },
                              ),
                            ]
                            // Group 2: HOUSEHOLD_STORE
                            else if (_employerType == 'HOUSEHOLD_STORE') ...[
                              const Text(
                                '3. Thông tin Cửa hàng / Hộ kinh doanh',
                                style: TextStyle(
                                  fontWeight: FontWeight.w800,
                                  fontSize: 14,
                                ),
                              ),
                              const SizedBox(height: 4),
                              const Text(
                                'Cần ít nhất 1 kênh xác minh: MST HKD, link Google Maps/Fanpage hoặc ảnh biển hiệu/ĐKHKD.',
                                style: TextStyle(
                                  fontSize: 12,
                                  color: AppColors.textSecondary,
                                ),
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _storeNameCtrl,
                                label: 'Tên cửa hàng / Quán / HKD *',
                                validator: (v) =>
                                    (v == null || v.trim().isEmpty)
                                        ? 'Vui lòng nhập tên cửa hàng'
                                        : null,
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _ownerNameCtrl,
                                label: 'Họ tên chủ quán / Quản lý trực tiếp *',
                                validator: (v) =>
                                    (v == null || v.trim().isEmpty)
                                        ? 'Vui lòng nhập tên chủ quán / quản lý'
                                        : null,
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _householdTaxCtrl,
                                label: 'Mã số thuế HKD (10 hoặc 10-3 số)',
                                keyboardType: TextInputType.text,
                                validator: (v) {
                                  final t = v?.trim() ?? '';
                                  if (t.isEmpty) return null;
                                  if (!_isValidTaxCode(t)) {
                                    return 'MST phải gồm 10 chữ số (hoặc dạng 10-3 chữ số)';
                                  }
                                  return null;
                                },
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _storefrontUrlCtrl,
                                label: 'Link Google Maps / Fanpage / Website quán',
                                hint: 'https://...',
                                validator: (v) {
                                  final t = v?.trim() ?? '';
                                  if (t.isEmpty) return null;
                                  if (!_isValidHttpUrl(t)) {
                                    return 'Link phải bắt đầu bằng http:// hoặc https://';
                                  }
                                  return null;
                                },
                              ),
                            ]
                            // Group 3: ENTERPRISE
                            else ...[
                              const Text(
                                '3. Thông tin Doanh nghiệp / Công ty',
                                style: TextStyle(
                                  fontWeight: FontWeight.w800,
                                  fontSize: 14,
                                ),
                              ),
                              const SizedBox(height: 4),
                              const Text(
                                'Nếu dùng email cá nhân (Gmail/Yahoo...) và khác tên Người đại diện pháp luật, vui lòng đính kèm Giấy ĐKDN hoặc Giấy ủy quyền.',
                                style: TextStyle(
                                  fontSize: 12,
                                  color: AppColors.textSecondary,
                                ),
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _legalCompanyCtrl,
                                label: 'Tên pháp lý đầy đủ theo ĐKDN *',
                                validator: (v) =>
                                    (v == null || v.trim().isEmpty)
                                        ? 'Vui lòng nhập tên pháp lý trên ĐKDN'
                                        : null,
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _brandNameCtrl,
                                label: 'Tên thương hiệu hiển thị (tùy chọn)',
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _enterpriseTaxCtrl,
                                label: 'Mã số thuế / Mã số doanh nghiệp *',
                                hint: 'VD: 0101234567 hoặc 0101234567-001',
                                validator: (v) {
                                  final t = v?.trim() ?? '';
                                  if (t.isEmpty) {
                                    return 'Vui lòng nhập mã số thuế doanh nghiệp';
                                  }
                                  if (!_isValidTaxCode(t)) {
                                    return 'MST phải gồm 10 chữ số (hoặc dạng 10-3 chữ số)';
                                  }
                                  return null;
                                },
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _hqAddressCtrl,
                                label: 'Địa chỉ trụ sở chính theo ĐKDN *',
                                validator: (v) =>
                                    (v == null || v.trim().isEmpty)
                                        ? 'Vui lòng nhập địa chỉ trụ sở chính'
                                        : null,
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _branchAddressCtrl,
                                label: 'Địa chỉ chi nhánh / Văn phòng làm việc (tùy chọn)',
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _legalRepCtrl,
                                label: 'Người đại diện pháp luật trên ĐKDN *',
                                validator: (v) =>
                                    (v == null || v.trim().isEmpty)
                                        ? 'Vui lòng nhập tên Người đại diện pháp luật'
                                        : null,
                              ),
                              const SizedBox(height: 10),
                              CustomTextField(
                                controller: _companyWebsiteCtrl,
                                label: 'Website doanh nghiệp (tùy chọn)',
                                hint: 'https://...',
                                validator: (v) {
                                  final t = v?.trim() ?? '';
                                  if (t.isEmpty) return null;
                                  if (!_isValidHttpUrl(t)) {
                                    return 'Website phải bắt đầu bằng http:// hoặc https://';
                                  }
                                  return null;
                                },
                              ),
                            ],

                            const SizedBox(height: 16),
                            Text(
                              '4. Tài liệu minh chứng (tối đa $_maxFileCount tệp, <= 5 MB/tệp)',
                              style: const TextStyle(
                                fontWeight: FontWeight.w800,
                                fontSize: 14,
                              ),
                            ),
                            const SizedBox(height: 8),
                            DropdownButtonFormField<String>(
                              key: ValueKey(_selectedDocType),
                              initialValue: _selectedDocType,
                              decoration: const InputDecoration(
                                labelText: 'Loại tài liệu mặc định khi thêm tệp',
                              ),
                              items: const [
                                DropdownMenuItem(
                                  value: 'BUSINESS_LICENSE',
                                  child: Text('Giấy ĐKDN / ĐKHKD'),
                                ),
                                DropdownMenuItem(
                                  value: 'STOREFRONT_PHOTO',
                                  child: Text('Ảnh biển hiệu / Cơ sở làm việc'),
                                ),
                                DropdownMenuItem(
                                  value: 'AUTHORIZATION_LETTER',
                                  child: Text('Giấy ủy quyền / Thẻ nhân viên HR'),
                                ),
                                DropdownMenuItem(
                                  value: 'REPRESENTATIVE_ID_CARD',
                                  child: Text('Giấy tờ định danh / CCCD'),
                                ),
                                DropdownMenuItem(
                                  value: 'OTHER_PROOF',
                                  child: Text('Tài liệu minh chứng khác'),
                                ),
                              ],
                              onChanged: isPending
                                  ? null
                                  : (v) {
                                      if (v != null) {
                                        setState(() => _selectedDocType = v);
                                      }
                                    },
                            ),
                            const SizedBox(height: 10),
                            Wrap(
                              spacing: 8,
                              runSpacing: 8,
                              children: [
                                OutlinedButton.icon(
                                  onPressed:
                                      (isPending || _pickedDocs.length >= _maxFileCount)
                                          ? null
                                          : _captureDocumentPhoto,
                                  icon: const Icon(Icons.photo_camera_outlined,
                                      size: 18),
                                  label: const Text('Chụp ảnh'),
                                ),
                                OutlinedButton.icon(
                                  onPressed:
                                      (isPending || _pickedDocs.length >= _maxFileCount)
                                          ? null
                                          : _pickGalleryPhoto,
                                  icon: const Icon(Icons.photo_library_outlined,
                                      size: 18),
                                  label: const Text('Thư viện ảnh'),
                                ),
                                OutlinedButton.icon(
                                  onPressed:
                                      (isPending || _pickedDocs.length >= _maxFileCount)
                                          ? null
                                          : _pickDocuments,
                                  icon: const Icon(Icons.attach_file_rounded,
                                      size: 18),
                                  label: Text(
                                    _pickedDocs.isEmpty
                                        ? 'Chọn tệp (PDF/Ảnh)'
                                        : 'Thêm tệp (${_pickedDocs.length}/$_maxFileCount)',
                                  ),
                                ),
                              ],
                            ),
                            if (_pickedDocs.isNotEmpty) ...[
                              const SizedBox(height: 8),
                              for (int i = 0; i < _pickedDocs.length; i++)
                                Container(
                                  margin: const EdgeInsets.only(bottom: 6),
                                  padding: const EdgeInsets.symmetric(
                                      horizontal: 10, vertical: 6),
                                  decoration: BoxDecoration(
                                    color: AppColors.background,
                                    borderRadius: BorderRadius.circular(10),
                                    border: Border.all(color: AppColors.border),
                                  ),
                                  child: Row(
                                    children: [
                                      const Icon(Icons.insert_drive_file_outlined,
                                          size: 18, color: AppColors.primary),
                                      const SizedBox(width: 8),
                                      Expanded(
                                        child: Column(
                                          crossAxisAlignment:
                                              CrossAxisAlignment.start,
                                          children: [
                                            Text(
                                              _pickedDocs[i]
                                                  .file
                                                  .path
                                                  .split(Platform.pathSeparator)
                                                  .last,
                                              overflow: TextOverflow.ellipsis,
                                              style: const TextStyle(
                                                fontSize: 12.5,
                                                fontWeight: FontWeight.w600,
                                              ),
                                            ),
                                            Text(
                                              '${verificationDocumentTypeLabel(_pickedDocs[i].documentType)} • ${_formatFileSize(_pickedDocs[i].file.existsSync() ? _pickedDocs[i].file.lengthSync() : 0)}',
                                              style: const TextStyle(
                                                fontSize: 11,
                                                color: AppColors.textSecondary,
                                              ),
                                            ),
                                          ],
                                        ),
                                      ),
                                      IconButton(
                                        icon: const Icon(Icons.close, size: 18),
                                        onPressed: () => setState(
                                            () => _pickedDocs.removeAt(i)),
                                      ),
                                    ],
                                  ),
                                ),
                            ],

                            const SizedBox(height: 10),
                            CheckboxListTile(
                              contentPadding: EdgeInsets.zero,
                              value: _agreePrivacy,
                              onChanged: isPending
                                  ? null
                                  : (v) => setState(
                                      () => _agreePrivacy = v ?? false),
                              title: const Text(
                                'Tôi đồng ý cho CampusJob xử lý dữ liệu cá nhân & minh chứng để thẩm định theo Nghị định 13/2023/NĐ-CP.',
                                style: TextStyle(fontSize: 12.5),
                              ),
                            ),
                            const SizedBox(height: 12),
                            ElevatedButton(
                              onPressed: (rec.isSubmitting || isPending)
                                  ? null
                                  : _submit,
                              child: rec.isSubmitting
                                  ? const SizedBox(
                                      height: 20,
                                      width: 20,
                                      child: CircularProgressIndicator(
                                        color: Colors.white,
                                        strokeWidth: 2,
                                      ),
                                    )
                                  : Text(
                                      isChanges
                                          ? 'Gửi lại hồ sơ đã bổ sung'
                                          : 'Gửi hồ sơ xác minh',
                                    ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                ],

                // History section with details & signed document access
                if (summary != null && summary.history.isNotEmpty) ...[
                  const SizedBox(height: 16),
                  Text(
                    'Lịch sử hồ sơ đã gửi (${summary.history.length})',
                    style: const TextStyle(
                      fontWeight: FontWeight.w800,
                      fontSize: 14,
                    ),
                  ),
                  const SizedBox(height: 8),
                  for (final item in summary.history)
                    Card(
                      margin: const EdgeInsets.only(bottom: 8),
                      child: Padding(
                        padding: const EdgeInsets.all(12),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              children: [
                                Expanded(
                                  child: Text(
                                    'Hồ sơ #${item.id} • ${_typeLabel(item.employerType)}',
                                    style: const TextStyle(
                                      fontWeight: FontWeight.w700,
                                      fontSize: 13.5,
                                    ),
                                  ),
                                ),
                                StatusBadge(
                                  status: item.status,
                                  labelOverride: item.status.toUpperCase() ==
                                          'REJECTED'
                                      ? 'Bị từ chối'
                                      : null,
                                ),
                              ],
                            ),
                            const SizedBox(height: 4),
                            Text(
                              'Gửi lúc: ${DateFormatter.formatDateTime(item.submittedAtUtc)}',
                              style: const TextStyle(
                                fontSize: 12,
                                color: AppColors.textSecondary,
                              ),
                            ),
                            if (item.reviewedAtUtc != null &&
                                item.reviewedAtUtc!.trim().isNotEmpty)
                              Text(
                                'Xét duyệt lúc: ${DateFormatter.formatDateTime(item.reviewedAtUtc)}',
                                style: const TextStyle(
                                  fontSize: 12,
                                  color: AppColors.textSecondary,
                                ),
                              ),
                            if ((item.rejectionReason ?? item.reviewNotes) !=
                                    null &&
                                (item.rejectionReason ?? item.reviewNotes)!
                                    .trim()
                                    .isNotEmpty) ...[
                              const SizedBox(height: 4),
                              Text(
                                'Phản hồi Quản lý: ${item.rejectionReason ?? item.reviewNotes}',
                                style: const TextStyle(
                                  fontSize: 12.5,
                                  color: AppColors.navy,
                                ),
                              ),
                            ],
                            if (item.documents.isNotEmpty) ...[
                              const Divider(height: 14),
                              for (final doc in item.documents)
                                _buildDocumentRow(doc),
                            ],
                          ],
                        ),
                      ),
                    ),
                ],
                const SizedBox(height: 24),
              ],
            ),
          ),
        ),
      ),
      ),
    );
  }
}
