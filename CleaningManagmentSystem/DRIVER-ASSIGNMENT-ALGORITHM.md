# Driver Assignment Algorithm Documentation

**Date:** 2026-09-14  
**Feature:** Smart Driver Assignment for Outsource & Private Companies  
**Version:** 1.0

---

## 📋 Overview

The Driver Assignment Service uses a **multi-factor scoring algorithm** to automatically suggest the best available driver for work orders. The algorithm considers availability, workload, location familiarity, vehicle capacity, and performance history.

---

## 🎯 Assignment Factors

### 1. **Workload Factor** (30 points)
**Goal:** Balance workload across drivers

| Today's Assignments | Score | Priority |
|---|---|---|
| 0 assignments | 30 | ★★★★★ Best |
| 1 assignment | 25 | ★★★★ |
| 2 assignments | 20 | ★★★ |
| 3 assignments | 15 | ★★ |
| 4 assignments | 10 | ★ |
| 5 assignments | 5 | Low |
| 6+ assignments | 0 | Avoid |

**Rationale:** Distribute work evenly to prevent driver burnout and ensure service quality.

---

### 2. **Location Factor** (25 points)
**Goal:** Prefer drivers familiar with the destination

- **Has visited destination in last 90 days:** +25 points
- **Never visited:** 0 points

**Benefits:**
- Faster navigation
- Better knowledge of access points
- Reduced travel time
- Improved customer satisfaction

---

### 3. **Vehicle Capacity Factor** (20 points)
**Goal:** Match vehicle capacity to estimated load

| Utilization % | Score | Efficiency |
|---|---|---|
| 50-80% (Optimal) | 20 | ★★★★★ |
| 40-89% (Good) | 15 | ★★★★ |
| 30-94% (Fair) | 10 | ★★★ |
| Other | 5 | ★ |
| Overload (>100%) | 0 | Cannot carry |

**Example:**
- Vehicle capacity: 1000 kg
- Estimated load: 650 kg
- Utilization: 65%
- **Score: 20** (Optimal range)

---

### 4. **Performance Factor** (15 points)
**Goal:** Reward high-performing drivers

**Sub-factors (each worth up to 5 points):**

#### A. Trip Volume (Last 30 Days)
- 20+ trips → 5 points
- 10-19 trips → 3 points
- 5-9 trips → 2 points
- <5 trips → 0 points

#### B. Total Weight Collected
- 5000+ kg → 5 points
- 2000-4999 kg → 3 points
- 1000-1999 kg → 2 points
- <1000 kg → 0 points

#### C. Average Per Trip
- 300+ kg/trip → 5 points
- 200-299 kg/trip → 3 points
- 100-199 kg/trip → 2 points
- <100 kg/trip → 0 points

**Maximum:** 15 points

---

### 5. **Availability Factor** (10 points)
**Goal:** Ensure driver is not currently busy

- **Available now** (no active assignments): +10 points
- **On active assignment:** 0 points

**Check criteria:**
- No "In Progress" status today
- No "Dispatched" status today

---

## 📊 Total Score Calculation

```
TOTAL SCORE (0-100) = 
    Workload Score (0-30) +
    Location Score (0-25) +
    Capacity Score (0-20) +
    Performance Score (0-15) +
    Availability Score (0-10)
```

### Score Interpretation

| Score Range | Match Quality | Description |
|---|---|---|
| 80-100 | ⭐⭐⭐⭐⭐ Optimal | Low workload + Familiar with destination |
| 60-79 | ⭐⭐⭐⭐ Good | Available with suitable vehicle |
| 40-59 | ⭐⭐⭐ Fair | Available but unfamiliar with area |
| 0-39 | ⭐⭐ Basic | Available driver (last resort) |

---

## 🔧 Eligibility Criteria

Before scoring, drivers must meet these requirements:

### For Outsource Company Drivers:
```sql
✓ Role: outsource_driver OR cleaner
✓ Company: Belongs to requesting company
✓ Status: Active (is_active = 1)
✓ License: Valid (not expired)
✓ Vehicle: Has assigned vehicle
✓ Vehicle Status: Active
```

### For Private Company Drivers:
```sql
✓ Company: Belongs to requesting company  
✓ Status: Active (is_active = 1)
✓ License: Valid (not expired)
✓ Vehicle: Has assigned vehicle
✓ Vehicle Status: Active
```

---

## 💻 Usage Example

### C# Code:

```csharp
// Initialize service
var service = new DriverAssignmentService(connectionString);

// Create assignment request
var request = new DriverAssignmentService.AssignmentRequest
{
    CompanyType = "outsource",  // or "private"
    CompanyId = 5,
    Destination = "Yeka Wereda",
    EstimatedWeight = 750,  // kg
    VehicleTypePreference = "Truck"
};

// Find best driver
var assignment = service.FindBestDriver(request);

if (assignment != null)
{
    Console.WriteLine($"Best Driver: {assignment.DriverName}");
    Console.WriteLine($"Vehicle: {assignment.PlateNumber}");
    Console.WriteLine($"Score: {assignment.Score}/100");
    Console.WriteLine($"Reason: {assignment.Reason}");
    Console.WriteLine($"Availability: {assignment.EstimatedAvailability}");
}
else
{
    Console.WriteLine("No eligible drivers available");
}
```

### Sample Output:

