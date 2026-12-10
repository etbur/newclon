class SubmissionModel {
  final int? id;
  final String? receiptNumber;
  final int userId;
  final String role;
  final int weredaId;
  final String? weredaName;
  final int mahberatId;
  final String? mahberatName;
  final int? vehicleId;
  final String? vehicleName;
  final String? driverName;
  final double kilogram;
  final double rate;
  final double total;
  final String date;
  final String time;
  final String? imageUrl;
  final String notes;
  final String status;
  final double? latitude;
  final double? longitude;
  final String receiptType;

  SubmissionModel({
    this.id,
    this.receiptNumber,
    required this.userId,
    required this.role,
    required this.weredaId,
    this.weredaName,
    required this.mahberatId,
    this.mahberatName,
    this.vehicleId,
    this.vehicleName,
    this.driverName,
    required this.kilogram,
    required this.rate,
    required this.total,
    required this.date,
    required this.time,
    this.imageUrl,
    required this.notes,
    this.status = 'Pending',
    this.latitude,
    this.longitude,
    this.receiptType = 'Mahberat',
  });

  static double _toDouble(dynamic v) {
    if (v == null) return 0.0;
    if (v is num) return v.toDouble();
    if (v is String) return double.tryParse(v) ?? 0.0;
    return 0.0;
  }

  factory SubmissionModel.fromJson(Map<String, dynamic> json) {
    return SubmissionModel(
      id: json['id'] is int ? json['id'] : int.tryParse(json['id']?.toString() ?? ''),
      receiptNumber: (json['receiptNumber'] ?? json['receipt_number'])?.toString(),
      userId: json['userId'] ?? json['user_id'] ?? 0,
      role: json['role']?.toString() ?? '',
      weredaId: json['weredaId'] ?? json['wereda_id'] ?? 0,
      weredaName: json['weredaName']?.toString() ?? json['wereda_name']?.toString(),
      mahberatId: json['mahberatId'] ?? json['mahberat_id'] ?? 0,
      mahberatName: json['mahberatName']?.toString() ?? json['mahberat_name']?.toString(),
      vehicleId: json['vehicleId'] ?? json['vehicle_id'],
      vehicleName: json['vehicleName']?.toString() ?? json['vehicle_name']?.toString() ?? json['plate_number']?.toString(),
      driverName: json['driverName']?.toString() ?? json['driver_name']?.toString(),
      kilogram: _toDouble(json['kilogram']),
      rate: _toDouble(json['rate'] ?? json['price'] ?? json['price_per_kg']),
      total: _toDouble(json['total'] ?? json['total_amount'] ?? json['total_price'] ?? json['transport_cost']),
      date: json['date']?.toString() ?? json['receipt_date']?.toString() ?? '',
      time: json['time']?.toString() ?? json['receipt_time']?.toString() ?? '',
      imageUrl: json['imageUrl']?.toString() ?? json['image_path']?.toString() ?? json['image_url']?.toString(),
      notes: json['notes']?.toString() ?? '',
      status: json['status']?.toString() ?? 'Pending',
      latitude: _toDouble(json['latitude']),
      longitude: _toDouble(json['longitude']),
      receiptType: json['receiptType']?.toString() ?? json['receipt_type']?.toString() ?? 'Mahberat',
    );
  }

  Map<String, dynamic> toJson() {
    return {
      if (id != null) 'id': id,
      'userId': userId,
      'role': role,
      'weredaId': weredaId,
      if (weredaName != null) 'weredaName': weredaName,
      'mahberatId': mahberatId,
      if (mahberatName != null) 'mahberatName': mahberatName,
      if (vehicleId != null) 'vehicleId': vehicleId,
      if (vehicleName != null) 'vehicleName': vehicleName,
      if (driverName != null) 'driverName': driverName,
      'kilogram': kilogram,
      'rate': rate,
      'total': total,
      'date': date,
      'time': time,
      if (imageUrl != null) 'imageUrl': imageUrl,
      'notes': notes,
      'status': status,
      if (latitude != null) 'latitude': latitude,
      if (longitude != null) 'longitude': longitude,
      'receiptType': receiptType,
      if (receiptNumber != null && receiptNumber!.isNotEmpty)
        'receiptNumber': receiptNumber,
    };
  }
}
