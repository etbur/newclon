import 'package:flutter/material.dart';
import 'package:flutter/scheduler.dart';
import 'package:provider/provider.dart';
import 'package:fl_chart/fl_chart.dart';
import 'package:intl/intl.dart';
import 'package:flutter_animate/flutter_animate.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import '../services/pdf_service.dart';
import '../models/submission_model.dart';
import '../theme/app_colors.dart';
import '../widgets/language_button.dart';

// ─────────────────────────────────────────────────────────────────────────────
// ReportScreen  —  advanced analytics with group-by, chart toggle, filters
// ─────────────────────────────────────────────────────────────────────────────
class ReportScreen extends StatefulWidget {
  const ReportScreen({super.key});
  @override
  State<ReportScreen> createState() => _ReportScreenState();
}

class _ReportScreenState extends State<ReportScreen>
    with SingleTickerProviderStateMixin {
  final ApiService _api = ApiService();

  // ── Date range ──────────────────────────────────────────────────
  DateTime _startDate = DateTime.now().subtract(const Duration(days: 180));
  DateTime _endDate   = DateTime.now();

  // ── Group-by mode ───────────────────────────────────────────────
  // 'date' | 'kg' | 'money' | 'trip'
  String _groupBy = 'date';

  // ── Chart type ──────────────────────────────────────────────────
  bool _showLine = false;

  // ── Filters ─────────────────────────────────────────────────────
  String _statusFilter = 'All';
  String _typeFilter   = 'All';

  static const _statusOptions = ['All', 'Registered', 'Approved', 'Paid', 'Pending', 'Rejected'];
  static const _typeOptions   = ['All', 'Mahberat', 'Outsource', 'Private'];

  // ── Data ────────────────────────────────────────────────────────
  bool _isLoading = false;
  List<dynamic> _rawData = [];

  // ── Derived after filter ────────────────────────────────────────
  List<dynamic> _data        = [];
  double _totalKg            = 0;
  double _totalCost          = 0;
  double _avgKg              = 0;
  int    _completedCount     = 0;
  double _maxKg              = 0;
  double _minKg              = 0;
  double _avgCost            = 0;

  // ── Group-by summary rows ───────────────────────────────────────
  // Each element: { 'label': String, 'kg': double, 'cost': double, 'count': int }
  List<Map<String, dynamic>> _grouped = [];

  late TabController _tabCtrl;

  @override
  void initState() {
    super.initState();
    _tabCtrl = TabController(length: 3, vsync: this);
    _fetchReport();
  }

  @override
  void dispose() {
    _tabCtrl.dispose();
    super.dispose();
  }

  // ── Fetch ────────────────────────────────────────────────────────
  Future<void> _fetchReport() async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;
    setState(() => _isLoading = true);

    final startStr = DateFormat('yyyy-MM-dd').format(_startDate);
    final endStr   = DateFormat('yyyy-MM-dd').format(_endDate);

    final map = await _api.getReportData(user.id, startDate: startStr, endDate: endStr);
    final raw = map['data'] as List<dynamic>? ?? [];

    if (mounted) {
      setState(() { _rawData = raw; _isLoading = false; });
      _applyFilters();
    }
  }

  // ── Apply in-memory status / type filters ───────────────────────
  void _applyFilters() {
    List<dynamic> r = List.from(_rawData);

    if (_statusFilter != 'All') {
      r = r.where((d) => (d['status'] ?? '').toString().toLowerCase() ==
          _statusFilter.toLowerCase()).toList();
    }
    if (_typeFilter != 'All') {
      r = r.where((d) => (d['receiptType'] ?? d['receipt_type'] ?? 'Mahberat')
          .toString().toLowerCase() == _typeFilter.toLowerCase()).toList();
    }

    double tKg = 0, tCost = 0;
    int completed = 0;
    double maxKg = 0, minKg = double.infinity;

    for (final item in r) {
      final kg   = (item['kilogram'] as num?)?.toDouble() ?? 0.0;
      final cost = (item['total']    as num?)?.toDouble() ?? 0.0;
      tKg   += kg;
      tCost += cost;
      if (kg > maxKg) maxKg = kg;
      if (kg < minKg) minKg = kg;
      final s = item['status']?.toString().toLowerCase() ?? '';
      if (s == 'approved' || s == 'completed' || s == 'paid') completed++;
    }

    if (mounted) {
      setState(() {
        _data           = r;
        _totalKg        = tKg;
        _totalCost      = tCost;
        _completedCount = completed;
        _avgKg          = r.isNotEmpty ? tKg / r.length : 0;
        _maxKg          = maxKg;
        _minKg          = r.isNotEmpty ? minKg : 0;
        _avgCost        = r.isNotEmpty ? tCost / r.length : 0;
        _grouped        = _buildGrouped(r);
      });
    }
  }

  // ── Build grouped summary ────────────────────────────────────────
  List<Map<String, dynamic>> _buildGrouped(List<dynamic> data) {
    switch (_groupBy) {
      case 'kg':
        // Bucket by KG ranges: 0-50, 50-100, 100-200, 200+
        final buckets = <String, Map<String, dynamic>>{
          '0–50 KG':   {'label': '0–50 KG',   'kg': 0.0, 'cost': 0.0, 'count': 0},
          '50–100 KG': {'label': '50–100 KG', 'kg': 0.0, 'cost': 0.0, 'count': 0},
          '100–200 KG':{'label': '100–200 KG','kg': 0.0, 'cost': 0.0, 'count': 0},
          '200+ KG':   {'label': '200+ KG',   'kg': 0.0, 'cost': 0.0, 'count': 0},
        };
        for (final d in data) {
          final kg   = (d['kilogram'] as num?)?.toDouble() ?? 0.0;
          final cost = (d['total']    as num?)?.toDouble() ?? 0.0;
          final key  = kg < 50 ? '0–50 KG' : kg < 100 ? '50–100 KG' : kg < 200 ? '100–200 KG' : '200+ KG';
          buckets[key]!['kg']    = (buckets[key]!['kg']    as double) + kg;
          buckets[key]!['cost']  = (buckets[key]!['cost']  as double) + cost;
          buckets[key]!['count'] = (buckets[key]!['count'] as int)    + 1;
        }
        return buckets.values.where((b) => (b['count'] as int) > 0).toList();

      case 'trip':
        // Group by receipt type
        final map = <String, Map<String, dynamic>>{};
        for (final d in data) {
          final type = (d['receiptType'] ?? d['receipt_type'] ?? 'Mahberat').toString();
          map.putIfAbsent(type, () => {'label': type, 'kg': 0.0, 'cost': 0.0, 'count': 0});
          map[type]!['kg']    = (map[type]!['kg']    as double) + ((d['kilogram'] as num?)?.toDouble() ?? 0.0);
          map[type]!['cost']  = (map[type]!['cost']  as double) + ((d['total']    as num?)?.toDouble() ?? 0.0);
          map[type]!['count'] = (map[type]!['count'] as int)    + 1;
        }
        return map.values.toList();

      default: // 'date' — group by month
        final map = <String, Map<String, dynamic>>{};
        for (final d in data) {
          String monthKey = 'Unknown';
          try {
            final dt = DateTime.parse(d['date']?.toString() ?? '');
            monthKey = DateFormat('MMM yyyy').format(dt);
          } catch (_) {}
          map.putIfAbsent(monthKey, () => {'label': monthKey, 'kg': 0.0, 'cost': 0.0, 'count': 0});
          map[monthKey]!['kg']    = (map[monthKey]!['kg']    as double) + ((d['kilogram'] as num?)?.toDouble() ?? 0.0);
          map[monthKey]!['cost']  = (map[monthKey]!['cost']  as double) + ((d['total']    as num?)?.toDouble() ?? 0.0);
          map[monthKey]!['count'] = (map[monthKey]!['count'] as int)    + 1;
        }
        return map.values.toList();
    }
  }

  // ── Date picker ─────────────────────────────────────────────────
  Future<void> _selectDate(bool isStart) async {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final initial = isStart ? _startDate : _endDate;
    final picked = await showDatePicker(
      context: context,
      initialDate: initial,
      firstDate: DateTime(2020),
      lastDate: DateTime.now().add(const Duration(days: 365)),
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
    if (picked != null) {
      SchedulerBinding.instance.addPostFrameCallback((_) {
        if (!mounted) return;
        setState(() => isStart ? _startDate = picked : _endDate = picked);
        _fetchReport();
      });
    }
  }

  // ── PDF export ──────────────────────────────────────────────────
  void _exportPdf() async {
    final user = Provider.of<AuthService>(context, listen: false).currentUser;
    if (user == null) return;

    final list = _data.map((item) => SubmissionModel(
      id: 0, userId: user.id, role: user.role,
      weredaId: 0, weredaName: item['weredaName'] ?? '',
      mahberatId: 0, mahberatName: item['mahberatName'] ?? '',
      kilogram: (item['kilogram'] as num?)?.toDouble() ?? 0.0,
      rate: 0.0,
      total: (item['total'] as num?)?.toDouble() ?? 0.0,
      date: item['date']?.toString().split('T')[0] ?? '',
      time: '',
      status: item['status'] ?? 'Pending',
      notes: '',
    )).toList();

    await PdfService().generateAndPrintHistoryPdf(list, user.name);
  }

  // ── Chart data helpers ───────────────────────────────────────────
  double _getMaxY() {
    double mx = 10;
    for (final d in _data) {
      final kg = (d['kilogram'] as num?)?.toDouble() ?? 0.0;
      if (kg > mx) mx = kg;
    }
    return mx * 1.2;
  }

  List<BarChartGroupData> _getBarGroups(bool isDark) {
    return List.generate(_data.length, (i) {
      final kg = (_data[i]['kilogram'] as num?)?.toDouble() ?? 0.0;
      return BarChartGroupData(x: i, barRods: [
        BarChartRodData(
          toY: kg,
          gradient: const LinearGradient(
            colors: [AppColors.primary, AppColors.secondary],
            begin: Alignment.bottomCenter,
            end: Alignment.topCenter,
          ),
          width: _data.length > 20 ? 6 : 14,
          borderRadius: const BorderRadius.vertical(top: Radius.circular(6)),
        ),
      ]);
    });
  }

  List<FlSpot> _getLineSpots() => List.generate(_data.length, (i) {
    final kg = (_data[i]['kilogram'] as num?)?.toDouble() ?? 0.0;
    return FlSpot(i.toDouble(), kg);
  });

  String _dateLabel(int idx) {
    if (idx < 0 || idx >= _data.length) return '';
    try {
      return DateFormat('MM/dd').format(DateTime.parse(_data[idx]['date']?.toString() ?? ''));
    } catch (_) { return ''; }
  }

  // ─────────────────────────────────────────────────────────────────
  // BUILD
  // ─────────────────────────────────────────────────────────────────
  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final cardBg = isDark
        ? Colors.black.withValues(alpha: 0.4)
        : Colors.white.withValues(alpha: 0.8);
    final shadow = isDark ? Colors.black26 : AppColors.shadow;

    return Scaffold(
      backgroundColor: Colors.transparent,
      appBar: AppBar(
        title: const Text('Analytics Report', style: TextStyle(fontWeight: FontWeight.bold)),
        backgroundColor: Colors.transparent,
        elevation: 0,
        actions: [
          LanguageButton(isDark: isDark),
          IconButton(
            icon: const Icon(Icons.picture_as_pdf, color: AppColors.primary),
            onPressed: _data.isEmpty ? null : _exportPdf,
            tooltip: 'Export PDF',
          ),
        ],
        bottom: TabBar(
          controller: _tabCtrl,
          labelColor: AppColors.primary,
          unselectedLabelColor: Colors.grey,
          indicatorColor: AppColors.primary,
          tabs: const [
            Tab(text: 'Overview'),
            Tab(text: 'Chart'),
            Tab(text: 'Breakdown'),
          ],
        ),
      ),
      body: _isLoading
          ? const Center(child: CircularProgressIndicator())
          : TabBarView(
              controller: _tabCtrl,
              children: [
                _OverviewTab(
                  startDate: _startDate, endDate: _endDate,
                  onSelectStart: () => _selectDate(true),
                  onSelectEnd:   () => _selectDate(false),
                  statusFilter: _statusFilter, typeFilter: _typeFilter,
                  statusOptions: _statusOptions, typeOptions: _typeOptions,
                  onStatusChanged: (v) { setState(() => _statusFilter = v); _applyFilters(); },
                  onTypeChanged:   (v) { setState(() => _typeFilter   = v); _applyFilters(); },
                  totalKg: _totalKg, totalCost: _totalCost,
                  avgKg: _avgKg, avgCost: _avgCost,
                  maxKg: _maxKg, minKg: _minKg,
                  completedCount: _completedCount, totalCount: _data.length,
                  isDark: isDark, cardBg: cardBg, shadow: shadow,
                ),
                _ChartTab(
                  data: _data, showLine: _showLine,
                  onToggleChart: (v) => setState(() => _showLine = v),
                  barGroups: _getBarGroups(isDark),
                  lineSpots: _getLineSpots(),
                  maxY: _getMaxY(),
                  dateLabel: _dateLabel,
                  isDark: isDark, cardBg: cardBg, shadow: shadow,
                ),
                _BreakdownTab(
                  groupBy: _groupBy,
                  onGroupByChanged: (v) { setState(() => _groupBy = v); _applyFilters(); },
                  grouped: _grouped,
                  rawData: _data,
                  isDark: isDark, cardBg: cardBg,
                ),
              ],
            ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Tab 1 — Overview
// ─────────────────────────────────────────────────────────────────────────────
class _OverviewTab extends StatelessWidget {
  final DateTime startDate, endDate;
  final VoidCallback onSelectStart, onSelectEnd;
  final String statusFilter, typeFilter;
  final List<String> statusOptions, typeOptions;
  final void Function(String) onStatusChanged, onTypeChanged;
  final double totalKg, totalCost, avgKg, avgCost, maxKg, minKg;
  final int completedCount, totalCount;
  final bool isDark;
  final Color cardBg;
  final Color shadow;

  const _OverviewTab({
    required this.startDate, required this.endDate,
    required this.onSelectStart, required this.onSelectEnd,
    required this.statusFilter, required this.typeFilter,
    required this.statusOptions, required this.typeOptions,
    required this.onStatusChanged, required this.onTypeChanged,
    required this.totalKg, required this.totalCost,
    required this.avgKg, required this.avgCost,
    required this.maxKg, required this.minKg,
    required this.completedCount, required this.totalCount,
    required this.isDark, required this.cardBg, required this.shadow,
  });

  @override
  Widget build(BuildContext context) {
    return SingleChildScrollView(
      padding: const EdgeInsets.fromLTRB(16, 16, 16, 100),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [

        // ── Date range card ─────────────────────────────────────────
        _Card(color: cardBg, shadow: shadow, isDark: isDark, child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            _CardLabel('Date Range', isDark),
            const SizedBox(height: 12),
            Row(children: [
              Expanded(child: _DateBtn(label: DateFormat('MMM dd, yyyy').format(startDate), onTap: onSelectStart)),
              Padding(padding: const EdgeInsets.symmetric(horizontal: 8), child: Text('to', style: TextStyle(color: Colors.grey[500]))),
              Expanded(child: _DateBtn(label: DateFormat('MMM dd, yyyy').format(endDate), onTap: onSelectEnd)),
            ]),
          ],
        )).animate().fadeIn(duration: 300.ms).slideY(begin: -0.1),

        const SizedBox(height: 12),

        // ── Filter row ──────────────────────────────────────────────
        _Card(color: cardBg, shadow: shadow, isDark: isDark, child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            _CardLabel('Filters', isDark),
            const SizedBox(height: 12),
            Row(children: [
              Expanded(child: _DropFilter(
                label: 'Status', value: statusFilter,
                options: statusOptions, isDark: isDark,
                onChanged: onStatusChanged,
              )),
              const SizedBox(width: 12),
              Expanded(child: _DropFilter(
                label: 'Type', value: typeFilter,
                options: typeOptions, isDark: isDark,
                onChanged: onTypeChanged,
              )),
            ]),
          ],
        )).animate().fadeIn(delay: 80.ms),

        const SizedBox(height: 16),

        // ── Primary metric cards ────────────────────────────────────
        Row(children: [
          Expanded(child: _BigMetric(
            label: 'Total Weight', value: '${totalKg.toStringAsFixed(1)} KG',
            icon: Icons.scale_rounded, color: Colors.blue, isDark: isDark,
          )),
          const SizedBox(width: 12),
          Expanded(child: _BigMetric(
            label: 'Completed Trips', value: '$completedCount',
            icon: Icons.verified_rounded, color: Colors.green, isDark: isDark,
          )),
        ]).animate().fadeIn(delay: 150.ms).slideY(begin: 0.1),

        const SizedBox(height: 12),

        Row(children: [
          Expanded(child: _BigMetric(
            label: 'Avg KG / Trip', value: '${avgKg.toStringAsFixed(1)} KG',
            icon: Icons.assessment_rounded, color: Colors.orange, isDark: isDark,
          )),
          const SizedBox(width: 12),
          Expanded(child: _BigMetric(
            label: 'Total Records', value: '$totalCount',
            icon: Icons.receipt_long_rounded, color: Colors.purple, isDark: isDark,
          )),
        ]).animate().fadeIn(delay: 200.ms).slideY(begin: 0.1),

        const SizedBox(height: 12),

        Row(children: [
          Expanded(child: _BigMetric(
            label: 'Max Single KG', value: '${maxKg.toStringAsFixed(1)} KG',
            icon: Icons.arrow_upward_rounded, color: Colors.teal, isDark: isDark,
          )),
          const SizedBox(width: 12),
          Expanded(child: _BigMetric(
            label: 'Min Single KG', value: '${minKg.toStringAsFixed(1)} KG',
            icon: Icons.arrow_downward_rounded, color: Colors.pink, isDark: isDark,
          )),
        ]).animate().fadeIn(delay: 250.ms).slideY(begin: 0.1),

        // ── Completion rate bar ─────────────────────────────────────
        if (totalCount > 0) ...[
          const SizedBox(height: 16),
          _CompletionBar(completed: completedCount, total: totalCount, isDark: isDark)
              .animate().fadeIn(delay: 350.ms),
        ],
      ]),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Tab 2 — Chart
// ─────────────────────────────────────────────────────────────────────────────
class _ChartTab extends StatelessWidget {
  final List<dynamic> data;
  final bool showLine;
  final void Function(bool) onToggleChart;
  final List<BarChartGroupData> barGroups;
  final List<FlSpot> lineSpots;
  final double maxY;
  final String Function(int) dateLabel;
  final bool isDark;
  final Color cardBg, shadow;

  const _ChartTab({
    required this.data, required this.showLine,
    required this.onToggleChart, required this.barGroups,
    required this.lineSpots, required this.maxY,
    required this.dateLabel,
    required this.isDark, required this.cardBg, required this.shadow,
  });

  @override
  Widget build(BuildContext context) {
    return SingleChildScrollView(
      padding: const EdgeInsets.fromLTRB(16, 16, 16, 100),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [

        // ── Chart type toggle ───────────────────────────────────────
        Row(children: [
          const Text('Weight Trends', style: TextStyle(fontSize: 18, fontWeight: FontWeight.bold)),
          const Spacer(),
          _ChartToggle(showLine: showLine, onToggle: onToggleChart, isDark: isDark),
        ]).animate().fadeIn(duration: 250.ms),
        const SizedBox(height: 12),

        // ── Chart card ──────────────────────────────────────────────
        Container(
          height: 280,
          padding: const EdgeInsets.fromLTRB(8, 20, 16, 8),
          decoration: BoxDecoration(
            color: cardBg,
            borderRadius: BorderRadius.circular(20),
            border: Border.all(color: isDark ? Colors.white10 : Colors.white.withValues(alpha: 0.5)),
            boxShadow: [BoxShadow(color: shadow, blurRadius: 10)],
          ),
          child: data.isEmpty
              ? const Center(child: Text('No data for selected range'))
              : showLine ? _LineChart(spots: lineSpots, maxY: maxY, dateLabel: dateLabel, isDark: isDark)
                         : _BarChart(groups: barGroups, maxY: maxY, dateLabel: dateLabel, isDark: isDark),
        ).animate().fadeIn(delay: 100.ms).scale(curve: Curves.easeOutBack),

        const SizedBox(height: 24),

        // ── Daily data table ────────────────────────────────────────
        if (data.isNotEmpty) ...[
          const Text('Daily Records', style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold))
              .animate().fadeIn(delay: 200.ms),
          const SizedBox(height: 10),
          Card(
            elevation: 1,
            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
            color: isDark ? const Color(0xFF1E1E1E) : Colors.white,
            child: SingleChildScrollView(
              scrollDirection: Axis.horizontal,
              child: DataTable(
                columnSpacing: 16,
                horizontalMargin: 12,
                headingRowColor: WidgetStateProperty.all(
                  isDark ? Colors.white.withValues(alpha: 0.04) : AppColors.primaryLight,
                ),
                columns: const [
                  DataColumn(label: Text('Date',   style: TextStyle(fontWeight: FontWeight.bold, fontSize: 12))),
                  DataColumn(label: Text('KG',     style: TextStyle(fontWeight: FontWeight.bold, fontSize: 12))),
                  DataColumn(label: Text('Type',   style: TextStyle(fontWeight: FontWeight.bold, fontSize: 12))),
                  DataColumn(label: Text('Status', style: TextStyle(fontWeight: FontWeight.bold, fontSize: 12))),
                ],
                rows: data.map((item) {
                  String dStr = '';
                  try { dStr = DateFormat('dd MMM').format(DateTime.parse(item['date']?.toString() ?? '')); }
                  catch (_) { dStr = item['date']?.toString().split('T')[0] ?? ''; }
                  final kg   = (item['kilogram'] as num?)?.toDouble() ?? 0.0;
                  final st   = item['status']?.toString() ?? 'Pending';
                  final type = (item['receiptType'] ?? item['receipt_type'] ?? 'Mahberat').toString();
                  final stColor = _statusColor(st);
                  return DataRow(cells: [
                    DataCell(Text(dStr, style: const TextStyle(fontSize: 12))),
                    DataCell(Text('${kg.toStringAsFixed(1)} kg', style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600, color: Colors.blue))),
                    DataCell(Text(type, style: const TextStyle(fontSize: 11))),
                    DataCell(_StatusPill(status: st, color: stColor)),
                  ]);
                }).toList(),
              ),
            ),
          ).animate().fadeIn(delay: 250.ms),
        ],
      ]),
    );
  }

  Color _statusColor(String s) {
    switch (s.toLowerCase()) {
      case 'approved': case 'paid': return Colors.green;
      case 'rejected':              return Colors.red;
      case 'pending':               return Colors.orange;
      default:                      return Colors.blue;
    }
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Tab 3 — Breakdown
// ─────────────────────────────────────────────────────────────────────────────
class _BreakdownTab extends StatelessWidget {
  final String groupBy;
  final void Function(String) onGroupByChanged;
  final List<Map<String, dynamic>> grouped;
  final List<dynamic> rawData;
  final bool isDark;
  final Color cardBg;

  const _BreakdownTab({
    required this.groupBy, required this.onGroupByChanged,
    required this.grouped, required this.rawData,
    required this.isDark, required this.cardBg,
  });

  static const _groupOptions = [
    (value: 'date',  label: 'By Month',  icon: Icons.calendar_month_rounded),
    (value: 'kg',    label: 'By KG',     icon: Icons.scale_rounded),
    (value: 'trip',  label: 'By Trip Type', icon: Icons.local_shipping_rounded),
  ];

  @override
  Widget build(BuildContext context) {
    return SingleChildScrollView(
      padding: const EdgeInsets.fromLTRB(16, 16, 16, 100),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [

        // ── Group-by selector ───────────────────────────────────────
        const Text('Group By', style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold))
            .animate().fadeIn(duration: 250.ms),
        const SizedBox(height: 10),
        SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          child: Row(children: _groupOptions.map((o) {
            final sel = groupBy == o.value;
            return GestureDetector(
              onTap: () => onGroupByChanged(o.value),
              child: AnimatedContainer(
                duration: const Duration(milliseconds: 200),
                margin: const EdgeInsets.only(right: 10),
                padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
                decoration: BoxDecoration(
                  color: sel ? AppColors.primary : (isDark ? AppColors.darkCard : Colors.white),
                  borderRadius: BorderRadius.circular(20),
                  border: Border.all(color: sel ? AppColors.primary : (isDark ? AppColors.darkBorder : Colors.grey.shade300)),
                  boxShadow: sel ? [BoxShadow(color: AppColors.primary.withValues(alpha: 0.3), blurRadius: 8, offset: const Offset(0, 3))] : [],
                ),
                child: Row(mainAxisSize: MainAxisSize.min, children: [
                  Icon(o.icon, size: 14, color: sel ? Colors.white : Colors.grey),
                  const SizedBox(width: 6),
                  Text(o.label, style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700,
                    color: sel ? Colors.white : (isDark ? Colors.white70 : Colors.grey[700]))),
                ]),
              ),
            );
          }).toList()),
        ).animate().fadeIn(delay: 80.ms),

        const SizedBox(height: 20),

        // ── Grouped cards ───────────────────────────────────────────
        if (grouped.isEmpty)
          const Center(child: Padding(
            padding: EdgeInsets.only(top: 40),
            child: Text('No data to display', style: TextStyle(color: Colors.grey)),
          ))
        else
          ...List.generate(grouped.length, (i) {
            final g = grouped[i];
            final kg    = (g['kg']    as double);
            final cost  = (g['cost']  as double);
            final count = (g['count'] as int);
            final label = g['label'] as String;

            // Progress ratio vs max in group
            final maxKg = grouped.fold(0.0, (mx, x) => (x['kg'] as double) > mx ? (x['kg'] as double) : mx);
            final ratio = maxKg > 0 ? kg / maxKg : 0.0;

            return Container(
              margin: const EdgeInsets.only(bottom: 12),
              padding: const EdgeInsets.all(16),
              decoration: BoxDecoration(
                color: isDark ? AppColors.darkCard : Colors.white,
                borderRadius: BorderRadius.circular(16),
                border: Border.all(color: isDark ? AppColors.darkBorder : Colors.grey.shade100),
                boxShadow: isDark ? [] : [
                  BoxShadow(color: Colors.black.withValues(alpha: 0.04), blurRadius: 8, offset: const Offset(0, 2))],
              ),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(children: [
                  Expanded(child: Text(label,
                    style: TextStyle(fontSize: 14, fontWeight: FontWeight.w700,
                      color: isDark ? Colors.white : AppColors.textPrimary))),
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                    decoration: BoxDecoration(color: AppColors.primary.withValues(alpha: 0.1), borderRadius: BorderRadius.circular(10)),
                    child: Text('$count trips', style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: AppColors.primary)),
                  ),
                ]),
                const SizedBox(height: 10),
                Row(children: [
                  _MiniStat('${kg.toStringAsFixed(1)} KG', Icons.scale_rounded, Colors.blue),
                  const SizedBox(width: 20),
                  _MiniStat('Avg: ${(count > 0 ? kg / count : 0).toStringAsFixed(1)} KG', Icons.analytics_rounded, Colors.orange),
                ]),
                const SizedBox(height: 8),
                // KG progress bar
                ClipRRect(
                  borderRadius: BorderRadius.circular(6),
                  child: LinearProgressIndicator(
                    value: ratio.clamp(0.0, 1.0),
                    minHeight: 6,
                    backgroundColor: isDark ? Colors.white10 : Colors.grey.shade100,
                    valueColor: AlwaysStoppedAnimation<Color>(
                      Color.lerp(Colors.blue, AppColors.primary, ratio) ?? AppColors.primary),
                  ),
                ),
              ]),
            ).animate().fadeIn(delay: Duration(milliseconds: (i * 60).clamp(0, 400))).slideY(begin: 0.06);
          }),

        // ── Wereda breakdown table ──────────────────────────────────
        if (rawData.isNotEmpty) ...[
          const SizedBox(height: 24),
          const Text('Per Wereda Summary', style: TextStyle(fontSize: 16, fontWeight: FontWeight.bold))
              .animate().fadeIn(delay: 200.ms),
          const SizedBox(height: 10),
          _WeredaTable(rawData: rawData, isDark: isDark),
        ],
      ]),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Wereda summary table
