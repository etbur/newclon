import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../widgets/receipt_card.dart';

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
          ],
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text(
          'Receipt Approvals',
          style: TextStyle(fontWeight: FontWeight.w700),
        ),
        actions: [
          IconButton(
            icon: const Icon(Icons.refresh),
            onPressed: () {
              _loadPending();
              _loadApproved();
            },
          ),
        ],
        bottom: TabBar(
          controller: _tc,
          tabs: [
            Tab(text: 'Pending (${_pending.length})'),
            Tab(text: 'Approved (${_approved.length})'),
          ],
        ),
      ),
      body: TabBarView(
        controller: _tc,
        children: [
          // Pending tab
          _loadingP
              ? const Center(child: CircularProgressIndicator())
              : _pending.isEmpty
              ? const Center(
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Icon(Icons.check_circle, size: 56, color: Colors.green),
                      SizedBox(height: 10),
                      Text(
                        'All caught up!',
                        style: TextStyle(fontSize: 16, color: Colors.grey),
                      ),
                    ],
                  ),
                )
              : RefreshIndicator(
                  onRefresh: _loadPending,
                  child: ListView.builder(
                    padding: const EdgeInsets.all(14),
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
              ? const Center(child: CircularProgressIndicator())
              : _approved.isEmpty
              ? const Center(
                  child: Text(
                    'No approved receipts',
                    style: TextStyle(color: Colors.grey),
                  ),
                )
              : RefreshIndicator(
                  onRefresh: _loadApproved,
                  child: ListView.builder(
                    padding: const EdgeInsets.all(14),
                    itemCount: _approved.length,
                    itemBuilder: (_, i) =>
                        ReceiptCard(item: _approved[i], showActions: false),
                  ),
                ),
        ],
      ),
    );
  }
}
