import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:provider/provider.dart';
import 'package:flutter_animate/flutter_animate.dart';
import 'package:intl/intl.dart';
import 'package:url_launcher/url_launcher.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../services/pdf_service.dart';
import '../models/submission_model.dart';
import '../theme/app_colors.dart';
import '../widgets/language_button.dart';
import '../widgets/safe_network_image.dart';

// ─────────────────────────────────────────────────────────────────────────────
// HistoryScreen  —  full submission history with search, filters, sort & detail
// ─────────────────────────────────────────────────────────────────────────────
class HistoryScreen extends StatefulWidget {
  const HistoryScreen({super.key});
  @override
  State<HistoryScreen> createState() => _HistoryScreenState();
}

class _HistoryScreenState extends State<HistoryScreen> {
  final ApiService _api = ApiService();
  List<SubmissionModel> _all = [];
  List<SubmissionModel> _filtered = [];
  bool _isLoading = true;

  // ── Filter & Sort state ─────────────────────────────────────────
  final _searchCtrl = TextEditingController();
  String _sortBy        = 'date_desc';
  String _statusFilter  = 'All';
  String _typeFilter    = 'All';
  String _presetPeriod  = 'All';
  DateTimeRange? _dateRange;

  static const _statusOptions = ['All', 'Registered', 'Approved', 'Paid', 'Pending', 'Rejected'];
  static const _typeOptions   = ['All', 'Mahberat', 'Outsource', 'Private'];
  static const _periodOptions = ['All', 'Today', 'This Week', 'Last Week', 'This Month', 'Last Month'];

  static const _sortOptions = [
    (value: 'date_desc',  label: 'Newest First',         icon: Icons.arrow_downward_rounded),
    (value: 'date_asc',   label: 'Oldest First',          icon: Icons.arrow_upward_rounded),
    (value: 'kg_desc',    label: 'Heaviest (KG ↓)',       icon: Icons.scale),
    (value: 'kg_asc',     label: 'Lightest (KG ↑)',       icon: Icons.scale_outlined),
    (value: 'trip_desc',  label: 'Most Trips First',      icon: Icons.local_shipping_rounded),
  ];

  @override
  void initState() {
    super.initState();
    _searchCtrl.addListener(_applyFilters);
    _load();
  }

  @override
  void dispose() {
    _searchCtrl.dispose();
    super.dispose();
  }

  DateTime? _parseDate(String raw) {
    if (raw.isEmpty) return null;
    final d = DateTime.tryParse(raw);
    if (d != null) return d.toLocal();
    final parts = raw.split(RegExp(r'[-/ ]'));
    if (parts.length >= 3) {
      if (parts[0].length == 4) {
        final y = int.tryParse(parts[0]);
        final m = int.tryParse(parts[1]);
        final day = int.tryParse(parts[2]);
        if (y != null && m != null && day != null) return DateTime(y, m, day);
      } else if (parts[2].length == 4) {
        final day = int.tryParse(parts[0]);
        final m = int.tryParse(parts[1]);
        final y = int.tryParse(parts[2]);
        if (y != null && m != null && day != null) return DateTime(y, m, day);
      }
    }
    return null;
  }

