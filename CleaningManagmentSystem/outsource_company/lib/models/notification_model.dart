class AppNotification {
  final int id;
  final int? receiptId;
  final String? requestNumber;
  final String title;
  final String body;
  final String notificationType;
  final bool isRead;
  final String createdAt;

  const AppNotification({
    required this.id,
    this.receiptId,
    this.requestNumber,
    required this.title,
    required this.body,
    required this.notificationType,
    required this.isRead,
    required this.createdAt,
  });

  factory AppNotification.fromJson(Map<String, dynamic> json) {
    final rawRead = json['is_read'] ?? json['isRead'] ?? 0;
    final readBool = rawRead == true || rawRead == 1 || rawRead.toString() == '1';
    return AppNotification(
      id: int.tryParse((json['id'] ?? '0').toString()) ?? 0,
      receiptId: int.tryParse((json['transport_request_id'] ?? json['transportRequestId'] ?? '').toString()),
      requestNumber: (json['request_number'] ?? json['requestNumber'])?.toString(),
      title: (json['title'] ?? 'Notification').toString(),
      body: (json['body'] ?? '').toString(),
      notificationType: (json['notification_type'] ?? json['notificationType'] ?? 'Info').toString(),
      isRead: readBool,
      createdAt: (json['created_at'] ?? json['createdAt'] ?? '').toString(),
    );
  }

  AppNotification copyWith({bool? isRead}) => AppNotification(
        id: id,
        receiptId: receiptId,
        requestNumber: requestNumber,
        title: title,
        body: body,
        notificationType: notificationType,
        isRead: isRead ?? this.isRead,
        createdAt: createdAt,
      );
}
