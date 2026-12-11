import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../theme/app_colors.dart';
import '../widgets/shimmer_loader.dart';
import '../widgets/empty_state.dart';

class TransportTab extends StatefulWidget {
  final VoidCallback onRefreshBadge;
  const TransportTab({super.key, required this.onRefreshBadge});
  @override
  State<TransportTab> createState() => _TransportTabState();
}

class _TransportTabState extends State<TransportTab> {
  List<dynamic> _all = [], _filtered = [];
  Map<String, int> _stats = {};
  bool _loading = true;
  String _filter = 'All';
  String _search = '';

  static const _tabs = ['All', 'Pending', 'Active', 'Receipt', 'Paid'];

  static const _statusColors = {
    'pendingdispatcher': AppColors.textMuted,
    'driverassigned': AppColors.primary,
    'driveraccepted': AppColors.info,
    'pickedup': AppColors.purple,
    'mahberatapprovedpickup': AppColors.teal,
    'receiptsubmitted': AppColors.warning,
    'mahberatverified': AppColors.info,
    'staffapproved': AppColors.teal,
    'approved': AppColors.teal,
    'paid': AppColors.success,
    'closed': AppColors.success,
    'dispatcherrejected': AppColors.error,
    'driverrejected': AppColors.error,
    'staffrejected': AppColors.error,
    'rejected': AppColors.error,
  };

