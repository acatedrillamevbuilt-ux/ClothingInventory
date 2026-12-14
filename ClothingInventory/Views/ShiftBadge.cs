using ClothingInventory.Services;

namespace ClothingInventory.Views
{
    // Shows who is on shift. Refreshes by itself and whenever someone clocks in or out.
    public sealed class ShiftBadge : Control
    {
        private const TextFormatFlags Flags =
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis;

        private readonly ShiftService _shifts = new ShiftService();
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 30_000 };
        private string _text = "";
        private bool _on;

        public ShiftBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Size = new Size(300, 28);
            TabStop = false;
            AccessibleName = "Who is on shift";

            ShiftService.Changed += OnChanged;
            _timer.Tick += (s, e) => Reload();
            _timer.Start();
            Reload();
        }

        private void OnChanged(object? sender, EventArgs e) => Reload();

        public void Reload()
        {
            try
            {
                var current = _shifts.Current();
                _on = current != null;
                _text = current == null
                    ? "Nobody on shift"
                    : $"On shift: {current.StaffName}  \u00B7  since {current.StartedAt:HH:mm}";
                AccessibleDescription = _text;
            }
            catch
            {
                // A badge must never stop the shop from working; keep the last text
            }

            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Parent?.BackColor ?? Theme.Surface);

            if (_text == "") return;

            int textWidth = Math.Min(Width - 28, TextRenderer.MeasureText(_text, Theme.LabelMedium).Width);
            int x = Width - textWidth - 4;

            TextRenderer.DrawText(g, _text, Theme.LabelMedium,
                new Rectangle(x, 0, textWidth + 2, Height), Theme.OnSurfaceVariant, Flags);

            using var dot = new SolidBrush(_on ? Theme.Success : Theme.Outline);
            g.FillEllipse(dot, x - 16, Height / 2 - 4, 8, 8);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ShiftService.Changed -= OnChanged;
                _timer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}