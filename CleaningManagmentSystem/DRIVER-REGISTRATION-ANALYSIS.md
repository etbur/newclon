# Driver Registration & Category Check Analysis

**Date:** 2026-09-14  
**Project:** Yeka Cleaning Management System

---

## 📋 Current Driver Registration System

### Access Control
**Who can register drivers:**
- ✅ **Manager** - Full access to add/edit/delete drivers
- ✅ **SuperAdmin** - Full access to add/edit/delete drivers  
- ✅ **HR** - Full access to add/edit/delete drivers

**Location:** `/Dashboard/Manager/Drivers`

---

## 🔍 Current Driver Fields

### Required Fields:
1. **Full Name** ⭐ (required)
2. **Phone** ⭐ (required)

### Optional Fields:
3. **Email**
4. **License Number**
5. **License Type** (free text - e.g., "Commercial")
6. **License Expiry** (date picker)
7. **Address** (textarea)
8. **Status** (Active/Inactive checkbox)

---

## ⚠️ ISSUES FOUND

### 1. ❌ NO CATEGORY VALIDATION
**Problem:** License Type is a free-text field with NO validation.

**Current State:**
```csharp
<input type="text" class="form-control" name="LicenseType" 
       placeholder="e.g. Commercial" />
```

**Risk:**
- Users can enter ANY text: "Commercial", "commerical", "COMMERCIAL", "Comm"
- No standardization
- No category enforcement
- Difficult to filter/report by license category

### 2. ❌ NO LICENSE EXPIRY VALIDATION
**Problem:** No check if license has expired

**Current State:**
- Expiry date is displayed with a warning badge if < 30 days
- But NO enforcement - expired drivers can still be active

### 3. ❌ NO PHONE FORMAT VALIDATION
**Problem:** Phone field accepts any text

### 4. ❌ NO DUPLICATE CHECK
**Problem:** System allows:
- Duplicate phone numbers
- Duplicate license numbers
- Duplicate emails

---

## ✅ RECOMMENDED FIXES

### Fix 1: Add License Category Dropdown (CRITICAL)

**Standard Ethiopian Driver License Categories:**
```
Category 1 - Motorcycles (up to 125cc)
Category 2 - Light Vehicles (cars, small trucks)
Category 3 - Medium Vehicles (trucks, buses)
Category 4 - Heavy Vehicles (articulated trucks, trailers)
Category 5 - Special Vehicles (construction equipment, etc.)
```

**For Cleaning/Waste Management:**
```
Commercial Light - Small waste collection vehicles
Commercial Heavy - Large waste trucks
Commercial Special - Compactor trucks, specialized equipment
```

### Fix 2: Add Expiry Date Validation

**Rules:**
1. License expiry date cannot be in the past for active drivers
2. Show warning if license expires within 30 days
3. Auto-deactivate drivers with expired licenses (optional)
4. Require license renewal before assigning to vehicles

### Fix 3: Add Phone Format Validation

**Ethiopian Phone Format:**
- Mobile: `09XX-XXX-XXX` or `+251-9XX-XXX-XXX`
- Landline: `011-XXX-XXXX` (Addis Ababa)

### Fix 4: Add Duplicate Prevention

**Before Insert/Update:**
1. Check if license number already exists (if provided)
2. Check if phone number already exists
3. Check if email already exists (if provided)

---

## 🛠️ IMPLEMENTATION PLAN

### Step 1: Create License Category Enum
**File:** `Models/LicenseCategory.cs`

```csharp
namespace CleaningManagmentSystem.Models
{
    public enum LicenseCategory
    {
        CommercialLight,      // Small vehicles
        CommercialMedium,     // Medium trucks
        CommercialHeavy,      // Large waste trucks
        CommercialSpecial,    // Specialized equipment
        PrivateLight,         // Cars
        Motorcycle,           // Motorcycles
        Other                 // Other types
    }
    
    public static class LicenseCategoryHelper
    {
        public static string GetDisplayName(this LicenseCategory category)
        {
            return category switch
            {
                LicenseCategory.CommercialLight => "Commercial Light Vehicle",
                LicenseCategory.CommercialMedium => "Commercial Medium Vehicle",
                LicenseCategory.CommercialHeavy => "Commercial Heavy Vehicle",
                LicenseCategory.CommercialSpecial => "Commercial Special Vehicle",
                LicenseCategory.PrivateLight => "Private Light Vehicle",
                LicenseCategory.Motorcycle => "Motorcycle",
                _ => "Other"
            };
        }
        
        public static List<(string Value, string Display)> GetAll()
        {
            return Enum.GetValues<LicenseCategory>()
                .Select(c => (c.ToString(), c.GetDisplayName()))
                .ToList();
        }
    }
}
```