// ─────────────────────────────────────────────────────────────────────────────
class _WeredaTable extends StatelessWidget {
  final List<dynamic> rawData;
  final bool isDark;
  const _WeredaTable({required this.rawData, required this.isDark});

  @override
  Widget build(BuildContext context) {
    // Aggregate by weredaName
    final map = <String, Map<String, dynamic>>{};
    for (final d in rawData) {
      final w = (d['weredaName'] ?? d['wereda_name'] ?? 'Unknown').toString();
      map.putIfAbsent(w, () => {'wereda': w, 'kg': 0.0, 'cost': 0.0, 'count': 0});
      map[w]!['kg']    = (map[w]!['kg']    as double) + ((d['kilogram'] as num?)?.toDouble() ?? 0.0);
      map[w]!['cost']  = (map[w]!['cost']  as double) + ((d['total']    as num?)?.toDouble() ?? 0.0);
      map[w]!['count'] = (map[w]!['count'] as int)    + 1;
    }
    final rows = map.values.toList()
      ..sort((a, b) => (b['kg'] as double).compareTo(a['kg'] as double));

    return Card(
      elevation: 1,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
      color: isDark ? const Color(0xFF1E1E1E) : Colors.white,
      child: SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: DataTable(
          columnSpacing: 16,
          horizontalMargin: 12,
          headingRowColor: WidgetStateProperty.all(
            isDark ? Colors.white.withValues(alpha: 0.04) : AppColors.primaryLight,
          ),
          columns: const [
            DataColumn(label: Text('Wereda',  style: TextStyle(fontWeight: FontWeight.bold, fontSize: 12))),
            DataColumn(label: Text('Trips',   style: TextStyle(fontWeight: FontWeight.bold, fontSize: 12))),
            DataColumn(label: Text('Total KG',style: TextStyle(fontWeight: FontWeight.bold, fontSize: 12))),
            DataColumn(label: Text('Avg KG',  style: TextStyle(fontWeight: FontWeight.bold, fontSize: 12))),
          ],
          rows: rows.map((r) {
            final kg    = r['kg']    as double;
            final count = r['count'] as int;
            return DataRow(cells: [
              DataCell(Text(r['wereda'].toString(), style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600))),
              DataCell(Text('$count', style: const TextStyle(fontSize: 12))),
              DataCell(Text(kg.toStringAsFixed(1), style: const TextStyle(fontSize: 12, color: Colors.blue, fontWeight: FontWeight.w700))),
              DataCell(Text((count > 0 ? kg / count : 0).toStringAsFixed(1), style: const TextStyle(fontSize: 12))),
            ]);
          }).toList(),
        ),
      ),
    ).animate().fadeIn(delay: 250.ms);
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Bar / Line chart widgets
// ─────────────────────────────────────────────────────────────────────────────
class _BarChart extends StatelessWidget {
  final List<BarChartGroupData> groups;
  final double maxY;
  final String Function(int) dateLabel;
  final bool isDark;
  const _BarChart({required this.groups, required this.maxY, required this.dateLabel, required this.isDark});

