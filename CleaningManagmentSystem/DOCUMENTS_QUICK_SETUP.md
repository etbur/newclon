# Quick Setup Guide - Employee Documents

## ⚡ 3-Step Setup

### Step 1: Run Database Migration
```bash
mysql -u root -p yeka_cleaning < Scripts/migration_employee_documents.sql
```

### Step 2: Verify Upload Folder
The folder will be auto-created, but ensure permissions:
```
wwwroot/uploads/employee_documents/ (needs write permission)
```

### Step 3: Restart Application
```bash
# Stop the running app (Ctrl+C)
dotnet run --project CleaningManagmentSystem
```

## 📋 What You Get

### New Menu Item
**HR Dashboard → Documents**
- Upload employee documents
- Filter by employee or document type
- Track expiry dates
- Download documents
- Delete documents

### Document Types Supported
✅ Contract
✅ ID Card
✅ Passport
✅ Education Certificate
✅ Medical Certificate
✅ Police Clearance
✅ Tax ID
✅ Bank Details
✅ Emergency Contact
✅ Training Certificate
✅ Performance Review
✅ Warning Letter
✅ Resignation Letter
✅ Other

### File Types Accepted
📄 PDF, DOC, DOCX
📷 JPG, JPEG, PNG
📊 XLS, XLSX

### Features
🔐 Role-based access control
📍 Sub-city scoped for regional HR
⏰ Expiry tracking with alerts
👤 Upload history tracking
🗑️ Secure delete (file + database)
📱 Mobile responsive

## 🎯 Quick Test

1. Login as HR user
2. Go to **Documents** menu
3. Select an employee
4. Choose "Contract" as document type
5. Upload a PDF file
6. View it in the documents list
7. Click download icon to verify

## ⚠️ Troubleshooting

**Problem:** Can't upload files
- Check folder permissions on `wwwroot/uploads/employee_documents/`
- Verify file size limit in IIS/server config

**Problem:** Documents menu not showing
- Clear browser cache
- Verify you're logged in as HR role
- Check `_Sidebar.cshtml` has the Documents link

**Problem:** Database error
- Ensure migration SQL ran successfully
- Check `employee_documents` table exists
- Verify foreign key to `employees` table

## 📞 Support
Check the full documentation in `DOCUMENTS_FEATURE_README.md`
