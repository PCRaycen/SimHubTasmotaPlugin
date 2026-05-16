using GameReaderCommon;
using SimHub.Plugins;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;

namespace User.SimHubTasmotaPlugin
{
    [PluginDescription("Telemetry-driven REST/Tasmota rule actions")]
    [PluginAuthor("Project contributors")]
    [PluginName("Tasmota REST")]
    public class TasmotaRestPlugin : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        private RuleEngine _ruleEngine;
        private RuleEvaluator _ruleEvaluator;
        private HttpRequestDispatcher _dispatcher;

        public PluginManager PluginManager { get; set; }
        public PluginSettings Settings { get; private set; }

        public ImageSource PictureIcon => this.ToIcon(Properties.Resources.sdkmenuicon);
        public string LeftMenuTitle => "Tasmota REST";

        public void Init(PluginManager pluginManager)
        {
            SimHub.Logging.Current.Info("Starting Tasmota REST plugin");
            Settings = this.ReadCommonSettings("GeneralSettings", () => new PluginSettings());
            Settings.EnsureDefaults();

            _ruleEvaluator = new RuleEvaluator();
            _dispatcher = new HttpRequestDispatcher();
            _dispatcher.StatusUpdated += LogRequestStatus;
            _ruleEngine = new RuleEngine(Settings, _ruleEvaluator, _dispatcher);

            this.AddAction(
                actionName: "SaveSettings",
                actionStart: (a, b) => SaveSettings());
        }

        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            if (_ruleEngine == null || data.NewData == null)
            {
                return;
            }

            try
            {
                _ruleEngine.Process(data.NewData);
            }
            catch (Exception ex)
            {
                SimHub.Logging.Current.Error("Tasmota REST rule processing failed", ex);
            }
        }

        public void End(PluginManager pluginManager)
        {
            SaveSettings();

            if (_dispatcher != null)
            {
                _dispatcher.Dispose();
                _dispatcher = null;
            }

            SimHub.Logging.Current.Info("Tasmota REST plugin stopped");
        }

        public Control GetWPFSettingsControl(PluginManager pluginManager)
        {
            return new SettingsControl(this);
        }

        public void SaveSettings()
        {
            if (Settings == null)
            {
                return;
            }

            Settings.EnsureDefaults();
            this.SaveCommonSettings("GeneralSettings", Settings);
        }

        public RemoteDevice AddDevice()
        {
            RemoteDevice device = new RemoteDevice();
            Settings.Devices.Add(device);
            SaveSettings();
            return device;
        }

        public void RemoveDevice(RemoteDevice device)
        {
            if (device == null)
            {
                return;
            }

            Settings.Devices.Remove(device);
            foreach (RuleDefinition rule in Settings.Rules.Where(r => r.DeviceId == device.Id))
            {
                rule.DeviceId = string.Empty;
            }

            SaveSettings();
        }

        public RuleDefinition AddRule()
        {
            RuleDefinition rule = new RuleDefinition();
            RemoteDevice firstDevice = Settings.Devices.FirstOrDefault();
            if (firstDevice != null)
            {
                rule.DeviceId = firstDevice.Id;
            }

            Settings.Rules.Add(rule);
            SaveSettings();
            return rule;
        }

        public void RemoveRule(RuleDefinition rule)
        {
            if (rule == null)
            {
                return;
            }

            Settings.Rules.Remove(rule);
            SaveSettings();
        }

        public Task<RequestStatus> TestRequestAsync(RuleDefinition rule, bool desiredState)
        {
            if (rule == null)
            {
                throw new InvalidOperationException("No rule selected.");
            }

            RemoteDevice device = Settings.Devices.FirstOrDefault(d => d.Id == rule.DeviceId);
            if (device == null)
            {
                throw new InvalidOperationException("The selected rule does not have a valid device.");
            }

            HttpRequestTemplate template = desiredState ? rule.TrueRequest : rule.FalseRequest;
            if (template == null || !template.IsConfigured())
            {
                throw new InvalidOperationException("The selected request is not configured.");
            }

            return _dispatcher.SendNowAsync(rule, device, template, desiredState, CancellationToken.None);
        }

        private void LogRequestStatus(RequestStatus status)
        {
            if (status == null)
            {
                return;
            }

            if (status.Success)
            {
                SimHub.Logging.Current.Info("Tasmota REST request succeeded for rule " + status.RuleId + ": " + status.Message);
            }
            else
            {
                SimHub.Logging.Current.Warn("Tasmota REST request failed for rule " + status.RuleId + ": " + status.Message);
            }
        }
    }
}