  Future<void> _load() async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    setState(() => _isLoading = true);
    final data = await _api.getHistory(user.id, isDriver: user.isDriver);
    if (!mounted) return;
    setState(() { _all = data; _isLoading = false; });
    _applyFilters();
  }

  void _applyFilters() {
    final q = _searchCtrl.text.toLowerCase().trim();
    List<SubmissionModel> r = List.from(_all);

    if (q.isNotEmpty) {
      r = r.where((s) =>
        (s.weredaName  ?? '').toLowerCase().contains(q) ||
        (s.mahberatName ?? '').toLowerCase().contains(q) ||
        (s.driverName  ?? '').toLowerCase().contains(q) ||
        (s.receiptNumber ?? '').toLowerCase().contains(q) ||
        s.kilogram.toString().contains(q) ||
        s.total.toString().contains(q)).toList();
    }

    if (_statusFilter != 'All') {
      r = r.where((s) => s.status.toLowerCase() == _statusFilter.toLowerCase()).toList();
    }

    if (_typeFilter != 'All') {
      r = r.where((s) => s.receiptType.toLowerCase() == _typeFilter.toLowerCase()).toList();
    }

    if (_presetPeriod != 'All') {
      final now = DateTime.now();
      final todayStart = DateTime(now.year, now.month, now.day);
      final thisWeekStart = todayStart.subtract(Duration(days: now.weekday - 1));
      final lastWeekStart = thisWeekStart.subtract(const Duration(days: 7));

      r = r.where((s) {
        final d = _parseDate(s.date);
        if (d == null) return false;
        final itemDay = DateTime(d.year, d.month, d.day);

        switch (_presetPeriod) {
          case 'Today':
            return itemDay.isAtSameMomentAs(todayStart);
          case 'This Week':
            return !itemDay.isBefore(thisWeekStart) && !itemDay.isAfter(todayStart);
          case 'Last Week':
            return !itemDay.isBefore(lastWeekStart) && itemDay.isBefore(thisWeekStart);
          case 'This Month':
            return d.year == now.year && d.month == now.month;
          case 'Last Month':
            final isLastMo = (now.month == 1)
                ? (d.year == now.year - 1 && d.month == 12)
                : (d.year == now.year && d.month == now.month - 1);
            return isLastMo;
          default:
            return true;
        }
      }).toList();
    }

    if (_dateRange != null) {
      r = r.where((s) {
        final d = _parseDate(s.date);
        if (d == null) return false;
        final itemDay = DateTime(d.year, d.month, d.day);
        final startDay = DateTime(_dateRange!.start.year, _dateRange!.start.month, _dateRange!.start.day);
        final endDay = DateTime(_dateRange!.end.year, _dateRange!.end.month, _dateRange!.end.day);
        return !itemDay.isBefore(startDay) && !itemDay.isAfter(endDay);
      }).toList();
    }

    r.sort((a, b) {
      switch (_sortBy) {
        case 'date_asc':   return a.date.compareTo(b.date);
        case 'kg_desc':    return b.kilogram.compareTo(a.kilogram);
        case 'kg_asc':     return a.kilogram.compareTo(b.kilogram);
        case 'money_desc': return b.total.compareTo(a.total);
        case 'money_asc':  return a.total.compareTo(b.total);
        case 'trip_desc':  return (b.id ?? 0).compareTo(a.id ?? 0);
        default:           return b.date.compareTo(a.date);
      }
    });

    if (mounted) setState(() => _filtered = r);
  }

  // ── Aggregates ─────────────────────────────────────────────────
  double get _totalKg    => _filtered.fold(0.0, (s, e) => s + e.kilogram);
  double get _totalMoney => _filtered.fold(0.0, (s, e) => s + e.total);
  int get _paidCount     => _filtered.where((e) => e.status.toLowerCase() == 'paid').length;
  int get _approvedCount => _filtered.where((e) => e.status.toLowerCase() == 'approved').length;
  bool get _hasFilters   => _statusFilter != 'All' || _typeFilter != 'All' || _presetPeriod != 'All' || _dateRange != null;

  // ── Date range picker ──────────────────────────────────────────
  Future<void> _pickDateRange() async {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final range = await showDateRangePicker(
      context: context,
      firstDate: DateTime(2020),
      lastDate: DateTime.now().add(const Duration(days: 365)),
      initialDateRange: _dateRange,
      builder: (ctx, child) => Theme(
        data: (isDark ? ThemeData.dark() : ThemeData.light()).copyWith(
          colorScheme: ColorScheme.fromSeed(
            seedColor: AppColors.primary,
            brightness: isDark ? Brightness.dark : Brightness.light,
          ),
        ),
        child: child!,
      ),
    );
    if (range != null) { setState(() => _dateRange = range); _applyFilters(); }
  }

  void _clearDateRange() { setState(() => _dateRange = null); _applyFilters(); }

  // ── Sheets ─────────────────────────────────────────────────────
  void _showSortSheet() {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    showModalBottomSheet(
      context: context,
      backgroundColor: isDark ? AppColors.darkSurface : Colors.white,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
      builder: (_) => _SortSheet(
        current: _sortBy,
        options: _sortOptions,
        isDark: isDark,
        onSelect: (v) { setState(() => _sortBy = v); _applyFilters(); Navigator.pop(context); },
      ),
    );
  }

  void _showFilterSheet() {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: isDark ? AppColors.darkSurface : Colors.white,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
      builder: (_) => _FilterSheet(
        statusFilter: _statusFilter,
        typeFilter: _typeFilter,
        statusOptions: _statusOptions,
        typeOptions: _typeOptions,
        isDark: isDark,
        onApply: (status, type) {
          setState(() { _statusFilter = status; _typeFilter = type; });
          _applyFilters();
          Navigator.pop(context);
        },
      ),
    );
  }

  void _showReceiptDetail(SubmissionModel item) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => _ReceiptDetailSheet(item: item, isDark: isDark),
    );
  }

  Future<void> _exportPdf() async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    await PdfService().generateAndPrintHistoryPdf(_filtered, user.name);
  }

  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;

    return Scaffold(
      backgroundColor: Colors.transparent,
      appBar: AppBar(
        backgroundColor: Colors.transparent,
        elevation: 0,
        title: const Text('Work History', style: TextStyle(fontWeight: FontWeight.bold)),
        actions: [
          LanguageButton(isDark: isDark),
          IconButton(
            icon: const Icon(Icons.picture_as_pdf, color: AppColors.primary),
            onPressed: _filtered.isEmpty ? null : _exportPdf,
            tooltip: 'Export PDF',
          ),
        ],
      ),
      body: Column(
        children: [
          // ── Search + action row ─────────────────────────────────
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 0, 16, 8),
            child: Row(
              children: [
                Expanded(
                  child: TextField(
                    controller: _searchCtrl,
                    decoration: InputDecoration(
                      hintText: 'Search Wereda, Mahberat, KG, #receipt…',
                      hintStyle: const TextStyle(fontSize: 13),
                      prefixIcon: const Icon(Icons.search, size: 20),
                      suffixIcon: _searchCtrl.text.isNotEmpty
                          ? IconButton(
                              icon: const Icon(Icons.clear, size: 18),
                              onPressed: () { _searchCtrl.clear(); _applyFilters(); })
                          : null,
                      contentPadding: const EdgeInsets.symmetric(vertical: 0, horizontal: 16),
                      border: OutlineInputBorder(borderRadius: BorderRadius.circular(14),
                        borderSide: BorderSide(color: isDark ? AppColors.darkBorder : Colors.grey.shade300)),
                      enabledBorder: OutlineInputBorder(borderRadius: BorderRadius.circular(14),
                        borderSide: BorderSide(color: isDark ? AppColors.darkBorder : Colors.grey.shade300)),
                      filled: true,
                      fillColor: isDark ? AppColors.darkCard : Colors.white,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                _IconBtn(icon: Icons.sort_rounded, onTap: _showSortSheet, isDark: isDark),
                const SizedBox(width: 6),
                _IconBtn(icon: Icons.tune_rounded, onTap: _showFilterSheet, isDark: isDark, active: _hasFilters),
              ],
            ),
          ),

          // ── Quick period filter strip ───────────────────────────
          SizedBox(
            height: 36,
            child: ListView.separated(
              scrollDirection: Axis.horizontal,
              padding: const EdgeInsets.symmetric(horizontal: 16),
              itemCount: _periodOptions.length,
              separatorBuilder: (_, _) => const SizedBox(width: 8),
              itemBuilder: (ctx, i) {
                final p = _periodOptions[i];
                final isSel = _presetPeriod == p;
                return GestureDetector(
                  onTap: () {
                    setState(() {
                      _presetPeriod = p;
                      if (p != 'All') _dateRange = null;
                    });
                    _applyFilters();
                  },
                  child: AnimatedContainer(
                    duration: const Duration(milliseconds: 200),
                    padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
                    decoration: BoxDecoration(
                      gradient: isSel ? AppColors.accentGradient(AppColors.primary) : null,
                      color: isSel
                          ? null
                          : (isDark ? Colors.white10 : Colors.grey.shade100),
                      borderRadius: BorderRadius.circular(20),
                      border: Border.all(
                        color: isSel
                            ? AppColors.primary
                            : (isDark ? Colors.white12 : Colors.grey.shade300),
                      ),
                    ),
                    child: Text(
                      p,
                      style: TextStyle(
                        color: isSel
                            ? Colors.white
                            : (isDark ? Colors.white70 : Colors.grey.shade800),
                        fontSize: 12,
                        fontWeight: isSel ? FontWeight.w700 : FontWeight.w500,
                      ),
                    ),
                  ),
                );
              },
            ),
          ),
          const SizedBox(height: 6),

          // ── Active filter chips ─────────────────────────────────
          if (_hasFilters || _dateRange != null)
            _ActiveFilterBar(
              statusFilter: _statusFilter,
              typeFilter: _typeFilter,
              presetPeriod: _presetPeriod,
              dateRange: _dateRange,
              isDark: isDark,
              onClearStatus: () { setState(() => _statusFilter = 'All'); _applyFilters(); },
              onClearType:   () { setState(() => _typeFilter   = 'All'); _applyFilters(); },
              onClearPreset: () { setState(() => _presetPeriod = 'All'); _applyFilters(); },
              onClearDate:   _clearDateRange,
              onPickDate:    _pickDateRange,
            ),

          // ── Summary strip ───────────────────────────────────────
          if (!_isLoading && _filtered.isNotEmpty)
            _SummaryStrip(
              count: _filtered.length,
              totalKg: _totalKg,
              totalMoney: _totalMoney,
              paid: _paidCount,
              approved: _approvedCount,
              isDark: isDark,
            ).animate().fadeIn(duration: 250.ms),

          // ── List ────────────────────────────────────────────────
          Expanded(
            child: _isLoading
                ? const Center(child: CircularProgressIndicator())
                : RefreshIndicator(
                    onRefresh: _load,
                    child: _filtered.isEmpty
                        ? SingleChildScrollView(
                            physics: const AlwaysScrollableScrollPhysics(),
                            child: SizedBox(
                              height: MediaQuery.of(context).size.height * 0.55,
                              child: _EmptyState(
                                isDark: isDark,
                                hasSearch: _searchCtrl.text.isNotEmpty || _hasFilters,
                              ),
                            ),
                          )
                        : ListView.builder(
                            physics: const AlwaysScrollableScrollPhysics(),
                            padding: const EdgeInsets.fromLTRB(16, 4, 16, 100),
                            itemCount: _filtered.length,
                            itemBuilder: (ctx, i) => _HistoryTile(
                              item: _filtered[i],
                              isDark: isDark,
                              index: i,
                              onTap: () => _showReceiptDetail(_filtered[i]),
                            ).animate()
                              .fadeIn(delay: Duration(milliseconds: (i * 40).clamp(0, 400)))
                              .slideY(begin: 0.06),
                          ),
                  ),
          ),
        ],
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Summary strip
// ─────────────────────────────────────────────────────────────────────────────
class _SummaryStrip extends StatelessWidget {
  final int count, paid, approved;
  final double totalKg, totalMoney;
  final bool isDark;
  const _SummaryStrip({required this.count, required this.totalKg,
    required this.totalMoney, required this.paid, required this.approved, required this.isDark});

  @override
  Widget build(BuildContext context) {
    return Container(
      margin: const EdgeInsets.fromLTRB(16, 0, 16, 8),
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
      decoration: BoxDecoration(
        color: isDark ? AppColors.darkCard : AppColors.primaryLight,
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: isDark ? AppColors.darkBorder : AppColors.divider),
      ),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceAround,
        children: [
          _Stat(label: 'Records',   value: '$count',                           icon: Icons.receipt_long,    color: AppColors.primary),
          _vDiv(isDark),
          _Stat(label: 'Total KG',  value: totalKg.toStringAsFixed(1),    icon: Icons.scale_rounded,   color: Colors.blue),
          _vDiv(isDark),
          _Stat(label: 'Avg KG',    value: count > 0 ? (totalKg / count).toStringAsFixed(1) : '0', icon: Icons.analytics_rounded, color: Colors.orange),
          _vDiv(isDark),
          _Stat(label: 'Approved',  value: '$approved',                        icon: Icons.verified_rounded, color: Colors.green),
        ],
      ),
    );
  }

  Widget _vDiv(bool dark) => Container(width: 1, height: 32,
      color: dark ? Colors.white12 : Colors.indigo.shade100);
}

class _Stat extends StatelessWidget {
  final String label, value;
  final IconData icon;
  final Color color;
  const _Stat({required this.label, required this.value, required this.icon, required this.color});
  @override
  Widget build(BuildContext context) => Column(children: [
    Icon(icon, size: 15, color: color),
    const SizedBox(height: 2),
    Text(value, style: TextStyle(fontSize: 13, fontWeight: FontWeight.w800, color: color)),
    Text(label, style: const TextStyle(fontSize: 10, color: Colors.grey)),
  ]);
}

// ─────────────────────────────────────────────────────────────────────────────
// History Tile
// ─────────────────────────────────────────────────────────────────────────────
class _HistoryTile extends StatelessWidget {
  final SubmissionModel item;
  final bool isDark;
  final int index;
  final VoidCallback onTap;
  const _HistoryTile({required this.item, required this.isDark, required this.index, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final ss = _statusStyle(item.status);
    final images = ApiService.parseImageUrls(item.imageUrl);
    String dateStr = item.date.split('T')[0];
    try { dateStr = DateFormat('dd MMM yyyy').format(DateTime.parse(item.date)); } catch (_) {}
    final hasLocation = item.latitude != null && item.longitude != null;

    return GestureDetector(
      onTap: onTap,
      child: Container(
        margin: const EdgeInsets.only(bottom: 10),
        decoration: BoxDecoration(
          color: isDark ? AppColors.darkCard : Colors.white,
          borderRadius: BorderRadius.circular(16),
          border: Border.all(color: isDark ? AppColors.darkBorder : Colors.grey.shade100),
          boxShadow: isDark ? [] : [
            BoxShadow(color: Colors.black.withValues(alpha: 0.05), blurRadius: 8, offset: const Offset(0, 2))],
        ),
        child: Padding(
          padding: const EdgeInsets.all(14),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            // Row 1 — type chip + receipt # + status
            Row(
              children: [
                _TypeChip(type: item.receiptType),
                if (item.receiptNumber != null && item.receiptNumber!.isNotEmpty) ...[
                  const SizedBox(width: 6),
                  Expanded(
                    child: Text(
                      '#${item.receiptNumber}',
                      style: TextStyle(fontSize: 11, color: Colors.grey[500], fontWeight: FontWeight.w500),
                      overflow: TextOverflow.ellipsis,
                      maxLines: 1,
                    ),
                  ),
                ] else ...[
                  const Spacer(),
                ],
                const SizedBox(width: 6),
                _StatusBadge(status: item.status, bg: ss.bg, fg: ss.fg),
              ],
            ),
            const SizedBox(height: 10),

            // Row 2 — details + optional photo thumbnail
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Row(children: [
                        Icon(Icons.location_on_rounded, size: 14, color: AppColors.secondary),
                        const SizedBox(width: 4),
                        Expanded(child: Text(
                          '${item.weredaName ?? "N/A"} → ${item.mahberatName ?? "N/A"}',
                          style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700,
                            color: isDark ? Colors.white : AppColors.textPrimary),
                          overflow: TextOverflow.ellipsis,
                        )),
                      ]),
                      if (item.driverName != null && item.driverName!.isNotEmpty) ...[
                        const SizedBox(height: 4),
                        Row(children: [
                          const Icon(Icons.person_outline_rounded, size: 13, color: Colors.grey),
                          const SizedBox(width: 4),
                          Text(item.driverName!, style: const TextStyle(fontSize: 12, color: Colors.grey)),
                        ]),
                      ],
                      if (item.vehicleName != null && item.vehicleName!.isNotEmpty) ...[
                        const SizedBox(height: 2),
                        Row(children: [
                          const Icon(Icons.local_shipping_outlined, size: 13, color: Colors.grey),
                          const SizedBox(width: 4),
                          Text(item.vehicleName!, style: const TextStyle(fontSize: 12, color: Colors.grey)),
                        ]),
                      ],
                    ],
                  ),
                ),
                if (images.isNotEmpty) ...[
                  const SizedBox(width: 10),
                  ClipRRect(
                    borderRadius: BorderRadius.circular(10),
                    child: Container(
                      width: 54,
                      height: 54,
                      decoration: BoxDecoration(
                        color: isDark ? Colors.white10 : Colors.grey.shade100,
                        borderRadius: BorderRadius.circular(10),
                        border: Border.all(color: AppColors.primary.withValues(alpha: 0.3)),
                      ),
                      child: Stack(
                        fit: StackFit.expand,
                        children: [
                          SafeNetworkImage(
                            imageUrl: images.first,
                            fit: BoxFit.cover,
                            errorWidget: const Center(
                              child: Icon(Icons.receipt_long_rounded, color: Colors.grey, size: 20),
                            ),
                          ),
                          if (images.length > 1)
                            Positioned(
                              bottom: 2,
                              right: 2,
                              child: Container(
                                padding: const EdgeInsets.symmetric(horizontal: 4, vertical: 1),
                                decoration: BoxDecoration(
                                  color: Colors.black87,
                                  borderRadius: BorderRadius.circular(4),
                                ),
                                child: Text(
                                  '+${images.length}',
                                  style: const TextStyle(color: Colors.white, fontSize: 8, fontWeight: FontWeight.w700),
                                ),
                              ),
                            ),
                        ],
                      ),
                    ),
                  ),
                ],
              ],
            ),
            const SizedBox(height: 10),

            // Row 3 — KG + date
            Row(children: [
              _MetricChip(label: '${item.kilogram.toStringAsFixed(1)} KG', icon: Icons.scale_rounded, color: Colors.blue, isDark: isDark),
              if (images.isNotEmpty) ...[
                const SizedBox(width: 8),
                Icon(Icons.photo_camera_rounded, size: 12, color: AppColors.primary),
                const SizedBox(width: 2),
                Text('${images.length}', style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w600, color: AppColors.primary)),
              ],
              const Spacer(),
              Flexible(
                child: Text(
                  '$dateStr${item.time.isNotEmpty ? "  ${item.time}" : ""}',
                  style: TextStyle(fontSize: 11, color: Colors.grey[500]),
                  overflow: TextOverflow.ellipsis,
                  maxLines: 1,
                ),
              ),
            ]),
            // Row 4 — GPS tag (if available)
            if (hasLocation) ...[
              const SizedBox(height: 6),
              Container(
                padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
                decoration: BoxDecoration(
                  color: Colors.teal.withValues(alpha: 0.1),
                  borderRadius: BorderRadius.circular(8),
                  border: Border.all(color: Colors.teal.withValues(alpha: 0.25)),
                ),
                child: Row(mainAxisSize: MainAxisSize.min, children: [
                  const Icon(Icons.gps_fixed_rounded, size: 11, color: Colors.teal),
                  const SizedBox(width: 4),
                  Text(
                    'GPS: ${item.latitude!.toStringAsFixed(5)}, ${item.longitude!.toStringAsFixed(5)}',
                    style: const TextStyle(fontSize: 10, color: Colors.teal, fontWeight: FontWeight.w600),
                  ),
                ]),
              ),
            ],
          ]),
        ),
      ),
    );
  }

  ({Color bg, Color fg}) _statusStyle(String s) {
    switch (s.toLowerCase()) {
      case 'approved':   return (bg: AppColors.statusApprovedBg, fg: AppColors.statusApprovedFg);
      case 'paid':       return (bg: AppColors.statusPaidBg,     fg: AppColors.statusPaidFg);
      case 'rejected':   return (bg: AppColors.statusRejectedBg, fg: AppColors.statusRejectedFg);
      case 'pending':    return (bg: AppColors.statusPendingBg,  fg: AppColors.statusPendingFg);
      default:           return (bg: AppColors.statusActiveBg,   fg: AppColors.statusActiveFg);
    }
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Small reusable widgets
// ─────────────────────────────────────────────────────────────────────────────
class _TypeChip extends StatelessWidget {
  final String type;
  const _TypeChip({required this.type});
  @override
  Widget build(BuildContext context) {
    IconData ic;
    switch (type.toLowerCase()) {
      case 'outsource': ic = Icons.business_outlined; break;
      case 'private':   ic = Icons.store_outlined;    break;
      default:          ic = Icons.groups_outlined;
    }
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
      decoration: BoxDecoration(
        color: AppColors.primary.withValues(alpha: 0.1),
        borderRadius: BorderRadius.circular(8),
      ),
      child: Row(mainAxisSize: MainAxisSize.min, children: [
        Icon(ic, size: 11, color: AppColors.primary),
        const SizedBox(width: 4),
        Text(type, style: const TextStyle(fontSize: 10, fontWeight: FontWeight.w700, color: AppColors.primary)),
      ]),
    );
  }
}

