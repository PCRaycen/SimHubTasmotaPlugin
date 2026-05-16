using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace User.SimHubTasmotaPlugin
{
    public class RuleEngine
    {
        private readonly PluginSettings _settings;
        private readonly RuleEvaluator _evaluator;
        private readonly IRequestDispatcher _dispatcher;
        private readonly Dictionary<string, bool> _lastStates = new Dictionary<string, bool>();
        private readonly Dictionary<string, RequestStatus> _lastStatuses = new Dictionary<string, RequestStatus>();

        public RuleEngine(PluginSettings settings, RuleEvaluator evaluator, IRequestDispatcher dispatcher)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _evaluator = evaluator ?? throw new ArgumentNullException(nameof(evaluator));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _dispatcher.StatusUpdated += OnStatusUpdated;
        }

        public IReadOnlyDictionary<string, RequestStatus> LastStatuses => _lastStatuses;

        public void Process(object telemetry)
        {
            if (telemetry == null)
            {
                return;
            }

            _settings.EnsureDefaults();
            foreach (RuleDefinition rule in _settings.Rules.Where(r => r != null && r.Enabled))
            {
                ProcessRule(rule, telemetry);
            }
        }

        public void ResetState()
        {
            _lastStates.Clear();
            _lastStatuses.Clear();
        }

        private void ProcessRule(RuleDefinition rule, object telemetry)
        {
            RuleEvaluation evaluation = _evaluator.Evaluate(rule, telemetry);
            if (!evaluation.Success)
            {
                Trace.TraceWarning("Rule evaluation failed for {0}: {1}", rule.Id, evaluation.Error);
                return;
            }

            bool previous;
            bool hasPrevious = _lastStates.TryGetValue(rule.Id, out previous);
            _lastStates[rule.Id] = evaluation.IsMatch;

            if (hasPrevious && previous == evaluation.IsMatch)
            {
                return;
            }

            if (!hasPrevious && !rule.SyncOnFirstSample)
            {
                return;
            }

            RemoteDevice device = _settings.Devices.FirstOrDefault(d => d != null && d.Id == rule.DeviceId);
            if (device == null)
            {
                Trace.TraceWarning("Rule {0} references an unknown device: {1}", rule.Id, rule.DeviceId);
                return;
            }

            HttpRequestTemplate template = evaluation.IsMatch ? rule.TrueRequest : rule.FalseRequest;
            if (template == null || !template.IsConfigured())
            {
                return;
            }

            _dispatcher.Enqueue(rule, device, template, evaluation.IsMatch);
        }

        private void OnStatusUpdated(RequestStatus status)
        {
            if (status == null || string.IsNullOrWhiteSpace(status.RuleId))
            {
                return;
            }

            _lastStatuses[status.RuleId] = status;
        }
    }
}
