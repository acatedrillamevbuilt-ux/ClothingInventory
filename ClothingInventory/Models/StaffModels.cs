namespace ClothingInventory.Models
{
    public class StaffMember
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Role { get; set; } = "Staff";      // "Manager" or "Staff"
        public bool IsActive { get; set; } = true;

        public bool IsManager => Role == "Manager";
        public override string ToString() => Name;
    }

    public class ShiftInfo
    {
        public int Id { get; set; }
        public int StaffId { get; set; }
        public string StaffName { get; set; } = "";
        public DateTime StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public bool AutoClosed { get; set; }
        public string EndReason { get; set; } = "";

        public bool IsOpen => EndedAt == null;
    }

    // One line of the "recent shifts" table
    public class ShiftRow
    {
        public int ShiftId { get; set; }
        public string Staff { get; set; } = "";
        public string Started { get; set; } = "";
        public string Ended { get; set; } = "";
        public string Duration { get; set; } = "";
        public int Orders { get; set; }
        public int Items { get; set; }
        public decimal Revenue { get; set; }
    }

    // What happened during one shift (shown when someone clocks out)
    public class ShiftSummary
    {
        public string StaffName { get; set; } = "";
        public DateTime StartedAt { get; set; }
        public DateTime EndedAt { get; set; }
        public bool AutoClosed { get; set; }
        public string EndReason { get; set; } = "";
        public int Orders { get; set; }
        public int Items { get; set; }
        public decimal Revenue { get; set; }

        public TimeSpan Length => EndedAt - StartedAt;
    }

    // One line of the team table in Settings
    public class TeamRow
    {
        public int StaffId { get; set; }
        public string Name { get; set; } = "";
        public string Role { get; set; } = "";
        public string Status { get; set; } = "";
        public string Shift { get; set; } = "";
    }

    public static class ShiftFormat
    {
        public static string Length(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            if (t.TotalMinutes < 1) return "under 1m";
            if (t.TotalHours < 1) return $"{t.Minutes}m";
            return $"{(int)t.TotalHours}h {t.Minutes}m";
        }
    }
}