using TourGuide.BLL.Common;

namespace TourGuide.BLL.Services.Interfaces;

public interface IStripePaymentService
{
    Task<Result<string>> StartAsync(string touristId, int bookingId, string siteUrl, CancellationToken ct = default);

    Task<Result> ConfirmAsync(string touristId, string sessionId, CancellationToken ct = default);
}