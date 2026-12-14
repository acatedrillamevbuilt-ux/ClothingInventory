using Microsoft.Data.SqlClient;
using ClothingInventory.Models;
using ClothingInventory.Services;
using ClothingInventory.Views;

namespace ClothingInventory.Forms
{
    public partial class StaffForm : Form
    {
        private const int DashboardTab = 0, SearchTab = 1, InventoryTab = 2, SalesTab = 3, ShiftTab = 4, SettingsTab = 5;

        private readonly StaffMember _me;
        private readonly ShiftService _shifts = new ShiftService();

        private readonly Panel _content = new() { Dock = DockStyle.Fill };
        private readonly NavRail _rail = new();
        private readonly DashboardView _dashboard = new();
        private readonly SearchView _search = new();
        private readonly InventoryView _inventory = new();
        private readonly SalesView _sales = new();
        private readonly ShiftView _shift;
        private readonly SettingsView _settings;

        private readonly Button btnClock = new() { Name = "btnClock", Text = "Clock in" };
        private readonly Button btnSignOut = new() { Name = "btnSignOut", Text = "Sign out" };
        private Panel? _bar;
        private Label? _subtitle;

        public StaffForm()
        {
            InitializeComponent();

            _me = StaffSession.Current ?? throw new InvalidOperationException("Nobody is signed in.");
            _shift = new ShiftView(_me);
            _settings = new SettingsView(_me);

            Text = "Staff";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1200, 730);
            Theme.Apply(this);

            _content.BackColor = Theme.Surface;
            _content.Controls.Add(_dashboard);
            _content.Controls.Add(_search);
            _content.Controls.Add(_inventory);
            _content.Controls.Add(_sales);
            _content.Controls.Add(_shift);
            _content.Controls.Add(_settings);

            _rail.AddItem("\uE80F", "Dashboard");
            _rail.AddItem("\uE721", "Search");
            _rail.AddItem("\uE8F1", "Inventory");
            _rail.AddItem("\uE81C", "Sales");
            _rail.AddItem("\uE916", "Shift");
            _rail.AddItem("\uE713", "Settings");

            // Leaving Inventory with unsaved edits asks first
            _rail.CanLeave = target =>
                _rail.SelectedIndex != InventoryTab || target == InventoryTab || _inventory.ConfirmLeave();
            _rail.SelectedIndexChanged += (s, e) => ShowView(_rail.SelectedIndex);

            // Clicks on the dashboard open the screen behind them
            _dashboard.OpenSales += (s, e) => _rail.SelectedIndex = SalesTab;
            _dashboard.OpenInventory += (s, e) => _rail.SelectedIndex = InventoryTab;
            _dashboard.OpenLowStock += (s, e) =>
            {
                _rail.SelectedIndex = SearchTab;
                _search.ShowLowStock();
            };
            _dashboard.OpenSearch += name =>
            {
                _rail.SelectedIndex = SearchTab;
                _search.ShowSearch(name);
            };
            _dashboard.OpenProduct += id =>
            {
                _rail.SelectedIndex = InventoryTab;
                _inventory.SelectProduct(id);
            };

            // Add order matters for docking: content first, then the rail, then the app bar
            Controls.Add(_content);
            Controls.Add(_rail);
            Theme.AddAppBar(this, "Staff", $"Signed in as {_me.Name}");
            _content.BringToFront();

            // Clock in/out and sign out live in the top bar
            _bar = Controls["m3AppBar"] as Panel;
            if (_bar != null)
            {
                _subtitle = _bar.Controls.OfType<Label>().Skip(1).FirstOrDefault();

                btnClock.Size = new Size(150, 40);
                btnSignOut.Size = new Size(110, 40);
                _bar.Controls.Add(btnClock);
                _bar.Controls.Add(btnSignOut);
                Theme.StyleButton(btnClock, M3Button.Filled, "\uE916");
                Theme.StyleButton(btnSignOut, M3Button.Outlined, "");

                _bar.Resize += (s, e) => PlaceBarButtons();
                PlaceBarButtons();
            }

            btnClock.Click += (s, e) => ToggleShift();
            btnSignOut.Click += (s, e) => Close();

            ShiftService.Changed += OnShiftChanged;
            Activated += (s, e) => UpdateShiftState();

            // Closing the window with unsaved edits asks first, then asks about the shift
            FormClosing += (s, e) =>
            {
                if (e.CloseReason == CloseReason.WindowsShutDown) return;

                if (!_inventory.ConfirmLeave())
                {
                    e.Cancel = true;
                    return;
                }

                AskClockOut();
            };
            FormClosed += (s, e) =>
            {
                ShiftService.Changed -= OnShiftChanged;
                StaffSession.Current = null;
            };

            Theme.Finish(this, escapeCloses: false);

            _rail.SelectedIndex = DashboardTab;
            UpdateShiftState();
        }

        private void PlaceBarButtons()
        {
            if (_bar == null) return;

            btnSignOut.Location = new Point(_bar.Width - 24 - btnSignOut.Width, 12);
            btnClock.Location = new Point(btnSignOut.Left - 12 - btnClock.Width, 12);
        }

        private void OnShiftChanged(object? sender, EventArgs e) => UpdateShiftState();

        // The top bar always says who is signed in and who is on shift
        private void UpdateShiftState()
        {
            ShiftInfo? current;
            try
            {
                current = _shifts.Current();
            }
            catch (SqlException)
            {
                return;
            }

            bool mine = current != null && current.StaffId == _me.Id;

            btnClock.Text = mine ? "Clock out" : "Clock in";
            Theme.StyleButton(btnClock, mine ? M3Button.Tonal : M3Button.Filled, "\uE916");

            string state = mine ? $"On shift since {current!.StartedAt:HH:mm}"
                         : current != null ? $"{current.StaffName} is on shift"
                         : "Not on shift";

            if (_subtitle != null)
                _subtitle.Text = $"Signed in as {_me.Name} ({_me.Role})  \u00B7  {state}";
        }

        private void ToggleShift()
        {
            try
            {
                var current = _shifts.Current();
                if (current != null && current.StaffId == _me.Id) ShiftActions.ClockOut(this, _me);
                else ShiftActions.ClockIn(this, _me);
            }
            catch (SqlException)
            {
                Theme.Snack(this, "Can't reach the database. Please try again.", true);
            }
        }

        // Leaving while still clocked in: offer to clock out
        private void AskClockOut()
        {
            try
            {
                var current = _shifts.Current();
                if (current == null || current.StaffId != _me.Id) return;

                bool yes = Theme.Confirm(this, "You're still on shift",
                    "Clock out before you leave? If you stay on shift, sales are still credited to you.",
                    "Clock out", "Stay on shift");

                if (yes) ShiftActions.ClockOut(this, _me, confirm: false);
            }
            catch (SqlException)
            {
                // Leave the shift as it is; a manager can end it later
            }
        }

        private void ShowView(int index)
        {
            _dashboard.Visible = index == DashboardTab;
            _search.Visible = index == SearchTab;
            _inventory.Visible = index == InventoryTab;
            _sales.Visible = index == SalesTab;
            _shift.Visible = index == ShiftTab;
            _settings.Visible = index == SettingsTab;

            // Refresh the view that was just opened
            switch (index)
            {
                case DashboardTab: _dashboard.Reload(); break;
                case SearchTab: _search.Reload(); break;
                case InventoryTab: _inventory.Reload(); break;
                case SalesTab: _sales.Reload(); break;
                case ShiftTab: _shift.Reload(); break;
                case SettingsTab: _settings.Reload(); break;
            }
        }
    }
}