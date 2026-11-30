using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TourGuide.BLL.Domain;
using TourGuide.BLL.Domain.Interfaces;
using TourGuide.BLL.Options;
using TourGuide.DAL.Data;
using TourGuide.DAL.Enums;

namespace TourGuide.PL.Services;

public sealed class ExpiredBookingHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BookingJobOptions _options;
    private readonly ILogger<ExpiredBookingHostedService> _logger;

    public ExpiredBookingHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<BookingJobOptions> options,
        ILogger<ExpiredBookingHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Run once immediately, then continue at the configured interval.
        await ExpireBookingsAsync(stoppingToken);

        using var timer = new PeriodicTimer(
            _options.Interval > TimeSpan.Zero ? _options.Interval : TimeSpan.FromMinutes(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
            await ExpireBookingsAsync(stoppingToken);
    }

    private async Task ExpireBookingsAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stateMachine = scope.ServiceProvider.GetRequiredService<IBookingStateMachine>();
            var now = DateTime.UtcNow;
            var expiry = now.AddHours(-BookingRules.PendingExpiryHours);

            var bookings = await db.Bookings
                .Where(b => b.Status == BookingStatus.Pending && b.CreatedAtUtc <= expiry)
                .ToListAsync(ct);

            foreach (var booking in bookings)
            {
                var result = stateMachine.Apply(booking, BookingStatus.Rejected, Actor.System, now);
                if (!result.Succeeded)
                    _logger.LogWarning("Could not reject expired booking {BookingId}: {Message}", booking.Id, result.Message);
            }

            if (bookings.Count > 0)
            {
                await db.SaveChangesAsync(ct);
                _logger.LogInformation("Moved {Count} booking requests older than {Hours} hours to Rejected.",
                    bookings.Count, BookingRules.PendingExpiryHours);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Application shutdown.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The expired booking cleanup job failed.");
        }
    }
}
