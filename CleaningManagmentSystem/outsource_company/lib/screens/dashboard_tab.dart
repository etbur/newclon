import 'package:flutter/material.dart';
import 'package:intl/intl.dart';
import '../models/outsource_receipt_model.dart';
import '../theme/app_theme.dart';
import '../widgets/receipt_detail_sheet.dart';
import '../widgets/receipt_photo_thumb.dart';

class DashboardTab extends StatelessWidget {
  final Map<String, dynamic> company;
  final Map<String, dynamic> stats;
  final List<OutsourceReceipt> receipts;
  final List<Map<String, dynamic>> trips;
  final double ratePerKg;
  final bool loading;
  final Future<void> Function() onRefresh;
  final VoidCallback onOpenAllReceipts;
  final VoidCallback onOpenDrivers;
  final VoidCallback onOpenNotifications;

  const DashboardTab({
    super.key,
    required this.company,
    required this.stats,
    required this.receipts,
    required this.trips,
    required this.ratePerKg,
    required this.loading,
    required this.onRefresh,
    required this.onOpenAllReceipts,
    required this.onOpenDrivers,
    required this.onOpenNotifications,
  });

  @override
  Widget build(BuildContext context) {
    final intFmt = NumberFormat('#,##0');

    final companyName = (company['company_name'] ?? 'Outsource Company').toString();
    final services = (company['services_provided'] ?? '').toString();
    final totalReceipts = (stats['totalReceipts'] as num?)?.toInt() ?? 0;
    final pending = (stats['pending'] as num?)?.toInt() ?? 0;
    final approved = (stats['approved'] as num?)?.toInt() ?? 0;
    final totalKg = (stats['totalKg'] as num?)?.toDouble() ?? 0.0;
    final totalTons = (stats['totalTons'] as num?)?.toDouble() ?? 0.0;
    final driverCount = (stats['driverCount'] as num?)?.toInt() ?? 0;
    final unread = (stats['unreadNotifications'] as num?)?.toInt() ?? 0;

    return RefreshIndicator(
      onRefresh: onRefresh,
      child: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          // Hero Company Card
          Container(
            padding: const EdgeInsets.all(20),
            decoration: BoxDecoration(
              gradient: AppTheme.heroGradient,
              borderRadius: BorderRadius.circular(20),
              boxShadow: [
                BoxShadow(
                  color: AppTheme.primary.withValues(alpha: 0.25),
                  blurRadius: 16,
                  offset: const Offset(0, 6),
                ),
              ],
            ),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Container(
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(
                        color: Colors.white.withValues(alpha: 0.18),
                        borderRadius: BorderRadius.circular(14),
                      ),
                      child: const Icon(Icons.apartment_rounded, color: Colors.white, size: 26),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            companyName,
                            style: const TextStyle(
                              color: Colors.white,
                              fontSize: 17,
                              fontWeight: FontWeight.w800,
                            ),
                          ),
                          if (services.isNotEmpty)
                            Text(
                              services,
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(color: Colors.white70, fontSize: 12),
                            ),
                        ],
                      ),
                    ),
                    IconButton(
                      onPressed: onOpenNotifications,
                      icon: Badge(
                        isLabelVisible: unread > 0,
                        label: Text('$unread'),
                        child: const Icon(Icons.notifications_rounded, color: Colors.white),
                      ),
                    ),
                  ],
                ),
                const SizedBox(height: 18),
                Row(
                  children: [
                    _heroStat('Total Trips', intFmt.format(trips.length)),
                    const SizedBox(width: 16),
                    _heroStat('Waste Hauled', '${intFmt.format(totalKg)} kg (${totalTons.toStringAsFixed(2)} t)'),
                  ],
                ),
                const SizedBox(height: 14),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: [
                    _heroChip(Icons.receipt_long_rounded, 'All Receipts', onOpenAllReceipts),
                    _heroChip(Icons.local_shipping_rounded, 'Drivers (${driversCountLabel(driverCount)})', onOpenDrivers),
                  ],
                ),
              ],
            ),
          ),
          const SizedBox(height: 16),

          // KPI Grid
          GridView.count(
            crossAxisCount: 2,
            shrinkWrap: true,
            physics: const NeverScrollableScrollPhysics(),
            mainAxisSpacing: 10,
            crossAxisSpacing: 10,
            childAspectRatio: 1.75,
            children: [
              _kpiCard('Digital Receipts', '$totalReceipts', Icons.receipt_long_rounded, AppTheme.primary),
              _kpiCard('Pending Verification', '$pending', Icons.hourglass_top_rounded, Colors.orange.shade700),
              _kpiCard('Approved / Paid', '$approved', Icons.verified_rounded, Colors.green.shade700),
              _kpiCard('Assigned Drivers', '$driverCount', Icons.local_shipping_rounded, AppTheme.indigo),
            ],
          ),
          const SizedBox(height: 16),

          // Recent Digital Receipt Copies
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              const Text(
                'Recent Digital Receipt Copies',
                style: TextStyle(fontWeight: FontWeight.w800, fontSize: 15),
              ),
              TextButton(
                onPressed: onOpenAllReceipts,
                child: const Text('View All →'),
              ),
            ],
          ),
          if (loading && receipts.isEmpty)
            const Padding(
              padding: EdgeInsets.all(24),
              child: Center(child: CircularProgressIndicator()),
            )
          else if (receipts.isEmpty)
            Card(
              child: Padding(
                padding: const EdgeInsets.all(24),
                child: Column(
                  children: [
                    Icon(Icons.inbox_outlined, size: 40, color: Colors.grey.shade400),
                    const SizedBox(height: 8),
                    const Text('No digital receipt copies received yet.'),
                  ],
                ),
              ),
            )
          else
            ...receipts.take(5).map((r) {
              final (bg, fg, icon) = AppTheme.statusStyle(r.status);
              return Card(
                margin: const EdgeInsets.only(bottom: 10),
                child: ListTile(
                  onTap: () => ReceiptDetailSheet.show(context, r),
                  leading: r.imageList.isNotEmpty
                      ? ReceiptPhotoThumb(rawImageUrl: r.imageUrl, width: 46, height: 42, radius: 10)
                      : CircleAvatar(
                          backgroundColor: bg,
                          child: Icon(icon, color: fg, size: 18),
                        ),
                  title: Text(
                    '#${r.receiptNumber} · ${r.weredaName}',
                    style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13),
                  ),
                  subtitle: Text(
                    '${r.driverName} (${r.plateNumber.isEmpty ? "No Plate" : r.plateNumber}) · ${r.date}',
                    style: const TextStyle(fontSize: 11),
                  ),
                  trailing: Column(
                    mainAxisAlignment: MainAxisAlignment.center,
                    crossAxisAlignment: CrossAxisAlignment.end,
                    children: [
                      Text(
                        '${r.kilogram.toStringAsFixed(0)} kg',
                        style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 13),
                      ),
                      Text(
                        r.status,
                        style: TextStyle(fontSize: 10, fontWeight: FontWeight.w700, color: fg),
                      ),
                    ],
                  ),
                ),
              );
            }),

          const SizedBox(height: 18),

          // Recent Driver Transport Requests / Activity
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              const Text(
                'Driver Transport Activity',
                style: TextStyle(fontSize: 15, fontWeight: FontWeight.w800),
              ),
              TextButton(
                onPressed: onOpenDrivers,
                child: const Text('View Drivers & Trips'),
              ),
            ],
          ),
          const SizedBox(height: 6),
          if (trips.isEmpty)
            const Card(
              child: Padding(
                padding: EdgeInsets.all(20),
                child: Center(
                  child: Text(
                    'No driver transport requests recorded yet.',
                    style: TextStyle(color: Colors.grey),
                  ),
                ),
              ),
            )
          else
            ...trips.take(5).map((t) {
              final reqNo = (t['requestNumber'] ?? '').toString();
              final drv = (t['driverName'] ?? 'Driver').toString();
              final plate = (t['vehiclePlate'] ?? '').toString();
              final pickup = (t['pickupLocation'] ?? '').toString();
              final dest = (t['destination'] ?? '').toString();
              final status = (t['status'] ?? '').toString();
              final kg = double.tryParse((t['actualKilogram'] ?? '0').toString()) ?? 0.0;
              return Card(
                margin: const EdgeInsets.only(bottom: 8),
                child: ListTile(
                  leading: CircleAvatar(
                    backgroundColor: AppTheme.primary.withValues(alpha: 0.12),
                    child: const Icon(Icons.local_shipping_rounded, color: AppTheme.primary, size: 18),
                  ),
                  title: Text('$reqNo · $drv', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
                  subtitle: Text(
                    '$pickup → $dest${plate.isNotEmpty ? " · $plate" : ""}',
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: const TextStyle(fontSize: 12),
                  ),
                  trailing: Column(
                    mainAxisAlignment: MainAxisAlignment.center,
                    crossAxisAlignment: CrossAxisAlignment.end,
                    children: [
                      if (kg > 0)
                        Text('${kg.toStringAsFixed(1)} KG', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 12)),
                      Text(status, style: TextStyle(fontSize: 10, fontWeight: FontWeight.w700, color: AppTheme.primary)),
                    ],
                  ),
                ),
              );
            }),
        ],
      ),
    );
  }

  static String driversCountLabel(int n) => '$n';

  Widget _heroChip(IconData icon, String label, VoidCallback onTap) => InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(999),
        child: Container(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
          decoration: BoxDecoration(
            color: Colors.white.withValues(alpha: 0.14),
            borderRadius: BorderRadius.circular(999),
            border: Border.all(color: Colors.white.withValues(alpha: 0.22)),
          ),
          child: Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(icon, size: 14, color: Colors.white),
              const SizedBox(width: 6),
              Text(
                label,
                style: const TextStyle(color: Colors.white, fontSize: 11, fontWeight: FontWeight.w700),
              ),
            ],
          ),
        ),
      );

  Widget _heroStat(String label, String value) => Expanded(
        child: Container(
          padding: const EdgeInsets.all(10),
          decoration: BoxDecoration(
            color: Colors.white.withValues(alpha: 0.14),
            borderRadius: BorderRadius.circular(12),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(label, style: const TextStyle(color: Colors.white70, fontSize: 10)),
              const SizedBox(height: 2),
              Text(
                value,
                style: const TextStyle(
                  color: Colors.white,
                  fontWeight: FontWeight.w800,
                  fontSize: 14,
                ),
                overflow: TextOverflow.ellipsis,
              ),
            ],
          ),
        ),
      );

  Widget _kpiCard(String label, String val, IconData icon, Color color) => Card(
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
          child: Row(
            children: [
              Container(
                padding: const EdgeInsets.all(8),
                decoration: BoxDecoration(
                  color: color.withValues(alpha: 0.12),
                  borderRadius: BorderRadius.circular(10),
                ),
                child: Icon(icon, color: color, size: 20),
              ),
              const SizedBox(width: 10),
              Expanded(
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      val,
                      style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w800),
                    ),
                    Text(
                      label,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(fontSize: 11, color: Colors.grey.shade600),
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
      );
}
