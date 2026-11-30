namespace TourGuide.PL.ViewModels;

public class PaymentReceiptViewModel
{
    public int BookingId { get; set; }
    public decimal Amount { get; set; }
    public string TransactionReference { get; set; } = string.Empty;
    public DateTime PaidAtUtc { get; set; }
}