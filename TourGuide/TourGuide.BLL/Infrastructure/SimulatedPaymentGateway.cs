using TourGuide.BLL.DTOs.Payment;

namespace TourGuide.BLL.Infrastructure;

// Simulated payment (BR-12): always succeeds, stores no card data.
public class SimulatedPaymentGateway : IPaymentGateway
{
    public Task<GatewayResult> ChargeAsync(decimal amount, CardDetails card, CancellationToken ct = default) =>
        Task.FromResult(new GatewayResult(true, Guid.NewGuid().ToString()));
}