import 'dart:typed_data';
import 'package:flutter/material.dart';
import 'package:flutter/scheduler.dart';
import 'package:provider/provider.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';
import 'package:image_picker/image_picker.dart';
import 'package:flutter_animate/flutter_animate.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../theme/app_colors.dart';
import '../widgets/language_button.dart';
import '../widgets/reject_trip_dialog.dart';
import 'profile_screen.dart';

class PrivateCompanyScreen extends StatefulWidget {
  const PrivateCompanyScreen({super.key});
  @override
  State<PrivateCompanyScreen> createState() => _PrivateCompanyScreenState();
}

class _PrivateCompanyScreenState extends State<PrivateCompanyScreen>
    with SingleTickerProviderStateMixin {
  late TabController _tabs;
  final _api = ApiService();
  Map<String, dynamic>? _companyInfo;
  List<Map<String, dynamic>> _receipts  = [];
  List<Map<String, dynamic>> _weredas   = [];
  List<Map<String, dynamic>> _vehicles  = [];
  List<Map<String, dynamic>> _requests  = [];
  bool _loading         = true;
  bool _submitting      = false;
  bool _requestsLoading = false;
  String? _loadError;
  double _pricePerKg    = 1.4;
  int _currentIndex     = 0; // 0=tabs  1=requests  2=profile
  final _formKey       = GlobalKey<FormState>();
  int?  _weredaId;
  int?  _vehicleId;
  List<XFile> _images  = [];
  final _kgCtrl        = TextEditingController();
  final _receiptNoCtrl = TextEditingController();
  final _notesCtrl     = TextEditingController();
  DateTime  _date = DateTime.now();
  TimeOfDay _time = TimeOfDay.now();

  @override
  void initState() {
    super.initState();
    _tabs = TabController(length: 3, vsync: this);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      _loadAll();
      _loadRequests();
    });
  }

  @override
  void dispose() {
    _tabs.dispose();
    _kgCtrl.dispose();
    _receiptNoCtrl.dispose();
    _notesCtrl.dispose();
    super.dispose();
  }

  Future<void> _loadAll() async {
    setState(() { _loading = true; _loadError = null; });
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) { setState(() => _loading = false); return; }
    try {
      final info     = await _api.getPrivateCompanyInfo(user.id);
      final rawList  = await _api.getPrivateReceipts(user.id);
      final weredas  = await _api.getWeredas();
      final vehicles = await _api.getVehicles();
      final price    = await _api.getPricePerKg();
      if (!mounted) return;
      setState(() {
        _companyInfo = info;
        _receipts    = rawList.map((r) => <String, dynamic>{
          ...r, 'total_amount': r['total_amount'] ?? r['price'] ?? 0,
        }).toList();
        _weredas     = weredas;
        _vehicles    = vehicles;
        _pricePerKg  = price;
        _loading     = false;
        _loadError   = info == null ? 'Company not linked yet.' : null;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() { _loading = false; _loadError = 'Connection error.'; });
    }
  }

  Future<void> _loadRequests() async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    setState(() => _requestsLoading = true);
    try {
      final trips = await _api.getDriverTransportRequests(user.id);
      if (mounted) setState(() { _requests = trips; _requestsLoading = false; });
    } catch (_) {
      if (mounted) setState(() => _requestsLoading = false);
    }
  }

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;
    if (_weredaId == null) { _snack('Please select a Wereda', Colors.red); return; }
    setState(() => _submitting = true);
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) { setState(() => _submitting = false); return; }
    List<String> urls = [];
    for (final img in _images) {
      final url = await _api.uploadImage(img);
      if (url != null) urls.add(url);
    }
    final imageUrl = urls.isNotEmpty ? urls.join(',') : null;
    final ok = await _api.submitPrivateReceipt(
      userId: user.id, weredaId: _weredaId!, vehicleId: _vehicleId,
      kilogram: double.tryParse(_kgCtrl.text) ?? 0, price: _pricePerKg,
      date: DateFormat('yyyy-MM-dd').format(_date),
      time: '${_time.hour.toString().padLeft(2,'0')}:${_time.minute.toString().padLeft(2,'0')}',
      notes: _notesCtrl.text, imageUrl: imageUrl,
      receiptNumber: _receiptNoCtrl.text.trim().isNotEmpty
          ? _receiptNoCtrl.text.trim().toUpperCase() : null,
    );
    setState(() => _submitting = false);
    if (!mounted) return;
    if (ok) {
      _snack('Receipt submitted!', AppColors.primary);
      _kgCtrl.clear(); _receiptNoCtrl.clear(); _notesCtrl.clear();
      setState(() { _weredaId = null; _vehicleId = null; _images = [];
        _date = DateTime.now(); _time = TimeOfDay.now(); });
      await _loadAll();
      _tabs.animateTo(1);
    } else {
      _snack('Submission failed.', Colors.red);
    }
  }

  Future<void> _acceptRequest(Map<String, dynamic> trip) async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    final r = await _api.acceptTransportRequest(
        trip['id'], driverId: user.id, driverName: user.name);
    if (mounted) {
      setState(() => trip['status'] = 'DriverAccepted');
      _snack(r['success'] == true ? 'Accepted' : (r['message'] ?? 'Failed'),
          r['success'] == true ? Colors.green : Colors.orange);
      if (r['success'] == true) _loadRequests();
    }
  }

  Future<void> _rejectRequest(Map<String, dynamic> trip) async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;

    final reqNum = trip['request_number']?.toString() ?? 'TR-${trip['id']}';
    final reason = await RejectTripDialog.show(
      context,
      requestNumber: reqNum,
      pickupLocation: trip['pickup_location']?.toString(),
      destination: trip['destination']?.toString(),
    );
    if (reason == null || reason.trim().isEmpty) return;

    final r = await _api.rejectTransportRequest(
        trip['id'], driverId: user.id, driverName: user.name, notes: reason.trim());
    if (mounted) {
      setState(() => _requests.removeWhere((t) => t['id'] == trip['id']));
      _snack(r['success'] == true ? '⚠️ Trip returned to dispatcher for reassignment.' : (r['message'] ?? 'Failed'),
          r['success'] == true ? Colors.orange : Colors.red);
      if (r['success'] == true) _loadRequests();
    }
  }

  Future<void> _pickupRequest(Map<String, dynamic> trip) async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    final r = await _api.markTransportPickedUp(
        trip['id'], driverId: user.id, driverName: user.name);
    if (mounted) {
      setState(() => trip['status'] = 'PickedUp');
      _snack(r['success'] == true ? 'Pickup confirmed' : (r['message'] ?? 'Failed'),
          r['success'] == true ? Colors.green : Colors.red);
      if (r['success'] == true) _loadRequests();
    }
  }

  Future<void> _openUploadSheet(Map<String, dynamic> trip) async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    if (_weredas.isEmpty) await _loadAll();
    if (!mounted) return;
    await showModalBottomSheet(
      context: context, isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (ctx) => _PrivateReceiptUploadSheet(
        trip: trip, user: user, api: _api,
        weredas: _weredas, pricePerKg: _pricePerKg,
        onDone: (ok, {String? msg}) {
          _snack(ok ? 'Receipt uploaded!' : (msg ?? 'Failed'),
              ok ? Colors.green : Colors.red);
          if (ok) _loadRequests();
        },
      ),
    );
  }

  void _snack(String msg, Color color) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(
      content: Text(msg), backgroundColor: color, behavior: SnackBarBehavior.floating));
  }

  double get _totalKg  => _receipts.fold(0, (s, r) =>
      s + (double.tryParse(r['kilogram']?.toString() ?? '0') ?? 0));
  double get _totalEtb => _receipts.fold(0, (s, r) =>
      s + (double.tryParse(r['total_amount']?.toString() ?? '0') ?? 0));
  int get _pendingCnt  => _receipts.where((r) =>
      (r['status'] ?? '') == 'Registered' || (r['status'] ?? '') == 'Pending').length;
  int get _paidCnt     => _receipts.where((r) => (r['status'] ?? '') == 'Paid').length;
  double get _thisMonthKg {
    final now = DateTime.now();
    return _receipts.fold(0, (s, r) {
      final p = (r['receipt_date']?.toString() ?? '').split('-');
      if (p.length >= 2 && int.tryParse(p[0]) == now.year &&
          int.tryParse(p[1]) == now.month) {
        return s + (double.tryParse(r['kilogram']?.toString() ?? '0') ?? 0);
      }
      return s;
    });
  }
  String get _companyName =>
      _companyInfo?['company_name']?.toString() ??
      Provider.of<AuthService>(context, listen: false).currentUser?.name ??
      'Private Company';

  // ── BUILD ──────────────────────────────────────────────────────────────────
  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    Widget body;
    if (_currentIndex == 2) {
      body = const ProfileScreen();
    } else if (_currentIndex == 1) {
      body = _buildRequestsTab(isDark);
    } else {
      body = _loading
          ? const Center(child: CircularProgressIndicator())
          : TabBarView(controller: _tabs, children: [
              _buildDashboard(isDark),
              _buildSubmitTab(isDark),
              _buildHistoryTab(isDark),
            ]);
    }
    return Scaffold(
      backgroundColor: isDark ? const Color(0xFF0F0E2A) : AppColors.background,
      appBar: AppBar(
        backgroundColor: Colors.transparent, elevation: 0, foregroundColor: Colors.white,
        flexibleSpace: Container(decoration: const BoxDecoration(gradient: AppColors.backgroundGradient)),
        title: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          const Text('Private Company', style: TextStyle(fontWeight: FontWeight.w800, fontSize: 16, color: Colors.white)),
          Text(_companyName, style: const TextStyle(fontSize: 11, color: Colors.white70)),
        ]),
        bottom: _currentIndex == 0 ? TabBar(
          controller: _tabs,
          indicatorColor: Colors.white, indicatorWeight: 3,
          labelColor: Colors.white, unselectedLabelColor: Colors.white60,
          labelStyle: const TextStyle(fontSize: 11, fontWeight: FontWeight.w600),
          tabs: const [
            Tab(icon: Icon(Icons.dashboard_outlined, size: 18), text: 'Dashboard'),
            Tab(icon: Icon(Icons.add_circle_outline, size: 18), text: 'Submit'),
            Tab(icon: Icon(Icons.history_rounded, size: 18), text: 'History'),
          ],
        ) : null,
        actions: [
          LanguageButton(isDark: true),
          IconButton(icon: const Icon(Icons.settings_rounded, color: Colors.white),
              onPressed: () => context.push('/settings')),
          IconButton(icon: const Icon(Icons.refresh, color: Colors.white),
              onPressed: () { _loadAll(); _loadRequests(); }),
        ],
      ),
      body: body,
      bottomNavigationBar: _PrivateBottomNav(
        currentIndex: _currentIndex, isDark: isDark,
        pendingRequests: _requests.where((t) =>
            ['DriverAssigned','DriverAccepted','PickedUp'].contains(t['status'])).length,
        onTap: (i) => SchedulerBinding.instance.addPostFrameCallback(
            (_) => setState(() { _currentIndex = i; if (i == 0) _tabs.animateTo(0); })),
      ),
    );
  }

  // ── DASHBOARD ──────────────────────────────────────────────────────────────
  Widget _buildDashboard(bool isDark) {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return const SizedBox.expand();
    return RefreshIndicator(
      onRefresh: _loadAll,
      child: ListView(padding: const EdgeInsets.fromLTRB(16, 16, 16, 100), children: [
        if (_loadError != null)
          Container(margin: const EdgeInsets.only(bottom: 14),
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(color: Colors.orange.withValues(alpha: 0.12),
              borderRadius: BorderRadius.circular(12),
              border: Border.all(color: Colors.orange.withValues(alpha: 0.4))),
            child: Row(children: [
              const Icon(Icons.info_outline, color: Colors.orange, size: 18),
              const SizedBox(width: 10),
              Expanded(child: Text(_loadError!,
                  style: TextStyle(color: Colors.orange[800], fontSize: 12))),
              TextButton(onPressed: _loadAll,
                  child: const Text('Retry', style: TextStyle(color: Colors.orange))),
            ])).animate().fadeIn(),
        // Company card
        Container(padding: const EdgeInsets.all(20),
          decoration: BoxDecoration(gradient: AppColors.cardGradient,
            borderRadius: BorderRadius.circular(20),
            boxShadow: [BoxShadow(color: AppColors.primary.withValues(alpha: 0.3),
                blurRadius: 16, offset: const Offset(0, 6))]),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Row(children: [
              Container(padding: const EdgeInsets.all(10),
                decoration: BoxDecoration(color: Colors.white.withValues(alpha: 0.2),
                    borderRadius: BorderRadius.circular(12)),
                child: const Icon(Icons.business_rounded, color: Colors.white, size: 26)),
              const SizedBox(width: 14),
              Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(_companyName, style: const TextStyle(color: Colors.white,
                    fontWeight: FontWeight.w800, fontSize: 16)),
                Text('Rep: ${user.name}',
                    style: TextStyle(color: Colors.white.withValues(alpha: 0.75), fontSize: 12)),
              ])),
            ]),
            const SizedBox(height: 20),
            Row(children: [
              _heroStat('Total KG', _totalKg.toStringAsFixed(1), Icons.scale_rounded),
              const SizedBox(width: 8),
              _heroStat('Total ETB', _totalEtb.toStringAsFixed(0), Icons.payments_rounded),
              const SizedBox(width: 8),
              _heroStat('This Month', '${_thisMonthKg.toStringAsFixed(1)} kg', Icons.calendar_month_rounded),
            ]),
          ])).animate().fadeIn(duration: 300.ms),
        const SizedBox(height: 20),
        Row(children: [
          Expanded(child: _quickStat('Receipts', '${_receipts.length}',
              Icons.receipt_long_rounded, Colors.blue, isDark)),
          const SizedBox(width: 12),
          Expanded(child: _quickStat('Pending', '$_pendingCnt',
              Icons.hourglass_empty_rounded, Colors.orange, isDark)),
          const SizedBox(width: 12),
          Expanded(child: _quickStat('Paid', '$_paidCnt',
              Icons.check_circle_rounded, Colors.green, isDark)),
        ]).animate().fadeIn(delay: 100.ms),
        const SizedBox(height: 24),
        if (_receipts.isNotEmpty) ...[
          Text('Recent Activity', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700,
              color: isDark ? Colors.white : AppColors.textPrimary)),
          const SizedBox(height: 12),
          _buildBarChart(isDark).animate().fadeIn(delay: 150.ms),
          const SizedBox(height: 24),
        ],
        Text('Quick Actions', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700,
            color: isDark ? Colors.white : AppColors.textPrimary)),
        const SizedBox(height: 12),
        Row(children: [
          Expanded(child: _actionBtn(Icons.add_circle_rounded, 'New Receipt',
              AppColors.primary, isDark, () => _tabs.animateTo(1))),
          const SizedBox(width: 10),
          Expanded(child: _actionBtn(Icons.history_rounded, 'History',
              Colors.blue, isDark, () => _tabs.animateTo(2))),
          const SizedBox(width: 10),
          Expanded(child: _actionBtn(Icons.local_shipping_rounded, 'Requests',
              Colors.orange, isDark,
              () => SchedulerBinding.instance.addPostFrameCallback(
                  (_) => setState(() => _currentIndex = 1)))),
        ]).animate().fadeIn(delay: 200.ms),
        if (_receipts.isNotEmpty) ...[
          const SizedBox(height: 24),
          Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
            Text('Recent Receipts', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700,
                color: isDark ? Colors.white : AppColors.textPrimary)),
            TextButton(onPressed: () => _tabs.animateTo(2),
                child: const Text('See All', style: TextStyle(color: AppColors.primary))),
          ]),
          ..._receipts.take(3).map((r) => _receiptTile(r, isDark)),
        ],
        if (_receipts.isEmpty) _emptyCard(isDark).animate().fadeIn(delay: 200.ms),
      ]),
    );
  }

  Widget _heroStat(String label, String value, IconData icon) => Expanded(
    child: Container(padding: const EdgeInsets.symmetric(vertical: 10, horizontal: 8),
      decoration: BoxDecoration(color: Colors.white.withValues(alpha: 0.15),
          borderRadius: BorderRadius.circular(12)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Icon(icon, color: Colors.white70, size: 16), const SizedBox(height: 5),
        Text(value, style: const TextStyle(color: Colors.white,
            fontWeight: FontWeight.w800, fontSize: 15)),
        Text(label, style: TextStyle(color: Colors.white.withValues(alpha: 0.7), fontSize: 9)),
      ])));

  Widget _quickStat(String label, String value, IconData icon, Color color, bool isDark) =>
    Container(padding: const EdgeInsets.symmetric(vertical: 16, horizontal: 10),
      decoration: BoxDecoration(color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
        borderRadius: BorderRadius.circular(16),
        boxShadow: [BoxShadow(color: AppColors.shadow, blurRadius: 8, offset: const Offset(0,3))]),
      child: Column(children: [
        Container(padding: const EdgeInsets.all(8),
          decoration: BoxDecoration(color: color.withValues(alpha: 0.12), shape: BoxShape.circle),
          child: Icon(icon, color: color, size: 20)),
        const SizedBox(height: 8),
        Text(value, style: TextStyle(fontWeight: FontWeight.w800, fontSize: 20,
            color: isDark ? Colors.white : AppColors.textPrimary)),
        const SizedBox(height: 2),
        Text(label, style: const TextStyle(fontSize: 10, color: Colors.grey),
            textAlign: TextAlign.center),
      ]));

  Widget _actionBtn(IconData icon, String label, Color color, bool isDark, VoidCallback onTap) =>
    GestureDetector(onTap: onTap,
      child: Container(padding: const EdgeInsets.symmetric(vertical: 16),
        decoration: BoxDecoration(color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
          borderRadius: BorderRadius.circular(14),
          boxShadow: [BoxShadow(color: AppColors.shadow, blurRadius: 6)]),
        child: Column(children: [
          Container(padding: const EdgeInsets.all(10),
            decoration: BoxDecoration(color: color.withValues(alpha: 0.12),
                borderRadius: BorderRadius.circular(12)),
            child: Icon(icon, color: color, size: 24)),
          const SizedBox(height: 8),
          Text(label, style: TextStyle(fontWeight: FontWeight.w600, fontSize: 12,
              color: isDark ? Colors.white : AppColors.textPrimary)),
        ])));

  Widget _emptyCard(bool isDark) => Container(
    width: double.infinity, padding: const EdgeInsets.all(28),
    decoration: BoxDecoration(color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
        borderRadius: BorderRadius.circular(16)),
    child: Column(children: [
      Icon(Icons.receipt_long_outlined, size: 56, color: Colors.grey[300]),
      const SizedBox(height: 12),
      const Text('No receipts yet', style: TextStyle(color: Colors.grey, fontSize: 15,
          fontWeight: FontWeight.w600)),
      const SizedBox(height: 16),
      ElevatedButton.icon(onPressed: () => _tabs.animateTo(1),
        icon: const Icon(Icons.add, size: 16), label: const Text('Submit Receipt'),
        style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary,
            foregroundColor: Colors.white)),
    ]));

  Widget _buildBarChart(bool isDark) {
    final last6 = _receipts.take(6).toList().reversed.toList();
    if (last6.isEmpty) return const SizedBox.shrink();
    double maxKg = 0.001;
    for (final r in last6) {
      final v = double.tryParse(r['kilogram']?.toString() ?? '0') ?? 0;
      if (v > maxKg) maxKg = v;
    }
    return Container(padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
        borderRadius: BorderRadius.circular(16),
        boxShadow: [BoxShadow(color: AppColors.shadow, blurRadius: 8, offset: const Offset(0,3))]),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text('Last ${last6.length} Submissions (KG)',
            style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 12, color: Colors.grey)),
        const SizedBox(height: 14),
        SizedBox(height: 80, child: Row(
          crossAxisAlignment: CrossAxisAlignment.end,
          children: last6.asMap().entries.map((e) {
            final kg     = double.tryParse(e.value['kilogram']?.toString() ?? '0') ?? 0;
            final ratio  = kg / maxKg;
            final status = e.value['status']?.toString() ?? '';
            final color  = status == 'Paid' ? Colors.green
                : status == 'Approved' ? Colors.blue
                : status == 'Rejected' ? Colors.red : Colors.orange;
            final raw    = e.value['receipt_date']?.toString() ?? '';
            final date   = raw.length >= 10 ? raw.substring(5, 10) : '?';
            final barH   = (ratio.clamp(0.05, 1.0) * 50).toDouble();
            return Expanded(child: Padding(padding: const EdgeInsets.symmetric(horizontal: 3),
              child: Column(crossAxisAlignment: CrossAxisAlignment.center,
                mainAxisAlignment: MainAxisAlignment.end, children: [
                  Text(kg.toStringAsFixed(0),
                      style: TextStyle(fontSize: 7, color: color, fontWeight: FontWeight.w700),
                      overflow: TextOverflow.ellipsis),
                  const SizedBox(height: 2),
                  Container(height: barH, decoration: BoxDecoration(color: color,
                      borderRadius: BorderRadius.circular(4))),
                  const SizedBox(height: 3),
                  Text(date, style: const TextStyle(fontSize: 7, color: Colors.grey),
                      overflow: TextOverflow.ellipsis),
                ])));
          }).toList())),
      ]));
  }

  Widget _receiptTile(Map<String, dynamic> r, bool isDark) {
    final total = double.tryParse(r['total_amount']?.toString() ?? '0') ?? 0;
    final kg    = double.tryParse(r['kilogram']?.toString() ?? '0') ?? 0;
    final raw   = r['receipt_date']?.toString() ?? '';
    final date  = raw.length >= 10 ? raw.substring(0, 10) : '?';
    final status = r['status']?.toString() ?? '';
    final sColor = status == 'Paid' ? Colors.green
        : status == 'Approved' ? Colors.blue : Colors.orange;
    final photos = ApiService.parseImageUrls(r['image_url']?.toString());
    return InkWell(
      onTap: () => _showDetail(r, isDark),
      borderRadius: BorderRadius.circular(12),
      child: Container(margin: const EdgeInsets.only(bottom: 8), padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
          borderRadius: BorderRadius.circular(12),
          boxShadow: [BoxShadow(color: AppColors.shadow, blurRadius: 4)]),
        child: Row(children: [
          Container(
            width: 40,
            height: 40,
            decoration: BoxDecoration(
              color: AppColors.primary.withValues(alpha: 0.1),
              borderRadius: BorderRadius.circular(8),
              border: photos.isNotEmpty
                  ? Border.all(color: AppColors.primary.withValues(alpha: 0.35))
                  : null,
            ),
            child: ClipRRect(
              borderRadius: BorderRadius.circular(8),
              child: photos.isNotEmpty
                  ? Image.network(
                      photos.first,
                      fit: BoxFit.cover,
                      errorBuilder: (_, _, _) => const Icon(Icons.receipt_rounded, color: AppColors.primary, size: 20),
                    )
                  : const Icon(Icons.receipt_rounded, color: AppColors.primary, size: 20),
            ),
          ),
          const SizedBox(width: 10),
          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(r['wereda_name']?.toString() ?? '?', style: TextStyle(fontWeight: FontWeight.w600,
                fontSize: 13, color: isDark ? Colors.white : AppColors.textPrimary)),
            Text('$date  -  ${kg.toStringAsFixed(1)} kg',
                style: const TextStyle(color: Colors.grey, fontSize: 11)),
          ])),
          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            Text('ETB ${total.toStringAsFixed(2)}', style: const TextStyle(
                color: AppColors.primary, fontWeight: FontWeight.w700, fontSize: 13)),
            Container(padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
              decoration: BoxDecoration(color: sColor.withValues(alpha: 0.12),
                  borderRadius: BorderRadius.circular(10)),
              child: Text(status, style: TextStyle(color: sColor, fontSize: 9,
                  fontWeight: FontWeight.w700))),
          ]),
        ])),
    );
  }

  // ── SUBMIT TAB ─────────────────────────────────────────────────────────────
  Widget _buildSubmitTab(bool isDark) {
    return SingleChildScrollView(padding: const EdgeInsets.all(16),
      child: Form(key: _formKey, child: Column(crossAxisAlignment: CrossAxisAlignment.start,
        children: [
        Container(width: double.infinity, margin: const EdgeInsets.only(bottom: 20),
          padding: const EdgeInsets.all(16),
          decoration: BoxDecoration(gradient: AppColors.cardGradient,
              borderRadius: BorderRadius.circular(16)),
          child: Row(children: [
            Container(padding: const EdgeInsets.all(8),
              decoration: BoxDecoration(color: Colors.white.withValues(alpha: 0.2),
                  borderRadius: BorderRadius.circular(10)),
              child: const Icon(Icons.business_rounded, color: Colors.white, size: 22)),
            const SizedBox(width: 12),
            Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(_companyName, style: const TextStyle(color: Colors.white,
                  fontWeight: FontWeight.w800, fontSize: 14)),
              const Text('New Receipt', style: TextStyle(color: Colors.white70, fontSize: 11)),
            ])),
          ])),
        _secHead('Location', isDark),
        const SizedBox(height: 10),
        _lbl('Wereda *'),
        _drop<int?>(hint: 'Select Wereda', value: _weredaId,
          items: _weredas.map((w) => DropdownMenuItem<int?>(
              value: w['id'] as int, child: Text(w['name']?.toString() ?? ''))).toList(),
          onChanged: (v) => SchedulerBinding.instance.addPostFrameCallback(
              (_) => setState(() => _weredaId = v)), isDark: isDark),
        const SizedBox(height: 14),
        _lbl('Vehicle (optional)'),
        _drop<int?>(hint: 'No vehicle', value: _vehicleId,
          items: [
            const DropdownMenuItem(value: null, child: Text('No vehicle')),
            ..._vehicles.map((v) => DropdownMenuItem<int?>(
                value: v['id'] as int, child: Text(v['name']?.toString() ?? ''))),
          ],
          onChanged: (v) => SchedulerBinding.instance.addPostFrameCallback(
              (_) => setState(() => _vehicleId = v)), isDark: isDark),
        const SizedBox(height: 20),
        _secHead('Date & Time', isDark),
        const SizedBox(height: 10),
        Row(children: [
          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            _lbl('Date *'),
            _tapF(DateFormat('dd MMM yyyy').format(_date), Icons.calendar_today_rounded,
              isDark: isDark, onTap: () async {
                final p = await showDatePicker(context: context, initialDate: _date,
                    firstDate: DateTime(2024),
                    lastDate: DateTime.now().add(const Duration(days: 1)));
                if (p != null) {
                  SchedulerBinding.instance.addPostFrameCallback(
                    (_) => setState(() => _date = p));
                }
              }),
          ])),
          const SizedBox(width: 12),
          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            _lbl('Time *'),
            _tapF(
              '${_time.hour.toString().padLeft(2,'0')}:${_time.minute.toString().padLeft(2,'0')}',
              Icons.access_time_rounded, isDark: isDark, onTap: () async {
                final p = await showTimePicker(context: context, initialTime: _time);
                if (p != null) {
                  SchedulerBinding.instance.addPostFrameCallback(
                    (_) => setState(() => _time = p));
                }
              }),
          ])),
        ]),
        const SizedBox(height: 20),
        _secHead('Weight & Price', isDark),
        const SizedBox(height: 10),
        Row(children: [
          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            _lbl('Kilogram *'),
            TextFormField(controller: _kgCtrl,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: _dec('0.00', Icons.scale_rounded, isDark),
              validator: (v) => (v == null || (double.tryParse(v) ?? 0) <= 0)
                  ? 'Enter valid KG' : null),
          ])),
          const SizedBox(width: 12),
          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            _lbl('Price/KG'),
            Container(padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 16),
              decoration: BoxDecoration(color: AppColors.primaryLight,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: AppColors.primary.withValues(alpha: 0.3))),
              child: Row(children: [
                const Icon(Icons.sell_rounded, color: AppColors.primary, size: 18),
                const SizedBox(width: 8),
                Text(_pricePerKg.toStringAsFixed(2), style: const TextStyle(
                    fontWeight: FontWeight.w700, fontSize: 15, color: AppColors.primary)),
              ])),
          ])),
        ]),
        const SizedBox(height: 14),
        Container(width: double.infinity, padding: const EdgeInsets.symmetric(vertical: 16),
          decoration: BoxDecoration(
            gradient: LinearGradient(colors: [
              AppColors.primary.withValues(alpha: 0.08),
              AppColors.secondary.withValues(alpha: 0.05)]),
            borderRadius: BorderRadius.circular(14),
            border: Border.all(color: AppColors.primary.withValues(alpha: 0.3))),
          child: ValueListenableBuilder<TextEditingValue>(
            valueListenable: _kgCtrl,
            builder: (ctx, val, child) {
              final kg = double.tryParse(val.text) ?? 0;
              return Column(children: [
                const Text('Total Amount', style: TextStyle(fontSize: 12, color: Colors.grey)),
                const SizedBox(height: 6),
                Text('ETB ${(kg * _pricePerKg).toStringAsFixed(2)}', style: const TextStyle(
                    fontSize: 28, fontWeight: FontWeight.w900, color: AppColors.primary)),
              ]);
            })),
        const SizedBox(height: 20),
        _secHead('Receipt Number', isDark),
        const SizedBox(height: 10),
        TextFormField(controller: _receiptNoCtrl,
          textCapitalization: TextCapitalization.characters,
          decoration: _dec('e.g. PRV-2026-001 (optional)', Icons.receipt_outlined, isDark)),
        const SizedBox(height: 20),
        _secHead('Notes', isDark),
        const SizedBox(height: 10),
        TextFormField(controller: _notesCtrl, maxLines: 3,
          decoration: _dec('Additional notes...', Icons.notes_rounded, isDark)),
        const SizedBox(height: 20),
        _secHead('Receipt Photo', isDark),
        const SizedBox(height: 10),
        if (_images.isNotEmpty) ...[
          SizedBox(height: 110, child: ListView.builder(
            scrollDirection: Axis.horizontal, itemCount: _images.length,
            itemBuilder: (ctx, i) => Stack(children: [
              FutureBuilder<Uint8List>(future: _images[i].readAsBytes(),
                builder: (ctx, snap) => snap.hasData
                    ? Container(width: 100, height: 100, margin: const EdgeInsets.only(right: 10),
                        child: ClipRRect(borderRadius: BorderRadius.circular(12),
                            child: Image.memory(snap.data!, fit: BoxFit.cover)))
                    : const SizedBox(width: 100)),
              Positioned(top: 4, right: 14, child: GestureDetector(
                onTap: () => SchedulerBinding.instance.addPostFrameCallback(
                    (_) => setState(() => _images.removeAt(i))),
                child: Container(width: 22, height: 22,
                  decoration: const BoxDecoration(color: Colors.red, shape: BoxShape.circle),
                  child: const Icon(Icons.close, color: Colors.white, size: 13)))),
            ]))),
          const SizedBox(height: 10),
        ],
        Row(children: [
          Expanded(child: OutlinedButton.icon(
            onPressed: () async {
              final p = await ImagePicker().pickImage(
                  source: ImageSource.camera, imageQuality: 85);
              if (p != null && mounted) {
                SchedulerBinding.instance.addPostFrameCallback(
                  (_) => setState(() => _images.add(p)));
              }
            },
            icon: const Icon(Icons.camera_alt_rounded, size: 18),
            label: const Text('Camera'),
            style: OutlinedButton.styleFrom(foregroundColor: AppColors.primary,
              side: const BorderSide(color: AppColors.primary),
              padding: const EdgeInsets.symmetric(vertical: 12),
              shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12))))),
          const SizedBox(width: 10),
          Expanded(child: OutlinedButton.icon(
            onPressed: () async {
              final picked = await ImagePicker().pickMultiImage(imageQuality: 85);
              if (picked.isNotEmpty && mounted) {
                SchedulerBinding.instance.addPostFrameCallback(
                  (_) => setState(() => _images.addAll(picked)));
              }
            },
            icon: const Icon(Icons.photo_library_rounded, size: 18),
            label: const Text('Gallery'),
            style: OutlinedButton.styleFrom(foregroundColor: AppColors.primary,
              side: const BorderSide(color: AppColors.primary),
              padding: const EdgeInsets.symmetric(vertical: 12),
              shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12))))),
        ]),
        const SizedBox(height: 28),
        SizedBox(width: double.infinity, height: 54,
          child: ElevatedButton.icon(
            onPressed: _submitting ? null : _submit,
            icon: _submitting
                ? const SizedBox(width: 18, height: 18,
                    child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white))
                : const Icon(Icons.send_rounded, size: 20),
            label: Text(_submitting ? 'Submitting...' : 'Submit Receipt',
                style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
            style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary,
              foregroundColor: Colors.white,
              shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
              elevation: 3))),
        const SizedBox(height: 50),
      ])));
  }

  // ── HISTORY TAB ────────────────────────────────────────────────────────────
  Widget _buildHistoryTab(bool isDark) {
    if (_receipts.isEmpty) {
      return Center(child: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
        Icon(Icons.receipt_long_outlined, size: 72, color: Colors.grey[300]),
        const SizedBox(height: 16),
        const Text('No receipts yet', style: TextStyle(color: Colors.grey, fontSize: 16,
            fontWeight: FontWeight.w600)),
        const SizedBox(height: 20),
        ElevatedButton.icon(onPressed: () => _tabs.animateTo(1),
          icon: const Icon(Icons.add, size: 16), label: const Text('Submit Receipt'),
          style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary,
              foregroundColor: Colors.white)),
      ]));
    }
    final approvedKg = _receipts
        .where((r) => ['Approved','Paid'].contains(r['status']))
        .fold(0.0, (s, r) => s + (double.tryParse(r['kilogram']?.toString() ?? '0') ?? 0));
    return Column(children: [
      Container(color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
        child: Row(mainAxisAlignment: MainAxisAlignment.spaceAround, children: [
          _chip('Total', '${_receipts.length}', Icons.receipt_long_rounded, Colors.blue),
          _chip('KG', _totalKg.toStringAsFixed(1), Icons.scale_rounded, AppColors.primary),
          _chip('Approved', approvedKg.toStringAsFixed(1), Icons.check_circle_rounded, Colors.green),
          _chip('Pending', '$_pendingCnt', Icons.hourglass_empty_rounded, Colors.orange),
        ])),
      const Divider(height: 1),
      Expanded(child: RefreshIndicator(onRefresh: _loadAll,
        child: ListView.builder(padding: const EdgeInsets.all(12),
          itemCount: _receipts.length,
          itemBuilder: (ctx, i) => _receiptCard(_receipts[i], isDark, i)
              .animate().fadeIn(delay: Duration(milliseconds: i * 40))))),
    ]);
  }

  Widget _chip(String label, String val, IconData icon, Color color) =>
    Column(children: [
      Icon(icon, color: color, size: 16), const SizedBox(height: 3),
      Text(val, style: TextStyle(color: color, fontWeight: FontWeight.w800, fontSize: 14)),
      Text(label, style: const TextStyle(color: Colors.grey, fontSize: 9)),
    ]);

  Widget _receiptCard(Map<String, dynamic> r, bool isDark, int idx) {
    final total  = double.tryParse(r['total_amount']?.toString() ?? '0') ?? 0;
    final kg     = double.tryParse(r['kilogram']?.toString() ?? '0') ?? 0;
    final price  = double.tryParse(r['price']?.toString() ?? '0') ?? 0;
    final raw    = r['receipt_date']?.toString() ?? '';
    final date   = raw.length >= 10 ? raw.substring(0, 10) : raw;
    final status = r['status']?.toString() ?? '';
    final sColor = status == 'Paid' ? Colors.green : status == 'Approved' ? Colors.blue
        : status == 'Rejected' ? Colors.red : Colors.orange;
    return Card(margin: const EdgeInsets.only(bottom: 12),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
      color: isDark ? const Color(0xFF1E1B4B) : Colors.white, elevation: 1,
      child: InkWell(borderRadius: BorderRadius.circular(16),
        onTap: () => _showDetail(r, isDark),
        child: Padding(padding: const EdgeInsets.all(14), child: Column(children: [
          Row(children: [
            Container(width: 40, height: 40,
              decoration: BoxDecoration(color: AppColors.primary.withValues(alpha: 0.1),
                  borderRadius: BorderRadius.circular(10)),
              child: Center(child: Text('${idx+1}', style: const TextStyle(
                  color: AppColors.primary, fontWeight: FontWeight.w800, fontSize: 14)))),
            const SizedBox(width: 12),
            Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(r['company_name']?.toString() ?? _companyName,
                  style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14,
                      color: isDark ? Colors.white : AppColors.textPrimary)),
              Text('$date  -  ${r['wereda_name']?.toString() ?? '?'}',
                  style: const TextStyle(color: Colors.grey, fontSize: 11)),
            ])),
            Container(padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
              decoration: BoxDecoration(color: sColor.withValues(alpha: 0.12),
                  borderRadius: BorderRadius.circular(20)),
              child: Text(status, style: TextStyle(color: sColor, fontSize: 10,
                  fontWeight: FontWeight.w700))),
          ]),
          const Divider(height: 16),
          Row(mainAxisAlignment: MainAxisAlignment.spaceAround, children: [
            _infoChip('KG', '${kg.toStringAsFixed(1)} kg', Icons.scale_rounded, Colors.blue),
            _infoChip('Rate', 'ETB ${price.toStringAsFixed(2)}', Icons.sell_rounded, Colors.purple),
            _infoChip('Total', 'ETB ${total.toStringAsFixed(2)}', Icons.payments_rounded, AppColors.primary),
          ]),
        ]))));
  }

  Widget _infoChip(String label, String val, IconData icon, Color color) => Column(children: [
    Icon(icon, color: color, size: 15), const SizedBox(height: 3),
    Text(val, style: TextStyle(fontWeight: FontWeight.w700, fontSize: 11, color: color)),
    Text(label, style: const TextStyle(fontSize: 9, color: Colors.grey)),
  ]);

  void _showDetail(Map<String, dynamic> r, bool isDark) {
    final total  = double.tryParse(r['total_amount']?.toString() ?? '0') ?? 0;
    final kg     = double.tryParse(r['kilogram']?.toString() ?? '0') ?? 0;
    final price  = double.tryParse(r['price']?.toString() ?? '0') ?? 0;
    final status = r['status']?.toString() ?? '';
    final sColor = status == 'Paid' ? Colors.green : status == 'Approved' ? Colors.blue
        : status == 'Rejected' ? Colors.red : Colors.orange;
    showModalBottomSheet(
      context: context, isScrollControlled: true, backgroundColor: Colors.transparent,
      builder: (ctx) => DraggableScrollableSheet(
        initialChildSize: 0.6, maxChildSize: 0.92, minChildSize: 0.4,
        builder: (ctx2, ctrl) => Container(
          decoration: BoxDecoration(
              color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
              borderRadius: const BorderRadius.vertical(top: Radius.circular(24))),
          child: Column(children: [
            Container(width: 40, height: 4, margin: const EdgeInsets.symmetric(vertical: 12),
                decoration: BoxDecoration(color: Colors.grey[300], borderRadius: BorderRadius.circular(2))),
            Expanded(child: ListView(controller: ctrl,
              padding: const EdgeInsets.fromLTRB(20, 0, 20, 30), children: [
                Row(children: [
                  const Icon(Icons.receipt_long_rounded, color: AppColors.primary, size: 24),
                  const SizedBox(width: 10),
                  Expanded(child: Text(r['company_name']?.toString() ?? _companyName,
                      style: TextStyle(fontSize: 17, fontWeight: FontWeight.w800,
                          color: isDark ? Colors.white : AppColors.textPrimary))),
                  Container(padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                    decoration: BoxDecoration(color: sColor.withValues(alpha: 0.12),
                        borderRadius: BorderRadius.circular(20)),
                    child: Text(status, style: TextStyle(color: sColor,
                        fontWeight: FontWeight.w700, fontSize: 12))),
                ]),
                const SizedBox(height: 20),
                Container(padding: const EdgeInsets.all(16),
                  decoration: BoxDecoration(gradient: AppColors.cardGradient,
                      borderRadius: BorderRadius.circular(14)),
                  child: Row(mainAxisAlignment: MainAxisAlignment.spaceAround, children: [
                    _dStat('Weight', '${kg.toStringAsFixed(2)} kg', Colors.white),
                    _dStat('Rate', 'ETB ${price.toStringAsFixed(2)}', Colors.white70),
                    _dStat('Total', 'ETB ${total.toStringAsFixed(2)}', Colors.white),
                  ])),
                const SizedBox(height: 20),
                _dRow(Icons.location_on_rounded, 'Wereda',
                    r['wereda_name']?.toString() ?? '?', isDark),
                _dRow(Icons.calendar_today_rounded, 'Date',
                    r['receipt_date']?.toString() ?? '?', isDark),
                if ((r['plate_number']?.toString() ?? '').isNotEmpty)
                  _dRow(Icons.local_shipping_rounded, 'Vehicle',
                      r['plate_number'].toString(), isDark),
                if ((r['notes']?.toString() ?? '').isNotEmpty)
                  _dRow(Icons.notes_rounded, 'Notes', r['notes'].toString(), isDark),
                () {
                  final photos = ApiService.parseImageUrls(r['image_url']?.toString());
                  if (photos.isEmpty) return const SizedBox.shrink();
                  return Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const SizedBox(height: 16),
                      Row(
                        children: [
                          const Icon(Icons.photo_library_outlined, size: 16, color: AppColors.primary),
                          const SizedBox(width: 8),
                          Text('Receipt Photos (${photos.length})',
                              style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700,
                                  color: isDark ? Colors.white : AppColors.textPrimary)),
                          const Spacer(),
                          const Text('Tap to zoom', style: TextStyle(fontSize: 11, color: Colors.grey)),
                        ],
                      ),
                      const SizedBox(height: 8),
                      SizedBox(
                        height: 160,
                        child: ListView.separated(
                          scrollDirection: Axis.horizontal,
                          itemCount: photos.length,
                          separatorBuilder: (_, _) => const SizedBox(width: 10),
                          itemBuilder: (ctx, i) => GestureDetector(
                            onTap: () => _openZoomPhoto(context, photos[i]),
                            child: ClipRRect(
                              borderRadius: BorderRadius.circular(12),
                              child: Container(
                                width: 150,
                                color: isDark ? Colors.white10 : Colors.grey.shade100,
                                child: Stack(
                                  fit: StackFit.expand,
                                  children: [
                                    Image.network(
                                      photos[i],
                                      fit: BoxFit.cover,
                                      errorBuilder: (_, _, _) => const Center(
                                        child: Icon(Icons.broken_image_rounded, color: Colors.grey),
                                      ),
                                    ),
                                    Positioned(
                                      bottom: 6,
                                      right: 6,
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
                  );
                }(),
              ])),
          ]))));
  }

  void _openZoomPhoto(BuildContext context, String url) {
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
                    child: Icon(Icons.broken_image, color: Colors.white, size: 48),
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
                  onPressed: () => Navigator.of(context, rootNavigator: true).pop(),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _dStat(String label, String val, Color color) => Column(children: [
    Text(val, style: TextStyle(color: color, fontWeight: FontWeight.w800, fontSize: 15)),
    const SizedBox(height: 2),
    Text(label, style: TextStyle(color: color.withValues(alpha: 0.7), fontSize: 10)),
  ]);

  Widget _dRow(IconData icon, String label, String val, bool isDark) =>
    Padding(padding: const EdgeInsets.only(bottom: 12), child: Row(children: [
      Icon(icon, size: 16, color: AppColors.primary), const SizedBox(width: 10),
      SizedBox(width: 80, child: Text(label,
          style: const TextStyle(color: Colors.grey, fontSize: 12))),
      Expanded(child: Text(val, style: TextStyle(fontWeight: FontWeight.w600, fontSize: 13,
          color: isDark ? Colors.white : AppColors.textPrimary))),
    ]));

  // ── REQUESTS TAB ───────────────────────────────────────────────────────────
  Widget _buildRequestsTab(bool isDark) {
    return Column(children: [
      Container(color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
        child: Row(children: [
          const Icon(Icons.local_shipping_rounded, color: AppColors.primary, size: 18),
          const SizedBox(width: 8),
          Text('Transport Requests', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 14,
              color: isDark ? Colors.white : AppColors.textPrimary)),
          const Spacer(),
          if (_requestsLoading)
            const SizedBox(width: 20, height: 20,
                child: CircularProgressIndicator(strokeWidth: 2, color: AppColors.primary)),
          IconButton(icon: const Icon(Icons.refresh_rounded, color: AppColors.primary, size: 20),
            onPressed: _loadRequests, splashRadius: 20,
            padding: EdgeInsets.zero, constraints: const BoxConstraints()),
        ])),
      const Divider(height: 1),
      Expanded(child: RefreshIndicator(onRefresh: _loadRequests,
        child: _requests.isEmpty
            ? ListView(children: [
                const SizedBox(height: 80),
                Center(child: Column(children: [
                  Icon(Icons.local_shipping_outlined, size: 72, color: Colors.grey[300]),
                  const SizedBox(height: 16),
                  const Text('No requests assigned', style: TextStyle(color: Colors.grey,
                      fontSize: 16, fontWeight: FontWeight.w600)),
                  const SizedBox(height: 6),
                  const Text('Pull to refresh',
                      style: TextStyle(color: Colors.grey, fontSize: 12)),
                ])),
              ])
            : ListView.builder(
                padding: const EdgeInsets.fromLTRB(16, 12, 16, 100),
                itemCount: _requests.length,
                itemBuilder: (ctx, i) => _requestCard(_requests[i], isDark)
                    .animate().fadeIn(delay: Duration(milliseconds: i * 50))))),
    ]);
  }

  Widget _requestCard(Map<String, dynamic> trip, bool isDark) {
    final status = trip['status']?.toString() ?? '';
    final reqNo  = trip['request_number']?.toString() ?? '#${trip['id']}';
    final pickup = trip['pickup_location']?.toString() ?? '?';
    final dest   = trip['destination']?.toString() ?? '?';
    final date   = trip['requested_date']?.toString() ?? '';
    final mahb   = trip['mahberat_name']?.toString() ?? '';
    Color sc; String sl;
    switch (status) {
      case 'DriverAssigned':   sc = Colors.blue;   sl = 'Assigned';    break;
      case 'DriverAccepted':   sc = Colors.teal;   sl = 'Accepted';    break;
      case 'PickedUp':         sc = Colors.orange; sl = 'Picked Up';   break;
      case 'ReceiptSubmitted': sc = Colors.purple; sl = 'Receipt Sent';break;
      case 'Paid': case 'StaffApproved': sc = Colors.green; sl = status; break;
      case 'DriverRejected': case 'StaffRejected': sc = Colors.red; sl = 'Rejected'; break;
      default: sc = Colors.grey; sl = status;
    }
    final canAccept = status == 'DriverAssigned';
    final canPickup = status == 'DriverAccepted';
    final canUpload = status == 'PickedUp';
    final isDone = ['ReceiptSubmitted','ReceiptVerified','StaffApproved',
                     'Paid','DriverRejected','StaffRejected'].contains(status);
    return Card(margin: const EdgeInsets.only(bottom: 12),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
      color: isDark ? const Color(0xFF1E1B4B) : Colors.white, elevation: 1,
      child: Padding(padding: const EdgeInsets.all(14), child: Column(
          crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          Container(padding: const EdgeInsets.all(9),
            decoration: BoxDecoration(color: sc.withValues(alpha: 0.12),
                borderRadius: BorderRadius.circular(10)),
            child: Icon(Icons.local_shipping_rounded, color: sc, size: 20)),
          const SizedBox(width: 12),
          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(reqNo, style: TextStyle(fontWeight: FontWeight.w800, fontSize: 13,
                color: isDark ? Colors.white : AppColors.textPrimary)),
            if (mahb.isNotEmpty)
              Text(mahb, style: const TextStyle(color: Colors.grey, fontSize: 11)),
          ])),
          Container(padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
            decoration: BoxDecoration(color: sc.withValues(alpha: 0.12),
                borderRadius: BorderRadius.circular(20)),
            child: Text(sl, style: TextStyle(color: sc, fontSize: 10, fontWeight: FontWeight.w700))),
        ]),
        const Divider(height: 16),
        _rRow(Icons.location_on_rounded, 'From', pickup, isDark),
        const SizedBox(height: 4),
        _rRow(Icons.flag_rounded, 'To', dest, isDark),
        if (date.isNotEmpty) ...[
          const SizedBox(height: 4),
          _rRow(Icons.calendar_today_rounded, 'Date', date, isDark),
        ],
        const SizedBox(height: 14),
        _stepper(status, sc),
        if (!isDone) ...[
          const SizedBox(height: 14),
          Row(children: [
            if (canAccept) ...[
              Expanded(child: ElevatedButton.icon(
                onPressed: () => _acceptRequest(trip),
                icon: const Icon(Icons.check_circle_rounded, size: 16),
                label: const Text('Accept'),
                style: ElevatedButton.styleFrom(backgroundColor: Colors.teal,
                  foregroundColor: Colors.white,
                  padding: const EdgeInsets.symmetric(vertical: 10),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10))))),
              const SizedBox(width: 10),
              Expanded(child: OutlinedButton.icon(
                onPressed: () => _rejectRequest(trip),
                icon: const Icon(Icons.cancel_rounded, size: 16),
                label: const Text('Reject'),
                style: OutlinedButton.styleFrom(foregroundColor: Colors.red,
                  side: const BorderSide(color: Colors.red),
                  padding: const EdgeInsets.symmetric(vertical: 10),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10))))),
            ],
            if (canPickup)
              Expanded(child: ElevatedButton.icon(
                onPressed: () => _pickupRequest(trip),
                icon: const Icon(Icons.inventory_rounded, size: 16),
                label: const Text('Confirm Pickup'),
                style: ElevatedButton.styleFrom(backgroundColor: Colors.orange,
                  foregroundColor: Colors.white,
                  padding: const EdgeInsets.symmetric(vertical: 10),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10))))),
            if (canUpload)
              Expanded(child: ElevatedButton.icon(
                onPressed: () => _openUploadSheet(trip),
                icon: const Icon(Icons.upload_rounded, size: 16),
                label: const Text('Upload Receipt'),
                style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary,
                  foregroundColor: Colors.white,
                  padding: const EdgeInsets.symmetric(vertical: 10),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10))))),
          ]),
        ],
        if (isDone)
          Container(width: double.infinity, margin: const EdgeInsets.only(top: 10),
            padding: const EdgeInsets.symmetric(vertical: 8),
            decoration: BoxDecoration(color: Colors.green.withValues(alpha: 0.08),
                borderRadius: BorderRadius.circular(10)),
            child: const Row(mainAxisAlignment: MainAxisAlignment.center, children: [
              Icon(Icons.check_circle_rounded, color: Colors.green, size: 16),
              SizedBox(width: 6),
              Text('Completed', style: TextStyle(color: Colors.green,
                  fontWeight: FontWeight.w700, fontSize: 13)),
            ])),
      ])));
  }

  Widget _rRow(IconData icon, String label, String val, bool isDark) =>
    Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Icon(icon, size: 14, color: AppColors.primary), const SizedBox(width: 6),
      SizedBox(width: 40, child: Text(label,
          style: const TextStyle(color: Colors.grey, fontSize: 11))),
      Expanded(child: Text(val, style: TextStyle(fontWeight: FontWeight.w600, fontSize: 12,
          color: isDark ? Colors.white : AppColors.textPrimary))),
    ]);

  Widget _stepper(String status, Color ac) {
    final labels   = ['Assigned','Accepted','Picked Up','Receipt','Done'];
    final statuses = ['DriverAssigned','DriverAccepted','PickedUp','ReceiptSubmitted','Paid'];
    int current = 0;
    for (int i = 0; i < statuses.length; i++) {
      if (status == statuses[i]) { current = i; break; }
      if (['ReceiptVerified','StaffApproved'].contains(status)) { current = 4; break; }
    }
    return Row(children: List.generate(labels.length, (i) {
      final active = i <= current;
      final last   = i == labels.length - 1;
      return Expanded(child: Row(children: [
        Expanded(child: Column(children: [
          Container(width: 24, height: 24,
            decoration: BoxDecoration(shape: BoxShape.circle,
              color: active ? ac : Colors.grey.shade200,
              border: Border.all(color: active ? ac : Colors.grey.shade300)),
            child: Icon(Icons.check_rounded, size: 13,
                color: active ? Colors.white : Colors.grey.shade400)),
          const SizedBox(height: 4),
          Text(labels[i], style: TextStyle(fontSize: 8,
              color: active ? ac : Colors.grey,
              fontWeight: active ? FontWeight.w700 : FontWeight.normal),
              textAlign: TextAlign.center),
        ])),
        if (!last)
          Expanded(child: Container(height: 2, margin: const EdgeInsets.only(bottom: 14),
              color: i < current ? ac : Colors.grey.shade200)),
      ]));
    }));
  }

  // ── Shared helpers ─────────────────────────────────────────────────────────
  Widget _secHead(String title, bool isDark) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
    decoration: BoxDecoration(color: AppColors.primary.withValues(alpha: 0.08),
        borderRadius: BorderRadius.circular(10)),
    child: Text(title, style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13,
        color: isDark ? Colors.white : AppColors.primaryDark)));

  Widget _lbl(String t) => Padding(padding: const EdgeInsets.only(bottom: 6),
    child: Text(t, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 12,
        color: Colors.grey)));

  Widget _drop<T>({required String hint, required T value,
      required List<DropdownMenuItem<T>> items, required ValueChanged<T?> onChanged,
      required bool isDark}) =>
    Container(decoration: BoxDecoration(
        color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: Colors.grey.shade300)),
      padding: const EdgeInsets.symmetric(horizontal: 12),
      child: DropdownButtonHideUnderline(child: DropdownButton<T>(
        isExpanded: true, value: value,
        dropdownColor: isDark ? const Color(0xFF1E1B4B) : Colors.white,
        hint: Text(hint, style: const TextStyle(color: Colors.grey, fontSize: 13)),
        items: items, onChanged: onChanged)));

  Widget _tapF(String val, IconData icon, {required bool isDark, required VoidCallback onTap}) =>
    GestureDetector(onTap: onTap,
      child: Container(padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 14),
        decoration: BoxDecoration(
            color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
            borderRadius: BorderRadius.circular(12),
            border: Border.all(color: Colors.grey.shade300)),
        child: Row(children: [
          Icon(icon, size: 16, color: AppColors.primary), const SizedBox(width: 8),
          Text(val, style: TextStyle(fontSize: 13, fontWeight: FontWeight.w600,
              color: isDark ? Colors.white : AppColors.textPrimary)),
        ])));

  InputDecoration _dec(String hint, IconData icon, bool isDark) => InputDecoration(
    hintText: hint, hintStyle: const TextStyle(color: Colors.grey, fontSize: 13),
    prefixIcon: Icon(icon, size: 18, color: AppColors.primary),
    filled: true, fillColor: isDark ? const Color(0xFF1E1B4B) : Colors.white,
    border: OutlineInputBorder(borderRadius: BorderRadius.circular(12),
        borderSide: BorderSide(color: Colors.grey.shade300)),
    enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(12),
        borderSide: BorderSide(color: Colors.grey.shade300)),
    focusedBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(12),
        borderSide: const BorderSide(color: AppColors.primary, width: 1.5)),
    contentPadding: const EdgeInsets.symmetric(horizontal: 12, vertical: 14));
}

