import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/location_service.dart';
import '../../providers/auth_provider.dart';
import '../../providers/profile_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/custom_text_field.dart';

/// Màn hình Thông tin tài khoản cá nhân & Địa chỉ GPS (đồng bộ seeker/Account.tsx trên Web App)
class EditAccountScreen extends StatefulWidget {
  const EditAccountScreen({super.key});

  @override
  State<EditAccountScreen> createState() => _EditAccountScreenState();
}

class _EditAccountScreenState extends State<EditAccountScreen> {
  final _formKey = GlobalKey<FormState>();
  final _nameCtrl = TextEditingController();
  final _phoneCtrl = TextEditingController();
  final _addressCtrl = TextEditingController();

  DateTime? _dateOfBirth;
  String _gender = 'MALE';
  double? _lat;
  double? _lng;
  bool _locating = false;
  bool _geocoding = false;

  @override
  void initState() {
    super.initState();
    final user = context.read<AuthProvider>().currentUser;
    final profile = context.read<ProfileProvider>().profile;

    _nameCtrl.text = user?.fullName ?? profile?.displayName ?? '';
    _phoneCtrl.text = user?.phoneNumber ?? '';
    if (user?.dateOfBirth != null && user!.dateOfBirth!.isNotEmpty) {
      _dateOfBirth = DateTime.tryParse(user.dateOfBirth!.split('T').first);
    }
    if (user?.gender != null && user!.gender!.isNotEmpty) {
      final upper = user.gender!.trim().toUpperCase();
      if (upper == 'MALE' || upper == 'FEMALE' || upper == 'OTHER') {
        _gender = upper;
      }
    }
    _addressCtrl.text = profile?.address ?? '';
    _lat = profile?.latitude;
    _lng = profile?.longitude;

    WidgetsBinding.instance.addPostFrameCallback((_) async {
      await context.read<AuthProvider>().refreshAccountProfile();
      if (!mounted) return;
      final refreshed = context.read<AuthProvider>().currentUser;
      if (refreshed != null) {
        setState(() {
          if (refreshed.fullName != null) _nameCtrl.text = refreshed.fullName!;
          if (refreshed.phoneNumber != null) {
            _phoneCtrl.text = refreshed.phoneNumber!;
          }
          if (refreshed.dateOfBirth != null &&
              refreshed.dateOfBirth!.isNotEmpty) {
            _dateOfBirth =
                DateTime.tryParse(refreshed.dateOfBirth!.split('T').first);
          }
          if (refreshed.gender != null && refreshed.gender!.isNotEmpty) {
            _gender = refreshed.gender!.toUpperCase();
          }
        });
      }
    });
  }

  @override
  void dispose() {
    _nameCtrl.dispose();
    _phoneCtrl.dispose();
    _addressCtrl.dispose();
    super.dispose();
  }

  Future<void> _pickDob() async {
    final now = DateTime.now();
    final picked = await showDatePicker(
      context: context,
      initialDate: _dateOfBirth ?? DateTime(now.year - 20, 1, 1),
      firstDate: DateTime(now.year - 100),
      lastDate: now,
    );
    if (picked != null && mounted) {
      setState(() => _dateOfBirth = picked);
    }
  }

  Future<void> _saveAccountInfo() async {
    if (!_formKey.currentState!.validate()) return;

    if (_dateOfBirth != null) {
      final now = DateTime.now();
      if (_dateOfBirth!.isAfter(now)) {
        _showSnack('Ngày sinh không được ở tương lai.', isError: true);
        return;
      }
      int age = now.year - _dateOfBirth!.year;
      if (now.month < _dateOfBirth!.month ||
          (now.month == _dateOfBirth!.month && now.day < _dateOfBirth!.day)) {
        age--;
      }
      if (age < 15 || age > 100) {
        _showSnack('Độ tuổi tham gia tìm việc phải từ 15 đến 100 tuổi.',
            isError: true);
        return;
      }
    }

    final dobStr = _dateOfBirth == null
        ? null
        : '${_dateOfBirth!.year.toString().padLeft(4, '0')}-${_dateOfBirth!.month.toString().padLeft(2, '0')}-${_dateOfBirth!.day.toString().padLeft(2, '0')}';

    final authProvider = context.read<AuthProvider>();
    final ok = await authProvider.updateAccountProfile(
      fullName: _nameCtrl.text.trim(),
      phoneNumber: _phoneCtrl.text.trim(),
      dateOfBirth: dobStr,
      gender: _gender,
    );

    if (!mounted) return;
    if (ok) {
      await context.read<ProfileProvider>().fetchProfile();
      _showSnack('Đã cập nhật thông tin tài khoản thành công!');
    } else {
      _showSnack(authProvider.errorMessage ?? 'Cập nhật thất bại.',
          isError: true);
    }
  }

