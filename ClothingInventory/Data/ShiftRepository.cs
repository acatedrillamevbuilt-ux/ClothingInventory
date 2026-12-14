using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using ClothingInventory.Models;

namespace ClothingInventory.Data
{
    public static class ShiftRules
    {
        // A shift left open longer than this is closed automatically (someone forgot to clock out)
        public const int MaxShiftHours = 14;
    }

    public enum ClockInOutcome { Started, AlreadyOnShift, OtherOnShift }

    public record ClockInResult(ClockInOutcome Outcome, ShiftInfo? Shift, string OtherName);

    public class ShiftRepository
    {
        private static SqlConnection Open()
        {
            StaffRepository.EnsureSchema();
            var conn = new SqlConnection(DbSettings.ConnectionString);
            conn.Open();
            return conn;
        }

        private static string Str(SqlDataReader r, string column)
        {
            int i = r.GetOrdinal(column);
            return r.IsDBNull(i) ? "" : r.GetString(i);
        }

        // Closes shifts that were never ended (a forgotten clock-out)
        private static void CloseStale(SqlConnection conn, SqlTransaction? tx)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"UPDATE dbo.Shifts
                                SET EndedAt = DATEADD(HOUR, @h, StartedAt), IsOpen = 0, AutoClosed = 1,
                                    EndReason = 'Closed automatically (no clock-out)'
                                WHERE IsOpen = 1 AND StartedAt < DATEADD(HOUR, -@h, SYSDATETIME());";
            cmd.Parameters.Add("@h", SqlDbType.Int).Value = ShiftRules.MaxShiftHours;
            cmd.ExecuteNonQuery();
        }

        // Whoever is clocked in right now, or null
        public ShiftInfo? Current()
        {
            using var conn = Open();
            CloseStale(conn, null);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT TOP 1 sh.Id, sh.StaffId, st.Name, sh.StartedAt
                                FROM dbo.Shifts sh
                                JOIN dbo.Staff st ON st.Id = sh.StaffId
                                WHERE sh.IsOpen = 1;";
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;

            return new ShiftInfo
            {
                Id = r.GetInt32(0),
                StaffId = r.GetInt32(1),
                StaffName = r.GetString(2),
                StartedAt = r.GetDateTime(3)
            };
        }

        // Starts a shift. If someone else is clocked in, it only goes ahead when handover is true.
        public ClockInResult ClockIn(int staffId, bool handover, string byName)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            CloseStale(conn, tx);

            ShiftInfo? open = null;
            using (var read = conn.CreateCommand())
            {
                read.Transaction = tx;
                read.CommandText = @"SELECT TOP 1 sh.Id, sh.StaffId, st.Name, sh.StartedAt
                                     FROM dbo.Shifts sh
                                     JOIN dbo.Staff st ON st.Id = sh.StaffId
                                     WHERE sh.IsOpen = 1;";
                using var r = read.ExecuteReader();
                if (r.Read())
                {
                    open = new ShiftInfo
                    {
                        Id = r.GetInt32(0),
                        StaffId = r.GetInt32(1),
                        StaffName = r.GetString(2),
                        StartedAt = r.GetDateTime(3)
                    };
                }
            }

            if (open != null)
            {
                if (open.StaffId == staffId)
                {
                    tx.Rollback();
                    return new ClockInResult(ClockInOutcome.AlreadyOnShift, open, open.StaffName);
                }

                if (!handover)
                {
                    tx.Rollback();
                    return new ClockInResult(ClockInOutcome.OtherOnShift, open, open.StaffName);
                }

                using var close = conn.CreateCommand();
                close.Transaction = tx;
                close.CommandText = @"UPDATE dbo.Shifts
                                      SET EndedAt = SYSDATETIME(), IsOpen = 0, EndReason = @why
                                      WHERE Id = @id AND IsOpen = 1;";
                close.Parameters.Add("@why", SqlDbType.NVarChar, 100).Value = $"Handed over to {byName}";
                close.Parameters.Add("@id", SqlDbType.Int).Value = open.Id;
                close.ExecuteNonQuery();
            }

