using FluentValidation;
using TourGuide.BLL.Domain;
using TourGuide.BLL.DTOs.Payment;

namespace TourGuide.BLL.Validators;

public class PaymentValidator : AbstractValidator<PaymentRequest>
{
    public PaymentValidator(TimeProvider time)
    {
        RuleFor(x => x.BookingId).GreaterThan(0);

        RuleFor(x => x.Card.CardHolderName).NotEmpty()
            .MaximumLength(BookingRules.MaxCardHolderNameLength);

        RuleFor(x => x.Card.CardNumber).NotEmpty()
            .Matches(BookingRules.CardNumberPattern).WithMessage("Enter a valid card number (digits only).");

        RuleFor(x => x.Card.Cvv).NotEmpty()
            .Matches(BookingRules.CvvPattern).WithMessage("Enter a 3 or 4 digit CVV.");

        RuleFor(x => x.Card.ExpiryMonth).InclusiveBetween(1, 12);

        RuleFor(x => x.Card.ExpiryYear).Must((request, year) =>
        {
            var now = time.GetUtcNow();
            return year > now.Year || (year == now.Year && request.Card.ExpiryMonth >= now.Month);
        }).WithMessage("The card has expired.");
    }
}