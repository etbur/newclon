import 'dart:convert';
import 'package:flutter/foundation.dart' show kDebugMode, kIsWeb, defaultTargetPlatform, TargetPlatform, debugPrint;
import 'package:http/http.dart' as http;

class ApiService {
  static const String _productionBase = 'https://yekacleansing.gov.et';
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

  static String _activeBase = 'http://$_lanHost:5000';

  static Future<void> checkLocalServer() async {
    final isLocalWeb = kIsWeb && !Uri.base.host.toLowerCase().contains('yekacleansing.gov.et');
    if (!kDebugMode && !isLocalWeb) {
      _activeBase = _productionBase;
      return;
    }
    for (final candidate in _localCandidates) {
      try {
        final res = await http
            .get(Uri.parse(candidate))
            .timeout(const Duration(milliseconds: 1100));
        if (res.statusCode < 500) {
          _activeBase = candidate;
          debugPrint('[MahberatApi] Using local server: $_activeBase');
          return;
        }
      } catch (_) {}
    }
    _activeBase = _productionBase;
  }

  static String get baseHost => _activeBase;
  static String get baseUrl => '$_activeBase/api/mobile';
  static String get transportUrl => '$_activeBase/api/transport';

  static String resolveImageUrl(String url) {
    final trimmed = url.trim();
    if (trimmed.isEmpty) return '';
    if (trimmed.startsWith('/')) return '$baseHost$trimmed';
    if (trimmed.contains('/uploads/')) {
      return '$baseHost${trimmed.substring(trimmed.indexOf('/uploads/'))}';
    }
    return trimmed;
  }

  static List<String> parseImageUrls(String? raw) {
    if (raw == null || raw.trim().isEmpty) return [];
    return raw
        .split(',')
        .map(resolveImageUrl)
        .where((s) => s.isNotEmpty)
        .toList();
  }

  static String? lastLoginError;

