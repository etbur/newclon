import 'package:flutter/material.dart';
import '../theme/app_theme.dart';

class DriversTab extends StatelessWidget {
  final List<Map<String, dynamic>> drivers;
  final List<Map<String, dynamic>> trips;
  final Future<void> Function() onRefresh;

  const DriversTab({
    super.key,
    required this.drivers,
    required this.trips,
    required this.onRefresh,
  });

  @override
  Widget build(BuildContext context) {
    return DefaultTabController(
      length: 2,
      child: Column(
        children: [
          Container(
            margin: const EdgeInsets.fromLTRB(16, 12, 16, 4),
            decoration: BoxDecoration(
              color: Colors.grey.shade200,
              borderRadius: BorderRadius.circular(12),
            ),
            child: TabBar(
              indicatorSize: TabBarIndicatorSize.tab,
              dividerColor: Colors.transparent,
              indicator: BoxDecoration(
                color: AppTheme.primary,
                borderRadius: BorderRadius.circular(10),
              ),
              labelColor: Colors.white,
              unselectedLabelColor: Colors.grey.shade800,
              labelStyle: const TextStyle(fontWeight: FontWeight.w700, fontSize: 12),
              tabs: [
                Tab(text: 'My Drivers (${drivers.length})'),
                Tab(text: 'Transport Activity (${trips.length})'),
              ],
            ),
          ),
          Expanded(
            child: TabBarView(
              children: [
                _buildDriversList(),
                _buildTripsList(),
              ],
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildDriversList() {
    return RefreshIndicator(
      onRefresh: onRefresh,
      child: drivers.isEmpty
          ? ListView(
              children: [
                const SizedBox(height: 80),
                Icon(Icons.local_shipping_outlined, size: 48, color: Colors.grey.shade400),
                const SizedBox(height: 10),
                const Center(child: Text('No outsource drivers linked to this company yet.')),
              ],
            )
          : ListView.builder(
              padding: const EdgeInsets.all(16),
              itemCount: drivers.length,
              itemBuilder: (_, i) {
                final d = drivers[i];
                final name = (d['name'] ?? 'Driver').toString();
                final phone = (d['phone'] ?? '').toString();
                final plate = (d['plateNumber'] ?? '').toString();
                final vtype = (d['vehicleType'] ?? '').toString();
                final tripsCnt = int.tryParse((d['totalTrips'] ?? '0').toString()) ?? 0;
                final kg = double.tryParse((d['totalKg'] ?? '0').toString()) ?? 0.0;
                final active = d['isActive'] == true || d['isActive'] == 1;

                return Card(
                  margin: const EdgeInsets.only(bottom: 10),
                  child: ListTile(
                    leading: CircleAvatar(
                      backgroundColor: AppTheme.primary.withValues(alpha: 0.14),
                      child: Text(
                        name.isNotEmpty ? name[0].toUpperCase() : 'D',
                        style: const TextStyle(
                          fontWeight: FontWeight.w800,
                          color: AppTheme.primary,
                        ),
                      ),
                    ),
                    title: Row(
                      children: [
                        Expanded(
                          child: Text(
                            name,
                            style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
                          ),
                        ),
                        Container(
                          padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
                          decoration: BoxDecoration(
                            color: active ? Colors.green.shade50 : Colors.grey.shade200,
                            borderRadius: BorderRadius.circular(12),
                          ),
                          child: Text(
                            active ? 'Active' : 'Inactive',
                            style: TextStyle(
                              fontSize: 10,
                              fontWeight: FontWeight.w700,
                              color: active ? Colors.green.shade800 : Colors.grey.shade700,
                            ),
                          ),
                        ),
                      ],
                    ),
                    subtitle: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        const SizedBox(height: 3),
                        Text(
                          'Vehicle: ${plate.isEmpty ? "Unassigned" : "$plate ($vtype)"}',
                          style: const TextStyle(fontSize: 12),
                        ),
                        if (phone.isNotEmpty)
                          Text('Phone: $phone', style: const TextStyle(fontSize: 11)),
                        const SizedBox(height: 4),
                        Text(
                          '$tripsCnt trips · ${kg.toStringAsFixed(0)} KG hauled',
                          style: TextStyle(
                            fontSize: 12,
                            fontWeight: FontWeight.w700,
                            color: AppTheme.primary,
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

  Widget _buildTripsList() {
    return RefreshIndicator(
      onRefresh: onRefresh,
      child: trips.isEmpty
          ? ListView(
              children: [
                const SizedBox(height: 80),
                Icon(Icons.route_outlined, size: 48, color: Colors.grey.shade400),
                const SizedBox(height: 10),
                const Center(child: Text('No driver transport requests yet.')),
              ],
            )
          : ListView.builder(
              padding: const EdgeInsets.all(16),
              itemCount: trips.length,
              itemBuilder: (_, i) {
                final t = trips[i];
                final reqNo = (t['requestNumber'] ?? '').toString();
                final drv = (t['driverName'] ?? 'Driver').toString();
                final plate = (t['vehiclePlate'] ?? '').toString();
                final pickup = (t['pickupLocation'] ?? '').toString();
                final dest = (t['destination'] ?? '').toString();
                final status = (t['status'] ?? '').toString();
                final date = (t['requestedDate'] ?? '').toString();
                final kg = double.tryParse((t['actualKilogram'] ?? '0').toString()) ?? 0.0;
                final rcpNo = (t['receiptNumber'] ?? '').toString();

                return Card(
                  margin: const EdgeInsets.only(bottom: 10),
                  child: Padding(
                    padding: const EdgeInsets.all(12),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          mainAxisAlignment: MainAxisAlignment.spaceBetween,
                          children: [
                            Text(reqNo, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 14)),
                            Container(
                              padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
                              decoration: BoxDecoration(
                                color: AppTheme.primary.withValues(alpha: 0.12),
                                borderRadius: BorderRadius.circular(10),
                              ),
                              child: Text(
                                status,
                                style: const TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: AppTheme.primary),
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 4),
                        Text('$drv${plate.isNotEmpty ? " · $plate" : ""}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13)),
                        const SizedBox(height: 2),
                        Text('$pickup → $dest', style: TextStyle(fontSize: 12, color: Colors.grey.shade700)),
                        const SizedBox(height: 6),
                        Row(
                          mainAxisAlignment: MainAxisAlignment.spaceBetween,
                          children: [
                            Text(date, style: TextStyle(fontSize: 11, color: Colors.grey.shade600)),
                            Text(
                              '${kg.toStringAsFixed(1)} KG${rcpNo.isNotEmpty ? " · #$rcpNo" : ""}',
                              style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: AppTheme.primary),
                            ),
                          ],
                        ),
                      ],
                    ),
                  ),
                );
              },
            ),
    );
  }
}
