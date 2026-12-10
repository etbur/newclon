import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter_animate/flutter_animate.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import '../services/auth_service.dart';
import '../services/notification_service.dart';
import '../providers/language_provider.dart';
import '../theme/app_colors.dart';
import '../theme/theme_provider.dart';
import '../widgets/language_button.dart';

class ProfileScreen extends StatefulWidget {
  const ProfileScreen({super.key});
  @override
  State<ProfileScreen> createState() => _ProfileScreenState();
}

class _ProfileScreenState extends State<ProfileScreen> {
  @override
  Widget build(BuildContext context) {
    final user          = Provider.of<AuthService>(context).currentUser;
    final themeProvider = Provider.of<ThemeProvider>(context);
    final lp            = context.watch<LanguageProvider>();
    if (user == null) return const SizedBox.shrink();

    final isDark = Theme.of(context).brightness == Brightness.dark;
    final accent = themeProvider.accentColor;
    final r      = themeProvider.cardRadius;

    return Scaffold(
      backgroundColor: isDark ? AppColors.darkBg : const Color(0xFFF0EFF8),
      body: CustomScrollView(
        physics: const BouncingScrollPhysics(),
        slivers: [
          // ── Hero header ───────────────────────────────────────────
          SliverToBoxAdapter(
            child: _ProfileHero(
              user: user,
              lp: lp,
              isDark: isDark,
              accent: accent,
              r: r,
            ),
          ),

          // ── Quick-stats row ──────────────────────────────────────
          SliverToBoxAdapter(
            child: Padding(
              padding: const EdgeInsets.fromLTRB(20, 0, 20, 0),
              child: _QuickStats(user: user, isDark: isDark, accent: accent, r: r),
            ),
          ),

          SliverPadding(
            padding: const EdgeInsets.fromLTRB(20, 20, 20, 0),
            sliver: SliverList(
              delegate: SliverChildListDelegate([

                // ── Account section ──────────────────────────────
                _SectionLabel(label: lp.tr('account'), isDark: isDark),
                const SizedBox(height: 8),
                _InfoCard(
                  isDark: isDark,
                  r: r,
                  children: [
                    _InfoRow(
                      icon: Icons.phone_iphone_rounded,
                      iconColor: const Color(0xFF10B981),
                      title: lp.tr('phone'),
                      value: user.phone.isNotEmpty ? user.phone : '—',
                      isDark: isDark,
                    ),
                    _Divider(isDark: isDark),
                    _InfoRow(
                      icon: Icons.badge_outlined,
                      iconColor: AppColors.primary,
                      title: lp.tr('profile_user_id'),
                      value: '#${user.id}',
                      isDark: isDark,
                    ),
                    _Divider(isDark: isDark),
                    _InfoRow(
                      icon: Icons.manage_accounts_outlined,
                      iconColor: AppColors.secondary,
                      title: 'Role',
                      value: user.role,
                      valueBadge: true,
                      accent: accent,
                      isDark: isDark,
                    ),
                    if (user.vehicleName != null) ...[
                      _Divider(isDark: isDark),
                      _InfoRow(
                        icon: Icons.local_shipping_rounded,
                        iconColor: const Color(0xFFF97316),
                        title: lp.tr('profile_vehicle'),
                        value: user.vehicleName!,
                        isDark: isDark,
                      ),
                    ],
                    if (user.companyName != null) ...[
                      _Divider(isDark: isDark),
                      _InfoRow(
                        icon: Icons.business_rounded,
                        iconColor: const Color(0xFF06B6D4),
                        title: 'Company',
                        value: user.companyName!,
                        isDark: isDark,
                      ),
                    ],
                  ],
                ).animate().slideY(begin: 0.06, duration: 280.ms),

                // ── Driver console ───────────────────────────────
                if (user.isDriver) ...[
                  const SizedBox(height: 20),
                  _SectionLabel(label: lp.tr('driver'), isDark: isDark),
                  const SizedBox(height: 8),
                  _DriverConsoleCard(lp: lp, isDark: isDark, accent: accent, r: r)
                      .animate()
                      .slideY(begin: 0.06, duration: 320.ms),
                ],

                // ── Preferences ──────────────────────────────────
                const SizedBox(height: 20),
                _SectionLabel(label: lp.tr('preferences'), isDark: isDark),
                const SizedBox(height: 8),
                _InfoCard(
                  isDark: isDark,
                  r: r,
                  children: [
                    // Dark mode
                    _SwitchRow(
                      icon: Icons.dark_mode_rounded,
                      iconColor: Colors.amber.shade600,
                      title: lp.tr('dark_mode'),
                      subtitle: lp.tr('toggle_theme'),
                      value: themeProvider.isDarkMode,
                      onChanged: themeProvider.toggleTheme,
                      isDark: isDark,
                      accent: accent,
                    ),
                    _Divider(isDark: isDark),
                    // Language
                    ListTile(
                      contentPadding: const EdgeInsets.symmetric(
                          horizontal: 16, vertical: 4),
                      leading: Container(
                        width: 40,
                        height: 40,
                        decoration: BoxDecoration(
                          color: AppColors.secondary.withValues(alpha: isDark ? 0.2 : 0.1),
                          borderRadius: BorderRadius.circular(11),
                        ),
                        child: const Icon(Icons.translate_rounded,
                            color: AppColors.secondary, size: 20),
                      ),
                      title: Text(
                        lp.tr('language'),
                        style: TextStyle(
                          fontWeight: FontWeight.w600,
                          fontSize: 14,
                          color: isDark ? Colors.white : AppColors.textPrimary,
                        ),
                      ),
                      subtitle: Row(
                        children: [
                          Text(
                            lp.currentFlag,
                            style: const TextStyle(fontSize: 14),
                          ),
                          const SizedBox(width: 6),
                          Text(
                            lp.currentLabel,
                            style: TextStyle(
                              fontSize: 12,
                              color: isDark ? Colors.white38 : AppColors.textSecondary,
                            ),
                          ),
                        ],
                      ),
                      trailing: LanguageButton(isDark: isDark),
                    ),
                  ],
                ).animate().slideY(begin: 0.06, duration: 360.ms),

                // ── Legal ────────────────────────────────────────
                const SizedBox(height: 20),
                _SectionLabel(label: lp.tr('legal'), isDark: isDark),
                const SizedBox(height: 8),
                _InfoCard(
                  isDark: isDark,
                  r: r,
                  children: [
                    ListTile(
                      contentPadding: const EdgeInsets.symmetric(
                          horizontal: 16, vertical: 4),
                      leading: Container(
                        width: 40,
                        height: 40,
                        decoration: BoxDecoration(
                          color: Colors.red.withValues(alpha: isDark ? 0.2 : 0.1),
                          borderRadius: BorderRadius.circular(11),
                        ),
                        child: const Icon(Icons.security_rounded,
                            color: Colors.redAccent, size: 20),
                      ),
                      title: Text(
                        lp.tr('privacy_policy'),
                        style: TextStyle(
                          fontWeight: FontWeight.w600,
                          fontSize: 14,
                          color: isDark ? Colors.white : AppColors.textPrimary,
                        ),
                      ),
                      subtitle: Text(
                        lp.tr('view_terms'),
                        style: TextStyle(
                          fontSize: 12,
                          color: isDark ? Colors.white38 : AppColors.textSecondary,
                        ),
                      ),
                      trailing: Icon(Icons.chevron_right_rounded,
                          color: isDark ? Colors.white24 : Colors.grey[300]),
                      onTap: _privacyDialog,
                    ),
                    _Divider(isDark: isDark),
                    ListTile(
                      contentPadding: const EdgeInsets.symmetric(
                          horizontal: 16, vertical: 4),
                      leading: Container(
                        width: 40,
                        height: 40,
                        decoration: BoxDecoration(
                          color: Colors.blueGrey.withValues(alpha: isDark ? 0.2 : 0.1),
                          borderRadius: BorderRadius.circular(11),
                        ),
                        child: const Icon(Icons.info_outline_rounded,
                            color: Colors.blueGrey, size: 20),
                      ),
                      title: Text(
                        lp.tr('app_version'),
                        style: TextStyle(
                          fontWeight: FontWeight.w600,
                          fontSize: 14,
                          color: isDark ? Colors.white : AppColors.textPrimary,
                        ),
                      ),
                      subtitle: Text(
                        lp.tr('app_version_info'),
                        style: TextStyle(
                          fontSize: 12,
                          color: isDark ? Colors.white38 : AppColors.textSecondary,
                        ),
                      ),
                    ),
                  ],
                ).animate().slideY(begin: 0.06, duration: 400.ms),

                // ── Logout ───────────────────────────────────────
                const SizedBox(height: 28),
                _LogoutButton(lp: lp, isDark: isDark)
                    .animate()
                    .fadeIn(delay: 180.ms),

                const SizedBox(height: 90),
              ]),
            ),
          ),
        ],
      ),
    );
  }

