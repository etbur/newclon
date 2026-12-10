import 'package:flutter/material.dart';
import '../models/outsource_receipt_model.dart';
import '../services/api_service.dart';
import '../services/pdf_service.dart';
import '../theme/app_theme.dart';

class ReceiptDetailSheet extends StatelessWidget {
  final OutsourceReceipt receipt;

  const ReceiptDetailSheet({super.key, required this.receipt});

  static Future<void> show(BuildContext context, OutsourceReceipt receipt) {
    return showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      backgroundColor: Colors.transparent,
      builder: (_) => ReceiptDetailSheet(receipt: receipt),
    );
  }

  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final (sbg, sfg, sicon) = AppTheme.statusStyle(receipt.status);
    final photos = receipt.imageList.map(ApiService.resolveImageUrl).toList();

    return DraggableScrollableSheet(
      initialChildSize: 0.85,
      minChildSize: 0.5,
      maxChildSize: 0.96,
      builder: (_, scrollCtrl) => Container(
        decoration: BoxDecoration(
          color: isDark ? AppTheme.darkBg : AppTheme.lightBg,
          borderRadius: const BorderRadius.vertical(top: Radius.circular(24)),
        ),
        child: Column(
          children: [
            Container(
              margin: const EdgeInsets.symmetric(vertical: 10),
              width: 44,
              height: 4,
              decoration: BoxDecoration(
                color: Colors.grey.shade400,
                borderRadius: BorderRadius.circular(4),
              ),
            ),
            Container(
              margin: const EdgeInsets.symmetric(horizontal: 16),
              padding: const EdgeInsets.all(16),
              decoration: BoxDecoration(
                gradient: AppTheme.heroGradient,
                borderRadius: BorderRadius.circular(18),
              ),
              child: Row(
                children: [
                  const Icon(Icons.receipt_long_rounded, color: Colors.white, size: 28),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'Digital Copy #${receipt.receiptNumber.isEmpty ? "OS-${receipt.id}" : receipt.receiptNumber}',
                          style: const TextStyle(
                            color: Colors.white,
                            fontWeight: FontWeight.w800,
                            fontSize: 16,
                          ),
                        ),
                        Text(
                          '${receipt.date} ${receipt.time}',
                          style: const TextStyle(color: Colors.white70, fontSize: 12),
                        ),
                      ],
                    ),
                  ),
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                    decoration: BoxDecoration(
                      color: sbg,
                      borderRadius: BorderRadius.circular(20),
                    ),
                    child: Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Icon(sicon, color: sfg, size: 13),
                        const SizedBox(width: 4),
                        Text(
                          receipt.status,
                          style: TextStyle(
                            color: sfg,
                            fontWeight: FontWeight.w700,
                            fontSize: 11,
                          ),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
            Expanded(
              child: ListView(
                controller: scrollCtrl,
                padding: const EdgeInsets.all(16),
                children: [
                  // Verification Trail
                  Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'DISTRIBUTION & VERIFICATION TRAIL',
                            style: TextStyle(
                              fontSize: 11,
                              fontWeight: FontWeight.w800,
                              color: AppTheme.primary,
                              letterSpacing: 0.8,
                            ),
                          ),
                          const SizedBox(height: 12),
                          _stepRow(
                            done: true,
                            rejected: false,
                            title: '1. Submitted by Driver',
                            subtitle:
                                'Shared automatically with Finance Dept, Wereda Mahberat & ${receipt.companyName}',
                          ),
                          _stepRow(
                            done: receipt.isMahberatVerified,
                            rejected: receipt.status.toLowerCase() == 'mahberatrejected',
                            title: '2. Wereda Mahberat Verification',
                            subtitle: receipt.isMahberatVerified
                                ? 'Verified${receipt.mahberatApprovedBy.isNotEmpty ? " by ${receipt.mahberatApprovedBy}" : ""}${receipt.mahberatApprovedAt.isNotEmpty ? " (${receipt.mahberatApprovedAt})" : ""}'
                                : (receipt.status.toLowerCase() == 'mahberatrejected'
                                    ? 'Rejected by Wereda Mahberat'
                                    : 'Awaiting Wereda Mahberat office verification'),
                          ),
                          _stepRow(
                            done: receipt.isFinanceApproved,
                            rejected: receipt.status.toLowerCase() == 'rejected',
                            title: '3. Cleaning Company Finance Approval',
                            subtitle: receipt.isFinanceApproved
                                ? '${receipt.status}${receipt.approvedBy.isNotEmpty ? " by ${receipt.approvedBy}" : ""}${receipt.approvedAt.isNotEmpty ? " (${receipt.approvedAt})" : ""}'
                                : (receipt.status.toLowerCase() == 'rejected'
                                    ? 'Rejected by Finance'
                                    : 'Awaiting Finance verification & billing'),
                          ),
                        ],
                      ),
                    ),
                  ),
                  const SizedBox(height: 12),

                  // Financial Breakdown
                  Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'WEIGHT & FINANCIAL DETAILS',
                            style: TextStyle(
                              fontSize: 11,
                              fontWeight: FontWeight.w800,
                              color: AppTheme.primary,
                              letterSpacing: 0.8,
                            ),
                          ),
                          const SizedBox(height: 10),
                          _kv('Waste Delivered', '${receipt.kilogram.toStringAsFixed(2)} KG'),
                          _kv('Rate Per KG', 'ETB ${receipt.price.toStringAsFixed(3)}'),
                          _kv('Gross Payment', 'ETB ${receipt.total.toStringAsFixed(2)}'),
                          _kv('Landfill Fee (0.02/kg)', 'ETB ${receipt.landfillFee.toStringAsFixed(2)}'),
                          const Divider(),
                          _kv(
                            'Net Payable',
                            'ETB ${receipt.netPayable.toStringAsFixed(2)}',
                            highlight: true,
                          ),
                        ],
                      ),
                    ),
                  ),
                  const SizedBox(height: 12),

                  // Delivery Metadata
                  Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          const Text(
                            'DELIVERY METADATA',
                            style: TextStyle(
                              fontSize: 11,
                              fontWeight: FontWeight.w800,
                              color: AppTheme.primary,
                              letterSpacing: 0.8,
                            ),
                          ),
                          const SizedBox(height: 10),
                          _kv('Outsource Company', receipt.companyName),
                          _kv('Wereda Office', receipt.weredaName),
                          _kv('Driver', receipt.driverName),
                          _kv('Vehicle Plate', receipt.plateNumber),
                          if (receipt.notes.isNotEmpty) _kv('Driver Notes', receipt.notes),
                          if (receipt.mahberatNotes.isNotEmpty)
                            _kv('Mahberat Notes', receipt.mahberatNotes),
                          if (receipt.rejectNotes.isNotEmpty)
                            _kv('Rejection Notes', receipt.rejectNotes),
                        ],
                      ),
                    ),
                  ),

                  // Receipt Photo(s)
                  if (photos.isNotEmpty) ...[
                    const SizedBox(height: 12),
                    Card(
                      child: Padding(
                        padding: const EdgeInsets.all(16),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              'CAPTURED RECEIPT PHOTOS (${photos.length})',
                              style: const TextStyle(
                                fontSize: 11,
                                fontWeight: FontWeight.w800,
                                color: AppTheme.primary,
                                letterSpacing: 0.8,
                              ),
                            ),
                            const SizedBox(height: 10),
                            SizedBox(
                              height: 180,
                              child: ListView.separated(
                                scrollDirection: Axis.horizontal,
                                itemCount: photos.length,
                                separatorBuilder: (_, _) => const SizedBox(width: 10),
                                itemBuilder: (_, i) => GestureDetector(
                                  onTap: () => _openZoom(context, photos[i]),
                                  child: ClipRRect(
                                    borderRadius: BorderRadius.circular(12),
                                    child: Image.network(
                                      photos[i],
                                      width: 165,
                                      height: 180,
                                      fit: BoxFit.cover,
                                      loadingBuilder: (_, child, progress) {
                                        if (progress == null) return child;
                                        return Container(
                                          width: 165,
                                          height: 180,
                                          color: Colors.grey.shade100,
                                          alignment: Alignment.center,
                                          child: const CircularProgressIndicator(strokeWidth: 2),
                                        );
                                      },
                                      errorBuilder: (_, err, _) => Container(
                                        width: 165,
                                        height: 180,
                                        padding: const EdgeInsets.all(8),
                                        color: Colors.grey.shade200,
                                        child: Column(
                                          mainAxisAlignment: MainAxisAlignment.center,
                                          children: [
                                            const Icon(Icons.broken_image_outlined, size: 28, color: Colors.grey),
                                            const SizedBox(height: 6),
                                            Text(
                                              'Image unavailable',
                                              textAlign: TextAlign.center,
                                              style: TextStyle(fontSize: 10, color: Colors.grey.shade700),
                                            ),
                                          ],
                                        ),
                                      ),
                                    ),
                                  ),
                                ),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                  ],

                  const SizedBox(height: 16),
                  FilledButton.icon(
                    onPressed: () => DigitalReceiptPdfService.printOrShareReceipt(receipt),
                    style: FilledButton.styleFrom(
                      backgroundColor: AppTheme.primary,
                      padding: const EdgeInsets.symmetric(vertical: 14),
                      shape: RoundedRectangleBorder(
                        borderRadius: BorderRadius.circular(14),
                      ),
                    ),
                    icon: const Icon(Icons.picture_as_pdf_rounded),
                    label: const Text(
                      'Download / Print Digital Receipt Copy (PDF)',
                      style: TextStyle(fontWeight: FontWeight.w700),
                    ),
                  ),
                  const SizedBox(height: 24),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _stepRow({
    required bool done,
    required bool rejected,
    required String title,
    required String subtitle,
  }) {
    final color = rejected
        ? Colors.red
        : (done ? AppTheme.primary : Colors.orange);
    final icon = rejected
        ? Icons.cancel_rounded
        : (done ? Icons.check_circle_rounded : Icons.schedule_rounded);
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(icon, color: color, size: 20),
          const SizedBox(width: 10),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
                Text(subtitle, style: TextStyle(fontSize: 11, color: Colors.grey.shade600)),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _kv(String label, String value, {bool highlight = false}) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Text(label, style: TextStyle(fontSize: 12, color: Colors.grey.shade600)),
          const SizedBox(width: 12),
          Flexible(
            child: Text(
              value.isEmpty ? '—' : value,
              textAlign: TextAlign.right,
              style: TextStyle(
                fontSize: highlight ? 15 : 13,
                fontWeight: FontWeight.w800,
                color: highlight ? AppTheme.primary : null,
              ),
            ),
          ),
        ],
      ),
    );
  }

  void _openZoom(BuildContext context, String url) {
    showDialog(
      context: context,
      builder: (ctx) => Dialog(
        backgroundColor: Colors.black,
        insetPadding: const EdgeInsets.all(12),
        child: Stack(
          alignment: Alignment.center,
          children: [
            InteractiveViewer(
              maxScale: 4.0,
              child: Image.network(
                url,
                fit: BoxFit.contain,
                errorBuilder: (_, _, _) => const Icon(
                  Icons.broken_image,
                  color: Colors.white,
                  size: 48,
                ),
              ),
            ),
            Positioned(
              top: 8,
              right: 8,
              child: IconButton(
                icon: const Icon(Icons.close, color: Colors.white),
                onPressed: () => Navigator.pop(ctx),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
