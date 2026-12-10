import 'dart:async';
import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_animate/flutter_animate.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import '../models/notification_model.dart';
import '../services/notification_service.dart';
import '../services/auth_service.dart';
import '../theme/theme_provider.dart';

/// Global overlay widget that listens to real-time notification events
/// and displays a floating heads-up banner at the top of any screen.
class RealtimeNotificationOverlay extends StatefulWidget {
  final Widget child;
  const RealtimeNotificationOverlay({super.key, required this.child});

  @override
  State<RealtimeNotificationOverlay> createState() => _RealtimeNotificationOverlayState();
}

class _RealtimeNotificationOverlayState extends State<RealtimeNotificationOverlay>
    with SingleTickerProviderStateMixin {
  StreamSubscription<NotificationModel>? _sub;
  NotificationModel? _activeNotification;
  Timer? _dismissTimer;
  late AnimationController _animCtrl;
  int? _lastSyncedUserId;

  @override
  void initState() {
    super.initState();
    _animCtrl = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 400),
    );

    WidgetsBinding.instance.addPostFrameCallback((_) {
      final ns = Provider.of<NotificationService>(context, listen: false);
      _sub = ns.newNotificationStream.listen(_showNotification);
    });
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    try {
      final auth = Provider.of<AuthService>(context, listen: true);
      final notifService = Provider.of<NotificationService>(context, listen: false);
      final user = auth.currentUser;
      if (user != null && user.id != _lastSyncedUserId) {
        _lastSyncedUserId = user.id;
        notifService.startPolling(user.id);
      } else if (user == null && _lastSyncedUserId != null) {
        _lastSyncedUserId = null;
        notifService.stopPolling();
      }
    } catch (_) {}
  }

  void _showNotification(NotificationModel notif) {
    if (!mounted) return;

    _dismissTimer?.cancel();
    setState(() {
      _activeNotification = notif;
    });

    _animCtrl.forward(from: 0.0);

    // Auto dismiss after 9 seconds for job assignments, 6 seconds for others
    final duration = notif.isJobAssignment ? const Duration(seconds: 9) : const Duration(seconds: 6);
    _dismissTimer = Timer(duration, _hideNotification);
  }

  void _hideNotification() {
    if (!mounted) return;
    _animCtrl.reverse().then((_) {
      if (mounted) {
        setState(() {
          _activeNotification = null;
        });
      }
    });
  }

  @override
  void dispose() {
    _sub?.cancel();
    _dismissTimer?.cancel();
    _animCtrl.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final tp = context.watch<ThemeProvider>();
    final isDark = Theme.of(context).brightness == Brightness.dark;

    return Stack(
      children: [
        widget.child,
        if (_activeNotification != null)
          Positioned(
            top: MediaQuery.of(context).padding.top + 8,
            left: 12,
            right: 12,
            child: Material(
              color: Colors.transparent,
              child: SlideTransition(
                position: Tween<Offset>(
                  begin: const Offset(0, -1.2),
                  end: Offset.zero,
                ).animate(
                  CurvedAnimation(parent: _animCtrl, curve: Curves.easeOutBack),
                ),
                child: FadeTransition(
                  opacity: _animCtrl,
                  child: Dismissible(
                    key: Key('notif_${_activeNotification!.id}_${DateTime.now().millisecondsSinceEpoch}'),
                    direction: DismissDirection.up,
                    onDismissed: (_) => _hideNotification(),
                    child: _BannerCard(
                      notif: _activeNotification!,
                      isDark: isDark,
                      accent: tp.accentColor,
                      onDismiss: _hideNotification,
                      onAction: () {
                        final notif = _activeNotification;
                        _hideNotification();
                        if (notif != null) {
                          // Mark as read
                          Provider.of<NotificationService>(context, listen: false).markAsRead(notif);

                          // If it's a transport trip with an ID, navigate to trip details or driver console
                          if (notif.transportRequestId != null && notif.transportRequestId! > 0) {
                            try {
                              context.push(
                                '/trip-details/${notif.transportRequestId}',
                                extra: {'requestNumber': notif.requestNumber ?? ''},
                              );
                            } catch (_) {
                              context.push('/driver-trips');
                            }
                          } else {
                            context.push('/driver-trips');
                          }
                        }
                      },
                    ),
                  ),
                ),
              ),
            ),
          ),
      ],
    );
  }
}

class _BannerCard extends StatelessWidget {
  final NotificationModel notif;
  final bool isDark;
  final Color accent;
  final VoidCallback onDismiss;
  final VoidCallback onAction;

  const _BannerCard({
    required this.notif,
    required this.isDark,
    required this.accent,
    required this.onDismiss,
    required this.onAction,
  });

