import 'dart:io';
import 'package:file_picker/file_picker.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../providers/auth_provider.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/custom_text_field.dart';
import '../../widgets/status_badge.dart';

class RecruiterEkycScreen extends StatefulWidget {
  const RecruiterEkycScreen({super.key});

  @override
  State<RecruiterEkycScreen> createState() => _RecruiterEkycScreenState();
}

class _RecruiterEkycScreenState extends State<RecruiterEkycScreen> {
  final _formKey = GlobalKey<FormState>();

  String _employerType = 'INDIVIDUAL';
  bool _agreePrivacy = false;
  bool _isEditingWhenVerified = false;

  // Common contact fields
  final _contactNameCtrl = TextEditingController();
  final _contactRoleCtrl = TextEditingController();
  final _contactPhoneCtrl = TextEditingController();
  final _contactEmailCtrl = TextEditingController();
  final _workplaceCtrl = TextEditingController();

  // INDIVIDUAL fields
  final _citizenIdCtrl = TextEditingController();
  final _purposeCtrl = TextEditingController();
  final _relationCtrl = TextEditingController();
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
  final _legalRepCtrl = TextEditingController();
  final _companyWebsiteCtrl = TextEditingController();

  String _selectedDocType = 'BUSINESS_LICENSE';
  final List<MapEntry<File, String>> _pickedDocs = [];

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