  void _privacyDialog() {
    showDialog(
      context: context,
      builder: (_) => AlertDialog(
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(20)),
        title: Row(
          children: [
            Container(
              width: 36,
              height: 36,
              decoration: BoxDecoration(
                color: AppColors.primary.withValues(alpha: 0.1),
                borderRadius: BorderRadius.circular(10),
              ),
              child: const Icon(Icons.security_rounded,
                  color: AppColors.primary, size: 20),
            ),
            const SizedBox(width: 10),
            Text(context.read<LanguageProvider>().tr('privacy_policy')),
          ],
        ),
        content: const SingleChildScrollView(
          child: Text(
            'CleanApp collects work data, GPS coordinates, receipt photos, and vehicle telemetry to optimize municipal cleaning workflow in Yeka sub-city. All data is encrypted in transit and stored on secure administrative servers.\n\n'
            'Drivers are responsible for accurate KG entries. False data or unrelated evidence photos are subject to disciplinary review.',
            style: TextStyle(height: 1.6, fontSize: 14),
          ),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context),
            child: const Text(
              'Understood',
              style: TextStyle(
                fontWeight: FontWeight.w700,
                color: AppColors.primary,
              ),
            ),
          ),
        ],
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Hero header — gradient + avatar + name + role badge
// ─────────────────────────────────────────────────────────────────────────────
class _ProfileHero extends StatelessWidget {
  final dynamic user;
  final LanguageProvider lp;
  final bool isDark;
  final Color accent;
  final double r;

