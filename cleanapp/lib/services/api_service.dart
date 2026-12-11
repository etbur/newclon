import 'dart:convert';
import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;
import 'package:shared_preferences/shared_preferences.dart';
import '../models/user_model.dart';
import '../models/submission_model.dart';
import '../models/notification_model.dart';

class ApiService {
  // ── Server URL ────────────────────────────────────────────────────────────
  // Uses localhost:5000 when available in debug/local mode, otherwise production
  static const String _productionBase = 'https://yekacleansing.gov.et';
  static String get _localBase {
    if (kIsWeb) {
      final host = Uri.base.host.toLowerCase();
      if (host == 'localhost' || host == '127.0.0.1') {
        return 'http://$host:5000';
      }
      return 'http://localhost:5000';
    }
    if (defaultTargetPlatform == TargetPlatform.android) {
      return 'http://10.0.2.2:5000';
    }
    return 'http://localhost:5000';
  }

  static String? _activeBase;
  static String get _baseHost => _activeBase ?? _productionBase;

  /// Checks if the local .NET server (port 5000) is reachable.
  /// If reachable, switches API calls to localhost; otherwise uses production.
  static Future<void> checkLocalServer() async {
    if (!kDebugMode && !(kIsWeb && (Uri.base.host == 'localhost' || Uri.base.host == '127.0.0.1'))) {
      _activeBase = _productionBase;
      return;
    }
    final local = _localBase;
    try {
      final res = await http
          .get(Uri.parse(local))
          .timeout(const Duration(milliseconds: 2500));
      if (res.statusCode < 500) {
        _activeBase = local;
        debugPrint('[ApiService] Using local server: $_activeBase');
        return;
      }
    } catch (_) {
      // Local server not reachable — fall back to production
    }
    _activeBase = _productionBase;
    debugPrint('[ApiService] Local server unavailable, using production: $_activeBase');
  }

  static String get baseHost => _baseHost;
  static String get baseUrl => '$_baseHost/api/mobile';
  static String get transportApiBaseUrl => '$_baseHost/api/transport';
  static String? lastUploadError;

  // ── Image URL Resolution ───────────────────────────────────────────────────
  /// Normalizes image URLs so localhost, private IPs (192.168.x.x, 10.x.x.x),
  /// relative paths (/uploads/..), and http links work seamlessly across
  /// both mobile and web networks.
  static String resolveImageUrl(String url) {
    if (url.trim().isEmpty) return '';
    final trimmed = url.trim();

    // 1. Relative paths starting with '/'
    if (trimmed.startsWith('/')) {
      return '$_baseHost$trimmed';
    }

    // 2. Any URL containing '/uploads/' maps to the active server host
    if (trimmed.contains('/uploads/')) {
      final uploadIndex = trimmed.indexOf('/uploads/');
      return '$_baseHost${trimmed.substring(uploadIndex)}';
    }

    // 3. Normalize local / private IP addresses (192.168.*, 10.*, 172.*, localhost)
    final uri = Uri.tryParse(trimmed);
    if (uri != null) {
      final host = uri.host.toLowerCase();
      final isLocalOrPrivate =
          host == 'localhost' ||
          host == '127.0.0.1' ||
          host == '10.0.2.2' ||
          host.startsWith('192.168.') ||
          host.startsWith('10.') ||
          host.startsWith('172.');

      if (isLocalOrPrivate || host == 'yekacleansing.gov.et') {
        final activeUri = Uri.parse(_baseHost);
        return uri
            .replace(
              scheme: activeUri.scheme,
              host: activeUri.host,
              port: activeUri.hasPort ? activeUri.port : null,
            )
            .toString();
      }
    }

    // 4. Always ensure HTTPS on production domain to avoid mixed-content blocks
    if (trimmed.startsWith('http://yekacleansing.gov.et')) {
      return trimmed.replaceFirst('http://', 'https://');
    }

    return trimmed;
  }

  /// Splits comma-separated image URLs and resolves each into a valid full URL.
  static List<String> parseImageUrls(String? raw) {
    if (raw == null || raw.trim().isEmpty) return [];
    return raw
        .split(',')
        .map((s) => s.trim())
        .where((s) => s.isNotEmpty)
        .map(resolveImageUrl)
        .toList();
  }

  Future<UserModel?> login(String username, String password) async {
    if (kDebugMode && _activeBase != _localBase) {
      await checkLocalServer();
    }
    final response = await http
        .post(
          Uri.parse('$baseUrl/login'),
          headers: {'Content-Type': 'application/json'},
          body: jsonEncode({'username': username, 'password': password}),
        )
        .timeout(const Duration(seconds: 15));

    debugPrint('[ApiService] login(${_baseHost}) -> ${response.statusCode}');
    if (response.statusCode == 200) {
      return UserModel.fromJson(jsonDecode(response.body));
    }
    return null;
  }

