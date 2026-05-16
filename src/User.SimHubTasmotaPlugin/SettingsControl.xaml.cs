using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace User.SimHubTasmotaPlugin
{
    public partial class SettingsControl : UserControl
    {
        public string[] HttpMethods { get; } = { "GET" };

        public TasmotaRestPlugin Plugin { get; private set; }

        public SettingsControl()
        {
            InitializeComponent();
        }

        public SettingsControl(TasmotaRestPlugin plugin)
            : this()
        {
            Plugin = plugin;
            DataContext = Plugin.Settings;
            ConfigureComboBoxes();
        }

        private void ConfigureComboBoxes()
        {
            RuleDeviceColumn.ItemsSource = Plugin.Settings.Devices;
            RuleSourceColumn.ItemsSource = TelemetryCatalog.GetNormalizedScalarProperties();
            RuleOperatorColumn.ItemsSource = Enum.GetValues(typeof(RuleOperator));

            foreach (DataGridColumn column in DevicesGrid.Columns)
            {
                DataGridComboBoxColumn combo = column as DataGridComboBoxColumn;
                if (combo != null && combo.Header != null && combo.Header.ToString() == "Auth")
                {
                    combo.ItemsSource = Enum.GetValues(typeof(AuthMode));
                }
            }
        }

        private void AddDevice_Click(object sender, RoutedEventArgs e)
        {
            DevicesGrid.CommitEdit();
            RemoteDevice device = Plugin.AddDevice();
            DevicesGrid.Items.Refresh();
            RuleDeviceColumn.ItemsSource = Plugin.Settings.Devices;
            DevicesGrid.SelectedItem = device;
        }

        private void RemoveDevice_Click(object sender, RoutedEventArgs e)
        {
            RemoteDevice device = DevicesGrid.SelectedItem as RemoteDevice;
            Plugin.RemoveDevice(device);
            DevicesGrid.Items.Refresh();
            RulesGrid.Items.Refresh();
            RuleDeviceColumn.ItemsSource = Plugin.Settings.Devices;
        }

        private void AddRule_Click(object sender, RoutedEventArgs e)
        {
            RulesGrid.CommitEdit();
            RuleDefinition rule = Plugin.AddRule();
            RulesGrid.Items.Refresh();
            RulesGrid.SelectedItem = rule;
        }

        private void RemoveRule_Click(object sender, RoutedEventArgs e)
        {
            RuleDefinition rule = RulesGrid.SelectedItem as RuleDefinition;
            Plugin.RemoveRule(rule);
            RulesGrid.Items.Refresh();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            DevicesGrid.CommitEdit();
            RulesGrid.CommitEdit();
            Plugin.Settings.EnsureDefaults();
            Plugin.SaveSettings();
        }

        private async void TestTrue_Click(object sender, RoutedEventArgs e)
        {
            await TestSelectedRuleAsync(true);
        }

        private async void TestFalse_Click(object sender, RoutedEventArgs e)
        {
            await TestSelectedRuleAsync(false);
        }

        private async Task TestSelectedRuleAsync(bool desiredState)
        {
            RuleDefinition rule = RulesGrid.SelectedItem as RuleDefinition;
            try
            {
                DevicesGrid.CommitEdit();
                RulesGrid.CommitEdit();
                Plugin.SaveSettings();

                RequestStatus status = await Plugin.TestRequestAsync(rule, desiredState);
                MessageBox.Show(status.Success ? "Request succeeded: " + status.Message : "Request failed: " + status.Message,
                    "Tasmota REST",
                    MessageBoxButton.OK,
                    status.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Tasmota REST", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
