using System.Text.Json;
using TourGuide.BLL.Common;

namespace TourGuide.BLL.Services.Interfaces;

public interface IPaymobWebhookService
{
    Task<Result> HandleAsync(JsonElement body, string? hmac, CancellationToken ct = default);
}