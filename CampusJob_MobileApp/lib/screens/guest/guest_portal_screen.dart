import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/api_endpoints.dart';
import '../../core/constants/app_colors.dart';
import '../../core/network/api_client.dart';
import '../../core/utils/currency_formatter.dart';
import '../../models/recruiter_model.dart';
import '../../providers/auth_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/campusjob_logo.dart';
import '../auth/register_screen.dart';

/// Màn hình Dành cho Khách & Giới thiệu Giải pháp Nhà tuyển dụng (đồng bộ trang #/for-recruiters trên Web App)
class GuestPortalScreen extends StatefulWidget {
  final Dio? dio;

  const GuestPortalScreen({super.key, this.dio});

  @override
  State<GuestPortalScreen> createState() => _GuestPortalScreenState();
}

class _GuestPortalScreenState extends State<GuestPortalScreen> {
  List<PackageDto> _packages = [];
  bool _loading = true;
  String? _error;

  @override
  void initState() {
    super.initState();
    _loadPackages();
  }

  Future<void> _loadPackages() async {
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final client = widget.dio ?? ApiClient().dio;
      final res = await client.get(ApiEndpoints.packages);
      if (res.statusCode == 200 && res.data is List<dynamic>) {
        _packages = (res.data as List<dynamic>)
            .map((e) => PackageDto.fromJson(e as Map<String, dynamic>))
            .toList();
      }
    } catch (e) {
      _error = ApiClient.extractErrorMessage(e);
    } finally {
      if (mounted) {
        setState(() => _loading = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final authProvider = context.read<AuthProvider>();

    return Scaffold(
      appBar: AppBar(
        title: const CampusJobLogo(size: 30, roleBadge: 'Khách'),
        actions: [
          TextButton(
            onPressed: () {
              authProvider.exitGuestMode();
              Navigator.of(context, rootNavigator: true)
                  .popUntil((route) => route.isFirst);
            },
            child: const Text(
              'Đăng nhập',
              style: TextStyle(fontWeight: FontWeight.w700),
            ),
          ),
          const SizedBox(width: 8),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: _loadPackages,
        child: SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(16),
          child: ResponsiveContainer(
            maxWidth: 1040,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                // 1. Guest Welcome Card
                Container(
                  padding: const EdgeInsets.all(20),
                  decoration: BoxDecoration(
                    gradient: const LinearGradient(
                      colors: [AppColors.navy, AppColors.primary],
                      begin: Alignment.topLeft,
                      end: Alignment.bottomRight,
                    ),
                    borderRadius: BorderRadius.circular(22),
                  ),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Container(
                        padding: const EdgeInsets.symmetric(
                          horizontal: 10,
                          vertical: 4,
                        ),
                        decoration: BoxDecoration(
                          color: Colors.white.withValues(alpha: 0.14),
                          borderRadius: BorderRadius.circular(20),
                        ),
                        child: const Text(
                          'CHẾ ĐỘ KHÁCH THAM QUAN',
                          style: TextStyle(
                            fontSize: 10.5,
                            fontWeight: FontWeight.w800,
                            color: AppColors.sun,
                          ),
                        ),
                      ),
                      const SizedBox(height: 10),
                      const Text(
                        'Kết nối việc làm part-time & thực tập dành cho sinh viên',
                        style: TextStyle(
                          fontSize: 20,
                          fontWeight: FontWeight.w800,
                          color: Colors.white,
                          height: 1.3,
                        ),
                      ),
                      const SizedBox(height: 8),
                      const Text(
                        'Đăng nhập hoặc tạo tài khoản Sinh viên / Nhà tuyển dụng để ứng tuyển, quản lý lịch rảnh thông minh hoặc đăng tin tuyển dụng.',
                        style: TextStyle(
                          color: Colors.white70,
                          fontSize: 13.5,
                          height: 1.45,
                        ),
                      ),
                      const SizedBox(height: 16),
                      Wrap(
                        spacing: 10,
                        runSpacing: 10,
                        children: [
                          ElevatedButton.icon(
                            style: ElevatedButton.styleFrom(
                              backgroundColor: AppColors.sun,
                              foregroundColor: AppColors.navy,
                            ),
                            onPressed: () {
                              authProvider.exitGuestMode();
                              Navigator.of(context, rootNavigator: true)
                                  .popUntil((route) => route.isFirst);
                            },
                            icon: const Icon(Icons.login_rounded, size: 18),
                            label: const Text('Đăng nhập ngay'),
                          ),
                          OutlinedButton.icon(
                            style: OutlinedButton.styleFrom(
                              backgroundColor: Colors.white.withValues(alpha: 0.12),
                              foregroundColor: Colors.white,
                              side: const BorderSide(color: Colors.white54),
                            ),
                            onPressed: () => Navigator.push(
                              context,
                              MaterialPageRoute(
                                builder: (_) => const RegisterScreen(),
                              ),
                            ),
                            icon: const Icon(Icons.person_add_outlined, size: 18),
                            label: const Text('Đăng ký tài khoản'),
                          ),
                        ],
                      ),
                    ],
                  ),
                ),

                const SizedBox(height: 20),

                // 2. Giá trị cho Nhà tuyển dụng (đồng bộ ForRecruiters.tsx trên Web App)
                const Text(
                  'Giải pháp dành cho Nhà tuyển dụng',
                  style: TextStyle(
                    fontSize: 18,
                    fontWeight: FontWeight.w800,
                    color: AppColors.navy,
                  ),
                ),
                const SizedBox(height: 4),
                const Text(
                  'Tuyển sinh viên đúng lịch rảnh, gần địa điểm làm việc và kích hoạt gói đăng tin qua PayOS.',
                  style: TextStyle(
                    fontSize: 13.5,
                    color: AppColors.textSecondary,
                  ),
                ),
                const SizedBox(height: 12),

                LayoutBuilder(
                  builder: (context, constraints) {
                    final cols = constraints.maxWidth >= 700 ? 2 : 1;
                    final features = const [
                      (
                        icon: Icons.schedule_rounded,
                        bg: AppColors.sky,
                        fg: AppColors.primary,
                        title: 'Khớp lịch rảnh & khoảng cách',
                        desc:
                            'Ưu tiên sinh viên rảnh trùng ca làm và ở gần cơ sở qua định vị TrackAsia.',
                      ),
                      (
                        icon: Icons.bolt_rounded,
                        bg: AppColors.butter,
                        fg: AppColors.sunDeep,
                        title: 'Tin Tuyển gấp (URGENT)',
                        desc:
                            'Gắn nhãn nổi bật và ưu tiên hiển thị khi cửa hàng cần bổ sung nhân sự ngay.',
                      ),
                      (
                        icon: Icons.people_outline_rounded,
                        bg: AppColors.mint,
                        fg: AppColors.success,
                        title: 'Duyệt ứng viên tập trung',
                        desc:
                            'Theo dõi hồ sơ, kinh nghiệm, gửi Offer và quản lý lịch làm trên một màn hình.',
                      ),
                      (
                        icon: Icons.qr_code_2_rounded,
                        bg: AppColors.pink,
                        fg: Color(0xFFB4235A),
                        title: 'Thanh toán VietQR PayOS',
                        desc:
                            'Đối soát tự động 24/7, cộng lượt đăng Thường & Tuyển gấp ngay lập tức.',
                      ),
                    ];
                    if (cols == 1) {
                      return Column(
                        children: features
                            .map((f) => Padding(
                                  padding: const EdgeInsets.only(bottom: 10),
                                  child: _FeatureTile(
                                    icon: f.icon,
                                    bg: f.bg,
                                    fg: f.fg,
                                    title: f.title,
                                    desc: f.desc,
                                  ),
                                ))
                            .toList(),
                      );
                    }
                    return GridView.count(
                      crossAxisCount: 2,
                      shrinkWrap: true,
                      physics: const NeverScrollableScrollPhysics(),
                      crossAxisSpacing: 12,
                      mainAxisSpacing: 12,
                      childAspectRatio: 2.3,
                      children: features
                          .map((f) => _FeatureTile(
                                icon: f.icon,
                                bg: f.bg,
                                fg: f.fg,
                                title: f.title,
                                desc: f.desc,
                              ))
                          .toList(),
                    );
                  },
                ),

                const SizedBox(height: 20),

                // 3. Bảng giá gói dịch vụ công khai (GET /api/packages)
                Row(
                  children: [
                    const Expanded(
                      child: Text(
                        'Bảng giá gói đăng tin',
                        style: TextStyle(
                          fontSize: 18,
                          fontWeight: FontWeight.w800,
                          color: AppColors.navy,
                        ),
                      ),
                    ),
                    TextButton.icon(
                      onPressed: _loadPackages,
                      icon: const Icon(Icons.refresh_rounded, size: 18),
                      label: const Text('Tải lại'),
                    ),
                  ],
                ),
                const SizedBox(height: 8),

                if (_loading)
                  const Padding(
                    padding: EdgeInsets.symmetric(vertical: 28),
                    child: Center(child: CircularProgressIndicator()),
                  )
                else if (_error != null)
                  Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        children: [
                          Text(
                            _error!,
                            style: const TextStyle(color: AppColors.error),
                          ),
                          const SizedBox(height: 10),
                          OutlinedButton(
                            onPressed: _loadPackages,
                            child: const Text('Thử lại'),
                          ),
                        ],
                      ),
                    ),
                  )
                else if (_packages.isEmpty)
                  const Card(
                    child: Padding(
                      padding: EdgeInsets.all(20),
                      child: Text(
                        'Hiện chưa có gói dịch vụ nào đang mở bán.',
                        textAlign: TextAlign.center,
                        style: TextStyle(color: AppColors.textSecondary),
                      ),
                    ),
                  )
                else
                  ..._packages.map((pkg) {
                    final hasUrgent = (pkg.urgentPostLimit ?? 0) > 0;
                    return Card(
                      margin: const EdgeInsets.only(bottom: 12),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(18),
                        side: BorderSide(
                          color: hasUrgent ? AppColors.primary : AppColors.rule,
                          width: hasUrgent ? 1.5 : 1,
                        ),
                      ),
                      child: Padding(
                        padding: const EdgeInsets.all(16),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              children: [
                                Expanded(
                                  child: Text(
                                    pkg.name,
                                    style: const TextStyle(
                                      fontSize: 16,
                                      fontWeight: FontWeight.w800,
                                      color: AppColors.navy,
                                    ),
                                  ),
                                ),
                                if (hasUrgent)
                                  Container(
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 10,
                                      vertical: 4,
                                    ),
                                    decoration: BoxDecoration(
                                      color: AppColors.sun,
                                      borderRadius: BorderRadius.circular(20),
                                    ),
                                    child: const Text(
                                      'Có Tuyển gấp',
                                      style: TextStyle(
                                        fontSize: 11,
                                        fontWeight: FontWeight.w800,
                                        color: AppColors.navy,
                                      ),
                                    ),
                                  ),
                              ],
                            ),
                            if ((pkg.description ?? '').isNotEmpty) ...[
                              const SizedBox(height: 6),
                              Text(
                                pkg.description!,
                                style: const TextStyle(
                                  fontSize: 13,
                                  color: AppColors.textSecondary,
                                ),
                              ),
                            ],
                            const SizedBox(height: 10),
                            Row(
                              children: [
                                Text(
                                  CurrencyFormatter.format(pkg.price),
                                  style: const TextStyle(
                                    fontSize: 20,
                                    fontWeight: FontWeight.w900,
                                    color: AppColors.primary,
                                  ),
                                ),
                                const Text(
                                  ' / gói',
                                  style: TextStyle(
                                    fontSize: 12.5,
                                    color: AppColors.textMuted,
                                  ),
                                ),
                                const Spacer(),
                                ElevatedButton(
                                  onPressed: () => Navigator.push(
                                    context,
                                    MaterialPageRoute(
                                      builder: (_) => const RegisterScreen(),
                                    ),
                                  ),
                                  child: const Text('Đăng ký mua gói'),
                                ),
                              ],
                            ),
                            const Divider(height: 20),
                            Wrap(
                              spacing: 14,
                              runSpacing: 6,
                              children: [
                                Text(
                                  '✓ ${pkg.normalPostLimit ?? 0} lượt tin Thường',
                                  style: const TextStyle(
                                    fontSize: 13,
                                    fontWeight: FontWeight.w600,
                                  ),
                                ),
                                Text(
                                  '★ ${pkg.urgentPostLimit ?? 0} lượt Tuyển gấp',
                                  style: TextStyle(
                                    fontSize: 13,
                                    fontWeight: FontWeight.w600,
                                    color: hasUrgent
                                        ? AppColors.urgent
                                        : AppColors.textMuted,
                                  ),
                                ),
                              ],
                            ),
                          ],
                        ),
                      ),
                    );
                  }),

                const SizedBox(height: 12),
                const Center(
                  child: Text(
                    'Lưu ý: Quản lý vận hành & Quản trị viên hệ thống sử dụng giao diện Web App.',
                    textAlign: TextAlign.center,
                    style: TextStyle(fontSize: 12, color: AppColors.textMuted),
                  ),
                ),
                const SizedBox(height: 20),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _FeatureTile extends StatelessWidget {
  final IconData icon;
  final Color bg;
  final Color fg;
  final String title;
  final String desc;

  const _FeatureTile({
    required this.icon,
    required this.bg,
    required this.fg,
    required this.title,
    required this.desc,
  });

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Container(
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(
                color: bg,
                borderRadius: BorderRadius.circular(12),
              ),
              child: Icon(icon, color: fg, size: 22),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    title,
                    style: const TextStyle(
                      fontSize: 14.5,
                      fontWeight: FontWeight.w800,
                      color: AppColors.navy,
                    ),
                  ),
                  const SizedBox(height: 4),
                  Text(
                    desc,
                    style: const TextStyle(
                      fontSize: 12.5,
                      color: AppColors.textSecondary,
                      height: 1.4,
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}