### Step 2: Update Drivers.cshtml View

**Replace Free Text Input:**
```html
<!-- OLD -->
<input type="text" class="form-control rounded-3" 
       name="LicenseType" placeholder="e.g. Commercial" />

<!-- NEW -->
<select class="form-select rounded-3" name="LicenseType" required>
    <option value="">-- Select License Category --</option>
    <option value="CommercialLight">Commercial Light Vehicle</option>
    <option value="CommercialMedium">Commercial Medium Vehicle</option>
    <option value="CommercialHeavy">Commercial Heavy Vehicle</option>
    <option value="CommercialSpecial">Commercial Special Vehicle</option>
    <option value="PrivateLight">Private Light Vehicle</option>
    <option value="Motorcycle">Motorcycle</option>
    <option value="Other">Other</option>
</select>
```

### Step 3: Add Validation to Drivers.cshtml.cs

**Add to DriversModel class:**
```csharp
private bool ValidateDriver(out string errorMessage)
{
    errorMessage = "";
    
    // 1. Check phone format
    if (!string.IsNullOrEmpty(Phone))
    {
        var phoneClean = Phone.Replace("-", "").Replace(" ", "").Replace("+", "");
        if (phoneClean.Length < 9 || phoneClean.Length > 13)
        {
            errorMessage = "Invalid phone number format";
            return false;
        }
    }
    
    // 2. Check license expiry for active drivers
    if (IsActive && LicenseExpiry != DateTime.MinValue && LicenseExpiry < DateTime.Today)
    {
        errorMessage = "Cannot activate driver with expired license";
        return false;
    }
    
    // 3. Check duplicates
    using var connection = new MySqlConnection(_connectionString);
    
    // Check license number
    if (!string.IsNullOrEmpty(LicenseNumber))
    {
        var existingLicense = connection.QueryFirstOrDefault<int>(
            "SELECT COUNT(*) FROM drivers WHERE license_number = @LicenseNumber AND id != @Id",
            new { LicenseNumber, Id });
        
        if (existingLicense > 0)
        {
            errorMessage = "License number already exists";
            return false;
        }
    }
    
    // Check phone
    var existingPhone = connection.QueryFirstOrDefault<int>(
        "SELECT COUNT(*) FROM drivers WHERE phone = @Phone AND id != @Id",
        new { Phone, Id });
    
    if (existingPhone > 0)
    {
        errorMessage = "Phone number already registered";
        return false;
    }
    
    // Check email
    if (!string.IsNullOrEmpty(Email))
    {
        var existingEmail = connection.QueryFirstOrDefault<int>(
            "SELECT COUNT(*) FROM drivers WHERE email = @Email AND id != @Id",
            new { Email, Id });
        
        if (existingEmail > 0)
        {
            errorMessage = "Email already registered";
            return false;
        }
    }
    
    return true;
}
```

**Update OnPostAdd:**
```csharp
public IActionResult OnPostAdd()
{
    var userName = HttpContext.Session.GetString("UserName");
    if (string.IsNullOrEmpty(userName))
        return RedirectToPage("/Login");

    // Validate before insert
    if (!ValidateDriver(out string errorMsg))
    {
        ErrorMessage = errorMsg;
        LoadDrivers();
        return Page();
    }

    try
    {
        using var connection = new MySqlConnection(_connectionString);
        connection.Execute(
            "INSERT INTO drivers (full_name, phone, email, license_number, license_type, license_expiry, address, is_active, created_at) VALUES (@FullName, @Phone, @Email, @LicenseNumber, @LicenseType, @LicenseExpiry, @Address, @IsActive, NOW())",
            new { FullName, Phone, Email, LicenseNumber, LicenseType, LicenseExpiry, Address, IsActive });
        SuccessMessage = "Driver added successfully!";
    }
    catch (Exception ex)
    {
        ErrorMessage = "Error adding driver: " + ex.Message;
    }

    LoadDrivers();
    return RedirectToPage();
}
```

