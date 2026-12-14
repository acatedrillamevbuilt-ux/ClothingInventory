using ClothingInventory.Data;
using ClothingInventory.Models;

namespace ClothingInventory.Services
{
    public class CartLine
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = "";
        public string Size { get; set; } = "";
        public string Color { get; set; } = "";
        public string ImagePath { get; set; } = "";
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }
        public int Available { get; set; }      // stock when last checked
        public string Note { get; set; } = "";  // shown on the row when something changed
        public decimal LineTotal => UnitPrice * Quantity;
    }

    public record ReceiptLine(string Item, string Details, int Quantity, decimal UnitPrice)
    {
        public decimal Total => UnitPrice * Quantity;
    }

    public class CheckoutResult
    {
        public bool Success { get; init; }
        public string OrderNo { get; init; } = "";
        public DateTime At { get; init; }
        public decimal Total { get; init; }
        public List<ReceiptLine> Lines { get; init; } = new();
        public List<LineProblem> Problems { get; init; } = new();
        public List<string> Notices { get; } = new();
    }

    // The shopping cart for this session (one cart per running app)
    public class CartService
    {
        public static CartService Instance { get; } = new CartService();

        private readonly List<CartLine> _lines = new();
        private readonly ShopRepository _repo = new ShopRepository();
        private readonly ShopService _shop = new ShopService();

        public event EventHandler? Changed;

        public IReadOnlyList<CartLine> Lines => _lines;
        public int ItemCount => _lines.Sum(l => l.Quantity);
        public decimal Total => _lines.Sum(l => l.LineTotal);
        public bool IsEmpty => _lines.Count == 0;

        private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

        // Adds to the cart (merging with a line already there), never beyond the stock
        public (int Added, string Message) Add(Product product, int quantity)
        {
            if (!product.IsActive || product.Quantity <= 0)
                return (0, "Sorry, this item isn't available.");

            var line = _lines.FirstOrDefault(l => l.ProductId == product.Id);
            int already = line?.Quantity ?? 0;
            int room = Math.Min(product.Quantity, InventoryService.MaxStock) - already;

            if (room <= 0)
                return (0, $"Your cart already has all {already} that are available.");

            int add = Math.Min(Math.Max(1, quantity), room);

            if (line == null)
            {
                line = new CartLine { ProductId = product.Id };
                _lines.Add(line);
            }

            line.Name = product.Name;
            line.Size = product.Size;
            line.Color = product.Color;
            line.ImagePath = product.ImagePath;
            line.UnitPrice = product.Price;
            line.Available = product.Quantity;
            line.Quantity = already + add;
            line.Note = "";

            RaiseChanged();

            return add < quantity
                ? (add, $"Only {product.Quantity} available, so {add} added. Your cart has {line.Quantity}.")
                : (add, $"Added {add} x {product.Name} to your cart.");
        }

        public void SetQuantity(int productId, int quantity)
        {
            var line = _lines.FirstOrDefault(l => l.ProductId == productId);
            if (line == null) return;

            int max = Math.Max(1, Math.Min(line.Available, InventoryService.MaxStock));
            line.Quantity = Math.Clamp(quantity, 1, max);
            line.Note = "";
            RaiseChanged();
        }

        public void Remove(int productId)
        {
            _lines.RemoveAll(l => l.ProductId == productId);
            RaiseChanged();
        }

        public void Clear()
        {
            _lines.Clear();
            RaiseChanged();
        }

        // Rechecks every line against the shop right now; returns what changed
        public List<string> Refresh()
        {
            var notices = new List<string>();
            if (_lines.Count == 0) return notices;

            var current = _repo.GetProducts(_lines.Select(l => l.ProductId));

            foreach (var line in _lines.ToList())
            {
                if (!current.TryGetValue(line.ProductId, out var p) || !p.IsActive || p.Quantity <= 0)
                {
                    _lines.Remove(line);
                    notices.Add($"{line.Name} is no longer available and was removed from your cart.");
                    continue;
                }

                line.Name = p.Name;
                line.Size = p.Size;
                line.Color = p.Color;
                line.ImagePath = p.ImagePath;
                line.Available = p.Quantity;
                line.Note = "";

                if (p.Price != line.UnitPrice)
                {
                    notices.Add($"The price of {line.Name} changed from {line.UnitPrice:C} to {p.Price:C}.");
                    line.Note = $"Price changed from {line.UnitPrice:C}";
                    line.UnitPrice = p.Price;
                }

                if (line.Quantity > p.Quantity)
                {
                    notices.Add($"Only {p.Quantity} of {line.Name} left, so the quantity was reduced.");
                    line.Quantity = p.Quantity;
                    line.Note = $"Only {p.Quantity} available";
                }
            }

            RaiseChanged();
            return notices;
        }

        // Buys everything in the cart. On success the cart is emptied; otherwise nothing is bought
        // and the cart is updated to show what changed.
        public CheckoutResult Checkout()
        {
            if (_lines.Count == 0) return new CheckoutResult();

            var snapshot = _lines.Select(l => new CartLine
            {
                ProductId = l.ProductId,
                Name = l.Name,
                Size = l.Size,
                Color = l.Color,
                ImagePath = l.ImagePath,
                UnitPrice = l.UnitPrice,
                Quantity = l.Quantity,
                Available = l.Available
            }).ToList();

            var result = _shop.Purchase(snapshot);

            if (result.Success)
            {
                _lines.Clear();
                RaiseChanged();
                return result;
            }

            foreach (var problem in result.Problems)
            {
                var line = _lines.FirstOrDefault(l => l.ProductId == problem.ProductId);
                if (line == null) continue;

                switch (problem.Issue)
                {
                    case LineIssue.NotAvailable:
                        _lines.Remove(line);
                        result.Notices.Add($"{line.Name} is no longer available and was removed from your cart.");
                        break;

                    case LineIssue.OutOfStock:
                        if (problem.CurrentStock <= 0)
                        {
                            _lines.Remove(line);
                            result.Notices.Add($"{line.Name} just sold out and was removed from your cart.");
                        }
                        else
                        {
                            line.Available = problem.CurrentStock;
                            line.Quantity = problem.CurrentStock;
                            line.Note = $"Only {problem.CurrentStock} available";
                            result.Notices.Add($"Only {problem.CurrentStock} of {line.Name} left, so the quantity was reduced.");
                        }
                        break;

                    case LineIssue.PriceChanged:
                        result.Notices.Add($"The price of {line.Name} changed from {line.UnitPrice:C} to {problem.CurrentPrice:C}.");
                        line.Note = $"Price changed from {line.UnitPrice:C}";
                        line.UnitPrice = problem.CurrentPrice;
                        line.Available = problem.CurrentStock;
                        break;
                }
            }

            RaiseChanged();
            return result;
        }
    }
}