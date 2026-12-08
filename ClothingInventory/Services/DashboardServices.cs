using ClothingInventory.Data;
using ClothingInventory.Models;

namespace ClothingInventory.Services
{
    public class DashboardService
    {
        private readonly DashboardRepository _repo = new DashboardRepository();

        public DashboardService()
        {
            new ProductRepository().Initialize();   // makes sure the tables exist
        }

        // days: 7 or 30
        public DashboardData Load(int days)
        {
            days = days <= 7 ? 7 : 30;
            return _repo.Load(DateTime.Today, days, InventoryService.LowStockLevel);
        }
    }
}