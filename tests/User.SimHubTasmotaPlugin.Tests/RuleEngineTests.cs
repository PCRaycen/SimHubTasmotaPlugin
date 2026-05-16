using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace User.SimHubTasmotaPlugin.Tests
{
    public class RuleEngineTests
    {
        [Fact]
        public void EnqueuesOnlyWhenRuleStateChanges()
        {
            PluginSettings settings = CreateSettings();
            FakeDispatcher dispatcher = new FakeDispatcher();
            RuleEngine engine = new RuleEngine(settings, new RuleEvaluator(), dispatcher);

            engine.Process(new TelemetrySample { EngineIgnitionOn = 0 });
            engine.Process(new TelemetrySample { EngineIgnitionOn = 0 });
            engine.Process(new TelemetrySample { EngineIgnitionOn = 1 });
            engine.Process(new TelemetrySample { EngineIgnitionOn = 1 });
            engine.Process(new TelemetrySample { EngineIgnitionOn = 0 });

            Assert.Equal(3, dispatcher.Enqueued.Count);
            Assert.False(dispatcher.Enqueued[0].DesiredState);
            Assert.True(dispatcher.Enqueued[1].DesiredState);
            Assert.False(dispatcher.Enqueued[2].DesiredState);
        }

        [Fact]
        public void CanSkipInitialSync()
        {
            PluginSettings settings = CreateSettings();
            settings.Rules[0].SyncOnFirstSample = false;
            FakeDispatcher dispatcher = new FakeDispatcher();
            RuleEngine engine = new RuleEngine(settings, new RuleEvaluator(), dispatcher);

            engine.Process(new TelemetrySample { EngineIgnitionOn = 0 });
            engine.Process(new TelemetrySample { EngineIgnitionOn = 1 });

            Assert.Single(dispatcher.Enqueued);
            Assert.True(dispatcher.Enqueued[0].DesiredState);
        }

        private static PluginSettings CreateSettings()
        {
            RemoteDevice device = new RemoteDevice { Id = "device1", BaseUrl = "http://localhost" };
            return new PluginSettings
            {
                Devices = new List<RemoteDevice> { device },
                Rules = new List<RuleDefinition>
                {
                    new RuleDefinition
                    {
                        Id = "rule1",
                        DeviceId = device.Id,
                        SourcePropertyName = nameof(TelemetrySample.EngineIgnitionOn),
                        Operator = RuleOperator.Equals,
                        CompareValue = "1",
                        TrueRequest = new HttpRequestTemplate { PathOrUrl = "/on" },
                        FalseRequest = new HttpRequestTemplate { PathOrUrl = "/off" },
                        SyncOnFirstSample = true
                    }
                }
            };
        }

        private class TelemetrySample
        {
            public int EngineIgnitionOn { get; set; }
        }

        private class FakeDispatcher : IRequestDispatcher
        {
            public List<QueuedRequest> Enqueued { get; } = new List<QueuedRequest>();
            public event Action<RequestStatus> StatusUpdated;

            public void Enqueue(RuleDefinition rule, RemoteDevice device, HttpRequestTemplate requestTemplate, bool desiredState)
            {
                Enqueued.Add(new QueuedRequest { Rule = rule, Device = device, Template = requestTemplate, DesiredState = desiredState });
            }

            public Task<RequestStatus> SendNowAsync(RuleDefinition rule, RemoteDevice device, HttpRequestTemplate requestTemplate, bool desiredState, CancellationToken cancellationToken)
            {
                throw new NotImplementedException();
            }

            public void Dispose()
            {
            }
        }

        private class QueuedRequest
        {
            public RuleDefinition Rule { get; set; }
            public RemoteDevice Device { get; set; }
            public HttpRequestTemplate Template { get; set; }
            public bool DesiredState { get; set; }
        }
    }
}
