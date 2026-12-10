using MySqlConnector;
using Dapper;

namespace CleaningManagmentSystem.Services
{
    /// <summary>
    /// Smart driver assignment algorithm that considers:
    /// - Driver availability (active status, license validity)
    /// - Current workload (today's assignments)
    /// - Geographic proximity (recent destinations)
    /// - Vehicle capacity and type
    /// - Performance history
    /// </summary>
    public class DriverAssignmentService
    {
        private readonly string _connectionString;

        public DriverAssignmentService(string connectionString)
        {
            _connectionString = connectionString;
        }

        /// <summary>
        /// Find the best available driver for a work order based on multiple criteria
        /// </summary>
        public DriverAssignment? FindBestDriver(AssignmentRequest request)
        {
            using var db = new MySqlConnection(_connectionString);

            // Get all eligible drivers
            var drivers = GetEligibleDrivers(db, request);

            if (!drivers.Any())
                return null;

            // Score each driver and return the best one
            var scoredDrivers = drivers.Select(d => new
            {
                Driver = d,
                Score = CalculateDriverScore(db, d, request)
            })
            .OrderByDescending(x => x.Score)
            .ToList();

            var best = scoredDrivers.FirstOrDefault();
            if (best == null) return null;

            return new DriverAssignment
            {
                DriverId = best.Driver.DriverId,
                DriverName = best.Driver.DriverName,
                VehicleId = best.Driver.VehicleId,
                PlateNumber = best.Driver.PlateNumber,
                Score = best.Score,
                Reason = GetAssignmentReason(best.Score, best.Driver),
                EstimatedAvailability = GetEstimatedAvailability(db, best.Driver.DriverId)
            };
        }

        /// <summary>
        /// Get all eligible drivers for assignment
        /// </summary>
        private List<DriverCandidate> GetEligibleDrivers(MySqlConnection db, AssignmentRequest request)
        {
            string query = request.CompanyType switch
            {
                "outsource" => @"
                    SELECT 
                        u.id AS DriverId,
                        u.name AS DriverName,
                        u.phone,
                        d.license_type AS LicenseType,
                        d.license_expiry AS LicenseExpiry,
                        d.is_active AS IsActive,
                        v.id AS VehicleId,
                        v.plate_number AS PlateNumber,
                        v.vehicle_type AS VehicleType,
                        v.vehicle_category AS VehicleCategory,
                        v.capacity_kg AS CapacityKg
                    FROM users u
                    LEFT JOIN drivers d ON u.id = d.id
                    LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                    WHERE u.role IN ('outsource_driver','cleaner')
                      AND u.outsource_company_id = @CompanyId
                      AND (d.is_active = 1 OR d.is_active IS NULL)
                      AND (d.license_expiry IS NULL OR d.license_expiry >= CURDATE())
                      AND v.id IS NOT NULL
                      AND v.status IN ('Active', 'Assigned')",

                "private" => @"
                    SELECT 
                        u.id AS DriverId,
                        u.name AS DriverName,
                        u.phone,
                        d.license_type AS LicenseType,
                        d.license_expiry AS LicenseExpiry,
                        COALESCE(d.is_active, u.is_active) AS IsActive,
                        v.id AS VehicleId,
                        v.plate_number AS PlateNumber,
                        v.vehicle_type AS VehicleType,
                        v.vehicle_category AS VehicleCategory,
                        v.capacity_kg AS CapacityKg
                    FROM users u
                    LEFT JOIN drivers d ON u.id = d.id
                    LEFT JOIN vehicles v ON (v.driver_user_id = u.id OR v.driver_id = u.id)
                    WHERE LOWER(TRIM(u.role)) IN ('private_driver','privatedriver','privatecompanyrep','driver')
                      AND u.private_company_id = @CompanyId
                      AND u.is_active = 1
                      AND (d.license_expiry IS NULL OR d.license_expiry >= CURDATE())
                      AND v.id IS NOT NULL
                      AND v.status IN ('Active', 'Assigned')",

                _ => @"
                    SELECT 
                        d.id AS DriverId,
                        d.full_name AS DriverName,
                        d.phone,
                        d.license_type AS LicenseType,
                        d.license_expiry AS LicenseExpiry,
                        d.is_active AS IsActive,
                        v.id AS VehicleId,
                        v.plate_number AS PlateNumber,
                        v.vehicle_type AS VehicleType,
                        v.vehicle_category AS VehicleCategory,
                        v.capacity_kg AS CapacityKg
                    FROM drivers d
                    LEFT JOIN vehicles v ON v.driver_id = d.id
                    WHERE d.is_active = 1
                      AND (d.license_expiry IS NULL OR d.license_expiry >= CURDATE())
                      AND v.id IS NOT NULL
                      AND v.status = 'Active'"
            };

            return db.Query<DriverCandidate>(query, new { request.CompanyId }).ToList();
        }

