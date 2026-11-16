import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'package:qr_flutter/qr_flutter.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../core/utils/date_formatter.dart';
import '../../providers/recruiter_provider.dart';
import '../../widgets/adaptive_role_shell.dart';
import '../../widgets/status_badge.dart';

class RecruiterPackagesScreen extends StatefulWidget {
  const RecruiterPackagesScreen({super.key});

  @override
  State<RecruiterPackagesScreen> createState() =>
      _RecruiterPackagesScreenState();
}

class _RecruiterPackagesScreenState extends State<RecruiterPackagesScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final rec = context.read<RecruiterProvider>();
      rec.fetchRecruiterProfile();
      rec.fetchPackagesAndHistory();
    });
  }

  void _buyPackage(int packageId) async {
    final rec = context.read<RecruiterProvider>();
    final result = await rec.createPackageCheckout(packageId);
    if (!mounted) return;
    if (result == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(rec.errorMessage ?? 'Không thể tạo đơn thanh toán.'),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }

    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text('Thanh toán: ${result.packageName}'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              'Mã đơn: #${result.orderCode}\nSố tiền: ${CurrencyFormatter.format(result.pricePaid)}',
              textAlign: TextAlign.center,
              style: const TextStyle(fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 14),
            if (result.qrCode.isNotEmpty)
              SizedBox(
                width: 210,
                height: 210,
                child: QrImageView(
                  data: result.qrCode,
                  version: QrVersions.auto,
                ),
              ),
            const SizedBox(height: 10),
            if (result.checkoutUrl.isNotEmpty)
              SelectableText(
                result.checkoutUrl,
                style: const TextStyle(
                  fontSize: 12,
                  color: AppColors.primary,
                ),
              ),
          ],
        ),
        actions: [
          ElevatedButton(
            onPressed: () {
              Navigator.pop(ctx);
              rec.fetchRecruiterProfile();
              rec.fetchPackagesAndHistory();
            },
            child: const Text('Đóng'),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final rec = context.watch<RecruiterProvider>();
    final quota = rec.quota;

    return Scaffold(
      appBar: AppBar(title: const Text('Gói dịch vụ & Thanh toán')),
      body: RefreshIndicator(
        onRefresh: () async {
          await rec.fetchRecruiterProfile();
          await rec.fetchPackagesAndHistory();
        },
        child: SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(16),
          child: ResponsiveContainer(
            maxWidth: 960,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Card(
                  color: AppColors.navy,
                  child: Padding(
                    padding: const EdgeInsets.all(18),
                    child: Row(
                      children: [
                        const Icon(Icons.confirmation_number_rounded,
                            color: AppColors.sun, size: 32),
                        const SizedBox(width: 14),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const Text(
                                'Hạn mức còn lại hiện tại',
                                style: TextStyle(
                                    color: Colors.white70, fontSize: 12.5),
                              ),
                              const SizedBox(height: 4),
                              Text(
                                '${quota?.normalPostsRemaining ?? 0} tin thường  •  ${quota?.urgentPostsRemaining ?? 0} tin tuyển gấp',
                                style: const TextStyle(
                                  color: Colors.white,
                                  fontSize: 16,
                                  fontWeight: FontWeight.w800,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
                const SizedBox(height: 20),
                const Text(
                  'Các gói đăng tin CampusJob',
                  style: TextStyle(fontSize: 17, fontWeight: FontWeight.w800),
                ),
                const SizedBox(height: 10),
                if (rec.isLoadingPackages)
                  const Center(child: CircularProgressIndicator())
                else if (rec.packages.isEmpty)
                  const Card(
                    child: Padding(
                      padding: EdgeInsets.all(16),
                      child: Text('Hiện chưa có gói đăng tin nào đang mở bán.'),
                    ),
                  )
                else
                  ...rec.packages.map(
                    (pkg) => Card(
                      margin: const EdgeInsets.only(bottom: 12),
                      child: Padding(
                        padding: const EdgeInsets.all(16),
                        child: Row(
                          children: [
                            Expanded(
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Text(
                                    pkg.name,
                                    style: const TextStyle(
                                      fontSize: 16,
                                      fontWeight: FontWeight.w800,
                                    ),
                                  ),
                                  if (pkg.description != null &&
                                      pkg.description!.isNotEmpty) ...[
                                    const SizedBox(height: 4),
                                    Text(
                                      pkg.description!,
                                      style: const TextStyle(
                                          fontSize: 12.5,
                                          color: AppColors.textSecondary),
                                    ),
                                  ],
                                  const SizedBox(height: 8),
                                  Text(
                                    'Cộng ${pkg.normalPostLimit ?? 0} tin thường • ${pkg.urgentPostLimit ?? 0} tin gấp',
                                    style: const TextStyle(
                                      fontSize: 12.5,
                                      fontWeight: FontWeight.w700,
                                      color: AppColors.primary,
                                    ),
                                  ),
                                ],
                              ),
                            ),
                            const SizedBox(width: 12),
                            Column(
                              crossAxisAlignment: CrossAxisAlignment.end,
                              children: [
                                Text(
                                  CurrencyFormatter.format(pkg.price),
                                  style: const TextStyle(
                                    fontSize: 16,
                                    fontWeight: FontWeight.w800,
                                    color: AppColors.navy,
                                  ),
                                ),
                                const SizedBox(height: 8),
                                ElevatedButton(
                                  onPressed: rec.isSubmitting
                                      ? null
                                      : () => _buyPackage(pkg.id),
                                  child: const Text('Mua qua PayOS'),
                                ),
                              ],
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                const SizedBox(height: 22),
                const Text(
                  'Lịch sử giao dịch gần đây',
                  style: TextStyle(fontSize: 17, fontWeight: FontWeight.w800),
                ),
                const SizedBox(height: 10),
                if (rec.transactions.isEmpty)
                  const Card(
                    child: Padding(
                      padding: EdgeInsets.all(16),
                      child: Text('Chưa có giao dịch thanh toán nào.'),
                    ),
                  )
                else
                  ...rec.transactions.map(
                    (tx) => Card(
                      margin: const EdgeInsets.only(bottom: 10),
                      child: ListTile(
                        title: Text(
                          tx.packageName,
                          style: const TextStyle(fontWeight: FontWeight.w700),
                        ),
                        subtitle: Text(
                          'Đơn #${tx.orderCode} • ${DateFormatter.formatDate(tx.purchasedAtUtc)} • ${CurrencyFormatter.format(tx.pricePaid)}',
                        ),
                        trailing: StatusBadge(status: tx.status),
                      ),
                    ),
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
