using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace User.SimHubTasmotaPlugin.Tests
{
    internal sealed class TestHttpServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _shutdown = new CancellationTokenSource();
        private readonly Task _acceptLoop;
        private int _delayMs;

        public ConcurrentQueue<RecordedRequest> Requests { get; } = new ConcurrentQueue<RecordedRequest>();
        public TaskCompletionSource<RecordedRequest> FirstRequestReceived { get; } = new TaskCompletionSource<RecordedRequest>();
        public string BaseUrl { get; }

        public TestHttpServer()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            BaseUrl = "http://127.0.0.1:" + port;
            _acceptLoop = Task.Run(() => AcceptLoopAsync(_shutdown.Token));
        }

        public int DelayMs
        {
            get { return _delayMs; }
            set { _delayMs = value; }
        }

        public void Dispose()
        {
            _shutdown.Cancel();
            _listener.Stop();
            try
            {
                _acceptLoop.Wait(TimeSpan.FromSeconds(2));
            }
            catch
            {
            }

            _shutdown.Dispose();
        }

        private async Task AcceptLoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }

                    throw;
                }

                _ = Task.Run(() => HandleClientAsync(client));
            }
        }

        private async Task HandleClientAsync(TcpClient client)
        {
            using (client)
            using (NetworkStream stream = client.GetStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true))
            {
                string requestLine = await reader.ReadLineAsync().ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(requestLine))
                {
                    return;
                }

                string[] parts = requestLine.Split(' ');
                Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string line;
                while (!string.IsNullOrEmpty(line = await reader.ReadLineAsync().ConfigureAwait(false)))
                {
                    int separator = line.IndexOf(':');
                    if (separator > 0)
                    {
                        headers[line.Substring(0, separator).Trim()] = line.Substring(separator + 1).Trim();
                    }
                }

                string body = string.Empty;
                string lengthValue;
                int contentLength;
                if (headers.TryGetValue("Content-Length", out lengthValue) && int.TryParse(lengthValue, out contentLength) && contentLength > 0)
                {
                    char[] buffer = new char[contentLength];
                    int read = 0;
                    while (read < contentLength)
                    {
                        int chunk = await reader.ReadAsync(buffer, read, contentLength - read).ConfigureAwait(false);
                        if (chunk == 0)
                        {
                            break;
                        }

                        read += chunk;
                    }

                    body = new string(buffer, 0, read);
                }

                RecordedRequest request = new RecordedRequest
                {
                    Method = parts[0],
                    PathAndQuery = parts.Length > 1 ? parts[1] : string.Empty,
                    Headers = headers,
                    Body = body
                };

                Requests.Enqueue(request);
                FirstRequestReceived.TrySetResult(request);

                if (_delayMs > 0)
                {
                    await Task.Delay(_delayMs).ConfigureAwait(false);
                }

                byte[] response = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nOK");
                await stream.WriteAsync(response, 0, response.Length).ConfigureAwait(false);
            }
        }
    }

    internal class RecordedRequest
    {
        public string Method { get; set; }
        public string PathAndQuery { get; set; }
        public Dictionary<string, string> Headers { get; set; }
        public string Body { get; set; }
    }
}
