import 'package:flutter/material.dart';
import '../theme/app_theme.dart';

class DriversTab extends StatefulWidget {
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
  State<DriversTab> createState() => _DriversTabState();
}

class _DriversTabState extends State<DriversTab> {
  String _search = '';
  String _statusFilter = 'All';

  @override
  Widget build(BuildContext context) {
    return DefaultTabController(
      length: 2,
      child: Column(
        children: [
          Container(
            margin: const EdgeInsets.fromLTRB(16, 12, 16, 4),
            padding: const EdgeInsets.all(4),
            decoration: BoxDecoration(
              color: Theme.of(context).brightness == Brightness.dark
                  ? AppTheme.darkCard
                  : const Color(0xFFE2E8F0),
              borderRadius: BorderRadius.circular(12),
            ),
            child: TabBar(
              indicatorSize: TabBarIndicatorSize.tab,
              dividerColor: Colors.transparent,
              indicator: BoxDecoration(
                color: AppTheme.primary,
                borderRadius: BorderRadius.circular(9),
              ),
              labelColor: Colors.white,
              unselectedLabelColor: Theme.of(context).brightness == Brightness.dark
                  ? Colors.white70
                  : const Color(0xFF334155),
              labelStyle: const TextStyle(fontWeight: FontWeight.w700, fontSize: 12),
              tabs: [
                Tab(text: 'My Drivers (${widget.drivers.length})'),
                Tab(text: 'Transport Activity (${widget.trips.length})'),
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
    final q = _search.trim().toLowerCase();
    final filtered = widget.drivers.where((d) {
      final active = d['isActive'] == true || d['isActive'] == 1;
      if (_statusFilter == 'Active' && !active) return false;
      if (_statusFilter == 'Inactive' && active) return false;
      if (q.isEmpty) return true;
      final hay = '${d['name'] ?? ''} ${d['phone'] ?? ''} ${d['plateNumber'] ?? ''} ${d['vehicleType'] ?? ''}'.toLowerCase();
      return hay.contains(q);
    }).toList();

    return Column(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 10, 16, 6),
          child: TextField(
            decoration: const InputDecoration(
              hintText: 'Search driver name, phone, plate...',
              prefixIcon: Icon(Icons.search_rounded),
              isDense: true,
            ),
            onChanged: (v) => setState(() => _search = v),
          ),
        ),
        SizedBox(
          height: 38,
          child: ListView(
            scrollDirection: Axis.horizontal,
            padding: const EdgeInsets.symmetric(horizontal: 16),
            children: ['All', 'Active', 'Inactive'].map((st) {
              final selected = _statusFilter == st;
              return Padding(
                padding: const EdgeInsets.only(right: 8),
                child: ChoiceChip(
                  label: Text(st),
                  selected: selected,
                  onSelected: (_) => setState(() => _statusFilter = st),
                ),
              );
            }).toList(),
          ),
        ),
        Expanded(
          child: RefreshIndicator(
            onRefresh: widget.onRefresh,
            child: filtered.isEmpty
                ? ListView(
                    children: [
                      const SizedBox(height: 70),
                      Icon(Icons.local_shipping_outlined, size: 48, color: Colors.grey.shade400),
                      const SizedBox(height: 10),
                      Center(
                        child: Text(
                          widget.drivers.isEmpty
                              ? 'No outsource drivers linked to this company yet.'
                              : 'No drivers match your search.',
                        ),
                      ),
                    ],
                  )
                : ListView.builder(
                    padding: const EdgeInsets.all(16),
                    itemCount: filtered.length,
                    itemBuilder: (_, i) {
                      final d = filtered[i];
                      final name = (d['name'] ?? 'Driver').toString();
                      final phone = (d['phone'] ?? '').toString();
                      final plate = (d['plateNumber'] ?? '').toString();
                      final vtype = (d['vehicleType'] ?? '').toString();
                      final tripsCnt = int.tryParse((d['totalTrips'] ?? '0').toString()) ?? 0;
                      final kg = double.tryParse((d['totalKg'] ?? '0').toString()) ?? 0.0;
                      final active = d['isActive'] == true || d['isActive'] == 1;

                      return Card(
                        margin: const EdgeInsets.only(bottom: 10),
                        child: Padding(
                          padding: const EdgeInsets.all(14),
                          child: Row(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Stack(
                                children: [
                                  CircleAvatar(
                                    radius: 22,
                                    backgroundColor: AppTheme.primary.withValues(alpha: 0.14),
                                    child: Text(
                                      name.isNotEmpty ? name[0].toUpperCase() : 'D',
                                      style: const TextStyle(
                                        fontWeight: FontWeight.w800,
                                        color: AppTheme.primary,
                                        fontSize: 16,
                                      ),
                                    ),
                                  ),
                                  Positioned(
                                    right: 0,
                                    bottom: 0,
                                    child: Container(
                                      width: 11,
                                      height: 11,
                                      decoration: BoxDecoration(
                                        color: active ? AppTheme.emerald : Colors.grey,
                                        shape: BoxShape.circle,
                                        border: Border.all(color: Colors.white, width: 2),
                                      ),
                                    ),
                                  ),
                                ],
                              ),
                              const SizedBox(width: 12),
                              Expanded(
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Row(
                                      children: [
                                        Expanded(
                                          child: Text(
                                            name,
                                            style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 14),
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
                                    const SizedBox(height: 6),
                                    Wrap(
                                      spacing: 8,
                                      runSpacing: 4,
                                      children: [
                                        _miniChip(
                                          Icons.local_shipping_outlined,
                                          plate.isEmpty ? 'Unassigned' : '$plate${vtype.isNotEmpty ? " ($vtype)" : ""}',
                                        ),
                                        if (phone.isNotEmpty) _miniChip(Icons.phone_outlined, phone),
                                      ],
                                    ),
                                    const SizedBox(height: 8),
                                    Container(
                                      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
                                      decoration: BoxDecoration(
                                        color: AppTheme.primary.withValues(alpha: 0.08),
                                        borderRadius: BorderRadius.circular(8),
                                      ),
                                      child: Text(
                                        '$tripsCnt trips · ${kg.toStringAsFixed(0)} KG hauled',
                                        style: const TextStyle(
                                          fontSize: 12,
                                          fontWeight: FontWeight.w700,
                                          color: AppTheme.primary,
                                        ),
                                      ),
                                    ),
                                  ],
                                ),
                              ),
                            ],
                          ),
                        ),
                      );
                    },
                  ),
          ),
        ),
      ],
    );
  }

  Widget _miniChip(IconData icon, String text) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
        decoration: BoxDecoration(
          color: Colors.grey.withValues(alpha: 0.1),
          borderRadius: BorderRadius.circular(8),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(icon, size: 12, color: Colors.grey.shade600),
            const SizedBox(width: 4),
            Text(text, style: TextStyle(fontSize: 11, color: Colors.grey.shade700)),
          ],
        ),
      );

  Widget _buildTripsList() {
    return RefreshIndicator(
      onRefresh: widget.onRefresh,
      child: widget.trips.isEmpty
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
              itemCount: widget.trips.length,
              itemBuilder: (_, i) {
                final t = widget.trips[i];
                final reqNo = (t['requestNumber'] ?? '').toString();
                final drv = (t['driverName'] ?? 'Driver').toString();
                final plate = (t['vehiclePlate'] ?? '').toString();
                final pickup = (t['pickupLocation'] ?? '').toString();
                final dest = (t['destination'] ?? '').toString();
                final status = (t['status'] ?? '').toString();
                final date = (t['requestedDate'] ?? '').toString();
                final kg = double.tryParse((t['actualKilogram'] ?? '0').toString()) ?? 0.0;
                final rcpNo = (t['receiptNumber'] ?? '').toString();
                final (bg, fg, icon) = AppTheme.statusStyle(status);

                return Card(
                  margin: const EdgeInsets.only(bottom: 10),
                  child: Padding(
                    padding: const EdgeInsets.all(14),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          mainAxisAlignment: MainAxisAlignment.spaceBetween,
                          children: [
                            Text(reqNo, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 14)),
                            Container(
                              padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 3),
                              decoration: BoxDecoration(
                                color: bg,
                                borderRadius: BorderRadius.circular(12),
                              ),
                              child: Row(
                                mainAxisSize: MainAxisSize.min,
                                children: [
                                  Icon(icon, size: 12, color: fg),
                                  const SizedBox(width: 4),
                                  Text(
                                    status,
                                    style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: fg),
                                  ),
                                ],
                              ),
                            ),
                          ],
                        ),
                        const SizedBox(height: 6),
                        Text('$drv${plate.isNotEmpty ? " · $plate" : ""}', style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13)),
                        const SizedBox(height: 6),
                        Container(
                          padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
                          decoration: BoxDecoration(
                            color: Colors.grey.withValues(alpha: 0.08),
                            borderRadius: BorderRadius.circular(8),
                          ),
                          child: Row(
                            children: [
                              const Icon(Icons.location_on_outlined, size: 14, color: AppTheme.emerald),
                              const SizedBox(width: 4),
                              Expanded(
                                child: Text(
                                  '$pickup → $dest',
                                  style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600),
                                ),
                              ),
                            ],
                          ),
                        ),
                        const SizedBox(height: 8),
                        Row(
                          mainAxisAlignment: MainAxisAlignment.spaceBetween,
                          children: [
                            Text(date, style: TextStyle(fontSize: 11, color: Colors.grey.shade600)),
                            Text(
                              '${kg.toStringAsFixed(1)} KG${rcpNo.isNotEmpty ? " · #$rcpNo" : ""}',
                              style: const TextStyle(fontSize: 12, fontWeight: FontWeight.w800, color: AppTheme.primary),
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
