import 'dart:async';
import 'dart:typed_data';
import 'package:flutter/material.dart';
import 'package:flutter/scheduler.dart';
import 'package:provider/provider.dart';
import 'package:flutter_animate/flutter_animate.dart';
import 'package:image_picker/image_picker.dart';
import 'package:intl/intl.dart';
import 'package:geolocator/geolocator.dart';
import 'package:go_router/go_router.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../services/notification_service.dart';
import '../models/notification_model.dart';
import '../models/submission_model.dart';
import '../providers/language_provider.dart';
import '../theme/app_colors.dart';
import '../theme/theme_provider.dart';
import '../widgets/language_button.dart';
import '../widgets/safe_network_image.dart';
import '../widgets/reject_trip_dialog.dart';

// ─────────────────────────────────────────────────────────────────────────────
// DriverTripsScreen — Transport jobs tab + Receipt submission tab
// ─────────────────────────────────────────────────────────────────────────────
class DriverTripsScreen extends StatefulWidget {
  const DriverTripsScreen({super.key});
  @override
  State<DriverTripsScreen> createState() => _DriverTripsScreenState();
}

class _DriverTripsScreenState extends State<DriverTripsScreen>
    with SingleTickerProviderStateMixin {
  late TabController _tabController;
  final ApiService _api = ApiService();
  bool _isLoading = false;
  StreamSubscription<NotificationModel>? _jobSub;

  // ── Transport tab ─────────────────────────────────────────────
  List<Map<String, dynamic>> _transportTrips = [];
  String _filterStatus = 'all';
  bool _serverReachable = false;

  // ── Receipt tab form ──────────────────────────────────────────
  final _formKey    = GlobalKey<FormState>();
  final _kgCtrl     = TextEditingController();
  final _notesCtrl  = TextEditingController();
  final _rcpNoCtrl  = TextEditingController();

  List<Map<String, dynamic>> _weredas   = [];
  List<Map<String, dynamic>> _mahberats = [];
  List<Map<String, dynamic>> _companies = [];
  List<Map<String, dynamic>> _vehicles  = [];
  String _receiptType = 'Mahberat';
  int? _selWereda;
  int? _selEntity;
  int? _selVehicle;
  List<XFile> _images = [];
  bool _submitting  = false;
  bool _extracting  = false;
  double _pricePerKg = 1.4;

  // Pre-fill GPS
  double? _lat, _lng;
  bool _gpsLoading = false;

  // Total ETB live calc
  double get _liveTotal =>
      (double.tryParse(_kgCtrl.text) ?? 0) * _pricePerKg;

  @override
  void initState() {
    super.initState();
    _tabController = TabController(length: 2, vsync: this);
    _kgCtrl.addListener(() => setState(() {}));
    _loadTrips();
    _loadDropdowns();

    // Subscribe to real-time job assignments to automatically refresh the screen
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final ns = Provider.of<NotificationService>(context, listen: false);
      _jobSub = ns.jobAssignmentStream.listen((notif) {
        if (mounted) {
          _loadTrips();
          _snack('⚡ New trip assigned (${notif.requestNumber ?? "Trip"})! Refreshing...', color: const Color(0xFF10B981));
        }
      });
    });
  }

  @override
  void dispose() {
    _jobSub?.cancel();
    _tabController.dispose();
    _kgCtrl.dispose();
    _notesCtrl.dispose();
    _rcpNoCtrl.dispose();
    super.dispose();
  }

  // ── Data loading ──────────────────────────────────────────────
  Future<void> _loadTrips() async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    setState(() => _isLoading = true);
    try {
      final trips = await _api.getDriverTransportRequests(user.id);
      const order = {
        'DriverAssigned': 0,
        'DriverAccepted': 1,
        'PickedUp': 2,
        'MahberatApprovedPickup': 3,
        'ReceiptSubmitted': 4,
        'ReceiptVerified': 5,
        'StaffApproved': 6,
        'Paid': 7,
        'Closed': 8,
      };
      trips.sort((a, b) {
        final sa = order[a['status']?.toString() ?? ''] ?? 99;
        final sb = order[b['status']?.toString() ?? ''] ?? 99;
        if (sa != sb) return sa.compareTo(sb);
        final ia = (a['id'] is int) ? a['id'] as int : int.tryParse('${a['id']}') ?? 0;
        final ib = (b['id'] is int) ? b['id'] as int : int.tryParse('${b['id']}') ?? 0;
        return ib.compareTo(ia);
      });
      if (mounted) {
        Provider.of<NotificationService>(context, listen: false).fetchNotifications(user.id);
        setState(() {
          _serverReachable = true;
          _transportTrips  = trips;
          _isLoading       = false;
        });
      }
    } catch (_) {
      if (mounted) {
        setState(() {
        _serverReachable = false;
        _isLoading = false;
      });
      }
    }
  }

  Future<void> _loadDropdowns() async {
    final results = await Future.wait([
      _api.getWeredas(),
      _api.getMahberats(),
      _api.getCompanies(),
      _api.getVehicles(),
      _api.getPricePerKg().then((v) => <Map<String, dynamic>>[]).catchError((_) => <Map<String, dynamic>>[]),
    ]);
    final price = await _api.getPricePerKg();
    final user = mounted ? Provider.of<AuthService>(context, listen: false).currentUser : null;
    final isOutDriver = user != null && user.role.toLowerCase().contains('outsource');
    if (mounted) {
      setState(() {
      _weredas   = results[0];
      _mahberats = results[1];
      _companies = results[2];
      _vehicles  = results[3];
      _pricePerKg = price;
      if (isOutDriver) {
        _receiptType = 'Outsource';
        if (_selEntity == null && user.companyId != null && _companies.any((c) => c['id'] == user.companyId)) {
          _selEntity = user.companyId;
        }
      }
      if (_selVehicle == null && user?.vehicleId != null && _vehicles.any((v) => v['id'] == user!.vehicleId)) {
        _selVehicle = user!.vehicleId;
      }
    });
    }
  }

  // ── GPS ───────────────────────────────────────────────────────
  Future<void> _fetchGps() async {
    setState(() => _gpsLoading = true);
    try {
      if (!await Geolocator.isLocationServiceEnabled()) {
        _snack('Location services disabled', color: Colors.orange);
        return;
      }
      var perm = await Geolocator.checkPermission();
      if (perm == LocationPermission.denied) {
        perm = await Geolocator.requestPermission();
      }
      if (perm == LocationPermission.whileInUse || perm == LocationPermission.always) {
        final pos = await Geolocator.getCurrentPosition(
            locationSettings: const LocationSettings(accuracy: LocationAccuracy.high));
        if (mounted) setState(() { _lat = pos.latitude; _lng = pos.longitude; });
        _snack('Location captured ✓', color: Colors.green);
      } else {
        _snack('Location permission denied', color: Colors.orange);
      }
    } catch (e) {
      _snack('GPS error: $e', color: Colors.red);
    } finally {
      if (mounted) setState(() => _gpsLoading = false);
    }
  }

  // ── Image picking ─────────────────────────────────────────────
  Future<void> _pickImages() async {
    final picked = await ImagePicker().pickMultiImage(imageQuality: 85);
    if (picked.isNotEmpty) {
      setState(() => _images.addAll(picked));
      await _autoExtract(picked.first);
    }
  }

  Future<void> _takePhoto() async {
    final p = await ImagePicker().pickImage(
        source: ImageSource.camera, imageQuality: 85);
    if (p != null) {
      setState(() => _images.add(p));
      await _autoExtract(p);
    }
  }

  Future<void> _autoExtract(XFile image) async {
    if (!mounted) return;
    setState(() => _extracting = true);
    try {
      final result = await _api.extractReceiptData(image);
      if (!mounted) return;
      bool changed = false;
      final kg = result['kg'] as double?;
      if (kg != null) {
        _kgCtrl.text = kg == kg.roundToDouble() ? kg.toStringAsFixed(0) : kg.toStringAsFixed(2);
        changed = true;
      }
      final rcpNo = result['receiptNumber']?.toString().trim() ?? '';
      if (rcpNo.isNotEmpty) {
        _rcpNoCtrl.text = rcpNo; changed = true;
      }
      if (_selWereda == null) {
        final wid = result['weredaId'] as int?;
        if (wid != null && _weredas.any((w) => w['id'] == wid)) {
          _selWereda = wid; changed = true;
        }
      }
      if (_selEntity == null && _receiptType == 'Mahberat') {
        final mid = result['mahberatId'] as int?;
        if (mid != null && _mahberats.any((m) => m['id'] == mid)) {
          _selEntity = mid; changed = true;
        }
      }
      if (changed && mounted) setState(() {});
      if (result.isNotEmpty && mounted) {
        final parts = <String>[];
        if (kg != null) parts.add('KG: ${kg == kg.roundToDouble() ? kg.toStringAsFixed(0) : kg.toStringAsFixed(2)}');
        if (rcpNo.isNotEmpty) parts.add('Receipt/Site #: $rcpNo');
        if (parts.isNotEmpty) _snack('Scanned: ${parts.join(' · ')} (editable)', color: AppColors.primary);
      }
    } catch (_) {}
    finally { if (mounted) setState(() => _extracting = false); }
  }

  // ── Submit standalone receipt ─────────────────────────────────
  Future<void> _submitReceipt() async {
    if (!_formKey.currentState!.validate()) return;
    if (_images.isEmpty) { _snack('Receipt image is required', color: Colors.red); return; }
    if (_selWereda == null) { _snack('Please select a Wereda', color: Colors.orange); return; }
    if (_selEntity == null) { _snack('Please select a ${_receiptType == "Mahberat" ? "Mahberat" : "Company"}', color: Colors.orange); return; }

    setState(() => _submitting = true);
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) { setState(() => _submitting = false); return; }

    // GPS (if not already fetched)
    if (_lat == null) await _fetchGps();

    // Upload images — abort with clear message if an attached photo fails to upload
    final urls = <String>[];
    for (final img in _images) {
      final u = await _api.uploadImage(img);
      if (u != null && u.isNotEmpty) urls.add(u);
    }
    if (_images.isNotEmpty && urls.length < _images.length) {
      if (mounted) {
        setState(() => _submitting = false);
        _snack(
          'Photo upload failed (${ApiService.lastUploadError ?? "network error"}). Please retry.',
          color: Colors.red,
        );
      }
      return;
    }

    final now = DateTime.now();
    final sub = SubmissionModel(
      userId: user.id, role: user.role,
      weredaId: _selWereda!, mahberatId: _selEntity!,
      vehicleId: _selVehicle ?? user.vehicleId,
      kilogram: double.tryParse(_kgCtrl.text) ?? 0.0,
      rate: _pricePerKg,
      total: _liveTotal,
      date: DateFormat('yyyy-MM-dd').format(now),
      time: DateFormat('HH:mm').format(now),
      notes: _notesCtrl.text.trim(),
      imageUrl: urls.isNotEmpty ? urls.join(',') : null,
      latitude: _lat, longitude: _lng,
      receiptType: _receiptType,
      receiptNumber: _rcpNoCtrl.text.trim().isEmpty ? null : _rcpNoCtrl.text.trim().toUpperCase(),
    );

    bool ok = false;
    String? errorMsg;
    try {
      ok = await _api.submitWork(sub);
      if (!ok) errorMsg = 'Server rejected the submission. Check your data.';
    } catch (e) { errorMsg = 'Network error: $e'; }

    if (mounted) {
      final submittedType = _receiptType;
      setState(() {
        _submitting = false;
        if (ok) {
          _images = []; _kgCtrl.clear(); _notesCtrl.clear();
          _rcpNoCtrl.clear(); _selWereda = null;
          if (!(user.role.toLowerCase().contains('outsource') && user.companyId != null)) {
            _selEntity = null;
          }
          _lat = null; _lng = null;
        }
      });
      _snack(
          ok
              ? (submittedType == 'Outsource'
                  ? '✅ Receipt submitted & shared with Finance, Wereda Mahberat & Outsource Company!'
                  : '✅ Receipt submitted successfully!')
              : (errorMsg ?? 'Submission failed.'),
          color: ok ? Colors.green : Colors.red);
    }
  }

  // ── Transport actions ─────────────────────────────────────────
  Future<void> _accept(Map<String, dynamic> trip) async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    setState(() => _isLoading = true);
    final r = await _api.acceptTransportRequest(
        trip['id'], driverId: user.id, driverName: user.name);
    if (mounted) {
      setState(() { trip['status'] = 'DriverAccepted'; _isLoading = false; });
      _snack(r['success'] == true ? '✅ Job Accepted' : '⚠️ Accepted (offline)',
          color: r['success'] == true ? Colors.green : Colors.orange);
      if (r['success'] == true) _loadTrips();
    }
  }

  Future<void> _reject(Map<String, dynamic> trip) async {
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

    setState(() => _isLoading = true);
    final r = await _api.rejectTransportRequest(
        trip['id'], driverId: user.id, driverName: user.name, notes: reason.trim());
    if (mounted) {
      setState(() {
        _transportTrips.removeWhere((t) => t['id'] == trip['id']);
        _isLoading = false;
      });
      _snack(r['success'] == true ? '⚠️ Trip returned to dispatcher for reassignment.' : (r['message'] ?? 'Failed'),
          color: r['success'] == true ? Colors.orange : Colors.red);
      if (r['success'] == true) _loadTrips();
    }
  }

  Future<void> _pickup(Map<String, dynamic> trip) async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    setState(() => _isLoading = true);
    final r = await _api.markTransportPickedUp(
        trip['id'], driverId: user.id, driverName: user.name);
    if (mounted) {
      setState(() { trip['status'] = 'PickedUp'; _isLoading = false; });
      _snack(r['success'] == true ? '✅ Pickup Confirmed' : (r['message'] ?? 'Failed'),
          color: r['success'] == true ? Colors.green : Colors.red);
      if (r['success'] == true) _loadTrips();
    }
  }

  Future<void> _openTransportReceiptSheet(Map<String, dynamic> trip) async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    if (_weredas.isEmpty || _mahberats.isEmpty) await _loadDropdowns();
    if (!mounted) return;
    await showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      backgroundColor: Colors.transparent,
      builder: (_) => _TransportReceiptSheet(
        trip: trip, user: user, api: _api,
        weredas: _weredas, mahberats: _mahberats,
        pricePerKg: _pricePerKg,
        onDone: (ok, {String? errorDetail}) {
          _snack(ok ? '✅ Receipt submitted!' : (errorDetail ?? 'Failed'),
              color: ok ? Colors.green : Colors.red);
          if (ok) _loadTrips();
        },
      ),
    );
  }

  void _openTripDetail(Map<String, dynamic> trip) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => _TripDetailSheet(trip: trip, isDark: isDark),
    );
  }

  void _snack(String msg, {Color? color}) {
    if (!mounted) return;
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(
      content: Row(children: [
        const SizedBox(width: 2),
        Expanded(child: Text(msg, style: const TextStyle(fontWeight: FontWeight.w600))),
      ]),
      backgroundColor: color ?? AppColors.primary,
      behavior: SnackBarBehavior.floating,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
      margin: const EdgeInsets.fromLTRB(16, 0, 16, 12),
      duration: const Duration(seconds: 3),
    ));
  }

  List<Map<String, dynamic>> get _filteredTrips {
    List<Map<String, dynamic>> list;
    switch (_filterStatus) {
      case 'active':
        list = _transportTrips.where((t) => ['DriverAssigned', 'DriverAccepted',
            'PickedUp', 'MahberatApprovedPickup', 'StaffRejected'].contains(t['status'])).toList();
        break;
      case 'done':
        list = _transportTrips.where((t) => ['ReceiptSubmitted', 'ReceiptVerified',
            'StaffApproved', 'Paid', 'Closed', 'DispatcherRejected', 'DriverRejected'].contains(t['status'])).toList();
        break;
      default:
        list = List<Map<String, dynamic>>.from(_transportTrips);
        break;
    }
    list.sort((a, b) {
      final aRej = a['status'] == 'StaffRejected' ? 0 : 1;
      final bRej = b['status'] == 'StaffRejected' ? 0 : 1;
      return aRej.compareTo(bRej);
    });
    return list;
  }

  // ─────────────────────────────────────────────────────────────
  // BUILD
  // ─────────────────────────────────────────────────────────────
  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final tp     = context.watch<ThemeProvider>();
    final lp     = context.watch<LanguageProvider>();
    final accent = tp.accentColor;
    final ns     = context.watch<NotificationService>();
    final activeJobsCount = ns.unreadJobCount > 0
        ? ns.unreadJobCount
        : _transportTrips.where((t) => t['status'] == 'DriverAssigned' || t['status'] == 'DriverAccepted').length;

    return Scaffold(
      appBar: AppBar(
        leading: IconButton(
          icon: const Icon(Icons.arrow_back_ios_new_rounded),
          onPressed: () => context.canPop() ? context.pop() : context.go('/home'),
        ),
        title: Text(lp.tr('driver_console'),
            style: const TextStyle(fontWeight: FontWeight.w800)),
        flexibleSpace: Container(
            decoration: BoxDecoration(gradient: AppColors.accentGradient(accent))),
        backgroundColor: Colors.transparent,
        foregroundColor: Colors.white,
        elevation: 0,
        actions: [LanguageButton(isDark: true)],
        bottom: TabBar(
          controller: _tabController,
          labelColor: Colors.white,
          unselectedLabelColor: Colors.white54,
          indicatorColor: Colors.white,
          indicatorWeight: 3,
          indicatorSize: TabBarIndicatorSize.label,
          dividerColor: Colors.transparent,
          tabs: [
            Tab(
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  const Icon(Icons.local_shipping_outlined, size: 18),
                  const SizedBox(width: 6),
                  Text(lp.tr('driver_transport_tab')),
                  if (activeJobsCount > 0) ...[
                    const SizedBox(width: 6),
                    Container(
                      padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                      decoration: BoxDecoration(
                        color: const Color(0xFFEF4444),
                        borderRadius: BorderRadius.circular(10),
                        border: Border.all(color: Colors.white, width: 1.5),
                        boxShadow: const [
                          BoxShadow(
                            color: Color(0x66EF4444),
                            blurRadius: 4,
                            offset: Offset(0, 2),
                          ),
                        ],
                      ),
                      child: Text(
                        activeJobsCount > 9 ? '9+' : '$activeJobsCount',
                        style: const TextStyle(
                          color: Colors.white,
                          fontSize: 10,
                          fontWeight: FontWeight.w900,
                        ),
                      ),
                    ),
                  ],
                ],
              ),
            ),
            Tab(icon: const Icon(Icons.receipt_long_outlined, size: 18),
                text: lp.tr('driver_action_receipt')),
          ],
        ),
      ),
      body: TabBarView(
        controller: _tabController,
        children: [
          _buildTransportTab(isDark, tp, accent),
          _buildReceiptTab(isDark, tp, accent),
        ],
      ),
    );
  }

  // ══════════════════════════════════════════════════════════════
  // TAB 1 — Transport Jobs
  // ══════════════════════════════════════════════════════════════
  Widget _buildTransportTab(bool isDark, ThemeProvider tp, Color accent) {
    return Column(children: [
      // ── Filter bar ─────────────────────────────────────────
      Container(
        color: isDark ? AppColors.darkSurface : Colors.white,
        padding: const EdgeInsets.fromLTRB(16, 10, 8, 10),
        child: Row(children: [
          for (final f in [('All', 'all'), ('Active', 'active'), ('Done', 'done')]) ...[
            _FilterChip(label: f.$1, value: f.$2, current: _filterStatus,
                accent: accent, isDark: isDark,
                onTap: () => setState(() => _filterStatus = f.$2)),
            const SizedBox(width: 8),
          ],
          const Spacer(),
          // Server status dot
          Container(width: 8, height: 8,
              decoration: BoxDecoration(
                  color: _serverReachable ? Colors.green : Colors.orange,
                  shape: BoxShape.circle)),
          const SizedBox(width: 6),
          IconButton(
            icon: const Icon(Icons.refresh_rounded),
            onPressed: _loadTrips, color: accent,
            splashRadius: 20, tooltip: 'Refresh'),
        ]),
      ),
      Divider(height: 1, color: isDark ? AppColors.darkBorder : AppColors.divider),

      // ── List ───────────────────────────────────────────────
      Expanded(
        child: _isLoading
            ? Center(child: CircularProgressIndicator(color: accent))
            : RefreshIndicator(
                onRefresh: _loadTrips, color: accent,
                child: _filteredTrips.isEmpty
                    ? _EmptyState(
                        icon: _serverReachable
                            ? Icons.local_shipping_outlined
                            : Icons.wifi_off_rounded,
                        msg: _serverReachable
                            ? 'No transport requests assigned to you yet.'
                            : 'Cannot reach server. Showing cached data.',
                        accent: accent, isDark: isDark,
                        onRetry: _loadTrips)
                    : ListView.builder(
                        padding: const EdgeInsets.fromLTRB(16, 16, 16, 100),
                        itemCount: _filteredTrips.length,
                        itemBuilder: (_, i) => _TripCard(
                          trip: _filteredTrips[i],
                          isDark: isDark, tp: tp,
                          onAccept: () => _accept(_filteredTrips[i]),
                          onReject: () => _reject(_filteredTrips[i]),
                          onPickup: () => _pickup(_filteredTrips[i]),
                          onSubmitReceipt: () => _openTransportReceiptSheet(_filteredTrips[i]),
                          onViewDetail: () => _openTripDetail(_filteredTrips[i]),
                        ).animate()
                            .fadeIn(delay: Duration(milliseconds: i * 50))
                            .slideY(begin: 0.05),
                      ),
              ),
      ),
    ]);
  }

  // ══════════════════════════════════════════════════════════════
  // TAB 2 — Submit Receipt (standalone / general)
  // ══════════════════════════════════════════════════════════════
  Widget _buildReceiptTab(bool isDark, ThemeProvider tp, Color accent) {
    final r    = tp.cardRadius;
    final user = Provider.of<AuthService>(context, listen: false).currentUser;

    final bottomInset = MediaQuery.viewInsetsOf(context).bottom;

    return SingleChildScrollView(
      padding: EdgeInsets.fromLTRB(16, 20, 16, 40 + bottomInset),
      keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
      physics: const BouncingScrollPhysics(),
      child: Form(
        key: _formKey,
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [

          // ── Section: Receipt Type ─────────────────────────
          _SectionCard(
            title: 'Receipt Type',
            icon: Icons.category_rounded,
            accent: accent, isDark: isDark, r: r,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Row(children: [
                  for (final type in ['Mahberat', 'Outsource']) ...[
                    Expanded(child: _TypeButton(
                      label: type,
                      icon: type == 'Mahberat'
                          ? Icons.groups_rounded
                          : Icons.business_rounded,
                      selected: _receiptType == type,
                      accent: accent,
                      onTap: () => setState(() {
                        _receiptType = type;
                        _selEntity = (type == 'Outsource' && user?.companyId != null && _companies.any((c) => c['id'] == user!.companyId))
                            ? user!.companyId
                            : null;
                      }),
                    )),
                    if (type == 'Mahberat') const SizedBox(width: 10),
                  ],
                ]),
                if (_receiptType == 'Outsource') ...[
                  const SizedBox(height: 10),
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
                    decoration: BoxDecoration(
                      color: const Color(0xFF0F766E).withValues(alpha: 0.1),
                      borderRadius: BorderRadius.circular(10),
                      border: Border.all(color: const Color(0xFF0F766E).withValues(alpha: 0.25)),
                    ),
                    child: const Row(
                      children: [
                        Icon(Icons.share_rounded, size: 15, color: Color(0xFF0F766E)),
                        SizedBox(width: 8),
                        Expanded(
                          child: Text(
                            'Shared automatically with Finance Dept, Wereda Mahberat & Outsource Company',
                            style: TextStyle(fontSize: 11, fontWeight: FontWeight.w600, color: Color(0xFF0F766E)),
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ],
            ),
          ).animate().fadeIn(duration: 300.ms).slideY(begin: -0.06),

          const SizedBox(height: 14),

          // ── Section: Location ─────────────────────────────
          _SectionCard(
            title: 'Collection Location',
            icon: Icons.location_on_rounded,
            accent: accent, isDark: isDark, r: r,
            child: Column(children: [
              // Wereda
              _StyledDropdown<int>(
                label: 'Wereda',
                icon: Icons.map_outlined,
                value: _selWereda,
                accent: accent, isDark: isDark,
                items: _weredas.map((w) => DropdownMenuItem<int>(
                    value: w['id'] as int,
                    child: Text(w['name'].toString()))).toList(),
                onChanged: (v) => setState(() {
                  _selWereda = v;
                  _selEntity = null; // reset entity when wereda changes
                }),
                validator: (v) => v == null ? 'Please select a Wereda' : null,
              ),
              const SizedBox(height: 14),

              // Mahberat / Company
              _StyledDropdown<int>(
                label: _receiptType == 'Mahberat' ? 'Mahberat' : 'Company',
                icon: _receiptType == 'Mahberat'
                    ? Icons.groups_outlined
                    : Icons.business_outlined,
                value: _selEntity,
                accent: accent, isDark: isDark,
                items: (_receiptType == 'Mahberat' ? _mahberats : _companies)
                    .map((m) => DropdownMenuItem<int>(
                        value: m['id'] as int,
                        child: Text(m['name'].toString()))).toList(),
                onChanged: (v) => setState(() => _selEntity = v),
                validator: (v) => v == null ? 'Please select a ${_receiptType == "Mahberat" ? "Mahberat" : "Company"}' : null,
              ),

              // Vehicle (drivers only)
              if (user?.isDriver == true) ...[
                const SizedBox(height: 14),
                _StyledDropdown<int>(
                  label: 'Vehicle (optional)',
                  icon: Icons.local_shipping_outlined,
                  value: _selVehicle,
                  accent: accent, isDark: isDark,
                  items: _vehicles.map((v) => DropdownMenuItem<int>(
                      value: v['id'] as int,
                      child: Text(v['plate_number']?.toString() ??
                          v['name']?.toString() ?? '${v['id']}'))).toList(),
                  onChanged: (v) => setState(() => _selVehicle = v),
                ),
              ],

              // GPS row
              const SizedBox(height: 14),
              _GpsRow(
                lat: _lat, lng: _lng,
                loading: _gpsLoading,
                accent: accent, isDark: isDark,
                onFetch: _fetchGps,
                onClear: () => setState(() { _lat = null; _lng = null; }),
              ),
            ]),
          ).animate().fadeIn(delay: 60.ms).slideY(begin: -0.06),

          const SizedBox(height: 14),

          // ── Section: Photos & Evidence ────────────────────
          _SectionCard(
            title: 'Photos & Evidence',
            icon: Icons.camera_alt_rounded,
            accent: accent, isDark: isDark, r: r,
            child: Column(children: [
              // Photo grid
              if (_images.isNotEmpty) ...[
                _PhotoGrid(
                  images: _images,
                  extracting: _extracting,
                  isDark: isDark,
                  onRemove: (i) => setState(() => _images.removeAt(i)),
                ),
                const SizedBox(height: 12),
              ],

              // OCR extracting banner
              if (_extracting)
                _OcrBanner(accent: accent),

              SizedBox(height: _extracting ? 10 : 0),

              // Camera + Gallery buttons
              Row(children: [
                Expanded(child: _PhotoButton(
                  icon: Icons.camera_alt_rounded,
                  label: 'Camera',
                  accent: accent, isDark: isDark,
                  onTap: _extracting ? null : _takePhoto,
                )),
                const SizedBox(width: 12),
                Expanded(child: _PhotoButton(
                  icon: Icons.photo_library_rounded,
                  label: 'Gallery',
                  accent: accent, isDark: isDark,
                  onTap: _extracting ? null : _pickImages,
                )),
              ]),
            ]),
          ).animate().fadeIn(delay: 120.ms).slideY(begin: -0.06),

          const SizedBox(height: 14),

          // ── Section: Weight & Value ───────────────────────
          _SectionCard(
            title: 'Weight & Value',
            icon: Icons.scale_rounded,
            accent: accent, isDark: isDark, r: r,
            child: Column(children: [
              // KG input
              TextFormField(
                controller: _kgCtrl,
                keyboardType: const TextInputType.numberWithOptions(decimal: true),
                style: TextStyle(
                    fontWeight: FontWeight.w700, fontSize: 16,
                    color: isDark ? Colors.white : AppColors.textPrimary),
                decoration: _inputDec('Kilograms collected', Icons.scale_rounded, accent, isDark),
                validator: (v) {
                  if (v == null || v.trim().isEmpty) return 'Enter the weight in KG';
                  if (double.tryParse(v) == null) return 'Enter a valid number';
                  if ((double.tryParse(v) ?? 0) <= 0) return 'Weight must be greater than 0';
                  return null;
                },
              ),
              const SizedBox(height: 14),

              // Receipt number
              TextFormField(
                controller: _rcpNoCtrl,
                textCapitalization: TextCapitalization.characters,
                style: TextStyle(
                    fontWeight: FontWeight.w600,
                    color: isDark ? Colors.white : AppColors.textPrimary),
                decoration: _inputDec('Receipt / Waybill No. (optional)',
                    Icons.receipt_outlined, accent, isDark),
              ),
              const SizedBox(height: 14),

              // Notes
              TextFormField(
                controller: _notesCtrl,
                maxLines: 3,
                style: TextStyle(
                    color: isDark ? Colors.white : AppColors.textPrimary),
                decoration: _inputDec('Additional notes (optional)',
                    Icons.notes_rounded, accent, isDark),
              ),
            ]),
          ).animate().fadeIn(delay: 180.ms).slideY(begin: -0.06),

          const SizedBox(height: 28),

          // ── Submit button ─────────────────────────────────
          _SubmitButton(
            loading: _submitting,
            accent: accent,
            label: 'SUBMIT RECEIPT',
            onPressed: _submitReceipt,
          ).animate().fadeIn(delay: 240.ms).slideY(begin: 0.08),

          const SizedBox(height: 16),
        ]),
      ),
    );
  }

  InputDecoration _inputDec(String label, IconData icon, Color accent, bool isDark) =>
      InputDecoration(
        labelText: label,
        labelStyle: TextStyle(color: accent.withValues(alpha: 0.75), fontSize: 13),
        prefixIcon: Icon(icon, color: accent, size: 20),
        filled: true,
        fillColor: isDark
            ? Colors.white.withValues(alpha: 0.06)
            : accent.withValues(alpha: 0.04),
        border: OutlineInputBorder(
            borderRadius: BorderRadius.circular(14),
            borderSide: BorderSide.none),
        enabledBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(14),
            borderSide: BorderSide(color: accent.withValues(alpha: 0.2))),
        focusedBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(14),
            borderSide: BorderSide(color: accent, width: 2)),
        errorBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(14),
            borderSide: const BorderSide(color: Colors.red, width: 1.5)),
        focusedErrorBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(14),
            borderSide: const BorderSide(color: Colors.red, width: 2)),
        contentPadding: const EdgeInsets.symmetric(vertical: 14, horizontal: 14),
      );
}

