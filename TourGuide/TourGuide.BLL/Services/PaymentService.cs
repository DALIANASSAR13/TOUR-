using AutoMapper;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using TourGuide.BLL.Common;
using TourGuide.BLL.Domain;
using TourGuide.BLL.Domain.Interfaces;
using TourGuide.BLL.DTOs.Payment;
using TourGuide.BLL.Infrastructure;
using TourGuide.BLL.Options;
using TourGuide.BLL.Services.Interfaces;
using TourGuide.DAL.Entities;
using TourGuide.DAL.Enums;
using TourGuide.DAL.Exceptions;
using TourGuide.DAL.UnitOfWork;

namespace TourGuide.BLL.Services;

public class PaymentService : IPaymentService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly IBookingStateMachine _stateMachine;
    private readonly TimeProvider _time;
    private readonly IPaymentGateway _gateway;
    private readonly IValidator<PaymentRequest> _validator;
    private readonly IPaymobGateway _paymob;
    private readonly UserManager<ApplicationUser> _users;
    private readonly PaymobOptions _paymobOptions;

    public PaymentService(IUnitOfWork uow, IMapper mapper, IBookingStateMachine stateMachine, TimeProvider time,
        IPaymentGateway gateway, IValidator<PaymentRequest> validator,
        IPaymobGateway paymob, UserManager<ApplicationUser> users, IOptions<PaymobOptions> paymobOptions)
    {
        _uow = uow;
        _mapper = mapper;
        _stateMachine = stateMachine;
        _time = time;
        _gateway = gateway;
        _validator = validator;
        _paymob = paymob;
        _users = users;
        _paymobOptions = paymobOptions.Value;
    }

    // FR-14 checkout: owner only, payable status, before the deadline, not paid yet. Saves nothing.
    public async Task<Result<CheckoutDto>> GetCheckoutAsync(string touristId, int bookingId, CancellationToken ct = default)
    {
        var booking = await _uow.Bookings.GetWithGuideAsync(bookingId, ct);
        if (booking is null || booking.TouristId != touristId)
            return Result<CheckoutDto>.Fail(ErrorCodes.NotFound, "This booking was not found.");

        if (!_stateMachine.CanChange(booking.Status, BookingStatus.Confirmed, Actor.Tourist))
            return Result<CheckoutDto>.Fail(ErrorCodes.InvalidStatusChange, booking.Status switch
            {
                BookingStatus.Pending => "The guide has not accepted this booking yet.",
                BookingStatus.Confirmed or BookingStatus.Completed => "This booking is already paid.",
                _ => $"This booking is {booking.Status.ToString().ToLowerInvariant()} and cannot be paid.",
            });

        var now = _time.GetUtcNow().UtcDateTime;
        if (BookingExpiry.IsExpired(booking.Status, booking.CreatedAtUtc, booking.PaymentDeadlineUtc, now))
            return Result<CheckoutDto>.Fail(ErrorCodes.PaymentDeadlinePassed,
                "The payment deadline has passed. This booking will be cancelled automatically.");

        if (await _uow.Payments.GetByBookingAsync(booking.Id, ct) is not null)
            return Result<CheckoutDto>.Fail(ErrorCodes.InvalidStatusChange, "This booking is already paid.");

        return Result<CheckoutDto>.Ok(_mapper.Map<CheckoutDto>(booking));
    }

    // Simulated payment (FR-14).
    public async Task<Result<PaymentReceiptDto>> PayAsync(string touristId, PaymentRequest request, CancellationToken ct = default)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Result<PaymentReceiptDto>.Invalid(validation.Errors
                .Select(e => new ValidationError(e.PropertyName.Replace("Card.", ""), e.ErrorMessage))
                .ToList());

        var check = await GetCheckoutAsync(touristId, request.BookingId, ct);
        if (!check.Succeeded)
            return Result<PaymentReceiptDto>.Fail(check.ErrorCode!, check.Message!);

        var booking = await _uow.Bookings.GetByIdAsync(request.BookingId, ct);
        var now = _time.GetUtcNow().UtcDateTime;

        var change = _stateMachine.Apply(booking!, BookingStatus.Confirmed, Actor.Tourist, now);
        if (!change.Succeeded)
            return Result<PaymentReceiptDto>.Fail(change.ErrorCode!, change.Message!);

        var charge = await _gateway.ChargeAsync(booking!.TotalPrice, request.Card, ct);
        if (!charge.Succeeded)
            return Result<PaymentReceiptDto>.Fail(ErrorCodes.Validation, charge.Error ?? "Payment failed.");

        var payment = new Payment
        {
            BookingId = booking.Id,
            Amount = booking.TotalPrice,
            TransactionReference = charge.TransactionReference,
            PaidAtUtc = now
        };
        await _uow.Payments.AddAsync(payment, ct);

        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyException)
        {
            return Result<PaymentReceiptDto>.Fail(ErrorCodes.Concurrency,
                "This booking was changed by someone else. Refresh the page and try again.");
        }

        return Result<PaymentReceiptDto>.Ok(_mapper.Map<PaymentReceiptDto>(payment));
    }

    // Records the attempt, then asks Paymob for a checkout page. The booking is not confirmed here.
    public async Task<Result<string>> StartPaymobCheckoutAsync(string touristId, int bookingId, string siteUrl,
        CancellationToken ct = default)
    {
        var check = await GetCheckoutAsync(touristId, bookingId, ct);
        if (!check.Succeeded)
            return Result<string>.Fail(check.ErrorCode!, check.Message!);

        var user = await _users.FindByIdAsync(touristId);
        if (user is null || _paymobOptions.UsdToEgpRate <= 0)
            return Result<string>.Fail(ErrorCodes.Validation, "Payment is not available right now.");

        var attempt = new PaymentAttempt
        {
            BookingId = bookingId,
            Reference = Guid.NewGuid().ToString(),
            AmountCents = (long)Math.Round(check.Value!.TotalPrice * _paymobOptions.UsdToEgpRate * 100,
                MidpointRounding.AwayFromZero),
            CreatedAtUtc = _time.GetUtcNow().UtcDateTime
        };
        await _uow.PaymentAttempts.AddAsync(attempt, ct);
        await _uow.SaveChangesAsync(ct);

        var names = user.FullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var callbackUrl = string.IsNullOrWhiteSpace(_paymobOptions.PublicBaseUrl)
            ? siteUrl
            : _paymobOptions.PublicBaseUrl.TrimEnd('/');

        return await _paymob.CreateCheckoutAsync(new PaymobCheckoutRequest(
            attempt.AmountCents,
            attempt.Reference,
            names.FirstOrDefault() ?? "Tourist",
            names.Length > 1 ? names[1] : "Tourist",
            user.Email!,
            user.PhoneNumber ?? "+201000000000", // test placeholder
            $"{callbackUrl}/Paymob/Webhook",
            $"{siteUrl}/Tourist/Bookings"), ct);
    }
}