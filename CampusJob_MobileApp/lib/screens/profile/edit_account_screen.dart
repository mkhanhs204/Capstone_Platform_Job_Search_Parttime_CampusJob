import 'dart:async';
import 'package:flutter/cupertino.dart';
import 'package:flutter/material.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/location_service.dart';
import '../../providers/auth_provider.dart';
import '../../providers/job_provider.dart';
import '../../providers/profile_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/custom_text_field.dart';
import '../../widgets/recruiter_ui_kit.dart';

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
  String _lastAddressTrimmed = '';
  bool _preserveCoordsWhileTyping = false;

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
    _lastAddressTrimmed = _addressCtrl.text.trim();
    _lat = profile?.latitude;
    _lng = profile?.longitude;

    WidgetsBinding.instance.addPostFrameCallback((_) async {
      final authProv = context.read<AuthProvider>();
      final profileProv = context.read<ProfileProvider>();
      final jobProv = context.read<JobProvider>();
      await Future.wait([
        authProv.refreshAccountProfile(),
        if (authProv.currentUser?.isJobSeeker ?? true)
          profileProv.fetchProfile(),
      ]);
      if (!mounted) return;
      final refreshed = authProv.currentUser;
      final refreshedProfile = profileProv.profile;
      setState(() {
        if (refreshed != null) {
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
            final upper = refreshed.gender!.trim().toUpperCase();
            if (upper == 'MALE' || upper == 'FEMALE' || upper == 'OTHER') {
              _gender = upper;
            }
          }
        }
        if (refreshedProfile != null) {
          if (refreshedProfile.address != null &&
              refreshedProfile.address!.trim().isNotEmpty) {
            _addressCtrl.text = refreshedProfile.address!;
            _lastAddressTrimmed = refreshedProfile.address!.trim();
            _preserveCoordsWhileTyping = false;
          }
          if (refreshedProfile.latitude != null &&
              refreshedProfile.longitude != null) {
            _lat = refreshedProfile.latitude;
            _lng = refreshedProfile.longitude;
          }
        }
      });
      if (refreshedProfile != null) {
        jobProv.syncProfileLocation(
          refreshedProfile.latitude,
          refreshedProfile.longitude,
        );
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
      if (authProvider.currentUser?.isJobSeeker == true) {
        await context.read<ProfileProvider>().fetchProfile();
      }
      if (!mounted) return;
      _showSnack('Đã cập nhật thông tin tài khoản thành công!');
    } else {
      _showSnack(authProvider.errorMessage ?? 'Cập nhật thất bại.',
          isError: true);
    }
  }

  Future<void> _pickOnMap() async {
    final profileProvider = context.read<ProfileProvider>();
    LatLng selected = LatLng(_lat ?? 21.0285, _lng ?? 105.8542);
    String? resolvedAddress;
    bool reverseGeocoding = false;
    int reverseSeq = 0;

    final result = await showModalBottomSheet<({LatLng point, String? address})>(
      context: context,
      isScrollControlled: true,
      enableDrag: false,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
      ),
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setModalState) {
          Future<void> runReverseGeocode(LatLng point) async {
            final reqId = ++reverseSeq;
            setModalState(() {
              reverseGeocoding = true;
              resolvedAddress = null;
            });
            final addr = await profileProvider.reverseGeocode(
              point.latitude,
              point.longitude,
            );
            if (!ctx.mounted || reqId != reverseSeq) return;
            setModalState(() {
              reverseGeocoding = false;
              if (addr != null && addr.isNotEmpty) {
                resolvedAddress = addr;
              }
            });
          }

          return SafeArea(
            child: SizedBox(
              height: MediaQuery.sizeOf(ctx).height * 0.72,
              child: Column(
                children: [
                  Padding(
                    padding: const EdgeInsets.fromLTRB(16, 14, 16, 8),
                    child: Row(
                      children: [
                        const Expanded(
                          child: Text(
                            'Chạm bản đồ để ghim vị trí nơi ở',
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
                  Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 16),
                    child: Align(
                      alignment: Alignment.centerLeft,
                      child: Text(
                        'Tọa độ đang chọn: ${selected.latitude.toStringAsFixed(5)}, ${selected.longitude.toStringAsFixed(5)}',
                        style: const TextStyle(
                          fontSize: 12.5,
                          color: AppColors.textSecondary,
                          fontWeight: FontWeight.w600,
                        ),
                      ),
                    ),
                  ),
                  if (reverseGeocoding)
                    const Padding(
                      padding: EdgeInsets.fromLTRB(16, 4, 16, 0),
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
                  else if (resolvedAddress != null)
                    Padding(
                      padding: const EdgeInsets.fromLTRB(16, 4, 16, 0),
                      child: Row(
                        children: [
                          const Icon(Icons.check_circle_rounded,
                              size: 14, color: AppColors.success),
                          const SizedBox(width: 5),
                          Expanded(
                            child: Text(
                              resolvedAddress!,
                              maxLines: 2,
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
                  const SizedBox(height: 8),
                  Expanded(
                    child: FlutterMap(
                      options: MapOptions(
                        initialCenter: selected,
                        initialZoom: 15,
                        onTap: (_, point) {
                          setModalState(() => selected = point);
                          runReverseGeocode(point);
                        },
                      ),
                      children: [
                        TileLayer(
                          urlTemplate:
                              'https://tiles.track-asia.com/raster-tiles/v2/{z}/{x}/{y}.png?key=your-trackasia-api-key',
                          tileDimension: 512,
                          zoomOffset: -1,
                          minNativeZoom: 1,
                          maxNativeZoom: 16,
                          userAgentPackageName: 'vn.campusjob.mobileapp',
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
                  ),
                  Padding(
                    padding: const EdgeInsets.all(16),
                    child: SizedBox(
                      width: double.infinity,
                      child: ElevatedButton.icon(
                        onPressed: reverseGeocoding
                            ? null
                            : () => Navigator.pop(
                                  ctx,
                                  (point: selected, address: resolvedAddress),
                                ),
                        icon: reverseGeocoding
                            ? const SizedBox(
                                width: 16,
                                height: 16,
                                child: CircularProgressIndicator(strokeWidth: 2),
                              )
                            : const Icon(Icons.check_circle_outline),
                        label: Text(
                          reverseGeocoding
                              ? 'Đang xác định địa chỉ...'
                              : 'Xác nhận vị trí này',
                        ),
                      ),
                    ),
                  ),
                ],
              ),
            ),
          );
        },
      ),
    );

    if (result != null && mounted) {
      setState(() {
        _lat = result.point.latitude;
        _lng = result.point.longitude;
        if (result.address != null && result.address!.isNotEmpty) {
          _addressCtrl.text = result.address!;
          _lastAddressTrimmed = result.address!.trim();
          _preserveCoordsWhileTyping = false;
        } else if (_addressCtrl.text.trim().isEmpty) {
          _preserveCoordsWhileTyping = true;
        }
      });
      // Tự động lưu lên máy chủ ngay sau khi xác nhận ghim bản đồ (đồng bộ hành vi trên Web)
      if (_addressCtrl.text.trim().length >= 5) {
        await _saveAddress();
      } else {
        _showSnack(
            'Đã chọn tọa độ từ bản đồ! Nhập địa chỉ (≥ 5 ký tự) rồi bấm "Lưu địa chỉ & Tọa độ".');
      }
    }
  }

  Future<void> _useCurrentGps() async {
    setState(() => _locating = true);
    final pos = await LocationService().getCurrentPosition();
    if (!mounted) return;
    if (pos == null) {
      setState(() => _locating = false);
      _showSnack('Không lấy được GPS. Hãy bật quyền vị trí trên thiết bị.',
          isError: true);
      return;
    }
    final addr = await context
        .read<ProfileProvider>()
        .reverseGeocode(pos.latitude, pos.longitude);
    if (!mounted) return;
    setState(() {
      _locating = false;
      _lat = pos.latitude;
      _lng = pos.longitude;
      if (addr != null && addr.isNotEmpty) {
        _addressCtrl.text = addr;
        _lastAddressTrimmed = addr.trim();
        _preserveCoordsWhileTyping = false;
      } else if (_addressCtrl.text.trim().isEmpty) {
        _preserveCoordsWhileTyping = true;
      }
    });
    _showSnack(
      (addr != null && addr.isNotEmpty)
          ? 'Đã lấy GPS và cập nhật địa chỉ hiện tại!'
          : 'Đã lấy tọa độ GPS hiện tại thành công!',
    );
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
      _lastAddressTrimmed = res.formattedAddress.trim();
      _preserveCoordsWhileTyping = false;
      _lat = res.latitude;
      _lng = res.longitude;
    });
    _showSnack('Đã định vị tọa độ qua TrackAsia!');
  }

  Future<void> _saveAddress() async {
    final initialAddr = _addressCtrl.text.trim();
    if (initialAddr.length < 5) {
      _showSnack('Vui lòng nhập địa chỉ hợp lệ (tối thiểu 5 ký tự).',
          isError: true);
      return;
    }
    if (_lat == null || _lng == null) {
      await _geocodeTypedAddress();
      if (_lat == null || _lng == null) return;
    }
    if (!mounted) return;
    final finalAddr = _addressCtrl.text.trim();
    final savedLat = _lat!;
    final savedLng = _lng!;
    final profileProv = context.read<ProfileProvider>();
    final jobProv = context.read<JobProvider>();
    final ok = await profileProv.updateAddress(
      address: finalAddr.length >= 5 ? finalAddr : initialAddr,
      latitude: savedLat,
      longitude: savedLng,
    );
    if (!mounted) return;
    if (ok) {
      final latestProfile = profileProv.profile;
      final effectiveLat = latestProfile?.latitude ?? savedLat;
      final effectiveLng = latestProfile?.longitude ?? savedLng;
      setState(() {
        _lat = effectiveLat;
        _lng = effectiveLng;
        _preserveCoordsWhileTyping = false;
        if (latestProfile?.address != null &&
            latestProfile!.address!.trim().isNotEmpty) {
          _addressCtrl.text = latestProfile.address!;
          _lastAddressTrimmed = latestProfile.address!.trim();
        } else {
          _lastAddressTrimmed = _addressCtrl.text.trim();
        }
      });
      // Đồng bộ ngay tọa độ mới sang JobProvider để lọc bán kính & Matching cập nhật tức thì
      jobProv.updateUserLocation(effectiveLat, effectiveLng, source: 'profile');
      unawaited(jobProv.searchJobs());
      unawaited(jobProv.fetchMatchingJobs());
    }
    _showSnack(
      ok
          ? 'Đã lưu địa chỉ & tọa độ (${savedLat.toStringAsFixed(5)}, ${savedLng.toStringAsFixed(5)})!'
          : (profileProv.errorMessage ?? 'Lưu địa chỉ thất bại.'),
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

  Widget _fieldLabel(String text) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 6),
      child: Text(
        text,
        style: const TextStyle(
          fontSize: 13,
          fontWeight: FontWeight.w600,
          color: RecruiterPalette.ink,
        ),
      ),
    );
  }

  InputDecoration _cleanInputDecoration({
    String? hintText,
    IconData? prefixIcon,
    bool readOnlyStyle = false,
  }) {
    return InputDecoration(
      hintText: hintText,
      hintStyle: const TextStyle(
        fontSize: 13.5,
        color: RecruiterPalette.inkMuted,
      ),
      prefixIcon: prefixIcon != null
          ? Icon(
              prefixIcon,
              size: 18,
              color: readOnlyStyle
                  ? RecruiterPalette.inkMuted
                  : RecruiterPalette.inkSecondary,
            )
          : null,
      filled: true,
      fillColor: readOnlyStyle
          ? const Color(0xFFF1F5F9)
          : RecruiterPalette.surfaceSubtle,
      contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 13),
      enabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(color: RecruiterPalette.border),
      ),
      disabledBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(color: RecruiterPalette.border),
      ),
      focusedBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(
          color: RecruiterPalette.brand,
          width: 1.5,
        ),
      ),
      errorBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(color: RecruiterPalette.danger),
      ),
      focusedErrorBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(
          color: RecruiterPalette.danger,
          width: 1.5,
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final authProvider = context.watch<AuthProvider>();
    final profileProvider = context.watch<ProfileProvider>();
    final email = authProvider.currentUser?.email ?? '';
    final isJobSeeker = authProvider.currentUser?.isJobSeeker ?? true;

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
          isJobSeeker
              ? 'Tài khoản cá nhân & Địa chỉ'
              : 'Thông tin cá nhân',
          style: const TextStyle(
            fontSize: 16.5,
            fontWeight: FontWeight.w700,
            color: RecruiterPalette.ink,
          ),
        ),
      ),
      body: SingleChildScrollView(
        padding: const EdgeInsets.fromLTRB(16, 16, 16, 28),
        child: ResponsiveContainer(
          maxWidth: 760,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              // Card 1: Thông tin cá nhân (đồng bộ Account.tsx)
              RecruiterSurfaceCard(
                padding: const EdgeInsets.all(18),
                radius: 16,
                child: Form(
                  key: _formKey,
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      const Text(
                        'Thông tin định danh',
                        style: TextStyle(
                          fontSize: 16,
                          fontWeight: FontWeight.w700,
                          color: RecruiterPalette.ink,
                        ),
                      ),
                      const SizedBox(height: 16),
                      _fieldLabel('Email tài khoản'),
                      TextFormField(
                        initialValue: email,
                        enabled: false,
                        style: const TextStyle(
                          fontSize: 14,
                          color: RecruiterPalette.inkSecondary,
                        ),
                        decoration: _cleanInputDecoration(
                          prefixIcon: CupertinoIcons.mail,
                          readOnlyStyle: true,
                        ),
                      ),
                      const SizedBox(height: 14),
                      _fieldLabel('Họ và tên *'),
                      TextFormField(
                        controller: _nameCtrl,
                        style: const TextStyle(
                          fontSize: 14,
                          color: RecruiterPalette.ink,
                        ),
                        decoration: _cleanInputDecoration(
                          hintText: 'Nhập họ và tên',
                          prefixIcon: CupertinoIcons.person,
                        ),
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
                      _fieldLabel('Số điện thoại di động'),
                      TextFormField(
                        controller: _phoneCtrl,
                        keyboardType: TextInputType.phone,
                        style: const TextStyle(
                          fontSize: 14,
                          color: RecruiterPalette.ink,
                        ),
                        decoration: _cleanInputDecoration(
                          hintText: '0912345678 hoặc +84912345678',
                          prefixIcon: CupertinoIcons.phone,
                        ),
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
                      _fieldLabel('Ngày sinh'),
                      InkWell(
                        onTap: _pickDob,
                        borderRadius: BorderRadius.circular(12),
                        child: Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 14, vertical: 13),
                          decoration: BoxDecoration(
                            color: RecruiterPalette.surfaceSubtle,
                            borderRadius: BorderRadius.circular(12),
                            border: Border.all(color: RecruiterPalette.border),
                          ),
                          child: Row(
                            children: [
                              const Icon(
                                CupertinoIcons.calendar,
                                size: 18,
                                color: RecruiterPalette.inkSecondary,
                              ),
                              const SizedBox(width: 10),
                              Expanded(
                                child: Text(
                                  _dateOfBirth == null
                                      ? 'Chọn ngày sinh'
                                      : '${_dateOfBirth!.day.toString().padLeft(2, '0')}/${_dateOfBirth!.month.toString().padLeft(2, '0')}/${_dateOfBirth!.year}',
                                  style: TextStyle(
                                    fontSize: 14,
                                    color: _dateOfBirth == null
                                        ? RecruiterPalette.inkMuted
                                        : RecruiterPalette.ink,
                                  ),
                                ),
                              ),
                              const Icon(
                                CupertinoIcons.chevron_down,
                                size: 15,
                                color: RecruiterPalette.inkMuted,
                              ),
                            ],
                          ),
                        ),
                      ),
                      const SizedBox(height: 14),
                      _fieldLabel('Giới tính'),
                      Container(
                        padding: const EdgeInsets.all(3),
                        decoration: BoxDecoration(
                          color: RecruiterPalette.surfaceSubtle,
                          borderRadius: BorderRadius.circular(11),
                          border: Border.all(color: RecruiterPalette.border),
                        ),
                        child: Row(
                          children: [
                            for (final item in const <(String, String)>[
                              ('MALE', 'Nam'),
                              ('FEMALE', 'Nữ'),
                              ('OTHER', 'Khác'),
                            ])
                              Expanded(
                                child: InkWell(
                                  borderRadius: BorderRadius.circular(8),
                                  onTap: () =>
                                      setState(() => _gender = item.$1),
                                  child: AnimatedContainer(
                                    duration: const Duration(milliseconds: 140),
                                    padding:
                                        const EdgeInsets.symmetric(vertical: 9),
                                    decoration: BoxDecoration(
                                      color: _gender == item.$1
                                          ? RecruiterPalette.brand
                                          : Colors.transparent,
                                      borderRadius: BorderRadius.circular(8),
                                    ),
                                    child: Text(
                                      item.$2,
                                      textAlign: TextAlign.center,
                                      style: TextStyle(
                                        fontSize: 13,
                                        fontWeight: _gender == item.$1
                                            ? FontWeight.w600
                                            : FontWeight.w500,
                                        color: _gender == item.$1
                                            ? Colors.white
                                            : RecruiterPalette.inkSecondary,
                                      ),
                                    ),
                                  ),
                                ),
                              ),
                          ],
                        ),
                      ),
                      const SizedBox(height: 20),
                      FilledButton(
                        style: FilledButton.styleFrom(
                          backgroundColor: RecruiterPalette.brand,
                          foregroundColor: Colors.white,
                          elevation: 0,
                          padding: const EdgeInsets.symmetric(vertical: 13),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(12),
                          ),
                        ),
                        onPressed:
                            authProvider.isLoading ? null : _saveAccountInfo,
                        child: Text(
                          authProvider.isLoading
                              ? 'Đang lưu...'
                              : 'Lưu thông tin cá nhân',
                          style: const TextStyle(
                            fontSize: 14,
                            fontWeight: FontWeight.w600,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ),

              if (isJobSeeker) ...[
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
                          hint: 'Số nhà, đường, phường/xã, tỉnh/thành phố...',
                          prefixIcon: Icons.home_outlined,
                          onChanged: (val) {
                            final trimmed = val.trim();
                            if (trimmed != _lastAddressTrimmed) {
                              _lastAddressTrimmed = trimmed;
                              if (!_preserveCoordsWhileTyping &&
                                  (_lat != null || _lng != null)) {
                                setState(() {
                                  _lat = null;
                                  _lng = null;
                                });
                              }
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
                                  _geocoding ? null : _geocodeTypedAddress,
                              icon: const Icon(Icons.search_rounded, size: 18),
                              label: Text(_geocoding
                                  ? 'Đang định vị...'
                                  : 'Tìm tọa độ từ địa chỉ'),
                            ),
                            OutlinedButton.icon(
                              onPressed: _locating ? null : _useCurrentGps,
                              icon: const Icon(Icons.my_location_rounded,
                                  size: 18),
                              label: Text(_locating
                                  ? 'Đang lấy GPS...'
                                  : 'Lấy GPS máy'),
                            ),
                            OutlinedButton.icon(
                              onPressed: _pickOnMap,
                              icon: const Icon(Icons.map_outlined, size: 18),
                              label: const Text('Ghim trên bản đồ'),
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
              ],
              const SizedBox(height: 24),
            ],
          ),
        ),
      ),
    );
  }
}
