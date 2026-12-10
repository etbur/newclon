import 'package:flutter/material.dart';

class AppColors {
  // ── Brand Colors ────────────────────────────────────────────────
  static const Color primary      = Color(0xFF4F46E5); // Indigo 600
  static const Color primaryDark  = Color(0xFF3730A3); // Indigo 800
  static const Color primaryLight = Color(0xFFE0E7FF); // Indigo 100
  static const Color secondary    = Color(0xFF7C3AED); // Violet 600
  static const Color secondaryDark= Color(0xFF5B21B6); // Violet 800
  static const Color accent       = Color(0xFFF59E0B); // Amber 400

  // ── Extended accent options (for accent picker) ──────────────────
  static const Color accentCyan    = Color(0xFF06B6D4); // Cyan 500
  static const Color accentEmerald = Color(0xFF10B981); // Emerald 500
  static const Color accentRose    = Color(0xFFF43F5E); // Rose 500
  static const Color accentOrange  = Color(0xFFF97316); // Orange 500
  static const Color accentAmber   = Color(0xFFF59E0B); // Amber 400

  // ── Surfaces ─────────────────────────────────────────────────────
  static const Color background  = Color(0xFFF5F3FF); // Indigo 50-ish
  static const Color surface     = Color(0xFFFFFFFF);
  static const Color surfaceVar  = Color(0xFFEDE9FE); // Violet 100
  static const Color error       = Color(0xFFE53935);

  // ── Dark surface tokens ──────────────────────────────────────────
  static const Color darkBg       = Color(0xFF0F0E2A);
  static const Color darkSurface  = Color(0xFF1E1B4B);
  static const Color darkCard     = Color(0xFF252250);
  static const Color darkBorder   = Color(0xFF2D2A6A);

  // ── Text ─────────────────────────────────────────────────────────
  static const Color textPrimary   = Color(0xFF1E1B4B); // Indigo 950
  static const Color textSecondary = Color(0xFF4338CA); // Indigo 700
  static const Color textHint      = Color(0xFFA5B4FC); // Indigo 300

  // ── Glassmorphism tokens ─────────────────────────────────────────
  static const Color glassLight     = Color(0x26FFFFFF); // white 15%
  static const Color glassMid       = Color(0x33FFFFFF); // white 20%
  static const Color glassBorder    = Color(0x40FFFFFF); // white 25%
  static const Color glassDark      = Color(0x1AFFFFFF); // white 10%
  static const Color glassDarkCard  = Color(0x26000000); // black 15%

  // ── Misc ─────────────────────────────────────────────────────────
  static const Color divider = Color(0xFFDDD6FE); // Violet 200
  static const Color shadow  = Color(0x18000000);

  // ── Status Colors ─────────────────────────────────────────────────
  static const Color statusPendingBg  = Color(0xFFFFF8E1);
  static const Color statusPendingFg  = Color(0xFFF59E0B);
  static const Color statusActiveBg   = Color(0xFFE0E7FF);
  static const Color statusActiveFg   = Color(0xFF4F46E5);
  static const Color statusApprovedBg = Color(0xFFD1FAE5);
  static const Color statusApprovedFg = Color(0xFF059669);
  static const Color statusRejectedBg = Color(0xFFFFE4E6);
  static const Color statusRejectedFg = Color(0xFFF43F5E);
  static const Color statusPaidBg     = Color(0xFFEDE9FE);
  static const Color statusPaidFg     = Color(0xFF7C3AED);
  static const Color statusPickedBg   = Color(0xFFE0F2FE);
  static const Color statusPickedFg   = Color(0xFF0284C7);

  // ── Legacy aliases (keeps old references compiling) ──────────────
  static const Color statusPending  = Color(0xFFFFF8E1);
  static const Color statusApproved = Color(0xFFE8F5E9);
  static const Color statusRejected = Color(0xFFFFEBEE);
  static const Color statusPaid     = Color(0xFFEDE9FE);

  // ── Gradients ─────────────────────────────────────────────────────
  static const LinearGradient backgroundGradient = LinearGradient(
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
    colors: [Color(0xFF6D28D9), Color(0xFFBE185D)],
  );

  static const LinearGradient premiumGradient = LinearGradient(
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
    colors: [Color(0xFF4F46E5), Color(0xFF7C3AED)],
  );

  static const LinearGradient cardGradient = LinearGradient(
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
    colors: [Color(0xFF4F46E5), Color(0xFF9333EA)],
  );

  static const LinearGradient sunsetGradient = LinearGradient(
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
    colors: [Color(0xFFF59E0B), Color(0xFFEF4444)],
  );

  static const LinearGradient oceanGradient = LinearGradient(
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
    colors: [Color(0xFF0EA5E9), Color(0xFF6366F1)],
  );

  static const LinearGradient emeraldGradient = LinearGradient(
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
    colors: [Color(0xFF10B981), Color(0xFF0EA5E9)],
  );

  static const LinearGradient roseGradient = LinearGradient(
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
    colors: [Color(0xFFF43F5E), Color(0xFFEC4899)],
  );

  // ── Gradient from custom accent ───────────────────────────────────
  static LinearGradient accentGradient(Color accent) => LinearGradient(
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
    colors: [accent, HSLColor.fromColor(accent).withHue(
      (HSLColor.fromColor(accent).hue + 30) % 360,
    ).toColor()],
  );

  // ── Status helper ─────────────────────────────────────────────────
  static ({Color bg, Color fg, IconData icon}) statusStyle(String status) {
    switch (status) {
      case 'PendingDispatcher':
        return (bg: statusPendingBg, fg: statusPendingFg,  icon: Icons.hourglass_empty_rounded);
      case 'DriverAssigned':
        return (bg: statusActiveBg,  fg: statusActiveFg,   icon: Icons.local_shipping_outlined);
      case 'DriverAccepted':
        return (bg: statusActiveBg,  fg: primary,          icon: Icons.check_circle_outline);
      case 'PickedUp':
      case 'MahberatApprovedPickup':
        return (bg: statusPickedBg,  fg: statusPickedFg,   icon: Icons.hail_rounded);
      case 'ReceiptSubmitted':
      case 'ReceiptVerified':
        return (bg: statusPendingBg, fg: statusPendingFg,  icon: Icons.receipt_long_outlined);
      case 'StaffApproved':
        return (bg: statusApprovedBg,fg: statusApprovedFg, icon: Icons.verified_rounded);
      case 'Paid':
        return (bg: statusPaidBg,    fg: statusPaidFg,     icon: Icons.payments_rounded);
      case 'DispatcherRejected':
      case 'DriverRejected':
      case 'StaffRejected':
        return (bg: statusRejectedBg,fg: statusRejectedFg, icon: Icons.cancel_outlined);
      default:
        return (bg: statusPendingBg, fg: statusPendingFg,  icon: Icons.info_outline);
    }
  }
}