            try
            {
                using var insert = conn.CreateCommand();
                insert.Transaction = tx;
                insert.CommandText = @"INSERT INTO dbo.Shifts (StaffId, StartedAt, IsOpen)
                                       OUTPUT INSERTED.Id, INSERTED.StartedAt
                                       VALUES (@staff, SYSDATETIME(), 1);";
                insert.Parameters.Add("@staff", SqlDbType.Int).Value = staffId;

                ShiftInfo shift;
                using (var r = insert.ExecuteReader())
                {
                    r.Read();
                    shift = new ShiftInfo
                    {
                        Id = r.GetInt32(0),
                        StaffId = staffId,
                        StaffName = byName,
                        StartedAt = r.GetDateTime(1)
                    };
                }

                tx.Commit();
                return new ClockInResult(ClockInOutcome.Started, shift, "");
            }
            catch (SqlException ex) when (ex.Number is 2601 or 2627)
            {
                // Someone else clocked in at the very same moment
                tx.Rollback();
                var other = Current();
                return new ClockInResult(ClockInOutcome.OtherOnShift, other, other?.StaffName ?? "Someone");
            }
        }

        // Ends a shift and returns what happened during it (null if it was already closed)
        public ShiftSummary? ClockOut(int shiftId, string reason)
        {
            using var conn = Open();

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"UPDATE dbo.Shifts
                                    SET EndedAt = SYSDATETIME(), IsOpen = 0, EndReason = @why
                                    WHERE Id = @id AND IsOpen = 1;";
                cmd.Parameters.Add("@why", SqlDbType.NVarChar, 100).Value = reason;
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = shiftId;
                if (cmd.ExecuteNonQuery() == 0) return null;
            }

            using var read = conn.CreateCommand();
            read.CommandText = @"
                SELECT st.Name, sh.StartedAt, ISNULL(sh.EndedAt, SYSDATETIME()), sh.AutoClosed, sh.EndReason,
                       ISNULL(a.Orders, 0), ISNULL(a.Items, 0), ISNULL(a.Revenue, 0)
                FROM dbo.Shifts sh
                JOIN dbo.Staff st ON st.Id = sh.StaffId
                OUTER APPLY (SELECT COUNT(DISTINCT ISNULL(OrderNo, CAST(Id AS NVARCHAR(12)))) AS Orders,
                                    SUM(Quantity) AS Items,
                                    SUM(Quantity * UnitPrice) AS Revenue
                             FROM dbo.Sales WHERE ShiftId = sh.Id) a
                WHERE sh.Id = @id;";
            read.Parameters.Add("@id", SqlDbType.Int).Value = shiftId;

            using var r = read.ExecuteReader();
            if (!r.Read()) return null;

            return new ShiftSummary
            {
                StaffName = r.GetString(0),
                StartedAt = r.GetDateTime(1),
                EndedAt = r.GetDateTime(2),
                AutoClosed = r.GetBoolean(3),
                EndReason = r.GetString(4),
                Orders = r.GetInt32(5),
                Items = r.GetInt32(6),
                Revenue = r.GetDecimal(7)
            };
        }

        // The latest shifts, newest first. staffId null means everyone's.
        public List<ShiftRow> Recent(int? staffId, int count)
        {
            var rows = new List<ShiftRow>();

            using var conn = Open();
            CloseStale(conn, null);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT TOP (@n) sh.Id, st.Name, sh.StartedAt, sh.EndedAt, sh.AutoClosed,
                       ISNULL(a.Orders, 0), ISNULL(a.Items, 0), ISNULL(a.Revenue, 0)
                FROM dbo.Shifts sh
                JOIN dbo.Staff st ON st.Id = sh.StaffId
                LEFT JOIN (SELECT ShiftId,
                                  COUNT(DISTINCT ISNULL(OrderNo, CAST(Id AS NVARCHAR(12)))) AS Orders,
                                  SUM(Quantity) AS Items,
                                  SUM(Quantity * UnitPrice) AS Revenue
                           FROM dbo.Sales
                           WHERE ShiftId IS NOT NULL
                           GROUP BY ShiftId) a ON a.ShiftId = sh.Id
                WHERE (@staff IS NULL OR sh.StaffId = @staff)
                ORDER BY sh.StartedAt DESC;";
            cmd.Parameters.Add("@n", SqlDbType.Int).Value = count;
            cmd.Parameters.Add("@staff", SqlDbType.Int).Value = (object?)staffId ?? DBNull.Value;

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                DateTime started = r.GetDateTime(2);
                DateTime? ended = r.IsDBNull(3) ? null : r.GetDateTime(3);
                bool auto = r.GetBoolean(4);

                string endText = ended == null
                    ? "On shift now"
                    : (ended.Value.Date == started.Date
                        ? ended.Value.ToString("HH:mm")
                        : ended.Value.ToString("d MMM HH:mm")) + (auto ? " (auto)" : "");

                rows.Add(new ShiftRow
                {
                    ShiftId = r.GetInt32(0),
                    Staff = r.GetString(1),
                    Started = started.ToString("ddd d MMM, HH:mm"),
                    Ended = endText,
                    Duration = ShiftFormat.Length((ended ?? DateTime.Now) - started),
                    Orders = r.GetInt32(5),
                    Items = r.GetInt32(6),
                    Revenue = r.GetDecimal(7)
                });
            }

            return rows;
        }

        // Sales newest first, with the person who was on shift. Pass a date for one day, or null for all.
        public List<SaleRecord> GetSales(DateTime? day)
        {
            var results = new List<SaleRecord>();

            DateTime trackingStart = DateTime.MinValue;
            if (DateTime.TryParse(SettingsStore.Get("ShiftTrackingStart"), CultureInfo.InvariantCulture,
                                  DateTimeStyles.None, out var parsed))
                trackingStart = parsed;

            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT s.Id, s.SoldAt, p.Name, p.Size, p.Color,
                       s.Quantity, s.UnitPrice, s.Quantity * s.UnitPrice AS Total, s.OrderNo,
                       CASE WHEN s.ShiftId IS NOT NULL THEN st.Name
                            WHEN s.SoldAt < @start THEN 'Before shift tracking'
                            ELSE 'Unattributed' END AS StaffName
                FROM dbo.Sales s
                JOIN dbo.Products p ON p.Id = s.ProductId
                LEFT JOIN dbo.Shifts sh ON sh.Id = s.ShiftId
                LEFT JOIN dbo.Staff st ON st.Id = sh.StaffId
                WHERE @day IS NULL OR CAST(s.SoldAt AS date) = @day
                ORDER BY s.SoldAt DESC, s.Id DESC;";
            cmd.Parameters.Add("@day", SqlDbType.Date).Value =
                day.HasValue ? (object)day.Value.Date : DBNull.Value;
            cmd.Parameters.Add("@start", SqlDbType.DateTime2).Value = trackingStart;

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                results.Add(new SaleRecord
                {
                    SaleId = r.GetInt32(r.GetOrdinal("Id")),
                    SoldAt = r.GetDateTime(r.GetOrdinal("SoldAt")).ToString("yyyy-MM-dd HH:mm:ss"),
                    Item = Str(r, "Name"),
                    Size = Str(r, "Size"),
                    Color = Str(r, "Color"),
                    Quantity = r.GetInt32(r.GetOrdinal("Quantity")),
                    UnitPrice = r.GetDecimal(r.GetOrdinal("UnitPrice")),
                    Total = r.GetDecimal(r.GetOrdinal("Total")),
                    Order = Str(r, "OrderNo"),
                    Staff = Str(r, "StaffName")
                });
            }

            return results;
        }
    }
}