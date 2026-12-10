import 'package:flutter/material.dart';
import 'package:shared_preferences/shared_preferences.dart';

// ─────────────────────────────────────────────────────────────────────────────
// AppConfigService
// Persists all user-configurable app behaviour settings via SharedPreferences.
// Add to your MultiProvider alongside ThemeProvider.
// ─────────────────────────────────────────────────────────────────────────────
class AppConfigService extends ChangeNotifier {
  // ── Singleton-style lazy init ─────────────────────────────────────────────
  AppConfigService() { _load(); }

  // ══════════════════════════════════════════════════════════════════════════
  // 1. NOTIFICATIONS
  // ══════════════════════════════════════════════════════════════════════════
  bool   _notifEnabled     = true;   // master switch
  bool   _notifSound       = true;
  bool   _notifVibration   = true;
  bool   _notifTransport   = true;   // transport request events
  bool   _notifReceipt     = true;   // receipt status changes
  bool   _notifAnnounce    = true;   // general announcements
  int    _pollIntervalSec  = 30;     // background poll every N seconds

  bool get notifEnabled    => _notifEnabled;
  bool get notifSound      => _notifSound;
  bool get notifVibration  => _notifVibration;
  bool get notifTransport  => _notifTransport;
  bool get notifReceipt    => _notifReceipt;
  bool get notifAnnounce   => _notifAnnounce;
  int  get pollIntervalSec => _pollIntervalSec;

  static const List<({int value, String label})> pollOptions = [
    (value: 15,  label: '15 sec'),
    (value: 30,  label: '30 sec'),
    (value: 60,  label: '1 min'),
    (value: 120, label: '2 min'),
    (value: 300, label: '5 min'),
  ];

  void setNotifEnabled   (bool v)  { _notifEnabled    = v; _save(); notifyListeners(); }
  void setNotifSound     (bool v)  { _notifSound      = v; _save(); notifyListeners(); }
  void setNotifVibration (bool v)  { _notifVibration  = v; _save(); notifyListeners(); }
  void setNotifTransport (bool v)  { _notifTransport  = v; _save(); notifyListeners(); }
  void setNotifReceipt   (bool v)  { _notifReceipt    = v; _save(); notifyListeners(); }
  void setNotifAnnounce  (bool v)  { _notifAnnounce   = v; _save(); notifyListeners(); }
  void setPollInterval   (int  v)  { _pollIntervalSec = v; _save(); notifyListeners(); }

  // ══════════════════════════════════════════════════════════════════════════
  // 2. DATA & SYNC
  // ══════════════════════════════════════════════════════════════════════════
  int    _defaultRangeDays  = 180;  // default date range for reports/history
  bool   _autoRefresh       = true;
  int    _autoRefreshSec    = 60;   // auto-refresh interval in seconds
  bool   _cacheImages       = true;
  int    _maxHistoryRecords = 500;  // max records to load per request

  int  get defaultRangeDays  => _defaultRangeDays;
  bool get autoRefresh       => _autoRefresh;
  int  get autoRefreshSec    => _autoRefreshSec;
  bool get cacheImages       => _cacheImages;
  int  get maxHistoryRecords => _maxHistoryRecords;

  static const List<({int value, String label})> rangeOptions = [
    (value: 7,   label: '7 days'),
    (value: 30,  label: '30 days'),
    (value: 90,  label: '3 months'),
    (value: 180, label: '6 months'),
    (value: 365, label: '1 year'),
  ];

  static const List<({int value, String label})> refreshOptions = [
    (value: 30,  label: '30 sec'),
    (value: 60,  label: '1 min'),
    (value: 120, label: '2 min'),
    (value: 300, label: '5 min'),
    (value: 0,   label: 'Manual'),
  ];

  static const List<({int value, String label})> maxRecordsOptions = [
    (value: 100,  label: '100'),
    (value: 250,  label: '250'),
    (value: 500,  label: '500'),
    (value: 1000, label: '1 000'),
  ];

