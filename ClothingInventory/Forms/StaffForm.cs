using ClothingInventory.Views;

namespace ClothingInventory.Forms
{
    public partial class StaffForm : Form
    {
        private const int DashboardTab = 0, SearchTab = 1, InventoryTab = 2, SalesTab = 3, SettingsTab = 4;

        private readonly Panel _content = new() { Dock = DockStyle.Fill };
        private readonly NavRail _rail = new();
        private readonly DashboardView _dashboard = new();
        private readonly SearchView _search = new();
        private readonly InventoryView _inventory = new();
        private readonly SalesView _sales = new();
        private readonly SettingsView _settings = new();

        public StaffForm()
        {
            InitializeComponent();

            Text = "Staff";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(1200, 730);
            Theme.Apply(this);

            _content.BackColor = Theme.Surface;
            _content.Controls.Add(_dashboard);
            _content.Controls.Add(_search);
            _content.Controls.Add(_inventory);
            _content.Controls.Add(_sales);
            _content.Controls.Add(_settings);

            _rail.AddItem("\uE80F", "Dashboard");
            _rail.AddItem("\uE721", "Search");
            _rail.AddItem("\uE8F1", "Inventory");
            _rail.AddItem("\uE81C", "Sales");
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
            Theme.AddAppBar(this, "Staff", "Search stock, manage items and review sales");
            _content.BringToFront();

            // Closing the window with unsaved edits asks first
            FormClosing += (s, e) =>
            {
                if (e.CloseReason == CloseReason.WindowsShutDown) return;
                if (!_inventory.ConfirmLeave()) e.Cancel = true;
            };

            Theme.Finish(this, escapeCloses: false);

            _rail.SelectedIndex = DashboardTab;
        }

        private void ShowView(int index)
        {
            _dashboard.Visible = index == DashboardTab;
            _search.Visible = index == SearchTab;
            _inventory.Visible = index == InventoryTab;
            _sales.Visible = index == SalesTab;
            _settings.Visible = index == SettingsTab;

            // Refresh the view that was just opened
            switch (index)
            {
                case DashboardTab: _dashboard.Reload(); break;
                case SearchTab: _search.Reload(); break;
                case InventoryTab: _inventory.Reload(); break;
                case SalesTab: _sales.Reload(); break;
                case SettingsTab: _settings.Reload(); break;
            }
        }
    }
}