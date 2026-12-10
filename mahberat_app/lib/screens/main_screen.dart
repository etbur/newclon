import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import '../services/auth_service.dart';
import '../services/api_service.dart';
import 'login_screen.dart';
import 'home_tab.dart';
import 'approvals_tab.dart';
import 'transport_tab.dart';
import 'more_tab.dart';

class MainScreen extends StatefulWidget {
  const MainScreen({super.key});
  @override
  State<MainScreen> createState() => _MainScreenState();
}

class _MainScreenState extends State<MainScreen> {
  int _tab = 0;
  int _pendingCount = 0;

  @override
  void initState() {
    super.initState();
    _fetchBadge();
  }

  Future<void> _fetchBadge() async {
    final u = Provider.of<AuthService>(context, listen: false).currentUser;
    if (u == null) return;
    final s = await ApiService.getTransportStats(u.id);
    if (mounted)
      setState(
        () => _pendingCount = (s['receiptSubmitted'] as num?)?.toInt() ?? 0,
      );
  }

  void _logout() async {
    await Provider.of<AuthService>(context, listen: false).logout();
    if (!mounted) return;
    Navigator.pushReplacement(
      context,
      MaterialPageRoute(builder: (_) => const LoginScreen()),
    );
  }

  @override
  Widget build(BuildContext context) {
    final accent = const Color(0xFF4F46E5);
    final screens = [
      HomeTab(onRefreshBadge: _fetchBadge),
      ApprovalsTab(onRefreshBadge: _fetchBadge),
      TransportTab(onRefreshBadge: _fetchBadge),
      MoreTab(onLogout: _logout),
    ];

    return Scaffold(
      body: IndexedStack(index: _tab, children: screens),
      bottomNavigationBar: Container(
        decoration: BoxDecoration(
          color: Colors.white,
          boxShadow: [
            BoxShadow(
              color: Colors.black.withValues(alpha: 0.08),
              blurRadius: 12,
              offset: const Offset(0, -2),
            ),
          ],
        ),
        child: SafeArea(
          child: SizedBox(
            height: 62,
            child: Row(
              children: [
                _ni(
                  Icons.dashboard_outlined,
                  Icons.dashboard,
                  'Home',
                  0,
                  accent,
                ),
                _nib(
                  Icons.check_circle_outline,
                  Icons.check_circle,
                  'Approvals',
                  1,
                  accent,
                  _pendingCount,
                ),
                _ni(
                  Icons.local_shipping_outlined,
                  Icons.local_shipping,
                  'Transport',
                  2,
                  accent,
                ),
                _ni(
                  Icons.grid_view_outlined,
                  Icons.grid_view,
                  'More',
                  3,
                  accent,
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget _ni(IconData i, IconData si, String l, int idx, Color a) => Expanded(
    child: GestureDetector(
      onTap: () => setState(() => _tab = idx),
      behavior: HitTestBehavior.opaque,
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          Icon(
            _tab == idx ? si : i,
            color: _tab == idx ? a : Colors.grey,
            size: 22,
          ),
          const SizedBox(height: 2),
          Text(
            l,
            style: TextStyle(
              fontSize: 10,
              fontWeight: _tab == idx ? FontWeight.w700 : FontWeight.w500,
              color: _tab == idx ? a : Colors.grey,
            ),
          ),
        ],
      ),
    ),
  );

  Widget _nib(IconData i, IconData si, String l, int idx, Color a, int badge) =>
      Expanded(
        child: GestureDetector(
          onTap: () => setState(() => _tab = idx),
          behavior: HitTestBehavior.opaque,
          child: Column(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Stack(
                clipBehavior: Clip.none,
                children: [
                  Icon(
                    _tab == idx ? si : i,
                    color: _tab == idx ? a : Colors.grey,
                    size: 22,
                  ),
                  if (badge > 0)
                    Positioned(
                      top: -4,
                      right: -8,
                      child: Container(
                        padding: const EdgeInsets.symmetric(
                          horizontal: 4,
                          vertical: 1,
                        ),
                        decoration: BoxDecoration(
                          color: Colors.red,
                          borderRadius: BorderRadius.circular(10),
                        ),
                        child: Text(
                          '$badge',
                          style: const TextStyle(
                            color: Colors.white,
                            fontSize: 9,
                            fontWeight: FontWeight.w700,
                          ),
                        ),
                      ),
                    ),
                ],
              ),
              const SizedBox(height: 2),
              Text(
                l,
                style: TextStyle(
                  fontSize: 10,
                  fontWeight: _tab == idx ? FontWeight.w700 : FontWeight.w500,
                  color: _tab == idx ? a : Colors.grey,
                ),
              ),
            ],
          ),
        ),
      );
}