  Future<void> _useCurrentGps() async {
    setState(() => _locating = true);
    final pos = await LocationService().getCurrentPosition();
    if (!mounted) return;
    setState(() => _locating = false);
    if (pos == null) {
      _showSnack('Không lấy được GPS. Hãy bật quyền vị trí trên thiết bị.',
          isError: true);
      return;
    }
    setState(() {
      _lat = pos.latitude;
      _lng = pos.longitude;
    });
    _showSnack('Đã lấy tọa độ GPS hiện tại thành công!');
  }

  Future<void> _geocodeTypedAddress() async {
    final raw = _addressCtrl.text.trim();
    if (raw.length < 5) {
      _showSnack('Vui lòng nhập địa chỉ tối thiểu 5 ký tự để định vị.',
          isError: true);
      return;
    }
    setState(() => _geocoding = true);
    final res = await context.read<ProfileProvider>().geocodeAddress(raw);
    if (!mounted) return;
    setState(() => _geocoding = false);
    if (res == null) {
      _showSnack(
        context.read<ProfileProvider>().errorMessage ??
            'Không tìm thấy tọa độ cho địa chỉ này.',
        isError: true,
      );
      return;
    }
    setState(() {
      _addressCtrl.text = res.formattedAddress;
      _lat = res.latitude;
      _lng = res.longitude;
    });
    _showSnack('Đã định vị tọa độ qua TrackAsia!');
  }

  Future<void> _saveAddress() async {
    final addr = _addressCtrl.text.trim();
    if (addr.length < 5) {
      _showSnack('Vui lòng nhập địa chỉ hợp lệ (tối thiểu 5 ký tự).',
          isError: true);
      return;
    }
    if (_lat == null || _lng == null) {
      await _geocodeTypedAddress();
      if (_lat == null || _lng == null) return;
    }
    if (!mounted) return;
    final ok = await context.read<ProfileProvider>().updateAddress(
          address: addr,
          latitude: _lat!,
          longitude: _lng!,
        );
    if (!mounted) return;
    _showSnack(
      ok
          ? 'Đã lưu địa chỉ & tọa độ định vị cho thuật toán Matching!'
          : (context.read<ProfileProvider>().errorMessage ??
              'Lưu địa chỉ thất bại.'),
      isError: !ok,
    );
  }

