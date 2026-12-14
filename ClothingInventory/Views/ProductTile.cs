using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Views
{
    // One product in the shop grid: photo, name, price and stock status
    public sealed class ProductTile : DashCard
    {
        public readonly Product Item;

        public ProductTile(Product product)
        {
            Item = product;
            Size = new Size(216, 316);
            Margin = new Padding(8);
            AccessibleName = product.Name;
            MakeClickable();
        }

        protected override void DrawContent(Graphics g)
        {
            bool soldOut = Item.Quantity <= 0;
            var photo = new Rectangle(12, 12, Width - 24, Width - 24);

            g.DrawImage(ImageStore.Thumb(Item.ImagePath, Item.Name, photo.Width, 12), photo);

            if (soldOut)
            {
                using var path = Theme.RoundedRect(
                    new Rectangle(photo.X, photo.Y, photo.Width - 1, photo.Height - 1), 12);
                using var veil = new SolidBrush(Color.FromArgb(150, Theme.SurfaceContainerLow));
                g.FillPath(veil, path);
            }
            else if (ProductBadges.IsNew(Item))
            {
                GridBadges.Chip(g, "New", photo.X + 10, photo.Y + 10,
                    Theme.PrimaryContainer, Theme.OnPrimaryContainer);
            }
            else if (ProductBadges.IsRestocked(Item))
            {
                GridBadges.Chip(g, "Restocked", photo.X + 10, photo.Y + 10,
                    Theme.SuccessContainer, Theme.OnSuccessContainer);
            }

            int y = photo.Bottom + 10;
            Color main = soldOut ? Theme.OnSurfaceVariant : Theme.OnSurface;

            TextRenderer.DrawText(g, Item.Name, Theme.BodyLarge,
                new Rectangle(16, y, Width - 32, 24), main, FlagLeft);
            TextRenderer.DrawText(g, $"Size {Item.Size}  \u00B7  {Item.Color}", Theme.BodyMedium,
                new Rectangle(16, y + 24, Width - 32, 20), Theme.OnSurfaceVariant, FlagLeft);

            int bottom = y + 56;
            TextRenderer.DrawText(g, Item.Price.ToString("C2"), Theme.TitleMedium,
                new Rectangle(16, bottom, 110, 28), main, FlagLeft);

            // Status on the right: a chip when it is sold out or running low
            string text;
            Color fill, on;
            if (soldOut)
            {
                text = "Sold out";
                fill = Theme.ErrorContainer;
                on = Theme.OnErrorContainer;
            }
            else if (Item.Quantity <= InventoryService.LowStockLevel)
            {
                text = $"{Item.Quantity} left";
                fill = Theme.WarningContainer;
                on = Theme.OnWarningContainer;
            }
            else
            {
                TextRenderer.DrawText(g, "In stock", Theme.LabelMedium,
                    new Rectangle(Width - 16 - 90, bottom + 2, 90, 24), Theme.Success, FlagRight);
                return;
            }

            var size = TextRenderer.MeasureText(text, Theme.LabelMedium);
            var chip = new Rectangle(Width - 16 - (size.Width + 24), bottom + 2, size.Width + 24, 24);

            using (var path = Theme.RoundedRect(chip, 8))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);

            TextRenderer.DrawText(g, text, Theme.LabelMedium, chip, on, FlagCenter);
        }
    }
}