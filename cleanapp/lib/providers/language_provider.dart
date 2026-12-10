import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:shared_preferences/shared_preferences.dart';
import '../services/translate_service.dart';

/// Supported languages — same 5 as the web version
const List<Map<String, String>> kSupportedLanguages = [
  {'code': 'en', 'label': 'English', 'flag': '🇬🇧'},
  {'code': 'am', 'label': 'አማርኛ', 'flag': '🇪🇹'},
  {'code': 'om', 'label': 'Afaan Oromoo', 'flag': '🇪🇹'},
  {'code': 'ti', 'label': 'ትግርኛ', 'flag': '🇪🇹'},
  {'code': 'so', 'label': 'Soomaali', 'flag': '🇸🇴'},
];

class LanguageProvider extends ChangeNotifier {
  String _lang = 'en';
  bool _isTranslating = false;

  // Static translations from lang.json (instant, offline)
  Map<String, Map<String, String>> _jsonTranslations = {};

  // Dynamic Google Translate cache (per language)
  // key: translated string, value: GT result
  final Map<String, Map<String, String>> _gtCache = {};

  String get lang => _lang;
  bool get isTranslating => _isTranslating;

  String get currentLabel => kSupportedLanguages.firstWhere(
    (l) => l['code'] == _lang,
    orElse: () => kSupportedLanguages.first,
  )['label']!;

  String get currentFlag => kSupportedLanguages.firstWhere(
    (l) => l['code'] == _lang,
    orElse: () => kSupportedLanguages.first,
  )['flag']!;

  LanguageProvider() {
    _init();
  }

  // ── Init ──────────────────────────────────────────────────────────────────
  Future<void> _init() async {
    try {
      await _loadJson();
      await _loadSaved();
    } catch (e) {
      // Absolute safety net — app must never crash during init
      debugPrint('LanguageProvider init error: $e');
      notifyListeners();
    }
  }

  Future<void> _loadJson() async {
    try {
      final raw = await rootBundle.loadString('assets/lang.json');
      final decoded = jsonDecode(raw) as Map<String, dynamic>;
      _jsonTranslations = decoded.map((code, keys) {
        final map = (keys as Map<String, dynamic>).map(
          (k, v) => MapEntry(k, v.toString()),
        );
        return MapEntry(code, map);
      });
    } catch (e) {
      // Never crash — fall back to inline translations silently
      _jsonTranslations = {};
      debugPrint('LanguageProvider: lang.json load error (using inline) — $e');
    }
  }

  Future<void> _loadSaved() async {
    final prefs = await SharedPreferences.getInstance();
    final saved = prefs.getString('lang') ?? 'en';
    // Load cached GT translations from prefs
    for (final lang in kSupportedLanguages.map((l) => l['code']!)) {
      final raw = prefs.getString('gt_cache_$lang');
      if (raw != null) {
        try {
          final m = (jsonDecode(raw) as Map<String, dynamic>).map(
            (k, v) => MapEntry(k, v.toString()),
          );
          _gtCache[lang] = m;
        } catch (_) {}
      }
    }
    _lang = saved;
    notifyListeners();
  }

  // ── Set language ──────────────────────────────────────────────────────────
  Future<void> setLanguage(String lang) async {
    if (_lang == lang) return;
    _lang = lang;
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString('lang', lang);
    notifyListeners();

    // Pre-warm Google Translate cache for all known keys
    if (lang != 'en') {
      _isTranslating = true;
      notifyListeners();
      await _prefetchGT(lang);
      _isTranslating = false;
      notifyListeners();
    }
  }

  // ── Translate a key (instant) ─────────────────────────────────────────────
  /// Returns the translation for [key] in the current language.
  /// Priority: 1. GT dynamic cache, 2. lang.json, 3. inline map, 4. key itself
  String tr(String key) {
    if (_lang == 'en') {
      return _inline['en']?[key] ?? _jsonTranslations['en']?[key] ?? key;
    }

    // 1. GT dynamic cache (translated text)
    final gt = _gtCache[_lang]?[key];
    if (gt != null && gt.isNotEmpty) return gt;

    // 2. lang.json for current language
    final fromJson = _jsonTranslations[_lang]?[key];
    if (fromJson != null && fromJson.isNotEmpty) return fromJson;

    // 3. Inline static map
    final fromInline = _inline[_lang]?[key];
    if (fromInline != null) return fromInline;

    // 4. English fallback
    return _jsonTranslations['en']?[key] ?? _inline['en']?[key] ?? key;
  }

  /// Translate any arbitrary string using Google Translate.
  /// Use this for dynamic content (API data, user-entered text).
  Future<String> translateText(String text) async {
    if (_lang == 'en' || text.trim().isEmpty) return text;
    return GoogleTranslateService.translate(text, _lang);
  }