  void setDefaultRangeDays (int  v) { _defaultRangeDays  = v; _save(); notifyListeners(); }
  void setAutoRefresh      (bool v) { _autoRefresh       = v; _save(); notifyListeners(); }
  void setAutoRefreshSec   (int  v) { _autoRefreshSec    = v; _save(); notifyListeners(); }
  void setCacheImages      (bool v) { _cacheImages       = v; _save(); notifyListeners(); }
  void setMaxHistoryRecords(int  v) { _maxHistoryRecords = v; _save(); notifyListeners(); }

  // ══════════════════════════════════════════════════════════════════════════
  // 3. DISPLAY
  // ══════════════════════════════════════════════════════════════════════════
  bool   _showGpsOnTiles      = true;   // show GPS chip on history tiles
  bool   _showReceiptPhotos   = true;   // show photo thumbnails in lists
  bool   _showReceiptNumbers  = true;   // show receipt # badge
  bool   _showDriverOnTiles   = true;   // show driver/vehicle row
  bool   _animateLists        = true;   // slide-in animations on list items
  String _defaultReportTab    = 'overview'; // 'overview' | 'chart' | 'breakdown'
  String _defaultSortBy       = 'date_desc';

  bool   get showGpsOnTiles     => _showGpsOnTiles;
  bool   get showReceiptPhotos  => _showReceiptPhotos;
  bool   get showReceiptNumbers => _showReceiptNumbers;
  bool   get showDriverOnTiles  => _showDriverOnTiles;
  bool   get animateLists       => _animateLists;
  String get defaultReportTab   => _defaultReportTab;
  String get defaultSortBy      => _defaultSortBy;

  static const List<({String value, String label})> sortByOptions = [
    (value: 'date_desc',  label: 'Newest First'),
    (value: 'date_asc',   label: 'Oldest First'),
    (value: 'kg_desc',    label: 'Heaviest KG'),
    (value: 'money_desc', label: 'Highest ETB'),
    (value: 'trip_desc',  label: 'Most Recent Trip'),
  ];

  void setShowGpsOnTiles    (bool   v) { _showGpsOnTiles     = v; _save(); notifyListeners(); }
  void setShowReceiptPhotos (bool   v) { _showReceiptPhotos  = v; _save(); notifyListeners(); }
  void setShowReceiptNumbers(bool   v) { _showReceiptNumbers = v; _save(); notifyListeners(); }
  void setShowDriverOnTiles (bool   v) { _showDriverOnTiles  = v; _save(); notifyListeners(); }
  void setAnimateLists      (bool   v) { _animateLists       = v; _save(); notifyListeners(); }
  void setDefaultReportTab  (String v) { _defaultReportTab   = v; _save(); notifyListeners(); }
  void setDefaultSortBy     (String v) { _defaultSortBy      = v; _save(); notifyListeners(); }

  // ══════════════════════════════════════════════════════════════════════════
  // 4. SERVER / CONNECTION
  // ══════════════════════════════════════════════════════════════════════════
  bool   _useProduction    = true;
  String _customLocalUrl   = 'https://yekacleansing.gov.et';
  int    _requestTimeoutSec = 15;
  bool   _showDebugLogs    = false;

  bool   get useProduction     => _useProduction;
  String get customLocalUrl    => _customLocalUrl;
  int    get requestTimeoutSec => _requestTimeoutSec;
  bool   get showDebugLogs     => _showDebugLogs;

  /// The effective base host used by ApiService.
  String get effectiveBaseUrl => _useProduction
      ? 'https://yekacleansing.gov.et'
      : _customLocalUrl;

  static const List<({int value, String label})> timeoutOptions = [
    (value: 8,  label: '8 sec'),
    (value: 15, label: '15 sec'),
    (value: 30, label: '30 sec'),
    (value: 60, label: '60 sec'),
  ];

