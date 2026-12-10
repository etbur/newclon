# Sub-City Admin User Management Guide
**Yeka Cleaning Management System**

---

## Overview
As a **Sub-City Admin**, you have the authority to manage all user accounts within your designated sub-city. This guide explains your permissions, workflow, and best practices for user management.

---

## 🎯 Your Role & Scope

### What You Can Do
✅ **Create** new user accounts within your sub-city  
✅ **Edit** existing user details (name, phone, role, password)  
✅ **Assign** sub-city level roles to users  
✅ **Activate/Deactivate** user accounts  
✅ **Reset** user passwords  
✅ **Delete** user accounts (use with caution)  
✅ **View** all users within your sub-city  
✅ **Filter** and search through your users  

### What You Cannot Do
❌ View or manage users from other sub-cities  
❌ Assign city-wide roles (City Admin, City HR, City Manager, City Staff)  
❌ Assign agency roles (Agency Manager, Agency HR, Agency Staff, etc.)  
❌ Create or assign Developer Admin or City Admin roles  
❌ Manage outsource or private cleaning companies (city-wide resources)  
❌ Access other sub-cities' financial or operational data  

---

## 📋 User Management Workflow

### **Step 1: Add New User**

1. **Navigate** to `Dashboard > SuperAdmin > Users`
2. **Click** "Add User" button (or press `Ctrl+N`)
3. **Search** for an employee by name or phone number
   - The system auto-fills employee details
   - Shows if the employee already has an account
4. **Select a Role** from the allowed sub-city roles:
   - **Manager** → Sub-City Manager
   - **Staff** → Ordinary Staff
   - **Driver** → Driver (mobile app access)
   - **HR** → Sub-City HR
   - **Finance** → Sub-City Finance
   - **DispatchOfficer** → Dispatcher
   - **WeredaMahberat** → Wereda Mahberat
   - **Outsource** → Outsource Company
   - **OutsourceDriver** → Outsource Driver (mobile app)
   - **Cleaner** → Outsource Staff/Cleaner (mobile app)
   - **PrivateCompanyRep** → Private Company Rep (mobile app)
5. **Sub-City is Auto-Locked** → Your sub-city is automatically selected and locked
6. **Set Password** → Use default `Yeka@1234` or generate a secure password
7. **Activate Account** → Toggle the "Active Account" switch
8. **Submit** → Click "Create User"

### **Step 2: Edit Existing User**

1. **Find the user** in the users table
2. **Click** the yellow **Edit** button (pencil icon)
3. **Modify** any of the following:
   - Full Name
   - Username (login email)
   - Role (within allowed sub-city roles)
   - Phone number
   - Password (optional - leave blank to keep existing)
   - Active/Inactive status
4. **Submit** → Click "Update User"

> **Note:** You cannot change the user's sub-city - it remains locked to your sub-city.

### **Step 3: Manage User Status**

#### Quick Toggle Active/Inactive
- Click the **green "✓ Active"** or **red "✗ Inactive"** badge directly in the table
- Status changes immediately without opening a modal

#### Reset Password
1. Click the **key icon** button
2. Enter new password
3. Submit

#### Delete User
1. Click the **red trash icon** button
2. Confirm deletion
3. **Warning:** This permanently removes the user account

---

## 🔐 Role Definitions & Permissions

### Sub-City Level Roles (You Can Assign)

| Role | Badge | Mobile App | Dashboard Access | Primary Responsibilities |
|------|-------|------------|------------------|--------------------------|
| **Manager** 👔 | Primary | ❌ | Manager Dashboard | Sub-city operations management |
| **Staff** 🧹 | Secondary | ❌ | Staff Reports | Ordinary staff operations |
| **Driver** 🚗 | Success | ✅ | Driver Dashboard | Transport & trip management |
| **HR** 👥 | Info | ❌ | HR Dashboard | Employee & HR management |
| **Finance** 💰 | Success | ❌ | Finance Dashboard | Financial operations |
| **DispatchOfficer** 🚚 | Primary | ❌ | Dispatch Dashboard | Request dispatch & logistics |
| **WeredaMahberat** 🏘️ | Warning | ❌ | Mahberat Dashboard | Wereda-level management |
| **Outsource** 🏢 | Warning | ❌ | Outsource Dashboard | Outsource company management |
| **OutsourceDriver** 🚗 | Success | ✅ | Driver Dashboard | Outsource driver operations |
| **Cleaner** 🧹 | Secondary | ✅ | Cleaner Dashboard | Cleaning staff mobile app |
| **PrivateCompanyRep** 🏭 | Info | ✅ | Private Co Dashboard | Private company representative |

### Roles You CANNOT Assign

| Role | Why Blocked |
|------|-------------|
| **Developer Admin** ⚡ | System owner - only Developer can assign |
| **City Admin** 🏛️ | City-level authority - only Developer can assign |
| **Sub-City Admin** 🏢 | Same level as you - only City/Developer Admin can assign |
| **City HR** 👥 | City-wide scope - only City/Developer Admin can assign |
| **City Manager** 🏙️ | City-wide scope - only City/Developer Admin can assign |
| **City Staff** 📋 | City-wide scope - only City/Developer Admin can assign |
| **Agency*** 🏢 | Agency branch - only Developer Admin can assign |

