import 'package:flutter/material.dart';
import 'package:flutter/scheduler.dart';
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:provider/provider.dart';
import '../theme/app_colors.dart';
import '../theme/theme_provider.dart';
import '../services/auth_service.dart';
import '../services/app_config_service.dart';
import '../providers/language_provider.dart';
import '../services/api_service.dart';
import '../widgets/language_button.dart';

class SettingsScreen extends StatefulWidget {
  const SettingsScreen({super.key});
  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  final _api = ApiService();

  // Change-password state
  final _oldPassCtrl     = TextEditingController();
  final _newPassCtrl     = TextEditingController();
  final _confirmPassCtrl = TextEditingController();
  bool _obscureOld     = true;
  bool _obscureNew     = true;
  bool _obscureConfirm = true;
  bool _changingPass   = false;

  // Edit-profile state
  late TextEditingController _phoneCtrl;
  bool _updatingProfile = false;

  @override
  void initState() {
    super.initState();
    final user = context.read<AuthService>().currentUser;
    _phoneCtrl = TextEditingController(text: user?.phone ?? '');
  }

  @override
  void dispose() {
    _oldPassCtrl.dispose();
    _newPassCtrl.dispose();
    _confirmPassCtrl.dispose();
    _phoneCtrl.dispose();
    super.dispose();
  }

  // ── Helpers ────────────────────────────────────────────────────────────────

