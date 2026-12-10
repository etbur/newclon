# 🚀 Run This To Fix Employee Search

## Quick Steps (Copy & Paste into MySQL)

### Step 1: Add sub_city_id Column
```sql
USE yeka_cleaning;

ALTER TABLE employees 
ADD COLUMN sub_city_id INT NULL;

ALTER TABLE employees 
ADD CONSTRAINT fk_employees_sub_city 
FOREIGN KEY (sub_city_id) REFERENCES sub_cities(id) ON DELETE SET NULL;

CREATE INDEX idx_employees_sub_city 
ON employees(sub_city_id, employment_status);
```

### Step 2: Seed 60 Employees (5 per sub-city + 5 agency + 5 city)
```sql
-- Run the seed script
source Migrations/Seed_Employees_All_SubCities.sql;
```

**OR manually in MySQL Workbench/phpMyAdmin:**
1. Open file: `Migrations/Seed_Employees_All_SubCities.sql`
2. Execute the entire script
3. Check the summary at the end

### Step 3: Verify
```sql
-- Should show ~60 employees distributed across sub-cities
SELECT 
    COALESCE(sc.name, 'City-Wide/Agency') AS location,
    COUNT(*) AS employees
FROM employees e
LEFT JOIN sub_cities sc ON sc.id = e.sub_city_id
WHERE e.employment_status = 'Active'
GROUP BY sc.name
ORDER BY employees DESC;
```

### Step 4: Restart Application
```powershell
cd CleaningManagmentSystem
dotnet run
```

### Step 5: Test
1. **Login as Yeka Sub-City Admin**
2. **Go to:** Users > Add User
3. **Search:** "Hiwot" or "Dawit"
4. **Expected:** 5 employees from Yeka appear with 🏙 Yeka badge

---

## What Gets Created

### Yeka Sub-City (5 employees):
- Hiwot Mekonnen - HR Manager
- Dawit Teklu - Senior Accountant  
- Selamawit Beyene - Operations Supervisor
- Yohannes Alemu - Maintenance Technician
- Tigist Haile - Service Coordinator

### Bole Sub-City (5 employees):
- Abebe Bekele - HR Officer
- Meron Tadesse - Finance Officer
- Getachew Fikadu - Field Supervisor
- Bethlehem Desta - Admin Assistant
- Elias Gebre - Logistics Coordinator

### Other Sub-Cities:
- Arada (5)
- Kirkos (5)
- Addis Ketema (5)
- Gulele (5)
- Lideta (5)
- Nifas Silk (5)
- Kolfe Keranio (5)
- Akaki Kaliti (5)
- Lemi Kura (5)

### City-Wide (5):
- Tadesse Woldemariam - City Operations Director
- Abebech Tefera - Chief Financial Officer
- Kebede Alem - HR Director
- Aster Mengesha - Strategic Planning Manager
- Getahun Bekele - City Facilities Manager

### Agency (5):
- Dereje Haile - Agency Director
- Genet Tesfaye - Operations Manager
- Alemayehu Demeke - Finance Manager
- Tigist Kebede - HR Manager
- Wondu Assefa - Logistics Coordinator

---

## Complete All-in-One Script

**Copy this entire block into MySQL:**

```sql
USE yeka_cleaning;

-- Add column
ALTER TABLE employees ADD COLUMN sub_city_id INT NULL;
ALTER TABLE employees ADD CONSTRAINT fk_employees_sub_city FOREIGN KEY (sub_city_id) REFERENCES sub_cities(id) ON DELETE SET NULL;
CREATE INDEX idx_employees_sub_city ON employees(sub_city_id, employment_status);

-- Then run: source Migrations/Seed_Employees_All_SubCities.sql;
```

---

## ✅ Success Checklist

- [ ] `sub_city_id` column added to `employees` table
- [ ] 60 employees seeded (5 per location)
- [ ] Application restarted
- [ ] Can search "Hiwot" and see Yeka employee
- [ ] Sub-city badge shows "🏙 Yeka"
- [ ] Employee auto-fills name and phone

---

## Need Help?

Run diagnostic:
```sql
source CleaningManagmentSystem/test_employee_search.sql;
```

Check detailed guide:
- `QUICK_FIX_STEPS.md` - Step-by-step
- `Fix_Employee_Search_Issue.md` - Complete troubleshooting

---

**Estimated Time:** 5 minutes  
**Status:** Ready to run