class _StatusBadge extends StatelessWidget {
  final String status;
  final Color bg, fg;
  const _StatusBadge({required this.status, required this.bg, required this.fg});
  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
    decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(20)),
    child: Text(status, style: TextStyle(fontSize: 10, fontWeight: FontWeight.w700, color: fg)),
  );
}

class _MetricChip extends StatelessWidget {
  final String label;
  final IconData icon;
  final Color color;
  final bool isDark;
  const _MetricChip({required this.label, required this.icon, required this.color, required this.isDark});
  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
    decoration: BoxDecoration(color: color.withValues(alpha: 0.08), borderRadius: BorderRadius.circular(8)),
    child: Row(mainAxisSize: MainAxisSize.min, children: [
      Icon(icon, size: 12, color: color),
      const SizedBox(width: 4),
      Text(label, style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: color)),
    ]),
  );
}

class _IconBtn extends StatelessWidget {
  final IconData icon;
  final VoidCallback onTap;
  final bool isDark, active;
  const _IconBtn({required this.icon, required this.onTap, required this.isDark, this.active = false});
  @override
  Widget build(BuildContext context) => GestureDetector(
    onTap: onTap,
    child: Container(
      padding: const EdgeInsets.all(10),
      decoration: BoxDecoration(
        color: active ? AppColors.primary.withValues(alpha: 0.15) : (isDark ? AppColors.darkCard : Colors.white),
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: active ? AppColors.primary : (isDark ? AppColors.darkBorder : Colors.grey.shade300)),
      ),
      child: Icon(icon, size: 20, color: active ? AppColors.primary : Colors.grey),
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Receipt Detail Bottom Sheet
// ─────────────────────────────────────────────────────────────────────────────
class _ReceiptDetailSheet extends StatelessWidget {
  final SubmissionModel item;
  final bool isDark;
  const _ReceiptDetailSheet({required this.item, required this.isDark});

  void _openDestinationPopup(BuildContext context) {
    showDialog(
      context: context,
      barrierColor: Colors.black54,
      builder: (_) => _DestinationPopup(item: item, isDark: isDark),
    );
  }

  @override
  Widget build(BuildContext context) {
    final ss = _statusColor(item.status);
    String dateStr = item.date.split('T')[0];
    try { dateStr = DateFormat('EEEE, dd MMMM yyyy').format(DateTime.parse(item.date)); } catch (_) {}

    final hasGps = item.latitude != null && item.longitude != null;

    return DraggableScrollableSheet(
      initialChildSize: 0.72,
      minChildSize: 0.4,
      maxChildSize: 0.96,
      builder: (_, ctrl) => Container(
        decoration: BoxDecoration(
          color: isDark ? AppColors.darkSurface : Colors.white,
          borderRadius: const BorderRadius.vertical(top: Radius.circular(28)),
        ),
        child: ListView(
          controller: ctrl,
          padding: const EdgeInsets.fromLTRB(20, 12, 20, 40),
          children: [
            // Handle bar
            Center(child: Container(width: 44, height: 4,
              decoration: BoxDecoration(color: isDark ? Colors.white24 : Colors.grey.shade300,
                borderRadius: BorderRadius.circular(4)))),
            const SizedBox(height: 16),

            // Header
            Row(children: [
              Container(
                padding: const EdgeInsets.all(10),
                decoration: BoxDecoration(gradient: AppColors.premiumGradient, borderRadius: BorderRadius.circular(14)),
                child: const Icon(Icons.receipt_long_rounded, color: Colors.white, size: 24),
              ),
              const SizedBox(width: 12),
              Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(
                  (item.receiptNumber != null && item.receiptNumber!.isNotEmpty)
                      ? 'Receipt #${item.receiptNumber}' : 'Work Receipt',
                  style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800,
                    color: isDark ? Colors.white : AppColors.textPrimary),
                ),
                Text(dateStr, style: TextStyle(fontSize: 12, color: Colors.grey[500])),
              ])),
              _StatusBadge(status: item.status, bg: ss.bg, fg: ss.fg),
            ]),
            const SizedBox(height: 20),

            // ── DESTINATION CARD (tappable) ─────────────────────────────
            GestureDetector(
              onTap: () => _openDestinationPopup(context),
              child: Container(
                padding: const EdgeInsets.all(16),
                decoration: BoxDecoration(
                  gradient: LinearGradient(
                    colors: [
                      AppColors.primary.withValues(alpha: 0.12),
                      AppColors.secondary.withValues(alpha: 0.06),
                    ],
                    begin: Alignment.topLeft,
                    end: Alignment.bottomRight,
                  ),
                  borderRadius: BorderRadius.circular(16),
                  border: Border.all(color: AppColors.primary.withValues(alpha: 0.3)),
                ),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  // Header row
                  Row(children: [
                    Container(
                      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                      decoration: BoxDecoration(
                        color: AppColors.primary.withValues(alpha: 0.15),
                        borderRadius: BorderRadius.circular(20)),
                      child: Row(mainAxisSize: MainAxisSize.min, children: [
                        const Icon(Icons.route_rounded, size: 13, color: AppColors.primary),
                        const SizedBox(width: 5),
                        const Text('COLLECTION ROUTE', style: TextStyle(
                            fontSize: 10, fontWeight: FontWeight.w800,
                            color: AppColors.primary, letterSpacing: 0.6)),
                      ])),
                    const Spacer(),
                    Container(
                      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 4),
                      decoration: BoxDecoration(
                        color: AppColors.primary.withValues(alpha: 0.1),
                        borderRadius: BorderRadius.circular(8)),
                      child: Row(mainAxisSize: MainAxisSize.min, children: [
                        const Icon(Icons.open_in_new_rounded, size: 12, color: AppColors.primary),
                        const SizedBox(width: 4),
                        const Text('Details', style: TextStyle(
                            fontSize: 11, fontWeight: FontWeight.w700,
                            color: AppColors.primary)),
                      ])),
                  ]),
                  const SizedBox(height: 14),

                  // Origin dot
                  Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Column(children: [
                      Container(width: 12, height: 12,
                        decoration: BoxDecoration(
                          color: Colors.green,
                          shape: BoxShape.circle,
                          border: Border.all(color: Colors.white, width: 2),
                          boxShadow: [BoxShadow(color: Colors.green.withValues(alpha: 0.4), blurRadius: 4)])),
                      Container(width: 2, height: 36,
                        decoration: BoxDecoration(
                          gradient: LinearGradient(
                            colors: [Colors.green, AppColors.primary],
                            begin: Alignment.topCenter, end: Alignment.bottomCenter),
                          borderRadius: BorderRadius.circular(2))),
                      Container(width: 12, height: 12,
                        decoration: BoxDecoration(
                          color: AppColors.primary,
                          shape: BoxShape.circle,
                          border: Border.all(color: Colors.white, width: 2),
                          boxShadow: [BoxShadow(color: AppColors.primary.withValues(alpha: 0.4), blurRadius: 4)])),
                    ]),
                    const SizedBox(width: 14),
                    Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      // From
                      Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        const Text('From', style: TextStyle(fontSize: 10, color: Colors.grey, fontWeight: FontWeight.w500)),
                        const SizedBox(height: 2),
                        Text(item.weredaName ?? 'Unknown Wereda',
                          style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800,
                              color: isDark ? Colors.white : AppColors.textPrimary)),
                      ]),
                      const SizedBox(height: 20),
                      // To
                      Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        const Text('To', style: TextStyle(fontSize: 10, color: Colors.grey, fontWeight: FontWeight.w500)),
                        const SizedBox(height: 2),
                        Text(item.mahberatName ?? 'Unknown Mahberat',
                          style: TextStyle(fontSize: 14, fontWeight: FontWeight.w800,
                              color: isDark ? Colors.white : AppColors.textPrimary)),
                      ]),
                    ])),
                  ]),

                  // GPS hint
                  if (hasGps) ...[
                    const SizedBox(height: 12),
                    Row(children: [
                      const Icon(Icons.gps_fixed_rounded, size: 13, color: Colors.teal),
                      const SizedBox(width: 5),
                      Text(
                        '${item.latitude!.toStringAsFixed(5)}, ${item.longitude!.toStringAsFixed(5)}',
                        style: const TextStyle(fontSize: 11, color: Colors.teal, fontWeight: FontWeight.w600)),
                      const Spacer(),
                      const Text('Tap to open map →',
                        style: TextStyle(fontSize: 10, color: Colors.teal)),
                    ]),
                  ] else ...[
                    const SizedBox(height: 8),
                    const Text('Tap for full destination details',
                      style: TextStyle(fontSize: 11, color: Colors.grey)),
                  ],
                ]),
              ),
            ),

            const SizedBox(height: 20),

            // KG + Type hero cards
            Row(children: [
              Expanded(child: _HeroCard(label: 'Weight Collected',
                value: '${item.kilogram.toStringAsFixed(2)} KG',
                icon: Icons.scale_rounded, color: Colors.blue, isDark: isDark)),
              const SizedBox(width: 12),
              Expanded(child: _HeroCard(label: 'Receipt Type',
                value: item.receiptType,
                icon: Icons.label_outline_rounded, color: AppColors.primary, isDark: isDark)),
            ]),
            const SizedBox(height: 20),

            // Collection Details
            _SecTitle('Collection Details', isDark),
            const SizedBox(height: 10),
            _DetailRow(Icons.map_outlined,            'Wereda',   item.weredaName  ?? '—', isDark),
            _DetailRow(Icons.groups_outlined,          'Mahberat', item.mahberatName ?? '—', isDark),
            _DetailRow(Icons.local_shipping_outlined,  'Vehicle',  item.vehicleName ?? '—', isDark),
            _DetailRow(Icons.person_outlined,          'Driver',   item.driverName  ?? '—', isDark),
            _DetailRow(Icons.access_time_rounded,      'Time',     item.time.isNotEmpty ? item.time : '—', isDark),

            // GPS section
            if (item.latitude != null && item.longitude != null) ...[
              const SizedBox(height: 20),
              _SecTitle('GPS Location', isDark),
              const SizedBox(height: 10),
              _LocationCard(lat: item.latitude!, lng: item.longitude!, isDark: isDark),
            ],

            // Notes
            if (item.notes.isNotEmpty) ...[
              const SizedBox(height: 20),
              _SecTitle('Notes', isDark),
              const SizedBox(height: 8),
              Container(
                width: double.infinity,
                padding: const EdgeInsets.all(14),
                decoration: BoxDecoration(
                  color: isDark ? AppColors.darkCard : Colors.grey.shade50,
                  borderRadius: BorderRadius.circular(12),
                  border: Border.all(color: isDark ? AppColors.darkBorder : Colors.grey.shade200),
                ),
                child: Text(item.notes,
                  style: TextStyle(fontSize: 13, color: isDark ? Colors.white70 : Colors.grey[800])),
              ),
            ],

            // Photos
            () {
              final photos = ApiService.parseImageUrls(item.imageUrl);
              if (photos.isEmpty) return const SizedBox.shrink();
              return Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const SizedBox(height: 20),
                  Row(
                    children: [
                      _SecTitle('Receipt Photos (${photos.length})', isDark),
                      const Spacer(),
                      const Text('Tap to zoom', style: TextStyle(fontSize: 11, color: Colors.grey)),
                    ],
                  ),
                  const SizedBox(height: 8),
                  SizedBox(
                    height: 180,
                    child: ListView.separated(
                      scrollDirection: Axis.horizontal,
                      itemCount: photos.length,
                      separatorBuilder: (_, _) => const SizedBox(width: 12),
                      itemBuilder: (ctx, idx) => GestureDetector(
                        onTap: () => _openZoomablePhoto(context, photos[idx]),
                        child: ClipRRect(
                          borderRadius: BorderRadius.circular(14),
                          child: Container(
                            width: 160,
                            color: isDark ? Colors.white10 : Colors.grey.shade200,
                            child: Stack(
                              fit: StackFit.expand,
                              children: [
                                SafeNetworkImage(
                                  imageUrl: photos[idx],
                                  fit: BoxFit.cover,
                                  errorWidget: Container(
                                    decoration: BoxDecoration(
                                      color: isDark ? AppColors.darkCard : Colors.grey.shade100,
                                    ),
                                    child: const Center(
                                      child: Icon(Icons.broken_image_outlined, color: Colors.grey),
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
              );
            }(),
          ],
        ),
      ),
    );
  }

  ({Color bg, Color fg}) _statusColor(String s) {
    switch (s.toLowerCase()) {
      case 'approved': return (bg: AppColors.statusApprovedBg, fg: AppColors.statusApprovedFg);
      case 'paid':     return (bg: AppColors.statusPaidBg,     fg: AppColors.statusPaidFg);
      case 'rejected': return (bg: AppColors.statusRejectedBg, fg: AppColors.statusRejectedFg);
      default:         return (bg: AppColors.statusPendingBg,  fg: AppColors.statusPendingFg);
    }
  }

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
}

// ─────────────────────────────────────────────────────────────────────────────
// Destination Popup Dialog
// ─────────────────────────────────────────────────────────────────────────────
class _DestinationPopup extends StatelessWidget {
  final SubmissionModel item;
  final bool isDark;
  const _DestinationPopup({required this.item, required this.isDark});

  Future<void> _openInMaps(BuildContext context, double lat, double lng) async {
    final uri = Uri.parse('https://www.google.com/maps/search/?api=1&query=$lat,$lng');
    try {
      if (await canLaunchUrl(uri)) {
        await launchUrl(uri, mode: LaunchMode.externalApplication);
      } else {
        if (context.mounted) {
          ScaffoldMessenger.of(context).showSnackBar(const SnackBar(
            content: Text('Could not open maps app'),
            behavior: SnackBarBehavior.floating));
        }
      }
    } catch (_) {}
  }

  @override
  Widget build(BuildContext context) {
    final hasGps = item.latitude != null && item.longitude != null;
    final coord  = hasGps
        ? '${item.latitude!.toStringAsFixed(6)}, ${item.longitude!.toStringAsFixed(6)}'
        : null;

    String dateStr = item.date.split('T')[0];
    try { dateStr = DateFormat('dd MMM yyyy  HH:mm').format(DateTime.parse(
        '${item.date.split('T')[0]}T${item.time.isNotEmpty ? item.time : "00:00"}:00')); } catch (_) {}

    return Dialog(
      backgroundColor: Colors.transparent,
      insetPadding: const EdgeInsets.symmetric(horizontal: 20, vertical: 40),
      child: Container(
        decoration: BoxDecoration(
          color: isDark ? AppColors.darkSurface : Colors.white,
          borderRadius: BorderRadius.circular(24),
          boxShadow: [
            BoxShadow(color: Colors.black.withValues(alpha: 0.2),
                blurRadius: 30, offset: const Offset(0, 10))],
        ),
        child: Column(mainAxisSize: MainAxisSize.min, children: [

          // ── Gradient header ─────────────────────────────────
          Container(
            padding: const EdgeInsets.fromLTRB(20, 20, 16, 20),
            decoration: const BoxDecoration(
              gradient: AppColors.premiumGradient,
              borderRadius: BorderRadius.vertical(top: Radius.circular(24))),
            child: Row(children: [
              Container(
                padding: const EdgeInsets.all(10),
                decoration: BoxDecoration(
                  color: Colors.white.withValues(alpha: 0.2),
                  borderRadius: BorderRadius.circular(12)),
                child: const Icon(Icons.place_rounded, color: Colors.white, size: 22)),
              const SizedBox(width: 12),
              Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                const Text('Destination Details', style: TextStyle(
                    color: Colors.white, fontSize: 17, fontWeight: FontWeight.w800)),
                Text(
                  (item.receiptNumber != null && item.receiptNumber!.isNotEmpty)
                      ? '#${item.receiptNumber}' : dateStr,
                  style: TextStyle(color: Colors.white.withValues(alpha: 0.75), fontSize: 12)),
              ])),
              IconButton(
                icon: const Icon(Icons.close_rounded, color: Colors.white),
                onPressed: () => Navigator.pop(context)),
            ])),

          // ── Route visual ────────────────────────────────────
          Padding(
            padding: const EdgeInsets.fromLTRB(20, 20, 20, 0),
            child: Container(
              padding: const EdgeInsets.all(16),
              decoration: BoxDecoration(
                color: isDark
                    ? Colors.white.withValues(alpha: 0.05)
                    : AppColors.primaryLight.withValues(alpha: 0.5),
                borderRadius: BorderRadius.circular(16),
                border: Border.all(color: AppColors.primary.withValues(alpha: 0.2)),
              ),
              child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                // Timeline dots + line
                Column(children: [
                  Container(width: 14, height: 14,
                    decoration: BoxDecoration(
                      color: Colors.green, shape: BoxShape.circle,
                      border: Border.all(color: Colors.white, width: 2.5),
                      boxShadow: [BoxShadow(color: Colors.green.withValues(alpha: 0.5), blurRadius: 6)])),
                  Container(width: 2.5, height: 44,
                    decoration: BoxDecoration(
                      gradient: const LinearGradient(
                        colors: [Colors.green, AppColors.primary],
                        begin: Alignment.topCenter, end: Alignment.bottomCenter),
                      borderRadius: BorderRadius.circular(2))),
                  Container(width: 14, height: 14,
                    decoration: BoxDecoration(
                      color: AppColors.primary, shape: BoxShape.circle,
                      border: Border.all(color: Colors.white, width: 2.5),
                      boxShadow: [BoxShadow(color: AppColors.primary.withValues(alpha: 0.5), blurRadius: 6)])),
                ]),
                const SizedBox(width: 16),
                Expanded(child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    // Origin
                    _RouteStop(
                      label: 'COLLECTION POINT',
                      value: item.weredaName ?? 'Unknown Wereda',
                      sub: 'Wereda District',
                      color: Colors.green, isDark: isDark),
                    const SizedBox(height: 16),
                    // Destination
                    _RouteStop(
                      label: 'DESTINATION',
                      value: item.mahberatName ?? 'Unknown Mahberat',
                      sub: '${item.receiptType} Association',
                      color: AppColors.primary, isDark: isDark),
                  ])),
              ]),
            ),
          ),

          // ── Info rows ───────────────────────────────────────
          Padding(
            padding: const EdgeInsets.fromLTRB(20, 16, 20, 0),
            child: Column(children: [
              _PopupRow(Icons.schedule_rounded, 'Date & Time', dateStr, isDark),
              _PopupRow(Icons.person_rounded,   'Driver',      item.driverName  ?? '—', isDark),
              _PopupRow(Icons.local_shipping_rounded, 'Vehicle', item.vehicleName ?? '—', isDark),
              _PopupRow(Icons.scale_rounded,    'Weight',
                  '${item.kilogram.toStringAsFixed(2)} KG', isDark),
              if (!(Provider.of<AuthService>(context, listen: false).currentUser?.role.toLowerCase().contains('driver') ?? false))
                _PopupRow(Icons.payments_rounded, 'Total',
                    'ETB ${item.total.toStringAsFixed(2)}', isDark),
            ])),

          // ── GPS section ─────────────────────────────────────
          if (hasGps) ...[
            Padding(
              padding: const EdgeInsets.fromLTRB(20, 12, 20, 0),
              child: Container(
                padding: const EdgeInsets.all(14),
                decoration: BoxDecoration(
                  color: Colors.teal.withValues(alpha: 0.08),
                  borderRadius: BorderRadius.circular(14),
                  border: Border.all(color: Colors.teal.withValues(alpha: 0.25))),
                child: Column(children: [
                  Row(children: [
                    const Icon(Icons.gps_fixed_rounded, size: 16, color: Colors.teal),
                    const SizedBox(width: 8),
                    Expanded(child: Text(coord!,
                      style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w700,
                          color: Colors.teal))),
                    IconButton(
                      icon: const Icon(Icons.copy_rounded, size: 16, color: Colors.teal),
                      onPressed: () {
                        Clipboard.setData(ClipboardData(text: coord));
                        ScaffoldMessenger.of(context).showSnackBar(const SnackBar(
                          content: Text('Coordinates copied'),
                          duration: Duration(seconds: 1),
                          behavior: SnackBarBehavior.floating));
                      },
                      constraints: const BoxConstraints(),
                      padding: EdgeInsets.zero,
                      tooltip: 'Copy'),
                  ]),
                  const SizedBox(height: 10),
                  SizedBox(
                    width: double.infinity,
                    child: ElevatedButton.icon(
                      onPressed: () => _openInMaps(
                          context, item.latitude!, item.longitude!),
                      icon: const Icon(Icons.map_rounded, size: 16),
                      label: const Text('Open in Google Maps',
                        style: TextStyle(fontWeight: FontWeight.w700)),
                      style: ElevatedButton.styleFrom(
                        backgroundColor: Colors.teal,
                        foregroundColor: Colors.white,
                        padding: const EdgeInsets.symmetric(vertical: 12),
                        shape: RoundedRectangleBorder(
                            borderRadius: BorderRadius.circular(12))),
                    ),
                  ),
                ])),
            ),
          ],

          // ── Close button ────────────────────────────────────
          Padding(
            padding: const EdgeInsets.fromLTRB(20, 16, 20, 20),
            child: SizedBox(
              width: double.infinity,
              child: OutlinedButton(
                onPressed: () => Navigator.pop(context),
                style: OutlinedButton.styleFrom(
                  side: BorderSide(
                      color: isDark ? Colors.white24 : Colors.grey.shade300),
                  shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(12)),
                  padding: const EdgeInsets.symmetric(vertical: 13)),
                child: Text('Close',
                  style: TextStyle(
                      color: isDark ? Colors.white60 : Colors.grey[600],
                      fontWeight: FontWeight.w600)),
              ),
            ),
          ),
        ]),
      ),
    );
  }
}