  /// Returns the staff-configured price per KG from system_settings.
  /// Falls back to 1.40 if the server can't be reached or no value is set.
  Future<double> getPricePerKg() async {
    try {
      final response = await http
          .get(Uri.parse('$baseUrl/pricing'))
          .timeout(const Duration(seconds: 8));
      if (response.statusCode == 200) {
        final data = jsonDecode(response.body);
        return (data['pricePerKg'] as num?)?.toDouble() ?? 1.4;
      }
    } catch (_) {}
    return 1.4;
  }

  Future<List<Map<String, dynamic>>> getWeredas() async {
    try {
      final response = await http.get(Uri.parse('$baseUrl/weredas'));
      if (response.statusCode == 200) {
        return List<Map<String, dynamic>>.from(jsonDecode(response.body));
      }
      return [];
    } catch (_) {
      return [];
    }
  }

  Future<List<Map<String, dynamic>>> getMahberats() async {
    try {
      final response = await http.get(Uri.parse('$baseUrl/mahberats'));
      if (response.statusCode == 200) {
        return List<Map<String, dynamic>>.from(jsonDecode(response.body));
      }
      return [];
    } catch (_) {
      return [];
    }
  }

  Future<List<Map<String, dynamic>>> getCompanies() async {
    try {
      final response = await http.get(Uri.parse('$baseUrl/companies'));
      if (response.statusCode == 200) {
        return List<Map<String, dynamic>>.from(jsonDecode(response.body));
      }
      return [];
    } catch (_) {
      return [];
    }
  }

  Future<List<Map<String, dynamic>>> getVehicles() async {
    try {
      final response = await http.get(Uri.parse('$baseUrl/vehicles'));
      if (response.statusCode == 200) {
        return List<Map<String, dynamic>>.from(jsonDecode(response.body));
      }
      return [];
    } catch (_) {
      return [];
    }
  }

  Future<bool> submitWork(SubmissionModel submission) async {
    try {
      final response = await http.post(
        Uri.parse('$baseUrl/submit'),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode(submission.toJson()),
      );
      return response.statusCode == 200 || response.statusCode == 201;
    } catch (_) {
      return false;
    }
  }

  // ── OCR / Receipt Data Extraction ────────────────────────────────────────
  /// Sends an image to the server for OCR and returns extracted fields:
  /// { 'kg': double?, 'weredaName': String?, 'mahberatName': String? }
  Future<Map<String, dynamic>> extractReceiptData(dynamic imageFile) async {
    try {
      var request = http.MultipartRequest(
        'POST',
        Uri.parse('$baseUrl/extract-receipt'),
      );

      if (imageFile is String) {
        request.files.add(
          await http.MultipartFile.fromPath('image', imageFile),
        );
      } else {
        final bytes = await imageFile.readAsBytes();
        final fileName = (imageFile.name as String?) ?? 'receipt.jpg';
        request.files.add(
          http.MultipartFile.fromBytes('image', bytes, filename: fileName),
        );
      }

      final streamedResponse = await request.send().timeout(
        const Duration(seconds: 20),
      );
      final response = await http.Response.fromStream(streamedResponse);

      if (response.statusCode == 200) {
        final data = jsonDecode(response.body) as Map<String, dynamic>;
        return {
          'kg': data['kg'] != null ? double.tryParse('${data['kg']}') : null,
          'receiptNumber': (data['receipt_number'] ?? data['site_number'] ?? data['receiptNumber'])?.toString(),
          'weredaName': data['wereda_name'] as String?,
          'mahberatName': data['mahberat_name'] as String?,
          'weredaId': data['wereda_id'] as int?,
          'mahberatId': data['mahberat_id'] as int?,
        };
      }
      return {};
    } catch (_) {
      return {};
    }
  }

