import 'dart:convert';
import 'package:flutter/foundation.dart' show kDebugMode, kIsWeb, defaultTargetPlatform, TargetPlatform, debugPrint;
import 'package:http/http.dart' as http;
import 'package:shared_preferences/shared_preferences.dart';
import '../models/user_model.dart';
import '../models/notification_model.dart';

class ApiService {
  static const String _prefKeyServerUrl = 'outsource_server_url';
  static const String defaultProductionUrl = 'https://yekacleansing.gov.et';
  static const String _lanHost = String.fromEnvironment('LOCAL_HOST', defaultValue: '10.0.12.148');

  static List<String> get _localCandidates {
    final list = <String>[];
    if (kIsWeb) {
      final host = Uri.base.host.toLowerCase();
      if (host.isNotEmpty && !host.contains('yekacleansing.gov.et')) {
        list.add('http://$host:5000');
      }
      if (!list.contains('http://$_lanHost:5000')) {
        list.add('http://$_lanHost:5000');
      }
      if (!list.contains('http://localhost:5000')) {
        list.add('http://localhost:5000');
      }
      return list;
    }
    if (defaultTargetPlatform == TargetPlatform.android) {
      list.add('http://$_lanHost:5000');
      list.add('http://10.0.2.2:5000');
      return list;
    }
    list.add('http://localhost:5000');
    list.add('http://$_lanHost:5000');
    return list;
  }

  static String get defaultLocalUrl => _localCandidates.first;

  static String _baseHost = defaultLocalUrl;

  static String get baseHost => _baseHost;
  static String get baseUrl => '$_baseHost/api/mobile';

  static Future<void> loadSavedServerUrl() async {
    final prefs = await SharedPreferences.getInstance();
    final isLocalWeb = kIsWeb && !Uri.base.host.toLowerCase().contains('yekacleansing.gov.et');
    if (kDebugMode || isLocalWeb) {
      for (final candidate in _localCandidates) {
        try {
          final res = await http.get(Uri.parse(candidate)).timeout(const Duration(milliseconds: 1100));
          if (res.statusCode < 500) {
            _baseHost = candidate;
            debugPrint('[OutsourceApi] Using local server: $_baseHost');
            return;
          }
        } catch (_) {}
      }
    }
    final saved = prefs.getString(_prefKeyServerUrl);
    if (saved != null && saved.trim().isNotEmpty) {
      _baseHost = _normalizeHost(saved);
    } else {
      _baseHost = defaultProductionUrl;
    }
  }

  static Future<void> setServerUrl(String url) async {
    _baseHost = _normalizeHost(url);
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(_prefKeyServerUrl, _baseHost);
  }

  static String _normalizeHost(String raw) {
    var trimmed = raw.trim();
    if (trimmed.isEmpty) return defaultProductionUrl;
    if (!trimmed.startsWith('http://') && !trimmed.startsWith('https://')) {
      trimmed = 'https://$trimmed';
    }
    if (trimmed.startsWith('http://yekacleansing.gov.et')) {
      trimmed = trimmed.replaceFirst('http://', 'https://');
    }
    while (trimmed.endsWith('/')) {
      trimmed = trimmed.substring(0, trimmed.length - 1);
    }
    return trimmed;
  }

  static String resolveImageUrl(String url) {
    final trimmed = url.trim();
    if (trimmed.isEmpty) return '';
    if (trimmed.startsWith('/')) return '$_baseHost$trimmed';
    if (trimmed.contains('/uploads/')) {
      final idx = trimmed.indexOf('/uploads/');
      return '$_baseHost${trimmed.substring(idx)}';
    }
    return trimmed;
  }

