class OutsourceReceipt {
  final int id;
  final String receiptNumber;
  final String weredaName;
  final String companyName;
  final String driverName;
  final String plateNumber;
  final double kilogram;
  final double price;
  final double total;
  final String date;
  final String time;
  final String status;
  final String notes;
  final String imageUrl;
  final int mahberatApproved;
  final String mahberatApprovedBy;
  final String mahberatApprovedAt;
  final String mahberatNotes;
  final String approvedBy;
  final String approvedAt;
  final String rejectedBy;
  final String rejectNotes;
  final String registeredAt;

  const OutsourceReceipt({
    required this.id,
    required this.receiptNumber,
    required this.weredaName,
    required this.companyName,
    required this.driverName,
    required this.plateNumber,
    required this.kilogram,
    required this.price,
    required this.total,
    required this.date,
    required this.time,
    required this.status,
    required this.notes,
    required this.imageUrl,
    required this.mahberatApproved,
    required this.mahberatApprovedBy,
    required this.mahberatApprovedAt,
    required this.mahberatNotes,
    required this.approvedBy,
    required this.approvedAt,
    required this.rejectedBy,
    required this.rejectNotes,
    required this.registeredAt,
  });

  factory OutsourceReceipt.fromJson(Map<String, dynamic> json) {
    double toD(dynamic v) => double.tryParse(v?.toString() ?? '0') ?? 0.0;
    int toI(dynamic v) => int.tryParse(v?.toString() ?? '0') ?? 0;

    return OutsourceReceipt(
      id: toI(json['id']),
      receiptNumber: (json['receiptNumber'] ?? json['receipt_number'] ?? '').toString(),
      weredaName: (json['weredaName'] ?? json['wereda_name'] ?? '').toString(),
      companyName: (json['companyName'] ?? json['company_name'] ?? '').toString(),
      driverName: (json['driverName'] ?? json['driver_name'] ?? '').toString(),
      plateNumber: (json['plateNumber'] ?? json['plate_number'] ?? '').toString(),
      kilogram: toD(json['kilogram']),
      price: toD(json['price']),
      total: toD(json['total'] ?? json['total_amount']),
      date: (json['date'] ?? json['receipt_date'] ?? '').toString(),
      time: (json['time'] ?? json['receipt_time'] ?? '').toString(),
      status: (json['status'] ?? 'Pending').toString(),
      notes: (json['notes'] ?? '').toString(),
      imageUrl: (json['imageUrl'] ?? json['image_url'] ?? '').toString(),
      mahberatApproved: toI(json['mahberatApproved'] ?? json['mahberat_approved']),
      mahberatApprovedBy: (json['mahberatApprovedBy'] ?? json['mahberat_approved_by'] ?? '').toString(),
      mahberatApprovedAt: (json['mahberatApprovedAt'] ?? json['mahberat_approved_at'] ?? '').toString(),
      mahberatNotes: (json['mahberatNotes'] ?? json['mahberat_notes'] ?? '').toString(),
      approvedBy: (json['approvedBy'] ?? json['approved_by'] ?? '').toString(),
      approvedAt: (json['approvedAt'] ?? json['approved_at'] ?? '').toString(),
      rejectedBy: (json['rejectedBy'] ?? json['rejected_by'] ?? '').toString(),
      rejectNotes: (json['rejectNotes'] ?? json['reject_notes'] ?? '').toString(),
      registeredAt: (json['registeredAt'] ?? json['registered_at'] ?? '').toString(),
    );
  }

  double get landfillFee => double.parse((kilogram * 0.02).toStringAsFixed(2));
  double get netPayable => double.parse((total - landfillFee).toStringAsFixed(2));

  bool get isRejected =>
      status.toLowerCase().contains('reject');

  bool get isPaid =>
      status.equalsIgnoreCase('Paid') ||
      status.equalsIgnoreCase('SubCityFinancePaid');

  bool get isFinanceApproved =>
      status.equalsIgnoreCase('Approved') ||
      status.equalsIgnoreCase('Billed') ||
      status.equalsIgnoreCase('StaffApproved') ||
      isPaid;

  bool get isMahberatVerified => mahberatApproved == 1 || isFinanceApproved;

  /// Stage: 1 = Submitted by Driver, 2 = Wereda Mahberat Verified, 3 = Finance Approved, 4 = Paid
  int get verificationStage {
    if (isPaid) return 4;
    if (isFinanceApproved) return 3;
    if (isMahberatVerified) return 2;
    return 1;
  }

  List<String> get imageList => imageUrl
      .split(',')
      .map((s) => s.trim())
      .where((s) => s.isNotEmpty)
      .toList();
}

extension _StrEqExt on String {
  bool equalsIgnoreCase(String other) => toLowerCase() == other.toLowerCase();
}