  Future<String?> uploadImage(dynamic imageFile) async {
    lastUploadError = null;
    try {
      var request = http.MultipartRequest(
        'POST',
        Uri.parse('$baseUrl/upload-image'),
      );

      if (imageFile is String) {
        request.files.add(await http.MultipartFile.fromPath('file', imageFile));
      } else {
        final bytes = await imageFile.readAsBytes();
        var fileName = (imageFile.name ?? '').toString().trim();
        if (fileName.isEmpty || !fileName.contains('.')) {
          fileName = 'receipt_${DateTime.now().millisecondsSinceEpoch}.jpg';
        }
        request.files.add(
          http.MultipartFile.fromBytes('file', bytes, filename: fileName),
        );
      }

      final streamedResponse = await request.send().timeout(
        const Duration(seconds: 25),
      );
      final response = await http.Response.fromStream(streamedResponse);

      if (response.statusCode == 200) {
        final data = jsonDecode(response.body);
        final rawPath = (data['url'] ?? '').toString();
        if (rawPath.isNotEmpty) {
          final serverBase = baseUrl.replaceAll('/api/mobile', '');
          return rawPath.startsWith('http') ? rawPath : '$serverBase$rawPath';
        }
      }
      lastUploadError = 'HTTP ${response.statusCode}: ${response.body}';
      debugPrint('[ApiService.uploadImage] $lastUploadError');
      return null;
    } catch (e) {
      lastUploadError = e.toString();
      debugPrint('[ApiService.uploadImage] Exception: $e');
      return null;
    }
  }

