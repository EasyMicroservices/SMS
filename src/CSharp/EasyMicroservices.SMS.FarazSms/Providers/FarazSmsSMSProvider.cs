using EasyMicroservices.ServiceContracts;
using EasyMicroservices.SMS.Models.Requests;
using EasyMicroservices.SMS.Models.Responses;
using EasyMicroservices.SMS.Providers;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace EasyMicroservices.SMS.FarazSms.Providers
{
    /// <summary>
    /// Faraz SMS provider. Sends messages through the Faraz SMS REST API.
    /// Official docs: https://docs.farazsms.com
    /// </summary>
    public class FarazSmsSMSProvider : BaseSMSProvider
    {
        /// <summary>
        /// Default Faraz SMS REST API base address.
        /// </summary>
        public const string DefaultApiAddress = "https://api.farazsms.com";

        const string SimpleSmsPath = "/ws/v1/sms/simple";
        const string PatternSmsPath = "/ws/v1/sms/pattern";
        const string NumberFormat = "english";
        const string ApiKeyHeaderName = "Api-Key";

        private readonly string _apiKey;
        private readonly string _apiAddress;
        private readonly HttpClient _httpClient;

        /// <summary>
        /// 
        /// </summary>
        /// <param name="apiKey"></param>
        /// <param name="apiAddress"></param>
        /// <param name="httpClient"></param>
        public FarazSmsSMSProvider(string apiKey, string apiAddress = default, HttpClient httpClient = default)
        {
            apiKey.ThrowIfNull(nameof(apiKey));
            _apiKey = apiKey;
            _apiAddress = apiAddress.HasValue() ? apiAddress.TrimEnd('/') : DefaultApiAddress;
            if (httpClient is null)
                httpClient = new HttpClient();
            _httpClient = httpClient;
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="multipleTextMessageRequest"></param>
        /// <returns></returns>
        /// <exception cref="System.Exception"></exception>
        protected override async Task<List<string>> ApiSendAsync(MultipleTextMessageRequest multipleTextMessageRequest)
        {
            multipleTextMessageRequest.Text.ThrowIfNull(nameof(multipleTextMessageRequest.Text));
            if (multipleTextMessageRequest.ToNumbers == null || multipleTextMessageRequest.ToNumbers.Count == 0)
                throw new Exception("Send sms error : recipients are required");

            string lineNumber = multipleTextMessageRequest.Senders.FirstOrEmptyException();
            string requestContent = BuildSimpleSmsJson(multipleTextMessageRequest.Text, multipleTextMessageRequest.ToNumbers, lineNumber);
            string json = await PostAsync(SimpleSmsPath, requestContent);
            return new List<string>()
            {
                ParseSendId(json)
            };
        }

        /// <summary>
        /// Sends a Faraz SMS pattern / OTP message.
        /// </summary>
        /// <param name="code">Pattern code.</param>
        /// <param name="recipient">Recipient mobile number.</param>
        /// <param name="attributes">Pattern attribute values.</param>
        /// <param name="lineNumber">Sender line number.</param>
        /// <returns></returns>
        public Task<MessageContract<SingleTextMessageResponse>> SendPatternAsync(string code, string recipient, IDictionary<string, string> attributes, string lineNumber)
        {
            return ExceptionHelper.ExceptionHandler(async () =>
            {
                code.ThrowIfNull(nameof(code));
                recipient.ThrowIfNull(nameof(recipient));
                lineNumber.ThrowIfNull(nameof(lineNumber));

                string requestContent = BuildPatternSmsJson(code, recipient, attributes, lineNumber);
                string json = await PostAsync(PatternSmsPath, requestContent);
                return (MessageContract<SingleTextMessageResponse>)new SingleTextMessageResponse()
                {
                    Id = ParseSendId(json)
                };
            }, (ex) => ex);
        }

        async Task<string> PostAsync(string path, string requestContent)
        {
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, _apiAddress + path))
            {
                request.Headers.TryAddWithoutValidation(ApiKeyHeaderName, _apiKey);
                request.Headers.TryAddWithoutValidation("Accept", "application/json");
                request.Content = new StringContent(requestContent, Encoding.UTF8, "application/json");

                HttpResponseMessage response = await _httpClient.SendAsync(request);
                string json = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                    throw new Exception($"Send sms error : {json}");
                return json;
            }
        }

        static string BuildSimpleSmsJson(string text, IEnumerable<string> recipients, string lineNumber)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("{\"text\":\"");
            builder.Append(EscapeJson(text));
            builder.Append("\",\"recipients\":[");
            builder.Append(string.Join(",", recipients.Select(n => $"\"{EscapeJson(n)}\"")));
            builder.Append("],\"line_number\":\"");
            builder.Append(EscapeJson(lineNumber));
            builder.Append("\",\"number_format\":\"");
            builder.Append(NumberFormat);
            builder.Append("\"}");
            return builder.ToString();
        }

        static string BuildPatternSmsJson(string code, string recipient, IDictionary<string, string> attributes, string lineNumber)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("{\"code\":\"");
            builder.Append(EscapeJson(code));
            builder.Append("\",\"attributes\":{");
            if (attributes != null && attributes.Count > 0)
            {
                builder.Append(string.Join(",", attributes.Select(pair => $"\"{EscapeJson(pair.Key)}\":\"{EscapeJson(pair.Value)}\"")));
            }
            builder.Append("},\"recipient\":\"");
            builder.Append(EscapeJson(recipient));
            builder.Append("\",\"line_number\":\"");
            builder.Append(EscapeJson(lineNumber));
            builder.Append("\",\"number_format\":\"");
            builder.Append(NumberFormat);
            builder.Append("\"}");
            return builder.ToString();
        }

        static string ParseSendId(string json)
        {
            if (json.IsNullOrEmpty())
                throw new Exception("Send sms error : empty response");

            string status = ReadJsonStringProperty(json, "status");
            if (!string.Equals(status, "success", StringComparison.OrdinalIgnoreCase))
            {
                string message = ReadJsonStringProperty(json, "message");
                throw new Exception($"Send sms error : {(message.HasValue() ? message : json)}");
            }

            string id = ReadJsonId(json);
            if (id.IsNullOrEmpty())
                throw new Exception($"Send sms error : {json}");
            return id;
        }

        static string ReadJsonId(string json)
        {
            int dataIndex = IndexOfProperty(json, "data");
            string search = dataIndex >= 0 ? json.Substring(dataIndex) : json;
            int idIndex = IndexOfProperty(search, "id");
            if (idIndex < 0)
                return null;

            int colonIndex = search.IndexOf(':', idIndex);
            if (colonIndex < 0)
                return null;

            int start = colonIndex + 1;
            while (start < search.Length && char.IsWhiteSpace(search[start]))
                start++;
            if (start >= search.Length)
                return null;

            if (search[start] == '"')
            {
                int end = start + 1;
                StringBuilder builder = new StringBuilder();
                while (end < search.Length)
                {
                    char current = search[end];
                    if (current == '\\' && end + 1 < search.Length)
                    {
                        builder.Append(search[end + 1]);
                        end += 2;
                        continue;
                    }
                    if (current == '"')
                        break;
                    builder.Append(current);
                    end++;
                }
                return builder.ToString();
            }

            int numberEnd = start;
            while (numberEnd < search.Length && (char.IsDigit(search[numberEnd]) || search[numberEnd] == '-'))
                numberEnd++;
            if (numberEnd == start)
                return null;
            return search.Substring(start, numberEnd - start);
        }

        static string ReadJsonStringProperty(string json, string propertyName)
        {
            int propertyIndex = IndexOfProperty(json, propertyName);
            if (propertyIndex < 0)
                return null;

            int colonIndex = json.IndexOf(':', propertyIndex);
            if (colonIndex < 0)
                return null;

            int start = colonIndex + 1;
            while (start < json.Length && char.IsWhiteSpace(json[start]))
                start++;
            if (start >= json.Length || json[start] != '"')
                return null;

            int end = start + 1;
            StringBuilder builder = new StringBuilder();
            while (end < json.Length)
            {
                char current = json[end];
                if (current == '\\' && end + 1 < json.Length)
                {
                    builder.Append(json[end + 1]);
                    end += 2;
                    continue;
                }
                if (current == '"')
                    break;
                builder.Append(current);
                end++;
            }
            return builder.ToString();
        }

        static int IndexOfProperty(string json, string propertyName)
        {
            return json.IndexOf($"\"{propertyName}\"", StringComparison.Ordinal);
        }

        static string EscapeJson(string value)
        {
            if (value == null)
                return string.Empty;

            StringBuilder builder = new StringBuilder(value.Length);
            foreach (char current in value)
            {
                switch (current)
                {
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    default:
                        if (current < 32)
                            builder.Append("\\u" + ((int)current).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            builder.Append(current);
                        break;
                }
            }
            return builder.ToString();
        }
    }
}