// Helper widgets for the destination popup
class _RouteStop extends StatelessWidget {
  final String label, value, sub;
  final Color color;
  final bool isDark;
  const _RouteStop({required this.label, required this.value,
      required this.sub, required this.color, required this.isDark});
  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.start, children: [
    Text(label, style: TextStyle(fontSize: 9, fontWeight: FontWeight.w700,
        color: color, letterSpacing: 0.8)),
    const SizedBox(height: 3),
    Text(value, style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800,
        color: isDark ? Colors.white : AppColors.textPrimary)),
    Text(sub, style: const TextStyle(fontSize: 11, color: Colors.grey)),
  ]);
}

class _PopupRow extends StatelessWidget {
  final IconData icon;
  final String label, value;
  final bool isDark;
  const _PopupRow(this.icon, this.label, this.value, this.isDark);
  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 5),
    child: Row(children: [
      Icon(icon, size: 15, color: Colors.grey),
      const SizedBox(width: 10),
      Text('$label:', style: const TextStyle(fontSize: 12,
          color: Colors.grey, fontWeight: FontWeight.w500)),
      const SizedBox(width: 8),
      Expanded(child: Text(value, textAlign: TextAlign.end,
          style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700,
              color: isDark ? Colors.white : AppColors.textPrimary),
          overflow: TextOverflow.ellipsis)),
    ]));
}