// ── UPLOAD SHEET ──────────────────────────────────────────────────────────────
class _PrivateReceiptUploadSheet extends StatefulWidget {
  final Map<String, dynamic> trip;
  final dynamic user;
  final ApiService api;
  final List<Map<String, dynamic>> weredas;
  final double pricePerKg;
  final void Function(bool ok, {String? msg}) onDone;
  const _PrivateReceiptUploadSheet({required this.trip, required this.user,
      required this.api, required this.weredas, required this.pricePerKg,
      required this.onDone});
  @override
  State<_PrivateReceiptUploadSheet> createState() => _PrivateReceiptUploadSheetState();
}

class _PrivateReceiptUploadSheetState extends State<_PrivateReceiptUploadSheet> {
  final _kgCtrl    = TextEditingController();
  final _notesCtrl = TextEditingController();
  final List<XFile> _images = [];
  bool _uploading  = false;
  int? _weredaId;

  @override
  void dispose() { _kgCtrl.dispose(); _notesCtrl.dispose(); super.dispose(); }

  Future<void> _submit() async {
    if (_kgCtrl.text.trim().isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(const SnackBar(
          content: Text('Enter kilogram'), backgroundColor: Colors.red));
      return;
    }
    setState(() => _uploading = true);
    String? imageUrl;
    for (final img in _images) {
      final url = await widget.api.uploadImage(img);
      if (url != null) { imageUrl = url; break; }
    }
    final result = await widget.api.submitTransportReceipt(
      widget.trip['id'],
      driverId: widget.user.id, driverName: widget.user.name,
      receiptPhotoUrl: imageUrl, notes: _notesCtrl.text.trim(),
      actualKilogram: double.tryParse(_kgCtrl.text), weredaId: _weredaId,
    );
    setState(() => _uploading = false);
    if (!mounted) return;
    Navigator.pop(context);
    widget.onDone(result['success'] == true, msg: result['message']?.toString());
  }

  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    return DraggableScrollableSheet(
      initialChildSize: 0.75, maxChildSize: 0.95, minChildSize: 0.5,
      builder: (ctx, ctrl) => Container(
        decoration: BoxDecoration(
            color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
            borderRadius: const BorderRadius.vertical(top: Radius.circular(24))),
        child: Column(children: [
          Container(width: 40, height: 4, margin: const EdgeInsets.symmetric(vertical: 12),
              decoration: BoxDecoration(color: Colors.grey[300],
                  borderRadius: BorderRadius.circular(2))),
          Padding(padding: const EdgeInsets.symmetric(horizontal: 20),
            child: Row(children: [
              const Icon(Icons.upload_rounded, color: AppColors.primary),
              const SizedBox(width: 10),
              Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                const Text('Upload Receipt', style: TextStyle(fontWeight: FontWeight.w800, fontSize: 16)),
                Text(widget.trip['request_number']?.toString() ?? '',
                    style: const TextStyle(color: Colors.grey, fontSize: 12)),
              ])),
              Container(padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
                decoration: BoxDecoration(color: Colors.orange.withValues(alpha: 0.12),
                    borderRadius: BorderRadius.circular(20)),
                child: const Text('Picked Up', style: TextStyle(color: Colors.orange,
                    fontSize: 11, fontWeight: FontWeight.w700))),
            ])),
          const Divider(height: 20),
          Expanded(child: ListView(controller: ctrl,
            padding: const EdgeInsets.fromLTRB(20, 0, 20, 20), children: [
            const Text('Wereda (optional)',
                style: TextStyle(fontWeight: FontWeight.w600, fontSize: 12, color: Colors.grey)),
            const SizedBox(height: 6),
            Container(decoration: BoxDecoration(
                color: isDark ? const Color(0xFF0F0E2A) : Colors.grey.shade50,
                borderRadius: BorderRadius.circular(12),
                border: Border.all(color: Colors.grey.shade300)),
              padding: const EdgeInsets.symmetric(horizontal: 12),
              child: DropdownButtonHideUnderline(child: DropdownButton<int?>(
                isExpanded: true, value: _weredaId,
                dropdownColor: isDark ? const Color(0xFF1E1B4B) : Colors.white,
                hint: const Text('Select Wereda',
                    style: TextStyle(color: Colors.grey, fontSize: 13)),
                items: [
                  const DropdownMenuItem(value: null, child: Text('None')),
                  ...widget.weredas.map((w) => DropdownMenuItem<int>(
                      value: w['id'] as int, child: Text(w['name']?.toString() ?? ''))),
                ],
                onChanged: (v) => setState(() => _weredaId = v)))),
            const SizedBox(height: 16),
            const Text('Actual Kilogram *',
                style: TextStyle(fontWeight: FontWeight.w600, fontSize: 12, color: Colors.grey)),
            const SizedBox(height: 6),
            TextField(controller: _kgCtrl,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: InputDecoration(hintText: '0.00',
                prefixIcon: const Icon(Icons.scale_rounded, size: 18, color: AppColors.primary),
                filled: true,
                fillColor: isDark ? const Color(0xFF0F0E2A) : Colors.grey.shade50,
                border: OutlineInputBorder(borderRadius: BorderRadius.circular(12),
                    borderSide: BorderSide(color: Colors.grey.shade300)),
                enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(12),
                    borderSide: BorderSide(color: Colors.grey.shade300)),
                focusedBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(12),
                    borderSide: const BorderSide(color: AppColors.primary, width: 1.5)))),
            const SizedBox(height: 16),
            const Text('Receipt Photo',
                style: TextStyle(fontWeight: FontWeight.w600, fontSize: 12, color: Colors.grey)),
            const SizedBox(height: 8),
            if (_images.isNotEmpty) ...[
              SizedBox(height: 90, child: ListView.builder(
                scrollDirection: Axis.horizontal, itemCount: _images.length,
                itemBuilder: (ctx2, i) => Stack(children: [
                  FutureBuilder<Uint8List>(future: _images[i].readAsBytes(),
                    builder: (ctx3, snap) => snap.hasData
                        ? Container(width: 80, height: 80, margin: const EdgeInsets.only(right: 8),
                            child: ClipRRect(borderRadius: BorderRadius.circular(10),
                                child: Image.memory(snap.data!, fit: BoxFit.cover)))
                        : const SizedBox(width: 80)),
                  Positioned(top: 2, right: 10, child: GestureDetector(
                    onTap: () => setState(() => _images.removeAt(i)),
                    child: Container(width: 20, height: 20,
                      decoration: const BoxDecoration(color: Colors.red, shape: BoxShape.circle),
                      child: const Icon(Icons.close, color: Colors.white, size: 12)))),
                ]))),
              const SizedBox(height: 8),
            ],
            Row(children: [
              Expanded(child: OutlinedButton.icon(
                onPressed: () async {
                  final p = await ImagePicker().pickImage(
                      source: ImageSource.camera, imageQuality: 85);
                  if (p != null) setState(() => _images.add(p));
                },
                icon: const Icon(Icons.camera_alt_rounded, size: 16),
                label: const Text('Camera'),
                style: OutlinedButton.styleFrom(foregroundColor: AppColors.primary,
                  side: const BorderSide(color: AppColors.primary),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10))))),
              const SizedBox(width: 10),
              Expanded(child: OutlinedButton.icon(
                onPressed: () async {
                  final picked = await ImagePicker().pickMultiImage(imageQuality: 85);
                  if (picked.isNotEmpty) setState(() => _images.addAll(picked));
                },
                icon: const Icon(Icons.photo_library_rounded, size: 16),
                label: const Text('Gallery'),
                style: OutlinedButton.styleFrom(foregroundColor: AppColors.primary,
                  side: const BorderSide(color: AppColors.primary),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10))))),
            ]),
            const SizedBox(height: 16),
            const Text('Notes (optional)',
                style: TextStyle(fontWeight: FontWeight.w600, fontSize: 12, color: Colors.grey)),
            const SizedBox(height: 6),
            TextField(controller: _notesCtrl, maxLines: 3,
              decoration: InputDecoration(hintText: 'Additional notes...',
                prefixIcon: const Icon(Icons.notes_rounded, size: 18, color: AppColors.primary),
                filled: true,
                fillColor: isDark ? const Color(0xFF0F0E2A) : Colors.grey.shade50,
                border: OutlineInputBorder(borderRadius: BorderRadius.circular(12),
                    borderSide: BorderSide(color: Colors.grey.shade300)),
                enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(12),
                    borderSide: BorderSide(color: Colors.grey.shade300)),
                focusedBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(12),
                    borderSide: const BorderSide(color: AppColors.primary, width: 1.5)))),
            const SizedBox(height: 28),
            SizedBox(width: double.infinity, height: 52,
              child: ElevatedButton.icon(
                onPressed: _uploading ? null : _submit,
                icon: _uploading
                    ? const SizedBox(width: 18, height: 18,
                        child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white))
                    : const Icon(Icons.cloud_upload_rounded, size: 20),
                label: Text(_uploading ? 'Uploading...' : 'Submit Receipt',
                    style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
                style: ElevatedButton.styleFrom(backgroundColor: AppColors.primary,
                  foregroundColor: Colors.white,
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
                  elevation: 3))),
          ])),
        ])));
  }
}

