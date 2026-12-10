import mysql.connector
import re

conn = mysql.connector.connect(host="localhost", user="root", password="", database="yeka_cleaning")
cur = conn.cursor(dictionary=True)

cur.execute("""
    SELECT m.receipt_number, m.total_amount, m.month, m.year, m.status, m.source, m.created_at, m.mahberat_user_id
    FROM monthly_receipts m
    LEFT JOIN transport_requests t ON t.request_number = m.receipt_number
    WHERE t.id IS NULL
""")
missing = cur.fetchall()

print(f"Found {len(missing)} missing transport requests to sync from monthly_receipts")

for r in missing:
    rn = r["receipt_number"]
    src = r["source"] or ""
    cost = r["total_amount"] or 0
    created = r["created_at"] or "2026-09-01 10:00:00"
    
    # Parse source string: "Transport | pickup → destination | Mahberat: name | Driver: driver_name | kg KG | ..."
    pickup = "Woreda Collection Point"
    dest = "Landfill / Disposal Site"
    mahberat = "Wereda Mahberat"
    driver = "Driver Vehicle 01"
    kg = 0.0

    parts = [p.strip() for p in src.split("|")]
    for p in parts:
        if "→" in p:
            rt = p.split("→")
            pickup = rt[0].strip() or pickup
            dest = rt[1].strip() or dest
        elif "Mahberat:" in p:
            mahberat = p.replace("Mahberat:", "").strip() or mahberat
        elif "Driver:" in p:
            driver = p.replace("Driver:", "").strip() or driver
        elif "KG" in p:
            m_kg = re.search(r"([\d\.]+)\s*KG", p)
            if m_kg:
                try:
                    kg = float(m_kg.group(1))
                except:
                    pass

    uid = r["mahberat_user_id"] or 788

    insert_sql = """
        INSERT INTO transport_requests
        (request_number, mahberat_user_id, mahberat_user_name, mahberat_name,
         pickup_location, destination, driver_name, vehicle_plate,
         requested_date, actual_kilogram, transport_cost, status,
         mahberat_verified_at, staff_action_at, paid_at, created_at, sub_city_id)
        VALUES
        (%s, %s, %s, %s,
         %s, %s, %s, %s,
         DATE(%s), %s, %s, %s,
         %s, %s, %s, %s, %s)
    """
    st = "Paid" if r["status"] in ("Paid", "Billed") else "StaffApproved"
    plate = "23456" if "Driver Vehicle 01" in driver else "AA-12305"
    
    cur.execute(insert_sql, (
        rn, uid, mahberat, mahberat,
        pickup, dest, driver, plate,
        created, kg, cost, st,
        created, created, created if st == "Paid" else None, created, 10
    ))

conn.commit()
print("All missing transport requests synced successfully.")
