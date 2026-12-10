import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:outsource_company/main.dart';
import 'package:outsource_company/models/outsource_receipt_model.dart';
import 'package:outsource_company/screens/receipts_tab.dart';

void main() {
  test('OutsourceCompanyApp type check', () {
    expect(const OutsourceCompanyApp(), isA<OutsourceCompanyApp>());
  });

  testWidgets('ReceiptsTab renders 8-column photo-format table and toggles view', (tester) async {
    const sample = OutsourceReceipt(
      id: 10,
      receiptNumber: '1137482',
      weredaName: '05',
      companyName: 'etbur',
      driverName: 'Sentayehu',
      plateNumber: '95605',
      kilogram: 14070,
      price: 2.018,
      total: 28393.26,
      date: '2026-12-01',
      time: '00:55:00',
      status: 'Pending',
      notes: '',
      imageUrl: '',
      mahberatApproved: 0,
      mahberatApprovedBy: '',
      mahberatApprovedAt: '',
      mahberatNotes: '',
      approvedBy: '',
      approvedAt: '',
      rejectedBy: '',
      rejectNotes: '',
      registeredAt: '',
    );

    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: ReceiptsTab(
            receipts: const [sample],
            onRefresh: () async {},
          ),
        ),
      ),
    );

    for (final col in ['Wereda', 'Mahabar Name', 'Plate No', 'Driver Name', 'Time', 'Date', 'Kilogram', 'Recipt No', 'Photo']) {
      expect(find.text(col), findsOneWidget);
    }
    expect(find.text('01/12/2026'), findsOneWidget);
    expect(find.text('00:55'), findsOneWidget);
    expect(find.text('14070'), findsNWidgets(2));
    expect(find.text('1137482'), findsOneWidget);

    await tester.tap(find.text('Cards'));
    await tester.pumpAndSettle();
    expect(find.text('#1137482'), findsOneWidget);
  });

  testWidgets('ReceiptsTab filters by date when Today quick chip is tapped', (tester) async {
    final now = DateTime.now();
    final todayStr =
        '${now.year}-${now.month.toString().padLeft(2, '0')}-${now.day.toString().padLeft(2, '0')}';

    final todayRec = OutsourceReceipt(
      id: 1,
      receiptNumber: 'RCP-TODAY',
      weredaName: '05',
      companyName: 'etbur',
      driverName: 'Driver One',
      plateNumber: 'AA-111',
      kilogram: 1000,
      price: 2.0,
      total: 2000,
      date: todayStr,
      time: '09:00',
      status: 'Pending',
      notes: '',
      imageUrl: '',
      mahberatApproved: 0,
      mahberatApprovedBy: '',
      mahberatApprovedAt: '',
      mahberatNotes: '',
      approvedBy: '',
      approvedAt: '',
      rejectedBy: '',
      rejectNotes: '',
      registeredAt: '',
    );

    const oldRec = OutsourceReceipt(
      id: 2,
      receiptNumber: 'RCP-OLD',
      weredaName: '08',
      companyName: 'etbur',
      driverName: 'Driver Two',
      plateNumber: 'AA-222',
      kilogram: 2000,
      price: 2.0,
      total: 4000,
      date: '2025-01-01',
      time: '10:00',
      status: 'Pending',
      notes: '',
      imageUrl: '',
      mahberatApproved: 0,
      mahberatApprovedBy: '',
      mahberatApprovedAt: '',
      mahberatNotes: '',
      approvedBy: '',
      approvedAt: '',
      rejectedBy: '',
      rejectNotes: '',
      registeredAt: '',
    );

    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: ReceiptsTab(
            receipts: [todayRec, oldRec],
            onRefresh: () async {},
          ),
        ),
      ),
    );

    expect(find.text('RCP-TODAY'), findsOneWidget);
    expect(find.text('RCP-OLD'), findsOneWidget);

    await tester.tap(find.text('Today'));
    await tester.pumpAndSettle();

    expect(find.text('RCP-TODAY'), findsOneWidget);
    expect(find.text('RCP-OLD'), findsNothing);
    expect(find.text('Clear Dates'), findsOneWidget);

    await tester.tap(find.text('Clear Dates'));
    await tester.pumpAndSettle();
    expect(find.text('RCP-OLD'), findsOneWidget);
  });
}
