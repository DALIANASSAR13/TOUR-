namespace TourGuide.PL.ViewModels;

// Payment page, FR-14.
public class CheckoutViewModel : BookingItemViewModel
{
    public string PayBeforeText => DeadlineText;

    public PayViewModel Pay { get; set; } = new();
}