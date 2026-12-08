using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Views
{
    public class DashboardView : UserControl
    {
        // The Staff window listens to these and switches tabs
        public event EventHandler? OpenSales;
        public event EventHandler? OpenLowStock;
        public event EventHandler? OpenInventory;
        public event Action<int>? OpenProduct;      // a product id from the restock list
        public event Action<string>? OpenSearch;    // an item name from top sellers

        private readonly DashboardService _service = new DashboardService();
        private int _days = 7;
        private bool _layingOut;

        private readonly Label lblHeading = new() { Name = "lblHeading", AutoSize = false };
        private readonly Button btnWeek = new() { Name = "btnWeek" };
        private readonly Button btnMonth = new() { Name = "btnMonth" };

        private readonly StatCard cardToday =
            new("Today's sales", "\uE7BF", Theme.PrimaryContainer, Theme.OnPrimaryContainer);
        private readonly StatCard cardUnits =
            new("Items sold today", "\uE73E", Theme.SecondaryContainer, Theme.OnSecondaryContainer);
        private readonly StatCard cardAttention =
            new("Needs attention", "\uE7BA", Theme.WarningContainer, Theme.OnWarningContainer);
        private readonly StatCard cardValue =
            new("Stock value", "\uE8F1", Theme.SecondaryContainer, Theme.OnSecondaryContainer);

        private readonly BarChartCard chart = new();
        private readonly RankedBarsCard categories = new();
        private readonly ListCard listTop = new();
        private readonly ListCard listRestock = new();
        private readonly ListCard listRecent = new();

        public DashboardView()
        {
            Size = new Size(1112, 636);
            BackColor = Theme.Surface;
            Font = Theme.BodyMedium;
            AutoScroll = true;
            SetStyle(ControlStyles.Selectable, true);

            Controls.AddRange(new Control[]
            {
                lblHeading, btnWeek, btnMonth,
                cardToday, cardUnits, cardAttention, cardValue,
                chart, categories, listTop, listRestock, listRecent
            });
            Theme.StyleControls(this);

            lblHeading.Text = "Here's how the store is doing";
            lblHeading.Font = Theme.TitleMedium;

            Theme.StyleFilterChip(btnWeek, "Last 7 days", "\uE787");
            Theme.StyleFilterChip(btnMonth, "Last 30 days", "\uE787");
            Theme.SetChipChecked(btnWeek, true);
            btnWeek.Click += (s, e) => SetPeriod(7);
            btnMonth.Click += (s, e) => SetPeriod(30);

            cardToday.MakeClickable();
            cardUnits.MakeClickable();
            cardAttention.MakeClickable();
            cardValue.MakeClickable();
            cardToday.Click += (s, e) => OpenSales?.Invoke(this, EventArgs.Empty);
            cardUnits.Click += (s, e) => OpenSales?.Invoke(this, EventArgs.Empty);
            cardAttention.Click += (s, e) => OpenLowStock?.Invoke(this, EventArgs.Empty);
            cardValue.Click += (s, e) => OpenInventory?.Invoke(this, EventArgs.Empty);

            listTop.EmptyText = "No sales in this period yet.";
            listRestock.EmptyText = "Everything is well stocked.";
            listRecent.EmptyText = "No sales recorded yet.";
            listRestock.Title = "Restock soon";
            listRecent.Title = "Recent sales";
            categories.Title = "Sales by category";

            listTop.RowClicked += row => { if (row.Tag is string name) OpenSearch?.Invoke(name); };
            listRestock.RowClicked += row => { if (row.Tag is int id) OpenProduct?.Invoke(id); };
            listRecent.RowClicked += row => OpenSales?.Invoke(this, EventArgs.Empty);

            ClientSizeChanged += (s, e) => DoLayout();
            DoLayout();
            Dock = DockStyle.Fill;
        }

        private void SetPeriod(int days)
        {
            _days = days;
            Theme.SetChipChecked(btnWeek, days == 7);
            Theme.SetChipChecked(btnMonth, days == 30);
            Reload();
        }

        // ---------- Layout ----------
        private void DoLayout()
        {
            if (_layingOut) return;
            _layingOut = true;

            try
            {
                const int margin = 24, gap = 16;
                int w = Math.Max(760, ClientSize.Width - 2 * margin);
                int dx = AutoScrollPosition.X, dy = AutoScrollPosition.Y;
                void Put(Control c, int x, int y, int cw, int ch) => c.SetBounds(x + dx, y + dy, cw, ch);

                Put(lblHeading, margin, margin + 2, w - 280, 32);
                Put(btnMonth, margin + w - 128, margin, 128, 32);
                Put(btnWeek, margin + w - 128 - 8 - 128, margin, 128, 32);

                int y = margin + 32 + gap;
                int cardWidth = (w - 3 * gap) / 4;
                Put(cardToday, margin, y, cardWidth, 116);
                Put(cardUnits, margin + (cardWidth + gap), y, cardWidth, 116);
                Put(cardAttention, margin + 2 * (cardWidth + gap), y, cardWidth, 116);
                Put(cardValue, margin + 3 * (cardWidth + gap), y, w - 3 * (cardWidth + gap), 116);

                y += 116 + gap;
                int chartWidth = (w - gap) * 6 / 10;
                Put(chart, margin, y, chartWidth, 232);
                Put(categories, margin + chartWidth + gap, y, w - gap - chartWidth, 232);

                y += 232 + gap;
                int listWidth = (w - 2 * gap) / 3;
                Put(listTop, margin, y, listWidth, 280);
                Put(listRestock, margin + listWidth + gap, y, listWidth, 280);
                Put(listRecent, margin + 2 * (listWidth + gap), y, w - 2 * (listWidth + gap), 280);

                y += 280 + margin;
                AutoScrollMinSize = new Size(0, y);
            }
            finally
            {
                _layingOut = false;
            }
        }

        // ---------- Data ----------
        // Called whenever this tab is opened, so the numbers are current
        public void Reload()
        {
            DashboardData d = _service.Load(_days);
            string period = _days == 7 ? "last 7 days" : "last 30 days";

            // Cards
            var (revenueText, revenueColor) = Compare(d.TodayRevenue, d.YesterdayRevenue);
            cardToday.Set(d.TodayRevenue.ToString("C"), revenueText, revenueColor,
                $"{d.TodaySales:N0} sale(s) today");

            var (unitsText, unitsColor) = Compare(d.TodayUnits, d.YesterdayUnits);
            cardUnits.Set(d.TodayUnits.ToString("N0"), unitsText, unitsColor,
                $"{d.YesterdayUnits:N0} yesterday");

            int attention = d.LowStockCount + d.OutOfStockCount;
            cardAttention.Set(attention.ToString("N0"),
                d.OutOfStockCount > 0 ? $"{d.OutOfStockCount:N0} out of stock"
                    : attention == 0 ? "Everything is stocked" : "Running low",
                d.OutOfStockCount > 0 ? Theme.Error
                    : attention == 0 ? Theme.Success : Theme.Warning,
                $"{d.LowStockCount:N0} running low");

            cardValue.Set(d.StockValue.ToString("C0"), $"{d.ActiveItems:N0} listed item(s)",
                Theme.OnSurfaceVariant);

            // Charts
            chart.Title = $"Sales, {period}";
            chart.SetData(d.Daily);
            categories.SetData(d.Categories.Take(6).Select(c => (c.Category, c.Revenue)));

            // Top sellers
            listTop.Title = _days == 7 ? "Top sellers this week" : "Top sellers, last 30 days";
            listTop.SetRows(d.TopSellers.Select(t => new ListRow
            {
                Thumb = ImageStore.Thumb(t.ImagePath, t.Name, 36, 8),
                Primary = t.Name,
                Secondary = $"Size {t.Size}  \u00B7  {t.Color}",
                Trailing = $"{t.Units:N0} sold",
                TrailingColor = Theme.OnSurface,
                Tag = t.Name
            }));

            // Restock list
            listRestock.SetRows(d.RestockList.Select(p => new ListRow
            {
                Thumb = ImageStore.Thumb(p.ImagePath, p.Name, 36, 8),
                Primary = p.Name,
                Secondary = $"Size {p.Size}  \u00B7  {p.Color}  \u00B7  {p.Location}",
                Trailing = p.Quantity <= 0 ? "Out" : $"{p.Quantity} left",
                TrailingColor = p.Quantity <= 0 ? Theme.OnErrorContainer : Theme.OnWarningContainer,
                ChipFill = p.Quantity <= 0 ? Theme.ErrorContainer : Theme.WarningContainer,
                Tag = p.Id
            }));

            // Recent sales
            listRecent.SetRows(d.RecentSales.Select(s =>
            {
                DateTime.TryParse(s.SoldAt, out var when);
                return new ListRow
                {
                    Primary = $"{s.Quantity} x {s.Item}",
                    Secondary = $"{Describe(when)}  \u00B7  {s.Size}, {s.Color}",
                    Trailing = s.Total.ToString("C2"),
                    TrailingColor = Theme.OnSurface,
                    Tag = s.SaleId
                };
            }));
        }

        // "+12% vs yesterday" in green or red
        private static (string Text, Color Color) Compare(decimal today, decimal yesterday)
        {
            if (yesterday == 0)
                return (today == 0 ? "No sales yet today" : "Nothing sold yesterday",
                        Theme.OnSurfaceVariant);

            decimal pct = (today - yesterday) / yesterday * 100m;
            return ($"{pct:+0;-0;0}% vs yesterday", pct >= 0 ? Theme.Success : Theme.Error);
        }

        private static string Describe(DateTime when)
        {
            var today = DateTime.Today;
            if (when.Date == today) return $"Today {when:HH:mm}";
            if (when.Date == today.AddDays(-1)) return $"Yesterday {when:HH:mm}";
            return when.ToString("d MMM HH:mm");
        }
    }
}