  static const _statusLabels = {
    'pendingdispatcher': 'Pending Dispatcher',
    'driverassigned': 'Driver Assigned',
    'driveraccepted': 'Driver Accepted',
    'pickedup': 'Driver Picked Up — Confirm',
    'mahberatapprovedpickup': 'Pickup Confirmed',
    'receiptsubmitted': 'Receipt Submitted — Verify',
    'mahberatverified': 'Receipt Verified',
    'staffapproved': 'Staff Approved',
    'approved': 'Approved',
    'paid': 'Paid',
    'closed': 'Closed',
    'dispatcherrejected': 'Rejected',
    'staffrejected': 'Rejected by Staff',
    'rejected': 'Rejected',
  };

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
    final data = await ApiService.getTransport(u.id);
    final stats = await ApiService.getTransportStats(u.id);
    final active = data
        .where(
          (e) => [
            'driverassigned',
            'driveraccepted',
            'pickedup',
            'mahberatapprovedpickup',
          ].contains((e['status']?.toString() ?? '').toLowerCase()),
        )
        .length;
    final receipt = data
        .where(
          (e) =>
              (e['status']?.toString() ?? '').toLowerCase() ==
              'receiptsubmitted',
        )
        .length;
    final pickup = data
        .where(
          (e) => (e['status']?.toString() ?? '').toLowerCase() == 'pickedup',
        )
        .length;
    setState(() {
      _all = data;
      _stats = {
        'All': data.length,
        'Pending': (stats['pending'] as num?)?.toInt() ?? 0,
        'Active': active,
        'Receipt': receipt,
        'Paid': (stats['paid'] as num?)?.toInt() ?? 0,
      };
      _loading = false;
    });
    _applyFilter();
    widget.onRefreshBadge();
    // Show alert if driver arrived or receipt submitted
    if ((pickup + receipt) > 0 && mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        SnackBar(
          content: Text(
            '${pickup > 0 ? '$pickup driver(s) waiting for pickup confirmation. ' : ''}${receipt > 0 ? '$receipt receipt(s) waiting for verification.' : ''}',
          ),
          backgroundColor: Colors.orange,
          duration: const Duration(seconds: 4),
          action: SnackBarAction(
            label: 'View',
            textColor: Colors.white,
            onPressed: () =>
                setState(() => _filter = receipt > 0 ? 'Receipt' : 'Active'),
          ),
        ),
      );
    }
  }

  void _applyFilter() {
    var list = _all;
    if (_filter != 'All') {
      list = list.where((e) {
        final s = (e['status']?.toString() ?? '').toLowerCase();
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
                (e['request_number']?.toString() ?? '').toLowerCase().contains(
                  q,
                ) ||
                (e['pickup_location']?.toString() ?? '').toLowerCase().contains(
                  q,
                ) ||
                (e['destination']?.toString() ?? '').toLowerCase().contains(
                  q,
                ) ||
                (e['driver_name']?.toString() ?? '').toLowerCase().contains(q),
          )
          .toList();
    }
    setState(() => _filtered = list);
  }

  // ── ACTION: Confirm Pickup ─────────────────────────────────────────────────
  Future<void> _confirmPickup(dynamic e, bool approve) async {
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) return;
    final notesC = TextEditingController();
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (_) => AlertDialog(
        title: Text(approve ? '✅ Confirm Pickup' : '❌ Reject Pickup'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              'Driver: ${e['driver_name'] ?? '—'}',
              style: const TextStyle(fontWeight: FontWeight.w600),
            ),
            Text(
              'Request: ${e['request_number'] ?? '—'}',
              style: const TextStyle(fontSize: 12, color: Colors.grey),
            ),
            const SizedBox(height: 12),
            TextField(
              controller: notesC,
              maxLines: 2,
              decoration: InputDecoration(
                hintText: approve
                    ? 'Optional notes...'
                    : 'Reason for rejection...',
                border: const OutlineInputBorder(),
              ),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Cancel'),
          ),
          ElevatedButton(
            onPressed: () => Navigator.pop(context, true),
            style: ElevatedButton.styleFrom(
              backgroundColor: approve ? Colors.green : Colors.red,
              foregroundColor: Colors.white,
            ),
            child: Text(approve ? 'Confirm' : 'Reject'),
          ),
        ],
      ),
    );
    if (confirmed != true) return;
    // Call mahberat-pickup endpoint
    final ok = await _doMahberatPickup(
      e['id'],
      u.id,
      u.name,
      approve,
      notesC.text.trim(),
    );
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? (approve
                    ? '✅ Pickup confirmed! Driver can proceed.'
                    : '❌ Pickup rejected.')
              : 'Action failed',
        ),
        backgroundColor: ok
            ? (approve ? Colors.green : Colors.orange)
            : Colors.red,
      ),
    );
    if (ok) _load();
  }

  // ── ACTION: Verify Receipt ─────────────────────────────────────────────────
  Future<void> _verifyReceipt(dynamic e, bool verify) async {
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) return;
    final notesC = TextEditingController();
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (_) => AlertDialog(
        title: Text(verify ? '✅ Verify Receipt' : '🔄 Request Correction'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              'Driver: ${e['driver_name'] ?? '—'}',
              style: const TextStyle(fontWeight: FontWeight.w600),
            ),
            Text(
              'Request: ${e['request_number'] ?? '—'}',
              style: const TextStyle(fontSize: 12, color: Colors.grey),
            ),
            if (((e['actual_kilogram'] as num?)?.toDouble() ?? 0) > 0)
              Text(
                'KG: ${(e['actual_kilogram'] as num?)?.toStringAsFixed(1) ?? '0'} kg',
                style: const TextStyle(
                  fontSize: 13,
                  color: Colors.blue,
                  fontWeight: FontWeight.w700,
                ),
              ),
            const SizedBox(height: 12),
            TextField(
              controller: notesC,
              maxLines: 2,
              decoration: InputDecoration(
                hintText: verify
                    ? 'Verification notes (optional)...'
                    : 'What needs correction?',
                border: const OutlineInputBorder(),
              ),
            ),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Cancel'),
          ),
          ElevatedButton(
            onPressed: () => Navigator.pop(context, true),
            style: ElevatedButton.styleFrom(
              backgroundColor: verify ? Colors.blue : Colors.orange,
              foregroundColor: Colors.white,
            ),
            child: Text(verify ? 'Verify Receipt' : 'Request Correction'),
          ),
        ],
      ),
    );
    if (confirmed != true) return;
    final ok = await ApiService.mahberatVerify(
      requestId: e['id'],
      userId: u.id,
      userName: u.name,
      verify: verify,
      notes: notesC.text.trim(),
    );
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(
          ok
              ? (verify
                    ? '✅ Receipt verified and forwarded to Staff.'
                    : '🔄 Correction requested from driver.')
              : 'Action failed',
        ),
        backgroundColor: ok
            ? (verify ? Colors.green : Colors.orange)
            : Colors.red,
      ),
    );
    if (ok) _load();
  }

  Future<bool> _doMahberatPickup(
    int id,
    int userId,
    String userName,
    bool approve,
    String notes,
  ) async {
    return await ApiService.confirmPickup(
      requestId: id,
      userId: userId,
      userName: userName,
      approve: approve,
      notes: notes,
    );
  }

  void _showNewRequest() {
    final pC = TextEditingController(),
        dC = TextEditingController(),
        detC = TextEditingController(),
        insC = TextEditingController();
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
                Container(
                  padding: const EdgeInsets.all(14),
                  decoration: BoxDecoration(
                    gradient: const LinearGradient(
                      colors: [Color(0xFF4F46E5), Color(0xFF7C3AED)],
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
                      const Expanded(
                        child: Text(
                          'Request Pickup',
                          style: TextStyle(
                            color: Colors.white,
                            fontWeight: FontWeight.w700,
                            fontSize: 15,
                          ),
                        ),
                      ),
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
                const Text(
                  'Pickup Location *',
                  style: TextStyle(fontSize: 12, fontWeight: FontWeight.w600),
                ),
                const SizedBox(height: 4),
                TextField(
                  controller: pC,
                  decoration: const InputDecoration(
                    hintText: 'Where should driver pick up waste?',
                    border: OutlineInputBorder(),
                    contentPadding: EdgeInsets.all(12),
                  ),
                ),
                const SizedBox(height: 10),
                const Text(
                  'Destination *',
                  style: TextStyle(fontSize: 12, fontWeight: FontWeight.w600),
                ),
                const SizedBox(height: 4),
                TextField(
                  controller: dC,
                  decoration: const InputDecoration(
                    hintText: 'Where should waste be delivered?',
                    border: OutlineInputBorder(),
                    contentPadding: EdgeInsets.all(12),
                  ),
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'Date *',
                            style: TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                          const SizedBox(height: 4),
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
                                borderRadius: BorderRadius.circular(8),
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
                          const Text(
                            'Time',
                            style: TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                          const SizedBox(height: 4),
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
                                borderRadius: BorderRadius.circular(8),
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
                const Text(
                  'Waste Details (optional)',
                  style: TextStyle(fontSize: 12, fontWeight: FontWeight.w600),
                ),
                const SizedBox(height: 4),
                TextField(
                  controller: detC,
                  maxLines: 2,
                  decoration: const InputDecoration(
                    hintText: 'Type, quantity, special instructions...',
                    border: OutlineInputBorder(),
                    contentPadding: EdgeInsets.all(12),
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
                        child: const Text('Cancel'),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      flex: 2,
                      child: ElevatedButton.icon(
                        onPressed: () async {
                          if (pC.text.trim().isEmpty ||
                              dC.text.trim().isEmpty) {
                            ScaffoldMessenger.of(context).showSnackBar(
                              const SnackBar(
                                content: Text(
                                  'Pickup location and destination required',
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
                          final res = await ApiService.createTransport(
                            userId: u.id,
                            userName: u.name,
                            pickup: pC.text.trim(),
                            destination: dC.text.trim(),
                            date:
                                '${d.year}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}',
                            time:
                                '${t.hour.toString().padLeft(2, '0')}:${t.minute.toString().padLeft(2, '0')}',
                            details: detC.text.trim(),
                          );
                          if (!mounted) return;
                          final ok = res['success'] == true;
                          ScaffoldMessenger.of(context).showSnackBar(
                            SnackBar(
                              content: Text(
                                ok
                                    ? '✅ Pickup request sent: ${res['requestNumber']}'
                                    : 'Failed: ${res['message']}',
                              ),
                              backgroundColor: ok ? Colors.green : Colors.red,
                            ),
                          );
                          if (ok) _load();
                        },
                        icon: const Icon(Icons.send, size: 16),
                        label: const Text(
                          'Send Request',
                          style: TextStyle(fontWeight: FontWeight.w700),
                        ),
                        style: ElevatedButton.styleFrom(
                          backgroundColor: const Color(0xFF4F46E5),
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
    final pickupCount = _all
        .where(
          (e) => (e['status']?.toString() ?? '').toLowerCase() == 'pickedup',
        )
        .length;
    final receiptCount = _all
        .where(
          (e) =>
              (e['status']?.toString() ?? '').toLowerCase() ==
              'receiptsubmitted',
        )
        .length;

    return Scaffold(
      appBar: AppBar(
        title: const Text('Transport Requests'),
        actions: [
          IconButton(
            icon: const Icon(Icons.refresh_rounded),
            tooltip: 'Refresh',
            onPressed: _load,
          ),
          Padding(
            padding: const EdgeInsets.only(right: 12),
            child: ElevatedButton.icon(
              onPressed: _showNewRequest,
              icon: const Icon(Icons.add_rounded, size: 17),
              label: const Text(
                'New',
                style: TextStyle(fontSize: 12.5, fontWeight: FontWeight.w700),
              ),
              style: ElevatedButton.styleFrom(
                backgroundColor: AppColors.primary,
                foregroundColor: Colors.white,
                padding: const EdgeInsets.symmetric(
                  horizontal: 14,
                  vertical: 8,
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
          ? const ShimmerCardList(count: 4, height: 132)
          : Column(
              children: [
                // Action alerts
                if (pickupCount > 0 || receiptCount > 0)
                  Container(
                    margin: const EdgeInsets.fromLTRB(14, 10, 14, 2),
                    decoration: BoxDecoration(
                      color: AppColors.warningBg,
                      borderRadius: BorderRadius.circular(14),
                      border: Border.all(
                        color: AppColors.warning.withValues(alpha: 0.35),
                      ),
                    ),
                    padding: const EdgeInsets.symmetric(
                      horizontal: 14,
                      vertical: 10,
                    ),
                    child: Row(
                      children: [
                        const Icon(
                          Icons.notifications_active_rounded,
                          color: AppColors.warning,
                          size: 20,
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: Text(
                            [
                              if (pickupCount > 0)
                                '$pickupCount driver(s) arrived — confirm pickup',
                              if (receiptCount > 0)
                                '$receiptCount receipt(s) need verification',
                            ].join(' • '),
                            style: const TextStyle(
                              fontSize: 12,
                              fontWeight: FontWeight.w700,
                              color: AppColors.textPrimary,
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                // Status filter tabs
                Container(
                  color: AppColors.surface,
                  child: SingleChildScrollView(
                    scrollDirection: Axis.horizontal,
                    padding: const EdgeInsets.symmetric(
                      horizontal: 14,
                      vertical: 10,
                    ),
                    child: Row(
                      children: _tabs.map((t) {
                        final sel = _filter == t;
                        final count = _stats[t] ?? 0;
                        const a = AppColors.primary;
                        final isAlert =
                            (t == 'Active' && pickupCount > 0) ||
                            (t == 'Receipt' && receiptCount > 0);
                        return GestureDetector(
                          onTap: () {
                            setState(() => _filter = t);
                            _applyFilter();
                          },
                          child: AnimatedContainer(
                            duration: const Duration(milliseconds: 180),
                            margin: const EdgeInsets.only(right: 8),
                            padding: const EdgeInsets.symmetric(
                              horizontal: 14,
                              vertical: 8,
                            ),
                            decoration: BoxDecoration(
                              color: sel
                                  ? a
                                  : (isAlert
                                      ? AppColors.warningBg
                                      : AppColors.surfaceMuted),
                              borderRadius: BorderRadius.circular(20),
                              border: isAlert && !sel
                                  ? Border.all(color: AppColors.warning)
                                  : (sel
                                      ? null
                                      : Border.all(color: AppColors.border)),
                            ),
                            child: Row(
                              children: [
                                if (isAlert && !sel)
                                  const Icon(
                                    Icons.circle,
                                    color: AppColors.warning,
                                    size: 8,
                                  ),
                                if (isAlert && !sel) const SizedBox(width: 5),
                                Text(
                                  t,
                                  style: TextStyle(
                                    fontSize: 12,
                                    fontWeight: FontWeight.w700,
                                    color: sel
                                        ? Colors.white
                                        : (isAlert
                                            ? AppColors.warning
                                            : AppColors.textSecondary),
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
                                          ? Colors.white.withValues(alpha: 0.25)
                                          : a.withValues(alpha: 0.12),
                                      borderRadius: BorderRadius.circular(10),
                                    ),
                                    child: Text(
                                      '$count',
                                      style: TextStyle(
                                        fontSize: 10,
                                        fontWeight: FontWeight.w800,
                                        color: sel ? Colors.white : a,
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
                  padding: const EdgeInsets.fromLTRB(14, 10, 14, 6),
                  child: TextField(
                    onChanged: (v) {
                      setState(() => _search = v);
                      _applyFilter();
                    },
                    decoration: InputDecoration(
                      hintText: 'Search request, route, driver...',
                      hintStyle: const TextStyle(
                        fontSize: 13,
                        color: AppColors.textMuted,
                      ),
                      prefixIcon: const Icon(
                        Icons.search_rounded,
                        size: 19,
                        color: AppColors.textMuted,
                      ),
                      fillColor: AppColors.surface,
                    ),
                  ),
                ),
                // List
                Expanded(
                  child: _filtered.isEmpty
                      ? EmptyState(
                          icon: Icons.local_shipping_outlined,
                          title: 'No Transport Requests',
                          subtitle: _filter == 'All'
                              ? 'Tap "+ New" above to create a transport request.'
                              : 'No requests match the "$_filter" filter.',
                          actionLabel: 'Refresh',
                          onAction: _load,
                        )
                      : RefreshIndicator(
                          onRefresh: _load,
                          child: ListView.builder(
                            padding: const EdgeInsets.all(12),
                            itemCount: _filtered.length,
                            itemBuilder: (_, i) {
                              final e = _filtered[i];
                              final status = (e['status']?.toString() ?? '')
                                  .toLowerCase();
                              final c =
                                  (_statusColors[status] as Color?) ??
                                  Colors.grey;
                              final label =
                                  _statusLabels[status] ??
                                  e['status']?.toString() ??
                                  '';
                              final kg =
                                  (e['actual_kilogram'] as num?)?.toDouble() ??
                                  0;
                              final cost =
                                  (e['transport_cost'] as num?)?.toDouble() ??
                                  0;
                              final needsPickup = status == 'pickedup';
                              final needsVerify = status == 'receiptsubmitted';
                              final imgUrl =
                                  e['receipt_photo_url']?.toString() ?? '';

                              return Container(
                                margin: const EdgeInsets.only(bottom: 10),
                                decoration: BoxDecoration(
                                  color: Colors.white,
                                  borderRadius: BorderRadius.circular(14),
                                  border: Border(
                                    left: BorderSide(color: c, width: 4),
                                  ),
                                  boxShadow: [
                                    BoxShadow(
                                      color: Colors.black.withValues(
                                        alpha: 0.05,
                                      ),
                                      blurRadius: 6,
                                    ),
                                  ],
                                ),
                                child: Padding(
                                  padding: const EdgeInsets.all(14),
                                  child: Column(
                                    crossAxisAlignment:
                                        CrossAxisAlignment.start,
                                    children: [
                                      // Header
                                      Row(
                                        children: [
                                          Expanded(
                                            child: Text(
                                              e['request_number']?.toString() ??
                                                  '—',
                                              style: const TextStyle(
                                                fontWeight: FontWeight.w700,
                                                fontSize: 13,
                                              ),
                                            ),
                                          ),
                                          Text(
                                            (e['requested_date']?.toString() ??
                                                            '')
                                                        .length >=
                                                    10
                                                ? (e['requested_date']
                                                          as String)
                                                      .substring(0, 10)
                                                : '',
                                            style: const TextStyle(
                                              fontSize: 10,
                                              color: Colors.grey,
                                            ),
                                          ),
                                        ],
                                      ),
                                      const SizedBox(height: 2),
                                      Container(
                                        padding: const EdgeInsets.symmetric(
                                          horizontal: 8,
                                          vertical: 3,
                                        ),
                                        decoration: BoxDecoration(
                                          color: c.withValues(alpha: 0.1),
                                          borderRadius: BorderRadius.circular(
                                            10,
                                          ),
                                        ),
                                        child: Text(
                                          label,
                                          style: TextStyle(
                                            fontSize: 10,
                                            fontWeight: FontWeight.w700,
                                            color: c,
                                          ),
                                        ),
                                      ),
                                      const SizedBox(height: 8),
                                      // Route
                                      Row(
                                        children: [
                                          const Icon(
                                            Icons.location_on,
                                            size: 14,
                                            color: Colors.grey,
                                          ),
                                          const SizedBox(width: 4),
                                          Expanded(
                                            child: Text(
                                              '${e['pickup_location'] ?? '—'} → ${e['destination'] ?? '—'}',
                                              style: const TextStyle(
                                                fontSize: 12,
                                                color: Colors.grey,
                                              ),
                                            ),
                                          ),
                                        ],
                                      ),
                                      // Driver
                                      if ((e['driver_name']?.toString() ?? '')
                                          .isNotEmpty)
                                        Row(
                                          children: [
                                            const Icon(
                                              Icons.person_outline,
                                              size: 13,
                                              color: Colors.grey,
                                            ),
                                            const SizedBox(width: 4),
                                            Text(
                                              e['driver_name'].toString(),
                                              style: const TextStyle(
                                                fontSize: 12,
                                                color: Colors.grey,
                                              ),
                                            ),
                                            if ((e['vehicle_plate']
                                                        ?.toString() ??
                                                    '')
                                                .isNotEmpty) ...[
                                              const Text(
                                                ' • ',
                                                style: TextStyle(
                                                  color: Colors.grey,
                                                ),
                                              ),
                                              const Icon(
                                                Icons.directions_car,
                                                size: 13,
                                                color: Colors.grey,
                                              ),
                                              const SizedBox(width: 2),
                                              Text(
                                                e['vehicle_plate'].toString(),
                                                style: const TextStyle(
                                                  fontSize: 12,
                                                  color: Colors.grey,
                                                ),
                                              ),
                                            ],
                                          ],
                                        ),
                                      // KG + Cost
                                      if (kg > 0 || cost > 0)
                                        Row(
                                          children: [
                                            if (kg > 0) ...[
                                              const Icon(
                                                Icons.scale_rounded,
                                                size: 13,
                                                color: Colors.blue,
                                              ),
                                              const SizedBox(width: 4),
                                              Text(
                                                '${kg.toStringAsFixed(1)} kg',
                                                style: const TextStyle(
                                                  fontSize: 12,
                                                  fontWeight: FontWeight.w700,
                                                  color: Colors.blue,
                                                ),
                                              ),
                                              const SizedBox(width: 10),
                                            ],
                                            if (cost > 0) ...[
                                              const Icon(
                                                Icons.payments_outlined,
                                                size: 13,
                                                color: Colors.green,
                                              ),
                                              const SizedBox(width: 4),
                                              Text(
                                                'ETB ${cost.toStringAsFixed(0)}',
                                                style: const TextStyle(
                                                  fontSize: 12,
                                                  fontWeight: FontWeight.w700,
                                                  color: Colors.green,
                                                ),
                                              ),
                                            ],
                                          ],
                                        ),
                                      // Receipt image
                                      if (imgUrl.isNotEmpty) ...[
                                        const SizedBox(height: 8),
                                        GestureDetector(
                                          onTap: () => showDialog(
                                            context: context,
                                            builder: (_) => Dialog(
                                              child: ClipRRect(
                                                borderRadius:
                                                    BorderRadius.circular(14),
                                                child: Image.network(
                                                  imgUrl.startsWith('http')
                                                      ? imgUrl
                                                      : 'https://yekacleansing.gov.et$imgUrl',
                                                  fit: BoxFit.contain,
                                                ),
                                              ),
                                            ),
                                          ),
                                          child: ClipRRect(
                                            borderRadius: BorderRadius.circular(
                                              10,
                                            ),
                                            child: Image.network(
                                              imgUrl.startsWith('http')
                                                  ? imgUrl
                                                  : 'https://yekacleansing.gov.et$imgUrl',
                                              height: 100,
                                              width: double.infinity,
                                              fit: BoxFit.cover,
                                              errorBuilder: (_, __, ___) =>
                                                  Container(
                                                    height: 40,
                                                    color: Colors.grey.shade200,
                                                    child: const Center(
                                                      child: Text(
                                                        'Receipt Photo',
                                                        style: TextStyle(
                                                          color: Colors.grey,
                                                          fontSize: 11,
                                                        ),
                                                      ),
                                                    ),
                                                  ),
                                            ),
                                          ),
                                        ),
                                      ],
                                      // ACTION BUTTONS
                                      if (needsPickup) ...[
                                        const SizedBox(height: 10),
                                        const Divider(height: 1),
                                        const SizedBox(height: 10),
                                        const Text(
                                          '🚛 Driver has arrived with the truck — confirm waste pickup:',
                                          style: TextStyle(
                                            fontSize: 12,
                                            fontWeight: FontWeight.w600,
                                          ),
                                        ),
                                        const SizedBox(height: 8),
                                        Row(
                                          children: [
                                            Expanded(
                                              child: OutlinedButton.icon(
                                                onPressed: () =>
                                                    _confirmPickup(e, false),
                                                icon: const Icon(
                                                  Icons.close,
                                                  size: 15,
                                                ),
                                                label: const Text('Not Here'),
                                                style: OutlinedButton.styleFrom(
                                                  foregroundColor: Colors.red,
                                                  side: const BorderSide(
                                                    color: Colors.red,
                                                  ),
                                                  shape: RoundedRectangleBorder(
                                                    borderRadius:
                                                        BorderRadius.circular(
                                                          10,
                                                        ),
                                                  ),
                                                  padding:
                                                      const EdgeInsets.symmetric(
                                                        vertical: 10,
                                                      ),
                                                ),
                                              ),
                                            ),
                                            const SizedBox(width: 10),
                                            Expanded(
                                              child: ElevatedButton.icon(
                                                onPressed: () =>
                                                    _confirmPickup(e, true),
                                                icon: const Icon(
                                                  Icons.check,
                                                  size: 15,
                                                ),
                                                label: const Text(
                                                  'Confirm Pickup',
                                                ),
                                                style: ElevatedButton.styleFrom(
                                                  backgroundColor: Colors.green,
                                                  foregroundColor: Colors.white,
                                                  shape: RoundedRectangleBorder(
                                                    borderRadius:
                                                        BorderRadius.circular(
                                                          10,
                                                        ),
                                                  ),
                                                  padding:
                                                      const EdgeInsets.symmetric(
                                                        vertical: 10,
                                                      ),
                                                ),
                                              ),
                                            ),
                                          ],
                                        ),
                                      ],
                                      if (needsVerify) ...[
                                        const SizedBox(height: 10),
                                        const Divider(height: 1),
                                        const SizedBox(height: 10),
                                        const Text(
                                          '📄 Driver submitted receipt — verify the collected waste:',
                                          style: TextStyle(
                                            fontSize: 12,
                                            fontWeight: FontWeight.w600,
                                          ),
                                        ),
                                        const SizedBox(height: 8),
                                        Row(
                                          children: [
                                            Expanded(
                                              child: OutlinedButton.icon(
                                                onPressed: () =>
                                                    _verifyReceipt(e, false),
                                                icon: const Icon(
                                                  Icons.edit,
                                                  size: 15,
                                                ),
                                                label: const Text(
                                                  'Request Fix',
                                                ),
                                                style: OutlinedButton.styleFrom(
                                                  foregroundColor:
                                                      Colors.orange,
                                                  side: const BorderSide(
                                                    color: Colors.orange,
                                                  ),
                                                  shape: RoundedRectangleBorder(
                                                    borderRadius:
                                                        BorderRadius.circular(
                                                          10,
                                                        ),
                                                  ),
                                                  padding:
                                                      const EdgeInsets.symmetric(
                                                        vertical: 10,
                                                      ),
                                                ),
                                              ),
                                            ),
                                            const SizedBox(width: 10),
                                            Expanded(
                                              child: ElevatedButton.icon(
                                                onPressed: () =>
                                                    _verifyReceipt(e, true),
                                                icon: const Icon(
                                                  Icons.verified,
                                                  size: 15,
                                                ),
                                                label: const Text(
                                                  'Verify Receipt',
                                                ),
                                                style: ElevatedButton.styleFrom(
                                                  backgroundColor: Colors.blue,
                                                  foregroundColor: Colors.white,
                                                  shape: RoundedRectangleBorder(
                                                    borderRadius:
                                                        BorderRadius.circular(
                                                          10,
                                                        ),
                                                  ),
                                                  padding:
                                                      const EdgeInsets.symmetric(
                                                        vertical: 10,
                                                      ),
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
                            },
                          ),
                        ),
                ),
              ],
            ),
    );
  }
}
