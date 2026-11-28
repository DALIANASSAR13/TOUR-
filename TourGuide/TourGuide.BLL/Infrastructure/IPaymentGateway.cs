using TourGuide.BLL.DTOs.Payment;

namespace TourGuide.BLL.Infrastructure;

public interface IPaymentGateway
{
    Task<GatewayResult> ChargeAsync(decimal amount, CardDetails card, CancellationToken ct = default);
}