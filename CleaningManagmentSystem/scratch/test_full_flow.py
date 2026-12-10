import urllib.request
import urllib.parse
import http.cookiejar
import re
import pymysql

cookie_jar = http.cookiejar.CookieJar()
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cookie_jar))

# 1. Login
login_data = urllib.parse.urlencode({
    'Email': 'hr@yeka.et',
    'Password': '123456'
}).encode('utf-8')

req = urllib.request.Request("http://localhost:5000/Login", data=login_data, method='POST')
with opener.open(req) as resp:
    print("1. Login response:", resp.status)

# 2. Test ViewFile?id=5
req_view = urllib.request.Request("http://localhost:5000/Dashboard/HR/Documents/ViewFile?id=5")
with opener.open(req_view) as resp:
    print("2. ViewFile?id=5 response:", resp.status, "Content-Type:", resp.headers.get("Content-Type"), "Length:", len(resp.read()))

# 3. Test Edit Employee GET
req_edit = urllib.request.Request("http://localhost:5000/Dashboard/HR/AddEmployee?id=139")
with opener.open(req_edit) as resp:
    html = resp.read().decode('utf-8')
    print("3. AddEmployee?id=139 GET response:", resp.status)
    print("   Contains Bimrew:", "Bimrew" in html)
    print("   Contains Existing Documents:", "Existing Documents" in html)
    print("   Contains Multi-file Dropzone:", "doc-dropzone" in html)

    # Extract anti-forgery token
    m = re.search(r'name="__RequestVerificationToken" type="hidden" value="([^"]+)"', html)
    token = m.group(1) if m else ""

# 4. Test Edit Employee POST (Update existing employee 139)
conn = pymysql.connect(host='127.0.0.1', port=3306, user='root', password='', database='yeka_cleaning')
with conn.cursor() as cur:
    cur.execute("SELECT COUNT(*) FROM employees")
    count_before = cur.fetchone()[0]

post_fields = {
    '__RequestVerificationToken': token,
    'IsEditMode': 'true',
    'Employee.Id': '139',
    'Employee.EmployeeCode': 'EMP-0003',
    'Employee.FirstName': 'Bimrew',
    'Employee.LastName': 'Wedaje',
    'Employee.MiddleName': 'ht',
    'Employee.Gender': 'Male',
    'Employee.Department': 'Operations',
    'Employee.Position': 'Supervisor',
    'Employee.EmploymentType': 'Full-Time',
    'Employee.EmploymentStatus': 'Active',
    'Employee.HireDate': '2026-09-26',
    'Employee.Subcity': 'Yeka',
    'Employee.PhoneNumber': '0931503513',
    'Employee.EmailAddress': 'wedajebimrew@gmail.com',
    'Employee.Salary': '15000',
    'Employee.Notes': 'Updated via test flow verification'
}

# Boundary multipart encoder
boundary = '----WebKitFormBoundaryTest123'
lines = []
for k, v in post_fields.items():
    lines.append(f'--{boundary}')
    lines.append(f'Content-Disposition: form-data; name="{k}"')
    lines.append('')
    lines.append(str(v))
lines.append(f'--{boundary}--')
lines.append('')
body = '\r\n'.join(lines).encode('utf-8')

req_post = urllib.request.Request(
    "http://localhost:5000/Dashboard/HR/AddEmployee?id=139",
    data=body,
    headers={'Content-Type': f'multipart/form-data; boundary={boundary}'},
    method='POST'
)

with opener.open(req_post) as resp:
    print("4. AddEmployee?id=139 POST response:", resp.status, "URL:", resp.url)

with conn.cursor() as cur:
    cur.execute("SELECT COUNT(*) FROM employees")
    count_after = cur.fetchone()[0]
    cur.execute("SELECT id, employee_code, first_name, last_name, notes FROM employees WHERE id = 139")
    emp_139 = cur.fetchone()
    cur.execute("SELECT id, employee_code, first_name, last_name FROM employees WHERE first_name = 'Bimrew'")
    all_bimrew = cur.fetchall()

print(f"   Employee count before: {count_before}, after: {count_after} (Should be equal!)")
print(f"   Employee 139 updated notes: {emp_139[4]}")
print(f"   All Bimrew records in DB: {all_bimrew} (Should only be 1 record!)")
conn.close()
