// ignore: avoid_web_libraries_in_flutter
import 'dart:ui_web' as ui_web;
import 'package:flutter/material.dart';
import 'package:web/web.dart' as web;

final Set<String> _registeredViews = {};

Widget buildSafeNetworkImage({
  required String imageUrl,
  double? width,
  double? height,
  BoxFit fit = BoxFit.contain,
  Widget? placeholder,
  Widget? errorWidget,
}) {
  if (imageUrl.trim().isEmpty) {
    return errorWidget ?? const Icon(Icons.broken_image_rounded);
  }

  final viewId = 'safe-img-${imageUrl.hashCode}-${fit.name}';
  if (!_registeredViews.contains(viewId)) {
    _registeredViews.add(viewId);
    ui_web.platformViewRegistry.registerViewFactory(viewId, (int id) {
      final img = web.HTMLImageElement()
        ..src = imageUrl
        ..style.width = '100%'
        ..style.height = '100%'
        ..style.objectFit = fit == BoxFit.contain
            ? 'contain'
            : (fit == BoxFit.cover ? 'cover' : 'contain')
        ..style.display = 'block'
        ..style.border = 'none';
      return img;
    });
  }

  return SizedBox(
    width: width,
    height: height,
    child: HtmlElementView(viewType: viewId),
  );
}
