using ClothingInventory.Models;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace ClothingInventory.Views
{
    // Base for every dashboard widget: a rounded card that can optionally be clicked
    // Base for every dashboard widget: a rounded card that can optionally be clicked
    public abstract class DashCard : Control
    {
        protected static readonly bool HasIcons =
            FontFamily.Families.Any(f => f.Name == "Segoe MDL2 Assets");
        protected static readonly Font IconFont = new("Segoe MDL2 Assets", 14F);
        protected static readonly Font BigFont = new("Segoe UI Semibold", 22F);

        protected const TextFormatFlags FlagLeft =
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis;
        protected const TextFormatFlags FlagRight =
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis;
        protected const TextFormatFlags FlagCenter =
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis;

        protected bool Hover, Down;
        public bool Clickable;
        public string Title = "";

        protected DashCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = false;
        }

        public void MakeClickable()
        {
            Clickable = true;
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        protected static void DrawEmpty(Graphics g, string text, Rectangle area) =>
            TextRenderer.DrawText(g, text, Theme.BodyMedium, area, Theme.OnSurfaceVariant, FlagCenter);

        protected abstract void DrawContent(Graphics g);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? Theme.Surface);

            // Clickable cards: tint on hover, darker while pressed, purple outline when hot
            bool hot = Clickable && (Hover || Down || Focused);

            Color fill = Theme.SurfaceContainerLow;
            if (Clickable && Down) fill = Theme.Blend(fill, Theme.Primary, 0.16);
            else if (Clickable && Hover) fill = Theme.Blend(fill, Theme.Primary, 0.08);

            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.RoundedRect(r, 16))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);

            var edge = hot ? Rectangle.Inflate(r, -1, -1) : r;
            using (var path = Theme.RoundedRect(edge, 16))
            using (var border = new Pen(hot ? Theme.Primary : Theme.OutlineVariant, hot ? 2f : 1f))
                g.DrawPath(border, path);

            // Reaching a card with the keyboard adds an extra inner ring
            if (Clickable && Focused && Control.MouseButtons == MouseButtons.None)
            {
                var ring = Rectangle.Inflate(r, -6, -6);
                using var rp = Theme.RoundedRect(ring, 11);
                using var pen = new Pen(Theme.Primary, 1.5f);
                g.DrawPath(pen, rp);
            }

            DrawContent(g);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hover = false; Down = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Clickable)
            {
                Down = true;
                Focus();
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Down = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override bool IsInputKey(Keys keyData) =>
            keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (Clickable && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space))
            {
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
            }
        }

        // Lets the mouse wheel scroll the dashboard even when a card has the focus
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Parent is ScrollableControl scroll && scroll.AutoScroll)
                scroll.AutoScrollPosition =
                    new Point(-scroll.AutoScrollPosition.X, -scroll.AutoScrollPosition.Y - e.Delta);
        }
    }

    // A number with a title, a comparison line and a small icon
    public sealed class StatCard : DashCard
    {
        private readonly string _glyph;
        private readonly Color _container, _onContainer;
        private string _value = "-", _sub = "", _sub2 = "";
        private Color _subColor = Theme.OnSurfaceVariant;

        public StatCard(string title, string glyph, Color container, Color onContainer)
        {
            Title = title;
            _glyph = glyph;
            _container = container;
            _onContainer = onContainer;
            Size = new Size(230, 116);
        }

        public void Set(string value, string sub, Color subColor, string sub2 = "")
        {
            _value = value;
            _sub = sub;
            _subColor = subColor;
            _sub2 = sub2;
            Invalidate();
        }

        protected override void DrawContent(Graphics g)
        {
            TextRenderer.DrawText(g, Title, Theme.LabelMedium,
                new Rectangle(20, 14, Width - 40 - 44, 18), Theme.OnSurfaceVariant, FlagLeft);

            if (HasIcons)
            {
                var bubble = new Rectangle(Width - 20 - 36, 12, 36, 36);
                using (var brush = new SolidBrush(_container))
                    g.FillEllipse(brush, bubble);
                TextRenderer.DrawText(g, _glyph, IconFont, bubble, _onContainer, FlagCenter);
            }

            TextRenderer.DrawText(g, _value, BigFont,
                new Rectangle(20, 34, Width - 40, 38), Theme.OnSurface, FlagLeft);
            TextRenderer.DrawText(g, _sub, Theme.BodyMedium,
                new Rectangle(20, 74, Width - 40, 18), _subColor, FlagLeft);

            if (_sub2 != "")
                TextRenderer.DrawText(g, _sub2, Theme.LabelSmall,
                    new Rectangle(20, 92, Width - 40, 16), Theme.OnSurfaceVariant, FlagLeft);
        }
    }

    // Vertical bars, one per day. Hover a bar to see its day and amount.
    public sealed class BarChartCard : DashCard
    {
        private List<DayTotal> _days = new();
        private int _hover = -1;

        public BarChartCard() { Size = new Size(500, 232); }

        public void SetData(List<DayTotal> days)
        {
            _days = days;
            _hover = -1;
            Invalidate();
        }

        private Rectangle PlotArea() =>
            new(56, 48, Math.Max(10, Width - 56 - 20), Math.Max(10, Height - 48 - 30));

        private static decimal NiceCeil(decimal v)
        {
            if (v <= 0) return 1;
            double d = (double)v;
            double mag = Math.Pow(10, Math.Floor(Math.Log10(d)));
            double n = d / mag;
            double nice = n <= 1 ? 1 : n <= 2 ? 2 : n <= 5 ? 5 : 10;
            return (decimal)(nice * mag);
        }

        private static string Compact(decimal v)
        {
            string symbol = CultureInfo.CurrentCulture.NumberFormat.CurrencySymbol;
            if (v >= 1_000_000m) return symbol + (v / 1_000_000m).ToString("0.#") + "M";
            if (v >= 1_000m) return symbol + (v / 1_000m).ToString("0.#") + "k";
            return symbol + v.ToString("0.#");
        }

        protected override void DrawContent(Graphics g)
        {
            decimal total = _days.Sum(d => d.Revenue);
            string headline = _hover >= 0 && _hover < _days.Count
                ? $"{_days[_hover].Day:ddd d MMM}: {_days[_hover].Revenue:C}"
                : $"Total {total:C}";

            TextRenderer.DrawText(g, Title, Theme.LabelLarge,
                new Rectangle(20, 14, Width / 2 - 20, 22), Theme.OnSurface, FlagLeft);
            TextRenderer.DrawText(g, headline, Theme.BodyMedium,
                new Rectangle(Width / 2, 14, Width / 2 - 20, 22), Theme.OnSurfaceVariant, FlagRight);

            var plot = PlotArea();
            decimal max = _days.Count == 0 ? 0 : _days.Max(d => d.Revenue);
            decimal top = NiceCeil(max);

            using (var grid = new Pen(Theme.OutlineVariant, 1f) { DashStyle = DashStyle.Dot })
            {
                for (int i = 0; i <= 4; i++)
                {
                    int y = plot.Bottom - (int)(plot.Height * i / 4.0);
                    g.DrawLine(grid, plot.Left, y, plot.Right, y);
                    TextRenderer.DrawText(g, max > 0 ? Compact(top * i / 4) : "", Theme.LabelSmall,
                        new Rectangle(8, y - 8, plot.Left - 12, 16), Theme.OnSurfaceVariant, FlagRight);
                }
            }

            int n = _days.Count;
            if (n == 0 || max <= 0)
            {
                DrawEmpty(g, "No sales in this period yet", plot);
                return;
            }

            double slot = (double)plot.Width / n;
            int barWidth = (int)Math.Min(slot * 0.62, 40);
            int every = n <= 8 ? 1 : (int)Math.Ceiling(n / 6.0);

            for (int i = 0; i < n; i++)
            {
                double cx = plot.Left + slot * (i + 0.5);
                int h = (int)Math.Round((double)(_days[i].Revenue / top) * plot.Height);
                if (_days[i].Revenue > 0) h = Math.Max(h, 4);

                Color color = i == n - 1
                    ? Theme.Primary
                    : Theme.Blend(Theme.PrimaryContainer, Theme.Primary, 0.45);
                if (i == _hover) color = Theme.Blend(color, Theme.OnSurface, 0.15);

                if (h > 0)
                {
                    var bar = new Rectangle((int)(cx - barWidth / 2.0), plot.Bottom - h, barWidth, h);
                    using var path = Theme.RoundedRect(bar, 4);
                    using var brush = new SolidBrush(color);
                    g.FillPath(brush, path);
                }

                if ((n - 1 - i) % every == 0)
                {
                    string label = n <= 8 ? _days[i].Day.ToString("ddd") : _days[i].Day.ToString("d MMM");
                    TextRenderer.DrawText(g, label, Theme.LabelSmall,
                        new Rectangle((int)cx - 36, plot.Bottom + 6, 72, 16),
                        i == n - 1 ? Theme.OnSurface : Theme.OnSurfaceVariant, FlagCenter);
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            int index = -1;
            var plot = PlotArea();
            if (_days.Count > 0 && plot.Contains(e.Location))
                index = Math.Clamp((int)((e.X - plot.Left) / ((double)plot.Width / _days.Count)),
                                   0, _days.Count - 1);

            if (index != _hover) { _hover = index; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }
    }

    // Horizontal bars, one per row (used for sales by category)
    public sealed class RankedBarsCard : DashCard
    {
        private List<(string Label, decimal Value)> _rows = new();

        public RankedBarsCard() { Size = new Size(320, 232); }

        public void SetData(IEnumerable<(string Label, decimal Value)> rows)
        {
            _rows = rows.ToList();
            Invalidate();
        }

        protected override void DrawContent(Graphics g)
        {
            TextRenderer.DrawText(g, Title, Theme.LabelLarge,
                new Rectangle(20, 14, Width - 40, 22), Theme.OnSurface, FlagLeft);

            decimal max = _rows.Count == 0 ? 0 : _rows.Max(r => r.Value);
            if (max <= 0)
            {
                DrawEmpty(g, "No sales in this period yet", new Rectangle(20, 46, Width - 40, Height - 62));
                return;
            }

            const int labelWidth = 96, valueWidth = 84, top = 50;
            int rowHeight = Math.Min(30, (Height - top - 12) / Math.Max(1, _rows.Count));
            int trackX = 20 + labelWidth;
            int trackWidth = Width - trackX - valueWidth - 20;

            for (int i = 0; i < _rows.Count; i++)
            {
                int y = top + i * rowHeight;
                var (label, value) = _rows[i];

                TextRenderer.DrawText(g, label, Theme.BodyMedium,
                    new Rectangle(20, y, labelWidth - 8, rowHeight), Theme.OnSurface, FlagLeft);

                if (trackWidth > 30)
                {
                    var track = new Rectangle(trackX, y + rowHeight / 2 - 5, trackWidth, 10);
                    using (var path = Theme.RoundedRect(track, 5))
                    using (var brush = new SolidBrush(Theme.SurfaceContainerHigh))
                        g.FillPath(brush, path);

                    int fillWidth = Math.Max(10, (int)(trackWidth * (double)(value / max)));
                    var fill = new Rectangle(trackX, track.Y, fillWidth, 10);
                    using (var path = Theme.RoundedRect(fill, 5))
                    using (var brush = new SolidBrush(Theme.Primary))
                        g.FillPath(brush, path);
                }

                TextRenderer.DrawText(g, value.ToString("C0"), Theme.BodyMedium,
                    new Rectangle(Width - 20 - valueWidth, y, valueWidth, rowHeight),
                    Theme.OnSurface, FlagRight);
            }
        }
    }

    public sealed class ListRow
    {
        public Bitmap? Thumb;
        public string Primary = "", Secondary = "", Trailing = "";
        public Color TrailingColor = Theme.OnSurfaceVariant;
        public Color? ChipFill;            // when set, the trailing text is drawn as a chip
        public object? Tag;
    }

    // A short list of rows with optional thumbnails; rows are clickable
    public sealed class ListCard : DashCard
    {
        private const int RowHeight = 44, FirstRow = 46;

        private List<ListRow> _rows = new();
        private int _hover = -1;

        public string EmptyText = "Nothing to show yet.";
        public event Action<ListRow>? RowClicked;

        public ListCard() { Size = new Size(380, 280); }

        public void SetRows(IEnumerable<ListRow> rows)
        {
            _rows = rows.ToList();
            _hover = -1;
            Invalidate();
        }

        private int VisibleRows => Math.Max(1, (Height - FirstRow - 12) / RowHeight);

        private int RowAt(Point p)
        {
            if (p.Y < FirstRow) return -1;
            int i = (p.Y - FirstRow) / RowHeight;
            return i < Math.Min(_rows.Count, VisibleRows) ? i : -1;
        }

        protected override void DrawContent(Graphics g)
        {
            TextRenderer.DrawText(g, Title, Theme.LabelLarge,
                new Rectangle(20, 14, Width - 40, 22), Theme.OnSurface, FlagLeft);

            if (_rows.Count == 0)
            {
                DrawEmpty(g, EmptyText, new Rectangle(20, FirstRow, Width - 40, Height - FirstRow - 16));
                return;
            }

            for (int i = 0; i < _rows.Count && i < VisibleRows; i++)
            {
                var row = _rows[i];
                var bounds = new Rectangle(8, FirstRow + i * RowHeight, Width - 16, RowHeight);

                if (i == _hover)
                {
                    using var path = Theme.RoundedRect(bounds, 10);
                    using var brush = new SolidBrush(
                        Theme.Blend(Theme.SurfaceContainerLow, Theme.OnSurface, 0.06));
                    g.FillPath(brush, path);
                }

                int x = 16;
                if (row.Thumb != null)
                {
                    g.DrawImage(row.Thumb, x, bounds.Y + (RowHeight - 36) / 2, 36, 36);
                    x += 36 + 12;
                }

                int reserved = 0;
                if (row.Trailing != "")
                {
                    int textWidth = TextRenderer.MeasureText(row.Trailing, Theme.LabelMedium).Width;
                    int width = textWidth + (row.ChipFill != null ? 24 : 0);
                    var trail = new Rectangle(Width - 16 - width, bounds.Y + (RowHeight - 24) / 2, width, 24);

                    if (row.ChipFill != null)
                    {
                        using var path = Theme.RoundedRect(trail, 8);
                        using var brush = new SolidBrush(row.ChipFill.Value);
                        g.FillPath(brush, path);
                        TextRenderer.DrawText(g, row.Trailing, Theme.LabelMedium, trail,
                            row.TrailingColor, FlagCenter);
                    }
                    else
                    {
                        TextRenderer.DrawText(g, row.Trailing, Theme.LabelMedium, trail,
                            row.TrailingColor, FlagRight);
                    }

                    reserved = width + 12;
                }

                int available = Width - x - 16 - reserved;
                TextRenderer.DrawText(g, row.Primary, Theme.BodyMedium,
                    new Rectangle(x, bounds.Y + 4, available, 20), Theme.OnSurface, FlagLeft);
                TextRenderer.DrawText(g, row.Secondary, Theme.LabelSmall,
                    new Rectangle(x, bounds.Y + 23, available, 16), Theme.OnSurfaceVariant, FlagLeft);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            int index = RowAt(e.Location);
            Cursor = index >= 0 ? Cursors.Hand : Cursors.Default;
            if (index != _hover) { _hover = index; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);

            int index = RowAt(e.Location);
            if (e.Button == MouseButtons.Left && index >= 0)
                RowClicked?.Invoke(_rows[index]);
        }
    }
}