  @override
  Widget build(BuildContext context) {
    final isJob = notif.isJobAssignment;
    final isSuccess = notif.notificationType.toLowerCase() == 'success';
    final isWarning = notif.notificationType.toLowerCase() == 'warning';

    final Color bannerColor = isJob
        ? const Color(0xFF0F172A)
        : isDark
            ? const Color(0xFF1E293B)
            : Colors.white;

    final Color primaryColor = isJob
        ? const Color(0xFF10B981) // Emerald glow for new job
        : isSuccess
            ? const Color(0xFF22C55E)
            : isWarning
                ? const Color(0xFFF59E0B)
                : accent;

    return Container(
      decoration: BoxDecoration(
        color: bannerColor.withValues(alpha: isDark ? 0.95 : 0.98),
        borderRadius: BorderRadius.circular(20),
        border: Border.all(
          color: primaryColor.withValues(alpha: 0.5),
          width: 1.5,
        ),
        boxShadow: [
          BoxShadow(
            color: primaryColor.withValues(alpha: 0.35),
            blurRadius: 24,
            spreadRadius: 2,
            offset: const Offset(0, 8),
          ),
          BoxShadow(
            color: Colors.black.withValues(alpha: 0.25),
            blurRadius: 12,
            offset: const Offset(0, 4),
          ),
        ],
      ),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(20),
        child: BackdropFilter(
          filter: ImageFilter.blur(sigmaX: 12, sigmaY: 12),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 14, 12, 14),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    // Glowing Icon with pulse
                    Container(
                      width: 46,
                      height: 46,
                      decoration: BoxDecoration(
                        gradient: LinearGradient(
                          colors: [
                            primaryColor.withValues(alpha: 0.85),
                            primaryColor,
                          ],
                          begin: Alignment.topLeft,
                          end: Alignment.bottomRight,
                        ),
                        shape: BoxShape.circle,
                        boxShadow: [
                          BoxShadow(
                            color: primaryColor.withValues(alpha: 0.5),
                            blurRadius: 12,
                            spreadRadius: 2,
                          ),
                        ],
                      ),
                      child: Icon(
                        isJob
                            ? Icons.local_shipping_rounded
                            : isSuccess
                                ? Icons.check_circle_rounded
                                : isWarning
                                    ? Icons.warning_amber_rounded
                                    : Icons.notifications_active_rounded,
                        color: Colors.white,
                        size: 24,
                      ),
                    ).animate(onPlay: (c) => c.repeat(reverse: true))
                     .scale(begin: const Offset(0.92, 0.92), end: const Offset(1.06, 1.06), duration: 800.ms),

                    const SizedBox(width: 14),

                    // Message & info
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          // Badge + Close Row
                          Row(
                            children: [
                              Container(
                                padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2.5),
                                decoration: BoxDecoration(
                                  color: primaryColor.withValues(alpha: 0.2),
                                  borderRadius: BorderRadius.circular(8),
                                  border: Border.all(color: primaryColor.withValues(alpha: 0.4)),
                                ),
                                child: Text(
                                  isJob ? '⚡ NEW TRIP ASSIGNED' : notif.notificationType.toUpperCase(),
                                  style: TextStyle(
                                    color: primaryColor,
                                    fontSize: 10.5,
                                    fontWeight: FontWeight.w800,
                                    letterSpacing: 0.6,
                                  ),
                                ),
                              ),
                              if (notif.requestNumber != null && notif.requestNumber!.isNotEmpty) ...[
                                const SizedBox(width: 6),
                                Flexible(
                                  child: Text(
                                    notif.requestNumber!,
                                    style: TextStyle(
                                      color: (isDark || isJob) ? Colors.white70 : Colors.black54,
                                      fontSize: 11,
                                      fontWeight: FontWeight.w600,
                                    ),
                                    overflow: TextOverflow.ellipsis,
                                  ),
                                ),
                              ],
                              const Spacer(),
                              InkWell(
                                onTap: onDismiss,
                                borderRadius: BorderRadius.circular(12),
                                child: Padding(
                                  padding: const EdgeInsets.all(4),
                                  child: Icon(
                                    Icons.close_rounded,
                                    size: 18,
                                    color: (isDark || isJob) ? Colors.white54 : Colors.black38,
                                  ),
                                ),
                              ),
                            ],
                          ),

                          const SizedBox(height: 6),

                          // Title
                          Text(
                            notif.title,
                            style: TextStyle(
                              color: (isDark || isJob) ? Colors.white : const Color(0xFF0F172A),
                              fontSize: 14.5,
                              fontWeight: FontWeight.w800,
                              height: 1.2,
                            ),
                          ),

                          const SizedBox(height: 3),

                          // Body
                          Text(
                            notif.body,
                            style: TextStyle(
                              color: (isDark || isJob) ? Colors.white.withValues(alpha: 0.85) : Colors.black87,
                              fontSize: 12.5,
                              height: 1.35,
                            ),
                            maxLines: 2,
                            overflow: TextOverflow.ellipsis,
                          ),

                          const SizedBox(height: 10),

                          // Actions Row
                          Row(
                            children: [
                              ElevatedButton.icon(
                                onPressed: onAction,
                                icon: Icon(
                                  isJob ? Icons.touch_app_rounded : Icons.arrow_forward_rounded,
                                  size: 15,
                                  color: Colors.white,
                                ),
                                label: Text(
                                  isJob ? 'Review & Accept' : 'View Details',
                                  style: const TextStyle(
                                    fontWeight: FontWeight.w700,
                                    fontSize: 12.5,
                                    color: Colors.white,
                                  ),
                                ),
                                style: ElevatedButton.styleFrom(
                                  backgroundColor: primaryColor,
                                  foregroundColor: Colors.white,
                                  padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 7),
                                  shape: RoundedRectangleBorder(
                                    borderRadius: BorderRadius.circular(10),
                                  ),
                                  elevation: 2,
                                ),
                              ),
                              const SizedBox(width: 8),
                              TextButton(
                                onPressed: onDismiss,
                                style: TextButton.styleFrom(
                                  padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
                                  foregroundColor: (isDark || isJob) ? Colors.white60 : Colors.black54,
                                ),
                                child: const Text(
                                  'Dismiss',
                                  style: TextStyle(fontSize: 12, fontWeight: FontWeight.w600),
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

              // Animated timer bar at the bottom
              Container(
                height: 3,
                width: double.infinity,
                decoration: BoxDecoration(
                  gradient: LinearGradient(
                    colors: [
                      primaryColor.withValues(alpha: 0.3),
                      primaryColor,
                    ],
                  ),
                ),
              ).animate()
               .scaleX(begin: 1.0, end: 0.0, alignment: Alignment.centerLeft, duration: isJob ? 9000.ms : 6000.ms),
            ],
          ),
        ),
      ),
    );
  }
}
