using System.Data;
using Microsoft.Data.SqlClient;
using ClothingInventory.Models;

namespace ClothingInventory.Data
{
    public enum LineIssue { NotAvailable, OutOfStock, PriceChanged }

    public record PurchaseLine(int ProductId, int Quantity, decimal SeenPrice);
    public record LineProblem(int ProductId, LineIssue Issue, decimal CurrentPrice, int CurrentStock);
    public record CheckoutOutcome(bool Success, string OrderNo, DateTime At, List<LineProblem> Problems);

    public class ShopRepository
    {
        private static readonly object Gate = new();
        private static bool _schemaReady;

        private static SqlConnection Open()
        {
            var conn = new SqlConnection(DbSettings.ConnectionString);
            conn.Open();
            return conn;
        }

        // Adds the order-number, shift and staff tables/columns the first time (safe to run every launch)
        public static void EnsureSchema()
        {
            lock (Gate)
            {
                if (_schemaReady) return;
                StaffRepository.EnsureSchema();
                _schemaReady = true;
            }
        }

        private static string Str(SqlDataReader r, string column)
        {
            int i = r.GetOrdinal(column);
            return r.IsDBNull(i) ? "" : r.GetString(i);
        }

        private static Product ReadProduct(SqlDataReader r) => new Product
        {
            Id = r.GetInt32(r.GetOrdinal("Id")),
            Name = Str(r, "Name"),
            Category = Str(r, "Category"),
            Size = Str(r, "Size"),
            Color = Str(r, "Color"),
            Location = Str(r, "Location"),
            Price = r.GetDecimal(r.GetOrdinal("Price")),
            Quantity = r.GetInt32(r.GetOrdinal("Quantity")),
            ImagePath = Str(r, "ImagePath"),
            IsActive = r.GetBoolean(r.GetOrdinal("IsActive"))
        };

        // The current data for the given products (used to recheck the cart)
        public Dictionary<int, Product> GetProducts(IEnumerable<int> ids)
        {
            var list = ids.Distinct().ToList();
            var result = new Dictionary<int, Product>();
            if (list.Count == 0) return result;

            using var conn = Open();
            using var cmd = conn.CreateCommand();

            var names = list.Select((id, i) => "@p" + i).ToList();
            cmd.CommandText = $"SELECT * FROM dbo.Products WHERE Id IN ({string.Join(",", names)});";
            for (int i = 0; i < list.Count; i++)
                cmd.Parameters.Add(names[i], SqlDbType.Int).Value = list[i];

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var p = ReadProduct(r);
                result[p.Id] = p;
            }
            return result;
        }

        // Buys every line or none of them, in ONE transaction.
        // The product rows stay locked while we check them, so two buyers can't take the same last item.
        public CheckoutOutcome Checkout(IReadOnlyList<PurchaseLine> lines)
        {
            DateTime at = DateTime.Now;
            at = new DateTime(at.Ticks - at.Ticks % TimeSpan.TicksPerSecond);

            using var conn = Open();
            using var tx = conn.BeginTransaction();

            // Lock and read each product, always in id order (prevents deadlocks)
            var state = new Dictionary<int, (decimal Price, int Stock, bool Active)>();
            foreach (int id in lines.Select(l => l.ProductId).Distinct().OrderBy(i => i))
            {
                using var read = conn.CreateCommand();
                read.Transaction = tx;
                read.CommandText = @"SELECT Price, Quantity, IsActive
                                     FROM dbo.Products WITH (UPDLOCK, ROWLOCK)
                                     WHERE Id = @id;";
                read.Parameters.Add("@id", SqlDbType.Int).Value = id;

                using var r = read.ExecuteReader();
                if (r.Read()) state[id] = (r.GetDecimal(0), r.GetInt32(1), r.GetBoolean(2));
            }

            // Check every line before changing anything
            var wanted = lines.GroupBy(l => l.ProductId)
                              .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
            var problems = new List<LineProblem>();

            foreach (var line in lines)
            {
                if (!state.TryGetValue(line.ProductId, out var s) || !s.Active)
                    problems.Add(new LineProblem(line.ProductId, LineIssue.NotAvailable, 0, 0));
                else if (s.Stock <= 0 || s.Stock < wanted[line.ProductId])
                    problems.Add(new LineProblem(line.ProductId, LineIssue.OutOfStock, s.Price, s.Stock));
                else if (s.Price != line.SeenPrice)
                    problems.Add(new LineProblem(line.ProductId, LineIssue.PriceChanged, s.Price, s.Stock));
            }

            if (problems.Count > 0)
            {
                tx.Rollback();
                return new CheckoutOutcome(false, "", at, problems);
            }

            // Whoever is clocked in on the till right now is credited with this sale
            int? shiftId = null;
            using (var current = conn.CreateCommand())
            {
                current.Transaction = tx;
                current.CommandText = @"SELECT TOP 1 Id FROM dbo.Shifts
                                        WHERE IsOpen = 1 AND StartedAt >= DATEADD(HOUR, -@h, SYSDATETIME());";
                current.Parameters.Add("@h", SqlDbType.Int).Value = ShiftRules.MaxShiftHours;

                object? found = current.ExecuteScalar();
                if (found != null && found != DBNull.Value) shiftId = (int)found;
            }

            // Everything is fine: take the stock and record the sales
            var saleIds = new List<int>();
            foreach (var line in lines)
            {
                using (var update = conn.CreateCommand())
                {
                    update.Transaction = tx;
                    update.CommandText = "UPDATE dbo.Products SET Quantity = Quantity - @q WHERE Id = @id;";
                    update.Parameters.Add("@q", SqlDbType.Int).Value = line.Quantity;
                    update.Parameters.Add("@id", SqlDbType.Int).Value = line.ProductId;
                    update.ExecuteNonQuery();
                }

                using (var insert = conn.CreateCommand())
                {
                    insert.Transaction = tx;
                    insert.CommandText = @"INSERT INTO dbo.Sales (ProductId, Quantity, UnitPrice, SoldAt, ShiftId)
                                           OUTPUT INSERTED.Id
                                           VALUES (@id, @q, @price, @at, @shift);";
                    insert.Parameters.Add("@id", SqlDbType.Int).Value = line.ProductId;
                    insert.Parameters.Add("@q", SqlDbType.Int).Value = line.Quantity;

                    var price = insert.Parameters.Add("@price", SqlDbType.Decimal);
                    price.Precision = 10;
                    price.Scale = 2;
                    price.Value = state[line.ProductId].Price;

                    insert.Parameters.Add("@at", SqlDbType.DateTime2).Value = at;
                    insert.Parameters.Add("@shift", SqlDbType.Int).Value = (object?)shiftId ?? DBNull.Value;
                    saleIds.Add((int)insert.ExecuteScalar()!);
                }
            }

            // One order number for everything bought together
            string orderNo = $"{at:yyMMdd}-{saleIds.Min()}";
            foreach (int saleId in saleIds)
            {
                using var tag = conn.CreateCommand();
                tag.Transaction = tx;
                tag.CommandText = "UPDATE dbo.Sales SET OrderNo = @o WHERE Id = @id;";
                tag.Parameters.Add("@o", SqlDbType.NVarChar, 24).Value = orderNo;
                tag.Parameters.Add("@id", SqlDbType.Int).Value = saleId;
                tag.ExecuteNonQuery();
            }

            tx.Commit();
            return new CheckoutOutcome(true, orderNo, at, new List<LineProblem>());
        }
    }
}