  void setUseProduction   (bool   v) { _useProduction    = v; _save(); notifyListeners(); }
  void setCustomLocalUrl  (String v) { _customLocalUrl   = v.trim(); _save(); notifyListeners(); }
  void setRequestTimeout  (int    v) { _requestTimeoutSec = v; _save(); notifyListeners(); }
  void setShowDebugLogs   (bool   v) { _showDebugLogs    = v; _save(); notifyListeners(); }

  // ══════════════════════════════════════════════════════════════════════════
  // 5. PRIVACY & CACHE
  // ══════════════════════════════════════════════════════════════════════════
  bool _biometricLock    = false;  // placeholder — real biometric needs local_auth
  bool _hideFinancials   = false;  // blur ETB amounts in lists
  bool _screenshotBlock  = false;  // placeholder for FLAG_SECURE

  bool get biometricLock   => _biometricLock;
  bool get hideFinancials  => _hideFinancials;
  bool get screenshotBlock => _screenshotBlock;

  void setBiometricLock  (bool v) { _biometricLock   = v; _save(); notifyListeners(); }
  void setHideFinancials (bool v) { _hideFinancials  = v; _save(); notifyListeners(); }
  void setScreenshotBlock(bool v) { _screenshotBlock = v; _save(); notifyListeners(); }

  /// Wipes all locally cached data (history, images, reports).
  /// Returns number of keys cleared.
  Future<int> clearLocalCache() async {
    try {
      final p = await SharedPreferences.getInstance();
      final cacheKeys = p.getKeys()
          .where((k) => k.startsWith('cache_') || k.startsWith('hist_') || k.startsWith('img_'))
          .toList();
      for (final k in cacheKeys) {
        await p.remove(k);
      }
      notifyListeners();
      return cacheKeys.length;
    } catch (_) { return 0; }
  }

  /// Resets every setting back to factory defaults.
  Future<void> resetToDefaults() async {
    _notifEnabled     = true;
    _notifSound       = true;
    _notifVibration   = true;
    _notifTransport   = true;
    _notifReceipt     = true;
    _notifAnnounce    = true;
    _pollIntervalSec  = 30;
    _defaultRangeDays = 180;
    _autoRefresh      = true;
    _autoRefreshSec   = 60;
    _cacheImages      = true;
    _maxHistoryRecords = 500;
    _showGpsOnTiles   = true;
    _showReceiptPhotos = true;
    _showReceiptNumbers = true;
    _showDriverOnTiles = true;
    _animateLists     = true;
    _defaultReportTab = 'overview';
    _defaultSortBy    = 'date_desc';
    _useProduction    = true;
    _customLocalUrl   = 'https://yekacleansing.gov.et';
    _requestTimeoutSec = 15;
    _showDebugLogs    = false;
    _biometricLock    = false;
    _hideFinancials   = false;
    _screenshotBlock  = false;
    await _save();
    notifyListeners();
  }

  // ── Persistence ────────────────────────────────────────────────────────────
  static const _kPrefix = 'cfg_';