  Future<(OutsourceUser?, String?)> login(String email, String password) async {
    try {
      final res = await http
          .post(
            Uri.parse('$baseUrl/login'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({'username': email.trim(), 'password': password}),
          )
          .timeout(const Duration(seconds: 15));

      if (res.statusCode == 200) {
        final data = jsonDecode(res.body) as Map<String, dynamic>;
        return (OutsourceUser.fromJson(data), null);
      }
      try {
        final err = jsonDecode(res.body) as Map<String, dynamic>;
        return (
          null,
          err['message']?.toString() ?? 'Invalid email or password.',
        );
      } catch (_) {
        return (null, 'Login failed (HTTP ${res.statusCode}).');
      }
    } catch (e) {
      return (null, 'Cannot reach server ($_baseHost): $e');
    }
  }

  Future<Map<String, dynamic>?> getOutsourceDashboard(int userId) async {
    final res = await http
        .get(Uri.parse('$baseUrl/outsource-dashboard/$userId'))
        .timeout(const Duration(seconds: 15));
    if (res.statusCode == 200) {
      return jsonDecode(res.body) as Map<String, dynamic>;
    }
    return null;
  }

  Future<List<Map<String, dynamic>>> getOutsourceDriversRoster(
    int userId,
  ) async {
    final res = await http
        .get(Uri.parse('$baseUrl/outsource-drivers-roster/$userId'))
        .timeout(const Duration(seconds: 15));
    if (res.statusCode == 200) {
      final decoded = jsonDecode(res.body);
      if (decoded is List) return List<Map<String, dynamic>>.from(decoded);
    }
    return [];
  }

  Future<List<AppNotification>> getNotifications(int userId) async {
    try {
      final res = await http
          .get(Uri.parse('$baseUrl/notifications/$userId'))
          .timeout(const Duration(seconds: 12));
      if (res.statusCode == 200) {
        final decoded = jsonDecode(res.body);
        if (decoded is List) {
          return decoded
              .map(
                (e) => AppNotification.fromJson(Map<String, dynamic>.from(e)),
              )
              .toList();
        }
      }
    } catch (_) {}
    return [];
  }

  Future<List<AppNotification>> getRecentNotifications(
    int userId,
    int afterId,
  ) async {
    try {
      final res = await http
          .get(
            Uri.parse('$baseUrl/notifications/$userId/recent?afterId=$afterId'),
          )
          .timeout(const Duration(seconds: 10));
      if (res.statusCode == 200) {
        final decoded = jsonDecode(res.body);
        if (decoded is List) {
          return decoded
              .map(
                (e) => AppNotification.fromJson(Map<String, dynamic>.from(e)),
              )
              .toList();
        }
      }
    } catch (_) {}
    return [];
  }

  Future<bool> markNotificationRead(int notifId) async {
    try {
      final res = await http
          .post(Uri.parse('$baseUrl/notifications/$notifId/read'))
          .timeout(const Duration(seconds: 8));
      return res.statusCode == 200;
    } catch (_) {
      return false;
    }
  }

  Future<bool> markAllNotificationsRead(int userId) async {
    try {
      final res = await http
          .post(Uri.parse('$baseUrl/notifications/read-all/$userId'))
          .timeout(const Duration(seconds: 8));
      return res.statusCode == 200;
    } catch (_) {
      return false;
    }
  }

  Future<(bool, String)> changePassword(
    int userId,
    String oldPwd,
    String newPwd,
  ) async {
    try {
      final res = await http
          .post(
            Uri.parse('$baseUrl/change-password'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({
              'userId': userId,
              'oldPassword': oldPwd,
              'newPassword': newPwd,
            }),
          )
          .timeout(const Duration(seconds: 12));
      final body = jsonDecode(res.body) as Map<String, dynamic>;
      return (body['success'] == true, (body['message'] ?? '').toString());
    } catch (e) {
      return (false, 'Error: $e');
    }
  }

  Future<bool> updatePhone(int userId, String phone) async {
    try {
      final res = await http
          .post(
            Uri.parse('$baseUrl/update-profile'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({'userId': userId, 'phone': phone.trim()}),
          )
          .timeout(const Duration(seconds: 12));
      return res.statusCode == 200;
    } catch (_) {
      return false;
    }
  }
}