        /// <summary>
        /// Calculate driver score based on multiple factors (0-100)
        /// Higher score = better candidate
        /// </summary>
        private double CalculateDriverScore(MySqlConnection db, DriverCandidate driver, AssignmentRequest request)
        {
            double score = 0;

            // 1. WORKLOAD FACTOR (30 points) - Prefer drivers with fewer assignments today
            var todayAssignments = GetTodayAssignmentCount(db, driver.DriverId, request.CompanyType, request.CompanyId);
            score += CalculateWorkloadScore(todayAssignments);

            // 2. LOCATION FACTOR (25 points) - Prefer drivers familiar with the destination
            var hasVisitedDestination = HasVisitedDestination(db, driver.DriverId, request.Destination, request.CompanyType, request.CompanyId);
            if (hasVisitedDestination)
                score += 25;

            // 3. VEHICLE CAPACITY FACTOR (20 points) - Match vehicle capacity to load
            if (driver.CapacityKg.HasValue && request.EstimatedWeight > 0)
            {
                var capacityMatch = CalculateCapacityScore(driver.CapacityKg.Value, request.EstimatedWeight);
                score += capacityMatch;
            }
            else
            {
                score += 10; // Default if no capacity info
            }

            // 4. PERFORMANCE FACTOR (15 points) - Prefer high-performing drivers
            var performance = GetDriverPerformance(db, driver.DriverId, request.CompanyType, request.CompanyId);
            score += CalculatePerformanceScore(performance);

            // 5. AVAILABILITY FACTOR (10 points) - Check current status
            var isCurrentlyAvailable = IsDriverAvailable(db, driver.DriverId);
            if (isCurrentlyAvailable)
                score += 10;

            return Math.Round(score, 2);
        }

        /// <summary>
        /// Calculate workload score (0-30) - fewer assignments = higher score
        /// </summary>
        private double CalculateWorkloadScore(int todayAssignments)
        {
            return todayAssignments switch
            {
                0 => 30,      // No assignments - best
                1 => 25,      // 1 assignment
                2 => 20,      // 2 assignments
                3 => 15,      // 3 assignments
                4 => 10,      // 4 assignments
                5 => 5,       // 5 assignments
                _ => 0        // 6+ assignments - avoid
            };
        }

        /// <summary>
        /// Calculate capacity score (0-20) - optimal match = higher score
        /// </summary>
        private double CalculateCapacityScore(decimal vehicleCapacity, decimal estimatedWeight)
        {
            if (estimatedWeight > vehicleCapacity)
                return 0; // Too small - cannot carry

            var utilizationPercent = (estimatedWeight / vehicleCapacity) * 100;

            // Optimal utilization: 50-80%
            if (utilizationPercent >= 50 && utilizationPercent <= 80)
                return 20;
            else if (utilizationPercent >= 40 && utilizationPercent < 90)
                return 15;
            else if (utilizationPercent >= 30 && utilizationPercent < 95)
                return 10;
            else
                return 5;
        }

        /// <summary>
        /// Calculate performance score (0-15) based on recent history
        /// </summary>
        private double CalculatePerformanceScore(DriverPerformance performance)
        {
            double score = 0;

            // Trips completed
            if (performance.TripsLast30Days >= 20) score += 5;
            else if (performance.TripsLast30Days >= 10) score += 3;
            else if (performance.TripsLast30Days >= 5) score += 2;

            // Total weight collected
            if (performance.TotalKgLast30Days >= 5000) score += 5;
            else if (performance.TotalKgLast30Days >= 2000) score += 3;
            else if (performance.TotalKgLast30Days >= 1000) score += 2;

            // Average per trip
            if (performance.TripsLast30Days > 0)
            {
                var avgPerTrip = performance.TotalKgLast30Days / performance.TripsLast30Days;
                if (avgPerTrip >= 300) score += 5;
                else if (avgPerTrip >= 200) score += 3;
                else if (avgPerTrip >= 100) score += 2;
            }

            return Math.Min(score, 15); // Cap at 15
        }

        /// <summary>
        /// Get today's assignment count for a driver
        /// </summary>
        private int GetTodayAssignmentCount(MySqlConnection db, int driverId, string companyType, int companyId)
        {
            string table = companyType switch
            {
                "outsource" => "outsource_receipts",
                "private" => "private_company_receipts",
                _ => "staff_receipts"
            };

            var query = $@"
                SELECT COUNT(*) 
                FROM {table}
                WHERE driver_id = @DriverId 
                  AND company_id = @CompanyId
                  AND receipt_date = CURDATE()
                  AND status NOT IN ('Cancelled', 'Rejected')";

            return db.QueryFirstOrDefault<int>(query, new { driverId, companyId });
        }

        /// <summary>
        /// Check if driver has visited destination before
        /// </summary>
        private bool HasVisitedDestination(MySqlConnection db, int driverId, string destination, string companyType, int companyId)
        {
            if (string.IsNullOrEmpty(destination)) return false;

            string table = companyType switch
            {
                "outsource" => "outsource_receipts",
                "private" => "private_company_receipts",
                _ => "staff_receipts"
            };

            var query = $@"
                SELECT COUNT(*) 
                FROM {table}
                WHERE driver_id = @DriverId
                  AND company_id = @CompanyId
                  AND wereda_name = @Destination
                  AND receipt_date >= DATE_SUB(CURDATE(), INTERVAL 90 DAY)";

            var count = db.QueryFirstOrDefault<int>(query, new { driverId, destination, companyId });
            return count > 0;
        }

