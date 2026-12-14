using Microsoft.Data.SqlClient;
using ClothingInventory.Models;
using ClothingInventory.Services;

namespace ClothingInventory.Forms
{
    // "Who are you?" plus a PIN
    public class StaffSignInDialog : Form
    {
        private readonly StaffService _staff;
        private readonly List<StaffMember> _people;

        private readonly Label lblTitle = new() { Name = "lblTitle", Text = "Staff sign-in", AutoSize = false };
        private readonly Label lblHint = new() { Name = "lblHint", AutoSize = false };
        private readonly DropdownField ddWho = new() { Name = "ddWho", Placeholder = "Choose your name" };
        private readonly TextBox txtPin = new() { Name = "txtPin", UseSystemPasswordChar = true, MaxLength = 12 };
        private readonly Button btnCancel = new() { Name = "btnCancel", Text = "Cancel" };
        private readonly Button btnSignIn = new() { Name = "btnSignIn", Text = "Sign in" };

        public StaffMember? Member;

        public StaffSignInDialog(StaffService staff)
        {
            _staff = staff;
            _people = staff.ActiveStaff();

            Text = "Staff sign-in";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(420, 360);

            Controls.AddRange(new Control[] { lblTitle, lblHint, btnCancel, btnSignIn });
            Theme.Apply(this, Theme.SurfaceContainerHigh);

            lblTitle.Font = Theme.TitleLarge;
            lblTitle.SetBounds(24, 24, 372, 32);
            lblHint.Text = "Choose your name and enter your PIN.";
            lblHint.ForeColor = Theme.OnSurfaceVariant;
            lblHint.SetBounds(24, 60, 372, 22);

            ddWho.SetItems(_people.Select(p => p.Name));
            int y = Theme.Field(this, "Who are you?", ddWho, 24, 96, 372);
            y = Theme.Field(this, "PIN", txtPin, 24, y, 372);

            var forgot = new Label
            {
                Text = "Forgot your PIN? Ask a manager to reset it.",
                Font = Theme.LabelMedium,
                ForeColor = Theme.OnSurfaceVariant,
                AutoSize = false,
                Bounds = new Rectangle(24, y, 372, 20)
            };
            Controls.Add(forgot);
            y += 36;

            btnSignIn.SetBounds(396 - 120, y, 120, 40);
            btnCancel.SetBounds(396 - 120 - 8 - 100, y, 100, 40);
            Theme.StyleButton(btnSignIn, M3Button.Filled, "");
            Theme.StyleButton(btnCancel, M3Button.Text, "");

            ClientSize = new Size(420, y + 40 + 24);

            btnCancel.DialogResult = DialogResult.Cancel;
            CancelButton = btnCancel;
            AcceptButton = btnSignIn;
            btnSignIn.Click += (s, e) => TrySignIn();

            // With only one person, skip the dropdown
            if (_people.Count == 1) ddWho.Value = _people[0].Name;
            Shown += (s, e) => (ddWho.Value == "" ? (Control)ddWho : txtPin).Focus();
        }

        private void TrySignIn()
        {
            Theme.SetError(ddWho, null);
            Theme.SetError(txtPin, null);

            var person = _people.FirstOrDefault(p =>
                string.Equals(p.Name, ddWho.Value, StringComparison.OrdinalIgnoreCase));

            if (person == null)
            {
                Theme.SetError(ddWho, "Choose your name");
                ddWho.Focus();
                return;
            }

            if (txtPin.Text == "")
            {
                Theme.SetError(txtPin, "Enter your PIN");
                txtPin.Focus();
                return;
            }

            SignInResult result;
            try
            {
                result = _staff.SignIn(person.Id, txtPin.Text);
            }
            catch (SqlException)
            {
                Theme.SetError(txtPin, "Can't reach the database");
                return;
            }

            switch (result.Result)
            {
                case PinResult.Ok:
                    Member = result.Member;
                    DialogResult = DialogResult.OK;
                    break;

                case PinResult.Locked:
                    txtPin.Clear();
                    Theme.SetError(txtPin, $"Locked for {PinService.Describe(result.LockFor)}");
                    break;

                default:
                    txtPin.Clear();
                    Theme.SetError(txtPin, $"Incorrect PIN. {result.AttemptsLeft} attempt(s) left");
                    txtPin.Focus();
                    break;
            }
        }
    }
}