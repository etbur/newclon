class NotificationModel {
  final int id;
  final int? transportRequestId;
  final String? requestNumber;
  final String title;
  final String body;
  final String notificationType; // "Action", "Success", "Warning", "Info"
  final bool isRead;
  final DateTime createdAt;
  final String? eventType;
  final Map<String, dynamic>? extra;

  NotificationModel({
    required this.id,
    this.transportRequestId,
    this.requestNumber,
    required this.title,
    required this.body,
    required this.notificationType,
    required this.isRead,
    required this.createdAt,
    this.eventType,
    this.extra,
  });

  bool get isJobAssignment {
    final t = title.toLowerCase();
    final b = body.toLowerCase();
    final ev = (eventType ?? '').toLowerCase();
    return ev == 'job_assigned' ||
        ev == 'new_task' ||
        t.contains('assigned') ||
        t.contains('new job') ||
        t.contains('new trip') ||
        t.contains('new task') ||
        b.contains('assigned to you') ||
        b.contains('new trip') ||
        notificationType.toLowerCase() == 'action';
  }

  factory NotificationModel.fromJson(Map<String, dynamic> json) {
    // Parse transportRequestId
    int? reqId;
    if (json['transport_request_id'] != null) {
      reqId = int.tryParse(json['transport_request_id'].toString());
    } else if (json['transportRequestId'] != null) {
      reqId = int.tryParse(json['transportRequestId'].toString());
    } else if (json['requestId'] != null) {
      reqId = int.tryParse(json['requestId'].toString());
    }

    // Parse is_read
    bool read = false;
    final isReadVal = json['is_read'] ?? json['isRead'];
    if (isReadVal is bool) {
      read = isReadVal;
    } else if (isReadVal is num) {
      read = isReadVal == 1;
    } else if (isReadVal is String) {
      read = isReadVal == '1' || isReadVal.toLowerCase() == 'true';
    }

    // Parse createdAt
    DateTime created = DateTime.now();
    final createdVal = json['created_at'] ?? json['createdAt'];
    if (createdVal != null) {
      created = DateTime.tryParse(createdVal.toString()) ?? DateTime.now();
    }

    return NotificationModel(
      id: int.tryParse(json['id']?.toString() ?? '0') ?? 0,
      transportRequestId: reqId,
      requestNumber: (json['request_number'] ?? json['requestNumber'])?.toString(),
      title: json['title']?.toString() ?? 'Notification',
      body: json['body']?.toString() ?? '',
      notificationType: (json['notification_type'] ?? json['notificationType'])?.toString() ?? 'Info',
      isRead: read,
      createdAt: created,
      eventType: (json['event_type'] ?? json['eventType'])?.toString(),
      extra: json['extra'] is Map<String, dynamic>
          ? json['extra'] as Map<String, dynamic>
          : (json['data'] is Map<String, dynamic> ? json['data'] as Map<String, dynamic> : null),
    );
  }

  Map<String, dynamic> toJson() {
    return {
      'id': id,
      'transport_request_id': transportRequestId,
      'request_number': requestNumber,
      'title': title,
      'body': body,
      'notification_type': notificationType,
      'is_read': isRead ? 1 : 0,
      'created_at': createdAt.toIso8601String(),
      'event_type': eventType,
      'extra': extra,
    };
  }

  NotificationModel copyWith({
    int? id,
    int? transportRequestId,
    String? requestNumber,
    String? title,
    String? body,
    String? notificationType,
    bool? isRead,
    DateTime? createdAt,
    String? eventType,
    Map<String, dynamic>? extra,
  }) {
    return NotificationModel(
      id: id ?? this.id,
      transportRequestId: transportRequestId ?? this.transportRequestId,
      requestNumber: requestNumber ?? this.requestNumber,
      title: title ?? this.title,
      body: body ?? this.body,
      notificationType: notificationType ?? this.notificationType,
      isRead: isRead ?? this.isRead,
      createdAt: createdAt ?? this.createdAt,
      eventType: eventType ?? this.eventType,
      extra: extra ?? this.extra,
    );
  }
}