  @override
  Widget build(BuildContext context) => BarChart(BarChartData(
    alignment: BarChartAlignment.spaceAround,
    maxY: maxY,
    barTouchData: BarTouchData(
      touchTooltipData: BarTouchTooltipData(
        getTooltipColor: (_) => isDark ? const Color(0xFF333333) : Colors.blueGrey,
        getTooltipItem: (_, _, rod, _) => BarTooltipItem(
          '${rod.toY.toStringAsFixed(1)} kg',
          const TextStyle(color: Colors.white, fontWeight: FontWeight.bold)),
      ),
    ),
    gridData: FlGridData(
      show: true, drawVerticalLine: false,
      getDrawingHorizontalLine: (_) => FlLine(
        color: isDark ? Colors.white10 : Colors.black12, strokeWidth: 1),
    ),
    titlesData: _titlesData(isDark, dateLabel),
    borderData: FlBorderData(show: false),
    barGroups: groups,
  ));
}

class _LineChart extends StatelessWidget {
  final List<FlSpot> spots;
  final double maxY;
  final String Function(int) dateLabel;
  final bool isDark;
  const _LineChart({required this.spots, required this.maxY, required this.dateLabel, required this.isDark});

  @override
  Widget build(BuildContext context) => LineChart(LineChartData(
    minY: 0, maxY: maxY,
    lineTouchData: LineTouchData(
      touchTooltipData: LineTouchTooltipData(
        getTooltipColor: (_) => isDark ? const Color(0xFF333333) : Colors.blueGrey,
        getTooltipItems: (spots) => spots.map((s) => LineTooltipItem(
          '${s.y.toStringAsFixed(1)} kg',
          const TextStyle(color: Colors.white, fontWeight: FontWeight.bold))).toList(),
      ),
    ),
    gridData: FlGridData(
      show: true, drawVerticalLine: false,
      getDrawingHorizontalLine: (_) => FlLine(
        color: isDark ? Colors.white10 : Colors.black12, strokeWidth: 1),
    ),
    titlesData: _titlesData(isDark, dateLabel),
    borderData: FlBorderData(show: false),
    lineBarsData: [
      LineChartBarData(
        spots: spots,
        isCurved: true,
        gradient: const LinearGradient(colors: [AppColors.primary, AppColors.secondary]),
        barWidth: 3,
        belowBarData: BarAreaData(
          show: true,
          gradient: LinearGradient(
            colors: [AppColors.primary.withValues(alpha: 0.25), Colors.transparent],
            begin: Alignment.topCenter, end: Alignment.bottomCenter,
          ),
        ),
        dotData: FlDotData(
          show: true,
          getDotPainter: (_, _, _, _) => FlDotCirclePainter(
            radius: 3, color: AppColors.primary,
            strokeColor: Colors.white, strokeWidth: 1.5),
        ),
      ),
    ],
  ));
}

