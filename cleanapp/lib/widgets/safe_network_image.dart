import 'package:flutter/material.dart';

import 'safe_network_image_io.dart'
    if (dart.library.js_interop) 'safe_network_image_web.dart'
    as platform_image;

class SafeNetworkImage extends StatelessWidget {
  final String imageUrl;
  final double? width;
  final double? height;
  final BoxFit fit;
  final Widget? placeholder;
  final Widget? errorWidget;

  const SafeNetworkImage({
    super.key,
    required this.imageUrl,
    this.width,
    this.height,
    this.fit = BoxFit.contain,
    this.placeholder,
    this.errorWidget,
  });

  @override
  Widget build(BuildContext context) {
    if (imageUrl.trim().isEmpty) {
      return errorWidget ??
          Container(
            width: width,
            height: height ?? 160,
            alignment: Alignment.center,
            child: const Icon(Icons.broken_image_rounded, size: 40, color: Colors.grey),
          );
    }

    return platform_image.buildSafeNetworkImage(
      imageUrl: imageUrl,
      width: width,
      height: height,
      fit: fit,
      placeholder: placeholder,
      errorWidget: errorWidget,
    );
  }
}
