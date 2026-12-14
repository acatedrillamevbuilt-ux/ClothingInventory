using Microsoft.Data.SqlClient;
using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    public enum StaffEditMode { FirstManager, Add, Edit, ResetPin }

    public class StaffEditDialog : Form
    {
        private readonly StaffService _staff;
        private readonly StaffEditMode _mode;
        private readonly StaffMember? _target;

        private readonly Label lblTitle = new() { Name = "lblTitle", AutoSize = false };
        private readonly Label lblHint = new() { Name = "lblHint", AutoSize = false };
        private readonly TextBox txtName = new() { Name = "txtName", MaxLength = 40 };
        private readonly DropdownField ddRole = new() { Name = "ddRole", Placeholder = "Choose a role" };
        private readonly TextBox txtPin = new() { Name = "txtPin", UseSystemPasswordChar = true, MaxLength = 12 };
        private readonly TextBox txtConfirm = new() { Name = "txtConfirm", UseSystemPasswordChar = true, MaxLength = 12 };
        private readonly Button btnCancel = new() { Name = "btnCancel", Text = "Cancel" };
        private readonly Button btnSave = new() { Name = "btnSave" };

        // The person that was created or changed (filled in after a successful save)
        public StaffMember? Saved;

        public StaffEditDialog(StaffEditMode mode, StaffService staff, StaffMember? target = null)
        {
            _mode = mode;
            _staff = staff;
            _target = target;

            Text = "Clothing Store Inventory";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(420, 420);

            Controls.AddRange(new Control[] { lblTitle, lblHint, btnCancel, btnSave });
            Theme.Apply(this, Theme.SurfaceContainerHigh);

            string title, hint, saveText;
            switch (mode)
            {
                case StaffEditMode.FirstManager:
                    title = "Set up the manager account";
                    hint = "Staff accounts are now personal. This first account can add the rest of the team.";
                    saveText = "Create account";
                    break;
                case StaffEditMode.Add:
                    title = "Add a staff member";
                    hint = "They will sign in with their name and this PIN.";
                    saveText = "Add staff";
                    break;
                case StaffEditMode.Edit:
                    title = "Edit staff member";
                    hint = "Managers can add staff, reset PINs and see every shift.";
                    saveText = "Save";
                    break;
                default:
                    title = $"Reset PIN for {target?.Name}";
                    hint = "Choose a new PIN and tell them privately.";
                    saveText = "Reset PIN";
                    break;
            }

            lblTitle.Text = title;
            lblTitle.Font = Theme.TitleLarge;
            lblTitle.SetBounds(24, 24, 372, 32);

            var hintSize = TextRenderer.MeasureText(hint, Theme.BodyMedium,
                new Size(372, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            lblHint.Text = hint;
            lblHint.ForeColor = Theme.OnSurfaceVariant;
            lblHint.SetBounds(24, 60, 372, hintSize.Height + 4);

            int y = 60 + hintSize.Height + 24;

            if (mode is StaffEditMode.FirstManager or StaffEditMode.Add or StaffEditMode.Edit)
                y = Theme.Field(this, "Name", txtName, 24, y, 372);

            if (mode is StaffEditMode.Add or StaffEditMode.Edit)
            {
                ddRole.SetItems(new[] { "Staff", "Manager" });
                y = Theme.Field(this, "Role", ddRole, 24, y, 372);
            }

            if (mode is StaffEditMode.FirstManager or StaffEditMode.Add or StaffEditMode.ResetPin)
            {
                y = Theme.Field(this, mode == StaffEditMode.ResetPin ? "New PIN" : "PIN", txtPin, 24, y, 372);
                y = Theme.Field(this, "Confirm PIN", txtConfirm, 24, y, 372);
            }

            if (mode == StaffEditMode.Edit && target != null)
            {
                txtName.Text = target.Name;
                ddRole.Value = target.Role;
            }

            btnSave.Text = saveText;
            int saveWidth = Math.Max(120, TextRenderer.MeasureText(saveText, Theme.LabelLarge).Width + 44);
            btnSave.SetBounds(396 - saveWidth, y, saveWidth, 40);
            btnCancel.SetBounds(396 - saveWidth - 8 - 100, y, 100, 40);
            Theme.StyleButton(btnSave, M3Button.Filled, "");
            Theme.StyleButton(btnCancel, M3Button.Text, "");

            ClientSize = new Size(420, y + 40 + 24);

            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;
            AcceptButton = btnSave;
            btnSave.Click += (s, e) => Save();

            Shown += (s, e) =>
            {
                if (mode == StaffEditMode.ResetPin) txtPin.Focus();
                else txtName.Focus();
            };
        }

        private Control FieldFor(string field) => field switch
        {
            "name" => txtName,
            "role" => ddRole,
            "pin" => txtPin,
            _ => txtName
        };

        private void Save()
        {
            foreach (var c in new Control[] { txtName, ddRole, txtPin, txtConfirm })
                Theme.SetError(c, null);

            bool needsPin = _mode is StaffEditMode.FirstManager or StaffEditMode.Add or StaffEditMode.ResetPin;
            if (needsPin && txtPin.Text != txtConfirm.Text)
            {
                Theme.SetError(txtConfirm, "PINs don't match");
                txtConfirm.Focus();
                return;
            }

            if (_mode is StaffEditMode.Add or StaffEditMode.Edit && ddRole.Value == "")
            {
                Theme.SetError(ddRole, "Choose a role");
                ddRole.Focus();
                return;
            }

            StaffResult result;
            try
            {
                result = _mode switch
                {
                    StaffEditMode.FirstManager => _staff.CreateFirstManager(txtName.Text, txtPin.Text),
                    StaffEditMode.Add => _staff.AddStaff(txtName.Text, ddRole.Value, txtPin.Text),
                    StaffEditMode.Edit => _staff.UpdateStaff(_target!.Id, txtName.Text, ddRole.Value),
                    _ => _staff.ResetPin(_target!.Id, txtPin.Text)
                };
            }
            catch (SqlException)
            {
                Theme.Snack(this, "Can't reach the database. Nothing was saved.", true);
                return;
            }

            if (!result.Success)
            {
                if (result.Field == "")
                {
                    Theme.Snack(this, result.Message, true);
                }
                else
                {
                    var field = FieldFor(result.Field);
                    Theme.SetError(field, result.Message);
                    field.Focus();
                }
                return;
            }

            Saved = _mode == StaffEditMode.FirstManager
                ? _staff.ActiveStaff().FirstOrDefault()
                : _target;

            DialogResult = DialogResult.OK;
        }
    }
}