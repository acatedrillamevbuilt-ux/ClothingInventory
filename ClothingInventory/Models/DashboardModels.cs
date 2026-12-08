namespace ClothingInventory.Models
{
    public record DayTotal(DateTime Day, decimal Revenue, int Units);
    public record CategoryTotal(string Category, decimal Revenue, int Units);
    public record TopSeller(int ProductId, string Name, string Size, string Color,
                            string ImagePath, int Units, decimal Revenue);

    public class DashboardData
    {
        public int Days { get; set; }

        public decimal TodayRevenue { get; set; }
        public decimal YesterdayRevenue { get; set; }
        public int TodaySales { get; set; }
        public int YesterdaySales { get; set; }
        public int TodayUnits { get; set; }
        public int YesterdayUnits { get; set; }

        public int LowStockCount { get; set; }
        public int OutOfStockCount { get; set; }
        public decimal StockValue { get; set; }
        public int ActiveItems { get; set; }

        public List<DayTotal> Daily { get; } = new();
        public List<CategoryTotal> Categories { get; } = new();
        public List<TopSeller> TopSellers { get; } = new();
        public List<Product> RestockList { get; } = new();
        public List<SaleRecord> RecentSales { get; } = new();
    }
}