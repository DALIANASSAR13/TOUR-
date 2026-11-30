namespace TourGuide.BLL.DTOs.Payment;

public record StripeSessionDto(
    string PaymentStatus,
    long AmountTotal,
    string Currency,
    string BookingId,
    string PaymentIntentId);