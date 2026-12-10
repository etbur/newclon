import 'package:flutter/material.dart';
import 'package:flutter_animate/flutter_animate.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import '../models/notification_model.dart';
import '../services/notification_service.dart';
import '../services/auth_service.dart';
import '../providers/language_provider.dart';
import '../theme/app_colors.dart';
import '../theme/theme_provider.dart';
import '../widgets/language_button.dart';

// ══════════════════════════════════════════════════════════════════════════════
// NOTIFICATIONS SCREEN
// ══════════════════════════════════════════════════════════════════════════════
class NotificationsScreen extends StatefulWidget {
  const NotificationsScreen({super.key});
  @override
  State<NotificationsScreen> createState() => _NotificationsScreenState();
}

class _NotificationsScreenState extends State<NotificationsScreen>
    with SingleTickerProviderStateMixin {
  late TabController _tabs;
  int _userId = 0;

  @override
  void initState() {
    super.initState();
    _tabs = TabController(length: 3, vsync: this);
    WidgetsBinding.instance.addPostFrameCallback((_) => _init());
  }

  void _init() {
    final ns   = Provider.of<NotificationService>(context, listen: false);
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user != null) {
      _userId = user.id;
      ns.startPolling(user.id, interval: const Duration(seconds: 15));
    }
  }

  @override
  void dispose() {
    _tabs.dispose();
    super.dispose();
  }

  Future<void> _refresh() async {
    final ns = Provider.of<NotificationService>(context, listen: false);
    await ns.fetchNotifications(_userId);
  }

  Future<void> _markAllRead() async {
    final ns = Provider.of<NotificationService>(context, listen: false);
    await ns.markAllAsRead(_userId);
    if (mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: const Row(
            children: [
              Icon(Icons.done_all_rounded, color: Colors.white, size: 18),
              SizedBox(width: 10),
              Text('All notifications marked as read',
                  style: TextStyle(fontWeight: FontWeight.w600)),
            ],
          ),
          backgroundColor: AppColors.primary,
          behavior: SnackBarBehavior.floating,
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
          margin: const EdgeInsets.all(16),
        ),
      );
    }
  }

  List<NotificationModel> _filterByTab(List<NotificationModel> all, int tab) {
    switch (tab) {
      case 1: return all.where((n) => !n.isRead).toList();
      case 2: return all.where((n) => n.isRead).toList();
      default: return all;
    }
  }

  Map<String, List<NotificationModel>> _groupByDate(
      List<NotificationModel> list) {
    final now   = DateTime.now();
    final today = DateTime(now.year, now.month, now.day);
    final yest  = today.subtract(const Duration(days: 1));
    final map   = <String, List<NotificationModel>>{};

    for (final n in list) {
      final d = DateTime(n.createdAt.year, n.createdAt.month, n.createdAt.day);
      final String key;
      if (d == today) {
        key = 'Today';
      } else if (d == yest) key = 'Yesterday';
      else                key = _formatDate(n.createdAt);
      map.putIfAbsent(key, () => []).add(n);
    }
    return map;
  }

  String _formatDate(DateTime dt) {
    const months = ['Jan','Feb','Mar','Apr','May','Jun',
                    'Jul','Aug','Sep','Oct','Nov','Dec'];
    return '${dt.day} ${months[dt.month - 1]} ${dt.year}';
  }

  // ══════════════════════════════════════════════════════════════════════════
  // BUILD
  // ══════════════════════════════════════════════════════════════════════════
  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final tp     = context.watch<ThemeProvider>();
    final accent = tp.accentColor;

    return Scaffold(
      backgroundColor: isDark ? AppColors.darkBg : const Color(0xFFF0EFF8),
      body: Column(
        children: [
          // ── Custom header ──────────────────────────────────────────
          _NotifHeader(
            tabs: _tabs,
            isDark: isDark,
            accent: accent,
            onRefresh: _refresh,
            onMarkAll: _markAllRead,
          ),

          // ── Content ───────────────────────────────────────────────
          Expanded(
            child: Consumer<NotificationService>(
              builder: (_, ns, _) {
                if (ns.isLoading && ns.notifications.isEmpty) {
                  return Center(
                    child: CircularProgressIndicator(color: accent),
                  );
                }

                return TabBarView(
                  controller: _tabs,
                  children: List.generate(3, (tab) {
                    final filtered =
                        _filterByTab(ns.notifications, tab);
                    if (filtered.isEmpty) {
                      return _EmptyState(tab: tab, isDark: isDark,
                          accent: accent, onRefresh: _refresh);
                    }
                    return _buildList(filtered, ns, isDark, accent);
                  }),
                );
              },
            ),
          ),
        ],
      ),
    );
  }

  // ── Grouped list ──────────────────────────────────────────────────────────
  Widget _buildList(
    List<NotificationModel> list,
    NotificationService ns,
    bool isDark,
    Color accent,
  ) {
    final groups = _groupByDate(list);
    final keys   = groups.keys.toList();

    final items = <_ListItem>[];
    for (final key in keys) {
      items.add(_ListItem.header(key));
      for (final n in groups[key]!) {
        items.add(_ListItem.notif(n));
      }
    }

    return RefreshIndicator(
      onRefresh: _refresh,
      color: accent,
      child: ListView.builder(
        physics: const BouncingScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(14, 8, 14, 80),
        itemCount: items.length,
        itemBuilder: (_, i) {
          final item = items[i];
          if (item.isHeader) {
            return _DateHeader(
              label: item.header!,
              isDark: isDark,
            ).animate().fadeIn(delay: (i * 25).ms);
          }
          final notif = item.notif!;
          return Dismissible(
            key: Key('notif_${notif.id}'),
            direction: notif.isRead
                ? DismissDirection.none
                : DismissDirection.endToStart,
            background: Container(
              alignment: Alignment.centerRight,
              padding: const EdgeInsets.only(right: 20),
              margin: const EdgeInsets.only(bottom: 10),
              decoration: BoxDecoration(
                color: const Color(0xFF10B981).withValues(alpha: 0.12),
                borderRadius: BorderRadius.circular(18),
                border: Border.all(
                  color: const Color(0xFF10B981).withValues(alpha: 0.3),
                ),
              ),
              child: const Row(
                mainAxisAlignment: MainAxisAlignment.end,
                children: [
                  Icon(Icons.done_all_rounded, color: Color(0xFF10B981)),
                  SizedBox(width: 6),
                  Text('Mark read',
                      style: TextStyle(
                          color: Color(0xFF10B981),
                          fontWeight: FontWeight.w700,
                          fontSize: 13)),
                  SizedBox(width: 8),
                ],
              ),
            ),
            confirmDismiss: (_) async {
              await ns.markAsRead(notif);
              return false;
            },
            child: _NotifCard(
              notif: notif,
              isDark: isDark,
              onTap: () {
                ns.markAsRead(notif);
                _showDetail(notif, isDark);
              },
            ).animate().fadeIn(delay: (i * 25).ms).slideX(begin: 0.04),
          );
        },
      ),
    );
  }

  // ── Detail bottom sheet ────────────────────────────────────────────────────
  void _showDetail(NotificationModel notif, bool isDark) {
    final color = _notifColor(notif.notificationType);
    final icon  = _notifIcon(notif.notificationType);

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => DraggableScrollableSheet(
        initialChildSize: 0.55,
        maxChildSize: 0.88,
        minChildSize: 0.38,
        builder: (_, ctrl) => Container(
          decoration: BoxDecoration(
            color: isDark ? AppColors.darkSurface : Colors.white,
            borderRadius:
                const BorderRadius.vertical(top: Radius.circular(28)),
            boxShadow: [
              BoxShadow(
                color: Colors.black.withValues(alpha: 0.18),
                blurRadius: 24,
                offset: const Offset(0, -4),
              ),
            ],
          ),
          child: Column(
            children: [
              // Drag handle
              Container(
                width: 44,
                height: 5,
                margin: const EdgeInsets.only(top: 12, bottom: 4),
                decoration: BoxDecoration(
                  color: isDark ? Colors.white24 : Colors.grey[300],
                  borderRadius: BorderRadius.circular(3),
                ),
              ),
              Expanded(
                child: ListView(
                  controller: ctrl,
                  padding: const EdgeInsets.fromLTRB(20, 8, 20, 32),
                  children: [
                    // Header row
                    Row(
                      children: [
                        Container(
                          width: 54,
                          height: 54,
                          decoration: BoxDecoration(
                            color: color.withValues(alpha: 0.12),
                            borderRadius: BorderRadius.circular(16),
                            border: Border.all(
                                color: color.withValues(alpha: 0.25)),
                          ),
                          child: Icon(icon, color: color, size: 26),
                        ),
                        const SizedBox(width: 14),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Row(
                                children: [
                                  Container(
                                    padding: const EdgeInsets.symmetric(
                                        horizontal: 9, vertical: 3),
                                    decoration: BoxDecoration(
                                      color: color.withValues(alpha: 0.12),
                                      borderRadius: BorderRadius.circular(20),
                                    ),
                                    child: Text(
                                      notif.notificationType,
                                      style: TextStyle(
                                        color: color,
                                        fontSize: 11,
                                        fontWeight: FontWeight.w700,
                                      ),
                                    ),
                                  ),
                                  const Spacer(),
                                  if (notif.isRead)
                                    Container(
                                      padding: const EdgeInsets.symmetric(
                                          horizontal: 8, vertical: 3),
                                      decoration: BoxDecoration(
                                        color: const Color(0xFF10B981)
                                            .withValues(alpha: 0.1),
                                        borderRadius:
                                            BorderRadius.circular(20),
                                        border: Border.all(
                                          color: const Color(0xFF10B981)
                                              .withValues(alpha: 0.3),
                                        ),
                                      ),
                                      child: const Row(
                                        mainAxisSize: MainAxisSize.min,
                                        children: [
                                          Icon(
                                            Icons.check_circle_outline_rounded,
                                            size: 11,
                                            color: Color(0xFF10B981),
                                          ),
                                          SizedBox(width: 4),
                                          Text(
                                            'Read',
                                            style: TextStyle(
                                              color: Color(0xFF10B981),
                                              fontSize: 10,
                                              fontWeight: FontWeight.w700,
                                            ),
                                          ),
                                        ],
                                      ),
                                    ),
                                ],
                              ),
                              const SizedBox(height: 5),
                              Text(
                                _timeAgo(notif.createdAt),
                                style: TextStyle(
                                  color: isDark
                                      ? Colors.white38
                                      : Colors.grey[500],
                                  fontSize: 12,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),

                    const SizedBox(height: 20),

                    // Title
                    Text(
                      notif.title,
                      style: TextStyle(
                        fontSize: 20,
                        fontWeight: FontWeight.w900,
                        color: isDark ? Colors.white : AppColors.textPrimary,
                        height: 1.3,
                      ),
                    ),
                    const SizedBox(height: 14),

                    // Body bubble
                    Container(
                      padding: const EdgeInsets.all(16),
                      decoration: BoxDecoration(
                        color: isDark
                            ? Colors.white.withValues(alpha: 0.05)
                            : const Color(0xFFF8F7FF),
                        borderRadius: BorderRadius.circular(14),
                        border: Border.all(
                          color: isDark
                              ? Colors.white12
                              : const Color(0xFFE0DEFF),
                        ),
                      ),
                      child: Text(
                        notif.body,
                        style: TextStyle(
                          fontSize: 14,
                          height: 1.65,
                          color: isDark
                              ? Colors.white70
                              : AppColors.textSecondary,
                        ),
                      ),
                    ),
                    const SizedBox(height: 14),

                    // Meta row: request + time
                    Row(
                      children: [
                        if (notif.requestNumber != null) ...[
                          const Icon(Icons.receipt_long_rounded,
                              size: 14, color: AppColors.primary),
                          const SizedBox(width: 5),
                          Container(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 10, vertical: 4),
                            decoration: BoxDecoration(
                              color: AppColors.primary.withValues(alpha: 0.1),
                              borderRadius: BorderRadius.circular(20),
                            ),
                            child: Text(
                              notif.requestNumber!,
                              style: const TextStyle(
                                color: AppColors.primary,
                                fontWeight: FontWeight.w700,
                                fontSize: 12,
                              ),
                            ),
                          ),
                          const SizedBox(width: 10),
                        ],
                        const Icon(Icons.access_time_rounded,
                            size: 13, color: Colors.grey),
                        const SizedBox(width: 4),
                        Text(
                          _fullDate(notif.createdAt),
                          style: const TextStyle(
                              color: Colors.grey, fontSize: 12),
                        ),
                      ],
                    ),

                    // Action button
                    if (notif.notificationType == 'Action' &&
                        notif.transportRequestId != null) ...[
                      const SizedBox(height: 28),
                      SizedBox(
                        width: double.infinity,
                        height: 52,
                        child: ElevatedButton.icon(
                          onPressed: () {
                            Navigator.pop(context);
                            context.push('/driver-trips');
                          },
                          icon: const Icon(
                              Icons.local_shipping_rounded, size: 18),
                          label: const Text('View Transport Jobs'),
                          style: ElevatedButton.styleFrom(
                            backgroundColor: AppColors.primary,
                            foregroundColor: Colors.white,
                            shape: RoundedRectangleBorder(
                              borderRadius: BorderRadius.circular(14),
                            ),
                            textStyle: const TextStyle(
                              fontWeight: FontWeight.w700,
                              fontSize: 15,
                            ),
                          ),
                        ),
                      ),
                    ],
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  String _timeAgo(DateTime dt) {
    final diff = DateTime.now().difference(dt);
    if (diff.inSeconds < 60) return 'Just now';
    if (diff.inMinutes < 60) return '${diff.inMinutes}m ago';
    if (diff.inHours < 24)   return '${diff.inHours}h ago';
    if (diff.inDays == 1)    return 'Yesterday';
    return '${diff.inDays}d ago';
  }

  String _fullDate(DateTime dt) {
    const months = ['Jan','Feb','Mar','Apr','May','Jun',
                    'Jul','Aug','Sep','Oct','Nov','Dec'];
    final h = dt.hour.toString().padLeft(2, '0');
    final m = dt.minute.toString().padLeft(2, '0');
    return '${dt.day} ${months[dt.month - 1]} ${dt.year}  •  $h:$m';
  }

  Color _notifColor(String type) => switch (type) {
    'Action'  => Colors.orange,
    'Success' => const Color(0xFF10B981),
    'Warning' => Colors.redAccent,
    _         => AppColors.primary,
  };

  IconData _notifIcon(String type) => switch (type) {
    'Action'  => Icons.touch_app_rounded,
    'Success' => Icons.check_circle_rounded,
    'Warning' => Icons.warning_amber_rounded,
    _         => Icons.info_rounded,
  };
}

// ─────────────────────────────────────────────────────────────────────────────
// Gradient header + tab bar
// ─────────────────────────────────────────────────────────────────────────────
class _NotifHeader extends StatelessWidget {
  final TabController tabs;
  final bool isDark;
  final Color accent;
  final VoidCallback onRefresh;
  final VoidCallback onMarkAll;

  const _NotifHeader({
    required this.tabs,
    required this.isDark,
    required this.accent,
    required this.onRefresh,
    required this.onMarkAll,
  });

  @override
  Widget build(BuildContext context) {
    final lp = context.watch<LanguageProvider>();

    return Container(
      decoration: BoxDecoration(
        gradient: AppColors.accentGradient(accent),
        borderRadius: const BorderRadius.vertical(bottom: Radius.circular(28)),
        boxShadow: [
          BoxShadow(
            color: accent.withValues(alpha: 0.3),
            blurRadius: 20,
            offset: const Offset(0, 6),
          ),
        ],
      ),
      child: Column(
        children: [
          // Top bar
          SafeArea(
            bottom: false,
            child: Padding(
              padding: const EdgeInsets.fromLTRB(16, 12, 8, 0),
              child: Row(
                children: [
                  // Back
                  IconButton(
                    icon: Container(
                      padding: const EdgeInsets.all(7),
                      decoration: BoxDecoration(
                        color: Colors.white.withValues(alpha: 0.18),
                        borderRadius: BorderRadius.circular(10),
                        border: Border.all(
                            color: Colors.white.withValues(alpha: 0.3)),
                      ),
                      child: const Icon(Icons.arrow_back_rounded,
                          color: Colors.white, size: 18),
                    ),
                    onPressed: () {
                      if (context.canPop()) {
                        context.pop();
                      } else {
                        context.go('/home');
                      }
                    },
                  ),
                  // Title + badge
                  Expanded(
                    child: Consumer<NotificationService>(
                      builder: (_, ns, _) => Row(
                        children: [
                          Text(
                            lp.tr('notifications'),
                            style: const TextStyle(
                              color: Colors.white,
                              fontSize: 18,
                              fontWeight: FontWeight.w900,
                            ),
                          ),
                          if (ns.unreadCount > 0) ...[
                            const SizedBox(width: 8),
                            Container(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 8, vertical: 3),
                              decoration: BoxDecoration(
                                color: Colors.white.withValues(alpha: 0.25),
                                borderRadius: BorderRadius.circular(12),
                              ),
                              child: Text(
                                '${ns.unreadCount}',
                                style: const TextStyle(
                                  color: Colors.white,
                                  fontSize: 11,
                                  fontWeight: FontWeight.w900,
                                ),
                              ),
                            ),
                          ],
                        ],
                      ),
                    ),
                  ),
                  // Actions
                  LanguageButton(isDark: true),
                  Consumer<NotificationService>(
                    builder: (_, ns, _) => Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        if (ns.unreadCount > 0)
                          _GlassIconBtn(
                            icon: Icons.done_all_rounded,
                            onTap: onMarkAll,
                            tooltip: 'Mark all read',
                          ),
                        ns.isLoading
                            ? const Padding(
                                padding: EdgeInsets.all(14),
                                child: SizedBox(
                                  width: 18,
                                  height: 18,
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2,
                                    color: Colors.white70,
                                  ),
                                ),
                              )
                            : _GlassIconBtn(
                                icon: Icons.refresh_rounded,
                                onTap: onRefresh,
                                tooltip: 'Refresh',
                              ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),

          // Tab bar
          Padding(
            padding: const EdgeInsets.only(top: 4, bottom: 4),
            child: TabBar(
              controller: tabs,
              indicatorColor: Colors.white,
              indicatorWeight: 3,
              labelColor: Colors.white,
              unselectedLabelColor: Colors.white60,
              labelStyle: const TextStyle(
                fontSize: 13,
                fontWeight: FontWeight.w700,
              ),
              unselectedLabelStyle: const TextStyle(
                fontSize: 13,
                fontWeight: FontWeight.w500,
              ),
              indicator: BoxDecoration(
                borderRadius: BorderRadius.circular(20),
                color: Colors.white.withValues(alpha: 0.18),
              ),
              indicatorSize: TabBarIndicatorSize.tab,
              tabs: [
                Tab(text: lp.tr('all')),
                Tab(text: lp.tr('unread')),
                Tab(text: lp.tr('read')),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Glass icon button for header actions
// ─────────────────────────────────────────────────────────────────────────────
class _GlassIconBtn extends StatelessWidget {
  final IconData icon;
  final VoidCallback onTap;
  final String tooltip;
  const _GlassIconBtn({required this.icon, required this.onTap, required this.tooltip});

  @override
  Widget build(BuildContext context) => Tooltip(
    message: tooltip,
    child: IconButton(
      icon: Container(
        padding: const EdgeInsets.all(7),
        decoration: BoxDecoration(
          color: Colors.white.withValues(alpha: 0.18),
          borderRadius: BorderRadius.circular(10),
          border: Border.all(color: Colors.white.withValues(alpha: 0.3)),
        ),
        child: Icon(icon, color: Colors.white, size: 18),
      ),
      onPressed: onTap,
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Date group header
// ─────────────────────────────────────────────────────────────────────────────
class _DateHeader extends StatelessWidget {
  final String label;
  final bool isDark;
  const _DateHeader({required this.label, required this.isDark});

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(4, 18, 4, 10),
    child: Row(
      children: [
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
          decoration: BoxDecoration(
            color: isDark ? Colors.white12 : Colors.grey.shade200,
            borderRadius: BorderRadius.circular(20),
          ),
          child: Text(
            label,
            style: TextStyle(
              fontWeight: FontWeight.w700,
              fontSize: 11,
              color: isDark ? Colors.white60 : Colors.grey[600],
              letterSpacing: 0.3,
            ),
          ),
        ),
        const SizedBox(width: 8),
        Expanded(
          child: Divider(
            color: isDark ? Colors.white12 : Colors.grey[300],
          ),
        ),
      ],
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Empty state
// ─────────────────────────────────────────────────────────────────────────────
class _EmptyState extends StatelessWidget {
  final int tab;
  final bool isDark;
  final Color accent;
  final VoidCallback onRefresh;

  const _EmptyState({
    required this.tab,
    required this.isDark,
    required this.accent,
    required this.onRefresh,
  });

  @override
  Widget build(BuildContext context) {
    final msgs = [
      'No notifications yet',
      'No unread notifications',
      'No read notifications',
    ];
    final subs = [
      'You\'re all caught up!',
      'All caught up — nothing new',
      'No read notifications yet',
    ];
    final icons = [
      Icons.notifications_none_rounded,
      Icons.mark_email_read_rounded,
      Icons.drafts_rounded,
    ];

    return Center(
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          Container(
            width: 90,
            height: 90,
            decoration: BoxDecoration(
              color: accent.withValues(alpha: 0.1),
              shape: BoxShape.circle,
            ),
            child: Icon(icons[tab], size: 46,
                color: accent.withValues(alpha: 0.5)),
          ),
          const SizedBox(height: 20),
          Text(
            msgs[tab],
            style: TextStyle(
              fontSize: 18,
              fontWeight: FontWeight.w800,
              color: isDark ? Colors.white : AppColors.textPrimary,
            ),
          ),
          const SizedBox(height: 6),
          Text(
            subs[tab],
            style: TextStyle(
              color: isDark ? Colors.white38 : Colors.grey[500],
              fontSize: 14,
            ),
          ),
          const SizedBox(height: 24),
          OutlinedButton.icon(
            onPressed: onRefresh,
            icon: const Icon(Icons.refresh_rounded, size: 16),
            label: const Text('Refresh'),
            style: OutlinedButton.styleFrom(
              foregroundColor: accent,
              side: BorderSide(color: accent.withValues(alpha: 0.5)),
              shape: RoundedRectangleBorder(
                borderRadius: BorderRadius.circular(20),
              ),
              padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 10),
            ),
          ),
        ],
      ),
    ).animate().fadeIn(duration: 380.ms);
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Notification card
// ─────────────────────────────────────────────────────────────────────────────
class _NotifCard extends StatelessWidget {
  final NotificationModel notif;
  final bool isDark;
  final VoidCallback onTap;
  const _NotifCard({
    required this.notif,
    required this.isDark,
    required this.onTap,
  });

  Color get _color => switch (notif.notificationType) {
    'Action'  => Colors.orange,
    'Success' => const Color(0xFF10B981),
    'Warning' => Colors.redAccent,
    _         => AppColors.primary,
  };

  IconData get _icon => switch (notif.notificationType) {
    'Action'  => Icons.touch_app_rounded,
    'Success' => Icons.check_circle_rounded,
    'Warning' => Icons.warning_amber_rounded,
    _         => Icons.info_rounded,
  };

  String _timeAgo(DateTime dt) {
    final diff = DateTime.now().difference(dt);
    if (diff.inSeconds < 60) return 'Just now';
    if (diff.inMinutes < 60) return '${diff.inMinutes}m ago';
    if (diff.inHours < 24)   return '${diff.inHours}h ago';
    if (diff.inDays == 1)    return 'Yesterday';
    return '${diff.inDays}d ago';
  }

  @override
  Widget build(BuildContext context) {
    final unread = !notif.isRead;

    return Container(
      margin: const EdgeInsets.only(bottom: 10),
      decoration: BoxDecoration(
        color: unread
            ? (isDark
                ? _color.withValues(alpha: 0.08)
                : _color.withValues(alpha: 0.04))
            : (isDark ? AppColors.darkCard : Colors.white),
        borderRadius: BorderRadius.circular(18),
        border: Border.all(
          color: unread
              ? _color.withValues(alpha: 0.3)
              : (isDark ? Colors.white10 : Colors.grey.shade200),
          width: unread ? 1.5 : 1,
        ),
        boxShadow: unread
            ? [
                BoxShadow(
                  color: _color.withValues(alpha: 0.1),
                  blurRadius: 10,
                  offset: const Offset(0, 4),
                ),
              ]
            : [
                BoxShadow(
                  color: Colors.black.withValues(alpha: 0.04),
                  blurRadius: 6,
                  offset: const Offset(0, 2),
                ),
              ],
      ),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(18),
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              // Icon with unread dot
              Stack(
                children: [
                  Container(
                    width: 48,
                    height: 48,
                    decoration: BoxDecoration(
                      color: _color.withValues(alpha: isDark ? 0.18 : 0.1),
                      borderRadius: BorderRadius.circular(14),
                    ),
                    child: Icon(_icon, color: _color, size: 22),
                  ),
                  if (unread)
                    Positioned(
                      top: 0,
                      right: 0,
                      child: Container(
                        width: 12,
                        height: 12,
                        decoration: BoxDecoration(
                          color: _color,
                          shape: BoxShape.circle,
                          border: Border.all(
                            color: isDark
                                ? AppColors.darkCard
                                : Colors.white,
                            width: 2,
                          ),
                        ),
                      ),
                    ),
                ],
              ),
              const SizedBox(width: 12),

              // Text content
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    // Title + timestamp
                    Row(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Expanded(
                          child: Text(
                            notif.title,
                            style: TextStyle(
                              fontWeight: unread
                                  ? FontWeight.w800
                                  : FontWeight.w600,
                              fontSize: 14,
                              color: isDark
                                  ? Colors.white
                                  : AppColors.textPrimary,
                              height: 1.3,
                            ),
                            maxLines: 2,
                            overflow: TextOverflow.ellipsis,
                          ),
                        ),
                        const SizedBox(width: 8),
                        Text(
                          _timeAgo(notif.createdAt),
                          style: TextStyle(
                            fontSize: 10,
                            color: isDark ? Colors.white38 : Colors.grey[400],
                          ),
                        ),
                      ],
                    ),
                    const SizedBox(height: 5),

                    // Body
                    Text(
                      notif.body,
                      style: TextStyle(
                        fontSize: 12.5,
                        height: 1.45,
                        color: isDark
                            ? Colors.white54
                            : AppColors.textSecondary,
                      ),
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                    const SizedBox(height: 8),

                    // Footer: type badge + request chip + action hint
                    Row(
                      children: [
                        Container(
                          padding: const EdgeInsets.symmetric(
                              horizontal: 8, vertical: 3),
                          decoration: BoxDecoration(
                            color: _color.withValues(alpha: isDark ? 0.2 : 0.1),
                            borderRadius: BorderRadius.circular(10),
                          ),
                          child: Text(
                            notif.notificationType,
                            style: TextStyle(
                              color: _color,
                              fontSize: 10,
                              fontWeight: FontWeight.w700,
                            ),
                          ),
                        ),
                        if (notif.requestNumber != null) ...[
                          const SizedBox(width: 6),
                          Row(
                            children: [
                              Icon(Icons.receipt_rounded, size: 10,
                                  color: isDark
                                      ? Colors.white38
                                      : Colors.grey[400]),
                              const SizedBox(width: 3),
                              Text(
                                notif.requestNumber!,
                                style: TextStyle(
                                  fontSize: 10,
                                  color: _color,
                                  fontWeight: FontWeight.w700,
                                ),
                              ),
                            ],
                          ),
                        ],
                        const Spacer(),
                        if (notif.notificationType == 'Action' && unread)
                          Container(
                            padding: const EdgeInsets.symmetric(
                                horizontal: 8, vertical: 3),
                            decoration: BoxDecoration(
                              color: Colors.orange.withValues(alpha: 0.12),
                              borderRadius: BorderRadius.circular(10),
                              border: Border.all(
                                color: Colors.orange.withValues(alpha: 0.3),
                              ),
                            ),
                            child: const Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Icon(Icons.touch_app_rounded,
                                    size: 10, color: Colors.orange),
                                SizedBox(width: 3),
                                Text(
                                  'Tap to act',
                                  style: TextStyle(
                                    color: Colors.orange,
                                    fontSize: 9,
                                    fontWeight: FontWeight.w700,
                                  ),
                                ),
                              ],
                            ),
                          ),
                      ],
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Helper: list item type
// ─────────────────────────────────────────────────────────────────────────────
class _ListItem {
  final bool isHeader;
  final String? header;
  final NotificationModel? notif;

  const _ListItem._({required this.isHeader, this.header, this.notif});
  factory _ListItem.header(String h) =>
      _ListItem._(isHeader: true, header: h);
  factory _ListItem.notif(NotificationModel n) =>
      _ListItem._(isHeader: false, notif: n);
}
