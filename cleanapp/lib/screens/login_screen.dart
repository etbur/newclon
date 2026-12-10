import 'dart:math' as math;
import 'dart:ui';
import 'package:flutter/material.dart';
import 'package:flutter/scheduler.dart';
import 'package:flutter_animate/flutter_animate.dart';
import 'package:provider/provider.dart';
import '../services/auth_service.dart';
import '../theme/theme_provider.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});
  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen>
    with TickerProviderStateMixin {
  final _usernameCtrl = TextEditingController();
  final _passCtrl = TextEditingController();
  final _userFocus = FocusNode();
  final _passFocus = FocusNode();
  bool _obscure = true;
  bool _loading = false;
  bool _userFocused = false;
  bool _passFocused = false;
  bool _rememberMe = true;

  late final AnimationController _bgCtrl;
  late final Animation<double> _bgAnim;
  late final AnimationController _bubbleCtrl;
  late final AnimationController _shimmerCtrl;

  @override
  void initState() {
    super.initState();

    _bgCtrl = AnimationController(
      vsync: this,
      duration: const Duration(seconds: 9),
    )..repeat(reverse: true);
    _bgAnim = CurvedAnimation(parent: _bgCtrl, curve: Curves.easeInOut);

    _bubbleCtrl = AnimationController(
      vsync: this,
      duration: const Duration(seconds: 14),
    )..repeat();

    _shimmerCtrl = AnimationController(
      vsync: this,
      duration: const Duration(seconds: 3),
    )..repeat();

    _userFocus.addListener(() {
      SchedulerBinding.instance.addPostFrameCallback(
        (_) => setState(() => _userFocused = _userFocus.hasFocus),
      );
    });
    _passFocus.addListener(() {
      SchedulerBinding.instance.addPostFrameCallback(
        (_) => setState(() => _passFocused = _passFocus.hasFocus),
      );
    });

    _loadSavedCredentials();
  }

  Future<void> _loadSavedCredentials() async {
    final auth = Provider.of<AuthService>(context, listen: false);
    final u = await auth.getSavedUsername();
    final p = await auth.getSavedPassword();
    final r = await auth.getRememberMe();
    if (mounted) {
      setState(() {
        if (u != null && u.isNotEmpty) _usernameCtrl.text = u;
        if (p != null && p.isNotEmpty) _passCtrl.text = p;
        _rememberMe = r;
      });
    }
  }

  @override
  void dispose() {
    _bgCtrl.dispose();
    _bubbleCtrl.dispose();
    _shimmerCtrl.dispose();
    _usernameCtrl.dispose();
    _passCtrl.dispose();
    _userFocus.dispose();
    _passFocus.dispose();
    super.dispose();
  }

  Future<void> _login() async {
    if (_usernameCtrl.text.trim().isEmpty || _passCtrl.text.trim().isEmpty) {
      _snack('Please enter your username and password');
      return;
    }
    setState(() => _loading = true);
    final auth = Provider.of<AuthService>(context, listen: false);
    final ok = await auth.login(
      _usernameCtrl.text.trim(),
      _passCtrl.text.trim(),
      remember: _rememberMe,
    );
    if (mounted) {
      setState(() => _loading = false);
      if (!ok) _snack(auth.lastError ?? 'Login failed. Please try again.');
    }
  }

  void _snack(String msg) => ScaffoldMessenger.of(context).showSnackBar(
    SnackBar(
      content: Row(
        children: [
          Container(
            width: 28,
            height: 28,
            decoration: BoxDecoration(
              color: Colors.white.withValues(alpha: 0.2),
              borderRadius: BorderRadius.circular(8),
            ),
            child: const Icon(
              Icons.error_outline_rounded,
              color: Colors.white,
              size: 16,
            ),
          ),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              msg,
              style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600),
            ),
          ),
        ],
      ),
      behavior: SnackBarBehavior.floating,
      backgroundColor: Colors.redAccent.shade700,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
      margin: const EdgeInsets.all(16),
      duration: const Duration(seconds: 4),
    ),
  );

  void _toggleObscure() => SchedulerBinding.instance.addPostFrameCallback(
    (_) => setState(() => _obscure = !_obscure),
  );

  // ── Build ──────────────────────────────────────────────────────────────────
  @override
  Widget build(BuildContext context) {
    final size = MediaQuery.of(context).size;
    final isWide = size.width > 640;
    final tp = context.watch<ThemeProvider>();

    return Scaffold(
      body: AnimatedBuilder(
        animation: _bgAnim,
        builder: (_, _) {
          final t = _bgAnim.value;
          return Container(
            decoration: BoxDecoration(
              gradient: LinearGradient(
                begin: Alignment.lerp(
                  Alignment.topLeft,
                  Alignment.topCenter,
                  t,
                )!,
                end: Alignment.lerp(
                  Alignment.bottomRight,
                  Alignment.bottomLeft,
                  t,
                )!,
                colors: [
                  Color.lerp(
                    const Color(0xFF4C1D95),
                    const Color(0xFF1D4ED8),
                    t,
                  )!,
                  Color.lerp(
                    const Color(0xFF7C3AED),
                    const Color(0xFF4F46E5),
                    t,
                  )!,
                  Color.lerp(
                    const Color(0xFFDB2777),
                    const Color(0xFF7C3AED),
                    t,
                  )!,
                ],
              ),
            ),
            child: Stack(
              children: [
                // Animated bubbles
                ..._buildBubbles(size),
                // Grid overlay
                Positioned.fill(child: CustomPaint(painter: _GridPainter())),
                // Shimmer arc
                Positioned.fill(
                  child: AnimatedBuilder(
                    animation: _shimmerCtrl,
                    builder: (_, _) => CustomPaint(
                      painter: _ShimmerPainter(_shimmerCtrl.value),
                    ),
                  ),
                ),
                // Content
                SafeArea(
                  child: isWide
                      ? _WideLayout(
                          usernameCtrl: _usernameCtrl,
                          passCtrl: _passCtrl,
                          userFocus: _userFocus,
                          passFocus: _passFocus,
                          userFocused: _userFocused,
                          passFocused: _passFocused,
                          obscure: _obscure,
                          loading: _loading,
                          tp: tp,
                          rememberMe: _rememberMe,
                          onToggleRememberMe: () => setState(() => _rememberMe = !_rememberMe),
                          onToggleObscure: _toggleObscure,
                          onLogin: _login,
                        )
                      : _NarrowLayout(
                          usernameCtrl: _usernameCtrl,
                          passCtrl: _passCtrl,
                          userFocus: _userFocus,
                          passFocus: _passFocus,
                          userFocused: _userFocused,
                          passFocused: _passFocused,
                          obscure: _obscure,
                          loading: _loading,
                          tp: tp,
                          rememberMe: _rememberMe,
                          onToggleRememberMe: () => setState(() => _rememberMe = !_rememberMe),
                          onToggleObscure: _toggleObscure,
                          onLogin: _login,
                        ),
                ),
              ],
            ),
          );
        },
      ),
    );
  }

  List<Widget> _buildBubbles(Size size) {
    const specs = [
      (dx: 0.08, dy: 0.12, r: 130.0, speed: 0.28, opacity: 0.06),
      (dx: 0.82, dy: 0.07, r: 95.0, speed: 0.45, opacity: 0.07),
      (dx: 0.68, dy: 0.52, r: 170.0, speed: 0.18, opacity: 0.05),
      (dx: 0.12, dy: 0.72, r: 110.0, speed: 0.38, opacity: 0.06),
      (dx: 0.48, dy: 0.28, r: 75.0, speed: 0.55, opacity: 0.08),
      (dx: 0.88, dy: 0.82, r: 140.0, speed: 0.22, opacity: 0.05),
      (dx: 0.35, dy: 0.88, r: 80.0, speed: 0.5, opacity: 0.07),
    ];

    return specs
        .map(
          (s) => AnimatedBuilder(
            animation: _bubbleCtrl,
            builder: (_, _) {
              final t = _bubbleCtrl.value;
              final wave = math.sin((t * 2 * math.pi) * s.speed + s.dx * 10);
              return Positioned(
                left: size.width * s.dx + wave * 20,
                top:
                    size.height * s.dy +
                    math.cos(t * 2 * math.pi * s.speed) * 16,
                child: Container(
                  width: s.r,
                  height: s.r,
                  decoration: BoxDecoration(
                    shape: BoxShape.circle,
                    gradient: RadialGradient(
                      colors: [
                        Colors.white.withValues(alpha: s.opacity * 1.5),
                        Colors.white.withValues(alpha: 0),
                      ],
                    ),
                    border: Border.all(
                      color: Colors.white.withValues(alpha: s.opacity * 1.5),
                      width: 1,
                    ),
                  ),
                ),
              );
            },
          ),
        )
        .toList();
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Grid painter
// ─────────────────────────────────────────────────────────────────────────────
class _GridPainter extends CustomPainter {
  @override
  void paint(Canvas canvas, Size size) {
    final paint = Paint()
      ..color = Colors.white.withValues(alpha: 0.035)
      ..strokeWidth = 1;
    const step = 56.0;
    for (double x = 0; x < size.width; x += step) {
      canvas.drawLine(Offset(x, 0), Offset(x, size.height), paint);
    }
    for (double y = 0; y < size.height; y += step) {
      canvas.drawLine(Offset(0, y), Offset(size.width, y), paint);
    }
  }

  @override
  bool shouldRepaint(covariant CustomPainter old) => false;
}

// ─────────────────────────────────────────────────────────────────────────────
// Shimmer arc painter
// ─────────────────────────────────────────────────────────────────────────────
class _ShimmerPainter extends CustomPainter {
  final double progress;
  _ShimmerPainter(this.progress);

  @override
  void paint(Canvas canvas, Size size) {
    final cx = size.width * 0.5;
    final cy = size.height * 0.15;
    final rad = size.width * 0.7;
    final pos = progress;

    final paint = Paint()
      ..shader = SweepGradient(
        center: Alignment.center,
        startAngle: 0,
        endAngle: math.pi * 2,
        colors: [
          Colors.transparent,
          Colors.white.withValues(alpha: 0.06),
          Colors.transparent,
        ],
        stops: [
          pos - 0.05 < 0 ? 0.0 : pos - 0.05,
          pos,
          pos + 0.05 > 1 ? 1.0 : pos + 0.05,
        ],
        transform: GradientRotation(pos * math.pi * 2),
      ).createShader(Rect.fromCircle(center: Offset(cx, cy), radius: rad))
      ..style = PaintingStyle.stroke
      ..strokeWidth = rad * 0.6
      ..maskFilter = const MaskFilter.blur(BlurStyle.normal, 28);

    canvas.drawCircle(Offset(cx, cy), rad, paint);
  }

  @override
  bool shouldRepaint(_ShimmerPainter old) => old.progress != progress;
}

// ─────────────────────────────────────────────────────────────────────────────
// Shared login card
// ─────────────────────────────────────────────────────────────────────────────
class _LoginCard extends StatelessWidget {
  final TextEditingController usernameCtrl;
  final TextEditingController passCtrl;
  final FocusNode userFocus;
  final FocusNode passFocus;
  final bool userFocused;
  final bool passFocused;
  final bool obscure;
  final bool loading;
  final ThemeProvider tp;
  final bool rememberMe;
  final VoidCallback onToggleRememberMe;
  final VoidCallback onToggleObscure;
  final VoidCallback onLogin;

  const _LoginCard({
    required this.usernameCtrl,
    required this.passCtrl,
    required this.userFocus,
    required this.passFocus,
    required this.userFocused,
    required this.passFocused,
    required this.obscure,
    required this.loading,
    required this.tp,
    required this.rememberMe,
    required this.onToggleRememberMe,
    required this.onToggleObscure,
    required this.onLogin,
  });

  @override
  Widget build(BuildContext context) {
    final accent = tp.accentColor;
    final r = tp.cardRadius;

    return ClipRRect(
          borderRadius: BorderRadius.circular(r + 6),
          child: BackdropFilter(
            filter: ImageFilter.blur(sigmaX: 22, sigmaY: 22),
            child: Container(
              decoration: BoxDecoration(
                color: Colors.white.withValues(alpha: 0.11),
                borderRadius: BorderRadius.circular(r + 6),
                border: Border.all(
                  color: Colors.white.withValues(alpha: 0.22),
                  width: 1.5,
                ),
              ),
              padding: const EdgeInsets.all(28),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                mainAxisSize: MainAxisSize.min,
                children: [
                  // ── Card header ──────────────────────────────────────
                  Row(
                    children: [
                      Container(
                        width: 50,
                        height: 50,
                        decoration: BoxDecoration(
                          color: Colors.white.withValues(alpha: 0.18),
                          borderRadius: BorderRadius.circular(14),
                          border: Border.all(
                            color: Colors.white.withValues(alpha: 0.3),
                          ),
                        ),
                         child: Image.asset('assets/logo.png', width: 26, height: 26, fit: BoxFit.contain),




                      ),
                      const SizedBox(width: 14),
                      Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            'Welcome back 👋',
                            style: TextStyle(
                              color: Colors.white.withValues(alpha: 0.75),
                              fontSize: 12,
                              fontWeight: FontWeight.w500,
                            ),
                          ),
                          const Text(
                            'Sign In',
                            style: TextStyle(
                              color: Colors.white,
                              fontSize: 24,
                              fontWeight: FontWeight.w900,
                              letterSpacing: 0.3,
                              height: 1.1,
                            ),
                          ),
                        ],
                      ),
                    ],
                  ),

                  const SizedBox(height: 28),

                  // ── Username field ────────────────────────────────────
                  _FieldLabel(label: 'Username'),
                  const SizedBox(height: 7),
                  _GlassField(
                    controller: usernameCtrl,
                    focusNode: userFocus,
                    isFocused: userFocused,
                    hint: 'Enter your username',
                    icon: Icons.person_outline_rounded,
                    keyboard: TextInputType.text,
                    textInputAction: TextInputAction.next,
                    onSubmitted: (_) => passFocus.requestFocus(),
                  ),

                  const SizedBox(height: 16),

                  // ── Password field ────────────────────────────────────
                  _FieldLabel(label: 'Password'),
                  const SizedBox(height: 7),
                  _GlassField(
                    controller: passCtrl,
                    focusNode: passFocus,
                    isFocused: passFocused,
                    hint: '••••••••',
                    icon: Icons.lock_outline_rounded,
                    obscure: obscure,
                    textInputAction: TextInputAction.done,
                    onSubmitted: (_) => onLogin(),
                    suffix: GestureDetector(
                      onTap: onToggleObscure,
                      child: AnimatedSwitcher(
                        duration: const Duration(milliseconds: 200),
                        child: Icon(
                          obscure
                              ? Icons.visibility_off_outlined
                              : Icons.visibility_outlined,
                          key: ValueKey(obscure),
                          color: Colors.white54,
                          size: 20,
                        ),
                      ),
                    ),
                  ),

                  const SizedBox(height: 16),

                  // ── Remember credentials & Stay signed in ─────────────
                  GestureDetector(
                    onTap: onToggleRememberMe,
                    behavior: HitTestBehavior.opaque,
                    child: Row(
                      children: [
                        AnimatedContainer(
                          duration: const Duration(milliseconds: 180),
                          width: 22,
                          height: 22,
                          decoration: BoxDecoration(
                            color: rememberMe
                                ? Colors.white
                                : Colors.white.withValues(alpha: 0.12),
                            borderRadius: BorderRadius.circular(7),
                            border: Border.all(
                              color: rememberMe
                                  ? Colors.white
                                  : Colors.white.withValues(alpha: 0.35),
                              width: 1.5,
                            ),
                          ),
                          child: rememberMe
                              ? Icon(
                                  Icons.check_rounded,
                                  size: 16,
                                  color: accent,
                                )
                              : null,
                        ),
                        const SizedBox(width: 10),
                        Expanded(
                          child: Text(
                            'Remember password & stay signed in',
                            style: TextStyle(
                              color: Colors.white.withValues(alpha: 0.9),
                              fontSize: 12.5,
                              fontWeight: FontWeight.w600,
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),

                  const SizedBox(height: 24),

                  // ── Sign-in button ────────────────────────────────────
                  SizedBox(
                    width: double.infinity,
                    height: 54,
                    child: ElevatedButton(
                      onPressed: loading ? null : onLogin,
                      style: ElevatedButton.styleFrom(
                        backgroundColor: Colors.white,
                        foregroundColor: accent,
                        disabledBackgroundColor: Colors.white38,
                        elevation: 0,
                        shadowColor: Colors.transparent,
                        shape: RoundedRectangleBorder(
                          borderRadius: BorderRadius.circular(r),
                        ),
                      ),
                      child: loading
                          ? Row(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                SizedBox(
                                  width: 20,
                                  height: 20,
                                  child: CircularProgressIndicator(
                                    strokeWidth: 2.5,
                                    color: accent,
                                  ),
                                ),
                                const SizedBox(width: 12),
                                Text(
                                  'Signing in...',
                                  style: TextStyle(
                                    fontWeight: FontWeight.w700,
                                    fontSize: 15,
                                    color: accent,
                                  ),
                                ),
                              ],
                            )
                          : Row(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                Text(
                                  'Sign In',
                                  style: TextStyle(
                                    fontWeight: FontWeight.w900,
                                    fontSize: 16,
                                    color: accent,
                                    letterSpacing: 0.5,
                                  ),
                                ),
                                const SizedBox(width: 8),
                                Icon(
                                  Icons.arrow_forward_rounded,
                                  color: accent,
                                  size: 20,
                                ),
                              ],
                            ),
                    ),
                  ),

                  const SizedBox(height: 22),

                  // ── Footer divider ────────────────────────────────────
                  Row(
                    children: [
                      Expanded(
                        child: Divider(
                          color: Colors.white.withValues(alpha: 0.2),
                        ),
                      ),
                      Padding(
                        padding: const EdgeInsets.symmetric(horizontal: 12),
                        child: Text(
                          'Yeka Sub-City Cleaning',
                          style: TextStyle(
                            color: Colors.white.withValues(alpha: 0.45),
                            fontSize: 11,
                            fontWeight: FontWeight.w500,
                          ),
                        ),
                      ),
                      Expanded(
                        child: Divider(
                          color: Colors.white.withValues(alpha: 0.2),
                        ),
                      ),
                    ],
                  ),
                ],
              ),
            ),
          ),
        )
        .animate()
        .fadeIn(delay: 180.ms, duration: 420.ms)
        .slideY(begin: 0.1, duration: 420.ms, curve: Curves.easeOut);
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Field label
// ─────────────────────────────────────────────────────────────────────────────
class _FieldLabel extends StatelessWidget {
  final String label;
  const _FieldLabel({required this.label});

  @override
  Widget build(BuildContext context) => Text(
    label,
    style: TextStyle(
      color: Colors.white.withValues(alpha: 0.85),
      fontSize: 12,
      fontWeight: FontWeight.w700,
      letterSpacing: 0.4,
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Glass text field — animated focus border
// ─────────────────────────────────────────────────────────────────────────────
class _GlassField extends StatelessWidget {
  final TextEditingController controller;
  final FocusNode focusNode;
  final bool isFocused;
  final String hint;
  final IconData icon;
  final bool obscure;
  final TextInputType? keyboard;
  final TextInputAction? textInputAction;
  final Widget? suffix;
  final ValueChanged<String>? onSubmitted;

  const _GlassField({
    required this.controller,
    required this.focusNode,
    required this.isFocused,
    required this.hint,
    required this.icon,
    this.obscure = false,
    this.keyboard,
    this.textInputAction,
    this.suffix,
    this.onSubmitted,
  });

  @override
  Widget build(BuildContext context) => AnimatedContainer(
    duration: const Duration(milliseconds: 180),
    decoration: BoxDecoration(
      borderRadius: BorderRadius.circular(14),
      border: Border.all(
        color: isFocused
            ? Colors.white.withValues(alpha: 0.7)
            : Colors.white.withValues(alpha: 0.2),
        width: isFocused ? 1.5 : 1,
      ),
      boxShadow: isFocused
          ? [
              BoxShadow(
                color: Colors.white.withValues(alpha: 0.1),
                blurRadius: 12,
                spreadRadius: 1,
              ),
            ]
          : [],
    ),
    child: TextField(
      controller: controller,
      focusNode: focusNode,
      obscureText: obscure,
      keyboardType: keyboard,
      textInputAction: textInputAction,
      onSubmitted: onSubmitted,
      style: const TextStyle(
        color: Colors.white,
        fontSize: 15,
        fontWeight: FontWeight.w500,
      ),
      cursorColor: Colors.white70,
      decoration: InputDecoration(
        hintText: hint,
        hintStyle: TextStyle(
          color: Colors.white.withValues(alpha: 0.38),
          fontSize: 14,
        ),
        prefixIcon: Padding(
          padding: const EdgeInsets.only(left: 4),
          child: Icon(icon, color: Colors.white60, size: 20),
        ),
        suffixIcon: suffix != null
            ? Padding(padding: const EdgeInsets.only(right: 10), child: suffix)
            : null,
        filled: true,
        fillColor: Colors.white.withValues(alpha: 0.1),
        border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide.none,
        ),
        enabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide.none,
        ),
        focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide.none,
        ),
        contentPadding: const EdgeInsets.symmetric(
          vertical: 16,
          horizontal: 16,
        ),
      ),
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Hero left panel (wide layout)
// ─────────────────────────────────────────────────────────────────────────────
class _HeroPanel extends StatelessWidget {
  const _HeroPanel();

  @override
  Widget build(BuildContext context) => Column(
    mainAxisAlignment: MainAxisAlignment.center,
    children: [
      // Logo
      Container(
        width: 100,
        height: 100,
        decoration: BoxDecoration(
          color: Colors.white.withValues(alpha: 0.16),
          borderRadius: BorderRadius.circular(28),
          border: Border.all(
            color: Colors.white.withValues(alpha: 0.3),
            width: 1.5,
          ),
          boxShadow: [
            BoxShadow(
              color: Colors.black.withValues(alpha: 0.2),
              blurRadius: 28,
              offset: const Offset(0, 8),
            ),
          ],
        ),
        child: Image.asset('assets/logo.png', width: 52, height: 52, fit: BoxFit.contain),




      ).animate().scale(duration: 500.ms, curve: Curves.easeOutBack).fadeIn(),

      const SizedBox(height: 24),

      const Text(
        'Yeka Cleaning',
        style: TextStyle(
          fontSize: 40,
          fontWeight: FontWeight.w900,
          color: Colors.white,
          letterSpacing: 1,
        ),
      ).animate().fadeIn(delay: 150.ms).slideY(begin: 0.15),

      const SizedBox(height: 8),

      Text(
        'Yeka Cleaning Management\nSystem',
        textAlign: TextAlign.center,
        style: TextStyle(
          fontSize: 14,
          color: Colors.white.withValues(alpha: 0.7),
          letterSpacing: 0.3,
          height: 1.4,
        ),
      ).animate().fadeIn(delay: 220.ms),

      const SizedBox(height: 48),

      // Feature pills
      Wrap(
        spacing: 12,
        runSpacing: 10,
        alignment: WrapAlignment.center,
        children: const [
          _FeaturePill(icon: Icons.people_alt_rounded, label: '8+ Roles'),
          _FeaturePill(icon: Icons.language_rounded, label: '5 Languages'),
          _FeaturePill(icon: Icons.sync_rounded, label: 'Live Sync'),
          _FeaturePill(icon: Icons.analytics_rounded, label: 'Reports'),
        ],
      ).animate().fadeIn(delay: 300.ms).slideY(begin: 0.1),
    ],
  );
}

class _FeaturePill extends StatelessWidget {
  final IconData icon;
  final String label;
  const _FeaturePill({required this.icon, required this.label});

  @override
  Widget build(BuildContext context) => ClipRRect(
    borderRadius: BorderRadius.circular(20),
    child: BackdropFilter(
      filter: ImageFilter.blur(sigmaX: 8, sigmaY: 8),
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 8),
        decoration: BoxDecoration(
          color: Colors.white.withValues(alpha: 0.12),
          borderRadius: BorderRadius.circular(20),
          border: Border.all(
            color: Colors.white.withValues(alpha: 0.2),
            width: 1,
          ),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(icon, color: Colors.white70, size: 14),
            const SizedBox(width: 6),
            Text(
              label,
              style: TextStyle(
                color: Colors.white.withValues(alpha: 0.85),
                fontSize: 12,
                fontWeight: FontWeight.w600,
              ),
            ),
          ],
        ),
      ),
    ),
  );
}

// ─────────────────────────────────────────────────────────────────────────────
// Narrow layout (phone)
// ─────────────────────────────────────────────────────────────────────────────
class _NarrowLayout extends StatelessWidget {
  final TextEditingController usernameCtrl;
  final TextEditingController passCtrl;
  final FocusNode userFocus;
  final FocusNode passFocus;
  final bool userFocused;
  final bool passFocused;
  final bool obscure;
  final bool loading;
  final ThemeProvider tp;
  final bool rememberMe;
  final VoidCallback onToggleRememberMe;
  final VoidCallback onToggleObscure;
  final VoidCallback onLogin;

  const _NarrowLayout({
    required this.usernameCtrl,
    required this.passCtrl,
    required this.userFocus,
    required this.passFocus,
    required this.userFocused,
    required this.passFocused,
    required this.obscure,
    required this.loading,
    required this.tp,
    required this.rememberMe,
    required this.onToggleRememberMe,
    required this.onToggleObscure,
    required this.onLogin,
  });

  @override
  Widget build(BuildContext context) {
    return SingleChildScrollView(
      physics: const BouncingScrollPhysics(),
      padding: const EdgeInsets.symmetric(horizontal: 22),
      child: Column(
        children: [
          const SizedBox(height: 52),

          // Compact hero
          Container(
            width: 80,
            height: 80,
            decoration: BoxDecoration(
              color: Colors.white.withValues(alpha: 0.18),
              borderRadius: BorderRadius.circular(24),
              border: Border.all(
                color: Colors.white.withValues(alpha: 0.3),
                width: 1.5,
              ),
              boxShadow: [
                BoxShadow(
                  color: Colors.black.withValues(alpha: 0.15),
                  blurRadius: 18,
                  offset: const Offset(0, 6),
                ),
              ],
            ),
            child: Image.asset('assets/logo.png', width: 42, height: 42, fit: BoxFit.contain),
          ).animate().scale(duration: 450.ms, curve: Curves.easeOutBack),

          const SizedBox(height: 16),

          const Text(
            'Yeka Cleaning',
            style: TextStyle(
              fontSize: 30,
              fontWeight: FontWeight.w900,
              color: Colors.white,
              letterSpacing: 0.8,
            ),
          ).animate().fadeIn(delay: 100.ms).slideY(begin: 0.15),

          const SizedBox(height: 4),

          Text(
            'Yeka Cleaning Management',
            style: TextStyle(
              fontSize: 13,
              color: Colors.white.withValues(alpha: 0.68),
              letterSpacing: 0.2,
            ),
          ).animate().fadeIn(delay: 160.ms),

          const SizedBox(height: 36),

          _LoginCard(
            usernameCtrl: usernameCtrl,
            passCtrl: passCtrl,
            userFocus: userFocus,
            passFocus: passFocus,
            userFocused: userFocused,
            passFocused: passFocused,
            obscure: obscure,
            loading: loading,
            tp: tp,
            rememberMe: rememberMe,
            onToggleRememberMe: onToggleRememberMe,
            onToggleObscure: onToggleObscure,
            onLogin: onLogin,
          ),

          const SizedBox(height: 36),
        ],
      ),
    );
  }
}

// ─────────────────────────────────────────────────────────────────────────────
// Wide layout (tablet / desktop)
// ─────────────────────────────────────────────────────────────────────────────
class _WideLayout extends StatelessWidget {
  final TextEditingController usernameCtrl;
  final TextEditingController passCtrl;
  final FocusNode userFocus;
  final FocusNode passFocus;
  final bool userFocused;
  final bool passFocused;
  final bool obscure;
  final bool loading;
  final ThemeProvider tp;
  final bool rememberMe;
  final VoidCallback onToggleRememberMe;
  final VoidCallback onToggleObscure;
  final VoidCallback onLogin;

  const _WideLayout({
    required this.usernameCtrl,
    required this.passCtrl,
    required this.userFocus,
    required this.passFocus,
    required this.userFocused,
    required this.passFocused,
    required this.obscure,
    required this.loading,
    required this.tp,
    required this.rememberMe,
    required this.onToggleRememberMe,
    required this.onToggleObscure,
    required this.onLogin,
  });

  @override
  Widget build(BuildContext context) => Row(
    children: [
      const Expanded(child: _HeroPanel()),
      SizedBox(
        width: 430,
        child: SingleChildScrollView(
          padding: const EdgeInsets.symmetric(horizontal: 32, vertical: 48),
          child: _LoginCard(
            usernameCtrl: usernameCtrl,
            passCtrl: passCtrl,
            userFocus: userFocus,
            passFocus: passFocus,
            userFocused: userFocused,
            passFocused: passFocused,
            obscure: obscure,
            loading: loading,
            tp: tp,
            rememberMe: rememberMe,
            onToggleRememberMe: onToggleRememberMe,
            onToggleObscure: onToggleObscure,
            onLogin: onLogin,
          ),
        ),
      ),
    ],
  );
}
