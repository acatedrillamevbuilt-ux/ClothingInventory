using System.Drawing.Drawing2D;

namespace ClothingInventory.Views
{
    // The cart icon in the shop's top bar, with a round count badge
    public sealed class CartButton : Control
    {
        private static readonly bool HasIcons =
            FontFamily.Families.Any(f => f.Name == "Segoe MDL2 Assets");
        private static readonly Font IconFont = new("Segoe MDL2 Assets", 14F);

        private const TextFormatFlags Flags =
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter;

        private int _count;
        private bool _hover, _down;

        public CartButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Size = new Size(40, 40);
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleName = "Shopping cart";
            AccessibleRole = AccessibleRole.PushButton;
        }

        public void SetCount(int count)
        {
            if (count == _count) return;
            _count = count;
            AccessibleDescription = count == 0 ? "Empty" : $"{count} item(s)";
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color behind = Parent?.BackColor ?? Theme.Surface;
            g.Clear(behind);

            var circle = new Rectangle(0, 0, Width - 1, Height - 1);

            if (_down || _hover)
            {
                using var brush = new SolidBrush(Theme.Blend(behind, Theme.OnSurface, _down ? 0.12 : 0.08));
                g.FillEllipse(brush, circle);
            }

            if (Focused && Control.MouseButtons == MouseButtons.None)
            {
                using var ring = new Pen(Theme.Primary, 2f);
                g.DrawEllipse(ring, Rectangle.Inflate(circle, -3, -3));
            }

            if (HasIcons)
                TextRenderer.DrawText(g, "\uE7BF", IconFont, circle, Theme.OnSurfaceVariant, Flags);
            else
                TextRenderer.DrawText(g, "Cart", Theme.LabelMedium, circle, Theme.OnSurfaceVariant, Flags);

            if (_count > 0)
            {
                string text = _count > 99 ? "99+" : _count.ToString();
                int width = Math.Max(18, TextRenderer.MeasureText(text, Theme.LabelSmall).Width + 10);
                var badge = new Rectangle(Width - width - 1, 1, width, 18);

                using var path = Theme.RoundedRect(badge, 9);
                using var fill = new SolidBrush(Theme.Primary);
                g.FillPath(fill, path);
                TextRenderer.DrawText(g, text, Theme.LabelSmall, badge, Theme.OnPrimary, Flags);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _down = true; Focus(); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override bool IsInputKey(Keys keyData) =>
            keyData is Keys.Enter or Keys.Space || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
            }
        }
    }
}