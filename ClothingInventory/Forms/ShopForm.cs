using ClothingInventory.Models;
using ClothingInventory.Services;
using ClothingInventory.Views;

namespace ClothingInventory.Forms
{
    // The storefront: what a customer sees the moment the app opens
    public partial class ShopForm : Form
    {
        private sealed class BufferedFlow : FlowLayoutPanel
        {
            public BufferedFlow() { DoubleBuffered = true; }
        }

        private readonly ProductService _products = new ProductService();
        private readonly ToolTip _tip = new();
        private readonly System.Windows.Forms.Timer _refresh = new() { Interval = 60_000 };
        private readonly System.Windows.Forms.Timer _debounce = new() { Interval = 200 };

        private readonly Panel bar = new() { Name = "shopBar", Dock = DockStyle.Top, Height = 72 };
        private readonly Label lblTitle = new() { Name = "lblShopTitle", Text = "Clothing Store", AutoSize = true };
        private readonly TextBox txtSearch = new() { Name = "txtSearch", PlaceholderText = "Search products" };
        private readonly CartButton btnCart = new() { Name = "btnCart" };
        private readonly ShiftBadge badge = new() { Name = "shiftBadge" };
        private readonly Button btnStaff = new()
        {
            Name = "btnStaff",
            Text = "Staff",
            AccessibleName = "Staff sign-in",
            Size = new Size(40, 40)
        };
        private readonly FlowLayoutPanel chips = new()
        {
            Name = "chips",
            Dock = DockStyle.Top,
            Height = 56,
            Padding = new Padding(24, 12, 24, 0),
            WrapContents = false
        };
        private readonly Label lblResult = new()
        {
            Name = "lblResult",
            Dock = DockStyle.Top,
            Height = 28,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(24, 0, 0, 0)
        };
        private readonly BufferedFlow tiles = new()
        {
            Name = "tiles",
            Dock = DockStyle.Fill,
            AutoScroll = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(16, 4, 16, 16)
        };

        private Control _searchHost = null!;
        private List<Product> _all = new();
        private string _signature = "";
        private string _category = "";
        private int _shownCount;
        private bool _offline, _dialogOpen;
        private Form? _staff;

        public ShopForm()
        {
            InitializeComponent();

            Text = "Clothing Store";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1240, 780);
            MinimumSize = new Size(860, 560);
            Theme.Apply(this);

            // ----- Top bar: title, search, cart and the small staff lock -----
            bar.BackColor = Theme.Surface;
            lblTitle.Font = Theme.TitleLarge;
            lblTitle.ForeColor = Theme.OnSurface;
            lblTitle.Location = new Point(24, 20);

            bar.Controls.Add(lblTitle);
            bar.Controls.Add(txtSearch);
            bar.Controls.Add(btnCart);
            bar.Controls.Add(btnStaff);
            _searchHost = Theme.OutlineInput(txtSearch);
            Theme.StyleButton(btnStaff, M3Button.Icon, "\uE72E");
            _tip.SetToolTip(btnStaff, "Staff sign-in");
            _tip.SetToolTip(btnCart, "Shopping cart");

            bar.Paint += (s, e) =>
            {
                using var pen = new Pen(Theme.OutlineVariant);
                e.Graphics.DrawLine(pen, 0, bar.Height - 1, bar.Width, bar.Height - 1);
            };
            bar.Resize += (s, e) => LayoutBar();
            LayoutBar();

            // ----- Category chips, result count and the product grid -----
            chips.BackColor = Theme.Surface;
            tiles.BackColor = Theme.Surface;
            lblResult.Font = Theme.BodyMedium;
            lblResult.ForeColor = Theme.OnSurfaceVariant;

            // Add order matters for docking: the grid first, the topmost bar last
            Controls.Add(tiles);
            Controls.Add(lblResult);
            Controls.Add(chips);
            Controls.Add(bar);

            // "On shift: Maria" at the right end of the result line
            Controls.Add(badge);
            badge.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            badge.SetBounds(ClientSize.Width - 24 - 300, bar.Height + chips.Height, 300, 28);
            badge.BringToFront();

