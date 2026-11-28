namespace TourGuide.BLL.DTOs.Payment;

public record PaymobCheckoutRequest(
    long AmountCents,
    string Reference,
    string FirstName,
    string LastName,
    string Email,
    string PhoneNumber,
    string NotificationUrl,
    string RedirectionUrl);