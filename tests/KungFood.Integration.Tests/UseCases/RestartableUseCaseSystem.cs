using Wolverine;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>A use-case system of its own that a test stops and starts again, with Wolverine's durability as in production.</summary>
public sealed class RestartableUseCaseSystem()
    : UseCaseSystem(new AmbientClock(), "usecases_restarted")
{
    public Task RestartAsync() => RestartHostAsync();

    protected override void ConfigureMessaging(WolverineOptions options) =>
        options.Durability.DrainTimeout = TimeSpan.FromSeconds(1);
}