  Future<List<SubmissionModel>> getHistory(int userId, {bool? isDriver}) async {
    final cacheKey = 'cached_history_$userId';
    List<SubmissionModel> list = [];

    // 1. Try server endpoint /history/$userId
    try {
      final response = await http
          .get(Uri.parse('$baseUrl/history/$userId'))
          .timeout(const Duration(seconds: 12));
      if (response.statusCode == 200) {
        final decoded = jsonDecode(response.body);
        if (decoded is List) {
          list = _parseHistoryList(decoded);
        }
      }
    } catch (e) {
      debugPrint('getHistory network error: $e');
    }

    // 2. Fetch driver transport requests (crucial for drivers & when history endpoint fails or lacks TR data)
    final shouldFetchTrips = (isDriver == true) || list.isEmpty;
    if (shouldFetchTrips) {
      try {
        final driverTrips = await getDriverTransportRequests(userId);
        if (driverTrips.isNotEmpty) {
          final existingNumbers = list
              .map((e) => (e.receiptNumber ?? '').toUpperCase())
              .where((s) => s.isNotEmpty)
              .toSet();
          final existingIds = list.map((e) => e.id).toSet();

          for (final trip in driverTrips) {
            final reqNum =
                (trip['request_number'] ?? trip['receipt_number'] ?? '')
                    .toString()
                    .toUpperCase();
            final tripId = trip['id'] is int
                ? trip['id'] as int
                : int.tryParse(trip['id']?.toString() ?? '') ?? 0;

            if (reqNum.isNotEmpty && existingNumbers.contains(reqNum)) continue;
            if (tripId > 0 &&
                existingIds.contains(tripId) &&
                list.any(
                  (e) => e.receiptType == 'Transport' && e.id == tripId,
                )) {
              continue;
            }

            double kg =
                (trip['actual_kilogram'] as num?)?.toDouble() ??
                (trip['kilogram'] as num?)?.toDouble() ??
                0.0;
            if (kg <= 0 && trip['passenger_item_details'] != null) {
              final match = RegExp(
                r'(\d+(?:\.\d+)?)\s*(?:kg|kilo)',
                caseSensitive: false,
              ).firstMatch(trip['passenger_item_details'].toString());
              if (match != null) {
                kg = double.tryParse(match.group(1) ?? '0') ?? 0.0;
              }
            }

            final status = trip['status']?.toString() ?? 'Approved';
            final isCompletedOrHasKg =
                kg > 0 ||
                [
                  'ReceiptSubmitted',
                  'MahberatVerified',
                  'ReceiptVerified',
                  'StaffApproved',
                  'Approved',
                  'Billed',
                  'Paid',
                  'Closed',
                  'Completed',
                ].contains(status);

            if (!isCompletedOrHasKg) continue;

            final rawDate =
                (trip['receipt_submitted_at'] ??
                        trip['requested_date'] ??
                        trip['created_at'] ??
                        '')
                    .toString();
            final dateStr = rawDate.split('T').first;

            list.add(
              SubmissionModel(
                id: tripId,
                userId: userId,
                role: 'driver',
                weredaId:
                    trip['receipt_wereda_id'] as int? ??
                    trip['wereda_id'] as int? ??
                    0,
                mahberatId:
                    trip['receipt_mahberat_id'] as int? ??
                    trip['mahberat_id'] as int? ??
                    0,
                weredaName:
                    trip['wereda_name']?.toString() ??
                    trip['pickup_location']?.toString() ??
                    '',
                mahberatName:
                    trip['mahberat_name']?.toString() ??
                    trip['mahberat_user_name']?.toString() ??
                    (trip['destination'] != null
                        ? 'Dest: ${trip['destination']}'
                        : ''),
                driverName: trip['driver_name']?.toString() ?? '',
                vehicleName: trip['vehicle_plate']?.toString() ?? '',
                kilogram: kg,
                rate: (trip['price_per_kg'] as num?)?.toDouble() ?? 0.0,
                total: (trip['transport_cost'] as num?)?.toDouble() ?? 0.0,
                date: dateStr,
                time: (trip['requested_time'] ?? '')?.toString() ?? '',
                status: status,
                notes:
                    (trip['receipt_notes'] ??
                            trip['special_instructions'] ??
                            trip['notes'] ??
                            '')
                        .toString(),
                imageUrl:
                    (trip['receipt_photo_url'] ?? '').toString().isNotEmpty
                    ? trip['receipt_photo_url'].toString()
                    : null,
                receiptType:
                    trip['vehicle_category']?.toString() ??
                    trip['request_category']?.toString() ??
                    'Transport',
                receiptNumber:
                    trip['receipt_number']?.toString() ??
                    trip['request_number']?.toString(),
              ),
            );
          }
        }
      } catch (e) {
        debugPrint('getDriverTransportRequests error in getHistory: $e');
      }
    }

    // If list has items, cache it so offline/future loads are instant
    if (list.isNotEmpty) {
      try {
        final prefs = await SharedPreferences.getInstance();
        final enc = jsonEncode(list.map((e) => e.toJson()).toList());
        await prefs.setString(cacheKey, enc);
      } catch (_) {}
      return list;
    }

    // Fallback 1: Read from local cache so analysis is never 0
    try {
      final prefs = await SharedPreferences.getInstance();
      final cachedJson = prefs.getString(cacheKey);
      if (cachedJson != null && cachedJson.isNotEmpty) {
        List<dynamic> data = jsonDecode(cachedJson);
        final cached = _parseHistoryList(data);
        if (cached.isNotEmpty) return cached;
      }
    } catch (_) {}

    // Fallback 2: Check outsource receipts endpoint
    try {
      final outResp = await http
          .get(Uri.parse('$baseUrl/outsource-receipts/$userId'))
          .timeout(const Duration(seconds: 6));
      if (outResp.statusCode == 200) {
        List<dynamic> list2 = jsonDecode(outResp.body);
        if (list2.isNotEmpty) {
          final mapped = list2.map((json) {
            return SubmissionModel(
              id: json['id'],
              userId: userId,
              role: 'outsource',
              weredaId: 0,
              mahberatId: 0,
              weredaName: json['wereda_name']?.toString() ?? '',
              mahberatName: json['company_name']?.toString() ?? '',
              driverName: json['driver_name']?.toString() ?? '',
              vehicleName: json['plate_number']?.toString() ?? '',
              kilogram: (json['kilogram'] as num?)?.toDouble() ?? 0.0,
              rate: (json['price'] as num?)?.toDouble() ?? 0.0,
              total: (json['total_amount'] as num?)?.toDouble() ?? 0.0,
              date: json['receipt_date']?.toString() ?? '',
              time: json['receipt_time']?.toString() ?? '',
              status: json['status']?.toString() ?? 'Pending',
              notes: json['notes']?.toString() ?? '',
              imageUrl: json['image_url']?.toString(),
              receiptType: 'Outsource',
              receiptNumber: json['receipt_number']?.toString(),
            );
          }).toList();
          return mapped;
        }
      }
    } catch (_) {}

    // Fallback 3: Check private receipts endpoint
    try {
      final privResp = await http
          .get(Uri.parse('$baseUrl/private-receipts/$userId'))
          .timeout(const Duration(seconds: 6));
      if (privResp.statusCode == 200) {
        List<dynamic> list3 = jsonDecode(privResp.body);
        if (list3.isNotEmpty) {
          final mapped = list3.map((json) {
            return SubmissionModel(
              id: json['id'],
              userId: userId,
              role: 'private',
              weredaId: 0,
              mahberatId: 0,
              weredaName: json['wereda_name']?.toString() ?? '',
              mahberatName: json['company_name']?.toString() ?? '',
              driverName: json['driver_name']?.toString() ?? '',
              vehicleName: json['plate_number']?.toString() ?? '',
              kilogram: (json['kilogram'] as num?)?.toDouble() ?? 0.0,
              rate: (json['price'] as num?)?.toDouble() ?? 0.0,
              total: (json['total_amount'] as num?)?.toDouble() ?? 0.0,
              date: json['receipt_date']?.toString() ?? '',
              time: json['receipt_time']?.toString() ?? '',
              status: json['status']?.toString() ?? 'Pending',
              notes: json['notes']?.toString() ?? '',
              imageUrl: json['image_url']?.toString(),
              receiptType: 'Private',
              receiptNumber: json['receipt_number']?.toString(),
            );
          }).toList();
          return mapped;
        }
      }
    } catch (_) {}

    return [];
  }

