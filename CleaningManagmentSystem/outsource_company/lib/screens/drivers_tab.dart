import 'package:flutter/material.dart';
import '../theme/app_theme.dart';

class DriversTab extends StatelessWidget {
  final List<Map<String, dynamic>> drivers;
  final Future<void> Function() onRefresh;

  const DriversTab({
    super.key,
    required this.drivers,
    required this.onRefresh,
  });

  @override
  Widget build(BuildContext context) {
    return RefreshIndicator(
      onRefresh: onRefresh,
      child: drivers.isEmpty
          ? ListView(
              children: [
                const SizedBox(height: 80),
                Icon(Icons.local_shipping_outlined, size: 48, color: Colors.grey.shade400),
                const SizedBox(height: 10),
                const Center(child: Text('No drivers linked to this outsource company yet.')),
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
                final trips = int.tryParse((d['totalTrips'] ?? '0').toString()) ?? 0;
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
                          '$trips trips · ${kg.toStringAsFixed(0)} KG hauled',
                          style: const TextStyle(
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
}
