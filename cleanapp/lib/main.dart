import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'package:go_router/go_router.dart';
import 'theme/theme_provider.dart';
import 'services/api_service.dart';
import 'services/auth_service.dart';
import 'services/notification_service.dart';
import 'services/app_config_service.dart';
import 'providers/language_provider.dart';
import 'screens/splash_screen.dart';
import 'screens/login_screen.dart';
import 'screens/home_screen.dart';
import 'screens/notifications_screen.dart';
import 'screens/trip_details_screen.dart';
import 'screens/driver_trips_screen.dart';
import 'screens/private_company_screen.dart';
import 'screens/outsource_screen.dart';
import 'screens/wereda_mahberat_screen.dart';
import 'screens/settings_screen.dart';
import 'widgets/realtime_job_banner.dart';

Future<void> main() async {
  // Must be called before any Flutter APIs — prevents crash in release builds
  WidgetsFlutterBinding.ensureInitialized();

  // Catch any uncaught Flutter framework errors (prevents crash → shows red screen)
  FlutterError.onError = (FlutterErrorDetails details) {
    FlutterError.presentError(details);
  };

  await ApiService.checkLocalServer();

  runApp(
    MultiProvider(
      providers: [
        ChangeNotifierProvider(create: (_) => ThemeProvider()),
        ChangeNotifierProvider(create: (_) => AuthService()),
        ChangeNotifierProvider(create: (_) => NotificationService()),
        ChangeNotifierProvider(create: (_) => LanguageProvider()),
        ChangeNotifierProvider(create: (_) => AppConfigService()),
      ],
      child: const CleanApp(),
    ),
  );
}

class CleanApp extends StatefulWidget {
  const CleanApp({super.key});

  @override
  State<CleanApp> createState() => _CleanAppState();
}

class _CleanAppState extends State<CleanApp> {
  late final GoRouter _router;

  @override
  void initState() {
    super.initState();
    final authService = Provider.of<AuthService>(context, listen: false);
    _router = GoRouter(
      initialLocation: '/splash',
      refreshListenable: authService,
      redirect: (context, state) {
        // Don't redirect away from splash — let it handle navigation itself
        if (state.matchedLocation == '/splash') return null;

        final isAuthenticated = authService.isAuthenticated;
        final isLoggingIn = state.matchedLocation == '/login';

        if (!isAuthenticated && !isLoggingIn) return '/login';
        if (isAuthenticated && isLoggingIn) {
          final role = authService.currentUser?.role.toLowerCase() ?? '';
          if (role == 'privatecompanyrep') return '/private-company';
          if (role == 'outsource') return '/outsource';
          if (role == 'weredamahberat' ||
              role == 'wereda_mahberat' ||
              role == 'wereda mahberat') {
            return '/wereda-mahberat';
          }
          return '/home';
        }
        // Redirect authenticated WeredaMahberat away from /home if they land there
        if (isAuthenticated && state.matchedLocation == '/home') {
          final role = authService.currentUser?.role.toLowerCase() ?? '';
          if (role == 'weredamahberat' ||
              role == 'wereda_mahberat' ||
              role == 'wereda mahberat') {
            return '/wereda-mahberat';
          }
        }
        return null;
      },
      routes: [
        GoRoute(path: '/splash', builder: (_, _) => const SplashScreen()),
        GoRoute(path: '/login', builder: (_, _) => const LoginScreen()),
        GoRoute(path: '/home', builder: (_, _) => const HomeScreen()),
        GoRoute(
          path: '/private-company',
          builder: (_, _) => const PrivateCompanyScreen(),
        ),
        GoRoute(path: '/outsource', builder: (_, _) => const OutsourceScreen()),
        GoRoute(
          path: '/wereda-mahberat',
          builder: (_, _) => const WeredaMahberatScreen(),
        ),
        GoRoute(
          path: '/notifications',
          builder: (_, _) => const NotificationsScreen(),
        ),
        GoRoute(
          path: '/driver-trips',
          builder: (_, _) => const DriverTripsScreen(),
        ),
        GoRoute(
          path: '/trip-details/:requestId',
          builder: (context, state) {
            final requestId =
                int.tryParse(state.pathParameters['requestId'] ?? '0') ?? 0;
            final extra = state.extra as Map<String, dynamic>?;
            final requestNumber = extra?['requestNumber'] as String? ?? '';
            return TripDetailsScreen(
              requestId: requestId,
              requestNumber: requestNumber,
            );
          },
        ),
        GoRoute(path: '/settings', builder: (_, _) => const SettingsScreen()),
      ],
    );
  }

  @override
  void dispose() {
    _router.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Consumer<ThemeProvider>(
      builder: (context, themeProvider, child) {
        return MaterialApp.router(
          title: 'CleanApp',
          debugShowCheckedModeBanner: false,
          routerConfig: _router,
          themeMode: themeProvider.themeMode,
          theme: themeProvider.lightTheme(),
          darkTheme: themeProvider.darkTheme(),
          builder: (context, routerChild) {
            return RealtimeNotificationOverlay(
              child: routerChild ?? const SizedBox.shrink(),
            );
          },
        );
      },
    );
  }
}
