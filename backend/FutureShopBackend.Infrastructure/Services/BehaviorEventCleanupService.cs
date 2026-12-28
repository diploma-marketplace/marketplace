using FutureShopBackend.Application.Behavior;
using FutureShopBackend.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FutureShopBackend.Infrastructure.Services;

/// <summary>
/// Periodically deletes behavioral events that have exceeded their configured TTL.
/// Operates strictly on <c>behavior_events</c> and never touches audit logs.
/// </summary>
public sealed class BehaviorEventCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BehaviorTrackingOptions _options;
    private readonly ILogger<BehaviorEventCleanupService> _logger;

    public BehaviorEventCleanupService(
        IServiceScopeFactory scopeFactory,
        IOptions<BehaviorTrackingOptions> options,
        ILogger<BehaviorEventCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalHours = Math.Max(1, _options.CleanupIntervalHours);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(intervalHours));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupExpiredEventsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to clean up expired behavioral events.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task CleanupExpiredEventsAsync(CancellationToken ct)
    {
        var cutoff = _options.GetExpirationCutoff(DateTime.UtcNow);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var deletedCount = await db.BehaviorEvents
            .Where(e => e.CreatedAt < cutoff)
            .ExecuteDeleteAsync(ct);

        if (deletedCount > 0)
        {
            _logger.LogInformation("Deleted {DeletedCount} expired behavioral events created before {Cutoff:O}.", deletedCount, cutoff);
        }
    }
}
