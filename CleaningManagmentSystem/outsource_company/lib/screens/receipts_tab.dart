import 'package:flutter/material.dart';
import '../models/outsource_receipt_model.dart';
import '../services/pdf_service.dart';
import '../theme/app_theme.dart';
import '../widgets/receipt_detail_sheet.dart';
import '../widgets/receipt_photo_thumb.dart';

class ReceiptsTab extends StatefulWidget {
  final List<OutsourceReceipt> receipts;
  final Future<void> Function() onRefresh;

  const ReceiptsTab({
    super.key,
    required this.receipts,
    required this.onRefresh,
  });

  @override
  State<ReceiptsTab> createState() => _ReceiptsTabState();
}

class _ReceiptsTabState extends State<ReceiptsTab> {
  String _filter = 'All';
  String _search = '';
  bool _tableView = true;
  DateTime? _fromDate;
  DateTime? _toDate;

  DateTime? _parseReceiptDate(String raw) {
    final trimmed = raw.trim().split(' ').first;
    if (trimmed.isEmpty) return null;
    final iso = DateTime.tryParse(trimmed);
    if (iso != null) return DateTime(iso.year, iso.month, iso.day);
    final slash = trimmed.split('/');
    if (slash.length == 3) {
      final d = int.tryParse(slash[0]);
      final m = int.tryParse(slash[1]);
      final y = int.tryParse(slash[2]);
      if (d != null && m != null && y != null) {
        return DateTime(y, m, d);
      }
    }
    return null;
  }

  String _fmtShort(DateTime d) =>
      '${d.day.toString().padLeft(2, '0')}/${d.month.toString().padLeft(2, '0')}/${d.year}';

  Future<void> _pickSingleDate({required bool isFrom}) async {
    final now = DateTime.now();
    final initial = isFrom ? (_fromDate ?? _toDate ?? now) : (_toDate ?? _fromDate ?? now);
    final picked = await showDatePicker(
      context: context,
      initialDate: initial,
      firstDate: DateTime(2020),
      lastDate: DateTime(now.year + 2),
    );
    if (picked == null || !mounted) return;
    final day = DateTime(picked.year, picked.month, picked.day);
    setState(() {
      if (isFrom) {
        _fromDate = day;
        if (_toDate != null && _toDate!.isBefore(day)) _toDate = day;
      } else {
        _toDate = day;
        if (_fromDate != null && _fromDate!.isAfter(day)) _fromDate = day;
      }
    });
  }

  Future<void> _pickRange() async {
    final now = DateTime.now();
    final today = DateTime(now.year, now.month, now.day);
    final picked = await showDateRangePicker(
      context: context,
      firstDate: DateTime(2020),
      lastDate: DateTime(now.year + 2),
      initialDateRange: (_fromDate != null && _toDate != null)
          ? DateTimeRange(start: _fromDate!, end: _toDate!)
          : DateTimeRange(start: today.subtract(const Duration(days: 30)), end: today),
    );
    if (picked == null || !mounted) return;
    setState(() {
      _fromDate = DateTime(picked.start.year, picked.start.month, picked.start.day);
      _toDate = DateTime(picked.end.year, picked.end.month, picked.end.day);
    });
  }

  void _applyQuickDays(int days) {
    final now = DateTime.now();
    final today = DateTime(now.year, now.month, now.day);
    setState(() {
      _toDate = today;
      _fromDate = days == 0 ? today : today.subtract(Duration(days: days));
    });
  }

  bool _matchesStatus(OutsourceReceipt r, String filter) => switch (filter) {
        'Pending' => r.status.toLowerCase() == 'pending' || r.status.toLowerCase() == 'registered',
        'Verified' => r.isMahberatVerified && !r.isFinanceApproved,
        'Approved' => r.isFinanceApproved,
        'Rejected' => r.isRejected,
        _ => true,
      };

