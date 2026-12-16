using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Moq.Protected;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Org.BouncyCastle.Crypto;
using Yoti.Auth.Constants;
using Yoti.Auth.DocScan;
using Yoti.Auth.DocScan.Session.Create;
using Yoti.Auth.DocScan.Session.Create.FaceCapture;
using Yoti.Auth.DocScan.Session.Retrieve;
using Yoti.Auth.DocScan.Session.Retrieve.Configuration;
using Yoti.Auth.DocScan.Session.Retrieve.Configuration.Capture;
using Yoti.Auth.DocScan.Session.Retrieve.Configuration.Capture.Document;
using Yoti.Auth.DocScan.Session.Retrieve.Configuration.Capture.FaceCapture;
using Yoti.Auth.DocScan.Session.Retrieve.Configuration.Capture.Liveness;
using Yoti.Auth.DocScan.Session.Retrieve.CreateFaceCaptureResourceResponse;
using Yoti.Auth.DocScan.Session.Retrieve.Resource;
using Yoti.Auth.DocScan.Session.Retrieve.TrackedDevices;
using Yoti.Auth.DocScan.Support;
using Yoti.Auth.Exceptions;
using Yoti.Auth.Tests.Common;
using Yoti.Auth.Tests.TestTools;

namespace Yoti.Auth.Tests.DocScan
{
    [TestClass]
    public class DocScanClientTests
    {
        private const string _sdkId = "sdkId";

        private const string _someSessionId = "someSessionId";
        private const string _someMediaId = "someMediaId";
        private string _someRequirementId = "someRequirementId";
        private string _someResourceId = "someResourceId";
        private string _someImageContentType = DocScanConstants.MimeTypeJpg;
        private static byte[] _someImageContents = new byte[] { 0x00, 0x21, 0x60, 0x1F, 0xA1 };

        private AsymmetricCipherKeyPair _keyPair;
        private CreateFaceCaptureResourcePayload _createFaceCaptureResourcePayload;
        private UploadFaceCaptureImagePayload _uploadFaceCaptureImagePayload;

        [TestInitialize]
        public void Startup()
        {
            _keyPair = KeyPair.Get();
            _createFaceCaptureResourcePayload = new CreateFaceCaptureResourcePayload(_someRequirementId);
            _uploadFaceCaptureImagePayload = new UploadFaceCaptureImagePayload(_someImageContentType, _someImageContents);
        }

        [TestMethod]
        public void ShouldFailForNullSdkId()
        {
            var exception = Assert.ThrowsExactly<InvalidOperationException>(() =>
            {
                new DocScanClient(null, _keyPair);
            });

            Assert.IsTrue(exception.Message.Contains("sdkId"));
        }

