# Employee Documents Management Feature

## Overview
A comprehensive document management system for employee records including contracts, certificates, ID cards, and other important documentation.

## Features Added

### 1. Documents Management Page (`/Dashboard/HR/Documents`)

#### Upload Functionality
- Upload various document types for employees
- Supported document types:
  - Contract
  - ID Card
  - Passport
  - Education Certificate
  - Medical Certificate
  - Police Clearance
  - Tax ID
  - Bank Details
  - Emergency Contact
  - Training Certificate
  - Performance Review
  - Warning Letter
  - Resignation Letter
  - Other

#### Document Properties
- **Employee Association**: Link documents to specific employees
- **Document Type**: Categorize documents by type
- **Document Name**: Custom naming or auto-fill from filename
- **File Upload**: Support for PDF, DOC, DOCX, JPG, JPEG, PNG, XLS, XLSX
- **Expiry Date**: Track document expiration (optional)
- **Notes**: Additional remarks or information
- **Upload Tracking**: Automatically tracks who uploaded and when

#### Filtering & Search
- Filter documents by employee
- Filter documents by document type
- Clear filters to view all documents

#### Document Status Indicators
- **Expired**: Documents past their expiry date (red badge)
- **Expires Soon**: Documents expiring within 30 days (yellow badge)
- **Active**: Documents with no expiry or valid expiry date

#### Security & Access Control
- Role-based access control integrated with existing HR roles
- Sub-city scoped access for regional HR managers
- City-wide access for City HR and Agency HR
- Verification of employee access before upload/delete

### 2. Files Structure

```
CleaningManagmentSystem/
├── Pages/
│   └── Dashboard/
│       └── HR/
│           ├── Documents.cshtml        (View)
│           ├── Documents.cshtml.cs     (Backend logic)
│           └── _Sidebar.cshtml         (Updated with Documents menu)
├── Scripts/
│   └── migration_employee_documents.sql (Database migration)
└── wwwroot/
    └── uploads/
        └── employee_documents/         (Upload directory - auto-created)
```

### 3. Database Schema

**Table: `employee_documents`**
```sql
- id (INT, PRIMARY KEY, AUTO_INCREMENT)
- employee_id (INT, FOREIGN KEY -> employees.id)
- document_type (VARCHAR(100))
- document_name (VARCHAR(255))
- file_path (VARCHAR(500))
- uploaded_by (VARCHAR(100))
- uploaded_at (TIMESTAMP)
- notes (TEXT, NULL)
- expiry_date (DATE, NULL)
- created_at (TIMESTAMP)
- updated_at (TIMESTAMP)
```

**Indexes:**
- idx_employee_id
- idx_document_type
- idx_expiry_date

### 4. Installation Steps

1. **Run Database Migration:**
   ```bash
   # Execute the SQL migration file in your MySQL database
   mysql -u [username] -p yeka_cleaning < Scripts/migration_employee_documents.sql
   ```

2. **Create Upload Directory:**
   The application will auto-create the directory, but you can manually create it:
   ```bash
   mkdir -p wwwroot/uploads/employee_documents
   ```

3. **Verify Permissions:**
   Ensure the web application has write permissions to `wwwroot/uploads/` directory

4. **Build and Run:**
   ```bash
   dotnet build
   dotnet run
   ```

### 5. Usage Guide

#### For HR Managers:
1. Navigate to **HR Dashboard** → **Documents**
2. Select an employee from the dropdown
3. Choose document type
4. Upload the file (max size based on server configuration)
5. Optionally add notes and expiry date
6. Click "Upload Document"

#### For Document Viewing:
- Click the download icon to view/download documents
- Documents open in a new tab
- All documents are stored securely with access control

#### For Document Deletion:
- Click the trash icon next to any document
- Confirm deletion
- File is removed from both database and file system

### 6. Security Features

- **File Storage**: Files stored with unique naming convention (employeeId_timestamp_filename)
- **Access Control**: Role-based verification before upload/view/delete
- **Scope Validation**: Sub-city HR can only manage their employees' documents
- **File Type Validation**: Client-side validation for allowed file types
- **Cascade Delete**: Documents automatically deleted when employee is removed

### 7. Benefits

✅ Centralized document storage
✅ Easy document retrieval
✅ Expiry tracking and alerts
✅ Audit trail (who uploaded, when)
✅ Organized by employee and type
✅ Secure file access
✅ Mobile-responsive interface

### 8. Future Enhancements (Optional)

- [ ] Bulk document upload
- [ ] Document versioning
- [ ] Email notifications for expiring documents
- [ ] Document approval workflow
- [ ] OCR/text extraction for searchability
- [ ] Document templates
- [ ] Download all documents as ZIP
- [ ] Document viewer integration (inline PDF viewing)

## Support

For issues or questions, check:
- Database connection string in `appsettings.json`
- Upload directory permissions
- File size limits in web server configuration
- Browser console for JavaScript errors

## Version
- Created: 2026-09-11
- Compatible with: .NET 10.0+
- Database: MySQL 5.7+