  Future<void> _load() async {
    try {
      final p = await SharedPreferences.getInstance();
      _notifEnabled      = p.getBool('${_kPrefix}notifEnabled')      ?? true;
      _notifSound        = p.getBool('${_kPrefix}notifSound')        ?? true;
      _notifVibration    = p.getBool('${_kPrefix}notifVibration')    ?? true;
      _notifTransport    = p.getBool('${_kPrefix}notifTransport')    ?? true;
      _notifReceipt      = p.getBool('${_kPrefix}notifReceipt')      ?? true;
      _notifAnnounce     = p.getBool('${_kPrefix}notifAnnounce')     ?? true;
      _pollIntervalSec   = p.getInt ('${_kPrefix}pollInterval')      ?? 30;
      _defaultRangeDays  = p.getInt ('${_kPrefix}defaultRange')      ?? 180;
      _autoRefresh       = p.getBool('${_kPrefix}autoRefresh')       ?? true;
      _autoRefreshSec    = p.getInt ('${_kPrefix}autoRefreshSec')    ?? 60;
      _cacheImages       = p.getBool('${_kPrefix}cacheImages')       ?? true;
      _maxHistoryRecords = p.getInt ('${_kPrefix}maxHistory')        ?? 500;
      _showGpsOnTiles    = p.getBool('${_kPrefix}showGps')           ?? true;
      _showReceiptPhotos = p.getBool('${_kPrefix}showPhotos')        ?? true;
      _showReceiptNumbers= p.getBool('${_kPrefix}showReceiptNum')    ?? true;
      _showDriverOnTiles = p.getBool('${_kPrefix}showDriver')        ?? true;
      _animateLists      = p.getBool('${_kPrefix}animateLists')      ?? true;
      _defaultReportTab  = p.getString('${_kPrefix}reportTab')       ?? 'overview';
      _defaultSortBy     = p.getString('${_kPrefix}sortBy')          ?? 'date_desc';
      _useProduction     = p.getBool('${_kPrefix}useProd')           ?? true;
      _customLocalUrl    = p.getString('${_kPrefix}localUrl')        ?? 'https://yekacleansing.gov.et';
      _requestTimeoutSec = p.getInt ('${_kPrefix}timeout')           ?? 15;
      _showDebugLogs     = p.getBool('${_kPrefix}debugLogs')         ?? false;
      _biometricLock     = p.getBool('${_kPrefix}bioLock')           ?? false;
      _hideFinancials    = p.getBool('${_kPrefix}hideFinancials')    ?? false;
      _screenshotBlock   = p.getBool('${_kPrefix}screenshotBlock')   ?? false;
      notifyListeners();
    } catch (e) {
      debugPrint('AppConfigService load error: $e');
    }
  }

  Future<void> _save() async {
    try {
      final p = await SharedPreferences.getInstance();
      await p.setBool  ('${_kPrefix}notifEnabled',    _notifEnabled);
      await p.setBool  ('${_kPrefix}notifSound',      _notifSound);
      await p.setBool  ('${_kPrefix}notifVibration',  _notifVibration);
      await p.setBool  ('${_kPrefix}notifTransport',  _notifTransport);
      await p.setBool  ('${_kPrefix}notifReceipt',    _notifReceipt);
      await p.setBool  ('${_kPrefix}notifAnnounce',   _notifAnnounce);
      await p.setInt   ('${_kPrefix}pollInterval',    _pollIntervalSec);
      await p.setInt   ('${_kPrefix}defaultRange',    _defaultRangeDays);
      await p.setBool  ('${_kPrefix}autoRefresh',     _autoRefresh);
      await p.setInt   ('${_kPrefix}autoRefreshSec',  _autoRefreshSec);
      await p.setBool  ('${_kPrefix}cacheImages',     _cacheImages);
      await p.setInt   ('${_kPrefix}maxHistory',      _maxHistoryRecords);
      await p.setBool  ('${_kPrefix}showGps',         _showGpsOnTiles);
      await p.setBool  ('${_kPrefix}showPhotos',      _showReceiptPhotos);
      await p.setBool  ('${_kPrefix}showReceiptNum',  _showReceiptNumbers);
      await p.setBool  ('${_kPrefix}showDriver',      _showDriverOnTiles);
      await p.setBool  ('${_kPrefix}animateLists',    _animateLists);
      await p.setString('${_kPrefix}reportTab',       _defaultReportTab);
      await p.setString('${_kPrefix}sortBy',          _defaultSortBy);
      await p.setBool  ('${_kPrefix}useProd',         _useProduction);
      await p.setString('${_kPrefix}localUrl',        _customLocalUrl);
      await p.setInt   ('${_kPrefix}timeout',         _requestTimeoutSec);
      await p.setBool  ('${_kPrefix}debugLogs',       _showDebugLogs);
      await p.setBool  ('${_kPrefix}bioLock',         _biometricLock);
      await p.setBool  ('${_kPrefix}hideFinancials',  _hideFinancials);
      await p.setBool  ('${_kPrefix}screenshotBlock', _screenshotBlock);
    } catch (e) {
      debugPrint('AppConfigService save error: $e');
    }
  }
}
