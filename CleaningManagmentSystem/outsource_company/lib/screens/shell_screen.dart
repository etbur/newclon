import 'dart:async';
import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../models/notification_model.dart';
import '../models/outsource_receipt_model.dart';
import '../services/api_service.dart';
import '../services/auth_service.dart';
import '../services/notification_service.dart';
import '../theme/app_theme.dart';
import 'dashboard_tab.dart';
import 'drivers_tab.dart';
import 'notifications_tab.dart';
import 'profile_tab.dart';
import 'receipts_tab.dart';

class ShellScreen extends StatefulWidget {
  const ShellScreen({super.key});

  @override
  State<ShellScreen> createState() => _ShellScreenState();
}

class _ShellScreenState extends State<ShellScreen> {
  final _api = ApiService();
  int _tabIndex = 0;
  bool _loading = true;
  Map<String, dynamic> _company = {};
  Map<String, dynamic> _stats = {};
  List<OutsourceReceipt> _receipts = [];
  List<Map<String, dynamic>> _drivers = [];
  List<Map<String, dynamic>> _trips = [];
  double _ratePerKg = 2.018;
  StreamSubscription<AppNotification>? _notifSub;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      final user = context.read<AuthService>().currentUser;
      if (user != null) {
        final ns = context.read<NotificationService>();
        ns.start(user.id);
        _notifSub = ns.liveStream.listen((notif) {
          if (!mounted) return;
          _loadData();
          ScaffoldMessenger.of(context).showSnackBar(
            SnackBar(
              content: Text('${notif.title}\n${notif.body}'),
              backgroundColor: AppTheme.primary,
              behavior: SnackBarBehavior.floating,
              duration: const Duration(seconds: 5),
            ),
          );
        });
        _loadData();
      }
    });
  }

  @override
  void dispose() {
    _notifSub?.cancel();
    super.dispose();
  }

  Future<void> _loadData() async {
    final user = context.read<AuthService>().currentUser;
    if (user == null) return;
    if (mounted) setState(() => _loading = true);
    try {
      final results = await Future.wait([
        _api.getOutsourceDashboard(user.id),
        _api.getOutsourceDriversRoster(user.id),
      ]);
      final dash = results[0] as Map<String, dynamic>?;
      final drv = results[1] as List<Map<String, dynamic>>;

      if (!mounted) return;
      setState(() {
        if (dash != null) {
          _company = Map<String, dynamic>.from(dash['company'] ?? {});
          _stats = Map<String, dynamic>.from(dash['stats'] ?? {});
          _ratePerKg = double.tryParse((dash['ratePerKg'] ?? '2.018').toString()) ?? 2.018;
          final rawReceipts = dash['receipts'];
          if (rawReceipts is List) {
            _receipts = rawReceipts
                .map((e) => OutsourceReceipt.fromJson(Map<String, dynamic>.from(e)))
                .toList();
          }
          final rawTrips = dash['trips'];
          if (rawTrips is List) {
            _trips = rawTrips
                .map((e) => Map<String, dynamic>.from(e))
                .toList();
          } else {
            _trips = [];
          }
        }
        _drivers = drv;
        _loading = false;
      });
    } catch (_) {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final ns = context.watch<NotificationService>();
    final companyTitle = (_company['company_name'] ?? 'Outsource Company').toString();

    final titles = [
      companyTitle,
      'Digital Receipt Copies',
      'Company Drivers & Fleet',
      'Notifications',
      'Company Profile',
    ];

    final pages = [
      DashboardTab(
        company: _company,
        stats: _stats,
        receipts: _receipts,
        trips: _trips,
        ratePerKg: _ratePerKg,
        loading: _loading,
        onRefresh: _loadData,
        onOpenAllReceipts: () => setState(() => _tabIndex = 1),
        onOpenDrivers: () => setState(() => _tabIndex = 2),
        onOpenNotifications: () => setState(() => _tabIndex = 3),
      ),
      ReceiptsTab(receipts: _receipts, onRefresh: _loadData),
      DriversTab(drivers: _drivers, trips: _trips, onRefresh: _loadData),
      const NotificationsTab(),
      ProfileTab(company: _company),
    ];

    final themeNotifier = context.watch<ThemeNotifier>();

    return Scaffold(
      appBar: AppBar(
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              titles[_tabIndex],
              style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16),
            ),
            if ((_company['company_name'] ?? '').toString().isNotEmpty)
              Text(
                _company['company_name'].toString(),
                style: const TextStyle(fontSize: 11, color: Colors.white70, fontWeight: FontWeight.w500),
              ),
          ],
        ),
        actions: [
          IconButton(
            icon: Icon(themeNotifier.isDark ? Icons.light_mode_rounded : Icons.dark_mode_rounded),
            tooltip: themeNotifier.isDark ? 'Light Mode' : 'Dark Mode',
            onPressed: themeNotifier.toggle,
          ),
          IconButton(
            icon: const Icon(Icons.refresh_rounded),
            tooltip: 'Refresh',
            onPressed: () {
              _loadData();
              ns.loadAll();
            },
          ),
        ],
      ),
      body: pages[_tabIndex],
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tabIndex,
        onDestinationSelected: (i) => setState(() => _tabIndex = i),
        destinations: [
          const NavigationDestination(
            icon: Icon(Icons.dashboard_outlined),
            selectedIcon: Icon(Icons.dashboard_rounded),
            label: 'Overview',
          ),
          const NavigationDestination(
            icon: Icon(Icons.receipt_long_outlined),
            selectedIcon: Icon(Icons.receipt_long_rounded),
            label: 'Receipts',
          ),
          const NavigationDestination(
            icon: Icon(Icons.local_shipping_outlined),
            selectedIcon: Icon(Icons.local_shipping_rounded),
            label: 'Drivers',
          ),
          NavigationDestination(
            icon: Badge(
              isLabelVisible: ns.unreadCount > 0,
              label: Text('${ns.unreadCount}'),
              child: const Icon(Icons.notifications_outlined),
            ),
            selectedIcon: Badge(
              isLabelVisible: ns.unreadCount > 0,
              label: Text('${ns.unreadCount}'),
              child: const Icon(Icons.notifications_rounded),
            ),
            label: 'Alerts',
          ),
          const NavigationDestination(
            icon: Icon(Icons.person_outline_rounded),
            selectedIcon: Icon(Icons.person_rounded),
            label: 'Profile',
          ),
        ],
      ),
    );
  }
}
