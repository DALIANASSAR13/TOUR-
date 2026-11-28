using System.ComponentModel.DataAnnotations;
using TourGuide.BLL.Domain;

namespace TourGuide.PL.ViewModels;

public class PayViewModel
{
    public int BookingId { get; set; }

    [Required, StringLength(BookingRules.MaxCardHolderNameLength)]
    public string CardHolderName { get; set; } = string.Empty;

    [Required, RegularExpression(BookingRules.CardNumberPattern, ErrorMessage = "Enter a valid card number.")]
    public string CardNumber { get; set; } = string.Empty;

    [Range(1, 12)]
    public int ExpiryMonth { get; set; }

    [Range(2000, 2100)]
    public int ExpiryYear { get; set; }

    [Required, RegularExpression(BookingRules.CvvPattern, ErrorMessage = "Enter a 3 or 4 digit CVV.")]
    public string Cvv { get; set; } = string.Empty;
}