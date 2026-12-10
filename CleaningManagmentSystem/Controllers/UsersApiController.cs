using Microsoft.AspNetCore.Mvc;
using MySqlConnector;
using Dapper;
using System.Data;
using CleaningManagmentSystem.Models;

namespace CleaningManagmentSystem.Controllers
{
    /// <summary>
    /// Public API for user-related lookups used by the login page autocomplete.
    /// No auth required — only returns safe fields (username, display name, role).
    /// Passwords are never returned.
    /// </summary>
    [Route("api/users")]
    [ApiController]
    public class UsersApiController : ControllerBase
    {
        private readonly string _cs;

        public UsersApiController(IConfiguration cfg)
            => _cs = cfg.GetConnectionString("DefaultConnection") ?? "";

        private IDbConnection Db() => new MySqlConnection(_cs);

        // ── GET /api/users/search-usernames?q=... ────────────────────────────
        /// <summary>
        /// Returns up to 20 active users whose email (username) or display name
        /// contains the query string. Used by the login page live-search dropdown.
        /// Returns: [ { username, display_name, role, role_label } ]
        /// </summary>
        [HttpGet("search-usernames")]
        public async Task<IActionResult> SearchUsernames([FromQuery] string? q)
        {
            // Require at least 1 character
            if (string.IsNullOrWhiteSpace(q))
                return Ok(Array.Empty<object>());

            try
            {
                using var db = Db();
                var rows = await db.QueryAsync<dynamic>(
                    @"SELECT
                          email       AS username,
                          name        AS display_name,
                          role,
                          COALESCE(
                            (SELECT sc.name FROM sub_cities sc WHERE sc.id = u.sub_city_id LIMIT 1),
                            ''
                          ) AS sub_city_name
                      FROM users u
                      WHERE u.is_active = 1
                        AND (u.email LIKE @s OR u.name LIKE @s)
                      ORDER BY
                          CASE WHEN u.email LIKE @prefix THEN 0 ELSE 1 END,
                          u.name
                      LIMIT 20",
                    new { s = $"%{q}%", prefix = $"{q}%" });

                var results = rows.Select(r =>
                {
                    string role      = (string)(r.role ?? "");
                    string subCity   = (string)(r.sub_city_name ?? "");
                    string roleLabel = RoleLabel(role, subCity);
                    string roleColor = RoleColor(role);
                    return new
                    {
                        username     = (string)(r.username     ?? ""),
                        display_name = (string)(r.display_name ?? ""),
                        role         = role,
                        role_label   = roleLabel,
                        role_color   = roleColor,
                    };
                }).ToList();

                return Ok(results);
            }
            catch
            {
                return Ok(Array.Empty<object>());
            }
        }

        // ── helpers ───────────────────────────────────────────────────────────
        private static string RoleLabel(string role, string subCity) =>
            role.ToLower() switch
            {
                "devadmin"          => "⚙ Developer Admin",
                "superadmin"        => string.IsNullOrEmpty(subCity)
                                           ? "⭐ Super Admin"
                                           : $"🏙 {subCity} Admin",
                "hr"                => "👥 HR",
                "manager"           => "👔 Manager",
                "staff"             => "🧹 Staff",
                "driver"            => "🚗 Driver",
                "dispatchofficer"   => "📋 Dispatch Officer",
                "wereda_mahberat"   => "🏘 Wereda Mahberat",
                "weredamahberat"    => "🏘 Wereda Mahberat",
                "outsource"         => "🏢 Outsource",
                "privatecompanyrep" => "🏭 Private Co. Rep",
                "citymanager"       => "🌐 City Manager",
                "agency"            => "🏦 Agency Officer",
                _                   => role
            };

        private static string RoleColor(string role) =>
            role.ToLower() switch
            {
                "devadmin"          => "#7c3aed",
                "superadmin"        => "#dc2626",
                "hr"                => "#0891b2",
                "manager"           => "#2563eb",
                "staff"             => "#64748b",
                "driver"            => "#16a34a",
                "dispatchofficer"   => "#2563eb",
                "outsource"         => "#d97706",
                "privatecompanyrep" => "#0891b2",
                "citymanager"       => "#374151",
                "agency"            => "#374151",
                _                   => "#64748b"
            };
    }
}
