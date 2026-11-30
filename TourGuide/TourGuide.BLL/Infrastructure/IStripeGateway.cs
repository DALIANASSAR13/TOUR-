using TourGuide.BLL.Common;
using TourGuide.BLL.DTOs.Payment;

namespace TourGuide.BLL.Infrastructure;

public interface IStripeGateway
{
    // Returns the URL of the Stripe checkout page.
    Task<Result<string>> CreateSessionAsync(StripeCheckoutRequest request, CancellationToken ct = default);

    Task<Result<StripeSessionDto>> GetSessionAsync(string sessionId, CancellationToken ct = default);
}