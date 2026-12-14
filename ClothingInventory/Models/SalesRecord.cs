namespace ClothingInventory.Models
{
    public class SaleRecord
    {
        public int SaleId { get; set; }
        public string SoldAt { get; set; } = "";
        public string Item { get; set; } = "";
        public string Size { get; set; } = "";
        public string Color { get; set; } = "";
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Total { get; set; }
        public string Order { get; set; } = "";   // groups the items bought together
        public string Staff { get; set; } = "";   // who was on shift when it was sold
    }
}