**Update OnPostUpdate:**
```csharp
public IActionResult OnPostUpdate()
{
    var userName = HttpContext.Session.GetString("UserName");
    if (string.IsNullOrEmpty(userName))
        return RedirectToPage("/Login");

    // Validate before update
    if (!ValidateDriver(out string errorMsg))
    {
        ErrorMessage = errorMsg;
        LoadDrivers();
        return Page();
    }

    try
    {
        using var connection = new MySqlConnection(_connectionString);
        connection.Execute(
            "UPDATE drivers SET full_name = @FullName, phone = @Phone, email = @Email, license_number = @LicenseNumber, license_type = @LicenseType, license_expiry = @LicenseExpiry, address = @Address, is_active = @IsActive, updated_at = NOW() WHERE id = @Id",
            new { Id, FullName, Phone, Email, LicenseNumber, LicenseType, LicenseExpiry, Address, IsActive });
        SuccessMessage = "Driver updated successfully!";
    }
    catch (Exception ex)
    {
        ErrorMessage = "Error updating driver: " + ex.Message;
    }

    LoadDrivers();
    return RedirectToPage();
}
```

---

## 📊 Database Schema

**Current `drivers` table:**
```sql
CREATE TABLE drivers (
    id INT PRIMARY KEY AUTO_INCREMENT,
    full_name VARCHAR(255) NOT NULL,
    phone VARCHAR(50),
    email VARCHAR(255),
    license_number VARCHAR(100),
    license_type VARCHAR(100),        -- Free text (ISSUE!)
    license_expiry DATE,
    address TEXT,
    is_active BOOLEAN DEFAULT 1,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
);
```

**Recommended indexes:**
```sql
CREATE UNIQUE INDEX idx_drivers_license ON drivers(license_number);
CREATE UNIQUE INDEX idx_drivers_phone ON drivers(phone);
CREATE UNIQUE INDEX idx_drivers_email ON drivers(email);
CREATE INDEX idx_drivers_active ON drivers(is_active);
CREATE INDEX idx_drivers_expiry ON drivers(license_expiry);
```

---

## 🎯 PRIORITY ACTIONS

### HIGH PRIORITY (Do Now)
1. ✅ Replace free-text License Type with dropdown
2. ✅ Add duplicate checking for license, phone, email
3. ✅ Add license expiry validation for active drivers

### MEDIUM PRIORITY (Do Soon)
4. ⏳ Add phone format validation
5. ⏳ Add email format validation
6. ⏳ Add unique database constraints

### LOW PRIORITY (Nice to Have)
7. ⏳ Auto-deactivate drivers when license expires
8. ⏳ Send email notifications 30 days before expiry
9. ⏳ Batch license renewal process

---

## 📝 TESTING CHECKLIST

After implementing fixes:

### Test 1: Category Validation
- [ ] Try adding driver with no license category (should fail)
- [ ] Try adding driver with each category option (should work)
- [ ] Verify category displays correctly in table

### Test 2: Duplicate Prevention
- [ ] Try adding driver with existing license number (should fail)
- [ ] Try adding driver with existing phone (should fail)
- [ ] Try adding driver with existing email (should fail)

### Test 3: License Expiry Validation
- [ ] Try activating driver with expired license (should fail)
- [ ] Try adding new driver with past expiry date (should warn)
- [ ] Verify expiring-soon badge shows correctly (<30 days)

### Test 4: Phone Validation
- [ ] Try adding driver with invalid phone format (should fail)
- [ ] Try adding driver with valid Ethiopian phone (should work)

---

## 🔗 Related Files

- `Pages/Dashboard/Manager/Drivers.cshtml` - Driver management UI
- `Pages/Dashboard/Manager/Drivers.cshtml.cs` - Driver CRUD logic
- `Models/Driver.cs` - Driver model
- `Models/RoleHelper.cs` - Role/category helpers

---

## 📌 Notes

1. **Database Migration:** If implementing enum, consider keeping DB as VARCHAR for flexibility
2. **Backward Compatibility:** Existing drivers with free-text license types will need migration
3. **User Training:** Staff will need training on new category system
4. **Integration:** Check if vehicles table references license categories for assignment restrictions

---

**Status:** ⚠️ Analysis Complete - Awaiting Implementation Approval

