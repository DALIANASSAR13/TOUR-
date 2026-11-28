using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TourGuide.BLL.Common;
using TourGuide.BLL.DTOs.Payment;
using TourGuide.BLL.Options;

namespace TourGuide.BLL.Infrastructure;

public class PaymobGateway : IPaymobGateway
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly PaymobOptions _options;

    public PaymobGateway(IOptions<PaymobOptions> options) => _options = options.Value;

    public async Task<Result<string>> CreateCheckoutAsync(PaymobCheckoutRequest request, CancellationToken ct = default)
    {
        var body = new
        {
            amount = request.AmountCents,
            currency = "EGP",
            payment_methods = new[] { _options.IntegrationId },
            items = new[]
            {
                new { name = "Tour guide booking", amount = request.AmountCents, quantity = 1 }
            },
            billing_data = new
            {
                first_name = request.FirstName,
                last_name = request.LastName,
                email = request.Email,
                phone_number = request.PhoneNumber
            },
            special_reference = request.Reference,
            notification_url = request.NotificationUrl,
            redirection_url = request.RedirectionUrl
        };

        using var message = new HttpRequestMessage(HttpMethod.Post, $"{_options.BaseUrl}/v1/intention/");
        message.Headers.Authorization = new AuthenticationHeaderValue("Token", _options.SecretKey);
        message.Content = JsonContent.Create(body);

        try
        {
            using var response = await Http.SendAsync(message, ct);
            var text = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
                return Result<string>.Fail(ErrorCodes.Validation,
                    $"Paymob error {(int)response.StatusCode}: {text}");

            using var json = JsonDocument.Parse(text);
            var clientSecret = json.RootElement.GetProperty("client_secret").GetString()!;

            return Result<string>.Ok(
                $"{_options.BaseUrl}/unifiedcheckout/?publicKey={Uri.EscapeDataString(_options.PublicKey)}" +
                $"&clientSecret={Uri.EscapeDataString(clientSecret)}");
        }
        catch (HttpRequestException)
        {
            return Result<string>.Fail(ErrorCodes.Validation, "Could not reach Paymob. Try again.");
        }
    }
}