using ClothingInventory.Models;

namespace ClothingInventory.Services
{
    // Decides which small chips a product gets
    public static class ProductBadges
    {
        private static bool Within(DateTime? when, int days)
        {
            if (when is not DateTime t) return false;

            var age = DateTime.Now - t;
            return age.TotalMinutes >= -5 && age.TotalDays <= days;   // a few minutes of clock slack
        }

        public static bool IsNew(Product p) =>
            p.IsActive && Within(p.CreatedAt, InventoryService.NewForDays);

        public static bool IsRestocked(Product p) =>
            p.IsActive && Within(p.RestockedAt, InventoryService.RestockedForDays);

        public static string Ago(DateTime when)
        {
            var span = DateTime.Now - when;

            if (span.TotalMinutes < 1) return "just now";
            if (span.TotalHours < 1) return $"{(int)span.TotalMinutes} min ago";

            if (span.TotalDays < 1)
            {
                int hours = (int)span.TotalHours;
                return $"{hours} hour{(hours == 1 ? "" : "s")} ago";
            }

            int days = (int)span.TotalDays;
            return days == 1 ? "yesterday" : $"{days} days ago";
        }

        // The tooltip text
        public static string Describe(Product p)
        {
            var lines = new List<string>();

            if (IsNew(p))
                lines.Add($"New: added {Ago(p.CreatedAt!.Value)}");
            if (IsRestocked(p))
                lines.Add($"Restocked +{p.LastRestockQty:N0}: {Ago(p.RestockedAt!.Value)}");

            return string.Join("\n", lines);
        }
    }
}