  List<OutsourceReceipt> get _filtered {
    return widget.receipts.where((r) {
      if (!_matchesStatus(r, _filter)) return false;

      if (_fromDate != null || _toDate != null) {
        final d = _parseReceiptDate(r.date);
        if (d == null) return false;
        if (_fromDate != null && d.isBefore(_fromDate!)) return false;
        if (_toDate != null && d.isAfter(_toDate!)) return false;
      }

      if (_search.trim().isEmpty) return true;
      final q = _search.trim().toLowerCase();
      return r.receiptNumber.toLowerCase().contains(q) ||
          r.weredaName.toLowerCase().contains(q) ||
          r.driverName.toLowerCase().contains(q) ||
          r.plateNumber.toLowerCase().contains(q);
    }).toList();
  }

  @override
  Widget build(BuildContext context) {
    final rows = _filtered;
    final hasDateFilter = _fromDate != null || _toDate != null;
    return Column(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 12, 16, 6),
          child: TextField(
            decoration: InputDecoration(
              hintText: 'Search receipt #, wereda, driver, plate...',
              prefixIcon: const Icon(Icons.search_rounded),
              isDense: true,
              border: OutlineInputBorder(borderRadius: BorderRadius.circular(12)),
            ),
            onChanged: (v) => setState(() => _search = v),
          ),
        ),
        SizedBox(
          height: 38,
          child: ListView(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.symmetric(horizontal: 16),
            children: [
              if (hasDateFilter) ...[
                ActionChip(
                  avatar: const Icon(Icons.close, size: 15),
                  label: const Text('Clear Dates', style: TextStyle(fontSize: 12)),
                  onPressed: () => setState(() {
                    _fromDate = null;
                    _toDate = null;
                  }),
                ),
                const SizedBox(width: 6),
              ],
              ActionChip(
                avatar: const Icon(Icons.calendar_today_outlined, size: 15),
                label: Text(
                  _fromDate == null ? 'From: Any' : 'From: ${_fmtShort(_fromDate!)}',
                  style: const TextStyle(fontSize: 12),
                ),
                onPressed: () => _pickSingleDate(isFrom: true),
              ),
              const SizedBox(width: 6),
              ActionChip(
                avatar: const Icon(Icons.event_outlined, size: 15),
                label: Text(
                  _toDate == null ? 'To: Any' : 'To: ${_fmtShort(_toDate!)}',
                  style: const TextStyle(fontSize: 12),
                ),
                onPressed: () => _pickSingleDate(isFrom: false),
              ),
              const SizedBox(width: 6),
              ActionChip(
                avatar: const Icon(Icons.date_range_outlined, size: 15),
                label: const Text('Range', style: TextStyle(fontSize: 12)),
                onPressed: _pickRange,
              ),
              const SizedBox(width: 6),
              ActionChip(
                label: const Text('Today', style: TextStyle(fontSize: 12)),
                onPressed: () => _applyQuickDays(0),
              ),
              const SizedBox(width: 6),
              ActionChip(
                label: const Text('7D', style: TextStyle(fontSize: 12)),
                onPressed: () => _applyQuickDays(6),
              ),
            ],
          ),
        ),
        const SizedBox(height: 6),
        SizedBox(
          height: 40,
          child: ListView(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.symmetric(horizontal: 16),
            children: ['All', 'Pending', 'Verified', 'Approved', 'Rejected'].map((f) {
              final selected = _filter == f;
              final cnt = f == 'All'
                  ? widget.receipts.length
                  : widget.receipts.where((r) => _matchesStatus(r, f)).length;
              return Padding(
                padding: const EdgeInsets.only(right: 8),
                child: ChoiceChip(
                  label: Text('$f ($cnt)'),
                  selected: selected,
                  onSelected: (_) => setState(() => _filter = f),
                ),
              );
            }).toList(),
          ),
        ),
        const SizedBox(height: 6),
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 2, 16, 6),
          child: Row(
            children: [
              SegmentedButton<bool>(
                style: ButtonStyle(
                  visualDensity: VisualDensity.compact,
                  tapTargetSize: MaterialTapTargetSize.shrinkWrap,
                ),
                segments: const [
                  ButtonSegment(value: true, icon: Icon(Icons.table_chart_outlined, size: 16), label: Text('Table')),
                  ButtonSegment(value: false, icon: Icon(Icons.view_agenda_outlined, size: 16), label: Text('Cards')),
                ],
                selected: {_tableView},
                onSelectionChanged: (s) => setState(() => _tableView = s.first),
              ),
              const Spacer(),
              Text(
                '${rows.length} rows',
                style: TextStyle(fontSize: 12, fontWeight: FontWeight.w600, color: Colors.grey.shade600),
              ),
              const SizedBox(width: 6),
              if (rows.isNotEmpty)
                OutlinedButton.icon(
                  style: OutlinedButton.styleFrom(
                    visualDensity: VisualDensity.compact,
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                  ),
                  onPressed: () => DigitalReceiptPdfService.printOrShareTable(rows),
                  icon: const Icon(Icons.print_outlined, size: 16),
                  label: const Text('Print Sheet', style: TextStyle(fontSize: 12)),
                ),
            ],
          ),
        ),
        Expanded(
          child: RefreshIndicator(
            onRefresh: widget.onRefresh,
            child: rows.isEmpty
                ? ListView(
                    children: [
                      const SizedBox(height: 60),
                      Icon(Icons.receipt_outlined, size: 48, color: Colors.grey.shade400),
                      const SizedBox(height: 10),
                      const Center(child: Text('No receipts match your filter.')),
                    ],
                  )
                : (_tableView
                    ? _buildSheetTable(context, rows)
                    : ListView.builder(
                        padding: const EdgeInsets.fromLTRB(16, 6, 16, 24),
                        itemCount: rows.length,
                        itemBuilder: (ctx, i) {
                          final r = rows[i];
                          final (bg, fg, icon) = AppTheme.statusStyle(r.status);
                          return Card(
                            margin: const EdgeInsets.only(bottom: 10),
                            child: InkWell(
                              borderRadius: BorderRadius.circular(16),
                              onTap: () => ReceiptDetailSheet.show(context, r),
                              child: Padding(
                                padding: const EdgeInsets.all(14),
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Row(
                                      children: [
                                        Container(
                                          padding: const EdgeInsets.all(7),
                                          decoration: BoxDecoration(
                                            color: bg,
                                            borderRadius: BorderRadius.circular(10),
                                          ),
                                          child: Icon(icon, color: fg, size: 18),
                                        ),
                                        const SizedBox(width: 10),
                                        Expanded(
                                          child: Column(
                                            crossAxisAlignment: CrossAxisAlignment.start,
                                            children: [
                                              Text(
                                                '#${r.receiptNumber.isEmpty ? "OS-${r.id}" : r.receiptNumber}',
                                                style: const TextStyle(
                                                  fontWeight: FontWeight.w800,
                                                  fontSize: 14,
                                                ),
                                              ),
                                              Text(
                                                '${r.weredaName} · ${r.date} ${r.time}',
                                                style: TextStyle(
                                                  fontSize: 11,
                                                  color: Colors.grey.shade600,
                                                ),
                                              ),
                                            ],
                                          ),
                                        ),
                                        Container(
                                          padding: const EdgeInsets.symmetric(
                                            horizontal: 10,
                                            vertical: 4,
                                          ),
                                          decoration: BoxDecoration(
                                            color: bg,
                                            borderRadius: BorderRadius.circular(20),
                                          ),
                                          child: Text(
                                            r.status,
                                            style: TextStyle(
                                              color: fg,
                                              fontWeight: FontWeight.w700,
                                              fontSize: 11,
                                            ),
                                          ),
                                        ),
                                      ],
                                    ),
                                    const SizedBox(height: 10),
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        Text(
                                          'Driver: ${r.driverName} (${r.plateNumber.isEmpty ? "—" : r.plateNumber})',
                                          style: const TextStyle(fontSize: 12),
                                        ),
                                        Text(
                                          '${r.kilogram.toStringAsFixed(0)} KG',
                                          style: const TextStyle(
                                            fontWeight: FontWeight.w800,
                                            fontSize: 12,
                                            color: AppTheme.primary,
                                          ),
                                        ),
                                      ],
                                    ),
                                    if (r.imageList.isNotEmpty) ...[
                                      const SizedBox(height: 10),
                                      ReceiptPhotoThumb(
                                        rawImageUrl: r.imageUrl,
                                        width: 88,
                                        height: 54,
                                        radius: 8,
                                      ),
                                    ],
                                    const SizedBox(height: 8),
                                    Row(
                                      children: [
                                        _miniStep('Driver', true),
                                        _miniLine(r.isMahberatVerified),
                                        _miniStep('Mahberat', r.isMahberatVerified),
                                        _miniLine(r.isFinanceApproved),
                                        _miniStep('Finance', r.isFinanceApproved),
                                        const Spacer(),
                                        IconButton(
                                          visualDensity: VisualDensity.compact,
                                          tooltip: 'Print / PDF Digital Copy',
                                          onPressed: () =>
                                              DigitalReceiptPdfService.printOrShareReceipt(r),
                                          icon: const Icon(
                                            Icons.picture_as_pdf_outlined,
                                            size: 19,
                                            color: AppTheme.primary,
                                          ),
                                        ),
                                      ],
                                    ),
                                  ],
                                ),
                              ),
                            ),
                          );
                        },
                      )),
          ),
        ),
      ],
    );
  }

  Widget _buildSheetTable(BuildContext context, List<OutsourceReceipt> rows) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final borderColor = isDark ? const Color(0xFF475569) : const Color(0xFF94A3B8);
    final headerBg = isDark ? const Color(0xFF1E293B) : const Color(0xFFDDE3EA);
    final totalBg = isDark ? const Color(0xFF1E293B) : const Color(0xFFEDF2F7);
    final stripeBg = isDark ? const Color(0xFF0F172A) : const Color(0xFFF8FAFC);
    final totalKg = rows.fold<double>(0, (sum, r) => sum + r.kilogram);

    Widget cell(
      String text, {
      bool bold = false,
      TextAlign align = TextAlign.left,
      Widget? trailing,
    }) {
      return Padding(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 7),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          mainAxisAlignment: align == TextAlign.right
              ? MainAxisAlignment.end
              : (align == TextAlign.center ? MainAxisAlignment.center : MainAxisAlignment.start),
          children: [
            Flexible(
              child: Text(
                text.isEmpty ? '—' : text,
                textAlign: align,
                overflow: TextOverflow.ellipsis,
                style: TextStyle(
                  fontSize: 12,
                  fontWeight: bold ? FontWeight.w700 : FontWeight.w400,
                ),
              ),
            ),
            if (trailing != null) ...[const SizedBox(width: 4), trailing],
          ],
        ),
      );
    }

    Widget tapCell(OutsourceReceipt r, String text, {TextAlign align = TextAlign.left, Widget? trailing}) {
      return InkWell(
        onTap: () => ReceiptDetailSheet.show(context, r),
        child: cell(text, align: align, trailing: trailing),
      );
    }

    return ListView(
      padding: const EdgeInsets.fromLTRB(12, 4, 12, 24),
      children: [
        Container(
          decoration: BoxDecoration(
            border: Border.all(color: borderColor, width: 1),
            borderRadius: BorderRadius.circular(6),
            color: isDark ? AppTheme.darkCard : Colors.white,
          ),
          child: SingleChildScrollView(
            scrollDirection: Axis.horizontal,
            child: ConstrainedBox(
              constraints: BoxConstraints(
                minWidth: MediaQuery.of(context).size.width - 26,
              ),
              child: Table(
                defaultVerticalAlignment: TableCellVerticalAlignment.middle,
                border: TableBorder.symmetric(
                  inside: BorderSide(color: borderColor, width: 0.8),
                ),
                columnWidths: const {
                  0: IntrinsicColumnWidth(),
                  1: IntrinsicColumnWidth(),
                  2: IntrinsicColumnWidth(),
                  3: IntrinsicColumnWidth(),
                  4: IntrinsicColumnWidth(),
                  5: IntrinsicColumnWidth(),
                  6: IntrinsicColumnWidth(),
                  7: IntrinsicColumnWidth(),
                  8: IntrinsicColumnWidth(),
                },
                children: [
                  TableRow(
                    decoration: BoxDecoration(color: headerBg),
                    children: [
                      cell('Wereda', bold: true, align: TextAlign.center),
                      cell('Mahabar Name', bold: true),
                      cell('Plate No', bold: true, align: TextAlign.center),
                      cell('Driver Name', bold: true),
                      cell('Time', bold: true, align: TextAlign.center),
                      cell('Date', bold: true, align: TextAlign.center),
                      cell('Kilogram', bold: true, align: TextAlign.right),
                      cell('Recipt No', bold: true, align: TextAlign.right),
                      cell('Photo', bold: true, align: TextAlign.center),
                    ],
                  ),
                  for (int i = 0; i < rows.length; i++)
                    TableRow(
                      decoration: BoxDecoration(
                        color: i.isOdd ? stripeBg : (isDark ? AppTheme.darkCard : Colors.white),
                      ),
                      children: [
                        tapCell(rows[i], rows[i].weredaName, align: TextAlign.center),
                        tapCell(rows[i], rows[i].companyName),
                        tapCell(rows[i], rows[i].plateNumber, align: TextAlign.center),
                        tapCell(rows[i], rows[i].driverName),
                        tapCell(
                          rows[i],
                          DigitalReceiptPdfService.formatSheetTime(rows[i].time),
                          align: TextAlign.center,
                        ),
                        tapCell(
                          rows[i],
                          DigitalReceiptPdfService.formatSheetDate(rows[i].date),
                          align: TextAlign.center,
                        ),
                        tapCell(
                          rows[i],
                          DigitalReceiptPdfService.formatSheetKg(rows[i].kilogram),
                          align: TextAlign.right,
                        ),
                        tapCell(
                          rows[i],
                          rows[i].receiptNumber.isEmpty ? 'OS-${rows[i].id}' : rows[i].receiptNumber,
                          align: TextAlign.right,
                        ),
                        Padding(
                          padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 5),
                          child: Center(
                            child: ReceiptPhotoThumb(rawImageUrl: rows[i].imageUrl),
                          ),
                        ),
                      ],
                    ),
                  TableRow(
                    decoration: BoxDecoration(color: totalBg),
                    children: [
                      cell('Total', bold: true),
                      cell('${rows.length} receipts', bold: true),
                      cell(''),
                      cell(''),
                      cell(''),
                      cell(''),
                      cell(
                        DigitalReceiptPdfService.formatSheetKg(totalKg),
                        bold: true,
                        align: TextAlign.right,
                      ),
                      cell('Tap row for details', align: TextAlign.right),
                      cell(''),
                    ],
                  ),
                ],
              ),
            ),
          ),
        ),
      ],
    );
  }

  Widget _miniStep(String label, bool done) => Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(
            done ? Icons.check_circle : Icons.radio_button_unchecked,
            size: 13,
            color: done ? AppTheme.primary : Colors.grey.shade400,
          ),
          const SizedBox(width: 3),
          Text(
            label,
            style: TextStyle(
              fontSize: 10,
              fontWeight: FontWeight.w700,
              color: done ? AppTheme.primary : Colors.grey.shade500,
            ),
          ),
        ],
      );

  Widget _miniLine(bool done) => Container(
        width: 14,
        height: 2,
        margin: const EdgeInsets.symmetric(horizontal: 4),
        color: done ? AppTheme.primary : Colors.grey.shade300,
      );
}