        [TestMethod]
        public void FromBearerToken_NullTokenShouldThrow()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() =>
                DocScanClient.FromBearerToken(null));
        }

        [TestMethod]
        public void FromBearerToken_EmptyTokenShouldThrow()
        {
            Assert.ThrowsExactly<InvalidOperationException>(() =>
                DocScanClient.FromBearerToken(string.Empty));
        }

        [TestMethod]
        public void FromBearerToken_ValidTokenShouldCreateClient()
        {
            var client = DocScanClient.FromBearerToken("my-bearer-token");
            Assert.IsNotNull(client);
        }

        [TestMethod]
        public void FromBearerToken_WithHttpClient_ValidTokenShouldCreateClient()
        {
            var client = DocScanClient.FromBearerToken("my-bearer-token", new HttpClient());
            Assert.IsNotNull(client);
        }

        [TestMethod]
        public void ShouldFailForNullKeyPair()
        {
            var exception = Assert.ThrowsExactly<ArgumentNullException>(() =>
            {
                new DocScanClient(_sdkId, keyPair: null);
            });

            Assert.IsTrue(exception.Message.Contains("keyPair"));
        }

        [TestMethod]
        public void ShouldFailForInvalidKeyPair()
        {
            Assert.ThrowsExactly<FormatException>(() =>
            {
                new DocScanClient(_sdkId, KeyPair.GetInvalidFormatKeyStream());
            });
        }

        [TestMethod]
        public void ShouldNotFailForValidKeyPair()
        {
            var docScanClient = new DocScanClient(_sdkId, KeyPair.GetValidKeyStream(), null, null);
            Assert.IsNotNull(docScanClient);
        }

        [TestMethod]
        public void CreateSessionShouldSucceed()
        {
            string clientSessionToken = "e8b1c85f-f9e7-405b-88eb-f1c318371f16";
            int clientSessionTokenTtl = 500;
            string sessionId = "4edd81c4-c612-4b0c-b385-7c90f0de6845";

            CreateSessionResult createSessionResult = new CreateSessionResult
            {
                ClientSessionToken = clientSessionToken,
                ClientSessionTokenTtl = clientSessionTokenTtl,
                SessionId = sessionId
            };

            string jsonResponse = JsonConvert.SerializeObject(createSessionResult);

            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse),
            };

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            CreateSessionResult result = docScanClient.CreateSession(
                new SessionSpecificationBuilder().Build());

            Assert.AreEqual(clientSessionToken, result.ClientSessionToken);
            Assert.AreEqual(clientSessionTokenTtl, result.ClientSessionTokenTtl);
            Assert.AreEqual(sessionId, result.SessionId);
        }

        [TestMethod]
        public void CreateSessionShouldSendCompanyProfileAtTopLevelOfRequestBody()
        {
            Mock<HttpMessageHandler> handlerMock = SetupCreateSessionHandlerMock();
            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, new HttpClient(handlerMock.Object));

            SessionSpecification sessionSpec = new SessionSpecificationBuilder()
                .WithCompanyProfile(new CompanyProfileBuilder().WithCompanyName("Acme Ltd.").Build())
                .Build();

            docScanClient.CreateSession(sessionSpec);

            handlerMock.Protected().Verify(
                "SendAsync",
                Times.Once(),
                ItExpr.Is<HttpRequestMessage>(req =>
                    req.Method == HttpMethod.Post
                    && Newtonsoft.Json.Linq.JObject.Parse(req.Content.ReadAsStringAsync().Result)["company_profile"]
                        .ToString(Formatting.None) == "{\"company_name\":\"Acme Ltd.\"}"),
                ItExpr.IsAny<System.Threading.CancellationToken>());
        }

        [TestMethod]
        public void CreateSessionShouldNotSendCompanyProfileWhenNotSet()
        {
            Mock<HttpMessageHandler> handlerMock = SetupCreateSessionHandlerMock();
            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, new HttpClient(handlerMock.Object));

            docScanClient.CreateSession(new SessionSpecificationBuilder().Build());

            handlerMock.Protected().Verify(
                "SendAsync",
                Times.Once(),
                ItExpr.Is<HttpRequestMessage>(req =>
                    !req.Content.ReadAsStringAsync().Result.Contains("company_profile")),
                ItExpr.IsAny<System.Threading.CancellationToken>());
        }

        private static Mock<HttpMessageHandler> SetupCreateSessionHandlerMock()
        {
            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(JsonConvert.SerializeObject(new CreateSessionResult { SessionId = "some-session-id" })),
            };

            return Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void CreateSessionShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                CreateSessionResult result = docScanClient.CreateSession(
                    new SessionSpecificationBuilder().Build());
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void DeleteMediaContentShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.DeleteMediaContent("someSessionId", "someMediaId");
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public async Task DeleteMediaContentAsyncShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            await Assert.ThrowsExactlyAsync<DocScanException>(async () =>
            {
                await docScanClient.DeleteMediaContentAsync("someSessionId", "someMediaId");
            });
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void DeleteSessionShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.DeleteSession("someSessionId");
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public async Task DeleteSessionAsyncShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            await Assert.ThrowsExactlyAsync<DocScanException>(async () =>
            {
                await docScanClient.DeleteSessionAsync("someSessionId");
            });
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void GetMediaContentShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.GetMediaContent("someSessionId", "someMediaId");
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void GetSessionShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.GetSession("someSessionId");
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        public void GetSessionSuccessShouldReturnResult()
        {
            var getSessionResult = new GetSessionResult { State = "COMPLETED" };

            string jsonResponse = JsonConvert.SerializeObject(getSessionResult);

            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse),
            };

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            GetSessionResult result = docScanClient.GetSession("some-session-id");

            Assert.AreEqual("COMPLETED", result.State);
            Assert.IsNull(result.BiometricConsentTimestamp);
        }

        [TestMethod]
        public void ShouldReturnBiometricConsentTimestamp()
        {
            var getSessionResult = new GetSessionResult
            {
                BiometricConsentTimestamp = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc)
            };

            string jsonResponse = JsonConvert.SerializeObject(getSessionResult);

            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse),
            };

            Mock<HttpMessageHandler> handlerMock = Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            GetSessionResult result = docScanClient.GetSession("some-session-id");

            Assert.AreEqual(new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc), result.BiometricConsentTimestamp);
        }

        [TestMethod]
        public void DeleteSessionSuccessShouldSucceed()
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(HttpStatusCode.OK);

            docScanClient.DeleteSession("some-session-id");
        }

        [TestMethod]
        public void DeleteMediaContentSuccessShouldSucceed()
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(HttpStatusCode.OK);

            docScanClient.DeleteMediaContent("some-session-id", "some-media-id");
        }

        [TestMethod]
        public void GetMediaContentShouldReturnMedia()
        {
            string contentTypeImageJpeg = "image/jpeg";

            byte[] imageBytes = Encoding.UTF8.GetBytes("image-body");
            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new ByteArrayContent(imageBytes),
            };
            successResponse.Content.Headers.Add(Constants.Api.ContentTypeHeader, contentTypeImageJpeg);

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            MediaValue mediaValue = docScanClient.GetMediaContent(_someSessionId, _someMediaId);

            Assert.IsTrue(imageBytes.SequenceEqual(mediaValue.GetContent()));
            Assert.AreEqual(contentTypeImageJpeg, mediaValue.GetMIMEType());
        }

        [TestMethod]
        public void GetMediaContentShouldReturnNullFor204Response()
        {
            var noContentResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.NoContent,
                Content = null,
            };

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(noContentResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            MediaValue mediaValue = docScanClient.GetMediaContent(_someSessionId, _someMediaId);

            Assert.IsNull(mediaValue);
        }

        [TestMethod]
        public void CreateSessionOverviewPdfShouldReturnPdfBytes()
        {
            string contentTypePdf = "application/pdf";

            byte[] pdfBytes = Encoding.UTF8.GetBytes("pdf-body");
            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.Created,
                Content = new ByteArrayContent(pdfBytes),
            };
            successResponse.Content.Headers.Add(Constants.Api.ContentTypeHeader, contentTypePdf);

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            MediaValue pdf = docScanClient.CreateSessionOverviewPdf(_someSessionId);

            Assert.IsTrue(pdfBytes.SequenceEqual(pdf.GetContent()));
            Assert.AreEqual(contentTypePdf, pdf.GetMIMEType());
        }

        [TestMethod]
        public void CreateSessionOverviewPdfShouldReturnPdfBytesWithOptions()
        {
            string contentTypePdf = "application/pdf";

            byte[] pdfBytes = Encoding.UTF8.GetBytes("pdf-body");
            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.Created,
                Content = new ByteArrayContent(pdfBytes),
            };
            successResponse.Content.Headers.Add(Constants.Api.ContentTypeHeader, contentTypePdf);

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            var payload = new SessionOverviewPdfPayload(includeImages: true, includeExtractedText: true, includeDeviceTracking: false);
            MediaValue pdf = docScanClient.CreateSessionOverviewPdf(_someSessionId, payload);

            Assert.IsTrue(pdfBytes.SequenceEqual(pdf.GetContent()));
            Assert.AreEqual(contentTypePdf, pdf.GetMIMEType());
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void CreateSessionOverviewPdfShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.CreateSessionOverviewPdf(_someSessionId);
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        public void CreateSessionOverviewPdfShouldSendOptionsWrappedRequestBody()
        {
            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.Created,
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes("pdf-body")),
            };
            successResponse.Content.Headers.Add(Constants.Api.ContentTypeHeader, "application/pdf");

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            var payload = new SessionOverviewPdfPayload(includeImages: false, includeExtractedText: false, includeDeviceTracking: false);
            docScanClient.CreateSessionOverviewPdf(_someSessionId, payload);

            handlerMock.Protected().Verify(
                "SendAsync",
                Times.Once(),
                ItExpr.Is<HttpRequestMessage>(req =>
                    req.Content.ReadAsStringAsync().Result == "{\"options\":{\"include_images\":false,\"include_extracted_text\":false,\"include_device_tracking\":false}}"),
                ItExpr.IsAny<System.Threading.CancellationToken>());
        }

        [TestMethod]
        public void GetSupportedDocumentShouldSucceed()
        {
            var passport = new SupportedDocument("PASSPORT");
            var drivingLicence = new SupportedDocument("DRIVING_LICENCE");

            var supportedDocumentsResponse = new SupportedDocumentsResponse(
                new List<SupportedCountry>{
                    new SupportedCountry(
                    "FRA",
                    new List<SupportedDocument> { passport, drivingLicence })
                });

            string jsonResponse = JsonConvert.SerializeObject(supportedDocumentsResponse);

            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse),
            };

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            SupportedDocumentsResponse result = docScanClient.GetSupportedDocuments(false);

            Assert.AreEqual(1, result.SupportedCountries.Count);
            Assert.AreEqual("FRA", result.SupportedCountries[0].Code);
            Assert.AreEqual("PASSPORT", result.SupportedCountries[0].SupportedDocuments[0].Type);
            Assert.AreEqual("DRIVING_LICENCE", result.SupportedCountries[0].SupportedDocuments[1].Type);
        }

        [TestMethod]
        public void GetSupportedDocumentWithIsStrictlyLatinFlagShouldSucceed()
        {
            var passport = new SupportedDocument("PASSPORT");
            var drivingLicence = new SupportedDocument("DRIVING_LICENCE");

            var supportedDocumentsResponse = new SupportedDocumentsResponse(
                new List<SupportedCountry>{
                    new SupportedCountry(
                    "FRA",
                    new List<SupportedDocument> { passport, drivingLicence })
                });

            string jsonResponse = JsonConvert.SerializeObject(supportedDocumentsResponse);

            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse),
            };

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            SupportedDocumentsResponse result = docScanClient.GetSupportedDocuments(true);

            Assert.AreEqual(1, result.SupportedCountries.Count);
            Assert.AreEqual("FRA", result.SupportedCountries[0].Code);
            Assert.AreEqual("PASSPORT", result.SupportedCountries[0].SupportedDocuments[0].Type);
            Assert.AreEqual("DRIVING_LICENCE", result.SupportedCountries[0].SupportedDocuments[1].Type);
        }

        [TestMethod]
        public void GetSupportedDocumentWithIsLatinShouldSucceed()
        {
            var passport = new SupportedDocument("PASSPORT", true);
            var drivingLicence = new SupportedDocument("DRIVING_LICENCE", true);

            var supportedDocumentsResponse = new SupportedDocumentsResponse(
                new List<SupportedCountry>{
                    new SupportedCountry(
                    "FRA",
                    new List<SupportedDocument> { passport, drivingLicence })
                });

            string jsonResponse = JsonConvert.SerializeObject(supportedDocumentsResponse);

            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse),
            };

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            SupportedDocumentsResponse result = docScanClient.GetSupportedDocuments(false);

            Assert.AreEqual(1, result.SupportedCountries.Count);
            Assert.AreEqual("FRA", result.SupportedCountries[0].Code);
            Assert.AreEqual("PASSPORT", result.SupportedCountries[0].SupportedDocuments[0].Type);
            Assert.AreEqual("DRIVING_LICENCE", result.SupportedCountries[0].SupportedDocuments[1].Type);
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void GetSupportedDocumentsShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.GetSupportedDocuments(false);
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        public void ConstructClientWithNullHttpClientShouldSucceed()
        {
            var docScanClient = new DocScanClient(_sdkId, _keyPair, null);
            Assert.IsNotNull(docScanClient);
        }

        [TestMethod]
        public void CreateFaceCaptureResourceShouldSucceed()
        {
            string id = "someId";
            int frames = 4;
            dynamic createFaceCaptureResourceResponse = new { id, frames };
            DocScanClient docScanClient = SetupDocScanClient(createFaceCaptureResourceResponse);

            CreateFaceCaptureResourceResponse result = docScanClient.CreateFaceCaptureResource(_someSessionId, _createFaceCaptureResourcePayload);

            Assert.AreEqual(id, result.Id);
            Assert.AreEqual(frames, result.Frames);
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void CreateFaceCaptureResourceShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.CreateFaceCaptureResource(_someSessionId, _createFaceCaptureResourcePayload);
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        public void UploadFaceCaptureImageShouldSucceed()
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(HttpStatusCode.OK);

            Action act = () => docScanClient.UploadFaceCaptureImage(_someSessionId, _someResourceId, _uploadFaceCaptureImagePayload);

            Assert.That.DoesNotThrowException(act);
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void UploadFaceCaptureImageShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.UploadFaceCaptureImage(_someSessionId, _someResourceId, _uploadFaceCaptureImagePayload);
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        public void GetSessionConfigurationShouldSucceed()
        {
            int clientSessionTokenTtl = 3600;
            var requestedChecks = new List<string> { "check1", "check2" };
            string biometricConsent = "someBiometricConsent";
            // Use plain anonymous objects instead of Moq proxies to avoid OOM during JSON serialization
            var requiredIdDocumentResourceResponse = new { type = DocScanConstants.IdDocument };
            var requiredSupplementaryDocumentResourceResponse = new { type = DocScanConstants.SupplementaryDocument };
            var requiredLivenessResourceResponse = new { type = DocScanConstants.Liveness, liveness_type = "UNKNOWN" };
            var requiredZoomLivenessResourceResponse = new { type = DocScanConstants.Liveness, liveness_type = DocScanConstants.Zoom };
            var relyingBusinessAllowedSourceResponse = new { type = DocScanConstants.RelyingBusiness };
            var allowedSources = new List<object> { relyingBusinessAllowedSourceResponse };
            var id = "someId";
            var state = "someState";
            var requiredFaceCaptureResourceResponse = new { type = DocScanConstants.FaceCapture, allowed_sources = allowedSources, id, state };
            var requiredResourceResponses = new List<object>
            {
                requiredIdDocumentResourceResponse,
                requiredSupplementaryDocumentResourceResponse,
                requiredLivenessResourceResponse,
                requiredZoomLivenessResourceResponse,
                requiredFaceCaptureResourceResponse
            };
            dynamic captureResponse = new
            {
                biometric_consent = biometricConsent,
                required_resources = requiredResourceResponses
            };
            dynamic sessionConfigurationResponse = new
            {
                client_session_token_ttl = clientSessionTokenTtl,
                session_id = _someSessionId,
                requested_checks = requestedChecks,
                capture = captureResponse
            };
            DocScanClient docScanClient = SetupDocScanClient(sessionConfigurationResponse);

            SessionConfigurationResponse result = docScanClient.GetSessionConfiguration(_someSessionId);

            var faceCaptureResourceRequirement = result.Capture.GetFaceCaptureResourceRequirements().First();

            Assert.AreEqual(clientSessionTokenTtl, result.ClientSessionTokenTtl);
            Assert.AreEqual(_someSessionId, result.SessionId);
            CollectionAssert.AreEqual(requestedChecks, result.RequestedChecks);
            Assert.AreEqual(biometricConsent, result.Capture.BiometricConsent);
            Assert.AreEqual(requiredResourceResponses.Count, result.Capture.RequiredResources.Count);
            Assert.AreEqual(2, result.Capture.GetDocumentResourceRequirements().Count);
            Assert.AreEqual(1, result.Capture.GetIdDocumentResourceRequirements().Count);
            Assert.AreEqual(1, result.Capture.GetSupplementaryResourceRequirements().Count);
            Assert.AreEqual(2, result.Capture.GetLivenessResourceRequirements().Count);
            Assert.AreEqual(1, result.Capture.GetZoomLivenessResourceRequirements().Count);
            Assert.AreEqual(1, result.Capture.GetFaceCaptureResourceRequirements().Count);
            Assert.IsTrue(faceCaptureResourceRequirement.IsRelyingBusinessAllowed);
            Assert.AreEqual(id, faceCaptureResourceRequirement.Id);
            Assert.AreEqual(state, faceCaptureResourceRequirement.State);
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void GetSessionConfigurationShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.GetSessionConfiguration(_someSessionId);
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }


        [TestMethod]
        public void ShouldParseIdentityProfileResponse()
        {
            string mediaId = "c69ff2db-6caf-4e74-8386-037711bbc8d7";
            string getSessionResult;
            using (StreamReader r = File.OpenText("TestData/GetSessionResultWithIdentityProfile.json"))
            {
                getSessionResult = r.ReadToEnd();
            }

            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(getSessionResult),
            };

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            GetSessionResult result = docScanClient.GetSession("some-session-id");

            Assert.AreEqual("DONE", result.IdentityProfile.Result);
            Assert.AreEqual("someStringHere", result.IdentityProfile.SubjectId);
            Assert.AreEqual("MANDATORY_DOCUMENT_COULD_NOT_BE_PROVIDED", result.IdentityProfile.FailureReason.ReasonCode);

            Assert.AreEqual("UK_TFIDA", result.IdentityProfile.Report["trust_framework"]);
            JToken expectedSchemesCompliance = JToken.FromObject(
            new[]
            {
                new
                {
                    scheme = new
                    {
                        type=  "DBS",
                        objective=  "STANDARD"
                    },
                    requirements_met = true,
                    requirements_not_met_info = "some string here"
                }
            });
            Assert.IsTrue(JToken.DeepEquals(
                JToken.FromObject(expectedSchemesCompliance),
                result.IdentityProfile.Report["schemes_compliance"]));

            Assert.AreEqual(mediaId, result.IdentityProfile.Report["media"]["id"]);
        }

        [TestMethod]
        public void ShouldParseAdvancedIdentityProfileResponse()
        {
            string mediaId = "c69ff2db-6caf-4e74-8386-037711bbc8d7";
            string getSessionResult;
            using (StreamReader r = File.OpenText("TestData/GetSessionResultWithAdvancedIdentityProfile.json"))
            {
                getSessionResult = r.ReadToEnd();
            }

            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(getSessionResult),
            };

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(successResponse);
            var httpClient = new HttpClient(handlerMock.Object);

            DocScanClient docScanClient = new DocScanClient(_sdkId, _keyPair, httpClient);

            GetSessionResult result = docScanClient.GetSession("some-session-id");

            Assert.AreEqual("DONE", result.AdvancedIdentityProfile.Result);
            Assert.AreEqual("someStringHere", result.AdvancedIdentityProfile.SubjectId);
            Assert.AreEqual("MANDATORY_DOCUMENT_COULD_NOT_BE_PROVIDED", result.AdvancedIdentityProfile.FailureReason.ReasonCode);

            Assert.AreEqual("UK_TFIDA", result.AdvancedIdentityProfile.Report["compliance"][0]["trust_framework"]);
            Assert.AreEqual(mediaId, result.AdvancedIdentityProfile.Report["media"]["id"].Value<string>());
        }


        private const string _trackedDevicesJson = @"[
  {
    ""event"": ""CONFIG_FIRST_LOADED"",
    ""created"": ""2021-06-11T11:39:24Z"",
    ""device"": {
      ""ip_address"": ""123.123.123.123"",
      ""manufacture_name"": ""Apple"",
      ""model_name"": ""IphoneX"",
      ""os_name"": ""MacOs"",
      ""os_version"": ""10.13.14"",
      ""browser_name"": ""Chrome"",
      ""browser_version"": ""72.0.3626.119"",
      ""locale"": ""en-GB"",
      ""client_version"": ""2.12.0""
    }
  },
  {
    ""event"": ""RESOURCE_CREATED"",
    ""resource_id"": ""3fa85f64-5717-4562-b3fc-2c963f66afa6"",
    ""created"": ""2021-06-11T11:40:30Z"",
    ""device"": {
      ""ip_address"": ""123.123.123.124"",
      ""manufacture_name"": ""Samsung""
    }
  },
  {
    ""event"": ""CLIENT_SESSION_TOKEN_DELETED"",
    ""created"": ""2021-06-11T11:41:00Z"",
    ""device"": {}
  }
]";

        [TestMethod]
        public void GetTrackedDevicesShouldReturnAllDeviceEvents()
        {
            DocScanClient docScanClient = SetupDocScanClientWithJson(_trackedDevicesJson, out _);

            List<TrackedDeviceResponse> trackedDevices = docScanClient.GetTrackedDevices(_someSessionId);

            Assert.AreEqual(3, trackedDevices.Count);

            TrackedDeviceResponse configLoaded = trackedDevices[0];
            Assert.AreEqual("CONFIG_FIRST_LOADED", configLoaded.Event);
            Assert.IsNull(configLoaded.ResourceId);
            Assert.AreEqual(new DateTime(2021, 6, 11, 11, 39, 24, DateTimeKind.Utc), configLoaded.Created);
            Assert.AreEqual("123.123.123.123", configLoaded.Device.IpAddress);
            Assert.AreEqual("Apple", configLoaded.Device.ManufactureName);
            Assert.AreEqual("IphoneX", configLoaded.Device.ModelName);
            Assert.AreEqual("MacOs", configLoaded.Device.OsName);
            Assert.AreEqual("10.13.14", configLoaded.Device.OsVersion);
            Assert.AreEqual("Chrome", configLoaded.Device.BrowserName);
            Assert.AreEqual("72.0.3626.119", configLoaded.Device.BrowserVersion);
            Assert.AreEqual("en-GB", configLoaded.Device.Locale);
            Assert.AreEqual("2.12.0", configLoaded.Device.ClientVersion);

            TrackedDeviceResponse resourceCreated = trackedDevices[1];
            Assert.AreEqual("RESOURCE_CREATED", resourceCreated.Event);
            Assert.AreEqual("3fa85f64-5717-4562-b3fc-2c963f66afa6", resourceCreated.ResourceId);
            Assert.AreEqual(new DateTime(2021, 6, 11, 11, 40, 30, DateTimeKind.Utc), resourceCreated.Created);
            Assert.AreEqual("123.123.123.124", resourceCreated.Device.IpAddress);
            Assert.AreEqual("Samsung", resourceCreated.Device.ManufactureName);
            Assert.IsNull(resourceCreated.Device.ModelName);

            TrackedDeviceResponse tokenDeleted = trackedDevices[2];
            Assert.AreEqual("CLIENT_SESSION_TOKEN_DELETED", tokenDeleted.Event);
            Assert.IsNotNull(tokenDeleted.Device);
            Assert.IsNull(tokenDeleted.Device.IpAddress);
        }

        [TestMethod]
        public void GetTrackedDevicesShouldIgnoreIpIsoCountryCodeIfStillReturned()
        {
            // Core no longer returns ip_iso_country_code (CO-2292); an older response that still has it must parse fine
            string json = @"[{
                ""event"": ""CONFIG_FIRST_LOADED"",
                ""created"": ""2021-06-11T11:39:24Z"",
                ""device"": { ""ip_address"": ""123.123.123.123"", ""ip_iso_country_code"": ""GBR"", ""locale"": ""en-GB"" }
            }]";
            DocScanClient docScanClient = SetupDocScanClientWithJson(json, out _);

            List<TrackedDeviceResponse> trackedDevices = docScanClient.GetTrackedDevices(_someSessionId);

            Assert.AreEqual(1, trackedDevices.Count);
            Assert.AreEqual("123.123.123.123", trackedDevices[0].Device.IpAddress);
            Assert.AreEqual("en-GB", trackedDevices[0].Device.Locale);
        }

        [TestMethod]
        public async Task GetTrackedDevicesAsyncShouldReturnAllDeviceEvents()
        {
            DocScanClient docScanClient = SetupDocScanClientWithJson(_trackedDevicesJson, out _);

            List<TrackedDeviceResponse> trackedDevices = await docScanClient.GetTrackedDevicesAsync(_someSessionId);

            Assert.AreEqual(3, trackedDevices.Count);
            Assert.AreEqual("RESOURCE_CREATED", trackedDevices[1].Event);
        }

        [TestMethod]
        public void GetTrackedDevicesShouldReturnEmptyListWhenNoDevicesAreTracked()
        {
            DocScanClient docScanClient = SetupDocScanClientWithJson("[]", out _);

            List<TrackedDeviceResponse> trackedDevices = docScanClient.GetTrackedDevices(_someSessionId);

            Assert.IsNotNull(trackedDevices);
            Assert.AreEqual(0, trackedDevices.Count);
        }

        [TestMethod]
        public void GetTrackedDevicesShouldSendGetRequestWithoutBodyToTrackedDevicesPath()
        {
            DocScanClient docScanClient = SetupDocScanClientWithJson("[]", out Mock<HttpMessageHandler> handlerMock);

            docScanClient.GetTrackedDevices(_someSessionId);

            handlerMock.Protected().Verify(
                "SendAsync",
                Times.Once(),
                ItExpr.Is<HttpRequestMessage>(req =>
                    req.Method == HttpMethod.Get
                    && req.RequestUri.AbsolutePath.EndsWith($"/sessions/{_someSessionId}/tracked-devices")
                    && req.Content == null),
                ItExpr.IsAny<System.Threading.CancellationToken>());
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void GetTrackedDevicesShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.GetTrackedDevices(_someSessionId);
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        public void DeleteTrackedDevicesShouldSucceedForNoContentResponse()
        {
            var noContentResponse = new HttpResponseMessage(HttpStatusCode.NoContent);
            Mock<HttpMessageHandler> handlerMock = Http.SetupMockMessageHandler(noContentResponse);
            var docScanClient = new DocScanClient(_sdkId, _keyPair, new HttpClient(handlerMock.Object));

            docScanClient.DeleteTrackedDevices(_someSessionId);

            handlerMock.Protected().Verify(
                "SendAsync",
                Times.Once(),
                ItExpr.Is<HttpRequestMessage>(req =>
                    req.Method == HttpMethod.Delete
                    && req.RequestUri.AbsolutePath.EndsWith($"/sessions/{_someSessionId}/tracked-devices")
                    && req.Content == null),
                ItExpr.IsAny<System.Threading.CancellationToken>());
        }

        [TestMethod]
        public async Task DeleteTrackedDevicesAsyncShouldSucceedForNoContentResponse()
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(HttpStatusCode.NoContent);

            await docScanClient.DeleteTrackedDevicesAsync(_someSessionId);
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.InternalServerError)]
        [DataRow(HttpStatusCode.RequestTimeout)]
        [DataRow(HttpStatusCode.NotFound)]
        [DataRow(HttpStatusCode.Forbidden)]
        public void DeleteTrackedDevicesShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            var aggregateException = Assert.ThrowsExactly<AggregateException>(() =>
            {
                docScanClient.DeleteTrackedDevices(_someSessionId);
            });

            Assert.IsTrue(TestTools.Exceptions.IsExceptionInAggregateException<DocScanException>(aggregateException));
        }

        [TestMethod]
        [DataRow(HttpStatusCode.BadRequest)]
        [DataRow(HttpStatusCode.Unauthorized)]
        [DataRow(HttpStatusCode.NotFound)]
        public async Task DeleteTrackedDevicesAsyncShouldThrowForNonSuccessStatusCode(HttpStatusCode httpStatusCode)
        {
            DocScanClient docScanClient = SetupDocScanClientResponse(httpStatusCode);

            await Assert.ThrowsExactlyAsync<DocScanException>(async () =>
            {
                await docScanClient.DeleteTrackedDevicesAsync(_someSessionId);
            });
        }

        private DocScanClient SetupDocScanClientWithJson(string json, out Mock<HttpMessageHandler> handlerMock)
        {
            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(json),
            };
            handlerMock = Http.SetupMockMessageHandler(successResponse);
            return new DocScanClient(_sdkId, _keyPair, new HttpClient(handlerMock.Object));
        }

        private DocScanClient SetupDocScanClient(dynamic responseContent)
        {
            string jsonResponse = JsonConvert.SerializeObject(responseContent,
                new JsonSerializerSettings()
                {
                    ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                    MaxDepth = 32
                }
                );
            var successResponse = new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent(jsonResponse),
            };
            Mock<HttpMessageHandler> handlerMock = Http.SetupMockMessageHandler(successResponse);
            return new DocScanClient(_sdkId, _keyPair, new HttpClient(handlerMock.Object));
        }

        private DocScanClient SetupDocScanClientResponse(HttpStatusCode httpStatusCode)
        {
            var response = new HttpResponseMessage
            {
                StatusCode = httpStatusCode,
                Content = new StringContent("{}"),
            };

            Mock<HttpMessageHandler> handlerMock = Auth.Tests.Common.Http.SetupMockMessageHandler(response);
            var httpClient = new HttpClient(handlerMock.Object);

            return new DocScanClient(_sdkId, _keyPair, httpClient);
        }
    }
}