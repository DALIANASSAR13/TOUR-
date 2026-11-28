namespace TourGuide.DAL.Entities;

// One trip to the Paymob checkout page. Holds no card data.
public class PaymentAttempt
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public long AmountCents { get; set; }   // EGP piasters
    public DateTime CreatedAtUtc { get; set; }
    public string? TransactionId { get; set; }
    public DateTime? ProcessedAtUtc { get; set; }

    public Booking Booking { get; set; } = null!;
}