            // ----- Behaviour -----
            txtSearch.TextChanged += (s, e) => { _debounce.Stop(); _debounce.Start(); };
            _debounce.Tick += (s, e) => { _debounce.Stop(); Render(); };

            btnStaff.Click += (s, e) => OpenStaff();
            btnCart.Click += (s, e) => OpenCart();

            btnCart.SetCount(CartService.Instance.ItemCount);
            CartService.Instance.Changed += OnCartChanged;

            _refresh.Tick += (s, e) => { if (!_dialogOpen) LoadCatalog(); };
            _refresh.Start();
            Activated += (s, e) => { if (!_dialogOpen) LoadCatalog(); };

            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.Control && e.KeyCode == Keys.F)
                {
                    e.SuppressKeyPress = true;
                    txtSearch.Focus();
                }
            };

            FormClosing += (s, e) =>
            {
                // A staff window with unsaved edits gets to ask first
                var staff = _staff;
                if (staff != null && !staff.IsDisposed)
                {
                    staff.Close();
                    if (!staff.IsDisposed) e.Cancel = true;
                }
            };
            FormClosed += (s, e) =>
            {
                CartService.Instance.Changed -= OnCartChanged;
                _refresh.Dispose();
                _debounce.Dispose();
                _tip.Dispose();
            };

            Shown += (s, e) => txtSearch.Focus();

            LoadCatalog(true);
        }

        private void OnCartChanged(object? sender, EventArgs e) =>
            btnCart.SetCount(CartService.Instance.ItemCount);

        private void LayoutBar()
        {
            int w = Math.Clamp(bar.Width * 4 / 10, 240, 520);
            _searchHost.Bounds = new Rectangle((bar.Width - w) / 2, 16, w, 40);
            btnStaff.Location = new Point(bar.Width - 24 - btnStaff.Width, 16);
            btnCart.Location = new Point(btnStaff.Left - 8 - btnCart.Width, 16);
        }

        // ---------- Loading ----------
        private static string Signature(List<Product> items) =>
            string.Join("|", items.Select(p =>
                $"{p.Id}:{p.Name}:{p.Category}:{p.Size}:{p.Color}:{p.Location}:{p.Price}:{p.Quantity}:{p.ImagePath}"));

        // Reads the catalogue and redraws only if something changed
        private void LoadCatalog(bool force = false)
        {
            List<Product> items;
            try
            {
                items = _products.GetAll();
            }
            catch (Exception ex) when (ex is Microsoft.Data.SqlClient.SqlException || ex is InvalidOperationException)
            {
                _offline = true;
                UpdateResultText();
                return;
            }

            _offline = false;

            string signature = Signature(items);
            if (!force && signature == _signature)
            {
                UpdateResultText();
                return;
            }

            _signature = signature;
            _all = items;
            BuildChips();
            Render();
        }

        private void BuildChips()
        {
            var categories = _all.Select(p => p.Category)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c)
                .ToList();

            if (_category != "" && !categories.Contains(_category, StringComparer.OrdinalIgnoreCase))
                _category = "";

            chips.SuspendLayout();
            foreach (Control old in chips.Controls.Cast<Control>().ToList())
            {
                chips.Controls.Remove(old);
                old.Dispose();
            }

            AddChip("All", "");
            foreach (string category in categories) AddChip(category, category);
            chips.ResumeLayout();
        }

        private void AddChip(string text, string value)
        {
            var chip = new Button { Name = "chip" + value, Margin = new Padding(0, 0, 8, 0) };
            chip.Width = TextRenderer.MeasureText(text, Theme.LabelLarge).Width + 56;
            chips.Controls.Add(chip);

            Theme.StyleFilterChip(chip, text, "");
            Theme.SetChipChecked(chip, string.Equals(value, _category, StringComparison.OrdinalIgnoreCase));

            chip.Click += (s, e) =>
            {
                _category = value;
                foreach (Button other in chips.Controls.OfType<Button>())
                    Theme.SetChipChecked(other, ReferenceEquals(other, chip));
                Render();
            };
        }

        // ---------- Showing the products ----------
        private void Render()
        {
            string term = txtSearch.Text.Trim();

            IEnumerable<Product> query = _all;
            if (_category != "")
                query = query.Where(p => string.Equals(p.Category, _category, StringComparison.OrdinalIgnoreCase));
            if (term != "")
                query = query.Where(p => p.Name.Contains(term, StringComparison.OrdinalIgnoreCase));

            // Available items first, sold-out items at the end
            var shown = query.OrderBy(p => p.Quantity <= 0).ThenBy(p => p.Name).ThenBy(p => p.Size).ToList();
            _shownCount = shown.Count;

            int scrollY = -tiles.AutoScrollPosition.Y;

            tiles.SuspendLayout();
            foreach (Control old in tiles.Controls.Cast<Control>().ToList())
            {
                tiles.Controls.Remove(old);
                old.Dispose();
            }

            foreach (var product in shown)
            {
                var tile = new ProductTile(product);
                tile.Click += (s, e) => OpenProduct(product);
                tiles.Controls.Add(tile);
            }

            if (shown.Count == 0)
            {
                tiles.Controls.Add(new Label
                {
                    Text = _all.Count == 0
                        ? "No products are available yet. Please check back soon."
                        : "No products match your search.",
                    Font = Theme.BodyLarge,
                    ForeColor = Theme.OnSurfaceVariant,
                    AutoSize = true,
                    Margin = new Padding(8, 24, 8, 8)
                });
            }

            tiles.ResumeLayout(true);
            tiles.AutoScrollPosition = new Point(0, scrollY);

            UpdateResultText();
        }

        private void UpdateResultText()
        {
            if (_offline)
            {
                lblResult.ForeColor = Theme.Error;
                lblResult.Text = "Can't reach the database. Showing the last list.";
                return;
            }

            lblResult.ForeColor = Theme.OnSurfaceVariant;

            if (_all.Count == 0) lblResult.Text = "";
            else if (_shownCount == _all.Count) lblResult.Text = $"{_all.Count} products";
            else lblResult.Text = $"{_shownCount} of {_all.Count} products";
        }

        // ---------- Product details, cart and buying ----------
        private void OpenProduct(Product product)
        {
            string message;
            bool isError, changed;

            _dialogOpen = true;
            try
            {
                using var dialog = new ProductDialog(product);
                dialog.ShowDialog(this);
                message = dialog.Message;
                isError = dialog.IsError;
                changed = dialog.Changed;
            }
            finally
            {
                _dialogOpen = false;
            }

            if (changed) LoadCatalog(true);
            if (message != "") Theme.Snack(this, message, isError);
        }

        private void OpenCart()
        {
            _dialogOpen = true;
            try
            {
                using var dialog = new CartDialog();
                dialog.ShowDialog(this);
            }
            finally
            {
                _dialogOpen = false;
            }

            LoadCatalog(true);   // stock changes after a purchase
        }

        // ---------- Staff ----------
        // The staff window opens NEXT to the shop (not on top of it), so both stay usable
        private void OpenStaff()
        {
            var existing = _staff;
            if (existing != null && !existing.IsDisposed)
            {
                if (existing.WindowState == FormWindowState.Minimized)
                    existing.WindowState = FormWindowState.Normal;
                existing.Activate();
                return;
            }

            bool signedIn;
            _dialogOpen = true;
            try
            {
                signedIn = StaffGate.SignIn(this);
            }
            finally
            {
                _dialogOpen = false;
            }
            if (!signedIn) return;

            var staff = new StaffForm { StartPosition = FormStartPosition.CenterScreen };
            staff.FormClosed += (s, e) =>
            {
                _staff = null;
                if (!IsDisposed) LoadCatalog(true);   // show whatever staff just changed
            };

            _staff = staff;
            staff.Show();
        }
    }
}