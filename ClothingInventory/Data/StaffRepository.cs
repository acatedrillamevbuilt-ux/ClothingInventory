using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using ClothingInventory.Models;

namespace ClothingInventory.Data
{
    public record StaffAuth(string Hash, int Failed, DateTime? LockedUntilUtc, bool Active);

    public class StaffRepository
    {
        private static readonly object Gate = new();
        private static bool _ready;

        private static void Run(SqlConnection conn, string sql)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }

        // Creates the staff and shift tables (and links Sales to shifts) the first time. Safe to call often.
        public static void EnsureSchema()
        {
            if (_ready) return;

            lock (Gate)
            {
                if (_ready) return;

                new ProductRepository().Initialize();   // the Products and Sales tables must exist first

                using var conn = new SqlConnection(DbSettings.ConnectionString);
                conn.Open();

                Run(conn, @"
                    IF OBJECT_ID('dbo.Staff', 'U') IS NULL
                    CREATE TABLE dbo.Staff (
                        Id INT IDENTITY(1,1) PRIMARY KEY,
                        Name NVARCHAR(60) NOT NULL,
                        Role NVARCHAR(20) NOT NULL DEFAULT 'Staff',
                        PinHash NVARCHAR(200) NOT NULL,
                        IsActive BIT NOT NULL DEFAULT 1,
                        FailedAttempts INT NOT NULL DEFAULT 0,
                        LockedUntil DATETIME2(0) NULL,
                        CreatedAt DATETIME2(0) NOT NULL DEFAULT SYSDATETIME()
                    );");

                Run(conn, @"
                    IF NOT EXISTS (SELECT 1 FROM sys.indexes
                                   WHERE name = 'UX_Staff_Name' AND object_id = OBJECT_ID('dbo.Staff'))
                    CREATE UNIQUE INDEX UX_Staff_Name ON dbo.Staff (Name);");

                Run(conn, @"
                    IF OBJECT_ID('dbo.Shifts', 'U') IS NULL
                    CREATE TABLE dbo.Shifts (
                        Id INT IDENTITY(1,1) PRIMARY KEY,
                        StaffId INT NOT NULL REFERENCES dbo.Staff(Id),
                        StartedAt DATETIME2(0) NOT NULL,
                        EndedAt DATETIME2(0) NULL,
                        IsOpen BIT NOT NULL DEFAULT 1,
                        AutoClosed BIT NOT NULL DEFAULT 0,
                        EndReason NVARCHAR(100) NOT NULL DEFAULT ''
                    );");

                // The database itself refuses a second open shift, even from another PC
                Run(conn, @"
                    IF NOT EXISTS (SELECT 1 FROM sys.indexes
                                   WHERE name = 'UX_Shifts_OneOpen' AND object_id = OBJECT_ID('dbo.Shifts'))
                    CREATE UNIQUE INDEX UX_Shifts_OneOpen ON dbo.Shifts (IsOpen) WHERE IsOpen = 1;");

                Run(conn, "IF COL_LENGTH('dbo.Sales', 'OrderNo') IS NULL ALTER TABLE dbo.Sales ADD OrderNo NVARCHAR(24) NULL;");
                Run(conn, "IF COL_LENGTH('dbo.Sales', 'ShiftId') IS NULL ALTER TABLE dbo.Sales ADD ShiftId INT NULL;");
                Run(conn, @"
                    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Sales_Shifts')
                    ALTER TABLE dbo.Sales ADD CONSTRAINT FK_Sales_Shifts
                        FOREIGN KEY (ShiftId) REFERENCES dbo.Shifts (Id);");

                // Remember when shift tracking began, so older sales can be labelled correctly
                if (SettingsStore.Get("ShiftTrackingStart") == null)
                    SettingsStore.Set("ShiftTrackingStart",
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));

                _ready = true;
            }
        }

        private static SqlConnection Open()
        {
            EnsureSchema();
            var conn = new SqlConnection(DbSettings.ConnectionString);
            conn.Open();
            return conn;
        }

        private static StaffMember ReadMember(SqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            Name = r.GetString(1),
            Role = r.GetString(2),
            IsActive = r.GetBoolean(3)
        };

        public int Count()
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM dbo.Staff;";
            return (int)cmd.ExecuteScalar()!;
        }

        public int ActiveManagerCount(int? exceptId = null)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT COUNT(*) FROM dbo.Staff
                                WHERE Role = 'Manager' AND IsActive = 1
                                  AND (@except IS NULL OR Id <> @except);";
            cmd.Parameters.Add("@except", SqlDbType.Int).Value = (object?)exceptId ?? DBNull.Value;
            return (int)cmd.ExecuteScalar()!;
        }

        public List<StaffMember> GetAll(bool activeOnly)
        {
            var list = new List<StaffMember>();

            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT Id, Name, Role, IsActive FROM dbo.Staff
                                WHERE (@active = 0 OR IsActive = 1)
                                ORDER BY IsActive DESC, Name;";
            cmd.Parameters.Add("@active", SqlDbType.Int).Value = activeOnly ? 1 : 0;

            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(ReadMember(r));
            return list;
        }

        public StaffMember? Get(int id)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, Name, Role, IsActive FROM dbo.Staff WHERE Id = @id;";
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;

            using var r = cmd.ExecuteReader();
            return r.Read() ? ReadMember(r) : null;
        }

        public StaffAuth? GetAuth(int id)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT PinHash, FailedAttempts, LockedUntil, IsActive FROM dbo.Staff WHERE Id = @id;";
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;

            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;

            DateTime? until = r.IsDBNull(2) ? null : DateTime.SpecifyKind(r.GetDateTime(2), DateTimeKind.Utc);
            return new StaffAuth(r.GetString(0), r.GetInt32(1), until, r.GetBoolean(3));
        }

