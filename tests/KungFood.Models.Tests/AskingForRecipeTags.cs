using KungFood.Domain.Models;
using KungFood.Domain.Recipes;
using Microsoft.Extensions.AI;

namespace KungFood.Models.Tests;

/// <summary>The tag suggestion for one recipe asked through the host-built gateway.</summary>
public class AskingForRecipeTags
{
    [Test]
    public async Task The_answer_is_asked_for_by_a_flat_schema_of_labels_and_read_strictly()
    {
        var client = ScriptedChatClient.CreateReplying("""{"tags":["Soup","Lentils"]}""");
        var gateway = GatewayHost.CreateGateway(client, ("Models:Provider", "Bedrock"));

        var outcome = await gateway.AskAsync<RecipeTagSuggestionAnswer>(
            ModelCapability.SuggestRecipeTags,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Answer!.Value.Tags).IsEquivalentTo(["Soup", "Lentils"]);
        var format = (ChatResponseFormatJson)client.Requests.Single().Options!.ResponseFormat!;
        var schema = format.Schema!.Value;
        await Assert
            .That(schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()!))
            .IsEquivalentTo(["tags"]);
    }

    [Test]
    [Arguments("Bedrock", "global.anthropic.claude-haiku-5-5")]
    [Arguments("Anthropic", "claude-haiku-5-5")]
    public async Task The_job_has_a_built_in_route_at_the_same_small_model_and_price_as_a_cookbooks_tags(
        string provider,
        string model
    )
    {
        var client = ScriptedChatClient.CreateReplying(
            """{"tags":[]}""",
            inputTokens: 1_000_000,
            outputTokens: 1_000_000
        );
        var gateway = GatewayHost.CreateGateway(
            client,
            ("Models:Provider", provider),
            ("Models:Anthropic:ApiKey", "sk-stand-in")
        );

        var outcome = await gateway.AskAsync<RecipeTagSuggestionAnswer>(
            ModelCapability.SuggestRecipeTags,
            "i",
            "x"
        );

        await Assert.That(outcome.Kind).IsEqualTo(ModelOutcomeKind.Answered);
        await Assert.That(outcome.Usage!.Model).IsEqualTo(model);
        await Assert.That(outcome.Usage.CostUsd).IsEqualTo(0.60m);
    }
}
