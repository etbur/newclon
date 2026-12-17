using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using MySqlConnector;

namespace CleaningManagmentSystem.Controllers
{
    [ApiController]
    [Route("api/navbar-notifications")]
    public class NotificationsApiController : ControllerBase
    {
        private readonly string _cs;
        private readonly IMemoryCache _cache;

        public NotificationsApiController(IConfiguration configuration, IMemoryCache cache)
        {
            _cs = configuration.GetConnectionString("DefaultConnection") ?? "";
            _cache = cache;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;
            var userRole = HttpContext.Session.GetString("UserRole") ?? "";

            var ownList = new List<object>();
            var approvalsList = new List<object>();
            var publicList = new List<object>();
            int unreadCount = 0;

            if (string.IsNullOrEmpty(_cs))
            {
                return Ok(new { ok = true, unreadCount = 0, own = ownList, approvals = approvalsList, @public = publicList });
            }

            try
            {
                await using var db = new MySqlConnection(_cs);

                if (userId > 0)
                {
                    var ownRows = await db.QueryAsync(@"
                        SELECT id, transport_request_id, request_number, title, body, notification_type, is_read, created_at
                        FROM transport_notifications
                        WHERE recipient_user_id = @UserId
                        ORDER BY created_at DESC
                        LIMIT 15", new { UserId = userId });

                    foreach (var r in ownRows)
                    {
                        bool isRead = r.is_read != null && Convert.ToBoolean(r.is_read);
                        ownList.Add(new
                        {
                            id = (int)r.id,
                            requestNumber = (string?)r.request_number ?? "",
                            title = (string?)r.title ?? "Notification",
                            body = (string?)r.body ?? "",
                            type = (string?)r.notification_type ?? "info",
                            isRead,
                            createdAt = r.created_at != null ? ((DateTime)r.created_at).ToString("MMM dd, HH:mm") : ""
                        });
                    }

                    unreadCount = await db.ExecuteScalarAsync<int>(
                        "SELECT COUNT(*) FROM transport_notifications WHERE recipient_user_id = @UserId AND is_read = 0",
                        new { UserId = userId });
                }

                // Approvals & Status updates (Pending, Approved, Paid, Rejected) cached 30s per role
                var roleLower = userRole.ToLowerInvariant();
                var approvalsUrl = roleLower.Contains("manager") && !roleLower.Contains("city") ? "/Dashboard/Manager/Approvals"
                    : roleLower.Contains("agency") ? "/Dashboard/Agency/PendingPayments"
                    : roleLower.Contains("mahberat") || roleLower.Contains("wereda") ? "/Dashboard/WeredaMahberat/ReceiptApprovals"
                    : "/Dashboard/Staff/Approvals";

                approvalsList = await _cache.GetOrCreateAsync($"navbar_approvals_{roleLower}", async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30);
                    var items = new List<object>();
                    try
                    {
                        var rows = await db.QueryAsync(@"
                            SELECT 'Staff Receipt' AS kind,
                                   COALESCE(receipt_number, CONCAT('#SR-', id)) AS ref_no,
                                   status,
                                   CONCAT(FORMAT(COALESCE(kilogram,0),1), ' kg') AS detail,
                                   COALESCE(updated_at, registered_at) AS dt
                            FROM staff_receipts
                            WHERE status IN ('Pending','Registered','Approved','Paid','Rejected')
                            UNION ALL
                            SELECT 'Outsource Receipt' AS kind,
                                   COALESCE(receipt_number, CONCAT('#OR-', id)) AS ref_no,
                                   status,
                                   CONCAT(FORMAT(COALESCE(kilogram,0),1), ' kg') AS detail,
                                   registered_at AS dt
                            FROM outsource_receipts
                            WHERE status IN ('Pending','Registered','Approved','Paid','Rejected')
                            UNION ALL
                            SELECT 'Transport' AS kind,
                                   COALESCE(request_number, CONCAT('#TR-', id)) AS ref_no,
                                   status,
                                   COALESCE(destination, '') AS detail,
                                   created_at AS dt
                            FROM transport_requests
                            WHERE status IN ('MahberatVerified','ReceiptSubmitted','ReceiptVerified','StaffApproved','Paid','AgencyFinalPayment','Closed')
                            ORDER BY dt DESC
                            LIMIT 15");

                        foreach (var a in rows)
                        {
                            items.Add(new
                            {
                                kind = (string?)a.kind ?? "Item",
                                refNo = (string?)a.ref_no ?? "",
                                status = (string?)a.status ?? "",
                                detail = (string?)a.detail ?? "",
                                url = approvalsUrl,
                                createdAt = a.dt != null ? ((DateTime)a.dt).ToString("MMM dd, HH:mm") : ""
                            });
                        }
                    }
                    catch { }
                    return items;
                }) ?? new List<object>();

                var cacheKey = $"navbar_pub_posts_{roleLower}";
                publicList = await _cache.GetOrCreateAsync(cacheKey, async entry =>
                {
                    entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
                    var list = new List<object>();
                    var pubRows = await db.QueryAsync(@"
                        SELECT id, title, category, content, is_pinned, priority, target_role, created_at
                        FROM posts
                        WHERE status = 'Published'
                          AND (target_role = 'All' OR target_role IS NULL OR target_role = '' OR LOWER(target_role) = LOWER(@Role))
                        ORDER BY is_pinned DESC, created_at DESC
                        LIMIT 15", new { Role = userRole });

                    foreach (var p in pubRows)
                    {
                        string rawContent = (string?)p.content ?? "";
                        string plain = System.Text.RegularExpressions.Regex.Replace(rawContent, "<.*?>", " ").Trim();
                        if (plain.Length > 110) plain = plain[..110] + "…";

                        list.Add(new
                        {
                            id = (int)p.id,
                            title = (string?)p.title ?? "Announcement",
                            category = (string?)p.category ?? "Notice",
                            excerpt = plain,
                            isPinned = p.is_pinned != null && Convert.ToBoolean(p.is_pinned),
                            priority = (string?)p.priority ?? "Normal",
                            createdAt = p.created_at != null ? ((DateTime)p.created_at).ToString("MMM dd, yyyy") : ""
                        });
                    }
                    return list;
                }) ?? new List<object>();
            }
            catch
            {
                // Return partial/empty gracefully
            }

            return Ok(new
            {
                ok = true,
                unreadCount,
                own = ownList,
                approvals = approvalsList,
                @public = publicList
            });
        }

        [HttpPost("read/{id:int}")]
        public async Task<IActionResult> MarkRead(int id)
        {
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;
            if (userId <= 0 || string.IsNullOrEmpty(_cs)) return Ok(new { ok = false });

            try
            {
                await using var db = new MySqlConnection(_cs);
                await db.ExecuteAsync(
                    "UPDATE transport_notifications SET is_read = 1 WHERE id = @Id AND recipient_user_id = @UserId",
                    new { Id = id, UserId = userId });
                return Ok(new { ok = true });
            }
            catch
            {
                return Ok(new { ok = false });
            }
        }

        [HttpPost("read-all")]
        public async Task<IActionResult> MarkAllRead()
        {
            var userId = HttpContext.Session.GetInt32("UserId") ?? 0;
            if (userId <= 0 || string.IsNullOrEmpty(_cs)) return Ok(new { ok = false });

            try
            {
                await using var db = new MySqlConnection(_cs);
                await db.ExecuteAsync(
                    "UPDATE transport_notifications SET is_read = 1 WHERE recipient_user_id = @UserId AND is_read = 0",
                    new { UserId = userId });
                return Ok(new { ok = true });
            }
            catch
            {
                return Ok(new { ok = false });
            }
        }
    }
}
