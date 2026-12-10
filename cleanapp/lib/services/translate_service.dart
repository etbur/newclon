import 'dart:convert';
import 'package:http/http.dart' as http;

/// Uses Google's free (unofficial) translate endpoint.
/// Same engine as the web Google Translate widget — no API key required.
class GoogleTranslateService {
  static const String _baseUrl =
      'https://translate.googleapis.com/translate_a/single';

  // In-memory cache: langCode → { sourceText → translatedText }
  static final Map<String, Map<String, String>> _cache = {};

  /// Translate a single string.
  /// Returns the original text on any failure so the UI never breaks.
  static Future<String> translate(String text, String targetLang) async {
    if (targetLang == 'en' || text.trim().isEmpty) return text;

    // Return from cache immediately
    if (_cache[targetLang]?[text] != null) return _cache[targetLang]![text]!;

    try {
      final uri = Uri.parse(_baseUrl).replace(
        queryParameters: {
          'client': 'gtx',
          'sl': 'en', // source: English
          'tl': targetLang, // target language
          'dt': 't',
          'q': text,
        },
      );

      final response = await http.get(uri).timeout(const Duration(seconds: 6));

      if (response.statusCode == 200) {
        final decoded = jsonDecode(response.body);
        // Response structure: [[[translatedText, original, ...], ...], ...]
        final translated = (decoded[0] as List)
            .map((item) => item[0] as String? ?? '')
            .join('');

        // Cache it
        _cache.putIfAbsent(targetLang, () => {})[text] = translated;
        return translated;
      }
    } catch (_) {
      // Network error, timeout, parse error — silently fall back
    }
    return text;
  }

  /// Translate a batch of strings in one request (more efficient).
  /// Returns a list in the same order as [texts].
  static Future<List<String>> translateBatch(
    List<String> texts,
    String targetLang,
  ) async {
    if (targetLang == 'en') return texts;

    final results = List<String>.from(texts);
    final toFetch = <int>[]; // indices that need fetching
    final toFetchTexts = <String>[];

    for (var i = 0; i < texts.length; i++) {
      final cached = _cache[targetLang]?[texts[i]];
      if (cached != null) {
        results[i] = cached;
      } else if (texts[i].trim().isNotEmpty) {
        toFetch.add(i);
        toFetchTexts.add(texts[i]);
      }
    }

    if (toFetchTexts.isEmpty) return results;

    // Join with a separator that's unlikely to appear in UI strings
    const sep = ' ||| ';
    final joined = toFetchTexts.join(sep);

    try {
      final uri = Uri.parse(_baseUrl).replace(
        queryParameters: {
          'client': 'gtx',
          'sl': 'en',
          'tl': targetLang,
          'dt': 't',
          'q': joined,
        },
      );

      final response = await http.get(uri).timeout(const Duration(seconds: 8));

      if (response.statusCode == 200) {
        final decoded = jsonDecode(response.body);
        final translatedJoined = (decoded[0] as List)
            .map((item) => item[0] as String? ?? '')
            .join('');

        // Split back — GT preserves separators in translation
        // Find the separator (may be slightly altered by GT, handle both)
        final translatedParts = translatedJoined.split(
          RegExp(r'\s*\|\|\|\s*|\s*\|\s*\|\s*\|\s*'),
        );

        for (var j = 0; j < toFetch.length && j < translatedParts.length; j++) {
          final original = toFetchTexts[j];
          final translated = translatedParts[j].trim();
          if (translated.isNotEmpty) {
            _cache.putIfAbsent(targetLang, () => {})[original] = translated;
            results[toFetch[j]] = translated;
          }
        }
      }
    } catch (_) {
      // Fall back to originals already set
    }

    return results;
  }

  /// Clear cache for a specific language (or all if null).
  static void clearCache([String? lang]) {
    if (lang == null) {
      _cache.clear();
    } else {
      _cache.remove(lang);
    }
  }
}
