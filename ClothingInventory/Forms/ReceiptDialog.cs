using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    // Shown after a purchase: order number, what was bought and the total
    public class ReceiptDialog : Form
    {
        private readonly Label lblThanks = new() { Name = "lblThanks", Text = "Thank you for your purchase!", AutoSize = false };
        private readonly Label lblOrder = new() { Name = "lblOrder", AutoSize = false };
        private readonly DataGridView dgvLines = new() { Name = "dgvLines" };
        private readonly Label lblTotal = new() { Name = "lblTotal", AutoSize = false, TextAlign = ContentAlignment.MiddleRight };
        private readonly Label lblHelp = new() { Name = "lblHelp", AutoSize = false };
        private readonly Button btnDone = new() { Name = "btnDone", Text = "Done" };

        public ReceiptDialog(CheckoutResult result)
        {
            Text = "Receipt";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(680, 540);

            Controls.AddRange(new Control[] { lblThanks, lblOrder, dgvLines, lblTotal, lblHelp, btnDone });
            Theme.Apply(this);

            lblThanks.Font = Theme.TitleLarge;
            lblThanks.SetBounds(24, 20, 632, 36);

            lblOrder.ForeColor = Theme.OnSurfaceVariant;
            lblOrder.Text = $"Order {result.OrderNo}   \u00B7   {result.At:d MMM yyyy, HH:mm}";
            lblOrder.SetBounds(24, 60, 632, 24);

            dgvLines.SetBounds(24, 100, 632, 312);
            dgvLines.ReadOnly = true;
            dgvLines.AllowUserToAddRows = false;
            dgvLines.MultiSelect = false;
            dgvLines.DataSource = result.Lines;

            Rename("Quantity", "Qty", 12);
            Rename("UnitPrice", "Price", 18);
            Rename("Total", "Total", 18);
            Rename("Item", "Item", 40);
            Rename("Details", "Details", 30);
            foreach (var name in new[] { "UnitPrice", "Total" })
                if (dgvLines.Columns[name] != null)
                    dgvLines.Columns[name].DefaultCellStyle.Format = "C2";

            lblTotal.Font = Theme.TitleLarge;
            lblTotal.Text = $"Total  {result.Total:C2}";
            lblTotal.SetBounds(24, 424, 632, 36);

            lblHelp.ForeColor = Theme.OnSurfaceVariant;
            lblHelp.Text = "Keep this order number if you need help with your purchase.";
            lblHelp.SetBounds(24, 484, 440, 24);

            btnDone.SetBounds(516, 476, 140, 40);
            Theme.StyleButton(btnDone, M3Button.Filled, "\uE73E");
            btnDone.DialogResult = DialogResult.OK;
            AcceptButton = btnDone;
            CancelButton = btnDone;
        }

        private void Rename(string column, string header, float weight)
        {
            var c = dgvLines.Columns[column];
            if (c == null) return;
            c.HeaderText = header;
            c.FillWeight = weight;
        }
    }
}