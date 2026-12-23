import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../../core/constants/app_colors.dart';
import '../../core/services/notification_navigation.dart';
import '../../core/utils/date_formatter.dart';
import '../../providers/notification_provider.dart';
import '../../widgets/empty_state.dart';

class NotificationsScreen extends StatefulWidget {
  const NotificationsScreen({super.key});

  @override
  State<NotificationsScreen> createState() => _NotificationsScreenState();
}

class _NotificationsScreenState extends State<NotificationsScreen> {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      context.read<NotificationProvider>().fetchNotifications();
    });
  }

  @override
  Widget build(BuildContext context) {
    final notificationProvider = context.watch<NotificationProvider>();

    return Scaffold(
      appBar: AppBar(
        title: const Text('Thông báo'),
        actions: [
          if (notificationProvider.unreadCount > 0)
            TextButton(
              onPressed: () {
                notificationProvider.markAllAsRead();
              },
              child: const Text('Đọc tất cả'),
            ),
        ],
      ),
      body: RefreshIndicator(
        onRefresh: () async => notificationProvider.fetchNotifications(),
        child: notificationProvider.isLoading
            ? const Center(child: CircularProgressIndicator())
            : notificationProvider.notifications.isEmpty
                ? EmptyState(
                    icon: Icons.notifications_none,
                    title: 'Không có thông báo mới',
                    description:
                        'Các cập nhật về lời mời làm việc (Offer) và kết quả duyệt đơn sẽ hiển thị tại đây.',
                  )
                : ListView.builder(
                    padding: const EdgeInsets.symmetric(
                        horizontal: 16, vertical: 10),
                    itemCount: notificationProvider.notifications.length,
                    itemBuilder: (context, index) {
                      final n = notificationProvider.notifications[index];

                      return Card(
                        margin: const EdgeInsets.only(bottom: 8),
                        elevation: 0,
                        color: n.isRead
                            ? Colors.white
                            : AppColors.primaryContainer.withValues(alpha: 0.3),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(12),
                          side: BorderSide(
                            color: n.isRead
                                ? AppColors.border
                                : AppColors.primaryLight,
                          ),
                        ),
                        child: ListTile(
                          onTap: () {
                            if (!n.isRead) {
                              notificationProvider.markAsRead(n.id);
                            }
                            if (n.payload?['applicationId'] != null ||
                                n.isHighMatchAlert ||
                                n.jobId != null ||
                                n.jobIds.isNotEmpty ||
                                (n.targetUrl != null &&
                                    n.targetUrl!.isNotEmpty)) {
                              NotificationNavigationHelper.openFromNotification(
                                context,
                                n,
                              );
                            }
                          },
                          leading: CircleAvatar(
                            backgroundColor: n.isHighMatchAlert
                                ? (n.isRead
                                    ? const Color(0xFFFFEDD5)
                                    : const Color(0xFFEA580C))
                                : (n.isRead
                                    ? Colors.grey.shade200
                                    : AppColors.primary),
                            child: Icon(
                              n.isHighMatchAlert
                                  ? Icons.local_fire_department_rounded
                                  : Icons.notifications,
                              size: 18,
                              color: n.isHighMatchAlert
                                  ? (n.isRead
                                      ? const Color(0xFFEA580C)
                                      : Colors.white)
                                  : (n.isRead
                                      ? Colors.grey.shade700
                                      : Colors.white),
                            ),
                          ),
                          title: Text(
                            n.title,
                            style: TextStyle(
                              fontWeight: n.isRead
                                  ? FontWeight.w600
                                  : FontWeight.w700,
                              fontSize: 14,
                            ),
                          ),
                          subtitle: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const SizedBox(height: 2),
                              Text(
                                n.content,
                                style: const TextStyle(fontSize: 13),
                              ),
                              if (n.isHighMatchAlert) ...[
                                const SizedBox(height: 6),
                                Row(
                                  children: [
                                    const Icon(
                                      Icons.arrow_forward_rounded,
                                      size: 13,
                                      color: Color(0xFFEA580C),
                                    ),
                                    const SizedBox(width: 4),
                                    Text(
                                      n.alertMode == 'digest'
                                          ? 'Xem danh sách việc phù hợp > ${n.minScore ?? 80}%'
                                          : 'Xem chi tiết việc làm',
                                      style: const TextStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w700,
                                        color: Color(0xFFEA580C),
                                      ),
                                    ),
                                  ],
                                ),
                              ],
                              const SizedBox(height: 6),
                              Row(
                                children: [
                                  const Icon(
                                    Icons.schedule_rounded,
                                    size: 13,
                                    color: AppColors.textMuted,
                                  ),
                                  const SizedBox(width: 4),
                                  Text(
                                    DateFormatter.formatDateTime(n.createdAtUtc),
                                    style: const TextStyle(
                                      fontSize: 11.5,
                                      fontWeight: FontWeight.w500,
                                      color: AppColors.textMuted,
                                    ),
                                  ),
                                ],
                              ),
                            ],
                          ),
                        ),
                      );
                    },
                  ),
      ),
    );
  }
}