  const _ProfileHero({
    required this.user,
    required this.lp,
    required this.isDark,
    required this.accent,
    required this.r,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: EdgeInsets.fromLTRB(
          24, MediaQuery.of(context).padding.top + 16, 24, 40),
      decoration: BoxDecoration(
        gradient: AppColors.accentGradient(accent),
        borderRadius: const BorderRadius.vertical(bottom: Radius.circular(36)),
        boxShadow: [
          BoxShadow(
            color: accent.withValues(alpha: 0.35),
            blurRadius: 24,
            offset: const Offset(0, 8),
          ),
        ],
      ),
      child: Column(
        children: [
          // Top row: settings shortcut
          Row(
            mainAxisAlignment: MainAxisAlignment.end,
            children: [
              GestureDetector(
                onTap: () => context.push('/settings'),
                child: Container(
                  padding: const EdgeInsets.all(8),
                  decoration: BoxDecoration(
                    color: Colors.white.withValues(alpha: 0.18),
                    borderRadius: BorderRadius.circular(11),
                    border: Border.all(
                        color: Colors.white.withValues(alpha: 0.3)),
                  ),
                  child: const Icon(Icons.settings_outlined,
                      color: Colors.white, size: 20),
                ),
              ),
            ],
          ),
          const SizedBox(height: 12),

          // Avatar ring
          Stack(
            alignment: Alignment.center,
            children: [
              // Outer glow ring
              Container(
                width: 104,
                height: 104,
                decoration: BoxDecoration(
                  shape: BoxShape.circle,
                  border: Border.all(
                    color: Colors.white.withValues(alpha: 0.4),
                    width: 2,
                  ),
                  boxShadow: [
                    BoxShadow(
                      color: Colors.black.withValues(alpha: 0.15),
                      blurRadius: 20,
                      offset: const Offset(0, 6),
                    ),
                  ],
                ),
              ),
              ClipOval(
                child: BackdropFilter(
                  filter: ImageFilter.blur(sigmaX: 4, sigmaY: 4),
                  child: Container(
                    width: 96,
                    height: 96,
                    color: Colors.white.withValues(alpha: 0.25),
                    child: Center(
                      child: Text(
                        (user.name as String).isNotEmpty
                            ? (user.name as String)[0].toUpperCase()
                            : 'U',
                        style: const TextStyle(
                          color: Colors.white,
                          fontSize: 42,
                          fontWeight: FontWeight.w900,
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ],
          ).animate().scale(duration: 380.ms, curve: Curves.easeOutBack),

          const SizedBox(height: 16),

          Text(
            user.name as String,
            style: const TextStyle(
              fontSize: 22,
              fontWeight: FontWeight.w900,
              color: Colors.white,
              letterSpacing: 0.3,
            ),
            textAlign: TextAlign.center,
          ).animate().fadeIn(delay: 80.ms).slideY(begin: 0.15),

          const SizedBox(height: 8),

          // Role badge
          Container(
            padding:
                const EdgeInsets.symmetric(horizontal: 14, vertical: 5),
            decoration: BoxDecoration(
              color: Colors.white.withValues(alpha: 0.2),
              borderRadius: BorderRadius.circular(20),
              border: Border.all(
                  color: Colors.white.withValues(alpha: 0.4), width: 1),
            ),
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                const Icon(Icons.verified_rounded,
                    color: Colors.white70, size: 12),
                const SizedBox(width: 5),
                Text(
                  (user.role as String).toUpperCase(),
                  style: const TextStyle(
                    fontSize: 11,
                    color: Colors.white,
                    fontWeight: FontWeight.w700,
                    letterSpacing: 1.2,
                  ),
                ),
              ],
            ),
          ).animate().fadeIn(delay: 140.ms),
        ],
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Quick-stats strip — pulls up into the bottom of the hero
// ─────────────────────────────────────────────────────────────────────────────
class _QuickStats extends StatelessWidget {
  final dynamic user;
  final bool isDark;
  final Color accent;
  final double r;

  const _QuickStats(
      {required this.user,
      required this.isDark,
      required this.accent,
      required this.r});

  @override
  Widget build(BuildContext context) {
    final items = [
      if (user.isDriver)
        (label: 'Driver', icon: Icons.local_shipping_rounded, color: const Color(0xFFF97316)),
      if (user.isManager)
        (label: 'Manager', icon: Icons.admin_panel_settings_rounded, color: AppColors.primary),
      if (user.isStaff)
        (label: 'Staff', icon: Icons.engineering_rounded, color: const Color(0xFF06B6D4)),
      (label: 'ID #${user.id}', icon: Icons.tag_rounded, color: AppColors.secondary),
      if ((user.phone as String).isNotEmpty)
        (label: user.phone as String, icon: Icons.phone_rounded, color: const Color(0xFF10B981)),
    ];

    return Transform.translate(
      offset: const Offset(0, -20),
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
        decoration: BoxDecoration(
          color: isDark ? AppColors.darkCard : Colors.white,
          borderRadius: BorderRadius.circular(r),
          boxShadow: [
            BoxShadow(
              color: isDark ? Colors.black26 : AppColors.shadow,
              blurRadius: 14,
              offset: const Offset(0, 6),
            ),
          ],
        ),
        child: Row(
          mainAxisAlignment: MainAxisAlignment.spaceEvenly,
          children: items.take(3).map((item) => Expanded(
            child: Column(
              children: [
                Container(
                  width: 40,
                  height: 40,
                  decoration: BoxDecoration(
                    color: item.color.withValues(alpha: isDark ? 0.2 : 0.1),
                    borderRadius: BorderRadius.circular(11),
                  ),
                  child: Icon(item.icon, color: item.color, size: 20),
                ),
                const SizedBox(height: 6),
                Text(
                  item.label,
                  style: TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w600,
                    color: isDark ? Colors.white70 : AppColors.textSecondary,
                  ),
                  textAlign: TextAlign.center,
                  overflow: TextOverflow.ellipsis,
                  maxLines: 1,
                ),
              ],
            ),
          )).toList(),
        ),
      ).animate().fadeIn(delay: 100.ms).slideY(begin: 0.1),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Reusable card wrapper
// ─────────────────────────────────────────────────────────────────────────────
class _InfoCard extends StatelessWidget {
  final bool isDark;
  final double r;
  final List<Widget> children;

  const _InfoCard({
    required this.isDark,
    required this.r,
    required this.children,
  });

  @override
  Widget build(BuildContext context) => Container(
    decoration: BoxDecoration(
      color: isDark ? AppColors.darkCard : Colors.white,
      borderRadius: BorderRadius.circular(r),
      boxShadow: [
        BoxShadow(
          color: isDark ? Colors.black12 : AppColors.shadow,
          blurRadius: 10,
          offset: const Offset(0, 3),
        ),
      ],
    ),
    child: ClipRRect(
      borderRadius: BorderRadius.circular(r),
      child: Column(children: children),
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Info row tile
// ─────────────────────────────────────────────────────────────────────────────
class _InfoRow extends StatelessWidget {
  final IconData icon;
  final Color iconColor;
  final String title;
  final String value;
  final bool valueBadge;
  final Color? accent;
  final bool isDark;

  const _InfoRow({
    required this.icon,
    required this.iconColor,
    required this.title,
    required this.value,
    this.valueBadge = false,
    this.accent,
    required this.isDark,
  });

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 13),
    child: Row(
      children: [
        Container(
          width: 40,
          height: 40,
          decoration: BoxDecoration(
            color: iconColor.withValues(alpha: isDark ? 0.2 : 0.1),
            borderRadius: BorderRadius.circular(11),
          ),
          child: Icon(icon, color: iconColor, size: 20),
        ),
        const SizedBox(width: 14),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                title,
                style: TextStyle(
                  fontSize: 11,
                  fontWeight: FontWeight.w500,
                  color: isDark ? Colors.white38 : AppColors.textSecondary,
                ),
              ),
              const SizedBox(height: 3),
              valueBadge && accent != null
                  ? Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 10, vertical: 4),
                      decoration: BoxDecoration(
                        color: accent!.withValues(alpha: 0.12),
                        borderRadius: BorderRadius.circular(20),
                      ),
                      child: Text(
                        value,
                        style: TextStyle(
                          fontSize: 12,
                          fontWeight: FontWeight.w700,
                          color: accent,
                        ),
                      ),
                    )
                  : Text(
                      value,
                      style: TextStyle(
                        fontSize: 14,
                        fontWeight: FontWeight.w700,
                        color: isDark ? Colors.white : AppColors.textPrimary,
                      ),
                    ),
            ],
          ),
        ),
      ],
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Switch row tile
// ─────────────────────────────────────────────────────────────────────────────
class _SwitchRow extends StatelessWidget {
  final IconData icon;
  final Color iconColor;
  final String title;
  final String subtitle;
  final bool value;
  final ValueChanged<bool> onChanged;
  final bool isDark;
  final Color accent;

  const _SwitchRow({
    required this.icon,
    required this.iconColor,
    required this.title,
    required this.subtitle,
    required this.value,
    required this.onChanged,
    required this.isDark,
    required this.accent,
  });

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 6),
    child: Row(
      children: [
        Container(
          width: 40,
          height: 40,
          decoration: BoxDecoration(
            color: iconColor.withValues(alpha: isDark ? 0.2 : 0.12),
            borderRadius: BorderRadius.circular(11),
          ),
          child: Icon(icon, color: iconColor, size: 20),
        ),
        const SizedBox(width: 14),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                title,
                style: TextStyle(
                  fontWeight: FontWeight.w600,
                  fontSize: 14,
                  color: isDark ? Colors.white : AppColors.textPrimary,
                ),
              ),
              Text(
                subtitle,
                style: TextStyle(
                  fontSize: 12,
                  color: isDark ? Colors.white38 : AppColors.textSecondary,
                ),
              ),
            ],
          ),
        ),
        Switch(
          value: value,
          onChanged: onChanged,
          activeThumbColor: Colors.white,
          activeTrackColor: accent,
          inactiveThumbColor: Colors.white,
          inactiveTrackColor:
              isDark ? Colors.white24 : AppColors.divider,
        ),
      ],
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Driver console card
// ─────────────────────────────────────────────────────────────────────────────
class _DriverConsoleCard extends StatelessWidget {
  final LanguageProvider lp;
  final bool isDark;
  final Color accent;
  final double r;

  const _DriverConsoleCard({
    required this.lp,
    required this.isDark,
    required this.accent,
    required this.r,
  });

  @override
  Widget build(BuildContext context) {
    final ns = context.watch<NotificationService>();
    final jobCount = ns.unreadJobCount > 0 ? ns.unreadJobCount : 0;

    return GestureDetector(
      onTap: () => context.push('/driver-trips'),
      child: Container(
        padding: const EdgeInsets.all(18),
        decoration: BoxDecoration(
          gradient: LinearGradient(
            colors: [
              accent.withValues(alpha: isDark ? 0.35 : 0.15),
              accent.withValues(alpha: isDark ? 0.15 : 0.06),
            ],
            begin: Alignment.topLeft,
            end: Alignment.bottomRight,
          ),
          borderRadius: BorderRadius.circular(r),
          border: Border.all(
              color: accent.withValues(alpha: 0.35), width: 1.5),
          boxShadow: [
            BoxShadow(
              color: accent.withValues(alpha: 0.12),
              blurRadius: 12,
              offset: const Offset(0, 4),
            ),
          ],
        ),
        child: Row(
          children: [
            Container(
              width: 52,
              height: 52,
              decoration: BoxDecoration(
                color: accent.withValues(alpha: isDark ? 0.25 : 0.15),
                borderRadius: BorderRadius.circular(14),
              ),
              child: Icon(Icons.local_shipping_rounded, color: accent, size: 26),
            ),
            const SizedBox(width: 16),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      Text(
                        lp.tr('profile_driver_console'),
                        style: TextStyle(
                          fontWeight: FontWeight.w700,
                          fontSize: 14,
                          color: isDark ? Colors.white : AppColors.textPrimary,
                        ),
                      ),
                      if (jobCount > 0) ...[
                        const SizedBox(width: 8),
                        Container(
                          padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 2),
                          decoration: BoxDecoration(
                            color: const Color(0xFFEF4444),
                            borderRadius: BorderRadius.circular(10),
                            border: Border.all(color: Colors.white, width: 1),
                          ),
                          child: Text(
                            jobCount > 9 ? '9+' : '$jobCount',
                            style: const TextStyle(
                              color: Colors.white,
                              fontSize: 10,
                              fontWeight: FontWeight.w900,
                            ),
                          ),
                        ),
                      ],
                    ],
                  ),
                  const SizedBox(height: 3),
                  Text(
                    lp.tr('profile_driver_desc'),
                    style: TextStyle(
                      fontSize: 12,
                      color: isDark ? Colors.white54 : AppColors.textSecondary,
                    ),
                  ),
                ],
              ),
            ),
            Container(
              padding: const EdgeInsets.all(8),
              decoration: BoxDecoration(
                color: accent.withValues(alpha: isDark ? 0.25 : 0.12),
                borderRadius: BorderRadius.circular(10),
              ),
              child: Icon(Icons.arrow_forward_rounded, color: accent, size: 18),
            ),
          ],
        ),
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Logout button
// ─────────────────────────────────────────────────────────────────────────────
class _LogoutButton extends StatelessWidget {
  final LanguageProvider lp;
  final bool isDark;
  const _LogoutButton({required this.lp, required this.isDark});

  @override
  Widget build(BuildContext context) => SizedBox(
    width: double.infinity,
    height: 54,
    child: OutlinedButton.icon(
      onPressed: () {
        Provider.of<AuthService>(context, listen: false).logout();
      },
      icon: const Icon(Icons.logout_rounded,
          color: AppColors.error, size: 20),
      label: Text(
        lp.tr('logout'),
        style: const TextStyle(
          color: AppColors.error,
          fontSize: 15,
          fontWeight: FontWeight.w700,
        ),
      ),
      style: OutlinedButton.styleFrom(
        side: BorderSide(
            color: AppColors.error.withValues(alpha: 0.6), width: 1.5),
        backgroundColor: AppColors.error.withValues(alpha: isDark ? 0.08 : 0.04),
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(14),
        ),
      ),
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Section label
// ─────────────────────────────────────────────────────────────────────────────
class _SectionLabel extends StatelessWidget {
  final String label;
  final bool isDark;
  const _SectionLabel({required this.label, required this.isDark});

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(left: 2),
    child: Row(
      children: [
        Container(
          width: 3,
          height: 14,
          decoration: BoxDecoration(
            color: context.watch<ThemeProvider>().accentColor,
            borderRadius: BorderRadius.circular(2),
          ),
        ),
        const SizedBox(width: 8),
        Text(
          label.toUpperCase(),
          style: TextStyle(
            fontSize: 11,
            fontWeight: FontWeight.w800,
            letterSpacing: 1.4,
            color: isDark ? Colors.white54 : AppColors.textSecondary,
          ),
        ),
      ],
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Divider
// ─────────────────────────────────────────────────────────────────────────────
class _Divider extends StatelessWidget {
  final bool isDark;
  const _Divider({required this.isDark});

  @override
  Widget build(BuildContext context) => Divider(
    height: 1,
    indent: 70,
    endIndent: 16,
    color: isDark ? Colors.white10 : Colors.grey[200],
  );
}
