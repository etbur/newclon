import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'services/auth_service.dart';
import 'services/api_service.dart';
import 'theme/app_theme.dart';
import 'screens/splash_screen.dart';

void main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await ApiService.checkLocalServer();
  runApp(
    ChangeNotifierProvider(
      create: (_) => AuthService(),
      child: const MahberatApp(),
    ),
  );
}

class MahberatApp extends StatelessWidget {
  const MahberatApp({super.key});
  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'Mahberat App',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.light(),
      home: const SplashScreen(),
    );
  }
}
