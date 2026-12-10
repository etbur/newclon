import urllib.request
import urllib.parse
import http.cookiejar
import re
import pymysql

cookie_jar = http.cookiejar.CookieJar()
opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(cookie_jar))

# Login
login_data = urllib.parse.urlencode({'Email': 'hr@yeka.et', 'Password': '123456'}).encode('utf-8')
opener.open(urllib.request.Request("http://localhost:5000/Login", data=login_data, method='POST'))

# Get token from AddEmployee page
with opener.open(urllib.request.Request("http://localhost:5000/Dashboard/HR/AddEmployee?id=139")) as resp:
    html = resp.read().decode('utf-8')
    m = re.search(r'name="__RequestVerificationToken" type="hidden" value="([^"]+)"', html)
    token = m.group(1)

# Upload 2 test documents to employee 139
boundary = '----WebKitFormBoundaryMultiUploadTest'
body_bytes = bytearray()

def add_field(name, value):
    body_bytes.extend(f'--{boundary}\r\nContent-Disposition: form-data; name="{name}"\r\n\r\n{value}\r\n'.encode('utf-8'))

def add_file(field_name, filename, content_type, content):
    body_bytes.extend(f'--{boundary}\r\nContent-Disposition: form-data; name="{field_name}"; filename="{filename}"\r\nContent-Type: {content_type}\r\n\r\n'.encode('utf-8'))
    body_bytes.extend(content)
    body_bytes.extend(b'\r\n')

add_field('__RequestVerificationToken', token)
add_field('IsEditMode', 'true')
add_field('Employee.Id', '139')
add_field('Employee.EmployeeCode', 'EMP-0003')
add_field('Employee.FirstName', 'Bimrew')
add_field('Employee.LastName', 'Wedaje')
add_field('Employee.Department', 'Operations')
add_field('Employee.Position', 'Supervisor')
add_field('Employee.HireDate', '2026-09-26')
add_field('Employee.Subcity', 'Yeka')

# First document: PDF
add_field('DocumentTypes', 'Contract')
add_field('DocumentLabels', 'Employment Contract 2026')
add_file('DocumentFiles', 'contract.pdf', 'application/pdf', b'%PDF-1.4 test contract pdf content')

# Second document: Image
add_field('DocumentTypes', 'Certificate')
add_field('DocumentLabels', 'Safety Certificate')
add_file('DocumentFiles', 'safety_cert.png', 'image/png', b'\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDRtest')

body_bytes.extend(f'--{boundary}--\r\n'.encode('utf-8'))

req = urllib.request.Request(
    "http://localhost:5000/Dashboard/HR/AddEmployee?id=139",
    data=bytes(body_bytes),
    headers={'Content-Type': f'multipart/form-data; boundary={boundary}'},
    method='POST'
)

with opener.open(req) as resp:
    print("Multi-upload POST response:", resp.status, "URL:", resp.url)

conn = pymysql.connect(host='127.0.0.1', port=3306, user='root', password='', database='yeka_cleaning')
with conn.cursor() as cur:
    cur.execute("SELECT id, employee_id, document_type, document_name, file_path, uploaded_by FROM employee_documents WHERE employee_id = 139 ORDER BY id DESC LIMIT 5")
    print("Documents attached to employee 139:")
    for row in cur.fetchall():
        print("  ", row)
conn.close()
