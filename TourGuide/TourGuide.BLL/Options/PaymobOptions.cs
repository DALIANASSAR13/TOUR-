namespace TourGuide.BLL.Options;

public class PaymobOptions
{
    public const string SectionName = "Paymob";

    public string SecretKey { get; set; } = string.Empty;
    public string PublicKey { get; set; } = string.Empty;
    public string HmacSecret { get; set; } = string.Empty;
    public int IntegrationId { get; set; }
    public decimal UsdToEgpRate { get; set; }
    public string BaseUrl { get; set; } = string.Empty;
    public string PublicBaseUrl { get; set; } = string.Empty; // ngrok URL, for the webhook
}