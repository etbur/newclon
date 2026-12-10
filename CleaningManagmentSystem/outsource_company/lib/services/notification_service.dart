import 'dart:async';
import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:http/http.dart' as http;
import '../models/notification_model.dart';
import 'api_service.dart';

class NotificationService extends ChangeNotifier {
  final ApiService _api = ApiService();
  final List<AppNotification> _items = [];
  final StreamController<AppNotification> _liveController =
      StreamController<AppNotification>.broadcast();

  Stream<AppNotification> get liveStream => _liveController.stream;
  List<AppNotification> get items => List.unmodifiable(_items);
  int get unreadCount => _items.where((n) => !n.isRead).length;

  int? _userId;
  int _lastId = 0;
  Timer? _pollTimer;
  http.Client? _sseClient;
  bool _disposed = false;

  void start(int userId) {
    if (_userId == userId && _pollTimer != null) return;
    stop();
    _userId = userId;
    loadAll();
    _connectSse(userId);
    _pollTimer = Timer.periodic(const Duration(seconds: 15), (_) => _pollRecent());
  }

  void stop() {
    _pollTimer?.cancel();
    _pollTimer = null;
    _sseClient?.close();
    _sseClient = null;
    _userId = null;
  }

  Future<void> loadAll() async {
    final uid = _userId;
    if (uid == null) return;
    final list = await _api.getNotifications(uid);
    _items
      ..clear()
      ..addAll(list);
    if (_items.isNotEmpty) {
      _lastId = _items.map((e) => e.id).reduce((a, b) => a > b ? a : b);
    }
    notifyListeners();
  }

  Future<void> _pollRecent() async {
    final uid = _userId;
    if (uid == null) return;
    final incoming = await _api.getRecentNotifications(uid, _lastId);
    for (final n in incoming.reversed) {
      _ingestIncoming(n, broadcast: _lastId > 0);
    }
  }

  Future<void> _connectSse(int userId) async {
    while (!_disposed && _userId == userId) {
      try {
        _sseClient?.close();
        _sseClient = http.Client();
        final req = http.Request(
          'GET',
          Uri.parse('${ApiService.baseUrl}/notifications/stream/$userId'),
        );
        req.headers['Accept'] = 'text/event-stream';
        final resp = await _sseClient!.send(req);
        if (resp.statusCode == 200) {
          await for (final chunk
              in resp.stream.transform(utf8.decoder).transform(const LineSplitter())) {
            if (_disposed || _userId != userId) break;
            if (!chunk.startsWith('data:')) continue;
            final payload = chunk.substring(5).trim();
            if (payload.isEmpty) continue;
            try {
              final map = jsonDecode(payload) as Map<String, dynamic>;
              if (map['event'] == 'connected') continue;
              final notif = AppNotification.fromJson(map);
              _ingestIncoming(notif, broadcast: true);
            } catch (_) {}
          }
        }
      } catch (_) {}
      if (!_disposed && _userId == userId) {
        await Future.delayed(const Duration(seconds: 6));
      }
    }
  }

  void _ingestIncoming(AppNotification n, {required bool broadcast}) {
    if (n.id > 0 && _items.any((x) => x.id == n.id)) return;
    _items.insert(0, n);
    if (n.id > _lastId) _lastId = n.id;
    notifyListeners();
    if (broadcast) {
      _liveController.add(n);
    }
  }

  Future<void> markRead(int id) async {
    final idx = _items.indexWhere((x) => x.id == id);
    if (idx != -1) {
      _items[idx] = _items[idx].copyWith(isRead: true);
      notifyListeners();
    }
    await _api.markNotificationRead(id);
  }

  Future<void> markAllRead() async {
    final uid = _userId;
    if (uid == null) return;
    for (var i = 0; i < _items.length; i++) {
      _items[i] = _items[i].copyWith(isRead: true);
    }
    notifyListeners();
    await _api.markAllNotificationsRead(uid);
  }

  @override
  void dispose() {
    _disposed = true;
    stop();
    _liveController.close();
    super.dispose();
  }
}