  void _snack(String msg, {bool error = false, Color? color}) {
    final tp = context.read<ThemeProvider>();
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(
      content: Row(children: [
        Icon(error ? Icons.error_outline : Icons.check_circle_outline,
            color: Colors.white, size: 18),
        const SizedBox(width: 10),
        Expanded(child: Text(msg)),
      ]),
      backgroundColor: color ?? (error ? Colors.red.shade700 : tp.accentColor),
      behavior: SnackBarBehavior.floating,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
      margin: const EdgeInsets.all(12),
    ));
  }

  Future<void> _changePassword() async {
    final lp   = context.read<LanguageProvider>();
    final user = context.read<AuthService>().currentUser;
    final old  = _oldPassCtrl.text.trim();
    final nw   = _newPassCtrl.text.trim();
    final conf = _confirmPassCtrl.text.trim();
    if (old.isEmpty || nw.isEmpty || conf.isEmpty) {
      _snack(lp.tr('fill_all'), error: true); return;
    }
    if (nw != conf) { _snack(lp.tr('pass_no_match'), error: true); return; }
    if (nw.length < 6) { _snack(lp.tr('pass_short'), error: true); return; }

    setState(() => _changingPass = true);
    final res = await _api.changePassword(
        userId: user!.id, oldPassword: old, newPassword: nw);
    setState(() => _changingPass = false);

    if (res['success'] == true) {
      _oldPassCtrl.clear(); _newPassCtrl.clear(); _confirmPassCtrl.clear();
      _snack(lp.tr('password_updated'));
    } else {
      _snack(res['message'] ?? lp.tr('error'), error: true);
    }
  }

  Future<void> _updateProfile() async {
    final lp   = context.read<LanguageProvider>();
    final user = context.read<AuthService>().currentUser;
    final ph   = _phoneCtrl.text.trim();
    if (ph.isEmpty) { _snack(lp.tr('fill_all'), error: true); return; }

    setState(() => _updatingProfile = true);
    final res = await _api.updateProfile(userId: user!.id, phone: ph);
    setState(() => _updatingProfile = false);

    if (res['success'] == true) {
      _snack(lp.tr('profile_updated'));
    } else {
      _snack(res['message'] ?? lp.tr('error'), error: true);
    }
  }

  // ── Build ──────────────────────────────────────────────────────────────────

  @override
  Widget build(BuildContext context) {
    final lp     = context.watch<LanguageProvider>();
    final auth   = context.watch<AuthService>();
    final user   = auth.currentUser;
    final tp     = context.watch<ThemeProvider>();
    final cfg    = context.watch<AppConfigService>();
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final accent = tp.accentColor;
    final r      = tp.cardRadius;

    return Scaffold(
      backgroundColor: isDark ? AppColors.darkBg : AppColors.background,
      body: CustomScrollView(
        slivers: [
          // ── Gradient app bar ──────────────────────────────────
          SliverAppBar(
            expandedHeight: 160,
            pinned: true,
            backgroundColor: Colors.transparent,
            foregroundColor: Colors.white,
            leading: IconButton(
              icon: const Icon(Icons.arrow_back_ios_new_rounded),
              onPressed: () =>
                  context.canPop() ? context.pop() : context.go('/home'),
            ),
            actions: [LanguageButton(isDark: true)],
            flexibleSpace: FlexibleSpaceBar(
              collapseMode: CollapseMode.pin,
              background: Container(
                decoration: BoxDecoration(
                  gradient: AppColors.accentGradient(accent)),
                child: Stack(children: [
                  // decorative circles
                  Positioned(top: -20, right: -20,
                      child: _circle(120, Colors.white.withValues(alpha: 0.07))),
                  Positioned(bottom: -30, left: -30,
                      child: _circle(100, Colors.white.withValues(alpha: 0.05))),
                  // User info
                  SafeArea(child: Padding(
                    padding: const EdgeInsets.fromLTRB(20, 40, 20, 20),
                    child: Row(children: [
                      Container(
                        width: 64, height: 64,
                        decoration: BoxDecoration(
                          shape: BoxShape.circle,
                          gradient: LinearGradient(
                              colors: [accent.withValues(alpha: 0.2), accent.withValues(alpha: 0.1)],
                              begin: Alignment.topLeft, end: Alignment.bottomRight),
                          border: Border.all(
                              color: Colors.white.withValues(alpha: 0.4),
                              width: 2.5)),
                        child: Center(child: Text(
                          (user?.name.isNotEmpty == true)
                              ? user!.name[0].toUpperCase() : 'U',
                          style: const TextStyle(color: Colors.white,
                              fontSize: 26, fontWeight: FontWeight.w900))),
                      ),
                      const SizedBox(width: 16),
                      Expanded(child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        mainAxisAlignment: MainAxisAlignment.center,
                        children: [
                          Text(user?.name ?? '—', style: const TextStyle(
                              color: Colors.white, fontSize: 18,
                              fontWeight: FontWeight.w800)),
                          const SizedBox(height: 4),
                          Row(children: [
                            Container(
                              padding: const EdgeInsets.symmetric(
                                  horizontal: 8, vertical: 3),
                              decoration: BoxDecoration(
                                color: Colors.white.withValues(alpha: 0.2),
                                borderRadius: BorderRadius.circular(12)),
                              child: Text(
                                user?.role.toUpperCase() ?? '',
                                style: const TextStyle(color: Colors.white,
                                    fontSize: 10, fontWeight: FontWeight.w700,
                                    letterSpacing: 0.8))),
                            if ((user?.phone ?? '').isNotEmpty) ...[
                              const SizedBox(width: 8),
                              Icon(Icons.phone_rounded, color: Colors.white60,
                                  size: 12),
                              const SizedBox(width: 4),
                              Text(user!.phone, style: const TextStyle(
                                  color: Colors.white70, fontSize: 12)),
                            ],
                          ]),
                        ])),
                    ]),
                  )),
                ]),
              ),
              title: Text(lp.tr('settings'),
                  style: const TextStyle(fontWeight: FontWeight.w800,
                      color: Colors.white, fontSize: 17)),
            ),
          ),

          // ── Body ─────────────────────────────────────────────
          SliverPadding(
            padding: const EdgeInsets.fromLTRB(16, 20, 16, 40),
            sliver: SliverList(delegate: SliverChildListDelegate([

              // ── Appearance group ───────────────────────────────
              _GroupHeader(title: 'Appearance', icon: Icons.palette_rounded,
                  isDark: isDark),
              const SizedBox(height: 10),

              // Dark mode toggle
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(
                  icon: isDark
                      ? Icons.dark_mode_rounded : Icons.light_mode_rounded,
                  gradient: AppColors.accentGradient(accent), size: 20),
                title: isDark ? 'Dark Mode' : 'Light Mode',
                subtitle: 'Toggle app theme',
                trailing: Switch.adaptive(
                  value: isDark,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: (v) => tp.toggleTheme(v)),
              ),
              const SizedBox(height: 10),

              // Accent color picker
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.color_lens_rounded,
                      gradient: AppColors.accentGradient(accent), size: 20),
                  const SizedBox(width: 10),
                  const Text('Accent Color',
                      style: TextStyle(fontWeight: FontWeight.w700,
                          fontSize: 14)),
                ]),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                  const SizedBox(height: 14),
                  Wrap(spacing: 10, runSpacing: 10,
                      children: kAccentOptions.map((opt) {
                    final selected = tp.accentKey == opt.key;
                    return GestureDetector(
                      onTap: () => tp.setAccent(opt.key),
                      child: AnimatedContainer(
                        duration: const Duration(milliseconds: 200),
                        width: selected ? 52 : 44,
                        height: selected ? 52 : 44,
                        decoration: BoxDecoration(
                          shape: BoxShape.circle,
                          color: opt.color,
                          border: Border.all(
                            color: selected
                                ? Colors.white : Colors.transparent,
                            width: 3),
                          boxShadow: selected ? [BoxShadow(
                              color: opt.color.withValues(alpha: 0.5),
                              blurRadius: 10, spreadRadius: 1)] : null),
                        child: selected ? const Center(child: Icon(
                            Icons.check_rounded, color: Colors.white,
                            size: 18)) : null),
                    );
                  }).toList()),
                  const SizedBox(height: 10),
                  Text(
                    kAccentOptions.firstWhere(
                        (o) => o.key == tp.accentKey,
                        orElse: () => kAccentOptions.first).label,
                    style: TextStyle(fontWeight: FontWeight.w600,
                        fontSize: 13, color: accent)),
                ])),
              const SizedBox(height: 10),

              // Font scale
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.text_fields_rounded,
                      gradient: AppColors.oceanGradient, size: 20),
                  const SizedBox(width: 10),
                  const Text('Font Size',
                      style: TextStyle(fontWeight: FontWeight.w700,
                          fontSize: 14)),
                ]),
                child: Column(children: [
                  const SizedBox(height: 12),
                  Row(mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: ThemeProvider.fontScaleOptions.map((opt) {
                    final sel = tp.fontScale == opt.value;
                    return GestureDetector(
                      onTap: () => tp.setFontScale(opt.value),
                      child: AnimatedContainer(
                        duration: const Duration(milliseconds: 200),
                        padding: const EdgeInsets.symmetric(
                            horizontal: 14, vertical: 8),
                        decoration: BoxDecoration(
                          gradient: sel
                              ? AppColors.accentGradient(accent) : null,
                          color: sel ? null
                              : isDark
                              ? Colors.white.withValues(alpha: 0.08)
                              : AppColors.background,
                          borderRadius: BorderRadius.circular(10),
                          border: sel ? null : Border.all(
                              color: isDark
                                  ? Colors.white12 : AppColors.divider)),
                        child: Text(opt.label, style: TextStyle(
                          fontSize: 12,
                          fontWeight: sel
                              ? FontWeight.w800 : FontWeight.w500,
                          color: sel ? Colors.white
                              : isDark ? Colors.white60
                              : AppColors.textSecondary))),
                    );
                  }).toList()),
                ])),
              const SizedBox(height: 10),

              // Corner radius
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.rounded_corner_rounded,
                      gradient: AppColors.emeraldGradient, size: 20),
                  const SizedBox(width: 10),
                  const Text('Corner Radius',
                      style: TextStyle(fontWeight: FontWeight.w700,
                          fontSize: 14)),
                ]),
                child: Column(children: [
                  const SizedBox(height: 12),
                  Row(mainAxisAlignment: MainAxisAlignment.spaceBetween,
                      children: RadiusPreset.values.map((preset) {
                    final sel = tp.radiusPreset == preset;
                    return GestureDetector(
                      onTap: () => tp.setRadiusPreset(preset),
                      child: AnimatedContainer(
                        duration: const Duration(milliseconds: 200),
                        padding: const EdgeInsets.symmetric(
                            horizontal: 12, vertical: 8),
                        decoration: BoxDecoration(
                          gradient: sel
                              ? AppColors.accentGradient(accent) : null,
                          color: sel ? null
                              : isDark
                              ? Colors.white.withValues(alpha: 0.08)
                              : AppColors.background,
                          borderRadius: BorderRadius.circular(10),
                          border: sel ? null : Border.all(
                              color: isDark
                                  ? Colors.white12 : AppColors.divider)),
                        child: Text(preset.label, style: TextStyle(
                          fontSize: 12,
                          fontWeight: sel
                              ? FontWeight.w800 : FontWeight.w500,
                          color: sel ? Colors.white
                              : isDark ? Colors.white60
                              : AppColors.textSecondary))),
                    );
                  }).toList()),
                ])),
              const SizedBox(height: 10),

              // Compact mode + Material 3 toggles
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.density_small_rounded,
                    gradient: AppColors.sunsetGradient, size: 20),
                title: 'Compact Mode',
                subtitle: 'Reduce padding and spacing',
                trailing: Switch.adaptive(
                  value: tp.compactMode,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: (v) => tp.setCompactMode(v)),
              ),
              const SizedBox(height: 10),
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.auto_awesome_rounded,
                    gradient: AppColors.roseGradient, size: 20),
                title: 'Material You (M3)',
                subtitle: 'Use Material Design 3 components',
                trailing: Switch.adaptive(
                  value: tp.useMaterial3,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: (v) => tp.setMaterial3(v)),
              ),

              const SizedBox(height: 24),

              // ── Profile group ──────────────────────────────────
              _GroupHeader(title: lp.tr('edit_profile'),
                  icon: Icons.person_rounded, isDark: isDark),
              const SizedBox(height: 10),
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.phone_rounded,
                      gradient: AppColors.accentGradient(accent), size: 20),
                  const SizedBox(width: 10),
                  Text(lp.tr('phone'), style: const TextStyle(
                      fontWeight: FontWeight.w700, fontSize: 14)),
                ]),
                child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                  const SizedBox(height: 14),
                  TextField(
                    controller: _phoneCtrl,
                    keyboardType: TextInputType.phone,
                    decoration: _inputDeco(lp.tr('phone'),
                        Icons.phone_rounded, accent, isDark),
                    style: TextStyle(
                        color: isDark ? Colors.white : AppColors.textPrimary)),
                  const SizedBox(height: 14),
                  _ActionButton(
                    label: lp.tr('save'),
                    icon: Icons.save_rounded,
                    gradient: AppColors.accentGradient(accent),
                    loading: _updatingProfile,
                    onPressed: _updateProfile),
                ])),

              const SizedBox(height: 24),

              // ── Security group ─────────────────────────────────
              _GroupHeader(title: lp.tr('change_password'),
                  icon: Icons.lock_rounded, isDark: isDark),
              const SizedBox(height: 10),
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.key_rounded,
                      gradient: AppColors.sunsetGradient, size: 20),
                  const SizedBox(width: 10),
                  Text(lp.tr('change_password'), style: const TextStyle(
                      fontWeight: FontWeight.w700, fontSize: 14)),
                ]),
                child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                  const SizedBox(height: 14),
                  _PassField(
                    label: lp.tr('old_password'),
                    ctrl: _oldPassCtrl,
                    obscure: _obscureOld,
                    accent: accent, isDark: isDark,
                    onToggle: () => SchedulerBinding.instance
                        .addPostFrameCallback((_) =>
                            setState(() => _obscureOld = !_obscureOld))),
                  const SizedBox(height: 12),
                  _PassField(
                    label: lp.tr('new_password'),
                    ctrl: _newPassCtrl,
                    obscure: _obscureNew,
                    accent: accent, isDark: isDark,
                    onToggle: () => SchedulerBinding.instance
                        .addPostFrameCallback((_) =>
                            setState(() => _obscureNew = !_obscureNew))),
                  const SizedBox(height: 12),
                  _PassField(
                    label: lp.tr('confirm_password'),
                    ctrl: _confirmPassCtrl,
                    obscure: _obscureConfirm,
                    accent: accent, isDark: isDark,
                    onToggle: () => SchedulerBinding.instance
                        .addPostFrameCallback((_) =>
                            setState(() =>
                                _obscureConfirm = !_obscureConfirm))),
                  const SizedBox(height: 14),
                  _ActionButton(
                    label: lp.tr('update'),
                    icon: Icons.lock_reset_rounded,
                    gradient: AppColors.sunsetGradient,
                    loading: _changingPass,
                    onPressed: _changePassword),
                ])),

              const SizedBox(height: 24),

              // ── Language group ─────────────────────────────────
              _GroupHeader(title: lp.tr('language'),
                  icon: Icons.language_rounded, isDark: isDark),
              const SizedBox(height: 10),
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.translate_rounded,
                      gradient: AppColors.emeraldGradient, size: 20),
                  const SizedBox(width: 10),
                  Text(lp.tr('language'), style: const TextStyle(
                      fontWeight: FontWeight.w700, fontSize: 14)),
                  const Spacer(),
                  if (lp.isTranslating)
                    Row(children: [
                      SizedBox(width: 12, height: 12,
                          child: CircularProgressIndicator(
                              strokeWidth: 2, color: accent)),
                      const SizedBox(width: 6),
                      Text('Translating…', style: TextStyle(
                          fontSize: 11, color: accent)),
                    ]),
                ]),
                child: Column(children: [
                  const SizedBox(height: 8),
                  ...[
                    ('English',         'en', '🇬🇧'),
                    ('አማርኛ (Amharic)',   'am', '🇪🇹'),
                    ('Afaan Oromoo',     'om', '🇪🇹'),
                    ('ትግርኛ (Tigrigna)', 'ti', '🇪🇹'),
                    ('Soomaali (Somali)','so', '🇸🇴'),
                  ].map((entry) => _LangTile(
                    label: entry.$1, code: entry.$2, flag: entry.$3,
                    lp: lp, accent: accent, isDark: isDark)),
                ])),

              const SizedBox(height: 24),

              // ── App info group ─────────────────────────────────
              _GroupHeader(title: 'About', icon: Icons.info_outline_rounded,
                  isDark: isDark),
              const SizedBox(height: 10),
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.cleaning_services_rounded,
                      gradient: AppColors.accentGradient(accent), size: 20),
                  const SizedBox(width: 10),
                  const Text('CleanApp', style: TextStyle(
                      fontWeight: FontWeight.w800, fontSize: 14)),
                ]),
                child: Column(children: [
                  const SizedBox(height: 12),
                  _InfoRow(label: 'Version',      value: 'v1.0.26 · Build 12',
                      isDark: isDark),
                  _InfoRow(label: 'Organization',
                      value: 'Yeka Sub-City Administration', isDark: isDark),
                  _InfoRow(label: 'Backend', value: 'yekacleansing.gov.et',
                      isDark: isDark),
                  _InfoRow(label: 'Platform',
                      value: 'Flutter ${_flutterVersion()}', isDark: isDark),
                  const SizedBox(height: 4),
                  // Accent preview bar
                  ClipRRect(
                    borderRadius: BorderRadius.circular(8),
                    child: Container(
                      height: 6,
                      decoration: BoxDecoration(
                          gradient: AppColors.accentGradient(accent)))),
                ])),

              const SizedBox(height: 24),

              // ═══════════════════════════════════════════════════
              // ── CONFIGURE ──────────────────────────────────────
              // ═══════════════════════════════════════════════════

              // ── 1. Notifications ──────────────────────────────
              _GroupHeader(title: 'Notifications',
                  icon: Icons.notifications_rounded, isDark: isDark),
              const SizedBox(height: 10),

              // Master switch
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.notifications_active_rounded,
                    gradient: AppColors.accentGradient(accent), size: 20),
                title: 'Enable Notifications',
                subtitle: 'Receive all in-app alerts',
                trailing: Switch.adaptive(
                  value: cfg.notifEnabled,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setNotifEnabled),
              ),
              const SizedBox(height: 8),

              // Sub-toggles (only visible when master is on)
              AnimatedSize(
                duration: const Duration(milliseconds: 250),
                curve: Curves.easeInOut,
                child: cfg.notifEnabled ? Column(children: [
                  _SettingTile(
                    isDark: isDark, r: r, accent: accent,
                    leading: _GradientIcon(icon: Icons.volume_up_rounded,
                        gradient: AppColors.oceanGradient, size: 20),
                    title: 'Sound', subtitle: 'Play notification sound',
                    trailing: Switch.adaptive(
                      value: cfg.notifSound,
                      activeThumbColor: accent,
                      activeTrackColor: accent.withValues(alpha: 0.5),
                      onChanged: cfg.setNotifSound),
                  ),
                  const SizedBox(height: 8),
                  _SettingTile(
                    isDark: isDark, r: r, accent: accent,
                    leading: _GradientIcon(icon: Icons.vibration_rounded,
                        gradient: AppColors.emeraldGradient, size: 20),
                    title: 'Vibration', subtitle: 'Vibrate on notification',
                    trailing: Switch.adaptive(
                      value: cfg.notifVibration,
                      activeThumbColor: accent,
                      activeTrackColor: accent.withValues(alpha: 0.5),
                      onChanged: cfg.setNotifVibration),
                  ),
                  const SizedBox(height: 8),
                  _SettingTile(
                    isDark: isDark, r: r, accent: accent,
                    leading: _GradientIcon(icon: Icons.local_shipping_rounded,
                        gradient: AppColors.sunsetGradient, size: 20),
                    title: 'Transport Alerts',
                    subtitle: 'Trip assignments, pickups, receipts',
                    trailing: Switch.adaptive(
                      value: cfg.notifTransport,
                      activeThumbColor: accent,
                      activeTrackColor: accent.withValues(alpha: 0.5),
                      onChanged: cfg.setNotifTransport),
                  ),
                  const SizedBox(height: 8),
                  _SettingTile(
                    isDark: isDark, r: r, accent: accent,
                    leading: _GradientIcon(icon: Icons.receipt_long_rounded,
                        gradient: AppColors.roseGradient, size: 20),
                    title: 'Receipt Updates',
                    subtitle: 'Approval and payment status',
                    trailing: Switch.adaptive(
                      value: cfg.notifReceipt,
                      activeThumbColor: accent,
                      activeTrackColor: accent.withValues(alpha: 0.5),
                      onChanged: cfg.setNotifReceipt),
                  ),
                  const SizedBox(height: 8),
                  _SettingTile(
                    isDark: isDark, r: r, accent: accent,
                    leading: _GradientIcon(icon: Icons.campaign_rounded,
                        gradient: AppColors.premiumGradient, size: 20),
                    title: 'Announcements',
                    subtitle: 'General system announcements',
                    trailing: Switch.adaptive(
                      value: cfg.notifAnnounce,
                      activeThumbColor: accent,
                      activeTrackColor: accent.withValues(alpha: 0.5),
                      onChanged: cfg.setNotifAnnounce),
                  ),
                  const SizedBox(height: 8),
                  // Poll interval picker
                  _SettingCard(isDark: isDark, r: r,
                    header: Row(children: [
                      _GradientIcon(icon: Icons.sync_rounded,
                          gradient: AppColors.oceanGradient, size: 20),
                      const SizedBox(width: 10),
                      const Text('Poll Interval',
                          style: TextStyle(fontWeight: FontWeight.w700,
                              fontSize: 14)),
                      const Spacer(),
                      Text('${cfg.pollIntervalSec}s',
                          style: TextStyle(fontSize: 12, color: accent,
                              fontWeight: FontWeight.w700)),
                    ]),
                    child: Padding(
                      padding: const EdgeInsets.only(top: 12),
                      child: _ChipPicker<({String label, int value})>(
                        options: AppConfigService.pollOptions,
                        value: AppConfigService.pollOptions.firstWhere(
                            (o) => o.value == cfg.pollIntervalSec,
                            orElse: () => AppConfigService.pollOptions.first),
                        accent: accent, isDark: isDark,
                        onSelect: (o) => cfg.setPollInterval(o.value),
                        labelOf: (o) => o.label,
                        valueOf: (o) => o,
                      ),
                    )),
                ]) : const SizedBox.shrink(),
              ),

              const SizedBox(height: 24),

              // ── 2. Data & Sync ────────────────────────────────
              _GroupHeader(title: 'Data & Sync',
                  icon: Icons.cloud_sync_rounded, isDark: isDark),
              const SizedBox(height: 10),

              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.date_range_rounded,
                      gradient: AppColors.accentGradient(accent), size: 20),
                  const SizedBox(width: 10),
                  const Text('Default Date Range',
                      style: TextStyle(fontWeight: FontWeight.w700,
                          fontSize: 14)),
                  const Spacer(),
                  Text('${cfg.defaultRangeDays}d',
                      style: TextStyle(fontSize: 12, color: accent,
                          fontWeight: FontWeight.w700)),
                ]),
                child: Padding(
                  padding: const EdgeInsets.only(top: 12),
                  child: _ChipPicker<({String label, int value})>(
                    options: AppConfigService.rangeOptions,
                    value: AppConfigService.rangeOptions.firstWhere(
                        (o) => o.value == cfg.defaultRangeDays,
                        orElse: () => AppConfigService.rangeOptions.first),
                    accent: accent, isDark: isDark,
                    onSelect: (o) => cfg.setDefaultRangeDays(o.value),
                    labelOf: (o) => o.label,
                    valueOf: (o) => o,
                  ),
                )),
              const SizedBox(height: 8),

              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.refresh_rounded,
                    gradient: AppColors.emeraldGradient, size: 20),
                title: 'Auto-Refresh',
                subtitle: 'Automatically reload data in background',
                trailing: Switch.adaptive(
                  value: cfg.autoRefresh,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setAutoRefresh),
              ),
              const SizedBox(height: 8),

              AnimatedSize(
                duration: const Duration(milliseconds: 250),
                curve: Curves.easeInOut,
                child: cfg.autoRefresh ? Padding(
                  padding: const EdgeInsets.only(bottom: 8),
                  child: _SettingCard(isDark: isDark, r: r,
                    header: Row(children: [
                      _GradientIcon(icon: Icons.timer_rounded,
                          gradient: AppColors.oceanGradient, size: 20),
                      const SizedBox(width: 10),
                      const Text('Refresh Interval',
                          style: TextStyle(fontWeight: FontWeight.w700,
                              fontSize: 14)),
                      const Spacer(),
                      Text(cfg.autoRefreshSec == 0 ? 'Manual'
                          : '${cfg.autoRefreshSec}s',
                          style: TextStyle(fontSize: 12, color: accent,
                              fontWeight: FontWeight.w700)),
                    ]),
                    child: Padding(
                      padding: const EdgeInsets.only(top: 12),
                      child: _ChipPicker<({String label, int value})>(
                        options: AppConfigService.refreshOptions,
                        value: AppConfigService.refreshOptions.firstWhere(
                            (o) => o.value == cfg.autoRefreshSec,
                            orElse: () => AppConfigService.refreshOptions.first),
                        accent: accent, isDark: isDark,
                        onSelect: (o) => cfg.setAutoRefreshSec(o.value),
                        labelOf: (o) => o.label,
                        valueOf: (o) => o,
                      ),
                    )),
                ) : const SizedBox.shrink(),
              ),

              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.list_alt_rounded,
                      gradient: AppColors.sunsetGradient, size: 20),
                  const SizedBox(width: 10),
                  const Text('Max History Records',
                      style: TextStyle(fontWeight: FontWeight.w700,
                          fontSize: 14)),
                  const Spacer(),
                  Text('${cfg.maxHistoryRecords}',
                      style: TextStyle(fontSize: 12, color: accent,
                          fontWeight: FontWeight.w700)),
                ]),
                child: Padding(
                  padding: const EdgeInsets.only(top: 12),
                  child: _ChipPicker<({String label, int value})>(
                    options: AppConfigService.maxRecordsOptions,
                    value: AppConfigService.maxRecordsOptions.firstWhere(
                        (o) => o.value == cfg.maxHistoryRecords,
                        orElse: () => AppConfigService.maxRecordsOptions.first),
                    accent: accent, isDark: isDark,
                    onSelect: (o) => cfg.setMaxHistoryRecords(o.value),
                    labelOf: (o) => o.label,
                    valueOf: (o) => o,
                  ),
                )),
              const SizedBox(height: 8),

              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.image_rounded,
                    gradient: AppColors.roseGradient, size: 20),
                title: 'Cache Images',
                subtitle: 'Store receipt photos locally for offline view',
                trailing: Switch.adaptive(
                  value: cfg.cacheImages,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setCacheImages),
              ),

              const SizedBox(height: 24),

              // ── 3. Display ────────────────────────────────────
              _GroupHeader(title: 'Display',
                  icon: Icons.display_settings_rounded, isDark: isDark),
              const SizedBox(height: 10),

              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.gps_fixed_rounded,
                    gradient: AppColors.emeraldGradient, size: 20),
                title: 'Show GPS on Tiles',
                subtitle: 'Display location chip on history cards',
                trailing: Switch.adaptive(
                  value: cfg.showGpsOnTiles,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setShowGpsOnTiles),
              ),
              const SizedBox(height: 8),
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.photo_library_rounded,
                    gradient: AppColors.oceanGradient, size: 20),
                title: 'Show Receipt Photos',
                subtitle: 'Show photo thumbnails in lists',
                trailing: Switch.adaptive(
                  value: cfg.showReceiptPhotos,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setShowReceiptPhotos),
              ),
              const SizedBox(height: 8),
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.tag_rounded,
                    gradient: AppColors.accentGradient(accent), size: 20),
                title: 'Show Receipt Numbers',
                subtitle: 'Display #receipt badge on cards',
                trailing: Switch.adaptive(
                  value: cfg.showReceiptNumbers,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setShowReceiptNumbers),
              ),
              const SizedBox(height: 8),
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.drive_eta_rounded,
                    gradient: AppColors.sunsetGradient, size: 20),
                title: 'Show Driver / Vehicle',
                subtitle: 'Show driver and vehicle row on history tiles',
                trailing: Switch.adaptive(
                  value: cfg.showDriverOnTiles,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setShowDriverOnTiles),
              ),
              const SizedBox(height: 8),
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.animation_rounded,
                    gradient: AppColors.roseGradient, size: 20),
                title: 'List Animations',
                subtitle: 'Slide-in effects on list items',
                trailing: Switch.adaptive(
                  value: cfg.animateLists,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setAnimateLists),
              ),
              const SizedBox(height: 8),

              // Default report tab
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.assessment_rounded,
                      gradient: AppColors.premiumGradient, size: 20),
                  const SizedBox(width: 10),
                  const Text('Default Report Tab',
                      style: TextStyle(fontWeight: FontWeight.w700,
                          fontSize: 14)),
                ]),
                child: Padding(
                  padding: const EdgeInsets.only(top: 12),
                  child: Row(children: [
                    for (final opt in [
                      ('overview',   'Overview',  Icons.dashboard_rounded),
                      ('chart',      'Chart',     Icons.bar_chart_rounded),
                      ('breakdown',  'Breakdown', Icons.table_chart_rounded),
                    ]) ...[
                      Expanded(child: GestureDetector(
                        onTap: () => cfg.setDefaultReportTab(opt.$1),
                        child: AnimatedContainer(
                          duration: const Duration(milliseconds: 180),
                          padding: const EdgeInsets.symmetric(vertical: 10),
                          margin: const EdgeInsets.only(right: 6),
                          decoration: BoxDecoration(
                            gradient: cfg.defaultReportTab == opt.$1
                                ? AppColors.accentGradient(accent) : null,
                            color: cfg.defaultReportTab == opt.$1 ? null
                                : isDark ? Colors.white.withValues(alpha: 0.07)
                                : Colors.grey.shade100,
                            borderRadius: BorderRadius.circular(10),
                            border: cfg.defaultReportTab == opt.$1 ? null
                                : Border.all(color: isDark
                                    ? Colors.white12 : Colors.grey.shade300),
                          ),
                          child: Column(children: [
                            Icon(opt.$3, size: 18,
                                color: cfg.defaultReportTab == opt.$1
                                    ? Colors.white : Colors.grey),
                            const SizedBox(height: 4),
                            Text(opt.$2, style: TextStyle(fontSize: 10,
                                fontWeight: FontWeight.w700,
                                color: cfg.defaultReportTab == opt.$1
                                    ? Colors.white : Colors.grey)),
                          ]),
                        ),
                      )),
                    ],
                  ]),
                )),
              const SizedBox(height: 8),

              // Default sort
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.sort_rounded,
                      gradient: AppColors.oceanGradient, size: 20),
                  const SizedBox(width: 10),
                  const Text('Default Sort Order',
                      style: TextStyle(fontWeight: FontWeight.w700,
                          fontSize: 14)),
                ]),
                child: Padding(
                  padding: const EdgeInsets.only(top: 12),
                  child: _ChipPicker<({String value, String label})>(
                    options: AppConfigService.sortByOptions,
                    value: AppConfigService.sortByOptions.firstWhere(
                        (o) => o.value == cfg.defaultSortBy,
                        orElse: () => AppConfigService.sortByOptions.first),
                    accent: accent, isDark: isDark,
                    onSelect: (o) => cfg.setDefaultSortBy(o.value),
                    labelOf: (o) => o.label,
                    valueOf: (o) => o,
                  ),
                )),

              const SizedBox(height: 24),

              // ── 4. Server / Connection ────────────────────────
              _GroupHeader(title: 'Server & Connection',
                  icon: Icons.dns_rounded, isDark: isDark),
              const SizedBox(height: 10),

              // Production / Local toggle
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.cloud_rounded,
                      gradient: cfg.useProduction
                          ? AppColors.emeraldGradient
                          : AppColors.sunsetGradient,
                      size: 20),
                  const SizedBox(width: 10),
                  const Text('Server Mode',
                      style: TextStyle(fontWeight: FontWeight.w700,
                          fontSize: 14)),
                  const Spacer(),
                  Container(
                    padding: const EdgeInsets.symmetric(
                        horizontal: 10, vertical: 4),
                    decoration: BoxDecoration(
                      color: cfg.useProduction
                          ? Colors.green.withValues(alpha: 0.15)
                          : Colors.orange.withValues(alpha: 0.15),
                      borderRadius: BorderRadius.circular(20)),
                    child: Text(
                      cfg.useProduction ? '🌐 Production' : '🔧 Local Dev',
                      style: TextStyle(
                          fontSize: 11, fontWeight: FontWeight.w700,
                          color: cfg.useProduction
                              ? Colors.green : Colors.orange))),
                ]),
                child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                  const SizedBox(height: 14),
                  Row(children: [
                    Expanded(child: _ServerModeBtn(
                      label: '🔧 Local Dev',
                      sublabel: cfg.customLocalUrl,
                      active: !cfg.useProduction,
                      color: Colors.orange,
                      onTap: () => cfg.setUseProduction(false),
                    )),
                    const SizedBox(width: 10),
                    Expanded(child: _ServerModeBtn(
                      label: '🌐 Production',
                      sublabel: 'yekacleansing.gov.et',
                      active: cfg.useProduction,
                      color: Colors.green,
                      onTap: () => cfg.setUseProduction(true),
                    )),
                  ]),
                  const SizedBox(height: 14),
                  // Custom local URL editor
                  AnimatedSize(
                    duration: const Duration(milliseconds: 220),
                    child: !cfg.useProduction
                        ? _LocalUrlEditor(cfg: cfg, accent: accent,
                            isDark: isDark)
                        : const SizedBox.shrink(),
                  ),
                  const SizedBox(height: 8),
                  Row(children: [
                    Icon(Icons.info_outline_rounded, size: 13,
                        color: Colors.grey[500]),
                    const SizedBox(width: 6),
                    Expanded(child: Text(
                      'Active: ${cfg.effectiveBaseUrl}',
                      style: TextStyle(fontSize: 11,
                          color: Colors.grey[500]),
                      overflow: TextOverflow.ellipsis)),
                  ]),
                ])),
              const SizedBox(height: 8),

              // Request timeout
              _SettingCard(isDark: isDark, r: r,
                header: Row(children: [
                  _GradientIcon(icon: Icons.hourglass_bottom_rounded,
                      gradient: AppColors.accentGradient(accent), size: 20),
                  const SizedBox(width: 10),
                  const Text('Request Timeout',
                      style: TextStyle(fontWeight: FontWeight.w700,
                          fontSize: 14)),
                  const Spacer(),
                  Text('${cfg.requestTimeoutSec}s',
                      style: TextStyle(fontSize: 12, color: accent,
                          fontWeight: FontWeight.w700)),
                ]),
                child: Padding(
                  padding: const EdgeInsets.only(top: 12),
                  child: _ChipPicker<({String label, int value})>(
                    options: AppConfigService.timeoutOptions,
                    value: AppConfigService.timeoutOptions.firstWhere(
                        (o) => o.value == cfg.requestTimeoutSec,
                        orElse: () => AppConfigService.timeoutOptions.first),
                    accent: accent, isDark: isDark,
                    onSelect: (o) => cfg.setRequestTimeout(o.value),
                    labelOf: (o) => o.label,
                    valueOf: (o) => o,
                  ),
                )),
              const SizedBox(height: 8),
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.terminal_rounded,
                    gradient: AppColors.roseGradient, size: 20),
                title: 'Show Debug Logs',
                subtitle: 'Print API calls to Flutter console',
                trailing: Switch.adaptive(
                  value: cfg.showDebugLogs,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setShowDebugLogs),
              ),

              const SizedBox(height: 24),

              // ── 5. Privacy & Cache ────────────────────────────
              _GroupHeader(title: 'Privacy & Cache',
                  icon: Icons.security_rounded, isDark: isDark),
              const SizedBox(height: 10),

              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.fingerprint_rounded,
                    gradient: AppColors.premiumGradient, size: 20),
                title: 'Biometric Lock',
                subtitle: 'Require fingerprint / face on app launch',
                trailing: Switch.adaptive(
                  value: cfg.biometricLock,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setBiometricLock),
              ),
              const SizedBox(height: 8),
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.money_off_rounded,
                    gradient: AppColors.sunsetGradient, size: 20),
                title: 'Hide Financial Amounts',
                subtitle: 'Blur ETB values in lists for privacy',
                trailing: Switch.adaptive(
                  value: cfg.hideFinancials,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setHideFinancials),
              ),
              const SizedBox(height: 8),
              _SettingTile(
                isDark: isDark, r: r, accent: accent,
                leading: _GradientIcon(icon: Icons.screenshot_monitor_rounded,
                    gradient: AppColors.roseGradient, size: 20),
                title: 'Block Screenshots',
                subtitle: 'Prevent screen capture of sensitive data',
                trailing: Switch.adaptive(
                  value: cfg.screenshotBlock,
                  activeThumbColor: accent,
                  activeTrackColor: accent.withValues(alpha: 0.5),
                  onChanged: cfg.setScreenshotBlock),
              ),
              const SizedBox(height: 10),

              // Clear cache button
              _DangerTile(
                isDark: isDark, r: r,
                icon: Icons.cleaning_services_rounded,
                title: 'Clear Local Cache',
                subtitle: 'Remove cached images, history and reports',
                color: Colors.orange,
                onTap: () async {
                  final count = await cfg.clearLocalCache();
                  if (context.mounted) {
                    _snack('Cache cleared ($count items removed)',
                        color: Colors.orange);
                  }
                },
              ),
              const SizedBox(height: 8),

              // Reset all settings
              _DangerTile(
                isDark: isDark, r: r,
                icon: Icons.restore_rounded,
                title: 'Reset All Settings',
                subtitle: 'Restore every setting to factory default',
                color: Colors.deepOrange,
                onTap: () async {
                  final confirm = await showDialog<bool>(
                    context: context,
                    builder: (ctx) => AlertDialog(
                      backgroundColor:
                          isDark ? AppColors.darkSurface : Colors.white,
                      shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(20)),
                      title: const Text('Reset Settings',
                          style: TextStyle(fontWeight: FontWeight.w800)),
                      content: const Text(
                          'This will restore all configure settings to their defaults. '
                          'Your account and data are not affected.'),
                      actions: [
                        TextButton(
                            onPressed: () => Navigator.pop(ctx, false),
                            child: const Text('Cancel')),
                        ElevatedButton(
                            style: ElevatedButton.styleFrom(
                                backgroundColor: Colors.deepOrange),
                            onPressed: () => Navigator.pop(ctx, true),
                            child: const Text('Reset',
                                style: TextStyle(color: Colors.white))),
                      ],
                    ),
                  );
                  if (confirm == true) {
                    await cfg.resetToDefaults();
                    if (context.mounted) {
                      _snack('All settings reset to defaults');
                    }
                  }
                },
              ),

              const SizedBox(height: 24),

              // ── Logout ─────────────────────────────────────────
              Container(
                decoration: BoxDecoration(
                  borderRadius: BorderRadius.circular(r),
                  border: Border.all(color: Colors.red.withValues(alpha: 0.5)),
                  color: Colors.red.withValues(alpha: 0.05)),
                child: ListTile(
                  leading: Container(
                    width: 40, height: 40,
                    decoration: BoxDecoration(
                      color: Colors.red.withValues(alpha: 0.12),
                      borderRadius: BorderRadius.circular(10)),
                    child: const Icon(Icons.logout_rounded,
                        color: Colors.red, size: 20)),
                  title: Text(lp.tr('logout'), style: const TextStyle(
                      color: Colors.red, fontWeight: FontWeight.w700)),
                  subtitle: const Text('Sign out of your account',
                      style: TextStyle(color: Colors.red, fontSize: 11)),
                  trailing: const Icon(Icons.arrow_forward_ios_rounded,
                      color: Colors.red, size: 14),
                  shape: RoundedRectangleBorder(
                      borderRadius: BorderRadius.circular(r)),
                  onTap: () {
                    context.read<AuthService>().logout();
                    context.go('/login');
                  })),

              const SizedBox(height: 8),
            ])),
          ),
        ],
      ),
    );
  }

  Widget _circle(double size, Color color) => Container(
    width: size, height: size,
    decoration: BoxDecoration(color: color, shape: BoxShape.circle));

  String _flutterVersion() => '3.x · Dart 3';

  InputDecoration _inputDeco(
      String label, IconData icon, Color accent, bool isDark) =>
      InputDecoration(
        labelText: label,
        labelStyle: TextStyle(color: accent.withValues(alpha: 0.7)),
        prefixIcon: Icon(icon, color: accent, size: 20),
        filled: true,
        fillColor: accent.withValues(alpha: 0.06),
        border: OutlineInputBorder(
            borderRadius: BorderRadius.circular(12),
            borderSide: BorderSide.none),
        enabledBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(12),
            borderSide: BorderSide(color: accent.withValues(alpha: 0.2))),
        focusedBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(12),
            borderSide: BorderSide(color: accent, width: 2)),
        contentPadding:
            const EdgeInsets.symmetric(vertical: 14, horizontal: 14));
}

