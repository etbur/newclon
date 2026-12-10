import 'dart:async';
import 'dart:convert';
import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:http/http.dart' as http;
import '../models/notification_model.dart';
import 'api_service.dart';

class NotificationService extends ChangeNotifier {
  final ApiService _apiService = ApiService();

  List<NotificationModel> _notifications = [];
  bool _isLoading = false;
  bool _isConnected = false;
  int? _activeUserId;

  Timer? _pollingTimer;
  http.Client? _sseClient;
  bool _sseActive = false;

  final Set<int> _seenNotificationIds = {};
  bool _hasInitialLoad = false;

  // Stream controllers for real-time app-wide events
  final StreamController<NotificationModel> _newNotificationController =
      StreamController<NotificationModel>.broadcast();
  final StreamController<NotificationModel> _jobAssignmentController =
      StreamController<NotificationModel>.broadcast();

  List<NotificationModel> get notifications => _notifications;
  bool get isLoading => _isLoading;
  bool get isConnected => _isConnected;
  int get unreadCount => _notifications.where((n) => !n.isRead).length;
  int get unreadJobCount => _notifications.where((n) => n.isJobAssignment && !n.isRead).length;
  int get totalJobCount => _notifications.where((n) => n.isJobAssignment).length;


  Stream<NotificationModel> get newNotificationStream =>
      _newNotificationController.stream;
  Stream<NotificationModel> get jobAssignmentStream =>
      _jobAssignmentController.stream;

  /// Starts both Real-time SSE streaming and background fallback polling for the logged-in user.
  void startPolling(int userId, {Duration interval = const Duration(seconds: 8)}) {
    if (_activeUserId == userId && (_pollingTimer != null || _sseActive)) {
      return;
    }

    stopPolling();
    _activeUserId = userId;
    _hasInitialLoad = false;

    // Initial fetch
    fetchNotifications(userId);

    // 1. Connect to Real-time SSE stream for instant zero-latency push
    _connectSseStream(userId);

    // 2. Active fallback periodic polling
    _pollingTimer = Timer.periodic(interval, (_) {
      if (_activeUserId != null) {
        fetchNotifications(_activeUserId!);
      }
    });
  }

  void stopPolling() {
    _pollingTimer?.cancel();
    _pollingTimer = null;
    _sseActive = false;
    _sseClient?.close();
    _sseClient = null;
    _isConnected = false;
    _activeUserId = null;
  }

  /// Connects to the backend Server-Sent Events (SSE) stream
  Future<void> _connectSseStream(int userId) async {
    if (_sseActive) return;
    _sseActive = true;

    while (_sseActive && _activeUserId == userId) {
      try {
        _sseClient?.close();
        _sseClient = http.Client();

        final uri = Uri.parse('${ApiService.transportApiBaseUrl}/notifications/stream/$userId');
        final request = http.Request('GET', uri);
        request.headers['Accept'] = 'text/event-stream';
        request.headers['Cache-Control'] = 'no-cache';

        final response = await _sseClient!.send(request);

        if (response.statusCode == 200) {
          _isConnected = true;
          notifyListeners();

          final stream = response.stream.transform(utf8.decoder).transform(const LineSplitter());

          await for (final line in stream) {
            if (!_sseActive || _activeUserId != userId) break;

            final trimmed = line.trim();
            if (trimmed.isEmpty || trimmed.startsWith(':')) {
              // Heartbeat / ping
              continue;
            }

            if (trimmed.startsWith('data:')) {
              final jsonStr = trimmed.substring(5).trim();
              if (jsonStr.isNotEmpty) {
                _handleIncomingSsePayload(jsonStr);
              }
            }
          }
        }
      } catch (e) {
        if (kDebugMode) {
          debugPrint('📡 [SSE Stream] Reconnecting in 3s... ($e)');
        }
      }

      _isConnected = false;
      notifyListeners();

      if (_sseActive && _activeUserId == userId) {
        await Future.delayed(const Duration(seconds: 3));
      }
    }
  }

  void _handleIncomingSsePayload(String jsonStr) {
    try {
      final data = jsonDecode(jsonStr);
      if (data is Map<String, dynamic>) {
        if (data['event'] == 'connected') {
          _isConnected = true;
          notifyListeners();
          return;
        }

        final notif = NotificationModel.fromJson(data);
        if (notif.id > 0 || notif.title.isNotEmpty) {
          _dispatchNewNotification(notif);
        }
      }
    } catch (_) {}
  }

  /// Dispatches a newly received real-time notification
  void _dispatchNewNotification(NotificationModel notif) {
    final alreadyExists = notif.id > 0 && _notifications.any((n) => n.id == notif.id);
    if (!alreadyExists) {
      _notifications.insert(0, notif);
      if (notif.id > 0) {
        _seenNotificationIds.add(notif.id);
      }
    } else {
      final idx = _notifications.indexWhere((n) => n.id == notif.id);
      if (idx >= 0) {
        _notifications[idx] = notif;
      }
    }

    // Trigger physical feedback
    _triggerAlertHapticsAndSound();

    // Broadcast on stream
    _newNotificationController.add(notif);

    if (notif.isJobAssignment) {
      _jobAssignmentController.add(notif);
    }

    notifyListeners();
  }

  void _triggerAlertHapticsAndSound() {
    try {
      HapticFeedback.heavyImpact();
      SystemSound.play(SystemSoundType.alert);
    } catch (_) {}
  }

  /// Fetches all notifications from server and detects newly received ones
  Future<void> fetchNotifications(int userId) async {
    try {
      final newNotifications = await _apiService.getNotifications(userId);

      if (!_hasInitialLoad) {
        _notifications = newNotifications;
        for (final n in newNotifications) {
          _seenNotificationIds.add(n.id);
        }
        _hasInitialLoad = true;
        _isLoading = false;
        notifyListeners();
        return;
      }

      // Check for any unseen notifications
      final newlyArrived = <NotificationModel>[];
      for (final n in newNotifications) {
        if (!_seenNotificationIds.contains(n.id) && !n.isRead) {
          newlyArrived.add(n);
          _seenNotificationIds.add(n.id);
        }
      }

      _notifications = newNotifications;
      _isLoading = false;
      notifyListeners();

      // Trigger alerts for newly arrived notifications
      for (final notif in newlyArrived) {
        _triggerAlertHapticsAndSound();
        _newNotificationController.add(notif);
        if (notif.isJobAssignment) {
          _jobAssignmentController.add(notif);
        }
      }
    } catch (_) {
      _isLoading = false;
      notifyListeners();
    }
  }

  Future<void> markAsRead(NotificationModel notification) async {
    try {
      final success = await _apiService.markNotificationAsRead(notification.id);
      if (success) {
        final index = _notifications.indexWhere((n) => n.id == notification.id);
        if (index >= 0) {
          _notifications[index] = notification.copyWith(isRead: true);
          notifyListeners();
        }
      }
    } catch (_) {}
  }

  Future<void> markAllAsRead(int userId) async {
    try {
      await _apiService.markAllNotificationsRead(userId);
      _notifications = _notifications
          .map((n) => n.copyWith(isRead: true))
          .toList();
      notifyListeners();
    } catch (_) {}
  }

  void clearNotifications() {
    _notifications.clear();
    _seenNotificationIds.clear();
    notifyListeners();
  }

  @override
  void dispose() {
    stopPolling();
    _newNotificationController.close();
    _jobAssignmentController.close();
    super.dispose();
  }
}