  // ── Pre-fetch GT translations for all static keys ─────────────────────────
  Future<void> _prefetchGT(String targetLang) async {
    // Collect all unique English source strings from lang.json + inline
    final allKeys = <String>{};
    _jsonTranslations['en']?.forEach((k, _) => allKeys.add(k));
    _inline['en']?.forEach((k, _) => allKeys.add(k));

    // Get English values (these are what GT will translate)
    final keys = allKeys.toList();
    final values = keys
        .map((k) => _jsonTranslations['en']?[k] ?? _inline['en']?[k] ?? k)
        .toList();

    // Translate in batches of 20 to avoid URL length limits
    const batchSize = 20;
    final cache = _gtCache.putIfAbsent(targetLang, () => {});

    for (var i = 0; i < values.length; i += batchSize) {
      final batch = values.sublist(i, (i + batchSize).clamp(0, values.length));
      final keyBatch = keys.sublist(i, (i + batchSize).clamp(0, keys.length));
      final results = await GoogleTranslateService.translateBatch(
        batch,
        targetLang,
      );
      for (var j = 0; j < results.length; j++) {
        cache[keyBatch[j]] = results[j];
      }
    }

    // Persist to SharedPreferences
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.setString('gt_cache_$targetLang', jsonEncode(cache));
    } catch (_) {}
  }

  // ── Inline static translations (instant offline fallback) ─────────────────
  static const Map<String, Map<String, String>> _inline = {
    'en': {
      'settings': 'Settings',
      'edit_profile': 'Edit Profile',
      'change_password': 'Change Password',
      'language': 'Language',
      'logout': 'Logout',
      'name': 'Full Name',
      'phone': 'Phone Number',
      'save': 'Save Changes',
      'old_password': 'Current Password',
      'new_password': 'New Password',
      'confirm_password': 'Confirm New Password',
      'update': 'Update Password',
      'app_version': 'App Version',
      'profile': 'Profile',
      'account': 'Account',
      'appearance': 'Appearance',
      'success': 'Success',
      'error': 'Error',
      'fill_all': 'Please fill in all fields.',
      'pass_no_match': 'New passwords do not match.',
      'pass_short': 'Password must be at least 6 characters.',
      'profile_updated': 'Profile updated successfully.',
      'password_updated': 'Password changed successfully.',
      'select_language': 'Select Language',
      'welcome_back': 'Welcome back,',
      'quick_actions': 'Quick Actions',
      'recent_submissions': 'Recent Submissions',
      'see_all': 'See All',
      'notifications': 'Notifications',
      'all': 'All',
      'unread': 'Unread',
      'read': 'Read',
      'mark_all_read': 'Mark all read',
      'no_notifications': 'No notifications yet',
      'history': 'History',
      'no_submissions': 'No submissions found',
      'export_pdf': 'Export to PDF',
      'dark_mode': 'Dark Mode',
      'toggle_theme': 'Toggle light / dark theme',
      'driver_console': 'Driver Console',
      'view_jobs': 'View Jobs',
      'my_trips': 'My Trips',
      'privacy_policy': 'Privacy Policy',
      'view_terms': 'View data & usage terms',
      'app_version_info': 'v1.0.26 • Build 12',
      'preferences': 'Preferences',
      'legal': 'Legal',
      'driver': 'Driver',
      'profile_user_id': 'User ID / Account Role',
      'profile_vehicle': 'Assigned Vehicle Plate',
      'profile_driver_console': 'Driver Console & Jobs',
      'profile_driver_desc': 'Manage active and assigned transport requests',
      // Driver screen keys
      'driver_transport_tab': 'Transport Requests',
      'driver_empty_transport': 'No transport jobs assigned',
      'driver_action_accept': 'Accept',
      'driver_action_reject': 'Reject',
      'driver_action_pickup': 'Confirm Pickup',
      'driver_action_receipt': 'Submit Receipt',
      'driver_status_assigned': 'Assigned',
      'driver_status_accepted': 'Accepted',
      'driver_status_pickedup': 'Picked Up',
      'driver_status_awaiting': 'Awaiting Review',
      'driver_status_completed': 'Completed',
      'driver_console_title': 'Driver Console Active',
      'driver_console_button': 'View Jobs',
      // Dashboard keys
      'dashboard_performance': 'Performance Overview',
      'dashboard_today': 'Today (KG)',
      'dashboard_week': 'This Week (KG)',
      'dashboard_month': 'This Month (KG)',
      'dashboard_chart_title': 'Last 7 Days (KG)',
      // Nav keys
      'nav_home': 'Home',
      'nav_report': 'Report',
      'nav_history': 'History',
      'nav_profile': 'Profile',
    },
    'am': {
      'settings': 'ቅንብሮች',
      'edit_profile': 'መገለጫ አርትዕ',
      'change_password': 'የይለፍ ቃል ቀይር',
      'language': 'ቋንቋ',
      'logout': 'ውጣ',
      'name': 'ሙሉ ስም',
      'phone': 'ስልክ ቁጥር',
      'save': 'ለውጦች አስቀምጥ',
      'old_password': 'የአሁኑ የይለፍ ቃል',
      'new_password': 'አዲስ የይለፍ ቃል',
      'confirm_password': 'አዲስ የይለፍ ቃል አረጋግጥ',
      'update': 'የይለፍ ቃል አዘምን',
      'app_version': 'የመተግበሪያ ስሪት',
      'profile': 'መገለጫ',
      'account': 'መለያ',
      'success': 'ስኬት',
      'error': 'ስህተት',
      'fill_all': 'እባክዎ ሁሉንም መስኮች ይሙሉ።',
      'pass_no_match': 'አዲሶቹ የይለፍ ቃሎች አይዛመዱም።',
      'pass_short': 'የይለፍ ቃሉ ቢያንስ 6 ቁምፊዎች ሊኖሩት ይገባል።',
      'profile_updated': 'መገለጫ በተሳካ ሁኔታ ተዘምኗል።',
      'password_updated': 'የይለፍ ቃሉ በተሳካ ሁኔታ ተቀይሯል።',
      'select_language': 'ቋንቋ ምረጥ',
      'welcome_back': 'እንኳን ደህና መጡ,',
      'quick_actions': 'ፈጣን እርምጃዎች',
      'recent_submissions': 'የቅርብ ጊዜ ዳኝነቶች',
      'see_all': 'ሁሉንም ይመልከቱ',
      'notifications': 'ማሳወቂያዎች',
      'all': 'ሁሉም',
      'unread': 'ያልተነበበ',
      'read': 'ተነቧል',
      'no_submissions': 'ምንም ዳኝነት አልተገኘም',
      'export_pdf': 'ወደ PDF ላክ',
      'dark_mode': 'ጨለማ ሁነታ',
      'toggle_theme': 'ብርሃን / ጨለማ ቀይር',
      'my_trips': 'ጉዞዎቼ',
      'privacy_policy': 'የግለኝነት ፖሊሲ',
      'preferences': 'ምርጫዎች',
      'legal': 'ህጋዊ',
      'driver': 'አሽከርካሪ',
      'app_version_info': 'v1.0.26 • Build 12',
    },
    'om': {
      'settings': 'Qindaa\'insa',
      'edit_profile': 'Profaayilii Gulaali',
      'change_password': 'Jecha Iccitii Jijjiiri',
      'language': 'Afaan',
      'logout': 'Ba\'i',
      'name': 'Maqaa Guutuu',
      'phone': 'Lakkoofsa Bilbilaa',
      'save': 'Jijjiirama Kuusi',
      'old_password': 'Jecha Iccitii Ammaa',
      'new_password': 'Jecha Iccitii Haaraa',
      'confirm_password': 'Jecha Iccitii Haaraa Mirkaneessi',
      'update': 'Jecha Iccitii Haaromsi',
      'success': 'Milkaa\'ina',
      'error': 'Dogoggora',
      'fill_all': 'Maaloo dirreewwan hunda guuti.',
      'pass_no_match': 'Jechootni iccitii haaraa wal hin simu.',
      'pass_short': 'Jecha iccitii xiqqaate qubee 6 qabaachuu qaba.',
      'profile_updated': 'Profaayilin milkaa\'inaan haaromfame.',
      'password_updated': 'Jecha iccitii milkaa\'inaan jijjiirameera.',
      'select_language': 'Afaan Filadhu',
      'welcome_back': 'Baga nagaan dhufte,',
      'quick_actions': 'Tarsiimoo Ariifataa',
      'recent_submissions': 'Galmeewwan Dhiyeenya',
      'see_all': 'Hunda Ilaali',
      'notifications': 'Beeksisaalee',
      'all': 'Hundi',
      'unread': 'Hin Dubbifamne',
      'read': 'Dubbifame',
      'mark_all_read': 'Hunda dubbifame godhi',
      'no_notifications': 'Beeksisa hin jiru',
      'history': 'Seenaa',
      'no_submissions': 'Galmeewwan hin argamne',
      'export_pdf': 'PDF godhii ergi',
      'dark_mode': 'Haala Dukkana',
      'toggle_theme': 'Ifa fi dukkana jijjiiri',
      'driver_console': 'Konsoola Konkolaachisaa',
      'view_jobs': 'Hojii Ilaali',
      'my_trips': 'Imala Koo',
      'privacy_policy': 'Seerota Dhuunfaa',
      'preferences': 'Filannoo',
      'legal': 'Seeraa',
      'driver': 'Konkolaachisaa',
      'account': 'Herrega',
      'app_version_info': 'v1.0.26 • Build 12',
      'nav_home': 'Mana',
      'nav_report': 'Gabaasa',
      'nav_history': 'Seenaa',
      'nav_profile': 'Profaayilii',
      'dashboard_performance': 'Hojii Waliigalaa',
      'driver_action_accept': 'Fudhuu',
      'driver_action_reject': 'Diduu',
      'driver_action_pickup': 'Fe\'umsaa Mirkaneessi',
      'driver_action_receipt': 'Suuraa Beeksisa Ergi',
      'driver_status_assigned': 'Ramadame',
      'driver_status_accepted': 'Fudhatameera',
      'driver_status_pickedup': 'Fe\'ameera',
      'driver_status_awaiting': 'Ilaalchaa Eeggachaa',
      'driver_status_completed': 'Xumuurameera',
    },
    'ti': {
      'settings': 'ምቕያር',
      'edit_profile': 'ፕሮፋይል ኣድምቕ',
      'change_password': 'ሕሻብ ቀይር',
      'language': 'ቋንቋ',
      'logout': 'ውጻእ',
      'name': 'ምሉእ ስም',
      'phone': 'ቁጽሪ ስልኪ',
      'save': 'ለውጢ ዓቅብ',
      'old_password': 'ሕሉፍ ሕሻብ',
      'new_password': 'ሓድሽ ሕሻብ',
      'confirm_password': 'ሓድሽ ሕሻብ ኣረጋግጽ',
      'update': 'ሕሻብ ዘምን',
      'success': 'ዕዉት',
      'error': 'ጌጋ',
      'fill_all': 'በጃኻ ኩሎም ሜዳታት መልእ።',
      'pass_no_match': 'ሓደሽቲ ሕሻባት ኣይሰማምዑን።',
      'pass_short': 'ሕሻብ ቢያንሰ 6 ፊደላት ክህልዎ ኣለዎ።',
      'profile_updated': 'ፕሮፋይል ብዓወት ተሓዲሱ።',
      'password_updated': 'ሕሻብ ብዓወት ተቐይሩ።',
      'select_language': 'ቋንቋ ምረጽ',
      'welcome_back': 'ብደሓን ተመሊስካ,',
      'notifications': 'ምልክታ',
      'all': 'ኩሉ',
      'unread': 'ዘይተነብበ',
      'read': 'ተነቢቡ',
      'no_submissions': 'ምቕራብ ኣይተረኽበን',
      'export_pdf': 'ናብ PDF ሰዱ',
      'my_trips': 'ጉዕዞታተይ',
      'privacy_policy': 'ፖሊሲ ምስጢርነት',
      'driver': 'ነጋዳይ',
      'app_version_info': 'v1.0.26 • Build 12',
    },
    'so': {
      'settings': 'Xulashada',
      'edit_profile': 'Wax ka beddel Profile-ka',
      'change_password': 'Badel Furaha Sirta',
      'language': 'Luqad',
      'logout': 'Ka Bax',
      'name': 'Magaca Buuxa',
      'phone': 'Lambarka Telefoonka',
      'save': 'Kaydi Isbeddelada',
      'old_password': 'Furaha Sirta Hadda',
      'new_password': 'Furaha Sirta Cusub',
      'confirm_password': 'Xaqiiji Furaha Sirta Cusub',
      'update': 'Cusboonaysii Furaha Sirta',
      'success': 'Guul',
      'error': 'Khalad',
      'fill_all': 'Fadlan buuxi dhammaan goobaha.',
      'pass_no_match': 'Furaha sirta cusub ma waafaqsana.',
      'pass_short': 'Furaha sirta waa inuu ahaado 6 xaraf.',
      'profile_updated': 'Profile-ka si guul ah ayaa loo cusboonaysiiyay.',
      'password_updated': 'Furaha sirta si guul ah ayaa loo badalay.',
      'select_language': 'Dooro Luqad',
      'welcome_back': 'Ku soo dhawow,',
      'notifications': 'Ogeysiisyada',
      'all': 'Dhamaan',
      'unread': 'Aan La Akhoon',
      'read': 'La Akhriyay',
      'no_submissions': 'Gudbinta lama helin',
      'export_pdf': 'U dhaaf PDF',
      'my_trips': 'Safarkayga',
      'privacy_policy': 'Siyaasadda Xoriyadda',
      'driver': 'Darawal',
      'app_version_info': 'v1.0.26 • Build 12',
    },
  };
}
