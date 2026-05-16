using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace User.SimHubTasmotaPlugin.Tests
{
    public class HttpRequestDispatcherIntegrationTests
    {
        [Fact]
        public async Task SendsComposedRequestToLocalServer()
        {
            using (TestHttpServer server = new TestHttpServer())
            using (HttpRequestDispatcher dispatcher = new HttpRequestDispatcher())
            {
                RemoteDevice device = new RemoteDevice
                {
                    Id = "device1",
                    BaseUrl = server.BaseUrl,
                    TimeoutMs = 2000,
                    DefaultHeadersText = "X-Device: rig"
                };
                RuleDefinition rule = new RuleDefinition { Id = "rule1", DeviceId = device.Id };
                HttpRequestTemplate request = new HttpRequestTemplate
                {
                    Method = "POST",
                    PathOrUrl = "/api/on",
                    HeadersText = "X-Rule: ignition",
                    Body = "{\"state\":true}",
                    ContentType = "application/json"
                };

                RequestStatus status = await dispatcher.SendNowAsync(rule, device, request, true, CancellationToken.None);

                Assert.True(status.Success);
                RecordedRequest recorded = server.Requests.Single();
                Assert.Equal("POST", recorded.Method);
                Assert.Equal("/api/on", recorded.PathAndQuery);
                Assert.Equal("rig", recorded.Headers["X-Device"]);
                Assert.Equal("ignition", recorded.Headers["X-Rule"]);
                Assert.Equal("{\"state\":true}", recorded.Body);
            }
        }

        [Fact]
        public async Task CoalescesPendingRequestsToLatestStateWhileRequestIsInFlight()
        {
            using (TestHttpServer server = new TestHttpServer { DelayMs = 250 })
            using (HttpRequestDispatcher dispatcher = new HttpRequestDispatcher())
            {
                RemoteDevice device = new RemoteDevice { Id = "device1", BaseUrl = server.BaseUrl, TimeoutMs = 2000 };
                RuleDefinition rule = new RuleDefinition { Id = "rule1", DeviceId = device.Id };
                HttpRequestTemplate trueRequest = new HttpRequestTemplate { Method = "GET", PathOrUrl = "/on" };
                HttpRequestTemplate falseRequest = new HttpRequestTemplate { Method = "GET", PathOrUrl = "/off" };

                dispatcher.Enqueue(rule, device, trueRequest, true);
                await server.FirstRequestReceived.Task;

                dispatcher.Enqueue(rule, device, falseRequest, false);
                dispatcher.Enqueue(rule, device, trueRequest, true);
                dispatcher.Enqueue(rule, device, falseRequest, false);

                await WaitUntilAsync(() => server.Requests.Count >= 2, TimeSpan.FromSeconds(3));

                RecordedRequest[] requests = server.Requests.ToArray();
                Assert.Equal(2, requests.Length);
                Assert.Equal("/on", requests[0].PathAndQuery);
                Assert.Equal("/off", requests[1].PathAndQuery);
            }
        }

        [Fact]
        public async Task EnqueueDoesNotBlockOnSlowHttpEndpoint()
        {
            using (TestHttpServer server = new TestHttpServer { DelayMs = 500 })
            using (HttpRequestDispatcher dispatcher = new HttpRequestDispatcher())
            {
                RemoteDevice device = new RemoteDevice { Id = "device1", BaseUrl = server.BaseUrl, TimeoutMs = 2000 };
                RuleDefinition rule = new RuleDefinition { Id = "rule1", DeviceId = device.Id };
                HttpRequestTemplate request = new HttpRequestTemplate { Method = "GET", PathOrUrl = "/slow" };

                Stopwatch stopwatch = Stopwatch.StartNew();
                dispatcher.Enqueue(rule, device, request, true);
                stopwatch.Stop();

                Assert.True(stopwatch.ElapsedMilliseconds < 50);
                await server.FirstRequestReceived.Task;
            }
        }

        private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            while (stopwatch.Elapsed < timeout)
            {
                if (condition())
                {
                    return;
                }

                await Task.Delay(25);
            }

            Assert.True(condition(), "Condition was not met within " + timeout + ".");
        }
    }
}