// ─────────────────────────────────────────────────────────────────────────────
// Section card
// ─────────────────────────────────────────────────────────────────────────────
class _SectionCard extends StatelessWidget {
  final String title;
  final IconData icon;
  final Color accent;
  final bool isDark;
  final double r;
  final Widget child;
  const _SectionCard({required this.title, required this.icon,
      required this.accent, required this.isDark,
      required this.r, required this.child});

  @override
  Widget build(BuildContext context) => Container(
    decoration: BoxDecoration(
      color: isDark ? AppColors.darkCard : Colors.white,
      borderRadius: BorderRadius.circular(r),
      boxShadow: [BoxShadow(
        color: isDark ? Colors.black26 : AppColors.shadow,
        blurRadius: 10, offset: const Offset(0, 4))]),
    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      // Card header
      Container(
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 12),
        decoration: BoxDecoration(
          gradient: LinearGradient(
            colors: [accent, accent.withValues(alpha: 0.8)],
            begin: Alignment.centerLeft, end: Alignment.centerRight),
          borderRadius: BorderRadius.vertical(top: Radius.circular(r))),
        child: Row(children: [
          Container(
            padding: const EdgeInsets.all(6),
            decoration: BoxDecoration(
              color: Colors.white.withValues(alpha: 0.2),
              borderRadius: BorderRadius.circular(8)),
            child: Icon(icon, color: Colors.white, size: 16)),
          const SizedBox(width: 10),
          Text(title, style: const TextStyle(color: Colors.white,
              fontWeight: FontWeight.w700, fontSize: 14)),
        ])),
      // Card body
      Padding(padding: const EdgeInsets.all(16), child: child),
    ]),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Type toggle button
