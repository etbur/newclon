import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../theme/app_colors.dart';
import '../widgets/app_header.dart';

class MoreTab extends StatelessWidget {
  final VoidCallback onLogout;
  const MoreTab({super.key, required this.onLogout});

  @override
  Widget build(BuildContext context) {
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    final sections = [
      _S(
        'Vehicles',
        Icons.directions_car,
        const Color(0xFF4F46E5),
        () => _push(context, _VehiclesPage()),
      ),
      _S(
        'Capital',
        Icons.account_balance,
        Colors.purple,
        () => _push(context, _CapitalPage()),
      ),
      _S(
        'Monthly Receipt',
        Icons.receipt_long,
        Colors.pink,
        () => _push(context, _MonthlyPage()),
      ),
      _S(
        'Reports',
        Icons.bar_chart,
        Colors.cyan,
        () => _push(context, _ReportsPage()),
      ),
      _S(
        'Payroll Report',
        Icons.people,
        Colors.teal,
        () => _push(context, _PayrollPage()),
      ),
    ];
    return CustomScrollView(
      slivers: [
        SliverToBoxAdapter(
          child: AppHeader(name: u?.name ?? '', subtitle: 'More Options'),
        ),
        SliverPadding(
          padding: const EdgeInsets.fromLTRB(16, 18, 16, 14),
          sliver: SliverGrid(
            gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
              crossAxisCount: 3,
              mainAxisSpacing: 12,
              crossAxisSpacing: 12,
              childAspectRatio: 0.96,
            ),
            delegate: SliverChildBuilderDelegate((ctx, i) {
              final s = sections[i];
              return Material(
                color: AppColors.surface,
                borderRadius: BorderRadius.circular(18),
                child: InkWell(
                  onTap: s.onTap,
                  borderRadius: BorderRadius.circular(18),
                  child: Container(
                    padding: const EdgeInsets.all(10),
                    decoration: BoxDecoration(
                      borderRadius: BorderRadius.circular(18),
                      border: Border.all(color: AppColors.border),
                      boxShadow: [
                        BoxShadow(
                          color: Colors.black.withValues(alpha: 0.03),
                          blurRadius: 10,
                          offset: const Offset(0, 3),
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
                            borderRadius: BorderRadius.circular(14),
                          ),
                          child: Icon(s.icon, color: s.color, size: 23),
                        ),
                        const SizedBox(height: 10),
                        Text(
                          s.label,
                          style: const TextStyle(
                            fontSize: 11.5,
                            fontWeight: FontWeight.w700,
                            color: AppColors.textPrimary,
                          ),
                          textAlign: TextAlign.center,
                          maxLines: 2,
                          overflow: TextOverflow.ellipsis,
                        ),
                      ],
                    ),
                  ),
                ),
              );
            }, childCount: sections.length),
          ),
        ),
        // Profile
        SliverToBoxAdapter(
          child: Padding(
            padding: const EdgeInsets.fromLTRB(16, 4, 16, 0),
            child: Container(
              padding: const EdgeInsets.all(18),
              decoration: BoxDecoration(
                color: AppColors.surface,
                borderRadius: BorderRadius.circular(20),
                border: Border.all(color: AppColors.border),
                boxShadow: [
                  BoxShadow(
                    color: Colors.black.withValues(alpha: 0.03),
                    blurRadius: 10,
                    offset: const Offset(0, 3),
                  ),
                ],
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text(
                    'Account',
                    style: TextStyle(
                      fontWeight: FontWeight.w800,
                      fontSize: 14,
                      color: AppColors.textPrimary,
                    ),
                  ),
                  const SizedBox(height: 14),
                  Row(
                    children: [
                      CircleAvatar(
                        radius: 22,
                        backgroundColor:
                            AppColors.primary.withValues(alpha: 0.12),
                        child: Text(
                          (u?.name ?? 'W')[0].toUpperCase(),
                          style: const TextStyle(
                            fontWeight: FontWeight.w800,
                            fontSize: 17,
                            color: AppColors.primary,
                          ),
                        ),
                      ),
                      const SizedBox(width: 12),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              u?.name ?? '',
                              style: const TextStyle(
                                fontWeight: FontWeight.w700,
                                fontSize: 14.5,
                                color: AppColors.textPrimary,
                              ),
                            ),
                            const SizedBox(height: 2),
                            Text(
                              u?.role ?? '',
                              style: const TextStyle(
                                fontSize: 12,
                                color: AppColors.textSecondary,
                                fontWeight: FontWeight.w500,
                              ),
                            ),
                          ],
                        ),
                      ),
                    ],
                  ),
                  const Divider(height: 26, color: AppColors.border),
                  InkWell(
                    borderRadius: BorderRadius.circular(12),
                    onTap: () async {
                      final ok = await showDialog<bool>(
                        context: context,
                        builder: (_) => AlertDialog(
                          shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(20),
                          ),
                          title: const Text(
                            'Logout',
                            style: TextStyle(fontWeight: FontWeight.w800),
                          ),
                          content: const Text(
                            'Are you sure you want to sign out of your account?',
                          ),
                          actions: [
                            TextButton(
                              onPressed: () => Navigator.pop(context, false),
                              child: const Text('Cancel'),
                            ),
                            ElevatedButton(
                              style: ElevatedButton.styleFrom(
                                backgroundColor: AppColors.error,
                              ),
                              onPressed: () => Navigator.pop(context, true),
                              child: const Text('Logout'),
                            ),
                          ],
                        ),
                      );
                      if (ok == true) onLogout();
                    },
                    child: Padding(
                      padding: const EdgeInsets.symmetric(vertical: 6),
                      child: Row(
                        children: [
                          Container(
                            padding: const EdgeInsets.all(8),
                            decoration: BoxDecoration(
                              color: AppColors.errorBg,
                              borderRadius: BorderRadius.circular(10),
                            ),
                            child: const Icon(
                              Icons.logout_rounded,
                              color: AppColors.error,
                              size: 18,
                            ),
                          ),
                          const SizedBox(width: 12),
                          const Text(
                            'Sign Out',
                            style: TextStyle(
                              color: AppColors.error,
                              fontWeight: FontWeight.w700,
                              fontSize: 14,
                            ),
                          ),
                          const Spacer(),
                          const Icon(
                            Icons.chevron_right_rounded,
                            color: AppColors.textMuted,
                            size: 20,
                          ),
                        ],
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
        const SliverToBoxAdapter(child: SizedBox(height: 20)),
      ],
    );
  }

