using Microsoft.Data.SqlClient;
using ClothingInventory.Data;
using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    // The window a customer sees when they click a product
    public class ProductDialog : Form
    {
        private static readonly Font PriceFont = new("Segoe UI Semibold", 22F);

        private readonly ShopService _shop = new ShopService();
        private readonly InventoryService _inventory = new InventoryService();
        private readonly Product _product;

        private readonly PhotoBox photo = new() { Name = "photo" };
        private readonly Label lblName = new() { Name = "lblName", AutoSize = false };
        private readonly Label lblMeta = new() { Name = "lblMeta", AutoSize = false };
        private readonly Label lblLocation = new() { Name = "lblLocation", AutoSize = false };
        private readonly Label lblPrice = new() { Name = "lblPrice", AutoSize = false };
        private readonly Label lblStock = new() { Name = "lblStock", AutoSize = false };
        private readonly NumericUpDown nudQty = new() { Name = "nudQty", Minimum = 1, Maximum = 1, Value = 1 };
        private readonly Button btnAddCart = new() { Name = "btnAddCart", Text = "Add to cart" };
        private readonly Button btnBuy = new() { Name = "btnBuy", Text = "Buy now" };
        private readonly Button btnClose = new() { Name = "btnClose", Text = "Close" };

        // Read by the shop window after this one closes
        public string Message = "";
        public bool IsError;
        public bool Changed;

        public ProductDialog(Product product)
        {
            _product = Copy(product);

            Text = product.Name;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(780, 372);

            Controls.AddRange(new Control[]
            {
                photo, lblName, lblMeta, lblLocation, lblPrice, lblStock, btnAddCart, btnBuy, btnClose
            });
            Theme.Apply(this);

            const int right = 348, width = 408;

            photo.SetBounds(24, 24, 300, 300);

            lblName.Font = Theme.TitleLarge;
            lblName.AutoEllipsis = true;
            lblName.SetBounds(right, 24, width, 56);

            lblMeta.Font = Theme.BodyLarge;
            lblMeta.ForeColor = Theme.OnSurfaceVariant;
            lblMeta.SetBounds(right, 84, width, 24);

            lblLocation.ForeColor = Theme.OnSurfaceVariant;
            lblLocation.SetBounds(right, 112, width, 22);

            lblPrice.Font = PriceFont;
            lblPrice.SetBounds(right, 146, width, 40);

            lblStock.Font = Theme.TitleMedium;
            lblStock.SetBounds(right, 190, width, 26);

            Theme.Field(this, "Quantity", nudQty, right, 232, 120);

            btnAddCart.SetBounds(right + 136, 252, 272, 40);
            btnBuy.SetBounds(right + 136, 300, 166, 40);
            btnClose.SetBounds(right + 136 + 174, 300, 98, 40);
            Theme.StyleButton(btnAddCart, M3Button.Filled, "\uE7BF");
            Theme.StyleButton(btnBuy, M3Button.Tonal, "");
            Theme.StyleButton(btnClose, M3Button.Outlined, "");

            btnClose.DialogResult = DialogResult.Cancel;
            AcceptButton = btnAddCart;
            CancelButton = btnClose;
            btnAddCart.Click += (s, e) => AddToCart();
            btnBuy.Click += (s, e) => BuyNow();

            ShowProduct();
        }

        private static Product Copy(Product p) => new()
        {
            Id = p.Id,
            Name = p.Name,
            Category = p.Category,
            Size = p.Size,
            Color = p.Color,
            Location = p.Location,
            Price = p.Price,
            Quantity = p.Quantity,
            ImagePath = p.ImagePath,
            IsActive = p.IsActive
        };

        private void ShowProduct()
        {
            lblName.Text = _product.Name;

            var meta = new[] { _product.Category, $"Size {_product.Size}", _product.Color }
                .Where(t => !string.IsNullOrWhiteSpace(t));
            lblMeta.Text = string.Join("  \u00B7  ", meta);

            lblLocation.Text = string.IsNullOrWhiteSpace(_product.Location)
                ? "" : $"Find it in: {_product.Location}";
            lblPrice.Text = _product.Price.ToString("C2");
            lblStock.Text = _inventory.GetStockStatus(_product);

            bool available = _inventory.IsAvailable(_product);
            lblStock.ForeColor = !available ? Theme.Error
                               : _product.Quantity <= InventoryService.LowStockLevel ? Theme.Warning
                               : Theme.Success;

            btnAddCart.Enabled = available;
            btnBuy.Enabled = available;
            nudQty.Enabled = available;
            nudQty.Maximum = Math.Max(1, _product.Quantity);

            photo.ShowStored(_product.ImagePath, _product.Name);
        }

        private void AddToCart()
        {
            var (added, message) = CartService.Instance.Add(_product, (int)nudQty.Value);

            if (added == 0)
            {
                Theme.Snack(this, message, true);
                return;
            }

            Message = message;
            IsError = false;
            DialogResult = DialogResult.OK;
        }

        private void BuyNow()
        {
            int qty = (int)nudQty.Value;
            decimal total = _product.Price * qty;

            bool yes = Theme.Confirm(this, "Confirm purchase",
                $"Buy {qty} x {_product.Name} ({_product.Size}, {_product.Color}) for {total:C}?", "Buy");
            if (!yes) return;

            CheckoutResult result;
            try
            {
                result = _shop.BuyNow(_product, qty);
            }
            catch (SqlException)
            {
                Theme.Snack(this, "Can't reach the database. Nothing was bought. Please try again.", true);
                return;
            }

            if (result.Success)
            {
                Changed = true;
                using (var receipt = new ReceiptDialog(result))
                    receipt.ShowDialog(this);

                DialogResult = DialogResult.OK;
                return;
            }

            Changed = true;
            var problem = result.Problems.FirstOrDefault();

            switch (problem?.Issue)
            {
                case LineIssue.PriceChanged:
                    _product.Price = problem.CurrentPrice;
                    _product.Quantity = problem.CurrentStock;
                    ShowProduct();
                    Theme.Confirm(this, "The price has changed",
                        $"The price of {_product.Name} is now {problem.CurrentPrice:C}. " +
                        "Nothing was bought. Please check the new price and buy again if you'd like.",
                        "OK", "Close");
                    break;

                case LineIssue.OutOfStock:
                    _product.Quantity = problem.CurrentStock;
                    ShowProduct();
                    Theme.Snack(this, problem.CurrentStock <= 0
                        ? "Sorry, this item just sold out."
                        : $"Only {problem.CurrentStock} left. Please choose a smaller amount.", true);
                    break;

                default:
                    Message = "Sorry, this item is no longer available.";
                    IsError = true;
                    DialogResult = DialogResult.Cancel;
                    break;
            }
        }
    }
}