  List<SubmissionModel> _parseHistoryList(List<dynamic> data) {
    return data.map((json) {
      final m = Map<String, dynamic>.from(json as Map);
      m['userId'] ??= 0;
      m['role'] ??= '';
      m['weredaId'] ??= 0;
      m['mahberatId'] ??= 0;
      return SubmissionModel.fromJson(m);
    }).toList();
  }

  Future<List<SubmissionModel>> getPendingSubmissions() async {
    try {
      final response = await http.get(Uri.parse('$baseUrl/pending'));
      if (response.statusCode == 200) {
        List<dynamic> data = jsonDecode(response.body);
        return data.map((json) {
          final m = Map<String, dynamic>.from(json as Map);
          m['userId'] ??= 0;
          m['role'] ??= '';
          m['weredaId'] ??= 0;
          m['mahberatId'] ??= 0;
          return SubmissionModel.fromJson(m);
        }).toList();
      }
      return [];
    } catch (_) {
      return [];
    }
  }

  Future<bool> updateSubmissionStatus(
    int id,
    String status, {
    String receiptType = 'Mahberat',
  }) async {
    try {
      final response = await http.post(
        Uri.parse('$baseUrl/submissions/$id/status'),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode({'status': status, 'receiptType': receiptType}),
      );
      return response.statusCode == 200;
    } catch (_) {
      return false;
    }
  }

  // ══════════════════════════════════════════════════════════════════════
  // NOTIFICATION APIs
  // ══════════════════════════════════════════════════════════════════════

  Future<List<NotificationModel>> getNotifications(int userId) async {
    try {
      final response = await http.get(
        Uri.parse('$transportApiBaseUrl/notifications/$userId'),
      );
      if (response.statusCode == 200) {
        List<dynamic> data = jsonDecode(response.body);
        return data.map((json) => NotificationModel.fromJson(json)).toList();
      }
      return [];
    } catch (_) {
      return [];
    }
  }

  Future<bool> markNotificationAsRead(int notificationId) async {
    try {
      final response = await http.post(
        Uri.parse('$transportApiBaseUrl/notifications/$notificationId/read'),
      );
      return response.statusCode == 200;
    } catch (_) {
      return false;
    }
  }

  Future<bool> markAllNotificationsRead(int userId) async {
    try {
      final response = await http.post(
        Uri.parse('$transportApiBaseUrl/notifications/read-all/$userId'),
      );
      return response.statusCode == 200;
    } catch (_) {
      return false;
    }
  }

  // ══════════════════════════════════════════════════════════════════════
  // TRANSPORT REQUEST APIs
  // ══════════════════════════════════════════════════════════════════════

  Future<Map<String, dynamic>> acceptTransportRequest(
    int requestId, {
    required int driverId,
    required String driverName,
    String? notes,
  }) async {
    final url = '$transportApiBaseUrl/requests/$requestId/driver-action';
    final body = jsonEncode({
      'action': 'Accept',
      'driverId': driverId,
      'driverName': driverName,
      'notes': notes ?? '',
    });
    debugLog('POST', url, body);
    try {
      final response = await http.post(
        Uri.parse(url),
        headers: {'Content-Type': 'application/json'},
        body: body,
      );
      debugLog('RESPONSE', url, '${response.statusCode}: ${response.body}');
      final ok = response.statusCode == 200 || response.statusCode == 201;
      return {
        'success': ok,
        'statusCode': response.statusCode,
        'message': _parseMessage(response.body),
      };
    } catch (e) {
      debugLog('ERROR', url, e.toString());
      return {'success': false, 'statusCode': 0, 'message': e.toString()};
    }
  }

  Future<Map<String, dynamic>> rejectTransportRequest(
    int requestId, {
    required int driverId,
    required String driverName,
    String? notes,
  }) async {
    final url = '$transportApiBaseUrl/requests/$requestId/driver-action';
    final body = jsonEncode({
      'action': 'Reject',
      'driverId': driverId,
      'driverName': driverName,
      'notes': notes ?? '',
    });
    debugLog('POST', url, body);
    try {
      final response = await http.post(
        Uri.parse(url),
        headers: {'Content-Type': 'application/json'},
        body: body,
      );
      debugLog('RESPONSE', url, '${response.statusCode}: ${response.body}');
      final ok = response.statusCode == 200 || response.statusCode == 201;
      return {
        'success': ok,
        'statusCode': response.statusCode,
        'message': _parseMessage(response.body),
      };
    } catch (e) {
      debugLog('ERROR', url, e.toString());
      return {'success': false, 'statusCode': 0, 'message': e.toString()};
    }
  }

