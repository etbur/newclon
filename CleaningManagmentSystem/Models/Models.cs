#nullable disable

namespace CleaningManagmentSystem.Models
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }
        public string Role { get; set; }
        public string Phone { get; set; }
        public string Address { get; set; }
        public bool IsActive { get; set; } = true;
        public string ResetToken { get; set; }
        public DateTime? ResetExpires { get; set; }
        public int? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        // 1 = user must change their password on next login
        public int IsDefaultPassword { get; set; } = 0;
        // Sub-city the user belongs to (0 = city-wide / superadmin / citymanager / agency)
        public int SubCityId { get; set; } = 0;
        public int? OutsourceCompanyId { get; set; }
        public bool IsMobile { get; set; } = false;
    }

    public class Service
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public decimal Price { get; set; }
        public int Duration { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class Booking
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public int ServiceId { get; set; }
        public DateTime BookingDate { get; set; }
        public TimeSpan BookingTime { get; set; }
        public string Address { get; set; }
        public string Status { get; set; }
        public string Notes { get; set; }
        public DateTime CreatedAt { get; set; }
        public User User { get; set; }
        public Service Service { get; set; }
    }

    // Super Admin Models
    public class OutsourceCompany
    {
        public int Id { get; set; }
        public string CompanyName { get; set; }
        public string ContactPerson { get; set; }
        public string Phone { get; set; }
        public string Email { get; set; }
        public string LicenseNumber { get; set; }
        public DateTime ContractStartDate { get; set; }
        public DateTime? ContractEndDate { get; set; }
        public string Status { get; set; }
        public string ServicesProvided { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class PrivateCleaningCompany
    {
        public int Id { get; set; }
        public string CompanyName { get; set; }
        public string LicenseNumber { get; set; }
        public string ContactPerson { get; set; }
        public string Phone { get; set; }
        public string Email { get; set; }
        public string Address { get; set; }
        public string ServicesOffered { get; set; }
        public string ContractStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class StaffReceipt
    {
        public int Id { get; set; }
        public int WeredaId { get; set; }
        public string WeredaName { get; set; } = "";
        public int MahberatId { get; set; }
        public string MahberatName { get; set; } = "";
        public int VehicleId { get; set; }
        public string PlateNumber { get; set; } = "";
        public int DriverId { get; set; }
        public string DriverName { get; set; } = "";
        public TimeSpan ReceiptTime { get; set; }
        public DateTime ReceiptDate { get; set; }
        public decimal Kilogram { get; set; }
        public decimal Price { get; set; }
        public string RegisteredBy { get; set; } = "";
        public DateTime RegisteredAt { get; set; }
        public string Status { get; set; } = "Registered";
    }

    public class Receipt
    {
        public int Id { get; set; }
        public string ReceiptNumber { get; set; }
        public int? UserId { get; set; }
        public int? ServiceId { get; set; }
        public string ClientName { get; set; }
        public string Description { get; set; }
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; }
        public DateTime ReceiptDate { get; set; }
        public string Status { get; set; }
        public string Notes { get; set; }
        public int CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public User User { get; set; }
    }

    public class Payroll
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; }
        public string EmployeeRole { get; set; }
        public decimal BaseSalary { get; set; }
        public decimal Bonus { get; set; }
        public decimal Deductions { get; set; }
        public decimal NetSalary { get; set; }
        public string Month { get; set; }
        public int Year { get; set; }
        public string Status { get; set; }
        public DateTime PaymentDate { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CapitalTransaction
    {
        public int Id { get; set; }
        public string TransactionType { get; set; }
        public string Description { get; set; }
        public decimal Amount { get; set; }
        public decimal Balance { get; set; }
        public DateTime TransactionDate { get; set; }
        public string Category { get; set; }
        public string Reference { get; set; }
        public string Notes { get; set; }
        public int CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class Post
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Category { get; set; }
        public string Content { get; set; }
        public string Author { get; set; }
        public int AuthorId { get; set; }
        public string Status { get; set; }
        public string ImageUrl { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    // Wereda Mahberat Models
    public class MonthlyReceipt
    {
        public int Id { get; set; }
        public string ReceiptNumber { get; set; }
        public string Month { get; set; }
        public int Year { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal Balance { get; set; }
        public string Status { get; set; }
        public string Source { get; set; }
        // Actual KG collected — populated from transport_requests.actual_kilogram
        public decimal ActualKilogram { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    // Dispatch Officer Models
    public class MeetingRoom
    {
        public int Id { get; set; }
        public string RoomName { get; set; }
        public int Capacity { get; set; }
        public string Location { get; set; }
        public string Equipment { get; set; }
        public bool IsAvailable { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class MahberatReport
    {
        public int Id { get; set; }
        public string ReportNumber { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string ReportType { get; set; }
        public string Status { get; set; }
        public string FilePath { get; set; }
        public int GeneratedBy { get; set; }
        public DateTime GeneratedAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class Dispatch
    {
        public int Id { get; set; }
        public string DispatchNumber { get; set; }
        public string Destination { get; set; }
        public string Origin { get; set; }
        public string DriverName { get; set; }
        public string VehicleNumber { get; set; }
        public DateTime DispatchDate { get; set; }
        public DateTime ExpectedArrival { get; set; }
        public string Status { get; set; }
        public string Contents { get; set; }
        public string Priority { get; set; }
        public int CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // Staff Models
    public class OfficePlan
    {
        public int Id { get; set; }
        public string PlanName { get; set; }
        public string Description { get; set; }
        public string Floor { get; set; }
        public string Section { get; set; }
        public string LayoutImage { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class LibraryItem
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Author { get; set; }
        public string Category { get; set; }
        public string ISBN { get; set; }
        public int Quantity { get; set; }
        public int Available { get; set; }
        public string Location { get; set; }
        public DateTime AddedDate { get; set; }
        public string Status { get; set; }
    }

    public class AgencyReport
    {
        public int Id { get; set; }
        public string ReportNumber { get; set; }
        public string AgencyName { get; set; }
        public string ReportType { get; set; }
        public string Period { get; set; }
        public string Summary { get; set; }
        public string FilePath { get; set; }
        public int GeneratedBy { get; set; }
        public DateTime GeneratedAt { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class YakaReport
    {
        public int Id { get; set; }
        public string ReportNumber { get; set; }
        public string Title { get; set; }
        public string Category { get; set; }
        public string Description { get; set; }
        public string Period { get; set; }
        public string FilePath { get; set; }
        public int GeneratedBy { get; set; }
        public DateTime GeneratedAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class SubcityOfficer
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string Subcity { get; set; }
        public string Position { get; set; }
        public string Responsibilities { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class SubcityDriver
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string LicenseNumber { get; set; }
        public string Phone { get; set; }
        public string Subcity { get; set; }
        public string VehicleAssigned { get; set; }
        public bool IsAvailable { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class WeredaOfficer
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Phone { get; set; }
        public string Wereda { get; set; }
        public string Position { get; set; }
        public string Responsibilities { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class DispatchSchedule
    {
        public int Id { get; set; }
        public string ScheduleNumber { get; set; }
        public string Origin { get; set; }
        public string Destination { get; set; }
        public DateTime ScheduledDate { get; set; }
        public TimeSpan ScheduledTime { get; set; }
        public string DriverName { get; set; }
        public string VehicleNumber { get; set; }
        public string Purpose { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class OutsourceReceipt
    {
        public int Id { get; set; }
        public string ReceiptNumber { get; set; }
        public int CompanyId { get; set; }
        public string CompanyName { get; set; }
        public string ServiceType { get; set; }
        public decimal Amount { get; set; }
        public DateTime ServiceDate { get; set; }
        public string PaymentStatus { get; set; }
        public string Notes { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class OfficeRecognition
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string RecipientName { get; set; }
        public string RecipientRole { get; set; }
        public string Reason { get; set; }
        public string AwardType { get; set; }
        public DateTime AwardDate { get; set; }
        public string CertificateUrl { get; set; }
        public int PresentedBy { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class Training
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Trainer { get; set; }
        public string Description { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string Location { get; set; }
        public int Participants { get; set; }
        public string Status { get; set; }
        public string Materials { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ContactMessage
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public string Subject { get; set; }
        public string Message { get; set; }
        public string Phone { get; set; }
        public string Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? RepliedAt { get; set; }
        public string Reply { get; set; }
    }

    public class UserSetting
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string SettingKey { get; set; }
        public string SettingValue { get; set; }
        public string Description { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    // Gallery Models
    public class Gallery
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string ImageUrl { get; set; }
        public string Category { get; set; }
        public int Views { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // Driver Models
    public class DriverLocation
    {
        public int Id { get; set; }
        public int DriverId { get; set; }
        public string DriverName { get; set; } = "";
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public string Address { get; set; } = "";
        public string Notes { get; set; } = "";
        public DateTime UpdatedAt { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class DriverTask
    {
        public int Id { get; set; }
        public string TaskNumber { get; set; } = "";
        public int DriverId { get; set; }
        public string DriverName { get; set; } = "";
        public string PickupLocation { get; set; } = "";
        public string DropoffLocation { get; set; } = "";
        public DateTime TaskDate { get; set; }
        public TimeSpan PickupTime { get; set; }
        public string Status { get; set; } = "";
        public string Description { get; set; } = "";
        public string Priority { get; set; } = "";
        public string Notes { get; set; } = "";
        public int? AssignedBy { get; set; }
        public string AssignedByName { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class Contact
    {
        public int Id { get; set; }
        public int DriverId { get; set; }
        public string Name { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public string Company { get; set; } = "";
        public string Notes { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class Message
    {
        public int Id { get; set; }
        public int SenderId { get; set; }
        public string RecipientPhone { get; set; }
        public string Content { get; set; }
        public DateTime SentAt { get; set; }
        public string Status { get; set; }
    }

    // Checklist Model
    public class Checklist
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string AssignedTo { get; set; }
        public int AssignedToUserId { get; set; }
        public string Category { get; set; }
        public string Priority { get; set; }
        public string Status { get; set; }
        public DateTime DueDate { get; set; }
        public DateTime? CompletedDate { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // Role Usage and Permissions Models
    public class RoleDefinition
    {
        public int Id { get; set; }
        public string RoleName { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Description { get; set; } = "";
        public string UsageContext { get; set; } = "";
        public string PrimaryResponsibilities { get; set; } = "";
        public string DailyActivities { get; set; } = "";
        public string ReportsAccess { get; set; } = "";
        public string ModulesAccess { get; set; } = "";
        public int AccessLevel { get; set; } // 1=Read, 2=Write, 3=Edit, 4=Admin
        public bool CanCreateUsers { get; set; }
        public bool CanViewFinancials { get; set; }
        public bool CanManageDispatch { get; set; }
        public bool CanViewPayroll { get; set; }
        public bool CanManageStaff { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class RoleActivityLog
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string UserName { get; set; } = "";
        public string UserRole { get; set; } = "";
        public string ActivityType { get; set; } = "";
        public string PageAccessed { get; set; } = "";
        public string ActionPerformed { get; set; } = "";
        public string Details { get; set; } = "";
        public DateTime Timestamp { get; set; }
    }

    public class RolePermission
    {
        public int Id { get; set; }
        public string RoleName { get; set; } = "";
        public string ModuleName { get; set; } = "";
        public string PermissionType { get; set; } = ""; // View, Create, Edit, Delete, Approve
        public bool IsAllowed { get; set; }
        public string Description { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    // Manager Registration Models
    public class Wereda
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Subcity { get; set; } = "";
       public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class Mahberat
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int WeredaId { get; set; }
        public string WeredaName { get; set; } = "";
        public string ContactPerson { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public string Address { get; set; } = "";
        public int? SubCityId { get; set; }
        public int MemberCount { get; set; }
        public string SiteName { get; set; } = "";
        public int DriverCount { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class Vehicle
    {
        public int Id { get; set; }
        public string PlateNumber { get; set; } = "";
        public string VehicleType { get; set; } = ""; // Ivecco, Compactors, Super Machinery, Pickup, Genda Mansha, Other
        public string VehicleCategory { get; set; } = ""; // Outsource, Woreda Mahaber, Private
        public string Model { get; set; } = "";
        public string Color { get; set; } = "";
        public int? DriverId { get; set; }
        public string DriverName { get; set; } = "";
        public int? DriverUserId { get; set; }   // links to users.id (app driver account)
        public string Status { get; set; } = "Available"; // Available, Assigned, Maintenance
        public DateTime? RegistrationDate { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class Driver
    {
        public int Id { get; set; }
        public string FullName { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Email { get; set; } = "";
        public string LicenseNumber { get; set; } = "";
        public string LicenseType { get; set; } = "";
        public DateTime LicenseExpiry { get; set; }
        public string Address { get; set; } = "";
        public int? SubCityId { get; set; }
        public int MemberCount { get; set; }
        public string SiteName { get; set; } = "";
        public int DriverCount { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class SystemUsageAnalytics
    {
        public int Id { get; set; }
        public string RoleName { get; set; } = "";
        public string MetricName { get; set; } = "";
        public int MetricValue { get; set; }
        public string Period { get; set; } = ""; // Daily, Weekly, Monthly
        public DateTime RecordDate { get; set; }
        public string Notes { get; set; } = "";
    }

    // ─── Mahberat Transport Request & Payment Workflow ───────────────────────

    /// <summary>
    /// Transport request created by a Mahberat user.
    /// Status flow:
    ///   PendingDispatcher → DispatcherApproved → DriverAssigned → DriverAccepted
    ///   → PickedUp → MahberatApprovedPickup → ReceiptSubmitted → ReceiptVerified
    ///   → StaffApproved → Paid → Completed
    /// Alternative: DispatcherRejected | DriverRejected | StaffRejected
    /// </summary>
    public class TransportRequest
    {
        public int Id { get; set; }
        public string RequestNumber { get; set; } = "";

        // Requester
        public int MahberatUserId { get; set; }
        public string MahberatUserName { get; set; } = "";
        public int? MahberatId { get; set; }
        public string MahberatName { get; set; } = "";

        // Trip details
        public string PickupLocation { get; set; } = "";
        public string Destination { get; set; } = "";
        public string PassengerItemDetails { get; set; } = "";
        public DateTime RequestedDate { get; set; }
        public string RequestedTime { get; set; } = "";
        public string SpecialInstructions { get; set; } = "";

        // Dispatcher
        public int? DispatcherId { get; set; }
        public string DispatcherName { get; set; } = "";
        public string DispatcherNotes { get; set; } = "";
        public DateTime? DispatcherActionAt { get; set; }

        // Driver
        public int? DriverId { get; set; }
        public string DriverName { get; set; } = "";
        public int? VehicleId { get; set; }
        public string VehiclePlate { get; set; } = "";
        public string DriverNotes { get; set; } = "";
        public DateTime? DriverActionAt { get; set; }

        // Pickup confirmation
        public DateTime? PickupConfirmedAt { get; set; }
        public string PickupNotes { get; set; } = "";
        public DateTime? MahberatPickupApprovedAt { get; set; }
        public string MahberatPickupNotes { get; set; } = "";

        // Receipt
        public string? ReceiptPhotoUrl { get; set; }
        public string? DigitalReceiptUrl { get; set; }
        public string ReceiptNotes { get; set; } = "";
        public DateTime? ReceiptSubmittedAt { get; set; }

        // Mahberat receipt verification
        public DateTime? MahberatVerifiedAt { get; set; }
        public string MahberatVerificationNotes { get; set; } = "";

        // Staff verification
        public int? StaffId { get; set; }
        public string StaffName { get; set; } = "";
        public decimal? TransportCost { get; set; }
        public string StaffNotes { get; set; } = "";
        public DateTime? StaffActionAt { get; set; }

        // Payment
        public int? FinanceStaffId { get; set; }
        public string FinanceStaffName { get; set; } = "";
        public string? TransactionNumber { get; set; }
        public string? PaymentProofUrl { get; set; }
        public DateTime? PaidAt { get; set; }
        public string PaymentNotes { get; set; } = "";

        // Status
        public string Status { get; set; } = "PendingDispatcher";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>
    /// Audit log for every status change on a TransportRequest.
    /// </summary>
    public class TransportRequestLog
    {
        public int Id { get; set; }
        public int TransportRequestId { get; set; }
        public string FromStatus { get; set; } = "";
        public string ToStatus { get; set; } = "";
        public int ActorUserId { get; set; }
        public string ActorName { get; set; } = "";
        public string ActorRole { get; set; } = "";
        public string Notes { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// In-app notification record for transport workflow events.
    /// </summary>
    public class TransportNotification
    {
        public int Id { get; set; }
        public int RecipientUserId { get; set; }
        public int TransportRequestId { get; set; }
        public string RequestNumber { get; set; } = "";
        public string Title { get; set; } = "";
        public string Body { get; set; } = "";
        public string NotificationType { get; set; } = ""; // Info, Success, Warning, Action
        public bool IsRead { get; set; } = false;
        public DateTime CreatedAt { get; set; }
    }

    // ─── WMRAS Request Forms Workflow ───────────────────────

    public class RequestModel
    {
        public int Id { get; set; }
        public int RequestorId { get; set; }
        public string RequestorRole { get; set; }
        public int? WeredaId { get; set; }
        public int? MahberatId { get; set; }
        public string RequestType { get; set; }
        public string Description { get; set; }
        public decimal? Quantity { get; set; }
        public string Urgency { get; set; }
        public DateTime? RequestedDateTime { get; set; }
        public string AttachmentPath { get; set; }
        public int? AssignedToId { get; set; }
        public string ExecutionStatus { get; set; }
        public DateTime? CompletionDate { get; set; }
        public string ExecutionReportPath { get; set; }
        public bool IsClosed { get; set; }
        public int? ClosedById { get; set; }
        public DateTime? ClosureDate { get; set; }
        public string ClosureRemarks { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class RequestApproval
    {
        public int Id { get; set; }
        public int RequestId { get; set; }
        public string Level1Status { get; set; }
        public int? Level1By { get; set; }
        public DateTime? Level1Date { get; set; }
        public string Level1Comments { get; set; }
        public string Level2Status { get; set; }
        public int? Level2By { get; set; }
        public DateTime? Level2Date { get; set; }
        public string Level2Comments { get; set; }
        public string Level3Status { get; set; }
        public int? Level3By { get; set; }
        public DateTime? Level3Date { get; set; }
        public string Level3Comments { get; set; }
    }

    // ─── Employee Management Models ─────────────────────────────────

    /// <summary>
    /// Core Employee entity representing all employee information and relationships
    /// </summary>
    public class Employee
    {
        public int Id { get; set; }
        public string EmployeeCode { get; set; } = "";

        // ── Personal Information ──
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public string MiddleName { get; set; } = "";
        public string Gender { get; set; } = "";
        public DateTime? DateOfBirth { get; set; }
        public string Nationality { get; set; } = "Ethiopian";
        public string Religion { get; set; } = "";
        public string MaritalStatus { get; set; } = "";
        public string BloodType { get; set; } = "";
        public string DisabilityStatus { get; set; } = "None";
        public string NationalId { get; set; } = "";

        // ── Contact Information ──
        public string PhoneNumber { get; set; } = "";
        public string EmailAddress { get; set; } = "";
        public string Region { get; set; } = "";
        public string City { get; set; } = "";
        public string Subcity { get; set; } = "";
        public string Address { get; set; } = "";

        // ── Emergency Contacts ──
        public string EmergencyContact { get; set; } = "";
        public string EmergencyContactPhone { get; set; } = "";
        public string EmergencyContactRelation { get; set; } = "";
        public string SecondEmergencyContact { get; set; } = "";
        public string SecondEmergencyPhone { get; set; } = "";
        public string SecondEmergencyRelation { get; set; } = "";

        // ── Employment Information ──
        public string Department { get; set; } = "";
        public string Position { get; set; } = "";
        public string Role { get; set; } = "";
        public string JobGrade { get; set; } = "";
        public string EmploymentType { get; set; } = "Full-Time";
        public DateTime? HireDate { get; set; }
        public DateTime? ContractEndDate { get; set; }
        public string EmploymentStatus { get; set; } = "Active";
        public string WorkLocation { get; set; } = "";
        public int? SupervisorId { get; set; }

        // ── Education & Skills ──
        public string HighestEducation { get; set; } = "";
        public string FieldOfStudy { get; set; } = "";
        public string Institution { get; set; } = "";
        public int? GraduationYear { get; set; }
        public string Skills { get; set; } = "";

        // ── Financial Information ──
        public decimal Salary { get; set; }
        public string BankAccount { get; set; } = "";
        public string BankName { get; set; } = "";
        public string TaxId { get; set; } = "";
        public string PensionId { get; set; } = "";

        // ── Files & Media ──
        public string PhotoUrl { get; set; } = "";
        public string EducationCertificateUrl { get; set; } = "";

        // ── System Fields ──
        public int? UserId { get; set; }
        public string Notes { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string CreatedBy { get; set; } = "";
        public string UpdatedBy { get; set; } = "";

        // ── Computed Properties ──
        public string FullName => $"{FirstName} {LastName}".Trim();
        public string DisplayName => !string.IsNullOrEmpty(MiddleName) 
            ? $"{FirstName} {MiddleName} {LastName}".Trim() 
            : FullName;
        public string Initials => GetInitials();
        public int? Age => DateOfBirth.HasValue 
            ? (int?)((DateTime.Today - DateOfBirth.Value).TotalDays / 365.25) 
            : null;
        public TimeSpan? ServiceLength => HireDate.HasValue 
            ? DateTime.Today - HireDate.Value 
            : null;
        public string ServiceLengthFormatted => ServiceLength.HasValue 
            ? $"{(int)(ServiceLength.Value.TotalDays / 365)} years, {(int)((ServiceLength.Value.TotalDays % 365) / 30)} months"
            : "";
        public bool IsActive => EmploymentStatus == "Active";
        public bool IsContractEmployee => EmploymentType == "Contract" && ContractEndDate.HasValue;
        public bool IsContractExpiringSoon => IsContractEmployee && ContractEndDate.Value <= DateTime.Today.AddDays(30);

        private string GetInitials()
        {
            var initials = "";
            if (!string.IsNullOrEmpty(FirstName)) initials += FirstName[0];
            if (!string.IsNullOrEmpty(LastName)) initials += LastName[0];
            return initials.ToUpper();
        }

        // ── Validation Methods ──
        public List<string> Validate()
        {
            var errors = new List<string>();
            
            if (string.IsNullOrWhiteSpace(FirstName))
                errors.Add("First name is required");
            if (string.IsNullOrWhiteSpace(LastName))
                errors.Add("Last name is required");
            if (string.IsNullOrWhiteSpace(Department))
                errors.Add("Department is required");
            if (string.IsNullOrWhiteSpace(Position))
                errors.Add("Position is required");
            if (!HireDate.HasValue)
                errors.Add("Hire date is required");
            if (HireDate.HasValue && HireDate.Value > DateTime.Today)
                errors.Add("Hire date cannot be in the future");
            if (ContractEndDate.HasValue && HireDate.HasValue && ContractEndDate.Value <= HireDate.Value)
                errors.Add("Contract end date must be after hire date");
            if (!string.IsNullOrEmpty(EmailAddress) && !IsValidEmail(EmailAddress))
                errors.Add("Invalid email address format");
            if (!string.IsNullOrEmpty(PhoneNumber) && !IsValidPhoneNumber(PhoneNumber))
                errors.Add("Invalid phone number format");
            if (DateOfBirth.HasValue && Age < 18)
                errors.Add("Employee must be at least 18 years old");
            
            return errors;
        }

        private bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return addr.Address == email;
            }
            catch
            {
                return false;
            }
        }

        private bool IsValidPhoneNumber(string phone)
        {
            // Ethiopian phone number validation
            var cleaned = phone.Replace(" ", "").Replace("-", "").Replace("+", "");
            return System.Text.RegularExpressions.Regex.IsMatch(cleaned, @"^(251|0)?[79]\d{8}$");
        }
    }

    /// <summary>
    /// Employee document/attachment model for storing various employee files
    /// </summary>
    public class EmployeeDocument
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public string DocumentType { get; set; } = ""; // Education, ID, Contract, Certificate, Medical, Other
        public string DocumentLabel { get; set; } = "";
        public string FileName { get; set; } = "";
        public string FilePath { get; set; } = "";
        public string FileUrl { get; set; } = "";
        public long FileSizeBytes { get; set; }
        public string ContentType { get; set; } = "";
        public DateTime UploadedAt { get; set; }
        public string UploadedBy { get; set; } = "";
        public bool IsActive { get; set; } = true;
        public string Notes { get; set; } = "";

        // ── Computed Properties ──
        public string FileSizeFormatted => FormatFileSize(FileSizeBytes);
        public string FileExtension => Path.GetExtension(FileName).ToLowerInvariant();
        public string FileIcon => GetFileIcon();
        public bool IsImage => FileExtension is ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp";
        public bool IsPdf => FileExtension == ".pdf";
        public bool IsOfficeDocument => FileExtension is ".doc" or ".docx" or ".xls" or ".xlsx" or ".ppt" or ".pptx";

        private string FormatFileSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024:F1} KB";
            if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024 * 1024):F1} MB";
            return $"{bytes / (1024 * 1024 * 1024):F1} GB";
        }

        private string GetFileIcon()
        {
            return FileExtension switch
            {
                ".pdf" => "bi-file-earmark-pdf text-danger",
                ".doc" or ".docx" => "bi-file-earmark-word text-primary",
                ".xls" or ".xlsx" => "bi-file-earmark-excel text-success",
                ".ppt" or ".pptx" => "bi-file-earmark-ppt text-warning",
                ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" => "bi-file-earmark-image text-info",
                ".zip" or ".rar" or ".7z" => "bi-file-earmark-zip text-secondary",
                ".txt" => "bi-file-earmark-text text-muted",
                _ => "bi-file-earmark text-secondary"
            };
        }
    }

    /// <summary>
    /// Employee address history for tracking address changes
    /// </summary>
    public class EmployeeAddress
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public string AddressType { get; set; } = "Current"; // Current, Previous, Emergency
        public string Region { get; set; } = "";
        public string City { get; set; } = "";
        public string Subcity { get; set; } = "";
        public string Woreda { get; set; } = "";
        public string Kebele { get; set; } = "";
        public string HouseNumber { get; set; } = "";
        public string AddressLine { get; set; } = "";
        public DateTime EffectiveDate { get; set; }
        public DateTime? EndDate { get; set; }
        public bool IsCurrent { get; set; } = true;
        public string Notes { get; set; } = "";

        // ── Computed Properties ──
        public string FullAddress => string.Join(", ", new[] 
        { 
            AddressLine, HouseNumber, Kebele, Woreda, Subcity, City, Region 
        }.Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    /// <summary>
    /// Employee training records
    /// </summary>
    public class EmployeeTraining
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public string TrainingTitle { get; set; } = "";
        public string TrainingType { get; set; } = ""; // Internal, External, Online, Certification
        public string Provider { get; set; } = "";
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public int DurationHours { get; set; }
        public string Status { get; set; } = "Planned"; // Planned, In Progress, Completed, Cancelled
        public string CertificateUrl { get; set; } = "";
        public decimal Cost { get; set; }
        public string Notes { get; set; } = "";

        // ── Computed Properties ──
        public bool IsCompleted => Status == "Completed";
        public string DurationFormatted => DurationHours < 8 ? $"{DurationHours}h" : $"{DurationHours / 8}d {DurationHours % 8}h";
    }

    /// <summary>
    /// Employee performance review records
    /// </summary>
    public class EmployeePerformance
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public int ReviewerId { get; set; }
        public string ReviewPeriod { get; set; } = ""; // Q1 2024, Annual 2024, etc.
        public DateTime ReviewDate { get; set; }
        public string PerformanceRating { get; set; } = ""; // Outstanding, Exceeds, Meets, Needs Improvement, Unsatisfactory
        public decimal OverallScore { get; set; } // 1-5 scale
        public string Strengths { get; set; } = "";
        public string AreasForImprovement { get; set; } = "";
        public string Goals { get; set; } = "";
        public string ReviewerComments { get; set; } = "";
        public string EmployeeComments { get; set; } = "";
        public bool IsApproved { get; set; }
        public DateTime? ApprovedDate { get; set; }
        public int? ApprovedBy { get; set; }

        // ── Computed Properties ──
        public string ScoreFormatted => $"{OverallScore:F1}/5.0";
        public string RatingColor => PerformanceRating switch
        {
            "Outstanding" => "success",
            "Exceeds" => "info", 
            "Meets" => "primary",
            "Needs Improvement" => "warning",
            "Unsatisfactory" => "danger",
            _ => "secondary"
        };
    }

    /// <summary>
    /// Employee view model for list displays and summaries
    /// </summary>
    public class EmployeeListItem
    {
        public int Id { get; set; }
        public string EmployeeCode { get; set; } = "";
        public string FullName { get; set; } = "";
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public string Department { get; set; } = "";
        public string Position { get; set; } = "";
        public string EmploymentStatus { get; set; } = "";
        public string EmploymentType { get; set; } = "";
        public DateTime? HireDate { get; set; }
        public string PhotoUrl { get; set; } = "";
        public string PhoneNumber { get; set; } = "";
        public string EmailAddress { get; set; } = "";
        public string Subcity { get; set; } = "";

        // ── Computed Properties ──
        public string Initials => GetInitials(FirstName, LastName);
        public string StatusBadgeClass => EmploymentStatus switch
        {
            "Active" => "badge bg-success",
            "On Leave" => "badge bg-warning text-dark",
            "Inactive" => "badge bg-secondary",
            "Terminated" => "badge bg-danger",
            _ => "badge bg-secondary"
        };
        public string TypeBadgeClass => EmploymentType switch
        {
            "Full-Time" => "badge bg-primary",
            "Part-Time" => "badge bg-info",
            "Contract" => "badge bg-warning text-dark",
            "Intern" => "badge bg-light text-dark",
            _ => "badge bg-secondary"
        };

        private static string GetInitials(string firstName, string lastName)
        {
            var initials = "";
            if (!string.IsNullOrEmpty(firstName)) initials += firstName[0];
            if (!string.IsNullOrEmpty(lastName)) initials += lastName[0];
            return initials.ToUpper();
        }
    }
}