  // ── Auth ─────────────────────────────────────────────────────────────────
  static Future<Map<String, dynamic>?> login(
    String username,
    String password,
  ) async {
    lastLoginError = null;
    try {
      final r = await http
          .post(
            Uri.parse('$baseUrl/login'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({'username': username, 'password': password}),
          )
          .timeout(const Duration(seconds: 15));
      if (r.statusCode == 200) {
        return jsonDecode(r.body) as Map<String, dynamic>;
      }
      if (r.statusCode == 401) {
        lastLoginError = 'Invalid username or password';
      } else {
        lastLoginError = 'Server returned ${r.statusCode}';
      }
    } catch (e) {
      final msg = e.toString().toLowerCase();
      if (msg.contains('socketexception') ||
          msg.contains('failed host lookup') ||
          msg.contains('connection refused')) {
        lastLoginError = 'Cannot reach server. Check your internet connection.';
      } else if (msg.contains('timeout')) {
        lastLoginError = 'Connection timed out. Server may be busy.';
      } else {
        lastLoginError = 'Connection error: $e';
      }
    }
    return null;
  }

  // ── Dashboard ─────────────────────────────────────────────────────────────
  static Future<Map<String, dynamic>> getDashboard(int userId) async {
    try {
      // Use working production transport stats endpoint
      final statsR = await http
          .get(
            Uri.parse('$transportUrl/stats?userId=$userId&role=WeredaMahberat'),
          )
          .timeout(const Duration(seconds: 12));
      Map<String, dynamic> stats = {};
      if (statsR.statusCode == 200)
        stats = jsonDecode(statsR.body) as Map<String, dynamic>;

      // Try new dashboard endpoint (works after publish_net8 upload)
      Map<String, dynamic> dash = {};
      try {
        final r = await http
            .get(Uri.parse('$baseUrl/wereda-mahberat/dashboard/$userId'))
            .timeout(const Duration(seconds: 8));
        if (r.statusCode == 200)
          dash = jsonDecode(r.body) as Map<String, dynamic>;
      } catch (_) {}

      final total = (stats['total'] as num?)?.toInt() ?? 0;
      final active =
          ((stats['assigned'] as num?)?.toInt() ?? 0) +
          ((stats['accepted'] as num?)?.toInt() ?? 0) +
          ((stats['pickedUp'] as num?)?.toInt() ?? 0) +
          ((stats['mahberatApproved'] as num?)?.toInt() ?? 0) +
          ((stats['receiptSubmitted'] as num?)?.toInt() ?? 0) +
          ((stats['staffApproved'] as num?)?.toInt() ?? 0);
      final paid = (stats['paid'] as num?)?.toInt() ?? 0;
      final pending = (stats['receiptSubmitted'] as num?)?.toInt() ?? 0;

      return {
        'pendingApproval': dash['pendingApproval'] ?? pending,
        'totalReceipts': dash['totalReceipts'] ?? 0,
        'approvedCount':
            dash['approvedCount'] ??
            (((stats['receiptVerified'] as num?)?.toInt() ?? 0) +
                ((stats['mahberatVerified'] as num?)?.toInt() ?? 0) +
                ((stats['staffApproved'] as num?)?.toInt() ?? 0)),
        'paidCount': paid,
        'totalKg': dash['totalKg'] ?? 0,
        'totalKgMonth': dash['totalKgMonth'] ?? 0,
        'todayNew': dash['todayNew'] ?? 0,
        'transportTotal': total,
        'transportActive': active,
        'transportCompleted':
            dash['transportCompleted'] ??
            (paid + ((stats['subCityFinancePaid'] as num?)?.toInt() ?? 0)),
      };
    } catch (_) {}
    return {};
  }

  // ── Pending approvals ─────────────────────────────────────────────────────
  static Future<List<dynamic>> getPending(int userId) async {
    // Try new endpoint first, fallback to transport requests with ReceiptSubmitted status
    try {
      final r = await http
          .get(Uri.parse('$baseUrl/wereda-mahberat/pending/$userId'))
          .timeout(const Duration(seconds: 8));
      if (r.statusCode == 200) return jsonDecode(r.body) as List<dynamic>;
    } catch (_) {}
    // Fallback: transport requests needing mahberat action
    try {
      final r = await http
          .get(
            Uri.parse(
              '$transportUrl/requests?userId=$userId&role=WeredaMahberat&status=ReceiptSubmitted',
            ),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200) {
        final data = jsonDecode(r.body) as List<dynamic>;
        return data
            .where((e) => (e['status']?.toString() ?? '') == 'ReceiptSubmitted')
            .map(
              (e) => {
                'id': e['id'],
                'requestNumber': e['request_number'] ?? '—',
                'receiptType': 'Transport',
                'weredaName': e['pickup_location'] ?? '—',
                'mahberatName': e['mahberat_user_name'] ?? '—',
                'driverName': e['driver_name'] ?? '—',
                'vehicleName': e['vehicle_plate'] ?? '',
                'kilogram': e['actual_kilogram'] ?? 0,
                'total': e['transport_cost'] ?? 0,
                'date': (e['requested_date']?.toString() ?? '').length >= 10
                    ? (e['requested_date'] as String).substring(0, 10)
                    : '—',
                'status': e['status'] ?? '',
                'notes': e['receipt_notes'] ?? '',
                'imageUrl': e['receipt_photo_url'] ?? '',
              },
            )
            .toList();
      }
    } catch (_) {}
    return [];
  }

  // ── Approved receipts ─────────────────────────────────────────────────────
  static Future<List<dynamic>> getApproved(int userId) async {
    // Always use transport API fallback which works on production
    try {
      final r = await http
          .get(
            Uri.parse(
              '$transportUrl/requests?userId=$userId&role=WeredaMahberat',
            ),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200) {
        final data = jsonDecode(r.body) as List<dynamic>;
        const approvedStatuses = [
          'MahberatVerified',
          'ReceiptVerified',
          'StaffApproved',
          'Approved',
          'Billed',
          'Paid',
          'Closed',
          'SubCityFinancePaid',
        ];
        final filtered = data
            .where(
              (e) => approvedStatuses.contains(e['status']?.toString() ?? ''),
            )
            .map(
              (e) => {
                'id': e['id'],
                'requestNumber': e['request_number'] ?? '—',
                'receiptType': 'Transport',
                'weredaName': e['pickup_location'] ?? '—',
                'mahberatName': e['mahberat_user_name'] ?? '—',
                'driverName': e['driver_name'] ?? '—',
                'vehicleName': e['vehicle_plate'] ?? '',
                'kilogram': e['actual_kilogram'] ?? 0,
                'total': e['transport_cost'] ?? 0,
                'date': (e['requested_date']?.toString() ?? '').length >= 10
                    ? (e['requested_date'] as String).substring(0, 10)
                    : '—',
                'status': e['status'] ?? '',
                'notes': e['mahberat_verification_notes'] ?? '',
                'imageUrl': e['receipt_photo_url'] ?? '',
              },
            )
            .toList();
        // Also try to add staff_receipts from new endpoint
        try {
          final r2 = await http
              .get(Uri.parse('$baseUrl/wereda-mahberat/approved/$userId'))
              .timeout(const Duration(seconds: 8));
          if (r2.statusCode == 200) {
            final extra = jsonDecode(r2.body) as List<dynamic>;
            final extraMahberat = extra
                .where(
                  (e) => (e['receiptType']?.toString() ?? '') != 'Transport',
                )
                .toList();
            if (extraMahberat.isNotEmpty)
              return [...filtered, ...extraMahberat];
          }
        } catch (_) {}
        return filtered;
      }
    } catch (_) {}
    return [];
  }

  // ── Transport requests ────────────────────────────────────────────────────
  static Future<List<dynamic>> getTransport(int userId) async {
    try {
      final r = await http
          .get(
            Uri.parse(
              '$transportUrl/requests?userId=$userId&role=WeredaMahberat',
            ),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200) return jsonDecode(r.body) as List<dynamic>;
    } catch (_) {}
    return [];
  }

  static Future<Map<String, dynamic>> getTransportStats(int userId) async {
    try {
      final r = await http
          .get(
            Uri.parse('$transportUrl/stats?userId=$userId&role=WeredaMahberat'),
          )
          .timeout(const Duration(seconds: 10));
      if (r.statusCode == 200)
        return jsonDecode(r.body) as Map<String, dynamic>;
    } catch (_) {}
    return {};
  }

  // ── Create transport request ──────────────────────────────────────────────
  static Future<Map<String, dynamic>> createTransport({
    required int userId,
    required String userName,
    required String pickup,
    required String destination,
    required String date,
    String time = '',
    String details = '',
    String instructions = '',
  }) async {
    try {
      final r = await http
          .post(
            Uri.parse('$baseUrl/wereda-mahberat/transport'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({
              'userId': userId,
              'userName': userName,
              'pickupLocation': pickup,
              'destination': destination,
              'requestedDate': date,
              'requestedTime': time,
              'passengerItemDetails': details,
              'specialInstructions': instructions,
            }),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200)
        return jsonDecode(r.body) as Map<String, dynamic>;
    } catch (e) {
      return {'success': false, 'message': e.toString()};
    }
    return {'success': false, 'message': 'Server error'};
  }

  // ── Approve / Reject ─────────────────────────────────────────────────────
  static Future<bool> approveReceipt({
    required int id,
    required String receiptType,
    required int userId,
    String notes = '',
  }) async {
    try {
      final r = await http
          .post(
            Uri.parse('$baseUrl/wereda-mahberat/approve'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({
              'id': id,
              'receiptType': receiptType,
              'userId': userId,
              'notes': notes,
            }),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200) return (jsonDecode(r.body)['success'] == true);
    } catch (_) {}
    return false;
  }

  static Future<bool> rejectReceipt({
    required int id,
    required String receiptType,
    required int userId,
    String notes = '',
  }) async {
    try {
      final r = await http
          .post(
            Uri.parse('$baseUrl/wereda-mahberat/reject'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({
              'id': id,
              'receiptType': receiptType,
              'userId': userId,
              'notes': notes,
            }),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200) return (jsonDecode(r.body)['success'] == true);
    } catch (_) {}
    return false;
  }

  // ── Mahberat verify (transport) ───────────────────────────────────────────
  static Future<bool> mahberatVerify({
    required int requestId,
    required int userId,
    required String userName,
    required bool verify,
    String notes = '',
  }) async {
    try {
      final r = await http
          .post(
            Uri.parse('$transportUrl/requests/$requestId/mahberat-verify'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({
              'action': verify ? 'Verify' : 'RequestCorrection',
              'userId': userId,
              'userName': userName,
              'notes': notes,
            }),
          )
          .timeout(const Duration(seconds: 12));
      return r.statusCode == 200;
    } catch (_) {}
    return false;
  }

  // ── Vehicles ──────────────────────────────────────────────────────────────
  static Future<List<dynamic>> getVehicles(int userId) async {
    try {
      final r = await http
          .get(Uri.parse('$baseUrl/wereda-mahberat/vehicles/$userId'))
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200) return jsonDecode(r.body) as List<dynamic>;
    } catch (_) {}
    return [];
  }

  // ── Capital ──────────────────────────────────────────────────────────────
  static Future<Map<String, dynamic>> getCapital(int userId) async {
    try {
      final r = await http
          .get(Uri.parse('$baseUrl/wereda-mahberat/capital/$userId'))
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200)
        return jsonDecode(r.body) as Map<String, dynamic>;
    } catch (_) {}
    return {};
  }

  static Future<bool> addCapital({
    required int userId,
    required String type,
    required String description,
    required double amount,
    String category = '',
  }) async {
    try {
      final r = await http
          .post(
            Uri.parse('$baseUrl/wereda-mahberat/capital'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({
              'userId': userId,
              'transactionType': type,
              'description': description,
              'amount': amount,
              'category': category,
            }),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200) return (jsonDecode(r.body)['success'] == true);
    } catch (_) {}
    return false;
  }

  // ── Monthly receipts ──────────────────────────────────────────────────────
  static Future<List<dynamic>> getMonthlyReceipts(int userId) async {
    try {
      final r = await http
          .get(Uri.parse('$baseUrl/wereda-mahberat/monthly-receipts/$userId'))
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200) return jsonDecode(r.body) as List<dynamic>;
    } catch (_) {}
    return [];
  }

  static Future<bool> addMonthlyReceipt({
    required int userId,
    required String receiptNumber,
    required String month,
    required int year,
    required double totalAmount,
    double paidAmount = 0,
  }) async {
    try {
      final r = await http
          .post(
            Uri.parse('$baseUrl/wereda-mahberat/monthly-receipts'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({
              'userId': userId,
              'receiptNumber': receiptNumber,
              'month': month,
              'year': year,
              'totalAmount': totalAmount,
              'paidAmount': paidAmount,
            }),
          )
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200) return (jsonDecode(r.body)['success'] == true);
    } catch (_) {}
    return false;
  }

  static Future<bool> approveMonthlyReceipt(int id) async {
    try {
      final r = await http
          .post(
            Uri.parse('$baseUrl/wereda-mahberat/monthly-receipts/$id/approve'),
          )
          .timeout(const Duration(seconds: 10));
      return r.statusCode == 200;
    } catch (_) {}
    return false;
  }

  // ── Reports ───────────────────────────────────────────────────────────────
  static Future<Map<String, dynamic>> getReports(int userId) async {
    try {
      final r = await http
          .get(Uri.parse('$baseUrl/wereda-mahberat/reports/$userId'))
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200)
        return jsonDecode(r.body) as Map<String, dynamic>;
    } catch (_) {}
    return {};
  }

  // ── Mahberat pickup confirm/reject ────────────────────────────────────────
  static Future<bool> confirmPickup({
    required int requestId,
    required int userId,
    required String userName,
    required bool approve,
    String notes = '',
  }) async {
    try {
      final r = await http
          .post(
            Uri.parse('$transportUrl/requests/$requestId/mahberat-pickup'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({
              'action': approve ? 'Approve' : 'Reject',
              'userId': userId,
              'userName': userName,
              'notes': notes,
            }),
          )
          .timeout(const Duration(seconds: 12));
      return r.statusCode == 200;
    } catch (_) {
      return false;
    }
  }

  // ── Payroll ───────────────────────────────────────────────────────────────
  static Future<List<dynamic>> getPayroll(int userId) async {
    try {
      final r = await http
          .get(Uri.parse('$baseUrl/wereda-mahberat/payroll/$userId'))
          .timeout(const Duration(seconds: 12));
      if (r.statusCode == 200) return jsonDecode(r.body) as List<dynamic>;
    } catch (_) {}
    return [];
  }
}
