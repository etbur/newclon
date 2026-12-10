import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'package:http/http.dart' as http;
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../theme/app_colors.dart';
import '../theme/theme_provider.dart';
import '../screens/profile_screen.dart';
import '../screens/notifications_screen.dart';
import '../screens/settings_screen.dart';
import '../widgets/safe_network_image.dart';

// ─────────────────────────────────────────────────────────────────────────────
// WeredaMahberatScreen
// Bottom nav: Home | Approvals | Transport | Vehicles | More
// ─────────────────────────────────────────────────────────────────────────────
class WeredaMahberatScreen extends StatefulWidget {
  const WeredaMahberatScreen({super.key});
  @override
  State<WeredaMahberatScreen> createState() => _WeredaMahberatScreenState();
}

class _WeredaMahberatScreenState extends State<WeredaMahberatScreen> {
  int _tab = 0;
  int _pendingCount = 0;

  @override
  void initState() {
    super.initState();
    _fetchPendingCount();
  }

  Future<void> _fetchPendingCount() async {
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) return;
    try {
      final r = await http
          .get(
            Uri.parse(
              '${ApiService.transportApiBaseUrl}/stats?userId=${u.id}&role=WeredaMahberat',
            ),
          )
          .timeout(const Duration(seconds: 10));
      if (r.statusCode == 200) {
        final d = jsonDecode(r.body);
        final pending = (d['receiptSubmitted'] as num?)?.toInt() ?? 0;
        if (mounted) setState(() => _pendingCount = pending);
      }
    } catch (_) {}
  }

  @override
  Widget build(BuildContext context) {
    final tp = context.watch<ThemeProvider>();
    final dark = Theme.of(context).brightness == Brightness.dark;
    final accent = tp.accentColor;

    final screens = [
      _HomeTab(tp: tp, dark: dark, onRefreshBadge: _fetchPendingCount),
      _ApprovalsTab(tp: tp, dark: dark, onRefreshBadge: _fetchPendingCount),
      _TransportTab(tp: tp, dark: dark),
      _VehiclesTab(tp: tp, dark: dark),
      _MoreTab(tp: tp, dark: dark),
    ];

    return Scaffold(
      backgroundColor: dark ? AppColors.darkBg : const Color(0xFFF0EFF8),
      body: IndexedStack(index: _tab, children: screens),
      bottomNavigationBar: Container(
        decoration: BoxDecoration(
          color: dark ? AppColors.darkCard : Colors.white,
          boxShadow: [
            BoxShadow(
              color: Colors.black.withValues(alpha: 0.08),
              blurRadius: 12,
              offset: const Offset(0, -2),
            ),
          ],
        ),
        child: SafeArea(
          child: SizedBox(
            height: 62,
            child: Row(
              children: [
                _NI(
                  Icons.dashboard_outlined,
                  Icons.dashboard,
                  'Home',
                  0,
                  _tab,
                  (i) => setState(() => _tab = i),
                  accent,
                ),
                _NIB(
                  Icons.check_circle_outline,
                  Icons.check_circle,
                  'Approvals',
                  1,
                  _tab,
                  (i) => setState(() => _tab = i),
                  accent,
                  _pendingCount,
                ),
                _NI(
                  Icons.local_shipping_outlined,
                  Icons.local_shipping,
                  'Transport',
                  2,
                  _tab,
                  (i) => setState(() => _tab = i),
                  accent,
                ),
                _NI(
                  Icons.directions_car_outlined,
                  Icons.directions_car,
                  'Vehicles',
                  3,
                  _tab,
                  (i) => setState(() => _tab = i),
                  accent,
                ),
                _NI(
                  Icons.grid_view_outlined,
                  Icons.grid_view,
                  'More',
                  4,
                  _tab,
                  (i) => setState(() => _tab = i),
                  accent,
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

// ── Compact Nav Helpers ───────────────────────────────────────────────────────
class _NI extends StatelessWidget {
  final IconData icon, selIcon;
  final String label;
  final int index, current;
  final ValueChanged<int> onTap;
  final Color accent;
  const _NI(
    this.icon,
    this.selIcon,
    this.label,
    this.index,
    this.current,
    this.onTap,
    this.accent, {
    super.key,
  });
  @override
  Widget build(BuildContext context) {
    final sel = current == index;
    return Expanded(
      child: GestureDetector(
        onTap: () => onTap(index),
        behavior: HitTestBehavior.opaque,
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Icon(
              sel ? selIcon : icon,
              color: sel ? accent : Colors.grey,
              size: 22,
            ),
            const SizedBox(height: 2),
            Text(
              label,
              style: TextStyle(
                fontSize: 10,
                fontWeight: sel ? FontWeight.w700 : FontWeight.w500,
                color: sel ? accent : Colors.grey,
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _NIB extends StatelessWidget {
  final IconData icon, selIcon;
  final String label;
  final int index, current, badge;
  final ValueChanged<int> onTap;
  final Color accent;
  const _NIB(
    this.icon,
    this.selIcon,
    this.label,
    this.index,
    this.current,
    this.onTap,
    this.accent,
    this.badge, {
    super.key,
  });
  @override
  Widget build(BuildContext context) {
    final sel = current == index;
    return Expanded(
      child: GestureDetector(
        onTap: () => onTap(index),
        behavior: HitTestBehavior.opaque,
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Stack(
              clipBehavior: Clip.none,
              children: [
                Icon(
                  sel ? selIcon : icon,
                  color: sel ? accent : Colors.grey,
                  size: 22,
                ),
                if (badge > 0)
                  Positioned(
                    top: -4,
                    right: -8,
                    child: Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 4,
                        vertical: 1,
                      ),
                      decoration: BoxDecoration(
                        color: Colors.red,
                        borderRadius: BorderRadius.circular(10),
                      ),
                      child: Text(
                        '$badge',
                        style: const TextStyle(
                          color: Colors.white,
                          fontSize: 9,
                          fontWeight: FontWeight.w700,
                        ),
                      ),
                    ),
                  ),
              ],
            ),
            const SizedBox(height: 2),
            Text(
              label,
              style: TextStyle(
                fontSize: 10,
                fontWeight: sel ? FontWeight.w700 : FontWeight.w500,
                color: sel ? accent : Colors.grey,
              ),
            ),
          ],
        ),
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Web-style KPI card (matches web dashboard cards)
// ─────────────────────────────────────────────────────────────────────────────
class _WebKpi extends StatelessWidget {
  final String value, label, sub;
  final IconData icon;
  final Color color;
  final bool dark;
  const _WebKpi({
    required this.value,
    required this.label,
    required this.sub,
    required this.icon,
    required this.color,
    required this.dark,
  });

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(14),
    decoration: BoxDecoration(
      color: dark ? AppColors.darkCard : Colors.white,
      borderRadius: BorderRadius.circular(14),
      boxShadow: [
        BoxShadow(
          color: Colors.black.withValues(alpha: 0.05),
          blurRadius: 8,
          offset: const Offset(0, 2),
        ),
      ],
      border: Border(bottom: BorderSide(color: color, width: 3)),
    ),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            Container(
              width: 32,
              height: 32,
              decoration: BoxDecoration(
                color: color.withValues(alpha: 0.12),
                borderRadius: BorderRadius.circular(8),
              ),
              child: Icon(icon, color: color, size: 17),
            ),
            const Spacer(),
          ],
        ),
        const SizedBox(height: 10),
        Text(
          value,
          style: TextStyle(
            fontSize: 28,
            fontWeight: FontWeight.w900,
            color: color,
            height: 1,
          ),
        ),
        const SizedBox(height: 4),
        Text(
          label,
          style: TextStyle(
            fontSize: 10,
            fontWeight: FontWeight.w700,
            color: dark ? Colors.white70 : Colors.black87,
            letterSpacing: 0.5,
          ),
        ),
        Text(sub, style: const TextStyle(fontSize: 10, color: Colors.grey)),
      ],
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Quick Links Row (matches web dashboard shortcut row)
// ─────────────────────────────────────────────────────────────────────────────
class _QuickLinksRow extends StatelessWidget {
  final ThemeProvider tp;
  final bool dark;
  const _QuickLinksRow({required this.tp, required this.dark});

  @override
  Widget build(BuildContext context) {
    final links = [
      _QL(
        'Transport',
        Icons.local_shipping,
        Colors.blue,
        () => _go(context, 2),
      ),
      _QL('Approvals', Icons.check_circle, Colors.teal, () => _go(context, 1)),
      _QL(
        'Monthly',
        Icons.receipt_long,
        Colors.pink,
        () => _pushPage(context, _MonthlyPage(tp: tp, dark: dark)),
      ),
      _QL(
        'Payroll',
        Icons.people,
        Colors.orange,
        () => _pushPage(context, _PayrollPage(tp: tp, dark: dark)),
      ),
      _QL(
        'Capital',
        Icons.account_balance,
        Colors.purple,
        () => _pushPage(context, _CapitalPage(tp: tp, dark: dark)),
      ),
    ];
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(
          'Quick Access',
          style: TextStyle(
            fontWeight: FontWeight.w700,
            fontSize: 13,
            color: dark ? Colors.white : AppColors.textPrimary,
          ),
        ),
        const SizedBox(height: 10),
        SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          child: Row(
            children: links
                .map(
                  (l) => Padding(
                    padding: const EdgeInsets.only(right: 10),
                    child: GestureDetector(
                      onTap: l.onTap,
                      child: Container(
                        padding: const EdgeInsets.symmetric(
                          horizontal: 14,
                          vertical: 10,
                        ),
                        decoration: BoxDecoration(
                          color: dark ? AppColors.darkCard : Colors.white,
                          borderRadius: BorderRadius.circular(12),
                          boxShadow: [
                            BoxShadow(
                              color: Colors.black.withValues(alpha: 0.05),
                              blurRadius: 6,
                            ),
                          ],
                        ),
                        child: Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Container(
                              width: 30,
                              height: 30,
                              decoration: BoxDecoration(
                                color: l.color.withValues(alpha: 0.12),
                                borderRadius: BorderRadius.circular(8),
                              ),
                              child: Icon(l.icon, color: l.color, size: 16),
                            ),
                            const SizedBox(width: 8),
                            Text(
                              l.label,
                              style: TextStyle(
                                fontSize: 12,
                                fontWeight: FontWeight.w600,
                                color: dark
                                    ? Colors.white
                                    : AppColors.textPrimary,
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ),
                )
                .toList(),
          ),
        ),
      ],
    );
  }

  void _go(BuildContext ctx, int tab) {
    // Navigate to bottom nav tab
    final state = ctx.findAncestorStateOfType<_WeredaMahberatScreenState>();
    state?.setState(() => state._tab = tab);
  }

  void _pushPage(BuildContext ctx, Widget page) =>
      Navigator.push(ctx, MaterialPageRoute(builder: (_) => page));
}

class _QL {
  final String label;
  final IconData icon;
  final Color color;
  final VoidCallback onTap;
  const _QL(this.label, this.icon, this.color, this.onTap);
}

// ─────────────────────────────────────────────────────────────────────────────
// SHARED WIDGETS
// ─────────────────────────────────────────────────────────────────────────────
Widget _buildHeader(BuildContext context, ThemeProvider tp, String subtitle) {
  final accent = tp.accentColor;
  final user = Provider.of<AuthService>(context, listen: false).currentUser;
  return Container(
    decoration: BoxDecoration(
      gradient: AppColors.accentGradient(accent),
      borderRadius: const BorderRadius.vertical(bottom: Radius.circular(24)),
      boxShadow: [
        BoxShadow(
          color: accent.withValues(alpha: 0.3),
          blurRadius: 18,
          offset: const Offset(0, 5),
        ),
      ],
    ),
    child: SafeArea(
      bottom: false,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(18, 12, 10, 20),
        child: Row(
          children: [
            Container(
              width: 42,
              height: 42,
              decoration: BoxDecoration(
                color: Colors.white.withValues(alpha: 0.2),
                borderRadius: BorderRadius.circular(12),
                border: Border.all(
                  color: Colors.white.withValues(alpha: 0.3),
                  width: 1.5,
                ),
              ),
              child: Center(
                child: Text(
                  (user?.name ?? 'W')[0].toUpperCase(),
                  style: const TextStyle(
                    color: Colors.white,
                    fontWeight: FontWeight.w900,
                    fontSize: 18,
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
                    user?.name ?? '',
                    style: const TextStyle(
                      color: Colors.white,
                      fontWeight: FontWeight.w800,
                      fontSize: 16,
                    ),
                  ),
                  Text(
                    subtitle,
                    style: TextStyle(
                      color: Colors.white.withValues(alpha: 0.75),
                      fontSize: 11,
                    ),
                  ),
                ],
              ),
            ),
            IconButton(
              onPressed: () => Navigator.push(
                context,
                MaterialPageRoute(builder: (_) => const NotificationsScreen()),
              ),
              icon: const Icon(
                Icons.notifications_outlined,
                color: Colors.white,
              ),
            ),
            IconButton(
              onPressed: () => Navigator.push(
                context,
                MaterialPageRoute(builder: (_) => const SettingsScreen()),
              ),
              icon: const Icon(Icons.settings_outlined, color: Colors.white),
            ),
          ],
        ),
      ),
    ),
  );
}

Widget _kpi(
  String label,
  String value,
  IconData icon,
  Color color,
  bool dark,
) => Container(
  padding: const EdgeInsets.all(14),
  decoration: BoxDecoration(
    color: dark ? AppColors.darkCard : Colors.white,
    borderRadius: BorderRadius.circular(14),
    boxShadow: [
      BoxShadow(
        color: Colors.black.withValues(alpha: 0.05),
        blurRadius: 8,
        offset: const Offset(0, 2),
      ),
    ],
  ),
  child: Row(
    children: [
      Container(
        width: 40,
        height: 40,
        decoration: BoxDecoration(
          color: color.withValues(alpha: 0.12),
          borderRadius: BorderRadius.circular(10),
        ),
        child: Icon(icon, color: color, size: 20),
      ),
      const SizedBox(width: 10),
      Expanded(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              value,
              style: TextStyle(
                fontSize: 17,
                fontWeight: FontWeight.w800,
                color: dark ? Colors.white : AppColors.textPrimary,
              ),
            ),
            Text(
              label,
              style: TextStyle(
                fontSize: 10,
                color: dark ? Colors.white54 : AppColors.textSecondary,
              ),
            ),
          ],
        ),
      ),
    ],
  ),
);

Widget _empty(String msg, IconData icon) => Center(
  child: Column(
    mainAxisSize: MainAxisSize.min,
    children: [
      Icon(icon, size: 56, color: Colors.grey.shade300),
      const SizedBox(height: 10),
      Text(
        msg,
        style: TextStyle(
          color: Colors.grey.shade500,
          fontWeight: FontWeight.w600,
          fontSize: 14,
        ),
      ),
    ],
  ),
);

// ─────────────────────────────────────────────────────────────────────────────
// 1. HOME TAB
// ─────────────────────────────────────────────────────────────────────────────
class _HomeTab extends StatefulWidget {
  final ThemeProvider tp;
  final bool dark;
  final VoidCallback onRefreshBadge;
  const _HomeTab({
    required this.tp,
    required this.dark,
    required this.onRefreshBadge,
  });
  @override
  State<_HomeTab> createState() => _HomeTabState();
}

class _HomeTabState extends State<_HomeTab> {
  Map<String, dynamic>? _d;
  bool _loading = true;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loading = false);
      return;
    }
    try {
      // Use existing production transport stats (always works)
      final statsR = await http
          .get(
            Uri.parse(
              '${ApiService.transportApiBaseUrl}/stats?userId=${u.id}&role=WeredaMahberat',
            ),
          )
          .timeout(const Duration(seconds: 12));

      // Also try new dashboard endpoint (works after publish_net8 upload)
      Map<String, dynamic> dash = {};
      try {
        final dashR = await http
            .get(
              Uri.parse(
                '${ApiService.baseUrl}/wereda-mahberat/dashboard/${u.id}',
              ),
            )
            .timeout(const Duration(seconds: 8));
        if (dashR.statusCode == 200)
          dash = jsonDecode(dashR.body) as Map<String, dynamic>;
      } catch (_) {}

      if (statsR.statusCode == 200) {
        final s = jsonDecode(statsR.body) as Map<String, dynamic>;
        final total = (s['total'] as num?)?.toInt() ?? 0;
        final active =
            ((s['assigned'] as num?)?.toInt() ?? 0) +
            ((s['accepted'] as num?)?.toInt() ?? 0) +
            ((s['pickedUp'] as num?)?.toInt() ?? 0) +
            ((s['mahberatApproved'] as num?)?.toInt() ?? 0) +
            ((s['receiptSubmitted'] as num?)?.toInt() ?? 0) +
            ((s['staffApproved'] as num?)?.toInt() ?? 0);
        final paid = (s['paid'] as num?)?.toInt() ?? 0;
        final pending = (s['receiptSubmitted'] as num?)?.toInt() ?? 0;
        setState(() {
          _d = {
            'pendingApproval': dash['pendingApproval'] ?? pending,
            'totalReceipts': dash['totalReceipts'] ?? 0,
            'approvedCount': dash['approvedCount'] ?? 0,
            'paidCount': dash['paidCount'] ?? paid,
            'totalKg': dash['totalKg'] ?? 0,
            'totalKgMonth': dash['totalKgMonth'] ?? 0,
            'todayNew': dash['todayNew'] ?? 0,
            'transportTotal': total,
            'transportActive': active,
            'transportCompleted': paid,
          };
          _loading = false;
        });
        widget.onRefreshBadge();
      } else {
        setState(() {
          _d = dash.isNotEmpty ? dash : null;
          _loading = false;
        });
      }
    } catch (_) {
      setState(() => _loading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final pending = (_d?['pendingApproval'] as num?)?.toInt() ?? 0;
    final dark = widget.dark;
    final accent = widget.tp.accentColor;
    return RefreshIndicator(
      onRefresh: _load,
      child: CustomScrollView(
        physics: const AlwaysScrollableScrollPhysics(
          parent: BouncingScrollPhysics(),
        ),
        slivers: [
          SliverToBoxAdapter(
            child: _buildHeader(context, widget.tp, '🏘️ Wereda Mahberat'),
          ),
          // Pending alert
          if (!_loading && pending > 0)
            SliverToBoxAdapter(
              child: Padding(
                padding: const EdgeInsets.fromLTRB(16, 14, 16, 0),
                child: Container(
                  padding: const EdgeInsets.all(14),
                  decoration: BoxDecoration(
                    color: Colors.orange.shade50,
                    borderRadius: BorderRadius.circular(14),
                    border: Border.all(color: Colors.orange.shade200),
                  ),
                  child: Row(
                    children: [
                      Container(
                        width: 38,
                        height: 38,
                        decoration: BoxDecoration(
                          color: Colors.orange.shade100,
                          borderRadius: BorderRadius.circular(10),
                        ),
                        child: const Icon(
                          Icons.pending_actions,
                          color: Colors.orange,
                          size: 20,
                        ),
                      ),
                      const SizedBox(width: 12),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              '$pending Receipt(s) Awaiting Approval',
                              style: const TextStyle(
                                fontWeight: FontWeight.w700,
                                fontSize: 13,
                              ),
                            ),
                            const Text(
                              'Tap Pending tab to review',
                              style: TextStyle(
                                fontSize: 11,
                                color: Colors.grey,
                              ),
                            ),
                          ],
                        ),
                      ),
                      const Icon(
                        Icons.arrow_forward_ios,
                        size: 14,
                        color: Colors.orange,
                      ),
                    ],
                  ),
                ),
              ),
            ),
          // KPIs — 8 cards matching web dashboard
          SliverToBoxAdapter(
            child: Padding(
              padding: const EdgeInsets.fromLTRB(14, 14, 14, 0),
              child: _loading
                  ? const Center(
                      child: Padding(
                        padding: EdgeInsets.all(40),
                        child: CircularProgressIndicator(),
                      ),
                    )
                  : Column(
                      children: [
                        // Row 1: Pending Approvals | Approved | Total Transport | Active Trips
                        Row(
                          children: [
                            Expanded(
                              child: _WebKpi(
                                value: '${_d?['pendingApproval'] ?? 0}',
                                label: 'PENDING APPROVALS',
                                sub: '${_d?['pendingApproval'] ?? 0} Mahberat',
                                icon: Icons.hourglass_top_rounded,
                                color: Colors.orange,
                                dark: dark,
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: _WebKpi(
                                value: '${_d?['approvedCount'] ?? 0}',
                                label: 'APPROVED',
                                sub: 'Forwarded to Staff',
                                icon: Icons.check_circle_outline,
                                color: Colors.teal,
                                dark: dark,
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 10),
                        Row(
                          children: [
                            Expanded(
                              child: _WebKpi(
                                value: '${_d?['transportTotal'] ?? 0}',
                                label: 'TOTAL TRANSPORT',
                                sub: 'All requests',
                                icon: Icons.local_shipping_outlined,
                                color: Colors.blue,
                                dark: dark,
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: _WebKpi(
                                value: '${_d?['transportActive'] ?? 0}',
                                label: 'ACTIVE TRIPS',
                                sub: 'In progress',
                                icon: Icons.directions_car_outlined,
                                color: Colors.purple,
                                dark: dark,
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 10),
                        // Row 2: KG (30 days) | ETB (30 days) | New Today | Completed
                        Row(
                          children: [
                            Expanded(
                              child: _WebKpi(
                                value:
                                    '${((_d?['totalKg'] as num?)?.toStringAsFixed(1)) ?? '0.0'}',
                                label: 'KG (30 DAYS)',
                                sub: 'Staff + Outsource',
                                icon: Icons.scale_rounded,
                                color: Colors.green,
                                dark: dark,
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: _WebKpi(
                                value:
                                    '${((_d?['totalKgMonth'] as num?)?.toStringAsFixed(0)) ?? '0'}',
                                label: 'ETB (30 DAYS)',
                                sub: 'Revenue',
                                icon: Icons.attach_money_rounded,
                                color: Colors.indigo,
                                dark: dark,
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 10),
                        Row(
                          children: [
                            Expanded(
                              child: _WebKpi(
                                value: '${_d?['todayNew'] ?? 0}',
                                label: 'NEW TODAY',
                                sub: 'Requests today',
                                icon: Icons.add_circle_outline,
                                color: Colors.cyan,
                                dark: dark,
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: _WebKpi(
                                value: '${_d?['transportCompleted'] ?? 0}',
                                label: 'COMPLETED',
                                sub: 'Paid transport',
                                icon: Icons.task_alt_rounded,
                                color: Colors.green.shade700,
                                dark: dark,
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 20),
                        // Quick links row matching web
                        _QuickLinksRow(tp: widget.tp, dark: dark),
                      ],
                    ),
            ),
          ),
          const SliverToBoxAdapter(child: SizedBox(height: 100)),
        ],
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// 2. PENDING TAB
// ─────────────────────────────────────────────────────────────────────────────
class _ApprovalsTab extends StatefulWidget {
  final ThemeProvider tp;
  final bool dark;
  final VoidCallback onRefreshBadge;
  const _ApprovalsTab({
    required this.tp,
    required this.dark,
    required this.onRefreshBadge,
  });
  @override
  State<_ApprovalsTab> createState() => _ApprovalsTabState();
}

class _ApprovalsTabState extends State<_ApprovalsTab> {
  List<dynamic> _items = [];
  bool _loading = true;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loading = false);
      return;
    }
    try {
      // Try new endpoint first; fall back to transport requests needing mahberat action
      List<dynamic> items = [];
      try {
        final r = await http
            .get(
              Uri.parse(
                '${ApiService.baseUrl}/wereda-mahberat/pending/${u.id}',
              ),
            )
            .timeout(const Duration(seconds: 8));
        if (r.statusCode == 200) items = jsonDecode(r.body) as List<dynamic>;
      } catch (_) {}

      if (items.isEmpty) {
        // Fallback: get transport requests needing mahberat verification from production
        final r = await http
            .get(
              Uri.parse(
                '${ApiService.transportApiBaseUrl}/requests?userId=${u.id}&role=WeredaMahberat&status=ReceiptSubmitted',
              ),
            )
            .timeout(const Duration(seconds: 12));
        if (r.statusCode == 200) {
          final data = jsonDecode(r.body) as List<dynamic>;
          items = data
              .where(
                (e) => (e['status']?.toString() ?? '') == 'ReceiptSubmitted',
              )
              .map(
                (e) => {
                  'id': e['id'],
                  'requestNumber': e['request_number'] ?? '—',
                  'receiptType': 'Transport',
                  'weredaName': e['pickup_location'] ?? '—',
                  'mahberatName': e['mahberat_user_name'] ?? '—',
                  'driverName': e['driver_name'] ?? '—',
                  'vehicleName': e['vehicle_plate'] ?? '',
                  'kilogram': e['actual_kilogram'] ?? 0,
                  'total': e['transport_cost'] ?? 0,
                  'date': e['requested_date'] != null
                      ? (e['requested_date'] as String).substring(0, 10)
                      : '—',
                  'status': e['status'] ?? '',
                  'notes': e['receipt_notes'] ?? '',
                  'imageUrl': e['receipt_photo_url'] ?? '',
                },
              )
              .toList();
        }
      }

      setState(() {
        _items = items;
        _loading = false;
      });
      widget.onRefreshBadge();
    } catch (_) {
      setState(() => _loading = false);
    }
  }

  Future<void> _doAction(dynamic item, bool approve, String notes) async {
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) return;
    try {
      http.Response r;
      final type = item['receiptType']?.toString() ?? 'Transport';

      if (type == 'Transport') {
        // Use existing production endpoint for transport verification
        r = await http
            .post(
              Uri.parse(
                '${ApiService.transportApiBaseUrl}/requests/${item['id']}/mahberat-verify',
              ),
              headers: {'Content-Type': 'application/json'},
              body: jsonEncode({
                'action': approve ? 'Verify' : 'RequestCorrection',
                'userId': u.id,
                'userName': u.name,
                'notes': notes,
              }),
            )
            .timeout(const Duration(seconds: 12));
      } else {
        // Use new endpoint (works after upload)
        r = await http
            .post(
              Uri.parse(
                '${ApiService.baseUrl}/wereda-mahberat/${approve ? 'approve' : 'reject'}',
              ),
              headers: {'Content-Type': 'application/json'},
              body: jsonEncode({
                'id': item['id'],
                'receiptType': type,
                'userId': u.id,
                'notes': notes,
              }),
            )
            .timeout(const Duration(seconds: 12));
      }

      if (!mounted) return;
      final ok = r.statusCode == 200;
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            ok
                ? (approve ? '✅ Approved successfully' : '❌ Rejected')
                : 'Action failed',
          ),
          backgroundColor: ok
              ? (approve ? Colors.green : Colors.orange)
              : Colors.red,
        ),
      );
      if (ok) _load();
    } catch (_) {
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Network error'),
          backgroundColor: Colors.red,
        ),
      );
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: widget.dark ? AppColors.darkBg : const Color(0xFFF0EFF8),
    appBar: AppBar(
      title: Row(
        children: [
          const Text(
            'Pending Approvals',
            style: TextStyle(fontWeight: FontWeight.w700),
          ),
          if (_items.isNotEmpty) ...[
            const SizedBox(width: 8),
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
              decoration: BoxDecoration(
                color: Colors.orange,
                borderRadius: BorderRadius.circular(20),
              ),
              child: Text(
                '${_items.length}',
                style: const TextStyle(
                  color: Colors.white,
                  fontSize: 11,
                  fontWeight: FontWeight.w700,
                ),
              ),
            ),
          ],
        ],
      ),
      backgroundColor: widget.dark ? AppColors.darkCard : Colors.white,
      elevation: 0,
      actions: [IconButton(icon: const Icon(Icons.refresh), onPressed: _load)],
    ),
    body: _loading
        ? const Center(child: CircularProgressIndicator())
        : _items.isEmpty
        ? _empty(
            'All caught up! No pending receipts.',
            Icons.check_circle_outline,
          )
        : RefreshIndicator(
            onRefresh: _load,
            child: ListView.builder(
              padding: const EdgeInsets.all(14),
              itemCount: _items.length,
              itemBuilder: (_, i) => _ReceiptCard(
                item: _items[i],
                dark: widget.dark,
                tp: widget.tp,
                showActions: true,
                onAction: (a, n) => _doAction(_items[i], a, n),
              ),
            ),
          ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// 3. APPROVED TAB
// ─────────────────────────────────────────────────────────────────────────────
class _ApprovedTab extends StatefulWidget {
  final ThemeProvider tp;
  final bool dark;
  const _ApprovedTab({required this.tp, required this.dark});
  @override
  State<_ApprovedTab> createState() => _ApprovedTabState();
}

class _ApprovedTabState extends State<_ApprovedTab> {
  List<dynamic> _items = [];
  bool _loading = true;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loading = false);
      return;
    }
    try {
      List<dynamic> items = [];
      // Try new endpoint first
      try {
        final r = await http
            .get(
              Uri.parse(
                '${ApiService.baseUrl}/wereda-mahberat/approved/${u.id}',
              ),
            )
            .timeout(const Duration(seconds: 8));
        if (r.statusCode == 200) items = jsonDecode(r.body) as List<dynamic>;
      } catch (_) {}

      if (items.isEmpty) {
        // Fallback: get all transport requests that are approved/paid
        final r = await http
            .get(
              Uri.parse(
                '${ApiService.transportApiBaseUrl}/requests?userId=${u.id}&role=WeredaMahberat',
              ),
            )
            .timeout(const Duration(seconds: 12));
        if (r.statusCode == 200) {
          final data = jsonDecode(r.body) as List<dynamic>;
          items = data
              .where((e) {
                final s = e['status']?.toString() ?? '';
                return [
                  'MahberatVerified',
                  'StaffApproved',
                  'Approved',
                  'Billed',
                  'Paid',
                  'Closed',
                ].contains(s);
              })
              .map(
                (e) => {
                  'id': e['id'],
                  'requestNumber': e['request_number'] ?? '—',
                  'receiptType': 'Transport',
                  'weredaName': e['pickup_location'] ?? '—',
                  'mahberatName': e['mahberat_user_name'] ?? '—',
                  'driverName': e['driver_name'] ?? '—',
                  'vehicleName': e['vehicle_plate'] ?? '',
                  'kilogram': e['actual_kilogram'] ?? 0,
                  'total': e['transport_cost'] ?? 0,
                  'date': e['requested_date'] != null
                      ? (e['requested_date'] as String).substring(0, 10)
                      : '—',
                  'status': e['status'] ?? '',
                  'notes': e['mahberat_verification_notes'] ?? '',
                  'imageUrl': e['receipt_photo_url'] ?? '',
                },
              )
              .toList();
        }
      }
      setState(() {
        _items = items;
        _loading = false;
      });
    } catch (_) {
      setState(() => _loading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final totalKg = _items.fold<double>(
      0,
      (s, e) => s + ((e['kilogram'] as num?)?.toDouble() ?? 0),
    );
    final totalAmt = _items.fold<double>(
      0,
      (s, e) => s + ((e['total'] as num?)?.toDouble() ?? 0),
    );
    return Scaffold(
      backgroundColor: widget.dark ? AppColors.darkBg : const Color(0xFFF0EFF8),
      appBar: AppBar(
        title: Row(
          children: [
            const Text(
              'Approved Receipts',
              style: TextStyle(fontWeight: FontWeight.w700),
            ),
            if (_items.isNotEmpty) ...[
              const SizedBox(width: 8),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
                decoration: BoxDecoration(
                  color: Colors.teal,
                  borderRadius: BorderRadius.circular(20),
                ),
                child: Text(
                  '${_items.length}',
                  style: const TextStyle(
                    color: Colors.white,
                    fontSize: 11,
                    fontWeight: FontWeight.w700,
                  ),
                ),
              ),
            ],
          ],
        ),
        backgroundColor: widget.dark ? AppColors.darkCard : Colors.white,
        elevation: 0,
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _load),
        ],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : _items.isEmpty
          ? _empty('No approved receipts yet', Icons.receipt_outlined)
          : RefreshIndicator(
              onRefresh: _load,
              child: Column(
                children: [
                  // Summary strip
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 12, 14, 0),
                    child: Container(
                      padding: const EdgeInsets.symmetric(
                        horizontal: 16,
                        vertical: 12,
                      ),
                      decoration: BoxDecoration(
                        color: Colors.teal.shade50,
                        borderRadius: BorderRadius.circular(14),
                        border: Border.all(color: Colors.teal.shade100),
                      ),
                      child: Row(
                        mainAxisAlignment: MainAxisAlignment.spaceAround,
                        children: [
                          _SumChip('Count', '${_items.length}', Colors.teal),
                          _SumChip(
                            'Total KG',
                            '${totalKg.toStringAsFixed(1)} kg',
                            Colors.green,
                          ),
                          _SumChip(
                            'Amount',
                            '${totalAmt.toStringAsFixed(0)} ETB',
                            Colors.indigo,
                          ),
                        ],
                      ),
                    ),
                  ),
                  Expanded(
                    child: ListView.builder(
                      padding: const EdgeInsets.all(14),
                      itemCount: _items.length,
                      itemBuilder: (_, i) => _ReceiptCard(
                        item: _items[i],
                        dark: widget.dark,
                        tp: widget.tp,
                        showActions: false,
                        onAction: (_, __) {},
                      ),
                    ),
                  ),
                ],
              ),
            ),
    );
  }
}

Widget _SumChip(String l, String v, Color c) => Column(
  children: [
    Text(
      v,
      style: TextStyle(fontWeight: FontWeight.w800, fontSize: 15, color: c),
    ),
    Text(l, style: const TextStyle(fontSize: 10, color: Colors.grey)),
  ],
);

// ─────────────────────────────────────────────────────────────────────────────
// 4. MORE TAB — grid of all other features
// ─────────────────────────────────────────────────────────────────────────────
class _MoreTab extends StatelessWidget {
  final ThemeProvider tp;
  final bool dark;
  const _MoreTab({required this.tp, required this.dark});

  @override
  Widget build(BuildContext context) {
    // More = items NOT already in bottom nav (Transport & Vehicles are direct tabs)
    final sections = [
      _MoreSection(
        'Monthly\nReceipt',
        Icons.receipt_long,
        Colors.pink,
        () => _push(context, _MonthlyPage(tp: tp, dark: dark)),
      ),
      _MoreSection(
        'Reports',
        Icons.bar_chart,
        Colors.cyan,
        () => _push(context, _ReportsPage(tp: tp, dark: dark)),
      ),
      _MoreSection(
        'Capital',
        Icons.account_balance,
        Colors.purple,
        () => _push(context, _CapitalPage(tp: tp, dark: dark)),
      ),
      _MoreSection(
        'Payroll\nReport',
        Icons.people,
        Colors.teal,
        () => _push(context, _PayrollPage(tp: tp, dark: dark)),
      ),
      _MoreSection(
        'Notifications',
        Icons.notifications,
        Colors.orange,
        () => Navigator.push(
          context,
          MaterialPageRoute(builder: (_) => const NotificationsScreen()),
        ),
      ),
      _MoreSection(
        'Profile',
        Icons.person,
        Colors.green,
        () => Navigator.push(
          context,
          MaterialPageRoute(builder: (_) => const ProfileScreen()),
        ),
      ),
      _MoreSection(
        'Settings',
        Icons.settings,
        Colors.grey,
        () => Navigator.push(
          context,
          MaterialPageRoute(builder: (_) => const SettingsScreen()),
        ),
      ),
    ];

    return Scaffold(
      backgroundColor: dark ? AppColors.darkBg : const Color(0xFFF0EFF8),
      body: CustomScrollView(
        slivers: [
          SliverToBoxAdapter(child: _buildHeader(context, tp, 'More Options')),
          SliverPadding(
            padding: const EdgeInsets.all(16),
            sliver: SliverGrid(
              gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
                crossAxisCount: 3,
                mainAxisSpacing: 12,
                crossAxisSpacing: 12,
                childAspectRatio: 1.0,
              ),
              delegate: SliverChildBuilderDelegate((ctx, i) {
                final s = sections[i];
                return GestureDetector(
                  onTap: s.onTap,
                  child: Container(
                    decoration: BoxDecoration(
                      color: dark ? AppColors.darkCard : Colors.white,
                      borderRadius: BorderRadius.circular(16),
                      boxShadow: [
                        BoxShadow(
                          color: Colors.black.withValues(alpha: 0.05),
                          blurRadius: 8,
                          offset: const Offset(0, 2),
                        ),
                      ],
                    ),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: [
                        Container(
                          width: 46,
                          height: 46,
                          decoration: BoxDecoration(
                            color: s.color.withValues(alpha: 0.12),
                            borderRadius: BorderRadius.circular(13),
                          ),
                          child: Icon(s.icon, color: s.color, size: 24),
                        ),
                        const SizedBox(height: 8),
                        Text(
                          s.label,
                          style: TextStyle(
                            fontSize: 12,
                            fontWeight: FontWeight.w600,
                            color: dark ? Colors.white : AppColors.textPrimary,
                          ),
                          textAlign: TextAlign.center,
                        ),
                      ],
                    ),
                  ),
                );
              }, childCount: sections.length),
            ),
          ),
          const SliverToBoxAdapter(child: SizedBox(height: 20)),
        ],
      ),
    );
  }

  void _push(BuildContext ctx, Widget page) =>
      Navigator.push(ctx, MaterialPageRoute(builder: (_) => page));
}

class _MoreSection {
  final String label;
  final IconData icon;
  final Color color;
  final VoidCallback onTap;
  const _MoreSection(this.label, this.icon, this.color, this.onTap);
}

// ─────────────────────────────────────────────────────────────────────────────
// DETAIL PAGES (pushed from More tab)
// ─────────────────────────────────────────────────────────────────────────────

// Transport Page
class _TransportTab extends StatefulWidget {
  final ThemeProvider tp;
  final bool dark;
  const _TransportTab({required this.tp, required this.dark});
  @override
  State<_TransportTab> createState() => _TransportTabState();
}

class _TransportTabState extends State<_TransportTab> {
  List<dynamic> _all = [];
  List<dynamic> _items = [];
  bool _loading = true;
  String _filter = 'All';
  String _search = '';
  Map<String, int> _stats = {};

  // Stats tabs matching web
  static const _tabs = ['All', 'Pending', 'Active', 'Receipt', 'Paid'];

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loading = false);
      return;
    }
    try {
      final r = await http
          .get(
            Uri.parse(
              '${ApiService.transportApiBaseUrl}/requests?userId=${u.id}&role=WeredaMahberat',
            ),
          )
          .timeout(const Duration(seconds: 12));
      final sr = await http
          .get(
            Uri.parse(
              '${ApiService.transportApiBaseUrl}/stats?userId=${u.id}&role=WeredaMahberat',
            ),
          )
          .timeout(const Duration(seconds: 10));
      if (r.statusCode == 200) {
        final data = (jsonDecode(r.body) as List<dynamic>)
            .map(
              (e) => {
                'id': e['id'],
                'requestNumber': e['request_number'] ?? '—',
                'pickup': e['pickup_location'] ?? '—',
                'destination': e['destination'] ?? '—',
                'driverName': e['driver_name'] ?? '—',
                'vehiclePlate': e['vehicle_plate'] ?? '',
                'kilogram': e['actual_kilogram'] ?? 0,
                'cost': e['transport_cost'] ?? 0,
                'status': e['status'] ?? '',
                'date': e['requested_date'] != null
                    ? (e['requested_date'] as String).substring(0, 10)
                    : '—',
                'imageUrl': e['receipt_photo_url'] ?? '',
              },
            )
            .toList();
        _all = data;

        if (sr.statusCode == 200) {
          final s = jsonDecode(sr.body) as Map<String, dynamic>;
          _stats = {
            'All': (s['total'] as num?)?.toInt() ?? 0,
            'Pending': (s['pending'] as num?)?.toInt() ?? 0,
            'Active':
                (((s['assigned'] as num?)?.toInt() ?? 0) +
                ((s['accepted'] as num?)?.toInt() ?? 0) +
                ((s['pickedUp'] as num?)?.toInt() ?? 0)),
            'Receipt': (s['receiptSubmitted'] as num?)?.toInt() ?? 0,
            'Paid': (s['paid'] as num?)?.toInt() ?? 0,
          };
        }
        _applyFilter();
      }
      setState(() => _loading = false);
    } catch (_) {
      setState(() => _loading = false);
    }
  }

  void _applyFilter() {
    var list = _all;
    if (_filter != 'All') {
      list = list.where((e) {
        final s = (e['status'] as String? ?? '').toLowerCase();
        switch (_filter) {
          case 'Pending':
            return s == 'pendingdispatcher';
          case 'Active':
            return [
              'driverassigned',
              'driveraccepted',
              'pickedup',
              'mahberatapprovedpickup',
            ].contains(s);
          case 'Receipt':
            return s == 'receiptsubmitted';
          case 'Paid':
            return s == 'paid' || s == 'closed';
          default:
            return true;
        }
      }).toList();
    }
    if (_search.isNotEmpty) {
      final q = _search.toLowerCase();
      list = list
          .where(
            (e) =>
                (e['requestNumber'] as String? ?? '').toLowerCase().contains(
                  q,
                ) ||
                (e['pickup'] as String? ?? '').toLowerCase().contains(q) ||
                (e['destination'] as String? ?? '').toLowerCase().contains(q) ||
                (e['driverName'] as String? ?? '').toLowerCase().contains(q),
          )
          .toList();
    }
    setState(() => _items = list);
  }

  Color _sc(String s) {
    switch (s.toLowerCase()) {
      case 'paid':
      case 'closed':
        return Colors.green;
      case 'staffapproved':
      case 'approved':
        return Colors.teal;
      case 'mahberatverified':
        return Colors.blue;
      case 'receiptsubmitted':
        return Colors.orange;
      case 'pickedup':
      case 'mahberatapprovedpickup':
        return Colors.purple;
      case 'pendingdispatcher':
        return Colors.grey;
      case 'driverassigned':
      case 'driveraccepted':
        return Colors.indigo;
      case 'rejected':
      case 'dispatcherrejected':
        return Colors.red;
      default:
        return Colors.grey;
    }
  }

  String _statusLabel(String s) {
    switch (s.toLowerCase()) {
      case 'pendingdispatcher':
        return 'Pending';
      case 'driverassigned':
        return 'Assigned';
      case 'driveraccepted':
        return 'Accepted';
      case 'pickedup':
        return 'Picked Up';
      case 'mahberatapprovedpickup':
        return 'Pickup OK';
      case 'receiptsubmitted':
        return 'Receipt';
      case 'mahberatverified':
        return 'Verified';
      case 'staffapproved':
        return 'Approved';
      case 'paid':
        return 'Paid';
      case 'dispatcherrejected':
        return 'Rejected';
      default:
        return s;
    }
  }

  void _showNewRequest() {
    final pickupC = TextEditingController();
    final destC = TextEditingController();
    final detailC = TextEditingController();
    final instrC = TextEditingController();
    final dateN = ValueNotifier<DateTime>(DateTime.now());
    final timeN = ValueNotifier<TimeOfDay>(TimeOfDay.now());

    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
      ),
      builder: (ctx) => StatefulBuilder(
        builder: (ctx2, setS) => Padding(
          padding: EdgeInsets.fromLTRB(
            20,
            20,
            20,
            MediaQuery.of(ctx2).viewInsets.bottom + 20,
          ),
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                // Header
                Container(
                  padding: const EdgeInsets.all(14),
                  decoration: BoxDecoration(
                    gradient: LinearGradient(
                      colors: [Colors.blue.shade700, Colors.blue.shade500],
                    ),
                    borderRadius: BorderRadius.circular(12),
                  ),
                  child: Row(
                    children: [
                      const Icon(
                        Icons.local_shipping,
                        color: Colors.white,
                        size: 20,
                      ),
                      const SizedBox(width: 10),
                      const Text(
                        'New Transport Request',
                        style: TextStyle(
                          color: Colors.white,
                          fontWeight: FontWeight.w700,
                          fontSize: 15,
                        ),
                      ),
                      const Spacer(),
                      GestureDetector(
                        onTap: () => Navigator.pop(ctx2),
                        child: const Icon(
                          Icons.close,
                          color: Colors.white70,
                          size: 20,
                        ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 16),
                // Row 1: Pickup + Destination
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          _lbl('Pickup Location *'),
                          _field(pickupC, 'Enter pickup address'),
                        ],
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          _lbl('Destination *'),
                          _field(destC, 'Enter destination'),
                        ],
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                // Row 2: Date + Time
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          _lbl('Requested Date *'),
                          GestureDetector(
                            onTap: () async {
                              final d = await showDatePicker(
                                context: ctx2,
                                initialDate: dateN.value,
                                firstDate: DateTime.now(),
                                lastDate: DateTime.now().add(
                                  const Duration(days: 365),
                                ),
                              );
                              if (d != null) {
                                dateN.value = d;
                                setS(() {});
                              }
                            },
                            child: Container(
                              padding: const EdgeInsets.symmetric(
                                horizontal: 12,
                                vertical: 12,
                              ),
                              decoration: BoxDecoration(
                                border: Border.all(color: Colors.grey.shade300),
                                borderRadius: BorderRadius.circular(10),
                                color: Colors.white,
                              ),
                              child: Row(
                                children: [
                                  Text(
                                    '${dateN.value.day.toString().padLeft(2, '0')}/${dateN.value.month.toString().padLeft(2, '0')}/${dateN.value.year}',
                                    style: const TextStyle(fontSize: 13),
                                  ),
                                  const Spacer(),
                                  const Icon(
                                    Icons.calendar_today,
                                    size: 16,
                                    color: Colors.grey,
                                  ),
                                ],
                              ),
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          _lbl('Requested Time'),
                          GestureDetector(
                            onTap: () async {
                              final t = await showTimePicker(
                                context: ctx2,
                                initialTime: timeN.value,
                              );
                              if (t != null) {
                                timeN.value = t;
                                setS(() {});
                              }
                            },
                            child: Container(
                              padding: const EdgeInsets.symmetric(
                                horizontal: 12,
                                vertical: 12,
                              ),
                              decoration: BoxDecoration(
                                border: Border.all(color: Colors.grey.shade300),
                                borderRadius: BorderRadius.circular(10),
                                color: Colors.white,
                              ),
                              child: Row(
                                children: [
                                  Text(
                                    '${timeN.value.hour.toString().padLeft(2, '0')}:${timeN.value.minute.toString().padLeft(2, '0')}',
                                    style: const TextStyle(fontSize: 13),
                                  ),
                                  const Spacer(),
                                  const Icon(
                                    Icons.access_time,
                                    size: 16,
                                    color: Colors.grey,
                                  ),
                                ],
                              ),
                            ),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                _lbl('Passenger / Item Details'),
                TextField(
                  controller: detailC,
                  maxLines: 3,
                  decoration: InputDecoration(
                    hintText: 'Who or what is being transported?',
                    hintStyle: const TextStyle(
                      fontSize: 12,
                      color: Colors.grey,
                    ),
                    border: OutlineInputBorder(
                      borderRadius: BorderRadius.circular(10),
                    ),
                    contentPadding: const EdgeInsets.all(12),
                  ),
                ),
                const SizedBox(height: 10),
                _lbl('Special Instructions'),
                TextField(
                  controller: instrC,
                  maxLines: 3,
                  decoration: InputDecoration(
                    hintText: 'Any special requirements...',
                    hintStyle: const TextStyle(
                      fontSize: 12,
                      color: Colors.grey,
                    ),
                    border: OutlineInputBorder(
                      borderRadius: BorderRadius.circular(10),
                    ),
                    contentPadding: const EdgeInsets.all(12),
                  ),
                ),
                const SizedBox(height: 18),
                Row(
                  children: [
                    Expanded(
                      child: OutlinedButton(
                        onPressed: () => Navigator.pop(ctx2),
                        style: OutlinedButton.styleFrom(
                          padding: const EdgeInsets.symmetric(vertical: 14),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(10),
                          ),
                        ),
                        child: const Text(
                          'Cancel',
                          style: TextStyle(fontWeight: FontWeight.w700),
                        ),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      flex: 2,
                      child: ElevatedButton.icon(
                        onPressed: () async {
                          if (pickupC.text.trim().isEmpty ||
                              destC.text.trim().isEmpty) {
                            ScaffoldMessenger.of(context).showSnackBar(
                              const SnackBar(
                                content: Text(
                                  'Pickup and destination are required',
                                ),
                                backgroundColor: Colors.red,
                              ),
                            );
                            return;
                          }
                          Navigator.pop(ctx2);
                          final u = Provider.of<AuthService>(
                            context,
                            listen: false,
                          ).currentUser;
                          if (u == null) return;
                          final d = dateN.value;
                          final t = timeN.value;
                          final r = await http.post(
                            Uri.parse(
                              '${ApiService.baseUrl}/wereda-mahberat/transport',
                            ),
                            headers: {'Content-Type': 'application/json'},
                            body: jsonEncode({
                              'userId': u.id,
                              'userName': u.name,
                              'pickupLocation': pickupC.text.trim(),
                              'destination': destC.text.trim(),
                              'passengerItemDetails': detailC.text.trim(),
                              'specialInstructions': instrC.text.trim(),
                              'requestedDate':
                                  '${d.year}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}',
                              'requestedTime':
                                  '${t.hour.toString().padLeft(2, '0')}:${t.minute.toString().padLeft(2, '0')}',
                            }),
                          );
                          if (!mounted) return;
                          final ok = r.statusCode == 200 || r.statusCode == 201;
                          ScaffoldMessenger.of(context).showSnackBar(
                            SnackBar(
                              content: Text(
                                ok
                                    ? '✅ Transport request created'
                                    : 'Failed — ${r.statusCode}',
                              ),
                              backgroundColor: ok ? Colors.green : Colors.red,
                            ),
                          );
                          if (ok) _load();
                        },
                        icon: const Icon(Icons.send, size: 16),
                        label: const Text(
                          'Submit Request',
                          style: TextStyle(fontWeight: FontWeight.w700),
                        ),
                        style: ElevatedButton.styleFrom(
                          backgroundColor: Colors.blue,
                          foregroundColor: Colors.white,
                          padding: const EdgeInsets.symmetric(vertical: 14),
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(10),
                          ),
                        ),
                      ),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final dark = widget.dark;
    final accent = widget.tp.accentColor;
    return Scaffold(
      backgroundColor: dark ? AppColors.darkBg : const Color(0xFFF0EFF8),
      appBar: AppBar(
        title: const Text(
          'Transport Requests',
          style: TextStyle(fontWeight: FontWeight.w700),
        ),
        backgroundColor: dark ? AppColors.darkCard : Colors.white,
        elevation: 0,
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _load),
          Padding(
            padding: const EdgeInsets.only(right: 8),
            child: ElevatedButton.icon(
              onPressed: _showNewRequest,
              icon: const Icon(Icons.add, size: 16),
              label: const Text(
                'New',
                style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700),
              ),
              style: ElevatedButton.styleFrom(
                backgroundColor: Colors.blue,
                foregroundColor: Colors.white,
                padding: const EdgeInsets.symmetric(
                  horizontal: 12,
                  vertical: 6,
                ),
                shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(20),
                ),
              ),
            ),
          ),
        ],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : Column(
              children: [
                // Status tabs
                Container(
                  color: dark ? AppColors.darkCard : Colors.white,
                  child: SingleChildScrollView(
                    scrollDirection: Axis.horizontal,
                    padding: const EdgeInsets.symmetric(
                      horizontal: 12,
                      vertical: 8,
                    ),
                    child: Row(
                      children: _tabs.map((t) {
                        final sel = _filter == t;
                        final count = _stats[t] ?? 0;
                        return GestureDetector(
                          onTap: () {
                            setState(() => _filter = t);
                            _applyFilter();
                          },
                          child: Container(
                            margin: const EdgeInsets.only(right: 8),
                            padding: const EdgeInsets.symmetric(
                              horizontal: 14,
                              vertical: 8,
                            ),
                            decoration: BoxDecoration(
                              color: sel ? accent : Colors.grey.shade100,
                              borderRadius: BorderRadius.circular(20),
                            ),
                            child: Row(
                              children: [
                                Text(
                                  t,
                                  style: TextStyle(
                                    fontSize: 12,
                                    fontWeight: FontWeight.w600,
                                    color: sel
                                        ? Colors.white
                                        : Colors.grey.shade700,
                                  ),
                                ),
                                if (count > 0) ...[
                                  const SizedBox(width: 6),
                                  Container(
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 6,
                                      vertical: 2,
                                    ),
                                    decoration: BoxDecoration(
                                      color: sel
                                          ? Colors.white.withValues(alpha: 0.3)
                                          : accent.withValues(alpha: 0.15),
                                      borderRadius: BorderRadius.circular(10),
                                    ),
                                    child: Text(
                                      '$count',
                                      style: TextStyle(
                                        fontSize: 10,
                                        fontWeight: FontWeight.w700,
                                        color: sel ? Colors.white : accent,
                                      ),
                                    ),
                                  ),
                                ],
                              ],
                            ),
                          ),
                        );
                      }).toList(),
                    ),
                  ),
                ),
                // Search
                Padding(
                  padding: const EdgeInsets.fromLTRB(12, 8, 12, 4),
                  child: TextField(
                    onChanged: (v) {
                      setState(() => _search = v);
                      _applyFilter();
                    },
                    decoration: InputDecoration(
                      hintText: 'Search request, route...',
                      hintStyle: const TextStyle(fontSize: 13),
                      prefixIcon: const Icon(Icons.search, size: 18),
                      border: OutlineInputBorder(
                        borderRadius: BorderRadius.circular(10),
                        borderSide: BorderSide(color: Colors.grey.shade200),
                      ),
                      contentPadding: const EdgeInsets.symmetric(vertical: 8),
                      filled: true,
                      fillColor: dark ? AppColors.darkCard : Colors.white,
                    ),
                  ),
                ),
                // List
                Expanded(
                  child: _items.isEmpty
                      ? _empty(
                          'No requests found',
                          Icons.local_shipping_outlined,
                        )
                      : RefreshIndicator(
                          onRefresh: _load,
                          child: ListView.builder(
                            padding: const EdgeInsets.all(12),
                            itemCount: _items.length,
                            itemBuilder: (_, i) {
                              final e = _items[i];
                              final status = e['status']?.toString() ?? '';
                              final c = _sc(status);
                              final kg =
                                  (e['kilogram'] as num?)?.toDouble() ?? 0;
                              final cost = (e['cost'] as num?)?.toDouble() ?? 0;
                              return Container(
                                margin: const EdgeInsets.only(bottom: 8),
                                decoration: BoxDecoration(
                                  color: dark
                                      ? AppColors.darkCard
                                      : Colors.white,
                                  borderRadius: BorderRadius.circular(12),
                                  border: Border(
                                    left: BorderSide(color: c, width: 4),
                                  ),
                                  boxShadow: [
                                    BoxShadow(
                                      color: Colors.black.withValues(
                                        alpha: 0.04,
                                      ),
                                      blurRadius: 5,
                                    ),
                                  ],
                                ),
                                child: Padding(
                                  padding: const EdgeInsets.all(12),
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      Row(
                                        children: [
                                          Expanded(
                                            child: Text(
                                              e['requestNumber']?.toString() ??
                                                  '—',
                                              style: TextStyle(
                                                fontWeight: FontWeight.w700,
                                                fontSize: 12,
                                                color: dark
                                                    ? Colors.white
                                                    : AppColors.textPrimary,
                                              ),
                                            ),
                                          ),
                                          Text(
                                            e['date']?.toString() ?? '',
                                            style: const TextStyle(
                                              fontSize: 10,
                                              color: Colors.grey,
                                            ),
                                          ),
                                          const SizedBox(width: 8),
                                          Container(
                                            padding: const EdgeInsets.symmetric(
                                              horizontal: 7,
                                              vertical: 2,
                                            ),
                                            decoration: BoxDecoration(
                                              color: c.withValues(alpha: 0.12),
                                              borderRadius:
                                                  BorderRadius.circular(10),
                                            ),
                                            child: Text(
                                              _statusLabel(status),
                                              style: TextStyle(
                                                fontSize: 9,
                                                fontWeight: FontWeight.w700,
                                                color: c,
                                              ),
                                            ),
                                          ),
                                        ],
                                      ),
                                      const SizedBox(height: 5),
                                      Row(
                                        children: [
                                          const Icon(
                                            Icons.arrow_forward,
                                            size: 12,
                                            color: Colors.grey,
                                          ),
                                          const SizedBox(width: 4),
                                          Expanded(
                                            child: Text(
                                              '${e['pickup'] ?? '—'} → ${e['destination'] ?? '—'}',
                                              style: const TextStyle(
                                                fontSize: 12,
                                                color: Colors.grey,
                                              ),
                                            ),
                                          ),
                                        ],
                                      ),
                                      const SizedBox(height: 4),
                                      Row(
                                        children: [
                                          const Icon(
                                            Icons.person_outline,
                                            size: 12,
                                            color: Colors.grey,
                                          ),
                                          const SizedBox(width: 4),
                                          Expanded(
                                            child: Text(
                                              e['driverName']?.toString() ??
                                                  '—',
                                              style: const TextStyle(
                                                fontSize: 11,
                                                color: Colors.grey,
                                              ),
                                            ),
                                          ),
                                          if (kg > 0)
                                            Text(
                                              '${kg.toStringAsFixed(0)} kg',
                                              style: TextStyle(
                                                fontSize: 11,
                                                fontWeight: FontWeight.w600,
                                                color: Colors.blue.shade700,
                                              ),
                                            ),
                                          if (cost > 0) ...[
                                            const SizedBox(width: 10),
                                            Text(
                                              'ETB ${cost.toStringAsFixed(0)}',
                                              style: TextStyle(
                                                fontSize: 11,
                                                fontWeight: FontWeight.w600,
                                                color: Colors.green.shade700,
                                              ),
                                            ),
                                          ],
                                        ],
                                      ),
                                    ],
                                  ),
                                ),
                              );
                            },
                          ),
                        ),
                ),
              ],
            ),
    );
  }
}

// Capital Page
class _CapitalPage extends StatefulWidget {
  final ThemeProvider tp;
  final bool dark;
  const _CapitalPage({required this.tp, required this.dark});
  @override
  State<_CapitalPage> createState() => _CapitalPageState();
}

class _CapitalPageState extends State<_CapitalPage> {
  Map<String, dynamic>? _data;
  bool _loading = true;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loading = false);
      return;
    }
    try {
      final r = await http
          .get(
            Uri.parse('${ApiService.baseUrl}/wereda-mahberat/capital/${u.id}'),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200)
        setState(() {
          _data = jsonDecode(r.body);
          _loading = false;
        });
      else
        setState(() => _loading = false);
    } catch (_) {
      setState(() => _loading = false);
    }
  }

  void _showAdd() {
    final typeN = ValueNotifier<String>('Income');
    final descC = TextEditingController(),
        amtC = TextEditingController(),
        catC = TextEditingController();
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
      ),
      builder: (ctx) => Padding(
        padding: EdgeInsets.fromLTRB(
          20,
          20,
          20,
          MediaQuery.of(ctx).viewInsets.bottom + 20,
        ),
        child: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text(
                'Add Transaction',
                style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16),
              ),
              const SizedBox(height: 14),
              ValueListenableBuilder<String>(
                valueListenable: typeN,
                builder: (_, v, __) => Row(
                  children: [
                    Expanded(
                      child: _segBtn(
                        'Income',
                        v == 'Income',
                        Colors.green,
                        () => typeN.value = 'Income',
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: _segBtn(
                        'Expense',
                        v == 'Expense',
                        Colors.red,
                        () => typeN.value = 'Expense',
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 10),
              _field(descC, 'Description *'),
              const SizedBox(height: 8),
              _field(amtC, 'Amount (ETB)', type: TextInputType.number),
              const SizedBox(height: 8),
              _field(catC, 'Category (optional)'),
              const SizedBox(height: 14),
              SizedBox(
                width: double.infinity,
                child: ElevatedButton(
                  onPressed: () async {
                    final amt = double.tryParse(amtC.text) ?? 0;
                    if (descC.text.isEmpty || amt <= 0) return;
                    Navigator.pop(ctx);
                    final u = Provider.of<AuthService>(
                      context,
                      listen: false,
                    ).currentUser;
                    if (u == null) return;
                    await http.post(
                      Uri.parse(
                        '${ApiService.baseUrl}/wereda-mahberat/capital',
                      ),
                      headers: {'Content-Type': 'application/json'},
                      body: jsonEncode({
                        'userId': u.id,
                        'transactionType': typeN.value,
                        'description': descC.text,
                        'amount': amt,
                        'category': catC.text,
                      }),
                    );
                    _load();
                  },
                  style: ElevatedButton.styleFrom(
                    backgroundColor: widget.tp.accentColor,
                    foregroundColor: Colors.white,
                    padding: const EdgeInsets.symmetric(vertical: 14),
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(10),
                    ),
                  ),
                  child: const Text(
                    'Add Transaction',
                    style: TextStyle(fontWeight: FontWeight.w700),
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final income = (_data?['totalIncome'] as num?)?.toDouble() ?? 0;
    final expense = (_data?['totalExpense'] as num?)?.toDouble() ?? 0;
    final balance = (_data?['balance'] as num?)?.toDouble() ?? 0;
    final txns = (_data?['transactions'] as List<dynamic>?) ?? [];
    return Scaffold(
      backgroundColor: widget.dark ? AppColors.darkBg : const Color(0xFFF0EFF8),
      appBar: AppBar(
        title: const Text(
          'Capital Ledger',
          style: TextStyle(fontWeight: FontWeight.w700),
        ),
        backgroundColor: widget.dark ? AppColors.darkCard : Colors.white,
        elevation: 0,
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _load),
        ],
      ),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: _showAdd,
        icon: const Icon(Icons.add),
        label: const Text('Add'),
        backgroundColor: widget.tp.accentColor,
        foregroundColor: Colors.white,
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : RefreshIndicator(
              onRefresh: _load,
              child: ListView(
                padding: const EdgeInsets.all(14),
                children: [
                  Row(
                    children: [
                      Expanded(
                        child: _kpi(
                          'Income',
                          income.toStringAsFixed(0),
                          Icons.arrow_upward,
                          Colors.green,
                          widget.dark,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: _kpi(
                          'Expense',
                          expense.toStringAsFixed(0),
                          Icons.arrow_downward,
                          Colors.red,
                          widget.dark,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  _kpi(
                    'Balance',
                    '${balance >= 0 ? '' : '-'}${balance.abs().toStringAsFixed(0)} ETB',
                    Icons.account_balance_wallet,
                    balance >= 0 ? Colors.teal : Colors.red,
                    widget.dark,
                  ),
                  const SizedBox(height: 16),
                  if (txns.isEmpty)
                    _empty('No transactions', Icons.account_balance_outlined)
                  else
                    ...txns.map((t) {
                      final type = (t['transactionType'] ?? '')
                          .toString()
                          .toLowerCase();
                      final c = type == 'income' ? Colors.green : Colors.red;
                      return Container(
                        margin: const EdgeInsets.only(bottom: 8),
                        decoration: BoxDecoration(
                          color: widget.dark
                              ? AppColors.darkCard
                              : Colors.white,
                          borderRadius: BorderRadius.circular(12),
                          border: Border(left: BorderSide(color: c, width: 3)),
                        ),
                        child: ListTile(
                          leading: Container(
                            width: 36,
                            height: 36,
                            decoration: BoxDecoration(
                              color: c.withValues(alpha: 0.12),
                              borderRadius: BorderRadius.circular(9),
                            ),
                            child: Icon(
                              type == 'income'
                                  ? Icons.arrow_upward
                                  : Icons.arrow_downward,
                              color: c,
                              size: 18,
                            ),
                          ),
                          title: Text(
                            t['description']?.toString() ?? '—',
                            style: TextStyle(
                              fontWeight: FontWeight.w600,
                              fontSize: 13,
                              color: widget.dark
                                  ? Colors.white
                                  : AppColors.textPrimary,
                            ),
                          ),
                          subtitle: Text(
                            '${t['category'] ?? ''}  ${t['date'] ?? ''}',
                            style: const TextStyle(
                              fontSize: 11,
                              color: Colors.grey,
                            ),
                          ),
                          trailing: Text(
                            '${type == 'income' ? '+' : '-'}${(t['amount'] as num?)?.toStringAsFixed(0) ?? '0'}',
                            style: TextStyle(
                              fontWeight: FontWeight.w700,
                              fontSize: 14,
                              color: c,
                            ),
                          ),
                        ),
                      );
                    }),
                  const SizedBox(height: 80),
                ],
              ),
            ),
    );
  }
}

// Monthly Page
class _MonthlyPage extends StatefulWidget {
  final ThemeProvider tp;
  final bool dark;
  const _MonthlyPage({required this.tp, required this.dark});
  @override
  State<_MonthlyPage> createState() => _MonthlyPageState();
}

class _MonthlyPageState extends State<_MonthlyPage> {
  List<dynamic> _items = [];
  bool _loading = true;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loading = false);
      return;
    }
    try {
      final r = await http
          .get(
            Uri.parse(
              '${ApiService.baseUrl}/wereda-mahberat/monthly-receipts/${u.id}',
            ),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200)
        setState(() {
          _items = jsonDecode(r.body);
          _loading = false;
        });
      else
        setState(() => _loading = false);
    } catch (_) {
      setState(() => _loading = false);
    }
  }

  void _showAdd() {
    final rnC = TextEditingController(),
        totC = TextEditingController(),
        paidC = TextEditingController();
    final months = [
      'January',
      'February',
      'March',
      'April',
      'May',
      'June',
      'July',
      'August',
      'September',
      'October',
      'November',
      'December',
    ];
    final mN = ValueNotifier<String>(months[DateTime.now().month - 1]);
    final yN = ValueNotifier<int>(DateTime.now().year);
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
      ),
      builder: (ctx) => Padding(
        padding: EdgeInsets.fromLTRB(
          20,
          20,
          20,
          MediaQuery.of(ctx).viewInsets.bottom + 20,
        ),
        child: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text(
                'Add Monthly Receipt',
                style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16),
              ),
              const SizedBox(height: 14),
              _field(rnC, 'Receipt Number *'),
              const SizedBox(height: 8),
              Row(
                children: [
                  Expanded(
                    child: ValueListenableBuilder<String>(
                      valueListenable: mN,
                      builder: (_, v, __) => DropdownButtonFormField<String>(
                        value: v,
                        onChanged: (m) => mN.value = m!,
                        decoration: const InputDecoration(
                          labelText: 'Month',
                          border: OutlineInputBorder(),
                          contentPadding: EdgeInsets.symmetric(
                            horizontal: 12,
                            vertical: 10,
                          ),
                        ),
                        items: months
                            .map(
                              (m) => DropdownMenuItem(
                                value: m,
                                child: Text(
                                  m,
                                  style: const TextStyle(fontSize: 12),
                                ),
                              ),
                            )
                            .toList(),
                      ),
                    ),
                  ),
                  const SizedBox(width: 8),
                  Expanded(
                    child: ValueListenableBuilder<int>(
                      valueListenable: yN,
                      builder: (_, v, __) => DropdownButtonFormField<int>(
                        value: v,
                        onChanged: (y) => yN.value = y!,
                        decoration: const InputDecoration(
                          labelText: 'Year',
                          border: OutlineInputBorder(),
                          contentPadding: EdgeInsets.symmetric(
                            horizontal: 12,
                            vertical: 10,
                          ),
                        ),
                        items: List.generate(5, (i) => DateTime.now().year - i)
                            .map(
                              (y) =>
                                  DropdownMenuItem(value: y, child: Text('$y')),
                            )
                            .toList(),
                      ),
                    ),
                  ),
                ],
              ),
              const SizedBox(height: 8),
              _field(totC, 'Total Amount (ETB)', type: TextInputType.number),
              const SizedBox(height: 8),
              _field(paidC, 'Paid Amount (ETB)', type: TextInputType.number),
              const SizedBox(height: 14),
              SizedBox(
                width: double.infinity,
                child: ElevatedButton(
                  onPressed: () async {
                    if (rnC.text.isEmpty) return;
                    Navigator.pop(ctx);
                    final u = Provider.of<AuthService>(
                      context,
                      listen: false,
                    ).currentUser;
                    if (u == null) return;
                    await http.post(
                      Uri.parse(
                        '${ApiService.baseUrl}/wereda-mahberat/monthly-receipts',
                      ),
                      headers: {'Content-Type': 'application/json'},
                      body: jsonEncode({
                        'userId': u.id,
                        'receiptNumber': rnC.text,
                        'month': mN.value,
                        'year': yN.value,
                        'totalAmount': double.tryParse(totC.text) ?? 0,
                        'paidAmount': double.tryParse(paidC.text) ?? 0,
                      }),
                    );
                    _load();
                  },
                  style: ElevatedButton.styleFrom(
                    backgroundColor: widget.tp.accentColor,
                    foregroundColor: Colors.white,
                    padding: const EdgeInsets.symmetric(vertical: 14),
                    shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(10),
                    ),
                  ),
                  child: const Text(
                    'Add Receipt',
                    style: TextStyle(fontWeight: FontWeight.w700),
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  Future<void> _approve(int id) async {
    await http.post(
      Uri.parse(
        '${ApiService.baseUrl}/wereda-mahberat/monthly-receipts/$id/approve',
      ),
    );
    _load();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: widget.dark ? AppColors.darkBg : const Color(0xFFF0EFF8),
    appBar: AppBar(
      title: Text(
        'Monthly Receipts (${_items.length})',
        style: const TextStyle(fontWeight: FontWeight.w700),
      ),
      backgroundColor: widget.dark ? AppColors.darkCard : Colors.white,
      elevation: 0,
      actions: [IconButton(icon: const Icon(Icons.refresh), onPressed: _load)],
    ),
    floatingActionButton: FloatingActionButton.extended(
      onPressed: _showAdd,
      icon: const Icon(Icons.add),
      label: const Text('Add'),
      backgroundColor: widget.tp.accentColor,
      foregroundColor: Colors.white,
    ),
    body: _loading
        ? const Center(child: CircularProgressIndicator())
        : _items.isEmpty
        ? _empty('No monthly receipts', Icons.receipt_outlined)
        : RefreshIndicator(
            onRefresh: _load,
            child: ListView.builder(
              padding: const EdgeInsets.fromLTRB(14, 14, 14, 80),
              itemCount: _items.length,
              itemBuilder: (_, i) {
                final e = _items[i];
                final status = e['status']?.toString() ?? 'Pending';
                final sc = status == 'Paid'
                    ? Colors.green
                    : status.contains('Approved')
                    ? Colors.teal
                    : Colors.orange;
                return Container(
                  margin: const EdgeInsets.only(bottom: 10),
                  decoration: BoxDecoration(
                    color: widget.dark ? AppColors.darkCard : Colors.white,
                    borderRadius: BorderRadius.circular(14),
                    boxShadow: [
                      BoxShadow(
                        color: Colors.black.withValues(alpha: 0.04),
                        blurRadius: 6,
                      ),
                    ],
                  ),
                  child: Padding(
                    padding: const EdgeInsets.all(14),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          children: [
                            Expanded(
                              child: Text(
                                e['receiptNumber']?.toString() ?? '—',
                                style: TextStyle(
                                  fontWeight: FontWeight.w700,
                                  fontSize: 13,
                                  color: widget.dark
                                      ? Colors.white
                                      : AppColors.textPrimary,
                                ),
                              ),
                            ),
                            Container(
                              padding: const EdgeInsets.symmetric(
                                horizontal: 8,
                                vertical: 3,
                              ),
                              decoration: BoxDecoration(
                                color: sc.withValues(alpha: 0.12),
                                borderRadius: BorderRadius.circular(20),
                              ),
                              child: Text(
                                status,
                                style: TextStyle(
                                  fontSize: 10,
                                  fontWeight: FontWeight.w700,
                                  color: sc,
                                ),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 6),
                        Text(
                          '${e['month'] ?? '—'} ${e['year'] ?? ''}',
                          style: const TextStyle(
                            fontSize: 12,
                            color: Colors.grey,
                          ),
                        ),
                        const SizedBox(height: 4),
                        Row(
                          children: [
                            Text(
                              'Total: ${(e['totalAmount'] as num?)?.toStringAsFixed(0) ?? '0'} ETB',
                              style: const TextStyle(
                                fontSize: 12,
                                color: Colors.grey,
                              ),
                            ),
                            const SizedBox(width: 10),
                            Text(
                              'Paid: ${(e['paidAmount'] as num?)?.toStringAsFixed(0) ?? '0'} ETB',
                              style: TextStyle(
                                fontSize: 12,
                                color: Colors.green.shade700,
                              ),
                            ),
                          ],
                        ),
                        if (status == 'Pending') ...[
                          const SizedBox(height: 10),
                          SizedBox(
                            width: double.infinity,
                            child: OutlinedButton.icon(
                              onPressed: () => _approve(e['id']),
                              icon: const Icon(Icons.check, size: 15),
                              label: const Text('Level-1 Approve'),
                              style: OutlinedButton.styleFrom(
                                foregroundColor: Colors.teal,
                                side: const BorderSide(color: Colors.teal),
                                padding: const EdgeInsets.symmetric(
                                  vertical: 8,
                                ),
                                shape: RoundedRectangleBorder(
                                  borderRadius: BorderRadius.circular(8),
                                ),
                              ),
                            ),
                          ),
                        ],
                      ],
                    ),
                  ),
                );
              },
            ),
          ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Vehicles Page
// ─────────────────────────────────────────────────────────────────────────────
class _VehiclesTab extends StatefulWidget {
  final ThemeProvider tp;
  final bool dark;
  const _VehiclesTab({required this.tp, required this.dark});
  @override
  State<_VehiclesTab> createState() => _VehiclesTabState();
}

class _VehiclesTabState extends State<_VehiclesTab> {
  List<dynamic> _items = [];
  bool _loading = true;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loading = false);
      return;
    }
    try {
      final r = await http
          .get(
            Uri.parse('${ApiService.baseUrl}/wereda-mahberat/vehicles/${u.id}'),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200)
        setState(() {
          _items = jsonDecode(r.body);
          _loading = false;
        });
      else
        setState(() => _loading = false);
    } catch (_) {
      setState(() => _loading = false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    backgroundColor: widget.dark ? AppColors.darkBg : const Color(0xFFF0EFF8),
    appBar: AppBar(
      title: Text(
        'Vehicles (${_items.length})',
        style: const TextStyle(fontWeight: FontWeight.w700),
      ),
      backgroundColor: widget.dark ? AppColors.darkCard : Colors.white,
      elevation: 0,
      actions: [IconButton(icon: const Icon(Icons.refresh), onPressed: _load)],
    ),
    body: _loading
        ? const Center(child: CircularProgressIndicator())
        : _items.isEmpty
        ? _empty('No vehicles', Icons.directions_car_outlined)
        : RefreshIndicator(
            onRefresh: _load,
            child: ListView.builder(
              padding: const EdgeInsets.all(14),
              itemCount: _items.length,
              itemBuilder: (_, i) {
                final e = _items[i];
                final status = e['status']?.toString() ?? '';
                final sc = status == 'Available'
                    ? Colors.green
                    : status == 'Assigned'
                    ? Colors.blue
                    : status == 'Maintenance'
                    ? Colors.red
                    : Colors.grey;
                return Container(
                  margin: const EdgeInsets.only(bottom: 10),
                  decoration: BoxDecoration(
                    color: widget.dark ? AppColors.darkCard : Colors.white,
                    borderRadius: BorderRadius.circular(14),
                    border: Border(left: BorderSide(color: sc, width: 4)),
                    boxShadow: [
                      BoxShadow(
                        color: Colors.black.withValues(alpha: 0.04),
                        blurRadius: 6,
                      ),
                    ],
                  ),
                  child: Padding(
                    padding: const EdgeInsets.all(14),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          children: [
                            Expanded(
                              child: Text(
                                e['plateNumber']?.toString() ?? '—',
                                style: TextStyle(
                                  fontWeight: FontWeight.w700,
                                  fontSize: 14,
                                  color: widget.dark
                                      ? Colors.white
                                      : AppColors.textPrimary,
                                ),
                              ),
                            ),
                            Container(
                              padding: const EdgeInsets.symmetric(
                                horizontal: 8,
                                vertical: 3,
                              ),
                              decoration: BoxDecoration(
                                color: sc.withValues(alpha: 0.12),
                                borderRadius: BorderRadius.circular(20),
                              ),
                              child: Text(
                                status,
                                style: TextStyle(
                                  fontSize: 10,
                                  fontWeight: FontWeight.w700,
                                  color: sc,
                                ),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 6),
                        Row(
                          children: [
                            _irow(
                              Icons.directions_car,
                              '${e['vehicleType'] ?? '—'}  •  ${e['model'] ?? '—'}',
                            ),
                          ],
                        ),
                        if ((e['driverName']?.toString() ?? '').isNotEmpty)
                          _irow(
                            Icons.person_outline,
                            'Driver: ${e['driverName']}',
                          ),
                        if ((e['category']?.toString() ?? '').isNotEmpty)
                          _irow(
                            Icons.category_outlined,
                            e['category'].toString(),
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

// ─────────────────────────────────────────────────────────────────────────────
// Payroll Page
// ─────────────────────────────────────────────────────────────────────────────
class _PayrollPage extends StatefulWidget {
  final ThemeProvider tp;
  final bool dark;
  const _PayrollPage({required this.tp, required this.dark});
  @override
  State<_PayrollPage> createState() => _PayrollPageState();
}

class _PayrollPageState extends State<_PayrollPage> {
  List<dynamic> _items = [];
  bool _loading = true;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loading = false);
      return;
    }
    try {
      final r = await http
          .get(
            Uri.parse('${ApiService.baseUrl}/wereda-mahberat/payroll/${u.id}'),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200)
        setState(() {
          _items = jsonDecode(r.body);
          _loading = false;
        });
      else
        setState(() => _loading = false);
    } catch (_) {
      setState(() => _loading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final totalNet = _items.fold<double>(
      0,
      (s, e) => s + ((e['netSalary'] as num?)?.toDouble() ?? 0),
    );
    final paidCount = _items
        .where((e) => (e['status']?.toString() ?? '').toLowerCase() == 'paid')
        .length;
    return Scaffold(
      backgroundColor: widget.dark ? AppColors.darkBg : const Color(0xFFF0EFF8),
      appBar: AppBar(
        title: Text(
          'Payroll Report (${_items.length})',
          style: const TextStyle(fontWeight: FontWeight.w700),
        ),
        backgroundColor: widget.dark ? AppColors.darkCard : Colors.white,
        elevation: 0,
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _load),
        ],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : _items.isEmpty
          ? _empty('No payroll records', Icons.people_outline)
          : RefreshIndicator(
              onRefresh: _load,
              child: Column(
                children: [
                  // Summary
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 12, 14, 0),
                    child: Row(
                      children: [
                        Expanded(
                          child: _kpi(
                            'Total Payroll',
                            '${totalNet.toStringAsFixed(0)} ETB',
                            Icons.payments,
                            widget.tp.accentColor,
                            widget.dark,
                          ),
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: _kpi(
                            'Paid',
                            '$paidCount / ${_items.length}',
                            Icons.check_circle,
                            Colors.green,
                            widget.dark,
                          ),
                        ),
                      ],
                    ),
                  ),
                  Expanded(
                    child: ListView.builder(
                      padding: const EdgeInsets.all(14),
                      itemCount: _items.length,
                      itemBuilder: (_, i) {
                        final e = _items[i];
                        final status = e['status']?.toString() ?? 'Pending';
                        final sc = status == 'Paid'
                            ? Colors.green
                            : Colors.orange;
                        return Container(
                          margin: const EdgeInsets.only(bottom: 10),
                          decoration: BoxDecoration(
                            color: widget.dark
                                ? AppColors.darkCard
                                : Colors.white,
                            borderRadius: BorderRadius.circular(14),
                            border: Border(
                              left: BorderSide(color: sc, width: 4),
                            ),
                            boxShadow: [
                              BoxShadow(
                                color: Colors.black.withValues(alpha: 0.04),
                                blurRadius: 6,
                              ),
                            ],
                          ),
                          child: Padding(
                            padding: const EdgeInsets.all(14),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.start,
                              children: [
                                Row(
                                  children: [
                                    Expanded(
                                      child: Text(
                                        e['employeeName']?.toString() ?? '—',
                                        style: TextStyle(
                                          fontWeight: FontWeight.w700,
                                          fontSize: 13,
                                          color: widget.dark
                                              ? Colors.white
                                              : AppColors.textPrimary,
                                        ),
                                      ),
                                    ),
                                    Container(
                                      padding: const EdgeInsets.symmetric(
                                        horizontal: 8,
                                        vertical: 3,
                                      ),
                                      decoration: BoxDecoration(
                                        color: sc.withValues(alpha: 0.12),
                                        borderRadius: BorderRadius.circular(20),
                                      ),
                                      child: Text(
                                        status,
                                        style: TextStyle(
                                          fontSize: 10,
                                          fontWeight: FontWeight.w700,
                                          color: sc,
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                                const SizedBox(height: 6),
                                _irow(
                                  Icons.badge_outlined,
                                  '${e['employeeCode'] ?? '—'}  •  ${e['department'] ?? '—'}',
                                ),
                                _irow(
                                  Icons.calendar_today_outlined,
                                  '${e['month'] ?? '—'} ${e['year'] ?? ''}',
                                ),
                                const SizedBox(height: 4),
                                Row(
                                  children: [
                                    Expanded(
                                      child: _irow(
                                        Icons.payments,
                                        'Basic: ${(e['basicSalary'] as num?)?.toStringAsFixed(0) ?? '0'} ETB',
                                      ),
                                    ),
                                    Expanded(
                                      child: _irow(
                                        Icons.check_circle_outline,
                                        'Net: ${(e['netSalary'] as num?)?.toStringAsFixed(0) ?? '0'} ETB',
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
                ],
              ),
            ),
    );
  }
}

// Reports Page
class _ReportsPage extends StatefulWidget {
  final ThemeProvider tp;
  final bool dark;
  const _ReportsPage({required this.tp, required this.dark});
  @override
  State<_ReportsPage> createState() => _ReportsPageState();
}

class _ReportsPageState extends State<_ReportsPage> {
  Map<String, dynamic>? _d;
  bool _loading = true;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loading = false);
      return;
    }
    try {
      final r = await http
          .get(
            Uri.parse('${ApiService.baseUrl}/wereda-mahberat/reports/${u.id}'),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200)
        setState(() {
          _d = jsonDecode(r.body);
          _loading = false;
        });
      else
        setState(() => _loading = false);
    } catch (_) {
      setState(() => _loading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final rec = (_d?['receipts'] as Map?)?.cast<String, dynamic>() ?? {};
    final tr = (_d?['transport'] as Map?)?.cast<String, dynamic>() ?? {};
    final trend = (_d?['trend'] as List<dynamic>?) ?? [];
    return Scaffold(
      backgroundColor: widget.dark ? AppColors.darkBg : const Color(0xFFF0EFF8),
      appBar: AppBar(
        title: const Text(
          'Reports & Analytics',
          style: TextStyle(fontWeight: FontWeight.w700),
        ),
        backgroundColor: widget.dark ? AppColors.darkCard : Colors.white,
        elevation: 0,
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _load),
        ],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : RefreshIndicator(
              onRefresh: _load,
              child: ListView(
                padding: const EdgeInsets.all(14),
                children: [
                  _secTitle('Receipts', widget.dark),
                  const SizedBox(height: 8),
                  Row(
                    children: [
                      Expanded(
                        child: _kpi(
                          'Total',
                          '${rec['total'] ?? 0}',
                          Icons.receipt_long,
                          widget.tp.accentColor,
                          widget.dark,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: _kpi(
                          'Pending',
                          '${rec['pending'] ?? 0}',
                          Icons.pending,
                          Colors.orange,
                          widget.dark,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      Expanded(
                        child: _kpi(
                          'Approved',
                          '${rec['approved'] ?? 0}',
                          Icons.check_circle,
                          Colors.teal,
                          widget.dark,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: _kpi(
                          'Paid',
                          '${rec['paid'] ?? 0}',
                          Icons.payments,
                          Colors.green,
                          widget.dark,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      Expanded(
                        child: _kpi(
                          'Total KG',
                          '${(rec['totalKg'] as num?)?.toStringAsFixed(1) ?? 0} kg',
                          Icons.scale,
                          Colors.blue,
                          widget.dark,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: _kpi(
                          'Amount',
                          '${(rec['totalAmount'] as num?)?.toStringAsFixed(0) ?? 0} ETB',
                          Icons.monetization_on,
                          Colors.purple,
                          widget.dark,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 20),
                  _secTitle('Transport', widget.dark),
                  const SizedBox(height: 8),
                  Row(
                    children: [
                      Expanded(
                        child: _kpi(
                          'Total',
                          '${tr['total'] ?? 0}',
                          Icons.local_shipping,
                          Colors.orange,
                          widget.dark,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: _kpi(
                          'Paid',
                          '${tr['paid'] ?? 0}',
                          Icons.check,
                          Colors.green,
                          widget.dark,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      Expanded(
                        child: _kpi(
                          'KG',
                          '${(tr['totalKg'] as num?)?.toStringAsFixed(1) ?? 0} kg',
                          Icons.scale,
                          Colors.blue,
                          widget.dark,
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: _kpi(
                          'Cost',
                          '${(tr['totalCost'] as num?)?.toStringAsFixed(0) ?? 0} ETB',
                          Icons.monetization_on,
                          Colors.teal,
                          widget.dark,
                        ),
                      ),
                    ],
                  ),
                  if (trend.isNotEmpty) ...[
                    const SizedBox(height: 20),
                    _secTitle('Monthly Trend (Last 6 months)', widget.dark),
                    const SizedBox(height: 8),
                    Container(
                      padding: const EdgeInsets.all(14),
                      decoration: BoxDecoration(
                        color: widget.dark ? AppColors.darkCard : Colors.white,
                        borderRadius: BorderRadius.circular(14),
                        boxShadow: [
                          BoxShadow(
                            color: Colors.black.withValues(alpha: 0.04),
                            blurRadius: 6,
                          ),
                        ],
                      ),
                      child: Column(
                        children: trend.map((t) {
                          final kg = (t['kg'] as num?)?.toDouble() ?? 0;
                          final maxKg = trend.fold<double>(
                            0,
                            (m, e) => ((e['kg'] as num?)?.toDouble() ?? 0) > m
                                ? (e['kg'] as num).toDouble()
                                : m,
                          );
                          return Padding(
                            padding: const EdgeInsets.symmetric(vertical: 5),
                            child: Row(
                              children: [
                                SizedBox(
                                  width: 60,
                                  child: Text(
                                    t['month']?.toString() ?? '',
                                    style: const TextStyle(
                                      fontSize: 11,
                                      color: Colors.grey,
                                    ),
                                  ),
                                ),
                                Expanded(
                                  child: Stack(
                                    children: [
                                      Container(
                                        height: 14,
                                        decoration: BoxDecoration(
                                          color: Colors.grey.shade200,
                                          borderRadius: BorderRadius.circular(
                                            7,
                                          ),
                                        ),
                                      ),
                                      FractionallySizedBox(
                                        widthFactor: maxKg > 0
                                            ? (kg / maxKg).clamp(0.0, 1.0)
                                            : 0,
                                        child: Container(
                                          height: 14,
                                          decoration: BoxDecoration(
                                            color: widget.tp.accentColor,
                                            borderRadius: BorderRadius.circular(
                                              7,
                                            ),
                                          ),
                                        ),
                                      ),
                                    ],
                                  ),
                                ),
                                const SizedBox(width: 8),
                                SizedBox(
                                  width: 60,
                                  child: Text(
                                    '${kg.toStringAsFixed(0)} kg',
                                    style: const TextStyle(
                                      fontSize: 11,
                                      fontWeight: FontWeight.w600,
                                    ),
                                    textAlign: TextAlign.right,
                                  ),
                                ),
                              ],
                            ),
                          );
                        }).toList(),
                      ),
                    ),
                  ],
                  const SizedBox(height: 80),
                ],
              ),
            ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// RECEIPT CARD — shared by Pending + Approved
// ─────────────────────────────────────────────────────────────────────────────
class _ReceiptCard extends StatelessWidget {
  final dynamic item;
  final bool dark, showActions;
  final ThemeProvider tp;
  final void Function(bool, String) onAction;
  const _ReceiptCard({
    required this.item,
    required this.dark,
    required this.tp,
    required this.showActions,
    required this.onAction,
  });

  Color _typeColor(String t) {
    switch (t.toLowerCase()) {
      case 'transport':
        return Colors.blue;
      case 'outsource':
        return Colors.purple;
      case 'mahberat':
        return Colors.teal;
      default:
        return Colors.grey;
    }
  }

  @override
  Widget build(BuildContext context) {
    final type = item['receiptType']?.toString() ?? '';
    final color = _typeColor(type);
    final kg = (item['kilogram'] as num?)?.toStringAsFixed(1) ?? '0';
    final status = item['status']?.toString() ?? '';
    final imgUrl = item['imageUrl']?.toString() ?? '';
    final photos = ApiService.parseImageUrls(imgUrl);

    return Container(
      margin: const EdgeInsets.only(bottom: 12),
      decoration: BoxDecoration(
        color: dark ? AppColors.darkCard : Colors.white,
        borderRadius: BorderRadius.circular(16),
        boxShadow: [
          BoxShadow(
            color: Colors.black.withValues(alpha: 0.05),
            blurRadius: 8,
            offset: const Offset(0, 2),
          ),
        ],
        border: Border(left: BorderSide(color: color, width: 4)),
      ),
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 8,
                    vertical: 3,
                  ),
                  decoration: BoxDecoration(
                    color: color.withValues(alpha: 0.12),
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: Text(
                    type.toUpperCase(),
                    style: TextStyle(
                      fontSize: 10,
                      fontWeight: FontWeight.w700,
                      color: color,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    item['requestNumber']?.toString() ?? '—',
                    style: TextStyle(
                      fontWeight: FontWeight.w700,
                      fontSize: 13,
                      color: dark ? Colors.white : AppColors.textPrimary,
                    ),
                  ),
                ),
                Text(
                  item['date']?.toString() ?? '',
                  style: const TextStyle(fontSize: 11, color: Colors.grey),
                ),
              ],
            ),
            const SizedBox(height: 8),
            _irow(
              Icons.location_on_outlined,
              item['weredaName']?.toString() ?? '—',
            ),
            _irow(
              Icons.groups_outlined,
              item['mahberatName']?.toString() ?? '—',
            ),
            _irow(
              Icons.person_outline,
              '${item['driverName'] ?? '—'}  •  ${item['vehicleName'] ?? ''}',
            ),
            _irow(Icons.scale_rounded, '$kg kg'),
            if (status.isNotEmpty)
              _irow(
                Icons.info_outline,
                status,
                color: status.toLowerCase().contains('reject')
                    ? Colors.red
                    : Colors.grey,
              ),
            if ((item['notes']?.toString() ?? '').isNotEmpty)
              _irow(Icons.notes_outlined, item['notes'].toString()),
            // Receipt image(s)
            if (photos.isNotEmpty) ...[
              const SizedBox(height: 10),
              SizedBox(
                height: 130,
                child: ListView.separated(
                  scrollDirection: Axis.horizontal,
                  itemCount: photos.length,
                  separatorBuilder: (_, _) => const SizedBox(width: 8),
                  itemBuilder: (_, idx) => GestureDetector(
                    onTap: () => showDialog(
                      context: context,
                      builder: (_) => Dialog(
                        backgroundColor: Colors.black,
                        insetPadding: const EdgeInsets.all(12),
                        child: Stack(
                          alignment: Alignment.center,
                          children: [
                            InteractiveViewer(
                              maxScale: 4.0,
                              child: SafeNetworkImage(
                                imageUrl: photos[idx],
                                fit: BoxFit.contain,
                              ),
                            ),
                            Positioned(
                              top: 6,
                              right: 6,
                              child: IconButton(
                                icon: const Icon(Icons.close, color: Colors.white),
                                onPressed: () => Navigator.pop(context),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    child: ClipRRect(
                      borderRadius: BorderRadius.circular(10),
                      child: SafeNetworkImage(
                        imageUrl: photos[idx],
                        height: 130,
                        width: photos.length == 1 ? 260 : 140,
                        fit: BoxFit.cover,
                        errorWidget: Container(
                          height: 130,
                          width: 140,
                          color: Colors.grey.shade200,
                          child: const Center(
                            child: Icon(
                              Icons.image_not_supported_outlined,
                              color: Colors.grey,
                            ),
                          ),
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ],
            // Action buttons
            if (showActions) ...[
              const SizedBox(height: 12),
              Row(
                children: [
                  Expanded(
                    child: OutlinedButton.icon(
                      onPressed: () => _confirm(context, false),
                      icon: const Icon(Icons.close, size: 15),
                      label: const Text('Reject'),
                      style: OutlinedButton.styleFrom(
                        foregroundColor: Colors.red,
                        side: const BorderSide(color: Colors.red),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(10),
                        ),
                        padding: const EdgeInsets.symmetric(vertical: 10),
                      ),
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: ElevatedButton.icon(
                      onPressed: () => _confirm(context, true),
                      icon: const Icon(Icons.check, size: 15),
                      label: const Text('Approve'),
                      style: ElevatedButton.styleFrom(
                        backgroundColor: Colors.green,
                        foregroundColor: Colors.white,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(10),
                        ),
                        padding: const EdgeInsets.symmetric(vertical: 10),
                      ),
                    ),
                  ),
                ],
              ),
            ],
          ],
        ),
      ),
    );
  }

  void _confirm(BuildContext context, bool approve) {
    final c = TextEditingController();
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(20)),
      ),
      builder: (ctx) => Padding(
        padding: EdgeInsets.fromLTRB(
          20,
          20,
          20,
          MediaQuery.of(ctx).viewInsets.bottom + 20,
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              approve ? '✅ Approve Receipt' : '❌ Reject Receipt',
              style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16),
            ),
            const SizedBox(height: 4),
            Text(
              item['requestNumber']?.toString() ?? '',
              style: const TextStyle(color: Colors.grey, fontSize: 12),
            ),
            const SizedBox(height: 14),
            TextField(
              controller: c,
              maxLines: 3,
              decoration: InputDecoration(
                hintText: approve ? 'Optional notes…' : 'Reason for rejection…',
                border: OutlineInputBorder(
                  borderRadius: BorderRadius.circular(10),
                ),
                contentPadding: const EdgeInsets.all(12),
              ),
            ),
            const SizedBox(height: 14),
            SizedBox(
              width: double.infinity,
              child: ElevatedButton(
                onPressed: () {
                  Navigator.pop(ctx);
                  onAction(approve, c.text.trim());
                },
                style: ElevatedButton.styleFrom(
                  backgroundColor: approve ? Colors.green : Colors.red,
                  foregroundColor: Colors.white,
                  padding: const EdgeInsets.symmetric(vertical: 14),
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(10),
                  ),
                ),
                child: Text(
                  approve ? 'Confirm Approve' : 'Confirm Reject',
                  style: const TextStyle(fontWeight: FontWeight.w700),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

Widget _irow(IconData icon, String label, {Color? color}) => Padding(
  padding: const EdgeInsets.only(bottom: 3),
  child: Row(
    children: [
      Icon(icon, size: 13, color: color ?? Colors.grey),
      const SizedBox(width: 6),
      Expanded(
        child: Text(
          label,
          style: TextStyle(fontSize: 12, color: color ?? Colors.grey),
          overflow: TextOverflow.ellipsis,
        ),
      ),
    ],
  ),
);

Widget _secTitle(String t, bool dark) => Text(
  t,
  style: TextStyle(
    fontWeight: FontWeight.w700,
    fontSize: 14,
    color: dark ? Colors.white : AppColors.textPrimary,
  ),
);
Widget _field(
  TextEditingController c,
  String hint, {
  TextInputType type = TextInputType.text,
  Widget? suffix,
}) => TextField(
  controller: c,
  keyboardType: type,
  decoration: InputDecoration(
    hintText: hint,
    suffixIcon: suffix,
    border: OutlineInputBorder(borderRadius: BorderRadius.circular(10)),
    contentPadding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
  ),
);

Widget _lbl(String text) => Padding(
  padding: const EdgeInsets.only(bottom: 4),
  child: Text(
    text,
    style: const TextStyle(
      fontSize: 12,
      fontWeight: FontWeight.w600,
      color: Colors.black87,
    ),
  ),
);
Widget _segBtn(String label, bool active, Color color, VoidCallback onTap) =>
    GestureDetector(
      onTap: onTap,
      child: Container(
        padding: const EdgeInsets.symmetric(vertical: 10),
        decoration: BoxDecoration(
          color: active ? color : Colors.grey.shade100,
          borderRadius: BorderRadius.circular(8),
          border: Border.all(color: active ? color : Colors.grey.shade300),
        ),
        alignment: Alignment.center,
        child: Text(
          label,
          style: TextStyle(
            fontWeight: FontWeight.w700,
            color: active ? Colors.white : Colors.grey.shade600,
          ),
        ),
      ),
    );
