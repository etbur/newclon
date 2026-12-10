import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../widgets/kpi_card.dart';
import '../widgets/app_header.dart';

class HomeTab extends StatefulWidget {
  final VoidCallback onRefreshBadge;
  const HomeTab({super.key, required this.onRefreshBadge});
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
      child: CustomScrollView(
        physics: const AlwaysScrollableScrollPhysics(
          parent: BouncingScrollPhysics(),
        ),
        slivers: [
          SliverToBoxAdapter(
            child: AppHeader(
              name: u?.name ?? '',
              subtitle: '🏘️ Wereda Mahberat Dashboard',
            ),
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
                              'Go to Approvals tab to review',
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

          // KPI Grid
          SliverToBoxAdapter(
            child: Padding(
              padding: const EdgeInsets.fromLTRB(16, 14, 16, 0),
              child: _loading
                  ? const Center(
                      child: Padding(
                        padding: EdgeInsets.all(40),
                        child: CircularProgressIndicator(),
                      ),
                    )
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
                                color: Colors.orange,
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: KpiCard(
                                label: 'APPROVED',
                                value: '${_d['approvedCount'] ?? 0}',
                                sub: 'Forwarded to Staff',
                                icon: Icons.check_circle_outline,
                                color: Colors.teal,
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 10),
                        Row(
                          children: [
                            Expanded(
                              child: KpiCard(
                                label: 'TOTAL TRANSPORT',
                                value: '${_d['transportTotal'] ?? 0}',
                                sub: 'All requests',
                                icon: Icons.local_shipping_outlined,
                                color: Colors.blue,
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: KpiCard(
                                label: 'ACTIVE TRIPS',
                                value: '${_d['transportActive'] ?? 0}',
                                sub: 'In progress',
                                icon: Icons.directions_car_outlined,
                                color: Colors.purple,
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 10),
                        Row(
                          children: [
                            Expanded(
                              child: KpiCard(
                                label: 'KG (30 DAYS)',
                                value:
                                    '${((_d['totalKg'] as num?)?.toStringAsFixed(1)) ?? '0.0'}',
                                sub: 'Staff + Outsource',
                                icon: Icons.scale_rounded,
                                color: Colors.green,
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: KpiCard(
                                label: 'COMPLETED',
                                value: '${_d['transportCompleted'] ?? 0}',
                                sub: 'Paid transport',
                                icon: Icons.task_alt_rounded,
                                color: const Color(0xFF059669),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 10),
                        Row(
                          children: [
                            Expanded(
                              child: KpiCard(
                                label: 'NEW TODAY',
                                value: '${_d['todayNew'] ?? 0}',
                                sub: 'Requests today',
                                icon: Icons.add_circle_outline,
                                color: Colors.cyan,
                              ),
                            ),
                            const SizedBox(width: 10),
                            Expanded(
                              child: KpiCard(
                                label: 'TOTAL RECEIPTS',
                                value: '${_d['totalReceipts'] ?? 0}',
                                sub: 'All receipts',
                                icon: Icons.receipt_long,
                                color: Colors.indigo,
                              ),
                            ),
                          ],
                        ),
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