// ─────────────────────────────────────────────────────────────────────────────
class _TypeButton extends StatelessWidget {
  final String label;
  final IconData icon;
  final bool selected;
  final Color accent;
  final VoidCallback onTap;
  const _TypeButton({required this.label, required this.icon,
      required this.selected, required this.accent, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    return GestureDetector(
      onTap: onTap,
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 200),
        padding: const EdgeInsets.symmetric(vertical: 14),
        decoration: BoxDecoration(
          gradient: selected ? AppColors.accentGradient(accent) : null,
          color: selected ? null
              : isDark ? Colors.white.withValues(alpha: 0.07) : Colors.grey.shade50,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(
            color: selected ? Colors.transparent
                : isDark ? Colors.white12 : Colors.grey.shade200,
            width: 1.5),
          boxShadow: selected ? [BoxShadow(
              color: accent.withValues(alpha: 0.3),
              blurRadius: 8, offset: const Offset(0, 3))] : null),
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          Icon(icon, size: 22,
              color: selected ? Colors.white
                  : isDark ? Colors.white38 : Colors.grey[400]),
          const SizedBox(height: 6),
          Text(label, style: TextStyle(
            fontSize: 13, fontWeight: FontWeight.w700,
            color: selected ? Colors.white
                : isDark ? Colors.white54 : Colors.grey[500])),
        ]),
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Styled dropdown
// ─────────────────────────────────────────────────────────────────────────────
class _StyledDropdown<T> extends StatelessWidget {
  final String label;
  final IconData icon;
  final T? value;
  final Color accent;
  final bool isDark;
  final List<DropdownMenuItem<T>> items;
  final void Function(T?) onChanged;
  final String? Function(T?)? validator;
  const _StyledDropdown({required this.label, required this.icon,
      required this.value, required this.accent, required this.isDark,
      required this.items, required this.onChanged, this.validator});

  @override
  Widget build(BuildContext context) => DropdownButtonFormField<T>(
    key: ValueKey(value),
    initialValue: value,
    decoration: InputDecoration(
      labelText: label,
      labelStyle: TextStyle(color: accent.withValues(alpha: 0.75), fontSize: 13),
      prefixIcon: Icon(icon, color: accent, size: 20),
      filled: true,
      fillColor: isDark
          ? Colors.white.withValues(alpha: 0.06)
          : accent.withValues(alpha: 0.04),
      border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide.none),
      enabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide(color: accent.withValues(alpha: 0.2))),
      focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide(color: accent, width: 2)),
      errorBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: const BorderSide(color: Colors.red, width: 1.5)),
      contentPadding: const EdgeInsets.symmetric(vertical: 14, horizontal: 14),
    ),
    dropdownColor: isDark ? AppColors.darkSurface : Colors.white,
    icon: Icon(Icons.keyboard_arrow_down_rounded, color: accent),
    isExpanded: true,
    items: items,
    onChanged: (v) => SchedulerBinding.instance
        .addPostFrameCallback((_) => onChanged(v)),
    validator: validator,
    style: TextStyle(
        color: isDark ? Colors.white : AppColors.textPrimary,
        fontWeight: FontWeight.w600, fontSize: 14),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// GPS row widget
// ─────────────────────────────────────────────────────────────────────────────
class _GpsRow extends StatelessWidget {
  final double? lat, lng;
  final bool loading;
  final Color accent;
  final bool isDark;
  final VoidCallback onFetch, onClear;
  const _GpsRow({required this.lat, required this.lng, required this.loading,
      required this.accent, required this.isDark,
      required this.onFetch, required this.onClear});

  @override
  Widget build(BuildContext context) {
    final hasGps = lat != null && lng != null;
    return AnimatedContainer(
      duration: const Duration(milliseconds: 250),
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: hasGps
            ? Colors.teal.withValues(alpha: 0.08)
            : isDark ? Colors.white.withValues(alpha: 0.04) : Colors.grey.shade50,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(
            color: hasGps
                ? Colors.teal.withValues(alpha: 0.3)
                : isDark ? Colors.white12 : Colors.grey.shade200)),
      child: Row(children: [
        Container(
          padding: const EdgeInsets.all(8),
          decoration: BoxDecoration(
            color: hasGps ? Colors.teal.withValues(alpha: 0.15) : accent.withValues(alpha: 0.1),
            shape: BoxShape.circle),
          child: Icon(
            hasGps ? Icons.gps_fixed_rounded : Icons.gps_off_rounded,
            size: 20, color: hasGps ? Colors.teal : accent)),
        const SizedBox(width: 12),
        Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(hasGps ? 'GPS Captured' : 'GPS Location',
              style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13,
                  color: hasGps ? Colors.teal
                      : isDark ? Colors.white70 : AppColors.textPrimary)),
          Text(
            hasGps
                ? '${lat!.toStringAsFixed(5)}, ${lng!.toStringAsFixed(5)}'
                : 'Tap to capture current location',
            style: TextStyle(fontSize: 11,
                color: hasGps ? Colors.teal.withValues(alpha: 0.8) : Colors.grey[500])),
        ])),
        if (loading)
          const SizedBox(width: 24, height: 24,
              child: CircularProgressIndicator(strokeWidth: 2, color: Colors.teal))
        else if (hasGps)
          IconButton(
            icon: const Icon(Icons.close_rounded, size: 18, color: Colors.teal),
            onPressed: onClear, tooltip: 'Clear GPS')
        else
          TextButton.icon(
            onPressed: onFetch,
            icon: Icon(Icons.my_location_rounded, size: 16, color: accent),
            label: Text('Get GPS', style: TextStyle(color: accent, fontWeight: FontWeight.w700, fontSize: 12)),
            style: TextButton.styleFrom(
                backgroundColor: accent.withValues(alpha: 0.1),
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6))),
      ]),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Photo grid
// ─────────────────────────────────────────────────────────────────────────────
class _PhotoGrid extends StatelessWidget {
  final List<XFile> images;
  final bool extracting;
  final bool isDark;
  final void Function(int) onRemove;
  const _PhotoGrid({required this.images, required this.extracting,
      required this.isDark, required this.onRemove});

