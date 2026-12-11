import 'package:flutter/material.dart';
import 'package:flutter_animate/flutter_animate.dart';
import 'package:provider/provider.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../theme/app_colors.dart';
import '../widgets/kpi_card.dart';
import '../widgets/app_header.dart';
import '../widgets/shimmer_loader.dart';

class HomeTab extends StatefulWidget {
  final VoidCallback onRefreshBadge;
  final ValueChanged<int>? onNavigateTab;
  const HomeTab({
    super.key,
    required this.onRefreshBadge,
    this.onNavigateTab,
  });

  @override
  State<HomeTab> createState() => _HomeTabState();
}

class _HomeTabState extends State<HomeTab> {
  Map<String, dynamic> _d = {};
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
    final d = await ApiService.getDashboard(u.id);
    if (!mounted) return;
    setState(() {
      _d = d;
      _loading = false;
    });
    widget.onRefreshBadge();
  }

  @override
  Widget build(BuildContext context) {
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    final pending = (_d['pendingApproval'] as num?)?.toInt() ?? 0;

    return RefreshIndicator(
      onRefresh: _load,
      color: AppColors.primary,
      child: CustomScrollView(
        physics: const AlwaysScrollableScrollPhysics(
          parent: BouncingScrollPhysics(),
        ),
        slivers: [
          SliverToBoxAdapter(
            child: AppHeader(
              name: u?.name ?? '',
              subtitle: 'Wereda Mahberat Operations',
            ),
          ),

          // Pending action banner (tappable -> switches to Approvals tab)
          if (!_loading && pending > 0)
            SliverToBoxAdapter(
              child: Padding(
                padding: const EdgeInsets.fromLTRB(16, 16, 16, 0),
                child: Material(
                  color: AppColors.warningBg,
                  borderRadius: BorderRadius.circular(16),
                  child: InkWell(
                    onTap: () => widget.onNavigateTab?.call(1),
                    borderRadius: BorderRadius.circular(16),
                    child: Container(
                      padding: const EdgeInsets.all(14),
                      decoration: BoxDecoration(
                        borderRadius: BorderRadius.circular(16),
                        border: Border.all(
                          color: AppColors.warning.withValues(alpha: 0.35),
                        ),
                      ),
                      child: Row(
                        children: [
                          Container(
                            width: 42,
                            height: 42,
                            decoration: BoxDecoration(
                              color: AppColors.warning.withValues(alpha: 0.16),
                              borderRadius: BorderRadius.circular(12),
                            ),
                            child: const Icon(
                              Icons.pending_actions_rounded,
                              color: AppColors.warning,
                              size: 22,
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
                                    fontWeight: FontWeight.w800,
                                    fontSize: 13.5,
                                    color: AppColors.textPrimary,
                                  ),
                                ),
                                const SizedBox(height: 2),
                                const Text(
                                  'Tap to review in Approvals',
                                  style: TextStyle(
                                    fontSize: 11.5,
                                    color: AppColors.textSecondary,
                                    fontWeight: FontWeight.w500,
                                  ),
                                ),
                              ],
                            ),
                          ),
                          Container(
                            padding: const EdgeInsets.all(6),
                            decoration: BoxDecoration(
                              color: AppColors.warning.withValues(alpha: 0.14),
                              shape: BoxShape.circle,
                            ),
                            child: const Icon(
                              Icons.arrow_forward_rounded,
                              size: 16,
                              color: AppColors.warning,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                ).animate().fadeIn(duration: 300.ms).slideY(begin: 0.08, end: 0),
              ),
            ),

          // Quick Actions Strip
          SliverToBoxAdapter(
            child: Padding(
              padding: const EdgeInsets.fromLTRB(16, 16, 16, 4),
              child: Row(
                children: [
                  Expanded(
                    child: _quickAction(
                      icon: Icons.verified_outlined,
                      label: 'Approvals',
                      color: AppColors.warning,
                      onTap: () => widget.onNavigateTab?.call(1),
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: _quickAction(
                      icon: Icons.local_shipping_outlined,
                      label: 'Transport',
                      color: AppColors.primary,
                      onTap: () => widget.onNavigateTab?.call(2),
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: _quickAction(
                      icon: Icons.bar_chart_rounded,
                      label: 'Reports',
                      color: AppColors.teal,
                      onTap: () => widget.onNavigateTab?.call(3),
                    ),
                  ),
                ],
              ),
            ),
          ),

          // Section Title
          SliverToBoxAdapter(
            child: Padding(
              padding: const EdgeInsets.fromLTRB(16, 14, 16, 10),
              child: Row(
                children: [
                  const Text(
                    'Overview',
                    style: TextStyle(
                      fontSize: 15,
                      fontWeight: FontWeight.w800,
                      color: AppColors.textPrimary,
                      letterSpacing: -0.2,
                    ),
                  ),
                  const Spacer(),
                  Text(
                    'Pull to refresh',
                    style: TextStyle(
                      fontSize: 11,
                      color: AppColors.textMuted,
                      fontWeight: FontWeight.w500,
                    ),
                  ),
                ],
              ),
            ),
          ),

          // KPI Grid
          SliverToBoxAdapter(
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 16),
              child: _loading
                  ? const ShimmerCardList(count: 4, height: 118)
                  : Column(
                      children: [
                        Row(
                          children: [
                            Expanded(
                              child: KpiCard(
                                label: 'PENDING APPROVALS',
                                value: '${_d['pendingApproval'] ?? 0}',
                                sub: 'Awaiting review',
                                icon: Icons.hourglass_top_rounded,
                                color: AppColors.warning,
                                onTap: () => widget.onNavigateTab?.call(1),
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: KpiCard(
                                label: 'APPROVED',
                                value: '${_d['approvedCount'] ?? 0}',
                                sub: 'Forwarded to Staff',
                                icon: Icons.check_circle_outline_rounded,
                                color: AppColors.teal,
                                onTap: () => widget.onNavigateTab?.call(1),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 12),
                        Row(
                          children: [
                            Expanded(
                              child: KpiCard(
                                label: 'TOTAL TRANSPORT',
                                value: '${_d['transportTotal'] ?? 0}',
                                sub: 'All requests',
                                icon: Icons.local_shipping_outlined,
                                color: AppColors.info,
                                onTap: () => widget.onNavigateTab?.call(2),
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: KpiCard(
                                label: 'ACTIVE TRIPS',
                                value: '${_d['transportActive'] ?? 0}',
                                sub: 'In progress',
                                icon: Icons.directions_car_outlined,
                                color: AppColors.purple,
                                onTap: () => widget.onNavigateTab?.call(2),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 12),
                        Row(
                          children: [
                            Expanded(
                              child: KpiCard(
                                label: 'KG (30 DAYS)',
                                value:
                                    '${((_d['totalKg'] as num?)?.toStringAsFixed(1)) ?? '0.0'}',
                                sub: 'Staff + Outsource',
                                icon: Icons.scale_rounded,
                                color: AppColors.success,
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: KpiCard(
                                label: 'COMPLETED',
                                value: '${_d['transportCompleted'] ?? 0}',
                                sub: 'Paid transport',
                                icon: Icons.task_alt_rounded,
                                color: AppColors.success,
                                onTap: () => widget.onNavigateTab?.call(2),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 12),
                        Row(
                          children: [
                            Expanded(
                              child: KpiCard(
                                label: 'NEW TODAY',
                                value: '${_d['todayNew'] ?? 0}',
                                sub: 'Requests today',
                                icon: Icons.add_circle_outline_rounded,
                                color: AppColors.info,
                              ),
                            ),
                            const SizedBox(width: 12),
                            Expanded(
                              child: KpiCard(
                                label: 'TOTAL RECEIPTS',
                                value: '${_d['totalReceipts'] ?? 0}',
                                sub: 'All receipts',
                                icon: Icons.receipt_long_rounded,
                                color: AppColors.primary,
                              ),
                            ),
                          ],
                        ),
                      ],
                    ).animate().fadeIn(duration: 320.ms).slideY(begin: 0.04, end: 0),
            ),
          ),
          const SliverToBoxAdapter(child: SizedBox(height: 100)),
        ],
      ),
    );
  }

  Widget _quickAction({
    required IconData icon,
    required String label,
    required Color color,
    required VoidCallback onTap,
  }) {
    return Material(
      color: AppColors.surface,
      borderRadius: BorderRadius.circular(14),
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(14),
        child: Container(
          padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 10),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(14),
            border: Border.all(color: AppColors.border),
          ),
          child: Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Icon(icon, size: 17, color: color),
              const SizedBox(width: 6),
              Flexible(
                child: Text(
                  label,
                  style: const TextStyle(
                    fontSize: 12,
                    fontWeight: FontWeight.w700,
                    color: AppColors.textPrimary,
                  ),
                  overflow: TextOverflow.ellipsis,
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
