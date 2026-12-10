import 'dart:async';
import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter/scheduler.dart';
import 'package:provider/provider.dart';
import 'package:fl_chart/fl_chart.dart';
import 'package:flutter_animate/flutter_animate.dart';
import 'package:go_router/go_router.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../services/notification_service.dart';
import '../theme/app_colors.dart';
import '../theme/theme_provider.dart';
import '../models/submission_model.dart';
import '../widgets/language_button.dart';
import '../providers/language_provider.dart';
import 'profile_screen.dart';
import 'report_screen.dart';
import 'history_screen.dart';

// ─────────────────────────────────────────────────────────────────────────────
// HomeScreen shell
// ─────────────────────────────────────────────────────────────────────────────
class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});
  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  int _currentIndex = 0;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final user = Provider.of<AuthService>(context, listen: false).currentUser;
      if (user != null) {
        Provider.of<NotificationService>(
          context,
          listen: false,
        ).startPolling(user.id);
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    final user = Provider.of<AuthService>(context).currentUser;
    final lp = context.watch<LanguageProvider>();
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final tp = context.watch<ThemeProvider>();

    if (user == null) {
      return const Scaffold(body: Center(child: CircularProgressIndicator()));
    }

    final screens = [
      _Dashboard(isDark: isDark, tp: tp),
      ReportScreen(),
      HistoryScreen(),
      ProfileScreen(),
    ];

    return Scaffold(
      backgroundColor: isDark ? AppColors.darkBg : const Color(0xFFF0EFF8),
      body: screens[_currentIndex],
      bottomNavigationBar: _BottomNav(
        currentIndex: _currentIndex,
        onTap: (i) => SchedulerBinding.instance.addPostFrameCallback(
          (_) => setState(() => _currentIndex = i),
        ),
        isDark: isDark,
        tp: tp,
        lp: lp,
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Dashboard tab
// ─────────────────────────────────────────────────────────────────────────────
class _Dashboard extends StatefulWidget {
  final bool isDark;
  final ThemeProvider tp;
  const _Dashboard({required this.isDark, required this.tp});

  @override
  State<_Dashboard> createState() => _DashboardState();
}

class _DashboardState extends State<_Dashboard> {
  int _reloadKey = 0;

  Future<void> _onRefresh() async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user != null) {
      unawaited(
        Provider.of<NotificationService>(
          context,
          listen: false,
        ).fetchNotifications(user.id),
      );
    }
    if (mounted) {
      setState(() {
        _reloadKey++;
      });
    }
  }

  static const _activeDriverStatuses = {
    'DriverAssigned',
    'DriverAccepted',
    'PickedUp',
    'MahberatApprovedPickup',
  };

  @override
  Widget build(BuildContext context) {
    final lp = context.watch<LanguageProvider>();
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return const SizedBox.expand();

    return FutureBuilder<({List<SubmissionModel> history, int activeTrips})>(
      key: ValueKey(_reloadKey),
      future: () async {
        final api = ApiService();
        // getHistory already UNION-ALLs staff_receipts + outsource_receipts +
        // private_company_receipts + transport_requests on the server side.
        if (user.isDriver) {
          final results = await Future.wait([
            api.getHistory(user.id, isDriver: true),
            api.getDriverTransportRequests(user.id),
          ]);
          final hist = results[0] as List<SubmissionModel>;
          final trips = results[1] as List<Map<String, dynamic>>;
          final activeCount = trips
              .where(
                (t) => _activeDriverStatuses.contains(
                  (t['status'] ?? '').toString(),
                ),
              )
              .length;
          return (history: hist, activeTrips: activeCount);
        }
        final hist = await api.getHistory(user.id, isDriver: false);
        return (history: hist, activeTrips: 0);
      }(),
      builder: (context, snap) {
        final history = snap.data?.history ?? [];
        final activeTrips = snap.data?.activeTrips ?? 0;
        final now = DateTime.now();
        final todayStart = DateTime(now.year, now.month, now.day);
        final yesterdayStart = todayStart.subtract(const Duration(days: 1));
        final thisWeekStart = todayStart.subtract(
          Duration(days: now.weekday - 1),
        );
        final lastWeekStart = thisWeekStart.subtract(const Duration(days: 7));

        double todayKg = 0, yesterdayKg = 0;
        double weekKg = 0, lastWeekKg = 0;
        double monthKg = 0, lastMonthKg = 0;
        double totalKg = 0;
        double todayEtb = 0, weekEtb = 0, totalEtb = 0;
        int totalSubmissions = 0;
        final spots = List.generate(7, (i) => FlSpot(i.toDouble(), 0));

        DateTime? parseItemDate(String raw) {
          if (raw.isEmpty) return null;
          final d = DateTime.tryParse(raw);
          if (d != null) return d.toLocal();
          final parts = raw.split(RegExp(r'[-/ ]'));
          if (parts.length >= 3) {
            if (parts[0].length == 4) {
              final y = int.tryParse(parts[0]);
              final m = int.tryParse(parts[1]);
              final day = int.tryParse(parts[2]);
              if (y != null && m != null && day != null)
                return DateTime(y, m, day);
            } else if (parts[2].length == 4) {
              final day = int.tryParse(parts[0]);
              final m = int.tryParse(parts[1]);
              final y = int.tryParse(parts[2]);
              if (y != null && m != null && day != null)
                return DateTime(y, m, day);
            }
          }
          return null;
        }

        // Sum KG from all receipt types (history already includes transport_requests)
        for (final item in history) {
          final kg = item.kilogram;
          if (kg <= 0) continue;
          totalKg += kg;
          totalEtb += item.total;
          totalSubmissions++;

          final d = parseItemDate(item.date);
          if (d != null) {
            final itemDay = DateTime(d.year, d.month, d.day);

            // Today
            if (itemDay.isAtSameMomentAs(todayStart)) {
              todayKg += kg;
              todayEtb += item.total;
            }
            // Yesterday
            if (itemDay.isAtSameMomentAs(yesterdayStart)) {
              yesterdayKg += kg;
            }
            // This week
            if (!itemDay.isBefore(thisWeekStart) &&
                !itemDay.isAfter(todayStart)) {
              weekKg += kg;
              weekEtb += item.total;
            }
            // Last week
            if (!itemDay.isBefore(lastWeekStart) &&
                itemDay.isBefore(thisWeekStart)) {
              lastWeekKg += kg;
            }
            // This month
            if (d.year == now.year && d.month == now.month) {
              monthKg += kg;
            }
            // Last month
            final isLastMonth = (now.month == 1)
                ? (d.year == now.year - 1 && d.month == 12)
                : (d.year == now.year && d.month == now.month - 1);
            if (isLastMonth) {
              lastMonthKg += kg;
            }

            // 7-day spots for chart
            final diffDays = todayStart.difference(itemDay).inDays;
            if (diffDays >= 0 && diffDays < 7) {
              final si = 6 - diffDays;
              spots[si] = FlSpot(si.toDouble(), spots[si].y + kg);
            }
          }
        }

        final isDark = widget.isDark;
        final tp = widget.tp;
        final accent = tp.accentColor;
        final r = tp.cardRadius;
        final isLoading = snap.connectionState == ConnectionState.waiting;

        return RefreshIndicator(
          onRefresh: _onRefresh,
          child: CustomScrollView(
            physics: const AlwaysScrollableScrollPhysics(
              parent: BouncingScrollPhysics(),
            ),
            slivers: [
              // ── Rich gradient header ─────────────────────────────────────
              SliverToBoxAdapter(
                child: _GradientHeader(
                  user: user,
                  lp: lp,
                  isDark: isDark,
                  tp: tp,
                  todayKg: todayKg,
                  yesterdayKg: yesterdayKg,
                  weekKg: weekKg,
                  lastWeekKg: lastWeekKg,
                  monthKg: monthKg,
                  lastMonthKg: lastMonthKg,
                  totalKg: totalKg,
                  todayEtb: todayEtb,
                  weekEtb: weekEtb,
                  totalEtb: totalEtb,
                  totalSubmissions: totalSubmissions,
                  accent: accent,
                  r: r,
                  onReturnRefresh: _onRefresh,
                ),
              ),

              // ── Driver console banner ────────────────────────────────────
              if (user.isDriver)
                SliverToBoxAdapter(
                  child: Padding(
                    padding: const EdgeInsets.fromLTRB(16, 16, 16, 0),
                    child: _DriverBanner(
                      lp: lp,
                      user: user,
                      isDark: isDark,
                      tp: tp,
                      activeTripsCount: activeTrips,
                      onReturnRefresh: _onRefresh,
                    ),
                  ),
                ),

              // ── Quick Actions ────────────────────────────────────────────
              SliverToBoxAdapter(
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(16, 22, 16, 0),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      _SectionHeader(
                        title: lp.tr('quick_actions'),
                        isDark: isDark,
                      ),
                      const SizedBox(height: 14),
                      _QuickActions(
                        user: user,
                        isDark: isDark,
                        tp: tp,
                        activeTripsCount: activeTrips,
                        onReturnRefresh: _onRefresh,
                      ),
                    ],
                  ),
                ),
              ),

              // ── Summary row (submissions count + ETB totals) ─────────────
              SliverToBoxAdapter(
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(16, 20, 16, 0),
                  child: _SummaryRow(
                    totalSubmissions: totalSubmissions,
                    totalKg: totalKg,
                    isDark: isDark,
                    accent: accent,
                    r: r,
                    isLoading: isLoading,
                  ),
                ),
              ),

              // ── 7-day chart ──────────────────────────────────────────────
              SliverToBoxAdapter(
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(16, 20, 16, 0),
                  child: _ChartCard(
                    spots: spots,
                    isDark: isDark,
                    accent: accent,
                    r: r,
                    weekKg: weekKg,
                    isLoading: isLoading,
                  ),
                ),
              ),

              // ── Recent submissions ───────────────────────────────────────
              if (history.isNotEmpty) ...[
                SliverToBoxAdapter(
                  child: Padding(
                    padding: const EdgeInsets.fromLTRB(16, 24, 16, 8),
                    child: Row(
                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: [
                        _SectionHeader(
                          title: lp.tr('recent_submissions'),
                          isDark: isDark,
                        ),
                        TextButton.icon(
                          onPressed: () {},
                          icon: Icon(
                            Icons.arrow_forward_rounded,
                            size: 14,
                            color: accent,
                          ),
                          label: Text(
                            lp.tr('see_all'),
                            style: TextStyle(
                              color: accent,
                              fontWeight: FontWeight.w700,
                              fontSize: 12,
                            ),
                          ),
                          style: TextButton.styleFrom(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 10,
                              vertical: 6,
                            ),
                            backgroundColor: accent.withValues(alpha: 0.08),
                            shape: RoundedRectangleBorder(
                              borderRadius: BorderRadius.circular(20),
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
                SliverList(
                  delegate: SliverChildBuilderDelegate(
                    (ctx, i) => Padding(
                      padding: const EdgeInsets.symmetric(horizontal: 16),
                      child:
                          _RecentTile(item: history[i], isDark: isDark, tp: tp)
                              .animate()
                              .fadeIn(delay: (i * 60).ms)
                              .slideX(begin: 0.08),
                    ),
                    childCount: history.length.clamp(0, 5),
                  ),
                ),
              ] else if (!isLoading) ...[
                SliverToBoxAdapter(
                  child: _EmptyState(isDark: isDark, accent: accent, lp: lp),
                ),
              ],

              const SliverToBoxAdapter(child: SizedBox(height: 110)),
            ],
          ),
        );
      },
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Gradient header — top bar + performance overview stat cards
// ─────────────────────────────────────────────────────────────────────────────
class _GradientHeader extends StatelessWidget {
  final dynamic user;
  final LanguageProvider lp;
  final bool isDark;
  final ThemeProvider tp;
  final double todayKg, yesterdayKg;
  final double weekKg, lastWeekKg;
  final double monthKg, lastMonthKg;
  final double totalKg;
  final double todayEtb, weekEtb, totalEtb;
  final int totalSubmissions;
  final Color accent;
  final double r;
  final VoidCallback? onReturnRefresh;

  const _GradientHeader({
    required this.user,
    required this.lp,
    required this.isDark,
    required this.tp,
    required this.todayKg,
    required this.yesterdayKg,
    required this.weekKg,
    required this.lastWeekKg,
    required this.monthKg,
    required this.lastMonthKg,
    required this.totalKg,
    required this.todayEtb,
    required this.weekEtb,
    required this.totalEtb,
    required this.totalSubmissions,
    required this.accent,
    required this.r,
    this.onReturnRefresh,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      decoration: BoxDecoration(
        gradient: AppColors.accentGradient(accent),
        borderRadius: BorderRadius.vertical(bottom: Radius.circular(r + 12)),
        boxShadow: [
          BoxShadow(
            color: accent.withValues(alpha: 0.35),
            blurRadius: 24,
            offset: const Offset(0, 8),
          ),
        ],
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          // ── Top app bar ──────────────────────────────────────────────
          SafeArea(
            bottom: false,
            child: Padding(
              padding: const EdgeInsets.fromLTRB(20, 12, 8, 0),
              child: Row(
                children: [
                  // Avatar
                  Container(
                    width: 44,
                    height: 44,
                    decoration: BoxDecoration(
                      color: Colors.white.withValues(alpha: 0.22),
                      borderRadius: BorderRadius.circular(13),
                      border: Border.all(
                        color: Colors.white.withValues(alpha: 0.35),
                        width: 1.5,
                      ),
                    ),
                    child: Center(
                      child: Text(
                        (user.name as String).isNotEmpty
                            ? (user.name as String)[0].toUpperCase()
                            : 'U',
                        style: const TextStyle(
                          color: Colors.white,
                          fontWeight: FontWeight.w900,
                          fontSize: 20,
                        ),
                      ),
                    ),
                  ),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          lp.tr('welcome_back'),
                          style: TextStyle(
                            fontSize: 11,
                            color: Colors.white.withValues(alpha: 0.75),
                            fontWeight: FontWeight.w500,
                          ),
                        ),
                        Text(
                          user.name as String,
                          style: const TextStyle(
                            fontSize: 16,
                            fontWeight: FontWeight.w800,
                            color: Colors.white,
                          ),
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                        ),
                      ],
                    ),
                  ),
                  LanguageButton(isDark: true),
                  _HeaderIconBtn(
                    icon: Icons.settings_outlined,
                    onTap: () => context.push('/settings'),
                  ),
                  Consumer<NotificationService>(
                    builder: (_, ns, _) => Stack(
                      clipBehavior: Clip.none,
                      children: [
                        _HeaderIconBtn(
                          icon: Icons.notifications_outlined,
                          onTap: () async {
                            await context.push('/notifications');
                            onReturnRefresh?.call();
                          },
                        ),
                        if (ns.unreadCount > 0)
                          Positioned(
                            top: 6,
                            right: 6,
                            child: Container(
                              width: 17,
                              height: 17,
                              decoration: BoxDecoration(
                                color: Colors.redAccent,
                                shape: BoxShape.circle,
                                border: Border.all(
                                  color: Colors.white,
                                  width: 1.5,
                                ),
                              ),
                              child: Center(
                                child: Text(
                                  ns.unreadCount > 9
                                      ? '9+'
                                      : '${ns.unreadCount}',
                                  style: const TextStyle(
                                    color: Colors.white,
                                    fontSize: 8,
                                    fontWeight: FontWeight.w900,
                                  ),
                                ),
                              ),
                            ),
                          ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),

          // ── Role chip ────────────────────────────────────────────────
          Padding(
            padding: const EdgeInsets.fromLTRB(20, 10, 20, 0),
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
              decoration: BoxDecoration(
                color: Colors.white.withValues(alpha: 0.18),
                borderRadius: BorderRadius.circular(20),
                border: Border.all(
                  color: Colors.white.withValues(alpha: 0.3),
                  width: 1,
                ),
              ),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  const Icon(
                    Icons.verified_rounded,
                    color: Colors.white70,
                    size: 10,
                  ),
                  const SizedBox(width: 4),
                  Text(
                    (user.role as String).toUpperCase(),
                    style: const TextStyle(
                      color: Colors.white,
                      fontSize: 10,
                      fontWeight: FontWeight.w700,
                      letterSpacing: 0.8,
                    ),
                  ),
                ],
              ),
            ),
          ),

          // ── Label ───────────────────────────────────────────────────
          const Padding(
            padding: EdgeInsets.fromLTRB(20, 18, 20, 0),
            child: Text(
              'Performance Overview',
              style: TextStyle(
                color: Colors.white,
                fontSize: 16,
                fontWeight: FontWeight.w700,
              ),
            ),
          ),

          // ── Stat cards ───────────────────────────────────────────────
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 0),
            child: Column(
              children: [
                Row(
                  children: [
                    Expanded(
                      child: _StatCard(
                        label: 'Today',
                        value: todayKg.toStringAsFixed(1),
                        unit: 'kg',
                        sub: 'Yest: ${yesterdayKg.toStringAsFixed(1)} kg',
                        icon: Icons.today_rounded,
                        glassOpacity: 0.22,
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: _StatCard(
                        label: 'This Week',
                        value: weekKg.toStringAsFixed(1),
                        unit: 'kg',
                        sub: 'Last Wk: ${lastWeekKg.toStringAsFixed(1)} kg',
                        icon: Icons.date_range_rounded,
                        glassOpacity: 0.18,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: _StatCard(
                        label: 'This Month',
                        value: monthKg.toStringAsFixed(1),
                        unit: 'kg',
                        sub: 'Last Mo: ${lastMonthKg.toStringAsFixed(1)} kg',
                        icon: Icons.calendar_month_rounded,
                        glassOpacity: 0.18,
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: _StatCard(
                        label: 'All Time',
                        value: totalKg.toStringAsFixed(0),
                        unit: 'kg',
                        sub: '$totalSubmissions receipts',
                        icon: Icons.inventory_2_outlined,
                        glassOpacity: 0.14,
                      ),
                    ),
                  ],
                ),
              ],
            ),
          ),

          const SizedBox(height: 24),
        ],
      ),
    );
  }
}

// ── Stat card inside header ───────────────────────────────────────────────────
class _StatCard extends StatelessWidget {
  final String label;
  final String value;
  final String unit;
  final String sub;
  final IconData icon;
  final double glassOpacity;

  const _StatCard({
    required this.label,
    required this.value,
    required this.unit,
    required this.sub,
    required this.icon,
    required this.glassOpacity,
  });

  @override
  Widget build(BuildContext context) => ClipRRect(
    borderRadius: BorderRadius.circular(16),
    child: BackdropFilter(
      filter: ImageFilter.blur(sigmaX: 8, sigmaY: 8),
      child: Container(
        padding: const EdgeInsets.all(14),
        decoration: BoxDecoration(
          color: Colors.white.withValues(alpha: glassOpacity),
          borderRadius: BorderRadius.circular(16),
          border: Border.all(
            color: Colors.white.withValues(alpha: 0.25),
            width: 1,
          ),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Icon(icon, color: Colors.white70, size: 15),
                const Spacer(),
              ],
            ),
            const SizedBox(height: 8),
            Row(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Flexible(
                  child: Text(
                    value,
                    style: const TextStyle(
                      color: Colors.white,
                      fontSize: 22,
                      fontWeight: FontWeight.w900,
                      height: 1,
                    ),
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
                const SizedBox(width: 2),
                Padding(
                  padding: const EdgeInsets.only(bottom: 2),
                  child: Text(
                    unit,
                    style: TextStyle(
                      color: Colors.white.withValues(alpha: 0.75),
                      fontSize: 11,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 4),
            Text(
              sub,
              style: TextStyle(
                color: Colors.white.withValues(alpha: 0.65),
                fontSize: 10,
                fontWeight: FontWeight.w500,
              ),
            ),
            const SizedBox(height: 4),
            Text(
              label,
              style: const TextStyle(color: Colors.white70, fontSize: 10),
            ),
          ],
        ),
      ),
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Summary row: total submissions + total ETB
// ─────────────────────────────────────────────────────────────────────────────
class _SummaryRow extends StatelessWidget {
  final int totalSubmissions;
  final double totalKg;
  final bool isDark;
  final Color accent;
  final double r;
  final bool isLoading;

  const _SummaryRow({
    required this.totalSubmissions,
    required this.totalKg,
    required this.isDark,
    required this.accent,
    required this.r,
    required this.isLoading,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(
          child: _SummaryTile(
            icon: Icons.receipt_long_rounded,
            label: 'Total Receipts',
            value: isLoading ? '—' : '$totalSubmissions',
            color: AppColors.secondary,
            isDark: isDark,
            r: r,
          ),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: _SummaryTile(
            icon: Icons.scale_rounded,
            label: 'Total KG',
            value: isLoading ? '-' : '${totalKg.toStringAsFixed(1)} kg',
            color: const Color(0xFF10B981),
            isDark: isDark,
            r: r,
          ),
        ),
      ],
    ).animate().fadeIn(delay: 100.ms).slideY(begin: 0.06);
  }
}

class _SummaryTile extends StatelessWidget {
  final IconData icon;
  final String label;
  final String value;
  final Color color;
  final bool isDark;
  final double r;
  const _SummaryTile({
    required this.icon,
    required this.label,
    required this.value,
    required this.color,
    required this.isDark,
    required this.r,
  });

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
    decoration: BoxDecoration(
      color: isDark ? AppColors.darkCard : Colors.white,
      borderRadius: BorderRadius.circular(r * 0.85),
      boxShadow: [
        BoxShadow(
          color: isDark ? Colors.black12 : AppColors.shadow,
          blurRadius: 10,
          offset: const Offset(0, 3),
        ),
      ],
    ),
    child: Row(
      children: [
        Container(
          width: 40,
          height: 40,
          decoration: BoxDecoration(
            color: color.withValues(alpha: isDark ? 0.2 : 0.1),
            borderRadius: BorderRadius.circular(11),
          ),
          child: Icon(icon, color: color, size: 20),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                value,
                style: TextStyle(
                  fontSize: 15,
                  fontWeight: FontWeight.w800,
                  color: isDark ? Colors.white : AppColors.textPrimary,
                ),
                overflow: TextOverflow.ellipsis,
              ),
              const SizedBox(height: 2),
              Text(
                label,
                style: TextStyle(
                  fontSize: 11,
                  color: isDark ? Colors.white38 : AppColors.textSecondary,
                ),
              ),
            ],
          ),
        ),
      ],
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Driver console banner
// ─────────────────────────────────────────────────────────────────────────────
class _DriverBanner extends StatelessWidget {
  final LanguageProvider lp;
  final dynamic user;
  final bool isDark;
  final ThemeProvider tp;
  final int activeTripsCount;
  final VoidCallback? onReturnRefresh;

  const _DriverBanner({
    required this.lp,
    required this.user,
    required this.isDark,
    required this.tp,
    this.activeTripsCount = 0,
    this.onReturnRefresh,
  });

  @override
  Widget build(BuildContext context) {
    final accent = tp.accentColor;
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        gradient: LinearGradient(
          colors: [
            accent.withValues(alpha: isDark ? 0.3 : 0.12),
            accent.withValues(alpha: isDark ? 0.15 : 0.05),
          ],
          begin: Alignment.centerLeft,
          end: Alignment.centerRight,
        ),
        borderRadius: BorderRadius.circular(tp.cardRadius),
        border: Border.all(color: accent.withValues(alpha: 0.35), width: 1.5),
        boxShadow: [
          BoxShadow(
            color: accent.withValues(alpha: 0.12),
            blurRadius: 12,
            offset: const Offset(0, 4),
          ),
        ],
      ),
      child: Row(
        children: [
          Container(
            width: 46,
            height: 46,
            decoration: BoxDecoration(
              color: accent.withValues(alpha: isDark ? 0.25 : 0.15),
              borderRadius: BorderRadius.circular(13),
            ),
            child: Icon(Icons.local_shipping_rounded, color: accent, size: 24),
          ),
          const SizedBox(width: 14),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  lp.tr('driver_console_title'),
                  style: TextStyle(
                    fontWeight: FontWeight.w700,
                    fontSize: 13,
                    color: isDark ? Colors.white : AppColors.textPrimary,
                  ),
                ),
                const SizedBox(height: 2),
                Text(
                  user.vehicleName ?? 'No vehicle assigned',
                  style: TextStyle(
                    fontSize: 12,
                    color: isDark ? Colors.white60 : AppColors.textSecondary,
                  ),
                ),
              ],
            ),
          ),
          Builder(
            builder: (context) {
              final jobCount = activeTripsCount;
              return Stack(
                clipBehavior: Clip.none,
                children: [
                  ElevatedButton(
                    onPressed: () async {
                      await context.push('/driver-trips');
                      onReturnRefresh?.call();
                    },
                    style: ElevatedButton.styleFrom(
                      backgroundColor: accent,
                      foregroundColor: Colors.white,
                      padding: const EdgeInsets.symmetric(
                        horizontal: 18,
                        vertical: 10,
                      ),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(22),
                      ),
                      elevation: 0,
                      textStyle: const TextStyle(
                        fontWeight: FontWeight.w700,
                        fontSize: 12,
                      ),
                    ),
                    child: Text(lp.tr('driver_console_button')),
                  ),
                  if (jobCount > 0)
                    Positioned(
                      top: -6,
                      right: -6,
                      child:
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 7,
                              vertical: 2,
                            ),
                            decoration: BoxDecoration(
                              color: const Color(0xFFEF4444),
                              borderRadius: BorderRadius.circular(12),
                              border: Border.all(color: Colors.white, width: 2),
                              boxShadow: const [
                                BoxShadow(
                                  color: Color(0x55EF4444),
                                  blurRadius: 6,
                                  offset: Offset(0, 2),
                                ),
                              ],
                            ),
                            child: Text(
                              jobCount > 9 ? '9+' : '$jobCount',
                              style: const TextStyle(
                                color: Colors.white,
                                fontSize: 10,
                                fontWeight: FontWeight.w900,
                              ),
                            ),
                          ).animate().scale(
                            duration: 300.ms,
                            curve: Curves.elasticOut,
                          ),
                    ),
                ],
              );
            },
          ),
        ],
      ),
    ).animate().fadeIn(duration: 300.ms).slideX(begin: -0.05);
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Quick actions grid — bigger cards with label below icon
// ─────────────────────────────────────────────────────────────────────────────
class _QuickActions extends StatelessWidget {
  final dynamic user;
  final bool isDark;
  final ThemeProvider tp;
  final int activeTripsCount;
  final VoidCallback? onReturnRefresh;
  const _QuickActions({
    required this.user,
    required this.isDark,
    required this.tp,
    this.activeTripsCount = 0,
    this.onReturnRefresh,
  });

  @override
  Widget build(BuildContext context) {
    final lp = context.watch<LanguageProvider>();
    final accent = tp.accentColor;
    final ns = context.watch<NotificationService>();

    final actions = <Map<String, dynamic>>[
      if (user.isDriver) ...[
        {
          'label': lp.tr('my_trips'),
          'icon': Icons.local_shipping_rounded,
          'gradient': AppColors.accentGradient(accent),
          'route': '/driver-trips',
        },
        {
          'label': lp.tr('notifications'),
          'icon': Icons.notifications_rounded,
          'gradient': AppColors.sunsetGradient,
          'route': '/notifications',
        },
        {
          'label': lp.tr('nav_report'),
          'icon': Icons.analytics_rounded,
          'gradient': AppColors.oceanGradient,
          'route': null,
        },
      ],
      if (!user.isDriver) ...[
        {
          'label': lp.tr('history'),
          'icon': Icons.history_rounded,
          'gradient': AppColors.accentGradient(accent),
          'route': null,
        },
        {
          'label': lp.tr('nav_report'),
          'icon': Icons.analytics_rounded,
          'gradient': AppColors.oceanGradient,
          'route': null,
        },
        {
          'label': lp.tr('notifications'),
          'icon': Icons.notifications_rounded,
          'gradient': AppColors.sunsetGradient,
          'route': '/notifications',
        },
      ],
    ];

    if (actions.isEmpty) return const SizedBox.shrink();

    return GridView.builder(
      shrinkWrap: true,
      physics: const NeverScrollableScrollPhysics(),
      gridDelegate: const SliverGridDelegateWithMaxCrossAxisExtent(
        maxCrossAxisExtent: 160,
        mainAxisExtent: 110,
        crossAxisSpacing: 12,
        mainAxisSpacing: 12,
      ),
      itemCount: actions.length,
      itemBuilder: (ctx, i) {
        final a = actions[i];
        final route = a['route'] as String?;
        int badgeCount = 0;
        if (route == '/driver-trips') {
          badgeCount = activeTripsCount;
        } else if (route == '/notifications') {
          badgeCount = ns.unreadCount;
        }

        return GestureDetector(
          onTap: () async {
            if (a['route'] != null) {
              await ctx.push(a['route'] as String);
              onReturnRefresh?.call();
            }
          },
          child:
              Container(
                    decoration: BoxDecoration(
                      gradient: a['gradient'] as Gradient,
                      borderRadius: BorderRadius.circular(tp.cardRadius),
                      boxShadow: [
                        BoxShadow(
                          color: (a['gradient'] as LinearGradient).colors.first
                              .withValues(alpha: 0.35),
                          blurRadius: 12,
                          offset: const Offset(0, 5),
                        ),
                      ],
                    ),
                    child: Stack(
                      children: [
                        // Subtle pattern circle in bg
                        Positioned(
                          right: -12,
                          top: -12,
                          child: Container(
                            width: 64,
                            height: 64,
                            decoration: BoxDecoration(
                              shape: BoxShape.circle,
                              color: Colors.white.withValues(alpha: 0.08),
                            ),
                          ),
                        ),
                        // Badge counter (if any)
                        if (badgeCount > 0)
                          Positioned(
                            top: 8,
                            right: 8,
                            child:
                                Container(
                                  padding: const EdgeInsets.symmetric(
                                    horizontal: 7,
                                    vertical: 2,
                                  ),
                                  decoration: BoxDecoration(
                                    color: const Color(0xFFEF4444),
                                    borderRadius: BorderRadius.circular(12),
                                    border: Border.all(
                                      color: Colors.white,
                                      width: 1.5,
                                    ),
                                    boxShadow: const [
                                      BoxShadow(
                                        color: Color(0x66EF4444),
                                        blurRadius: 6,
                                        offset: Offset(0, 2),
                                      ),
                                    ],
                                  ),
                                  child: Text(
                                    badgeCount > 9 ? '9+' : '$badgeCount',
                                    style: const TextStyle(
                                      color: Colors.white,
                                      fontWeight: FontWeight.w900,
                                      fontSize: 10,
                                    ),
                                  ),
                                ).animate().scale(
                                  duration: 300.ms,
                                  curve: Curves.elasticOut,
                                ),
                          ),
                        Padding(
                          padding: const EdgeInsets.all(14),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Container(
                                width: 40,
                                height: 40,
                                decoration: BoxDecoration(
                                  color: Colors.white.withValues(alpha: 0.22),
                                  borderRadius: BorderRadius.circular(11),
                                ),
                                child: Icon(
                                  a['icon'] as IconData,
                                  color: Colors.white,
                                  size: 22,
                                ),
                              ),
                              const Spacer(),
                              Text(
                                a['label'] as String,
                                style: const TextStyle(
                                  fontSize: 12,
                                  fontWeight: FontWeight.w700,
                                  color: Colors.white,
                                ),
                                maxLines: 2,
                                overflow: TextOverflow.ellipsis,
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),
                  )
                  .animate()
                  .fadeIn(delay: (i * 60).ms)
                  .scale(
                    begin: const Offset(0.90, 0.90),
                    duration: 300.ms,
                    curve: Curves.easeOutBack,
                  ),
        );
      },
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// 7-day chart card — with header stats
// ─────────────────────────────────────────────────────────────────────────────
class _ChartCard extends StatelessWidget {
  final List<FlSpot> spots;
  final bool isDark;
  final Color accent;
  final double r;
  final double weekKg;
  final bool isLoading;

  const _ChartCard({
    required this.spots,
    required this.isDark,
    required this.accent,
    required this.r,
    required this.weekKg,
    required this.isLoading,
  });

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        _SectionHeader(title: 'Last 7 Days (KG)', isDark: isDark),
        const SizedBox(height: 14),
        Container(
              decoration: BoxDecoration(
                color: isDark ? AppColors.darkCard : Colors.white,
                borderRadius: BorderRadius.circular(r),
                boxShadow: [
                  BoxShadow(
                    color: isDark ? Colors.black26 : AppColors.shadow,
                    blurRadius: 14,
                    offset: const Offset(0, 5),
                  ),
                ],
              ),
              child: Column(
                children: [
                  // Mini stats row inside card
                  Padding(
                    padding: const EdgeInsets.fromLTRB(18, 16, 18, 4),
                    child: Row(
                      children: [
                        Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              '${weekKg.toStringAsFixed(1)} kg',
                              style: TextStyle(
                                fontSize: 22,
                                fontWeight: FontWeight.w900,
                                color: isDark
                                    ? Colors.white
                                    : AppColors.textPrimary,
                              ),
                            ),
                            Text(
                              'This week total',
                              style: TextStyle(
                                fontSize: 12,
                                color: isDark
                                    ? Colors.white38
                                    : AppColors.textSecondary,
                              ),
                            ),
                          ],
                        ),
                        const Spacer(),
                        Container(
                          padding: const EdgeInsets.symmetric(
                            horizontal: 10,
                            vertical: 5,
                          ),
                          decoration: BoxDecoration(
                            color: accent.withValues(alpha: isDark ? 0.2 : 0.1),
                            borderRadius: BorderRadius.circular(20),
                          ),
                          child: Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              Icon(
                                Icons.trending_up_rounded,
                                color: accent,
                                size: 14,
                              ),
                              const SizedBox(width: 4),
                              Text(
                                'Weekly trend',
                                style: TextStyle(
                                  color: accent,
                                  fontSize: 11,
                                  fontWeight: FontWeight.w600,
                                ),
                              ),
                            ],
                          ),
                        ),
                      ],
                    ),
                  ),
                  // Chart
                  SizedBox(
                    height: 180,
                    child: Padding(
                      padding: const EdgeInsets.fromLTRB(8, 8, 16, 8),
                      child: isLoading
                          ? const Center(child: CircularProgressIndicator())
                          : LineChart(
                              LineChartData(
                                gridData: FlGridData(
                                  show: true,
                                  drawVerticalLine: false,
                                  horizontalInterval: 50,
                                  getDrawingHorizontalLine: (_) => FlLine(
                                    color: isDark
                                        ? Colors.white10
                                        : Colors.grey[200]!,
                                    strokeWidth: 1,
                                  ),
                                ),
                                titlesData: FlTitlesData(
                                  rightTitles: const AxisTitles(
                                    sideTitles: SideTitles(showTitles: false),
                                  ),
                                  topTitles: const AxisTitles(
                                    sideTitles: SideTitles(showTitles: false),
                                  ),
                                  leftTitles: AxisTitles(
                                    sideTitles: SideTitles(
                                      showTitles: true,
                                      reservedSize: 34,
                                      getTitlesWidget: (v, _) => Text(
                                        v.toInt().toString(),
                                        style: TextStyle(
                                          fontSize: 9,
                                          color: isDark
                                              ? Colors.white38
                                              : Colors.grey[400],
                                        ),
                                      ),
                                    ),
                                  ),
                                  bottomTitles: AxisTitles(
                                    sideTitles: SideTitles(
                                      showTitles: true,
                                      getTitlesWidget: (v, _) {
                                        final d = DateTime.now().subtract(
                                          Duration(days: 6 - v.toInt()),
                                        );
                                        const days = [
                                          'M',
                                          'T',
                                          'W',
                                          'T',
                                          'F',
                                          'S',
                                          'S',
                                        ];
                                        final isToday = v.toInt() == 6;
                                        return Container(
                                          margin: const EdgeInsets.only(top: 4),
                                          width: 22,
                                          height: 22,
                                          decoration: isToday
                                              ? BoxDecoration(
                                                  color: accent,
                                                  shape: BoxShape.circle,
                                                )
                                              : null,
                                          child: Center(
                                            child: Text(
                                              days[d.weekday - 1],
                                              style: TextStyle(
                                                fontSize: 10,
                                                fontWeight: FontWeight.w700,
                                                color: isToday
                                                    ? Colors.white
                                                    : (isDark
                                                          ? Colors.white38
                                                          : Colors.grey[500]),
                                              ),
                                            ),
                                          ),
                                        );
                                      },
                                    ),
                                  ),
                                ),
                                borderData: FlBorderData(show: false),
                                lineBarsData: [
                                  LineChartBarData(
                                    spots: spots,
                                    isCurved: true,
                                    curveSmoothness: 0.35,
                                    color: accent,
                                    barWidth: 3,
                                    isStrokeCapRound: true,
                                    dotData: FlDotData(
                                      show: true,
                                      getDotPainter: (s, _, _, _) =>
                                          FlDotCirclePainter(
                                            radius: 4,
                                            color: Colors.white,
                                            strokeWidth: 2.5,
                                            strokeColor: accent,
                                          ),
                                    ),
                                    belowBarData: BarAreaData(
                                      show: true,
                                      gradient: LinearGradient(
                                        colors: [
                                          accent.withValues(alpha: 0.25),
                                          accent.withValues(alpha: 0.0),
                                        ],
                                        begin: Alignment.topCenter,
                                        end: Alignment.bottomCenter,
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                    ),
                  ),
                ],
              ),
            )
            .animate()
            .fadeIn(delay: 180.ms)
            .scale(begin: const Offset(0.97, 0.97), curve: Curves.easeOut),
      ],
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Recent submission tile — richer card
// ─────────────────────────────────────────────────────────────────────────────
// ─────────────────────────────────────────────────────────────────────────────
// Recent submission tile — richer card with image thumbnail and detail popup
// ─────────────────────────────────────────────────────────────────────────────
class _RecentTile extends StatelessWidget {
  final SubmissionModel item;
  final bool isDark;
  final ThemeProvider tp;
  const _RecentTile({
    required this.item,
    required this.isDark,
    required this.tp,
  });

  @override
  Widget build(BuildContext context) {
    final style = AppColors.statusStyle(item.status);
    final r = tp.cardRadius * 0.75;
    final accent = tp.accentColor;
    final images = ApiService.parseImageUrls(item.imageUrl);

    return InkWell(
      onTap: () => _showReceiptModal(context, item, isDark),
      borderRadius: BorderRadius.circular(r),
      child: Container(
        margin: const EdgeInsets.only(bottom: 10),
        padding: const EdgeInsets.all(14),
        decoration: BoxDecoration(
          color: isDark ? AppColors.darkCard : Colors.white,
          borderRadius: BorderRadius.circular(r),
          boxShadow: [
            BoxShadow(
              color: isDark ? Colors.black12 : AppColors.shadow,
              blurRadius: 8,
              offset: const Offset(0, 2),
            ),
          ],
        ),
        child: Row(
          children: [
            // Image thumbnail or icon
            Container(
              width: 52,
              height: 52,
              decoration: BoxDecoration(
                gradient: images.isEmpty
                    ? AppColors.accentGradient(accent)
                    : null,
                color: isDark ? Colors.white10 : Colors.grey.shade100,
                borderRadius: BorderRadius.circular(r * 0.75),
                border: Border.all(
                  color: images.isNotEmpty
                      ? accent.withValues(alpha: 0.35)
                      : Colors.transparent,
                  width: 1.2,
                ),
              ),
              child: ClipRRect(
                borderRadius: BorderRadius.circular(r * 0.75),
                child: images.isNotEmpty
                    ? Image.network(
                        images.first,
                        fit: BoxFit.cover,
                        errorBuilder: (_, _, _) => Center(
                          child: Icon(
                            Icons.receipt_long_rounded,
                            color: accent,
                            size: 24,
                          ),
                        ),
                        loadingBuilder: (ctx, child, progress) {
                          if (progress == null) return child;
                          return Center(
                            child: SizedBox(
                              width: 16,
                              height: 16,
                              child: CircularProgressIndicator(
                                strokeWidth: 2,
                                color: accent,
                              ),
                            ),
                          );
                        },
                      )
                    : const Center(
                        child: Icon(
                          Icons.inventory_2_outlined,
                          color: Colors.white,
                          size: 22,
                        ),
                      ),
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Expanded(
                        child: Text(
                          item.weredaName ?? 'Receipt',
                          style: TextStyle(
                            fontWeight: FontWeight.w700,
                            fontSize: 14,
                            color: isDark
                                ? Colors.white
                                : AppColors.textPrimary,
                          ),
                          overflow: TextOverflow.ellipsis,
                        ),
                      ),
                      Container(
                        padding: const EdgeInsets.symmetric(
                          horizontal: 8,
                          vertical: 3,
                        ),
                        decoration: BoxDecoration(
                          color: style.bg,
                          borderRadius: BorderRadius.circular(20),
                        ),
                        child: Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Icon(style.icon, color: style.fg, size: 10),
                            const SizedBox(width: 3),
                            Text(
                              item.status,
                              style: TextStyle(
                                color: style.fg,
                                fontSize: 9,
                                fontWeight: FontWeight.w700,
                              ),
                            ),
                          ],
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 4),
                  Row(
                    children: [
                      Icon(
                        Icons.scale_rounded,
                        size: 11,
                        color: isDark ? Colors.white38 : AppColors.textHint,
                      ),
                      const SizedBox(width: 4),
                      Text(
                        '${item.kilogram.toStringAsFixed(1)} KG',
                        style: TextStyle(
                          fontSize: 12,
                          fontWeight: FontWeight.w600,
                          color: accent,
                        ),
                      ),
                      if (images.isNotEmpty) ...[
                        const SizedBox(width: 8),
                        Icon(
                          Icons.photo_camera_rounded,
                          size: 11,
                          color: accent.withValues(alpha: 0.8),
                        ),
                        const SizedBox(width: 2),
                        Text(
                          '${images.length}',
                          style: TextStyle(
                            fontSize: 10,
                            fontWeight: FontWeight.w600,
                            color: accent,
                          ),
                        ),
                      ],
                      const Spacer(),
                      Text(
                        item.date,
                        style: TextStyle(
                          fontSize: 10,
                          color: isDark ? Colors.white38 : AppColors.textHint,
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
    );
  }

  void _showReceiptModal(
    BuildContext context,
    SubmissionModel item,
    bool isDark,
  ) {
    final images = ApiService.parseImageUrls(item.imageUrl);
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: isDark ? AppColors.darkSurface : Colors.white,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      builder: (ctx) =>
          _ReceiptQuickModal(item: item, images: images, isDark: isDark),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Quick receipt details modal with image preview
// ─────────────────────────────────────────────────────────────────────────────
class _ReceiptQuickModal extends StatelessWidget {
  final SubmissionModel item;
  final List<String> images;
  final bool isDark;

  const _ReceiptQuickModal({
    required this.item,
    required this.images,
    required this.isDark,
  });

  @override
  Widget build(BuildContext context) {
    final textColor = isDark ? Colors.white : AppColors.textPrimary;
    final subColor = isDark ? Colors.white60 : Colors.grey.shade600;

    return DraggableScrollableSheet(
      initialChildSize: 0.72,
      minChildSize: 0.45,
      maxChildSize: 0.94,
      expand: false,
      builder: (ctx, scrollCtrl) => SingleChildScrollView(
        controller: scrollCtrl,
        padding: const EdgeInsets.fromLTRB(20, 12, 20, 32),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            // Grab handle
            Center(
              child: Container(
                width: 40,
                height: 4,
                decoration: BoxDecoration(
                  color: isDark ? Colors.white24 : Colors.grey.shade300,
                  borderRadius: BorderRadius.circular(2),
                ),
              ),
            ),
            const SizedBox(height: 16),

            // Header
            Row(
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        item.receiptNumber != null &&
                                item.receiptNumber!.isNotEmpty
                            ? 'Receipt #${item.receiptNumber}'
                            : '${item.receiptType} Receipt',
                        style: TextStyle(
                          fontSize: 18,
                          fontWeight: FontWeight.w800,
                          color: textColor,
                        ),
                      ),
                      const SizedBox(height: 2),
                      Text(
                        '${item.date}  ${item.time}',
                        style: TextStyle(fontSize: 12, color: subColor),
                      ),
                    ],
                  ),
                ),
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 10,
                    vertical: 4,
                  ),
                  decoration: BoxDecoration(
                    color: AppColors.primary.withValues(alpha: 0.12),
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: Text(
                    item.status,
                    style: const TextStyle(
                      color: AppColors.primary,
                      fontSize: 11,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ),
              ],
            ),
            const SizedBox(height: 18),

            // Weight & Price highlight
            Container(
              padding: const EdgeInsets.all(14),
              decoration: BoxDecoration(
                gradient: LinearGradient(
                  colors: [
                    AppColors.primary.withValues(alpha: 0.12),
                    AppColors.secondary.withValues(alpha: 0.06),
                  ],
                ),
                borderRadius: BorderRadius.circular(16),
                border: Border.all(
                  color: AppColors.primary.withValues(alpha: 0.25),
                ),
              ),
              child: Row(
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'Weight Collected',
                          style: TextStyle(fontSize: 11, color: subColor),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          '${item.kilogram.toStringAsFixed(2)} KG',
                          style: const TextStyle(
                            fontSize: 18,
                            fontWeight: FontWeight.w900,
                            color: AppColors.primary,
                          ),
                        ),
                      ],
                    ),
                  ),
                  Container(
                    width: 1,
                    height: 36,
                    color: AppColors.primary.withValues(alpha: 0.2),
                  ),
                  const SizedBox(width: 16),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'Total Amount',
                          style: TextStyle(fontSize: 11, color: subColor),
                        ),
                        const SizedBox(height: 4),
                        Text(
                          'ETB ${item.total.toStringAsFixed(2)}',
                          style: TextStyle(
                            fontSize: 18,
                            fontWeight: FontWeight.w900,
                            color: textColor,
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 18),

            // Details list
            _infoRow(
              Icons.location_on_outlined,
              'Wereda',
              item.weredaName ?? '—',
              textColor,
              subColor,
            ),
            if (item.mahberatName != null && item.mahberatName!.isNotEmpty)
              _infoRow(
                Icons.groups_outlined,
                'Association',
                item.mahberatName!,
                textColor,
                subColor,
              ),
            if (item.driverName != null && item.driverName!.isNotEmpty)
              _infoRow(
                Icons.person_outline_rounded,
                'Driver',
                item.driverName!,
                textColor,
                subColor,
              ),
            if (item.vehicleName != null && item.vehicleName!.isNotEmpty)
              _infoRow(
                Icons.local_shipping_outlined,
                'Vehicle',
                item.vehicleName!,
                textColor,
                subColor,
              ),
            if (item.notes.isNotEmpty)
              _infoRow(
                Icons.notes_rounded,
                'Notes',
                item.notes,
                textColor,
                subColor,
              ),

            // Images section
            if (images.isNotEmpty) ...[
              const SizedBox(height: 20),
              Row(
                children: [
                  const Icon(
                    Icons.photo_library_outlined,
                    size: 16,
                    color: AppColors.primary,
                  ),
                  const SizedBox(width: 6),
                  Text(
                    'Receipt Photos (${images.length})',
                    style: TextStyle(
                      fontSize: 14,
                      fontWeight: FontWeight.w800,
                      color: textColor,
                    ),
                  ),
                  const Spacer(),
                  Text(
                    'Tap photo to zoom',
                    style: TextStyle(fontSize: 11, color: subColor),
                  ),
                ],
              ),
              const SizedBox(height: 10),
              SizedBox(
                height: 180,
                child: ListView.separated(
                  scrollDirection: Axis.horizontal,
                  itemCount: images.length,
                  separatorBuilder: (_, _) => const SizedBox(width: 12),
                  itemBuilder: (ctx, idx) => GestureDetector(
                    onTap: () => _openZoomablePhoto(context, images[idx]),
                    child: ClipRRect(
                      borderRadius: BorderRadius.circular(14),
                      child: Container(
                        width: 160,
                        color: isDark ? Colors.white10 : Colors.grey.shade200,
                        child: Stack(
                          fit: StackFit.expand,
                          children: [
                            Image.network(
                              images[idx],
                              fit: BoxFit.cover,
                              errorBuilder: (_, _, _) => const Center(
                                child: Icon(
                                  Icons.broken_image_rounded,
                                  color: Colors.grey,
                                ),
                              ),
                            ),
                            Positioned(
                              bottom: 8,
                              right: 8,
                              child: Container(
                                padding: const EdgeInsets.all(4),
                                decoration: BoxDecoration(
                                  color: Colors.black54,
                                  borderRadius: BorderRadius.circular(6),
                                ),
                                child: const Icon(
                                  Icons.fullscreen_rounded,
                                  color: Colors.white,
                                  size: 16,
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ],
          ],
        ),
      ),
    );
  }

  static Widget _infoRow(
    IconData icon,
    String label,
    String value,
    Color textColor,
    Color subColor,
  ) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(icon, size: 16, color: AppColors.primary),
          const SizedBox(width: 10),
          SizedBox(
            width: 90,
            child: Text(
              label,
              style: TextStyle(
                fontSize: 12,
                color: subColor,
                fontWeight: FontWeight.w500,
              ),
            ),
          ),
          Expanded(
            child: Text(
              value,
              style: TextStyle(
                fontSize: 12,
                color: textColor,
                fontWeight: FontWeight.w700,
              ),
            ),
          ),
        ],
      ),
    );
  }

  static void _openZoomablePhoto(BuildContext context, String url) {
    showDialog(
      context: context,
      builder: (_) => Dialog(
        backgroundColor: Colors.transparent,
        insetPadding: const EdgeInsets.all(12),
        child: Stack(
          alignment: Alignment.center,
          children: [
            InteractiveViewer(
              minScale: 0.5,
              maxScale: 4.0,
              child: ClipRRect(
                borderRadius: BorderRadius.circular(16),
                child: Image.network(
                  url,
                  fit: BoxFit.contain,
                  errorBuilder: (_, _, _) => const Center(
                    child: Icon(
                      Icons.broken_image,
                      color: Colors.white,
                      size: 48,
                    ),
                  ),
                ),
              ),
            ),
            Positioned(
              top: 10,
              right: 10,
              child: CircleAvatar(
                backgroundColor: Colors.black54,
                child: IconButton(
                  icon: const Icon(Icons.close, color: Colors.white),
                  onPressed: () =>
                      Navigator.of(context, rootNavigator: true).pop(),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Empty state for dashboard
// ─────────────────────────────────────────────────────────────────────────────
class _EmptyState extends StatelessWidget {
  final bool isDark;
  final Color accent;
  final LanguageProvider lp;
  const _EmptyState({
    required this.isDark,
    required this.accent,
    required this.lp,
  });

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 40, horizontal: 24),
      child: Column(
        children: [
          Container(
            width: 90,
            height: 90,
            decoration: BoxDecoration(
              color: accent.withValues(alpha: 0.1),
              shape: BoxShape.circle,
            ),
            child: Icon(
              Icons.inbox_rounded,
              size: 46,
              color: accent.withValues(alpha: 0.5),
            ),
          ),
          const SizedBox(height: 18),
          Text(
            lp.tr('no_submissions'),
            style: TextStyle(
              fontSize: 17,
              fontWeight: FontWeight.w700,
              color: isDark ? Colors.white70 : AppColors.textPrimary,
            ),
          ),
          const SizedBox(height: 6),
          Text(
            'Your submission history will appear here',
            textAlign: TextAlign.center,
            style: TextStyle(
              fontSize: 13,
              color: isDark ? Colors.white38 : AppColors.textSecondary,
            ),
          ),
        ],
      ),
    ).animate().fadeIn(duration: 400.ms);
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Shared section header
// ─────────────────────────────────────────────────────────────────────────────
class _SectionHeader extends StatelessWidget {
  final String title;
  final bool isDark;
  const _SectionHeader({required this.title, required this.isDark});

  @override
  Widget build(BuildContext context) => Text(
    title,
    style: TextStyle(
      fontSize: 16,
      fontWeight: FontWeight.w800,
      color: isDark ? Colors.white : AppColors.textPrimary,
      letterSpacing: 0.2,
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Header icon button (glass style)
// ─────────────────────────────────────────────────────────────────────────────
class _HeaderIconBtn extends StatelessWidget {
  final IconData icon;
  final VoidCallback onTap;
  const _HeaderIconBtn({required this.icon, required this.onTap});

  @override
  Widget build(BuildContext context) => Material(
    color: Colors.transparent,
    child: InkWell(
      onTap: onTap,
      borderRadius: BorderRadius.circular(11),
      child: Padding(
        padding: const EdgeInsets.all(6),
        child: Container(
          padding: const EdgeInsets.all(7),
          decoration: BoxDecoration(
            color: Colors.white.withValues(alpha: 0.18),
            borderRadius: BorderRadius.circular(10),
            border: Border.all(
              color: Colors.white.withValues(alpha: 0.25),
              width: 1,
            ),
          ),
          child: Icon(icon, color: Colors.white, size: 20),
        ),
      ),
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Bottom navigation bar — floating glass pill
// ─────────────────────────────────────────────────────────────────────────────
class _BottomNav extends StatelessWidget {
  final int currentIndex;
  final ValueChanged<int> onTap;
  final bool isDark;
  final ThemeProvider tp;
  final dynamic lp;

  const _BottomNav({
    required this.currentIndex,
    required this.onTap,
    required this.isDark,
    required this.tp,
    required this.lp,
  });

  @override
  Widget build(BuildContext context) {
    final lp_ = context.watch<LanguageProvider>();
    final accent = tp.accentColor;

    final destinations = [
      NavigationDestination(
        icon: const Icon(Icons.dashboard_outlined),
        selectedIcon: Icon(Icons.dashboard_rounded, color: accent),
        label: lp_.tr('nav_home'),
      ),
      NavigationDestination(
        icon: const Icon(Icons.analytics_outlined),
        selectedIcon: Icon(Icons.analytics_rounded, color: accent),
        label: lp_.tr('nav_report'),
      ),
      NavigationDestination(
        icon: const Icon(Icons.history_outlined),
        selectedIcon: Icon(Icons.history_rounded, color: accent),
        label: lp_.tr('nav_history'),
      ),
      NavigationDestination(
        icon: const Icon(Icons.person_outline_rounded),
        selectedIcon: Icon(Icons.person_rounded, color: accent),
        label: lp_.tr('nav_profile'),
      ),
    ];

    return Container(
      margin: const EdgeInsets.fromLTRB(16, 0, 16, 16),
      decoration: BoxDecoration(
        color: isDark ? AppColors.darkSurface : Colors.white,
        borderRadius: BorderRadius.circular(28),
        boxShadow: [
          BoxShadow(
            color: isDark ? Colors.black38 : const Color(0x22000000),
            blurRadius: 28,
            offset: const Offset(0, 8),
          ),
        ],
      ),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(28),
        child: BackdropFilter(
          filter: ImageFilter.blur(sigmaX: 14, sigmaY: 14),
          child: NavigationBar(
            height: 66,
            selectedIndex: currentIndex,
            onDestinationSelected: onTap,
            backgroundColor: Colors.transparent,
            indicatorColor: accent.withValues(alpha: isDark ? 0.25 : 0.15),
            labelBehavior: NavigationDestinationLabelBehavior.alwaysHide,
            destinations: destinations,
          ),
        ),
      ),
    );
  }
}

// HistoryScreen is now in history_screen.dart (imported above).