        public bool NameExists(string name, int? exceptId = null)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM dbo.Staff WHERE Name = @n AND (@except IS NULL OR Id <> @except);";
            cmd.Parameters.Add("@n", SqlDbType.NVarChar, 60).Value = name;
            cmd.Parameters.Add("@except", SqlDbType.Int).Value = (object?)exceptId ?? DBNull.Value;
            return (int)cmd.ExecuteScalar()! > 0;
        }

        public int Add(string name, string role, string hash)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO dbo.Staff (Name, Role, PinHash) OUTPUT INSERTED.Id VALUES (@n, @r, @h);";
            cmd.Parameters.Add("@n", SqlDbType.NVarChar, 60).Value = name;
            cmd.Parameters.Add("@r", SqlDbType.NVarChar, 20).Value = role;
            cmd.Parameters.Add("@h", SqlDbType.NVarChar, 200).Value = hash;
            return (int)cmd.ExecuteScalar()!;
        }

        public bool Update(int id, string name, string role)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.Staff SET Name = @n, Role = @r WHERE Id = @id;";
            cmd.Parameters.Add("@n", SqlDbType.NVarChar, 60).Value = name;
            cmd.Parameters.Add("@r", SqlDbType.NVarChar, 20).Value = role;
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            return cmd.ExecuteNonQuery() > 0;
        }

        public void SetPin(int id, string hash)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.Staff SET PinHash = @h, FailedAttempts = 0, LockedUntil = NULL WHERE Id = @id;";
            cmd.Parameters.Add("@h", SqlDbType.NVarChar, 200).Value = hash;
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            cmd.ExecuteNonQuery();
        }

        // Deactivating also ends that person's open shift
        public void SetActive(int id, bool active)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "UPDATE dbo.Staff SET IsActive = @a WHERE Id = @id;";
                cmd.Parameters.Add("@a", SqlDbType.Bit).Value = active;
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
                cmd.ExecuteNonQuery();
            }

            if (!active)
            {
                using var close = conn.CreateCommand();
                close.Transaction = tx;
                close.CommandText = @"UPDATE dbo.Shifts
                                      SET EndedAt = SYSDATETIME(), IsOpen = 0, EndReason = 'Account deactivated'
                                      WHERE StaffId = @id AND IsOpen = 1;";
                close.Parameters.Add("@id", SqlDbType.Int).Value = id;
                close.ExecuteNonQuery();
            }

            tx.Commit();
        }

        public void RecordFailure(int id, int failures, DateTime? lockedUntilUtc)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.Staff SET FailedAttempts = @f, LockedUntil = @until WHERE Id = @id;";
            cmd.Parameters.Add("@f", SqlDbType.Int).Value = failures;
            cmd.Parameters.Add("@until", SqlDbType.DateTime2).Value = (object?)lockedUntilUtc ?? DBNull.Value;
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            cmd.ExecuteNonQuery();
        }

        public void ResetFailures(int id)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE dbo.Staff SET FailedAttempts = 0, LockedUntil = NULL WHERE Id = @id;";
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            cmd.ExecuteNonQuery();
        }
    }
}