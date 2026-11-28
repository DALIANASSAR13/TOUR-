using TourGuide.BLL.Common;
using TourGuide.BLL.DTOs.Payment;

namespace TourGuide.BLL.Infrastructure;

public interface IPaymobGateway
{
    // Returns the URL of the Paymob checkout page.
    Task<Result<string>> CreateCheckoutAsync(PaymobCheckoutRequest request, CancellationToken ct = default);
}