  @override
  Widget build(BuildContext context) {
    return GridView.builder(
      shrinkWrap: true,
      physics: const NeverScrollableScrollPhysics(),
      gridDelegate: const SliverGridDelegateWithFixedCrossAxisCount(
          crossAxisCount: 3, crossAxisSpacing: 8, mainAxisSpacing: 8,
          childAspectRatio: 1),
      itemCount: images.length,
      itemBuilder: (_, i) => Stack(children: [
        FutureBuilder<Uint8List>(
          future: images[i].readAsBytes(),
          builder: (_, snap) {
            if (!snap.hasData) {
              return Container(
              decoration: BoxDecoration(
                color: isDark ? Colors.white12 : Colors.grey.shade100,
                borderRadius: BorderRadius.circular(12)),
              child: const Center(child: CircularProgressIndicator(strokeWidth: 2)));
            }
            return ClipRRect(
              borderRadius: BorderRadius.circular(12),
              child: Image.memory(snap.data!, fit: BoxFit.cover,
                  width: double.infinity, height: double.infinity));
          }),
        // OCR badge on first image
        if (i == 0 && extracting)
          Positioned(bottom: 4, left: 4, right: 4,
              child: Container(
                padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 3),
                decoration: BoxDecoration(
                  color: AppColors.primary.withValues(alpha: 0.85),
                  borderRadius: BorderRadius.circular(6)),
                child: const Row(mainAxisSize: MainAxisSize.min, children: [
                  SizedBox(width: 10, height: 10,
                      child: CircularProgressIndicator(strokeWidth: 2, color: Colors.white)),
                  SizedBox(width: 4),
                  Text('Reading…', style: TextStyle(color: Colors.white, fontSize: 9, fontWeight: FontWeight.w700)),
                ]))),
        // Remove button
        Positioned(top: 4, right: 4,
            child: GestureDetector(
              onTap: () => onRemove(i),
              child: Container(
                width: 22, height: 22,
                decoration: const BoxDecoration(
                    color: Colors.red, shape: BoxShape.circle),
                child: const Icon(Icons.close_rounded, color: Colors.white, size: 13)))),
      ]),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// OCR banner
// ─────────────────────────────────────────────────────────────────────────────
class _OcrBanner extends StatelessWidget {
  final Color accent;
  const _OcrBanner({required this.accent});

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
    decoration: BoxDecoration(
      color: accent.withValues(alpha: 0.08),
      borderRadius: BorderRadius.circular(12),
      border: Border.all(color: accent.withValues(alpha: 0.25))),
    child: Row(children: [
      SizedBox(width: 16, height: 16,
          child: CircularProgressIndicator(strokeWidth: 2.5, color: accent)),
      const SizedBox(width: 10),
      Expanded(child: Text('Reading receipt — extracting KG & location…',
          style: TextStyle(fontSize: 12, color: accent, fontWeight: FontWeight.w600))),
    ]),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Photo action button
// ─────────────────────────────────────────────────────────────────────────────
class _PhotoButton extends StatelessWidget {
  final IconData icon;
  final String label;
  final Color accent;
  final bool isDark;
  final VoidCallback? onTap;
  const _PhotoButton({required this.icon, required this.label,
      required this.accent, required this.isDark, required this.onTap});

  @override
  Widget build(BuildContext context) => GestureDetector(
    onTap: onTap,
    child: AnimatedOpacity(
      opacity: onTap == null ? 0.5 : 1.0,
      duration: const Duration(milliseconds: 200),
      child: Container(
        padding: const EdgeInsets.symmetric(vertical: 14),
        decoration: BoxDecoration(
          color: accent.withValues(alpha: 0.08),
          borderRadius: BorderRadius.circular(14),
          border: Border.all(color: accent.withValues(alpha: 0.3))),
        child: Column(children: [
          Icon(icon, color: accent, size: 26),
          const SizedBox(height: 6),
          Text(label, style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700, color: accent)),
        ]),
      ),
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Submit button
// ─────────────────────────────────────────────────────────────────────────────
class _SubmitButton extends StatelessWidget {
  final bool loading;
  final Color accent;
  final String label;
  final VoidCallback onPressed;
  const _SubmitButton({required this.loading, required this.accent,
      required this.label, required this.onPressed});

  @override
  Widget build(BuildContext context) => Container(
    height: 56,
    decoration: BoxDecoration(
      gradient: loading ? null : AppColors.accentGradient(accent),
      color: loading ? Colors.grey.shade300 : null,
      borderRadius: BorderRadius.circular(16),
      boxShadow: loading ? null : [BoxShadow(
          color: accent.withValues(alpha: 0.4),
          blurRadius: 14, offset: const Offset(0, 5))]),
    child: ElevatedButton(
      onPressed: loading ? null : onPressed,
      style: ElevatedButton.styleFrom(
          backgroundColor: Colors.transparent, shadowColor: Colors.transparent,
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16))),
      child: loading
          ? const Row(mainAxisAlignment: MainAxisAlignment.center, children: [
              SizedBox(width: 20, height: 20,
                  child: CircularProgressIndicator(color: Colors.white, strokeWidth: 2.5)),
              SizedBox(width: 12),
              Text('Submitting…', style: TextStyle(fontSize: 15,
                  fontWeight: FontWeight.w800, color: Colors.white)),
            ])
          : Row(mainAxisAlignment: MainAxisAlignment.center, children: [
              const Icon(Icons.send_rounded, color: Colors.white, size: 20),
              const SizedBox(width: 10),
              Text(label, style: const TextStyle(fontSize: 15,
                  fontWeight: FontWeight.w800, color: Colors.white,
                  letterSpacing: 0.5)),
            ]),
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Filter chip
// ─────────────────────────────────────────────────────────────────────────────
class _FilterChip extends StatelessWidget {
  final String label, value, current;
  final Color accent;
  final bool isDark;
  final VoidCallback onTap;
  const _FilterChip({required this.label, required this.value,
      required this.current, required this.accent,
      required this.isDark, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final sel = current == value;
    return GestureDetector(
      onTap: onTap,
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 200),
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 7),
        decoration: BoxDecoration(
          gradient: sel ? AppColors.accentGradient(accent) : null,
          color: sel ? null
              : isDark ? Colors.white.withValues(alpha: 0.08)
              : accent.withValues(alpha: 0.08),
          borderRadius: BorderRadius.circular(20),
          border: sel ? null : Border.all(color: accent.withValues(alpha: 0.3)),
          boxShadow: sel ? [BoxShadow(color: accent.withValues(alpha: 0.3),
              blurRadius: 8, offset: const Offset(0, 3))] : null),
        child: Text(label, style: TextStyle(
          color: sel ? Colors.white : isDark ? Colors.white70 : accent,
          fontWeight: FontWeight.w700, fontSize: 12)),
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Empty state
// ─────────────────────────────────────────────────────────────────────────────
class _EmptyState extends StatelessWidget {
  final IconData icon;
  final String msg;
  final Color accent;
  final bool isDark;
  final VoidCallback onRetry;
  const _EmptyState({required this.icon, required this.msg,
      required this.accent, required this.isDark, required this.onRetry});

  @override
  Widget build(BuildContext context) => Center(
    child: Padding(
      padding: const EdgeInsets.all(32),
      child: Column(mainAxisSize: MainAxisSize.min, children: [
        Container(
          width: 88, height: 88,
          decoration: BoxDecoration(
            gradient: LinearGradient(colors: [
              accent.withValues(alpha: 0.15), accent.withValues(alpha: 0.06)]),
            shape: BoxShape.circle),
          child: Icon(icon, size: 40, color: accent)),
        const SizedBox(height: 20),
        Text(msg, textAlign: TextAlign.center,
            style: TextStyle(fontSize: 14,
                color: isDark ? Colors.white54 : Colors.grey[500])),
        const SizedBox(height: 20),
        ElevatedButton.icon(
          onPressed: onRetry,
          icon: const Icon(Icons.refresh_rounded, size: 18),
          label: const Text('Refresh'),
          style: ElevatedButton.styleFrom(
              backgroundColor: accent, foregroundColor: Colors.white,
              shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
              padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 12))),
      ]),
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Trip card widget
// ─────────────────────────────────────────────────────────────────────────────
class _TripCard extends StatelessWidget {
  final Map<String, dynamic> trip;
  final bool isDark;
  final ThemeProvider tp;
  final VoidCallback onAccept, onReject, onPickup, onSubmitReceipt, onViewDetail;
  const _TripCard({required this.trip, required this.isDark,
      required this.tp, required this.onAccept, required this.onReject,
      required this.onPickup, required this.onSubmitReceipt,
      required this.onViewDetail});

  @override
  Widget build(BuildContext context) {
    final status = trip['status']?.toString() ?? '';
    final style  = AppColors.statusStyle(status);
    final accent = tp.accentColor;
    final r      = tp.cardRadius;
    final isActive = const [
      'DriverAssigned',
      'DriverAccepted',
      'PickedUp',
      'MahberatApprovedPickup',
      'StaffRejected',
    ].contains(status);

    String? activeTimeText;
    if (status == 'DriverAccepted' || status == 'PickedUp' || status == 'MahberatApprovedPickup') {
      final rawAt = (trip['driver_action_at'] ?? trip['accepted_at'] ?? trip['updated_at'] ?? trip['created_at'])?.toString();
      if (rawAt != null && rawAt.isNotEmpty) {
        final dt = DateTime.tryParse(rawAt);
        if (dt != null) {
          final diff = DateTime.now().difference(dt.toLocal());
          if (diff.inMinutes < 1) {
            activeTimeText = 'Active just now';
          } else if (diff.inHours < 1) {
            activeTimeText = 'Active ${diff.inMinutes}m';
          } else if (diff.inDays < 1) {
            activeTimeText = 'Active ${diff.inHours}h ${diff.inMinutes % 60}m';
          } else {
            activeTimeText = 'Active ${diff.inDays}d ${diff.inHours % 24}h';
          }
        }
      }
    }

    return Container(
      margin: const EdgeInsets.only(bottom: 16),
      decoration: BoxDecoration(
        color: isDark ? AppColors.darkCard : Colors.white,
        borderRadius: BorderRadius.circular(r),
        border: Border.all(
          color: isActive
              ? style.fg.withValues(alpha: 0.7)
              : (isDark ? Colors.white12 : Colors.grey.shade200),
          width: isActive ? 1.8 : 1.0,
        ),
        boxShadow: [BoxShadow(
            color: isActive
                ? style.fg.withValues(alpha: 0.14)
                : (isDark ? Colors.black26 : AppColors.shadow),
            blurRadius: 12, offset: const Offset(0, 4))]),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        // Card header
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 13),
          decoration: BoxDecoration(
            gradient: AppColors.accentGradient(accent),
            borderRadius: BorderRadius.vertical(top: Radius.circular(r))),
          child: Row(children: [
            Container(
              padding: const EdgeInsets.all(7),
              decoration: BoxDecoration(
                color: Colors.white.withValues(alpha: 0.2),
                borderRadius: BorderRadius.circular(9)),
              child: const Icon(Icons.local_shipping_rounded,
                  color: Colors.white, size: 17)),
            const SizedBox(width: 10),
            Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(trip['request_number'] ?? 'TR-?',
                  style: const TextStyle(color: Colors.white,
                      fontWeight: FontWeight.w800, fontSize: 13)),
              if (((trip['mahberat_user_name'] ?? trip['mahberat_name']) ?? '').toString().trim().isNotEmpty)
                Text(
                  ((trip['mahberat_user_name'] ?? '').toString().trim().isNotEmpty &&
                          trip['receipt_mahberat_id'] == null)
                      ? trip['mahberat_user_name'].toString()
                      : (trip['mahberat_name'] ?? trip['mahberat_user_name'] ?? '').toString(),
                  style: const TextStyle(color: Colors.white70, fontSize: 11)),
            ])),
            // Status badge
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
              decoration: BoxDecoration(
                color: Colors.white.withValues(alpha: 0.2),
                borderRadius: BorderRadius.circular(20),
                border: Border.all(color: Colors.white.withValues(alpha: 0.35))),
              child: Row(mainAxisSize: MainAxisSize.min, children: [
                Icon(style.icon, color: Colors.white, size: 11),
                const SizedBox(width: 4),
                Text(_label(status), style: const TextStyle(
                    color: Colors.white, fontSize: 10, fontWeight: FontWeight.w700)),
              ])),
          ])),

        // Body
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 14, 16, 16),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            _InfoRow(Icons.location_on_outlined, 'Pickup',
                trip['pickup_location'] ?? '—', accent, isDark),
            const SizedBox(height: 8),
            _InfoRow(Icons.flag_outlined, 'Destination',
                trip['destination'] ?? '—', accent, isDark),
            const SizedBox(height: 8),
            _InfoRow(Icons.inventory_2_outlined, 'Cargo',
                trip['passenger_item_details'] ?? '—', accent, isDark),
            const SizedBox(height: 8),
            _InfoRow(Icons.schedule_outlined, 'Schedule',
                '${(trip['requested_date'] ?? '').toString().split('T').first}'
                ' @ ${trip['requested_time'] ?? '—'}',
                accent, isDark),
            if (activeTimeText != null) ...[
              const SizedBox(height: 8),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                decoration: BoxDecoration(
                  color: style.bg,
                  borderRadius: BorderRadius.circular(8),
                  border: Border.all(color: style.fg.withValues(alpha: 0.3)),
                ),
                child: Row(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Icon(Icons.timer_outlined, size: 13, color: style.fg),
                    const SizedBox(width: 6),
                    Text(
                      '${_label(status)} • $activeTimeText',
                      style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: style.fg),
                    ),
                  ],
                ),
              ),
            ],
            if ((trip['special_instructions'] ?? '').toString().isNotEmpty) ...[
              const SizedBox(height: 8),
              _InfoRow(Icons.info_outline_rounded, 'Notes',
                  trip['special_instructions'], accent, isDark),
            ],
            if (trip['actual_kilogram'] != null) ...[
              const SizedBox(height: 8),
              _InfoRow(Icons.scale_rounded, 'Weight',
                  '${trip['actual_kilogram']} KG', accent, isDark),
            ],
            if ((trip['receipt_photo_url'] ?? trip['image_url'] ?? '').toString().isNotEmpty) ...[
              const SizedBox(height: 8),
              GestureDetector(
                onTap: onViewDetail,
                child: Container(
                  padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                  decoration: BoxDecoration(
                    color: Colors.green.withValues(alpha: isDark ? 0.2 : 0.08),
                    borderRadius: BorderRadius.circular(8),
                    border: Border.all(color: Colors.green.withValues(alpha: 0.3)),
                  ),
                  child: const Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Icon(Icons.image_rounded, size: 14, color: Colors.green),
                      SizedBox(width: 6),
                      Text(
                        'Receipt Image Attached (Tap to view)',
                        style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: Colors.green),
                      ),
                      SizedBox(width: 4),
                      Icon(Icons.arrow_forward_ios_rounded, size: 10, color: Colors.green),
                    ],
                  ),
                ),
              ),
            ],
            const SizedBox(height: 16),
            // Step tracker
            _StepTracker(status: status, accent: accent),
            const SizedBox(height: 16),
            // Action buttons
            _ActionButtons(
              status: status, accent: accent, r: r,
              staffNotes: (trip['staff_notes'] ?? '').toString(),
              onAccept: onAccept, onReject: onReject,
              onPickup: onPickup, onSubmitReceipt: onSubmitReceipt,
              onViewDetail: onViewDetail),
          ])),
      ]),
    );
  }

  static String _label(String s) => {
    'DriverAssigned':         'Assigned',
    'DriverAccepted':         'Accepted',
    'PickedUp':               'Picked Up',
    'MahberatApprovedPickup': 'Verified',
    'ReceiptSubmitted':       'Submitted',
    'ReceiptVerified':        'Verified',
    'StaffApproved':          'Approved',
    'Paid':                   'Paid',
    'DispatcherRejected':     'Rejected',
    'DriverRejected':         'Rejected',
    'StaffRejected':          'Rejected',
  }[s] ?? s;
}

