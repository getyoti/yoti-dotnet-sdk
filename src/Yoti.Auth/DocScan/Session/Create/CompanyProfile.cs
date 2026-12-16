using Newtonsoft.Json;

namespace Yoti.Auth.DocScan.Session.Create
{
    /// <summary>
    /// The company profile of the Relying Business, sent when creating a session.
    /// The company name is shown to the user, for example on the session PDFs.
    /// </summary>
    public class CompanyProfile
    {
        internal CompanyProfile(string companyName)
        {
            CompanyName = companyName;
        }

        /// <summary>
        /// The name of the company
        /// </summary>
        [JsonProperty(PropertyName = "company_name")]
        public string CompanyName { get; }
    }
}
