using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace User.SimHubTasmotaPlugin
{
    public interface IRequestDispatcher : IDisposable
    {
        void Enqueue(RuleDefinition rule, RemoteDevice device, HttpRequestTemplate requestTemplate, bool desiredState);
        Task<RequestStatus> SendNowAsync(RuleDefinition rule, RemoteDevice device, HttpRequestTemplate requestTemplate, bool desiredState, CancellationToken cancellationToken);
        event Action<RequestStatus> StatusUpdated;
    }

    public class HttpRequestDispatcher : IRequestDispatcher
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, PendingRequest> _pending = new Dictionary<string, PendingRequest>();
        private readonly SemaphoreSlim _signal = new SemaphoreSlim(0);
        private readonly CancellationTokenSource _shutdown = new CancellationTokenSource();
        private readonly HttpClient _client;
        private readonly Task _worker;
        private bool _disposed;

        public event Action<RequestStatus> StatusUpdated;

        public HttpRequestDispatcher()
            : this(new HttpClient())
        {
        }

        public HttpRequestDispatcher(HttpClient client)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _worker = Task.Run(() => WorkerLoopAsync(_shutdown.Token));
        }

        public void Enqueue(RuleDefinition rule, RemoteDevice device, HttpRequestTemplate requestTemplate, bool desiredState)
        {
            if (_disposed || rule == null || device == null || requestTemplate == null || !requestTemplate.IsConfigured())
            {
                return;
            }

            string key = BuildKey(rule, device);
            lock (_sync)
            {
                _pending[key] = new PendingRequest
                {
                    Key = key,
                    Rule = rule,
                    Device = device,
                    RequestTemplate = requestTemplate,
                    DesiredState = desiredState
                };
            }

            _signal.Release();
        }

        public Task<RequestStatus> SendNowAsync(RuleDefinition rule, RemoteDevice device, HttpRequestTemplate requestTemplate, bool desiredState, CancellationToken cancellationToken)
        {
            if (rule == null)
            {
                throw new ArgumentNullException(nameof(rule));
            }

            if (device == null)
            {
                throw new ArgumentNullException(nameof(device));
            }

            if (requestTemplate == null)
            {
                throw new ArgumentNullException(nameof(requestTemplate));
            }

            return SendAsync(new PendingRequest
            {
                Key = BuildKey(rule, device),
                Rule = rule,
                Device = device,
                RequestTemplate = requestTemplate,
                DesiredState = desiredState
            }, cancellationToken);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _shutdown.Cancel();
            _signal.Release();

            try
            {
                _worker.Wait(TimeSpan.FromSeconds(2));
            }
            catch
            {
            }

            _signal.Dispose();
            _shutdown.Dispose();
            _client.Dispose();
        }

        private async Task WorkerLoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                PendingRequest request = TakeNextPending();
                if (request == null)
                {
                    try
                    {
                        await _signal.WaitAsync(cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }

                    continue;
                }

                await SendAndPublishAsync(request, cancellationToken).ConfigureAwait(false);
            }
        }

        private PendingRequest TakeNextPending()
        {
            lock (_sync)
            {
                if (_pending.Count == 0)
                {
                    return null;
                }

                KeyValuePair<string, PendingRequest> entry = _pending.First();
                _pending.Remove(entry.Key);
                return entry.Value;
            }
        }

        private async Task SendAndPublishAsync(PendingRequest request, CancellationToken workerCancellationToken)
        {
            RequestStatus status;
            try
            {
                status = await SendAsync(request, workerCancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (workerCancellationToken.IsCancellationRequested)
            {
                return;
            }

            Publish(status);
        }

        private async Task<RequestStatus> SendAsync(PendingRequest request, CancellationToken outerCancellationToken)
        {
            using (CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(outerCancellationToken))
            using (HttpRequestMessage message = BuildRequestMessage(request.Device, request.RequestTemplate))
            {
                timeout.CancelAfter(Math.Max(1, request.Device.TimeoutMs));

                try
                {
                    HttpResponseMessage response = await _client.SendAsync(message, timeout.Token).ConfigureAwait(false);
                    using (response)
                    {
                        return new RequestStatus
                        {
                            Key = request.Key,
                            RuleId = request.Rule.Id,
                            DeviceId = request.Device.Id,
                            Success = response.IsSuccessStatusCode,
                            StatusCode = (int)response.StatusCode,
                            Message = response.StatusCode.ToString()
                        };
                    }
                }
                catch (TaskCanceledException) when (!outerCancellationToken.IsCancellationRequested)
                {
                    return Failure(request, "Request timed out.");
                }
                catch (Exception ex)
                {
                    return Failure(request, ex.Message);
                }
            }
        }

        private static RequestStatus Failure(PendingRequest request, string message)
        {
            return new RequestStatus
            {
                Key = request.Key,
                RuleId = request.Rule.Id,
                DeviceId = request.Device.Id,
                Success = false,
                Message = message
            };
        }

        private void Publish(RequestStatus status)
        {
            Action<RequestStatus> handler = StatusUpdated;
            if (handler != null)
            {
                handler(status);
            }
        }

        private static HttpRequestMessage BuildRequestMessage(RemoteDevice device, HttpRequestTemplate template)
        {
            Uri uri = BuildUri(device, template.PathOrUrl);
            HttpRequestMessage message = new HttpRequestMessage(new HttpMethod(string.IsNullOrWhiteSpace(template.Method) ? "GET" : template.Method), uri);

            ApplyAuth(device, message);
            ApplyHeaders(device.DefaultHeaders, message);
            ApplyHeaders(template.Headers, message);

            if (!string.IsNullOrEmpty(template.Body) && !string.Equals(message.Method.Method, "GET", StringComparison.OrdinalIgnoreCase))
            {
                message.Content = new StringContent(template.Body, Encoding.UTF8, string.IsNullOrWhiteSpace(template.ContentType) ? "application/json" : template.ContentType);
            }

            return message;
        }

        private static Uri BuildUri(RemoteDevice device, string pathOrUrl)
        {
            Uri absolute;
            if (Uri.TryCreate(pathOrUrl, UriKind.Absolute, out absolute))
            {
                return ApplyQueryStringAuth(device, absolute);
            }

            if (string.IsNullOrWhiteSpace(device.BaseUrl))
            {
                throw new InvalidOperationException("Device base URL is empty.");
            }

            Uri baseUri = new Uri(device.BaseUrl.EndsWith("/", StringComparison.Ordinal) ? device.BaseUrl : device.BaseUrl + "/");
            string relative = (pathOrUrl ?? string.Empty).TrimStart('/');
            return ApplyQueryStringAuth(device, new Uri(baseUri, relative));
        }

        private static Uri ApplyQueryStringAuth(RemoteDevice device, Uri uri)
        {
            if (device.AuthMode != AuthMode.TasmotaQueryString || string.IsNullOrWhiteSpace(device.Username))
            {
                return uri;
            }

            string separator = string.IsNullOrEmpty(uri.Query) ? "?" : "&";
            string auth = "user=" + Uri.EscapeDataString(device.Username) + "&password=" + Uri.EscapeDataString(device.Password ?? string.Empty);
            return new Uri(uri.AbsoluteUri + separator + auth);
        }

        private static void ApplyAuth(RemoteDevice device, HttpRequestMessage message)
        {
            if (device.AuthMode != AuthMode.Basic || string.IsNullOrWhiteSpace(device.Username))
            {
                return;
            }

            string raw = device.Username + ":" + (device.Password ?? string.Empty);
            string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
            message.Headers.Authorization = new AuthenticationHeaderValue("Basic", encoded);
        }

        private static void ApplyHeaders(IEnumerable<HeaderEntry> headers, HttpRequestMessage message)
        {
            if (headers == null)
            {
                return;
            }

            foreach (HeaderEntry header in headers)
            {
                if (header == null || string.IsNullOrWhiteSpace(header.Name))
                {
                    continue;
                }

                if (!message.Headers.TryAddWithoutValidation(header.Name, header.Value ?? string.Empty))
                {
                    if (message.Content == null)
                    {
                        message.Content = new StringContent(string.Empty);
                    }

                    message.Content.Headers.TryAddWithoutValidation(header.Name, header.Value ?? string.Empty);
                }
            }
        }

        private static string BuildKey(RuleDefinition rule, RemoteDevice device)
        {
            return rule.Id + "|" + device.Id;
        }

        private class PendingRequest
        {
            public string Key { get; set; }
            public RuleDefinition Rule { get; set; }
            public RemoteDevice Device { get; set; }
            public HttpRequestTemplate RequestTemplate { get; set; }
            public bool DesiredState { get; set; }
        }
    }
}