```
Best Driver: Abebe Tadesse
Vehicle: AA-3-12345
Score: 85.5/100
Reason: Optimal match: Low workload, familiar with destination
Availability: Available now
```

---

## 🎲 Example Scoring Scenarios

### Scenario 1: Perfect Match
**Request:** Yeka Wereda, 600kg

**Driver A:**
- Today's assignments: 0 → **30 pts**
- Visited Yeka 5 times (90 days) → **25 pts**
- Vehicle: 1000kg (60% utilization) → **20 pts**
- Performance: 25 trips, 6000kg → **15 pts**
- Currently available → **10 pts**
- **TOTAL: 100/100** ⭐⭐⭐⭐⭐

---

### Scenario 2: Good Match
**Request:** Bole Wereda, 400kg

**Driver B:**
- Today's assignments: 1 → **25 pts**
- Never visited Bole → **0 pts**
- Vehicle: 800kg (50% utilization) → **20 pts**
- Performance: 12 trips, 3000kg → **11 pts**
- Currently available → **10 pts**
- **TOTAL: 66/100** ⭐⭐⭐⭐

---

### Scenario 3: Fair Match
**Request:** Kirkos Wereda, 300kg

**Driver C:**
- Today's assignments: 3 → **15 pts**
- Never visited Kirkos → **0 pts**
- Vehicle: 1200kg (25% utilization) → **5 pts**
- Performance: 8 trips, 1500kg → **7 pts**
- Currently available → **10 pts**
- **TOTAL: 37/100** ⭐⭐

---

## 📈 Performance Metrics

### Track Assignment Success:

```sql
-- Average driver score per assignment
SELECT 
    AVG(assignment_score) AS avg_score,
    COUNT(*) AS total_assignments
FROM work_assignments
WHERE created_date >= DATE_SUB(CURDATE(), INTERVAL 30 DAY);

-- Top performing drivers by acceptance rate
SELECT 
    driver_name,
    COUNT(*) AS assignments_accepted,
    AVG(completion_time_minutes) AS avg_completion_time
FROM work_assignments
WHERE status = 'Completed'
GROUP BY driver_id
ORDER BY assignments_accepted DESC;
```

---

## 🔄 Future Enhancements

### Version 1.1 (Planned):
1. **Real-time GPS tracking** - Factor in current driver location
2. **Traffic consideration** - Adjust for time of day
3. **Customer ratings** - Include feedback scores
4. **Route optimization** - Multi-stop assignments
5. **Predictive analytics** - Forecast busy periods

### Version 1.2 (Planned):
6. **Driver preferences** - Allow drivers to set preferred areas
7. **Dynamic pricing** - Surge pricing for urgent requests
8. **Smart scheduling** - Auto-schedule recurring pickups
9. **Weather adaptation** - Adjust for weather conditions
10. **Maintenance tracking** - Exclude vehicles due for service

---

## 🛡️ Error Handling

### No Eligible Drivers:
```csharp
if (assignment == null)
{
    // Options:
    // 1. Expand search radius
    // 2. Check other companies
    // 3. Schedule for later time
    // 4. Manual assignment by dispatcher
}
```

### Low Scores (<40):
```csharp
if (assignment.Score < 40)
{
    // Warning: Sub-optimal assignment
    // Recommend manual review before confirmation
    Console.WriteLine("⚠️ Low confidence match. Review recommended.");
}
```

---

## 📞 Integration Points

### 1. Receipt Registration:
When staff registers a new receipt, suggest driver:
```csharp
var suggestion = service.FindBestDriver(new AssignmentRequest {...});
// Pre-fill driver dropdown with suggested driver
```

### 2. Dispatcher Dashboard:
Show ranked driver list for pending assignments:
```csharp
var allDrivers = service.GetAllCandidatesWithScores(request);
// Display sorted list with scores
```

### 3. Mobile App:
Notify driver of new assignment:
```csharp
if (autoAssign && assignment.Score >= 80)
{
    // Auto-assign and notify driver
    await SendPushNotification(assignment.DriverId, workOrder);
}
```

---

## 🧪 Testing Checklist

- [ ] Test with 0 eligible drivers
- [ ] Test with 1 eligible driver
- [ ] Test with multiple drivers (different scores)
- [ ] Test workload balancing (prefer less busy drivers)
- [ ] Test location familiarity bonus
- [ ] Test vehicle capacity matching
- [ ] Test expired license exclusion
- [ ] Test inactive driver exclusion
- [ ] Test vehicle capacity overload prevention
- [ ] Test performance scoring accuracy
- [ ] Test availability check (active assignments)
- [ ] Test outsource company filtering
- [ ] Test private company filtering
- [ ] Benchmark performance (<100ms for assignment)

---

## 📚 Related Files

- `Services/DriverAssignmentService.cs` - Main algorithm
- `Pages/Dashboard/OutsourceCompany/Index.cshtml.cs` - Outsource driver display
- `Pages/Dashboard/PrivateCompany/Index.cshtml.cs` - Private driver display
- `Models/Driver.cs` - Driver model
- `Models/Vehicle.cs` - Vehicle model

---

## 📝 Change Log

### Version 1.0 (2026-09-14)
- ✅ Initial implementation
- ✅ Multi-factor scoring (5 factors)
- ✅ Outsource company support
- ✅ Private company support
- ✅ Performance tracking
- ✅ Availability checking

---

**Status:** ✅ Ready for Testing  
**Next Steps:** Integration with receipt registration workflow

