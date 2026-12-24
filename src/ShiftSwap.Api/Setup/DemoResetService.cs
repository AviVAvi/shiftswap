using Microsoft.Extensions.Options;
using ShiftSwap.Infrastructure.Seeding;

namespace ShiftSwap.Api.Setup;

/// <summary>Checks hourly whether a public demo is due for a reset. Does nothing unless that is switched on.</summary>
public sealed class DemoResetService(IServiceScopeFactory scopes, IOptions<DemoOptions> options, ILogger<DemoResetService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!options.Value.Enabled || options.Value.MaxAge is null) return;

        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var seeder = scope.ServiceProvider.GetRequiredService<DemoSeeder>();
                if (await seeder.SeedIfNeededAsync(options.Value.MaxAge, ct))
                    logger.LogInformation("Demo data was reset");
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Demo reset failed; trying again in an hour");
            }
        }
    }
}