// ─────────────────────────────────────────────────────────────────────────────
// Shared sub-widgets
// ─────────────────────────────────────────────────────────────────────────────

/// Section group header
class _GroupHeader extends StatelessWidget {
  final String title;
  final IconData icon;
  final bool isDark;
  const _GroupHeader(
      {required this.title, required this.icon, required this.isDark});

  @override
  Widget build(BuildContext context) {
    final tp     = context.watch<ThemeProvider>();
    final accent = tp.accentColor;
    return Row(children: [
      Container(
        width: 28, height: 28,
        decoration: BoxDecoration(
          gradient: AppColors.accentGradient(accent),
          borderRadius: BorderRadius.circular(8)),
        child: Icon(icon, color: Colors.white, size: 15)),
      const SizedBox(width: 10),
      Text(title, style: TextStyle(
        fontWeight: FontWeight.w800, fontSize: 13,
        color: isDark ? Colors.white : const Color(0xFF1E293B),
        letterSpacing: 0.3)),
      const SizedBox(width: 8),
      Expanded(child: Container(
        height: 1,
        decoration: BoxDecoration(
          gradient: LinearGradient(colors: [
            accent.withValues(alpha: 0.4),
            Colors.transparent,
          ])))),
    ]);
  }
}

/// Card container for settings groups
class _SettingCard extends StatelessWidget {
  final bool isDark;
  final double r;
  final Widget header;
  final Widget child;
  const _SettingCard({required this.isDark, required this.r,
      required this.header, required this.child});

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.all(16),
    decoration: BoxDecoration(
      color: isDark ? AppColors.darkCard : Colors.white,
      borderRadius: BorderRadius.circular(r),
      boxShadow: [BoxShadow(
        color: isDark ? Colors.black26 : AppColors.shadow,
        blurRadius: 10, offset: const Offset(0, 3))]),
    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      header, child]));
}