class _InfoRow extends StatelessWidget {
  final IconData icon;
  final String label, value;
  final Color accent;
  final bool isDark;
  const _InfoRow(this.icon, this.label, this.value, this.accent, this.isDark);

  @override
  Widget build(BuildContext context) => Row(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      Container(
        padding: const EdgeInsets.all(4),
        decoration: BoxDecoration(
            color: accent.withValues(alpha: 0.1),
            borderRadius: BorderRadius.circular(6)),
        child: Icon(icon, size: 12, color: accent)),
      const SizedBox(width: 8),
      Expanded(child: RichText(text: TextSpan(
        text: '$label: ',
        style: TextStyle(fontWeight: FontWeight.w600, fontSize: 12,
            color: isDark ? Colors.white54 : AppColors.textSecondary,
            fontFamily: 'Inter'),
        children: [TextSpan(text: value, style: TextStyle(
            fontWeight: FontWeight.w500, fontSize: 12,
            color: isDark ? Colors.white : AppColors.textPrimary))],
      ))),
    ],
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// 5-step progress tracker
// ─────────────────────────────────────────────────────────────────────────────
class _StepTracker extends StatelessWidget {
  final String status;
  final Color accent;
  const _StepTracker({required this.status, required this.accent});

  static const _steps = ['Assigned', 'Accepted', 'Picked Up', 'Receipt', 'Done'];
  static const _rejected = ['DispatcherRejected', 'DriverRejected', 'StaffRejected'];
  static const _idxMap = {
    'DriverAssigned': 0, 'DriverAccepted': 1,
    'PickedUp': 2, 'MahberatApprovedPickup': 2,
    'ReceiptSubmitted': 3, 'ReceiptVerified': 3,
    'StaffApproved': 4, 'Paid': 4,
  };

  @override
  Widget build(BuildContext context) {
    if (_rejected.contains(status)) {
      final isDriverRej = status == 'DriverRejected';
      return Container(
        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
        decoration: BoxDecoration(
          color: isDriverRej ? const Color(0xFFFEF3C7) : AppColors.statusRejectedBg,
          borderRadius: BorderRadius.circular(10),
          border: Border.all(color: (isDriverRej ? const Color(0xFFD97706) : AppColors.statusRejectedFg).withValues(alpha: 0.3))),
        child: Row(children: [
          Icon(isDriverRej ? Icons.assignment_return_outlined : Icons.cancel_outlined,
              color: isDriverRej ? const Color(0xFFD97706) : AppColors.statusRejectedFg, size: 16),
          const SizedBox(width: 8),
          Expanded(child: Text(
              isDriverRej ? 'Rejected — Returned to Dispatcher' : 'Trip Rejected',
              style: TextStyle(
                  color: isDriverRej ? const Color(0xFF92400E) : AppColors.statusRejectedFg,
                  fontWeight: FontWeight.w700, fontSize: 12))),
        ]));
    }

    final idx = _idxMap[status] ?? 0;
    return Row(
      children: List.generate(_steps.length * 2 - 1, (i) {
        if (i.isOdd) {
          final done = i ~/ 2 < idx;
          return Expanded(child: Container(height: 3,
            decoration: BoxDecoration(
              gradient: done ? AppColors.accentGradient(accent) : null,
              color: done ? null : Colors.grey.shade200,
              borderRadius: BorderRadius.circular(2))));
        }
        final si     = i ~/ 2;
        final done   = si < idx;
        final active = si == idx;
        return Column(children: [
          AnimatedContainer(
            duration: const Duration(milliseconds: 300),
            width: 28, height: 28,
            decoration: BoxDecoration(
              shape: BoxShape.circle,
              gradient: done ? AppColors.accentGradient(accent) : null,
              color: done ? null : active ? Colors.white : Colors.grey.shade100,
              border: Border.all(
                  color: done || active ? accent : Colors.grey.shade300,
                  width: active ? 2.5 : 1.5),
              boxShadow: active ? [BoxShadow(
                  color: accent.withValues(alpha: 0.35),
                  blurRadius: 6, offset: const Offset(0, 2))] : null),
            child: Center(child: done
                ? const Icon(Icons.check_rounded, size: 14, color: Colors.white)
                : Text('${si + 1}', style: TextStyle(fontSize: 10,
                    fontWeight: FontWeight.w800,
                    color: active ? accent : Colors.grey.shade400)))),
          const SizedBox(height: 4),
          SizedBox(width: 54, child: Text(_steps[si],
            textAlign: TextAlign.center, maxLines: 1,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(fontSize: 8,
              color: done || active ? accent : Colors.grey.shade400,
              fontWeight: active ? FontWeight.w700 : FontWeight.normal))),
        ]);
      }),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Action buttons
// ─────────────────────────────────────────────────────────────────────────────
class _ActionButtons extends StatelessWidget {
  final String status;
  final Color accent;
  final double r;
  final String staffNotes;
  final VoidCallback onAccept, onReject, onPickup, onSubmitReceipt, onViewDetail;
  const _ActionButtons({required this.status, required this.accent,
      required this.r, this.staffNotes = '', required this.onAccept, required this.onReject,
      required this.onPickup, required this.onSubmitReceipt,
      required this.onViewDetail});

  Widget _gradBtn({required VoidCallback onTap, required Widget child,
      required Gradient gradient, double? height}) =>
      Container(
        height: height ?? 46,
        decoration: BoxDecoration(
          gradient: gradient, borderRadius: BorderRadius.circular(r * 0.7),
          boxShadow: [BoxShadow(
              color: (gradient as LinearGradient).colors.first.withValues(alpha: 0.35),
              blurRadius: 8, offset: const Offset(0, 3))]),
        child: ElevatedButton(
          onPressed: onTap,
          style: ElevatedButton.styleFrom(
              backgroundColor: Colors.transparent, shadowColor: Colors.transparent,
              shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(r * 0.7))),
          child: child));

  @override
  Widget build(BuildContext context) {
    switch (status) {
      case 'DriverAssigned':
        return Row(children: [
          Expanded(child: SizedBox(height: 46,
            child: OutlinedButton.icon(
              onPressed: onReject,
              icon: const Icon(Icons.close_rounded, color: Colors.red, size: 16),
              label: const Text('Reject', style: TextStyle(color: Colors.red, fontWeight: FontWeight.w700)),
              style: OutlinedButton.styleFrom(
                  side: const BorderSide(color: Colors.red),
                  shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)))))),
          const SizedBox(width: 12),
          Expanded(child: _gradBtn(
            gradient: AppColors.accentGradient(accent), onTap: onAccept,
            child: Row(mainAxisAlignment: MainAxisAlignment.center, children: [
              const Icon(Icons.check_rounded, color: Colors.white, size: 16),
              const SizedBox(width: 6),
              const Text('Accept', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700)),
            ]))),
        ]);

      case 'DriverAccepted':
        return SizedBox(width: double.infinity, child: _gradBtn(
          gradient: AppColors.accentGradient(accent), onTap: onPickup,
          child: Row(mainAxisAlignment: MainAxisAlignment.center, children: [
            const Icon(Icons.hail_rounded, color: Colors.white, size: 18),
            const SizedBox(width: 8),
            const Text('Confirm Pickup', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700)),
          ])));

      case 'PickedUp':
      case 'MahberatApprovedPickup':
        return SizedBox(width: double.infinity, child: _gradBtn(
          gradient: AppColors.emeraldGradient, onTap: onSubmitReceipt,
          child: Row(mainAxisAlignment: MainAxisAlignment.center, children: [
            const Icon(Icons.receipt_long_rounded, color: Colors.white, size: 18),
            const SizedBox(width: 8),
            const Text('Submit KG Receipt', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700)),
          ])));

      case 'StaffRejected':
        final reasonText = staffNotes.trim().isNotEmpty
            ? 'Rejected by Staff: ${staffNotes.trim()}'
            : 'Receipt rejected by Staff — please correct and send again.';
        return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
            decoration: BoxDecoration(
                color: AppColors.statusRejectedBg,
                borderRadius: BorderRadius.circular(10),
                border: Border.all(color: AppColors.statusRejectedFg.withValues(alpha: 0.35))),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Icon(Icons.error_outline_rounded, color: AppColors.statusRejectedFg, size: 17),
              const SizedBox(width: 8),
              Expanded(child: Text(reasonText,
                  style: TextStyle(color: AppColors.statusRejectedFg, fontWeight: FontWeight.w700, fontSize: 12))),
            ])),
          const SizedBox(height: 10),
          SizedBox(width: double.infinity, child: _gradBtn(
            gradient: const LinearGradient(colors: [Color(0xFFEA580C), Color(0xFFD97706)]),
            onTap: onSubmitReceipt,
            child: const Row(mainAxisAlignment: MainAxisAlignment.center, children: [
              Icon(Icons.refresh_rounded, color: Colors.white, size: 18),
              SizedBox(width: 8),
              Text('Correct & Send Again', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700)),
            ]))),
          const SizedBox(height: 8),
          SizedBox(height: 42, child: OutlinedButton.icon(
            onPressed: onViewDetail,
            icon: Icon(Icons.open_in_new_rounded, size: 15, color: accent),
            label: Text('View Details', style: TextStyle(color: accent, fontWeight: FontWeight.w700)),
            style: OutlinedButton.styleFrom(
                side: BorderSide(color: accent),
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12))))),
        ]);

      default:
        final style = AppColors.statusStyle(status);
        final msgs = {
          'ReceiptSubmitted': 'Receipt submitted — awaiting Mahberat review.',
          'ReceiptVerified':  'Receipt verified — awaiting staff approval.',
          'StaffApproved':    'Approved — payment being processed.',
          'Paid':             '✅ Payment complete. Job done!',
        };
        return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
            decoration: BoxDecoration(
                color: style.bg, borderRadius: BorderRadius.circular(10)),
            child: Row(children: [
              Icon(style.icon, color: style.fg, size: 16),
              const SizedBox(width: 8),
              Expanded(child: Text(msgs[status] ?? 'Awaiting next action.',
                  style: TextStyle(color: style.fg, fontWeight: FontWeight.w600, fontSize: 12))),
            ])),
          const SizedBox(height: 10),
          SizedBox(height: 42, child: OutlinedButton.icon(
            onPressed: onViewDetail,
            icon: Icon(Icons.open_in_new_rounded, size: 15, color: accent),
            label: Text('View Details', style: TextStyle(color: accent, fontWeight: FontWeight.w700)),
            style: OutlinedButton.styleFrom(
                side: BorderSide(color: accent),
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12))))),
        ]);
    }
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Transport receipt bottom sheet (for trip-linked submission)
// ─────────────────────────────────────────────────────────────────────────────
class _TransportReceiptSheet extends StatefulWidget {
  final Map<String, dynamic> trip;
  final dynamic user;
  final ApiService api;
  final List<Map<String, dynamic>> weredas, mahberats;
  final double pricePerKg;
  final void Function(bool ok, {String? errorDetail}) onDone;
  const _TransportReceiptSheet({required this.trip, required this.user,
      required this.api, required this.weredas, required this.mahberats,
      required this.pricePerKg, required this.onDone});
  @override
  State<_TransportReceiptSheet> createState() => _TransportReceiptSheetState();
}

class _TransportReceiptSheetState extends State<_TransportReceiptSheet> {
  final _formKey      = GlobalKey<FormState>();
  final _kgCtrl       = TextEditingController();
  final _pickupCtrl   = TextEditingController();
  final _driverCtrl   = TextEditingController();
  final _notesCtrl    = TextEditingController();
  final _rcpNoCtrl    = TextEditingController();
  final _kgFocus      = FocusNode();
  final _pickupFocus  = FocusNode();
  final _rcpNoFocus   = FocusNode();
  final _notesFocus   = FocusNode();
  final _kgKey        = GlobalKey();
  final _pickupKey    = GlobalKey();
  final _rcpNoKey     = GlobalKey();
  final _notesKey     = GlobalKey();
  int? _selWereda, _selMahberat;
  final List<XFile> _photos = [];
  bool _loading = false, _extracting = false;

  @override
  void initState() {
    super.initState();
    _kgCtrl.addListener(() => setState(() {}));
    _kgFocus.addListener(() {
      if (_kgFocus.hasFocus) _scrollFieldIntoView(_kgKey);
    });
    _pickupFocus.addListener(() {
      if (_pickupFocus.hasFocus) _scrollFieldIntoView(_pickupKey);
    });
    _rcpNoFocus.addListener(() {
      if (_rcpNoFocus.hasFocus) _scrollFieldIntoView(_rcpNoKey);
    });
    _notesFocus.addListener(() {
      if (_notesFocus.hasFocus) _scrollFieldIntoView(_notesKey);
    });
    _autoFill();
  }

  void _scrollFieldIntoView(GlobalKey key) {
    Future.delayed(const Duration(milliseconds: 260), () {
      if (!mounted) return;
      final ctx = key.currentContext;
      if (ctx != null && ctx.mounted) {
        Scrollable.ensureVisible(
          ctx,
          alignment: 0.25,
          duration: const Duration(milliseconds: 220),
          curve: Curves.easeOut,
        );
      }
    });
  }

  int? _toInt(dynamic v) => v is int ? v : int.tryParse(v?.toString() ?? '');

  String _formatRequestDateTime(Map<String, dynamic> t) {
    final rawDate = (t['requested_date'] ?? t['created_at'] ?? '').toString().trim();
    final rawTime = (t['requested_time'] ?? '').toString().trim();
    if (rawDate.isEmpty && rawTime.isEmpty) return '—';

    String datePart = '';
    String timeFromDate = '';
    if (rawDate.isNotEmpty) {
      final dt = DateTime.tryParse(rawDate);
      if (dt != null) {
        datePart = DateFormat('yyyy-MM-dd').format(dt);
        if (dt.hour != 0 || dt.minute != 0) {
          timeFromDate = DateFormat('HH:mm').format(dt);
        }
      } else {
        datePart = rawDate.length >= 10 ? rawDate.substring(0, 10) : rawDate;
      }
    }

    final timePart = rawTime.isNotEmpty ? rawTime : timeFromDate;
    if (datePart.isNotEmpty && timePart.isNotEmpty) return '$datePart · $timePart';
    return datePart.isNotEmpty ? datePart : timePart;
  }

