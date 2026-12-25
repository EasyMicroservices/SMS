using EasyMicroservices.SMS.FarazSms.Providers;
using EasyMicroservices.SMS.Models.Requests;
using EasyMicroservices.SMS.Models.Responses;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace EasyMicroservices.SMS.Tests.Providers
{
    public class FarazSmsSMSProviderTest
    {
        const string ApiKey = "test-faraz-api-key";
        const string LineNumber = "90008361";
        const string SuccessBody = "{\"status\":\"success\",\"message\":\"\",\"data\":{\"id\":6976329,\"type\":\"simple\",\"status\":\"in-queue\"}}";

        [Fact]
        public async Task SendSingleAsync_PostsSimpleSmsToDefaultUrlWithApiKeyHeader()
        {
            RecordingHandler handler = new RecordingHandler(HttpStatusCode.OK, SuccessBody);
            FarazSmsSMSProvider provider = CreateProvider(handler);

            var result = await provider.SendSingleAsync(new SingleTextMessageRequest()
            {
                Senders = new List<string>() { LineNumber },
                Text = "Hello Faraz",
                ToNumber = "09120000000"
            });

            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal("6976329", result.Result.Id);
            Assert.Equal(HttpMethod.Post, handler.LastMethod);
            Assert.Equal("https://api.farazsms.com/ws/v1/sms/simple", handler.LastUri);
            Assert.Equal(ApiKey, handler.LastApiKey);
            Assert.Equal("application/json", handler.LastAccept);
            Assert.Equal("application/json", handler.LastContentType);
            Assert.Contains("\"text\":\"Hello Faraz\"", handler.LastBody);
            Assert.Contains("\"recipients\":[\"09120000000\"]", handler.LastBody);
            Assert.Contains("\"line_number\":\"90008361\"", handler.LastBody);
            Assert.Contains("\"number_format\":\"english\"", handler.LastBody);
        }

        [Fact]
        public async Task SendMultipleAsync_PostsAllRecipientsInJsonPayload()
        {
            RecordingHandler handler = new RecordingHandler(HttpStatusCode.OK, SuccessBody);
            FarazSmsSMSProvider provider = CreateProvider(handler);

            var result = await provider.SendMultipleAsync(new MultipleTextMessageRequest()
            {
                Senders = new List<string>() { LineNumber },
                Text = "Hello group",
                ToNumbers = new List<string>() { "09120000000", "09120000002" }
            });

            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal("6976329", result.Result.Ids.Single());
            Assert.Equal("https://api.farazsms.com/ws/v1/sms/simple", handler.LastUri);
            Assert.Contains("\"text\":\"Hello group\"", handler.LastBody);
            Assert.Contains("\"recipients\":[\"09120000000\",\"09120000002\"]", handler.LastBody);
            Assert.Contains("\"line_number\":\"90008361\"", handler.LastBody);
            Assert.Contains("\"number_format\":\"english\"", handler.LastBody);
        }

        [Fact]
        public async Task SendSingleAsync_UsesCustomApiAddress()
        {
            RecordingHandler handler = new RecordingHandler(HttpStatusCode.OK, SuccessBody);
            FarazSmsSMSProvider provider = new FarazSmsSMSProvider(ApiKey, "https://api.farazsms.com/", new HttpClient(handler));

            var result = await provider.SendSingleAsync(new SingleTextMessageRequest()
            {
                Senders = new List<string>() { LineNumber },
                Text = "Hello",
                ToNumber = "09120000000"
            });

            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal("https://api.farazsms.com/ws/v1/sms/simple", handler.LastUri);
        }

        [Fact]
        public async Task SendPatternAsync_PostsPatternPayloadWithApiKeyHeader()
        {
            RecordingHandler handler = new RecordingHandler(HttpStatusCode.OK, "{\"status\":\"success\",\"message\":\"\",\"data\":{\"id\":42,\"type\":\"pattern\",\"status\":\"in-queue\"}}");
            FarazSmsSMSProvider provider = CreateProvider(handler);

            var result = await provider.SendPatternAsync("pattern-code", "09120000000", new Dictionary<string, string>()
            {
                { "var1", "1" }
            }, LineNumber);

            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal("42", result.Result.Id);
            Assert.Equal(HttpMethod.Post, handler.LastMethod);
            Assert.Equal("https://api.farazsms.com/ws/v1/sms/pattern", handler.LastUri);
            Assert.Equal(ApiKey, handler.LastApiKey);
            Assert.Equal("application/json", handler.LastContentType);
            Assert.Contains("\"code\":\"pattern-code\"", handler.LastBody);
            Assert.Contains("\"attributes\":{\"var1\":\"1\"}", handler.LastBody);
            Assert.Contains("\"recipient\":\"09120000000\"", handler.LastBody);
            Assert.Contains("\"line_number\":\"90008361\"", handler.LastBody);
            Assert.Contains("\"number_format\":\"english\"", handler.LastBody);
        }

        [Fact]
        public async Task SendSingleAsync_WhenApiReturnsErrorStatus_ReturnsFailedContract()
        {
            RecordingHandler handler = new RecordingHandler(HttpStatusCode.OK, "{\"status\":\"error\",\"message\":\"Unauthorized\",\"data\":null}");
            FarazSmsSMSProvider provider = CreateProvider(handler);

            var result = await provider.SendSingleAsync(new SingleTextMessageRequest()
            {
                Senders = new List<string>() { LineNumber },
                Text = "Hello",
                ToNumber = "09120000000"
            });

            Assert.False(result.IsSuccess);
            Assert.Contains("Unauthorized", result.Error.Message);
        }

        [Fact]
        public async Task SendSingleAsync_WhenHttpCallFails_ReturnsFailedContract()
        {
            RecordingHandler handler = new RecordingHandler(HttpStatusCode.Unauthorized, "{\"status\":\"error\",\"message\":\"Unauthorized\",\"data\":null}");
            FarazSmsSMSProvider provider = CreateProvider(handler);

            var result = await provider.SendSingleAsync(new SingleTextMessageRequest()
            {
                Senders = new List<string>() { LineNumber },
                Text = "Hello",
                ToNumber = "09120000000"
            });

            Assert.False(result.IsSuccess);
            Assert.Contains("Unauthorized", result.Error.Message);
        }

        [Fact]
        public void Constructor_WhenApiKeyIsNull_Throws()
        {
            Assert.ThrowsAny<Exception>(() => new FarazSmsSMSProvider(null));
        }

        static FarazSmsSMSProvider CreateProvider(RecordingHandler handler)
        {
            return new FarazSmsSMSProvider(ApiKey, httpClient: new HttpClient(handler));
        }

        sealed class RecordingHandler : HttpMessageHandler
        {
            readonly HttpStatusCode _statusCode;
            readonly string _responseBody;

            public RecordingHandler(HttpStatusCode statusCode, string responseBody)
            {
                _statusCode = statusCode;
                _responseBody = responseBody;
            }

            public HttpMethod LastMethod { get; private set; }
            public string LastUri { get; private set; }
            public string LastApiKey { get; private set; }
            public string LastAccept { get; private set; }
            public string LastContentType { get; private set; }
            public string LastBody { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                LastMethod = request.Method;
                LastUri = request.RequestUri.ToString();
                if (request.Headers.TryGetValues("Api-Key", out IEnumerable<string> apiKeyValues))
                    LastApiKey = apiKeyValues.Single();
                LastAccept = request.Headers.Accept.FirstOrDefault()?.MediaType;
                LastContentType = request.Content?.Headers.ContentType?.MediaType;
                if (request.Content != null)
                    LastBody = await request.Content.ReadAsStringAsync();

                return new HttpResponseMessage(_statusCode)
                {
                    Content = new StringContent(_responseBody, Encoding.UTF8, "application/json")
                };
            }
        }
    }
}
