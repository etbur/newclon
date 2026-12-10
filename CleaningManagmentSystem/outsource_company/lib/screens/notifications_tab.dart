import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../services/notification_service.dart';
import '../theme/app_theme.dart';

class NotificationsTab extends StatelessWidget {
  const NotificationsTab({super.key});

  @override
  Widget build(BuildContext context) {
    final ns = context.watch<NotificationService>();
    final items = ns.items;

    return Column(
      children: [
        if (items.isNotEmpty)
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 10, 16, 4),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Text(
                  '${ns.unreadCount} unread notifications',
                  style: TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w600,
                    color: Colors.grey.shade600,
                  ),
                ),
                TextButton.icon(
                  onPressed: ns.unreadCount > 0 ? ns.markAllRead : null,
                  icon: const Icon(Icons.done_all_rounded, size: 16),
                  label: const Text('Mark all read'),
                ),
              ],
            ),
          ),
        Expanded(
          child: RefreshIndicator(
            onRefresh: ns.loadAll,
            child: items.isEmpty
                ? ListView(
                    children: [
                      const SizedBox(height: 80),
                      Icon(Icons.notifications_none_rounded,
                          size: 48, color: Colors.grey.shade400),
                      const SizedBox(height: 10),
                      const Center(child: Text('No notifications yet.')),
                    ],
                  )
                : ListView.builder(
                    padding: const EdgeInsets.all(16),
                    itemCount: items.length,
                    itemBuilder: (_, i) {
                      final n = items[i];
                      return Card(
                        margin: const EdgeInsets.only(bottom: 10),
                        color: n.isRead
                            ? null
                            : AppTheme.primary.withValues(alpha: 0.06),
                        child: ListTile(
                          onTap: () => ns.markRead(n.id),
                          leading: CircleAvatar(
                            backgroundColor: n.isRead
                                ? Colors.grey.shade200
                                : AppTheme.primary.withValues(alpha: 0.16),
                            child: Icon(
                              n.notificationType.contains('Verified')
                                  ? Icons.verified_rounded
                                  : Icons.receipt_long_rounded,
                              color: n.isRead ? Colors.grey : AppTheme.primary,
                              size: 20,
                            ),
                          ),
                          title: Text(
                            n.title,
                            style: TextStyle(
                              fontSize: 13,
                              fontWeight: n.isRead ? FontWeight.w600 : FontWeight.w800,
                            ),
                          ),
                          subtitle: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              const SizedBox(height: 3),
                              Text(n.body, style: const TextStyle(fontSize: 12)),
                              if (n.createdAt.isNotEmpty) ...[
                                const SizedBox(height: 4),
                                Text(
                                  n.createdAt,
                                  style: TextStyle(
                                    fontSize: 10,
                                    color: Colors.grey.shade500,
                                  ),
                                ),
                              ],
                            ],
                          ),
                          trailing: !n.isRead
                              ? Container(
                                  width: 9,
                                  height: 9,
                                  decoration: const BoxDecoration(
                                    color: AppTheme.primary,
                                    shape: BoxShape.circle,
                                  ),
                                )
                              : null,
                        ),
                      );
                    },
                  ),
          ),
        ),
      ],
    );
  }
}
