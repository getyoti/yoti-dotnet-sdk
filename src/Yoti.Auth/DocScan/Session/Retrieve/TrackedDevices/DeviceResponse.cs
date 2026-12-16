using Newtonsoft.Json;

namespace Yoti.Auth.DocScan.Session.Retrieve.TrackedDevices
{
    /// <summary>
    /// Metadata about the device used for a tracked device event.
    /// Every field is optional and can be null.
    /// </summary>
    public class DeviceResponse
    {
        [JsonProperty(PropertyName = "ip_address")]
        public string IpAddress { get; private set; }

        [JsonProperty(PropertyName = "ip_iso_country_code")]
        public string IpIsoCountryCode { get; private set; }

        [JsonProperty(PropertyName = "manufacture_name")]
        public string ManufactureName { get; private set; }

        [JsonProperty(PropertyName = "model_name")]
        public string ModelName { get; private set; }

        [JsonProperty(PropertyName = "os_name")]
        public string OsName { get; private set; }

        [JsonProperty(PropertyName = "os_version")]
        public string OsVersion { get; private set; }

        [JsonProperty(PropertyName = "browser_name")]
        public string BrowserName { get; private set; }

        [JsonProperty(PropertyName = "browser_version")]
        public string BrowserVersion { get; private set; }

        [JsonProperty(PropertyName = "locale")]
        public string Locale { get; private set; }

        [JsonProperty(PropertyName = "client_version")]
        public string ClientVersion { get; private set; }
    }
}
