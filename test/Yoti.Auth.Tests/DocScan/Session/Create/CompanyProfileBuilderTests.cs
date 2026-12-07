using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using Yoti.Auth.DocScan.Session.Create;

namespace Yoti.Auth.Tests.DocScan.Session.Create
{
    [TestClass]
    public class CompanyProfileBuilderTests
    {
        private const string _someCompanyName = "Acme Ltd.";

        [TestMethod]
        public void ShouldBuildWithCompanyName()
        {
            CompanyProfile companyProfile = new CompanyProfileBuilder()
                .WithCompanyName(_someCompanyName)
                .Build();

            Assert.AreEqual(_someCompanyName, companyProfile.CompanyName);
        }

        [TestMethod]
        public void CompanyNameShouldBeNullWhenNotSet()
        {
            CompanyProfile companyProfile = new CompanyProfileBuilder()
                .Build();

            Assert.IsNull(companyProfile.CompanyName);
        }

        [TestMethod]
        [DataRow("")]
        [DataRow(" ")]
        public void ShouldNotValidateCompanyName(string companyName)
        {
            CompanyProfile companyProfile = new CompanyProfileBuilder()
                .WithCompanyName(companyName)
                .Build();

            Assert.AreEqual(companyName, companyProfile.CompanyName);
        }

        [TestMethod]
        public void ShouldSerializeCompanyName()
        {
            CompanyProfile companyProfile = new CompanyProfileBuilder()
                .WithCompanyName(_someCompanyName)
                .Build();

            string json = JsonConvert.SerializeObject(companyProfile);

            Assert.AreEqual("{\"company_name\":\"Acme Ltd.\"}", json);
        }
    }
}
