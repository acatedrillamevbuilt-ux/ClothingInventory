using Microsoft.Data.SqlClient;
using ClothingInventory.Forms;
using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Views
{
    public class ShiftView : UserControl
    {
        private readonly StaffMember _me;
        private readonly ShiftService _shifts = new ShiftService();
        private ShiftInfo? _current;

        private readonly Label lblHeading = new() { Name = "lblHeading", AutoSize = false };
        private readonly GroupBox grpStatus = new() { Name = "grpStatus", Text = "Shift status" };
        private readonly Label lblState = new() { Name = "lblState", AutoSize = false };
        private readonly Label lblDetail = new() { Name = "lblDetail", AutoSize = false };
        private readonly Button btnToggle = new() { Name = "btnToggle", Text = "Clock in" };
        private readonly Button btnEndOther = new() { Name = "btnEndOther", Text = "End their shift" };
        private readonly Label lblRecent = new() { Name = "lblRecent", AutoSize = false };
        private readonly DataGridView dgvShifts = new() { Name = "dgvShifts" };

        public ShiftView(StaffMember me)
        {
            _me = me;

            Size = new Size(1112, 636);
            BackColor = Theme.Surface;
            Font = Theme.BodyMedium;

            grpStatus.Controls.AddRange(new Control[] { lblState, lblDetail, btnToggle, btnEndOther });
            Controls.AddRange(new Control[] { lblHeading, grpStatus, lblRecent, dgvShifts });
            Theme.StyleControls(this);

            const int margin = 24;

            lblHeading.Text = $"Hello, {me.Name}";
            lblHeading.Font = Theme.TitleMedium;
            lblHeading.SetBounds(margin, margin, Width - 2 * margin, 30);

            grpStatus.SetBounds(margin, 68, 600, 164);
            lblState.Font = Theme.TitleLarge;
            lblState.SetBounds(20, 40, 560, 32);
            lblDetail.ForeColor = Theme.OnSurfaceVariant;
            lblDetail.SetBounds(20, 76, 560, 24);
            btnToggle.SetBounds(20, 112, 190, 40);
            btnEndOther.SetBounds(222, 112, 200, 40);
            Theme.StyleButton(btnEndOther, M3Button.Outlined, "");
            btnEndOther.Visible = false;

            lblRecent.Text = me.IsManager ? "Recent shifts (everyone)" : "Your recent shifts";
            lblRecent.Font = Theme.TitleMedium;
            lblRecent.SetBounds(margin, 252, 600, 26);

            dgvShifts.SetBounds(margin, 284, Width - 2 * margin, Height - 284 - margin);
            dgvShifts.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvShifts.ReadOnly = true;
            dgvShifts.AllowUserToAddRows = false;
            dgvShifts.MultiSelect = false;

            btnToggle.Click += (s, e) => Toggle();
            btnEndOther.Click += (s, e) =>
            {
                if (_current != null) ShiftActions.EndShift(FindForm()!, _me, _current);
            };

            ShiftService.Changed += OnShiftChanged;
            Disposed += (s, e) => ShiftService.Changed -= OnShiftChanged;

            Dock = DockStyle.Fill;
        }

        private void OnShiftChanged(object? sender, EventArgs e)
        {
            if (Visible) Reload();
        }

        private void Toggle()
        {
            var form = FindForm();
            if (form == null) return;

            if (_current != null && _current.StaffId == _me.Id) ShiftActions.ClockOut(form, _me);
            else ShiftActions.ClockIn(form, _me);
        }

        // Called whenever this tab is opened, so it shows the latest
        public void Reload()
        {
            List<ShiftRow> rows;
            try
            {
                _current = _shifts.Current();
                rows = _shifts.Recent(_me);
            }
            catch (SqlException)
            {
                lblState.Text = "Can't reach the database";
                lblState.ForeColor = Theme.Error;
                lblDetail.Text = "";
                return;
            }

            bool mine = _current != null && _current.StaffId == _me.Id;

            if (mine)
            {
                lblState.Text = "You're on shift";
                lblState.ForeColor = Theme.Success;
                lblDetail.Text = $"Since {_current!.StartedAt:HH:mm}  \u00B7  {ShiftFormat.Length(DateTime.Now - _current.StartedAt)} so far. Sales are credited to you.";
                btnToggle.Text = "Clock out";
                Theme.StyleButton(btnToggle, M3Button.Tonal, "\uE916");
                btnEndOther.Visible = false;
            }
            else if (_current != null)
            {
                lblState.Text = $"{_current.StaffName} is on shift";
                lblState.ForeColor = Theme.Warning;
                lblDetail.Text = $"Since {_current.StartedAt:HH:mm}. Clock in to take over the till.";
                btnToggle.Text = "Clock in (take over)";
                Theme.StyleButton(btnToggle, M3Button.Filled, "\uE916");
                btnEndOther.Visible = _me.IsManager;
            }
            else
            {
                lblState.Text = "Nobody is on shift";
                lblState.ForeColor = Theme.OnSurfaceVariant;
                lblDetail.Text = "Sales right now aren't credited to anyone. Clock in to start your shift.";
                btnToggle.Text = "Clock in";
                Theme.StyleButton(btnToggle, M3Button.Filled, "\uE916");
                btnEndOther.Visible = false;
            }

            dgvShifts.DataSource = rows;
            if (dgvShifts.Columns["ShiftId"] != null)
                dgvShifts.Columns["ShiftId"].Visible = false;
            if (dgvShifts.Columns["Revenue"] != null)
                dgvShifts.Columns["Revenue"].DefaultCellStyle.Format = "C2";
        }
    }
}