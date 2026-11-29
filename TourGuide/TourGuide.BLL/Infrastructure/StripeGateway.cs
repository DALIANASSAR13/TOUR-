using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TourGuide.BLL.Common;
using TourGuide.BLL.DTOs.Payment;
using TourGuide.BLL.Options;

namespace TourGuide.BLL.Infrastructure;

public class StripeGateway : IStripeGateway
{
    private const string SessionsUrl = "https://api.stripe.com/v1/checkout/sessions";
    private const string Failure = "Payment is not available right now. Try again later.";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly StripeOptions _options;
    private readonly ILogger<StripeGateway> _logger;

    public StripeGateway(IOptions<StripeOptions> options, ILogger<StripeGateway> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<Result<string>> CreateSessionAsync(StripeCheckoutRequest request, CancellationToken ct = default)
    {
        var form = new Dictionary<string, string>
        {
            ["mode"] = "payment",
            ["line_items[0][price_data][currency]"] = "usd",
            ["line_items[0][price_data][unit_amount]"] = request.AmountCents.ToString(),
            ["line_items[0][price_data][product_data][name]"] = "Tour guide booking",
            ["line_items[0][quantity]"] = "1",
            ["client_reference_id"] = request.BookingId.ToString(),
            ["customer_email"] = request.Email,
            ["success_url"] = request.SuccessUrl,
            ["cancel_url"] = request.CancelUrl
        };

        using var message = new HttpRequestMessage(HttpMethod.Post, SessionsUrl)
        {
            Content = new FormUrlEncodedContent(form)
        };

        var json = await SendAsync(message, ct);
        return json is null
            ? Result<string>.Fail(ErrorCodes.Validation, Failure)
            : Result<string>.Ok(Read(json.Value, "url"));
    }

    public async Task<Result<StripeSessionDto>> GetSessionAsync(string sessionId, CancellationToken ct = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get,
            $"{SessionsUrl}/{Uri.EscapeDataString(sessionId)}");

        var json = await SendAsync(message, ct);
        if (json is null)
            return Result<StripeSessionDto>.Fail(ErrorCodes.Validation, Failure);

        var session = json.Value;
        long.TryParse(Read(session, "amount_total"), out var amount);

        return Result<StripeSessionDto>.Ok(new StripeSessionDto(
            Read(session, "payment_status"),
            amount,
            Read(session, "currency"),
            Read(session, "client_reference_id"),
            Read(session, "payment_intent")));
    }

    private async Task<JsonElement?> SendAsync(HttpRequestMessage message, CancellationToken ct)
    {
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.SecretKey);

        try
        {
            using var response = await Http.SendAsync(message, ct);
            var text = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Stripe error {Status}: {Body}", (int)response.StatusCode, text);
                return null;
            }

            using var document = JsonDocument.Parse(text);
            return document.RootElement.Clone();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Could not reach Stripe.");
            return null;
        }
    }

    private static string Read(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
            return string.Empty;

        return value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();
    }
}