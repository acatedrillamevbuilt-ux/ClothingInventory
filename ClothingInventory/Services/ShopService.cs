using ClothingInventory.Data;
using ClothingInventory.Models;

namespace ClothingInventory.Services
{
    public class ShopService
    {
        private readonly ShopRepository _repo = new ShopRepository();

        public ShopService()
        {
            new ProductRepository().Initialize();   // makes sure the tables exist
            ShopRepository.EnsureSchema();          // adds the order-number column once
        }

        // Buys one product right now, without using the cart
        public CheckoutResult BuyNow(Product product, int quantity)
        {
            if (quantity < 1 || quantity > InventoryService.MaxStock)
                throw new ArgumentOutOfRangeException(nameof(quantity));

            var line = new CartLine
            {
                ProductId = product.Id,
                Name = product.Name,
                Size = product.Size,
                Color = product.Color,
                ImagePath = product.ImagePath,
                UnitPrice = product.Price,
                Quantity = quantity,
                Available = product.Quantity
            };
            return Purchase(new List<CartLine> { line });
        }

        // Buys all lines or none of them
        public CheckoutResult Purchase(IReadOnlyList<CartLine> lines)
        {
            var outcome = _repo.Checkout(
                lines.Select(l => new PurchaseLine(l.ProductId, l.Quantity, l.UnitPrice)).ToList());

            if (!outcome.Success)
                return new CheckoutResult { Success = false, At = outcome.At, Problems = outcome.Problems };

            return new CheckoutResult
            {
                Success = true,
                OrderNo = outcome.OrderNo,
                At = outcome.At,
                Total = lines.Sum(l => l.LineTotal),
                Lines = lines.Select(l => new ReceiptLine(
                    l.Name, $"{l.Size}  \u00B7  {l.Color}", l.Quantity, l.UnitPrice)).ToList()
            };
        }
    }
}