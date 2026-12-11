import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../theme/app_colors.dart';
import '../theme/app_theme.dart';
import '../widgets/receipt_card.dart';
import '../widgets/shimmer_loader.dart';
import '../widgets/empty_state.dart';

class ApprovalsTab extends StatefulWidget {
  final VoidCallback onRefreshBadge;
  const ApprovalsTab({super.key, required this.onRefreshBadge});
  @override
  State<ApprovalsTab> createState() => _ApprovalsTabState();
}

class _ApprovalsTabState extends State<ApprovalsTab>
    with SingleTickerProviderStateMixin {
  late TabController _tc;
  List<dynamic> _pending = [], _approved = [];
  bool _loadingP = true, _loadingA = true;

  @override
  void initState() {
    super.initState();
    _tc = TabController(length: 2, vsync: this);
    _tc.addListener(() {
      if (mounted) setState(() {});
    });
    _loadPending();
    _loadApproved();
  }

  @override
  void dispose() {
    _tc.dispose();
    super.dispose();
  }

  Future<void> _loadPending() async {
    setState(() => _loadingP = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loadingP = false);
      return;
    }
    final data = await ApiService.getPending(u.id);
    if (!mounted) return;
    setState(() {
      _pending = data;
      _loadingP = false;
    });
    widget.onRefreshBadge();
  }

  Future<void> _loadApproved() async {
    setState(() => _loadingA = true);
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) {
      setState(() => _loadingA = false);
      return;
    }
    final data = await ApiService.getApproved(u.id);
    if (!mounted) return;
    setState(() {
      _approved = data;
      _loadingA = false;
    });
  }

  Future<void> _doAction(dynamic item, bool approve, String notes) async {
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) return;
    final type = item['receiptType']?.toString() ?? 'Transport';
    bool ok = false;
    if (approve) {
      ok = await ApiService.approveReceipt(
        id: item['id'],
        receiptType: type,
        userId: u.id,
        notes: notes,
      );
    } else {
      ok = await ApiService.rejectReceipt(
        id: item['id'],
        receiptType: type,
        userId: u.id,
        notes: notes,
      );
    }
    if (!mounted) return;
    showAppSnackBar(
      context,
      message: ok
          ? (approve ? 'Receipt approved successfully' : 'Receipt rejected')
          : 'Action failed. Please try again.',
      isError: !ok,
      isWarning: ok && !approve,
    );
    if (ok) {
      _loadPending();
      _loadApproved();
    }
  }

  void _confirmAction(dynamic item, bool approve) {
    final c = TextEditingController();
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: AppColors.surface,
      shape: const RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(24)),
      ),
      builder: (ctx) => Padding(
        padding: EdgeInsets.fromLTRB(
          20,
          12,
          20,
          MediaQuery.of(ctx).viewInsets.bottom + 24,
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Center(
              child: Container(
                width: 40,
                height: 4,
                decoration: BoxDecoration(
                  color: AppColors.border,
                  borderRadius: BorderRadius.circular(4),
                ),
              ),
            ),
            const SizedBox(height: 16),
            Row(
              children: [
                Container(
                  width: 40,
                  height: 40,
                  decoration: BoxDecoration(
                    color: approve ? AppColors.successBg : AppColors.errorBg,
                    borderRadius: BorderRadius.circular(12),
                  ),
                  child: Icon(
                    approve ? Icons.check_circle_rounded : Icons.cancel_rounded,
                    color: approve ? AppColors.success : AppColors.error,
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        approve ? 'Approve Receipt' : 'Reject Receipt',
                        style: const TextStyle(
                          fontWeight: FontWeight.w800,
                          fontSize: 16,
                          color: AppColors.textPrimary,
                        ),
                      ),
                      Text(
                        item['requestNumber']?.toString() ?? '',
                        style: const TextStyle(
                          color: AppColors.textSecondary,
                          fontSize: 12,
                        ),
                      ),
                    ],
                  ),
                ),
              ],
            ),
            const SizedBox(height: 16),
            TextField(
              controller: c,
              maxLines: 3,
              decoration: InputDecoration(
                hintText: approve
                    ? 'Optional approval notes…'
                    : 'Reason for rejection…',
              ),
            ),
            const SizedBox(height: 16),
            Row(
              children: [
                Expanded(
                  child: OutlinedButton(
                    onPressed: () => Navigator.pop(ctx),
                    child: const Text('Cancel'),
                  ),
                ),
                const SizedBox(width: 10),
                Expanded(
                  flex: 2,
                  child: ElevatedButton(
                    onPressed: () {
                      Navigator.pop(ctx);
                      _doAction(item, approve, c.text.trim());
                    },
                    style: ElevatedButton.styleFrom(
                      backgroundColor:
                          approve ? AppColors.success : AppColors.error,
                      foregroundColor: Colors.white,
                    ),
                    child: Text(approve ? 'Confirm Approve' : 'Confirm Reject'),
                  ),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('Receipt Approvals'),
        actions: [
          IconButton(
            icon: const Icon(Icons.refresh_rounded),
            tooltip: 'Refresh',
            onPressed: () {
              _loadPending();
              _loadApproved();
            },
          ),
        ],
        bottom: PreferredSize(
          preferredSize: const Size.fromHeight(54),
          child: Padding(
            padding: const EdgeInsets.fromLTRB(16, 0, 16, 10),
            child: Container(
              height: 42,
              padding: const EdgeInsets.all(4),
              decoration: BoxDecoration(
                color: AppColors.surfaceMuted,
                borderRadius: BorderRadius.circular(14),
                border: Border.all(color: AppColors.border),
              ),
              child: TabBar(
                controller: _tc,
                indicator: BoxDecoration(
                  color: AppColors.surface,
                  borderRadius: BorderRadius.circular(10),
                  boxShadow: [
                    BoxShadow(
                      color: Colors.black.withValues(alpha: 0.06),
                      blurRadius: 6,
                      offset: const Offset(0, 2),
                    ),
                  ],
                ),
                indicatorSize: TabBarIndicatorSize.tab,
                dividerColor: Colors.transparent,
                labelColor: AppColors.primary,
                unselectedLabelColor: AppColors.textSecondary,
                labelStyle: const TextStyle(
                  fontWeight: FontWeight.w800,
                  fontSize: 12.5,
                ),
                unselectedLabelStyle: const TextStyle(
                  fontWeight: FontWeight.w600,
                  fontSize: 12.5,
                ),
                tabs: [
                  Tab(text: 'Pending (${_pending.length})'),
                  Tab(text: 'Approved (${_approved.length})'),
                ],
              ),
            ),
          ),
        ),
      ),
      body: TabBarView(
        controller: _tc,
        children: [
          // Pending tab
          _loadingP
              ? const ShimmerCardList(count: 4, height: 150)
              : _pending.isEmpty
                  ? EmptyState(
                      icon: Icons.verified_rounded,
                      title: 'All Caught Up!',
                      subtitle:
                          'There are no pending receipts awaiting your approval right now.',
                      actionLabel: 'Refresh',
                      onAction: _loadPending,
                    )
                  : RefreshIndicator(
                      onRefresh: _loadPending,
                      color: AppColors.primary,
                      child: ListView.builder(
                        padding: const EdgeInsets.fromLTRB(16, 14, 16, 90),
                        itemCount: _pending.length,
                        itemBuilder: (_, i) => ReceiptCard(
                          item: _pending[i],
                          showActions: true,
                          onApprove: () => _confirmAction(_pending[i], true),
                          onReject: () => _confirmAction(_pending[i], false),
                        ),
                      ),
                    ),
          // Approved tab
          _loadingA
              ? const ShimmerCardList(count: 4, height: 140)
              : _approved.isEmpty
                  ? EmptyState(
                      icon: Icons.receipt_long_rounded,
                      title: 'No Approved Receipts',
                      subtitle:
                          'Approved receipts forwarded to staff will appear here.',
                      actionLabel: 'Refresh',
                      onAction: _loadApproved,
                    )
                  : RefreshIndicator(
                      onRefresh: _loadApproved,
                      color: AppColors.primary,
                      child: ListView.builder(
                        padding: const EdgeInsets.fromLTRB(16, 14, 16, 90),
                        itemCount: _approved.length,
                        itemBuilder: (_, i) => ReceiptCard(
                          item: _approved[i],
                          showActions: false,
                        ),
                      ),
                    ),
        ],
      ),
    );
  }
}
