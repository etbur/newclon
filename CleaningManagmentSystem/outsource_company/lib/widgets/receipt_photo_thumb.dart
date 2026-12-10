import 'package:flutter/material.dart';
import '../services/api_service.dart';
import '../theme/app_theme.dart';

class ReceiptPhotoThumb extends StatelessWidget {
  final String rawImageUrl;
  final double width;
  final double height;
  final double radius;

  const ReceiptPhotoThumb({
    super.key,
    required this.rawImageUrl,
    this.width = 44,
    this.height = 34,
    this.radius = 6,
  });

  static List<String> resolveUrls(String raw) => raw
      .split(',')
      .map((s) => ApiService.resolveImageUrl(s.trim()))
      .where((s) => s.isNotEmpty)
      .toList();

  static void openGallery(BuildContext context, List<String> urls, [int initialIndex = 0]) {
    if (urls.isEmpty) return;
    showDialog(
      context: context,
      builder: (ctx) => _PhotoGalleryDialog(urls: urls, initialIndex: initialIndex),
    );
  }

  @override
  Widget build(BuildContext context) {
    final urls = resolveUrls(rawImageUrl);
    if (urls.isEmpty) {
      return Text('—', style: TextStyle(fontSize: 12, color: Colors.grey.shade500));
    }
    return InkWell(
      onTap: () => openGallery(context, urls),
      borderRadius: BorderRadius.circular(radius),
      child: Stack(
        clipBehavior: Clip.none,
        children: [
          ClipRRect(
            borderRadius: BorderRadius.circular(radius),
            child: Image.network(
              urls.first,
              width: width,
              height: height,
              fit: BoxFit.cover,
              loadingBuilder: (_, child, progress) {
                if (progress == null) return child;
                return Container(
                  width: width,
                  height: height,
                  color: Colors.grey.shade200,
                  alignment: Alignment.center,
                  child: const SizedBox(
                    width: 14,
                    height: 14,
                    child: CircularProgressIndicator(strokeWidth: 1.8),
                  ),
                );
              },
              errorBuilder: (_, _, _) => Container(
                width: width,
                height: height,
                color: Colors.grey.shade200,
                alignment: Alignment.center,
                child: const Icon(Icons.broken_image_outlined, size: 16, color: Colors.grey),
              ),
            ),
          ),
          if (urls.length > 1)
            Positioned(
              right: -4,
              top: -4,
              child: Container(
                padding: const EdgeInsets.symmetric(horizontal: 4, vertical: 1),
                decoration: BoxDecoration(
                  color: AppTheme.primary,
                  borderRadius: BorderRadius.circular(8),
                ),
                child: Text(
                  '+${urls.length - 1}',
                  style: const TextStyle(color: Colors.white, fontSize: 9, fontWeight: FontWeight.w700),
                ),
              ),
            ),
        ],
      ),
    );
  }
}

class _PhotoGalleryDialog extends StatefulWidget {
  final List<String> urls;
  final int initialIndex;

  const _PhotoGalleryDialog({required this.urls, required this.initialIndex});

  @override
  State<_PhotoGalleryDialog> createState() => _PhotoGalleryDialogState();
}

class _PhotoGalleryDialogState extends State<_PhotoGalleryDialog> {
  late int _idx;

  @override
  void initState() {
    super.initState();
    _idx = widget.initialIndex.clamp(0, widget.urls.length - 1);
  }

  @override
  Widget build(BuildContext context) {
    return Dialog(
      backgroundColor: Colors.black,
      insetPadding: const EdgeInsets.all(12),
      child: Stack(
        alignment: Alignment.center,
        children: [
          InteractiveViewer(
            maxScale: 4.0,
            child: Image.network(
              widget.urls[_idx],
              fit: BoxFit.contain,
              loadingBuilder: (_, child, progress) {
                if (progress == null) return child;
                return const SizedBox(
                  width: 240,
                  height: 240,
                  child: Center(child: CircularProgressIndicator(color: Colors.white)),
                );
              },
              errorBuilder: (_, _, _) => const SizedBox(
                width: 240,
                height: 240,
                child: Center(child: Icon(Icons.broken_image, color: Colors.white, size: 48)),
              ),
            ),
          ),
          Positioned(
            top: 8,
            right: 8,
            child: IconButton(
              icon: const Icon(Icons.close, color: Colors.white),
              onPressed: () => Navigator.pop(context),
            ),
          ),
          if (widget.urls.length > 1) ...[
            Positioned(
              left: 8,
              child: IconButton(
                icon: const Icon(Icons.chevron_left, color: Colors.white, size: 32),
                onPressed: _idx > 0 ? () => setState(() => _idx--) : null,
              ),
            ),
            Positioned(
              right: 8,
              child: IconButton(
                icon: const Icon(Icons.chevron_right, color: Colors.white, size: 32),
                onPressed: _idx < widget.urls.length - 1 ? () => setState(() => _idx++) : null,
              ),
            ),
            Positioned(
              bottom: 10,
              child: Container(
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                decoration: BoxDecoration(
                  color: Colors.black54,
                  borderRadius: BorderRadius.circular(12),
                ),
                child: Text(
                  '${_idx + 1} / ${widget.urls.length}',
                  style: const TextStyle(color: Colors.white, fontSize: 12),
                ),
              ),
            ),
          ],
        ],
      ),
    );
  }
}

