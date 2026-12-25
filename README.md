# SMS

EasyMicroservices SMS abstractions and provider implementations.

## Providers

- Kavenegar (`EasyMicroservices.SMS.Kavenegar`)
- Payamak Service IR (`EasyMicroservices.SMS.PayamakServiceIR`)
- Faraz SMS (`EasyMicroservices.SMS.FarazSms`)

## Faraz SMS (`FarazSms`)

Faraz SMS is a first-class SMS provider. It talks to the official Faraz SMS REST API.

- Website: https://farazsms.com
- Official docs: https://docs.farazsms.com
- Base URL: `https://api.farazsms.com`
- Auth header: `Api-Key: <YOUR_API_KEY>` (case-sensitive)
- `Content-Type: application/json`
- `Accept: application/json`

### Simple SMS

`POST https://api.farazsms.com/ws/v1/sms/simple`

```json
{"text": "<message>", "recipients": ["09120000000"], "line_number": "<line_number>", "number_format": "english"}
```

`Senders` supplies `line_number`. `ToNumber` / `ToNumbers` supply `recipients`. `Text` supplies `text`.

### Pattern / OTP SMS

`POST https://api.farazsms.com/ws/v1/sms/pattern`

```json
{"code": "<pattern_code>", "attributes": {"var1": "1"}, "recipient": "09120000000", "line_number": "<line_number>", "number_format": "english"}
```

The shared `ISMSProvider` interface covers simple text messages. Pattern / OTP sending is available on `FarazSmsSMSProvider.SendPatternAsync`.

### Usage

```csharp
using EasyMicroservices.SMS.FarazSms.Providers;
using EasyMicroservices.SMS.Models.Requests;

var provider = new FarazSmsSMSProvider("YOUR_API_KEY");

var singleResult = await provider.SendSingleAsync(new SingleTextMessageRequest()
{
    Senders = new List<string>() { "YOUR_LINE_NUMBER" },
    Text = "Hello from Faraz SMS",
    ToNumber = "09120000000"
});

var patternResult = await provider.SendPatternAsync(
    code: "YOUR_PATTERN_CODE",
    recipient: "09120000000",
    attributes: new Dictionary<string, string>() { { "var1", "1" } },
    lineNumber: "YOUR_LINE_NUMBER");
```