    setState(() {
      _employerType = latest?.employerType ??
          profile?.employerType ??
          'INDIVIDUAL';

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

      _purposeCtrl.text = latest?.recruitmentPurpose ?? '';
      _relationCtrl.text = latest?.relationToJob ?? '';
      _socialUrlCtrl.text = latest?.socialProfileUrl ?? '';

      _storeNameCtrl.text =
          latest?.storeName ?? profile?.companyName ?? '';
      _ownerNameCtrl.text =
          latest?.ownerOrManagerName ?? user?.fullName ?? '';
      _householdTaxCtrl.text = latest?.householdTaxCode ?? '';
      _storefrontUrlCtrl.text = latest?.storefrontPublicUrl ?? '';

      _legalCompanyCtrl.text =
          latest?.legalCompanyName ?? profile?.companyName ?? '';
      _brandNameCtrl.text =
          latest?.brandName ?? profile?.companyName ?? '';
      _enterpriseTaxCtrl.text = latest?.enterpriseTaxCode ?? '';
      _hqAddressCtrl.text =
          latest?.registeredHeadquartersAddress ?? profile?.companyAddress ?? '';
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
    _citizenIdCtrl.dispose();
    _purposeCtrl.dispose();
    _relationCtrl.dispose();
    _socialUrlCtrl.dispose();
    _storeNameCtrl.dispose();
    _ownerNameCtrl.dispose();
    _householdTaxCtrl.dispose();
    _storefrontUrlCtrl.dispose();
    _legalCompanyCtrl.dispose();
    _brandNameCtrl.dispose();
    _enterpriseTaxCtrl.dispose();
    _hqAddressCtrl.dispose();
    _legalRepCtrl.dispose();
    _companyWebsiteCtrl.dispose();
    super.dispose();
  }

  Future<void> _pickDocuments() async {
    final files = await FilePicker.pickFiles(
      type: FileType.custom,
      allowedExtensions: ['jpg', 'jpeg', 'png', 'webp', 'pdf'],
    );
    if (files.isEmpty) return;
    setState(() {
      for (final f in files) {
        if (f.path != null) {
          _pickedDocs.add(MapEntry(File(f.path!), _selectedDocType));
        }
      }
    });
  }

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;
    if (!_agreePrivacy) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text(
              'Vui lòng đồng ý điều khoản xử lý dữ liệu theo Nghị định 13/2023/NĐ-CP.'),
          backgroundColor: AppColors.warning,
        ),
      );
      return;
    }

    final rec = context.read<RecruiterProvider>();
    final ok = await rec.submitRecruiterVerification(
      employerType: _employerType,
      agreePrivacyPolicy: _agreePrivacy,
      contactPersonName: _contactNameCtrl.text,
      contactPersonRole: _contactRoleCtrl.text.isEmpty
          ? _defaultRoleFor(_employerType)
          : _contactRoleCtrl.text,
      contactPhone: _contactPhoneCtrl.text,
      contactEmail: _contactEmailCtrl.text,
      workplaceAddress: _workplaceCtrl.text,
      relationToJob: _relationCtrl.text,
      recruitmentPurpose: _purposeCtrl.text,
      socialProfileUrl: _socialUrlCtrl.text,
      declaredCitizenId: _citizenIdCtrl.text,
      storeName: _storeNameCtrl.text,
      ownerOrManagerName: _ownerNameCtrl.text,
      householdTaxCode: _householdTaxCtrl.text,
      storefrontPublicUrl: _storefrontUrlCtrl.text,
      legalCompanyName: _legalCompanyCtrl.text,
      brandName: _brandNameCtrl.text,
      enterpriseTaxCode: _enterpriseTaxCtrl.text,
      registeredHeadquartersAddress: _hqAddressCtrl.text,
      legalRepresentativeName: _legalRepCtrl.text,
      companyWebsiteUrl: _companyWebsiteCtrl.text,
      documents: _pickedDocs,
    );

    if (!mounted) return;
    if (ok) {
      setState(() {
        _isEditingWhenVerified = false;
        _pickedDocs.clear();
      });
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Đã gửi hồ sơ xác minh để Quản lý thẩm định!'),
          backgroundColor: AppColors.success,
        ),
      );
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content:
              Text(rec.errorMessage ?? 'Không thể gửi hồ sơ xác minh.'),
          backgroundColor: AppColors.error,
        ),
      );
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

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final summary = rec.verificationSummary;
    final profile = rec.profile;
    final status = summary?.verificationStatus ??
        profile?.verificationStatus ??
        (profile?.isVerified == true ? 'VERIFIED' : 'UNVERIFIED');
    final isVerified = status == 'VERIFIED';
    final isPending = status == 'PENDING_REVIEW';
    final isChanges = status == 'CHANGES_REQUESTED';
    final isRejected = status == 'REJECTED' || status == 'REVOKED';
    final latest = summary?.latestRequest;
    final showForm = !isVerified || _isEditingWhenVerified;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Xác minh Nhà tuyển dụng'),
      ),
      body: SingleChildScrollView(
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
                      color: AppColors.primary.withValues(alpha: 0.25)),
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
                          fontSize: 12.5, color: AppColors.textSecondary),
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 12),

              // Status Banner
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
                                      color: AppColors.textSecondary),
                                ),
                            ],
                          ),
                        ),
                        OutlinedButton(
                          onPressed: () => setState(() {
                            _isEditingWhenVerified = !_isEditingWhenVerified;
                          }),
                          child: Text(
                            _isEditingWhenVerified ? 'Đóng biểu mẫu' : 'Cập nhật',
                          ),
                        ),
                      ],
                    ),
                  ),
                ),

              if (isPending)
                Card(
                  color: AppColors.sky,
                  child: Padding(
                    padding: const EdgeInsets.all(14),
                    child: Row(
                      children: [
                        const Icon(Icons.hourglass_top_rounded,
                            color: AppColors.primary),
                        const SizedBox(width: 10),
                        Expanded(
                          child: Text(
                            'Hồ sơ #${latest?.id ?? ""} (${_typeLabel(_employerType)}) đang chờ Quản lý thẩm định. Bạn không thể đổi loại hình hoặc gửi lại lúc này.',
                            style: const TextStyle(
                                fontSize: 13, fontWeight: FontWeight.w600),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),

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
                              : 'Hồ sơ không được duyệt / Đã thu hồi',
                          style: TextStyle(
                            fontWeight: FontWeight.w800,
                            color: isChanges
                                ? AppColors.sunDeep
                                : AppColors.error,
                          ),
                        ),
                        if ((latest?.rejectionReason ?? latest?.reviewNotes) !=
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
                                fontWeight: FontWeight.w800, fontSize: 14),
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
                                      : (_) =>
                                          setState(() => _employerType = type),
                                ),
                            ],
                          ),
                          const SizedBox(height: 16),
                          const Text(
                            '2. Thông tin liên hệ & Nơi làm việc',
                            style: TextStyle(
                                fontWeight: FontWeight.w800, fontSize: 14),
                          ),
                          const SizedBox(height: 10),
                          CustomTextField(
                            controller: _contactNameCtrl,
                            label: 'Họ tên người liên hệ *',
                            validator: (v) => (v == null || v.trim().isEmpty)
                                ? 'Vui lòng nhập họ tên người liên hệ'
                                : null,
                          ),
                          const SizedBox(height: 10),
                          CustomTextField(
                            controller: _contactRoleCtrl,
                            label: 'Vai trò / Chức vụ *',
                            hint: _defaultRoleFor(_employerType),
                          ),
                          const SizedBox(height: 10),
                          CustomTextField(
                            controller: _contactPhoneCtrl,
                            label: 'Số điện thoại liên hệ *',
                            keyboardType: TextInputType.phone,
                            validator: (v) => (v == null || v.trim().isEmpty)
                                ? 'Vui lòng nhập SĐT liên hệ'
                                : null,
                          ),
                          const SizedBox(height: 10),
                          CustomTextField(
                            controller: _contactEmailCtrl,
                            label: 'Email liên hệ *',
                            keyboardType: TextInputType.emailAddress,
                            validator: (v) => (v == null || !v.contains('@'))
                                ? 'Email không hợp lệ'
                                : null,
                          ),
                          const SizedBox(height: 10),
                          CustomTextField(
                            controller: _workplaceCtrl,
                            label: 'Địa chỉ nơi làm việc *',
                            validator: (v) => (v == null || v.trim().isEmpty)
                                ? 'Vui lòng nhập địa chỉ làm việc'
                                : null,
                          ),
                          const SizedBox(height: 16),

                          if (_employerType == 'INDIVIDUAL') ...[
                            const Text(
                              '3. Thông tin Cá nhân / Hộ gia đình',
                              style: TextStyle(
                                  fontWeight: FontWeight.w800, fontSize: 14),
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _citizenIdCtrl,
                              label: 'Số CCCD (12 số)',
                              keyboardType: TextInputType.number,
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _purposeCtrl,
                              label: 'Mục đích tuyển dụng *',
                              hint: 'VD: Gia sư cho con, phụ việc gia đình...',
                              validator: (v) => (v == null || v.trim().isEmpty)
                                  ? 'Vui lòng nhập mục đích tuyển dụng'
                                  : null,
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _socialUrlCtrl,
                              label: 'Link Facebook / Zalo cá nhân',
                            ),
                          ] else if (_employerType == 'HOUSEHOLD_STORE') ...[
                            const Text(
                              '3. Thông tin Cửa hàng / Hộ kinh doanh',
                              style: TextStyle(
                                  fontWeight: FontWeight.w800, fontSize: 14),
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _storeNameCtrl,
                              label: 'Tên cửa hàng / Quán *',
                              validator: (v) => (v == null || v.trim().isEmpty)
                                  ? 'Vui lòng nhập tên cửa hàng'
                                  : null,
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _ownerNameCtrl,
                              label: 'Chủ quán / Quản lý *',
                              validator: (v) => (v == null || v.trim().isEmpty)
                                  ? 'Vui lòng nhập tên chủ quán / quản lý'
                                  : null,
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _householdTaxCtrl,
                              label: 'Mã số thuế HKD (10 hoặc 13 số)',
                              keyboardType: TextInputType.number,
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _storefrontUrlCtrl,
                              label: 'Link Google Maps / Fanpage cửa hàng',
                            ),
                          ] else ...[
                            const Text(
                              '3. Thông tin Doanh nghiệp / Công ty',
                              style: TextStyle(
                                  fontWeight: FontWeight.w800, fontSize: 14),
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _legalCompanyCtrl,
                              label: 'Tên pháp lý trên ĐKKD *',
                              validator: (v) => (v == null || v.trim().isEmpty)
                                  ? 'Vui lòng nhập tên pháp lý trên ĐKKD'
                                  : null,
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _brandNameCtrl,
                              label: 'Tên thương hiệu hiển thị',
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _enterpriseTaxCtrl,
                              label: 'Mã số thuế Doanh nghiệp *',
                              keyboardType: TextInputType.number,
                              validator: (v) => (v == null || v.trim().isEmpty)
                                  ? 'Vui lòng nhập mã số thuế doanh nghiệp'
                                  : null,
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _hqAddressCtrl,
                              label: 'Địa chỉ trụ sở chính theo ĐKKD *',
                              validator: (v) => (v == null || v.trim().isEmpty)
                                  ? 'Vui lòng nhập địa chỉ trụ sở chính'
                                  : null,
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _legalRepCtrl,
                              label: 'Người đại diện pháp luật',
                            ),
                            const SizedBox(height: 10),
                            CustomTextField(
                              controller: _companyWebsiteCtrl,
                              label: 'Website công ty',
                            ),
                          ],

                          const SizedBox(height: 16),
                          const Text(
                            '4. Tài liệu minh chứng (PDF/Ảnh <= 5MB)',
                            style: TextStyle(
                                fontWeight: FontWeight.w800, fontSize: 14),
                          ),
                          const SizedBox(height: 8),
                          DropdownButtonFormField<String>(
                            initialValue: _selectedDocType,
                            decoration: const InputDecoration(
                              labelText: 'Loại tài liệu đính kèm',
                            ),
                            items: const [
                              DropdownMenuItem(
                                value: 'BUSINESS_LICENSE',
                                child: Text('Giấy phép ĐKKD / HKD'),
                              ),
                              DropdownMenuItem(
                                value: 'STOREFRONT_PHOTO',
                                child: Text('Ảnh mặt tiền / Bảng hiệu'),
                              ),
                              DropdownMenuItem(
                                value: 'AUTHORIZATION_LETTER',
                                child: Text('Giấy ủy quyền tuyển dụng'),
                              ),
                              DropdownMenuItem(
                                value: 'REPRESENTATIVE_ID_CARD',
                                child: Text('CCCD người đại diện'),
                              ),
                              DropdownMenuItem(
                                value: 'OTHER_PROOF',
                                child: Text('Minh chứng khác'),
                              ),
                            ],
                            onChanged: (v) {
                              if (v != null) {
                                setState(() => _selectedDocType = v);
                              }
                            },
                          ),
                          const SizedBox(height: 8),
                          OutlinedButton.icon(
                            onPressed: isPending ? null : _pickDocuments,
                            icon: const Icon(Icons.attach_file_rounded),
                            label: Text(
                              _pickedDocs.isEmpty
                                  ? 'Chọn tệp minh chứng'
                                  : 'Đã chọn ${_pickedDocs.length} tệp (+ Thêm)',
                            ),
                          ),
                          if (_pickedDocs.isNotEmpty) ...[
                            const SizedBox(height: 6),
                            for (int i = 0; i < _pickedDocs.length; i++)
                              ListTile(
                                dense: true,
                                contentPadding: EdgeInsets.zero,
                                leading: const Icon(Icons.insert_drive_file,
                                    size: 18),
                                title: Text(
                                  _pickedDocs[i]
                                      .key
                                      .path
                                      .split(Platform.pathSeparator)
                                      .last,
                                  overflow: TextOverflow.ellipsis,
                                  style: const TextStyle(fontSize: 12.5),
                                ),
                                trailing: IconButton(
                                  icon: const Icon(Icons.close, size: 18),
                                  onPressed: () =>
                                      setState(() => _pickedDocs.removeAt(i)),
                                ),
                              ),
                          ],

                          const SizedBox(height: 10),
                          CheckboxListTile(
                            contentPadding: EdgeInsets.zero,
                            value: _agreePrivacy,
                            onChanged: isPending
                                ? null
                                : (v) =>
                                    setState(() => _agreePrivacy = v ?? false),
                            title: const Text(
                              'Tôi đồng ý cho CampusJob xử lý dữ liệu cá nhân & minh chứng để thẩm định theo Nghị định 13/2023/NĐ-CP.',
                              style: TextStyle(fontSize: 12.5),
                            ),
                          ),
                          const SizedBox(height: 12),
                          ElevatedButton(
                            onPressed:
                                (rec.isSubmitting || isPending) ? null : _submit,
                            child: rec.isSubmitting
                                ? const SizedBox(
                                    height: 20,
                                    width: 20,
                                    child: CircularProgressIndicator(
                                      color: Colors.white,
                                      strokeWidth: 2,
                                    ),
                                  )
                                : const Text('Gửi hồ sơ xác minh'),
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
              ],

              if (summary != null && summary.history.isNotEmpty) ...[
                const SizedBox(height: 16),
                Text(
                  'Lịch sử hồ sơ đã gửi (${summary.history.length})',
                  style: const TextStyle(
                      fontWeight: FontWeight.w800, fontSize: 14),
                ),
                const SizedBox(height: 8),
                for (final item in summary.history)
                  Card(
                    child: ListTile(
                      dense: true,
                      title: Text(
                        'Hồ sơ #${item.id} • ${_typeLabel(item.employerType)}',
                        style: const TextStyle(fontWeight: FontWeight.w700),
                      ),
                      trailing: StatusBadge(status: item.status),
                    ),
                  ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}
