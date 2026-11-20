import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'package:qr_flutter/qr_flutter.dart';
import '../../core/constants/app_colors.dart';
import '../../core/utils/currency_formatter.dart';
import '../../core/utils/date_formatter.dart';
import '../../core/utils/external_url_opener.dart';
import '../../models/recruiter_model.dart';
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

  Future<void> _openCheckoutUrl(String url) async {
    final ok = await ExternalUrlOpener.open(url);
    if (!mounted) return;
    if (!ok) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Không thể mở liên kết thanh toán PayOS.'),
          backgroundColor: AppColors.error,
        ),
      );
    }
  }

  Future<void> _handleCheckStatus(
    int orderCode, {
    BuildContext? dialogCtx,
  }) async {
    final rec = context.read<RecruiterProvider>();
    final status = await rec.checkPaymentStatus(orderCode);
    if (!mounted) return;
    if (status == null) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(rec.errorMessage ?? 'Không thể kiểm tra đơn hàng.'),
          backgroundColor: AppColors.error,
        ),
      );
      return;
    }
    if (status == 'PAID') {
      if (dialogCtx != null && dialogCtx.mounted) Navigator.pop(dialogCtx);
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Thanh toán thành công! Hạn mức tin đã được cộng.'),
          backgroundColor: AppColors.success,
        ),
      );
    } else if (status == 'CANCELLED' || status == 'EXPIRED') {
      if (dialogCtx != null && dialogCtx.mounted) Navigator.pop(dialogCtx);
      final statusVi = status == 'CANCELLED' ? 'Đã hủy' : 'Hết hạn';
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text('Đơn #$orderCode đã ở trạng thái: $statusVi.'),
          backgroundColor: AppColors.warning,
        ),
      );
    } else {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text('Đơn #$orderCode vẫn đang chờ thanh toán.'),
          backgroundColor: AppColors.info,
        ),
      );
    }
  }

  Future<void> _handleCancelOrder(
    int orderCode, {
    BuildContext? dialogCtx,
  }) async {
    final rec = context.read<RecruiterProvider>();
    final ok = await rec.cancelPayment(orderCode);
    if (!mounted) return;
    if (ok && dialogCtx != null && dialogCtx.mounted) {
      Navigator.pop(dialogCtx);
    }
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? 'Đã hủy đơn thanh toán #$orderCode.'
              : (rec.errorMessage ?? 'Không thể hủy đơn thanh toán.'),
        ),
        backgroundColor: ok ? AppColors.success : AppColors.error,
      ),
    );
  }

  void _showPendingOrderSheet(TransactionHistoryItemDto tx) {
    showDialog(
      context: context,
      builder: (ctx) => AlertDialog(
        title: Text('Đơn chờ thanh toán #${tx.orderCode}'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              tx.packageName,
              style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15),
            ),
            const SizedBox(height: 6),
            Text('Số tiền: ${CurrencyFormatter.format(tx.pricePaid)}'),
            Text('Ngày tạo: ${DateFormatter.formatDate(tx.purchasedAtUtc)}'),
            const SizedBox(height: 10),
            const Text(
              'Nếu bạn đã chuyển khoản qua PayOS, bấm "Kiểm tra kết quả" để đồng bộ hạn mức ngay lập tức.',
              style: TextStyle(fontSize: 12.5, color: AppColors.textSecondary),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => _handleCancelOrder(tx.orderCode, dialogCtx: ctx),
            style: TextButton.styleFrom(foregroundColor: AppColors.error),
            child: const Text('Hủy đơn'),
          ),
          ElevatedButton.icon(
            onPressed: () => _handleCheckStatus(tx.orderCode, dialogCtx: ctx),
            icon: const Icon(Icons.refresh_rounded, size: 18),
            label: const Text('Kiểm tra kết quả'),
          ),
        ],
      ),
    );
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
        content: SingleChildScrollView(
          child: Column(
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
              const SizedBox(height: 12),
              if (result.checkoutUrl.isNotEmpty) ...[
                SizedBox(
                  width: double.infinity,
                  child: FilledButton.icon(
                    key: const Key('open_payos_checkout_button'),
                    onPressed: () => _openCheckoutUrl(result.checkoutUrl),
                    icon: const Icon(Icons.open_in_new_rounded, size: 18),
                    label: const Text('Mở trang thanh toán PayOS'),
                  ),
                ),
                const SizedBox(height: 8),
              ],
              SizedBox(
                width: double.infinity,
                child: OutlinedButton.icon(
                  key: const Key('check_payos_status_button'),
                  onPressed: () =>
                      _handleCheckStatus(result.orderCode, dialogCtx: ctx),
                  icon: const Icon(Icons.verified_outlined, size: 17),
                  label: const Text('Kiểm tra kết quả thanh toán'),
                ),
              ),
            ],
          ),
        ),
        actions: [
          TextButton(
            onPressed: () =>
                _handleCancelOrder(result.orderCode, dialogCtx: ctx),
            style: TextButton.styleFrom(foregroundColor: AppColors.error),
            child: const Text('Hủy đơn'),
          ),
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
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Expanded(
                                  child: Text(
                                    pkg.name,
                                    style: const TextStyle(
                                      fontSize: 16,
                                      fontWeight: FontWeight.w800,
                                    ),
                                  ),
                                ),
                                const SizedBox(width: 12),
                                Text(
                                  CurrencyFormatter.format(pkg.price),
                                  style: const TextStyle(
                                    fontSize: 16,
                                    fontWeight: FontWeight.w800,
                                    color: AppColors.navy,
                                  ),
                                ),
                              ],
                            ),
                            if (pkg.description != null &&
                                pkg.description!.isNotEmpty) ...[
                              const SizedBox(height: 6),
                              Text(
                                pkg.description!,
                                style: const TextStyle(
                                    fontSize: 13,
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
                            const SizedBox(height: 12),
                            SizedBox(
                              width: double.infinity,
                              child: ElevatedButton(
                                onPressed: rec.isSubmitting
                                    ? null
                                    : () => _buyPackage(pkg.id),
                                child: const Text('Mua qua PayOS'),
                              ),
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
                    (tx) {
                      final isPending = tx.status == 'PENDING';
                      return Card(
                        margin: const EdgeInsets.only(bottom: 10),
                        child: ListTile(
                          onTap: isPending
                              ? () => _showPendingOrderSheet(tx)
                              : null,
                          title: Text(
                            tx.packageName,
                            style: const TextStyle(fontWeight: FontWeight.w700),
                          ),
                          subtitle: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                'Đơn #${tx.orderCode} • ${DateFormatter.formatDate(tx.purchasedAtUtc)}',
                                style: const TextStyle(fontSize: 12.5),
                              ),
                              const SizedBox(height: 2),
                              Text(
                                CurrencyFormatter.format(tx.pricePaid),
                                style: const TextStyle(
                                  fontSize: 13,
                                  fontWeight: FontWeight.w700,
                                  color: AppColors.navy,
                                ),
                              ),
                              if (isPending)
                                const Text(
                                  'Bấm để kiểm tra kết quả hoặc hủy đơn',
                                  style: TextStyle(
                                    fontSize: 11.5,
                                    color: AppColors.primary,
                                  ),
                                ),
                            ],
                          ),
                          trailing: StatusBadge(
                            status: isPending ? 'PAYMENT_PENDING' : tx.status,
                          ),
                        ),
                      );
                    },
                  ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