  void _push(BuildContext ctx, Widget page) =>
      Navigator.push(ctx, MaterialPageRoute(builder: (_) => page));
}

class _S {
  final String label;
  final IconData icon;
  final Color color;
  final VoidCallback onTap;
  const _S(this.label, this.icon, this.color, this.onTap);
}

// ── Vehicles ─────────────────────────────────────────────────────────────────
class _VehiclesPage extends StatefulWidget {
  @override
  State<_VehiclesPage> createState() => _VehiclesPageState();
}

class _VehiclesPageState extends State<_VehiclesPage> {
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
    final data = await ApiService.getVehicles(u.id);
    setState(() {
      _items = data;
      _loading = false;
    });
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(
        'Vehicles (${_items.length})',
        style: const TextStyle(fontWeight: FontWeight.w700),
      ),
      actions: [IconButton(icon: const Icon(Icons.refresh), onPressed: _load)],
    ),
    body: _loading
        ? const Center(child: CircularProgressIndicator())
        : _items.isEmpty
        ? const Center(
            child: Text('No vehicles', style: TextStyle(color: Colors.grey)),
          )
        : ListView.builder(
            padding: const EdgeInsets.all(14),
            itemCount: _items.length,
            itemBuilder: (_, i) {
              final e = _items[i];
              final status = e['status']?.toString() ?? '';
              final c = status == 'Available'
                  ? Colors.green
                  : status == 'Assigned'
                  ? Colors.blue
                  : Colors.grey;
              return Container(
                margin: const EdgeInsets.only(bottom: 10),
                decoration: BoxDecoration(
                  color: Colors.white,
                  borderRadius: BorderRadius.circular(14),
                  border: Border(left: BorderSide(color: c, width: 4)),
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
                              style: const TextStyle(
                                fontWeight: FontWeight.w700,
                                fontSize: 14,
                              ),
                            ),
                          ),
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 8,
                              vertical: 3,
                            ),
                            decoration: BoxDecoration(
                              color: c.withValues(alpha: 0.1),
                              borderRadius: BorderRadius.circular(20),
                            ),
                            child: Text(
                              status,
                              style: TextStyle(
                                fontSize: 10,
                                fontWeight: FontWeight.w700,
                                color: c,
                              ),
                            ),
                          ),
                        ],
                      ),
                      Text(
                        '${e['vehicleType'] ?? '—'}  •  ${e['model'] ?? '—'}',
                        style: const TextStyle(
                          fontSize: 12,
                          color: Colors.grey,
                        ),
                      ),
                      if ((e['driverName']?.toString() ?? '').isNotEmpty)
                        Text(
                          'Driver: ${e['driverName']}',
                          style: const TextStyle(
                            fontSize: 12,
                            color: Colors.grey,
                          ),
                        ),
                    ],
                  ),
                ),
              );
            },
          ),
  );
}