// ── BOTTOM NAV ────────────────────────────────────────────────────────────────
class _PrivateBottomNav extends StatelessWidget {
  final int currentIndex;
  final ValueChanged<int> onTap;
  final bool isDark;
  final int pendingRequests;
  const _PrivateBottomNav({required this.currentIndex, required this.onTap,
      required this.isDark, required this.pendingRequests});
  @override
  Widget build(BuildContext context) => Container(
    margin: const EdgeInsets.fromLTRB(16, 0, 16, 16),
    decoration: BoxDecoration(
      color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
      borderRadius: BorderRadius.circular(24),
      boxShadow: [BoxShadow(color: isDark ? Colors.black38 : AppColors.shadow,
          blurRadius: 20, offset: const Offset(0, 8))]),
    child: ClipRRect(borderRadius: BorderRadius.circular(24),
      child: NavigationBar(
        height: 64, selectedIndex: currentIndex,
        onDestinationSelected: onTap,
        backgroundColor: Colors.transparent,
        indicatorColor: AppColors.primary.withValues(alpha: 0.15),
        labelBehavior: NavigationDestinationLabelBehavior.alwaysShow,
        destinations: [
          const NavigationDestination(
            icon: Icon(Icons.business_outlined),
            selectedIcon: Icon(Icons.business_rounded, color: AppColors.primary),
            label: 'Company'),
          NavigationDestination(
            icon: Badge(isLabelVisible: pendingRequests > 0,
                label: Text('$pendingRequests'),
                child: const Icon(Icons.local_shipping_outlined)),
            selectedIcon: Badge(isLabelVisible: pendingRequests > 0,
                label: Text('$pendingRequests'),
                child: const Icon(Icons.local_shipping_rounded, color: Colors.orange)),
            label: 'Requests'),
          const NavigationDestination(
            icon: Icon(Icons.person_outline_rounded),
            selectedIcon: Icon(Icons.person_rounded, color: AppColors.primary),
            label: 'Profile'),
        ])));
}