        /// <summary>
        /// Get driver performance metrics
        /// </summary>
        private DriverPerformance GetDriverPerformance(MySqlConnection db, int driverId, string companyType, int companyId)
        {
            string table = companyType switch
            {
                "outsource" => "outsource_receipts",
                "private" => "private_company_receipts",
                _ => "staff_receipts"
            };

            var query = $@"
                SELECT 
                    COUNT(*) AS TripsLast30Days,
                    COALESCE(SUM(kilogram), 0) AS TotalKgLast30Days
                FROM {table}
                WHERE driver_id = @DriverId
                  AND company_id = @CompanyId
                  AND receipt_date >= DATE_SUB(CURDATE(), INTERVAL 30 DAY)
                  AND status NOT IN ('Cancelled', 'Rejected')";

            return db.QueryFirstOrDefault<DriverPerformance>(query, new { driverId, companyId }) 
                   ?? new DriverPerformance();
        }

        /// <summary>
        /// Check if driver is currently available (not on active assignment)
        /// </summary>
        private bool IsDriverAvailable(MySqlConnection db, int driverId)
        {
            // Check if driver has any "In Progress" assignments today
            var query = @"
                SELECT COUNT(*) FROM (
                    SELECT 1 FROM staff_receipts 
                    WHERE driver_id = @DriverId AND receipt_date = CURDATE() 
                      AND status IN ('In Progress', 'Dispatched')
                    UNION ALL
                    SELECT 1 FROM outsource_receipts 
                    WHERE driver_id = @DriverId AND receipt_date = CURDATE() 
                      AND status IN ('In Progress', 'Dispatched')
                    UNION ALL
                    SELECT 1 FROM private_company_receipts 
                    WHERE driver_id = @DriverId AND receipt_date = CURDATE() 
                      AND status IN ('In Progress', 'Dispatched')
                ) AS active";

            var activeCount = db.QueryFirstOrDefault<int>(query, new { driverId });
            return activeCount == 0;
        }

        /// <summary>
        /// Get estimated availability time
        /// </summary>
        private string GetEstimatedAvailability(MySqlConnection db, int driverId)
        {
            var todayCount = db.QueryFirstOrDefault<int>(@"
                SELECT COUNT(*) FROM (
                    SELECT 1 FROM staff_receipts WHERE driver_id=@id AND receipt_date=CURDATE()
                    UNION ALL
                    SELECT 1 FROM outsource_receipts WHERE driver_id=@id AND receipt_date=CURDATE()
                    UNION ALL
                    SELECT 1 FROM private_company_receipts WHERE driver_id=@id AND receipt_date=CURDATE()
                ) AS t", new { id = driverId });

            return todayCount switch
            {
                0 => "Available now",
                1 => "Available in ~2 hours",
                2 => "Available in ~4 hours",
                3 => "Available in ~6 hours",
                _ => "Busy today"
            };
        }

        /// <summary>
        /// Get human-readable assignment reason
        /// </summary>
        private string GetAssignmentReason(double score, DriverCandidate driver)
        {
            if (score >= 80)
                return "Optimal match: Low workload, familiar with destination";
            else if (score >= 60)
                return "Good match: Available with suitable vehicle";
            else if (score >= 40)
                return "Fair match: Available but unfamiliar with area";
            else
                return "Basic match: Available driver";
        }

        // ═══════════════════════════════════════════════════════════════
        // DATA CLASSES
        // ═══════════════════════════════════════════════════════════════

        public class AssignmentRequest
        {
            public string CompanyType { get; set; } = ""; // "outsource", "private", or "standard"
            public int CompanyId { get; set; }
            public string Destination { get; set; } = "";
            public decimal EstimatedWeight { get; set; }
            public string? VehicleTypePreference { get; set; }
        }

        public class DriverCandidate
        {
            public int DriverId { get; set; }
            public string? DriverName { get; set; }
            public string? Phone { get; set; }
            public string? LicenseType { get; set; }
            public DateTime? LicenseExpiry { get; set; }
            public bool IsActive { get; set; }
            public int? VehicleId { get; set; }
            public string? PlateNumber { get; set; }
            public string? VehicleType { get; set; }
            public string? VehicleCategory { get; set; }
            public decimal? CapacityKg { get; set; }
        }

        public class DriverAssignment
        {
            public int DriverId { get; set; }
            public string? DriverName { get; set; }
            public int? VehicleId { get; set; }
            public string? PlateNumber { get; set; }
            public double Score { get; set; }
            public string Reason { get; set; } = "";
            public string EstimatedAvailability { get; set; } = "";
        }

        public class DriverPerformance
        {
            public int TripsLast30Days { get; set; }
            public decimal TotalKgLast30Days { get; set; }
        }
    }
}
