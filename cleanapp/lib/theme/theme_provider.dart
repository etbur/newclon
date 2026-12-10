import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'app_colors.dart';

// ─────────────────────────────────────────────────────────────────────────────
// Accent-colour options exposed to the Settings screen
// ─────────────────────────────────────────────────────────────────────────────
class AccentOption {
  final String key;
  final String label;
  final Color color;
  const AccentOption({required this.key, required this.label, required this.color});
}

const List<AccentOption> kAccentOptions = [
  AccentOption(key: 'indigo',  label: 'Indigo',  color: Color(0xFF4F46E5)),
  AccentOption(key: 'violet',  label: 'Violet',  color: Color(0xFF7C3AED)),
  AccentOption(key: 'cyan',    label: 'Cyan',    color: Color(0xFF06B6D4)),
  AccentOption(key: 'emerald', label: 'Emerald', color: Color(0xFF10B981)),
  AccentOption(key: 'rose',    label: 'Rose',    color: Color(0xFFF43F5E)),
  AccentOption(key: 'orange',  label: 'Orange',  color: Color(0xFFF97316)),
  AccentOption(key: 'amber',   label: 'Amber',   color: Color(0xFFF59E0B)),
];

// ─────────────────────────────────────────────────────────────────────────────
// Card-radius presets
// ─────────────────────────────────────────────────────────────────────────────
enum RadiusPreset { sharp, normal, rounded, pill }

extension RadiusPresetX on RadiusPreset {
  String get label => const {
    RadiusPreset.sharp:   'Sharp',
    RadiusPreset.normal:  'Normal',
    RadiusPreset.rounded: 'Rounded',
    RadiusPreset.pill:    'Pill',
  }[this]!;

  double get value => const {
    RadiusPreset.sharp:   6.0,
    RadiusPreset.normal:  14.0,
    RadiusPreset.rounded: 20.0,
    RadiusPreset.pill:    32.0,
  }[this]!;
}

// ─────────────────────────────────────────────────────────────────────────────
// ThemeProvider — dark/light + accent + font scale + compact + radius
// ─────────────────────────────────────────────────────────────────────────────
class ThemeProvider extends ChangeNotifier {
  // ── State ──────────────────────────────────────────────────────────────────
  ThemeMode    _themeMode    = ThemeMode.light;
  String       _accentKey    = 'indigo';
  double       _fontScale    = 1.0;   // 0.85 / 1.0 / 1.15 / 1.30
  bool         _compactMode  = false;
  RadiusPreset _radiusPreset = RadiusPreset.rounded;
  bool         _useMaterial3 = true;

  // ── Getters ────────────────────────────────────────────────────────────────
  ThemeMode    get themeMode    => _themeMode;
  bool         get isDarkMode   => _themeMode == ThemeMode.dark;
  String       get accentKey    => _accentKey;
  double       get fontScale    => _fontScale;
  bool         get compactMode  => _compactMode;
  RadiusPreset get radiusPreset => _radiusPreset;
  bool         get useMaterial3 => _useMaterial3;

  /// The currently selected accent colour.
  Color get accentColor =>
      kAccentOptions.firstWhere(
        (o) => o.key == _accentKey,
        orElse: () => kAccentOptions.first,
      ).color;

  /// Resolved card corner radius from preset.
  double get cardRadius => _radiusPreset.value;

  /// Padding multiplier: compact → 0.75, normal → 1.0.
  double get densityFactor => _compactMode ? 0.75 : 1.0;

  // ── Font-scale presets (label → value) ────────────────────────────────────
  static const List<({String label, double value})> fontScaleOptions = [
    (label: 'Small',   value: 0.85),
    (label: 'Default', value: 1.00),
    (label: 'Large',   value: 1.15),
    (label: 'XLarge',  value: 1.30),
  ];

  // ── Constructor ───────────────────────────────────────────────────────────
  ThemeProvider() { _load(); }

  // ── Public setters (all persist immediately) ──────────────────────────────
  void toggleTheme(bool isDark) {
    _themeMode = isDark ? ThemeMode.dark : ThemeMode.light;
    _save(); notifyListeners();
  }

  void setAccent(String key) {
    if (_accentKey == key) return;
    _accentKey = key;
    _save(); notifyListeners();
  }

  void setFontScale(double scale) {
    if (_fontScale == scale) return;
    _fontScale = scale;
    _save(); notifyListeners();
  }

  void setCompactMode(bool compact) {
    if (_compactMode == compact) return;
    _compactMode = compact;
    _save(); notifyListeners();
  }

  void setRadiusPreset(RadiusPreset preset) {
    if (_radiusPreset == preset) return;
    _radiusPreset = preset;
    _save(); notifyListeners();
  }

  void setMaterial3(bool value) {
    if (_useMaterial3 == value) return;
    _useMaterial3 = value;
    _save(); notifyListeners();
  }

  // ── Build MaterialApp themes ──────────────────────────────────────────────

  /// Light theme, rebuilt whenever any setting changes.
  ThemeData lightTheme() => _build(Brightness.light);

  /// Dark theme, rebuilt whenever any setting changes.
  ThemeData darkTheme() => _build(Brightness.dark);

