import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';
import '../models/user_model.dart';
import 'api_service.dart';

class AuthService extends ChangeNotifier {
  static const String _keySavedUser = 'auth_saved_user';
  static const String _keySavedUsername = 'auth_saved_username';
  static const String _keySavedPassword = 'auth_saved_password';
  static const String _keyRememberMe = 'auth_remember_me';

  UserModel? _currentUser;
  final ApiService _apiService = ApiService();
  bool _isLoading = false;
  bool _isAutoLoggingIn = false;

  // Last error message — shown on the login screen
  String? _lastError;

  UserModel? get currentUser => _currentUser;
  bool get isAuthenticated => _currentUser != null;
  bool get isLoading => _isLoading;
  bool get isAutoLoggingIn => _isAutoLoggingIn;
  String? get lastError => _lastError;

  /// Attempts to automatically restore session or login using saved credentials.
  /// Called on app startup from SplashScreen.
  Future<bool> tryAutoLogin() async {
    _isAutoLoggingIn = true;

    try {
      final prefs = await SharedPreferences.getInstance();
      notifyListeners();
      final remember = prefs.getBool(_keyRememberMe) ?? true;
      if (!remember) {
        _isAutoLoggingIn = false;
        notifyListeners();
        return false;
      }

      // Check saved user session
      final userJson = prefs.getString(_keySavedUser);
      if (userJson != null && userJson.isNotEmpty) {
        try {
          final map = jsonDecode(userJson) as Map<String, dynamic>;
          _currentUser = UserModel.fromJson(map);
          _lastError = null;
          _isAutoLoggingIn = false;
          notifyListeners();

          // Silently verify with server in the background
          _silentRefresh();
          return true;
        } catch (_) {}
      }

      // Fallback: If user json wasn't saved or was invalid, try saved credentials
      final savedUser = prefs.getString(_keySavedUsername);
      final savedPass = prefs.getString(_keySavedPassword);
      if (savedUser != null && savedUser.isNotEmpty &&
          savedPass != null && savedPass.isNotEmpty) {
        final ok = await login(savedUser, savedPass, remember: true);
        _isAutoLoggingIn = false;
        return ok;
      }
    } catch (e) {
      debugPrint('tryAutoLogin error: $e');
    }

    _isAutoLoggingIn = false;
    notifyListeners();
    return false;
  }

  /// Silently refreshes user data in the background without blocking the UI
  Future<void> _silentRefresh() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      final u = prefs.getString(_keySavedUsername);
      final p = prefs.getString(_keySavedPassword);
      if (u != null && p != null && u.isNotEmpty && p.isNotEmpty) {
        final refreshed = await _apiService.login(u, p);
        if (refreshed != null) {
          _currentUser = refreshed;
          await prefs.setString(_keySavedUser, jsonEncode(refreshed.toJson()));
          notifyListeners();
        }
      }
    } catch (_) {}
  }

  Future<bool> login(
    String username,
    String password, {
    bool remember = true,
  }) async {
    _isLoading = true;
    _lastError = null;
    notifyListeners();

    try {
      _currentUser = await _apiService.login(username, password);

      if (_currentUser == null) {
        _lastError = 'Invalid credentials. Check your email and password.';
      } else {
        _lastError = null;
        // Save session & credentials to SharedPreferences
        final prefs = await SharedPreferences.getInstance();
        await prefs.setString(_keySavedUser, jsonEncode(_currentUser!.toJson()));
        await prefs.setBool(_keyRememberMe, remember);

        if (remember) {
          await prefs.setString(_keySavedUsername, username.trim());
          await prefs.setString(_keySavedPassword, password);
        } else {
          await prefs.remove(_keySavedPassword);
        }
      }
    } catch (e) {
      _currentUser = null;
      final msg = e.toString().toLowerCase();
      if (msg.contains('socketexception') ||
          msg.contains('failed host lookup') ||
          msg.contains('connection refused')) {
        _lastError = 'Cannot reach server. Check your internet connection.';
      } else if (msg.contains('handshake') ||
          msg.contains('certificate') ||
          msg.contains('ssl')) {
        _lastError = 'SSL/certificate error. Contact your administrator.';
      } else if (msg.contains('timeout')) {
        _lastError = 'Connection timed out. Server may be down.';
      } else {
        _lastError = 'Connection error: ${e.toString()}';
      }
    }

    _isLoading = false;
    notifyListeners();
    return _currentUser != null;
  }

  Future<void> logout() async {
    _currentUser = null;
    _lastError = null;

    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.remove(_keySavedUser);
      // Disable auto-login flag so explicit logout does not instantly re-login
      await prefs.setBool(_keyRememberMe, false);
      // We keep saved username for convenient autofill on login screen
    } catch (_) {}

    notifyListeners();
  }

  /// Get prefill username
  Future<String?> getSavedUsername() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      return prefs.getString(_keySavedUsername);
    } catch (_) {
      return null;
    }
  }

  /// Get prefill password
  Future<String?> getSavedPassword() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      return prefs.getString(_keySavedPassword);
    } catch (_) {
      return null;
    }
  }

  /// Get remember me status
  Future<bool> getRememberMe() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      return prefs.getBool(_keyRememberMe) ?? true;
    } catch (_) {
      return true;
    }
  }
}