/// Single-row toggle tile
class _SettingTile extends StatelessWidget {
  final bool isDark;
  final double r;
  final Color accent;
  final Widget leading;
  final String title;
  final String subtitle;
  final Widget trailing;
  const _SettingTile({required this.isDark, required this.r,
      required this.accent, required this.leading, required this.title,
      required this.subtitle, required this.trailing});

  @override
  Widget build(BuildContext context) => Container(
    decoration: BoxDecoration(
      color: isDark ? AppColors.darkCard : Colors.white,
      borderRadius: BorderRadius.circular(r),
      boxShadow: [BoxShadow(
        color: isDark ? Colors.black26 : AppColors.shadow,
        blurRadius: 10, offset: const Offset(0, 3))]),
    child: ListTile(
      leading: leading,
      title: Text(title, style: TextStyle(fontWeight: FontWeight.w700,
          fontSize: 14,
          color: isDark ? Colors.white : AppColors.textPrimary)),
      subtitle: Text(subtitle, style: TextStyle(fontSize: 12,
          color: isDark ? Colors.white38 : Colors.grey[500])),
      trailing: trailing,
      contentPadding:
          const EdgeInsets.symmetric(horizontal: 16, vertical: 4),
      shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(r))));
}

/// Gradient icon box
class _GradientIcon extends StatelessWidget {
  final IconData icon;
  final Gradient gradient;
  final double size;
  const _GradientIcon(
      {required this.icon, required this.gradient, required this.size});