  ThemeData _build(Brightness brightness) {
    final isDark = brightness == Brightness.dark;
    final accent = accentColor;
    final radius = cardRadius;

    final scheme = ColorScheme.fromSeed(
      brightness: brightness,
      seedColor: accent,
      primary: accent,
      secondary: AppColors.secondary,
      surface: isDark ? AppColors.darkSurface : AppColors.surface,
      error: AppColors.error,
    );

    final textTheme = _scaledTextTheme(brightness);

    return ThemeData(
      useMaterial3: _useMaterial3,
      brightness: brightness,
      colorScheme: scheme,
      fontFamily: 'Inter',
      textTheme: textTheme,
      scaffoldBackgroundColor: isDark ? AppColors.darkBg : AppColors.background,
      appBarTheme: AppBarTheme(
        centerTitle: false,
        elevation: 0,
        backgroundColor: isDark ? AppColors.darkSurface : AppColors.surface,
        foregroundColor: isDark ? Colors.white : AppColors.textPrimary,
        titleTextStyle: TextStyle(
          fontFamily: 'Inter',
          fontWeight: FontWeight.w800,
          fontSize: 18 * _fontScale,
          color: isDark ? Colors.white : AppColors.textPrimary,
        ),
      ),
      cardTheme: CardThemeData(
        elevation: 0,
        color: isDark ? AppColors.darkCard : Colors.white,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(radius),
        ),
        margin: EdgeInsets.only(bottom: _compactMode ? 8 : 14),
      ),
      chipTheme: ChipThemeData(
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(radius * 0.6),
        ),
      ),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: isDark
            ? Colors.white.withValues(alpha: 0.07)
            : Colors.grey.withValues(alpha: 0.08),
        border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(radius * 0.75),
          borderSide: BorderSide.none,
        ),
        focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(radius * 0.75),
          borderSide: BorderSide(color: accent, width: 2),
        ),
        labelStyle: const TextStyle(color: AppColors.textHint),
        contentPadding: EdgeInsets.symmetric(
          vertical: _compactMode ? 10 : 14,
          horizontal: 14,
        ),
      ),
      elevatedButtonTheme: ElevatedButtonThemeData(
        style: ElevatedButton.styleFrom(
          backgroundColor: accent,
          foregroundColor: Colors.white,
          elevation: 0,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(radius * 0.75),
          ),
          padding: EdgeInsets.symmetric(
            vertical: _compactMode ? 12 : 16,
            horizontal: 20,
          ),
          textStyle: TextStyle(
            fontWeight: FontWeight.w700,
            fontSize: 15 * _fontScale,
          ),
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(radius * 0.75),
          ),
          padding: EdgeInsets.symmetric(
            vertical: _compactMode ? 12 : 16,
            horizontal: 20,
          ),
          textStyle: TextStyle(
            fontWeight: FontWeight.w600,
            fontSize: 15 * _fontScale,
          ),
        ),
      ),
      dividerTheme: DividerThemeData(
        color: isDark ? AppColors.darkBorder : AppColors.divider,
        thickness: 1,
      ),
      bottomNavigationBarTheme: BottomNavigationBarThemeData(
        backgroundColor: isDark ? AppColors.darkSurface : Colors.white,
      ),
    );
  }

  TextTheme _scaledTextTheme(Brightness brightness) {
    final base = brightness == Brightness.dark
        ? ThemeData.dark().textTheme
        : ThemeData.light().textTheme;

    // TextTheme.apply crashes when fontSizeFactor != 1.0 and any style has
    // fontSize == null. Manually scale only styles that already have a size.
    if (_fontScale == 1.0) {
      return base.apply(fontFamily: 'Inter');
    }

    TextStyle scale(TextStyle? s) {
      if (s == null) return const TextStyle(fontFamily: 'Inter');
      return s.copyWith(
        fontFamily: 'Inter',
        fontSize: s.fontSize != null ? s.fontSize! * _fontScale : null,
      );
    }

    return TextTheme(
      displayLarge:   scale(base.displayLarge),
      displayMedium:  scale(base.displayMedium),
      displaySmall:   scale(base.displaySmall),
      headlineLarge:  scale(base.headlineLarge),
      headlineMedium: scale(base.headlineMedium),
      headlineSmall:  scale(base.headlineSmall),
      titleLarge:     scale(base.titleLarge),
      titleMedium:    scale(base.titleMedium),
      titleSmall:     scale(base.titleSmall),
      bodyLarge:      scale(base.bodyLarge),
      bodyMedium:     scale(base.bodyMedium),
      bodySmall:      scale(base.bodySmall),
      labelLarge:     scale(base.labelLarge),
      labelMedium:    scale(base.labelMedium),
      labelSmall:     scale(base.labelSmall),
    );
  }

  // ── Persistence ───────────────────────────────────────────────────────────
  Future<void> _load() async {
    try {
      final p = await SharedPreferences.getInstance();
      _themeMode    = (p.getBool('isDarkMode') ?? false)
          ? ThemeMode.dark : ThemeMode.light;
      _accentKey    = p.getString('accentKey')   ?? 'indigo';
      _fontScale    = p.getDouble('fontScale')   ?? 1.0;
      _compactMode  = p.getBool('compactMode')   ?? false;
      _useMaterial3 = p.getBool('useMaterial3')  ?? true;
      final ri      = p.getInt('radiusPreset')   ?? 2;
      _radiusPreset = RadiusPreset.values[ri.clamp(0, RadiusPreset.values.length - 1)];
      notifyListeners();
    } catch (e) {
      debugPrint('ThemeProvider load error: $e');
    }
  }

  Future<void> _save() async {
    try {
      final p = await SharedPreferences.getInstance();
      await p.setBool('isDarkMode',    isDarkMode);
      await p.setString('accentKey',   _accentKey);
      await p.setDouble('fontScale',   _fontScale);
      await p.setBool('compactMode',   _compactMode);
      await p.setBool('useMaterial3',  _useMaterial3);
      await p.setInt('radiusPreset',   _radiusPreset.index);
    } catch (e) {
      debugPrint('ThemeProvider save error: $e');
    }
  }
}
