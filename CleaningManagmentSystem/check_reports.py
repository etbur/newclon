import mysql.connector

conn = mysql.connector.connect(host="localhost", user="root", password="", database="yeka_cleaning")
cur = conn.cursor(dictionary=True)

cur.execute("SELECT COUNT(*) as c FROM staff_receipts")
print("staff_receipts count:", cur.fetchone()["c"])

cur.execute("SELECT id, receipt_date, mahberat_user_id, mahberat_name, wereda_name, kilogram, price, status FROM staff_receipts LIMIT 5")
print("staff_receipts sample:", cur.fetchall())

cur.execute("SELECT COUNT(*) as c FROM transport_requests")
print("transport_requests count:", cur.fetchone()["c"])

cur.execute("SELECT id, mahberat_user_id, mahberat_name, status, transport_cost, created_at FROM transport_requests LIMIT 5")
print("transport_requests sample:", cur.fetchall())

cur.execute("SELECT COUNT(*) as c FROM monthly_receipts")
print("monthly_receipts count:", cur.fetchone()["c"])

cur.execute("SELECT * FROM monthly_receipts LIMIT 5")
print("monthly_receipts sample:", cur.fetchall())

cur.execute("SELECT id, name, wereda, user_id FROM mahberats")
print("mahberats:", cur.fetchall())

cur.execute("SELECT id, username, full_name, role, mahberat_id FROM users WHERE role LIKE '%mahberat%' OR role LIKE '%wereda%'")
print("mahberat users:", cur.fetchall())
