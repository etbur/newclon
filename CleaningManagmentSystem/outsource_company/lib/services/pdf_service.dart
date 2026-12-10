import 'dart:typed_data';
import 'package:pdf/pdf.dart';
import 'package:pdf/widgets.dart' as pw;
import 'package:printing/printing.dart';
import '../models/outsource_receipt_model.dart';

class DigitalReceiptPdfService {
  static Future<void> printOrShareReceipt(OutsourceReceipt receipt) async {
    final bytes = await _buildPdf(receipt);
    await Printing.layoutPdf(
      name: 'Outsource_Receipt_${receipt.receiptNumber}.pdf',
      onLayout: (_) async => bytes,
    );
  }

  static Future<void> printOrShareTable(List<OutsourceReceipt> receipts) async {
    final bytes = await _buildTablePdf(receipts);
    await Printing.layoutPdf(
      name: 'Outsource_Trips_Sheet.pdf',
      onLayout: (_) async => bytes,
    );
  }

  static String formatSheetDate(String raw) {
    final trimmed = raw.trim();
    final parts = trimmed.split(' ').first.split('-');
    if (parts.length == 3 && parts[0].length == 4) {
      return '${parts[2]}/${parts[1]}/${parts[0]}';
    }
    return trimmed.isEmpty ? '-' : trimmed;
  }

  static String formatSheetTime(String raw) {
    final trimmed = raw.trim();
    if (trimmed.isEmpty) return '-';
    final parts = trimmed.split(':');
    if (parts.length >= 2) {
      return '${parts[0].padLeft(2, '0')}:${parts[1].padLeft(2, '0')}';
    }
    return trimmed;
  }

  static String formatSheetKg(double kg) {
    if ((kg - kg.roundToDouble()).abs() < 0.005) {
      return kg.round().toString();
    }
    return kg.toStringAsFixed(1);
  }

  static Future<Uint8List> _buildTablePdf(List<OutsourceReceipt> receipts) async {
    final doc = pw.Document();
    final totalKg = receipts.fold<double>(0, (s, r) => s + r.kilogram);

    pw.Widget cell(String text, {bool bold = false, pw.TextAlign align = pw.TextAlign.left, PdfColor? bg}) {
      return pw.Container(
        color: bg,
        padding: const pw.EdgeInsets.symmetric(horizontal: 5, vertical: 4),
        child: pw.Text(
          text.isEmpty ? '-' : text,
          textAlign: align,
          style: pw.TextStyle(
            fontSize: 8.5,
            fontWeight: bold ? pw.FontWeight.bold : pw.FontWeight.normal,
          ),
        ),
      );
    }

    doc.addPage(
      pw.MultiPage(
        pageFormat: PdfPageFormat.a4,
        margin: const pw.EdgeInsets.all(20),
        build: (_) => [
          pw.Table(
            border: pw.TableBorder.all(color: PdfColors.grey700, width: 0.7),
            columnWidths: const {
              0: pw.FlexColumnWidth(1.0),
              1: pw.FlexColumnWidth(2.1),
              2: pw.FlexColumnWidth(1.1),
              3: pw.FlexColumnWidth(1.7),
              4: pw.FlexColumnWidth(0.9),
              5: pw.FlexColumnWidth(1.3),
              6: pw.FlexColumnWidth(1.1),
              7: pw.FlexColumnWidth(1.3),
            },
            children: [
              pw.TableRow(
                children: [
                  cell('Wereda', bold: true, align: pw.TextAlign.center, bg: PdfColors.grey300),
                  cell('Mahabar Name', bold: true, bg: PdfColors.grey300),
                  cell('Plate No', bold: true, align: pw.TextAlign.center, bg: PdfColors.grey300),
                  cell('Driver Name', bold: true, bg: PdfColors.grey300),
                  cell('Time', bold: true, align: pw.TextAlign.center, bg: PdfColors.grey300),
                  cell('Date', bold: true, align: pw.TextAlign.center, bg: PdfColors.grey300),
                  cell('Kilogram', bold: true, align: pw.TextAlign.right, bg: PdfColors.grey300),
                  cell('Recipt No', bold: true, align: pw.TextAlign.right, bg: PdfColors.grey300),
                ],
              ),
              ...receipts.map(
                (r) => pw.TableRow(
                  children: [
                    cell(r.weredaName, align: pw.TextAlign.center),
                    cell(r.companyName),
                    cell(r.plateNumber, align: pw.TextAlign.center),
                    cell(r.driverName),
                    cell(formatSheetTime(r.time), align: pw.TextAlign.center),
                    cell(formatSheetDate(r.date), align: pw.TextAlign.center),
                    cell(formatSheetKg(r.kilogram), align: pw.TextAlign.right),
                    cell(r.receiptNumber.isEmpty ? 'OS-${r.id}' : r.receiptNumber, align: pw.TextAlign.right),
                  ],
                ),
              ),
              pw.TableRow(
                children: [
                  cell('Total', bold: true, bg: PdfColors.grey200),
                  cell('${receipts.length} trips', bold: true, bg: PdfColors.grey200),
                  cell('', bg: PdfColors.grey200),
                  cell('', bg: PdfColors.grey200),
                  cell('', bg: PdfColors.grey200),
                  cell('', bg: PdfColors.grey200),
                  cell(formatSheetKg(totalKg), bold: true, align: pw.TextAlign.right, bg: PdfColors.grey200),
                  cell('', bg: PdfColors.grey200),
                ],
              ),
            ],
          ),
        ],
      ),
    );
    return doc.save();
  }

