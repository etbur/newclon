class UserModel {
  final int id;
  final String name;
  // Supported mobile roles across the hierarchy:
  // Sub-City: 'driver', 'manager', 'outsource', 'outsource_driver', 'PrivateCompanyRep', 'cleaner', 'staff'
  // Agency: 'agency_driver', 'agency_manager'
  final String role;
  final String phone;
  final int? vehicleId;
  final String? vehicleName;
  final int? companyId;
  final String? companyName;

  UserModel({
    required this.id,
    required this.name,
    required this.role,
    required this.phone,
    this.vehicleId,
    this.vehicleName,
    this.companyId,
    this.companyName,
  });

  factory UserModel.fromJson(Map<String, dynamic> json) {
    return UserModel(
      id: json['id'],
      name: json['name'] ?? '',
      role: json['role'] ?? '',
      phone: json['phone'] ?? '',
      vehicleId: json['vehicleId'],
      vehicleName: json['vehicleName'],
      companyId: json['companyId'],
      companyName: json['companyName'],
    );
  }

  Map<String, dynamic> toJson() => {
    'id': id,
    'name': name,
    'role': role,
    'phone': phone,
    'vehicleId': vehicleId,
    'vehicleName': vehicleName,
    'companyId': companyId,
    'companyName': companyName,
  };

  bool get isDriver =>
      role.toLowerCase() == 'driver' ||
      role.toLowerCase() == 'agency_driver' ||
      role.toLowerCase() == 'outsource_driver' ||
      role.toLowerCase().contains('driver');

  bool get isOutsource => role.toLowerCase() == 'outsource';
  bool get isPrivateCompanyRep => role.toLowerCase() == 'privatecompanyrep';
  bool get isWeredaMahberat =>
      role.toLowerCase() == 'weredamahberat' ||
      role.toLowerCase() == 'wereda_mahberat' ||
      role.toLowerCase() == 'wereda mahberat';
  bool get isManager =>
      role.toLowerCase() == 'manager' || role.toLowerCase() == 'agency_manager';
  bool get isStaff =>
      role.toLowerCase() == 'staff' ||
      role.toLowerCase() == 'cleaner' ||
      role.toLowerCase() == 'agency_staff';
}