class _HeroCard extends StatelessWidget {
  final String label, value;
  final IconData icon;
  final Color color;
  final bool isDark;
  const _HeroCard({required this.label, required this.value, required this.icon, required this.color, required this.isDark});
  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(14),
    decoration: BoxDecoration(
      color: color.withValues(alpha: 0.08),
      borderRadius: BorderRadius.circular(14),
      border: Border.all(color: color.withValues(alpha: 0.2)),
    ),
    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Icon(icon, size: 18, color: color),
      const SizedBox(height: 6),
      Text(value, style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800, color: color)),
      Text(label, style: const TextStyle(fontSize: 11, color: Colors.grey)),
    ]),
  );
}

class _DetailRow extends StatelessWidget {
  final IconData icon;
  final String label, value;
  final bool isDark;
  const _DetailRow(this.icon, this.label, this.value, this.isDark);
  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 5),
    child: Row(children: [
      Icon(icon, size: 16, color: Colors.grey),
      const SizedBox(width: 10),
      Text('$label:', style: const TextStyle(fontSize: 12, color: Colors.grey, fontWeight: FontWeight.w500)),
      const SizedBox(width: 8),
      Expanded(child: Text(value,
        style: TextStyle(fontSize: 13, fontWeight: FontWeight.w600,
          color: isDark ? Colors.white : AppColors.textPrimary),
        overflow: TextOverflow.ellipsis)),
    ]),
  );
}

