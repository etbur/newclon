import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../providers/language_provider.dart';
import '../theme/app_colors.dart';

/// Navbar language-picker button — same 5 languages as the web Google Translate.
/// Shows a loading indicator while Google Translate is fetching translations.
class LanguageButton extends StatelessWidget {
  final bool isDark;
  const LanguageButton({super.key, this.isDark = false});

  @override
  Widget build(BuildContext context) {
    final lp = context.watch<LanguageProvider>();

    // While GT is fetching, show a small spinner
    if (lp.isTranslating) {
      return Container(
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
        margin: const EdgeInsets.only(right: 4, top: 8, bottom: 8),
        decoration: BoxDecoration(
          color: isDark
              ? Colors.white.withValues(alpha: 0.1)
              : AppColors.primary.withValues(alpha: 0.1),
          borderRadius: BorderRadius.circular(10),
        ),
        child: SizedBox(
          width: 14,
          height: 14,
          child: CircularProgressIndicator(
            strokeWidth: 2,
            color: isDark ? Colors.white70 : AppColors.primary,
          ),
        ),
      );
    }

    return PopupMenuButton<String>(
      tooltip: lp.tr('select_language'),
      offset: const Offset(0, 48),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
      color: isDark ? const Color(0xFF1E1B4B) : Colors.white,
      elevation: 8,
      // Button in the AppBar
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
        margin: const EdgeInsets.only(right: 4, top: 8, bottom: 8),
        decoration: BoxDecoration(
          color: isDark
              ? Colors.white.withValues(alpha: 0.1)
              : AppColors.primary.withValues(alpha: 0.1),
          borderRadius: BorderRadius.circular(10),
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(lp.currentFlag, style: const TextStyle(fontSize: 14)),
            const SizedBox(width: 4),
            Text(
              lp.lang.toUpperCase(),
              style: TextStyle(
                fontSize: 11,
                fontWeight: FontWeight.w800,
                color: isDark ? Colors.white70 : AppColors.primary,
                letterSpacing: 0.5,
              ),
            ),
            const SizedBox(width: 2),
            Icon(
              Icons.arrow_drop_down_rounded,
              size: 16,
              color: isDark ? Colors.white54 : AppColors.primary,
            ),
          ],
        ),
      ),
      // Dropdown items
      itemBuilder: (_) => kSupportedLanguages.map((lang) {
        final isSelected = lp.lang == lang['code'];
        return PopupMenuItem<String>(
          value: lang['code'],
          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 4),
          child: Row(
            children: [
              Text(lang['flag']!, style: const TextStyle(fontSize: 20)),
              const SizedBox(width: 12),
              Expanded(
                child: Text(
                  lang['label']!,
                  style: TextStyle(
                    fontSize: 14,
                    fontWeight: isSelected ? FontWeight.w800 : FontWeight.w500,
                    color: isSelected
                        ? AppColors.primary
                        : (isDark ? Colors.white : AppColors.textPrimary),
                  ),
                ),
              ),
              if (isSelected)
                Icon(
                  Icons.check_circle_rounded,
                  color: AppColors.primary,
                  size: 18,
                ),
            ],
          ),
        );
      }).toList(),
      onSelected: (code) => context.read<LanguageProvider>().setLanguage(code),
    );
  }
}


