using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TourGuide.BLL.Common;
using TourGuide.BLL.Domain;
using TourGuide.BLL.Domain.Interfaces;
using TourGuide.BLL.Options;
using TourGuide.BLL.Services.Interfaces;
using TourGuide.DAL.Entities;
using TourGuide.DAL.Enums;
using TourGuide.DAL.Exceptions;
using TourGuide.DAL.UnitOfWork;

namespace TourGuide.BLL.Services;

public class PaymobWebhookService : IPaymobWebhookService
{
    // The order Paymob uses to build the HMAC.
    private static readonly string[] HmacFields =
    {
        "amount_cents", "created_at", "currency", "error_occured", "has_parent_transaction", "id",
        "integration_id", "is_3d_secure", "is_auth", "is_capture", "is_refunded", "is_standalone_payment",
        "is_voided", "order.id", "owner", "pending", "source_data.pan", "source_data.sub_type",
        "source_data.type", "success"
    };

    private readonly IUnitOfWork _uow;
    private readonly IBookingStateMachine _stateMachine;
    private readonly TimeProvider _time;
    private readonly PaymobOptions _options;
    private readonly ILogger<PaymobWebhookService> _logger;

    public PaymobWebhookService(IUnitOfWork uow, IBookingStateMachine stateMachine, TimeProvider time,
        IOptions<PaymobOptions> options, ILogger<PaymobWebhookService> logger)
    {
        _uow = uow;
        _stateMachine = stateMachine;
        _time = time;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<Result> HandleAsync(JsonElement body, string? hmac, CancellationToken ct = default)
    {
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("obj", out var obj)
            || !IsAuthentic(obj, hmac))
        {
            _logger.LogWarning("Paymob webhook refused: bad data or HMAC.");
            return Result.Fail(ErrorCodes.Forbidden, "Invalid signature.");
        }

        if (Read(obj, "success") != "true" || Read(obj, "pending") != "false"
            || Read(obj, "is_voided") != "false" || Read(obj, "is_refunded") != "false")
            return Result.Ok(); // not a successful payment

        var reference = Read(obj, "order.merchant_order_id");
        var attempt = (await _uow.PaymentAttempts.FindAsync(a => a.Reference == reference, ct)).FirstOrDefault();
        if (attempt is null)
        {
            _logger.LogWarning("Paymob webhook: unknown reference {Reference}.", reference);
            return Result.Ok();
        }

        if (attempt.ProcessedAtUtc is not null)
            return Result.Ok(); // already handled

        if (Read(obj, "amount_cents") != attempt.AmountCents.ToString() || Read(obj, "currency") != "EGP"
            || Read(obj, "integration_id") != _options.IntegrationId.ToString())
        {
            _logger.LogWarning("Paymob webhook: amount, currency or integration mismatch for {Reference}.", reference);
            return Result.Ok();
        }

        var transactionId = Read(obj, "id");
        if (await _uow.PaymentAttempts.ExistsAsync(a => a.TransactionId == transactionId, ct))
            return Result.Ok(); // one transaction pays one booking only

        var booking = await _uow.Bookings.GetByIdAsync(attempt.BookingId, ct);
        if (booking is null)
            return Result.Ok();

        var now = _time.GetUtcNow().UtcDateTime;
        attempt.TransactionId = transactionId;
        attempt.ProcessedAtUtc = now;

        var canConfirm =
            !BookingExpiry.IsExpired(booking.Status, booking.CreatedAtUtc, booking.PaymentDeadlineUtc, now)
            && _stateMachine.Apply(booking, BookingStatus.Confirmed, Actor.Tourist, now).Succeeded;

        if (canConfirm)
        {
            await _uow.Payments.AddAsync(new Payment
            {
                BookingId = booking.Id,
                Amount = booking.TotalPrice,
                TransactionReference = transactionId,
                PaidAtUtc = now
            }, ct);
        }
        else
        {
            _logger.LogWarning("Paymob transaction {Transaction} needs manual review: booking {Booking} cannot be confirmed.",
                transactionId, booking.Id);
        }

        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (ConcurrencyException)
        {
            return Result.Fail(ErrorCodes.Concurrency, "Try again.");
        }

        return Result.Ok();
    }

    private bool IsAuthentic(JsonElement obj, string? hmac)
    {
        if (string.IsNullOrEmpty(hmac) || string.IsNullOrEmpty(_options.HmacSecret))
            return false;

        var data = string.Concat(HmacFields.Select(f => Read(obj, f)));
        var hash = HMACSHA512.HashData(Encoding.UTF8.GetBytes(_options.HmacSecret), Encoding.UTF8.GetBytes(data));
        var expected = Convert.ToHexString(hash).ToLowerInvariant();

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(hmac.ToLowerInvariant()));
    }

    // Reads "a.b" from the JSON as text. Booleans become "true" / "false".
    private static string Read(JsonElement element, string path)
    {
        foreach (var part in path.Split('.'))
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(part, out element))
                return string.Empty;
        }

        return element.ValueKind == JsonValueKind.String ? element.GetString()! : element.GetRawText();
    }
}