  Future<Map<String, dynamic>> getReportData(
    int userId, {
    String? startDate,
    String? endDate,
  }) async {
    try {
      var url = '$baseUrl/reports/$userId';
      if (startDate != null && endDate != null) {
        url += '?startDate=$startDate&endDate=$endDate';
      }
      final response = await http
          .get(Uri.parse(url))
          .timeout(const Duration(seconds: 10));
      if (response.statusCode == 200) {
        final decoded = jsonDecode(response.body);
        if (decoded is Map<String, dynamic>) {
          final list = decoded['data'] as List?;
          if (list != null && list.isNotEmpty) {
            return decoded;
          }
        }
      }
    } catch (e) {
      debugPrint('getReportData error: $e');
    }

    // Fallback: Synthesize report data from getHistory so reports are never 0!
    try {
      final history = await getHistory(userId);
      DateTime? from;
      DateTime? to;
      if (startDate != null) from = DateTime.tryParse(startDate);
      if (endDate != null)
        to = DateTime.tryParse(endDate)?.add(const Duration(days: 1));

      final filtered = history
          .where((item) {
            if (from == null && to == null) return true;
            final d = DateTime.tryParse(item.date);
            if (d == null) return true;
            if (from != null && d.isBefore(from)) return false;
            if (to != null && d.isAfter(to)) return false;
            return true;
          })
          .map(
            (item) => {
              'kilogram': item.kilogram,
              'total': item.total,
              'date': item.date,
              'status': item.status,
              'receiptType': item.receiptType,
              'receiptNumber': item.receiptNumber,
              'weredaName': item.weredaName,
              'mahberatName': item.mahberatName,
              'driverName': item.driverName,
              'imageUrl': item.imageUrl,
            },
          )
          .toList();

      return {
        'data': filtered,
        'startDate': startDate ?? '',
        'endDate': endDate ?? '',
      };
    } catch (_) {
      return {
        'data': [],
        'startDate': startDate ?? '',
        'endDate': endDate ?? '',
      };
    }
  }

  Future<List<Map<String, dynamic>>> getDriverTransportRequests(
    int userId,
  ) async {
    // Try multiple possible URL patterns to find the correct server route
    final candidates = [
      '$transportApiBaseUrl/requests?userId=$userId&role=driver',
      '$baseUrl/transport/requests?userId=$userId&role=driver',
      '$baseUrl/driver-requests?userId=$userId',
      '$_productionBase/api/transport/requests?userId=$userId&role=driver',
    ];

    for (final url in candidates) {
      debugLog('GET', url, '');
      try {
        final response = await http
            .get(Uri.parse(url))
            .timeout(const Duration(seconds: 8));
        debugLog(
          'RESPONSE',
          url,
          '${response.statusCode}: ${response.body.substring(0, response.body.length.clamp(0, 300))}',
        );
        if (response.statusCode == 200) {
          final data = jsonDecode(response.body);
          if (data is List) {
            debugLog('SUCCESS', url, 'Found ${data.length} trips');
            return List<Map<String, dynamic>>.from(data);
          }
        }
      } catch (e) {
        debugLog('ERROR', url, e.toString());
      }
    }
    return [];
  }

  Future<Map<String, dynamic>> markTransportPickedUp(
    int requestId, {
    required int driverId,
    required String driverName,
    String? notes,
  }) async {
    final url = '$transportApiBaseUrl/requests/$requestId/driver-pickup';
    final body = jsonEncode({
      'driverId': driverId,
      'driverName': driverName,
      'notes': notes ?? '',
    });
    debugLog('POST', url, body);
    try {
      final response = await http.post(
        Uri.parse(url),
        headers: {'Content-Type': 'application/json'},
        body: body,
      );
      debugLog('RESPONSE', url, '${response.statusCode}: ${response.body}');
      final ok = response.statusCode == 200 || response.statusCode == 201;
      return {
        'success': ok,
        'statusCode': response.statusCode,
        'message': _parseMessage(response.body),
      };
    } catch (e) {
      debugLog('ERROR', url, e.toString());
      return {'success': false, 'statusCode': 0, 'message': e.toString()};
    }
  }

