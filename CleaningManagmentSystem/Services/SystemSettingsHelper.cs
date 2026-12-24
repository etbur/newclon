using System.Data;
using System.Globalization;
using Dapper;

namespace CleaningManagmentSystem.Services
{
    public sealed class SubmissionAndLandfillSettings
    {
        public int ReceiptClosingDayOfMonth { get; set; } = 25;
        public decimal LateSubmissionPenaltyPct { get; set; } = 0m;
        public decimal LateSubmissionPenaltyEtb { get; set; } = 0m;
        public decimal LandfillFeePerKg { get; set; } = 0.02m;
        public decimal LandfillPenaltyPct { get; set; } = 0m;
        public decimal LandfillPenaltyEtb { get; set; } = 0m;
    }

    public static class SystemSettingsHelper
    {
        private const string SettingsQuery = @"
            SELECT setting_key, setting_value
            FROM system_settings
            WHERE setting_key IN (
                'ReceiptClosingDayOfMonth',
                'LateSubmissionPenaltyPct',
                'LateSubmissionPenaltyEtb',
                'LandfillFeePerKg',
                'LandfillPenaltyPct',
                'LandfillPenaltyEtb'
            )";

        public static SubmissionAndLandfillSettings GetSubmissionAndLandfillSettings(IDbConnection conn)
        {
            var result = new SubmissionAndLandfillSettings();
            try
            {
                var rows = conn.Query<(string setting_key, string setting_value)>(SettingsQuery);
                ApplyRows(result, rows);
            }
            catch
            {
                // system_settings table may not exist yet; return defaults
            }
            return result;
        }

        public static async Task<SubmissionAndLandfillSettings> GetSubmissionAndLandfillSettingsAsync(IDbConnection conn)
        {
            var result = new SubmissionAndLandfillSettings();
            try
            {
                var rows = await conn.QueryAsync<(string setting_key, string setting_value)>(SettingsQuery);
                ApplyRows(result, rows);
            }
            catch
            {
                // system_settings table may not exist yet; return defaults
            }
            return result;
        }

        public static DateTime GetClosingDeadline(DateTime requestOrReceiptDate, int closingDayOfMonth)
        {
            var clampedDay = Math.Clamp(closingDayOfMonth, 1, 31);
            var cutoffThisMonth = Math.Min(clampedDay, DateTime.DaysInMonth(requestOrReceiptDate.Year, requestOrReceiptDate.Month));
            if (requestOrReceiptDate.Day <= cutoffThisMonth)
            {
                return new DateTime(requestOrReceiptDate.Year, requestOrReceiptDate.Month, cutoffThisMonth);
            }
            var nextMonth = requestOrReceiptDate.AddMonths(1);
            var cutoffNextMonth = Math.Min(clampedDay, DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month));
            return new DateTime(nextMonth.Year, nextMonth.Month, cutoffNextMonth);
        }

        public static bool IsLateSubmission(DateTime requestOrReceiptDate, DateTime submissionDate, int closingDayOfMonth)
        {
            var deadline = GetClosingDeadline(requestOrReceiptDate.Date, closingDayOfMonth);
            return submissionDate.Date > deadline;
        }

        public static bool IsLateSubmission(DateTime submissionDate, int closingDayOfMonth)
        {
            var clampedDay = Math.Clamp(closingDayOfMonth, 1, 31);
            var effectiveCutoff = Math.Min(clampedDay, DateTime.DaysInMonth(submissionDate.Year, submissionDate.Month));
            return submissionDate.Day > effectiveCutoff;
        }

        public static decimal ComputeLatePenalty(decimal grossAmount, SubmissionAndLandfillSettings settings)
        {
            if (grossAmount <= 0m) return settings.LateSubmissionPenaltyEtb;
            return Math.Round(grossAmount * (settings.LateSubmissionPenaltyPct / 100m), 2) + settings.LateSubmissionPenaltyEtb;
        }

        public static decimal ComputeLandfillPenalty(decimal landfillFee, SubmissionAndLandfillSettings settings)
        {
            if (landfillFee <= 0m) return settings.LandfillPenaltyEtb;
            return Math.Round(landfillFee * (settings.LandfillPenaltyPct / 100m), 2) + settings.LandfillPenaltyEtb;
        }

        private static void ApplyRows(
            SubmissionAndLandfillSettings target,
            IEnumerable<(string setting_key, string setting_value)> rows)
        {
            foreach (var (key, raw) in rows)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                switch (key)
                {
                    case "ReceiptClosingDayOfMonth" when int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var day):
                        target.ReceiptClosingDayOfMonth = Math.Clamp(day, 1, 31);
                        break;
                    case "LateSubmissionPenaltyPct" when TryParseDec(raw, out var latePct):
                        target.LateSubmissionPenaltyPct = Math.Clamp(latePct, 0m, 100m);
                        break;
                    case "LateSubmissionPenaltyEtb" when TryParseDec(raw, out var lateEtb):
                        target.LateSubmissionPenaltyEtb = Math.Max(0m, lateEtb);
                        break;
                    case "LandfillFeePerKg" when TryParseDec(raw, out var lfFee):
                        target.LandfillFeePerKg = Math.Max(0m, lfFee);
                        break;
                    case "LandfillPenaltyPct" when TryParseDec(raw, out var lfPct):
                        target.LandfillPenaltyPct = Math.Clamp(lfPct, 0m, 100m);
                        break;
                    case "LandfillPenaltyEtb" when TryParseDec(raw, out var lfEtb):
                        target.LandfillPenaltyEtb = Math.Max(0m, lfEtb);
                        break;
                }
            }
        }

        private static bool TryParseDec(string raw, out decimal value)
        {
            return decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out value)
                || decimal.TryParse(raw, out value);
        }

        private static volatile bool _escalationColumnsEnsured;
        private static readonly SemaphoreSlim _ensureLock = new(1, 1);

        public static async Task EnsureEscalationColumnsAsync(IDbConnection conn)
        {
            if (_escalationColumnsEnsured) return;
            await _ensureLock.WaitAsync();
            try
            {
                if (_escalationColumnsEnsured) return;
                var tables = new[] { "staff_receipts", "outsource_receipts", "transport_requests", "private_company_receipts" };
                var columns = new (string Name, string Def)[]
                {
                    ("mahberat_permission_letter", "VARCHAR(500) NULL"),
                    ("staff_escalated_by",         "VARCHAR(150) NULL"),
                    ("staff_escalated_at",         "DATETIME NULL"),
                    ("staff_escalation_notes",     "TEXT NULL"),
                    ("is_late_submission",         "TINYINT(1) NOT NULL DEFAULT 0")
                };

                foreach (var table in tables)
                {
                    foreach (var (colName, colDef) in columns)
                    {
                        try
                        {
                            var exists = await conn.ExecuteScalarAsync<int>(
                                @"SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
                                  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @T AND COLUMN_NAME = @C",
                                new { T = table, C = colName });
                            if (exists == 0)
                            {
                                await conn.ExecuteAsync($"ALTER TABLE `{table}` ADD COLUMN `{colName}` {colDef}");
                            }
                        }
                        catch
                        {
                            // Table may not exist in some environments; ignore
                        }
                    }
                }
                _escalationColumnsEnsured = true;
            }
            finally
            {
                _ensureLock.Release();
            }
        }
    }
}
