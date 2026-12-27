using KungFood.Domain.Models;

namespace KungFood.Models.Tests;

/// <summary>The built-in routes a key test is asked at, on the providers whose model a household does not name.</summary>
public class AskingToTestAKey
{
    [Test]
    [Arguments(HouseholdModelProvider.Anthropic, "claude-haiku-5-5")]
    [Arguments(HouseholdModelProvider.Bedrock, "global.anthropic.claude-haiku-5-5")]
    public async Task The_key_test_has_a_built_in_route_at_the_small_model(
        HouseholdModelProvider provider,
        string model
    )
    {
        var gateway = HouseholdGatewayHost.Create(
            provider,
            new RecordingHandler(ProviderReplies.Build(provider))
        );

        var outcome = await gateway.AskWithHouseholdKeyAsync<Dish>(
            HouseholdGatewayHost.MakeKey(provider),
            ModelCapability.TestHouseholdKey,
            "i",
            "x",
            []
        );

        await Assert.That(outcome.Usage!.Model).IsEqualTo(model);
    }
}