FlTitlesData _titlesData(bool isDark, String Function(int) dateLabel) => FlTitlesData(
  show: true,
  topTitles:   AxisTitles(sideTitles: SideTitles(showTitles: false)),
  rightTitles: AxisTitles(sideTitles: SideTitles(showTitles: false)),
  leftTitles: AxisTitles(sideTitles: SideTitles(
    showTitles: true, reservedSize: 40,
    getTitlesWidget: (v, _) => Text('${v.toInt()}',
      style: TextStyle(color: isDark ? Colors.grey[400] : Colors.grey[600], fontSize: 10)),
  )),
  bottomTitles: AxisTitles(sideTitles: SideTitles(
    showTitles: true,
    getTitlesWidget: (v, _) {
      final lbl = dateLabel(v.toInt());
      return Padding(
        padding: const EdgeInsets.only(top: 4),
        child: Text(lbl, style: TextStyle(
          color: isDark ? Colors.grey[400] : Colors.grey[600], fontSize: 9, fontWeight: FontWeight.w500)),
      );
    },
  )),
);

// ─────────────────────────────────────────────────────────────────────────────
// Small reusable building blocks
// ─────────────────────────────────────────────────────────────────────────────
class _Card extends StatelessWidget {
  final Widget child;
  final Color color, shadow;
  final bool isDark;
  const _Card({required this.child, required this.color, required this.shadow, required this.isDark});
  @override
  Widget build(BuildContext context) => Container(
    width: double.infinity,
    padding: const EdgeInsets.all(16),
    decoration: BoxDecoration(
      color: color,
      borderRadius: BorderRadius.circular(20),
      border: Border.all(color: isDark ? Colors.white10 : Colors.white.withValues(alpha: 0.5)),
      boxShadow: [BoxShadow(color: shadow, blurRadius: 10, offset: const Offset(0, 4))],
    ),
    child: child,
  );
}