  int? _matchWeredaByPickup(String pickup) {
    final p = pickup.toLowerCase().trim();
    if (p.isEmpty) return null;

    var w = widget.weredas.firstWhere(
        (w) => w['name'].toString().toLowerCase().trim() == p,
        orElse: () => {});
    if (w.isEmpty) {
      w = widget.weredas.firstWhere(
          (w) {
            final wn = w['name'].toString().toLowerCase().trim();
            return wn.isNotEmpty && (p.contains(wn) || wn.contains(p));
          },
          orElse: () => {});
    }
    if (w.isEmpty) {
      final pNums = RegExp(r'\d+').allMatches(p).map((m) => m.group(0)!).toList();
      if (pNums.length == 1) {
        final pNum = int.tryParse(pNums.first);
        if (pNum != null) {
          w = widget.weredas.firstWhere(
              (w) {
                final wn = w['name'].toString();
                final wNums = RegExp(r'\d+').allMatches(wn).map((m) => m.group(0)!).toList();
                return wNums.length == 1 && int.tryParse(wNums.first) == pNum;
              },
              orElse: () => {});
        }
      }
    }
    return w.isNotEmpty ? _toInt(w['id']) : null;
  }

  int? _matchMahberatByName(String rawName) {
    final target = rawName.toLowerCase().trim();
    if (target.isEmpty) return null;

    String norm(String s) => s
        .toLowerCase()
        .replaceAll(RegExp(r'[^a-z0-9]+'), ' ')
        .trim();

    const noise = {
      'and', 'h', 's', 'mahber', 'mahberat', 'maheber', 'mahaber', 'wereda', 'woreda'
    };
    List<String> tokens(String s) => norm(s)
        .split(' ')
        .where((t) => t.isNotEmpty && !noise.contains(t))
        .toList();

    final tNorm = norm(target);
    for (final m in widget.mahberats) {
      final cNorm = norm((m['name'] ?? '').toString());
      if (cNorm.isNotEmpty &&
          (cNorm == tNorm || cNorm.contains(tNorm) || tNorm.contains(cNorm))) {
        return _toInt(m['id']);
      }
    }

    final tTokens = tokens(target);
    if (tTokens.isEmpty) return null;

    int levenshtein(String s, String t) {
      final d = List.generate(s.length + 1, (i) => List<int>.filled(t.length + 1, 0));
      for (var i = 0; i <= s.length; i++) {
        d[i][0] = i;
      }
      for (var j = 0; j <= t.length; j++) {
        d[0][j] = j;
      }
      for (var i = 1; i <= s.length; i++) {
        for (var j = 1; j <= t.length; j++) {
          final cost = s.codeUnitAt(i - 1) == t.codeUnitAt(j - 1) ? 0 : 1;
          final a = d[i - 1][j] + 1;
          final b = d[i][j - 1] + 1;
          final c = d[i - 1][j - 1] + cost;
          d[i][j] = a < b ? (a < c ? a : c) : (b < c ? b : c);
        }
      }
      return d[s.length][t.length];
    }

    double sumBest(List<String> src, List<String> dst) {
      var total = 0.0;
      for (final s in src) {
        var best = 0.0;
        for (final d in dst) {
          final maxLen = s.length > d.length ? s.length : d.length;
          if (maxLen == 0) continue;
          final sim = 1.0 - levenshtein(s, d) / maxLen;
          if (sim > best) best = sim;
        }
        total += best;
      }
      return total / src.length;
    }

    Map<String, dynamic>? bestRow;
    var bestScore = 0.0;
    var secondScore = 0.0;
    for (final m in widget.mahberats) {
      final cTokens = tokens((m['name'] ?? '').toString());
      if (cTokens.isEmpty) continue;
      final score = (sumBest(tTokens, cTokens) + sumBest(cTokens, tTokens)) / 2.0;
      if (score > bestScore) {
        secondScore = bestScore;
        bestScore = score;
        bestRow = m;
      } else if (score > secondScore) {
        secondScore = score;
      }
    }

    if (bestRow != null && bestScore >= 0.68 && (bestScore - secondScore) >= 0.12) {
      return _toInt(bestRow['id']);
    }
    return null;
  }

  void _autoFill() {
    final t = widget.trip;
    if (t['status'] == 'StaffRejected') {
      final prevKg = double.tryParse((t['actual_kilogram'] ?? '').toString()) ?? 0;
      if (prevKg > 0 && _kgCtrl.text.trim().isEmpty) {
        _kgCtrl.text = prevKg.toStringAsFixed(prevKg == prevKg.roundToDouble() ? 0 : 2);
      }
      final prevRcpt = (t['receipt_number'] ?? '').toString().trim();
      if (prevRcpt.isNotEmpty && _rcpNoCtrl.text.trim().isEmpty) {
        _rcpNoCtrl.text = prevRcpt;
      }
    }

    // 1. Mahberat (resolve first so it can also help infer Wereda)
    // Priority: receipt_mahberat_id -> exact mahberat_id -> mahberat_user_id -> mahberat_name -> mahberat_user_name
    final rcpMid = _toInt(t['receipt_mahberat_id']);
    if (rcpMid != null && widget.mahberats.any((m) => _toInt(m['id']) == rcpMid)) {
      _selMahberat = rcpMid;
    } else {
      final mid = _toInt(t['mahberat_id']);
      if (mid != null && widget.mahberats.any((m) => _toInt(m['id']) == mid)) {
        _selMahberat = mid;
      }
      if (_selMahberat == null) {
        final muid = _toInt(t['mahberat_user_id']);
        if (muid != null) {
          final byUid = widget.mahberats.firstWhere(
              (m) => _toInt(m['user_id']) == muid,
              orElse: () => {});
          if (byUid.isNotEmpty) _selMahberat = _toInt(byUid['id']);
        }
      }
      if (_selMahberat == null) {
        final mName = (t['mahberat_name'] ?? '').toString().trim();
        if (mName.isNotEmpty) {
          _selMahberat = _matchMahberatByName(mName);
        }
      }
      if (_selMahberat == null) {
        final reqName = (t['mahberat_user_name'] ?? '').toString().trim();
        if (reqName.isNotEmpty) {
          _selMahberat = _matchMahberatByName(reqName);
        }
      }
    }

    // 2. Wereda (prefer pickup_location when receipt hasn't been filed yet, then trip/mahberat)
    final pickup = (t['pickup_location'] ?? '').toString().toLowerCase().trim();
    if (rcpMid == null && pickup.isNotEmpty) {
      _selWereda = _matchWeredaByPickup(pickup);
    }
    if (_selWereda == null) {
      final wid = _toInt(t['wereda_id'] ?? t['receipt_wereda_id']);
      if (wid != null && widget.weredas.any((w) => _toInt(w['id']) == wid)) {
        _selWereda = wid;
      } else {
        final wName = (t['wereda_name'] ?? '').toString().toLowerCase().trim();
        if (wName.isNotEmpty) {
          final m = widget.weredas.firstWhere(
              (w) => w['name'].toString().toLowerCase().trim() == wName,
              orElse: () => {});
          if (m.isNotEmpty) _selWereda = _toInt(m['id']);
        }
      }
    }
    if (_selWereda == null && _selMahberat != null) {
      final matchedMahberat = widget.mahberats.firstWhere(
          (m) => _toInt(m['id']) == _selMahberat,
          orElse: () => {});
      if (matchedMahberat.isNotEmpty) {
        final mWid = _toInt(matchedMahberat['wereda_id']);
        if (mWid != null && widget.weredas.any((w) => _toInt(w['id']) == mWid)) {
          _selWereda = mWid;
        } else {
          final mWName = (matchedMahberat['wereda_name'] ?? '')
              .toString()
              .toLowerCase()
              .trim();
          if (mWName.isNotEmpty) {
            final w = widget.weredas.firstWhere(
                (w) => w['name'].toString().toLowerCase().trim() == mWName,
                orElse: () => {});
            if (w.isNotEmpty) _selWereda = _toInt(w['id']);
          }
        }
      }
    }
    if (_selWereda == null && pickup.isNotEmpty) {
      _selWereda = _matchWeredaByPickup(pickup);
    }

    // 3. Pickup Location & Driver info
    _pickupCtrl.text = (t['pickup_location'] ?? '').toString().trim();
    final dName = (t['driver_name'] ?? widget.user.name ?? '').toString().trim();
    final dPlate = (t['vehicle_plate'] ?? widget.user.vehicleName ?? '').toString().trim();
    _driverCtrl.text = dPlate.isNotEmpty ? '$dName ($dPlate)' : dName;

    // 4. KG from cargo text
    final cargo = (t['passenger_item_details'] ?? '').toString();
    final match = RegExp(r'(\d+(?:\.\d+)?)\s*(?:kg|kilo)',
        caseSensitive: false).firstMatch(cargo);
    if (match != null) _kgCtrl.text = match.group(1) ?? '';
  }

  @override
  void dispose() {
    _kgCtrl.dispose(); _pickupCtrl.dispose(); _driverCtrl.dispose();
    _notesCtrl.dispose(); _rcpNoCtrl.dispose();
    _kgFocus.dispose(); _pickupFocus.dispose();
    _rcpNoFocus.dispose(); _notesFocus.dispose();
    super.dispose();
  }

  Future<void> _takePhoto() async {
    final p = await ImagePicker().pickImage(source: ImageSource.camera, imageQuality: 85);
    if (p != null && mounted) { setState(() => _photos.add(p)); _autoExtract(p); }
  }

  Future<void> _pickGallery() async {
    final picked = await ImagePicker().pickMultiImage(imageQuality: 85);
    if (picked.isNotEmpty && mounted) {
      setState(() => _photos.addAll(picked));
      _autoExtract(picked.first);
    }
  }

