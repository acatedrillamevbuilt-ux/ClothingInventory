using System.ComponentModel;

namespace ClothingInventory.Models
{
    public class Product
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Category { get; set; } = "";
        public string Size { get; set; } = "";
        public string Color { get; set; } = "";
        public string Location { get; set; } = "";
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public string ImagePath { get; set; } = "";   // file name inside the images folder
        public bool IsActive { get; set; } = true;     // false = delisted

        // When things last changed (hidden from the tables; used for the New / Restocked chips)
        [Browsable(false)] public DateTime? CreatedAt { get; set; }
        [Browsable(false)] public DateTime? RestockedAt { get; set; }
        [Browsable(false)] public int LastRestockQty { get; set; }

        public override string ToString() => $"{Name} - Size {Size}, {Color}";
    }
}