class _CardLabel extends StatelessWidget {
  final String text;
  final bool isDark;
  const _CardLabel(this.text, this.isDark);
  @override
  Widget build(BuildContext context) => Text(text,
    style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700,
      color: isDark ? Colors.white60 : AppColors.textSecondary));
}

class _DateBtn extends StatelessWidget {
  final String label;
  final VoidCallback onTap;
  const _DateBtn({required this.label, required this.onTap});
  @override
  Widget build(BuildContext context) => OutlinedButton.icon(
    onPressed: onTap,
    icon: const Icon(Icons.date_range, size: 14),
    label: Text(label, style: const TextStyle(fontSize: 12)),
    style: OutlinedButton.styleFrom(
      padding: const EdgeInsets.symmetric(vertical: 10),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
    ),
  );
}

class _DropFilter extends StatelessWidget {
  final String label, value;
  final List<String> options;
  final bool isDark;
  final void Function(String) onChanged;
  const _DropFilter({required this.label, required this.value,
    required this.options, required this.isDark, required this.onChanged});
  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.start,
    children: [
      Text(label, style: const TextStyle(fontSize: 11, color: Colors.grey, fontWeight: FontWeight.w600)),
      const SizedBox(height: 6),
      Container(
        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 2),
        decoration: BoxDecoration(
          color: isDark ? AppColors.darkCard : Colors.white,
          borderRadius: BorderRadius.circular(10),
          border: Border.all(color: isDark ? AppColors.darkBorder : Colors.grey.shade300),
        ),
        child: DropdownButtonHideUnderline(
          child: DropdownButton<String>(
            value: value,
            isExpanded: true,
            isDense: true,
            style: TextStyle(fontSize: 13, fontWeight: FontWeight.w600,
              color: isDark ? Colors.white : AppColors.textPrimary),
            dropdownColor: isDark ? AppColors.darkSurface : Colors.white,
            items: options.map((o) => DropdownMenuItem(value: o, child: Text(o))).toList(),
            onChanged: (v) => v != null ? onChanged(v) : null,
          ),
        ),
      ),
    ],
  );
}

