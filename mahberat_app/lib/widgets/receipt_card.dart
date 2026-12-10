import 'package:flutter/material.dart';
import '../services/api_service.dart';

class ReceiptCard extends StatelessWidget {
  final dynamic item;
  final bool showActions;
  final VoidCallback? onApprove, onReject;
  const ReceiptCard({
    super.key,
    required this.item,
    required this.showActions,
    this.onApprove,
    this.onReject,
  });

  Color _typeColor(String t) {
    switch (t.toLowerCase()) {
      case 'transport':
        return Colors.blue;
      case 'outsource':
        return Colors.purple;
      case 'mahberat':
        return Colors.teal;
      default:
        return Colors.grey;
    }
  }

  Color _statusColor(String s) {
    if (['paid', 'closed'].contains(s)) return Colors.green;
    if (['staffapproved', 'approved'].contains(s)) return Colors.teal;
    if (s == 'mahberatverified') return Colors.blue;
    if (s == 'receiptsubmitted') return Colors.orange;
    if (['rejected', 'mahberatrejected'].contains(s)) return Colors.red;
    return Colors.grey;
  }

  @override
  Widget build(BuildContext context) {
    final type = item['receiptType']?.toString() ?? '';
    final color = _typeColor(type);
    final kg = (item['kilogram'] as num?)?.toStringAsFixed(1) ?? '0';
    final status = item['status']?.toString() ?? '';
    final imgUrl = item['imageUrl']?.toString() ?? '';
    final photos = ApiService.parseImageUrls(imgUrl);

    return Container(
      margin: const EdgeInsets.only(bottom: 12),
      decoration: BoxDecoration(
        color: Colors.white,
        borderRadius: BorderRadius.circular(16),
        boxShadow: [
          BoxShadow(
            color: Colors.black.withValues(alpha: 0.05),
            blurRadius: 8,
            offset: const Offset(0, 2),
          ),
        ],
        border: Border(left: BorderSide(color: color, width: 4)),
      ),
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 8,
                    vertical: 3,
                  ),
                  decoration: BoxDecoration(
                    color: color.withValues(alpha: 0.12),
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: Text(
                    type.toUpperCase(),
                    style: TextStyle(
                      fontSize: 10,
                      fontWeight: FontWeight.w700,
                      color: color,
                    ),
                  ),
                ),
                const SizedBox(width: 8),
                Expanded(
                  child: Text(
                    item['requestNumber']?.toString() ?? '—',
                    style: const TextStyle(
                      fontWeight: FontWeight.w700,
                      fontSize: 13,
                    ),
                  ),
                ),
                Text(
                  item['date']?.toString() ?? '',
                  style: const TextStyle(fontSize: 11, color: Colors.grey),
                ),
              ],
            ),
            const SizedBox(height: 8),
            _irow(
              Icons.location_on_outlined,
              item['weredaName']?.toString() ?? '—',
            ),
            _irow(
              Icons.groups_outlined,
              item['mahberatName']?.toString() ?? '—',
            ),
            _irow(
              Icons.person_outline,
              '${item['driverName'] ?? '—'}  •  ${item['vehicleName'] ?? ''}',
            ),
            _irow(Icons.scale_rounded, '$kg kg'),
            if (status.isNotEmpty)
              _irow(Icons.info_outline, status, color: _statusColor(status)),
            if ((item['notes']?.toString() ?? '').isNotEmpty)
              _irow(Icons.notes_outlined, item['notes'].toString()),
            if (photos.isNotEmpty) ...[
              const SizedBox(height: 10),
              SizedBox(
                height: 120,
                child: ListView.separated(
                  scrollDirection: Axis.horizontal,
                  itemCount: photos.length,
                  separatorBuilder: (_, _) => const SizedBox(width: 8),
                  itemBuilder: (_, idx) => GestureDetector(
                    onTap: () => showDialog(
                      context: context,
                      builder: (_) => Dialog(
                        backgroundColor: Colors.black,
                        insetPadding: const EdgeInsets.all(12),
                        child: Stack(
                          alignment: Alignment.center,
                          children: [
                            InteractiveViewer(
                              maxScale: 4.0,
                              child: Image.network(
                                photos[idx],
                                fit: BoxFit.contain,
                              ),
                            ),
                            Positioned(
                              top: 6,
                              right: 6,
                              child: IconButton(
                                icon: const Icon(Icons.close, color: Colors.white),
                                onPressed: () => Navigator.pop(context),
                              ),
                            ),
                          ],
                        ),
                      ),
                    ),
                    child: ClipRRect(
                      borderRadius: BorderRadius.circular(10),
                      child: Image.network(
                        photos[idx],
                        height: 120,
                        width: photos.length == 1 ? 260 : 140,
                        fit: BoxFit.cover,
                        errorBuilder: (_, _, _) => Container(
                          height: 120,
                          width: 140,
                          color: Colors.grey.shade200,
                          child: const Center(
                            child: Icon(
                              Icons.image_not_supported_outlined,
                              color: Colors.grey,
                            ),
                          ),
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ],
            if (showActions) ...[
              const SizedBox(height: 12),
              Row(
                children: [
                  Expanded(
                    child: OutlinedButton.icon(
                      onPressed: onReject,
                      icon: const Icon(Icons.close, size: 15),
                      label: const Text('Reject'),
                      style: OutlinedButton.styleFrom(
                        foregroundColor: Colors.red,
                        side: const BorderSide(color: Colors.red),
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(10),
                        ),
                        padding: const EdgeInsets.symmetric(vertical: 10),
                      ),
                    ),
                  ),
                  const SizedBox(width: 10),
                  Expanded(
                    child: ElevatedButton.icon(
                      onPressed: onApprove,
                      icon: const Icon(Icons.check, size: 15),
                      label: const Text('Approve'),
                      style: ElevatedButton.styleFrom(
                        backgroundColor: Colors.green,
                        foregroundColor: Colors.white,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(10),
                        ),
                        padding: const EdgeInsets.symmetric(vertical: 10),
                      ),
                    ),
                  ),
                ],
              ),
            ],
          ],
        ),
      ),
    );
  }
}

Widget _irow(IconData icon, String label, {Color? color}) => Padding(
  padding: const EdgeInsets.only(bottom: 3),
  child: Row(
    children: [
      Icon(icon, size: 13, color: color ?? Colors.grey),
      const SizedBox(width: 6),
      Expanded(
        child: Text(
          label,
          style: TextStyle(fontSize: 12, color: color ?? Colors.grey),
          overflow: TextOverflow.ellipsis,
        ),
      ),
    ],
  ),
);