  void _showSnack(String text, {bool isError = false}) {
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(text),
        backgroundColor: isError ? AppColors.error : AppColors.success,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final authProvider = context.watch<AuthProvider>();
    final profileProvider = context.watch<ProfileProvider>();
    final email = authProvider.currentUser?.email ?? '';

    return Scaffold(
      appBar: AppBar(title: const Text('Tài khoản cá nhân & Địa chỉ')),
      body: SingleChildScrollView(
        padding: const EdgeInsets.all(16),
        child: ResponsiveContainer(
          maxWidth: 760,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              // Card 1: Thông tin cá nhân (đồng bộ Account.tsx)
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(18),
                  child: Form(
                    key: _formKey,
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        const Text(
                          'Thông tin định danh',
                          style: TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.w800,
                            color: AppColors.navy,
                          ),
                        ),
                        const SizedBox(height: 12),
                        TextFormField(
                          initialValue: email,
                          enabled: false,
                          decoration: const InputDecoration(
                            labelText: 'Email tài khoản',
                            prefixIcon: Icon(Icons.email_outlined),
                          ),
                        ),
                        const SizedBox(height: 14),
                        CustomTextField(
                          controller: _nameCtrl,
                          label: 'Họ và tên *',
                          hint: 'Nguyễn Văn A',
                          prefixIcon: Icons.person_outline,
                          validator: (v) {
                            final t = v?.trim() ?? '';
                            if (t.isEmpty) return 'Vui lòng nhập họ và tên.';
                            if (t.length > 100) {
                              return 'Họ và tên không được vượt quá 100 ký tự.';
                            }
                            return null;
                          },
                        ),
                        const SizedBox(height: 14),
                        CustomTextField(
                          controller: _phoneCtrl,
                          label: 'Số điện thoại di động',
                          hint: '0912345678 hoặc +84912345678',
                          prefixIcon: Icons.phone_outlined,
                          keyboardType: TextInputType.phone,
                          validator: (v) {
                            final cleaned =
                                (v ?? '').trim().replaceAll(RegExp(r'[\s-]'), '');
                            if (cleaned.isEmpty) return null;
                            if (!RegExp(r'^(0|\+84)(3|5|7|8|9)\d{8}$')
                                .hasMatch(cleaned)) {
                              return 'SĐT di động VN chưa hợp lệ (10 số, VD: 0912345678).';
                            }
                            return null;
                          },
                        ),
                        const SizedBox(height: 14),
                        Row(
                          children: [
                            Expanded(
                              child: InkWell(
                                onTap: _pickDob,
                                borderRadius: BorderRadius.circular(14),
                                child: InputDecorator(
                                  decoration: const InputDecoration(
                                    labelText: 'Ngày sinh',
                                    prefixIcon: Icon(Icons.cake_outlined),
                                  ),
                                  child: Text(
                                    _dateOfBirth == null
                                        ? 'Chọn ngày sinh'
                                        : '${_dateOfBirth!.day.toString().padLeft(2, '0')}/${_dateOfBirth!.month.toString().padLeft(2, '0')}/${_dateOfBirth!.year}',
                                    style: TextStyle(
                                      color: _dateOfBirth == null
                                          ? AppColors.textMuted
                                          : AppColors.textPrimary,
                                    ),
                                  ),
                                ),
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: DropdownButtonFormField<String>(
                                initialValue: _gender,
                                decoration: const InputDecoration(
                                  labelText: 'Giới tính',
                                ),
                                items: const [
                                  DropdownMenuItem(
                                      value: 'MALE', child: Text('Nam')),
                                  DropdownMenuItem(
                                      value: 'FEMALE', child: Text('Nữ')),
                                  DropdownMenuItem(
                                      value: 'OTHER', child: Text('Khác')),
                                ],
                                onChanged: (v) {
                                  if (v != null) setState(() => _gender = v);
                                },
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 18),
                        ElevatedButton.icon(
                          onPressed:
                              authProvider.isLoading ? null : _saveAccountInfo,
                          icon: const Icon(Icons.save_outlined),
                          label: const Text('Lưu thông tin cá nhân'),
                        ),
                      ],
                    ),
                  ),
                ),
              ),

              const SizedBox(height: 16),

              // Card 2: Địa chỉ nơi ở & Tọa độ GPS
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(18),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      const Text(
                        'Địa chỉ nơi ở & Tọa độ Matching',
                        style: TextStyle(
                          fontSize: 16,
                          fontWeight: FontWeight.w800,
                          color: AppColors.navy,
                        ),
                      ),
                      const SizedBox(height: 6),
                      const Text(
                        'Cập nhật tọa độ giúp CampusJob gợi ý các việc làm gần bạn chính xác hơn.',
                        style: TextStyle(
                          fontSize: 12.5,
                          color: AppColors.textSecondary,
                        ),
                      ),
                      const SizedBox(height: 12),
                      CustomTextField(
                        controller: _addressCtrl,
                        label: 'Địa chỉ nơi ở / Ký túc xá',
                        hint: 'Số nhà, đường, quận/huyện, thành phố...',
                        prefixIcon: Icons.home_outlined,
                      ),
                      const SizedBox(height: 10),
                      Wrap(
                        spacing: 8,
                        runSpacing: 8,
                        children: [
                          OutlinedButton.icon(
                            onPressed: _geocoding ? null : _geocodeTypedAddress,
                            icon: const Icon(Icons.search_rounded, size: 18),
                            label: Text(_geocoding
                                ? 'Đang định vị...'
                                : 'Tìm tọa độ từ địa chỉ'),
                          ),
                          OutlinedButton.icon(
                            onPressed: _locating ? null : _useCurrentGps,
                            icon:
                                const Icon(Icons.my_location_rounded, size: 18),
                            label: Text(
                                _locating ? 'Đang lấy GPS...' : 'Lấy GPS máy'),
                          ),
                        ],
                      ),
                      if (_lat != null && _lng != null) ...[
                        const SizedBox(height: 10),
                        Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 12, vertical: 8),
                          decoration: BoxDecoration(
                            color: AppColors.mint,
                            borderRadius: BorderRadius.circular(10),
                          ),
                          child: Text(
                            'Tọa độ hiện tại: ${_lat!.toStringAsFixed(5)}, ${_lng!.toStringAsFixed(5)}',
                            style: const TextStyle(
                              fontSize: 12.5,
                              fontWeight: FontWeight.w700,
                              color: AppColors.success,
                            ),
                          ),
                        ),
                      ],
                      const SizedBox(height: 14),
                      ElevatedButton.icon(
                        onPressed:
                            profileProvider.isMutating ? null : _saveAddress,
                        icon: const Icon(Icons.location_on_outlined),
                        label: const Text('Lưu địa chỉ & Tọa độ'),
                      ),
                    ],
                  ),
                ),
              ),
              const SizedBox(height: 24),
            ],
          ),
        ),
      ),
    );
  }
}