  static Future<Uint8List> _buildPdf(OutsourceReceipt r) async {
    final doc = pw.Document();

    doc.addPage(
      pw.Page(
        pageFormat: PdfPageFormat.a4,
        margin: const pw.EdgeInsets.all(28),
        build: (ctx) => pw.Column(
          crossAxisAlignment: pw.CrossAxisAlignment.start,
          children: [
            pw.Container(
              padding: const pw.EdgeInsets.all(16),
              decoration: pw.BoxDecoration(
                color: PdfColors.indigo800,
                borderRadius: pw.BorderRadius.circular(8),
              ),
              child: pw.Row(
                mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
                children: [
                  pw.Column(
                    crossAxisAlignment: pw.CrossAxisAlignment.start,
                    children: [
                      pw.Text(
                        r.companyName.isNotEmpty
                            ? r.companyName.toUpperCase()
                            : 'OUTSOURCE COMPANY PORTAL',
                        style: pw.TextStyle(
                          color: PdfColors.white,
                          fontSize: 11,
                          fontWeight: pw.FontWeight.bold,
                        ),
                      ),
                      pw.SizedBox(height: 4),
                      pw.Text(
                        'DIGITAL OUTSOURCE DELIVERY RECEIPT COPY',
                        style: pw.TextStyle(
                          color: PdfColors.indigo100,
                          fontSize: 15,
                          fontWeight: pw.FontWeight.bold,
                        ),
                      ),
                    ],
                  ),
                  pw.Container(
                    padding: const pw.EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                    decoration: pw.BoxDecoration(
                      color: PdfColors.white,
                      borderRadius: pw.BorderRadius.circular(6),
                    ),
                    child: pw.Text(
                      r.receiptNumber.isEmpty ? 'OS-${r.id}' : r.receiptNumber,
                      style: pw.TextStyle(
                        color: PdfColors.indigo900,
                        fontWeight: pw.FontWeight.bold,
                        fontSize: 12,
                      ),
                    ),
                  ),
                ],
              ),
            ),
            pw.SizedBox(height: 18),
            _pdfSection('DELIVERY & COMPANY DETAILS', [
              ('Outsourced Company', r.companyName),
              ('Wereda Office', r.weredaName),
              ('Driver Name', r.driverName),
              ('Vehicle Plate No.', r.plateNumber.isEmpty ? '—' : r.plateNumber),
              ('Delivery Date & Time', '${r.date} ${r.time}'),
              ('Current Status', r.status),
            ]),
            pw.SizedBox(height: 14),
            _pdfSection('WEIGHT & FINANCIAL SUMMARY', [
              ('Waste / Materials Delivered', '${r.kilogram.toStringAsFixed(2)} KG'),
              ('Rate Per KG', 'ETB ${r.price.toStringAsFixed(3)}'),
              ('Gross Amount', 'ETB ${r.total.toStringAsFixed(2)}'),
              ('Landfill Service Fee (0.02/kg)', 'ETB ${r.landfillFee.toStringAsFixed(2)}'),
              ('Net Payable Amount', 'ETB ${r.netPayable.toStringAsFixed(2)}'),
            ]),
            pw.SizedBox(height: 14),
            _pdfSection('VERIFICATION & DISTRIBUTION TRAIL', [
              ('1. Driver Submission', 'Shared with Finance Dept, Wereda Mahberat & Outsource Co.'),
              (
                '2. Wereda Mahberat Verification',
                r.isMahberatVerified
                    ? 'Approved${r.mahberatApprovedBy.isNotEmpty ? " by ${r.mahberatApprovedBy}" : ""}${r.mahberatApprovedAt.isNotEmpty ? " (${r.mahberatApprovedAt})" : ""}'
                    : 'Pending Wereda Mahberat Verification'
              ),
              (
                '3. Finance Approval',
                r.isFinanceApproved
                    ? '${r.status}${r.approvedBy.isNotEmpty ? " by ${r.approvedBy}" : ""}${r.approvedAt.isNotEmpty ? " (${r.approvedAt})" : ""}'
                    : (r.isRejected ? 'Rejected${r.rejectedBy.isNotEmpty ? " by ${r.rejectedBy}" : ""}' : 'Pending Finance Review')
              ),
              if (r.notes.isNotEmpty) ('Driver Notes', r.notes),
              if (r.mahberatNotes.isNotEmpty) ('Mahberat Notes', r.mahberatNotes),
              if (r.rejectNotes.isNotEmpty) ('Rejection Reason', r.rejectNotes),
            ]),
            pw.Spacer(),
            pw.Divider(color: PdfColors.grey400),
            pw.Row(
              mainAxisAlignment: pw.MainAxisAlignment.spaceBetween,
              children: [
                pw.Text(
                  'Official Digital Copy — ${r.companyName.isNotEmpty ? r.companyName : "Outsource Company Portal"}',
                  style: const pw.TextStyle(fontSize: 9, color: PdfColors.grey600),
                ),
                pw.Text(
                  'Receipt ID #${r.id}',
                  style: const pw.TextStyle(fontSize: 9, color: PdfColors.grey600),
                ),
              ],
            ),
          ],
        ),
      ),
    );

    return doc.save();
  }

