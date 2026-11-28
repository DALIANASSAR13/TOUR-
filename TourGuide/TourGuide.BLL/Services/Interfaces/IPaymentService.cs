using TourGuide.BLL.Common;
using TourGuide.BLL.DTOs.Payment;

namespace TourGuide.BLL.Services.Interfaces;

// FR-14.
public interface IPaymentService
{
    Task<Result<CheckoutDto>> GetCheckoutAsync(string touristId, int bookingId, CancellationToken ct = default);

    Task<Result<PaymentReceiptDto>> PayAsync(string touristId, PaymentRequest request, CancellationToken ct = default);

    Task<Result<string>> StartPaymobCheckoutAsync(string touristId, int bookingId, string siteUrl, CancellationToken ct = default);
}