  @override
  Widget build(BuildContext context) => Container(
    width: 36, height: 36,
    decoration: BoxDecoration(
        gradient: gradient, borderRadius: BorderRadius.circular(10)),
    child: Icon(icon, color: Colors.white, size: size));
}

/// Password text field row
class _PassField extends StatelessWidget {
  final String label;
  final TextEditingController ctrl;
  final bool obscure;
  final Color accent;
  final bool isDark;
  final VoidCallback onToggle;
  const _PassField({required this.label, required this.ctrl,
      required this.obscure, required this.accent, required this.isDark,
      required this.onToggle});

  @override
  Widget build(BuildContext context) => TextField(
    controller: ctrl,
    obscureText: obscure,
    style: TextStyle(color: isDark ? Colors.white : AppColors.textPrimary),
    decoration: InputDecoration(
      labelText: label,
      labelStyle: TextStyle(color: accent.withValues(alpha: 0.7)),
      prefixIcon: Icon(Icons.lock_outline_rounded, color: accent, size: 20),
      suffixIcon: IconButton(
        icon: Icon(
            obscure ? Icons.visibility_off_rounded
                    : Icons.visibility_rounded,
            color: accent.withValues(alpha: 0.6), size: 20),
        onPressed: onToggle),
      filled: true,
      fillColor: accent.withValues(alpha: 0.06),
      border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(12),
          borderSide: BorderSide.none),
      enabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(12),
          borderSide: BorderSide(color: accent.withValues(alpha: 0.2))),
      focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(12),
          borderSide: BorderSide(color: accent, width: 2)),
      contentPadding:
          const EdgeInsets.symmetric(vertical: 14, horizontal: 14)));
}