class _SecTitle extends StatelessWidget {
  final String t;
  final bool isDark;
  const _SecTitle(this.t, this.isDark);
  @override
  Widget build(BuildContext context) => Text(t,
    style: TextStyle(fontSize: 14, fontWeight: FontWeight.w700,
      color: isDark ? Colors.white70 : AppColors.textSecondary));
}

class _LocationCard extends StatelessWidget {
  final double lat, lng;
  final bool isDark;
  const _LocationCard({required this.lat, required this.lng, required this.isDark});
  @override
  Widget build(BuildContext context) {
    final coord = '${lat.toStringAsFixed(6)}, ${lng.toStringAsFixed(6)}';
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: Colors.teal.withValues(alpha: 0.08),
        borderRadius: BorderRadius.circular(14),
        border: Border.all(color: Colors.teal.withValues(alpha: 0.25)),
      ),
      child: Row(children: [
        Container(padding: const EdgeInsets.all(8),
          decoration: BoxDecoration(color: Colors.teal.withValues(alpha: 0.15), shape: BoxShape.circle),
          child: const Icon(Icons.gps_fixed_rounded, size: 20, color: Colors.teal)),
        const SizedBox(width: 12),
        Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          const Text('GPS Coordinates', style: TextStyle(fontSize: 11, color: Colors.grey, fontWeight: FontWeight.w500)),
          const SizedBox(height: 2),
          Text(coord, style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w700, color: Colors.teal)),
        ])),
        IconButton(
          icon: const Icon(Icons.copy_rounded, size: 18, color: Colors.teal),
          onPressed: () {
            Clipboard.setData(ClipboardData(text: coord));
            ScaffoldMessenger.of(context).showSnackBar(
              const SnackBar(content: Text('Coordinates copied'), duration: Duration(seconds: 1)));
          },
          tooltip: 'Copy',
        ),
      ]),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Sort Sheet
