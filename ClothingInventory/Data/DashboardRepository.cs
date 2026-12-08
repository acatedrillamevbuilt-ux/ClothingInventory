using System.Data;
using Microsoft.Data.SqlClient;
using ClothingInventory.Models;

namespace ClothingInventory.Data
{
    // All the read-only queries behind the dashboard
    public class DashboardRepository
    {
        public DashboardData Load(DateTime today, int days, int lowLevel)
        {
            today = today.Date;
            DateTime from = today.AddDays(-(days - 1));
            var data = new DashboardData { Days = days };

            using var conn = new SqlConnection(DbSettings.ConnectionString);
            conn.Open();

            ReadSummary(conn, data, today);
            ReadStock(conn, data, lowLevel);
            ReadDaily(conn, data, from, days);
            ReadCategories(conn, data, from);
            ReadTopSellers(conn, data, from);
            ReadRestock(conn, data, lowLevel);
            ReadRecent(conn, data);

            return data;
        }

        private static SqlCommand Cmd(SqlConnection conn, string sql)
        {
            var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            return cmd;
        }

        private static string Str(SqlDataReader r, string column)
        {
            int i = r.GetOrdinal(column);
            return r.IsDBNull(i) ? "" : r.GetString(i);
        }

        // Today versus yesterday
        private static void ReadSummary(SqlConnection conn, DashboardData data, DateTime today)
        {
            using var cmd = Cmd(conn, @"
                SELECT
                  ISNULL(SUM(CASE WHEN CAST(SoldAt AS date) = @today THEN Quantity * UnitPrice END), 0),
                  COUNT(CASE WHEN CAST(SoldAt AS date) = @today THEN 1 END),
                  ISNULL(SUM(CASE WHEN CAST(SoldAt AS date) = @today THEN Quantity END), 0),
                  ISNULL(SUM(CASE WHEN CAST(SoldAt AS date) = @yday THEN Quantity * UnitPrice END), 0),
                  COUNT(CASE WHEN CAST(SoldAt AS date) = @yday THEN 1 END),
                  ISNULL(SUM(CASE WHEN CAST(SoldAt AS date) = @yday THEN Quantity END), 0)
                FROM dbo.Sales
                WHERE SoldAt >= @yday;");
            cmd.Parameters.Add("@today", SqlDbType.Date).Value = today;
            cmd.Parameters.Add("@yday", SqlDbType.Date).Value = today.AddDays(-1);

            using var r = cmd.ExecuteReader();
            if (!r.Read()) return;

            data.TodayRevenue = r.GetDecimal(0);
            data.TodaySales = r.GetInt32(1);
            data.TodayUnits = r.GetInt32(2);
            data.YesterdayRevenue = r.GetDecimal(3);
            data.YesterdaySales = r.GetInt32(4);
            data.YesterdayUnits = r.GetInt32(5);
        }

        // Low stock, out of stock and the value of what is on the shelves (listed items only)
        private static void ReadStock(SqlConnection conn, DashboardData data, int lowLevel)
        {
            using var cmd = Cmd(conn, @"
                SELECT
                  COUNT(CASE WHEN Quantity > 0 AND Quantity <= @low THEN 1 END),
                  COUNT(CASE WHEN Quantity <= 0 THEN 1 END),
                  ISNULL(SUM(CAST(Quantity AS decimal(18,2)) * Price), 0),
                  COUNT(*)
                FROM dbo.Products
                WHERE IsActive = 1;");
            cmd.Parameters.Add("@low", SqlDbType.Int).Value = lowLevel;

            using var r = cmd.ExecuteReader();
            if (!r.Read()) return;

            data.LowStockCount = r.GetInt32(0);
            data.OutOfStockCount = r.GetInt32(1);
            data.StockValue = r.GetDecimal(2);
            data.ActiveItems = r.GetInt32(3);
        }

        // One entry per day in the range, including days with no sales
        private static void ReadDaily(SqlConnection conn, DashboardData data, DateTime from, int days)
        {
            var totals = new Dictionary<DateTime, (decimal Revenue, int Units)>();

            using (var cmd = Cmd(conn, @"
                SELECT CAST(SoldAt AS date), SUM(Quantity * UnitPrice), SUM(Quantity)
                FROM dbo.Sales
                WHERE SoldAt >= @from
                GROUP BY CAST(SoldAt AS date);"))
            {
                cmd.Parameters.Add("@from", SqlDbType.Date).Value = from;
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    totals[r.GetDateTime(0).Date] = (r.GetDecimal(1), r.GetInt32(2));
            }

            for (int i = 0; i < days; i++)
            {
                DateTime day = from.AddDays(i);
                totals.TryGetValue(day, out var t);
                data.Daily.Add(new DayTotal(day, t.Revenue, t.Units));
            }
        }

        private static void ReadCategories(SqlConnection conn, DashboardData data, DateTime from)
        {
            using var cmd = Cmd(conn, @"
                SELECT p.Category, SUM(s.Quantity * s.UnitPrice) AS Revenue, SUM(s.Quantity) AS Units
                FROM dbo.Sales s
                JOIN dbo.Products p ON p.Id = s.ProductId
                WHERE s.SoldAt >= @from
                GROUP BY p.Category
                ORDER BY Revenue DESC;");
            cmd.Parameters.Add("@from", SqlDbType.Date).Value = from;

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                string name = Str(r, "Category");
                data.Categories.Add(new CategoryTotal(
                    name == "" ? "Uncategorised" : name, r.GetDecimal(1), r.GetInt32(2)));
            }
        }

        private static void ReadTopSellers(SqlConnection conn, DashboardData data, DateTime from)
        {
            using var cmd = Cmd(conn, @"
                SELECT TOP 5 p.Id, p.Name, p.Size, p.Color, p.ImagePath,
                       SUM(s.Quantity) AS Units, SUM(s.Quantity * s.UnitPrice) AS Revenue
                FROM dbo.Sales s
                JOIN dbo.Products p ON p.Id = s.ProductId
                WHERE s.SoldAt >= @from
                GROUP BY p.Id, p.Name, p.Size, p.Color, p.ImagePath
                ORDER BY Units DESC, Revenue DESC;");
            cmd.Parameters.Add("@from", SqlDbType.Date).Value = from;

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                data.TopSellers.Add(new TopSeller(
                    r.GetInt32(0), Str(r, "Name"), Str(r, "Size"), Str(r, "Color"),
                    Str(r, "ImagePath"), r.GetInt32(5), r.GetDecimal(6)));
            }
        }

        // The five listed items with the least stock
        private static void ReadRestock(SqlConnection conn, DashboardData data, int lowLevel)
        {
            using var cmd = Cmd(conn, @"
                SELECT TOP (@n) Id, Name, Size, Color, Location, Quantity, ImagePath
                FROM dbo.Products
                WHERE IsActive = 1 AND Quantity <= @low
                ORDER BY Quantity, Name;");
            cmd.Parameters.Add("@n", SqlDbType.Int).Value = 5;
            cmd.Parameters.Add("@low", SqlDbType.Int).Value = lowLevel;

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                data.RestockList.Add(new Product
                {
                    Id = r.GetInt32(0),
                    Name = Str(r, "Name"),
                    Size = Str(r, "Size"),
                    Color = Str(r, "Color"),
                    Location = Str(r, "Location"),
                    Quantity = r.GetInt32(5),
                    ImagePath = Str(r, "ImagePath")
                });
            }
        }

        private static void ReadRecent(SqlConnection conn, DashboardData data)
        {
            using var cmd = Cmd(conn, @"
                SELECT TOP (@n) s.Id, s.SoldAt, p.Name, p.Size, p.Color,
                       s.Quantity, s.UnitPrice, s.Quantity * s.UnitPrice AS Total
                FROM dbo.Sales s
                JOIN dbo.Products p ON p.Id = s.ProductId
                ORDER BY s.SoldAt DESC, s.Id DESC;");
            cmd.Parameters.Add("@n", SqlDbType.Int).Value = 5;

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                data.RecentSales.Add(new SaleRecord
                {
                    SaleId = r.GetInt32(0),
                    SoldAt = r.GetDateTime(1).ToString("yyyy-MM-dd HH:mm:ss"),
                    Item = Str(r, "Name"),
                    Size = Str(r, "Size"),
                    Color = Str(r, "Color"),
                    Quantity = r.GetInt32(5),
                    UnitPrice = r.GetDecimal(6),
                    Total = r.GetDecimal(7)
                });
            }
        }
    }
}