  Future<Map<String, dynamic>> submitTransportReceipt(
    int requestId, {
    required int driverId,
    required String driverName,
    String? receiptPhotoUrl,
    String? notes,
    double? actualKilogram,
    int? weredaId,
    int? mahberatId,
    String? pickupLocation,
    String? receiptNumber,
  }) async {
    final url = '$transportApiBaseUrl/requests/$requestId/receipt-submit';
    final body = jsonEncode({
      'driverId': driverId,
      'driverName': driverName,
      'receiptPhotoUrl': receiptPhotoUrl ?? '',
      'notes': notes ?? '',
      'actualKilogram': actualKilogram,
      'weredaId': weredaId,
      'mahberatId': mahberatId,
      if (pickupLocation != null && pickupLocation.isNotEmpty)
        'pickupLocation': pickupLocation,
      if (receiptNumber != null && receiptNumber.isNotEmpty)
        'receiptNumber': receiptNumber,
    });
    debugLog('POST', url, body);
    try {
      final response = await http.post(
        Uri.parse(url),
        headers: {'Content-Type': 'application/json'},
        body: body,
      );
      debugLog('RESPONSE', url, '${response.statusCode}: ${response.body}');
      final ok = response.statusCode == 200 || response.statusCode == 201;
      Map<String, dynamic>? decoded;
      try {
        decoded = jsonDecode(response.body) as Map<String, dynamic>?;
      } catch (_) {}
      return {
        'success': ok,
        'statusCode': response.statusCode,
        'message': _parseMessage(response.body),
        'receiptNumber': decoded?['receiptNumber'] as String?,
      };
    } catch (e) {
      debugLog('ERROR', url, e.toString());
      return {'success': false, 'statusCode': 0, 'message': e.toString()};
    }
  }

  // ── Private Company Rep APIs ──────────────────────────────────────────────

  Future<Map<String, dynamic>?> getPrivateCompanyInfo(int userId) async {
    try {
      final r = await http.get(Uri.parse('$baseUrl/private-company/$userId'));
      if (r.statusCode == 200) {
        return jsonDecode(r.body) as Map<String, dynamic>;
      }
      return null;
    } catch (_) {
      return null;
    }
  }

  Future<bool> submitPrivateReceipt({
    required int userId,
    required int weredaId,
    int? vehicleId,
    required double kilogram,
    required double price,
    required String date,
    required String time,
    String? notes,
    String? imageUrl,
    String? receiptNumber,
  }) async {
    try {
      final r = await http.post(
        Uri.parse('$baseUrl/submit-private-receipt'),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode({
          'userId': userId,
          'weredaId': weredaId,
          'vehicleId': vehicleId,
          'kilogram': kilogram,
          'price': price,
          'date': date,
          'time': time,
          'notes': notes ?? '',
          'imageUrl': imageUrl ?? '',
          if (receiptNumber != null && receiptNumber.isNotEmpty)
            'receiptNumber': receiptNumber.toUpperCase(),
        }),
      );
      return r.statusCode == 200;
    } catch (_) {
      return false;
    }
  }

  Future<List<Map<String, dynamic>>> getPrivateReceipts(int userId) async {
    try {
      final r = await http.get(Uri.parse('$baseUrl/private-receipts/$userId'));
      if (r.statusCode == 200) {
        return List<Map<String, dynamic>>.from(jsonDecode(r.body));
      }
      return [];
    } catch (_) {
      return [];
    }
  }

  // ── Settings APIs ─────────────────────────────────────────────────────────

  Future<Map<String, dynamic>> changePassword({
    required int userId,
    required String oldPassword,
    required String newPassword,
  }) async {
    try {
      final r = await http.post(
        Uri.parse('$baseUrl/change-password'),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode({
          'userId': userId,
          'oldPassword': oldPassword,
          'newPassword': newPassword,
        }),
      );
      return jsonDecode(r.body) as Map<String, dynamic>;
    } catch (_) {
      return {'success': false, 'message': 'Network error. Please try again.'};
    }
  }

  Future<Map<String, dynamic>> updateProfile({
    required int userId,
    required String phone,
  }) async {
    try {
      final r = await http.post(
        Uri.parse('$baseUrl/update-profile'),
        headers: {'Content-Type': 'application/json'},
        body: jsonEncode({'userId': userId, 'phone': phone}),
      );
      return jsonDecode(r.body) as Map<String, dynamic>;
    } catch (_) {
      return {'success': false, 'message': 'Network error. Please try again.'};
    }
  }

  // ══════════════════════════════════════════════════════════════════════
  // HISTORY — filtered / sorted query
  // ══════════════════════════════════════════════════════════════════════

