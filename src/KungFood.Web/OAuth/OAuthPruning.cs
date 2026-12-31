using OpenIddict.Abstractions;

namespace KungFood.Web.OAuth;

/// <summary>
/// Removes, once a day, codes and tokens that can no longer be used, then ended authorizations with no token left, when they were made more
/// than 14 days ago. An authorization still valid stays, even when no usable token is left of it.
/// </summary>
internal sealed class OAuthPruning(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<OAuthPruning> log
) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromDays(1);
    private static readonly TimeSpan Keep = TimeSpan.FromDays(14);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var threshold = clock.GetUtcNow() - Keep;
                await scope
                    .ServiceProvider.GetRequiredService<IOpenIddictTokenManager>()
                    .PruneAsync(threshold, stoppingToken);
                await scope
                    .ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>()
                    .PruneAsync(threshold, stoppingToken);
            }
            catch (Exception problem) when (problem is not OperationCanceledException)
            {
                log.LogWarning(
                    problem,
                    "Pruning the OAuth codes and tokens failed; it is tried again tomorrow."
                );
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