  Future<void> _autoExtract(XFile image) async {
    if (!mounted) return;
    setState(() => _extracting = true);
    try {
      final r = await widget.api.extractReceiptData(image);
      if (!mounted) return;
      bool changed = false;
      final kg = r['kg'] as double?;
      if (kg != null) {
        _kgCtrl.text = kg == kg.roundToDouble() ? kg.toStringAsFixed(0) : kg.toStringAsFixed(2);
        changed = true;
      }
      final rcpNo = r['receiptNumber']?.toString().trim() ?? '';
      if (rcpNo.isNotEmpty) {
        _rcpNoCtrl.text = rcpNo; changed = true;
      }
      if (_selWereda == null) {
        final wid = _toInt(r['weredaId']);
        if (wid != null && widget.weredas.any((w) => _toInt(w['id']) == wid)) {
          _selWereda = wid; changed = true;
        }
      }
      if (_selMahberat == null) {
        final mid = _toInt(r['mahberatId']);
        if (mid != null && widget.mahberats.any((m) => _toInt(m['id']) == mid)) {
          _selMahberat = mid; changed = true;
        } else {
          final mName = (r['mahberatName'] ?? '').toString().trim();
          if (mName.isNotEmpty) {
            final matched = _matchMahberatByName(mName);
            if (matched != null) { _selMahberat = matched; changed = true; }
          }
        }
      }
      if (_selWereda == null && _selMahberat != null) {
        final mb = widget.mahberats.firstWhere(
            (m) => _toInt(m['id']) == _selMahberat,
            orElse: () => {});
        if (mb.isNotEmpty) {
          final mWid = _toInt(mb['wereda_id']);
          if (mWid != null && widget.weredas.any((w) => _toInt(w['id']) == mWid)) {
            _selWereda = mWid; changed = true;
          } else {
            final mWName = (mb['wereda_name'] ?? '').toString().toLowerCase().trim();
            if (mWName.isNotEmpty) {
              final w = widget.weredas.firstWhere(
                  (w) => w['name'].toString().toLowerCase().trim() == mWName,
                  orElse: () => {});
              if (w.isNotEmpty) { _selWereda = _toInt(w['id']); changed = true; }
            }
          }
        }
      }
      if (changed && mounted) setState(() {});
      if (mounted) {
        if (kg != null || rcpNo.isNotEmpty) {
          final parts = <String>[];
          if (kg != null) parts.add('KG: ${kg == kg.roundToDouble() ? kg.toStringAsFixed(0) : kg.toStringAsFixed(2)}');
          if (rcpNo.isNotEmpty) parts.add('Receipt/Site #: $rcpNo');
          ScaffoldMessenger.of(context).showSnackBar(
            SnackBar(
              content: Text('Scanned: ${parts.join(' · ')} (you can edit)'),
              backgroundColor: AppColors.primary,
            ),
          );
        } else {
          ScaffoldMessenger.of(context).showSnackBar(
            const SnackBar(
              content: Text('Photo attached, but could not auto-read KG / Receipt #. Please enter manually.'),
              backgroundColor: Colors.orange,
            ),
          );
        }
      }
    } catch (_) {}
    finally { if (mounted) setState(() => _extracting = false); }
  }

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;
    if (_photos.isEmpty) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Receipt photo is mandatory. Please capture or select an image.'),
          backgroundColor: Colors.red,
        ),
      );
      return;
    }
    setState(() => _loading = true);
    final urls = <String>[];
    for (final p in _photos) {
      final u = await widget.api.uploadImage(p);
      if (u != null && u.isNotEmpty) urls.add(u);
    }
    if (_photos.isNotEmpty && urls.length < _photos.length) {
      if (mounted) {
        setState(() => _loading = false);
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text('Photo upload failed (${ApiService.lastUploadError ?? "network error"}). Please retry.'),
            backgroundColor: Colors.red,
          ),
        );
      }
      return;
    }
    bool ok = false; String? errorDetail;
    try {
      final r = await widget.api.submitTransportReceipt(
        widget.trip['id'],
        driverId: widget.user.id, driverName: widget.user.name,
        receiptPhotoUrl: urls.isNotEmpty ? urls.join(',') : null,
        notes: _notesCtrl.text.trim(),
        actualKilogram: double.tryParse(_kgCtrl.text),
        weredaId: _selWereda, mahberatId: _selMahberat,
        pickupLocation: _pickupCtrl.text.trim(),
        receiptNumber: _rcpNoCtrl.text.trim(),
      );
      ok = r['success'] == true;
      if (!ok) errorDetail = 'Error ${r['statusCode']}: ${r['message'] ?? ''}';
    } catch (e) { errorDetail = 'Network error: $e'; }
    if (mounted) {
      Navigator.pop(context);
      widget.onDone(ok, errorDetail: errorDetail);
    }
  }

  InputDecoration _dec(String label, IconData icon) => InputDecoration(
    labelText: label,
    labelStyle: TextStyle(color: AppColors.primary.withValues(alpha: 0.8), fontSize: 13),
    prefixIcon: Icon(icon, color: AppColors.primary, size: 20),
    filled: true,
    fillColor: AppColors.primary.withValues(alpha: 0.04),
    border: OutlineInputBorder(borderRadius: BorderRadius.circular(14),
        borderSide: BorderSide.none),
    enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(14),
        borderSide: BorderSide(color: AppColors.primary.withValues(alpha: 0.2))),
    focusedBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(14),
        borderSide: const BorderSide(color: AppColors.primary, width: 2)),
    errorBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(14),
        borderSide: const BorderSide(color: Colors.red, width: 1.5)),
    contentPadding: const EdgeInsets.symmetric(vertical: 14, horizontal: 14),
  );

  @override
  Widget build(BuildContext context) {
    final isDark      = Theme.of(context).brightness == Brightness.dark;
    final trip        = widget.trip;
    final autoFilled  = _selWereda != null || _selMahberat != null || _pickupCtrl.text.trim().isNotEmpty;
    final bottomInset = MediaQuery.viewInsetsOf(context).bottom;

    return Padding(
      padding: EdgeInsets.only(bottom: bottomInset),
      child: DraggableScrollableSheet(
        initialChildSize: bottomInset > 0 ? 0.98 : 0.93,
        minChildSize: 0.45,
        maxChildSize: 0.98,
        builder: (_, ctrl) => Container(
        decoration: BoxDecoration(
          color: isDark ? AppColors.darkSurface : const Color(0xFFF5F3FF),
          borderRadius: const BorderRadius.vertical(top: Radius.circular(24))),
        child: Column(children: [
          // Handle
          Container(margin: EdgeInsets.symmetric(vertical: bottomInset > 0 ? 6 : 10),
              width: 44, height: 4,
              decoration: BoxDecoration(
                  color: Colors.grey.shade300, borderRadius: BorderRadius.circular(4))),

          // Header (compact while keyboard is open so form fields stay visible)
          Container(
            padding: EdgeInsets.fromLTRB(20, 0, 20, bottomInset > 0 ? 10 : 16),
            decoration: const BoxDecoration(
              gradient: AppColors.premiumGradient,
              borderRadius: BorderRadius.vertical(bottom: Radius.circular(20))),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Row(children: [
                const Icon(Icons.receipt_long_rounded, color: Colors.white, size: 22),
                const SizedBox(width: 10),
                Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  const Text('Submit Trip Receipt', style: TextStyle(
                      color: Colors.white, fontSize: 17, fontWeight: FontWeight.w800)),
                  Text(trip['request_number'] ?? '', style: TextStyle(
                      color: Colors.white.withValues(alpha: 0.75), fontSize: 12)),
                ])),
              ]),
              if (bottomInset == 0) ...[
                const SizedBox(height: 10),
                Wrap(spacing: 8, runSpacing: 6, children: [
                  _chip(Icons.person_outline_rounded, widget.user.name),
                  _chip(Icons.local_shipping_outlined,
                      widget.user.vehicleName ?? 'No Vehicle'),
                  _chip(Icons.location_on_outlined, trip['pickup_location'] ?? ''),
                  _chip(Icons.flag_outlined, trip['destination'] ?? ''),
                ]),
              ],
            ])),

          // Form
          Expanded(child: SingleChildScrollView(
            controller: ctrl,
            keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
            padding: const EdgeInsets.fromLTRB(16, 16, 16, 32),
            child: Form(
              key: _formKey,
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [

                // Trip info card
                Container(
                  padding: const EdgeInsets.all(14),
                  decoration: BoxDecoration(
                    color: AppColors.primary.withValues(alpha: 0.06),
                    borderRadius: BorderRadius.circular(14),
                    border: Border.all(color: AppColors.primary.withValues(alpha: 0.2))),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    const Row(children: [
                      Icon(Icons.local_shipping_outlined, size: 14, color: AppColors.primary),
                      SizedBox(width: 6),
                      Text('TRIP INFORMATION', style: TextStyle(
                          fontSize: 11, fontWeight: FontWeight.w700,
                          color: AppColors.primary, letterSpacing: 0.8)),
                    ]),
                    const SizedBox(height: 10),
                    _tripRow(Icons.location_on_outlined, 'Pickup', trip['pickup_location'] ?? '—'),
                    _tripRow(Icons.flag_outlined, 'Destination', trip['destination'] ?? '—'),
                    _tripRow(Icons.inventory_2_outlined, 'Cargo', trip['passenger_item_details'] ?? '—'),
                    _tripRow(Icons.person_outline_rounded, 'Driver',
                        _driverCtrl.text.isNotEmpty ? _driverCtrl.text : widget.user.name),
                    if ((trip['mahberat_user_name'] ?? '').toString().trim().isNotEmpty)
                      _tripRow(Icons.badge_outlined, 'Requester', trip['mahberat_user_name'].toString().trim()),
                    if ((trip['mahberat_name'] ?? '').toString().trim().isNotEmpty)
                      _tripRow(Icons.groups_outlined, 'Mahberat', trip['mahberat_name'].toString().trim())
                    else if (_selMahberat != null)
                      _tripRow(
                        Icons.groups_outlined,
                        'Mahberat',
                        (widget.mahberats.firstWhere(
                          (m) => _toInt(m['id']) == _selMahberat,
                          orElse: () => {},
                        )['name'] ?? '—').toString(),
                      ),
                    _tripRow(
                      Icons.schedule_rounded,
                      'Request Time',
                      _formatRequestDateTime(trip),
                    ),
                  ])),
                const SizedBox(height: 20),

                // Photos (mandatory — before KG so OCR scan auto-fills KG & Receipt #)
                _FieldLabel('Receipt Photos * (mandatory)'),
                if (_photos.isNotEmpty) ...[
                  _PhotoGrid(images: _photos, extracting: _extracting,
                      isDark: isDark, onRemove: (i) => setState(() => _photos.removeAt(i))),
                  const SizedBox(height: 10),
                  Row(
                    children: [
                      Text('${_photos.length} photo(s) attached',
                          style: const TextStyle(color: AppColors.primary,
                              fontSize: 12, fontWeight: FontWeight.w600)),
                      const Spacer(),
                      TextButton.icon(
                        onPressed: _extracting ? null : () => _autoExtract(_photos.first),
                        icon: const Icon(Icons.document_scanner_outlined, size: 15),
                        label: const Text('Re-scan', style: TextStyle(fontSize: 12)),
                      ),
                    ],
                  ),
                  const SizedBox(height: 8),
                ] else ...[
                  Container(
                    margin: const EdgeInsets.only(bottom: 10),
                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                    decoration: BoxDecoration(
                      color: Colors.red.withValues(alpha: 0.06),
                      borderRadius: BorderRadius.circular(12),
                      border: Border.all(color: Colors.red.withValues(alpha: 0.35)),
                    ),
                    child: const Row(children: [
                      Icon(Icons.camera_alt_outlined, size: 16, color: Colors.red),
                      SizedBox(width: 8),
                      Expanded(child: Text('Please capture or attach a receipt photo (scan fills KG & Site/Receipt #).',
                          style: TextStyle(fontSize: 11.5, color: Colors.red, fontWeight: FontWeight.w600))),
                    ]),
                  ),
                ],
                if (_extracting) ...[_OcrBanner(accent: AppColors.primary), const SizedBox(height: 10)],
                Row(children: [
                  Expanded(child: _PhotoButton(
                      icon: Icons.camera_alt_rounded, label: 'Camera',
                      accent: AppColors.primary, isDark: isDark,
                      onTap: _extracting ? null : _takePhoto)),
                  const SizedBox(width: 12),
                  Expanded(child: _PhotoButton(
                      icon: Icons.photo_library_rounded, label: 'Gallery',
                      accent: AppColors.primary, isDark: isDark,
                      onTap: _extracting ? null : _pickGallery)),
                ]),
                const SizedBox(height: 18),

                // KG field
                _FieldLabel('Actual Weight Collected *'),
                TextFormField(
                  key: _kgKey,
                  controller: _kgCtrl,
                  focusNode: _kgFocus,
                  scrollPadding: const EdgeInsets.only(bottom: 140),
                  keyboardType: const TextInputType.numberWithOptions(decimal: true),
                  style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16,
                      color: isDark ? Colors.white : AppColors.textPrimary),
                  decoration: _dec('Kilograms (KG)', Icons.scale_rounded),
                  validator: (v) {
                    if (v == null || v.trim().isEmpty) return 'Enter actual KG';
                    if (double.tryParse(v) == null) return 'Enter a valid number';
                    if ((double.tryParse(v) ?? 0) <= 0) return 'Must be > 0';
                    return null;
                  }),

                const SizedBox(height: 18),

                // Location
                _FieldLabel('Collection Location *'),
                if (autoFilled) ...[
                  Container(
                    margin: const EdgeInsets.only(bottom: 10),
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
                    decoration: BoxDecoration(
                      color: Colors.green.shade50,
                      borderRadius: BorderRadius.circular(10),
                      border: Border.all(color: Colors.green.shade200)),
                    child: Row(children: [
                      Icon(Icons.auto_fix_high_rounded, size: 14, color: Colors.green.shade700),
                      const SizedBox(width: 6),
                      Text('Auto-filled from transport request',
                          style: TextStyle(fontSize: 11,
                              color: Colors.green.shade700, fontWeight: FontWeight.w600)),
                    ])),
                ],
                _StyledDropdown<int>(
                  label: 'Wereda', icon: Icons.map_outlined,
                  value: _selWereda, accent: AppColors.primary, isDark: isDark,
                  items: widget.weredas.map((w) => DropdownMenuItem<int>(
                      value: w['id'] as int, child: Text(w['name'].toString()))).toList(),
                  onChanged: (v) => setState(() => _selWereda = v),
                  validator: (v) => v == null ? 'Required' : null),
                const SizedBox(height: 12),
                _StyledDropdown<int>(
                  label: 'Mahberat', icon: Icons.groups_outlined,
                  value: _selMahberat, accent: AppColors.primary, isDark: isDark,
                  items: widget.mahberats.map((m) => DropdownMenuItem<int>(
                      value: m['id'] as int, child: Text(m['name'].toString()))).toList(),
                  onChanged: (v) => setState(() => _selMahberat = v),
                  validator: (v) => v == null ? 'Required' : null),
                const SizedBox(height: 12),
                TextFormField(
                  key: _pickupKey,
                  controller: _pickupCtrl,
                  focusNode: _pickupFocus,
                  scrollPadding: const EdgeInsets.only(bottom: 140),
                  style: TextStyle(fontWeight: FontWeight.w600, fontSize: 14,
                      color: isDark ? Colors.white : AppColors.textPrimary),
                  decoration: _dec('Pickup Location', Icons.location_on_outlined),
                ),
                const SizedBox(height: 12),
                TextFormField(
                  controller: _driverCtrl,
                  readOnly: true,
                  style: TextStyle(fontWeight: FontWeight.w600, fontSize: 14,
                      color: isDark ? Colors.white70 : AppColors.textSecondary),
                  decoration: _dec('Driver / Vehicle', Icons.badge_outlined),
                ),
                const SizedBox(height: 16),

                // Receipt / Site No + Notes
                _FieldLabel('Receipt / Site Number *'),
                TextFormField(
                  key: _rcpNoKey,
                  controller: _rcpNoCtrl,
                  focusNode: _rcpNoFocus,
                  textInputAction: TextInputAction.next,
                  textCapitalization: TextCapitalization.characters,
                  scrollPadding: const EdgeInsets.only(bottom: 140),
                  decoration: _dec('e.g. RCP-2026-001 or Site #', Icons.receipt_outlined),
                  validator: (v) {
                    if (v == null || v.trim().isEmpty) return 'Enter receipt / site number';
                    return null;
                  },
                ),
                const SizedBox(height: 14),
                _FieldLabel('Notes (optional)'),
                TextFormField(
                  key: _notesKey,
                  controller: _notesCtrl,
                  focusNode: _notesFocus,
                  maxLines: 3,
                  scrollPadding: const EdgeInsets.only(bottom: 140),
                  decoration: _dec('Additional notes', Icons.notes_rounded)),
                const SizedBox(height: 28),

                // Submit
                _SubmitButton(
                    loading: _loading,
                    accent: AppColors.primary,
                    label: 'SUBMIT RECEIPT',
                    onPressed: _submit),
              ]),
            ),
          )),
        ]),
      ),
      ),
    );
  }

  Widget _chip(IconData icon, String label) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
    decoration: BoxDecoration(
        color: Colors.white.withValues(alpha: 0.2),
        borderRadius: BorderRadius.circular(20)),
    child: Row(mainAxisSize: MainAxisSize.min, children: [
      Icon(icon, size: 12, color: Colors.white), const SizedBox(width: 5),
      Flexible(child: Text(label,
          style: const TextStyle(color: Colors.white, fontSize: 11, fontWeight: FontWeight.w600),
          overflow: TextOverflow.ellipsis, maxLines: 1)),
    ]));

  Widget _tripRow(IconData icon, String label, String value) => Padding(
    padding: const EdgeInsets.only(bottom: 6),
    child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Icon(icon, size: 13, color: AppColors.primary),
      const SizedBox(width: 6),
      Expanded(child: RichText(text: TextSpan(
        text: '$label: ', style: const TextStyle(fontSize: 12,
            fontWeight: FontWeight.w600, color: AppColors.textSecondary,
            fontFamily: 'Inter'),
        children: [TextSpan(text: value, style: const TextStyle(
            fontWeight: FontWeight.w500, color: AppColors.textPrimary))],
      ))),
    ]));
}

