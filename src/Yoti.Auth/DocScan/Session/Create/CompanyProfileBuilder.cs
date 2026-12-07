namespace Yoti.Auth.DocScan.Session.Create
{
    public class CompanyProfileBuilder
    {
        private string _companyName;

        /// <summary>
        /// Sets the company name. The value is not validated by the SDK; the API returns
        /// a validation error if it is not accepted.
        /// </summary>
        /// <param name="companyName">The company name</param>
        /// <returns>the builder</returns>
        public CompanyProfileBuilder WithCompanyName(string companyName)
        {
            _companyName = companyName;
            return this;
        }

        /// <summary>
        /// Builds the <see cref="CompanyProfile"/> based on the values supplied to the builder
        /// </summary>
        /// <returns>The built <see cref="CompanyProfile"/></returns>
        public CompanyProfile Build()
        {
            return new CompanyProfile(_companyName);
        }
    }
}