/// Gradient action button
class _ActionButton extends StatelessWidget {
  final String label;
  final IconData icon;
  final Gradient gradient;
  final bool loading;
  final VoidCallback onPressed;
  const _ActionButton({required this.label, required this.icon,
      required this.gradient, required this.loading,
      required this.onPressed});

  @override
  Widget build(BuildContext context) {
    final r = context.watch<ThemeProvider>().cardRadius * 0.75;
    return Container(
      height: 48,
      decoration: BoxDecoration(
        gradient: loading ? null : gradient,
        color: loading ? Colors.grey[300] : null,
        borderRadius: BorderRadius.circular(r),
        boxShadow: loading ? null : [BoxShadow(
          color: (gradient as LinearGradient).colors.first
              .withValues(alpha: 0.35),
          blurRadius: 10, offset: const Offset(0, 4))]),
      child: ElevatedButton.icon(
        onPressed: loading ? null : onPressed,
        icon: loading
            ? SizedBox(width: 18, height: 18,
                child: CircularProgressIndicator(
                    strokeWidth: 2,
                    color: Colors.white.withValues(alpha: 0.8)))
            : Icon(icon, color: Colors.white, size: 18),
        label: Text(label, style: const TextStyle(
            fontWeight: FontWeight.w700, color: Colors.white)),
        style: ElevatedButton.styleFrom(
          backgroundColor: Colors.transparent,
          shadowColor: Colors.transparent,
          shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(r)))));
  }
}