  /// Fetches submission history with optional server-side filters.
  /// Falls back to [getHistory] if the filtered endpoint is unavailable.
  ///
  /// [statusFilter]  — e.g. 'Approved', 'Paid' (pass null or 'All' to skip)
  /// [typeFilter]    — e.g. 'Mahberat', 'Outsource', 'Private' (null = all)
  /// [startDate]     — ISO date string 'yyyy-MM-dd'
  /// [endDate]       — ISO date string 'yyyy-MM-dd'
  /// [sortBy]        — 'date_desc' | 'date_asc' | 'kg_desc' | 'kg_asc' |
  ///                   'money_desc' | 'money_asc' | 'trip_desc'
  Future<List<SubmissionModel>> getHistoryWithFilters(
    int userId, {
    String? statusFilter,
    String? typeFilter,
    String? startDate,
    String? endDate,
    String sortBy = 'date_desc',
  }) async {
    // Build query string
    final params = <String, String>{'userId': '$userId'};
    if (statusFilter != null && statusFilter != 'All') {
      params['status'] = statusFilter;
    }
    if (typeFilter != null && typeFilter != 'All') params['type'] = typeFilter;
    if (startDate != null) params['startDate'] = startDate;
    if (endDate != null) params['endDate'] = endDate;
    if (sortBy.isNotEmpty) params['sortBy'] = sortBy;

    final uri = Uri.parse(
      '$baseUrl/history-filtered',
    ).replace(queryParameters: params);
    debugLog('GET', uri.toString(), '');

    try {
      final response = await http.get(uri).timeout(const Duration(seconds: 12));
      debugLog(
        'RESPONSE',
        uri.toString(),
        '${response.statusCode}: ${response.body.substring(0, response.body.length.clamp(0, 200))}',
      );

      if (response.statusCode == 200) {
        final data = jsonDecode(response.body);
        if (data is List) {
          return data.map((json) {
            json['userId'] ??= 0;
            json['role'] ??= '';
            json['weredaId'] ??= 0;
            json['mahberatId'] ??= 0;
            json['rate'] ??= 0.0;
            return SubmissionModel.fromJson(json as Map<String, dynamic>);
          }).toList();
        }
      }
    } catch (e) {
      debugLog('ERROR', uri.toString(), e.toString());
    }

    // Graceful fallback: use local getHistory and filter in-memory
    debugLog(
      'FALLBACK',
      uri.toString(),
      'Falling back to local filter via getHistory',
    );
    final all = await getHistory(userId);

    List<SubmissionModel> result = all;

    if (statusFilter != null && statusFilter != 'All') {
      result = result
          .where((s) => s.status.toLowerCase() == statusFilter.toLowerCase())
          .toList();
    }
    if (typeFilter != null && typeFilter != 'All') {
      result = result
          .where((s) => s.receiptType.toLowerCase() == typeFilter.toLowerCase())
          .toList();
    }
    if (startDate != null) {
      try {
        final from = DateTime.parse(startDate);
        result = result.where((s) {
          try {
            return !DateTime.parse(s.date).isBefore(from);
          } catch (_) {
            return true;
          }
        }).toList();
      } catch (_) {}
    }
    if (endDate != null) {
      try {
        final to = DateTime.parse(endDate).add(const Duration(days: 1));
        result = result.where((s) {
          try {
            return DateTime.parse(s.date).isBefore(to);
          } catch (_) {
            return true;
          }
        }).toList();
      } catch (_) {}
    }

    result.sort((a, b) {
      switch (sortBy) {
        case 'date_asc':
          return a.date.compareTo(b.date);
        case 'kg_desc':
          return b.kilogram.compareTo(a.kilogram);
        case 'kg_asc':
          return a.kilogram.compareTo(b.kilogram);
        case 'money_desc':
          return b.total.compareTo(a.total);
        case 'money_asc':
          return a.total.compareTo(b.total);
        case 'trip_desc':
          return (b.id ?? 0).compareTo(a.id ?? 0);
        default:
          return b.date.compareTo(a.date);
      }
    });

    return result;
  }

  /// Extract a human-readable message from a JSON or plain-text response body.
  String _parseMessage(String body) {
    if (body.isEmpty) return 'No response from server.';
    try {
      final decoded = jsonDecode(body);
      if (decoded is Map) {
        return decoded['message']?.toString() ??
            decoded['error']?.toString() ??
            decoded['detail']?.toString() ??
            decoded['msg']?.toString() ??
            body;
      }
      return decoded.toString();
    } catch (_) {}
    return body.length > 300 ? '${body.substring(0, 300)}…' : body;
  }

  /// Logs API calls to the Flutter debug console.
  void debugLog(String type, String url, String detail) {
    if (kDebugMode) {
      debugPrint('🌐 [$type] $url');
      if (detail.isNotEmpty) debugPrint('   ↳ $detail');
    }
  }
}
