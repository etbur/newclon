import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';
import '../models/user_model.dart';
import 'api_service.dart';

class AuthService extends ChangeNotifier {
  static const String _prefUserKey = 'outsource_logged_user';
  final ApiService _api = ApiService();

  OutsourceUser? _currentUser;
  bool _initialized = false;

  OutsourceUser? get currentUser => _currentUser;
  bool get isAuthenticated => _currentUser != null;
  bool get initialized => _initialized;

  Future<void> init() async {
    await ApiService.loadSavedServerUrl();
    final prefs = await SharedPreferences.getInstance();
    final raw = prefs.getString(_prefUserKey);
    if (raw != null && raw.isNotEmpty) {
      try {
        _currentUser = OutsourceUser.fromJson(jsonDecode(raw));
      } catch (_) {
        await prefs.remove(_prefUserKey);
      }
    }
    _initialized = true;
    notifyListeners();
  }

  Future<(bool, String?)> login(String email, String password) async {
    final (user, error) = await _api.login(email, password);
    if (user == null) {
      return (false, error ?? 'Authentication failed.');
    }

    final role = user.role.toLowerCase();
    final allowed = role == 'outsource' ||
        role == 'outsource_company' ||
        role == 'manager' ||
        role == 'superadmin' ||
        role == 'devadmin' ||
        role == 'citymanager';

    if (!allowed) {
      return (
        false,
        'This app is for Outsourced Cleaning Companies. Account role "${user.role}" cannot access this console.',
      );
    }

    _currentUser = user;
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(_prefUserKey, jsonEncode(user.toJson()));
    notifyListeners();
    return (true, null);
  }

  Future<void> logout() async {
    _currentUser = null;
    final prefs = await SharedPreferences.getInstance();
    await prefs.remove(_prefUserKey);
    notifyListeners();
  }
}
