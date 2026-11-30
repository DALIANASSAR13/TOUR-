namespace TourGuide.BLL.DTOs.Payment;

public record StripeCheckoutRequest(
    int BookingId,
    long AmountCents,
    string Email,
    string SuccessUrl,
    string CancelUrl);