/// Language selection tile
class _LangTile extends StatelessWidget {
  final String label;
  final String code;
  final String flag;
  final LanguageProvider lp;
  final Color accent;
  final bool isDark;
  const _LangTile({required this.label, required this.code,
      required this.flag, required this.lp, required this.accent,
      required this.isDark});

  @override
  Widget build(BuildContext context) {
    final selected = lp.lang == code;
    return AnimatedContainer(
      duration: const Duration(milliseconds: 200),
      margin: const EdgeInsets.only(bottom: 4),
      decoration: BoxDecoration(
        color: selected
            ? accent.withValues(alpha: 0.10)
            : Colors.transparent,
        borderRadius: BorderRadius.circular(10),
        border: selected
            ? Border.all(color: accent.withValues(alpha: 0.3))
            : null),
      child: ListTile(
        dense: true,
        contentPadding:
            const EdgeInsets.symmetric(horizontal: 8, vertical: 0),
        leading: Text(flag, style: const TextStyle(fontSize: 22)),
        title: Text(label, style: TextStyle(
          fontWeight: selected ? FontWeight.w800 : FontWeight.w500,
          fontSize: 13,
          color: selected ? accent
              : isDark ? Colors.white70 : AppColors.textPrimary)),
        trailing: selected
            ? Container(
                width: 22, height: 22,
                decoration: BoxDecoration(
                    gradient: AppColors.accentGradient(accent),
                    shape: BoxShape.circle),
                child: const Icon(Icons.check_rounded,
                    color: Colors.white, size: 13))
            : null,
        onTap: () => lp.setLanguage(code),
        shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(10))));
  }
}

/// Info key-value row
class _InfoRow extends StatelessWidget {
  final String label;
  final String value;
  final bool isDark;
  const _InfoRow(
      {required this.label, required this.value, required this.isDark});

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(bottom: 10),
    child: Row(children: [
      Text(label, style: TextStyle(
          fontSize: 12, fontWeight: FontWeight.w600,
          color: isDark ? Colors.white38 : Colors.grey[500])),
      const Spacer(),
      Text(value, style: TextStyle(
          fontSize: 12, fontWeight: FontWeight.w700,
          color: isDark ? Colors.white : AppColors.textPrimary)),
    ]));
}