// ─────────────────────────────────────────────────────────────────────────────
// Trip detail (read-only) sheet
// ─────────────────────────────────────────────────────────────────────────────
class _TripDetailSheet extends StatelessWidget {
  final Map<String, dynamic> trip;
  final bool isDark;
  const _TripDetailSheet({required this.trip, required this.isDark});

  Widget _row(String label, String? value, {IconData? icon}) => Padding(
    padding: const EdgeInsets.only(bottom: 12),
    child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
      if (icon != null) ...[
        Icon(icon, size: 16, color: AppColors.primary), const SizedBox(width: 8)],
      Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(label, style: const TextStyle(fontSize: 11,
            color: AppColors.textSecondary, fontWeight: FontWeight.w500)),
        const SizedBox(height: 2),
        Text(value?.isNotEmpty == true ? value! : '—',
            style: TextStyle(fontSize: 14,
                fontWeight: FontWeight.w600,
                color: isDark ? Colors.white : AppColors.textPrimary)),
      ])),
    ]));

  void _openZoomablePhoto(BuildContext context, String url) {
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
                child: SafeNetworkImage(
                  imageUrl: url,
                  fit: BoxFit.contain,
                  errorWidget: const Center(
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

  @override
  Widget build(BuildContext context) {
    final status = trip['status']?.toString() ?? '';
    final style  = AppColors.statusStyle(status);

    final allPhotoUrls = <String>[];
    for (final key in [
      'receipt_photo_url',
      'digital_receipt_url',
      'payment_proof_url',
      'image_url',
      'receipt_photo',
      'image'
    ]) {
      final val = trip[key]?.toString();
      if (val != null && val.trim().isNotEmpty) {
        for (final u in ApiService.parseImageUrls(val)) {
          if (!allPhotoUrls.contains(u)) allPhotoUrls.add(u);
        }
      }
    }

    return DraggableScrollableSheet(
      initialChildSize: 0.85, minChildSize: 0.4, maxChildSize: 0.95,
      builder: (_, ctrl) => Container(
        decoration: BoxDecoration(
          color: isDark ? AppColors.darkSurface : const Color(0xFFF5F3FF),
          borderRadius: const BorderRadius.vertical(top: Radius.circular(24))),
        child: Column(children: [
          Container(margin: const EdgeInsets.symmetric(vertical: 10),
              width: 44, height: 4,
              decoration: BoxDecoration(color: Colors.grey.shade300,
                  borderRadius: BorderRadius.circular(4))),
          Container(
            padding: const EdgeInsets.fromLTRB(20, 8, 20, 16),
            decoration: const BoxDecoration(gradient: AppColors.cardGradient,
                borderRadius: BorderRadius.vertical(bottom: Radius.circular(20))),
            child: Row(children: [
              const Icon(Icons.receipt_long_rounded, color: Colors.white, size: 22),
              const SizedBox(width: 10),
              Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                const Text('Trip & Receipt Details', style: TextStyle(
                    color: Colors.white, fontSize: 17, fontWeight: FontWeight.w800)),
                Text(trip['request_number'] ?? '', style: TextStyle(
                    color: Colors.white.withValues(alpha: 0.75), fontSize: 12)),
              ])),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                decoration: BoxDecoration(color: style.bg.withValues(alpha: 0.9),
                    borderRadius: BorderRadius.circular(20)),
                child: Row(mainAxisSize: MainAxisSize.min, children: [
                  Icon(style.icon, color: style.fg, size: 12),
                  const SizedBox(width: 5),
                  Text(status.replaceAllMapped(RegExp(r'([A-Z])'),
                          (m) => ' ${m[0]}').trim(),
                      style: TextStyle(color: style.fg, fontSize: 10,
                          fontWeight: FontWeight.w700)),
                ])),
            ])),
          Expanded(child: SingleChildScrollView(
            controller: ctrl,
            padding: const EdgeInsets.all(20),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              _section('TRIP INFORMATION'),
              _card(isDark, [
                _row('Pickup Location', trip['pickup_location'], icon: Icons.location_on_rounded),
                _row('Destination', trip['destination'], icon: Icons.flag_rounded),
                _row('Cargo', trip['passenger_item_details'], icon: Icons.inventory_2_rounded),
                _row('Scheduled',
                    '${(trip['requested_date'] ?? '').toString().split('T').first}'
                    ' @ ${trip['requested_time'] ?? ''}',
                    icon: Icons.calendar_today_rounded),
                if ((trip['driver_name'] ?? '').toString().isNotEmpty)
                  _row('Driver', trip['driver_name'], icon: Icons.person_rounded),
                if ((trip['vehicle_plate'] ?? '').toString().isNotEmpty)
                  _row('Vehicle', trip['vehicle_plate'], icon: Icons.local_shipping_rounded),
              ]),
              const SizedBox(height: 20),
              _section('RECEIPT DETAILS'),
              _card(isDark, [
                if ((trip['receipt_number'] ?? '').toString().isNotEmpty)
                  _row('Receipt Number', trip['receipt_number'], icon: Icons.confirmation_number_rounded),
                _row('Actual Weight',
                    trip['actual_kilogram'] != null ? '${trip['actual_kilogram']} KG' : null,
                    icon: Icons.scale_rounded),
                _row('Transaction #', trip['transaction_number'], icon: Icons.tag_rounded),
                _row('Receipt Notes', trip['receipt_notes'], icon: Icons.notes_rounded),
              ]),

              // Submitted receipt image display
              if (allPhotoUrls.isNotEmpty) ...[
                const SizedBox(height: 20),
                _section(allPhotoUrls.length == 1
                    ? 'SUBMITTED RECEIPT IMAGE'
                    : 'SUBMITTED RECEIPT IMAGES (${allPhotoUrls.length})'),
                _card(isDark, [
                  Row(
                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                    children: [
                      Row(
                        children: [
                          const Icon(Icons.photo_library_rounded, size: 16, color: AppColors.primary),
                          const SizedBox(width: 8),
                          Text(
                            allPhotoUrls.length == 1 ? 'Receipt Photo' : 'Receipt Photos (${allPhotoUrls.length})',
                            style: TextStyle(
                              fontSize: 13,
                              fontWeight: FontWeight.w700,
                              color: isDark ? Colors.white : AppColors.textPrimary,
                            ),
                          ),
                        ],
                      ),
                      Container(
                        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                        decoration: BoxDecoration(
                          color: AppColors.primary.withValues(alpha: 0.1),
                          borderRadius: BorderRadius.circular(12),
                        ),
                        child: const Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            Icon(Icons.zoom_in_rounded, size: 13, color: AppColors.primary),
                            SizedBox(width: 4),
                            Text('Tap to zoom',
                                style: TextStyle(
                                    fontSize: 11,
                                    color: AppColors.primary,
                                    fontWeight: FontWeight.w700)),
                          ],
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 12),
                  if (allPhotoUrls.length == 1)
                    GestureDetector(
                      onTap: () => _openZoomablePhoto(context, allPhotoUrls.first),
                      child: ClipRRect(
                        borderRadius: BorderRadius.circular(12),
                        child: Stack(
                          alignment: Alignment.bottomRight,
                          children: [
                            Container(
                              width: double.infinity,
                              constraints: const BoxConstraints(minHeight: 180, maxHeight: 320),
                              decoration: BoxDecoration(
                                color: isDark ? Colors.white10 : Colors.grey.shade100,
                                borderRadius: BorderRadius.circular(12),
                              ),
                              child: SafeNetworkImage(
                                imageUrl: allPhotoUrls.first,
                                fit: BoxFit.contain,
                                errorWidget: Container(
                                  height: 160,
                                  alignment: Alignment.center,
                                  child: Column(
                                    mainAxisAlignment: MainAxisAlignment.center,
                                    children: [
                                      Icon(Icons.broken_image_rounded,
                                          size: 40, color: Colors.grey.shade400),
                                      const SizedBox(height: 8),
                                      Text('Receipt image could not be loaded',
                                          style: TextStyle(
                                              fontSize: 12,
                                              color: Colors.grey.shade500)),
                                    ],
                                  ),
                                ),
                              ),
                            ),
                            Container(
                              margin: const EdgeInsets.all(10),
                              padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                              decoration: BoxDecoration(
                                color: Colors.black.withValues(alpha: 0.75),
                                borderRadius: BorderRadius.circular(20),
                              ),
                              child: const Row(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  Icon(Icons.fullscreen_rounded, color: Colors.white, size: 16),
                                  SizedBox(width: 4),
                                  Text('Full Screen',
                                      style: TextStyle(
                                          color: Colors.white,
                                          fontSize: 11,
                                          fontWeight: FontWeight.w700)),
                                ],
                              ),
                            ),
                          ],
                        ),
                      ),
                    )
                  else
                    SizedBox(
                      height: 180,
                      child: ListView.separated(
                        scrollDirection: Axis.horizontal,
                        itemCount: allPhotoUrls.length,
                        separatorBuilder: (_, _) => const SizedBox(width: 12),
                        itemBuilder: (ctx, idx) => GestureDetector(
                          onTap: () => _openZoomablePhoto(context, allPhotoUrls[idx]),
                          child: ClipRRect(
                            borderRadius: BorderRadius.circular(12),
                            child: Container(
                              width: 170,
                              color: isDark ? Colors.white10 : Colors.grey.shade100,
                              child: Stack(
                                fit: StackFit.expand,
                                children: [
                                  SafeNetworkImage(
                                    imageUrl: allPhotoUrls[idx],
                                    fit: BoxFit.cover,
                                    errorWidget: Container(
                                      color: isDark ? Colors.white10 : Colors.grey.shade100,
                                      child: const Center(
                                        child: Icon(Icons.broken_image_rounded,
                                            color: Colors.grey),
                                      ),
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
                                      child: const Icon(Icons.fullscreen_rounded,
                                          color: Colors.white, size: 16),
                                    ),
                                  ),
                                ],
                              ),
                            ),
                          ),
                        ),
                      ),
                    ),
                ]),
              ] else if (trip['actual_kilogram'] != null || trip['receipt_submitted_at'] != null) ...[
                const SizedBox(height: 20),
                _section('SUBMITTED RECEIPT IMAGE'),
                _card(isDark, [
                  Row(
                    children: [
                      Icon(Icons.image_not_supported_outlined,
                          size: 18, color: Colors.grey.shade400),
                      const SizedBox(width: 8),
                      Text(
                        'No photo uploaded for this receipt',
                        style: TextStyle(
                          fontSize: 12,
                          color: isDark ? Colors.white60 : Colors.grey.shade600,
                        ),
                      ),
                    ],
                  ),
                ]),
              ],

              const SizedBox(height: 20),
              _section('STATUS'),
              Container(
                padding: const EdgeInsets.all(16),
                decoration: BoxDecoration(color: style.bg,
                    borderRadius: BorderRadius.circular(14),
                    border: Border.all(color: style.fg.withValues(alpha: 0.3))),
                child: Row(children: [
                  Icon(style.icon, color: style.fg, size: 26),
                  const SizedBox(width: 12),
                  Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(status.replaceAllMapped(RegExp(r'([A-Z])'), (m) => ' ${m[0]}').trim(),
                        style: TextStyle(color: style.fg, fontWeight: FontWeight.w800, fontSize: 15)),
                    Text({
                      'ReceiptSubmitted': 'Mahberat is reviewing your receipt.',
                      'ReceiptVerified':  'Staff is approving payment.',
                      'StaffApproved':    'Finance is processing payment.',
                      'Paid':             '✅ Payment complete.',
                    }[status] ?? '',
                        style: TextStyle(color: style.fg.withValues(alpha: 0.8), fontSize: 12)),
                  ])),
                ])),
              const SizedBox(height: 32),
            ]),
          )),
        ]),
      ),
    );
  }

  Widget _section(String t) => Padding(
    padding: const EdgeInsets.only(bottom: 10),
    child: Text(t, style: const TextStyle(fontSize: 11,
        fontWeight: FontWeight.w700, color: AppColors.textSecondary,
        letterSpacing: 1.2)));

  Widget _card(bool isDark, List<Widget> children) => Container(
    padding: const EdgeInsets.all(16),
    decoration: BoxDecoration(
        color: isDark ? AppColors.darkCard : Colors.white,
        borderRadius: BorderRadius.circular(14),
        boxShadow: [BoxShadow(color: AppColors.shadow, blurRadius: 6)]),
    child: Column(children: children));
}

// ─────────────────────────────────────────────────────────────────────────────
// Field label
// ─────────────────────────────────────────────────────────────────────────────
class _FieldLabel extends StatelessWidget {
  final String text;
  const _FieldLabel(this.text);
  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(bottom: 8, top: 2),
    child: Text(text, style: const TextStyle(
        fontSize: 13, fontWeight: FontWeight.w700,
        color: AppColors.textSecondary)));
}
