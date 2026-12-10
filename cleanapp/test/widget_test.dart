import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:cleanapp/models/user_model.dart';
import 'package:cleanapp/models/notification_model.dart';
import 'package:cleanapp/models/submission_model.dart';
import 'package:cleanapp/models/transport_request_model.dart';
import 'package:cleanapp/theme/theme_provider.dart';
import 'package:cleanapp/services/notification_service.dart';
import 'package:cleanapp/widgets/realtime_job_banner.dart';

void main() {
  group('CleanApp User Role Tests: Driver, Outsource, Private Company', () {
    test('Driver user model and role permissions', () {
      final driverJson = {
        'id': 9,
        'name': 'Driver - Vehicle 01',
        'role': 'driver',
        'phone': '0911000015',
        'vehicleId': 1,
        'vehicleName': 'ISUZU-01',
      };

      final driver = UserModel.fromJson(driverJson);
      expect(driver.id, 9);
      expect(driver.name, 'Driver - Vehicle 01');
      expect(driver.role, 'driver');
      expect(driver.isDriver, isTrue);
      expect(driver.isOutsource, isFalse);
      expect(driver.isPrivateCompanyRep, isFalse);
      expect(driver.isManager, isFalse);
    });

    test('Outsource company rep user model and role permissions', () {
      final outsourceJson = {
        'id': 17,
        'name': 'Outsource Rep',
        'role': 'outsource',
        'phone': '0911000019',
        'companyName': 'Clean City PLC',
      };

      final outsource = UserModel.fromJson(outsourceJson);
      expect(outsource.id, 17);
      expect(outsource.name, 'Outsource Rep');
      expect(outsource.role, 'outsource');
      expect(outsource.isOutsource, isTrue);
      expect(outsource.isDriver, isFalse);
      expect(outsource.isPrivateCompanyRep, isFalse);
    });

    test('Private company rep user model and role permissions', () {
      final privateJson = {
        'id': 18,
        'name': 'Private Company Rep',
        'role': 'PrivateCompanyRep',
        'phone': '0911000018',
        'companyName': 'Sample Private Cleaners',
      };

      final privateRep = UserModel.fromJson(privateJson);
      expect(privateRep.id, 18);
      expect(privateRep.name, 'Private Company Rep');
      expect(privateRep.role, 'PrivateCompanyRep');
      expect(privateRep.isPrivateCompanyRep, isTrue);
      expect(driverOrOutsource(privateRep), isFalse);
    });

    test('SubmissionModel serialization for Driver and Outsource receipts', () {
      final driverSubmission = SubmissionModel(
        userId: 9,
        role: 'driver',
        weredaId: 1,
        weredaName: 'Wereda 01',
        mahberatId: 3,
        mahberatName: 'Tebaber Mahberat',
        vehicleId: 1,
        vehicleName: 'ISUZU-01',
        driverName: 'Driver 01',
        kilogram: 2450.5,
        rate: 1.4,
        total: 3430.7,
        date: '2026-09-07',
        time: '10:30',
        notes: 'Morning shift collection complete',
        status: 'Pending',
        receiptType: 'Mahberat',
      );

      final json = driverSubmission.toJson();
      expect(json['userId'], 9);
      expect(json['kilogram'], 2450.5);
      expect(json['total'], 3430.7);
      expect(json['receiptType'], 'Mahberat');

      final parsed = SubmissionModel.fromJson(json);
      expect(parsed.userId, 9);
      expect(parsed.kilogram, 2450.5);
      expect(parsed.total, 3430.7);
    });

    test('TransportRequestModel serialization for driver assigned trips', () {
      final tripJson = {
        'id': 101,
        'request_number': 'TR-2026-0088',
        'driver_id': 9,
        'driver_name': 'Driver - Vehicle 01',
        'vehicle_id': 1,
        'vehicle_plate': '3-AA-12345',
        'pickup_location': 'Yeka Wereda 01 Depot',
        'destination': 'Sendafa Landfill',
        'status': 'Assigned',
        'created_at': '2026-09-07T08:00:00Z',
      };

      final req = TransportRequestModel.fromJson(tripJson);
      expect(req.id, 101);
      expect(req.requestNumber, 'TR-2026-0088');
      expect(req.driverName, 'Driver - Vehicle 01');
      expect(req.vehiclePlate, '3-AA-12345');
      expect(req.pickupLocation, 'Yeka Wereda 01 Depot');
      expect(req.status, 'Assigned');
    });

    test('NotificationModel serialization, real-time job detection, and copyWith', () {
      final notifJson = {
        'id': 10,
        'transport_request_id': 101,
        'request_number': 'REQ-2026-001',
        'title': '🚨 New Trip Assigned',
        'body': 'You have been assigned to Yeka Wereda 05 trip.',
        'notification_type': 'Action',
        'is_read': 0,
        'created_at': '2026-09-07T08:00:00Z',
        'event_type': 'job_assigned',
        'extra': {
          'pickupLocation': 'Yeka Depot 01',
          'destination': 'Landfill',
        }
      };

      final notif = NotificationModel.fromJson(notifJson);
      expect(notif.id, 10);
      expect(notif.requestNumber, 'REQ-2026-001');
      expect(notif.isRead, isFalse);
      expect(notif.notificationType, 'Action');
      expect(notif.isJobAssignment, isTrue);
      expect(notif.extra?['pickupLocation'], 'Yeka Depot 01');

      final updated = notif.copyWith(isRead: true);
      expect(updated.isRead, isTrue);
      expect(updated.id, 10);
    });

    test('NotificationService unread count and stream emission', () async {
      final ns = NotificationService();
      expect(ns.unreadCount, 0);

      final notif = NotificationModel(
        id: 99,
        transportRequestId: 200,
        requestNumber: 'TR-20260907-99',
        title: '🚨 New Job Assigned',
        body: 'Assigned trip #TR-20260907-99',
        notificationType: 'Action',
        isRead: false,
        createdAt: DateTime.now(),
        eventType: 'job_assigned',
      );

      bool receivedJobEvent = false;
      final sub = ns.jobAssignmentStream.listen((event) {
        if (event.id == 99) receivedJobEvent = true;
      });

      // Dispatch notification
      ns.notifications.insert(0, notif);
      expect(ns.unreadCount, 1);

      await sub.cancel();
      ns.dispose();
    });
  });

  group('CleanApp UI Realtime Notification Overlay Tests', () {
    testWidgets('RealtimeNotificationOverlay renders properly and displays child', (WidgetTester tester) async {
      final notifService = NotificationService();
      addTearDown(() => notifService.dispose());

      await tester.pumpWidget(
        MultiProvider(
          providers: [
            ChangeNotifierProvider(create: (_) => ThemeProvider()),
            ChangeNotifierProvider<NotificationService>.value(value: notifService),
          ],
          child: const MaterialApp(
            home: RealtimeNotificationOverlay(
              child: Scaffold(
                body: Center(
                  child: Text('Driver Dashboard'),
                ),
              ),
            ),
          ),
        ),
      );

      await tester.pump();
      expect(find.text('Driver Dashboard'), findsOneWidget);
    });
  });
}

bool driverOrOutsource(UserModel user) => user.isDriver || user.isOutsource;
