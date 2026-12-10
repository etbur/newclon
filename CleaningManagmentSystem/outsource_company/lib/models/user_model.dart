class OutsourceUser {
  final int id;
  final String name;
  final String role;
  final String phone;
  final int? companyId;
  final String? companyName;

  const OutsourceUser({
    required this.id,
    required this.name,
    required this.role,
    required this.phone,
    this.companyId,
    this.companyName,
  });

  factory OutsourceUser.fromJson(Map<String, dynamic> json) {
    return OutsourceUser(
      id: (json['id'] as num?)?.toInt() ?? 0,
      name: (json['name'] ?? '').toString(),
      role: (json['role'] ?? '').toString(),
      phone: (json['phone'] ?? '').toString(),
      companyId: (json['companyId'] as num?)?.toInt(),
      companyName: json['companyName']?.toString(),
    );
  }

  Map<String, dynamic> toJson() => {
        'id': id,
        'name': name,
        'role': role,
        'phone': phone,
        'companyId': companyId,
        'companyName': companyName,
      };
}
