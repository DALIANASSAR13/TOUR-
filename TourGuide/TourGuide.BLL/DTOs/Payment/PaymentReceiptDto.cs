namespace TourGuide.BLL.DTOs.Payment;

public class PaymentReceiptDto
{
    public int BookingId { get; set; }
    public decimal Amount { get; set; }
    public string TransactionReference { get; set; } = string.Empty;
    public DateTime PaidAtUtc { get; set; }
}