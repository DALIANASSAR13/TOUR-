namespace TourGuide.BLL.DTOs.Payment;

public class PaymentRequest
{
    public int BookingId { get; set; }
    public CardDetails Card { get; set; } = new();
}