import 'package:flutter/material.dart';

class AppTheme {
  static const Color primary = Color(0xFF4F46E5);
  static const Color primaryDark = Color(0xFF3730A3);
  static const Color accent = Color(0xFF7C3AED);
  static const Color indigo = Color(0xFF4F46E5);
  static const Color lightBg = Color(0xFFF3F4F8);
  static const Color darkBg = Color(0xFF0B1220);
  static const Color darkCard = Color(0xFF151F32);

  static const LinearGradient heroGradient = LinearGradient(
    colors: [Color(0xFF4F46E5), Color(0xFF7C3AED)],
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
  );

  static ThemeData light() => ThemeData(
        useMaterial3: true,
        fontFamily: 'Roboto',
        brightness: Brightness.light,
        colorSchemeSeed: primary,
        scaffoldBackgroundColor: lightBg,
        appBarTheme: const AppBarTheme(
          centerTitle: false,
          elevation: 0,
          backgroundColor: primary,
          foregroundColor: Colors.white,
        ),
        cardTheme: CardThemeData(
          elevation: 0,
          color: Colors.white,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(16),
            side: const BorderSide(color: Color(0xFFE2E8F0)),
          ),
        ),
      );

  static ThemeData dark() => ThemeData(
        useMaterial3: true,
        fontFamily: 'Roboto',
        brightness: Brightness.dark,
        colorSchemeSeed: primary,
        scaffoldBackgroundColor: darkBg,
        appBarTheme: const AppBarTheme(
          centerTitle: false,
          elevation: 0,
          backgroundColor: darkCard,
          foregroundColor: Colors.white,
        ),
        cardTheme: CardThemeData(
          elevation: 0,
          color: darkCard,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(16),
            side: const BorderSide(color: Color(0xFF26334D)),
          ),
        ),
      );

  static (Color bg, Color fg, IconData icon) statusStyle(String status) {
    switch (status.toLowerCase()) {
      case 'paid':
      case 'subcityfinancepaid':
        return (const Color(0xFFDBEAFE), const Color(0xFF1D4ED8), Icons.paid_rounded);
      case 'approved':
      case 'billed':
      case 'staffapproved':
        return (const Color(0xFFD1FAE5), const Color(0xFF065F46), Icons.verified_rounded);
      case 'rejected':
      case 'mahberatrejected':
        return (const Color(0xFFFEE2E2), const Color(0xFFB91C1C), Icons.cancel_rounded);
      default:
        return (const Color(0xFFFEF3C7), const Color(0xFF92400E), Icons.hourglass_top_rounded);
    }
  }
}

class ThemeNotifier extends ChangeNotifier {
  ThemeMode _mode = ThemeMode.light;
  ThemeMode get mode => _mode;
  bool get isDark => _mode == ThemeMode.dark;

  void toggle() {
    _mode = isDark ? ThemeMode.light : ThemeMode.dark;
    notifyListeners();
  }
}