class _BigMetric extends StatelessWidget {
  final String label, value;
  final IconData icon;
  final Color color;
  final bool isDark;
  const _BigMetric({required this.label, required this.value,
    required this.icon, required this.color, required this.isDark});
  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(14),
    decoration: BoxDecoration(
      color: color.withValues(alpha: 0.08),
      borderRadius: BorderRadius.circular(16),
      border: Border.all(color: color.withValues(alpha: 0.2)),
    ),
    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
        Text(label, style: const TextStyle(fontSize: 11, color: Colors.grey, fontWeight: FontWeight.w500)),
        Icon(icon, size: 18, color: color),
      ]),
      const SizedBox(height: 8),
      Text(value, style: TextStyle(fontSize: 16, fontWeight: FontWeight.w800, color: color),
        overflow: TextOverflow.ellipsis),
    ]),
  );
}

class _CompletionBar extends StatelessWidget {
  final int completed, total;
  final bool isDark;
  const _CompletionBar({required this.completed, required this.total, required this.isDark});
  @override
  Widget build(BuildContext context) {
    final pct = total > 0 ? completed / total : 0.0;
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: isDark ? AppColors.darkCard : Colors.white,
        borderRadius: BorderRadius.circular(16),
        border: Border.all(color: isDark ? AppColors.darkBorder : Colors.grey.shade100),
      ),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
          const Text('Completion Rate', style: TextStyle(fontSize: 13, fontWeight: FontWeight.w700)),
          Text('${(pct * 100).toStringAsFixed(0)}%',
            style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w800, color: AppColors.primary)),
        ]),
        const SizedBox(height: 10),
        ClipRRect(
          borderRadius: BorderRadius.circular(8),
          child: LinearProgressIndicator(
            value: pct.clamp(0.0, 1.0),
            minHeight: 10,
            backgroundColor: isDark ? Colors.white10 : Colors.grey.shade100,
            valueColor: const AlwaysStoppedAnimation<Color>(AppColors.primary),
          ),
        ),
        const SizedBox(height: 8),
        Text('$completed of $total trips completed',
          style: const TextStyle(fontSize: 11, color: Colors.grey)),
      ]),
    );
  }
}

