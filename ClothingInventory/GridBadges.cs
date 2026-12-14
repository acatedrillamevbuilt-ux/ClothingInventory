using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory
{
    // The small "New" and "Restocked" chips in product tables (and on shop cards)
    public static class GridBadges
    {
        private const TextFormatFlags Flags =
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter;

        // Draws one chip and returns its width
        public static int Chip(Graphics g, string text, int x, int y, Color fill, Color on)
        {
            int width = TextRenderer.MeasureText(text, Theme.LabelMedium).Width + 20;
            var rect = new Rectangle(x, y, width, 22);

            var smoothing = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            using (var path = Theme.RoundedRect(rect, 8))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);

            g.SmoothingMode = smoothing;
            TextRenderer.DrawText(g, text, Theme.LabelMedium, rect, on, Flags);
            return width;
        }

        // Call once per product table, after Photos.AddToGrid
        public static void Add(DataGridView g)
        {
            g.DataBindingComplete += (s, e) =>
            {
                if (g.Columns.Count == 0 || g.Columns.Contains("Updates")) return;

                var name = g.Columns["Name"];
                if (name == null) return;

                var column = new DataGridViewTextBoxColumn
                {
                    Name = "Updates",
                    HeaderText = "Updates",
                    ReadOnly = true,
                    AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                    Width = 176,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                };
                g.Columns.Insert(name.Index + 1, column);
            };

            // Hover a chip for the details
            g.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= g.RowCount || e.ColumnIndex < 0) return;
                if (g.Columns[e.ColumnIndex].Name != "Updates") return;
                if (g.Rows[e.RowIndex].DataBoundItem is not Product p) return;

                g.Rows[e.RowIndex].Cells[e.ColumnIndex].ToolTipText = ProductBadges.Describe(p);
            };

            g.RowPostPaint += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= g.RowCount) return;

                var column = g.Columns["Updates"];
                if (column == null || !column.Visible) return;
                if (g.Rows[e.RowIndex].DataBoundItem is not Product p) return;

                bool isNew = ProductBadges.IsNew(p);
                bool restocked = ProductBadges.IsRestocked(p);
                if (!isNew && !restocked) return;

                var cell = g.GetCellDisplayRectangle(column.Index, e.RowIndex, false);
                if (cell.Width <= 0 || cell.Height <= 0) return;

                int x = cell.X + 12;
                int y = cell.Y + (cell.Height - 22) / 2;

                if (isNew)
                    x += Chip(e.Graphics, "New", x, y, Theme.PrimaryContainer, Theme.OnPrimaryContainer) + 6;

                if (restocked)
                    Chip(e.Graphics, "Restocked", x, y, Theme.SuccessContainer, Theme.OnSuccessContainer);
            };
        }
    }
}