// ── Capital ───────────────────────────────────────────────────────────────────
class _CapitalPage extends StatefulWidget {
  @override
  State<_CapitalPage> createState() => _CapitalPageState();
}

class _CapitalPageState extends State<_CapitalPage> {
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
    final d = await ApiService.getCapital(u.id);
    setState(() {
      _d = d;
      _loading = false;
    });
  }

  void _showAdd() {
    final tN = ValueNotifier<String>('Income'),
        descC = TextEditingController(),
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
                valueListenable: tN,
                builder: (_, v, __) => Row(
                  children: [
                    Expanded(
                      child: GestureDetector(
                        onTap: () => tN.value = 'Income',
                        child: Container(
                          padding: const EdgeInsets.symmetric(vertical: 10),
                          decoration: BoxDecoration(
                            color: v == 'Income'
                                ? Colors.green
                                : Colors.grey.shade100,
                            borderRadius: BorderRadius.circular(8),
                          ),
                          alignment: Alignment.center,
                          child: Text(
                            'Income',
                            style: TextStyle(
                              fontWeight: FontWeight.w700,
                              color: v == 'Income' ? Colors.white : Colors.grey,
                            ),
                          ),
                        ),
                      ),
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: GestureDetector(
                        onTap: () => tN.value = 'Expense',
                        child: Container(
                          padding: const EdgeInsets.symmetric(vertical: 10),
                          decoration: BoxDecoration(
                            color: v == 'Expense'
                                ? Colors.red
                                : Colors.grey.shade100,
                            borderRadius: BorderRadius.circular(8),
                          ),
                          alignment: Alignment.center,
                          child: Text(
                            'Expense',
                            style: TextStyle(
                              fontWeight: FontWeight.w700,
                              color: v == 'Expense'
                                  ? Colors.white
                                  : Colors.grey,
                            ),
                          ),
                        ),
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(height: 10),
              TextField(
                controller: descC,
                decoration: const InputDecoration(
                  hintText: 'Description *',
                  border: OutlineInputBorder(),
                  contentPadding: EdgeInsets.all(12),
                ),
              ),
              const SizedBox(height: 8),
              TextField(
                controller: amtC,
                keyboardType: TextInputType.number,
                decoration: const InputDecoration(
                  hintText: 'Amount (ETB) *',
                  border: OutlineInputBorder(),
                  contentPadding: EdgeInsets.all(12),
                ),
              ),
              const SizedBox(height: 8),
              TextField(
                controller: catC,
                decoration: const InputDecoration(
                  hintText: 'Category (optional)',
                  border: OutlineInputBorder(),
                  contentPadding: EdgeInsets.all(12),
                ),
              ),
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
                    await ApiService.addCapital(
                      userId: u.id,
                      type: tN.value,
                      description: descC.text,
                      amount: amt,
                      category: catC.text,
                    );
                    _load();
                  },
                  style: ElevatedButton.styleFrom(
                    backgroundColor: const Color(0xFF4F46E5),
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
    final inc = (_d['totalIncome'] as num?)?.toDouble() ?? 0;
    final exp = (_d['totalExpense'] as num?)?.toDouble() ?? 0;
    final bal = (_d['balance'] as num?)?.toDouble() ?? 0;
    final txns = (_d['transactions'] as List<dynamic>?) ?? [];
    return Scaffold(
      appBar: AppBar(
        title: const Text(
          'Capital Ledger',
          style: TextStyle(fontWeight: FontWeight.w700),
        ),
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _load),
        ],
      ),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: _showAdd,
        icon: const Icon(Icons.add),
        label: const Text('Add'),
        backgroundColor: const Color(0xFF4F46E5),
        foregroundColor: Colors.white,
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : ListView(
              padding: const EdgeInsets.all(14),
              children: [
                Row(
                  children: [
                    Expanded(
                      child: _kCard(
                        'Income',
                        inc.toStringAsFixed(0),
                        Icons.arrow_upward,
                        Colors.green,
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: _kCard(
                        'Expense',
                        exp.toStringAsFixed(0),
                        Icons.arrow_downward,
                        Colors.red,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                _kCard(
                  'Balance',
                  '${bal >= 0 ? '' : '-'}${bal.abs().toStringAsFixed(0)} ETB',
                  Icons.account_balance_wallet,
                  bal >= 0 ? Colors.teal : Colors.red,
                ),
                const SizedBox(height: 16),
                ...txns.map((t) {
                  final type = (t['transactionType'] ?? '')
                      .toString()
                      .toLowerCase();
                  final c = type == 'income' ? Colors.green : Colors.red;
                  return Container(
                    margin: const EdgeInsets.only(bottom: 8),
                    decoration: BoxDecoration(
                      color: Colors.white,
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
                        style: const TextStyle(
                          fontWeight: FontWeight.w600,
                          fontSize: 13,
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
    );
  }
}

Widget _kCard(String l, String v, IconData i, Color c) => Container(
  padding: const EdgeInsets.all(14),
  decoration: BoxDecoration(
    color: Colors.white,
    borderRadius: BorderRadius.circular(14),
    boxShadow: [
      BoxShadow(color: Colors.black.withValues(alpha: 0.05), blurRadius: 8),
    ],
  ),
  child: Row(
    children: [
      Container(
        width: 40,
        height: 40,
        decoration: BoxDecoration(
          color: c.withValues(alpha: 0.12),
          borderRadius: BorderRadius.circular(10),
        ),
        child: Icon(i, color: c, size: 20),
      ),
      const SizedBox(width: 10),
      Expanded(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              v,
              style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w800),
            ),
            Text(l, style: const TextStyle(fontSize: 10, color: Colors.grey)),
          ],
        ),
      ),
    ],
  ),
);

// ── Monthly Receipts ──────────────────────────────────────────────────────────
class _MonthlyPage extends StatefulWidget {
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
    final data = await ApiService.getMonthlyReceipts(u.id);
    setState(() {
      _items = data;
      _loading = false;
    });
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
              TextField(
                controller: rnC,
                decoration: const InputDecoration(
                  hintText: 'Receipt Number *',
                  border: OutlineInputBorder(),
                  contentPadding: EdgeInsets.all(12),
                ),
              ),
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
              TextField(
                controller: totC,
                keyboardType: TextInputType.number,
                decoration: const InputDecoration(
                  hintText: 'Total Amount (ETB)',
                  border: OutlineInputBorder(),
                  contentPadding: EdgeInsets.all(12),
                ),
              ),
              const SizedBox(height: 8),
              TextField(
                controller: paidC,
                keyboardType: TextInputType.number,
                decoration: const InputDecoration(
                  hintText: 'Paid Amount (ETB)',
                  border: OutlineInputBorder(),
                  contentPadding: EdgeInsets.all(12),
                ),
              ),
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
                    await ApiService.addMonthlyReceipt(
                      userId: u.id,
                      receiptNumber: rnC.text,
                      month: mN.value,
                      year: yN.value,
                      totalAmount: double.tryParse(totC.text) ?? 0,
                      paidAmount: double.tryParse(paidC.text) ?? 0,
                    );
                    _load();
                  },
                  style: ElevatedButton.styleFrom(
                    backgroundColor: const Color(0xFF4F46E5),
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

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(
        'Monthly Receipts (${_items.length})',
        style: const TextStyle(fontWeight: FontWeight.w700),
      ),
      actions: [IconButton(icon: const Icon(Icons.refresh), onPressed: _load)],
    ),
    floatingActionButton: FloatingActionButton.extended(
      onPressed: _showAdd,
      icon: const Icon(Icons.add),
      label: const Text('Add'),
      backgroundColor: const Color(0xFF4F46E5),
      foregroundColor: Colors.white,
    ),
    body: _loading
        ? const Center(child: CircularProgressIndicator())
        : _items.isEmpty
        ? const Center(
            child: Text(
              'No monthly receipts',
              style: TextStyle(color: Colors.grey),
            ),
          )
        : ListView.builder(
            padding: const EdgeInsets.fromLTRB(14, 14, 14, 80),
            itemCount: _items.length,
            itemBuilder: (_, i) {
              final e = _items[i];
              final status = e['status']?.toString() ?? 'Pending';
              final c = status == 'Paid'
                  ? Colors.green
                  : status.contains('Approved')
                  ? Colors.teal
                  : Colors.orange;
              return Container(
                margin: const EdgeInsets.only(bottom: 10),
                decoration: BoxDecoration(
                  color: Colors.white,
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
                              style: const TextStyle(
                                fontWeight: FontWeight.w700,
                                fontSize: 13,
                              ),
                            ),
                          ),
                          Container(
                            padding: const EdgeInsets.symmetric(
                              horizontal: 8,
                              vertical: 3,
                            ),
                            decoration: BoxDecoration(
                              color: c.withValues(alpha: 0.12),
                              borderRadius: BorderRadius.circular(20),
                            ),
                            child: Text(
                              status,
                              style: TextStyle(
                                fontSize: 10,
                                fontWeight: FontWeight.w700,
                                color: c,
                              ),
                            ),
                          ),
                        ],
                      ),
                      const SizedBox(height: 4),
                      Text(
                        '${e['month'] ?? '—'} ${e['year'] ?? ''}',
                        style: const TextStyle(
                          fontSize: 12,
                          color: Colors.grey,
                        ),
                      ),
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
                        const SizedBox(height: 8),
                        SizedBox(
                          width: double.infinity,
                          child: OutlinedButton.icon(
                            onPressed: () async {
                              await ApiService.approveMonthlyReceipt(e['id']);
                              _load();
                            },
                            icon: const Icon(Icons.check, size: 15),
                            label: const Text('Level-1 Approve'),
                            style: OutlinedButton.styleFrom(
                              foregroundColor: Colors.teal,
                              side: const BorderSide(color: Colors.teal),
                              padding: const EdgeInsets.symmetric(vertical: 8),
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
  );
}

// ── Reports ───────────────────────────────────────────────────────────────────
class _ReportsPage extends StatefulWidget {
  @override
  State<_ReportsPage> createState() => _ReportsPageState();
}

class _ReportsPageState extends State<_ReportsPage> {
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
    final d = await ApiService.getReports(u.id);
    setState(() {
      _d = d;
      _loading = false;
    });
  }

  @override
  Widget build(BuildContext context) {
    final rec = (_d['receipts'] as Map?)?.cast<String, dynamic>() ?? {};
    final tr = (_d['transport'] as Map?)?.cast<String, dynamic>() ?? {};
    final trend = (_d['trend'] as List<dynamic>?) ?? [];
    return Scaffold(
      appBar: AppBar(
        title: const Text(
          'Reports & Analytics',
          style: TextStyle(fontWeight: FontWeight.w700),
        ),
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _load),
        ],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : ListView(
              padding: const EdgeInsets.all(14),
              children: [
                const Text(
                  'Receipts',
                  style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
                ),
                const SizedBox(height: 8),
                Row(
                  children: [
                    Expanded(
                      child: _kCard(
                        'Total',
                        '${rec['total'] ?? 0}',
                        Icons.receipt_long,
                        const Color(0xFF4F46E5),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: _kCard(
                        'Pending',
                        '${rec['pending'] ?? 0}',
                        Icons.pending,
                        Colors.orange,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: _kCard(
                        'Total KG',
                        '${(rec['totalKg'] as num?)?.toStringAsFixed(1) ?? 0} kg',
                        Icons.scale,
                        Colors.blue,
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: _kCard(
                        'Amount',
                        '${(rec['totalAmount'] as num?)?.toStringAsFixed(0) ?? 0} ETB',
                        Icons.payments,
                        Colors.purple,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 20),
                const Text(
                  'Transport',
                  style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
                ),
                const SizedBox(height: 8),
                Row(
                  children: [
                    Expanded(
                      child: _kCard(
                        'Total',
                        '${tr['total'] ?? 0}',
                        Icons.local_shipping,
                        Colors.orange,
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: _kCard(
                        'Paid',
                        '${tr['paid'] ?? 0}',
                        Icons.check,
                        Colors.green,
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 10),
                Row(
                  children: [
                    Expanded(
                      child: _kCard(
                        'Total KG',
                        '${(tr['totalKg'] as num?)?.toStringAsFixed(1) ?? 0} kg',
                        Icons.scale,
                        Colors.blue,
                      ),
                    ),
                    const SizedBox(width: 10),
                    Expanded(
                      child: _kCard(
                        'Cost',
                        '${(tr['totalCost'] as num?)?.toStringAsFixed(0) ?? 0} ETB',
                        Icons.monetization_on,
                        Colors.teal,
                      ),
                    ),
                  ],
                ),
                if (trend.isNotEmpty) ...[
                  const SizedBox(height: 20),
                  const Text(
                    'Monthly Trend (Last 6 months)',
                    style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
                  ),
                  const SizedBox(height: 8),
                  Container(
                    padding: const EdgeInsets.all(14),
                    decoration: BoxDecoration(
                      color: Colors.white,
                      borderRadius: BorderRadius.circular(14),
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
                                        borderRadius: BorderRadius.circular(7),
                                      ),
                                    ),
                                    FractionallySizedBox(
                                      widthFactor: maxKg > 0
                                          ? (kg / maxKg).clamp(0.0, 1.0)
                                          : 0,
                                      child: Container(
                                        height: 14,
                                        decoration: BoxDecoration(
                                          color: const Color(0xFF4F46E5),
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
    );
  }
}

// ── Payroll ───────────────────────────────────────────────────────────────────
class _PayrollPage extends StatefulWidget {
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
    final data = await ApiService.getPayroll(u.id);
    setState(() {
      _items = data;
      _loading = false;
    });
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
      appBar: AppBar(
        title: Text(
          'Payroll Report (${_items.length})',
          style: const TextStyle(fontWeight: FontWeight.w700),
        ),
        actions: [
          IconButton(icon: const Icon(Icons.refresh), onPressed: _load),
        ],
      ),
      body: _loading
          ? const Center(child: CircularProgressIndicator())
          : _items.isEmpty
          ? const Center(
              child: Text(
                'No payroll records',
                style: TextStyle(color: Colors.grey),
              ),
            )
          : Column(
              children: [
                Padding(
                  padding: const EdgeInsets.fromLTRB(14, 12, 14, 0),
                  child: Row(
                    children: [
                      Expanded(
                        child: _kCard(
                          'Total Payroll',
                          '${totalNet.toStringAsFixed(0)} ETB',
                          Icons.payments,
                          const Color(0xFF4F46E5),
                        ),
                      ),
                      const SizedBox(width: 10),
                      Expanded(
                        child: _kCard(
                          'Paid',
                          '$paidCount / ${_items.length}',
                          Icons.check_circle,
                          Colors.green,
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
                      final c = status == 'Paid' ? Colors.green : Colors.orange;
                      return Container(
                        margin: const EdgeInsets.only(bottom: 10),
                        decoration: BoxDecoration(
                          color: Colors.white,
                          borderRadius: BorderRadius.circular(14),
                          border: Border(left: BorderSide(color: c, width: 4)),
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
                                      style: const TextStyle(
                                        fontWeight: FontWeight.w700,
                                        fontSize: 13,
                                      ),
                                    ),
                                  ),
                                  Container(
                                    padding: const EdgeInsets.symmetric(
                                      horizontal: 8,
                                      vertical: 3,
                                    ),
                                    decoration: BoxDecoration(
                                      color: c.withValues(alpha: 0.12),
                                      borderRadius: BorderRadius.circular(20),
                                    ),
                                    child: Text(
                                      status,
                                      style: TextStyle(
                                        fontSize: 10,
                                        fontWeight: FontWeight.w700,
                                        color: c,
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                              Text(
                                '${e['employeeCode'] ?? '—'}  •  ${e['department'] ?? '—'}',
                                style: const TextStyle(
                                  fontSize: 12,
                                  color: Colors.grey,
                                ),
                              ),
                              Text(
                                '${e['month'] ?? '—'} ${e['year'] ?? ''}',
                                style: const TextStyle(
                                  fontSize: 12,
                                  color: Colors.grey,
                                ),
                              ),
                              Row(
                                children: [
                                  Expanded(
                                    child: Text(
                                      'Basic: ${(e['basicSalary'] as num?)?.toStringAsFixed(0) ?? '0'} ETB',
                                      style: const TextStyle(
                                        fontSize: 12,
                                        color: Colors.grey,
                                      ),
                                    ),
                                  ),
                                  Expanded(
                                    child: Text(
                                      'Net: ${(e['netSalary'] as num?)?.toStringAsFixed(0) ?? '0'} ETB',
                                      style: TextStyle(
                                        fontSize: 12,
                                        fontWeight: FontWeight.w600,
                                        color: Colors.green.shade700,
                                      ),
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
    );
  }
}