// ─────────────────────────────────────────────────────────────────────────────
class _SortSheet extends StatelessWidget {
  final String current;
  final List<({String value, String label, IconData icon})> options;
  final void Function(String) onSelect;
  final bool isDark;
  const _SortSheet({required this.current, required this.options, required this.onSelect, required this.isDark});

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(20, 16, 20, 32),
    child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
      Row(children: [
        const Text('Sort By', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
        const Spacer(),
        IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(context)),
      ]),
      const SizedBox(height: 4),
      ...options.map((o) => ListTile(
        contentPadding: EdgeInsets.zero,
        leading: Icon(o.icon, size: 20, color: current == o.value ? AppColors.primary : Colors.grey),
        title: Text(o.label, style: TextStyle(
          fontWeight: current == o.value ? FontWeight.w700 : FontWeight.w500,
          color: current == o.value ? AppColors.primary : (isDark ? Colors.white : AppColors.textPrimary))),
        trailing: current == o.value
            ? const Icon(Icons.check_circle_rounded, color: AppColors.primary, size: 20) : null,
        onTap: () => onSelect(o.value),
      )),
    ]),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Filter Sheet
// ─────────────────────────────────────────────────────────────────────────────
class _FilterSheet extends StatefulWidget {
  final String statusFilter, typeFilter;
  final List<String> statusOptions, typeOptions;
  final bool isDark;
  final void Function(String status, String type) onApply;
  const _FilterSheet({required this.statusFilter, required this.typeFilter,
    required this.statusOptions, required this.typeOptions,
    required this.isDark, required this.onApply});
  @override
  State<_FilterSheet> createState() => _FilterSheetState();
}
class _FilterSheetState extends State<_FilterSheet> {
  late String _status;
  late String _type;
  @override
  void initState() { super.initState(); _status = widget.statusFilter; _type = widget.typeFilter; }

