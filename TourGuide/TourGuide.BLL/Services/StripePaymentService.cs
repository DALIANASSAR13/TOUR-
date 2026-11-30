using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using TourGuide.BLL.Common;
using TourGuide.BLL.Domain;
using TourGuide.BLL.Domain.Interfaces;
using TourGuide.BLL.DTOs.Payment;
using TourGuide.BLL.Infrastructure;
using TourGuide.BLL.Services.Interfaces;
using TourGuide.DAL.Entities;
using TourGuide.DAL.Enums;
using TourGuide.DAL.Exceptions;
using TourGuide.DAL.UnitOfWork;

namespace TourGuide.BLL.Services;

public class StripePaymentService : IStripePaymentService
{
    private readonly IPaymentService _payments;
    private readonly IStripeGateway _stripe;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IUnitOfWork _uow;
    private readonly IBookingStateMachine _stateMachine;
    private readonly TimeProvider _time;
    private readonly ILogger<StripePaymentService> _logger;

    public StripePaymentService(IPaymentService payments, IStripeGateway stripe,
        UserManager<ApplicationUser> users, IUnitOfWork uow, IBookingStateMachine stateMachine,
        TimeProvider time, ILogger<StripePaymentService> logger)
    {
        _payments = payments;
        _stripe = stripe;
        _users = users;
        _uow = uow;
        _stateMachine = stateMachine;
        _time = time;
        _logger = logger;
    }

    public async Task<Result<string>> StartAsync(string touristId, int bookingId, string siteUrl,
        CancellationToken ct = default)
    {
        var check = await _payments.GetCheckoutAsync(touristId, bookingId, ct);
        if (!check.Succeeded)
            return Result<string>.Fail(check.ErrorCode!, check.Message!);

        var user = await _users.FindByIdAsync(touristId);
        if (user is null)
            return Result<string>.Fail(ErrorCodes.NotFound, "This booking was not found.");

        return await _stripe.CreateSessionAsync(new StripeCheckoutRequest(
            bookingId,
            ToCents(check.Value!.TotalPrice),
            user.Email!,
            $"{siteUrl}/Tourist/Payments/StripeSuccess?sessionId={{CHECKOUT_SESSION_ID}}",
            $"{siteUrl}/Tourist/Payments/Checkout/{bookingId}"), ct);
    }

    // Asks Stripe about the session. The return URL alone is never trusted.
    public async Task<Result> ConfirmAsync(string touristId, string sessionId, CancellationToken ct = default)
    {
        var result = await _stripe.GetSessionAsync(sessionId, ct);
        if (!result.Succeeded)
            return Result.Fail(result.ErrorCode!, result.Message!);

        var session = result.Value!;
        if (session.PaymentStatus != "paid" || session.Currency != "usd"
            || !int.TryParse(session.BookingId, out var bookingId))
            return Result.Fail(ErrorCodes.Validation, "The payment was not completed.");

        var booking = await _uow.Bookings.GetByIdAsync(bookingId, ct);
        if (booking is null || booking.TouristId != touristId)
            return Result.Fail(ErrorCodes.NotFound, "This booking was not found.");

        var existing = await _uow.Payments.GetByBookingAsync(bookingId, ct);
        if (existing is not null && existing.TransactionReference == session.PaymentIntentId)
            return Result.Ok(); // the page was refreshed

        var now = _time.GetUtcNow().UtcDateTime;
        var canConfirm = existing is null
            && session.AmountTotal == ToCents(booking.TotalPrice)
            && !BookingExpiry.IsExpired(booking.Status, booking.CreatedAtUtc, booking.PaymentDeadlineUtc, now)
            && _stateMachine.Apply(booking, BookingStatus.Confirmed, Actor.Tourist, now).Succeeded;

        if (!canConfirm)
        {
            _logger.LogWarning("Stripe payment {Payment} needs manual review: booking {Booking} cannot be confirmed.",
                session.PaymentIntentId, bookingId);
            return Result.Fail(ErrorCodes.InvalidStatusChange,
                "The payment was received but the booking could not be confirmed. Contact support.");
        }

        await _uow.Payments.AddAsync(new Payment
        {
            BookingId = booking.Id,
            Amount = booking.TotalPrice,
            TransactionReference = session.PaymentIntentId,
            PaidAtUtc = now
        }, ct);

        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyException)
        {
            return Result.Fail(ErrorCodes.Concurrency, "Refresh the page and try again.");
        }

        return Result.Ok();
    }

    private static long ToCents(decimal amount) =>
        (long)Math.Round(amount * 100, MidpointRounding.AwayFromZero);
}