  static pw.Widget _pdfSection(String title, List<(String, String)> rows) {
    return pw.Container(
      padding: const pw.EdgeInsets.all(14),
      decoration: pw.BoxDecoration(
        border: pw.Border.all(color: PdfColors.grey300),
        borderRadius: pw.BorderRadius.circular(8),
      ),
      child: pw.Column(
        crossAxisAlignment: pw.CrossAxisAlignment.start,
        children: [
          pw.Text(
            title,
            style: pw.TextStyle(
              fontSize: 10,
              fontWeight: pw.FontWeight.bold,
              color: PdfColors.indigo800,
            ),
          ),
          pw.SizedBox(height: 8),
          ...rows.map(
            (e) => pw.Padding(
              padding: const pw.EdgeInsets.symmetric(vertical: 3),
              child: pw.Row(
                crossAxisAlignment: pw.CrossAxisAlignment.start,
                children: [
                  pw.SizedBox(
                    width: 170,
                    child: pw.Text(
                      e.$1,
                      style: const pw.TextStyle(fontSize: 10, color: PdfColors.grey700),
                    ),
                  ),
                  pw.Expanded(
                    child: pw.Text(
                      e.$2.isEmpty ? '—' : e.$2,
                      style: pw.TextStyle(fontSize: 10, fontWeight: pw.FontWeight.bold),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}
