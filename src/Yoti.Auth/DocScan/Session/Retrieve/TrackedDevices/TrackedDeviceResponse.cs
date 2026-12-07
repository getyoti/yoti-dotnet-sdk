using System;
using Newtonsoft.Json;

namespace Yoti.Auth.DocScan.Session.Retrieve.TrackedDevices
{
    /// <summary>
    /// A single device event that was tracked during an IDV session.
    /// Returned by GET /sessions/{sessionId}/tracked-devices.
    /// </summary>
    public class TrackedDeviceResponse
    {
        /// <summary>
        /// The type of the event, e.g. "CONFIG_FIRST_LOADED", "RESOURCE_CREATED"
        /// or "CLIENT_SESSION_TOKEN_DELETED"
        /// </summary>
        [JsonProperty(PropertyName = "event")]
        public string Event { get; private set; }

        /// <summary>
        /// The ID of the resource that was created. Only set for "RESOURCE_CREATED" events.
        /// </summary>
        [JsonProperty(PropertyName = "resource_id")]
        public string ResourceId { get; private set; }

        /// <summary>
        /// The time when the event happened
        /// </summary>
        [JsonProperty(PropertyName = "created")]
        public DateTime Created { get; private set; }

        /// <summary>
        /// Details of the device that was used for the event
        /// </summary>
        [JsonProperty(PropertyName = "device")]
        public DeviceResponse Device { get; private set; }
    }
}
