using Newtonsoft.Json;

namespace Yoti.Auth.DocScan.Session.Retrieve
{
    /// <summary>
    /// The company profile that was set when the session was created
    /// </summary>
    public class CompanyProfileResponse
    {
        /// <summary>
        /// The name of the company
        /// </summary>
        [JsonProperty(PropertyName = "company_name")]
        public string CompanyName { get; internal set; }
    }
}
