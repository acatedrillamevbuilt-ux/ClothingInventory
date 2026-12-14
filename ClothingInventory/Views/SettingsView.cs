using ClothingInventory.Forms;
using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Views
{
    public class SettingsView : UserControl
    {
        private readonly StaffMember _me;
        private readonly StaffService _staff = new StaffService();

        // ----- Your PIN -----
        private readonly Label lblHeading = new() { Name = "lblHeading", Text = "Your PIN", AutoSize = false };
        private readonly Label lblHelp = new()
        {
            Name = "lblHelp",
            AutoSize = false,
            Text = "Your PIN is personal: sales and shifts are recorded under your name. Use 4 to 12 digits and " +
                   "avoid obvious ones like 1234 or 0000. After 5 wrong attempts your sign-in locks for a short time."
        };
        private readonly TextBox txtCurrent = new() { Name = "txtCurrentPin", UseSystemPasswordChar = true, MaxLength = 12 };
        private readonly TextBox txtNew = new() { Name = "txtNewPin", UseSystemPasswordChar = true, MaxLength = 12 };
        private readonly TextBox txtConfirm = new() { Name = "txtConfirmPin", UseSystemPasswordChar = true, MaxLength = 12 };
        private readonly Button btnChangePin = new() { Name = "btnChangePin", Text = "Change PIN" };

        // ----- Team (managers only) -----
        private readonly Label lblTeam = new() { Name = "lblTeam", Text = "Team", AutoSize = false };
        private readonly Label lblNoTeam = new()
        {
            Name = "lblNoTeam",
            AutoSize = false,
            Text = "Only managers can add staff, reset PINs or see every shift."
        };
        private readonly Button btnAddStaff = new() { Name = "btnAddStaff", Text = "Add staff" };
        private readonly Button btnEditStaff = new() { Name = "btnEditStaff", Text = "Edit" };
        private readonly Button btnResetPin = new() { Name = "btnResetPin", Text = "Reset PIN" };
        private readonly Button btnToggleActive = new() { Name = "btnToggleActive", Text = "Deactivate" };
        private readonly DataGridView dgvTeam = new() { Name = "dgvTeam" };

        public SettingsView(StaffMember me)
        {
            _me = me;

            Size = new Size(1112, 636);
            BackColor = Theme.Surface;
            Font = Theme.BodyMedium;

            Controls.AddRange(new Control[]
            {
                lblHeading, lblHelp, btnChangePin,
                lblTeam, lblNoTeam, btnAddStaff, btnEditStaff, btnResetPin, btnToggleActive, dgvTeam
            });
            Theme.StyleControls(this);

            // ----- Left column: change my own PIN -----
            lblHeading.Font = Theme.TitleMedium;
            lblHeading.SetBounds(24, 24, 320, 28);
            lblHelp.ForeColor = Theme.OnSurfaceVariant;
            lblHelp.SetBounds(24, 56, 320, 92);

            int y = 160;
            y = Theme.Field(this, "Current PIN", txtCurrent, 24, y, 320);
            y = Theme.Field(this, "New PIN", txtNew, 24, y, 320);
            y = Theme.Field(this, "Confirm new PIN", txtConfirm, 24, y, 320);
            btnChangePin.SetBounds(24, y, 140, 40);
            btnChangePin.Click += (s, e) => ChangeOwnPin();

            // ----- Right column: the team -----
            const int teamX = 392;
            int teamWidth = Width - teamX - 24;

            lblTeam.Font = Theme.TitleMedium;
            lblTeam.SetBounds(teamX, 24, 300, 28);

            lblNoTeam.ForeColor = Theme.OnSurfaceVariant;
            lblNoTeam.SetBounds(teamX, 60, teamWidth, 24);

            btnAddStaff.SetBounds(teamX, 60, 130, 40);
            btnEditStaff.SetBounds(teamX + 138, 60, 100, 40);
            btnResetPin.SetBounds(teamX + 246, 60, 130, 40);
            btnToggleActive.SetBounds(teamX + 384, 60, 140, 40);
            Theme.StyleButton(btnAddStaff, M3Button.Filled, "\uE710");
            Theme.StyleButton(btnEditStaff, M3Button.Tonal, "\uE70F");
            Theme.StyleButton(btnResetPin, M3Button.Tonal, "");
            Theme.StyleButton(btnToggleActive, M3Button.Outlined, "");

            dgvTeam.SetBounds(teamX, 112, teamWidth, Height - 112 - 24);
            dgvTeam.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvTeam.ReadOnly = true;
            dgvTeam.AllowUserToAddRows = false;
            dgvTeam.MultiSelect = false;
            dgvTeam.SelectionChanged += (s, e) => UpdateButtons();

            btnAddStaff.Click += (s, e) => OpenDialog(StaffEditMode.Add, null);
            btnEditStaff.Click += (s, e) => OpenDialog(StaffEditMode.Edit, SelectedMember());
            btnResetPin.Click += (s, e) => OpenDialog(StaffEditMode.ResetPin, SelectedMember());
            btnToggleActive.Click += (s, e) => ToggleActive();

            bool manager = me.IsManager;
            lblTeam.Visible = manager;
            btnAddStaff.Visible = manager;
            btnEditStaff.Visible = manager;
            btnResetPin.Visible = manager;
            btnToggleActive.Visible = manager;
            dgvTeam.Visible = manager;
            lblNoTeam.Visible = !manager;
            if (!manager) lblTeam.Visible = true;

            Dock = DockStyle.Fill;
        }

        // Called whenever this tab is opened: never leave PINs sitting in the boxes
        public void Reload()
        {
            foreach (var box in new[] { txtCurrent, txtNew, txtConfirm })
            {
                box.Clear();
                Theme.SetError(box, null);
            }

            if (_me.IsManager) LoadTeam();
        }

        // ---------- Your own PIN ----------
        private void ChangeOwnPin()
        {
            foreach (var box in new[] { txtCurrent, txtNew, txtConfirm })
                Theme.SetError(box, null);

            Control? first = null;
            void Fail(Control c, string message)
            {
                Theme.SetError(c, message);
                first ??= c;
            }

            if (txtCurrent.Text == "") Fail(txtCurrent, "Enter your current PIN");

            string? rule = PinService.CheckRules(txtNew.Text);
            if (rule != null) Fail(txtNew, rule);
            if (txtConfirm.Text != txtNew.Text) Fail(txtConfirm, "PINs don't match");

            if (first != null)
            {
                first.Focus();
                return;
            }

            StaffResult result;
            try
            {
                result = _staff.ChangeOwnPin(_me.Id, txtCurrent.Text, txtNew.Text);
            }
            catch (Microsoft.Data.SqlClient.SqlException)
            {
                Theme.Snack(this, "Can't reach the database. Nothing was changed.", true);
                return;
            }

            if (!result.Success)
            {
                if (result.Field == "current") Theme.SetError(txtCurrent, result.Message);
                else if (result.Field == "pin") Theme.SetError(txtNew, result.Message);
                else Theme.Snack(this, result.Message, true);
                return;
            }

            Theme.Snack(this, result.Message);
            Reload();
        }

        // ---------- Team ----------
        private void LoadTeam()
        {
            try
            {
                dgvTeam.DataSource = _staff.TeamRows();
            }
            catch (Microsoft.Data.SqlClient.SqlException)
            {
                return;
            }

            if (dgvTeam.Columns["StaffId"] != null)
                dgvTeam.Columns["StaffId"].Visible = false;

            UpdateButtons();
        }

        private TeamRow? SelectedRow() =>
            dgvTeam.SelectedRows.Count > 0 ? dgvTeam.SelectedRows[0].DataBoundItem as TeamRow : null;

        private StaffMember? SelectedMember()
        {
            var row = SelectedRow();
            return row == null ? null : _staff.AllStaff().FirstOrDefault(s => s.Id == row.StaffId);
        }

        private void UpdateButtons()
        {
            var row = SelectedRow();
            bool any = row != null;

            btnEditStaff.Enabled = any;
            btnResetPin.Enabled = any;
            btnToggleActive.Enabled = any;
            btnToggleActive.Text = row != null && row.Status == "Inactive" ? "Reactivate" : "Deactivate";
        }

        private void OpenDialog(StaffEditMode mode, StaffMember? target)
        {
            if (mode != StaffEditMode.Add && target == null) return;

            using var dialog = new StaffEditDialog(mode, _staff, target);
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;

            string message = mode switch
            {
                StaffEditMode.Add => "Staff member added.",
                StaffEditMode.Edit => "Staff member updated.",
                _ => "PIN reset. Tell them privately."
            };

            LoadTeam();
            Theme.Snack(this, message);
        }

        private void ToggleActive()
        {
            var row = SelectedRow();
            if (row == null) return;

            bool activate = row.Status == "Inactive";

            if (!activate)
            {
                bool yes = Theme.Confirm(FindForm()!, $"Deactivate {row.Name}?",
                    "They won't be able to sign in, and any open shift of theirs ends now. Their sales history stays. You can reactivate them later.",
                    "Deactivate", "Cancel");
                if (!yes) return;
            }

            StaffResult result;
            try
            {
                result = _staff.SetActive(row.StaffId, activate, _me.Id);
            }
            catch (Microsoft.Data.SqlClient.SqlException)
            {
                Theme.Snack(this, "Can't reach the database. Nothing was changed.", true);
                return;
            }

            Theme.Snack(this, result.Message, !result.Success);
            if (result.Success) LoadTeam();
        }
    }
}