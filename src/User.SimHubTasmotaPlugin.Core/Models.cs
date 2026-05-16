using System;
using System.Collections.Generic;
using System.Linq;

namespace User.SimHubTasmotaPlugin
{
    public class PluginSettings
    {
        public List<RemoteDevice> Devices { get; set; } = new List<RemoteDevice>();
        public List<RuleDefinition> Rules { get; set; } = new List<RuleDefinition>();

        public void EnsureDefaults()
        {
            if (Devices == null)
            {
                Devices = new List<RemoteDevice>();
            }

            if (Rules == null)
            {
                Rules = new List<RuleDefinition>();
            }

            foreach (RemoteDevice device in Devices)
            {
                device.EnsureDefaults();
            }

            foreach (RuleDefinition rule in Rules)
            {
                rule.EnsureDefaults();
            }
        }
    }

    public class RemoteDevice
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "New device";
        public string BaseUrl { get; set; } = "http://tasmota.local";
        public int TimeoutMs { get; set; } = 1500;
        public AuthMode AuthMode { get; set; } = AuthMode.None;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public List<HeaderEntry> DefaultHeaders { get; set; } = new List<HeaderEntry>();
        public string DefaultHeadersText
        {
            get { return HeaderEntry.Format(DefaultHeaders); }
            set { DefaultHeaders = HeaderEntry.Parse(value); }
        }

        public void EnsureDefaults()
        {
            if (string.IsNullOrWhiteSpace(Id))
            {
                Id = Guid.NewGuid().ToString("N");
            }

            if (string.IsNullOrWhiteSpace(Name))
            {
                Name = "Device";
            }

            if (TimeoutMs <= 0)
            {
                TimeoutMs = 1500;
            }

            if (DefaultHeaders == null)
            {
                DefaultHeaders = new List<HeaderEntry>();
            }
        }
    }

    public class RuleDefinition
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public bool Enabled { get; set; } = true;
        public string DeviceId { get; set; } = string.Empty;
        public string SourcePropertyName { get; set; } = "EngineIgnitionOn";
        public RuleOperator Operator { get; set; } = RuleOperator.Equals;
        public string CompareValue { get; set; } = "1";
        public HttpRequestTemplate TrueRequest { get; set; } = new HttpRequestTemplate { PathOrUrl = "/cm?cmnd=Power1%20On" };
        public HttpRequestTemplate FalseRequest { get; set; } = new HttpRequestTemplate { PathOrUrl = "/cm?cmnd=Power1%20Off" };
        public bool SyncOnFirstSample { get; set; } = true;

        public void EnsureDefaults()
        {
            if (string.IsNullOrWhiteSpace(Id))
            {
                Id = Guid.NewGuid().ToString("N");
            }

            if (TrueRequest == null)
            {
                TrueRequest = new HttpRequestTemplate();
            }

            if (FalseRequest == null)
            {
                FalseRequest = new HttpRequestTemplate();
            }
        }
    }

    public class HttpRequestTemplate
    {
        public string Method { get; set; } = "GET";
        public string PathOrUrl { get; set; } = string.Empty;
        public List<HeaderEntry> Headers { get; set; } = new List<HeaderEntry>();
        public string HeadersText
        {
            get { return HeaderEntry.Format(Headers); }
            set { Headers = HeaderEntry.Parse(value); }
        }
        public string Body { get; set; } = string.Empty;
        public string ContentType { get; set; } = "application/json";

        public bool IsConfigured()
        {
            return !string.IsNullOrWhiteSpace(PathOrUrl);
        }
    }

    public class HeaderEntry
    {
        public string Name { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;

        public static List<HeaderEntry> Parse(string value)
        {
            List<HeaderEntry> headers = new List<HeaderEntry>();
            if (string.IsNullOrWhiteSpace(value))
            {
                return headers;
            }

            string[] lines = value.Split(new[] { "\r\n", "\n", ";" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                int separator = line.IndexOf(':');
                if (separator <= 0)
                {
                    continue;
                }

                headers.Add(new HeaderEntry
                {
                    Name = line.Substring(0, separator).Trim(),
                    Value = line.Substring(separator + 1).Trim()
                });
            }

            return headers;
        }

        public static string Format(IEnumerable<HeaderEntry> headers)
        {
            if (headers == null)
            {
                return string.Empty;
            }

            return string.Join(Environment.NewLine, headers
                .Where(h => h != null && !string.IsNullOrWhiteSpace(h.Name))
                .Select(h => h.Name.Trim() + ": " + (h.Value ?? string.Empty)));
        }
    }

    public enum AuthMode
    {
        None,
        Basic,
        TasmotaQueryString
    }

    public enum RuleOperator
    {
        Equals,
        NotEquals,
        LessThan,
        LessThanOrEqual,
        GreaterThan,
        GreaterThanOrEqual,
        Contains
    }

    public class TelemetryPropertyDescriptor
    {
        public string Name { get; set; }
        public Type ValueType { get; set; }
        public string DisplayName => Name;
    }

    public class RuleEvaluation
    {
        public bool Success { get; set; }
        public bool IsMatch { get; set; }
        public string Error { get; set; }

        public static RuleEvaluation Matched(bool isMatch)
        {
            return new RuleEvaluation { Success = true, IsMatch = isMatch };
        }

        public static RuleEvaluation Failed(string error)
        {
            return new RuleEvaluation { Success = false, Error = error };
        }
    }

    public class RequestStatus
    {
        public string Key { get; set; }
        public string RuleId { get; set; }
        public string DeviceId { get; set; }
        public bool Success { get; set; }
        public int? StatusCode { get; set; }
        public string Message { get; set; }
        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    }
}