// ─────────────────────────────────────────────────────────────────────────────
// Configure-section helpers
// ─────────────────────────────────────────────────────────────────────────────

/// Generic chip-row picker for int or record types.
class _ChipPicker<T> extends StatelessWidget {
  final List<T> options;
  final T value;
  final Color accent;
  final bool isDark;
  final void Function(T) onSelect;
  final String Function(T) labelOf;
  final T Function(T) valueOf;
  const _ChipPicker({
    required this.options, required this.value,
    required this.accent, required this.isDark,
    required this.onSelect, required this.labelOf,
    required this.valueOf,
  });

  @override
  Widget build(BuildContext context) => Wrap(
    spacing: 8, runSpacing: 8,
    children: options.map((o) {
      final sel = valueOf(o) == valueOf(value);
      return GestureDetector(
        onTap: () => onSelect(o),
        child: AnimatedContainer(
          duration: const Duration(milliseconds: 180),
          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
          decoration: BoxDecoration(
            gradient: sel ? AppColors.accentGradient(accent) : null,
            color: sel ? null
                : isDark ? Colors.white.withValues(alpha: 0.07)
                : Colors.grey.shade100,
            borderRadius: BorderRadius.circular(10),
            border: sel ? null : Border.all(
                color: isDark ? Colors.white12 : Colors.grey.shade300)),
          child: Text(labelOf(o), style: TextStyle(
            fontSize: 12,
            fontWeight: sel ? FontWeight.w800 : FontWeight.w500,
            color: sel ? Colors.white
                : isDark ? Colors.white60 : AppColors.textSecondary)),
        ),
      );
    }).toList(),
  );
}

/// Server mode selection button
class _ServerModeBtn extends StatelessWidget {
  final String label, sublabel;
  final bool active;
  final Color color;
  final VoidCallback onTap;
  const _ServerModeBtn({required this.label, required this.sublabel,
      required this.active, required this.color, required this.onTap});

  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    return GestureDetector(
      onTap: onTap,
      child: AnimatedContainer(
        duration: const Duration(milliseconds: 200),
        padding: const EdgeInsets.all(12),
        decoration: BoxDecoration(
          color: active
              ? color.withValues(alpha: 0.12)
              : isDark ? Colors.white.withValues(alpha: 0.04)
              : Colors.grey.shade50,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(
              color: active ? color : Colors.grey.shade300, width: 1.5)),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(label, style: TextStyle(fontSize: 12,
              fontWeight: FontWeight.w800,
              color: active ? color : Colors.grey)),
          const SizedBox(height: 3),
          Text(sublabel, style: TextStyle(fontSize: 10, color: Colors.grey[500]),
              overflow: TextOverflow.ellipsis),
          if (active) ...[
            const SizedBox(height: 6),
            Container(width: 20, height: 3,
                decoration: BoxDecoration(color: color,
                    borderRadius: BorderRadius.circular(4))),
          ],
        ]),
      ),
    );
  }
}

/// Editable local URL field
class _LocalUrlEditor extends StatefulWidget {
  final AppConfigService cfg;
  final Color accent;
  final bool isDark;
  const _LocalUrlEditor(
      {required this.cfg, required this.accent, required this.isDark});
  @override
  State<_LocalUrlEditor> createState() => _LocalUrlEditorState();
}

class _LocalUrlEditorState extends State<_LocalUrlEditor> {
  late TextEditingController _ctrl;

  @override
  void initState() {
    super.initState();
    _ctrl = TextEditingController(text: widget.cfg.customLocalUrl);
  }

  @override
  void dispose() { _ctrl.dispose(); super.dispose(); }

  @override
  Widget build(BuildContext context) => Row(children: [
    Expanded(child: TextField(
      controller: _ctrl,
      style: TextStyle(fontSize: 13,
          color: widget.isDark ? Colors.white : AppColors.textPrimary),
      decoration: InputDecoration(
        hintText: 'http://192.168.x.x:5000',
        hintStyle: TextStyle(fontSize: 12, color: Colors.grey[500]),
        prefixIcon: Icon(Icons.link_rounded, size: 18,
            color: widget.accent),
        contentPadding: const EdgeInsets.symmetric(
            vertical: 10, horizontal: 12),
        filled: true,
        fillColor: widget.isDark
            ? Colors.white.withValues(alpha: 0.06)
            : Colors.grey.shade50,
        border: OutlineInputBorder(
            borderRadius: BorderRadius.circular(10),
            borderSide: BorderSide.none),
        enabledBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(10),
            borderSide: BorderSide(
                color: widget.accent.withValues(alpha: 0.25))),
        focusedBorder: OutlineInputBorder(
            borderRadius: BorderRadius.circular(10),
            borderSide: BorderSide(
                color: widget.accent, width: 1.5)),
      ),
    )),
    const SizedBox(width: 8),
    GestureDetector(
      onTap: () {
        widget.cfg.setCustomLocalUrl(_ctrl.text);
        FocusScope.of(context).unfocus();
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(
          content: const Text('URL saved'),
          duration: const Duration(seconds: 1),
          behavior: SnackBarBehavior.floating,
          shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(12)),
        ));
      },
      child: Container(
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(
          gradient: AppColors.accentGradient(widget.accent),
          borderRadius: BorderRadius.circular(10)),
        child: const Icon(Icons.check_rounded,
            color: Colors.white, size: 18)),
    ),
    const SizedBox(width: 4),
    GestureDetector(
      onTap: () {
        Clipboard.setData(ClipboardData(text: _ctrl.text));
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(
          content: const Text('URL copied'),
          duration: const Duration(seconds: 1),
          behavior: SnackBarBehavior.floating,
          shape: RoundedRectangleBorder(
              borderRadius: BorderRadius.circular(12)),
        ));
      },
      child: Container(
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(
          color: widget.isDark
              ? Colors.white.withValues(alpha: 0.08)
              : Colors.grey.shade100,
          borderRadius: BorderRadius.circular(10)),
        child: Icon(Icons.copy_rounded, size: 16,
            color: Colors.grey[500])),
    ),
  ]);
}

/// Red/orange danger action tile
class _DangerTile extends StatelessWidget {
  final bool isDark;
  final double r;
  final IconData icon;
  final String title, subtitle;
  final Color color;
  final VoidCallback onTap;
  const _DangerTile({required this.isDark, required this.r,
      required this.icon, required this.title, required this.subtitle,
      required this.color, required this.onTap});

  @override
  Widget build(BuildContext context) => Container(
    decoration: BoxDecoration(
      borderRadius: BorderRadius.circular(r),
      border: Border.all(color: color.withValues(alpha: 0.4)),
      color: color.withValues(alpha: 0.05)),
    child: ListTile(
      leading: Container(
        width: 40, height: 40,
        decoration: BoxDecoration(
          color: color.withValues(alpha: 0.12),
          borderRadius: BorderRadius.circular(10)),
        child: Icon(icon, color: color, size: 20)),
      title: Text(title, style: TextStyle(
          color: color, fontWeight: FontWeight.w700, fontSize: 14)),
      subtitle: Text(subtitle, style: TextStyle(
          color: color.withValues(alpha: 0.7), fontSize: 11)),
      trailing: Icon(Icons.arrow_forward_ios_rounded,
          color: color.withValues(alpha: 0.6), size: 14),
      shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(r)),
      onTap: onTap,
    ),
  );
}
