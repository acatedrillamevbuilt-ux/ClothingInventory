using Microsoft.Data.SqlClient;
using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    // One line in the cart: photo, name, quantity stepper, line total and a remove button
    internal sealed class CartRow : Panel
    {
        private readonly CartLine _line;
        private readonly Action<CartLine, int> _setQuantity;

        private readonly PhotoBox photo = new();
        private readonly Label lblName = new() { AutoSize = false };
        private readonly Label lblMeta = new() { AutoSize = false };
        private readonly Label lblNote = new() { AutoSize = false };
        private readonly Label lblQty = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label lblLineTotal = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleRight };
        private readonly Button btnMinus = new()
        {
            Name = "btnMinus",
            Text = "Less",
            AccessibleName = "Decrease quantity",
            Size = new Size(36, 36)
        };
        private readonly Button btnPlus = new()
        {
            Name = "btnPlus",
            Text = "More",
            AccessibleName = "Increase quantity",
            Size = new Size(36, 36)
        };
        private readonly Button btnRemove = new()
        {
            Name = "btnRemove",
            Text = "Remove",
            AccessibleName = "Remove from cart",
            Size = new Size(40, 40)
        };

        public CartRow(CartLine line, int width, Action<CartLine, int> setQuantity, Action<CartLine> remove)
        {
            _line = line;
            _setQuantity = setQuantity;

            Size = new Size(width, 96);
            Margin = Padding.Empty;
            BackColor = Theme.Surface;
            DoubleBuffered = true;

            Controls.AddRange(new Control[]
            {
                photo, lblName, lblMeta, lblNote, lblQty, lblLineTotal, btnMinus, btnPlus, btnRemove
            });

            // Right-hand controls, placed from the right edge inwards
            int x = width - 12;
            btnRemove.Location = new Point(x - 40, 28);
            x -= 40 + 8;
            lblLineTotal.SetBounds(x - 96, 36, 96, 24);
            x -= 96 + 8;
            btnPlus.Location = new Point(x - 36, 30);
            x -= 36 + 2;
            lblQty.SetBounds(x - 30, 36, 30, 24);
            x -= 30 + 2;
            btnMinus.Location = new Point(x - 36, 30);
            x -= 36 + 12;

            photo.SetBounds(12, 16, 64, 64);
            int textX = 92, textWidth = Math.Max(60, x - textX);

            lblName.SetBounds(textX, 10, textWidth, 26);
            lblName.Font = Theme.BodyLarge;
            lblName.ForeColor = Theme.OnSurface;
            lblName.AutoEllipsis = true;

            lblMeta.SetBounds(textX, 38, textWidth, 22);
            lblMeta.Font = Theme.BodyMedium;
            lblMeta.ForeColor = Theme.OnSurfaceVariant;
            lblMeta.AutoEllipsis = true;

            lblNote.SetBounds(textX, 62, textWidth, 22);
            lblNote.Font = Theme.LabelMedium;
            lblNote.ForeColor = Theme.Warning;
            lblNote.AutoEllipsis = true;

            lblQty.Font = Theme.TitleMedium;
            lblQty.ForeColor = Theme.OnSurface;
            lblLineTotal.Font = Theme.TitleMedium;
            lblLineTotal.ForeColor = Theme.OnSurface;

            Theme.StyleButton(btnMinus, M3Button.Icon, "\uE738");
            Theme.StyleButton(btnPlus, M3Button.Icon, "\uE710");
            Theme.StyleButton(btnRemove, M3Button.Icon, "\uE74D");

            btnMinus.Click += (s, e) => Change(_line.Quantity - 1);
            btnPlus.Click += (s, e) => Change(_line.Quantity + 1);
            btnRemove.Click += (s, e) => remove(_line);

            Paint += (s, e) =>
            {
                using var pen = new Pen(Theme.OutlineVariant);
                e.Graphics.DrawLine(pen, 8, Height - 1, Width - 8, Height - 1);
            };

            photo.ShowStored(line.ImagePath, line.Name);
            UpdateFromLine();
        }

        private void Change(int quantity)
        {
            _setQuantity(_line, quantity);
            UpdateFromLine();
        }

        private void UpdateFromLine()
        {
            lblName.Text = _line.Name;
            lblMeta.Text = $"Size {_line.Size}  \u00B7  {_line.Color}  \u00B7  {_line.UnitPrice:C2} each";
            lblQty.Text = _line.Quantity.ToString();
            lblLineTotal.Text = _line.LineTotal.ToString("C2");

            int max = Math.Min(_line.Available, InventoryService.MaxStock);
            btnMinus.Enabled = _line.Quantity > 1;
            btnPlus.Enabled = _line.Quantity < max;

            lblNote.Text = _line.Note != "" ? _line.Note
                         : _line.Quantity >= max ? $"Maximum available: {max}"
                         : "";
        }
    }

    public class CartDialog : Form
    {
        private readonly CartService _cart = CartService.Instance;

        private readonly Label lblHeading = new() { Name = "lblHeading", Text = "Your shopping cart", AutoSize = false };
        private readonly Label lblNotice = new() { Name = "lblNotice", AutoSize = false };
        private readonly FlowLayoutPanel list = new()
        {
            Name = "cartList",
            AutoScroll = true,
            WrapContents = false,
            FlowDirection = FlowDirection.TopDown
        };
        private readonly GroupBox grpSummary = new() { Name = "grpSummary", Text = "Order summary" };
        private readonly Label lblItems = new() { Name = "lblItems", AutoSize = false };
        private readonly Label lblTotal = new() { Name = "lblTotal", AutoSize = false };
        private readonly Button btnPurchase = new() { Name = "btnPurchase", Text = "Purchase" };
        private readonly Button btnContinue = new() { Name = "btnContinue", Text = "Continue shopping" };
        private readonly Button btnClearCart = new() { Name = "btnClearCart", Text = "Clear cart" };

        public CartDialog()
        {
            Text = "Shopping cart";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(1040, 660);

            grpSummary.Controls.AddRange(new Control[] { lblItems, lblTotal, btnPurchase, btnContinue, btnClearCart });
            Controls.AddRange(new Control[] { lblHeading, lblNotice, list, grpSummary });
            Theme.Apply(this);

            lblHeading.Font = Theme.TitleLarge;
            lblHeading.SetBounds(24, 18, 640, 36);

            lblNotice.ForeColor = Theme.Warning;
            lblNotice.SetBounds(24, 56, 680, 42);
            lblNotice.Visible = false;

            list.BackColor = Theme.Surface;
            list.SetBounds(24, 104, 680, 532);

            grpSummary.SetBounds(728, 104, 288, 316);
            lblItems.ForeColor = Theme.OnSurfaceVariant;
            lblItems.SetBounds(20, 52, 248, 24);
            lblTotal.Font = new Font("Segoe UI Semibold", 22F);
            lblTotal.SetBounds(20, 80, 248, 44);

            btnPurchase.SetBounds(20, 144, 248, 44);
            btnContinue.SetBounds(20, 198, 248, 40);
            btnClearCart.SetBounds(20, 250, 248, 40);
            Theme.StyleButton(btnPurchase, M3Button.Filled, "\uE73E");
            Theme.StyleButton(btnContinue, M3Button.Outlined, "");
            Theme.StyleButton(btnClearCart, M3Button.Text, "\uE74D");

            btnContinue.DialogResult = DialogResult.Cancel;
            CancelButton = btnContinue;
            btnPurchase.Click += (s, e) => Purchase();
            btnClearCart.Click += (s, e) => ClearCart();

            // Recheck the cart against the shop every time it is opened
            try
            {
                ShowNotices(_cart.Refresh());
            }
            catch (SqlException)
            {
                ShowNotices(new List<string> { "Can't reach the database, so this is your last saved cart." });
            }

            BuildRows();
            UpdateSummary();
        }

        private void ShowNotices(List<string> notices)
        {
            lblNotice.Text = string.Join("   ", notices);
            lblNotice.Visible = notices.Count > 0;
        }

        private void BuildRows()
        {
            list.SuspendLayout();
            foreach (Control old in list.Controls.Cast<Control>().ToList())
            {
                list.Controls.Remove(old);
                old.Dispose();
            }

            int width = list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4;

            if (_cart.IsEmpty)
            {
                list.Controls.Add(new Label
                {
                    Text = "Your cart is empty. Browse the shop and choose \"Add to cart\" on anything you like.",
                    Font = Theme.BodyLarge,
                    ForeColor = Theme.OnSurfaceVariant,
                    AutoSize = false,
                    Size = new Size(width, 80),
                    Margin = new Padding(8, 24, 0, 0)
                });
            }
            else
            {
                foreach (var line in _cart.Lines.ToList())
                    list.Controls.Add(new CartRow(line, width, ChangeQuantity, RemoveLine));
            }

            list.ResumeLayout(true);
        }

        private void ChangeQuantity(CartLine line, int quantity)
        {
            _cart.SetQuantity(line.ProductId, quantity);
            UpdateSummary();
        }

        private void RemoveLine(CartLine line)
        {
            _cart.Remove(line.ProductId);

            // Rebuild after the click has finished (the button being clicked is about to be replaced)
            BeginInvoke(new Action(() =>
            {
                BuildRows();
                UpdateSummary();
            }));
        }

        private void UpdateSummary()
        {
            int items = _cart.ItemCount;
            lblItems.Text = items == 0 ? "No items" : $"{items} item{(items == 1 ? "" : "s")}";
            lblTotal.Text = _cart.Total.ToString("C2");
            btnPurchase.Enabled = !_cart.IsEmpty;
            btnClearCart.Enabled = !_cart.IsEmpty;
        }

        private void ClearCart()
        {
            if (_cart.IsEmpty) return;

            bool yes = Theme.Confirm(this, "Clear your cart?",
                $"This removes all {_cart.ItemCount} item(s) from your cart.", "Clear cart", "Keep items");
            if (!yes) return;

            _cart.Clear();
            ShowNotices(new List<string>());
            BuildRows();
            UpdateSummary();
        }

        private void Purchase()
        {
            if (_cart.IsEmpty) return;

            int items = _cart.ItemCount;
            bool yes = Theme.Confirm(this, "Confirm purchase",
                $"Buy {items} item{(items == 1 ? "" : "s")} for {_cart.Total:C}?", "Purchase");
            if (!yes) return;

            CheckoutResult result;
            try
            {
                result = _cart.Checkout();
            }
            catch (SqlException)
            {
                Theme.Snack(this, "Can't reach the database. Nothing was bought. Your cart is kept.", true);
                return;
            }

            if (result.Success)
            {
                using (var receipt = new ReceiptDialog(result))
                    receipt.ShowDialog(this);

                DialogResult = DialogResult.OK;
                return;
            }

            // Something changed since the customer last looked: nothing was bought
            ShowNotices(result.Notices);
            BuildRows();
            UpdateSummary();
            Theme.Snack(this, "Some items changed, so nothing was bought. Please review your cart.", true);
        }
    }
}