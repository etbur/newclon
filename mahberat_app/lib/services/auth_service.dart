import 'package:flutter/material.dart';

class UserModel {
  final int id;
  final String name, role, phone;
  UserModel({required this.id, required this.name, required this.role, required this.phone});
  factory UserModel.fromJson(Map<String,dynamic> j) => UserModel(id: j['id'], name: j['name']??'', role: j['role']??'', phone: j['phone']??'');
  bool get isWeredaMahberat => role.toLowerCase().contains('wereda') || role.toLowerCase().contains('mahberat');
}

class AuthService extends ChangeNotifier {
  UserModel? _user;
  UserModel? get currentUser => _user;
  bool get isAuthenticated => _user != null;

  Future<void> tryAutoLogin() async {
    // No persistent storage - user must login each time
    await Future.delayed(const Duration(milliseconds: 100));
  }

  Future<void> login(UserModel user) async {
    _user = user;
    notifyListeners();
  }

  Future<void> logout() async {
    _user = null;
    notifyListeners();
  }
}