  @override
  Widget build(BuildContext context) => Padding(
    padding: EdgeInsets.fromLTRB(20, 16, 20, MediaQuery.of(context).viewInsets.bottom + 32),
    child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
      Row(children: [
        const Text('Filter', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
        const Spacer(),
        TextButton(
          onPressed: () => setState(() { _status = 'All'; _type = 'All'; }),
          child: const Text('Clear All', style: TextStyle(color: AppColors.primary))),
        IconButton(icon: const Icon(Icons.close), onPressed: () => Navigator.pop(context)),
      ]),
      const SizedBox(height: 4),
      const Text('Status', style: TextStyle(fontWeight: FontWeight.w600, fontSize: 13, color: Colors.grey)),
      const SizedBox(height: 8),
      Wrap(spacing: 8, runSpacing: 8, children: widget.statusOptions.map((s) {
        final sel = _status == s;
        return FilterChip(
          label: Text(s, style: TextStyle(fontSize: 12, fontWeight: sel ? FontWeight.w700 : FontWeight.w500)),
          selected: sel,
          onSelected: (_) => setState(() => _status = s),
          selectedColor: AppColors.primary.withValues(alpha: 0.15),
          checkmarkColor: AppColors.primary,
          labelStyle: TextStyle(color: sel ? AppColors.primary : (widget.isDark ? Colors.white70 : Colors.grey[700])),
          side: BorderSide(color: sel ? AppColors.primary : Colors.grey.shade300),
          backgroundColor: widget.isDark ? AppColors.darkCard : Colors.white,
        );
      }).toList()),
      const SizedBox(height: 16),
      const Text('Receipt Type', style: TextStyle(fontWeight: FontWeight.w600, fontSize: 13, color: Colors.grey)),
      const SizedBox(height: 8),
      Wrap(spacing: 8, runSpacing: 8, children: widget.typeOptions.map((t) {
        final sel = _type == t;
        return FilterChip(
          label: Text(t, style: TextStyle(fontSize: 12, fontWeight: sel ? FontWeight.w700 : FontWeight.w500)),
          selected: sel,
          onSelected: (_) => setState(() => _type = t),
          selectedColor: AppColors.secondary.withValues(alpha: 0.15),
          checkmarkColor: AppColors.secondary,
          labelStyle: TextStyle(color: sel ? AppColors.secondary : (widget.isDark ? Colors.white70 : Colors.grey[700])),
          side: BorderSide(color: sel ? AppColors.secondary : Colors.grey.shade300),
          backgroundColor: widget.isDark ? AppColors.darkCard : Colors.white,
        );
      }).toList()),
      const SizedBox(height: 20),
      SizedBox(width: double.infinity, child: ElevatedButton(
        onPressed: () => widget.onApply(_status, _type),
        style: ElevatedButton.styleFrom(
          backgroundColor: AppColors.primary, foregroundColor: Colors.white,
          padding: const EdgeInsets.symmetric(vertical: 14),
          shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14))),
        child: const Text('Apply Filters', style: TextStyle(fontWeight: FontWeight.w700)),
      )),
    ]),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Active Filter Bar (chips row)
// ─────────────────────────────────────────────────────────────────────────────
class _ActiveFilterBar extends StatelessWidget {
  final String statusFilter, typeFilter, presetPeriod;
  final DateTimeRange? dateRange;
  final VoidCallback onClearStatus, onClearType, onClearPreset, onClearDate, onPickDate;
  final bool isDark;
  const _ActiveFilterBar({
    required this.statusFilter,
    required this.typeFilter,
    required this.presetPeriod,
    required this.dateRange,
    required this.onClearStatus,
    required this.onClearType,
    required this.onClearPreset,
    required this.onClearDate,
    required this.onPickDate,
    required this.isDark,
  });

  @override
  Widget build(BuildContext context) => SingleChildScrollView(
    scrollDirection: Axis.horizontal,
    padding: const EdgeInsets.fromLTRB(16, 0, 16, 8),
    child: Row(children: [
      if (presetPeriod != 'All')
        _Chip(label: 'Period: $presetPeriod', onRemove: onClearPreset),
      if (statusFilter != 'All')
        _Chip(label: 'Status: $statusFilter', onRemove: onClearStatus),
      if (typeFilter != 'All')
        _Chip(label: 'Type: $typeFilter', onRemove: onClearType),
      if (dateRange != null)
        _Chip(
          label: '${DateFormat('dd/MM').format(dateRange!.start)} – ${DateFormat('dd/MM').format(dateRange!.end)}',
          onRemove: onClearDate)
      else
        GestureDetector(
          onTap: onPickDate,
          child: Container(
            margin: const EdgeInsets.only(right: 8),
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
            decoration: BoxDecoration(
              border: Border.all(color: AppColors.primary.withValues(alpha: 0.4)),
              borderRadius: BorderRadius.circular(20)),
            child: const Row(children: [
              Icon(Icons.calendar_today_rounded, size: 12, color: AppColors.primary),
              SizedBox(width: 4),
              Text('Date Range', style: TextStyle(fontSize: 11, color: AppColors.primary, fontWeight: FontWeight.w600)),
            ]),
          ),
        ),
    ]),
  );
}

class _Chip extends StatelessWidget {
  final String label;
  final VoidCallback onRemove;
  const _Chip({required this.label, required this.onRemove});
  @override
  Widget build(BuildContext context) => Container(
    margin: const EdgeInsets.only(right: 8),
    padding: const EdgeInsets.fromLTRB(10, 4, 4, 4),
    decoration: BoxDecoration(
      color: AppColors.primary.withValues(alpha: 0.12),
      borderRadius: BorderRadius.circular(20),
      border: Border.all(color: AppColors.primary.withValues(alpha: 0.3)),
    ),
    child: Row(mainAxisSize: MainAxisSize.min, children: [
      Text(label, style: const TextStyle(fontSize: 11, color: AppColors.primary, fontWeight: FontWeight.w600)),
      const SizedBox(width: 4),
      GestureDetector(onTap: onRemove,
        child: const Icon(Icons.close_rounded, size: 14, color: AppColors.primary)),
    ]),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Empty State
// ─────────────────────────────────────────────────────────────────────────────
class _EmptyState extends StatelessWidget {
  final bool isDark, hasSearch;
  const _EmptyState({required this.isDark, required this.hasSearch});
  @override
  Widget build(BuildContext context) => Center(child: Column(
    mainAxisAlignment: MainAxisAlignment.center,
    children: [
      Icon(hasSearch ? Icons.search_off_rounded : Icons.inbox_rounded,
        size: 64, color: isDark ? Colors.white24 : Colors.grey.shade300),
      const SizedBox(height: 16),
      Text(hasSearch ? 'No results found' : 'No submissions yet',
        style: TextStyle(fontSize: 16, fontWeight: FontWeight.w600,
          color: isDark ? Colors.white38 : Colors.grey)),
      const SizedBox(height: 8),
      Text(
        hasSearch ? 'Try adjusting your search or filters' : 'Your work receipts will appear here',
        style: TextStyle(fontSize: 13, color: isDark ? Colors.white24 : Colors.grey.shade400),
        textAlign: TextAlign.center),
    ],
  ));
}