class _ChartToggle extends StatelessWidget {
  final bool showLine;
  final void Function(bool) onToggle;
  final bool isDark;
  const _ChartToggle({required this.showLine, required this.onToggle, required this.isDark});
  @override
  Widget build(BuildContext context) => Container(
    decoration: BoxDecoration(
      color: isDark ? AppColors.darkCard : Colors.grey.shade100,
      borderRadius: BorderRadius.circular(10),
    ),
    child: Row(mainAxisSize: MainAxisSize.min, children: [
      _ToggleBtn(label: 'Bar',  icon: Icons.bar_chart_rounded,  active: !showLine, isDark: isDark, onTap: () => onToggle(false)),
      _ToggleBtn(label: 'Line', icon: Icons.show_chart_rounded, active: showLine,  isDark: isDark, onTap: () => onToggle(true)),
    ]),
  );
}

class _ToggleBtn extends StatelessWidget {
  final String label;
  final IconData icon;
  final bool active, isDark;
  final VoidCallback onTap;
  const _ToggleBtn({required this.label, required this.icon,
    required this.active, required this.isDark, required this.onTap});
  @override
  Widget build(BuildContext context) => GestureDetector(
    onTap: onTap,
    child: AnimatedContainer(
      duration: const Duration(milliseconds: 180),
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
      decoration: BoxDecoration(
        color: active ? AppColors.primary : Colors.transparent,
        borderRadius: BorderRadius.circular(10),
      ),
      child: Row(mainAxisSize: MainAxisSize.min, children: [
        Icon(icon, size: 14, color: active ? Colors.white : Colors.grey),
        const SizedBox(width: 4),
        Text(label, style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700,
          color: active ? Colors.white : Colors.grey)),
      ]),
    ),
  );
}

class _MiniStat extends StatelessWidget {
  final String label;
  final IconData icon;
  final Color color;
  const _MiniStat(this.label, this.icon, this.color);
  @override
  Widget build(BuildContext context) => Row(mainAxisSize: MainAxisSize.min, children: [
    Icon(icon, size: 13, color: color),
    const SizedBox(width: 4),
    Text(label, style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: color)),
  ]);
}

class _StatusPill extends StatelessWidget {
  final String status;
  final Color color;
  const _StatusPill({required this.status, required this.color});
  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
    decoration: BoxDecoration(
      color: color.withValues(alpha: 0.1),
      borderRadius: BorderRadius.circular(8),
      border: Border.all(color: color.withValues(alpha: 0.4)),
    ),
    child: Text(status, style: TextStyle(fontSize: 10, fontWeight: FontWeight.w700, color: color)),
  );
}