---

## 🔍 Search & Filter Features

### Search Users
- **By Name:** Type employee's full name
- **By Email:** Search by username/login email
- **By Phone:** Enter phone number

### Filter by Role
- Use the **Role Filter** dropdown to see users with specific roles
- Shows only roles that exist in your sub-city

### Sub-City Filter
- **Locked to your sub-city** - you cannot view other sub-cities
- Badge displays your sub-city name with a lock icon

---

## 📱 Mobile App Users

Users with the following roles have mobile app access:
- **Driver** 🚗
- **OutsourceDriver** 🚗
- **Cleaner** 🧹
- **PrivateCompanyRep** 🏭
- **Manager** 👔

Look for the **📱 icon** in the "Mobile" column to identify mobile app users.

---

## 💡 Best Practices

### Security
1. **Change default passwords** → Don't leave users with `Yeka@1234`
2. **Deactivate instead of deleting** → Preserve data by deactivating unused accounts
3. **Use strong passwords** → Click the dice icon to generate secure passwords
4. **Regular audits** → Review active users monthly

### Organization
1. **Consistent naming** → Use full legal names for users
2. **Role accuracy** → Assign roles based on actual job functions
3. **Phone numbers** → Always include valid phone numbers for contact
4. **Link employees** → Search and link to employee records when creating users

### Workflow
1. **Batch creation** → Create multiple users at once during onboarding
2. **Test accounts** → Create test accounts as "Inactive" first, then activate after verification
3. **Documentation** → Keep a record of created accounts and their purposes
4. **Password distribution** → Securely share passwords with new users (never via email/SMS)

---

## 🎨 UI Features & Shortcuts

### Keyboard Shortcuts
- **Ctrl+N** → Open "Add User" modal

### Visual Indicators
- **Green Badge** → Active user
- **Red Badge** → Inactive user
- **📱 Icon** → Mobile app access
- **🔒 Lock Icon** → Protected account (cannot edit)
- **Role Badges** → Color-coded by role type

### Quick Actions
- **Hover** over action buttons to see tooltips
- **Click badge** in Status column to toggle active/inactive
- **Search results** show live employee lookup with account status

---

## 📊 Dashboard Statistics

Your dashboard shows:
- **Total Users** → All users in your sub-city
- **Active Users** → Currently active accounts
- **Inactive Users** → Deactivated accounts
- **Mobile App Users** → Users with mobile access
- **Active Roles** → Number of different roles in use

---

## ❓ Common Questions

### Q: Why can't I see users from other sub-cities?
**A:** Sub-City Admins are scoped to their own sub-city for security and data isolation. Only City Admins and Developer Admins have cross-sub-city access.

### Q: Why can't I assign the "Sub-City Admin" role?
**A:** Sub-City Admin is a privileged role that requires City Admin or Developer Admin approval to prevent unauthorized privilege escalation.

### Q: What if an employee already has an account?
**A:** The system prevents duplicate accounts. The employee search shows a red "Has Account" badge if the employee is already linked to a user account.

### Q: How do I link a Wereda Mahberat to their mahberat?
**A:** When assigning the "WeredaMahberat" role, a "Assign to Mahberat" dropdown appears. Select the appropriate mahberat from the list.

### Q: Can I create users without an employee record?
**A:** Yes, but it's not recommended. You can manually enter user details, but linking to an employee record ensures data consistency.

### Q: How do I generate a secure password?
**A:** Click the **dice icon** next to the password field in the Add User modal to generate a random secure password.

---

## 🆘 Troubleshooting

### Issue: "Cannot create user - email already exists"
**Solution:** The username/email is already in use. Try a different username or edit the existing user account.

### Issue: "You can only create users within your own sub-city"
**Solution:** You attempted to create a user in another sub-city. This is blocked for Sub-City Admins.

### Issue: "Employee already has an account"
**Solution:** The employee you selected is already linked to a user account. Edit the existing account instead of creating a new one.

### Issue: "Select a Sub-City for this scoped role"
**Solution:** The role you selected requires a sub-city assignment. This shouldn't happen for Sub-City Admins (auto-locked), but if it does, contact City Admin.

---

## 📞 Support

For technical issues or questions about user management:
- **Contact:** City Admin or Developer Admin
- **Documentation:** `/Dashboard/SuperAdmin/RoleUsage` for full role definitions
- **System Info:** `/Dashboard/SuperAdmin/Settings`

---

## 📝 Changelog

**Version 1.0** (Current)
- Initial user management system
- Sub-city scoped access control
- Role-based permissions
- Mobile app user support
- Employee lookup integration
- Username auto-generation
- Workflow guide in UI

---

*This guide is maintained by the Yeka Cleaning Development Team.*
